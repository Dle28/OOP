using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;
using OsSim.Wpf.Playback;
using OsSim.Wpf.Views;

namespace OsSim.Wpf.ViewModels;

public sealed partial class CpuProcessRowItem : ObservableObject
{
    [ObservableProperty] private string processId = "P1";
    [ObservableProperty] private long arrivalTime;
    [ObservableProperty] private long burstTime = 4;
    [ObservableProperty] private int priority;
    [ObservableProperty] private string ioSequence = string.Empty;

    public CpuProcessInput ToDomain(out SimulationError? error)
    {
        if (!string.IsNullOrWhiteSpace(IoSequence))
        {
            var tokens = IoSequence.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var seq = new List<long>();
            foreach (var tok in tokens)
            {
                if (!long.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val) || val <= 0)
                {
                    error = new SimulationError(SimulationErrorCode.InvalidInput,
                        $"Chuỗi I/O của '{ProcessId}' chứa giá trị không hợp lệ: '{tok}'.");
                    return new CpuProcessInput(ProcessId, ArrivalTime, BurstTime, Priority);
                }
                seq.Add(val);
            }

            if (seq.Count % 2 == 0)
            {
                error = new SimulationError(SimulationErrorCode.InvalidInput,
                    $"Chuỗi burst của '{ProcessId}' phải có số lẻ phần tử (CPU, I/O, CPU…).");
                return new CpuProcessInput(ProcessId, ArrivalTime, BurstTime, Priority);
            }

            long cpuTotal = 0;
            for (var i = 0; i < seq.Count; i += 2) cpuTotal += seq[i];
            error = null;
            return new CpuProcessInput(ProcessId, ArrivalTime, cpuTotal, Priority) { BurstSequence = seq };
        }

        error = null;
        return new CpuProcessInput(ProcessId, ArrivalTime, BurstTime, Priority);
    }

    public static CpuProcessRowItem FromDomain(CpuProcessInput p) => new()
    {
        ProcessId = p.Id,
        ArrivalTime = p.ArrivalTime,
        BurstTime = p.BurstTime,
        Priority = p.Priority,
        IoSequence = p.BurstSequence is { Count: > 1 } bs
            ? string.Join(", ", bs)
            : string.Empty
    };
}

public partial class CpuSchedulerViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private const int ProcessPaletteCount = 6;
    private readonly SimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<CpuSchedulingInput> _configuration;
    private QuizPromptVisual? _currentQuiz;
    private string? _lastQuizAnswer;
    private CpuSchedulingInput? _comparisonInput;

    [ObservableProperty] private CpuAlgorithm selectedAlgorithm = CpuAlgorithm.Fcfs;
    [ObservableProperty] private string timeQuantum = "2";
    [ObservableProperty] private string contextSwitchOverhead = "0.5";
    [ObservableProperty] private string agingInterval = "4";
    [ObservableProperty] private string mlfqQuantum0 = "2";
    [ObservableProperty] private string mlfqQuantum1 = "4";
    [ObservableProperty] private int randomSeed = 42;
    [ObservableProperty] private bool randomIncludeIo;
    [ObservableProperty] private CpuProcessRowItem? selectedProcessRow;
    [ObservableProperty] private CpuComparisonResult? comparisonResult;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc mở Thiết lập kịch bản để sửa bảng tiến trình.";

    public CpuSchedulerViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.Algorithm} · {input.Processes.Count} tiến trình · Q={input.TimeQuantum} · CS={input.ContextSwitchOverhead}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        Playback = new PlaybackController<CpuSimulationSnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        ProcessRows.CollectionChanged += OnProcessRowsChanged;
        LoadPresetItems(SimulationPresets.Cpu[0].Input);
        CreateSimulation();
    }

    public PlaybackController<CpuSimulationSnapshot> Playback { get; }
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Cpu;
    public string Title => "Lập lịch CPU";
    public string Subtitle => "Theo dõi lõi CPU, Ready Queue, I/O burst, MLFQ, Aging và Gantt có thước trục thời gian.";
    public string VirtualClockLabel => Snapshot is null ? "t = 0" : $"t = {Snapshot.Time:0.##}";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;

    public IReadOnlyList<PresetChoice<CpuPreset>> Presets { get; } = SimulationPresets.Cpu
        .Select(preset => new PresetChoice<CpuPreset>(preset.Key, preset.Label, preset.Description, preset)).ToArray();

    public IReadOnlyList<SelectionOption<CpuAlgorithm>> Algorithms { get; } =
    [
        new(CpuAlgorithm.Fcfs, "FCFS"),
        new(CpuAlgorithm.Sjf, "SJF (không ngắt)"),
        new(CpuAlgorithm.Srtf, "SRTF (có ngắt)"),
        new(CpuAlgorithm.Priority, "Ưu tiên (không ngắt)"),
        new(CpuAlgorithm.PreemptivePriority, "Ưu tiên (có ngắt)"),
        new(CpuAlgorithm.RoundRobin, "Round Robin"),
        new(CpuAlgorithm.Mlfq, "MLFQ (3 hàng đợi)"),
        new(CpuAlgorithm.AgingPriority, "Priority Aging")
    ];

    public ObservableCollection<CpuProcessRowItem> ProcessRows { get; } = [];
    public ObservableCollection<CpuProcessVisual> ProcessStates { get; } = [];

    public CpuSimulationSnapshot? Snapshot => Playback.CurrentSnapshot;
    public decimal CurrentTime => Snapshot?.Time ?? 0m;
    public bool IsTimeQuantumEnabled => SelectedAlgorithm == CpuAlgorithm.RoundRobin;
    public bool IsMlfqEnabled => SelectedAlgorithm == CpuAlgorithm.Mlfq;
    public bool IsAgingEnabled => SelectedAlgorithm == CpuAlgorithm.AgingPriority;

    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);

    public QuizPromptVisual? CurrentQuiz => _currentQuiz;

    public IReadOnlyList<CpuProcessVisual> ReadyQueue => ProcessStates
        .Where(process => process.QueuePosition > 0)
        .OrderBy(process => process.QueuePosition)
        .ToArray();

    public string ReadyQueueStatus => Snapshot is null
        ? "Chưa tạo mô phỏng."
        : Snapshot.ReadyQueue.Count == 0 ? "Không có tiến trình chờ." : $"{Snapshot.ReadyQueue.Count} đang chờ";

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var metrics = Snapshot?.Metrics;
            if (metrics is null)
            {
                return Snapshot is null
                    ? []
                    : [
                        new MetricCardVisual("CHUYỂN NGỮ CẢNH", Snapshot.ContextSwitchCount.ToString(),
                            $"overhead {Snapshot.ContextSwitchTime:0.##} đv", MetricTone.Warning),
                        new MetricCardVisual("ĐÃ HOÀN TẤT",
                            $"{Snapshot.Processes.Count(p => p.State == CpuProcessState.Terminated)} / {Snapshot.Processes.Count}",
                            "tiến trình", MetricTone.Primary)
                    ];
            }

            return
            [
                new MetricCardVisual("CHỜ TRUNG BÌNH", metrics.AverageWaitingTime.ToString("F2"),
                    "đơn vị thời gian", MetricTone.Primary),
                new MetricCardVisual("SỬ DỤNG CPU", $"{metrics.CpuUtilizationPercent:F1}%",
                    $"quay vòng TB {metrics.AverageTurnaroundTime:F2}", MetricTone.Success),
                new MetricCardVisual("CHUYỂN NGỮ CẢNH", Snapshot!.ContextSwitchCount.ToString(),
                    $"overhead {Snapshot.ContextSwitchTime:0.##} đv", MetricTone.Warning)
            ];
        }
    }

    public string RunningProcessStatus => Snapshot?.DispatchingProcessId is { } dispatchingProcessId
        ? $"Đang chuyển ngữ cảnh → {dispatchingProcessId}"
        : Snapshot?.RunningProcessId is { } processId
            ? $"Đang chạy {processId}"
            : Snapshot is null ? "CPU sẵn sàng" : "CPU rỗi / chờ I/O";

    public long CpuPulseVersion => Snapshot is null || (Snapshot.RunningProcessId is null && Snapshot.DispatchingProcessId is null)
        ? -1
        : decimal.ToInt64(Snapshot.Time * 1_000m);

    public IReadOnlyList<GanttSegmentVisual> GanttSegments
    {
        get
        {
            if (Snapshot is null) return [];
            return Snapshot.GanttSegments
                .Select(segment =>
                {
                    var active = segment.IsContextSwitch
                        ? segment.End == Snapshot.Time && Snapshot.DispatchingProcessId is not null
                        : !segment.IsIdle && !segment.IsIoWait && segment.ProcessId == Snapshot.RunningProcessId && segment.End == Snapshot.Time;
                    return new GanttSegmentVisual(
                        segment.Start,
                        segment.End,
                        segment.IsContextSwitch ? "CS"
                            : segment.IsIoWait ? "I/O"
                            : segment.IsIdle ? "Rỗi" : segment.ProcessId!,
                        Math.Clamp((double)segment.Duration * 44d, 32d, 360d),
                        segment.IsIdle,
                        segment.IsContextSwitch,
                        segment.ProcessId is null ? -1 : GetProcessPaletteIndex(Snapshot, segment.ProcessId),
                        segment.End == Snapshot.Time,
                        active ? decimal.ToInt64(Snapshot.Time * 1_000m) : -1,
                        segment.IsIoWait);
                })
                .ToArray();
        }
    }

    public IReadOnlyList<CpuProcessMetrics> ProcessMetrics => Snapshot?.Metrics?.Processes ?? [];

    public IReadOnlyList<SimulationEvent> Events =>
        Snapshot?.Events.Reverse().ToArray() ?? [];

    public IReadOnlyList<CpuAlgorithmComparisonRow> ComparisonRows => ComparisonResult?.Rows ?? [];
    public bool CanExportComparison => ComparisonResult is { Succeeded: true } && _comparisonInput is not null &&
        TryBuildInput(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_comparisonInput, current);

    public bool CanExportResult(string target) => target == "cpu" && Snapshot is not null && _comparisonInput is not null &&
        SimulationResultExportService.ConfigurationEquals(_comparisonInput, CurrentInput());

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target != "cpu")
        {
            error = "Không tìm thấy snapshot CPU để xuất.";
            return false;
        }
        if (!TryBuildInput(out var input, out var inputError))
        {
            error = inputError?.Message;
            return false;
        }
        if (Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_comparisonInput, input))
        {
            error = "Workload hoặc tham số đã đổi. Hãy tạo lại mô phỏng trước khi xuất.";
            return false;
        }
        data = new("cpu-scheduling", "CPU Scheduling", _comparisonInput!, Snapshot);
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;

    public void AnswerQuiz(string option)
    {
        if (_currentQuiz is null || _currentQuiz.IsAnswered) return;
        _lastQuizAnswer = option;
        var updatedOptions = _currentQuiz.Options.Select(o => o with
        {
            IsSelected = o.Key == option,
            IsRevealed = true
        }).ToArray();
        var correct = updatedOptions.FirstOrDefault(o => o.IsCorrect);
        var ok = correct?.Key == option;
        _currentQuiz = _currentQuiz with
        {
            Options = updatedOptions,
            IsAnswered = true,
            Feedback = ok ? $"Chính xác! Đáp án là {correct?.Label}." : $"Chưa đúng. Đáp án đúng là {correct?.Label}."
        };
        OnPropertyChanged(nameof(CurrentQuiz));
    }

    [RelayCommand]
    private void AddProcessRow()
    {
        var nextId = $"P{ProcessRows.Count + 1}";
        ProcessRows.Add(new CpuProcessRowItem { ProcessId = nextId, ArrivalTime = 0, BurstTime = 4, Priority = 1 });
    }

    [RelayCommand]
    private void RemoveProcessRow(CpuProcessRowItem? row)
    {
        var target = row ?? SelectedProcessRow;
        if (target is not null && ProcessRows.Count > 1)
        {
            ProcessRows.Remove(target);
        }
    }

    [RelayCommand]
    private void RandomizeProcesses()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var generated = WorkloadGenerator.GenerateCpuProcesses(RandomSeed, 5, RandomIncludeIo);
        ProcessRows.Clear();
        foreach (var p in generated)
        {
            ProcessRows.Add(CpuProcessRowItem.FromDomain(p));
        }

        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            StatusText = error!.Message;
            _configuration.FailDraft(error.Message);
            return;
        }

        var ticket = _configuration.BeginApply(input!);

        var result = _catalog.CreateCpuSession(input!);
        if (!result.Succeeded)
        {
            var message = string.Join(Environment.NewLine, result.Errors.Select(e => e.Message));
            StatusText = message;
            _configuration.FailApply(ticket, message);
            return;
        }
        var comparison = CpuComparisonService.CompareAll(
            _catalog, input!.Processes, input.TimeQuantum, input.ContextSwitchOverhead,
            input.AgingInterval, input.MlfqQuantum0, input.MlfqQuantum1);
        if (!comparison.Succeeded)
        {
            var message = string.Join(Environment.NewLine, comparison.Errors.Select(item => item.Message));
            StatusText = message;
            _configuration.FailApply(ticket, message);
            return;
        }

        Playback.Attach(result.Session!);
        RefreshProcessStates();
        ComparisonResult = comparison;
        _comparisonInput = CopyInput(input);
        _configuration.CompleteApply(ticket, _comparisonInput);
        PresetChoice<CpuPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, _comparisonInput));
        OnPropertyChanged(nameof(CanExportComparison));
        var algorithmLabel = Algorithms.Single(option => option.Value == SelectedAlgorithm).Label;
        StatusText = $"Đã tạo {algorithmLabel} ({input.Processes.Count} tiến trình).";
        BuildQuiz();
        NotifySnapshotProperties();
    }

    [RelayCommand]
    private void ExportComparisonCsv() => ExportComparisonText("CSV (*.csv)|*.csv", "cpu-comparison.csv",
        data => CpuComparisonExportService.ToCsv(data));

    [RelayCommand]
    private void ExportComparisonJson() => ExportComparisonText("JSON (*.json)|*.json", "cpu-comparison-result.json",
        data => CpuComparisonExportService.ToJson(data));

    [RelayCommand]
    private void ExportComparisonPng()
    {
        if (!TryGetComparisonExportData(out var data, out var error)) { StatusText = error!; return; }
        var dialog = new SaveFileDialog { FileName = "cpu-comparison-gantt.png", Filter = "PNG image (*.png)|*.png" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, CpuComparisonGantt.RenderPng(data!.Comparison));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) when (IsExpectedFileOrRenderFailure(ex))
        {
            StatusText = $"Không thể xuất PNG: {ex.Message}";
        }
    }

    private void ExportComparisonText(string filter, string fileName, Func<CpuComparisonExportData, string> serialize)
    {
        if (!TryGetComparisonExportData(out var data, out var error)) { StatusText = error!; return; }
        var dialog = new SaveFileDialog { FileName = fileName, Filter = filter };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, serialize(data!), new System.Text.UTF8Encoding(false));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) when (IsExpectedFileOrRenderFailure(ex))
        {
            StatusText = $"Không thể xuất file: {ex.Message}";
        }
    }

    private bool TryGetComparisonExportData(out CpuComparisonExportData? data, out string? error)
    {
        data = null;
        if (!TryBuildInput(out var currentInput, out var inputError)) { error = inputError?.Message; return false; }
        if (ComparisonResult is null || _comparisonInput is null)
        {
            error = "Hãy chạy lại so sánh CPU trước khi xuất.";
            return false;
        }
        if (!CpuComparisonExportService.ConfigurationEquals(_comparisonInput, currentInput))
        {
            InvalidateComparison();
            error = "Workload hoặc tham số đã đổi. Hãy chạy lại so sánh trước khi xuất.";
            return false;
        }

        data = new CpuComparisonExportData(_comparisonInput, ComparisonResult);
        error = CpuComparisonExportService.Validate(data);
        return error is null;
    }

    private void OnProcessRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (CpuProcessRowItem item in e.OldItems) item.PropertyChanged -= OnProcessRowPropertyChanged;
        if (e.NewItems is not null)
            foreach (CpuProcessRowItem item in e.NewItems) item.PropertyChanged += OnProcessRowPropertyChanged;
        InvalidateComparison();
    }

    private void OnProcessRowPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => InvalidateComparison();

    private void InvalidateComparison()
    {
        RefreshConfigurationState();
        OnPropertyChanged(nameof(ComparisonRows));
        OnPropertyChanged(nameof(CanExportResult));
        OnPropertyChanged(nameof(CanExportComparison));
    }

    private static CpuSchedulingInput CopyInput(CpuSchedulingInput input) => input with
    {
        Processes = Array.AsReadOnly(input.Processes.Select(process => process with
        {
            BurstSequence = process.BurstSequence is null ? null : Array.AsReadOnly(process.BurstSequence.ToArray())
        }).ToArray())
    };

    private static bool IsExpectedFileOrRenderFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;

    [RelayCommand]
    private void LoadPreset(string presetKey)
    {
        var preset = SimulationPresets.Cpu.FirstOrDefault(p => p.Key == presetKey);
        if (preset is null) return;
        LoadPresetItems(preset.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void SeekGanttSegment(GanttSegmentVisual segment)
    {
        Playback.SeekToValue(snapshot => snapshot.Time, segment.End);
    }

    [RelayCommand]
    private void ExportJson()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            StatusText = error!.Message;
            return;
        }

        var dialog = new SaveFileDialog { FileName = "cpu-scenario.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, ScenarioJsonFiles.SerializeCpu("CPU Scenario", input!));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
    }

    [RelayCommand]
    private void ImportJson()
    {
        var dialog = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        var parsed = ScenarioJsonFiles.ParseCpu(File.ReadAllText(dialog.FileName));
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được kịch bản JSON.";
            return;
        }

        LoadPresetItems(parsed.Input);
        CreateSimulation();
    }

    private void LoadPresetItems(CpuSchedulingInput input)
    {
        SelectedAlgorithm = input.Algorithm;
        TimeQuantum = input.TimeQuantum.ToString(CultureInfo.InvariantCulture);
        ContextSwitchOverhead = input.ContextSwitchOverhead.ToString(CultureInfo.InvariantCulture);
        AgingInterval = input.AgingInterval.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum0 = input.MlfqQuantum0.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum1 = input.MlfqQuantum1.ToString(CultureInfo.InvariantCulture);
        ProcessRows.Clear();
        foreach (var p in input.Processes)
        {
            ProcessRows.Add(CpuProcessRowItem.FromDomain(p));
        }
    }

    private bool TryBuildInput(out CpuSchedulingInput? input, out SimulationError? error)
    {
        var list = new List<CpuProcessInput>();
        foreach (var row in ProcessRows)
        {
            var item = row.ToDomain(out error);
            if (error is not null)
            {
                input = null;
                return false;
            }
            list.Add(item);
        }

        if (!long.TryParse(TimeQuantum, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantum) || quantum <= 0)
        { input = null; error = new SimulationError(SimulationErrorCode.InvalidInput, "Quantum phải là số nguyên dương."); return false; }
        if (!decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var overhead))
        {
            input = null;
            error = new SimulationError(SimulationErrorCode.InvalidInput, "Overhead phải là số không âm (dùng dấu chấm thập phân).");
            return false;
        }
        if (!long.TryParse(AgingInterval, NumberStyles.Integer, CultureInfo.InvariantCulture, out var aging) || aging <= 0)
        { input = null; error = new SimulationError(SimulationErrorCode.InvalidInput, "Chu kỳ Aging phải là số nguyên dương."); return false; }
        if (!long.TryParse(MlfqQuantum0, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q0) || q0 <= 0)
        { input = null; error = new SimulationError(SimulationErrorCode.InvalidInput, "MLFQ Q0 phải là số nguyên dương."); return false; }
        if (!long.TryParse(MlfqQuantum1, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q1) || q1 <= 0)
        { input = null; error = new SimulationError(SimulationErrorCode.InvalidInput, "MLFQ Q1 phải là số nguyên dương."); return false; }

        input = new CpuSchedulingInput(list, SelectedAlgorithm, quantum, overhead)
        {
            AgingInterval = aging,
            MlfqQuantum0 = q0,
            MlfqQuantum1 = q1
        };
        error = null;
        return true;
    }

    private CpuSchedulingInput? CurrentInput() => TryBuildInput(out var input, out _) ? input : null;

    private void BuildQuiz()
    {
        _lastQuizAnswer = null;
        var snap = Snapshot;
        if (snap is null || snap.IsCompleted)
        {
            _currentQuiz = null;
            return;
        }

        var options = snap.Processes.Take(4).Select(p =>
            new QuizOptionVisual(p.Id, p.Id, p.Id == (snap.RunningProcessId ?? snap.ReadyQueue.FirstOrDefault() ?? p.Id), false, false)).ToArray();
        _currentQuiz = options.Length < 2
            ? null
            : new QuizPromptVisual("Tiến trình nào đang được ưu tiên chạy ở bước hiện tại?", options, null, false);
    }

    private void OnSnapshotUpdated()
    {
        RefreshProcessStates();
        BuildQuiz();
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
                process.EffectivePriority ?? process.Priority,
                process.BurstTime == 0 ? 0 : 100d * (process.BurstTime - process.RemainingTime) / process.BurstTime,
                process.State == CpuProcessState.Running,
                process.State is CpuProcessState.Running or CpuProcessState.ContextSwitching
                    ? decimal.ToInt64(snapshot!.Time * 1_000m)
                    : -1,
                process.InputOrder % ProcessPaletteCount,
                queuePositions.GetValueOrDefault(process.Id),
                process.QueueLevel,
                process.RemainingIoTime))
            .ToArray() ?? [];

        if (!ProcessStates.Select(process => process.Id).SequenceEqual(next.Select(process => process.Id), StringComparer.Ordinal))
        {
            ProcessStates.Clear();
            foreach (var process in next) ProcessStates.Add(process);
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
        OnPropertyChanged(nameof(CurrentTime));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(ReadyQueue));
        OnPropertyChanged(nameof(ReadyQueueStatus));
        OnPropertyChanged(nameof(IsTimeQuantumEnabled));
        OnPropertyChanged(nameof(IsMlfqEnabled));
        OnPropertyChanged(nameof(IsAgingEnabled));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(RunningProcessStatus));
        OnPropertyChanged(nameof(CpuPulseVersion));
        OnPropertyChanged(nameof(GanttSegments));
        OnPropertyChanged(nameof(ProcessMetrics));
        OnPropertyChanged(nameof(Events));
        OnPropertyChanged(nameof(ComparisonRows));
    }

    partial void OnSelectedAlgorithmChanged(CpuAlgorithm value)
    {
        OnPropertyChanged(nameof(IsTimeQuantumEnabled));
        OnPropertyChanged(nameof(IsMlfqEnabled));
        OnPropertyChanged(nameof(IsAgingEnabled));
        InvalidateComparison();
    }

    partial void OnTimeQuantumChanged(string value) => InvalidateComparison();
    partial void OnContextSwitchOverheadChanged(string value) => InvalidateComparison();
    partial void OnAgingIntervalChanged(string value) => InvalidateComparison();
    partial void OnMlfqQuantum0Changed(string value) => InvalidateComparison();
    partial void OnMlfqQuantum1Changed(string value) => InvalidateComparison();

    private void RefreshConfigurationState()
    {
        if (TryBuildInput(out var input, out var error)) _configuration.ObserveDraft(input!);
        else _configuration.FailDraft(error?.Message ?? "Cấu hình lập lịch CPU không hợp lệ.");
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus));
        OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor));
        OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary));
        OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportComparison));
        OnPropertyChanged(nameof(CanExportResult));
    }

    private static string ProcessStateLabel(CpuProcessState state) => state switch
    {
        CpuProcessState.New => "Chưa đến",
        CpuProcessState.Ready => "Sẵn sàng",
        CpuProcessState.ContextSwitching => "Đổi ngữ cảnh",
        CpuProcessState.Running => "Đang chạy",
        CpuProcessState.WaitingIo => "Chờ I/O",
        CpuProcessState.Terminated => "Hoàn tất",
        _ => state.ToString()
    };

    private static int GetProcessPaletteIndex(CpuSimulationSnapshot snapshot, string processId) =>
        (snapshot.Processes.FirstOrDefault(process =>
            StringComparer.Ordinal.Equals(process.Id, processId))?.InputOrder ?? 0) % ProcessPaletteCount;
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
        int queuePosition,
        int? queueLevel = null,
        long remainingIoTime = 0)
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
        this.queueLevel = queueLevel;
        this.remainingIoTime = remainingIoTime;
    }

    [ObservableProperty] private string id;
    [ObservableProperty] private string stateLabel;
    [ObservableProperty] private long remainingTime;
    [ObservableProperty] private int priority;
    [ObservableProperty] private double progressPercent;
    [ObservableProperty] private bool isRunning;
    [ObservableProperty] private long pulseVersion;
    [ObservableProperty] private int paletteIndex;
    [ObservableProperty] private int queuePosition;
    [ObservableProperty] private int? queueLevel;
    [ObservableProperty] private long remainingIoTime;

    public string RemainingLabel => RemainingIoTime > 0
        ? $"I/O còn: {RemainingIoTime} · CPU: {RemainingTime}"
        : QueueLevel is int q
            ? $"Q{q} · còn: {RemainingTime}"
            : $"Còn: {RemainingTime} · P={Priority}";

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
        QueueLevel = next.QueueLevel;
        RemainingIoTime = next.RemainingIoTime;
        OnPropertyChanged(nameof(RemainingLabel));
    }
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
    long PulseVersion,
    bool IsIoWait = false)
{
    public string Details
    {
        get
        {
            var start = Start.ToString("0.##", CultureInfo.InvariantCulture);
            var end = End.ToString("0.##", CultureInfo.InvariantCulture);
            var duration = (End - Start).ToString("0.##", CultureInfo.InvariantCulture);
            var subject = IsIdle ? "CPU rỗi" : IsContextSwitch ? "Chuyển ngữ cảnh" : IsIoWait ? "Chờ I/O" : $"Tiến trình {Label}";
            return $"{subject} · [{start}, {end}) · {duration} đv. Bấm để tua đến {end}.";
        }
    }
}
