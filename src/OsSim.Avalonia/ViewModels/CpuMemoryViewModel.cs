using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;
using OsSim.Avalonia.Playback;

namespace OsSim.Avalonia.ViewModels;

public sealed record CpuMemoryPresetItem(string Name, string Json);

public sealed record CpuMemoryFrameSlot(string IndexLabel, string ContentLabel, string BgHex, string BorderHex, string FgHex, bool IsHitNow);

public sealed record CpuMemoryCardModel(
    string Variant,
    string SchedulerLabel,
    string ReplacementLabel,
    decimal Time,
    int Faults,
    int Hits,
    int ContextSwitches,
    double HitPercent,
    bool IsBestFault,
    string CardBorderHex,
    string CardBgHex,
    string CurrentAccessBadge,
    string CurrentAccessBg,
    string CurrentAccessFg,
    string EvictedNote,
    IReadOnlyList<CpuMemoryFrameSlot> FrameSlots,
    IReadOnlyList<GanttSegment> Gantt);

public sealed record CpuMemoryLogEntry(string Variant, int Step, decimal Time, string Page, string Outcome, int Frame, string Evicted);

public sealed partial class CpuMemoryProcessRow : ObservableObject
{
    [ObservableProperty] private string processId = "P1";
    [ObservableProperty] private long arrivalTime;
    [ObservableProperty] private string pagesInput = "0, 1, 0, 2";
}

public partial class CpuMemoryViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private static readonly string AssetsPath = Path.Combine(AppContext.BaseDirectory, "assets");
    private static readonly string[] PidSolidLight = ["#4F46E5", "#0E7490", "#9333EA", "#B45309", "#15803D", "#1D4ED8"];
    private static readonly string[] PidSolidDark = ["#818CF8", "#22D3EE", "#C084FC", "#FBBF24", "#4ADE80", "#60A5FA"];
    private static readonly string[] PidSoftLight = ["#EEEDFF", "#E4F4F5", "#F5EBF5", "#FFF1E6", "#E9F3EC", "#EAF1F9"];
    private static readonly string[] PidSoftDark = ["#25264A", "#153038", "#34223B", "#3A2818", "#173324", "#182940"];

    private readonly CpuMemoryStudy _study;
    private readonly SimulationConfigurationPresenter<CpuMemoryWorkload> _configuration;
    private CpuMemoryComparison? _comparison;
    private CpuMemoryScenario? _scenario;
    private QuizPromptVisual? _currentQuiz;

    [ObservableProperty] private int frameCount = 3;
    [ObservableProperty] private long timeQuantum = 2;
    [ObservableProperty] private string scenarioName = "Kịch bản tùy chỉnh";
    [ObservableProperty] private string contextSwitchOverhead = "0";
    [ObservableProperty] private int tlbCapacity = 0;
    [ObservableProperty] private int pageFaultPenalty = 0;
    [ObservableProperty] private int randomSeed = 2026;
    [ObservableProperty] private string status = "Đang đọc bộ kịch bản…";
    [ObservableProperty] private bool busy;
    [ObservableProperty] private IReadOnlyList<PresetChoice<CpuMemoryPresetItem>> presets = [];
    [ObservableProperty] private IReadOnlyList<CpuMemoryCardModel> variantCards = [];
    [ObservableProperty] private decimal axisEnd = 1m;
    [ObservableProperty] private string stepStoryTitle = "Sẵn sàng mô phỏng";
    [ObservableProperty] private string stepStoryDetail = "Mỗi bước = 1 tick CPU thực thi → 1 lượt truy cập trang vào RAM chung.";
    [ObservableProperty] private string stepCpuBadge = "—";
    [ObservableProperty] private string stepPageBadge = "—";
    [ObservableProperty] private string stepOutcomeBadge = "Chờ bước đầu";
    [ObservableProperty] private string stepOutcomeBg = "#F0F1FB";
    [ObservableProperty] private string stepOutcomeFg = "#4338CA";
    [ObservableProperty] private IReadOnlyList<CpuMemoryLogEntry> logRows = [];
    [ObservableProperty] private IReadOnlyList<CpuMemoryBenchmarkRow> benchmarkRows = [];

    public CpuMemoryViewModel(CpuMemoryStudy study)
    {
        _study = study;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            workload => $"{workload.Processes.Count} tiến trình · {workload.Processes.Sum(process => process.Pages.Count)} lượt · {workload.FrameCount} frames · Q={workload.TimeQuantum} · TLB {workload.TlbCapacity}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(ScenarioName) or nameof(FrameCount) or nameof(TimeQuantum) or nameof(ContextSwitchOverhead) or nameof(TlbCapacity) or nameof(PageFaultPenalty))
                RefreshConfigurationState();
        };
        WorkloadRows.CollectionChanged += OnWorkloadRowsChanged;
        Playback.SnapshotUpdated += RefreshSnapshot;
        Themes.AppTheme.ThemeChanged += RefreshSnapshot;
    }

    public PlaybackController<CpuMemoryComparisonStep> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.CpuMemory;
    public string Title => "CPU → Bộ nhớ ảo";
    public string Subtitle => "Mỗi tick CPU sinh 1 truy cập trang → so sánh trực quan FCFS/RR × FIFO/LRU.";
    public string VirtualClockLabel => Playback.CurrentSnapshot is { } s ? $"bước {s.Index}" : "bước 0";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;
    public ObservableCollection<CpuMemoryProcessRow> WorkloadRows { get; } = [];
    public CpuMemoryProcessRow? SelectedWorkloadRow { get; set; }

    public bool CanExportResult(string target) => target == "default" && CurrentWorkloadMatches() && _scenario is not null && _comparison is not null;

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target != "default" || !CurrentWorkloadMatches() || _scenario is null || _comparison is null)
        { error = "Hãy áp dụng lại workload CPU–Memory hiện tại trước khi xuất."; return false; }
        var step = Playback.CurrentStepPosition;
        var scenario = _scenario with { ViewStep = step };
        data = new("cpu-memory", $"CPU–Memory · {scenario.Name}", scenario, new CpuMemoryExportResult(scenario, _comparison, step));
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => Status = message;

    private void RefreshConfigurationState()
    {
        if (TryBuildWorkload(out var workload, out var error)) _configuration.ObserveDraft(workload!);
        else _configuration.FailDraft(error ?? "Workload CPU–Memory không hợp lệ.");
        OnPropertyChanged(nameof(CanExportResult));
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult));
    }

    private void OnWorkloadRowsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        if (args.OldItems is not null)
            foreach (CpuMemoryProcessRow row in args.OldItems) row.PropertyChanged -= OnWorkloadRowChanged;
        if (args.NewItems is not null)
            foreach (CpuMemoryProcessRow row in args.NewItems) row.PropertyChanged += OnWorkloadRowChanged;
        RefreshConfigurationState();
    }

    private void OnWorkloadRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args) => RefreshConfigurationState();

    [RelayCommand]
    private void AddWorkloadRow() => WorkloadRows.Add(new CpuMemoryProcessRow { ProcessId = $"P{WorkloadRows.Count + 1}" });

    [RelayCommand]
    private void RemoveWorkloadRow(CpuMemoryProcessRow? row)
    {
        var target = row ?? SelectedWorkloadRow;
        if (target is not null && WorkloadRows.Count > 1) WorkloadRows.Remove(target);
    }

    [RelayCommand]
    private async Task ApplyFormWorkload()
    {
        if (!TryBuildWorkload(out var workload, out var error))
        {
            Status = error!;
            _configuration.FailDraft(error!);
            return;
        }
        await RunWorkloadAsync(new CpuMemoryScenario(1, ScenarioName, workload!));
    }

    private bool TryBuildWorkload(out CpuMemoryWorkload? workload, out string? error)
    {
        if (!decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var overhead))
        { workload = null; error = "Overhead phải là số không âm (dùng dấu chấm thập phân)."; return false; }
        var processes = new List<ProcessWorkload>();
        foreach (var row in WorkloadRows)
        {
            var pages = new List<ulong>();
            foreach (var token in row.PagesInput.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!ulong.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page))
                { workload = null; error = $"Tiến trình {row.ProcessId}: VPN '{token}' không hợp lệ."; return false; }
                pages.Add(page);
            }
            if (pages.Count == 0)
            { workload = null; error = $"Tiến trình {row.ProcessId} cần ít nhất một VPN."; return false; }
            processes.Add(new(row.ProcessId.Trim(), row.ArrivalTime, pages));
        }
        workload = new CpuMemoryWorkload(processes, FrameCount, TimeQuantum, overhead)
        { TlbCapacity = TlbCapacity, PageFaultPenalty = PageFaultPenalty };
        error = null;
        return true;
    }

    private void LoadWorkloadIntoForm(string name, CpuMemoryWorkload workload)
    {
        ScenarioName = name;
        FrameCount = workload.FrameCount;
        TimeQuantum = workload.TimeQuantum;
        ContextSwitchOverhead = workload.ContextSwitchOverhead.ToString(CultureInfo.InvariantCulture);
        TlbCapacity = workload.TlbCapacity;
        PageFaultPenalty = workload.PageFaultPenalty;
        WorkloadRows.Clear();
        foreach (var process in workload.Processes)
            WorkloadRows.Add(new CpuMemoryProcessRow { ProcessId = process.Id, ArrivalTime = process.ArrivalTime, PagesInput = string.Join(", ", process.Pages) });
    }

    private bool CurrentWorkloadMatches()
    {
        return _scenario is not null && StringComparer.Ordinal.Equals(_scenario.Name, ScenarioName) &&
            TryBuildWorkload(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_scenario.Workload, current);
    }

    public SimulationActionVisual CurrentAction
    {
        get
        {
            var cur = Playback.CurrentSnapshot;
            if (cur is null || cur.Index == 0 || _comparison is null) return SimulationActionNarrator.Describe(Area, null);
            return SimulationActionNarrator.Describe(Area, _comparison.Runs[0].Steps[cur.Index - 1].Event);
        }
    }

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps => SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Playback.CurrentSnapshot is { } cur && _comparison is not null
        ? _comparison.Runs[0].Steps.Take(cur.Index).Select(s => s.Event).Reverse().ToArray() : [];

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var cur = Playback.CurrentSnapshot;
            if (cur is null || cur.Runs.Count == 0) return [];
            var best = cur.Runs.OrderBy(r => r.Memory.PageFaults).First();
            var worst = cur.Runs.OrderByDescending(r => r.Memory.PageFaults).First();
            return
            [
                new("ÍT LỖI TRANG NHẤT", $"{best.Memory.PageFaults} / {best.Memory.AccessCount}",
                    best.Memory.TlbHits > 0 ? $"TLB hit: {best.Memory.TlbHits}" : "trong 4 tổ hợp", MetricTone.Success),
                new("NHIỀU LỖI NHẤT", $"{worst.Memory.PageFaults} / {worst.Memory.AccessCount}",
                    "tổ hợp kém nhất bước này", worst.Memory.PageFaults > best.Memory.PageFaults ? MetricTone.Warning : MetricTone.Primary),
                new("TLB / PENALTY", $"TLB {_scenario?.Workload.TlbCapacity ?? TlbCapacity} · +{_scenario?.Workload.PageFaultPenalty ?? PageFaultPenalty}t",
                    "tham số của kết quả đã áp dụng", MetricTone.Primary)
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

    public async Task InitializeAsync()
    {
        Busy = true;
        try
        {
            var presetDir = Path.Combine(AssetsPath, "presets");
            if (!Directory.Exists(presetDir)) { Status = "Không tìm thấy thư mục presets."; return; }
            var list = new List<CpuMemoryPresetItem>();
            foreach (var file in Directory.GetFiles(presetDir, "*.json").Order(StringComparer.Ordinal))
            {
                var json = await File.ReadAllTextAsync(file);
                if (CpuMemoryFiles.ParseScenario(json).Scenario is { } sc) list.Add(new(sc.Name, json));
            }
            Presets = list.Select(preset => new PresetChoice<CpuMemoryPresetItem>(preset.Name, preset.Name,
                "Kịch bản CPU–Memory có sẵn", preset)).ToArray();
            if (list.Count > 0) await LoadPreset(list[0]);
        }
        finally { Busy = false; }
    }

    [RelayCommand]
    private async Task LoadPreset(CpuMemoryPresetItem preset)
    {
        var parsed = CpuMemoryFiles.ParseScenario(preset.Json);
        if (parsed.Scenario is not { } sc) { Status = parsed.Error?.Message ?? "JSON lỗi."; return; }
        LoadWorkloadIntoForm(sc.Name, sc.Workload);
        await RunWorkloadAsync(sc);
    }

    [RelayCommand]
    private async Task RandomizeWorkload()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var ov = decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var o) ? o : 0m;
        var w = WorkloadGenerator.GenerateCpuMemoryWorkload(RandomSeed, 3, 6, FrameCount, (int)Math.Max(1, TimeQuantum), ov, TlbCapacity, PageFaultPenalty);
        var scenario = new CpuMemoryScenario(1, $"Ngẫu nhiên #{RandomSeed}", w);
        LoadWorkloadIntoForm(scenario.Name, w);
        await RunWorkloadAsync(scenario);
    }

    [RelayCommand]
    private async Task RunBenchmark()
    {
        Busy = true;
        try
        {
            var path = Path.Combine(AssetsPath, "config", "benchmark.json");
            var cfg = File.Exists(path) ? CpuMemoryFiles.ParseBenchmark(await File.ReadAllTextAsync(path)) : null;
            cfg ??= new CpuMemoryBenchmark([16, 32, 64, 128], 2026, 3, 4, 2, 0.25m);
            BenchmarkRows = await Task.Run(() => _study.Benchmark(cfg));
            OnPropertyChanged(nameof(HasBenchmarkRows));
            Status = $"Benchmark xong ({BenchmarkRows.Count} dòng).";
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException) { Status = ex.Message; }
        finally { Busy = false; }
    }

    public bool HasBenchmarkRows => BenchmarkRows.Count > 0;

    public string GetBenchmarkCsv() => CpuMemoryFiles.BenchmarkCsv(BenchmarkRows);

    public void SetBenchmarkStatus(string message) => Status = message;

    private async Task RunWorkloadAsync(CpuMemoryScenario scenario)
    {
        var ticket = _configuration.BeginApply(scenario.Workload);
        Busy = true;
        try
        {
            var result = await Task.Run(() => _study.Compare(scenario.Workload));
            if (result.Comparison is not { } cmp)
            {
                Status = string.Join(" · ", result.Errors.Select(e => e.Message));
                _configuration.FailApply(ticket, Status);
                return;
            }
            _comparison = cmp; _scenario = scenario;
            _configuration.CompleteApply(ticket, scenario.Workload);
            PresetChoice<CpuMemoryPresetItem>.SelectOnly(Presets, preset =>
            {
                var presetScenario = CpuMemoryFiles.ParseScenario(preset.Json).Scenario;
                return presetScenario is not null &&
                    SimulationResultExportService.ConfigurationEquals(presetScenario.Name, scenario.Name) &&
                    SimulationResultExportService.ConfigurationEquals(presetScenario.Workload, scenario.Workload);
            });
            Playback.Attach(cmp.CreatePlayback());
            Playback.CurrentStepPosition = scenario.ViewStep;
            Status = $"Đã nạp {scenario.Name} · {cmp.StepCount} lượt mỗi tổ hợp.";
            RefreshSnapshot();
        }
        catch (InvalidOperationException error)
        {
            Status = $"Lỗi mô phỏng. {error.Message}";
            _configuration.FailApply(ticket, Status);
        }
        finally { Busy = false; }
    }

    private void RefreshSnapshot()
    {
        var cur = Playback.CurrentSnapshot;
        if (cur is null || _comparison is null) return;

        var dark = Themes.AppTheme.IsDark;
        var pidSolid = dark ? PidSolidDark : PidSolidLight;
        var pidSoft = dark ? PidSoftDark : PidSoftLight;
        var pidOrder = _comparison.Runs[0].Initial.Cpu.Processes.Select(p => p.Id).ToList();
        int PidIdx(string pid) => Math.Max(0, pidOrder.IndexOf(pid)) % pidSolid.Length;

        var minFaults = cur.Runs.Min(r => r.Memory.PageFaults);
        var hasAccess = cur.Index > 0;
        AxisEnd = _comparison.Runs.Max(r => r.Steps[^1].Snapshot.Cpu.Time);

        // Update top story pipeline (from FCFS × FIFO vs RR × LRU comparison)
        if (!hasAccess)
        {
            StepStoryTitle = $"{_scenario?.Name} · Bắt đầu (0 / {_comparison.StepCount})";
            StepStoryDetail = "Bấm Tiến hoặc Phát: cả 4 tổ hợp cùng thực thi 1 tick CPU và nạp trang tương ứng vào bộ nhớ chung.";
            StepCpuBadge = "Chờ tick";
            StepPageBadge = "Chưa có VPN";
            StepOutcomeBadge = "Sẵn sàng";
            StepOutcomeBg = dark ? "#252A4A" : "#ECEAFF";
            StepOutcomeFg = dark ? "#C7D2FE" : "#4338CA";
        }
        else
        {
            var sample = cur.Runs[0].Access!;
            var fcfsFaults = cur.Runs[0].Memory.PageFaults;
            var rrFaults = cur.Runs.Count > 2 ? cur.Runs[2].Memory.PageFaults : fcfsFaults;
            StepStoryTitle = $"Bước {cur.Index} / {_comparison.StepCount} · So sánh tại cùng số lượt truy cập";
            StepStoryDetail = fcfsFaults == rrFaults
                ? "Hai thuật toán CPU đang có cùng số lỗi trang ở bước này — tiến thêm để xem sự khác biệt."
                : fcfsFaults < rrFaults
                    ? $"FCFS đang giữ ít lỗi trang hơn ({fcfsFaults} vs {rrFaults} của RR) vì ít đổi tiến trình hơn!"
                    : $"RR đang ít lỗi trang hơn ({rrFaults} vs {fcfsFaults} của FCFS) ở thời điểm này.";
            StepCpuBadge = $"{sample.Reference.Tick.ProcessId} · t={sample.Reference.Tick.StartTime:0.##}";
            StepPageBadge = $"{sample.Reference.Page.ProcessId} : VPN {sample.Reference.Page.VirtualPageNumber}";
            var isFault = sample.Outcome == MemoryAccessOutcome.PageFault;
            StepOutcomeBadge = isFault ? "FCFS: FAULT" : "FCFS: HIT";
            StepOutcomeBg = isFault ? (dark ? "#381822" : "#FEECEF") : (dark ? "#122F28" : "#E6F7F0");
            StepOutcomeFg = isFault ? (dark ? "#FB7185" : "#BE123C") : (dark ? "#34D399" : "#047857");
        }

        // Build 4 rich visual comparison cards
        VariantCards = cur.Runs.Select((state, i) =>
        {
            var run = _comparison.Runs[i];
            var sched = run.Scheduling == CpuAlgorithm.Fcfs ? "FCFS" : "RR";
            var repl = run.Replacement.ToString().ToUpperInvariant();
            var hits = state.Memory.AccessCount - state.Memory.PageFaults;
            var faults = state.Memory.PageFaults;
            var hitPct = state.Memory.AccessCount == 0 ? 0 : 100d * hits / state.Memory.AccessCount;
            var isBest = hasAccess && faults == minFaults;

            var access = state.Access;
            var accessBadge = access is null
                ? "Chưa chạy"
                : access.Outcome == MemoryAccessOutcome.PageFault
                    ? $"FAULT · {access.Reference.Page.ProcessId}:{access.Reference.Page.VirtualPageNumber} → F{access.FrameIndex}"
                    : $"HIT · {access.Reference.Page.ProcessId}:{access.Reference.Page.VirtualPageNumber} (F{access.FrameIndex})";
            var accessBg = access is null ? (dark ? "#20273B" : "#F1F5F9")
                : access.Outcome == MemoryAccessOutcome.PageFault ? (dark ? "#381822" : "#FEECEF") : (dark ? "#122F28" : "#E6F7F0");
            var accessFg = access is null ? (dark ? "#9AA8C7" : "#64748B")
                : access.Outcome == MemoryAccessOutcome.PageFault ? (dark ? "#FB7185" : "#BE123C") : (dark ? "#34D399" : "#047857");
            var evicted = access?.EvictedPage is { } ev
                ? $"Đẩy ra: {ev.ProcessId}:{ev.VirtualPageNumber}"
                : string.Empty;

            var slots = state.Frames.Select((fp, fi) =>
            {
                var isTarget = access?.FrameIndex == fi;
                if (fp is null)
                {
                    return new CpuMemoryFrameSlot($"F{fi}", "Trống",
                        dark ? "#141927" : "#F8FAFC",
                        dark ? "#2A334B" : "#CBD5E1",
                        dark ? "#7D8CAE" : "#94A3B8",
                        false);
                }
                var idx = PidIdx(fp.ProcessId);
                return new CpuMemoryFrameSlot(
                    $"F{fi}",
                    $"{fp.ProcessId}:{fp.VirtualPageNumber}",
                    pidSoft[idx],
                    isTarget && access!.Outcome == MemoryAccessOutcome.PageFault ? (dark ? "#FB7185" : "#BE123C") : pidSolid[idx],
                    pidSolid[idx],
                    isTarget);
            }).ToArray();

            return new CpuMemoryCardModel(
                $"{sched} × {repl}", sched, repl,
                state.Cpu.Time, faults, hits, state.Cpu.ContextSwitchCount, hitPct,
                isBest,
                isBest ? (dark ? "#34D399" : "#059669") : (dark ? "#2A334B" : "#DCE2F0"),
                isBest ? (dark ? "#112822" : "#F2FBF7") : (dark ? "#171C2C" : "#FFFFFF"),
                accessBadge, accessBg, accessFg, evicted,
                slots,
                state.Cpu.GanttSegments);
        }).ToArray();

        LogRows = Enumerable.Range(0, cur.Index).Reverse().SelectMany(step => _comparison.Runs.Select(run =>
        {
            var a = run.Steps[step].Snapshot.Access!;
            return new CpuMemoryLogEntry($"{run.Scheduling} × {run.Replacement}", step + 1, a.Reference.Tick.StartTime,
                $"{a.Reference.Page.ProcessId} / {a.Reference.Page.VirtualPageNumber}",
                a.Outcome == MemoryAccessOutcome.PageFault ? "Fault" : "Hit", a.FrameIndex,
                a.EvictedPage is null ? "—" : $"{a.EvictedPage.ProcessId} / {a.EvictedPage.VirtualPageNumber}");
        })).ToArray();

        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(Events));
    }
}
