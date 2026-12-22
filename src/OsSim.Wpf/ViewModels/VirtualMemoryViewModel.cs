using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;
using OsSim.Wpf.Playback;

namespace OsSim.Wpf.ViewModels;

public partial class VirtualMemoryViewModel : ObservableObject, ISimulationAreaViewModel
{
    private const int MaximumVisibleReferences = 16;
    private readonly SimulationCatalog _catalog;
    private IReadOnlyList<ulong> _referenceAddresses = [];
    private IReadOnlyList<MemoryAccessKind>? _accessKinds;
    private MemoryAccessOutcome?[] _referenceOutcomes = [];
    private int _activePageSize = 1;
    private QuizPromptVisual? _currentQuiz;

    [ObservableProperty] private string addressInput = "0, 4, 0, 8, 12, 4, 16, 0";
    [ObservableProperty] private string accessKindsInput = string.Empty;
    [ObservableProperty] private int virtualAddressBits = 16;
    [ObservableProperty] private int pageSize = 4;
    [ObservableProperty] private int frameCount = 4;
    [ObservableProperty] private int tlbCapacity = 2;
    [ObservableProperty] private PageReplacementAlgorithm selectedAlgorithm = PageReplacementAlgorithm.Lru;
    [ObservableProperty] private int randomSeed = 101;
    [ObservableProperty] private bool randomLocality = true;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc mở Thiết lập kịch bản.";

    public VirtualMemoryViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        Playback = new PlaybackController<VirtualMemorySnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("tlb");
    }

    public PlaybackController<VirtualMemorySnapshot> Playback { get; }
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Memory;
    public string Title => "Bộ nhớ ảo";
    public string Subtitle => "Sơ đồ rẽ nhánh TLB → Bảng trang → Swap, bit R/M và Enhanced Clock.";
    public string VirtualClockLabel => Snapshot is null ? "lượt 0" : $"lượt {Snapshot.AccessIndex}";

    public IReadOnlyList<VirtualMemoryPreset> Presets => SimulationPresets.VirtualMemory;

    public IReadOnlyList<SelectionOption<PageReplacementAlgorithm>> Algorithms { get; } =
    [
        new(PageReplacementAlgorithm.Fifo, "FIFO"),
        new(PageReplacementAlgorithm.Lru, "LRU"),
        new(PageReplacementAlgorithm.Optimal, "Optimal (offline)"),
        new(PageReplacementAlgorithm.Clock, "Clock (cơ hội thứ 2)"),
        new(PageReplacementAlgorithm.EnhancedClock, "Enhanced Clock (R, M)")
    ];

    public VirtualMemorySnapshot? Snapshot => Playback.CurrentSnapshot;

    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);

    public QuizPromptVisual? CurrentQuiz => _currentQuiz;

    public MemoryAccessOutcome? CurrentOutcome => Snapshot?.Outcome;
    public string VirtualAddressText => Snapshot?.VirtualAddress?.ToString() ?? "—";
    public string VpnOffsetText => Snapshot?.VirtualPageNumber is { } vpn
        ? $"VPN {vpn} · +{Snapshot.Offset}"
        : "VPN / Offset";
    public string PhysicalAddressText => Snapshot?.FrameIndex is { } pfn
        ? $"PFN {pfn} · PA {Snapshot.PhysicalAddress}"
        : "PFN + Offset";

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var metrics = Snapshot?.Metrics;
            var accesses = metrics?.AccessCount ?? 0;
            var hits = metrics is null ? 0 : metrics.TlbHits + metrics.PageTableHits;
            var faults = metrics?.PageFaults ?? 0;
            return
            [
                new MetricCardVisual("TỶ LỆ HIT", Ratio(hits, accesses),
                    accesses == 0 ? "TLB + bảng trang" : $"TLB {metrics!.TlbHits} · PT {metrics.PageTableHits}", MetricTone.Success),
                new MetricCardVisual("LỖI TRANG", Ratio(faults, accesses),
                    accesses == 0 ? "Chưa truy cập" : $"{faults} / {accesses} lượt", MetricTone.Warning),
                new MetricCardVisual("THAY TRANG / DIRTY", metrics?.Replacements.ToString() ?? "—",
                    metrics is null ? "—" : $"dirty {metrics.DirtyEvictions} · clean {metrics.CleanEvictions}", MetricTone.Primary)
            ];
        }
    }

    public string ReferenceSequenceCaption
    {
        get
        {
            if (_referenceAddresses.Count == 0) return "Chưa có chuỗi tham chiếu.";
            var (start, end) = GetVisibleReferenceRange();
            return end - start == _referenceAddresses.Count
                ? $"{_referenceAddresses.Count} lượt truy cập · bấm ô để nhảy tới"
                : $"Hiển thị {start + 1}–{end} / {_referenceAddresses.Count} lượt";
        }
    }

    public IReadOnlyList<MemoryReferenceVisual> ReferenceSequence
    {
        get
        {
            var (start, end) = GetVisibleReferenceRange();
            var processed = Snapshot?.Metrics.AccessCount ?? 0;
            var currentIndex = processed - 1;
            var pSize = (ulong)Math.Max(1, _activePageSize);
            return Enumerable.Range(start, end - start).Select(index =>
            {
                var outcome = index < _referenceOutcomes.Length ? _referenceOutcomes[index] : null;
                var current = index == currentIndex;
                return new MemoryReferenceVisual(
                    index + 1,
                    _referenceAddresses[index],
                    _referenceAddresses[index] / pSize,
                    ReferenceOutcomeLabel(outcome),
                    current,
                    outcome is MemoryAccessOutcome.TlbHit or MemoryAccessOutcome.PageTableHit,
                    outcome == MemoryAccessOutcome.PageFault,
                    current ? Snapshot?.AccessIndex ?? -1 : -1);
            }).ToArray();
        }
    }

    public IReadOnlyList<MemoryFrameVisual> FrameCards
    {
        get
        {
            var snapshot = Snapshot;
            if (snapshot is null) return [];
            var currentAccessTime = Math.Max(0, snapshot.AccessIndex - 1);
            var replacedFrame = snapshot.Events.Any(item => item.VirtualTime == currentAccessTime && item.Code == "PAGE_REPLACEMENT")
                ? snapshot.FrameIndex
                : null;
            return snapshot.Frames.Select(frame => new MemoryFrameVisual(
                frame.Index,
                frame.VirtualPageNumber is { } page ? $"Trang {page}" : "Trống",
                frame.VirtualPageNumber is null
                    ? "Frame trống"
                    : $"R={(frame.Referenced ? 1 : 0)} · M={(frame.Dirty ? 1 : 0)}",
                frame.VirtualPageNumber is null,
                frame.Index == snapshot.FrameIndex,
                frame.Index == replacedFrame,
                frame.Index == snapshot.FrameIndex ? snapshot.AccessIndex : -1)).ToArray();
        }
    }

    public IReadOnlyList<PageTableEntry> PageTable => Snapshot?.PageTable ?? [];
    public IReadOnlyList<TlbEntry> Tlb => Snapshot?.Tlb ?? [];
    public IReadOnlyList<ulong> SwapPages => Snapshot?.SwapPages ?? [];

    public string SwapSummary => Snapshot is null
        ? "Chưa có dữ liệu swap."
        : $"{Snapshot.SwapPages.Count} trang · in {Snapshot.Metrics.SwapIns} / out {Snapshot.Metrics.SwapOuts}";

    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];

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

    [RelayCommand]
    private void SelectReference(MemoryReferenceVisual reference)
    {
        Playback.PauseCommand.Execute(null);
        Playback.CurrentStepPosition = Math.Clamp(reference.Position, 0, Playback.TimelineMaximum);
    }

    [RelayCommand]
    private void LoadPreset(string presetKey)
    {
        var preset = SimulationPresets.VirtualMemory.FirstOrDefault(p => p.Key == presetKey);
        if (preset is null) return;
        ApplyInput(preset.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void RandomizeTrace()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var (addresses, kinds) = WorkloadGenerator.GenerateVirtualMemoryTrace(
            RandomSeed, 18, Math.Max(1, PageSize), totalPages: 8, useLocality: RandomLocality, writeProbability: 0.3);
        AddressInput = string.Join(", ", addresses);
        AccessKindsInput = string.Join("", kinds.Select(k => k == MemoryAccessKind.Write ? 'W' : 'R'));
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            StatusText = error!.Message;
            return;
        }

        var result = _catalog.CreateVirtualMemorySession(input!);
        if (!result.Succeeded)
        {
            StatusText = string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
            return;
        }

        _referenceAddresses = Array.AsReadOnly(input!.VirtualAddresses.ToArray());
        _accessKinds = input.AccessKinds;
        _referenceOutcomes = new MemoryAccessOutcome?[_referenceAddresses.Count];
        _activePageSize = input.PageSize;
        Playback.Attach(result.Session!);
        var algorithmLabel = Algorithms.Single(option => option.Value == SelectedAlgorithm).Label;
        StatusText = $"Đã tạo {algorithmLabel} ({input.VirtualAddresses.Count} lượt).";
        BuildQuiz();
        NotifySnapshotProperties();
    }

    [RelayCommand]
    private void ExportJson()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            StatusText = error!.Message;
            return;
        }

        var dialog = new SaveFileDialog { FileName = "memory-scenario.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, ScenarioJsonFiles.SerializeVirtualMemory("Memory Scenario", input!));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
    }

    [RelayCommand]
    private void ImportJson()
    {
        var dialog = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        var parsed = ScenarioJsonFiles.ParseVirtualMemory(File.ReadAllText(dialog.FileName));
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được JSON.";
            return;
        }

        ApplyInput(parsed.Input);
        CreateSimulation();
    }

    private void ApplyInput(VirtualMemoryInput input)
    {
        AddressInput = string.Join(", ", input.VirtualAddresses);
        AccessKindsInput = input.AccessKinds is { Count: > 0 } kinds
            ? string.Join("", kinds.Select(k => k == MemoryAccessKind.Write ? 'W' : 'R'))
            : string.Empty;
        VirtualAddressBits = input.VirtualAddressBits;
        PageSize = input.PageSize;
        FrameCount = input.FrameCount;
        TlbCapacity = input.TlbCapacity;
        SelectedAlgorithm = input.ReplacementAlgorithm;
    }

    private bool TryBuildInput(out VirtualMemoryInput? input, out SimulationError? error)
    {
        var addresses = new List<ulong>();
        var tokens = AddressInput.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            var parsed = token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? ulong.TryParse(token[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hx) ? hx : (ulong?)null
                : ulong.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec) ? dec : null;
            if (parsed is null)
            {
                input = null;
                error = new SimulationError(SimulationErrorCode.InvalidInput, $"Địa chỉ '{token}' không hợp lệ.");
                return false;
            }
            addresses.Add(parsed.Value);
        }

        IReadOnlyList<MemoryAccessKind>? kinds = null;
        if (!string.IsNullOrWhiteSpace(AccessKindsInput))
        {
            var letters = AccessKindsInput.Where(c => c is 'R' or 'r' or 'W' or 'w').ToArray();
            if (letters.Length != addresses.Count)
            {
                input = null;
                error = new SimulationError(SimulationErrorCode.InvalidInput,
                    $"Chuỗi R/W có {letters.Length} ký tự nhưng cần khớp {addresses.Count} địa chỉ.");
                return false;
            }
            kinds = letters.Select(c => c is 'W' or 'w' ? MemoryAccessKind.Write : MemoryAccessKind.Read).ToArray();
        }

        input = new VirtualMemoryInput(addresses, VirtualAddressBits, PageSize, FrameCount, SelectedAlgorithm, TlbCapacity)
        {
            AccessKinds = kinds
        };
        error = null;
        return true;
    }

    private void BuildQuiz()
    {
        var snap = Snapshot;
        if (snap?.Outcome is not { } outcome)
        {
            _currentQuiz = null;
            return;
        }

        _currentQuiz = new QuizPromptVisual(
            $"Lượt truy cập VPN {snap.VirtualPageNumber} vừa kết thúc thế nào?",
            [
                new QuizOptionVisual("tlb", "TLB Hit (nhanh nhất)", outcome == MemoryAccessOutcome.TlbHit, false, false),
                new QuizOptionVisual("pt", "Page Table Hit", outcome == MemoryAccessOutcome.PageTableHit, false, false),
                new QuizOptionVisual("fault", "Page Fault (nạp/thay)", outcome == MemoryAccessOutcome.PageFault, false, false)
            ], null, false);
    }

    private void OnSnapshotUpdated()
    {
        UpdateReferenceOutcomes();
        BuildQuiz();
        NotifySnapshotProperties();
    }

    private void NotifySnapshotProperties()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(CurrentOutcome));
        OnPropertyChanged(nameof(VirtualAddressText));
        OnPropertyChanged(nameof(VpnOffsetText));
        OnPropertyChanged(nameof(PhysicalAddressText));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(ReferenceSequenceCaption));
        OnPropertyChanged(nameof(ReferenceSequence));
        OnPropertyChanged(nameof(FrameCards));
        OnPropertyChanged(nameof(PageTable));
        OnPropertyChanged(nameof(Tlb));
        OnPropertyChanged(nameof(SwapPages));
        OnPropertyChanged(nameof(SwapSummary));
        OnPropertyChanged(nameof(Events));
    }

    private void UpdateReferenceOutcomes()
    {
        var snapshot = Snapshot;
        var processed = snapshot?.Metrics.AccessCount ?? 0;
        if (processed > 0 && snapshot?.Outcome is { } currentOutcome && processed <= _referenceOutcomes.Length)
        {
            _referenceOutcomes[processed - 1] = currentOutcome;
        }

        for (var index = processed; index < _referenceOutcomes.Length; index++)
        {
            _referenceOutcomes[index] = null;
        }
    }

    private (int Start, int End) GetVisibleReferenceRange()
    {
        var count = _referenceAddresses.Count;
        if (count <= MaximumVisibleReferences) return (0, count);
        var currentIndex = Math.Clamp((Snapshot?.Metrics.AccessCount ?? 0) - 1, 0, count - 1);
        var start = Math.Clamp(currentIndex - MaximumVisibleReferences / 2, 0, count - MaximumVisibleReferences);
        return (start, start + MaximumVisibleReferences);
    }

    private static string Ratio(int count, int total) => total == 0 ? "—" : $"{100d * count / total:F1}%";

    private static string ReferenceOutcomeLabel(MemoryAccessOutcome? outcome) => outcome switch
    {
        MemoryAccessOutcome.TlbHit => "TLB",
        MemoryAccessOutcome.PageTableHit => "PT",
        MemoryAccessOutcome.PageFault => "FAULT",
        _ => "CHỜ"
    };
}
