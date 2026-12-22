using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;

namespace OsSim.Application.Tests;

public sealed class CpuMemoryStudyTests
{
    private static readonly CpuMemoryWorkload Control = new(
        [new("P1", 0, [0, 0]), new("P2", 0, [0, 0])], 1, 1, 0);

    [Fact]
    public void Null_and_incomplete_integrated_inputs_return_typed_validation_errors()
    {
        var module = new CpuMemoryModule(new CpuSchedulingModule(), new VirtualMemoryModule());
        var nullInput = module.CreateSession(null!);
        var nullProcessPages = module.CreateSession(new(
            new CpuMemoryWorkload([new ProcessWorkload("P1", 0, null!)], 1, 1, 0),
            CpuAlgorithm.Fcfs,
            PageReplacementAlgorithm.Fifo));

        Assert.False(nullInput.Succeeded);
        Assert.Contains(nullInput.Errors, error => error.Code == SimulationErrorCode.InvalidInput);
        Assert.False(nullProcessPages.Succeeded);
        Assert.Contains(nullProcessPages.Errors, error => error.Code == SimulationErrorCode.InvalidInput);
    }

    [Fact]
    public void Invalid_scenario_or_benchmark_json_is_rejected_without_throwing()
    {
        var blankScenario = CpuMemoryFiles.ParseScenario(" ");
        var malformedScenario = CpuMemoryFiles.ParseScenario("{");

        Assert.Null(blankScenario.Scenario);
        Assert.Equal(SimulationErrorCode.InvalidInput, blankScenario.Error!.Code);
        Assert.Null(malformedScenario.Scenario);
        Assert.Equal(SimulationErrorCode.InvalidInput, malformedScenario.Error!.Code);
        Assert.Null(CpuMemoryFiles.ParseBenchmark("{"));
        Assert.Null(CpuMemoryFiles.ParseBenchmark(" "));
    }

    [Theory]
    [InlineData(0, 2, "P1,P1,P2,P2")]
    [InlineData(1, 2, "P1,P1,P2,P2")]
    [InlineData(2, 4, "P1,P2,P1,P2")]
    [InlineData(3, 4, "P1,P2,P1,P2")]
    public void Two_process_ground_truth(int runIndex, int faults, string schedulerTrace)
    {
        var run = Study().Compare(Control).Comparison!.Runs[runIndex];

        Assert.Equal(schedulerTrace, string.Join(",", run.Steps.Select(s => s.Snapshot.Access!.Reference.Page.ProcessId)));
        Assert.Equal(faults, run.At(4).Memory.PageFaults);
        Assert.Equal(new[] { 0m, 1m, 2m, 3m }, run.Steps.Select(s => s.Event.VirtualTime));
        Assert.All(run.Steps, step => Assert.Equal(0UL, step.Snapshot.Access!.Reference.Page.VirtualPageNumber));
    }

    [Fact]
    public void Idle_and_fractional_overhead_shift_access_time_without_creating_accesses()
    {
        var workload = new CpuMemoryWorkload([new("A", 3, [0, 0]), new("B", 3, [0])], 1, 1, 0.25m);
        var rr = Study().Compare(workload).Comparison!.Runs[2];

        Assert.Equal(new[] { 3m, 4.25m, 5.50m }, rr.Steps.Select(s => s.Event.VirtualTime));
        Assert.Equal(6.50m, rr.At(3).Cpu.Time);
        Assert.Equal(2, rr.At(3).Cpu.ContextSwitchCount);
        Assert.Equal(3, rr.At(3).Memory.AccessCount);
    }

    [Fact]
    public void Fifo_and_lru_evict_different_process_pages_after_a_hit()
    {
        var workload = new CpuMemoryWorkload([new("A", 0, [0, 1, 0, 2, 0, 1])], 2, 1, 0);
        var runs = Study().Compare(workload).Comparison!.Runs;

        Assert.Equal(new ProcessPage("A", 0), runs[0].At(4).Access!.EvictedPage);
        Assert.Equal(new ProcessPage("A", 1), runs[1].At(4).Access!.EvictedPage);
        Assert.Equal(new[] { 5, 4, 5, 4 }, runs.Select(r => r.At(6).Memory.PageFaults));
    }

    [Fact]
    public void Invalid_configuration_preserves_an_existing_comparison_and_playback_cursor()
    {
        var study = Study();
        var session = study.Compare(Control).Comparison!.CreatePlayback();
        var old = session.StepForward().Snapshot;

        var invalid = study.Compare(Control with { FrameCount = 0 });

        Assert.Null(invalid.Comparison);
        Assert.Contains(invalid.Errors, error => error.Code == SimulationErrorCode.InvalidInput);
        Assert.Same(old, session.CurrentSnapshot);
        Assert.Equal(1, session.StepPosition);
    }

    [Fact]
    public void Playback_rewind_reset_and_invalid_boundary_preserve_snapshots()
    {
        var session = Study().Compare(Control).Comparison!.CreatePlayback();
        var initial = session.CurrentSnapshot;
        Assert.False(session.StepBackward().Succeeded);
        Assert.Same(initial, session.CurrentSnapshot);
        var first = session.StepForward().Snapshot;
        var second = session.StepForward().Snapshot;
        Assert.Same(first, session.StepBackward().Snapshot);
        Assert.Same(second, session.StepForward().Snapshot);
        Assert.Same(initial, session.Reset().Snapshot);
    }

    [Fact]
    public void Identical_json_reruns_produce_identical_scientific_csv()
    {
        var json = CpuMemoryFiles.SerializeScenario(new(1, "Đối chứng", Control, 3));
        var scenario = CpuMemoryFiles.ParseScenario(json).Scenario!;
        var first = Study().Compare(Control).Comparison!;
        var second = Study().Compare(scenario.Workload).Comparison!;

        Assert.Equal(CpuMemoryFiles.TraceCsv(first, 3), CpuMemoryFiles.TraceCsv(second, scenario.ViewStep));
        Assert.Equal(13, CpuMemoryFiles.TraceCsv(second, scenario.ViewStep).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void Input_mutation_cannot_rewrite_already_built_snapshots()
    {
        ulong[] addresses = [ulong.MaxValue, ulong.MaxValue];
        var workload = new CpuMemoryWorkload([new("A", 0, addresses)], 1, 1, 0);
        var comparison = Study().Compare(workload).Comparison!;
        addresses[0] = 1;

        var snapshot = comparison.Runs[0].At(2);
        Assert.Equal(ulong.MaxValue, snapshot.Access!.Reference.Page.VirtualPageNumber);
        Assert.Equal(1, snapshot.Memory.PageFaults);
        var frames = Assert.IsAssignableFrom<IList<ProcessPage?>>(snapshot.Frames);
        Assert.Throws<NotSupportedException>(() => frames[0] = null);
    }

    [Fact]
    public void Fault_injection_with_recency_instead_of_fifo_changes_ground_truth()
    {
        var workload = new CpuMemoryWorkload([new("A", 0, [0, 1, 0, 2, 0, 1])], 2, 1, 0);
        var injected = Study(new VirtualMemoryModule([new FaultyFifo()]));

        var fifo = injected.Compare(workload).Comparison!.Runs[0];

        Assert.Equal(4, fifo.At(6).Memory.PageFaults);
        Assert.NotEqual(5, fifo.At(6).Memory.PageFaults);
    }

    [Fact]
    public void New_policy_key_runs_via_registration_without_runner_changes()
    {
        var policy = new MostRecentlyLoaded();
        var module = new CpuMemoryModule(new CpuSchedulingModule(), new VirtualMemoryModule([policy]));
        var workload = new CpuMemoryWorkload([new("A", 0, [0, 1, 2])], 2, 1, 0);
        var session = module.CreateSession(new(workload, CpuAlgorithm.Fcfs, policy.Algorithm)).Session!;
        session.StepForward();
        session.StepForward();
        var last = session.StepForward().Snapshot;

        Assert.Equal(new ProcessPage("A", 1), last.Access!.EvictedPage);
    }

    [Theory]
    [InlineData("01-control")]
    [InlineData("02-locality")]
    [InlineData("03-idle")]
    [InlineData("04-overhead")]
    [InlineData("05-capacity")]
    [InlineData("06-stress")]
    public void Packaged_preset_matches_its_ground_truth_and_conserves_accesses(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets", file + ".json");
        var scenario = CpuMemoryFiles.ParseScenario(File.ReadAllText(path)).Scenario!;
        var result = Study().Compare(scenario.Workload).Comparison!;

        Assert.Equal(scenario.ExpectedFaults!, result.Runs.Select(run => run.At(result.StepCount).Memory.PageFaults));
        foreach (var run in result.Runs)
        {
            Assert.Equal(scenario.Workload.Processes.Sum(p => p.Pages.Count), run.Steps.Count);
            foreach (var frame in run.Steps)
            {
                var state = frame.Snapshot;
                Assert.Equal(state.Memory.AccessCount, state.Memory.PageFaults + state.Memory.PageTableHits);
                Assert.Equal(scenario.Workload.FrameCount, state.Frames.Count);
                Assert.Equal(state.Access!.Reference.Page, state.Frames[state.Access.FrameIndex]);
            }
        }
    }

    [Fact]
    public void Seeded_benchmark_repeats_virtual_results_for_all_sixteen_rows()
    {
        var settings = new CpuMemoryBenchmark([8, 16, 32, 64], 4090, 1, 4, 2, 0.25m);
        var study = Study();
        var a = study.Benchmark(settings);
        var b = study.Benchmark(settings);

        Assert.Equal(16, a.Count);
        Assert.Equal(a.Select(row => row with { MedianMilliseconds = 0 }),
            b.Select(row => row with { MedianMilliseconds = 0 }));
        Assert.All(a, row => Assert.True(double.IsFinite(row.MedianMilliseconds) && row.MedianMilliseconds >= 0));
    }

    private static CpuMemoryStudy Study(VirtualMemoryModule? memory = null) =>
        new(new CpuMemoryModule(new CpuSchedulingModule(), memory ?? new VirtualMemoryModule()));

    private sealed class FaultyFifo : IPageReplacementPolicy
    {
        public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.Fifo;

        public PageReplacementDecision SelectVictim(IReadOnlyList<PageFrameSnapshot> occupiedFrames,
            IReadOnlyList<ulong> futurePageReferences, int clockHand) =>
            new LruPageReplacementPolicy().SelectVictim(occupiedFrames, futurePageReferences, clockHand);
    }

    private sealed class MostRecentlyLoaded : IPageReplacementPolicy
    {
        public PageReplacementAlgorithm Algorithm => (PageReplacementAlgorithm)100;

        public PageReplacementDecision SelectVictim(IReadOnlyList<PageFrameSnapshot> occupiedFrames,
            IReadOnlyList<ulong> futurePageReferences, int clockHand) =>
            new(occupiedFrames.MaxBy(frame => frame.LoadedOrder)!.Index, [], clockHand);
    }
}
