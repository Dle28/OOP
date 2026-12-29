using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Avalonia.Playback;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Avalonia.ViewModels;

public sealed record SyncActorCard(
    string ActorId,
    string Label,
    string Role,
    string StateLabel,
    string WaitingLabel,
    bool HasWaiting,
    IReadOnlyList<string> HeldResources,
    bool HasHeldResources,
    string WorkLabel,
    bool CanDispatch,
    bool IsJustDispatched,
    string ActionHint,
    string AccentHex,
    string BgHex,
    string BorderHex,
    string BadgeBgHex,
    string BadgeFgHex);

public sealed record SyncResourceRow(
    string RawId,
    string Label,
    string ShortKey,
    string Purpose,
    int Count,
    string OwnerLabel,
    bool HasOwner,
    string WaitQueueLabel,
    bool HasWaiters,
    string CountBgHex,
    string CountFgHex);

public sealed record SyncBufferSlot(
    string PositionLabel,
    string ContentLabel,
    bool IsOccupied);

public partial class SynchronizationViewModel : ObservableObject, ISimulationAreaViewModel, ISimulationExportContext
{
    private const int MaximumVisibleBufferSlots = 20;
    private readonly ISimulationCatalog _catalog;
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
    [ObservableProperty] private bool liveFlowEnabled = true;
    [ObservableProperty] private bool showFullLabels = true;
    [ObservableProperty] private string statusText = "Chọn kịch bản rồi tạo mô phỏng.";

    public SynchronizationViewModel(ISimulationCatalog catalog)
    {
        _catalog = catalog;
        _configuration = new(SimulationResultExportService.ConfigurationEquals,
            input => $"{input.Scenario} · Producer {input.ProducerCount}/Consumer {input.ConsumerCount} · Reader {input.ReaderCount}/Writer {input.WriterCount}");
        _configuration.Changed += (_, _) => NotifyConfigurationProperties();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(SelectedScenario) or nameof(SelectedDiningMode) or nameof(BufferCapacity) or nameof(ProducerCount) or nameof(ConsumerCount) or nameof(ItemsPerProducer) or nameof(ItemsPerConsumer) or nameof(PhilosopherCount) or nameof(MealsPerPhilosopher) or nameof(ReaderCount) or nameof(WriterCount) or nameof(OperationsPerReader) or nameof(OperationsPerWriter) or nameof(CustomerCount) or nameof(WaitingChairs))
                _configuration.ObserveDraft(BuildInput());
        };
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        Themes.AppTheme.ThemeChanged += NotifyAll;
        LoadPreset("pc");
    }

    public PlaybackController<SynchronizationSnapshot> Playback { get; } = new();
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
        new(DiningPhilosophersMode.NaiveLeftFirst, "Lấy đũa trái trước (dễ Deadlock)"),
        new(DiningPhilosophersMode.ResourceOrdering, "Sắp thứ tự tài nguyên (An toàn)")
    ];

    public bool IsProducerConsumerSelected => SelectedScenario == SynchronizationScenario.ProducerConsumer;
    public bool IsDiningSelected => SelectedScenario == SynchronizationScenario.DiningPhilosophers;
    public bool IsReadersWritersSelected => SelectedScenario == SynchronizationScenario.ReadersWriters;
    public bool IsSleepingBarberSelected => SelectedScenario == SynchronizationScenario.SleepingBarber;

    public SynchronizationSnapshot? Snapshot => Playback.CurrentSnapshot;
    private SynchronizationScenario ResultScenario => _simulationInput?.Scenario ?? SelectedScenario;
    private DiningPhilosophersMode ResultDiningMode => _simulationInput?.DiningMode ?? SelectedDiningMode;
    public bool CanExportResult(string target) => target == "default" && Snapshot is not null &&
        SimulationResultExportService.ConfigurationEquals(_simulationInput, BuildInput());

    public bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error)
    {
        data = null;
        var input = BuildInput();
        if (target != "default" || Snapshot is null || !SimulationResultExportService.ConfigurationEquals(_simulationInput, input))
        {
            error = "Cấu hình đã thay đổi hoặc chưa có snapshot. Hãy tạo lại mô phỏng trước khi xuất.";
            return false;
        }
        data = new("synchronization", Scenarios.Single(item => item.Value == input.Scenario).Label, _simulationInput!, Snapshot);
        error = SimulationResultExportService.Validate(data);
        return error is null;
    }

    public void SetExportStatus(string message) => StatusText = message;
    public SimulationActionVisual CurrentAction =>
        SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault(), Snapshot?.IsDeadlocked == true);
    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps =>
        SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];

    public bool HasDeadlock => Snapshot?.DeadlockCycles.Count > 0;
    public bool UsesBuffer => _activeBufferCapacity > 0;
    public bool IsDiningScenario => ResultScenario == SynchronizationScenario.DiningPhilosophers;

    public string ScenarioGoalTitle => ResultScenario switch
    {
        SynchronizationScenario.ProducerConsumer => "Bài toán Sản xuất – Tiêu thụ (Vùng đệm hữu hạn)",
        SynchronizationScenario.DiningPhilosophers => ResultDiningMode == DiningPhilosophersMode.NaiveLeftFirst
            ? "Bài toán Triết gia ăn tối (Lấy đũa trái trước)"
            : "Bài toán Triết gia ăn tối (Sắp thứ tự tài nguyên)",
        SynchronizationScenario.ReadersWriters => "Bài toán Đọc – Ghi chung (Readers – Writers)",
        SynchronizationScenario.SleepingBarber => "Bài toán Thợ cắt tóc ngủ quên (Sleeping Barber)",
        _ => "Đồng bộ tiến trình"
    };

    public string ScenarioGoalDescription => ResultScenario switch
    {
        SynchronizationScenario.ProducerConsumer =>
            "Người sản xuất đặt hàng vào ô trống; người tiêu thụ lấy hàng từ ô có hàng. Dùng semaphore empty/full để đếm ô và khóa mutex để tránh ghi đè đồng thời.",
        SynchronizationScenario.DiningPhilosophers => ResultDiningMode == DiningPhilosophersMode.NaiveLeftFirst
            ? "Mỗi triết gia cần cả 2 chiếc đũa để ăn. Nếu tất cả đều cầm đũa trái trước rồi chờ đũa phải, hệ thống sẽ rơi vào vòng chờ chết (Deadlock)."
            : "Mọi triết gia luôn lấy đũa có số nhỏ trước rồi mới lấy đũa lớn, phá vỡ điều kiện chờ vòng tròn nên không bao giờ bị Deadlock.",
        SynchronizationScenario.ReadersWriters =>
            "Nhiều người đọc có thể đọc dữ liệu cùng lúc khi không có ai ghi; người ghi phải giữ khóa ghi độc lập để đảm bảo dữ liệu nhất quán.",
        SynchronizationScenario.SleepingBarber =>
            "Thợ cắt tóc ngủ khi không có khách. Khách tới sẽ ngồi vào ghế chờ nếu còn chỗ; nếu hết ghế, khách quay về (từ chối).",
        _ => string.Empty
    };

    public string LatestStepSummary
    {
        get
        {
            var s = Snapshot;
            if (s is null) return "Chưa bắt đầu.";
            if (s.IsDeadlocked) return "Bế tắc (Deadlock): không tiến trình nào còn chạy tiếp được!";
            if (s.IsCompleted) return "Hoàn tất: tất cả tác nhân đã xong công việc.";
            var last = s.Events.LastOrDefault();
            if (last is null) return "Nhấn một thẻ Sẵn sàng bên dưới hoặc bấm 'Chạy 1 bước tự động'.";
            return last.Description;
        }
    }

    public string ScenarioExtraBadge => Snapshot is null ? string.Empty : ResultScenario switch
    {
        SynchronizationScenario.ReadersWriters => $"Đang đọc: {Snapshot.ActiveReaders}",
        SynchronizationScenario.SleepingBarber => $"Từ chối: {Snapshot.RejectedCustomers}",
        SynchronizationScenario.ProducerConsumer => $"Trong kho: {Snapshot.Buffer.Count}/{_activeBufferCapacity}",
        _ => $"Sẵn sàng: {Snapshot.ReadyActorIds.Count}/{Snapshot.Actors.Count}"
    };

    public bool HasExtraBadge => Snapshot is not null;

    public string DeadlockBanner => Snapshot is { DeadlockCycles.Count: > 0 } s
        ? "DEADLOCK: " + string.Join("  |  ", s.DeadlockCycles.Select(c => string.Join(" → ", c.Append(c[0]).Select(ActorShortLabel))))
        : string.Empty;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var s = Snapshot;
            return
            [
                new("TRẠNG THÁI",
                    s is null ? "—" : s.IsDeadlocked ? "DEADLOCK" : s.IsCompleted ? "Hoàn tất" : "Đang chạy",
                    s?.IsDeadlocked == true ? "Có vòng chờ bế tắc" : "Theo bước hiện tại",
                    s?.IsDeadlocked == true ? MetricTone.Danger : s?.IsCompleted == true ? MetricTone.Success : MetricTone.Primary),
                new("SẴN SÀNG",
                    s is null ? "—" : $"{s.ReadyActorIds.Count}/{s.Actors.Count}",
                    "bấm thẻ để chạy",
                    MetricTone.Primary),
                new("ĐANG BỊ CHẶN",
                    s is null ? "—" : s.Actors.Count(a => a.State == VirtualActorState.Blocked).ToString(),
                    "chờ khóa / semaphore",
                    MetricTone.Warning)
            ];
        }
    }

    public IReadOnlyList<SyncActorCard> Actors => Snapshot?.Actors.Select(a =>
    {
        var isDispatched = a.Id == Snapshot.LastDispatchedActorId;
        var isBlocked = a.State == VirtualActorState.Blocked;
        var isDone = a.State == VirtualActorState.Terminated;
        var held = a.HeldResources.Select(ResourceShortLabel).ToArray();

        var dark = Themes.AppTheme.IsDark;
        var (accent, bg, border, badgeBg, badgeFg, stateLabel) = (isDispatched, isBlocked, isDone) switch
        {
            (_, _, true) => dark
                ? ("#94A3B8", "#181E2E", "#334155", "#273247", "#CBD5E1", "Đã xong")
                : ("#64748B", "#F8FAFC", "#CBD5E1", "#E2E8F0", "#475569", "Đã xong"),
            (_, true, _) => dark
                ? ("#FBBF24", "#2E2212", "#B47A20", "#3D2D12", "#FCD34D", "Đang chờ")
                : ("#D97706", "#FFFBEB", "#F59E0B", "#FEF3C7", "#92400E", "Đang chờ"),
            (true, _, _) => dark
                ? ("#34D399", "#122E27", "#1F8A68", "#153D32", "#6EE7B7", "Vừa chạy")
                : ("#059669", "#ECFDF5", "#10B981", "#D1FAE5", "#065F46", "Vừa chạy"),
            _ => dark
                ? ("#818CF8", "#1E2440", "#434C80", "#29305C", "#C7D2FE", "Sẵn sàng")
                : ("#4338CA", "#F5F7FF", "#C7D2FE", "#E0E7FF", "#3730A3", "Sẵn sàng")
        };

        var workText = ResultScenario switch
        {
            SynchronizationScenario.DiningPhilosophers => $"Đã ăn: {a.CompletedWork} bữa",
            SynchronizationScenario.ProducerConsumer when a.Role == "Producer" => $"Đã tạo: {a.CompletedWork} SP",
            SynchronizationScenario.ProducerConsumer => $"Đã lấy: {a.CompletedWork} SP",
            SynchronizationScenario.SleepingBarber when a.Role == "Barber" => $"Đã cắt: {a.CompletedWork} khách",
            SynchronizationScenario.SleepingBarber => a.CompletedWork > 0 ? "Đã xong lượt" : "Chưa xong",
            _ => $"Hoàn tất: {a.CompletedWork}"
        };

        return new SyncActorCard(
            a.Id,
            ActorLabel(a.Id),
            RoleLabel(a.Role),
            stateLabel,
            a.WaitingFor is null ? string.Empty : $"Chờ: {ResourceShortLabel(a.WaitingFor)}",
            a.WaitingFor is not null,
            held,
            held.Length > 0,
            workText,
            a.State == VirtualActorState.Ready,
            isDispatched,
            a.State == VirtualActorState.Ready ? "Bấm để chạy ▸" : isBlocked ? "Bị chặn" : "Hoàn tất",
            accent,
            bg,
            border,
            badgeBg,
            badgeFg);
    }).ToArray() ?? [];

    public IReadOnlyList<SyncResourceRow> Resources => Snapshot?.Resources.Select(r =>
    {
        var hasOwner = r.OwnerActorId is not null;
        var hasWaiters = r.WaitQueue.Count > 0;
        var isAvailable = r.Count > 0;
        var dark = Themes.AppTheme.IsDark;
        return new SyncResourceRow(
            r.Id,
            ResourceLabel(r.Id),
            r.Id,
            ResourcePurpose(r.Id),
            r.Count,
            hasOwner ? ActorLabel(r.OwnerActorId!) : "Đang trống",
            hasOwner,
            hasWaiters ? string.Join(", ", r.WaitQueue.Select(ActorShortLabel)) : "Không ai chờ",
            hasWaiters,
            isAvailable ? (dark ? "#13332B" : "#D1FAE5") : hasWaiters ? (dark ? "#382811" : "#FEF3C7") : (dark ? "#252A4A" : "#EEF2FF"),
            isAvailable ? (dark ? "#6EE7B7" : "#065F46") : hasWaiters ? (dark ? "#FCD34D" : "#92400E") : (dark ? "#C7D2FE" : "#4338CA"));
    }).ToArray() ?? [];

    public string BufferTitle => ResultScenario == SynchronizationScenario.SleepingBarber
        ? "Hàng ghế chờ của tiệm cắt tóc"
        : "Vùng đệm dùng chung (Buffer)";

    public string BufferSummary => Snapshot is null ? string.Empty : ResultScenario switch
    {
        SynchronizationScenario.SleepingBarber =>
            $"{Snapshot.WaitingCustomers}/{_activeBufferCapacity} ghế đang có khách · Đã từ chối: {Snapshot.RejectedCustomers}",
        SynchronizationScenario.ProducerConsumer =>
            $"{Snapshot.Buffer.Count}/{_activeBufferCapacity} ô đang có hàng · {_activeBufferCapacity - Snapshot.Buffer.Count} ô trống",
        _ => string.Empty
    };

    public IReadOnlyList<SyncBufferSlot> BufferSlots
    {
        get
        {
            var snapshot = Snapshot;
            if (snapshot is null || _activeBufferCapacity == 0) return [];
            var visibleCount = Math.Min(_activeBufferCapacity, MaximumVisibleBufferSlots);
            return Enumerable.Range(0, visibleCount).Select(index =>
            {
                var occupied = index < snapshot.Buffer.Count;
                var slotName = ResultScenario == SynchronizationScenario.SleepingBarber ? $"Ghế {index + 1}" : $"Ô {index + 1}";
                var content = occupied ? ItemLabel(snapshot.Buffer[index]) : "Trống";
                return new SyncBufferSlot(slotName, content, occupied);
            }).ToArray();
        }
    }

    public void AnswerQuiz(string option)
    {
        if (_currentQuiz is null || _currentQuiz.IsAnswered) return;
        var opts = _currentQuiz.Options.Select(o => o with { IsSelected = o.Key == option, IsRevealed = true }).ToArray();
        var correct = opts.FirstOrDefault(o => o.IsCorrect);
        _currentQuiz = _currentQuiz with
        {
            Options = opts,
            IsAnswered = true,
            Feedback = correct?.Key == option ? $"Chính xác! {correct?.Label}." : $"Đáp án đúng: {correct?.Label}."
        };
        OnPropertyChanged(nameof(CurrentQuiz));
    }

    [RelayCommand]
    private void LoadPreset(string key)
    {
        var p = SimulationPresets.Synchronization.FirstOrDefault(x => x.Key == key);
        if (p is null) return;
        SelectedScenario = p.Input.Scenario;
        SelectedDiningMode = p.Input.DiningMode;
        BufferCapacity = p.Input.BufferCapacity;
        ProducerCount = p.Input.ProducerCount;
        ConsumerCount = p.Input.ConsumerCount;
        ItemsPerProducer = p.Input.ItemsPerProducer;
        ItemsPerConsumer = p.Input.ItemsPerConsumer;
        PhilosopherCount = p.Input.PhilosopherCount;
        MealsPerPhilosopher = p.Input.MealsPerPhilosopher;
        ReaderCount = p.Input.ReaderCount;
        WriterCount = p.Input.WriterCount;
        OperationsPerReader = p.Input.OperationsPerReader;
        OperationsPerWriter = p.Input.OperationsPerWriter;
        CustomerCount = p.Input.CustomerCount;
        WaitingChairs = p.Input.WaitingChairs;
        CreateSimulation();
    }

    public bool TryExportScenarioJson(out string? json, out string? error)
    {
        error = null;
        json = ScenarioJsonFiles.SerializeSynchronization("Synchronization Scenario", BuildInput());
        return true;
    }

    public void ImportScenarioJson(string json)
    {
        var parsed = ScenarioJsonFiles.ParseSynchronization(json);
        if (parsed.Error is not null || parsed.Input is null)
        {
            StatusText = parsed.Error?.Message ?? "Không đọc được kịch bản JSON.";
            return;
        }
        var input = parsed.Input;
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
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        var input = BuildInput();
        var ticket = _configuration.BeginApply(input);
        var res = _catalog.CreateSynchronizationSession(input);
        if (!res.Succeeded)
        {
            StatusText = string.Join(" · ", res.Errors.Select(e => e.Message));
            _configuration.FailApply(ticket, StatusText);
            return;
        }

        _simulationInput = input;
        _configuration.CompleteApply(ticket, input);
        PresetChoice<SynchronizationPreset>.SelectOnly(Presets, preset => SimulationResultExportService.ConfigurationEquals(preset.Input, input));
        Playback.Attach(res.Session!, auto => auto ? new SimulationCommand(AutomaticDispatch: true) : new SimulationCommand(SelectedActorId, false));
        _activeBufferCapacity = SelectedScenario switch
        {
            SynchronizationScenario.ProducerConsumer => BufferCapacity,
            SynchronizationScenario.SleepingBarber => WaitingChairs,
            _ => 0
        };
        SelectedActorId = res.Session!.CurrentSnapshot.ReadyActorIds.FirstOrDefault();
        var scenarioLabel = Scenarios.FirstOrDefault(x => x.Value == SelectedScenario)?.Label ?? SelectedScenario.ToString();
        StatusText = $"Đã tạo kịch bản: {scenarioLabel}.";
        BuildQuiz();
        NotifyAll();
    }

    private SynchronizationInput BuildInput() => new(
            SelectedScenario, BufferCapacity, ProducerCount, ConsumerCount,
            ItemsPerProducer, ItemsPerConsumer, PhilosopherCount, MealsPerPhilosopher, SelectedDiningMode)
        {
            ReaderCount = ReaderCount,
            WriterCount = WriterCount,
            OperationsPerReader = OperationsPerReader,
            OperationsPerWriter = OperationsPerWriter,
            CustomerCount = CustomerCount,
            WaitingChairs = WaitingChairs
        };

    partial void OnSelectedScenarioChanged(SynchronizationScenario value)
    {
        OnPropertyChanged(nameof(IsProducerConsumerSelected));
        OnPropertyChanged(nameof(IsDiningSelected));
        OnPropertyChanged(nameof(IsReadersWritersSelected));
        OnPropertyChanged(nameof(IsSleepingBarberSelected));
    }

    private void NotifyConfigurationProperties()
    {
        OnPropertyChanged(nameof(ConfigurationStatus)); OnPropertyChanged(nameof(ConfigurationStatusLabel));
        OnPropertyChanged(nameof(ConfigurationStatusColor)); OnPropertyChanged(nameof(ConfigurationWarningText));
        OnPropertyChanged(nameof(AppliedConfigurationSummary)); OnPropertyChanged(nameof(ConfigurationChangesSummary));
        OnPropertyChanged(nameof(CanExportResult));
    }

    [RelayCommand]
    private void DispatchActor(string actorId)
    {
        if (Snapshot?.ReadyActorIds.Contains(actorId, StringComparer.Ordinal) != true || !Playback.CanStepForward) return;
        SelectedActorId = actorId;
        Playback.StepForwardCommand.Execute(null);
    }

    [RelayCommand]
    private void AutoDispatch()
    {
        var next = Snapshot?.ReadyActorIds.FirstOrDefault();
        if (next is not null) DispatchActor(next);
    }

    private void BuildQuiz()
    {
        var s = Snapshot;
        if (s is null) { _currentQuiz = null; return; }
        _currentQuiz = new("Trạng thái hiện tại của hệ thống là gì?",
        [
            new("run", "Còn tiến trình Sẵn sàng", !s.IsDeadlocked && !s.IsCompleted, false, false),
            new("dead", "Bị bế tắc (Deadlock)", s.IsDeadlocked, false, false),
            new("done", "Đã hoàn tất", s.IsCompleted, false, false)
        ], null, false);
    }

    private void OnSnapshotUpdated()
    {
        if (SelectedActorId is null || !(Snapshot?.ReadyActorIds ?? []).Contains(SelectedActorId, StringComparer.Ordinal))
            SelectedActorId = Snapshot?.ReadyActorIds.FirstOrDefault();
        BuildQuiz();
        NotifyAll();
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction));
        OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz));
        OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(Actors));
        OnPropertyChanged(nameof(Resources));
        OnPropertyChanged(nameof(UsesBuffer));
        OnPropertyChanged(nameof(IsDiningScenario));
        OnPropertyChanged(nameof(BufferTitle));
        OnPropertyChanged(nameof(BufferSummary));
        OnPropertyChanged(nameof(BufferSlots));
        OnPropertyChanged(nameof(HasDeadlock));
        OnPropertyChanged(nameof(DeadlockBanner));
        OnPropertyChanged(nameof(Events));
        OnPropertyChanged(nameof(ScenarioGoalTitle));
        OnPropertyChanged(nameof(ScenarioGoalDescription));
        OnPropertyChanged(nameof(LatestStepSummary));
        OnPropertyChanged(nameof(ScenarioExtraBadge));
        OnPropertyChanged(nameof(HasExtraBadge));
    }

    public static string ActorLabel(string id)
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

    public static string ActorShortLabel(string id)
    {
        if (TryGetOrdinalId(id, "Producer-", out var producer)) return $"SX {producer}";
        if (TryGetOrdinalId(id, "Consumer-", out var consumer)) return $"TT {consumer}";
        if (TryGetOrdinalId(id, "Reader-", out var reader)) return $"Đọc {reader}";
        if (TryGetOrdinalId(id, "Writer-", out var writer)) return $"Ghi {writer}";
        if (id == "Barber") return "Thợ cắt";
        if (TryGetOrdinalId(id, "Customer-", out var cust)) return $"Khách {cust}";
        if (TryGetOrdinalId(id, "Philosopher-", out var phil)) return $"TG {phil + 1}";
        return id;
    }

    private static string RoleLabel(string role) => role switch
    {
        "Producer" => "Người sản xuất",
        "Consumer" => "Người tiêu thụ",
        "Philosopher" => "Triết gia",
        "Reader" => "Người đọc",
        "Writer" => "Người ghi",
        "Barber" => "Thợ cắt tóc",
        "Customer" => "Khách hàng",
        _ => role
    };

    public static string ResourceLabel(string id) => id switch
    {
        "empty" => "Ô trống",
        "full" => "Ô có hàng",
        "mutex" => "Khóa vùng đệm",
        "rw_mutex" => "Khóa ghi",
        "read_mutex" => "Khóa đếm đọc",
        "customers" => "Khách đang chờ",
        "barber_ready" => "Thợ sẵn sàng",
        "chair_mutex" => "Khóa ghế chờ",
        _ when TryGetOrdinalId(id, "fork-", out var fork) => $"Đũa {fork + 1}",
        _ => id
    };

    public static string ResourceShortLabel(string id) => id switch
    {
        "empty" => "Ô trống",
        "full" => "Ô hàng",
        "mutex" => "Khóa kho",
        "rw_mutex" => "Khóa ghi",
        "read_mutex" => "Khóa đọc",
        "customers" => "Khách chờ",
        "barber_ready" => "Thợ sẵn",
        "chair_mutex" => "Khóa ghế",
        _ when TryGetOrdinalId(id, "fork-", out var fork) => $"Đũa {fork + 1}",
        _ => id
    };

    private static string ResourcePurpose(string id) => id switch
    {
        "empty" => "Semaphore đếm số ô trống còn lại",
        "full" => "Semaphore đếm số sản phẩm sẵn sàng",
        "mutex" => "Khóa bảo vệ buffer khỏi ghi đè đồng thời",
        "rw_mutex" => "Khóa độc quyền khi ghi dữ liệu",
        "read_mutex" => "Khóa bảo vệ biến đếm người đọc",
        "customers" => "Semaphore báo số khách đang đợi",
        "barber_ready" => "Semaphore báo thợ cắt tóc đã sẵn sàng",
        "chair_mutex" => "Khóa bảo vệ danh sách ghế chờ",
        _ when id.StartsWith("fork-", StringComparison.Ordinal) => "Tài nguyên dùng chung giữa 2 triết gia",
        _ => "Tài nguyên đồng bộ"
    };

    private static string ItemLabel(string id)
    {
        const string prefix = "Item-";
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return ActorShortLabel(id);
        var itemIndex = id.LastIndexOf('-');
        if (itemIndex <= prefix.Length || !int.TryParse(id[(itemIndex + 1)..], out var number)) return id;
        return $"{ActorShortLabel(id[prefix.Length..itemIndex])} #{number}";
    }

    private static bool TryGetOrdinalId(string id, string prefix, out int ordinal)
    {
        if (id.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(id[prefix.Length..], out ordinal))
            return true;
        ordinal = 0;
        return false;
    }
}
