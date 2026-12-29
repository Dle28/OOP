using System.Text.Json;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application.Tests;

public sealed class EndToEndFileExportTests
{
    [Fact]
    public void All_six_modules_write_and_read_valid_csv_and_json_files_on_disk()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"ossim-export-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var catalog = new SimulationCatalog();
            var cpuInput = SimulationPresets.Cpu[0].Input;
            var cpuSession = catalog.CreateCpuSession(cpuInput).Session!;
            while (cpuSession.CanStepForward) cpuSession.StepForward();

            var comparison = CpuComparisonService.CompareAll(
                catalog, cpuInput.Processes, cpuInput.TimeQuantum,
                cpuInput.ContextSwitchOverhead, cpuInput.AgingInterval,
                cpuInput.MlfqQuantum0, cpuInput.MlfqQuantum1);

            var syncInput = SimulationPresets.Synchronization[0].Input;
            var syncSession = catalog.CreateSynchronizationSession(syncInput).Session!;
            while (syncSession.CanStepForward && syncSession.CurrentSnapshot.ReadyActorIds.Count > 0)
                syncSession.StepForward(new SimulationCommand(AutomaticDispatch: true));

            var bankerInput = SimulationPresets.Banker[0].Input;
            var bankerSession = catalog.CreateBankerSession(bankerInput).Session!;
            var req = new BankerResourceRequest(bankerInput.Processes[0].Id,
                Enumerable.Repeat(0, bankerInput.ResourceNames.Count).ToArray());
            var reqResult = catalog.TestBankerRequest(bankerInput, req);

            var vmInput = SimulationPresets.VirtualMemory[0].Input;
            var vmSession = catalog.CreateVirtualMemorySession(vmInput).Session!;
            while (vmSession.CanStepForward) vmSession.StepForward();

            var workload = new CpuMemoryWorkload([new("P1", 0, [0, 1, 0, 2]), new("P2", 1, [1, 2, 3])], 3, 2, 0m);
            var study = catalog.CreateCpuMemoryStudy();
            var cpuMem = study.Compare(workload).Comparison!;
            var scenario = new CpuMemoryScenario(1, "E2E", workload);

            SimulationExportData[] exports =
            [
                new("cpu-scheduling", "CPU", cpuInput, cpuSession.CurrentSnapshot),
                new("cpu-comparison", "CPU Compare", cpuInput, comparison),
                new("synchronization", "Sync", syncInput, syncSession.CurrentSnapshot),
                new("banker", "Banker", bankerInput, new BankerExportResult(bankerSession.CurrentSnapshot, req, reqResult)),
                new("virtual-memory", "VM", vmInput, vmSession.CurrentSnapshot),
                new("cpu-memory", "CPU-Memory", scenario, new CpuMemoryExportResult(scenario, cpuMem, cpuMem.StepCount))
            ];

            foreach (var item in exports)
            {
                var csvPath = Path.Combine(tempDir, $"{item.Module}.csv");
                var jsonPath = Path.Combine(tempDir, $"{item.Module}.json");

                File.WriteAllText(csvPath, SimulationResultExportService.ToCsv(item), System.Text.Encoding.UTF8);
                File.WriteAllText(jsonPath, SimulationResultExportService.ToJson(item), System.Text.Encoding.UTF8);

                var csvText = File.ReadAllText(csvPath, System.Text.Encoding.UTF8);
                Assert.True(new FileInfo(csvPath).Length > 10);
                Assert.Contains('\n', csvText);

                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, System.Text.Encoding.UTF8));
                Assert.Equal(1, doc.RootElement.GetProperty("version").GetInt32());
                Assert.Equal($"os-simulation-studio/{item.Module}-result", doc.RootElement.GetProperty("schema").GetString());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void All_eight_use_cases_complete_end_to_end_including_uc06_deadlock_cycle()
    {
        var catalog = new SimulationCatalog();

        // UC-01: Single CPU run
        var cpu = catalog.CreateCpuSession(SimulationPresets.Cpu[0].Input);
        Assert.True(cpu.Succeeded);
        while (cpu.Session!.CanStepForward) cpu.Session.StepForward();
        Assert.True(cpu.Session.CurrentSnapshot.GanttSegments.Count > 0);

        // UC-02: 6-algorithm comparison
        var cpuInput = SimulationPresets.Cpu[0].Input;
        var cmp = CpuComparisonService.CompareAll(catalog, cpuInput.Processes, cpuInput.TimeQuantum,
            cpuInput.ContextSwitchOverhead, cpuInput.AgingInterval, cpuInput.MlfqQuantum0, cpuInput.MlfqQuantum1);
        Assert.Equal(6, cmp.Rows.Count);

        // UC-03: Virtual Memory
        var vm = catalog.CreateVirtualMemorySession(SimulationPresets.VirtualMemory[0].Input);
        Assert.True(vm.Succeeded);
        while (vm.Session!.CanStepForward) vm.Session.StepForward();
        Assert.True(vm.Session.CurrentSnapshot.AccessIndex > 0);

        // UC-04: CPU-Memory integration (both penalty = 0 and penalty > 0)
        var baseWorkload = new CpuMemoryWorkload([new("P1", 0, [0, 1, 2, 1]), new("P2", 1, [2, 3, 2])], 2, 2, 0m);
        var study = catalog.CreateCpuMemoryStudy();
        Assert.Equal(4, study.Compare(baseWorkload).Comparison!.Runs.Count);
        Assert.Equal(4, study.Compare(baseWorkload with { PageFaultPenalty = 3 }).Comparison!.Runs.Count);

        // UC-05: Producer-Consumer
        var pc = catalog.CreateSynchronizationSession(new SynchronizationInput(
            SynchronizationScenario.ProducerConsumer, BufferCapacity: 2,
            ProducerCount: 1, ConsumerCount: 1, ItemsPerProducer: 2, ItemsPerConsumer: 2));
        Assert.True(pc.Succeeded);
        while (pc.Session!.CanStepForward) pc.Session.StepForward(new SimulationCommand(AutomaticDispatch: true));
        Assert.True(pc.Session.CurrentSnapshot.IsCompleted);

        // UC-06: Dining Philosophers — NaiveLeftFirst hits true Deadlock cycle; ResourceOrdering completes
        var naive = catalog.CreateSynchronizationSession(new SynchronizationInput(
            SynchronizationScenario.DiningPhilosophers, PhilosopherCount: 5,
            MealsPerPhilosopher: 1, DiningMode: DiningPhilosophersMode.NaiveLeftFirst));
        Assert.True(naive.Succeeded);
        var guard = 0;
        while (naive.Session!.CanStepForward && guard++ < 500)
            naive.Session.StepForward(new SimulationCommand(AutomaticDispatch: true));
        Assert.True(naive.Session.CurrentSnapshot.IsDeadlocked);
        Assert.NotEmpty(naive.Session.CurrentSnapshot.DeadlockCycles);
        Assert.Equal(5, naive.Session.CurrentSnapshot.DeadlockCycles[0].Count);

        var ordered = catalog.CreateSynchronizationSession(new SynchronizationInput(
            SynchronizationScenario.DiningPhilosophers, PhilosopherCount: 5,
            MealsPerPhilosopher: 1, DiningMode: DiningPhilosophersMode.ResourceOrdering));
        Assert.True(ordered.Succeeded);
        guard = 0;
        while (ordered.Session!.CanStepForward && guard++ < 1_000)
            ordered.Session.StepForward(new SimulationCommand(AutomaticDispatch: true));
        Assert.True(ordered.Session.CurrentSnapshot.IsCompleted);
        Assert.False(ordered.Session.CurrentSnapshot.IsDeadlocked);

        // UC-07: Banker safety check
        var bankerInput = SimulationPresets.Banker[0].Input;
        var banker = catalog.CreateBankerSession(bankerInput);
        Assert.True(banker.Succeeded);
        while (banker.Session!.CanStepForward) banker.Session.StepForward();
        Assert.Equal(BankerRunState.Safe, banker.Session.CurrentSnapshot.State);

        // UC-08: Banker Resource Request (zero request preserves safety and does not mutate original session)
        var beforeSnapshot = banker.Session.CurrentSnapshot;
        var reqResult = catalog.TestBankerRequest(bankerInput,
            new BankerResourceRequest(bankerInput.Processes[0].Id, Enumerable.Repeat(0, bankerInput.ResourceNames.Count).ToArray()));
        Assert.Equal(BankerRequestDisposition.Granted, reqResult.Disposition);
        Assert.Same(beforeSnapshot, banker.Session.CurrentSnapshot);
    }

    [Fact]
    public void Every_cpu_scheduling_policy_substitutes_uniformly_via_catalog_contract()
    {
        var catalog = new SimulationCatalog();
        var baseProcesses = SimulationPresets.Cpu[0].Input.Processes;

        foreach (var algorithm in Enum.GetValues<CpuAlgorithm>())
        {
            var input = SimulationPresets.Cpu[0].Input with { Algorithm = algorithm, Processes = baseProcesses };
            var created = catalog.CreateCpuSession(input);
            Assert.True(created.Succeeded, $"Algorithm {algorithm} failed: {string.Join("; ", created.Errors.Select(e => e.Message))}");

            var session = created.Session!;
            while (session.CanStepForward)
                Assert.True(session.StepForward().Succeeded);

            Assert.All(session.CurrentSnapshot.Processes, p => Assert.Equal(CpuProcessState.Terminated, p.State));
            Assert.True(session.CurrentSnapshot.GanttSegments.Count > 0);
        }
    }

    [Fact]
    public void Every_page_replacement_policy_substitutes_uniformly_via_catalog_contract()
    {
        var catalog = new SimulationCatalog();
        var baseInput = SimulationPresets.VirtualMemory[0].Input;

        foreach (var algorithm in Enum.GetValues<PageReplacementAlgorithm>())
        {
            var input = baseInput with { ReplacementAlgorithm = algorithm };
            var created = catalog.CreateVirtualMemorySession(input);
            Assert.True(created.Succeeded, $"Policy {algorithm} failed: {string.Join("; ", created.Errors.Select(e => e.Message))}");

            var session = created.Session!;
            while (session.CanStepForward)
                Assert.True(session.StepForward().Succeeded);

            var snap = session.CurrentSnapshot;
            Assert.Equal(input.VirtualAddresses.Count, snap.Metrics.AccessCount);
            Assert.Equal(snap.Metrics.AccessCount, snap.Metrics.PageFaults + snap.Metrics.PageTableHits + snap.Metrics.TlbHits);
        }
    }

    [Fact]
    public void CpuMemory_scenario_json_round_trip_reproduces_identical_comparison_results()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"ossim-roundtrip-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var workload = new CpuMemoryWorkload([new("P1", 0, [0, 1, 0, 2]), new("P2", 1, [1, 2, 3])], 2, 2, 0.25m);
            var originalScenario = new CpuMemoryScenario(1, "RoundTrip", workload, ViewStep: 4);
            var jsonPath = Path.Combine(tempDir, "scenario.json");

            File.WriteAllText(jsonPath, CpuMemoryFiles.SerializeScenario(originalScenario), System.Text.Encoding.UTF8);
            var (loaded, error) = CpuMemoryFiles.ParseScenario(File.ReadAllText(jsonPath, System.Text.Encoding.UTF8));

            Assert.Null(error);
            Assert.NotNull(loaded);
            Assert.Equal(4, loaded!.ViewStep);

            var study = new SimulationCatalog().CreateCpuMemoryStudy();
            var before = study.Compare(originalScenario.Workload).Comparison!;
            var after = study.Compare(loaded.Workload).Comparison!;

            Assert.Equal(before.StepCount, after.StepCount);
            for (var i = 0; i < before.Runs.Count; i++)
            {
                var b = before.Runs[i].At(loaded.ViewStep);
                var a = after.Runs[i].At(loaded.ViewStep);
                Assert.Equal(b.Cpu.Time, a.Cpu.Time);
                Assert.Equal(b.Memory.PageFaults, a.Memory.PageFaults);
                Assert.Equal(b.Memory.AccessCount, a.Memory.AccessCount);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
