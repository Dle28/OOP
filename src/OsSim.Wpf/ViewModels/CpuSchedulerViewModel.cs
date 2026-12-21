using System.Globalization;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;
using OsSim.Wpf.Playback;

namespace OsSim.Wpf.ViewModels;

public partial class CpuSchedulerViewModel : ObservableObject, ISimulationAreaViewModel
{
    private const int ProcessPaletteCount = 6;
    private readonly SimulationCatalog _catalog;
    private readonly CpuBenchmarkService _benchmarkService;
    [ObservableProperty]
    private bool isBenchmarkRunning;

    [ObservableProperty]
    private string benchmarkStatus = "Chưa chạy bộ benchmark.";

    [ObservableProperty]
    private string exportDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "OsSim", "Exports");

    [ObservableProperty]
    private string selectedBenchmarkPresetId = "small";

    [ObservableProperty]
    private string processInput = "P1, 0, 7, 2\nP2, 2, 4, 1\nP3, 4, 1, 0";

    [ObservableProperty]
    private CpuAlgorithm selectedAlgorithm = CpuAlgorithm.Fcfs;

    [ObservableProperty]
    private string timeQuantum = "2";

    [ObservableProperty]
    private string contextSwitchOverhead = "0.5";

    [ObservableProperty]
    private string statusText = "Nhập mỗi tiến trình theo dạng: mã, thời điểm đến, CPU burst, độ ưu tiên.";

    public CpuSchedulerViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        _benchmarkService = catalog.CreateCpuBenchmarkService();
        Playback = new PlaybackController<CpuSimulationSnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        CreateSimulation();
    }

    public PlaybackController<CpuSimulationSnapshot> Playback { get; }

    public SimulationArea Area => SimulationArea.Cpu;

    public IReadOnlyList<SelectionOption<CpuAlgorithm>> Algorithms { get; } =
    [
        new(CpuAlgorithm.Fcfs, "FCFS"),
        new(CpuAlgorithm.Sjf, "SJF (không ngắt)"),
        new(CpuAlgorithm.Srtf, "SRTF (có ngắt)"),
        new(CpuAlgorithm.Priority, "Ưu tiên (không ngắt)"),
        new(CpuAlgorithm.PreemptivePriority, "Ưu tiên (có ngắt)"),
        new(CpuAlgorithm.RoundRobin, "Round Robin")
    ];

    public CpuSimulationSnapshot? Snapshot => Playback.CurrentSnapshot;

    public bool IsTimeQuantumEnabled => SelectedAlgorithm == CpuAlgorithm.RoundRobin;

    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());

    public ObservableCollection<CpuProcessVisual> ProcessStates { get; } = [];
    public IReadOnlyList<CpuBenchmarkPreset> BenchmarkPresets => _benchmarkService.Presets;

    public ObservableCollection<CpuBenchmarkResult> BenchmarkResults { get; } = [];

    public bool CanRunBenchmark => !IsBenchmarkRunning;

    public IReadOnlyList<CpuBenchmarkResult> SelectedPresetResults => BenchmarkResults
        .Where(result => result.PresetId == SelectedBenchmarkPresetId)
        .ToArray();

    public IReadOnlyList<CpuProcessVisual> ReadyQueue => ProcessStates
        .Where(process => process.QueuePosition > 0)
        .OrderBy(process => process.QueuePosition)
        .ToArray();

    public string ReadyQueueStatus => Snapshot is null
        ? "Chưa tạo mô phỏng."
        : Snapshot.ReadyQueue.Count == 0 ? "Không có tiến trình chờ." : string.Empty;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var metrics = Snapshot?.Metrics;
            if (metrics is null)
            {
                return Snapshot is null
                    ? Array.Empty<MetricCardVisual>()
                    : [new MetricCardVisual("CHUYỂN NGỮ CẢNH", Snapshot.ContextSwitchCount.ToString(),
                        $"overhead {Snapshot.ContextSwitchTime:F1} đơn vị", MetricTone.Warning)];
            }

            return
            [
                new MetricCardVisual("THỜI GIAN CHỜ TB", metrics.AverageWaitingTime.ToString("F2"),
                    "đơn vị thời gian", MetricTone.Primary),
                new MetricCardVisual("MỨC SỬ DỤNG CPU", $"{metrics.CpuUtilizationPercent:F1}%",
                    "trên tổng thời gian mô phỏng", MetricTone.Success),
                new MetricCardVisual("LƯỢT CHUYỂN NGỮ CẢNH", Snapshot!.ContextSwitchCount.ToString(),
                    $"overhead {Snapshot.ContextSwitchTime:F1} đơn vị", MetricTone.Warning)
            ];
        }
    }

    public string RunningProcessStatus => Snapshot?.DispatchingProcessId is { } dispatchingProcessId
        ? $"Chuyển ngữ cảnh tới {dispatchingProcessId} · thời điểm {Snapshot.Time:F1}"
        : Snapshot?.RunningProcessId is { } processId
            ? $"CPU đang chạy {processId} · thời điểm {Snapshot.Time:F1}"
            : Snapshot is null ? "CPU sẵn sàng" : $"CPU rỗi · thời điểm {Snapshot.Time:F1}";

    public long CpuPulseVersion => Snapshot is null || (Snapshot.RunningProcessId is null && Snapshot.DispatchingProcessId is null)
        ? -1
        : decimal.ToInt64(Snapshot.Time * 1_000m);

    public IReadOnlyList<GanttSegmentVisual> GanttSegments
    {
        get
        {
            if (Snapshot is null) return Array.Empty<GanttSegmentVisual>();
            return Snapshot.GanttSegments.TakeLast(64)
                .Select(segment =>
                {
                    var active = segment.IsContextSwitch
                        ? segment.End == Snapshot.Time && Snapshot.DispatchingProcessId is not null
                        : !segment.IsIdle && segment.ProcessId == Snapshot.RunningProcessId && segment.End == Snapshot.Time;
                    return new GanttSegmentVisual(
                        segment.Start,
                        segment.End,
                        segment.IsContextSwitch ? "CS"
                            : segment.IsIdle ? "Rỗi" : segment.ProcessId!,
                        Math.Clamp((double)segment.Duration * 44d,
                            segment.IsContextSwitch ? 32d : 42d, 360d),
                        segment.IsIdle,
                        segment.IsContextSwitch,
                        segment.ProcessId is null ? -1 : GetProcessPaletteIndex(Snapshot, segment.ProcessId),
                        segment.End == Snapshot.Time,
                        active ? decimal.ToInt64(Snapshot.Time * 1_000m) : -1);
                })
                .ToArray();
        }
    }

    public string GanttCaption => Snapshot is null
        ? "Các đoạn thực thi sẽ hiện ra sau khi tạo mô phỏng."
        : Snapshot.GanttSegments.Count > 64
            ? $"64 đoạn gần nhất · màu theo PID · bấm đoạn để tua; tổng {Snapshot.GanttSegments.Count}. CS màu cam, CPU rỗi màu xám."
            : "Màu theo PID · bấm đoạn để tua đến cuối khoảng; CS màu cam, CPU rỗi màu xám.";

    public IReadOnlyList<CpuProcessMetrics> ProcessMetrics => Snapshot?.Metrics?.Processes ?? Array.Empty<CpuProcessMetrics>();

    public IReadOnlyList<OsSim.Domain.Simulation.SimulationEvent> Events =>
        Snapshot?.Events.Reverse().ToArray() ?? Array.Empty<OsSim.Domain.Simulation.SimulationEvent>();

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryParseInput(out var processes, out var parseError))
        {
            StatusText = parseError!.Message;
            return;
        }

        var quantum = 1L;
        if (IsTimeQuantumEnabled &&
            !long.TryParse(TimeQuantum, NumberStyles.Integer, CultureInfo.InvariantCulture, out quantum))
        {
            StatusText = InvalidInput("Quantum phải là số nguyên.").Message;
            return;
        }

        if (!decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var overhead))
        {
            StatusText = InvalidInput("Chi phí chuyển ngữ cảnh phải là số không âm; dùng dấu chấm cho phần thập phân.").Message;
            return;
        }

        var result = _catalog.CreateCpuSession(new CpuSchedulingInput(
            processes!, SelectedAlgorithm, quantum, ContextSwitchOverhead: overhead));
        if (!result.Succeeded)
        {
            StatusText = string.Join(Environment.NewLine, result.Errors.Select(error => error.Message));
            return;
        }

        Playback.Attach(result.Session!);
        RefreshProcessStates();
        var algorithmLabel = Algorithms.Single(option => option.Value == SelectedAlgorithm).Label;
        StatusText = $"Đã tạo mô phỏng {algorithmLabel} với {processes!.Count} tiến trình.";
        NotifySnapshotProperties();
    }

    [RelayCommand(CanExecute = nameof(CanRunBenchmark))]
    private async Task RunBenchmarkAsync()
    {
        IsBenchmarkRunning = true;
        BenchmarkStatus = "Đang so sánh 6 policy trên 6 preset xác định. Tác vụ chạy nền.";
        try
        {
            var report = await _benchmarkService.RunAllPresetsAsync();
            BenchmarkResults.Clear();
            foreach (var result in report.Results)
            {
                BenchmarkResults.Add(result);
            }

            BenchmarkStatus = $"Hoàn tất {report.Results.Count} lượt chạy trên {BenchmarkPresets.Count} cỡ kịch bản.";
            OnPropertyChanged(nameof(SelectedPresetResults));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            BenchmarkStatus = $"Benchmark thất bại: {exception.Message}";
        }
        finally
        {
            IsBenchmarkRunning = false;
        }
    }

    [RelayCommand]
    private async Task ExportBenchmarkCsvAsync() => await ExportBenchmarkAsync(asJson: false);

    [RelayCommand]
    private async Task ExportBenchmarkJsonAsync() => await ExportBenchmarkAsync(asJson: true);

    private async Task ExportBenchmarkAsync(bool asJson)
    {
        if (BenchmarkResults.Count == 0)
        {
            BenchmarkStatus = "Chạy benchmark trước khi xuất kết quả.";
            return;
        }

        try
        {
            var directory = Environment.ExpandEnvironmentVariables(ExportDirectory.Trim());
            if (string.IsNullOrWhiteSpace(directory))
            {
                BenchmarkStatus = "Hãy nhập thư mục xuất dữ liệu.";
                return;
            }

            Directory.CreateDirectory(directory);
            var extension = asJson ? "json" : "csv";
            var fileName = $"cpu-benchmark-{DateTime.Now:yyyyMMdd-HHmmss}.{extension}";
            var path = Path.Combine(directory, fileName);
            var results = BenchmarkResults.ToArray();
            var content = asJson
                ? CpuBenchmarkService.ToJson(new CpuBenchmarkReport(DateTimeOffset.UtcNow, Array.AsReadOnly(results)))
                : CpuBenchmarkService.ToCsv(results);
            await File.WriteAllTextAsync(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            BenchmarkStatus = $"Đã xuất {results.Length} kết quả: {path}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            BenchmarkStatus = $"Không thể xuất dữ liệu: {exception.Message}";
        }
    }

    partial void OnIsBenchmarkRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunBenchmark));
        RunBenchmarkCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedBenchmarkPresetIdChanged(string value) =>
        OnPropertyChanged(nameof(SelectedPresetResults));

    [RelayCommand]
    private void LoadPreset(string preset)
    {
        switch (preset)
        {
            case "basic":
                SelectedAlgorithm = CpuAlgorithm.Fcfs;
                ProcessInput = "P1, 0, 7, 2\nP2, 2, 4, 1\nP3, 4, 1, 0";
                TimeQuantum = "2";
                ContextSwitchOverhead = "0.5";
                break;
            case "idle":
                SelectedAlgorithm = CpuAlgorithm.Fcfs;
                ProcessInput = "P1, 0, 3, 1\nP2, 7, 2, 0";
                TimeQuantum = "2";
                ContextSwitchOverhead = "0.5";
                break;
            case "round-robin":
                SelectedAlgorithm = CpuAlgorithm.RoundRobin;
                ProcessInput = "P1, 0, 5, 1\nP2, 0, 3, 2\nP3, 1, 4, 0";
                TimeQuantum = "2";
                ContextSwitchOverhead = "0.5";
                break;
            default:
                return;
        }

        CreateSimulation();
    }

    [RelayCommand]
    private void SeekGanttSegment(GanttSegmentVisual segment)
    {
        Playback.SeekToValue(snapshot => snapshot.Time, segment.End);
    }

    private bool TryParseInput(out IReadOnlyList<CpuProcessInput>? processes, out SimulationError? error)
    {
        var parsed = new List<CpuProcessInput>();
        var lines = ProcessInput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var index = 0; index < lines.Length; index++)
        {
            var fields = lines[index].Split(',', StringSplitOptions.TrimEntries);
            if (fields.Length is < 3 or > 4 ||
                !long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var arrival) ||
                !long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var burst))
            {
                processes = null;
                error = InvalidInput($"Dòng {index + 1} phải có dạng: mã, thời điểm đến, CPU burst, độ ưu tiên tùy chọn.");
                return false;
            }

            var priority = 0;
            if (fields.Length == 4 &&
                !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out priority))
            {
                processes = null;
                error = InvalidInput($"Dòng {index + 1} có độ ưu tiên không hợp lệ.");
                return false;
            }

            parsed.Add(new CpuProcessInput(fields[0], arrival, burst, priority));
        }

        processes = parsed;
        error = null;
        return true;
    }

    private void OnSnapshotUpdated()
    {
        RefreshProcessStates();
        NotifySnapshotProperties();
    }

    private void RefreshProcessStates()
    {
        var snapshot = Snapshot;
        var queuePositions = snapshot?.ReadyQueue
            .Select((id, index) => (id, position: index + 1))
            .ToDictionary(item => item.id, item => item.position, StringComparer.Ordinal)
            ?? new Dictionary<string, int>(StringComparer.Ordinal);
        var next = snapshot?.Processes
            .Select(process => new CpuProcessVisual(
                process.Id,
                ProcessStateLabel(process.State),
                process.RemainingTime,
                process.Priority,
                process.BurstTime == 0 ? 0 : 100d * (process.BurstTime - process.RemainingTime) / process.BurstTime,
                process.State == CpuProcessState.Running,
                process.State is CpuProcessState.Running or CpuProcessState.ContextSwitching
                    ? decimal.ToInt64(snapshot!.Time * 1_000m)
                    : -1,
                process.InputOrder % ProcessPaletteCount,
                queuePositions.GetValueOrDefault(process.Id)))
            .ToArray() ?? Array.Empty<CpuProcessVisual>();

        if (!ProcessStates.Select(process => process.Id).SequenceEqual(next.Select(process => process.Id), StringComparer.Ordinal))
        {
            ProcessStates.Clear();
            foreach (var process in next)
            {
                ProcessStates.Add(process);
            }

            return;
        }

        for (var index = 0; index < next.Length; index++)
        {
            ProcessStates[index].Update(next[index]);
        }
    }

    private void NotifySnapshotProperties()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(ReadyQueue));
        OnPropertyChanged(nameof(ReadyQueueStatus));
        OnPropertyChanged(nameof(SelectedPresetResults));
        OnPropertyChanged(nameof(IsTimeQuantumEnabled));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(RunningProcessStatus));
        OnPropertyChanged(nameof(CpuPulseVersion));
        OnPropertyChanged(nameof(GanttSegments));
        OnPropertyChanged(nameof(GanttCaption));
        OnPropertyChanged(nameof(ProcessMetrics));
        OnPropertyChanged(nameof(Events));
    }

    partial void OnSelectedAlgorithmChanged(CpuAlgorithm value) =>
        OnPropertyChanged(nameof(IsTimeQuantumEnabled));

    private static string ProcessStateLabel(CpuProcessState state) => state switch
    {
        CpuProcessState.New => "Chưa đến",
        CpuProcessState.Ready => "Sẵn sàng",
        CpuProcessState.ContextSwitching => "Đang chuyển ngữ cảnh",
        CpuProcessState.Running => "Đang chạy",
        CpuProcessState.Terminated => "Hoàn tất",
        _ => state.ToString()
    };

    private static int GetProcessPaletteIndex(CpuSimulationSnapshot snapshot, string processId) =>
        (snapshot.Processes.FirstOrDefault(process =>
            StringComparer.Ordinal.Equals(process.Id, processId))?.InputOrder ?? 0) % ProcessPaletteCount;

    private static SimulationError InvalidInput(string message) => new(SimulationErrorCode.InvalidInput, message);
}

public sealed partial class CpuProcessVisual : ObservableObject
{
    public CpuProcessVisual(
        string id,
        string stateLabel,
        long remainingTime,
        int priority,
        double progressPercent,
        bool isRunning,
        long pulseVersion,
        int paletteIndex,
        int queuePosition)
    {
        this.id = id;
        this.stateLabel = stateLabel;
        this.remainingTime = remainingTime;
        this.priority = priority;
        this.progressPercent = progressPercent;
        this.isRunning = isRunning;
        this.pulseVersion = pulseVersion;
        this.paletteIndex = paletteIndex;
        this.queuePosition = queuePosition;
    }

    [ObservableProperty]
    private string id;

    [ObservableProperty]
    private string stateLabel;

    [ObservableProperty]
    private long remainingTime;

    [ObservableProperty]
    private int priority;

    [ObservableProperty]
    private double progressPercent;

    [ObservableProperty]
    private bool isRunning;

    [ObservableProperty]
    private long pulseVersion;

    [ObservableProperty]
    private int paletteIndex;

    [ObservableProperty]
    private int queuePosition;

    public string RemainingLabel => $"CPU còn lại: {RemainingTime}";

    public void Update(CpuProcessVisual next)
    {
        Id = next.Id;
        StateLabel = next.StateLabel;
        RemainingTime = next.RemainingTime;
        Priority = next.Priority;
        ProgressPercent = next.ProgressPercent;
        IsRunning = next.IsRunning;
        PulseVersion = next.PulseVersion;
        PaletteIndex = next.PaletteIndex;
        QueuePosition = next.QueuePosition;
    }

    partial void OnRemainingTimeChanged(long value) => OnPropertyChanged(nameof(RemainingLabel));
}

public sealed record GanttSegmentVisual(
    decimal Start,
    decimal End,
    string Label,
    double Width,
    bool IsIdle,
    bool IsContextSwitch,
    int PaletteIndex,
    bool IsAtCursor,
    long PulseVersion)
{
    public string Details
    {
        get
        {
            var start = Start.ToString("0.##", CultureInfo.InvariantCulture);
            var end = End.ToString("0.##", CultureInfo.InvariantCulture);
            var duration = (End - Start).ToString("0.##", CultureInfo.InvariantCulture);
            var subject = IsIdle ? "CPU rỗi" : IsContextSwitch ? "Chuyển ngữ cảnh" : $"Tiến trình {Label}";
            return $"{subject} · [{start}, {end}) · {duration} đơn vị. Bấm để tua đến {end}.";
        }
    }
}
