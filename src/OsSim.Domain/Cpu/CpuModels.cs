using OsSim.Domain.Simulation;

namespace OsSim.Domain.Cpu;

public enum CpuAlgorithm
{
    Fcfs,
    Sjf,
    Srtf,
    Priority,
    PreemptivePriority,
    RoundRobin,
    Mlfq,
    AgingPriority
}

public enum CpuProcessState
{
    New,
    Ready,
    ContextSwitching,
    Running,
    WaitingIo,
    Terminated
}

public enum GanttSegmentKind
{
    Execution,
    Idle,
    ContextSwitch,
    IoWait
}

/// <summary>
/// Process scheduling input.
/// When <see cref="BurstSequence"/> is provided, even indices are CPU bursts and odd indices are I/O bursts
/// (for example, [3, 2, 2] means CPU 3 -> I/O 2 -> CPU 2). Otherwise a single CPU burst of <see cref="BurstTime"/> runs.
/// </summary>
public sealed record CpuProcessInput(string Id, long ArrivalTime, long BurstTime, int Priority = 0)
{
    public IReadOnlyList<long>? BurstSequence { get; init; }
}

public sealed record CpuSchedulingInput(
    IReadOnlyList<CpuProcessInput> Processes,
    CpuAlgorithm Algorithm,
    long TimeQuantum = 2,
    decimal ContextSwitchOverhead = 0m)
{
    public bool EnablePriorityAging { get; init; }

    public long AgingInterval { get; init; } = 4;

    public long MlfqQuantum0 { get; init; } = 2;

    public long MlfqQuantum1 { get; init; } = 4;
}

public sealed record CpuProcessCandidate(
    string Id,
    long ArrivalTime,
    long BurstTime,
    long RemainingTime,
    int Priority,
    int InputOrder)
{
    public int QueueLevel { get; init; }

    public int EffectivePriority { get; init; } = Priority;
}

public sealed record CpuProcessSnapshot(
    string Id,
    long ArrivalTime,
    long BurstTime,
    long RemainingTime,
    int Priority,
    CpuProcessState State,
    decimal? FirstStartTime,
    decimal? CompletionTime,
    int InputOrder)
{
    public int? QueueLevel { get; init; }

    public int? EffectivePriority { get; init; }

    public long RemainingIoTime { get; init; }

    public long TotalIoTime { get; init; }
}

public sealed record GanttSegment(string? ProcessId, decimal Start, decimal End)
{
    public GanttSegmentKind Kind { get; init; } = ProcessId is null
        ? GanttSegmentKind.Idle
        : GanttSegmentKind.Execution;

    public decimal Duration => End - Start;

    public bool IsIdle => Kind == GanttSegmentKind.Idle;

    public bool IsContextSwitch => Kind == GanttSegmentKind.ContextSwitch;

    public bool IsIoWait => Kind == GanttSegmentKind.IoWait;
}

public sealed record CpuProcessMetrics(
    string ProcessId,
    decimal CompletionTime,
    decimal TurnaroundTime,
    decimal WaitingTime,
    decimal ResponseTime);

public sealed record CpuExecutionTick(string ProcessId, long ProcessTick, decimal StartTime);

public sealed record CpuMetrics(
    IReadOnlyList<CpuProcessMetrics> Processes,
    double AverageTurnaroundTime,
    double AverageWaitingTime,
    double AverageResponseTime,
    double CpuUtilizationPercent,
    int ContextSwitchCount = 0,
    decimal ContextSwitchTime = 0m);

public sealed record CpuSimulationSnapshot(
    decimal Time,
    IReadOnlyList<CpuProcessSnapshot> Processes,
    IReadOnlyList<string> ReadyQueue,
    string? RunningProcessId,
    IReadOnlyList<GanttSegment> GanttSegments,
    IReadOnlyList<SimulationEvent> Events,
    bool IsCompleted,
    CpuMetrics? Metrics,
    int ContextSwitchCount = 0,
    decimal ContextSwitchTime = 0m,
    string? DispatchingProcessId = null)
{
    public CpuExecutionTick? ExecutionTick { get; init; }
}
