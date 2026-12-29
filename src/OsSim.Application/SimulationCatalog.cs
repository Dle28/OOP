using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

public interface ISimulationCatalog
{
    SimulationCreationResult<CpuSimulationSnapshot> CreateCpuSession(CpuSchedulingInput input);

    SimulationCreationResult<CpuMemorySnapshot> CreateCpuMemorySession(CpuMemoryInput input);

    CpuMemoryStudy CreateCpuMemoryStudy();

    SimulationCreationResult<SynchronizationSnapshot> CreateSynchronizationSession(SynchronizationInput input);

    SimulationCreationResult<VirtualMemorySnapshot> CreateVirtualMemorySession(VirtualMemoryInput input);

    SimulationCreationResult<BankerSnapshot> CreateBankerSession(BankerInput input);

    BankerRequestResult TestBankerRequest(BankerInput input, BankerResourceRequest request);

    CpuBenchmarkService CreateCpuBenchmarkService();
}

public sealed class SimulationCatalog : ISimulationCatalog
{
    private readonly ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> _cpu;
    private readonly ISimulationModule<SynchronizationInput, SynchronizationSnapshot> _synchronization;
    private readonly ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> _memory;
    private readonly IBankerModule _banker;

    public SimulationCatalog()
        : this(new DefaultSimulationModuleFactory())
    {
    }

    public SimulationCatalog(ISimulationModuleFactory moduleFactory)
    {
        ArgumentNullException.ThrowIfNull(moduleFactory);
        _cpu = moduleFactory.CreateCpuModule();
        _synchronization = moduleFactory.CreateSynchronizationModule();
        _banker = moduleFactory.CreateBankerModule();
        _memory = moduleFactory.CreateVirtualMemoryModule();
    }

    public SimulationCatalog(
        ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> cpu,
        ISimulationModule<SynchronizationInput, SynchronizationSnapshot> synchronization,
        ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> memory,
        IBankerModule? banker = null)
    {
        _cpu = cpu ?? throw new ArgumentNullException(nameof(cpu));
        _synchronization = synchronization ?? throw new ArgumentNullException(nameof(synchronization));
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _banker = banker ?? new BankerModule();
    }

    public SimulationCreationResult<CpuSimulationSnapshot> CreateCpuSession(CpuSchedulingInput input) =>
        _cpu.CreateSession(input);

    public SimulationCreationResult<CpuMemorySnapshot> CreateCpuMemorySession(CpuMemoryInput input) =>
        new CpuMemoryModule(_cpu, _memory).CreateSession(input);

    public CpuMemoryStudy CreateCpuMemoryStudy() => new(new CpuMemoryModule(_cpu, _memory));

    public SimulationCreationResult<SynchronizationSnapshot> CreateSynchronizationSession(SynchronizationInput input) =>
        _synchronization.CreateSession(input);

    public SimulationCreationResult<VirtualMemorySnapshot> CreateVirtualMemorySession(VirtualMemoryInput input) =>
        _memory.CreateSession(input);

    public SimulationCreationResult<BankerSnapshot> CreateBankerSession(BankerInput input) =>
        _banker.CreateSession(input);

    public BankerRequestResult TestBankerRequest(BankerInput input, BankerResourceRequest request) =>
        _banker.TestRequest(input, request);

    public CpuBenchmarkService CreateCpuBenchmarkService() => new(_cpu);
}
