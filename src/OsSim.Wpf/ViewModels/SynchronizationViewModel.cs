using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;
using OsSim.Wpf.Playback;

namespace OsSim.Wpf.ViewModels;

public partial class SynchronizationViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private const int MaximumVisibleBufferSlots = 20;
    private readonly SimulationCatalog _catalog;
    private readonly SimulationConfigurationPresenter<SynchronizationInput> _configuration;
    private int _activeBufferCapacity;
    private QuizPromptVisual? _currentQuiz;
    private SynchronizationInput? _simulationInput;

    [ObservableProperty] private SynchronizationScenario selectedScenario = SynchronizationScenario.ProducerConsumer;
    [ObservableProperty] private DiningPhilosophersMode selectedDiningMode = DiningPhilosophersMode.NaiveLeftFirst;
    [ObservableProperty] private int bufferCapacity = 3;
    [ObservableProperty] private int producerCount = 1;
    [ObservableProperty] private int consumerCount = 1;
    [ObservableProperty] private int itemsPerProducer = 3;
    [ObservableProperty] private int itemsPerConsumer = 3;
    [ObservableProperty] private int philosopherCount = 5;
    [ObservableProperty] private int mealsPerPhilosopher = 2;
    [ObservableProperty] private int readerCount = 2;
    [ObservableProperty] private int writerCount = 2;
    [ObservableProperty] private int operationsPerReader = 2;
    [ObservableProperty] private int operationsPerWriter = 1;
    [ObservableProperty] private int customerCount = 5;
    [ObservableProperty] private int waitingChairs = 2;
    [ObservableProperty] private string? selectedActorId;
    [ObservableProperty] private string statusText = "Chọn kịch bản rồi tạo mô phỏng.";

    public SynchronizationViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.Scenario} · Producer {input.ProducerCount}/Consumer {input.ConsumerCount} · Reader {input.ReaderCount}/Writer {input.WriterCount}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(SelectedScenario) or nameof(SelectedDiningMode) or nameof(BufferCapacity) or nameof(ProducerCount) or nameof(ConsumerCount) or nameof(ItemsPerProducer) or nameof(ItemsPerConsumer) or nameof(PhilosopherCount) or nameof(MealsPerPhilosopher) or nameof(ReaderCount) or nameof(WriterCount) or nameof(OperationsPerReader) or nameof(OperationsPerWriter) or nameof(CustomerCount) or nameof(WaitingChairs))
                RefreshConfigurationState();
        };
        Playback = new PlaybackController<SynchronizationSnapshot>();
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        CreateSimulation();
    }

    public PlaybackController<SynchronizationSnapshot> Playback { get; }
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Synchronization;
    public string Title => "Đồng bộ tiến trình";
    public string Subtitle => "Quan sát Mutex, Semaphore, vùng găng và cách phát hiện / tránh Deadlock.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public SimulationConfigurationStatus ConfigurationStatus => _configuration.Status;
    public string ConfigurationStatusLabel => _configuration.StatusLabel;
    public string ConfigurationStatusColor => _configuration.StatusColor;
    public string ConfigurationWarningText => _configuration.WarningText;
    public string AppliedConfigurationSummary => _configuration.AppliedSummary;
    public string ConfigurationChangesSummary => _configuration.ChangesSummary;

    public IReadOnlyList<PresetChoice<SynchronizationPreset>> Presets { get; } = SimulationPresets.Synchronization
        .Select(preset => new PresetChoice<SynchronizationPreset>(preset.Key, preset.Label, preset.Description, preset)).ToArray();

    public IReadOnlyList<SelectionOption<SynchronizationScenario>> Scenarios { get; } =
    [
        new(SynchronizationScenario.ProducerConsumer, "Sản xuất – Tiêu thụ (Buffer)"),
        new(SynchronizationScenario.DiningPhilosophers, "5 Triết gia ăn tối"),
        new(SynchronizationScenario.ReadersWriters, "Đọc – Ghi chung (R/W)"),
        new(SynchronizationScenario.SleepingBarber, "Thợ cắt tóc ngủ quên")
    ];

    public IReadOnlyList<SelectionOption<DiningPhilosophersMode>> DiningModes { get; } =
    [
        new(DiningPhilosophersMode.NaiveLeftFirst, "Lấy đũa trái trước (có thể deadlock)"),
        new(DiningPhilosophersMode.ResourceOrdering, "Phân cấp tài nguyên (tránh deadlock)")
    ];

    public Visibility ProducerConsumerVisibility => SelectedScenario == SynchronizationScenario.ProducerConsumer ? Visibility.Visible : Visibility.Collapsed;
    public Visibility DiningVisibility => SelectedScenario == SynchronizationScenario.DiningPhilosophers ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ReadersWritersVisibility => SelectedScenario == SynchronizationScenario.ReadersWriters ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SleepingBarberVisibility => SelectedScenario == SynchronizationScenario.SleepingBarber ? Visibility.Visible : Visibility.Collapsed;
    public Visibility BufferSectionVisibility => SelectedScenario is SynchronizationScenario.ProducerConsumer or SynchronizationScenario.SleepingBarber ? Visibility.Visible : Visibility.Collapsed;

    public SynchronizationSnapshot? Snapshot => Playback.CurrentSnapshot;
    private SynchronizationScenario ResultScenario => _simulationInput?.Scenario ?? SelectedScenario;
    public bool CanExportResult(string target) => target == "default" && Snapshot is not null &&
        SimulationResultExportService.ConfigurationEquals(_simulationInput, BuildInput());

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        var currentInput = BuildInput();
        if (target != "default" || Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_simulationInput, currentInput))
        {
            error = "Cấu hình đã thay đổi hoặc chưa có snapshot. Hãy tạo lại mô phỏng trước khi xuất.";
            return false;
        }
        data = new("synchronization", Scenarios.Single(item => item.Value == currentInput.Scenario).Label, _simulationInput!, Snapshot);
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;

    private void RefreshConfigurationState() => _configuration.ObserveDraft(BuildInput());

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult));
    }

    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault(), Snapshot?.IsDeadlocked == true);

    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);

    public QuizPromptVisual? CurrentQuiz => _currentQuiz;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var snapshot = Snapshot;
            var status = snapshot is null ? "Chưa tạo"
                : snapshot.IsDeadlocked ? "DEADLOCK"
                : snapshot.IsCompleted ? "Hoàn tất"
                : "Đang chạy";
            var statusTone = snapshot?.IsDeadlocked == true ? MetricTone.Danger
                : snapshot?.IsCompleted == true ? MetricTone.Success
                : MetricTone.Primary;
            var readyCount = snapshot?.ReadyActorIds.Count ?? 0;
            var actorCount = snapshot?.Actors.Count ?? 0;
            var blockedCount = snapshot?.Actors.Count(actor => actor.State == VirtualActorState.Blocked) ?? 0;
            return
            [
                new MetricCardVisual("TRẠNG THÁI", status,
                    snapshot?.IsDeadlocked == true ? "Có chu trình chờ" : "Theo snapshot hiện tại", statusTone),
                new MetricCardVisual("ACTOR SẴN SÀNG", snapshot is null ? "—" : $"{readyCount} / {actorCount}",
                    "bấm thẻ để dispatch", MetricTone.Primary),
                new MetricCardVisual("ĐANG BỊ CHẶN", snapshot is null ? "—" : blockedCount.ToString(),
                    "trên semaphore / mutex", blockedCount > 0 ? MetricTone.Warning : MetricTone.Primary)
            ];
        }
    }

    public string StepText => Snapshot is null ? "Chưa chạy" : $"Bước {Snapshot.StepNumber}";

    public IReadOnlyList<SynchronizationActorDisplay> Actors => Snapshot?.Actors
        .Select(actor => new SynchronizationActorDisplay(
            actor.Id,
            ActorLabel(actor.Id),
            actor.Role switch
            {
                "Producer" => "Nhà sản xuất",
                "Consumer" => "Người tiêu dùng",
                "Philosopher" => "Triết gia",
                "Reader" => "Người đọc",
                "Writer" => "Người ghi",
                "Barber" => "Thợ cắt tóc",
                "Customer" => "Khách hàng",
                _ => actor.Role
            },
            actor.State switch
            {
                VirtualActorState.Ready => "Sẵn sàng",
                VirtualActorState.Blocked => "Đang chờ",
                VirtualActorState.Terminated => "Kết thúc",
                _ => actor.State.ToString()
            },
            actor.CompletedWork,
            actor.WaitingFor is null ? null : ResourceLabel(actor.WaitingFor),
            string.Join(", ", actor.HeldResources.Select(ResourceLabel)),
            actor.Id == Snapshot!.LastDispatchedActorId,
            actor.State == VirtualActorState.Ready,
            actor.Id == Snapshot!.LastDispatchedActorId ? Snapshot.StepNumber : -1))
        .ToArray() ?? [];

    public IReadOnlyList<SynchronizationResourceDisplay> Resources => Snapshot?.Resources
        .Select(resource => new SynchronizationResourceDisplay(
            ResourceLabel(resource.Id), resource.Count,
            resource.OwnerActorId is null ? "—" : ActorLabel(resource.OwnerActorId),
            resource.WaitQueue.Count == 0 ? "—" : string.Join(", ", resource.WaitQueue.Select(ActorLabel))))
        .ToArray() ?? [];

    public string BufferSummary
    {
        get
        {
            var snapshot = Snapshot;
            if (snapshot is null) return "Chưa có buffer.";
            if (ResultScenario == SynchronizationScenario.SleepingBarber)
                return $"Ghế chờ: {snapshot.WaitingCustomers}/{_activeBufferCapacity} · Từ chối: {snapshot.RejectedCustomers}";
            if (_activeBufferCapacity == 0)
                return "Không dùng buffer trong kịch bản này.";
            return $"Buffer: {snapshot.Buffer.Count}/{_activeBufferCapacity} sản phẩm";
        }
    }

    public IReadOnlyList<BufferSlotVisual> BufferSlots
    {
        get
        {
            var snapshot = Snapshot;
            if (snapshot is null || _activeBufferCapacity == 0) return [];
            var visibleCount = Math.Min(_activeBufferCapacity, MaximumVisibleBufferSlots);
            return Enumerable.Range(0, visibleCount).Select(index =>
            {
                var isOccupied = index < snapshot.Buffer.Count;
                return new BufferSlotVisual(
                    ResultScenario == SynchronizationScenario.SleepingBarber ? $"Ghế {index + 1}" : $"Ô {index + 1}",
                    isOccupied ? ItemLabel(snapshot.Buffer[index]) : "Trống",
                    isOccupied,
                    -1);
            }).ToArray();
        }
    }

    public SyncRagGraphVisual SyncRagGraph =>
        SynchronizationRagProjector.Project(Snapshot, ActorLabel, ResourceLabel);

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
        var preset = SimulationPresets.Synchronization.FirstOrDefault(p => p.Key == presetKey);
        if (preset is null) return;
        ApplyInput(preset.Input);
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        var input = BuildInput();
        var ticket = _configuration.BeginApply(input);
        var result = _catalog.CreateSynchronizationSession(input);
        if (!result.Succeeded)
        {
            StatusText = string.Join(Environment.NewLine, result.Errors.Select(error => error.Message));
            _configuration.FailApply(ticket, StatusText);
            return;
        }

        Playback.Attach(result.Session!, automatic => automatic
            ? new SimulationCommand(AutomaticDispatch: true)
            : new SimulationCommand(SelectedActorId, AutomaticDispatch: false));
        _activeBufferCapacity = SelectedScenario switch
        {
            SynchronizationScenario.ProducerConsumer => BufferCapacity,
            SynchronizationScenario.SleepingBarber => WaitingChairs,
            _ => 0
        };
        _simulationInput = input;
        _configuration.CompleteApply(ticket, input);
        PresetChoice<SynchronizationPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, input));
        SelectedActorId = result.Session!.CurrentSnapshot.ReadyActorIds.FirstOrDefault();
        var scenarioLabel = Scenarios.Single(option => option.Value == SelectedScenario).Label;
        StatusText = $"Đã tạo {scenarioLabel}.";
        BuildQuiz();
        NotifySnapshotProperties();
    }

    [RelayCommand]
    private void DispatchActor(string actorId)
    {
        if (Snapshot?.ReadyActorIds.Contains(actorId, StringComparer.Ordinal) != true || !Playback.CanStepForward)
        {
            return;
        }

        SelectedActorId = actorId;
        Playback.StepForwardCommand.Execute(null);
    }

    [RelayCommand]
    private void AutoDispatch()
    {
        var next = Snapshot?.ReadyActorIds.FirstOrDefault();
        if (next is not null) DispatchActor(next);
    }

    [RelayCommand]
    private void ExportJson()
    {
        var dialog = new SaveFileDialog { FileName = "sync-scenario.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, ScenarioJsonFiles.SerializeSynchronization("Sync Scenario", BuildInput()));
            StatusText = $"Đã xuất {Path.GetFileName(dialog.FileName)}.";
        }
    }

    [RelayCommand]
    private void ImportJson()
    {
        var dialog = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        var parsed = ScenarioJsonFiles.ParseSynchronization(File.ReadAllText(dialog.FileName));
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được JSON.";
            return;
        }

        ApplyInput(parsed.Input);
        CreateSimulation();
    }

    private SynchronizationInput BuildInput() => new(
        SelectedScenario, BufferCapacity, ProducerCount, ConsumerCount, ItemsPerProducer, ItemsPerConsumer,
        PhilosopherCount, MealsPerPhilosopher, SelectedDiningMode)
    {
        ReaderCount = ReaderCount,
        WriterCount = WriterCount,
        OperationsPerReader = OperationsPerReader,
        OperationsPerWriter = OperationsPerWriter,
        CustomerCount = CustomerCount,
        WaitingChairs = WaitingChairs
    };

    private void ApplyInput(SynchronizationInput input)
    {
        SelectedScenario = input.Scenario;
        SelectedDiningMode = input.DiningMode;
        BufferCapacity = input.BufferCapacity;
        ProducerCount = input.ProducerCount;
        ConsumerCount = input.ConsumerCount;
        ItemsPerProducer = input.ItemsPerProducer;
        ItemsPerConsumer = input.ItemsPerConsumer;
        PhilosopherCount = input.PhilosopherCount;
        MealsPerPhilosopher = input.MealsPerPhilosopher;
        ReaderCount = input.ReaderCount;
        WriterCount = input.WriterCount;
        OperationsPerReader = input.OperationsPerReader;
        OperationsPerWriter = input.OperationsPerWriter;
        CustomerCount = input.CustomerCount;
        WaitingChairs = input.WaitingChairs;
    }

    private void BuildQuiz()
    {
        var snap = Snapshot;
        if (snap is null) { _currentQuiz = null; return; }
        var isDead = snap.IsDeadlocked;
        _currentQuiz = new QuizPromptVisual(
            "Ở bước hiện tại, hệ thống đang trong trạng thái nào?",
            [
                new QuizOptionVisual("run", "Còn actor Sẵn sàng", !isDead && !snap.IsCompleted, false, false),
                new QuizOptionVisual("dead", "Bị Deadlock", isDead, false, false),
                new QuizOptionVisual("done", "Đã hoàn tất", snap.IsCompleted, false, false)
            ], null, false);
    }

    private void OnSnapshotUpdated()
    {
        if (SelectedActorId is null || !(Snapshot?.ReadyActorIds ?? []).Contains(SelectedActorId, StringComparer.Ordinal))
        {
            SelectedActorId = Snapshot?.ReadyActorIds.FirstOrDefault();
        }

        StatusText = Snapshot?.IsDeadlocked == true
            ? "DEADLOCK: xem chu trình đỏ trên đồ thị RAG."
            : Snapshot?.IsCompleted == true
                ? "Kịch bản đã hoàn tất."
                : Playback.StatusMessage;
        BuildQuiz();
        NotifySnapshotProperties();
    }

    partial void OnSelectedScenarioChanged(SynchronizationScenario value)
    {
        OnPropertyChanged(nameof(ProducerConsumerVisibility));
        OnPropertyChanged(nameof(DiningVisibility));
        OnPropertyChanged(nameof(ReadersWritersVisibility));
        OnPropertyChanged(nameof(SleepingBarberVisibility));
        OnPropertyChanged(nameof(BufferSectionVisibility));
        SelectedActorId = null;
        OnPropertyChanged(nameof(CanExportResult));
    }

    partial void OnSelectedDiningModeChanged(DiningPhilosophersMode value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnBufferCapacityChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnProducerCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnConsumerCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnItemsPerProducerChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnItemsPerConsumerChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnPhilosopherCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnMealsPerPhilosopherChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnReaderCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnWriterCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnOperationsPerReaderChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnOperationsPerWriterChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnCustomerCountChanged(int value) => OnPropertyChanged(nameof(CanExportResult));
    partial void OnWaitingChairsChanged(int value) => OnPropertyChanged(nameof(CanExportResult));

    private void NotifySnapshotProperties()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(CanExportResult));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(StepText));
        OnPropertyChanged(nameof(Actors));
        OnPropertyChanged(nameof(Resources));
        OnPropertyChanged(nameof(BufferSummary));
        OnPropertyChanged(nameof(BufferSlots));
        OnPropertyChanged(nameof(BufferSectionVisibility));
        OnPropertyChanged(nameof(SyncRagGraph));
        OnPropertyChanged(nameof(Events));
    }

    private static string ActorLabel(string id)
    {
        if (TryGetOrdinalId(id, "Producer-", out var producer)) return $"Người SX {producer}";
        if (TryGetOrdinalId(id, "Consumer-", out var consumer)) return $"Người TT {consumer}";
        if (TryGetOrdinalId(id, "Reader-", out var reader)) return $"Người đọc {reader}";
        if (TryGetOrdinalId(id, "Writer-", out var writer)) return $"Người ghi {writer}";
        if (id == "Barber") return "Thợ cắt tóc";
        if (TryGetOrdinalId(id, "Customer-", out var cust)) return $"Khách {cust}";
        if (TryGetOrdinalId(id, "Philosopher-", out var phil)) return $"Triết gia {phil + 1}";
        return id;
    }

    private static string ResourceLabel(string id) => id switch
    {
        "empty" => "Ô trống (empty)",
        "full" => "Ô có hàng (full)",
        "mutex" => "Khóa vùng đệm (mutex)",
        "rw_mutex" => "Khóa ghi (rw_mutex)",
        "read_mutex" => "Khóa đọc (read_mutex)",
        "customers" => "Khách chờ (customers)",
        "barber_ready" => "Thợ sẵn sàng",
        "chair_mutex" => "Khóa ghế chờ",
        _ when TryGetOrdinalId(id, "fork-", out var fork) => $"Đũa {fork + 1}",
        _ => id
    };

    private static string ItemLabel(string id)
    {
        const string prefix = "Item-";
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return ActorLabel(id);
        var itemIndex = id.LastIndexOf('-');
        if (itemIndex <= prefix.Length || !int.TryParse(id[(itemIndex + 1)..], out var number)) return id;
        return $"{ActorLabel(id[prefix.Length..itemIndex])} #{number}";
    }

    private static bool TryGetOrdinalId(string id, string prefix, out int ordinal)
    {
        if (id.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(id[prefix.Length..], out ordinal))
        {
            return true;
        }
        ordinal = 0;
        return false;
    }
}

public sealed record SynchronizationActorDisplay(
    string ActorId,
    string Id,
    string Role,
    string State,
    int CompletedWork,
    string? WaitingFor,
    string HeldResources,
    bool IsDispatched,
    bool CanDispatch,
    long PulseVersion)
{
    public bool IsBlocked => State == "Đang chờ";
    public string CompletedWorkLabel => $"Hoàn tất: {CompletedWork}";
}

public sealed record BufferSlotVisual(string PositionLabel, string ContentLabel, bool IsOccupied, long PulseVersion);
public sealed record SynchronizationResourceDisplay(string Id, int Count, string? OwnerActorId, string WaitQueue);
