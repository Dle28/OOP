using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;
using OsSim.Avalonia.Playback;

namespace OsSim.Avalonia.ViewModels;

public sealed record SyncActorCard(string ActorId, string Label, string Role, string State, string WaitingText, string WorkLabel, bool CanDispatch, string BgHex, string BorderHex);
public sealed record SyncResourceRow(string Id, int Count, string Owner, string WaitQueue);
public sealed record SyncEdgeRow(string From, string Arrow, string To, string Kind, bool IsAllocation);

public partial class SynchronizationViewModel : ObservableObject, ISimulationAreaViewModel
{
    private readonly SimulationCatalog _catalog;
    private int _activeBufferCapacity;
    private QuizPromptVisual? _currentQuiz;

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
        Playback.SnapshotUpdated += OnSnapshotUpdated;
        LoadPreset("pc");
    }

    public PlaybackController<SynchronizationSnapshot> Playback { get; } = new();
    public object ActivePlayback => Playback;
    public SimulationArea Area => SimulationArea.Synchronization;
    public string Title => "Đồng bộ tiến trình";
    public string Subtitle => "Producer–Consumer, Dining, Readers–Writers, Sleeping Barber & RAG.";
    public string VirtualClockLabel => Snapshot is null ? "bước 0" : $"bước {Snapshot.StepNumber}";
    public IReadOnlyList<SynchronizationPreset> Presets => SimulationPresets.Synchronization;
    public IReadOnlyList<SelectionOption<SynchronizationScenario>> Scenarios { get; } =
    [
        new(SynchronizationScenario.ProducerConsumer, "Producer – Consumer"),
        new(SynchronizationScenario.DiningPhilosophers, "Triết gia ăn tối"),
        new(SynchronizationScenario.ReadersWriters, "Readers – Writers"),
        new(SynchronizationScenario.SleepingBarber, "Sleeping Barber")
    ];
    public IReadOnlyList<SelectionOption<DiningPhilosophersMode>> DiningModes { get; } =
    [
        new(DiningPhilosophersMode.NaiveLeftFirst, "Lấy trái trước (Deadlock)"),
        new(DiningPhilosophersMode.ResourceOrdering, "Phân cấp tài nguyên (An toàn)")
    ];

    public SynchronizationSnapshot? Snapshot => Playback.CurrentSnapshot;
    public SimulationActionVisual CurrentAction => SimulationActionNarrator.Describe(Area, Snapshot?.Events.LastOrDefault(), Snapshot?.IsDeadlocked == true);
    public IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps => SimulationActionNarrator.GetPseudocode(Area, CurrentAction.ActivePseudocodeIndex);
    public QuizPromptVisual? CurrentQuiz => _currentQuiz;
    public IReadOnlyList<SimulationEvent> Events => Snapshot?.Events.Reverse().ToArray() ?? [];
    public bool HasDeadlock => Snapshot?.DeadlockCycles.Count > 0;
    public string DeadlockBanner => Snapshot is { DeadlockCycles.Count: > 0 } s
        ? "DEADLOCK: " + string.Join(" | ", s.DeadlockCycles.Select(c => string.Join(" → ", c.Append(c[0]))))
        : string.Empty;

    public IReadOnlyList<MetricCardVisual> MetricCards
    {
        get
        {
            var s = Snapshot;
            return
            [
                new("TRẠNG THÁI", s is null ? "—" : s.IsDeadlocked ? "DEADLOCK" : s.IsCompleted ? "Hoàn tất" : "Đang chạy",
                    s?.IsDeadlocked == true ? "Có chu trình chờ" : "Theo snapshot", s?.IsDeadlocked == true ? MetricTone.Danger : s?.IsCompleted == true ? MetricTone.Success : MetricTone.Primary),
                new("ACTOR SẴN SÀNG", s is null ? "—" : $"{s.ReadyActorIds.Count}/{s.Actors.Count}", "nhấn thẻ để chạy", MetricTone.Primary),
                new("BỊ CHẶN", s is null ? "—" : s.Actors.Count(a => a.State == VirtualActorState.Blocked).ToString(), "chờ semaphore/mutex", MetricTone.Warning)
            ];
        }
    }

    public IReadOnlyList<SyncActorCard> Actors => Snapshot?.Actors.Select(a =>
    {
        var bg = a.Id == Snapshot.LastDispatchedActorId ? "#E8F5EF" : a.State == VirtualActorState.Blocked ? "#FFF3E7" : "#F0F1FB";
        var border = a.Id == Snapshot.LastDispatchedActorId ? "#006C4A" : a.State == VirtualActorState.Blocked ? "#A85A12" : "#DADDEF";
        var st = a.State switch { VirtualActorState.Ready => "Sẵn sàng", VirtualActorState.Blocked => "Đang chờ", _ => "Kết thúc" };
        return new SyncActorCard(a.Id, a.Id, a.Role, st, a.WaitingFor is null ? "—" : $"Chờ: {a.WaitingFor}",
            $"Xong: {a.CompletedWork}", a.State == VirtualActorState.Ready, bg, border);
    }).ToArray() ?? [];

    public IReadOnlyList<SyncResourceRow> Resources => Snapshot?.Resources.Select(r =>
        new SyncResourceRow(r.Id, r.Count, r.OwnerActorId ?? "—", r.WaitQueue.Count == 0 ? "—" : string.Join(", ", r.WaitQueue))).ToArray() ?? [];

    public IReadOnlyList<string> BufferItems => Snapshot?.Buffer.ToArray() ?? [];
    public string BufferSummary => Snapshot is null ? "" : _activeBufferCapacity == 0
        ? "Kịch bản này không dùng buffer."
        : $"Buffer / Ghế chờ: {Snapshot.Buffer.Count}/{_activeBufferCapacity}";

    public IReadOnlyList<SyncEdgeRow> WaitGraphEdges => Snapshot?.WaitForGraph.SelectMany(e =>
    {
        var list = new List<SyncEdgeRow> { new(e.WaiterActorId, "→", e.ResourceId, "CHỜ", false) };
        if (e.OwnerActorId is not null) list.Add(new(e.ResourceId, "→", e.OwnerActorId, "GIỮ", true));
        return list;
    }).ToArray() ?? [];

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
        var p = SimulationPresets.Synchronization.FirstOrDefault(x => x.Key == key);
        if (p is null) return;
        SelectedScenario = p.Input.Scenario; SelectedDiningMode = p.Input.DiningMode;
        BufferCapacity = p.Input.BufferCapacity; ProducerCount = p.Input.ProducerCount; ConsumerCount = p.Input.ConsumerCount;
        ItemsPerProducer = p.Input.ItemsPerProducer; ItemsPerConsumer = p.Input.ItemsPerConsumer;
        PhilosopherCount = p.Input.PhilosopherCount; MealsPerPhilosopher = p.Input.MealsPerPhilosopher;
        ReaderCount = p.Input.ReaderCount; WriterCount = p.Input.WriterCount;
        OperationsPerReader = p.Input.OperationsPerReader; OperationsPerWriter = p.Input.OperationsPerWriter;
        CustomerCount = p.Input.CustomerCount; WaitingChairs = p.Input.WaitingChairs;
        CreateSimulation();
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        var input = new SynchronizationInput(SelectedScenario, BufferCapacity, ProducerCount, ConsumerCount,
            ItemsPerProducer, ItemsPerConsumer, PhilosopherCount, MealsPerPhilosopher, SelectedDiningMode)
        {
            ReaderCount = ReaderCount, WriterCount = WriterCount,
            OperationsPerReader = OperationsPerReader, OperationsPerWriter = OperationsPerWriter,
            CustomerCount = CustomerCount, WaitingChairs = WaitingChairs
        };
        var res = _catalog.CreateSynchronizationSession(input);
        if (!res.Succeeded) { StatusText = string.Join(" · ", res.Errors.Select(e => e.Message)); return; }
        Playback.Attach(res.Session!, auto => auto ? new SimulationCommand(AutomaticDispatch: true) : new SimulationCommand(SelectedActorId, false));
        _activeBufferCapacity = SelectedScenario == SynchronizationScenario.ProducerConsumer ? BufferCapacity : SelectedScenario == SynchronizationScenario.SleepingBarber ? WaitingChairs : 0;
        SelectedActorId = res.Session!.CurrentSnapshot.ReadyActorIds.FirstOrDefault();
        StatusText = $"Đã tạo {SelectedScenario}.";
        BuildQuiz();
        NotifyAll();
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
            new("run", "Còn actor Sẵn sàng", !s.IsDeadlocked && !s.IsCompleted, false, false),
            new("dead", "Bị Deadlock", s.IsDeadlocked, false, false),
            new("done", "Hoàn tất", s.IsCompleted, false, false)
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
        OnPropertyChanged(nameof(Snapshot)); OnPropertyChanged(nameof(VirtualClockLabel));
        OnPropertyChanged(nameof(CurrentAction)); OnPropertyChanged(nameof(PseudocodeSteps));
        OnPropertyChanged(nameof(CurrentQuiz)); OnPropertyChanged(nameof(MetricCards));
        OnPropertyChanged(nameof(Actors)); OnPropertyChanged(nameof(Resources));
        OnPropertyChanged(nameof(BufferItems)); OnPropertyChanged(nameof(BufferSummary));
        OnPropertyChanged(nameof(WaitGraphEdges)); OnPropertyChanged(nameof(HasDeadlock));
        OnPropertyChanged(nameof(DeadlockBanner)); OnPropertyChanged(nameof(Events));
    }
}
