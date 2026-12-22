using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Domain.Tests;

public sealed class UpgradedFeaturesTests
{
    [Fact]
    public void Mlfq_demotes_cpu_bound_process_and_completes()
    {
        var input = new CpuSchedulingInput(
            [new("P1", 0, 8, 0), new("P2", 1, 2, 0)],
            CpuAlgorithm.Mlfq,
            TimeQuantum: 2,
            ContextSwitchOverhead: 0m)
        {
            MlfqQuantum0 = 2,
            MlfqQuantum1 = 4
        };
        var session = new CpuSchedulingModule().CreateSession(input).Session!;
        while (session.CanStepForward) session.StepForward();

        var final = session.CurrentSnapshot;
        Assert.True(final.IsCompleted);
        Assert.NotNull(final.Metrics);
        Assert.Contains(final.Events, e => e.Code == "QUEUE_DEMOTE");
        Assert.Equal(10m, final.Time);
    }

    [Fact]
    public void Aging_priority_boosts_waiting_process_to_prevent_starvation()
    {
        var input = new CpuSchedulingInput(
            [new("Low", 0, 5, 5), new("High1", 1, 3, 1), new("High2", 2, 3, 1)],
            CpuAlgorithm.AgingPriority)
        {
            AgingInterval = 2
        };
        var session = new CpuSchedulingModule().CreateSession(input).Session!;
        while (session.CanStepForward) session.StepForward();

        var final = session.CurrentSnapshot;
        Assert.True(final.IsCompleted);
        Assert.Contains(final.Events, e => e.Code == "AGING_BOOST");
    }

    [Fact]
    public void Cpu_io_burst_transitions_to_waiting_io_and_completes()
    {
        var input = new CpuSchedulingInput(
            [new("P1", 0, 4, 0) { BurstSequence = [2, 3, 2] }],
            CpuAlgorithm.Fcfs);
        var session = new CpuSchedulingModule().CreateSession(input).Session!;
        while (session.CanStepForward) session.StepForward();

        var final = session.CurrentSnapshot;
        Assert.True(final.IsCompleted);
        Assert.Contains(final.GanttSegments, s => s.IsIoWait);
        Assert.Equal(7m, final.Time);
    }

    [Fact]
    public void Readers_writers_completes_without_deadlock()
    {
        var input = new SynchronizationInput(SynchronizationScenario.ReadersWriters)
        {
            ReaderCount = 2,
            WriterCount = 2,
            OperationsPerReader = 2,
            OperationsPerWriter = 1
        };
        var session = new SynchronizationModule().CreateSession(input).Session!;
        var guard = 0;
        while (session.CanStepForward && guard++ < 500)
        {
            var step = session.StepForward(new SimulationCommand(AutomaticDispatch: true));
            Assert.True(step.Succeeded, step.Error?.Message);
        }

        Assert.True(session.CurrentSnapshot.IsCompleted);
        Assert.False(session.CurrentSnapshot.IsDeadlocked);
    }

    [Fact]
    public void Sleeping_barber_completes_and_handles_waiting_chairs()
    {
        var input = new SynchronizationInput(SynchronizationScenario.SleepingBarber)
        {
            CustomerCount = 4,
            WaitingChairs = 1
        };
        var session = new SynchronizationModule().CreateSession(input).Session!;
        var guard = 0;
        while (session.CanStepForward && guard++ < 500)
        {
            var step = session.StepForward(new SimulationCommand(AutomaticDispatch: true));
            Assert.True(step.Succeeded, step.Error?.Message);
        }

        Assert.True(session.CurrentSnapshot.IsCompleted);
        Assert.False(session.CurrentSnapshot.IsDeadlocked);
    }

    [Fact]
    public void Enhanced_clock_tracks_dirty_and_clean_evictions()
    {
        var input = new VirtualMemoryInput(
            [0, 4, 8, 12, 0],
            VirtualAddressBits: 16,
            PageSize: 4,
            FrameCount: 2,
            PageReplacementAlgorithm.EnhancedClock,
            TlbCapacity: 2)
        {
            AccessKinds =
            [
                MemoryAccessKind.Write,
                MemoryAccessKind.Read,
                MemoryAccessKind.Read,
                MemoryAccessKind.Write,
                MemoryAccessKind.Read
            ]
        };
        var session = new VirtualMemoryModule().CreateSession(input).Session!;
        while (session.CanStepForward) session.StepForward();

        var final = session.CurrentSnapshot;
        Assert.True(final.IsCompleted);
        Assert.Equal(final.Metrics.Replacements, final.Metrics.DirtyEvictions + final.Metrics.CleanEvictions);
        Assert.True(final.Metrics.CleanEvictions >= 1);
    }

    [Fact]
    public void Event_log_slice_shares_immutable_backing_storage()
    {
        var input = new VirtualMemoryInput([0, 4, 8, 0, 4, 8, 12], 16, 4, 3, PageReplacementAlgorithm.Lru);
        var session = new VirtualMemoryModule().CreateSession(input).Session!;
        session.StepForward();
        var first = session.CurrentSnapshot.Events;
        Assert.IsType<EventLogSlice>(first);
        var firstCount = first.Count;
        session.StepForward();
        var second = session.CurrentSnapshot.Events;
        Assert.Equal(firstCount, first.Count);
        Assert.True(second.Count >= first.Count);
    }

    [Fact]
    public void Cpu_memory_supports_tlb_and_page_fault_penalty()
    {
        var workload = new CpuMemoryWorkload(
            [new("P1", 0, [0, 0, 1]), new("P2", 0, [0, 0, 1])],
            FrameCount: 2,
            TimeQuantum: 2,
            ContextSwitchOverhead: 0m)
        {
            TlbCapacity = 2,
            PageFaultPenalty = 3
        };
        var module = new CpuMemoryModule(new CpuSchedulingModule(), new VirtualMemoryModule());
        var result = module.CreateSession(new CpuMemoryInput(workload, CpuAlgorithm.RoundRobin, PageReplacementAlgorithm.Lru));
        Assert.True(result.Succeeded, string.Join(";", result.Errors.Select(e => e.Message)));

        var session = result.Session!;
        while (session.CanStepForward) session.StepForward();

        var final = session.CurrentSnapshot;
        Assert.Equal(6, final.Memory.AccessCount);
        Assert.True(final.Memory.TlbHits > 0);
        Assert.True(final.TotalFaultPenaltyTicks > 0);
    }
}
