using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;

namespace OsSim.Domain.CpuMemory;

public sealed record ProcessWorkload(string Id, long ArrivalTime, IReadOnlyList<ulong> Pages);

public sealed record CpuMemoryWorkload(
    IReadOnlyList<ProcessWorkload> Processes,
    int FrameCount,
    long TimeQuantum,
    decimal ContextSwitchOverhead)
{
    public int TlbCapacity { get; init; }

    public int PageFaultPenalty { get; init; }
}

public sealed record CpuMemoryInput(
    CpuMemoryWorkload Workload,
    CpuAlgorithm Scheduling,
    PageReplacementAlgorithm Replacement);

public sealed record ProcessPage(string ProcessId, ulong VirtualPageNumber);

public sealed record ScheduledPageAccess(int Sequence, CpuExecutionTick Tick, ProcessPage Page);

public sealed record CpuMemoryAccess(
    ScheduledPageAccess Reference, MemoryAccessOutcome Outcome, int FrameIndex, ProcessPage? EvictedPage);

public sealed record CpuMemorySnapshot(
    CpuSimulationSnapshot Cpu,
    MemoryMetrics Memory,
    IReadOnlyList<ProcessPage?> Frames,
    CpuMemoryAccess? Access)
{
    public int TotalFaultPenaltyTicks { get; init; }
}
