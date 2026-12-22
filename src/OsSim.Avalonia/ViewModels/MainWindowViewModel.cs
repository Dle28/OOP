using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;
using OsSim.Avalonia.Playback;

namespace OsSim.Avalonia.ViewModels;

public sealed record CpuMemoryPresetOption(string Name, string Json, CpuMemoryWorkload Workload);

public sealed class MainWindowViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SimulationCatalog _catalog;
    private readonly CpuMemoryStudy _cpuMemoryStudy;
    private readonly AvaloniaPlaybackController[] _playbacks;
    private readonly string[] _sectionTitles = ["CPU Scheduling", "Synchronization", "Virtual Memory", "Banker", "CPU–Memory Integration"];
    private readonly string[] _sectionDescriptions = ["Điều phối tiến trình và thời gian CPU", "Actor, tài nguyên và trạng thái chờ", "Dịch địa chỉ và thay trang", "Phân bổ tài nguyên an toàn", "Theo dõi luồng CPU và bộ nhớ"] ;
    private CpuMemoryComparison? _cpuMemoryComparison;
    private CpuMemoryScenario? _currentScenario;
    private int _cpuMemoryViewStep;
    private int _selectedTabIndex;
    private CpuAlgorithm _selectedCpuAlgorithm = CpuAlgorithm.Fcfs;
    private SynchronizationScenario _selectedSynchronizationScenario = SynchronizationScenario.ProducerConsumer;
    private DiningPhilosophersMode _selectedDiningMode = DiningPhilosophersMode.NaiveLeftFirst;
    private PageReplacementAlgorithm _selectedMemoryAlgorithm = PageReplacementAlgorithm.Fifo;
    private CpuMemoryPresetOption? _selectedPreset;
    private string _cpuProcesses = "P1,0,7,2\nP2,2,4,1\nP3,4,1,0";
    private string _cpuQuantum = "2";
    private string _cpuOverhead = "0.5";
    private string _syncBufferCapacity = "3";
    private string _syncProducerCount = "1";
    private string _syncConsumerCount = "1";
    private string _syncItemsPerActor = "3";
    private string _syncPhilosopherCount = "5";
    private string _syncMeals = "2";
    private string _manualActorId = "Automatic";
    private string _bankerResources = "A,B,C";
    private string _bankerAvailable = "3,3,2";
    private string _bankerProcesses = "P0;0,1,0;7,5,3\nP1;2,0,0;3,2,2\nP2;3,0,2;9,0,2\nP3;2,1,1;2,2,2\nP4;0,0,2;4,3,3";
    private string _bankerRequestProcess = "P1";
    private string _bankerRequestAmounts = "0,1,0";
    private string _memoryReferences = "7,0,1,2,0,3,0,4,2,3,0,3,2";
    private string _memoryFrames = "3";
    private string _memoryTlbCapacity = "2";
    private string _memoryPageSize = "1";
    private string _memoryAddressBits = "8";
    private string _cpuMemoryJson = "";
    private string _status = "Chọn một phân hệ để chạy mô phỏng.";
    private string _bankerRequestStatus = "";
    private string _benchmarkStatus = "";
    private bool _isBenchmarkRunning;

    public MainWindowViewModel(SimulationCatalog catalog)
    {
        _catalog = catalog;
        _cpuMemoryStudy = catalog.CreateCpuMemoryStudy();
        _playbacks = Enumerable.Range(0, 5).Select(_ => new AvaloniaPlaybackController()).ToArray();
        foreach (var playback in _playbacks) playback.PropertyChanged += OnPlaybackPropertyChanged;
        Presets = LoadPresets();
        SelectedPreset = Presets.FirstOrDefault();
        CpuMemoryJson = SelectedPreset?.Json ?? "";

        NavigateCommand = new RelayCommand(parameter => { if (int.TryParse(Convert.ToString(parameter, CultureInfo.InvariantCulture), out var index)) SelectedTabIndex = index; });
        RunCpuCommand = new RelayCommand(RunCpu);
        RunSynchronizationCommand = new RelayCommand(RunSynchronization);
        RunBankerCommand = new RelayCommand(RunBanker);
        TestBankerRequestCommand = new RelayCommand(TestBankerRequest);
        RunMemoryCommand = new RelayCommand(RunMemory);
        RunCpuMemoryCommand = new RelayCommand(RunCpuMemoryCore);
        RunBenchmarkCommand = new RelayCommand(RunBenchmark, () => !IsBenchmarkRunning);
        LoadSelectedPresetCommand = new RelayCommand(LoadSelectedPreset);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public AvaloniaPlaybackController Playback => _playbacks[SelectedTabIndex];
    public AvaloniaPlaybackController CpuPlayback => _playbacks[0];
    public AvaloniaPlaybackController SynchronizationPlayback => _playbacks[1];
    public AvaloniaPlaybackController MemoryPlayback => _playbacks[2];
    public AvaloniaPlaybackController BankerPlayback => _playbacks[3];
    public AvaloniaPlaybackController CpuMemoryPlayback => _playbacks[4];
    public CpuSimulationSnapshot? CpuSnapshot => CpuPlayback.Snapshot as CpuSimulationSnapshot;
    public IReadOnlyList<CpuGanttRow> CpuGanttRows => CpuSnapshot?.GanttSegments.Select(segment => new CpuGanttRow(
        segment.IsIdle ? "IDLE" : segment.IsContextSwitch ? "CS" : segment.ProcessId ?? "—",
        $"{segment.Start:F1} – {segment.End:F1}", Math.Max(68d, (double)segment.Duration * 42d),
        new SolidColorBrush(Color.Parse(segment.IsIdle ? "#7A829A" : segment.IsContextSwitch ? "#A85A12" : "#5148D8")))).ToArray() ?? [];
    public SynchronizationSnapshot? SynchronizationSnapshot => SynchronizationPlayback.Snapshot as SynchronizationSnapshot;
    public BankerSnapshot? BankerSnapshot => BankerPlayback.Snapshot as BankerSnapshot;
    public IReadOnlyList<BankerGraphEdge> BankerGraphEdges => BankerSnapshot?.Processes.SelectMany(process => Enumerable.Range(0, BankerSnapshot.ResourceNames.Count).SelectMany(index =>
    {
        var resource = BankerSnapshot.ResourceNames[index]; var edges = new List<BankerGraphEdge>();
        if (process.Allocation[index] > 0) edges.Add(new BankerGraphEdge(resource, process.Id, $"Allocation {process.Allocation[index]}", "#087A55"));
        if (!process.IsFinished && process.Need[index] > 0) edges.Add(new BankerGraphEdge(process.Id, resource, $"Need {process.Need[index]} · claim", "#A85A12"));
        return edges;
    })).ToArray() ?? [];
    public IReadOnlyList<string> SyncActorOptions => ["Automatic", .. (SynchronizationSnapshot?.Actors.Select(actor => actor.Id) ?? [])];
    public IReadOnlyList<string> SyncWaitGraphRows => SynchronizationSnapshot?.WaitForGraph.Select(edge => $"{edge.WaiterActorId} → {edge.ResourceId} → {edge.OwnerActorId ?? "available"}").ToArray() ?? [];
    public IReadOnlyList<string> SyncDeadlockCycles => SynchronizationSnapshot?.DeadlockCycles.Select(cycle => $"DEADLOCK: {string.Join(" → ", cycle)}").ToArray() ?? [];
    public VirtualMemorySnapshot? MemorySnapshot => MemoryPlayback.Snapshot as VirtualMemorySnapshot;
    public CpuMemoryComparisonStep? CpuMemorySnapshot => CpuMemoryPlayback.Snapshot as CpuMemoryComparisonStep;
    public string SectionTitle => _sectionTitles[SelectedTabIndex];
    public string SectionDescription => _sectionDescriptions[SelectedTabIndex];
    public bool IsCpuSelected => SelectedTabIndex == 0;
    public bool IsSynchronizationSelected => SelectedTabIndex == 1;
    public bool IsMemorySelected => SelectedTabIndex == 2;
    public bool IsBankerSelected => SelectedTabIndex == 3;
    public bool IsCpuMemorySelected => SelectedTabIndex == 4;
    public IReadOnlyList<string> NavigationItems => _sectionTitles;
    public RelayCommand NavigateCommand { get; }

    public IReadOnlyList<CpuAlgorithm> CpuAlgorithms { get; } = Enum.GetValues<CpuAlgorithm>();
    public IReadOnlyList<SynchronizationScenario> SynchronizationScenarios { get; } = Enum.GetValues<SynchronizationScenario>();
    public IReadOnlyList<DiningPhilosophersMode> DiningModes { get; } = Enum.GetValues<DiningPhilosophersMode>();
    public IReadOnlyList<PageReplacementAlgorithm> MemoryAlgorithms { get; } = Enum.GetValues<PageReplacementAlgorithm>();
    public IReadOnlyList<CpuMemoryPresetOption> Presets { get; }

    public RelayCommand RunCpuCommand { get; }
    public RelayCommand RunSynchronizationCommand { get; }
    public RelayCommand RunBankerCommand { get; }
    public RelayCommand TestBankerRequestCommand { get; }
    public RelayCommand RunMemoryCommand { get; }
    public RelayCommand RunCpuMemoryCommand { get; }
    public RelayCommand RunBenchmarkCommand { get; }
    public RelayCommand LoadSelectedPresetCommand { get; }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (value is < 0 or > 4) return;
            if (Set(ref _selectedTabIndex, value))
            {
                foreach (var playback in _playbacks) if (playback.IsPlaying) playback.Pause();
                OnPropertyChanged(nameof(Playback)); OnPropertyChanged(nameof(SectionTitle)); OnPropertyChanged(nameof(SectionDescription));
                OnPropertyChanged(nameof(IsCpuSelected)); OnPropertyChanged(nameof(IsSynchronizationSelected)); OnPropertyChanged(nameof(IsMemorySelected));
                OnPropertyChanged(nameof(IsBankerSelected)); OnPropertyChanged(nameof(IsCpuMemorySelected));
            }
        }
    }

    public CpuAlgorithm SelectedCpuAlgorithm { get => _selectedCpuAlgorithm; set => Set(ref _selectedCpuAlgorithm, value); }
    public SynchronizationScenario SelectedSynchronizationScenario { get => _selectedSynchronizationScenario; set => Set(ref _selectedSynchronizationScenario, value); }
    public DiningPhilosophersMode SelectedDiningMode { get => _selectedDiningMode; set => Set(ref _selectedDiningMode, value); }
    public PageReplacementAlgorithm SelectedMemoryAlgorithm { get => _selectedMemoryAlgorithm; set => Set(ref _selectedMemoryAlgorithm, value); }
    public CpuMemoryPresetOption? SelectedPreset { get => _selectedPreset; set => Set(ref _selectedPreset, value); }
    public string CpuProcesses { get => _cpuProcesses; set => Set(ref _cpuProcesses, value); }
    public string CpuQuantum { get => _cpuQuantum; set => Set(ref _cpuQuantum, value); }
    public string CpuOverhead { get => _cpuOverhead; set => Set(ref _cpuOverhead, value); }
    public string SyncBufferCapacity { get => _syncBufferCapacity; set => Set(ref _syncBufferCapacity, value); }
    public string SyncProducerCount { get => _syncProducerCount; set => Set(ref _syncProducerCount, value); }
    public string SyncConsumerCount { get => _syncConsumerCount; set => Set(ref _syncConsumerCount, value); }
    public string SyncItemsPerActor { get => _syncItemsPerActor; set => Set(ref _syncItemsPerActor, value); }
    public string SyncPhilosopherCount { get => _syncPhilosopherCount; set => Set(ref _syncPhilosopherCount, value); }
    public string SyncMeals { get => _syncMeals; set => Set(ref _syncMeals, value); }
    public string ManualActorId { get => _manualActorId; set => Set(ref _manualActorId, value); }
    public string BankerResources { get => _bankerResources; set => Set(ref _bankerResources, value); }
    public string BankerAvailable { get => _bankerAvailable; set => Set(ref _bankerAvailable, value); }
    public string BankerProcesses { get => _bankerProcesses; set => Set(ref _bankerProcesses, value); }
    public string BankerRequestProcess { get => _bankerRequestProcess; set => Set(ref _bankerRequestProcess, value); }
    public string BankerRequestAmounts { get => _bankerRequestAmounts; set => Set(ref _bankerRequestAmounts, value); }
    public string MemoryReferences { get => _memoryReferences; set => Set(ref _memoryReferences, value); }
    public string MemoryFrames { get => _memoryFrames; set => Set(ref _memoryFrames, value); }
    public string MemoryTlbCapacity { get => _memoryTlbCapacity; set => Set(ref _memoryTlbCapacity, value); }
    public string MemoryPageSize { get => _memoryPageSize; set => Set(ref _memoryPageSize, value); }
    public string MemoryAddressBits { get => _memoryAddressBits; set => Set(ref _memoryAddressBits, value); }
    public string CpuMemoryJson { get => _cpuMemoryJson; set => Set(ref _cpuMemoryJson, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string BankerRequestStatus { get => _bankerRequestStatus; private set => Set(ref _bankerRequestStatus, value); }
    public string BenchmarkStatus { get => _benchmarkStatus; private set => Set(ref _benchmarkStatus, value); }
    public bool IsBenchmarkRunning { get => _isBenchmarkRunning; private set { if (Set(ref _isBenchmarkRunning, value) && RunBenchmarkCommand is not null) RunBenchmarkCommand.NotifyCanExecuteChanged(); } }
    public ObservableCollection<CpuMemoryBenchmarkRow> BenchmarkRows { get; } = [];
    public IReadOnlyList<CpuMemoryResultRow> CpuMemoryRows => CpuMemorySnapshot?.Runs.Select((run, index) =>
    {
        var labels = new[] { "FCFS + FIFO", "FCFS + LRU", "RR + FIFO", "RR + LRU" };
        var access = run.Access;
        return new CpuMemoryResultRow(labels[index], run.Cpu.Time, run.Memory.PageFaults,
            run.Memory.AccessCount - run.Memory.PageFaults,
            string.Join(" · ", run.Frames.Select(page => page is null ? "—" : $"{page.ProcessId}:{page.VirtualPageNumber}")),
            access is null ? "—" : $"{access.Reference.Tick.ProcessId} · VPN {access.Reference.Page.VirtualPageNumber} · F{access.FrameIndex} · {access.Outcome}",
            run.Memory.PageFaults * 28d + 24d);
    }).ToArray() ?? [];

    public string GetCpuMemoryCsv() => _cpuMemoryComparison is null
        ? ""
        : CpuMemoryFiles.TraceCsv(_cpuMemoryComparison, _cpuMemoryComparison.StepCount);

    public string GetCpuMemoryScenarioJson() => _currentScenario is null
        ? CpuMemoryJson
        : CpuMemoryFiles.SerializeScenario(_currentScenario with
        {
            ViewStep = _cpuMemoryComparison is null ? 0 : _cpuMemoryViewStep
        });

    public void ReportFileError(string message) => Status = message;

    public void LoadCpuMemoryJson(string json)
    {
        CpuMemoryJson = json;
        RunCpuMemoryCore();
    }

    public void RunCpuMemory() => RunCpuMemoryCommand.Execute(null);

    public void Dispose() { foreach (var playback in _playbacks) playback.Dispose(); }

    private void RunCpu()
    {
        try
        {
            var processes = CpuProcesses.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((line, index) =>
                {
                    var fields = line.Split(',', StringSplitOptions.TrimEntries);
                    if (fields.Length is < 3 or > 4) throw new FormatException($"Dòng {index + 1} cần PID, arrival, burst và priority tùy chọn.");
                    return new CpuProcessInput(fields[0], ParseLong(fields[1], "arrival"), ParseLong(fields[2], "burst"),
                        fields.Length == 4 ? ParseInt(fields[3], "priority") : 0);
                }).ToArray();
            var input = new CpuSchedulingInput(processes, SelectedCpuAlgorithm,
                ParseLong(CpuQuantum, "quantum"), ParseDecimal(CpuOverhead, "context overhead"));
            var result = _catalog.CreateCpuSession(input);
            if (!result.Succeeded) { Fail(result.Errors); return; }
            CpuPlayback.Attach(result.Session!, FormatCpu);
            Status = "CPU scheduling đã chạy bằng OsSim.Domain.";
        }
        catch (FormatException error) { Status = error.Message; }
    }

    private void RunSynchronization()
    {
        try
        {
            var input = SelectedSynchronizationScenario == SynchronizationScenario.ProducerConsumer
                ? new SynchronizationInput(SelectedSynchronizationScenario,
                    BufferCapacity: ParseInt(SyncBufferCapacity, "buffer capacity"),
                    ProducerCount: ParseInt(SyncProducerCount, "producer count"),
                    ConsumerCount: ParseInt(SyncConsumerCount, "consumer count"),
                    ItemsPerProducer: ParseInt(SyncItemsPerActor, "items per producer"),
                    ItemsPerConsumer: ParseInt(SyncItemsPerActor, "items per consumer"))
                : new SynchronizationInput(SelectedSynchronizationScenario,
                    PhilosopherCount: ParseInt(SyncPhilosopherCount, "philosopher count"),
                    MealsPerPhilosopher: ParseInt(SyncMeals, "meals per philosopher"), DiningMode: SelectedDiningMode);
            var result = _catalog.CreateSynchronizationSession(input);
            if (!result.Succeeded) { Fail(result.Errors); return; }
            SynchronizationPlayback.Attach(result.Session!, FormatSynchronization,
                automatic => automatic || string.IsNullOrWhiteSpace(ManualActorId) || ManualActorId == "Automatic"
                    ? new SimulationCommand(AutomaticDispatch: true)
                    : new SimulationCommand(ManualActorId.Trim(), AutomaticDispatch: false));
            Status = "Synchronization đã chạy bằng OsSim.Domain. Nhập actor ID để Step chọn actor thủ công.";
        }
        catch (FormatException error) { Status = error.Message; }
    }

    private void RunBanker()
    {
        try
        {
            var resources = ParseVector(BankerResources, ParseText, "resources");
            var available = ParseVector(BankerAvailable, ParseInt, "Available");
            var processes = BankerProcesses.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((line, index) =>
                {
                    var fields = line.Split(';', StringSplitOptions.TrimEntries);
                    if (fields.Length != 3) throw new FormatException($"Banker line {index + 1} cần PID;Allocation;Max.");
                    return new BankerProcessInput(fields[0], ParseVector(fields[1], ParseInt, "Allocation"),
                        ParseVector(fields[2], ParseInt, "Max"));
                }).ToArray();
            var result = _catalog.CreateBankerSession(new BankerInput(resources, available, processes));
            if (!result.Succeeded) { Fail(result.Errors); return; }
            BankerRequestStatus = "";
            BankerPlayback.Attach(result.Session!, FormatBanker);
            Status = "Banker safety algorithm đã chạy bằng OsSim.Domain.";
        }
        catch (FormatException error) { Status = error.Message; }
    }

    private void TestBankerRequest()
    {
        try
        {
            var resources = ParseVector(BankerResources, ParseText, "resources");
            var available = ParseVector(BankerAvailable, ParseInt, "Available");
            var processes = BankerProcesses.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line =>
                {
                    var fields = line.Split(';', StringSplitOptions.TrimEntries);
                    if (fields.Length != 3) throw new FormatException("Each Banker row needs PID;Allocation;Max.");
                    return new BankerProcessInput(fields[0], ParseVector(fields[1], ParseInt, "Allocation"),
                        ParseVector(fields[2], ParseInt, "Max"));
                }).ToArray();
            var result = _catalog.TestBankerRequest(new BankerInput(resources, available, processes),
                new BankerResourceRequest(BankerRequestProcess, ParseVector(BankerRequestAmounts, ParseInt, "Request")));
            BankerRequestStatus = result.Succeeded
                ? $"{result.Disposition}. Safe sequence: {string.Join(" → ", result.SafeSequence)}. {result.Message}"
                : string.Join(" • ", result.Errors.Select(error => error.Message));
            OnPropertyChanged(nameof(BankerRequestStatus));
        }
        catch (FormatException error) { BankerRequestStatus = error.Message; }
    }

    private void RunMemory()
    {
        try
        {
            var addresses = ParseAddresses(MemoryReferences);
            var input = new VirtualMemoryInput(addresses, ParseInt(MemoryAddressBits, "address bits"),
                ParseInt(MemoryPageSize, "page size"), ParseInt(MemoryFrames, "frame count"),
                SelectedMemoryAlgorithm, ParseInt(MemoryTlbCapacity, "TLB capacity"));
            var result = _catalog.CreateVirtualMemorySession(input);
            if (!result.Succeeded) { Fail(result.Errors); return; }
            MemoryPlayback.Attach(result.Session!, FormatMemory);
            Status = "Virtual memory đã chạy bằng OsSim.Domain.";
        }
        catch (FormatException error) { Status = error.Message; }
    }

    private void RunCpuMemoryCore()
    {
        var parsed = CpuMemoryFiles.ParseScenario(CpuMemoryJson);
        if (parsed.Scenario is not { } scenario)
        {
            Status = parsed.Error?.Message ?? "Invalid CPU–Memory scenario.";
            return;
        }

        var result = _cpuMemoryStudy.Compare(scenario.Workload);
        if (result.Comparison is not { } comparison) { Fail(result.Errors); return; }
        _currentScenario = scenario;
        _cpuMemoryComparison = comparison;
        _cpuMemoryViewStep = 0;
        CpuMemoryPlayback.Attach(comparison.CreatePlayback(), FormatCpuMemory);
        Status = $"{comparison.StepCount} access ticks · four policy combinations.";
    }

    private async void RunBenchmark()
    {
        if (IsBenchmarkRunning) return;
        IsBenchmarkRunning = true;
        BenchmarkStatus = "Đang chạy benchmark…";
        BenchmarkRows.Clear();
        try
        {
            var settings = new CpuMemoryBenchmark([8, 16, 32, 64], 4090, 3, 4, 2, 0.25m);
            var rows = await Task.Run(() => _cpuMemoryStudy.Benchmark(settings));
            foreach (var row in rows) BenchmarkRows.Add(row);
            BenchmarkStatus = $"Hoàn tất · {rows.Count} cấu hình.";
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        { BenchmarkStatus = $"Benchmark thất bại: {error.Message}"; }
        finally { IsBenchmarkRunning = false; }
    }

    private void LoadSelectedPreset()
    {
        if (SelectedPreset is null) return;
        CpuMemoryJson = SelectedPreset.Json;
        RunCpuMemory();
    }

    private void OnPlaybackPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (ReferenceEquals(sender, CpuPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.Snapshot)) OnPropertyChanged(nameof(CpuSnapshot)); OnPropertyChanged(nameof(CpuGanttRows));
        if (ReferenceEquals(sender, SynchronizationPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.Snapshot)) { OnPropertyChanged(nameof(SynchronizationSnapshot)); OnPropertyChanged(nameof(SyncActorOptions)); OnPropertyChanged(nameof(SyncWaitGraphRows)); OnPropertyChanged(nameof(SyncDeadlockCycles)); }
        if (ReferenceEquals(sender, BankerPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.Snapshot)) { OnPropertyChanged(nameof(BankerSnapshot)); OnPropertyChanged(nameof(BankerGraphEdges)); }
        if (ReferenceEquals(sender, MemoryPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.Snapshot)) OnPropertyChanged(nameof(MemorySnapshot));
        if (ReferenceEquals(sender, CpuMemoryPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.Snapshot)) { OnPropertyChanged(nameof(CpuMemorySnapshot)); OnPropertyChanged(nameof(CpuMemoryRows)); }
        if (ReferenceEquals(sender, CpuMemoryPlayback) && args.PropertyName == nameof(AvaloniaPlaybackController.StepPosition) && _cpuMemoryComparison is not null)
        {
            _cpuMemoryViewStep = CpuMemoryPlayback.StepPosition;
        }
    }

    private static IEnumerable<string> FormatCpu(CpuSimulationSnapshot snapshot)
    {
        yield return $"Virtual time: {snapshot.Time} · Running: {snapshot.RunningProcessId ?? "IDLE"} · Context switches: {snapshot.ContextSwitchCount}";
        yield return $"Ready queue: {string.Join(" → ", snapshot.ReadyQueue)}";
        yield return "Gantt chart";
        foreach (var segment in snapshot.GanttSegments)
            yield return $"[{segment.Start,6:F2} — {segment.End,6:F2}]  {(segment.IsIdle ? "IDLE" : segment.IsContextSwitch ? "CS" : segment.ProcessId)}";
        if (snapshot.Metrics is { } metrics)
        {
            yield return $"Average waiting {metrics.AverageWaitingTime:F2} · turnaround {metrics.AverageTurnaroundTime:F2} · response {metrics.AverageResponseTime:F2} · CPU utilization {metrics.CpuUtilizationPercent:F1}%";
            foreach (var process in metrics.Processes)
                yield return $"{process.ProcessId} · wait {process.WaitingTime} · turnaround {process.TurnaroundTime} · response {process.ResponseTime}";
        }
        else
            foreach (var process in snapshot.Processes) yield return $"{process.Id} · {process.State} · remaining {process.RemainingTime}";
    }

    private static IEnumerable<string> FormatSynchronization(SynchronizationSnapshot snapshot)
    {
        yield return $"Step {snapshot.StepNumber} · completed={snapshot.IsCompleted} · deadlocked={snapshot.IsDeadlocked}";
        if (snapshot.Buffer.Count > 0) yield return $"Buffer: {string.Join(", ", snapshot.Buffer)}";
        foreach (var actor in snapshot.Actors)
            yield return $"{actor.Id} · {actor.Role} · {actor.State} · completed {actor.CompletedWork} · waiting for {actor.WaitingFor ?? "—"}";
        foreach (var resource in snapshot.Resources)
            yield return $"{resource.Id} · count {resource.Count} · owner {resource.OwnerActorId ?? "—"} · queue {string.Join(", ", resource.WaitQueue)}";
        foreach (var edge in snapshot.WaitForGraph)
            yield return $"Wait edge {edge.WaiterActorId} → {edge.ResourceId} → {edge.OwnerActorId ?? "unowned"}";
        foreach (var cycle in snapshot.DeadlockCycles)
            yield return $"DEADLOCK CYCLE: {string.Join(" → ", cycle)}";
    }

    private static IEnumerable<string> FormatBanker(BankerSnapshot snapshot)
    {
        yield return $"State: {snapshot.State} · Work: [{string.Join(", ", snapshot.Work)}]";
        yield return $"Safe sequence so far: {string.Join(" → ", snapshot.SafeSequence)}";
        foreach (var process in snapshot.Processes)
            yield return $"{process.Id} · Allocation [{string.Join(",", process.Allocation)}] · Max [{string.Join(",", process.MaxDemand)}] · Need [{string.Join(",", process.Need)}] · finished={process.IsFinished}";
    }

    private static IEnumerable<string> FormatMemory(VirtualMemorySnapshot snapshot)
    {
        yield return $"Access {snapshot.AccessIndex} · address {snapshot.VirtualAddress?.ToString() ?? "—"} · VPN {snapshot.VirtualPageNumber?.ToString() ?? "—"} · frame {snapshot.FrameIndex?.ToString() ?? "—"} · {snapshot.Outcome?.ToString() ?? "Ready"}";
        yield return $"Page faults {snapshot.Metrics.PageFaults} · hits {snapshot.Metrics.TlbHits + snapshot.Metrics.PageTableHits} · TLB hits {snapshot.Metrics.TlbHits} · replacements {snapshot.Metrics.Replacements}";
        foreach (var frame in snapshot.Frames)
            yield return $"Frame {frame.Index}: {frame.VirtualPageNumber?.ToString() ?? "empty"} · referenced={frame.Referenced}";
        yield return $"TLB: {string.Join(" · ", snapshot.Tlb.Select(entry => $"VPN {entry.VirtualPageNumber} → F{entry.FrameIndex}"))}";
        yield return $"Swap: {string.Join(", ", snapshot.SwapPages)}";
    }

    private static IEnumerable<string> FormatCpuMemory(CpuMemoryComparisonStep step)
    {
        yield return $"Access {step.Index}";
        for (var index = 0; index < step.Runs.Count; index++)
        {
            var state = step.Runs[index];
            var access = state.Access;
            yield return $"{index + 1}. CPU={state.Cpu.Time:F2} · faults={state.Memory.PageFaults} · hits={state.Memory.AccessCount - state.Memory.PageFaults} · frames=[{string.Join(" | ", state.Frames.Select(page => page is null ? "empty" : $"{page.ProcessId}:{page.VirtualPageNumber}"))}]";
            if (access is not null)
                yield return $"   {access.Reference.Tick.ProcessId} tick {access.Reference.Tick.ProcessTick} · VPN {access.Reference.Page.VirtualPageNumber} · frame {access.FrameIndex} · {access.Outcome} · evicted {access.EvictedPage?.ProcessId ?? "—"}";
        }
    }

    private void Fail(IReadOnlyList<SimulationError> errors) => Status = string.Join(" • ", errors.Select(error => error.Message));

    private IReadOnlyList<CpuMemoryPresetOption> LoadPresets()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "assets", "presets");
        if (!Directory.Exists(directory)) return [];
        var presets = new List<CpuMemoryPresetOption>();
        foreach (var path in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                var json = File.ReadAllText(path);
                if (CpuMemoryFiles.ParseScenario(json).Scenario is { } scenario)
                    presets.Add(new CpuMemoryPresetOption(scenario.Name, json, scenario.Workload));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return presets.AsReadOnly();
    }

    private static IReadOnlyList<T> ParseVector<T>(string text, Func<string, string, T> parser, string field) =>
        text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => parser(value, field)).ToArray();

    private static string ParseText(string text, string field) =>
        string.IsNullOrWhiteSpace(text) ? throw new FormatException($"Invalid {field} value.") : text.Trim();

    private static IReadOnlyList<ulong> ParseAddresses(string text) => text.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(token => token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? ulong.TryParse(token[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex : throw new FormatException($"Invalid hexadecimal address {token}.")
            : ulong.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec) ? dec : throw new FormatException($"Invalid address {token}."))
        .ToArray();

    private static int ParseInt(string text, string field) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value : throw new FormatException($"Invalid integer for {field}.");

    private static long ParseLong(string text, string field) =>
        long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value : throw new FormatException($"Invalid integer for {field}.");

    private static ulong ParseUlong(string text, string field) =>
        ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value : throw new FormatException($"Invalid unsigned integer for {field}.");

    private static decimal ParseDecimal(string text, string field) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value : throw new FormatException($"Invalid decimal for {field}.");

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record CpuMemoryResultRow(string Policy, decimal CpuTime, int PageFaults, int PageHits, string Frames, string LatestAccess, double BarWidth);

public sealed record CpuGanttRow(string Label, string TimeRange, double Width, IBrush Color);

public sealed record BankerGraphEdge(string From, string To, string Label, string Color);
