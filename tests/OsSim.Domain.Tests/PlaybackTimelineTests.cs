using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;

namespace OsSim.Domain.Tests;

public sealed class PlaybackTimelineTests
{
    private sealed record Snapshot(int Value);

    [Fact]
    public void Fixed_timeline_seeks_to_exact_positions_and_rejects_out_of_range_positions()
    {
        var frames = Enumerable.Range(1, 4)
            .Select(value => new SimulationFrame<Snapshot>(new Snapshot(value), new SimulationEvent(value, value, "STEP", $"Step {value}")))
            .ToArray();
        var session = new TimelineSimulationSession<Snapshot>(new Snapshot(0), frames);

        Assert.Equal(4, session.StepCount);
        Assert.Equal(4, session.HistoryStepCount);
        Assert.True(session.SeekToStep(3).Succeeded);
        Assert.Equal(3, session.StepPosition);
        Assert.Equal(3, session.CurrentSnapshot.Value);
        Assert.True(session.SeekToStep(1).Succeeded);
        Assert.Equal(1, session.CurrentSnapshot.Value);

        var invalid = session.SeekToStep(5);
        Assert.False(invalid.Succeeded);
        Assert.Equal(SimulationErrorCode.BoundaryReached, invalid.Error!.Code);
        Assert.Equal(1, session.StepPosition);
        Assert.True(session.Reset().Succeeded);
        Assert.Equal(0, session.StepPosition);
        Assert.Equal(0, session.CurrentSnapshot.Value);
    }

    [Fact]
    public void Interactive_session_seeks_through_recorded_history_without_dispatching_a_new_actor()
    {
        var session = Create(new SynchronizationInput(
            SynchronizationScenario.ProducerConsumer,
            BufferCapacity: 1,
            ProducerCount: 1,
            ConsumerCount: 1,
            ItemsPerProducer: 20,
            ItemsPerConsumer: 20));
        var snapshots = new List<SynchronizationSnapshot> { session.CurrentSnapshot };

        for (var index = 0; index < 38; index++)
        {
            var result = session.StepForward();
            Assert.True(result.Succeeded, result.Error?.Message);
            snapshots.Add(result.Snapshot);
        }

        Assert.Null(session.StepCount);
        Assert.Equal(38, session.HistoryStepCount);
        Assert.Equal(38, session.StepPosition);

        Assert.True(session.SeekToStep(10).Succeeded);
        Assert.Same(snapshots[10], session.CurrentSnapshot);
        Assert.Equal(snapshots[10].Resources, session.CurrentSnapshot.Resources);
        Assert.Equal(snapshots[10].Actors, session.CurrentSnapshot.Actors);
        Assert.Equal(snapshots[10].Buffer, session.CurrentSnapshot.Buffer);
        Assert.Equal(snapshots[10].Resources.Single(resource => resource.Id == "mutex"),
            session.CurrentSnapshot.Resources.Single(resource => resource.Id == "mutex"));
        Assert.Equal(snapshots[10].WaitForGraph, session.CurrentSnapshot.WaitForGraph);
        Assert.True(session.SeekToStep(20).Succeeded);
        Assert.Same(snapshots[20], session.CurrentSnapshot);
        Assert.Equal(38, session.HistoryStepCount);

        Assert.True(session.SeekToStep(10).Succeeded);
        var actorId = session.CurrentSnapshot.ReadyActorIds.First();
        var branch = session.StepForward(new SimulationCommand(actorId, AutomaticDispatch: false));
        Assert.True(branch.Succeeded, branch.Error?.Message);
        Assert.Equal(11, session.StepPosition);
        Assert.Equal(11, session.HistoryStepCount);
        Assert.NotSame(snapshots[11], session.CurrentSnapshot);
        Assert.Equal(actorId, session.CurrentSnapshot.LastDispatchedActorId);

        var unavailableFuture = session.SeekToStep(20);
        Assert.False(unavailableFuture.Succeeded);
        Assert.Equal(11, session.StepPosition);

        Assert.True(session.Reset().Succeeded);
        Assert.Equal(0, session.StepPosition);
        Assert.Equal(0, session.HistoryStepCount);
        Assert.Same(snapshots[0], session.CurrentSnapshot);
    }

    [Theory]
    [InlineData(SynchronizationScenario.ProducerConsumer, DiningPhilosophersMode.NaiveLeftFirst)]
    [InlineData(SynchronizationScenario.DiningPhilosophers, DiningPhilosophersMode.NaiveLeftFirst)]
    [InlineData(SynchronizationScenario.DiningPhilosophers, DiningPhilosophersMode.ResourceOrdering)]
    [InlineData(SynchronizationScenario.ReadersWriters, DiningPhilosophersMode.NaiveLeftFirst)]
    [InlineData(SynchronizationScenario.SleepingBarber, DiningPhilosophersMode.NaiveLeftFirst)]
    public void Each_interactive_synchronization_scenario_tracks_and_seeks_history(
        SynchronizationScenario scenario,
        DiningPhilosophersMode diningMode)
    {
        var session = Create(scenario switch
        {
            SynchronizationScenario.ProducerConsumer => new SynchronizationInput(scenario, BufferCapacity: 2, ItemsPerProducer: 4, ItemsPerConsumer: 4),
            SynchronizationScenario.DiningPhilosophers => new SynchronizationInput(scenario, PhilosopherCount: 5, MealsPerPhilosopher: 4, DiningMode: diningMode),
            SynchronizationScenario.ReadersWriters => new SynchronizationInput(scenario) { OperationsPerReader = 4, OperationsPerWriter = 4 },
            SynchronizationScenario.SleepingBarber => new SynchronizationInput(scenario) { CustomerCount = 8, WaitingChairs = 2 },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        });
        var initial = session.CurrentSnapshot;

        var advanced = session.StepForward();
        Assert.True(advanced.Succeeded, advanced.Error?.Message);
        Assert.Equal(1, session.HistoryStepCount);
        Assert.True(session.SeekToStep(0).Succeeded);
        Assert.Same(initial, session.CurrentSnapshot);
        Assert.True(session.SeekToStep(1).Succeeded);
        Assert.Same(advanced.Snapshot, session.CurrentSnapshot);
    }

    [Fact]
    public void Deadlock_is_a_terminal_error_and_is_not_reported_as_successful_completion()
    {
        var session = Create(new SynchronizationInput(
            SynchronizationScenario.DiningPhilosophers,
            PhilosopherCount: 5,
            MealsPerPhilosopher: 1,
            DiningMode: DiningPhilosophersMode.NaiveLeftFirst));

        while (session.CanStepForward)
        {
            var result = session.StepForward();
            Assert.True(result.Succeeded, result.Error?.Message);
        }

        Assert.True(session.CurrentSnapshot.IsDeadlocked);
        Assert.False(session.CurrentSnapshot.IsCompleted);
        Assert.Equal(SimulationErrorCode.Deadlocked, session.CurrentTerminalError?.Code);
        var terminalStep = session.StepForward();
        Assert.False(terminalStep.Succeeded);
        Assert.False(terminalStep.IsCompleted);
        Assert.Equal(SimulationErrorCode.Deadlocked, terminalStep.Error?.Code);
    }

    [Fact]
    public void Fixed_trace_modules_expose_the_full_range_for_exact_seek_and_reset()
    {
        var cpu = AssertCreated(new CpuSchedulingModule().CreateSession(new CpuSchedulingInput(
            [new CpuProcessInput("P1", 0, 3)], CpuAlgorithm.Fcfs)));
        AssertFixedTimeline(cpu);

        var memory = AssertCreated(new VirtualMemoryModule().CreateSession(new VirtualMemoryInput(
            [0, 1, 2], VirtualAddressBits: 8, PageSize: 1, FrameCount: 1, PageReplacementAlgorithm.Fifo)));
        AssertFixedTimeline(memory);

        var banker = AssertCreated(new BankerModule().CreateSession(new BankerInput(
            ["A"], [1], [new BankerProcessInput("P1", [0], [1])] )));
        AssertFixedTimeline(banker);

        var integratedModule = new CpuMemoryModule(new CpuSchedulingModule(), new VirtualMemoryModule());
        var integrated = AssertCreated(integratedModule.CreateSession(new CpuMemoryInput(
            new CpuMemoryWorkload([new ProcessWorkload("P1", 0, [0, 1, 0])], 1, 1, 0m),
            CpuAlgorithm.Fcfs,
            PageReplacementAlgorithm.Fifo)));
        AssertFixedTimeline(integrated);
    }

    [Fact]
    public void Read_only_session_interface_is_covariant_and_exposes_state_without_mutators()
    {
        ISimulationSession<CpuSimulationSnapshot> cpu = AssertCreated(new CpuSchedulingModule().CreateSession(
            new CpuSchedulingInput([new CpuProcessInput("P1", 0, 2)], CpuAlgorithm.Fcfs)));

        IReadOnlySimulationSession<object> readOnly = cpu;

        Assert.Equal(0, readOnly.StepPosition);
        Assert.True(readOnly.StepCount > 0);
        Assert.True(readOnly.CanStepForward);
        Assert.False(readOnly.CanStepBackward);
        Assert.Same(cpu.CurrentSnapshot, readOnly.CurrentSnapshot);
    }

    private static ISimulationSession<SynchronizationSnapshot> Create(SynchronizationInput input)
    {
        var result = new SynchronizationModule().CreateSession(input);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors.Select(error => error.Message)));
        return result.Session!;
    }

    private static ISimulationSession<TSnapshot> AssertCreated<TSnapshot>(SimulationCreationResult<TSnapshot> result)
        where TSnapshot : class
    {
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors.Select(error => error.Message)));
        return result.Session!;
    }

    private static void AssertFixedTimeline<TSnapshot>(ISimulationSession<TSnapshot> session)
        where TSnapshot : class
    {
        Assert.True(session.StepCount > 0);
        Assert.Equal(session.StepCount, session.HistoryStepCount);
        var maximum = session.StepCount!.Value;
        var seekPosition = Math.Min(1, maximum);
        var seek = session.SeekToStep(seekPosition);
        Assert.True(seek.Succeeded, seek.Error?.Message);
        Assert.Equal(seekPosition, session.StepPosition);
        Assert.Same(seek.Snapshot, session.CurrentSnapshot);
        Assert.True(session.Reset().Succeeded);
        Assert.Equal(0, session.StepPosition);
        Assert.Equal(maximum, session.HistoryStepCount);
        Assert.True(session.SeekToStep(maximum).Succeeded);
        Assert.Equal(maximum, session.StepPosition);
    }
}
