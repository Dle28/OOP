using System.Collections.ObjectModel;
using System.Collections.Specialized;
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

public partial class BankerViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private readonly ISimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<BankerInput> _configuration;
    private QuizPromptVisual? _currentQuiz;
    private BankerInput? _simulationInput;
    private BankerResourceRequest? _lastRequest;
    private BankerRequestResult? _lastRequestResult;

    [ObservableProperty] private string resourceNamesInput = "A, B, C, D";
    [ObservableProperty] private string availableInput = "1, 5, 2, 0";
    [ObservableProperty] private string requestProcessId = "P1";
    [ObservableProperty] private string requestAmountsInput = "0, 0, 2, 0";
    [ObservableProperty] private string requestStatus = "Kiểm tra request trên bản sao trạng thái đầu vào.";
    [ObservableProperty] private string requestOutcomeKind = "NotChecked";
    [ObservableProperty] private string requestOutcomeLabel = "Chưa kiểm tra";
    [ObservableProperty] private string requestSafeSequence = string.Empty;
    [ObservableProperty] private bool showAllocationEdges = true;
    [ObservableProperty] private bool showNeedEdges = true;
    [ObservableProperty] private bool showEdgeLabels = true;
    [ObservableProperty] private bool liveFlowEnabled = true;
    [ObservableProperty] private int randomSeed = 77;
    [ObservableProperty] private bool randomPreferSafe = true;
    [ObservableProperty] private string statusText = "Chọn mẫu nhanh hoặc sửa ma trận trong Thiết lập kịch bản.";
    [ObservableProperty] private BankerRagGraphVisual resourceGraph = BankerRagProjector.Project(null);

    public BankerViewModel(ISimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.Processes.Count} tiến trình · {input.ResourceNames.Count} tài nguyên · Available [{string.Join(",", input.Available)}]");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ResourceNamesInput)) OnPropertyChanged(nameof(ResourceVectorOrder));
            if (args.PropertyName is nameof(ResourceNamesInput) or nameof(AvailableInput)) RefreshConfigurationState();
            if (args.PropertyName == nameof(RequestProcessId)) NotifyRequestProcessProperties();
            if (args.PropertyName is nameof(RequestProcessId) or nameof(RequestAmountsInput)) ClearRequestResult();
        };
        MatrixRows.CollectionChanged += OnMatrixRowsChanged;
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("safe");
    }

    public PlaybackController<BankerSnapshot> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.ResourceAllocation;
    public string Title => "Cấp phát tài nguyên · Banker";
    public string Subtitle => "Safety algorithm, kiểm tra Request và đồ thị Need/Allocation.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;
    public string ResourceVectorOrder => Split(ResourceNamesInput).Length == 0
        ? "Thứ tự vector: chưa có tài nguyên"
        : "Thứ tự vector: " + string.Join(" → ", Split(ResourceNamesInput));
    public string AppliedResourceVectorOrder => _simulationInput is null ? "Thứ tự tài nguyên đã áp dụng: —"
        : "Thứ tự tài nguyên đã áp dụng: " + string.Join(" → ", _simulationInput.ResourceNames);
    public IReadOnlyList<PresetChoice<BankerPreset>> Presets { get; } = SimulationPresets.Banker
        .Select(preset => new PresetChoice<BankerPreset>(preset.Key, preset.Label, preset.Description, preset)).ToArray();
    public ObservableCollection<BankerMatrixRowItem> MatrixRows { get; } = [];
    public BankerSnapshot? Snapshot => Playback.CurrentSnapshot;
    public IReadOnlyList<string> AppliedProcessIds => _simulationInput?.Processes.Select(process => process.Id).ToArray() ?? [];
    public string RequestConfigurationNotice => _simulationInput is null
        ? "Tạo mô phỏng Banker để kiểm tra request."
        : TryBuild(out var draft, out _) && SimulationResultExportService.ConfigurationEquals(_simulationInput, draft)
            ? "Request sử dụng cấu hình Banker đã áp dụng."
            : "Có thay đổi Banker chưa áp dụng. Request vẫn dùng cấu hình đã áp dụng bên dưới.";
    public string RequestProcessAllocationText => FormatSelectedRequestVector(static process => process.Allocation);
    public string RequestProcessMaxText => FormatSelectedRequestVector(static process => process.MaxDemand);
    public string RequestProcessNeedText => FormatSelectedRequestVector(process => process.MaxDemand.Select((value, index) => value - process.Allocation[index]).ToArray());
    public string RequestAvailableBeforeText => _simulationInput is null ? "—" : Fmt(_simulationInput.ResourceNames, _simulationInput.Available);
    public string RequestAvailableAfterText => _lastRequestResult?.Disposition is BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe
        ? Fmt(_simulationInput!.ResourceNames, _lastRequestResult.AvailableAfterEvaluation) : "—";
    public string RequestProcessAllocationAfterText => RequestProcessAfterVector(need: false);
    public string RequestProcessNeedAfterText => RequestProcessAfterVector(need: true);
    public bool IsRequestGranted => RequestOutcomeKind == "Granted";
    public bool IsRequestWaiting => RequestOutcomeKind == "WaitForResources";
    public bool IsRequestUnsafe => RequestOutcomeKind == "WouldBeUnsafe";
    public bool IsRequestInvalid => RequestOutcomeKind == "InvalidInput";
    public bool CanExportResult(string target) => target switch
    {
        "banker-request" => _simulationInput is not null && _lastRequestResult is not null,
        "default" => Snapshot is not null && TryBuild(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_simulationInput, current),
        _ => false
    };

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target == "banker-request")
        {
            if (_simulationInput is null || _lastRequestResult is null)
            { error = "Hãy kiểm tra một Resource Request trước khi xuất UC-08."; return false; }
            data = new("banker-request", $"Resource Request · {RequestProcessId}", _simulationInput,
                BankerRequestExportResult.Create(_simulationInput, RequestProcessId, RequestAmountsInput, _lastRequest, _lastRequestResult));
            error = SimulationResultExportService.Validate(data);
            return error is null;
        }
        if (target != "default") { error = "Không hỗ trợ loại kết quả yêu cầu."; return false; }
        if (!TryBuild(out var input, out error)) return false;
        if (Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_simulationInput, input))
        { error = "Ma trận tài nguyên đã thay đổi. Hãy tạo lại mô phỏng trước khi xuất."; return false; }
        BankerResourceRequest? request = null;
        BankerRequestResult? requestResult = null;
        if (TryVec(RequestAmountsInput, input!.ResourceNames.Count, out var amounts) && _lastRequest is not null &&
            _lastRequestResult is not null && _lastRequest.ProcessId == RequestProcessId && _lastRequest.Amounts.SequenceEqual(amounts))
        { request = _lastRequest; requestResult = _lastRequestResult; }
        data = new("banker", "Banker and Resource Request", input, new BankerExportResult(Snapshot, request, requestResult));
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;

    private void RefreshConfigurationState()
    {
        if (TryBuild(out var input, out var error)) _configuration.ObserveDraft(input!);
        else _configuration.FailDraft(error ?? "Ma trận Banker không hợp lệ.");
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult));
        OnPropertyChanged(nameof(RequestConfigurationNotice));
        OnPropertyChanged(nameof(AppliedResourceVectorOrder));
    }

    private void OnMatrixRowsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.OldItems is not null)
            foreach (BankerMatrixRowItem row in args.OldItems) row.PropertyChanged -= OnMatrixRowChanged;
        if (args.NewItems is not null)
            foreach (BankerMatrixRowItem row in args.NewItems) row.PropertyChanged += OnMatrixRowChanged;
        RefreshConfigurationState();
    }

    private void OnMatrixRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args) => RefreshConfigurationState();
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
    private void RemoveMatrixRow(BankerMatrixRowItem? row)
    {
        if (row is not null && MatrixRows.Count > 1) MatrixRows.Remove(row);
    }

    public bool TryExportScenarioJson(out string? json, out string? error)
    {
        json = null;
        if (!TryBuild(out var input, out error)) { StatusText = error!; return false; }
        json = ScenarioJsonFiles.SerializeBanker("Banker Scenario", input!);
        return true;
    }

    public void ImportScenarioJson(string json)
    {
        var parsed = ScenarioJsonFiles.ParseBanker(json);
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được kịch bản JSON.";
            return;
        }
        ApplyInput(parsed.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        if (!TryBuild(out var input, out var err)) { StatusText = err!; _configuration.FailDraft(err!); return; }
        var ticket = _configuration.BeginApply(input!);
        var res = _catalog.CreateBankerSession(input!);
        if (!res.Succeeded)
        {
            var message = string.Join(" · ", res.Errors.Select(e => e.Message));
            StatusText = message; _configuration.FailApply(ticket, message); return;
        }
        _simulationInput = input;
        _lastRequest = null;
        _lastRequestResult = null;
        if (!input!.Processes.Any(process => StringComparer.OrdinalIgnoreCase.Equals(process.Id, RequestProcessId)))
            RequestProcessId = input.Processes.FirstOrDefault()?.Id ?? string.Empty;
        _configuration.CompleteApply(ticket, input!);
        PresetChoice<BankerPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, input));
        Playback.Attach(res.Session!);
        RequestAmountsInput = string.Join(", ", Enumerable.Repeat(0, input.ResourceNames.Count));
        RequestOutcomeKind = "NotChecked";
        NotifyRequestOutcomeFlags();
        RequestOutcomeLabel = "Chưa kiểm tra";
        RequestSafeSequence = string.Empty;
        RequestStatus = "Request test sử dụng cấu hình Banker đã áp dụng và không sửa phiên playback.";
        OnPropertyChanged(nameof(AppliedProcessIds));
        OnPropertyChanged(nameof(AppliedResourceVectorOrder));
        NotifyRequestProcessProperties();
        OnPropertyChanged(nameof(CanExportResult));
        OnPropertyChanged(nameof(RequestConfigurationNotice));
        StatusText = $"Đã tạo Banker ({input!.Processes.Count} × {input.ResourceNames.Count}).";
        BuildQuiz();
        NotifyAll();
    }

    [RelayCommand]
    private void TestRequest()
    {
        var input = _simulationInput;
        if (input is null) { SetInvalidRequest("Hãy tạo mô phỏng Banker trước khi kiểm tra request."); return; }
        if (!TryVec(RequestAmountsInput, input.ResourceNames.Count, out var req))
        { SetInvalidRequest($"Request cần đúng {input.ResourceNames.Count} số nguyên không âm."); return; }
        var request = new BankerResourceRequest(RequestProcessId, req);
        var result = _catalog.TestBankerRequest(input, request);
        _lastRequest = request;
        _lastRequestResult = result;
        SetRequestOutcome(result);
        OnPropertyChanged(nameof(CanExportResult));
    }

    private void SetInvalidRequest(string message)
    {
        _lastRequest = null;
        _lastRequestResult = new BankerRequestResult(false, null, Array.Empty<string>(), Array.Empty<int>(),
            [new SimulationError(SimulationErrorCode.InvalidInput, message)], message);
        SetRequestOutcome(_lastRequestResult);
        OnPropertyChanged(nameof(CanExportResult));
    }

    private void SetRequestOutcome(BankerRequestResult result)
    {
        var kind = result.Disposition switch
        {
            BankerRequestDisposition.Granted => "Granted",
            BankerRequestDisposition.WaitForResources => "WaitForResources",
            BankerRequestDisposition.WouldBeUnsafe => "WouldBeUnsafe",
            _ => "InvalidInput"
        };
        RequestOutcomeKind = kind;
        NotifyRequestOutcomeFlags();
        RequestOutcomeLabel = kind switch
        {
            "Granted" => "Granted · Yêu cầu được chấp nhận",
            "WaitForResources" => "WaitForResources · Tiến trình phải chờ tài nguyên",
            "WouldBeUnsafe" => "WouldBeUnsafe · Từ chối vì trạng thái không an toàn",
            _ => "InvalidInput · Yêu cầu không hợp lệ hoặc vượt quá Need"
        };
        RequestStatus = result.Succeeded ? result.Message : string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
        RequestSafeSequence = result.SafeSequence.Count == 0 ? string.Empty
            : $"{(result.Disposition == BankerRequestDisposition.WaitForResources ? "Safe sequence hiện tại" : "Safe sequence sau cấp phát giả định")}: {string.Join(" → ", result.SafeSequence)}";
        OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationAfterText));
        OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    private string FormatSelectedRequestVector(Func<BankerProcessInput, IEnumerable<int>> selector)
    {
        var process = _simulationInput?.Processes.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Id, RequestProcessId));
        return process is null ? "—" : Fmt(_simulationInput!.ResourceNames, selector(process).ToArray());
    }

    private void NotifyRequestProcessProperties()
    {
        OnPropertyChanged(nameof(RequestAvailableBeforeText)); OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationText)); OnPropertyChanged(nameof(RequestProcessMaxText));
        OnPropertyChanged(nameof(RequestProcessNeedText)); OnPropertyChanged(nameof(RequestProcessAllocationAfterText));
        OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    private void ClearRequestResult()
    {
        if (_lastRequestResult is null) return;
        _lastRequest = null; _lastRequestResult = null;
        RequestOutcomeKind = "NotChecked"; RequestOutcomeLabel = "Chưa kiểm tra";
        NotifyRequestOutcomeFlags();
        RequestStatus = "Thay đổi tiến trình hoặc Request. Hãy kiểm tra lại."; RequestSafeSequence = string.Empty;
        OnPropertyChanged(nameof(CanExportResult)); OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationAfterText)); OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    private string RequestProcessAfterVector(bool need)
    {
        var process = _simulationInput?.Processes.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Id, RequestProcessId));
        if (process is null || _lastRequest is null || _lastRequestResult?.Disposition is not (BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe) || _lastRequest.Amounts.Count != _simulationInput!.ResourceNames.Count)
            return "—";
        var values = process.Allocation.Select((value, index) => need
            ? process.MaxDemand[index] - value - _lastRequest.Amounts[index]
            : value + _lastRequest.Amounts[index]).ToArray();
        return Fmt(_simulationInput.ResourceNames, values);
    }

    private void NotifyRequestOutcomeFlags()
    {
        OnPropertyChanged(nameof(IsRequestGranted)); OnPropertyChanged(nameof(IsRequestWaiting));
        OnPropertyChanged(nameof(IsRequestUnsafe)); OnPropertyChanged(nameof(IsRequestInvalid));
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
