using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Wpf.Playback;

namespace OsSim.Wpf.ViewModels;

public sealed partial class BankerMatrixRowItem : ObservableObject
{
    [ObservableProperty] private string processId = "P0";
    [ObservableProperty] private string allocationVector = "0, 0, 0";
    [ObservableProperty] private string maxVector = "0, 0, 0";
    [ObservableProperty] private string needPreview = "—";
    [ObservableProperty] private bool hasValidationError;
    [ObservableProperty] private string validationMessage = string.Empty;

    public void ValidateAgainst(int resourceCount)
    {
        if (!TryParse(AllocationVector, resourceCount, out var alloc) ||
            !TryParse(MaxVector, resourceCount, out var max))
        {
            HasValidationError = true;
            NeedPreview = "Lỗi";
            ValidationMessage = $"Cần {resourceCount} số nguyên không âm.";
            return;
        }

        var need = new int[resourceCount];
        for (var i = 0; i < resourceCount; i++)
        {
            if (alloc[i] > max[i])
            {
                HasValidationError = true;
                NeedPreview = "Lỗi";
                ValidationMessage = $"Allocation[{i}] > Max[{i}]";
                return;
            }

            need[i] = max[i] - alloc[i];
        }

        HasValidationError = false;
        ValidationMessage = string.Empty;
        NeedPreview = string.Join(", ", need);
    }

    public static bool TryParse(string text, int expectedCount, out int[] values)
    {
        var tokens = text.Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length != expectedCount)
        {
            values = [];
            return false;
        }

        values = new int[expectedCount];
        for (var i = 0; i < expectedCount; i++)
        {
            if (!int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]) || values[i] < 0)
            {
                return false;
            }
        }

        return true;
    }

    partial void OnAllocationVectorChanged(string value) => Changed?.Invoke(this);
    partial void OnMaxVectorChanged(string value) => Changed?.Invoke(this);

    public event Action<BankerMatrixRowItem>? Changed;
}

public partial class BankerViewModel : ObservableObject, ISimulationAreaViewModel
{
    private readonly SimulationCatalog _catalog;
    private readonly Dictionary<string, Point> _ragNodePositions = new(StringComparer.Ordinal);
    private BankerRagGraphVisual _resourceGraph = BankerRagProjector.Project(null);
    private QuizPromptVisual? _currentQuiz;

    [ObservableProperty] private string resourceNamesInput = "A, B, C, D";
    [ObservableProperty] private string availableInput = "1, 5, 2, 0";
    [ObservableProperty] private string requestProcessId = "P1";
    [ObservableProperty] private string requestAmountsInput = "0, 0, 2, 0";
    [ObservableProperty] private string statusText = "Chỉnh sửa bảng ma trận hợp nhất hoặc chọn mẫu nhanh.";
    [ObservableProperty] private string requestStatus = "Request được kiểm tra trên bản sao trạng thái đầu vào.";
    [ObservableProperty] private string requestSafeSequence = string.Empty;
    [ObservableProperty] private bool showAllocationEdges = true;
    [ObservableProperty] private bool showNeedEdges = true;
    [ObservableProperty] private int randomSeed = 77;
    [ObservableProperty] private bool randomPreferSafe = true;
    [ObservableProperty] private BankerMatrixRowItem? selectedMatrixRow;

    public BankerViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        Playback = new PlaybackController<BankerSnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("safe");
    }

    public SimulationArea Area => SimulationArea.ResourceAllocation;
    public string Title => "Cấp phát tài nguyên · Banker";
    public string Subtitle => "Thuật toán Banker, kiểm tra trạng thái an toàn và đồ thị RAG kéo thả.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public PlaybackController<BankerSnapshot> Playback { get; }
    public object ActivePlayback => Playback;

    public IReadOnlyList<BankerPreset> Presets => SimulationPresets.Banker;
    public ObservableCollection<BankerMatrixRowItem> MatrixRows { get; } = [];

    public BankerSnapshot? Snapshot => Playback.CurrentSnapshot;

    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault());

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);

    public QuizPromptVisual? CurrentQuiz => _currentQuiz;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var snapshot = Snapshot;
            var safe = snapshot?.State == BankerRunState.Safe;
            var unsafeState = snapshot?.State == BankerRunState.Unsafe;
            var state = snapshot?.State switch
            {
                BankerRunState.Safe => "SAFE STATE",
                BankerRunState.Unsafe => "UNSAFE STATE",
                BankerRunState.Running => "ĐANG PHÂN TÍCH",
                _ => "CHƯA TẠO"
            };
            var sequence = snapshot?.SafeSequence.Count > 0
                ? string.Join(" → ", snapshot.SafeSequence)
                : "Chưa có";
            var work = snapshot is null ? "—" : FormatVector(snapshot.ResourceNames, snapshot.Work);
            return
            [
                new MetricCardVisual("TRẠNG THÁI", state,
                    snapshot is null ? "Chạy bước Banker để kiểm tra" : "Theo snapshot hiện tại",
                    safe ? MetricTone.Success : unsafeState ? MetricTone.Danger : MetricTone.Primary),
                new MetricCardVisual("SAFE SEQUENCE", sequence,
                    snapshot?.State == BankerRunState.Unsafe ? "Không hoàn tất đủ" : "Thứ tự an toàn",
                    safe ? MetricTone.Success : MetricTone.Primary),
                new MetricCardVisual("WORK HIỆN TẠI", work,
                    snapshot is null ? "Available ban đầu" : $"Available: {FormatVector(snapshot.ResourceNames, snapshot.Available)}",
                    MetricTone.Primary)
            ];
        }
    }

    public IReadOnlyList<BankerProcessVisual> ProcessRows => Snapshot?.Processes
        .Select(process => new BankerProcessVisual(
            process.Id,
            FormatVector(Snapshot!.ResourceNames, process.Allocation),
            FormatVector(Snapshot!.ResourceNames, process.MaxDemand),
            FormatVector(Snapshot!.ResourceNames, process.Need),
            process.IsFinished ? "DONE" : "—",
            process.IsFinished,
            process.Id == Snapshot!.LastCompletedProcessId ? Snapshot.StepNumber : -1))
        .ToArray() ?? [];

    public BankerRagGraphVisual ResourceGraph => _resourceGraph;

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
    private void LoadPreset(string presetKey)
    {
        var preset = SimulationPresets.Banker.FirstOrDefault(p => p.Key == presetKey);
        if (preset is null) return;
        ApplyInput(preset.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void AddMatrixRow()
    {
        var count = SplitTokens(ResourceNamesInput).Length;
        var zeros = string.Join(", ", Enumerable.Repeat(0, Math.Max(1, count)));
        var row = new BankerMatrixRowItem
        {
            ProcessId = $"P{MatrixRows.Count}",
            AllocationVector = zeros,
            MaxVector = zeros
        };
        AttachRow(row);
        MatrixRows.Add(row);
        row.ValidateAgainst(Math.Max(1, count));
    }

    [RelayCommand]
    private void RemoveMatrixRow(BankerMatrixRowItem? row)
    {
        var target = row ?? SelectedMatrixRow;
        if (target is not null && MatrixRows.Count > 1)
        {
            target.Changed -= OnMatrixRowChanged;
            MatrixRows.Remove(target);
        }
    }

    [RelayCommand]
    private void RandomizeMatrix()
    {
        RandomSeed = RandomSeed == int.MaxValue ? 1 : RandomSeed + 1;
        var generated = WorkloadGenerator.GenerateBankerScenario(RandomSeed, 5, 3, RandomPreferSafe);
        ApplyInput(generated);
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

        var result = _catalog.CreateBankerSession(input!);
        if (!result.Succeeded)
        {
            StatusText = string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
            return;
        }

        _ragNodePositions.Clear();
        Playback.Attach(result.Session!);
        RequestStatus = "Request test dùng trạng thái đầu vào và không sửa phiên playback.";
        RequestSafeSequence = string.Empty;
        StatusText = $"Đã tạo Banker ({input!.Processes.Count} tiến trình × {input.ResourceNames.Count} tài nguyên).";
        BuildQuiz();
        NotifySnapshotProperties();
    }

    [RelayCommand]
    private void MoveRagNode(BankerRagNodeDragDelta delta)
    {
        if (_resourceGraph.MoveNode(delta.NodeKey, delta.HorizontalChange, delta.VerticalChange, out var position))
        {
            _ragNodePositions[delta.NodeKey] = position;
        }
    }

    [RelayCommand]
    private void TestRequest()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            RequestStatus = error!.Message;
            return;
        }

        if (!BankerMatrixRowItem.TryParse(RequestAmountsInput, input!.ResourceNames.Count, out var amounts))
        {
            RequestStatus = $"Request cần đúng {input.ResourceNames.Count} số nguyên không âm.";
            return;
        }

        var result = _catalog.TestBankerRequest(input!, new BankerResourceRequest(RequestProcessId, amounts));
        RequestStatus = result.Succeeded
            ? result.Message
            : string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
        RequestSafeSequence = result.SafeSequence.Count == 0
            ? string.Empty
            : $"Safe sequence giả định: {string.Join(" → ", result.SafeSequence)}";
    }

    [RelayCommand]
    private void ExportJson()
    {
        if (!TryBuildInput(out var input, out var error))
        {
            StatusText = error!.Message;
            return;
        }

        var dialog = new SaveFileDialog { FileName = "banker-scenario.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, ScenarioJsonFiles.SerializeBanker("Banker Scenario", input!));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
    }

    [RelayCommand]
    private void ImportJson()
    {
        var dialog = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        var parsed = ScenarioJsonFiles.ParseBanker(File.ReadAllText(dialog.FileName));
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được JSON.";
            return;
        }

        ApplyInput(parsed.Input);
        CreateSimulation();
    }

    private void ApplyInput(BankerInput input)
    {
        ResourceNamesInput = string.Join(", ", input.ResourceNames);
        AvailableInput = string.Join(", ", input.Available);
        foreach (var existing in MatrixRows) existing.Changed -= OnMatrixRowChanged;
        MatrixRows.Clear();
        foreach (var p in input.Processes)
        {
            var row = new BankerMatrixRowItem
            {
                ProcessId = p.Id,
                AllocationVector = string.Join(", ", p.Allocation),
                MaxVector = string.Join(", ", p.MaxDemand)
            };
            AttachRow(row);
            row.ValidateAgainst(input.ResourceNames.Count);
            MatrixRows.Add(row);
        }

        RequestProcessId = input.Processes.FirstOrDefault()?.Id ?? "P0";
        RequestAmountsInput = string.Join(", ", Enumerable.Repeat(0, input.ResourceNames.Count));
    }

    private void AttachRow(BankerMatrixRowItem row) => row.Changed += OnMatrixRowChanged;

    private void OnMatrixRowChanged(BankerMatrixRowItem row)
    {
        var count = SplitTokens(ResourceNamesInput).Length;
        if (count > 0) row.ValidateAgainst(count);
    }

    partial void OnResourceNamesInputChanged(string value)
    {
        var count = SplitTokens(value).Length;
        if (count > 0)
        {
            foreach (var row in MatrixRows) row.ValidateAgainst(count);
        }
    }

    private bool TryBuildInput(out BankerInput? input, out SimulationError? error)
    {
        var resourceNames = SplitTokens(ResourceNamesInput);
        if (resourceNames.Length == 0)
        {
            input = null;
            error = new SimulationError(SimulationErrorCode.InvalidInput, "Nhập ít nhất một tên tài nguyên.");
            return false;
        }

        if (!BankerMatrixRowItem.TryParse(AvailableInput, resourceNames.Length, out var available))
        {
            input = null;
            error = new SimulationError(SimulationErrorCode.InvalidInput, $"Available cần đúng {resourceNames.Length} số nguyên không âm.");
            return false;
        }

        var processes = new List<BankerProcessInput>();
        foreach (var row in MatrixRows)
        {
            row.ValidateAgainst(resourceNames.Length);
            if (!BankerMatrixRowItem.TryParse(row.AllocationVector, resourceNames.Length, out var alloc) ||
                !BankerMatrixRowItem.TryParse(row.MaxVector, resourceNames.Length, out var max))
            {
                input = null;
                error = new SimulationError(SimulationErrorCode.InvalidInput, $"Dòng {row.ProcessId}: cần {resourceNames.Length} số nguyên không âm.");
                return false;
            }

            processes.Add(new BankerProcessInput(row.ProcessId.Trim(), alloc, max));
        }

        input = new BankerInput(resourceNames, available, processes);
        error = null;
        return true;
    }

    private static string[] SplitTokens(string input) => input.Split(
        [',', ';', ' ', '\t'],
        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void BuildQuiz()
    {
        var snap = Snapshot;
        if (snap is null || snap.State == BankerRunState.Running)
        {
            _currentQuiz = snap is null ? null : new QuizPromptVisual(
                "Bước kế tiếp: tiến trình nào vừa được hoàn tất?",
                snap.Processes.Take(4).Select(p =>
                    new QuizOptionVisual(p.Id, p.Id, p.Id == snap.LastCompletedProcessId, false, false)).ToArray(),
                null, false);
            return;
        }

        _currentQuiz = new QuizPromptVisual(
            "Kết luận cuối cùng của thuật toán Banker là gì?",
            [
                new QuizOptionVisual("safe", "An toàn (Safe State)", snap.State == BankerRunState.Safe, false, false),
                new QuizOptionVisual("unsafe", "Không an toàn (Unsafe)", snap.State == BankerRunState.Unsafe, false, false)
            ], null, false);
    }

    private void OnSnapshotUpdated()
    {
        BuildQuiz();
        NotifySnapshotProperties();
    }

    partial void OnShowAllocationEdgesChanged(bool value) => RefreshResourceGraph();
    partial void OnShowNeedEdgesChanged(bool value) => RefreshResourceGraph();

    private void NotifySnapshotProperties()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(ProcessRows));
        RefreshResourceGraph();
        OnPropertyChanged(nameof(Events));
    }

    private void RefreshResourceGraph()
    {
        _resourceGraph = BankerRagProjector.Project(Snapshot, ShowAllocationEdges, ShowNeedEdges, _ragNodePositions);
        OnPropertyChanged(nameof(ResourceGraph));
    }

    private static string FormatVector(IReadOnlyList<string> resourceNames, IReadOnlyList<int> values) =>
        string.Join("  ", values.Select((value, index) => $"{resourceNames[index]}:{value}"));
}

public sealed record BankerProcessVisual(
    string Id,
    string AllocationText,
    string MaxText,
    string NeedText,
    string FinishLabel,
    bool IsFinished,
    long PulseVersion);
