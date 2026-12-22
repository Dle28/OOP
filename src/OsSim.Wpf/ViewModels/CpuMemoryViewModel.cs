using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Simulation;
using OsSim.Wpf.Playback;
using OsSim.Wpf.Views;

namespace OsSim.Wpf.ViewModels;

public sealed record CpuMemoryPreset(string Name, string Json);

public sealed record CpuMemoryKpi(string Variant, decimal VirtualTicks, int Faults, int Hits, int Switches,
    double? AverageWait, IReadOnlyList<GanttSegment> Gantt);

public sealed record CpuMemoryOverviewModel(string Title, IReadOnlyList<CpuMemoryKpi> Rows,
    IReadOnlyList<CpuMemoryLegend> Legend, decimal AxisEnd);

public sealed record CpuMemoryLegend(string Label, Brush Color);

public sealed record CpuMemoryLogRow(string Variant, int Step, decimal Time, string Page, string Outcome,
    int Frame, string Evicted);

public sealed partial class CpuMemoryProcessRowItem : ObservableObject
{
    [ObservableProperty] private string processId = "P1";
    [ObservableProperty] private long arrivalTime;
    [ObservableProperty] private string pagesInput = "0, 1, 0, 2";
}

public partial class CpuMemoryViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private static readonly string AssetsPath = Path.Combine(AppContext.BaseDirectory, "assets");
    private static readonly Brush[] ProcessColors =
    [
        new SolidColorBrush(Color.FromRgb(0x51, 0x48, 0xD8)),
        new SolidColorBrush(Color.FromRgb(0x00, 0x6D, 0x77)),
        new SolidColorBrush(Color.FromRgb(0x95, 0x51, 0x96)),
        new SolidColorBrush(Color.FromRgb(0xA8, 0x5A, 0x12)),
        new SolidColorBrush(Color.FromRgb(0x34, 0x6B, 0x48)),
        new SolidColorBrush(Color.FromRgb(0x31, 0x5F, 0x9B))
    ];
    private readonly CpuMemoryStudy _study;
    private readonly SimulationConfigurationPresenter<CpuMemoryWorkload> _configuration;
    private CpuMemoryComparison? _comparison;
    private CpuMemoryScenario? _scenario;
    private QuizPromptVisual? _currentQuiz;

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
        Playback.SnapshotUpdated += RefreshSnapshot;
        WorkloadRows.CollectionChanged += OnWorkloadRowsChanged;
    }

    public SimulationArea Area => SimulationArea.CpuMemory;
    public string Title => "CPU → Bộ nhớ ảo";
    public string Subtitle => "So sánh song song 4 tổ hợp FCFS/RR × FIFO/LRU có TLB và Page Fault Penalty.";
    public string VirtualClockLabel => Playback.CurrentSnapshot is { } s ? $"bước {s.Index}" : "bước 0";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;
    public bool CanExportCurrentResult => CanExportResult("default");

    public bool CanExportResult(string target) => target == "default" && TryGetCurrentWorkload(out var workload) &&
        _scenario is not null && _comparison is not null &&
        StringComparer.Ordinal.Equals(ScenarioName, _scenario.Name) &&
        SimulationResultExportService.ConfigurationEquals(_scenario.Workload, workload) &&
        CpuMemoryFiles.ParseScenario(ScenarioJson).Scenario is { } jsonScenario &&
        SimulationResultExportService.ConfigurationEquals(_scenario, jsonScenario);

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target != "default" || !TryGetCurrentWorkload(out var workload) || _scenario is null || _comparison is null)
        {
            error = "Hãy áp dụng workload CPU–Memory hợp lệ trước khi xuất.";
            return false;
        }
        var parsed = CpuMemoryFiles.ParseScenario(ScenarioJson).Scenario;
        if (!SimulationResultExportService.ConfigurationEquals(_scenario.Workload, workload) ||
            !SimulationResultExportService.ConfigurationEquals(_scenario, parsed))
        {
            error = "Workload hoặc JSON kịch bản đã đổi. Hãy áp dụng lại trước khi xuất.";
            return false;
        }
        var step = Playback.CurrentStepPosition;
        var scenario = _scenario with { ViewStep = step };
        data = new("cpu-memory", $"CPU–Memory · {scenario.Name}", scenario,
            new CpuMemoryExportResult(scenario, _comparison, step));
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => Status = message;

    private void RefreshConfigurationState()
    {
        if (TryGetCurrentWorkload(out var workload, out var error)) _configuration.ObserveDraft(workload!);
        else _configuration.FailDraft(error ?? "Workload CPU–Memory không hợp lệ.");
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportCurrentResult));
    }
    public PlaybackController<CpuMemoryComparisonStep> Playback { get; } = new();
    public object ActivePlayback => Playback;

    public ObservableCollection<CpuMemoryProcessRowItem> WorkloadRows { get; } = [];

    [ObservableProperty] private string scenarioName = "Kịch bản tùy chỉnh";
    [ObservableProperty] private int frameCount = 3;
    [ObservableProperty] private long timeQuantum = 2;
    [ObservableProperty] private string contextSwitchOverhead = "0";
    [ObservableProperty] private int tlbCapacity = 0;
    [ObservableProperty] private int pageFaultPenalty = 0;
    [ObservableProperty] private int randomSeed = 2026;
    [ObservableProperty] private CpuMemoryProcessRowItem? selectedWorkloadRow;

    [ObservableProperty] private string scenarioJson = "";
    [ObservableProperty] private string status = "Đang đọc bộ kịch bản.";
    [ObservableProperty] private bool busy;
    [ObservableProperty] private IReadOnlyList<PresetChoice<CpuMemoryPreset>> presets = [];
    [ObservableProperty] private CpuMemoryOverviewModel? overview;
    [ObservableProperty] private IReadOnlyList<CpuMemoryLogRow> log = [];
    [ObservableProperty] private IReadOnlyList<CpuMemoryBenchmarkRow> benchmarkRows = [];
    [ObservableProperty] private string reference = "";

    public SimulationActionVisual CurrentAction
    {
        get
        {
            var cur = Playback.CurrentSnapshot;
            if (cur is null || cur.Index == 0 || _comparison is null)
            {
                return SimulationActionNarrator.Describe(Area, null);
            }

            var ev = _comparison.Runs[0].Steps[cur.Index - 1].Event;
            return SimulationActionNarrator.Describe(Area, ev);
        }
    }

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);

    public QuizPromptVisual? CurrentQuiz => _currentQuiz;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var cur = Playback.CurrentSnapshot;
            if (cur is null || cur.Runs.Count == 0)
            {
                return [];
            }

            var best = cur.Runs.OrderBy(r => r.Memory.PageFaults).First();
            var worst = cur.Runs.OrderByDescending(r => r.Memory.PageFaults).First();
            var totalFaults = best.Memory.PageFaults;
            var totalAccess = best.Memory.AccessCount;
            return
            [
                new MetricCardVisual("LỖI TRANG TỐT NHẤT", $"{totalFaults} / {totalAccess}",
                    best.Memory.TlbHits > 0 ? $"TLB hit: {best.Memory.TlbHits}" : "trong 4 tổ hợp", MetricTone.Success),
                new MetricCardVisual("LỖI TRANG CAO NHẤT", $"{worst.Memory.PageFaults} / {totalAccess}",
                    "tổ hợp kém nhất bước này", worst.Memory.PageFaults > totalFaults ? MetricTone.Warning : MetricTone.Primary),
                new MetricCardVisual("TLB / PENALTY", $"TLB {_scenario?.Workload.TlbCapacity ?? TlbCapacity} · +{_scenario?.Workload.PageFaultPenalty ?? PageFaultPenalty}t",
                    "tham số của kết quả đã áp dụng", MetricTone.Primary)
            ];
        }
    }

    public IReadOnlyList<SimulationEvent> Events
    {
        get
        {
            var cur = Playback.CurrentSnapshot;
            if (cur is null || _comparison is null) return [];
            return _comparison.Runs[0].Steps.Take(cur.Index).Select(s => s.Event).Reverse().ToArray();
        }
    }

    public void AnswerQuiz(string option)
    {
        if (_currentQuiz is null || _currentQuiz.IsAnswered) return;
        var updated = _currentQuiz.Options.Select(o => o with { IsSelected = o.Key == option, IsRevealed = true }).ToArray();
        var correct = updated.FirstOrDefault(o => o.IsCorrect);
        _currentQuiz = _currentQuiz with
        {
            Options = updated,
            IsAnswered = true,
            Feedback = correct?.Key == option ? $"Chính xác! {correct?.Label}." : $"Đáp án đúng: {correct?.Label}."
        };
        OnPropertyChanged(nameof(CurrentQuiz));
    }

    public async Task InitializeAsync()
    {
        Busy = true;
        try
        {
            var files = Directory.GetFiles(Path.Combine(AssetsPath, "presets"), "*.json").Order(StringComparer.Ordinal);
            var list = new List<CpuMemoryPreset>();
            foreach (var file in files)
            {
                var json = await File.ReadAllTextAsync(file);
                var parsed = CpuMemoryFiles.ParseScenario(json);
                if (parsed.Scenario is { } scenario)
                {
                    list.Add(new(scenario.Name, json));
                }
            }

            Presets = list.Select(preset => new PresetChoice<CpuMemoryPreset>(preset.Name, preset.Name,
                "Kịch bản CPU–Memory có sẵn", preset)).ToArray();
            if (list.Count > 0)
            {
                await LoadPreset(list[0]);
            }
            else
            {
                Status = "Không tìm thấy preset hợp lệ. Hãy mở JSON hoặc thêm tiến trình.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = error.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private void AddWorkloadRow()
    {
        WorkloadRows.Add(new CpuMemoryProcessRowItem
        {
            ProcessId = $"P{WorkloadRows.Count + 1}",
            ArrivalTime = 0,
            PagesInput = "0, 1, 2, 1"
        });
    }

    [RelayCommand]
    private void RemoveWorkloadRow(CpuMemoryProcessRowItem? row)
    {
        var target = row ?? SelectedWorkloadRow;
        if (target is not null && WorkloadRows.Count > 1)
        {
            WorkloadRows.Remove(target);
        }
    }

    [RelayCommand]
    private async Task RandomizeWorkload()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var w = WorkloadGenerator.GenerateCpuMemoryWorkload(
            RandomSeed, processCount: 3, ticksPerProcess: 6,
            frameCount: FrameCount, quantum: (int)Math.Max(1, TimeQuantum),
            overhead: decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var ov) ? ov : 0m,
            tlbCapacity: TlbCapacity, pageFaultPenalty: PageFaultPenalty);
        LoadWorkloadIntoForm("Ngẫu nhiên #" + RandomSeed, w);
        await ApplyFormWorkload();
    }

    [RelayCommand]
    private async Task ApplyFormWorkload()
    {
        if (!TryBuildWorkloadFromForm(out var workload, out var error))
        {
            Status = error!;
            _configuration.FailDraft(error!);
            return;
        }

        var scenario = new CpuMemoryScenario(1, ScenarioName, workload!);
        ScenarioJson = CpuMemoryFiles.SerializeScenario(scenario);
        await ApplyScenario();
    }

    [RelayCommand]
    private async Task LoadPreset(CpuMemoryPreset preset)
    {
        ScenarioJson = preset.Json;
        var parsed = CpuMemoryFiles.ParseScenario(preset.Json);
        if (parsed.Scenario is { } sc)
        {
            LoadWorkloadIntoForm(sc.Name, sc.Workload);
        }
        await ApplyScenario();
    }

    [RelayCommand]
    private async Task OpenScenario()
    {
        var dialog = new OpenFileDialog { Filter = "Kịch bản JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            ScenarioJson = await File.ReadAllTextAsync(dialog.FileName);
            var parsed = CpuMemoryFiles.ParseScenario(ScenarioJson);
            if (parsed.Scenario is { } sc)
            {
                LoadWorkloadIntoForm(sc.Name, sc.Workload);
            }
            await ApplyScenario();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = error.Message;
        }
    }

    [RelayCommand]
    private async Task ApplyScenario()
    {
        Busy = true;
        try
        {
            var parsed = CpuMemoryFiles.ParseScenario(ScenarioJson);
            if (parsed.Scenario is not { } scenario)
            {
                Status = parsed.Error!.Message;
                _configuration.FailDraft(Status);
                return;
            }

            var ticket = _configuration.BeginApply(scenario.Workload);
            var result = await Task.Run(() => _study.Compare(scenario.Workload));
            if (result.Comparison is not { } comparison)
            {
                Status = string.Join(" • ", result.Errors.Select(error => error.Message));
                _configuration.FailApply(ticket, Status);
                return;
            }

            _comparison = comparison;
            _scenario = scenario;
            _configuration.CompleteApply(ticket, scenario.Workload);
            PresetChoice<CpuMemoryPreset>.SelectOnly(Presets, preset =>
            {
                var presetScenario = CpuMemoryFiles.ParseScenario(preset.Json).Scenario;
                return presetScenario is not null &&
                    SimulationResultExportService.ConfigurationEquals(presetScenario.Name, scenario.Name) &&
                    SimulationResultExportService.ConfigurationEquals(presetScenario.Workload, scenario.Workload);
            });
            Playback.Attach(comparison.CreatePlayback());
            Playback.CurrentStepPosition = scenario.ViewStep;
            Reference = DescribeReference(scenario, comparison);
            Status = $"Đã nạp {scenario.Name} · {comparison.StepCount} lượt mỗi tổ hợp.";
            RefreshSnapshot();
        }
        catch (InvalidOperationException error)
        {
            Status = $"Lỗi bất biến mô phỏng. {error.Message}";
            _configuration.FailDraft(Status);
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private async Task RunBenchmark()
    {
        Busy = true;
        Status = "Đang đo thời gian dựng trace…";
        try
        {
            var json = await File.ReadAllTextAsync(Path.Combine(AssetsPath, "config", "benchmark.json"));
            if (CpuMemoryFiles.ParseBenchmark(json) is not { } config)
            {
                Status = "Cấu hình benchmark cần đúng bốn cỡ N hợp lệ và khác nhau.";
                return;
            }

            BenchmarkRows = await Task.Run(() => _study.Benchmark(config));
            Status = $"Benchmark hoàn tất · seed {config.Seed} · {config.Repetitions} lần đo/cỡ N.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Status = error.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private async Task ExportBenchmark()
    {
        if (BenchmarkRows.Count == 0)
        {
            Status = "Chạy benchmark trước khi xuất.";
            return;
        }

        var dialog = new SaveFileDialog { FileName = "benchmark.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                await File.WriteAllTextAsync(dialog.FileName, CpuMemoryFiles.BenchmarkCsv(BenchmarkRows));
                Status = $"Đã xuất {dialog.FileName}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Status = error.Message;
            }
        }
    }

    [RelayCommand]
    private async Task ExportScenario()
    {
        if (_comparison is null || _scenario is null || Overview is null)
        {
            Status = "Tạo mô phỏng trước khi xuất.";
            return;
        }

        Playback.PauseCommand.Execute(null);
        var dialog = new OpenFolderDialog { Title = "Chọn thư mục chứa bộ kết quả" };
        if (dialog.ShowDialog() != true) return;

        Busy = true;
        var step = Playback.CurrentStepPosition;
        var directory = Path.Combine(dialog.FolderName, $"ossim-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        try
        {
            var png = CpuMemoryOverview.RenderPng(Overview);
            var trace = CpuMemoryFiles.TraceCsv(_comparison, step);
            var summary = CpuMemoryFiles.SummaryCsv(_comparison, step);
            var scenario = CpuMemoryFiles.SerializeScenario(_scenario with { ViewStep = step });
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(Path.Combine(directory, "comparison.png"), png);
            await File.WriteAllTextAsync(Path.Combine(directory, "trace.csv"), trace);
            await File.WriteAllTextAsync(Path.Combine(directory, "summary.csv"), summary);
            await File.WriteAllTextAsync(Path.Combine(directory, "scenario.json"), scenario);
            Status = $"Đã xuất bước {step} vào {directory}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = $"Xuất gián đoạn. {error.Message}";
        }
        finally
        {
            Busy = false;
        }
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
        foreach (var p in workload.Processes)
        {
            WorkloadRows.Add(new CpuMemoryProcessRowItem
            {
                ProcessId = p.Id,
                ArrivalTime = p.ArrivalTime,
                PagesInput = string.Join(", ", p.Pages)
            });
        }
    }

    private bool TryBuildWorkloadFromForm(out CpuMemoryWorkload? workload, out string? error)
    {
        if (!decimal.TryParse(ContextSwitchOverhead, NumberStyles.Number, CultureInfo.InvariantCulture, out var overhead))
        {
            workload = null;
            error = "Overhead phải là số không âm (dùng dấu chấm thập phân).";
            return false;
        }

        var processes = new List<ProcessWorkload>();
        foreach (var row in WorkloadRows)
        {
            var tokens = row.PagesInput.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var pages = new List<ulong>();
            foreach (var tok in tokens)
            {
                if (!ulong.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out var vpn))
                {
                    workload = null;
                    error = $"Tiến trình {row.ProcessId}: VPN '{tok}' không hợp lệ.";
                    return false;
                }
                pages.Add(vpn);
            }

            if (pages.Count == 0)
            {
                workload = null;
                error = $"Tiến trình {row.ProcessId} cần ít nhất 1 VPN.";
                return false;
            }

            processes.Add(new ProcessWorkload(row.ProcessId.Trim(), row.ArrivalTime, pages));
        }

        workload = new CpuMemoryWorkload(processes, FrameCount, TimeQuantum, overhead)
        {
            TlbCapacity = TlbCapacity,
            PageFaultPenalty = PageFaultPenalty
        };
        error = null;
        return true;
    }

    private bool TryGetCurrentWorkload(out CpuMemoryWorkload? workload, out string? error)
    {
        return TryBuildWorkloadFromForm(out workload, out error);
    }

    private bool TryGetCurrentWorkload(out CpuMemoryWorkload? workload) => TryGetCurrentWorkload(out workload, out _);

    private void OnWorkloadRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (CpuMemoryProcessRowItem row in e.OldItems) row.PropertyChanged -= OnWorkloadRowPropertyChanged;
        if (e.NewItems is not null)
            foreach (CpuMemoryProcessRowItem row in e.NewItems) row.PropertyChanged += OnWorkloadRowPropertyChanged;
        OnPropertyChanged(nameof(CanExportCurrentResult));
        RefreshConfigurationState();
    }

    private void OnWorkloadRowPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    { OnPropertyChanged(nameof(CanExportCurrentResult)); RefreshConfigurationState(); }

    partial void OnScenarioNameChanged(string value) => OnPropertyChanged(nameof(CanExportCurrentResult));
    partial void OnFrameCountChanged(int value) => OnPropertyChanged(nameof(CanExportCurrentResult));
    partial void OnTimeQuantumChanged(long value) => OnPropertyChanged(nameof(CanExportCurrentResult));
    partial void OnContextSwitchOverheadChanged(string value) => OnPropertyChanged(nameof(CanExportCurrentResult));
    partial void OnTlbCapacityChanged(int value) => OnPropertyChanged(nameof(CanExportCurrentResult));
    partial void OnPageFaultPenaltyChanged(int value) => OnPropertyChanged(nameof(CanExportCurrentResult));

    private void RefreshSnapshot()
    {
        var current = Playback.CurrentSnapshot;
        if (current is null || _comparison is null || _scenario is null) return;
        var comparison = _comparison;
        var variants = comparison.Runs.Select(Variant).ToArray();
        var rows = current.Runs.Select((state, index) => new CpuMemoryKpi(
            variants[index], state.Cpu.Time, state.Memory.PageFaults, state.Memory.AccessCount - state.Memory.PageFaults,
            state.Cpu.ContextSwitchCount, state.Cpu.Metrics?.AverageWaitingTime, state.Cpu.GanttSegments)).ToArray();
        var legend = comparison.Runs[0].Initial.Cpu.Processes.Select((process, index) =>
            new CpuMemoryLegend(process.Id, ProcessColors[index % ProcessColors.Length])).ToArray();
        Overview = new($"{_scenario.Name} · bước {current.Index}/{comparison.StepCount}",
            rows, legend, comparison.Runs.Max(run => run.Steps[^1].Snapshot.Cpu.Time));
        Log = Enumerable.Range(0, current.Index).Reverse().SelectMany(step => comparison.Runs.Select((run, index) =>
        {
            var access = run.Steps[step].Snapshot.Access!;
            return new CpuMemoryLogRow(variants[index], step + 1, access.Reference.Tick.StartTime,
                DisplayPage(access.Reference.Page),
                access.Outcome == OsSim.Domain.Memory.MemoryAccessOutcome.PageFault ? "Fault" : "Hit",
                access.FrameIndex, DisplayPage(access.EvictedPage));
        })).ToArray();

        _currentQuiz = current.Runs.Count >= 4
            ? new QuizPromptVisual(
                "Tổ hợp nào có ít lỗi trang nhất tới bước này?",
                variants.Select((v, idx) => new QuizOptionVisual(v, v,
                    current.Runs[idx].Memory.PageFaults == current.Runs.Min(r => r.Memory.PageFaults), false, false)).ToArray(),
                null, false)
            : null;

        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(Events));
        OnPropertyChanged(nameof(CurrentQuiz));
    }

    private static string DisplayPage(ProcessPage? page) =>
        page is null ? "—" : string.Create(CultureInfo.InvariantCulture, $"{page.ProcessId} / {page.VirtualPageNumber}");

    private static string Variant(CpuMemoryRun run) =>
        $"{(run.Scheduling == CpuAlgorithm.Fcfs ? "FCFS" : "RR")} × {run.Replacement.ToString().ToUpperInvariant()}";

    private static string DescribeReference(CpuMemoryScenario scenario, CpuMemoryComparison comparison)
    {
        if (scenario.ExpectedFaults is not { Count: 4 } expected) return "";
        var actual = comparison.Runs.Select(run => run.Steps[^1].Snapshot.Memory.PageFaults);
        var match = expected.SequenceEqual(actual) ? "Khớp" : "Lệch";
        return $"{match} đối chứng lỗi trang [{string.Join(", ", expected)}]. {scenario.Reference}";
    }
}
