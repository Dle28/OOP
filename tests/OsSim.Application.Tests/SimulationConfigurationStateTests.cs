using OsSim.Application;

namespace OsSim.Application.Tests;

public sealed class SimulationConfigurationStateTests
{
    private sealed record TestConfiguration(int Value);
    private static SimulationConfigurationState<TestConfiguration> Create() => new((left, right) => left == right);

    [Fact]
    public void Tracks_not_created_dirty_revert_applying_and_applied()
    {
        var state = Create();
        Assert.Equal(SimulationConfigurationStatus.NotCreated, state.Status);
        var one = new TestConfiguration(1);
        var two = new TestConfiguration(2);
        state.ObserveDraft(one);
        Assert.Equal(SimulationConfigurationStatus.NotCreated, state.Status);
        var ticket = state.BeginApply(one);
        Assert.Equal(SimulationConfigurationStatus.Applying, state.Status);
        state.CompleteApply(ticket, one);
        Assert.Equal(SimulationConfigurationStatus.Applied, state.Status);
        state.ObserveDraft(two);
        Assert.Equal(SimulationConfigurationStatus.Dirty, state.Status);
        state.ObserveDraft(one);
        Assert.Equal(SimulationConfigurationStatus.Applied, state.Status);
    }

    [Fact]
    public void Invalid_apply_sets_error_and_keeps_last_applied_configuration()
    {
        var state = Create();
        var ten = new TestConfiguration(10);
        var zero = new TestConfiguration(0);
        var initial = state.BeginApply(ten);
        state.CompleteApply(initial, ten);
        state.ObserveDraft(zero);
        var failed = state.BeginApply(zero);
        state.FailApply(failed, "invalid");
        Assert.Equal(SimulationConfigurationStatus.Error, state.Status);
        Assert.Equal(ten, state.Applied);
        Assert.Equal("invalid", state.Error);
    }

    [Fact]
    public void Invalid_draft_sets_error_until_the_draft_is_corrected()
    {
        var state = Create();
        var applied = new TestConfiguration(1);
        var ticket = state.BeginApply(applied);
        state.CompleteApply(ticket, applied);
        state.FailDraft("Quantum phải là số nguyên dương.");
        Assert.Equal(SimulationConfigurationStatus.Error, state.Status);
        Assert.Equal("Quantum phải là số nguyên dương.", state.Error);
        Assert.Equal("Quantum phải là số nguyên dương.", SimulationConfigurationText.Warning(state.Status, state.Error));
        state.ObserveDraft(applied);
        Assert.Equal(SimulationConfigurationStatus.Applied, state.Status);
        Assert.Null(state.Error);
    }

    [Fact]
    public void Async_completion_does_not_mark_newer_draft_as_applied()
    {
        var state = Create();
        var one = new TestConfiguration(1);
        var two = new TestConfiguration(2);
        var three = new TestConfiguration(3);
        var initial = state.BeginApply(one);
        state.CompleteApply(initial, one);
        var ticket = state.BeginApply(two);
        state.ObserveDraft(three);
        state.CompleteApply(ticket, two);
        Assert.Equal(SimulationConfigurationStatus.Dirty, state.Status);
        Assert.Equal(two, state.Applied);
        Assert.Equal(three, state.Draft);
    }

    [Fact]
    public void Failed_async_attempt_returns_to_dirty_if_draft_changed_mid_operation()
    {
        var state = Create();
        var one = new TestConfiguration(1);
        var two = new TestConfiguration(2);
        var three = new TestConfiguration(3);
        var initial = state.BeginApply(one);
        state.CompleteApply(initial, one);
        var ticket = state.BeginApply(two);
        state.ObserveDraft(three);
        state.FailApply(ticket, "failed old input");
        Assert.Equal(SimulationConfigurationStatus.Dirty, state.Status);
        Assert.Null(state.Error);
    }

    [Fact]
    public void Async_completion_recognizes_a_draft_that_was_reverted_to_the_applied_configuration()
    {
        var state = Create();
        var one = new TestConfiguration(1);
        var two = new TestConfiguration(2);
        var three = new TestConfiguration(3);
        var initial = state.BeginApply(one);
        state.CompleteApply(initial, one);
        var ticket = state.BeginApply(two);
        state.ObserveDraft(three);
        state.ObserveDraft(two);
        state.CompleteApply(ticket, two);
        Assert.Equal(SimulationConfigurationStatus.Applied, state.Status);
    }
}
