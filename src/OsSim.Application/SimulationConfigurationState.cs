using System.Text.Json;

namespace OsSim.Application;

public enum SimulationConfigurationStatus
{
    NotCreated,
    Dirty,
    Applying,
    Applied,
    Error
}

public sealed record SimulationConfigurationApplyTicket<T>(long Revision, T Configuration) where T : class;

public static class SimulationConfigurationText
{
    public static string Label(SimulationConfigurationStatus status) => status switch
    {
        SimulationConfigurationStatus.Dirty => "Chưa áp dụng",
        SimulationConfigurationStatus.Applying => "Đang áp dụng",
        SimulationConfigurationStatus.Applied => "Đã áp dụng",
        SimulationConfigurationStatus.Error => "Áp dụng thất bại",
        _ => "Chưa tạo"
    };

    public static string Color(SimulationConfigurationStatus status) => status switch
    {
        SimulationConfigurationStatus.Dirty => "#D97706",
        SimulationConfigurationStatus.Applying => "#2563EB",
        SimulationConfigurationStatus.Applied => "#059669",
        SimulationConfigurationStatus.Error => "#DC2626",
        _ => "#64748B"
    };

    public static string Warning(SimulationConfigurationStatus status, string? error = null) => status switch
    {
        SimulationConfigurationStatus.Dirty => "Kết quả hiện tại vẫn sử dụng cấu hình trước đó.",
        SimulationConfigurationStatus.Error => error ?? "Cấu hình hiện tại không hợp lệ.",
        _ => string.Empty
    };

    public static string Differences<T>(T? applied, T? draft)
    {
        if (applied is null || draft is null) return string.Empty;
        using var left = JsonDocument.Parse(JsonSerializer.Serialize(applied));
        using var right = JsonDocument.Parse(JsonSerializer.Serialize(draft));
        if (left.RootElement.ValueKind != JsonValueKind.Object || right.RootElement.ValueKind != JsonValueKind.Object) return string.Empty;
        var names = left.RootElement.EnumerateObject().Select(property => property.Name)
            .Union(right.RootElement.EnumerateObject().Select(property => property.Name), StringComparer.Ordinal);
        var changed = names.Where(name =>
        {
            var hasLeft = left.RootElement.TryGetProperty(name, out var a);
            var hasRight = right.RootElement.TryGetProperty(name, out var b);
            return hasLeft != hasRight || hasLeft && a.GetRawText() != b.GetRawText();
        }).ToArray();
        return changed.Length == 0 ? string.Empty : "Thay đổi: " + string.Join(", ", changed);
    }
}

/// <summary>Tracks draft versus the configuration of the currently applied simulation session.</summary>
public sealed class SimulationConfigurationState<T>(Func<T, T, bool> equals) where T : class
{
    private long _revision;

    public SimulationConfigurationStatus Status { get; private set; } = SimulationConfigurationStatus.NotCreated;
    public T? Draft { get; private set; }
    public T? Applied { get; private set; }
    public string? Error { get; private set; }
    public long Revision => _revision;

    public void ObserveDraft(T configuration)
    {
        if (Draft is not null && equals(Draft, configuration) && Status != SimulationConfigurationStatus.Error) return;
        Draft = configuration;
        _revision++;
        Error = null;
        Status = Applied is null
            ? SimulationConfigurationStatus.NotCreated
            : equals(Applied, configuration) ? SimulationConfigurationStatus.Applied : SimulationConfigurationStatus.Dirty;
    }

    public void ObserveInvalidDraft()
    {
        _revision++;
        Error = "Cấu hình hiện tại không hợp lệ.";
        Status = SimulationConfigurationStatus.Error;
    }

    public void FailDraft(string error)
    {
        _revision++;
        Error = error;
        Status = SimulationConfigurationStatus.Error;
    }

    public SimulationConfigurationApplyTicket<T> BeginApply(T configuration)
    {
        ObserveDraft(configuration);
        Status = SimulationConfigurationStatus.Applying;
        Error = null;
        return new(_revision, configuration);
    }

    public void CompleteApply(SimulationConfigurationApplyTicket<T> ticket, T appliedConfiguration)
    {
        Applied = appliedConfiguration;
        Error = null;
        Status = Draft is not null && equals(Draft, appliedConfiguration)
            ? SimulationConfigurationStatus.Applied
            : SimulationConfigurationStatus.Dirty;
    }

    public void FailApply(SimulationConfigurationApplyTicket<T> ticket, string error)
    {
        if (ticket.Revision != _revision)
        {
            Error = null;
            Status = Applied is null
                ? SimulationConfigurationStatus.NotCreated
                : Draft is not null && equals(Applied, Draft)
                    ? SimulationConfigurationStatus.Applied
                    : SimulationConfigurationStatus.Dirty;
            return;
        }

        Error = error;
        Status = SimulationConfigurationStatus.Error;
    }
}

public sealed class SimulationConfigurationPresenter<T>(Func<T, T, bool> equals, Func<T, string> summarize) where T : class
{
    private readonly SimulationConfigurationState<T> _state = new(equals);
    public event EventHandler? Changed;
    public SimulationConfigurationStatus Status => _state.Status;
    public string StatusLabel => SimulationConfigurationText.Label(Status);
    public string StatusColor => SimulationConfigurationText.Color(Status);
    public string WarningText => SimulationConfigurationText.Warning(Status, _state.Error);
    public string AppliedSummary => _state.Applied is null ? "Chưa có cấu hình được áp dụng." : summarize(_state.Applied);
    public string ChangesSummary => _state.Status == SimulationConfigurationStatus.Dirty && _state.Draft is not null
        ? SimulationConfigurationText.Differences(_state.Applied, _state.Draft) : string.Empty;
    public string? Error => _state.Error;

    public void ObserveDraft(T configuration) { _state.ObserveDraft(configuration); Changed?.Invoke(this, EventArgs.Empty); }
    public void ObserveInvalidDraft() { _state.ObserveInvalidDraft(); Changed?.Invoke(this, EventArgs.Empty); }
    public void FailDraft(string error) { _state.FailDraft(error); Changed?.Invoke(this, EventArgs.Empty); }
    public SimulationConfigurationApplyTicket<T> BeginApply(T configuration)
    {
        var ticket = _state.BeginApply(configuration);
        Changed?.Invoke(this, EventArgs.Empty);
        return ticket;
    }
    public void CompleteApply(SimulationConfigurationApplyTicket<T> ticket, T configuration)
    { _state.CompleteApply(ticket, configuration); Changed?.Invoke(this, EventArgs.Empty); }
    public void FailApply(SimulationConfigurationApplyTicket<T> ticket, string error)
    { _state.FailApply(ticket, error); Changed?.Invoke(this, EventArgs.Empty); }
}
