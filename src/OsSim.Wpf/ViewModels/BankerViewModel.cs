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

    partial void OnProcessIdChanged(string value) => Changed?.Invoke(this);
    partial void OnAllocationVectorChanged(string value) => Changed?.Invoke(this);
    partial void OnMaxVectorChanged(string value) => Changed?.Invoke(this);

    public event Action<BankerMatrixRowItem>? Changed;
}

public partial class BankerViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private readonly SimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<BankerInput> _configuration;
    private readonly Dictionary<string, Point> _ragNodePositions = new(StringComparer.Ordinal);
    private BankerRagGraphVisual _resourceGraph = BankerRagProjector.Project(null);
    private QuizPromptVisual? _currentQuiz;
    private BankerInput? _simulationInput;
    private BankerResourceRequest? _lastRequest;
    private BankerRequestResult? _lastRequestResult;

    [ObservableProperty] private string resourceNamesInput = "A, B, C, D";
    [ObservableProperty] private string availableInput = "1, 5, 2, 0";
    [ObservableProperty] private string requestProcessId = "P1";
    [ObservableProperty] private string requestAmountsInput = "0, 0, 2, 0";
    [ObservableProperty] private string statusText = "Chỉnh sửa bảng ma trận hợp nhất hoặc chọn mẫu nhanh.";
    [ObservableProperty] private string requestStatus = "Request được kiểm tra trên bản sao trạng thái đầu vào.";
    [ObservableProperty] private string requestSafeSequence = string.Empty;
    [ObservableProperty] private string requestOutcomeKind = "NotChecked";
    [ObservableProperty] private string requestOutcomeLabel = "Chưa kiểm tra";
    [ObservableProperty] private bool showAllocationEdges = true;
    [ObservableProperty] private bool showNeedEdges = true;
    [ObservableProperty] private int randomSeed = 77;
    [ObservableProperty] private bool randomPreferSafe = true;
    [ObservableProperty] private BankerMatrixRowItem? selectedMatrixRow;

    public BankerViewModel(SimulationCatalog catalog)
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
        Playback = new PlaybackController<BankerSnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("safe");
    }

    public SimulationArea Area => SimulationArea.ResourceAllocation;
    public string Title => "Cấp phát tài nguyên · Banker";
    public string Subtitle => "Thuật toán Banker, kiểm tra trạng thái an toàn và đồ thị RAG kéo thả.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;
    public string ResourceVectorOrder => SplitTokens(ResourceNamesInput).Length == 0
        ? "Thứ tự vector: chưa có tài nguyên"
        : "Thứ tự vector: " + string.Join(" → ", SplitTokens(ResourceNamesInput));
    public string AppliedResourceVectorOrder => _simulationInput is null ? "Thứ tự tài nguyên đã áp dụng: —"
        : "Thứ tự tài nguyên đã áp dụng: " + string.Join(" → ", _simulationInput.ResourceNames);
    public PlaybackController<BankerSnapshot> Playback { get; }
    public object ActivePlayback => Playback;

    public IReadOnlyList<PresetChoice<BankerPreset>> Presets { get; } = SimulationPresets.Banker
        .Select(preset => new PresetChoice<BankerPreset>(preset.Key, preset.Label, preset.Description, preset)).ToArray();
    public ObservableCollection<BankerMatrixRowItem> MatrixRows { get; } = [];

    public BankerSnapshot? Snapshot => Playback.CurrentSnapshot;
    public IReadOnlyList<string> AppliedProcessIds => _simulationInput?.Processes.Select(process => process.Id).ToArray() ?? [];
    public string RequestConfigurationNotice => _simulationInput is null
        ? "Tạo mô phỏng Banker để kiểm tra request."
        : TryBuildInput(out var draft, out _) && SimulationResultExportService.ConfigurationEquals(_simulationInput, draft)
            ? "Request sử dụng cấu hình Banker đã áp dụng."
            : "Có thay đổi Banker chưa áp dụng. Request vẫn dùng cấu hình đã áp dụng bên dưới.";
    public string RequestProcessAllocationText => FormatSelectedRequestVector(static process => process.Allocation);
    public string RequestProcessMaxText => FormatSelectedRequestVector(static process => process.MaxDemand);
    public string RequestProcessNeedText => FormatSelectedRequestVector(process => process.MaxDemand.Select((value, index) => value - process.Allocation[index]).ToArray());
    public bool CanExportResult(string target) => target switch
    {
        "banker-request" => _simulationInput is not null && _lastRequestResult is not null,
        "default" => Snapshot is not null && TryBuildInput(out var current, out _) && SimulationResultExportService.ConfigurationEquals(_simulationInput, current),
        _ => false
    };

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        if (target == "banker-request")
        {
            if (_simulationInput is null || _lastRequestResult is null)
            { error = "Hãy kiểm tra một Resource Request trước khi xuất UC-08."; return false; }
            var requestData = BankerRequestExportResult.Create(_simulationInput, RequestProcessId, RequestAmountsInput, _lastRequest, _lastRequestResult);
            data = new("banker-request", $"Resource Request · {RequestProcessId}", _simulationInput, requestData);
            error = SimulationResultExportService.Validate(data);
            return error is null;
        }
        if (target != "default") { error = "Không hỗ trợ loại kết quả yêu cầu."; return false; }
        if (!TryBuildInput(out var input, out var inputError)) { error = inputError?.Message; return false; }
        if (Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_simulationInput, input))
        {
            error = "Ma trận tài nguyên đã thay đổi. Hãy tạo lại mô phỏng trước khi xuất.";
            return false;
        }

        BankerResourceRequest? request = null;
        BankerRequestResult? requestResult = null;
        if (BankerMatrixRowItem.TryParse(RequestAmountsInput, input!.ResourceNames.Count, out var amounts) &&
            _lastRequest is not null && _lastRequestResult is not null && _lastRequest.ProcessId == RequestProcessId &&
            _lastRequest.Amounts.SequenceEqual(amounts))
        {
            request = _lastRequest;
            requestResult = _lastRequestResult;
        }
        data = new("banker", "Banker and Resource Request", input, new BankerExportResult(Snapshot, request, requestResult));
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;

    private void RefreshConfigurationState()
    {
        if (TryBuildInput(out var input, out var error)) _configuration.ObserveDraft(input!);
        else _configuration.FailDraft(error?.Message ?? "Ma trận Banker không hợp lệ.");
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult)); OnPropertyChanged(nameof(RequestConfigurationNotice));
        OnPropertyChanged(nameof(AppliedResourceVectorOrder));
    }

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
        RefreshConfigurationState();
    }

    [RelayCommand]
    private void RemoveMatrixRow(BankerMatrixRowItem? row)
    {
        var target = row ?? SelectedMatrixRow;
        if (target is not null && MatrixRows.Count > 1)
        {
            target.Changed -= OnMatrixRowChanged;
            MatrixRows.Remove(target);
            RefreshConfigurationState();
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
            _configuration.FailDraft(error.Message);
            return;
        }

        var ticket = _configuration.BeginApply(input!);
        var result = _catalog.CreateBankerSession(input!);
        if (!result.Succeeded)
        {
            StatusText = string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
            _configuration.FailApply(ticket, StatusText);
            return;
        }

        _ragNodePositions.Clear();
        Playback.Attach(result.Session!);
        _simulationInput = input;
        _lastRequest = null;
        _lastRequestResult = null;
        if (!input!.Processes.Any(process => StringComparer.OrdinalIgnoreCase.Equals(process.Id, RequestProcessId)))
            RequestProcessId = input.Processes.FirstOrDefault()?.Id ?? string.Empty;
        _configuration.CompleteApply(ticket, input!);
        PresetChoice<BankerPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, input));
        RequestStatus = "Request test dùng trạng thái đầu vào và không sửa phiên playback.";
        RequestSafeSequence = string.Empty;
        RequestOutcomeKind = "NotChecked";
        RequestOutcomeLabel = "Chưa kiểm tra";
        RequestAmountsInput = string.Join(", ", Enumerable.Repeat(0, input.ResourceNames.Count));
        NotifyRequestProcessProperties();
        OnPropertyChanged(nameof(AppliedProcessIds));
        OnPropertyChanged(nameof(RequestConfigurationNotice));
        OnPropertyChanged(nameof(AppliedResourceVectorOrder));
        OnPropertyChanged(nameof(CanExportResult));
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
        var input = _simulationInput;
        if (input is null)
        {
            SetInvalidRequest("Hãy tạo mô phỏng Banker trước khi kiểm tra request.");
            return;
        }

        if (!BankerMatrixRowItem.TryParse(RequestAmountsInput, input!.ResourceNames.Count, out var amounts))
        {
            SetInvalidRequest($"Request cần đúng {input.ResourceNames.Count} số nguyên không âm.");
            return;
        }

        var result = _catalog.TestBankerRequest(input!, new BankerResourceRequest(RequestProcessId, amounts));
        _lastRequest = new BankerResourceRequest(RequestProcessId, Array.AsReadOnly(amounts.ToArray()));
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
        RequestOutcomeLabel = kind switch
        {
            "Granted" => "Granted · Yêu cầu được chấp nhận",
            "WaitForResources" => "WaitForResources · Tiến trình phải chờ tài nguyên",
            "WouldBeUnsafe" => "WouldBeUnsafe · Từ chối vì trạng thái không an toàn",
            _ => "InvalidInput · Yêu cầu không hợp lệ hoặc vượt quá Need"
        };
        RequestStatus = result.Succeeded ? result.Message : string.Join(Environment.NewLine, result.Errors.Select(item => item.Message));
        RequestSafeSequence = result.SafeSequence.Count == 0
            ? string.Empty
            : $"{(result.Disposition == BankerRequestDisposition.WaitForResources ? "Safe sequence hiện tại" : "Safe sequence sau cấp phát giả định")}: {string.Join(" → ", result.SafeSequence)}";
        OnPropertyChanged(nameof(RequestAvailableBeforeText));
        OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationAfterText));
        OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    private string FormatSelectedRequestVector(Func<BankerProcessInput, IEnumerable<int>> selector)
    {
        var process = _simulationInput?.Processes.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Id, RequestProcessId));
        return process is null ? "—" : FormatVector(_simulationInput!.ResourceNames, selector(process).ToArray());
    }

    private void NotifyRequestProcessProperties()
    {
        OnPropertyChanged(nameof(RequestAvailableBeforeText));
        OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationText));
        OnPropertyChanged(nameof(RequestProcessMaxText));
        OnPropertyChanged(nameof(RequestProcessNeedText));
        OnPropertyChanged(nameof(RequestProcessAllocationAfterText));
        OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    private void ClearRequestResult()
    {
        if (_lastRequestResult is null) return;
        _lastRequest = null;
        _lastRequestResult = null;
        RequestOutcomeKind = "NotChecked";
        RequestOutcomeLabel = "Chưa kiểm tra";
        RequestStatus = "Thay đổi tiến trình hoặc Request. Hãy kiểm tra lại.";
        RequestSafeSequence = string.Empty;
        OnPropertyChanged(nameof(CanExportResult));
        OnPropertyChanged(nameof(RequestAvailableAfterText));
        OnPropertyChanged(nameof(RequestProcessAllocationAfterText));
        OnPropertyChanged(nameof(RequestProcessNeedAfterText));
    }

    public string RequestAvailableBeforeText => _simulationInput is null ? "—" : FormatVector(_simulationInput.ResourceNames, _simulationInput.Available);
    public string RequestAvailableAfterText => _lastRequestResult?.Disposition is BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe
        ? FormatVector(_simulationInput!.ResourceNames, _lastRequestResult.AvailableAfterEvaluation) : "—";
    public string RequestProcessAllocationAfterText => RequestProcessAfterVector(need: false);
    public string RequestProcessNeedAfterText => RequestProcessAfterVector(need: true);

    private string RequestProcessAfterVector(bool need)
    {
        var process = _simulationInput?.Processes.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Id, RequestProcessId));
        if (process is null || _lastRequest is null || _lastRequestResult?.Disposition is not (BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe) || _lastRequest.Amounts.Count != _simulationInput!.ResourceNames.Count)
            return "—";
        var values = process.Allocation.Select((value, index) => need
            ? process.MaxDemand[index] - value - _lastRequest.Amounts[index]
            : value + _lastRequest.Amounts[index]).ToArray();
        return FormatVector(_simulationInput.ResourceNames, values);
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
        OnPropertyChanged(nameof(CanExportResult));
        RefreshConfigurationState();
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
        OnPropertyChanged(nameof(CanExportResult));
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
