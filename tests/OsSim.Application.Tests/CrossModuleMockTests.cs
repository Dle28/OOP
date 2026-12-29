using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application.Tests;

/// <summary>
/// Cross-module Stub, Spy, and Fake tests proving Dependency Inversion and boundary isolation
/// between CPU, Virtual Memory, Banker, Synchronization, and SimulationCatalog.
/// </summary>
public sealed class CrossModuleMockTests
{
    [Fact]
    public void CpuMemoryModule_delegates_to_injected_cpu_stub_and_propagates_typed_errors()
    {
        var stubCpu = new StubCpuModule(
            errorToReturn: new SimulationError(SimulationErrorCode.InvalidInput, "Lỗi giả lập từ stub CPU"));
        var spyMemory = new SpyVirtualMemoryModule(new VirtualMemoryModule());
        var module = new CpuMemoryModule(stubCpu, spyMemory);

        var workload = new CpuMemoryWorkload([new("P1", 0, [0, 1])], 2, 2, 0m);
        var result = module.CreateSession(new CpuMemoryInput(workload, CpuAlgorithm.Fcfs, PageReplacementAlgorithm.Fifo));

        Assert.False(result.Succeeded);
        Assert.Equal(1, stubCpu.ValidateCalls);
        Assert.Equal(0, spyMemory.CreateSessionCalls);
        Assert.Contains(result.Errors, e => e.Code == SimulationErrorCode.InvalidInput && e.Message.Contains("stub CPU"));
    }

    [Fact]
    public void CpuMemoryModule_passes_adapted_trace_to_injected_memory_spy_in_zero_penalty_mode()
    {
        var spyMemory = new SpyVirtualMemoryModule(new VirtualMemoryModule());
        var module = new CpuMemoryModule(new CpuSchedulingModule(), spyMemory);

        var workload = new CpuMemoryWorkload([new("P1", 0, [0, 2, 0]), new("P2", 1, [1, 2])], 2, 2, 0m);
        var result = module.CreateSession(new CpuMemoryInput(workload, CpuAlgorithm.Fcfs, PageReplacementAlgorithm.Fifo));

        Assert.True(result.Succeeded);
        Assert.Equal(1, spyMemory.CreateSessionCalls);
        Assert.NotNull(spyMemory.LastInput);
        Assert.Equal(5, spyMemory.LastInput!.VirtualAddresses.Count);
        Assert.Equal(PageReplacementAlgorithm.Fifo, spyMemory.LastInput.ReplacementAlgorithm);
    }

    [Fact]
    public void SimulationCatalog_resolves_all_four_modules_through_injected_factory_spy()
    {
        var factory = new SpySimulationModuleFactory();
        var catalog = new SimulationCatalog(factory);

        Assert.Equal(1, factory.CpuCalls);
        Assert.Equal(1, factory.SyncCalls);
        Assert.Equal(1, factory.BankerCalls);
        Assert.Equal(1, factory.MemoryCalls);

        var cpuCreated = catalog.CreateCpuSession(SimulationPresets.Cpu[0].Input);
        Assert.True(cpuCreated.Succeeded);
    }

    [Fact]
    public void SimulationCatalog_delegates_banker_request_to_injected_stub_without_touching_real_banker()
    {
        var stubBanker = new StubBankerModule(BankerRequestDisposition.WouldBeUnsafe);
        var catalog = new SimulationCatalog(
            new CpuSchedulingModule(),
            new SynchronizationModule(),
            new VirtualMemoryModule(),
            stubBanker);

        var input = SimulationPresets.Banker[0].Input;
        var request = new BankerResourceRequest(input.Processes[0].Id, Enumerable.Repeat(0, input.ResourceNames.Count).ToArray());
        var result = catalog.TestBankerRequest(input, request);

        Assert.Equal(1, stubBanker.TestRequestCalls);
        Assert.False(result.Succeeded);
        Assert.Equal(BankerRequestDisposition.WouldBeUnsafe, result.Disposition);
    }

    [Fact]
    public void CpuComparisonService_delegates_through_ISimulationCatalog_stub_and_propagates_errors()
    {
        var error = new SimulationError(SimulationErrorCode.InvalidInput, "Lỗi giả lập từ stub catalog");
        var stubCatalog = new StubSimulationCatalog(error);

        var result = CpuComparisonService.CompareAll(stubCatalog, SimulationPresets.Cpu[0].Input.Processes);

        Assert.False(result.Succeeded);
        Assert.Equal(1, stubCatalog.CreateCpuSessionCalls);
        Assert.Contains(result.Errors, e => e.Code == SimulationErrorCode.InvalidInput && e.Message.Contains("stub catalog"));
    }

    private sealed class StubSimulationCatalog(SimulationError errorToReturn) : ISimulationCatalog
    {
        public int CreateCpuSessionCalls { get; private set; }

        public SimulationCreationResult<CpuSimulationSnapshot> CreateCpuSession(CpuSchedulingInput input)
        {
            CreateCpuSessionCalls++;
            return SimulationCreationResult<CpuSimulationSnapshot>.Failed([errorToReturn]);
        }

        public SimulationCreationResult<CpuMemorySnapshot> CreateCpuMemorySession(CpuMemoryInput input) =>
            throw new NotSupportedException();

        public CpuMemoryStudy CreateCpuMemoryStudy() => throw new NotSupportedException();

        public SimulationCreationResult<SynchronizationSnapshot> CreateSynchronizationSession(SynchronizationInput input) =>
            throw new NotSupportedException();

        public SimulationCreationResult<VirtualMemorySnapshot> CreateVirtualMemorySession(VirtualMemoryInput input) =>
            throw new NotSupportedException();

        public SimulationCreationResult<BankerSnapshot> CreateBankerSession(BankerInput input) =>
            throw new NotSupportedException();

        public BankerRequestResult TestBankerRequest(BankerInput input, BankerResourceRequest request) =>
            throw new NotSupportedException();

        public CpuBenchmarkService CreateCpuBenchmarkService() => throw new NotSupportedException();
    }

    private sealed class StubCpuModule(SimulationError errorToReturn)
        : ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot>
    {
        public int ValidateCalls { get; private set; }
        public int CreateSessionCalls { get; private set; }

        public ValidationResult Validate(CpuSchedulingInput input)
        {
            ValidateCalls++;
            return ValidationResult.Invalid(errorToReturn);
        }

        public SimulationCreationResult<CpuSimulationSnapshot> CreateSession(CpuSchedulingInput input)
        {
            CreateSessionCalls++;
            return SimulationCreationResult<CpuSimulationSnapshot>.Failed([errorToReturn]);
        }
    }

    private sealed class SpyVirtualMemoryModule(ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> inner)
        : ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot>
    {
        public int CreateSessionCalls { get; private set; }
        public VirtualMemoryInput? LastInput { get; private set; }

        public ValidationResult Validate(VirtualMemoryInput input) => inner.Validate(input);

        public SimulationCreationResult<VirtualMemorySnapshot> CreateSession(VirtualMemoryInput input)
        {
            CreateSessionCalls++;
            LastInput = input;
            return inner.CreateSession(input);
        }
    }

    private sealed class StubBankerModule(BankerRequestDisposition disposition) : IBankerModule
    {
        public int TestRequestCalls { get; private set; }

        public ValidationResult Validate(BankerInput input) => ValidationResult.Valid;

        public SimulationCreationResult<BankerSnapshot> CreateSession(BankerInput input) =>
            SimulationCreationResult<BankerSnapshot>.Failed([new SimulationError(SimulationErrorCode.InvalidInput, "Stub banker")]);

        public BankerRequestResult TestRequest(BankerInput currentState, BankerResourceRequest request)
        {
            TestRequestCalls++;
            return new BankerRequestResult(
                Succeeded: false,
                Disposition: disposition,
                SafeSequence: [],
                AvailableAfterEvaluation: currentState.Available,
                Errors: [new SimulationError(SimulationErrorCode.InvariantViolation, "Phản hồi từ StubBankerModule")],
                Message: "Stub phản hồi không an toàn.");
        }
    }

    private sealed class SpySimulationModuleFactory : ISimulationModuleFactory
    {
        public int CpuCalls { get; private set; }
        public int SyncCalls { get; private set; }
        public int BankerCalls { get; private set; }
        public int MemoryCalls { get; private set; }

        public ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> CreateCpuModule()
        {
            CpuCalls++;
            return new CpuSchedulingModule();
        }

        public ISimulationModule<SynchronizationInput, SynchronizationSnapshot> CreateSynchronizationModule()
        {
            SyncCalls++;
            return new SynchronizationModule();
        }

        public IBankerModule CreateBankerModule()
        {
            BankerCalls++;
            return new BankerModule();
        }

        public ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> CreateVirtualMemoryModule()
        {
            MemoryCalls++;
            return new VirtualMemoryModule();
        }
    }
}
