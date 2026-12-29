using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;
using OsSim.Avalonia.Playback;

namespace OsSim.Avalonia.ViewModels;

public sealed record VmReferenceItem(int Position, ulong Vpn, string Label, string BgHex, string BorderHex);
public sealed record VmFrameItem(string Label, string PageText, string BitsText, string BgHex, string BorderHex);

public partial class VirtualMemoryViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private readonly ISimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<VirtualMemoryInput> _configuration;
    private IReadOnlyList<ulong> _addresses = [];
    private MemoryAccessOutcome?[] _outcomes = [];
    private int _activePageSize = 4;
    private QuizPromptVisual? _currentQuiz;
    private VirtualMemoryInput? _simulationInput;

    [ObservableProperty] private string addressInput = "0, 4, 0, 8, 12, 4, 16, 0";
    [ObservableProperty] private string accessKindsInput = "";
    [ObservableProperty] private int virtualAddressBits = 16;
    [ObservableProperty] private int pageSize = 4;
    [ObservableProperty] private int frameCount = 4;
    [ObservableProperty] private int tlbCapacity = 2;
    [ObservableProperty] private PageReplacementAlgorithm selectedAlgorithm = PageReplacementAlgorithm.Lru;
    [ObservableProperty] private int randomSeed = 101;
    [ObservableProperty] private bool randomLocality = true;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc mở Thiết lập kịch bản.";

    public VirtualMemoryViewModel(ISimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.ReplacementAlgorithm} · {input.VirtualAddresses.Count} truy cập · {input.FrameCount} frames · TLB {input.TlbCapacity}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName is nameof(AddressInput) or nameof(AccessKindsInput) or nameof(VirtualAddressBits) or nameof(PageSize) or nameof(FrameCount) or nameof(TlbCapacity) or nameof(SelectedAlgorithm))
            {
                if (TryBuildInput(out var current, out var error)) _configuration.ObserveDraft(current!);
                else _configuration.FailDraft(error ?? "Cấu hình bộ nhớ ảo không hợp lệ.");
            }
        };
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        Themes.AppTheme.ThemeChanged += NotifyAll;
        LoadPreset("tlb");
    }

    public PlaybackController<VirtualMemorySnapshot> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Memory;
    public string Title => "Bộ nhớ ảo";
    public string Subtitle => "Dịch địa chỉ TLB → Bảng trang → Swap, bit R/M và Enhanced Clock.";
    public string VirtualClockLabel => Snapshot is null ? "lượt 0" : $"lượt {Snapshot.AccessIndex}";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;
    public IReadOnlyList<PresetChoice<VirtualMemoryPreset>> Presets { get; } = SimulationPresets.VirtualMemory
        .Select(preset => new PresetChoice<VirtualMemoryPreset>(preset.Key, preset.Label, preset.Description, preset)).ToArray();
    public IReadOnlyList<SelectionOption<PageReplacementAlgorithm>> Algorithms { get; } =
    [
        new(PageReplacementAlgorithm.Fifo, "FIFO"),
        new(PageReplacementAlgorithm.Lru, "LRU"),
        new(PageReplacementAlgorithm.Optimal, "Optimal"),
        new(PageReplacementAlgorithm.Clock, "Clock"),
        new(PageReplacementAlgorithm.EnhancedClock, "Enhanced Clock (R, M)")
    ];

    public VirtualMemorySnapshot? Snapshot => Playback.CurrentSnapshot;
    public bool CanExportResult(string target) => target == "default" && Snapshot is not null &&
        TryBuildInput(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_simulationInput, current);

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target != "default") { error = "Không hỗ trợ loại kết quả yêu cầu."; return false; }
        if (!TryBuildInput(out var input, out error)) return false;
        if (Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_simulationInput, input))
        { error = "Workload hoặc tham số đã đổi. Hãy tạo lại mô phỏng trước khi xuất."; return false; }
        data = new("virtual-memory", "Virtual Memory", _simulationInput!, Snapshot);
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult));
    }
    public SimulationActionVisual CurrentAction => SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());
    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps => SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];
    public IReadOnlyList<PageTableEntry> PageTable => Snapshot?.PageTable ?? [];
    public IReadOnlyList<TlbEntry> Tlb => Snapshot?.Tlb ?? [];
    public IReadOnlyList<ulong> SwapPages => Snapshot?.SwapPages ?? [];
    public string SwapSummary => Snapshot is null ? "" : $"{Snapshot.SwapPages.Count} trang · in {Snapshot.Metrics.SwapIns} / out {Snapshot.Metrics.SwapOuts}";

    public string TranslationFlowSummary => Snapshot?.VirtualAddress is not { } va
        ? "Chờ lượt truy cập đầu tiên…"
        : Snapshot.Outcome switch
        {
            MemoryAccessOutcome.TlbHit => $"VA {va} → VPN {Snapshot.VirtualPageNumber} +{Snapshot.Offset}  ══[TLB HIT đi tắt]══►  PFN {Snapshot.FrameIndex} (PA {Snapshot.PhysicalAddress})",
            MemoryAccessOutcome.PageTableHit => $"VA {va} → TLB Miss → [PT HIT] → PFN {Snapshot.FrameIndex} (PA {Snapshot.PhysicalAddress})",
            _ => $"VA {va} → TLB Miss → PT Miss → [PAGE FAULT / SWAP] → PFN {Snapshot.FrameIndex} (PA {Snapshot.PhysicalAddress})"
        };

    public string TranslationBannerBg => Snapshot?.Outcome switch
    {
        MemoryAccessOutcome.TlbHit => Themes.AppTheme.Pick("#E6F7F0", "#122F28"),
        MemoryAccessOutcome.PageTableHit => Themes.AppTheme.Pick("#FEF3E2", "#332512"),
        MemoryAccessOutcome.PageFault => Themes.AppTheme.Pick("#FEECEF", "#381822"),
        _ => Themes.AppTheme.Pick("#F0F2FC", "#1E2538")
    };

    public IReadOnlyList<VmReferenceItem> References => Enumerable.Range(0, _addresses.Count).Select(i =>
    {
        var dark = Themes.AppTheme.IsDark;
        var o = i < _outcomes.Length ? _outcomes[i] : null;
        var current = i == (Snapshot?.Metrics.AccessCount ?? 0) - 1;
        var bg = o is MemoryAccessOutcome.TlbHit or MemoryAccessOutcome.PageTableHit
            ? (dark ? "#122F28" : "#E6F7F0")
            : o == MemoryAccessOutcome.PageFault
                ? (dark ? "#381822" : "#FEECEF")
                : (dark ? "#1E2538" : "#F3F5FC");
        var border = current
            ? (dark ? "#818CF8" : "#4338CA")
            : o is MemoryAccessOutcome.TlbHit or MemoryAccessOutcome.PageTableHit
                ? (dark ? "#34D399" : "#059669")
                : o == MemoryAccessOutcome.PageFault
                    ? (dark ? "#FB7185" : "#BE123C")
                    : (dark ? "#2A334B" : "#DCE2F0");
        var lbl = o switch { MemoryAccessOutcome.TlbHit => "TLB", MemoryAccessOutcome.PageTableHit => "PT", MemoryAccessOutcome.PageFault => "FAULT", _ => "CHỜ" };
        return new VmReferenceItem(i + 1, _addresses[i] / (ulong)Math.Max(1, _activePageSize), lbl, bg, border);
    }).ToArray();

    public IReadOnlyList<VmFrameItem> FrameCards => Snapshot?.Frames.Select(f =>
    {
        var dark = Themes.AppTheme.IsDark;
        var cur = f.Index == Snapshot.FrameIndex;
        return new VmFrameItem($"F{f.Index}", f.VirtualPageNumber is { } p ? $"Trang {p}" : "Trống",
            f.VirtualPageNumber is null ? "Frame trống" : $"R={(f.Referenced ? 1 : 0)} · M={(f.Dirty ? 1 : 0)}",
            cur ? (dark ? "#252A4A" : "#ECEAFF") : (dark ? "#1E2538" : "#F3F5FC"),
            cur ? (dark ? "#818CF8" : "#4338CA") : (dark ? "#2A334B" : "#DCE2F0"));
    }).ToArray() ?? [];

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var m = Snapshot?.Metrics;
            var acc = m?.AccessCount ?? 0;
            var hit = m is null ? 0 : m.TlbHits + m.PageTableHits;
            return
            [
                new("TỶ LỆ HIT", acc == 0 ? "—" : $"{100d * hit / acc:F1}%", m is null ? "—" : $"TLB {m.TlbHits} · PT {m.PageTableHits}", MetricTone.Success),
                new("LỖI TRANG", acc == 0 ? "—" : $"{100d * m!.PageFaults / acc:F1}%", m is null ? "—" : $"{m.PageFaults}/{acc}", MetricTone.Warning),
                new("THAY / DIRTY", m?.Replacements.ToString() ?? "—", m is null ? "—" : $"dirty {m.DirtyEvictions} · clean {m.CleanEvictions}", MetricTone.Primary)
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
    private void SelectReference(VmReferenceItem item)
    {
        Playback.PauseCommand.Execute(null);
        Playback.CurrentStepPosition = Math.Clamp(item.Position, 0, Playback.TimelineMaximum);
    }

    [RelayCommand]
    private void LoadPreset(string key)
    {
        var p = SimulationPresets.VirtualMemory.FirstOrDefault(x => x.Key == key);
        if (p is null) return;
        AddressInput = string.Join(", ", p.Input.VirtualAddresses);
        AccessKindsInput = p.Input.AccessKinds is { Count: > 0 } k ? string.Join("", k.Select(x => x == MemoryAccessKind.Write ? 'W' : 'R')) : "";
        VirtualAddressBits = p.Input.VirtualAddressBits; PageSize = p.Input.PageSize; FrameCount = p.Input.FrameCount;
        TlbCapacity = p.Input.TlbCapacity; SelectedAlgorithm = p.Input.ReplacementAlgorithm;
        CreateSimulation();
    }

    [RelayCommand]
    private void RandomizeTrace()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var (addr, kinds) = WorkloadGenerator.GenerateVirtualMemoryTrace(RandomSeed, 16, Math.Max(1, PageSize), 8, RandomLocality, 0.3);
        AddressInput = string.Join(", ", addr);
        AccessKindsInput = string.Join("", kinds.Select(k => k == MemoryAccessKind.Write ? 'W' : 'R'));
        CreateSimulation();
    }

    public bool TryExportScenarioJson(out string? json, out string? error)
    {
        json = null;
        if (!TryBuildInput(out var input, out error)) { StatusText = error!; return false; }
        json = ScenarioJsonFiles.SerializeVirtualMemory("Virtual Memory Scenario", input!);
        return true;
    }

    public void ImportScenarioJson(string json)
    {
        var parsed = ScenarioJsonFiles.ParseVirtualMemory(json);
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được kịch bản JSON.";
            return;
        }
        var input = parsed.Input;
        AddressInput = string.Join(", ", input.VirtualAddresses);
        AccessKindsInput = input.AccessKinds is { Count: > 0 } k
            ? string.Join("", k.Select(x => x == MemoryAccessKind.Write ? 'W' : 'R')) : "";
        VirtualAddressBits = input.VirtualAddressBits;
        PageSize = input.PageSize;
        FrameCount = input.FrameCount;
        TlbCapacity = input.TlbCapacity;
        SelectedAlgorithm = input.ReplacementAlgorithm;
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryBuildInput(out var input, out var error)) { StatusText = error!; _configuration.FailDraft(error!); return; }
        var ticket = _configuration.BeginApply(input!);
        var res = _catalog.CreateVirtualMemorySession(input!);
        if (!res.Succeeded)
        {
            var message = string.Join(" · ", res.Errors.Select(e => e.Message));
            StatusText = message; _configuration.FailApply(ticket, message); return;
        }
        _simulationInput = input;
        _configuration.CompleteApply(ticket, input!);
        PresetChoice<VirtualMemoryPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, input));
        _addresses = input!.VirtualAddresses;
        _outcomes = new MemoryAccessOutcome?[_addresses.Count]; _activePageSize = input.PageSize;
        Playback.Attach(res.Session!);
        StatusText = $"Đã tạo {input.ReplacementAlgorithm} ({_addresses.Count} lượt).";
        BuildQuiz();
        NotifyAll();
    }

    private bool TryBuildInput(out VirtualMemoryInput? input, out string? error)
    {
        var addrs = new List<ulong>();
        foreach (var tok in AddressInput.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            var ok = tok.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? ulong.TryParse(tok[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hx) ? (ulong?)hx : null
                : ulong.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec) ? dec : null;
            if (ok is null) { input = null; error = $"Địa chỉ '{tok}' không hợp lệ."; return false; }
            addrs.Add(ok.Value);
        }
        IReadOnlyList<MemoryAccessKind>? kinds = null;
        if (!string.IsNullOrWhiteSpace(AccessKindsInput))
        {
            if (AccessKindsInput.Any(c => !char.IsWhiteSpace(c) && c is not ('R' or 'r' or 'W' or 'w')))
            { input = null; error = "Chuỗi R/W chỉ được chứa R hoặc W."; return false; }
            var chars = AccessKindsInput.Where(c => c is 'R' or 'r' or 'W' or 'w').ToArray();
            if (chars.Length != addrs.Count) { input = null; error = $"Cờ R/W ({chars.Length}) không khớp số địa chỉ ({addrs.Count})."; return false; }
            kinds = chars.Select(c => c is 'W' or 'w' ? MemoryAccessKind.Write : MemoryAccessKind.Read).ToArray();
        }
        input = new VirtualMemoryInput(addrs, VirtualAddressBits, PageSize, FrameCount, SelectedAlgorithm, TlbCapacity) { AccessKinds = kinds };
        error = null;
        return true;
    }

    private void BuildQuiz()
    {
        var s = Snapshot;
        if (s?.Outcome is not { } o) { _currentQuiz = null; return; }
        _currentQuiz = new($"Lượt VPN {s.VirtualPageNumber} vừa kết thúc thế nào?",
        [
            new("tlb", "TLB Hit", o == MemoryAccessOutcome.TlbHit, false, false),
            new("pt", "Page Table Hit", o == MemoryAccessOutcome.PageTableHit, false, false),
            new("fault", "Page Fault", o == MemoryAccessOutcome.PageFault, false, false)
        ], null, false);
    }

    private void OnSnapshotUpdated()
    {
        var s = Snapshot;
        var count = s?.Metrics.AccessCount ?? 0;
        if (count > 0 && s?.Outcome is { } o && count <= _outcomes.Length) _outcomes[count - 1] = o;
        for (var i = count; i < _outcomes.Length; i++) _outcomes[i] = null;
        BuildQuiz();
        NotifyAll();
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Snapshot)); OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction)); OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz)); OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(TranslationFlowSummary)); OnPropertyChanged(nameof(TranslationBannerBg));
        OnPropertyChanged(nameof(References)); OnPropertyChanged(nameof(FrameCards));
        OnPropertyChanged(nameof(PageTable)); OnPropertyChanged(nameof(Tlb));
        OnPropertyChanged(nameof(SwapPages)); OnPropertyChanged(nameof(SwapSummary));
        OnPropertyChanged(nameof(Events));
    }
}
