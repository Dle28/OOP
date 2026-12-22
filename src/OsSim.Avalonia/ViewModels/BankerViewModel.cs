using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Avalonia.Playback;

namespace OsSim.Avalonia.ViewModels;

public sealed record BankerRowDisplay(string Id, string Allocation, string Max, string Need, string Finish);

public sealed partial class BankerMatrixRowItem : ObservableObject
{
    [ObservableProperty] private string processId = "P0";
    [ObservableProperty] private string allocationVector = "0, 0, 0";
    [ObservableProperty] private string maxVector = "0, 0, 0";
    [ObservableProperty] private string needPreview = "—";
    [ObservableProperty] private bool hasError;
}

public partial class BankerViewModel : ObservableObject, ISimulationAreaViewModel
{
    private readonly SimulationCatalog _catalog;
    private QuizPromptVisual? _currentQuiz;

    [ObservableProperty] private string resourceNamesInput = "A, B, C, D";
    [ObservableProperty] private string availableInput = "1, 5, 2, 0";
    [ObservableProperty] private string requestProcessId = "P1";
    [ObservableProperty] private string requestAmountsInput = "0, 0, 2, 0";
    [ObservableProperty] private string requestStatus = "Kiểm tra request trên bản sao trạng thái đầu vào.";
    [ObservableProperty] private bool showAllocationEdges = true;
    [ObservableProperty] private bool showNeedEdges = true;
    [ObservableProperty] private bool showEdgeLabels = true;
    [ObservableProperty] private bool liveFlowEnabled = true;
    [ObservableProperty] private int randomSeed = 77;
    [ObservableProperty] private bool randomPreferSafe = true;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc sửa ma trận trong Thiết lập kịch bản.";
    [ObservableProperty] private BankerRagGraphVisual resourceGraph = BankerRagProjector.Project(null);

    public BankerViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("safe");
    }

    public PlaybackController<BankerSnapshot> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.ResourceAllocation;
    public string Title => "Cấp phát tài nguyên · Banker";
    public string Subtitle => "Safety algorithm, kiểm tra Request và đồ thị Need/Allocation.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public IReadOnlyList<BankerPreset> Presets => SimulationPresets.Banker;
    public ObservableCollection<BankerMatrixRowItem> MatrixRows { get; } = [];
    public BankerSnapshot? Snapshot => Playback.CurrentSnapshot;
    public SimulationActionVisual CurrentAction => SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());
    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps => SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];

    public bool IsSafeState => Snapshot?.State == BankerRunState.Safe;
    public bool IsUnsafeState => Snapshot?.State == BankerRunState.Unsafe;
    public string SafeSequenceText => Snapshot?.SafeSequence.Count > 0
        ? string.Join(" → ", Snapshot.SafeSequence)
        : "Chưa có";
    public IReadOnlyList<string> SafeSequencePills => Snapshot?.SafeSequence ?? [];

    public IReadOnlyList<BankerRowDisplay> ProcessRows => Snapshot?.Processes.Select(p =>
        new BankerRowDisplay(p.Id, Fmt(Snapshot!.ResourceNames, p.Allocation), Fmt(Snapshot.ResourceNames, p.MaxDemand),
            Fmt(Snapshot.ResourceNames, p.Need), p.IsFinished ? "DONE" : "—")).ToArray() ?? [];

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var s = Snapshot;
            var st = s?.State switch { BankerRunState.Safe => "SAFE STATE", BankerRunState.Unsafe => "UNSAFE", BankerRunState.Running => "ĐANG CHẠY", _ => "—" };
            var tone = s?.State == BankerRunState.Safe ? MetricTone.Success : s?.State == BankerRunState.Unsafe ? MetricTone.Danger : MetricTone.Primary;
            return
            [
                new("TRẠNG THÁI", st, "Theo snapshot", tone),
                new("SAFE SEQUENCE", s?.SafeSequence.Count > 0 ? string.Join(" → ", s.SafeSequence) : "Chưa có", "Thứ tự an toàn", tone),
                new("WORK", s is null ? "—" : Fmt(s.ResourceNames, s.Work), s is null ? "" : $"Available: {Fmt(s.ResourceNames, s.Available)}", MetricTone.Primary)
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
        var p = SimulationPresets.Banker.FirstOrDefault(x => x.Key == key);
        if (p is null) return;
        ApplyInput(p.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void RandomizeMatrix()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        ApplyInput(WorkloadGenerator.GenerateBankerScenario(RandomSeed, 5, 3, RandomPreferSafe));
        CreateSimulation();
    }

    [RelayCommand]
    private void AddMatrixRow()
    {
        var n = Split(ResourceNamesInput).Length;
        var z = string.Join(", ", Enumerable.Repeat(0, Math.Max(1, n)));
        MatrixRows.Add(new BankerMatrixRowItem { ProcessId = $"P{MatrixRows.Count}", AllocationVector = z, MaxVector = z, NeedPreview = z });
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryBuild(out var input, out var err)) { StatusText = err!; return; }
        var res = _catalog.CreateBankerSession(input!);
        if (!res.Succeeded) { StatusText = string.Join(" · ", res.Errors.Select(e => e.Message)); return; }
        Playback.Attach(res.Session!);
        StatusText = $"Đã tạo Banker ({input!.Processes.Count} × {input.ResourceNames.Count}).";
        BuildQuiz();
        NotifyAll();
    }

    [RelayCommand]
    private void TestRequest()
    {
        if (!TryBuild(out var input, out var err)) { RequestStatus = err!; return; }
        if (!TryVec(RequestAmountsInput, input!.ResourceNames.Count, out var req)) { RequestStatus = "Vector request không hợp lệ."; return; }
        var res = _catalog.TestBankerRequest(input, new BankerResourceRequest(RequestProcessId, req));
        RequestStatus = res.Succeeded ? res.Message : string.Join(" · ", res.Errors.Select(e => e.Message));
    }

    private void ApplyInput(BankerInput input)
    {
        ResourceNamesInput = string.Join(", ", input.ResourceNames);
        AvailableInput = string.Join(", ", input.Available);
        MatrixRows.Clear();
        foreach (var p in input.Processes)
        {
            var need = p.MaxDemand.Select((m, i) => m - p.Allocation[i]);
            MatrixRows.Add(new BankerMatrixRowItem
            {
                ProcessId = p.Id,
                AllocationVector = string.Join(", ", p.Allocation),
                MaxVector = string.Join(", ", p.MaxDemand),
                NeedPreview = string.Join(", ", need)
            });
        }
        RequestProcessId = input.Processes.FirstOrDefault()?.Id ?? "P0";
        RequestAmountsInput = string.Join(", ", Enumerable.Repeat(0, input.ResourceNames.Count));
    }

    private bool TryBuild(out BankerInput? input, out string? error)
    {
        var names = Split(ResourceNamesInput);
        if (names.Length == 0 || !TryVec(AvailableInput, names.Length, out var avail))
        { input = null; error = "Tên tài nguyên hoặc Available không hợp lệ."; return false; }
        var procs = new List<BankerProcessInput>();
        foreach (var r in MatrixRows)
        {
            if (!TryVec(r.AllocationVector, names.Length, out var alloc) || !TryVec(r.MaxVector, names.Length, out var max))
            { r.HasError = true; input = null; error = $"Dòng {r.ProcessId} sai kích thước vector."; return false; }
            r.HasError = alloc.Where((a, i) => a > max[i]).Any();
            r.NeedPreview = r.HasError ? "Lỗi" : string.Join(", ", max.Select((m, i) => m - alloc[i]));
            procs.Add(new BankerProcessInput(r.ProcessId.Trim(), alloc, max));
        }
        input = new BankerInput(names, avail, procs); error = null; return true;
    }

    private static string[] Split(string s) => s.Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static bool TryVec(string s, int n, out int[] v)
    {
        var toks = Split(s);
        v = new int[n];
        if (toks.Length != n) return false;
        for (var i = 0; i < n; i++) if (!int.TryParse(toks[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i]) || v[i] < 0) return false;
        return true;
    }
    private static string Fmt(IReadOnlyList<string> names, IReadOnlyList<int> vals) => string.Join("  ", vals.Select((v, i) => $"{names[i]}:{v}"));

    private void BuildQuiz()
    {
        var s = Snapshot;
        if (s is null) { _currentQuiz = null; return; }
        _currentQuiz = new("Kết luận trạng thái Banker?",
        [
            new("safe", "An toàn (Safe)", s.State == BankerRunState.Safe, false, false),
            new("unsafe", "Không an toàn (Unsafe)", s.State == BankerRunState.Unsafe, false, false)
        ], null, false);
    }

    private void OnSnapshotUpdated() { BuildQuiz(); NotifyAll(); }

    partial void OnShowAllocationEdgesChanged(bool value) => RefreshRag();
    partial void OnShowNeedEdgesChanged(bool value) => RefreshRag();

    private void RefreshRag()
    {
        ResourceGraph = BankerRagProjector.Project(Snapshot, ShowAllocationEdges, ShowNeedEdges);
    }

    private void NotifyAll()
    {
        RefreshRag();
        OnPropertyChanged(nameof(Snapshot)); OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction)); OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz)); OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(IsSafeState)); OnPropertyChanged(nameof(IsUnsafeState));
        OnPropertyChanged(nameof(SafeSequenceText)); OnPropertyChanged(nameof(SafeSequencePills));
        OnPropertyChanged(nameof(ProcessRows)); OnPropertyChanged(nameof(Events));
    }
}
