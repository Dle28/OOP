using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Threading;
using OsSim.Domain.Simulation;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia.Playback;

public sealed class AvaloniaPlaybackController : INotifyPropertyChanged, IDisposable
{
    private readonly DispatcherTimer _timer = new();
    private ISimulationSessionHandle? _session;
    private Func<bool, SimulationCommand?>? _commandFactory;
    private int _intervalMilliseconds = 900;
    private bool _isPlaying;
    private string _status = "Chạy mô phỏng để bắt đầu.";

    public AvaloniaPlaybackController()
    {
        _timer.Interval = TimeSpan.FromMilliseconds(_intervalMilliseconds);
        _timer.Tick += OnTimerTick;
        PlayCommand = new RelayCommand(Play, () => CanStepForward && !IsPlaying);
        PauseCommand = new RelayCommand(Pause, () => IsPlaying);
        StepForwardCommand = new RelayCommand(() => StepForward(automatic: false), () => CanStepForward && !IsPlaying);
        StepBackwardCommand = new RelayCommand(StepBackward, () => CanStepBackward && !IsPlaying);
        ResetCommand = new RelayCommand(Reset, () => _session is not null && !IsPlaying);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<string> OutputLines { get; } = [];

    public ICommand PlayCommand { get; }

    public ICommand PauseCommand { get; }

    public ICommand StepForwardCommand { get; }

    public ICommand StepBackwardCommand { get; }

    public ICommand ResetCommand { get; }

    public bool IsPlaying
    {
        get => _isPlaying;
        private set { if (Set(ref _isPlaying, value)) RefreshCommands(); }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public int IntervalMilliseconds
    {
        get => _intervalMilliseconds;
        set
        {
            var safe = Math.Clamp(value, 200, 5_000);
            if (Set(ref _intervalMilliseconds, safe))
            {
                _timer.Interval = TimeSpan.FromMilliseconds(safe);
            }
        }
    }

    public int StepPosition => _session?.StepPosition ?? 0;

    public object? Snapshot => _session?.Snapshot;
    public int TimelinePosition { get => StepPosition; set => Seek(value); }
    public bool HasTimeline => _session?.StepCount is > 0 && !IsPlaying;

    public int? StepCount => _session?.StepCount;

    public bool CanStepForward => _session?.CanStepForward ?? false;

    public bool CanStepBackward => _session?.CanStepBackward ?? false;

    public int TimelineMaximum => StepCount ?? Math.Max(1, StepPosition);

    public double PlaybackSpeed
    {
        get => 5_000d / IntervalMilliseconds;
        set => IntervalMilliseconds = (int)Math.Clamp(5_000d / Math.Clamp(value, 0.25, 5), 200, 5_000);
    }

    public string StatusMessage => Status;

    public void Seek(int target)
    {
        if (IsPlaying || _session is null) return;
        var destination = Math.Clamp(target, 0, StepCount ?? target);
        _session.Reset();
        while (_session.StepPosition < destination && _session.CanStepForward)
        {
            var result = _session.StepForward(_commandFactory?.Invoke(false));
            if (!result.Succeeded) { Status = result.Error?.Message ?? "Không thể chuyển tới bước yêu cầu."; break; }
        }
        Status = $"Đang ở bước {_session.StepPosition}.";
        RefreshState();
    }

    public string TimelineLabel => _session is null
        ? "Chưa có mô phỏng"
        : StepCount is int count ? $"Bước {StepPosition}/{count}" : $"Bước {StepPosition}";

    public void Attach<TSnapshot>(ISimulationSession<TSnapshot> session,
        Func<TSnapshot, IEnumerable<string>> projector,
        Func<bool, SimulationCommand?>? commandFactory = null)
        where TSnapshot : class
    {
        Pause();
        _session = new SessionHandle<TSnapshot>(session, projector);
        _commandFactory = commandFactory;
        RefreshSnapshot();
        Status = "Mô phỏng sẵn sàng.";
        RefreshState();
    }

    public void Play()
    {
        if (!CanStepForward || IsPlaying) return;
        IsPlaying = true;
        Status = "Đang phát.";
        _timer.Start();
        RefreshState();
    }

    public void Pause()
    {
        _timer.Stop();
        if (IsPlaying) IsPlaying = false;
        if (_session is not null) Status = "Đã tạm dừng.";
        RefreshState();
    }

    public void StepForward(bool automatic)
    {
        if (IsPlaying || _session is null || !_session.CanStepForward) return;
        var command = _commandFactory?.Invoke(automatic);
        var result = _session.StepForward(command);
        if (!result.Succeeded)
        {
            Status = result.Error?.Message ?? "Không thể tiến bước.";
        }
        else
        {
            Status = result.IsCompleted ? "Mô phỏng hoàn tất." : "Đã tiến một bước.";
        }

        RefreshState();
    }

    public void StepBackward()
    {
        if (IsPlaying || _session is null || !_session.CanStepBackward) return;
        var result = _session.StepBackward();
        Status = result.Succeeded ? "Đã lùi một bước." : result.Error?.Message ?? "Không thể lùi bước.";
        RefreshState();
    }

    public void Reset()
    {
        Pause();
        if (_session is null) return;
        var result = _session.Reset();
        Status = result.Succeeded ? "Đã đặt lại mô phỏng." : result.Error?.Message ?? "Không thể đặt lại.";
        RefreshState();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }

    private void OnTimerTick(object? sender, EventArgs args)
    {
        if (!CanStepForward)
        {
            Pause();
            Status = "Mô phỏng hoàn tất.";
            return;
        }

        var command = _commandFactory?.Invoke(true);
        var result = _session!.StepForward(command);
        if (!result.Succeeded || result.IsCompleted)
        {
            Pause();
            Status = result.Error?.Message ?? "Mô phỏng hoàn tất.";
        }

        RefreshState();
    }

    private void RefreshSnapshot()
    {
        OnPropertyChanged(nameof(StepPosition));
        OnPropertyChanged(nameof(TimelinePosition));
        OnPropertyChanged(nameof(HasTimeline));
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(StepCount));
        OnPropertyChanged(nameof(TimelineMaximum));
        OnPropertyChanged(nameof(PlaybackSpeed));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(TimelineLabel));
        OutputLines.Clear();
        if (_session is not null)
        {
            foreach (var line in _session.Project()) OutputLines.Add(line);
        }
    }

    private void RefreshState()
    {
        RefreshSnapshot();
        OnPropertyChanged(nameof(CanStepForward));
        OnPropertyChanged(nameof(CanStepBackward));
        OnPropertyChanged(nameof(TimelinePosition));
        OnPropertyChanged(nameof(HasTimeline));
        OnPropertyChanged(nameof(TimelineLabel));
        OnPropertyChanged(nameof(TimelineMaximum));
        OnPropertyChanged(nameof(PlaybackSpeed));
        OnPropertyChanged(nameof(StatusMessage));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        if (PlayCommand is RelayCommand play) play.NotifyCanExecuteChanged();
        if (PauseCommand is RelayCommand pause) pause.NotifyCanExecuteChanged();
        if (StepForwardCommand is RelayCommand forward) forward.NotifyCanExecuteChanged();
        if (StepBackwardCommand is RelayCommand back) back.NotifyCanExecuteChanged();
        if (ResetCommand is RelayCommand reset) reset.NotifyCanExecuteChanged();
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private interface ISimulationSessionHandle
    {
        int? StepCount { get; }
        int StepPosition { get; }
        bool CanStepForward { get; }
        bool CanStepBackward { get; }
        object? Snapshot { get; }
        IEnumerable<string> Project();
        SimulationStepResult<object> StepForward(SimulationCommand? command);
        SimulationStepResult<object> StepBackward();
        SimulationStepResult<object> Reset();
    }

    private sealed class SessionHandle<TSnapshot>(ISimulationSession<TSnapshot> session,
        Func<TSnapshot, IEnumerable<string>> projector)
        : ISimulationSessionHandle where TSnapshot : class
    {
        public int StepPosition => session.StepPosition;
        public int? StepCount => session.StepCount;
        public bool CanStepForward => session.CanStepForward;
        public bool CanStepBackward => session.CanStepBackward;
        public object Snapshot => session.CurrentSnapshot;
        public IEnumerable<string> Project() => projector(session.CurrentSnapshot);

        public SimulationStepResult<object> StepForward(SimulationCommand? command) => Box(session.StepForward(command));
        public SimulationStepResult<object> StepBackward() => Box(session.StepBackward());
        public SimulationStepResult<object> Reset() => Box(session.Reset());

        private static SimulationStepResult<object> Box(SimulationStepResult<TSnapshot> result) =>
            new(result.Succeeded, result.IsCompleted, result.Snapshot, result.Event, result.Error);
    }
}
