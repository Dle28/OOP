using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;
using OsSim.Avalonia.Playback;
using OsSim.Avalonia.Controls;

namespace OsSim.Avalonia.ViewModels;

public sealed record CpuGanttItem(string Label, decimal Start, decimal End, double Width, string BackgroundHex, string ForegroundHex, string ToolTip);

public sealed record CpuProcessCard(
    string Id,
    string StateLabel,
    long Remaining,
    double ProgressPercent,
    string PercentText,
    string BurstText,
    string ArrivalText,
    string PriorityText,
    string AccentHex,
    string SoftBgHex,
    string CardBgHex,
    string CardBorderHex,
    string BadgeBgHex,
    string BadgeFgHex,
    bool IsRunning);

public partial class CpuSchedulerViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private static readonly string[] SoftColorsLight = ["#EEEDFF", "#E4F4F5", "#F5EBF5", "#FFF1E6", "#E9F3EC", "#EAF1F9"];
    private static readonly string[] SoftColorsDark = ["#25264A", "#153038", "#34223B", "#3A2818", "#173324", "#182940"];
    private static readonly string[] SolidColorsLight = ["#4F46E5", "#0E7490", "#9333EA", "#B45309", "#15803D", "#1D4ED8"];
    private static readonly string[] SolidColorsDark = ["#818CF8", "#22D3EE", "#C084FC", "#FBBF24", "#4ADE80", "#60A5FA"];
    private readonly ISimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<CpuSchedulingInput> _configuration;
    private QuizPromptVisual? _currentQuiz;
    private CpuSchedulingInput? _comparisonInput;

    [ObservableProperty] private CpuAlgorithm selectedAlgorithm = CpuAlgorithm.Fcfs;
    [ObservableProperty] private string processInput = "P1, 0, 7, 2\nP2, 2, 4, 1\nP3, 4, 1, 0";
    [ObservableProperty] private string timeQuantum = "2";
    [ObservableProperty] private string contextSwitchOverhead = "0.5";
    [ObservableProperty] private string agingInterval = "4";
    [ObservableProperty] private string mlfqQuantum0 = "2";
    [ObservableProperty] private string mlfqQuantum1 = "4";
    [ObservableProperty] private int randomSeed = 42;
    [ObservableProperty] private bool randomIncludeIo;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc mở Thiết lập kịch bản.";
    [ObservableProperty] private CpuComparisonResult? comparisonResult;

    public CpuSchedulerViewModel(ISimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.Algorithm} · {input.Processes.Count} tiến trình · Q={input.TimeQuantum} · CS={input.ContextSwitchOverhead}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        Themes.AppTheme.ThemeChanged += NotifyAll;
        LoadPreset("basic");
    }

    public PlaybackController<CpuSimulationSnapshot> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Cpu;
    public IStorageProvider? StorageProvider { get; set; }
    public string Title => "Lập lịch CPU";
    public string Subtitle => "Lõi CPU, Ready Queue, I/O Burst, MLFQ, Aging & so sánh 6 thuật toán.";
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
    public bool IsTimeQuantumEnabled => SelectedAlgorithm == CpuAlgorithm.RoundRobin;
    public bool IsMlfqEnabled => SelectedAlgorithm == CpuAlgorithm.Mlfq;
    public bool IsAgingEnabled => SelectedAlgorithm == CpuAlgorithm.AgingPriority;

    public CpuSimulationSnapshot? Snapshot => Playback.CurrentSnapshot;
    public bool CanExportResult(string target) => target == "cpu" && Snapshot is not null && _comparisonInput is not null &&
        TryParse(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_comparisonInput, current);

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target != "cpu" || Snapshot is null || _comparisonInput is null)
        {
            error = "Chưa có kết quả CPU hợp lệ. Hãy chạy lại mô phỏng trước khi xuất.";
            return false;
        }
        if (!TryParse(out var current, out var parseError)) { error = parseError; return false; }
        if (!SimulationResultExportService.ConfigurationEquals(_comparisonInput, current))
        { error = "Workload hoặc tham số đã đổi. Hãy chạy lại mô phỏng trước khi xuất."; return false; }
        data = new("cpu-scheduling", "CPU Scheduling", _comparisonInput, Snapshot);
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;
    public SimulationActionVisual CurrentAction => SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());
    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps => SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];
    public IReadOnlyList<CpuProcessMetrics> ProcessMetrics => Snapshot?.Metrics?.Processes ?? [];
    public IReadOnlyList<CpuAlgorithmComparisonRow> ComparisonRows => ComparisonResult?.Rows ?? [];
    public bool CanExportComparison => ComparisonResult is { Succeeded: true } && _comparisonInput is not null &&
        TryParse(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_comparisonInput, current);

    public string RunningProcessStatus => Snapshot?.DispatchingProcessId is { } d
        ? $"Đổi ngữ cảnh → {d}"
        : Snapshot?.RunningProcessId is { } r ? $"Đang chạy {r}" : "CPU rỗi / chờ I/O";

    public IReadOnlyList<string> ReadyQueue => Snapshot?.ReadyQueue ?? [];

    public IReadOnlyList<CpuProcessCard> ProcessCards => Snapshot?.Processes.Select(p =>
    {
        var dark = Themes.AppTheme.IsDark;
        var solidPalette = dark ? SolidColorsDark : SolidColorsLight;
        var softPalette = dark ? SoftColorsDark : SoftColorsLight;
        var idx = p.InputOrder % solidPalette.Length;
        var accent = solidPalette[idx];
        var soft = softPalette[idx];
        var done = Math.Max(0, p.BurstTime - p.RemainingTime);
        var pct = p.BurstTime == 0 ? 0 : 100d * done / p.BurstTime;
        var isRunning = p.State == CpuProcessState.Running;

        var (stateLabel, badgeBg, badgeFg, cardBorder) = p.State switch
        {
            CpuProcessState.Running => ("Đang chạy", accent, dark ? "#0F1320" : "#FFFFFF", accent),
            CpuProcessState.Terminated => ("Hoàn tất", dark ? "#13332B" : "#E3F6EE", dark ? "#6EE7B7" : "#047857", dark ? "#1F6E57" : "#9DE5C6"),
            CpuProcessState.WaitingIo => ("Chờ I/O", dark ? "#172844" : "#E6EFFB", dark ? "#93C5FD" : "#1D4ED8", dark ? "#2C5282" : "#B6CBEB"),
            CpuProcessState.ContextSwitching => ("Đổi ngữ cảnh", dark ? "#382811" : "#FFF3E0", dark ? "#FCD34D" : "#B45309", dark ? "#8A5A1A" : "#F5D0A2"),
            CpuProcessState.Ready => ("Sẵn sàng", dark ? "#252A4A" : "#EEF2FF", dark ? "#C7D2FE" : "#4338CA", dark ? "#434C80" : "#C7D2FE"),
            _ => ("Chưa đến", dark ? "#20273B" : "#F1F5F9", dark ? "#9AA8C7" : "#64748B", dark ? "#2A334B" : "#DCE2EE")
        };

        var prioText = p.QueueLevel is int q
            ? $"Q{q}"
            : $"P={p.EffectivePriority ?? p.Priority}";
        var burstText = p.RemainingIoTime > 0
            ? $"I/O: {p.RemainingIoTime} · {done}/{p.BurstTime}"
            : $"{done} / {p.BurstTime} tick";

        return new CpuProcessCard(
            p.Id,
            stateLabel,
            p.RemainingTime,
            pct,
            $"{pct:0}%",
            burstText,
            $"Đến: {p.ArrivalTime}",
            prioText,
            accent,
            soft,
            isRunning ? soft : (dark ? "#1B2234" : "#FFFFFF"),
            cardBorder,
            badgeBg,
            badgeFg,
            isRunning);
    }).ToArray() ?? [];

    public IReadOnlyList<CpuGanttItem> GanttItems => Snapshot?.GanttSegments.Select(s =>
    {
        var dark = Themes.AppTheme.IsDark;
        var solidPalette = dark ? SolidColorsDark : SolidColorsLight;
        var bg = s.IsIdle ? (dark ? "#252E42" : "#E8EDF2")
            : s.IsContextSwitch ? (dark ? "#382811" : "#FFF3E7")
            : s.IsIoWait ? (dark ? "#172844" : "#E6EFFB")
            : solidPalette[(Snapshot.Processes.FirstOrDefault(p => p.Id == s.ProcessId)?.InputOrder ?? 0) % solidPalette.Length];
        var fg = s.IsIdle ? (dark ? "#9AA8C7" : "#52607A")
            : s.IsContextSwitch ? (dark ? "#FCD34D" : "#B45309")
            : s.IsIoWait ? (dark ? "#93C5FD" : "#1D4ED8")
            : (dark ? "#0F1320" : "#FFFFFF");
        var label = s.IsIdle ? "Rỗi" : s.IsContextSwitch ? "CS" : s.IsIoWait ? "I/O" : s.ProcessId!;
        return new CpuGanttItem(label, s.Start, s.End, Math.Clamp((double)s.Duration * 42d, 34d, 320d), bg, fg,
            $"{label} [{s.Start:0.##}, {s.End:0.##}) · bấm để tua");
    }).ToArray() ?? [];

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var m = Snapshot?.Metrics;
            if (m is null)
                return Snapshot is null ? [] :
                [
                    new("CHUYỂN NGỮ CẢNH", Snapshot.ContextSwitchCount.ToString(), $"overhead {Snapshot.ContextSwitchTime:0.##}", MetricTone.Warning),
                    new("HOÀN TẤT", $"{Snapshot.Processes.Count(p => p.State == CpuProcessState.Terminated)}/{Snapshot.Processes.Count}", "tiến trình", MetricTone.Primary)
                ];
            return
            [
                new("CHỜ TB", m.AverageWaitingTime.ToString("F2"), "đơn vị thời gian", MetricTone.Primary),
                new("SỬ DỤNG CPU", $"{m.CpuUtilizationPercent:F1}%", $"quay vòng TB {m.AverageTurnaroundTime:F2}", MetricTone.Success),
                new("CHUYỂN NGỮ CẢNH", m.ContextSwitchCount.ToString(), $"overhead {m.ContextSwitchTime:0.##}", MetricTone.Warning)
            ];
        }
    }

    public void AnswerQuiz(string option)
    {
        if (_currentQuiz is null || _currentQuiz.IsAnswered) return;
        var opts = _currentQuiz.Options.Select(o => o with { IsSelected = o.Key == option, IsRevealed = true }).ToArray();
        var correct = opts.FirstOrDefault(o => o.IsCorrect);
        _currentQuiz = _currentQuiz with
        {
            Options = opts, IsAnswered = true,
            Feedback = correct?.Key == option ? $"Chính xác! {correct?.Label}." : $"Đáp án đúng: {correct?.Label}."
        };
        OnPropertyChanged(nameof(CurrentQuiz));
    }

    [RelayCommand]
    private void LoadPreset(string key)
    {
        var preset = SimulationPresets.Cpu.FirstOrDefault(p => p.Key == key);
        if (preset is null) return;
        SelectedAlgorithm = preset.Input.Algorithm;
        TimeQuantum = preset.Input.TimeQuantum.ToString(CultureInfo.InvariantCulture);
        ContextSwitchOverhead = preset.Input.ContextSwitchOverhead.ToString(CultureInfo.InvariantCulture);
        AgingInterval = preset.Input.AgingInterval.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum0 = preset.Input.MlfqQuantum0.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum1 = preset.Input.MlfqQuantum1.ToString(CultureInfo.InvariantCulture);
        ProcessInput = string.Join("\n", preset.Input.Processes.Select(p =>
            p.BurstSequence is { Count: > 1 } bs
                ? $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}, {string.Join(" ", bs)}"
                : $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}"));
        CreateSimulation();
    }

    [RelayCommand]
    private void RandomizeProcesses()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var list = WorkloadGenerator.GenerateCpuProcesses(RandomSeed, 5, RandomIncludeIo);
        ProcessInput = string.Join("\n", list.Select(p =>
            p.BurstSequence is { Count: > 1 } bs
                ? $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}, {string.Join(" ", bs)}"
                : $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}"));
        CreateSimulation();
    }

    public bool TryExportScenarioJson(out string? json, out string? error)
    {
        json = null;
        if (!TryParse(out var input, out error)) { StatusText = error!; return false; }
        json = ScenarioJsonFiles.SerializeCpu("CPU Scenario", input!);
        return true;
    }

    public void ImportScenarioJson(string json)
    {
        var parsed = ScenarioJsonFiles.ParseCpu(json);
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được kịch bản JSON.";
            return;
        }
        SelectedAlgorithm = parsed.Input.Algorithm;
        TimeQuantum = parsed.Input.TimeQuantum.ToString(CultureInfo.InvariantCulture);
        ContextSwitchOverhead = parsed.Input.ContextSwitchOverhead.ToString(CultureInfo.InvariantCulture);
        AgingInterval = parsed.Input.AgingInterval.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum0 = parsed.Input.MlfqQuantum0.ToString(CultureInfo.InvariantCulture);
        MlfqQuantum1 = parsed.Input.MlfqQuantum1.ToString(CultureInfo.InvariantCulture);
        ProcessInput = string.Join("\n", parsed.Input.Processes.Select(p =>
            p.BurstSequence is { Count: > 1 } bs
                ? $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}, {string.Join(" ", bs)}"
                : $"{p.Id}, {p.ArrivalTime}, {p.BurstTime}, {p.Priority}"));
        CreateSimulation();
    }

    [RelayCommand]
    private void SeekGanttSegment(CpuGanttItem item) => Playback.SeekToValue(s => s.Time, item.End);

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryParse(out var input, out var err)) { StatusText = err!; _configuration.FailDraft(err!); return; }
        var ticket = _configuration.BeginApply(input!);
        var created = _catalog.CreateCpuSession(input!);
        if (!created.Succeeded)
        {
            var message = string.Join(" · ", created.Errors.Select(e => e.Message));
            StatusText = message;
            _configuration.FailApply(ticket, message);
            return;
        }
        var comparison = CpuComparisonService.CompareAll(_catalog, input!.Processes, input.TimeQuantum,
            input.ContextSwitchOverhead, input.AgingInterval, input.MlfqQuantum0, input.MlfqQuantum1);
        if (!comparison.Succeeded)
        {
            var message = string.Join(" · ", comparison.Errors.Select(item => item.Message));
            StatusText = message;
            _configuration.FailApply(ticket, message);
            return;
        }
        Playback.Attach(created.Session!);
        ComparisonResult = comparison;
        _comparisonInput = CopyInput(input);
        _configuration.CompleteApply(ticket, _comparisonInput);
        PresetChoice<CpuPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, _comparisonInput));
        StatusText = $"Đã tạo {SelectedAlgorithm} ({input.Processes.Count} tiến trình).";
        BuildQuiz();
        NotifyAll();
    }

    [RelayCommand]
    private Task ExportComparisonCsvAsync() => ExportComparisonTextAsync(
        "cpu-comparison.csv", "CSV", "text/csv", "csv", data => CpuComparisonExportService.ToCsv(data));

    [RelayCommand]
    private Task ExportComparisonJsonAsync() => ExportComparisonTextAsync(
        "cpu-comparison-result.json", "JSON", "application/json", "json", data => CpuComparisonExportService.ToJson(data));

    [RelayCommand]
    private async Task ExportComparisonPngAsync()
    {
        if (!TryGetComparisonExportData(out var data, out var error)) { StatusText = error!; return; }
        if (StorageProvider is null) { StatusText = "Không truy cập được bộ chọn file của Avalonia."; return; }
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Xuất Gantt CPU thành PNG",
                SuggestedFileName = "cpu-comparison-gantt.png",
                DefaultExtension = "png",
                FileTypeChoices = [new FilePickerFileType("PNG image") { Patterns = ["*.png"], MimeTypes = ["image/png"] }]
            });
            if (file is null) return;
            var png = CpuComparisonGantt.RenderPng(data!.Comparison);
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(png);
            StatusText = $"Đã xuất {file.Name}.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (IsExpectedFileOrRenderFailure(ex))
        {
            StatusText = $"Không thể xuất PNG: {ex.Message}";
        }
    }

    private async Task ExportComparisonTextAsync(string fileName, string typeName, string mimeType, string extension,
        Func<CpuComparisonExportData, string> serialize)
    {
        if (!TryGetComparisonExportData(out var data, out var error)) { StatusText = error!; return; }
        if (StorageProvider is null) { StatusText = "Không truy cập được bộ chọn file của Avalonia."; return; }
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = $"Xuất kết quả CPU thành {typeName}",
                SuggestedFileName = fileName,
                DefaultExtension = extension,
                FileTypeChoices = [new FilePickerFileType(typeName) { Patterns = [$"*.{extension}"], MimeTypes = [mimeType] }]
            });
            if (file is null) return;
            var text = serialize(data!);
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(text);
            StatusText = $"Đã xuất {file.Name}.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (IsExpectedFileOrRenderFailure(ex))
        {
            StatusText = $"Không thể xuất file: {ex.Message}";
        }
    }

    private bool TryGetComparisonExportData(out CpuComparisonExportData? data, out string? error)
    {
        data = null;
        if (!TryParse(out var input, out var parseError)) { error = parseError; return false; }
        if (ComparisonResult is null || _comparisonInput is null)
        {
            error = "Hãy chạy lại so sánh CPU trước khi xuất.";
            return false;
        }
        if (!CpuComparisonExportService.ConfigurationEquals(_comparisonInput, input))
        {
            InvalidateComparison();
            error = "Workload hoặc tham số đã đổi. Hãy chạy lại so sánh trước khi xuất.";
            return false;
        }
        data = new CpuComparisonExportData(_comparisonInput, ComparisonResult);
        error = CpuComparisonExportService.Validate(data);
        return error is null;
    }

    private void InvalidateComparison()
    {
        RefreshConfigurationState();
        OnPropertyChanged(nameof(ComparisonRows));
        OnPropertyChanged(nameof(CanExportComparison));
    }

    private void RefreshConfigurationState()
    {
        if (TryParse(out var input, out var error)) _configuration.ObserveDraft(input!);
        else _configuration.FailDraft(error ?? "Cấu hình lập lịch CPU không hợp lệ.");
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

    private static CpuSchedulingInput CopyInput(CpuSchedulingInput input) => input with
    {
        Processes = Array.AsReadOnly(input.Processes.Select(process => process with
        {
            BurstSequence = process.BurstSequence is null ? null : Array.AsReadOnly(process.BurstSequence.ToArray())
        }).ToArray())
    };

    private static bool IsExpectedFileOrRenderFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;

    private bool TryParse(out CpuSchedulingInput? input, out string? error)
    {
        var list = new List<CpuProcessInput>();
        foreach (var raw in ProcessInput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cols = raw.Split(',', StringSplitOptions.TrimEntries);
            if (cols.Length < 3 || !long.TryParse(cols[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var arr) ||
                !long.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var burst))
            {
                input = null; error = $"Dòng sai định dạng: '{raw}'."; return false;
            }
            var prio = 0;
            if (cols.Length >= 4 && !string.IsNullOrWhiteSpace(cols[3]) &&
                !int.TryParse(cols[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out prio))
            { input = null; error = $"Priority không hợp lệ trong dòng '{raw}'."; return false; }
            long[]? seq = null;
            if (cols.Length >= 5 && !string.IsNullOrWhiteSpace(cols[4]))
            {
                var toks = cols[4].Split([' ', ';'], StringSplitOptions.RemoveEmptyEntries);
                if (toks.Any(token => !long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value <= 0))
                { input = null; error = $"Chuỗi I/O của '{cols[0]}' phải là các số nguyên dương."; return false; }
                seq = toks.Select(t => long.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            }
            list.Add(new CpuProcessInput(cols[0], arr, burst, prio) { BurstSequence = seq });
        }
        if (!long.TryParse(TimeQuantum, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q) || q <= 0)
        { input = null; error = "Quantum phải là số nguyên dương."; return false; }
        if (!decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var ov) || ov < 0)
        { input = null; error = "Overhead phải là số không âm."; return false; }
        if (!long.TryParse(AgingInterval, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ag) || ag <= 0)
        { input = null; error = "Chu kỳ Aging phải là số nguyên dương."; return false; }
        if (!long.TryParse(MlfqQuantum0, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q0) || q0 <= 0)
        { input = null; error = "MLFQ Q0 phải là số nguyên dương."; return false; }
        if (!long.TryParse(MlfqQuantum1, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q1) || q1 <= 0)
        { input = null; error = "MLFQ Q1 phải là số nguyên dương."; return false; }
        input = new CpuSchedulingInput(list, SelectedAlgorithm, q, ov) { AgingInterval = ag, MlfqQuantum0 = q0, MlfqQuantum1 = q1 };
        error = null; return true;
    }

    private void BuildQuiz()
    {
        var snap = Snapshot;
        if (snap is null || snap.IsCompleted) { _currentQuiz = null; return; }
        var target = snap.RunningProcessId ?? snap.ReadyQueue.FirstOrDefault() ?? snap.Processes[0].Id;
        var opts = snap.Processes.Take(4).Select(p => new QuizOptionVisual(p.Id, p.Id, p.Id == target, false, false)).ToArray();
        _currentQuiz = opts.Length < 2 ? null : new("Tiến trình nào đang được ưu tiên chạy?", opts, null, false);
    }

    private void OnSnapshotUpdated() { BuildQuiz(); NotifyAll(); }

    partial void OnSelectedAlgorithmChanged(CpuAlgorithm value)
    {
        OnPropertyChanged(nameof(IsTimeQuantumEnabled));
        OnPropertyChanged(nameof(IsMlfqEnabled));
        OnPropertyChanged(nameof(IsAgingEnabled));
        InvalidateComparison();
    }
    partial void OnProcessInputChanged(string value) => InvalidateComparison();
    partial void OnTimeQuantumChanged(string value) => InvalidateComparison();
    partial void OnContextSwitchOverheadChanged(string value) => InvalidateComparison();
    partial void OnAgingIntervalChanged(string value) => InvalidateComparison();
    partial void OnMlfqQuantum0Changed(string value) => InvalidateComparison();
    partial void OnMlfqQuantum1Changed(string value) => InvalidateComparison();

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(RunningProcessStatus));
        OnPropertyChanged(nameof(ReadyQueue));
        OnPropertyChanged(nameof(ProcessCards));
        OnPropertyChanged(nameof(GanttItems));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(ProcessMetrics));
        OnPropertyChanged(nameof(ComparisonRows));
        OnPropertyChanged(nameof(CanExportComparison));
        OnPropertyChanged(nameof(Events));
    }
}
