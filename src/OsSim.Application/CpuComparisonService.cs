using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;

namespace OsSim.Application;

public sealed record CpuAlgorithmComparisonRow(
    CpuAlgorithm Algorithm,
    string Label,
    IReadOnlyList<GanttSegment> GanttSegments,
    CpuMetrics Metrics,
    decimal FinishTime);

public sealed record CpuComparisonResult(
    IReadOnlyList<CpuAlgorithmComparisonRow> Rows,
    decimal AxisEnd,
    IReadOnlyList<SimulationError> Errors)
{
    public bool Succeeded => Errors.Count == 0 && Rows.Count > 0;
}

/// <summary>
/// Runs multiple CPU scheduling algorithms on the exact same process table for side-by-side comparison.
/// </summary>
public static class CpuComparisonService
{
    private static readonly (CpuAlgorithm Algorithm, string Label)[] DefaultAlgorithms =
    [
        (CpuAlgorithm.Fcfs, "FCFS"),
        (CpuAlgorithm.Sjf, "SJF"),
        (CpuAlgorithm.Srtf, "SRTF"),
        (CpuAlgorithm.RoundRobin, "RR"),
        (CpuAlgorithm.Mlfq, "MLFQ"),
        (CpuAlgorithm.AgingPriority, "Aging")
    ];

    public static CpuComparisonResult CompareAll(
        ISimulationCatalog catalog,
        IReadOnlyList<CpuProcessInput> processes,
        long timeQuantum = 2,
        decimal contextSwitchOverhead = 0.5m,
        long agingInterval = 4,
        long mlfqQ0 = 2,
        long mlfqQ1 = 4)
    {
        var rows = new List<CpuAlgorithmComparisonRow>(DefaultAlgorithms.Length);
        foreach (var (algorithm, label) in DefaultAlgorithms)
        {
            var input = new CpuSchedulingInput(processes, algorithm, timeQuantum, contextSwitchOverhead)
            {
                AgingInterval = agingInterval,
                MlfqQuantum0 = mlfqQ0,
                MlfqQuantum1 = mlfqQ1
            };
            var created = catalog.CreateCpuSession(input);
            if (!created.Succeeded)
            {
                return new CpuComparisonResult([], 0m, created.Errors);
            }

            var session = created.Session!;
            while (session.CanStepForward)
            {
                session.StepForward();
            }

            var final = session.CurrentSnapshot;
            if (final.Metrics is null)
            {
                return new CpuComparisonResult([], 0m, [new SimulationError(SimulationErrorCode.InvariantViolation, $"Thuật toán {label} không tạo được metrics.")]);
            }

            rows.Add(new CpuAlgorithmComparisonRow(
                algorithm,
                algorithm == CpuAlgorithm.RoundRobin ? $"RR (q={timeQuantum})" : label,
                final.GanttSegments,
                final.Metrics,
                final.Time));
        }

        var axisEnd = rows.Max(r => r.FinishTime);
        return new CpuComparisonResult(Array.AsReadOnly(rows.ToArray()), axisEnd, []);
    }
}
