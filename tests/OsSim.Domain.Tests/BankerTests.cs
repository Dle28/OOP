using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;

namespace OsSim.Domain.Tests;

public sealed class BankerTests
{
    [Fact]
    public void Safety_check_builds_the_classic_safe_sequence()
    {
        var creation = new BankerModule().CreateSession(ClassicSafeState());

        Assert.True(creation.Succeeded);
        var session = creation.Session!;
        RunToEnd(session);

        Assert.Equal(BankerRunState.Safe, session.CurrentSnapshot.State);
        Assert.Equal(new[] { "P1", "P3", "P0", "P2", "P4" }, session.CurrentSnapshot.SafeSequence);
        Assert.Equal(new[] { 10, 5, 7 }, session.CurrentSnapshot.Work);
        AssertSafeSequence(ClassicSafeState(), session.CurrentSnapshot);
    }

    [Fact]
    public void Validation_rejects_null_collections_and_null_process_entries()
    {
        var module = new BankerModule();
        var invalidInputs = new[]
        {
            new BankerInput(null!, [1], [new BankerProcessInput("P0", [0], [1])]),
            new BankerInput(["A"], null!, [new BankerProcessInput("P0", [0], [1])]),
            new BankerInput(["A"], [1], null!),
            new BankerInput(["A"], [1], [null!])
        };

        foreach (var input in invalidInputs)
        {
            var result = module.CreateSession(input);
            Assert.False(result.Succeeded);
            Assert.Null(result.Session);
            Assert.Contains(result.Errors, error => error.Code == SimulationErrorCode.InvalidInput);
        }
    }

    [Fact]
    public void Safety_check_reports_unsafe_when_no_process_can_finish()
    {
        var input = new BankerInput(
            ["A"],
            [0],
            [
                new BankerProcessInput("P0", [1], [2]),
                new BankerProcessInput("P1", [1], [2])
            ]);

        var creation = new BankerModule().CreateSession(input);

        Assert.True(creation.Succeeded);
        var session = creation.Session!;
        Assert.True(session.StepForward().Succeeded);
        Assert.Equal(BankerRunState.Unsafe, session.CurrentSnapshot.State);
        Assert.Empty(session.CurrentSnapshot.SafeSequence);
    }

    [Fact]
    public void Request_is_granted_when_the_tentative_state_remains_safe()
    {
        var result = new BankerModule().TestRequest(
            TwoResourceState([1, 1]),
            new BankerResourceRequest("P1", [0, 1]));

        Assert.True(result.Succeeded);
        Assert.Equal(BankerRequestDisposition.Granted, result.Disposition);
        Assert.Equal(new[] { "P1", "P0" }, result.SafeSequence);
        Assert.Equal(new[] { 1, 0 }, result.AvailableAfterEvaluation);
    }

    [Fact]
    public void Request_waits_when_available_resources_are_insufficient()
    {
        var input = TwoResourceState([0, 1]);
        var originalAvailable = input.Available.ToArray();
        var originalProcesses = input.Processes.ToArray();

        var result = new BankerModule().TestRequest(
            input,
            new BankerResourceRequest("P1", [1, 0]));

        Assert.True(result.Succeeded);
        Assert.Equal(BankerRequestDisposition.WaitForResources, result.Disposition);
        Assert.Equal(originalAvailable, input.Available);
        Assert.Equal(originalProcesses, input.Processes);
    }

    [Fact]
    public void Request_is_rejected_when_tentative_state_is_unsafe_and_does_not_mutate_input()
    {
        var input = TwoResourceState([1, 1]);
        var originalAvailable = input.Available.ToArray();
        var originalAllocations = input.Processes.Select(process => process.Allocation.ToArray()).ToArray();

        var result = new BankerModule().TestRequest(
            input,
            new BankerResourceRequest("P0", [1, 0]));

        Assert.True(result.Succeeded);
        Assert.Equal(BankerRequestDisposition.WouldBeUnsafe, result.Disposition);
        Assert.Equal(originalAvailable, input.Available);
        Assert.Equal(originalAllocations, input.Processes.Select(process => process.Allocation.ToArray()));
    }

    [Fact]
    public void Request_above_need_returns_typed_input_error()
    {
        var result = new BankerModule().TestRequest(
            TwoResourceState([1, 1]),
            new BankerResourceRequest("P0", [3, 0]));

        Assert.False(result.Succeeded);
        Assert.Null(result.Disposition);
        Assert.Contains(result.Errors, error => error.Code == SimulationErrorCode.InvalidInput);
    }

    private static BankerInput ClassicSafeState() => new(
        ["A", "B", "C"],
        [3, 3, 2],
        [
            new BankerProcessInput("P0", [0, 1, 0], [7, 5, 3]),
            new BankerProcessInput("P1", [2, 0, 0], [3, 2, 2]),
            new BankerProcessInput("P2", [3, 0, 2], [9, 0, 2]),
            new BankerProcessInput("P3", [2, 1, 1], [2, 2, 2]),
            new BankerProcessInput("P4", [0, 0, 2], [4, 3, 3])
        ]);

    private static BankerInput TwoResourceState(IReadOnlyList<int> available) => new(
        ["A", "B"],
        available,
        [
            new BankerProcessInput("P0", [0, 0], [2, 1]),
            new BankerProcessInput("P1", [1, 0], [2, 1])
        ]);

    private static void RunToEnd(ISimulationSession<BankerSnapshot> session)
    {
        var guard = 0;
        while (session.CanStepForward && guard++ < 100)
        {
            var result = session.StepForward();
            Assert.True(result.Succeeded, result.Error?.Message);
        }

        Assert.False(session.CanStepForward);
    }

    private static void AssertSafeSequence(BankerInput input, BankerSnapshot snapshot)
    {
        var work = input.Available.ToArray();
        foreach (var processId in snapshot.SafeSequence)
        {
            var process = input.Processes.Single(item => item.Id == processId);
            var need = process.MaxDemand.Select((maximum, index) => maximum - process.Allocation[index]).ToArray();
            for (var index = 0; index < work.Length; index++)
            {
                Assert.True(need[index] <= work[index], $"{processId} must fit within current Work.");
                work[index] += process.Allocation[index];
            }
        }

        Assert.Equal(input.Processes.Count, snapshot.SafeSequence.Count);
        Assert.Equal(work, snapshot.Work);
    }
}
