using System.Diagnostics;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;

namespace OsSim.Application;

public sealed record CpuMemoryRun(
    CpuAlgorithm Scheduling,
    PageReplacementAlgorithm Replacement,
    IReadOnlyList<SimulationFrame<CpuMemorySnapshot>> Steps,
    CpuMemorySnapshot Initial,
    double BuildMilliseconds)
{
    public CpuMemorySnapshot At(int step) => step == 0 ? Initial : Steps[step - 1].Snapshot;
}

public sealed record CpuMemoryComparison(IReadOnlyList<CpuMemoryRun> Runs)
{
    public int StepCount => Runs[0].Steps.Count;

    public ISimulationSession<CpuMemoryComparisonStep> CreatePlayback()
    {
        var frames = Enumerable.Range(1, StepCount).Select(step =>
            new SimulationFrame<CpuMemoryComparisonStep>(At(step), Runs[0].Steps[step - 1].Event)).ToArray();
        return new TimelineSimulationSession<CpuMemoryComparisonStep>(At(0), Array.AsReadOnly(frames));
    }

    private CpuMemoryComparisonStep At(int step) =>
        new(step, Array.AsReadOnly(Runs.Select(run => run.At(step)).ToArray()));
}

public sealed record CpuMemoryComparisonStep(int Index, IReadOnlyList<CpuMemorySnapshot> Runs);

public sealed record CpuMemoryStudyResult(CpuMemoryComparison? Comparison, IReadOnlyList<SimulationError> Errors);

public sealed record CpuMemoryBenchmarkRow(int N, CpuAlgorithm Scheduling, PageReplacementAlgorithm Replacement,
    decimal VirtualTime, int PageFaults, double MedianMilliseconds);

public sealed class CpuMemoryStudy(ISimulationModule<CpuMemoryInput, CpuMemorySnapshot> module)
{
    public CpuMemoryStudyResult Compare(CpuMemoryWorkload workload)
    {
        var runs = new List<CpuMemoryRun>();
        foreach (var scheduler in new[] { CpuAlgorithm.Fcfs, CpuAlgorithm.RoundRobin })
        {
            foreach (var replacement in new[] { PageReplacementAlgorithm.Fifo, PageReplacementAlgorithm.Lru })
            {
                var input = new CpuMemoryInput(workload, scheduler, replacement);
                var start = Stopwatch.GetTimestamp();
                var creation = module.CreateSession(input);
                var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (!creation.Succeeded)
                {
                    return new(null, creation.Errors);
                }

                var session = creation.Session!;
                var initial = session.CurrentSnapshot;
                var steps = new List<SimulationFrame<CpuMemorySnapshot>>();
                while (session.CanStepForward)
                {
                    var step = session.StepForward();
                    if (!step.Succeeded)
                    {
                        return new(null, [step.Error ?? new(SimulationErrorCode.InvariantViolation, "Phiên thí nghiệm không thể tiếp tục.")]);
                    }

                    steps.Add(new(step.Snapshot, step.Event!));
                }

                runs.Add(new(scheduler, replacement, steps.AsReadOnly(), initial, elapsed));
            }
        }

        return new(new(runs.AsReadOnly()), []);
    }

    public IReadOnlyList<CpuMemoryBenchmarkRow> Benchmark(CpuMemoryBenchmark settings)
    {
        var rows = new List<CpuMemoryBenchmarkRow>();
        foreach (var size in settings.Sizes)
        {
            var random = new Random(settings.Seed);
            var first = Enumerable.Range(0, size / 2).Select(i => (ulong)((i + random.Next(4)) % 6)).ToArray();
            var second = Enumerable.Range(0, size - first.Length).Select(i => (ulong)((i + random.Next(4)) % 6)).ToArray();
            var workload = new CpuMemoryWorkload([new("P1", 0, first), new("P2", 0, second)],
                settings.Frames, settings.Quantum, settings.ContextSwitchOverhead);
            var warmup = Compare(workload).Comparison ?? throw new InvalidOperationException("Cấu hình benchmark không hợp lệ.");
            var samples = new List<double[]>();
            for (var i = 0; i < settings.Repetitions; i++)
            {
                samples.Add(Compare(workload).Comparison!.Runs.Select(run => run.BuildMilliseconds).ToArray());
            }

            for (var i = 0; i < warmup.Runs.Count; i++)
            {
                var run = warmup.Runs[i];
                var final = run.Steps[^1].Snapshot;
                var times = samples.Select(sample => sample[i]).Order().ToArray();
                rows.Add(new(size, run.Scheduling, run.Replacement, final.Cpu.Time,
                    final.Memory.PageFaults, (times[(times.Length - 1) / 2] + times[times.Length / 2]) / 2));
            }
        }

        return rows.AsReadOnly();
    }
}
