using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Wpf.Playback;
using OsSim.Wpf.Views;

namespace OsSim.Wpf.ViewModels;

public sealed record CpuMemoryPreset(string Name, string Json);

public sealed record CpuMemoryKpi(string Variant, decimal VirtualTicks, int Faults, int Hits, int Switches,
    double? AverageWait, IReadOnlyList<GanttSegment> Gantt);

public sealed record CpuMemoryOverviewModel(string Title, IReadOnlyList<CpuMemoryKpi> Rows,
    IReadOnlyList<CpuMemoryLegend> Legend, decimal AxisEnd);

public sealed record CpuMemoryLegend(string Label, Brush Color);

public sealed record CpuMemoryLogRow(string Variant, int Step, decimal Time, string Page, string Outcome,
    int Frame, string Evicted);

public partial class CpuMemoryViewModel : ObservableObject, ISimulationAreaViewModel
{
    private static readonly string AssetsPath = Path.Combine(AppContext.BaseDirectory, "assets");
    private static readonly Brush[] ProcessColors =
    [
        Brushes.SteelBlue, Brushes.SeaGreen, Brushes.Sienna, Brushes.DarkCyan,
        Brushes.MediumVioletRed, Brushes.DarkSlateBlue
    ];
    private readonly CpuMemoryStudy _study;
    private CpuMemoryComparison? _comparison;
    private CpuMemoryScenario? _scenario;

    public CpuMemoryViewModel(CpuMemoryStudy study)
    {
        _study = study;
        Playback.SnapshotUpdated += RefreshSnapshot;
    }

    public SimulationArea Area => SimulationArea.CpuMemory;

    public PlaybackController<CpuMemoryComparisonStep> Playback { get; } = new();

    [ObservableProperty] private string scenarioJson = "";
    [ObservableProperty] private string status = "Đang đọc bộ kịch bản.";
    [ObservableProperty] private bool busy;
    [ObservableProperty] private IReadOnlyList<CpuMemoryPreset> presets = [];
    [ObservableProperty] private CpuMemoryOverviewModel? overview;
    [ObservableProperty] private IReadOnlyList<CpuMemoryLogRow> log = [];
    [ObservableProperty] private IReadOnlyList<CpuMemoryBenchmarkRow> benchmarkRows = [];
    [ObservableProperty] private string reference = "";

    public async Task InitializeAsync()
    {
        Busy = true;
        try
        {
            var files = Directory.GetFiles(Path.Combine(AssetsPath, "presets"), "*.json").Order(StringComparer.Ordinal);
            var presets = new List<CpuMemoryPreset>();
            foreach (var file in files)
            {
                var json = await File.ReadAllTextAsync(file);
                var parsed = CpuMemoryFiles.ParseScenario(json);
                if (parsed.Scenario is { } scenario)
                {
                    presets.Add(new(scenario.Name, json));
                }
            }

            Presets = presets.AsReadOnly();
            if (presets.Count > 0)
            {
                await LoadPreset(presets[0]);
            }
            else
            {
                Status = "Không tìm thấy preset hợp lệ. Hãy mở JSON hoặc nhập cấu hình.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = error.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private async Task LoadPreset(CpuMemoryPreset preset)
    {
        ScenarioJson = preset.Json;
        await ApplyScenario();
    }

    [RelayCommand]
    private async Task OpenScenario()
    {
        var dialog = new OpenFileDialog { Filter = "Kịch bản JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            ScenarioJson = await File.ReadAllTextAsync(dialog.FileName);
            await ApplyScenario();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = error.Message;
        }
    }

    [RelayCommand]
    private async Task ApplyScenario()
    {
        Busy = true;
        try
        {
            var parsed = CpuMemoryFiles.ParseScenario(ScenarioJson);
            if (parsed.Scenario is not { } scenario)
            {
                Status = parsed.Error!.Message;
                return;
            }

            var result = await Task.Run(() => _study.Compare(scenario.Workload));
            if (result.Comparison is not { } comparison)
            {
                Status = string.Join(" • ", result.Errors.Select(error => error.Message));
                return;
            }

            _comparison = comparison;
            _scenario = scenario;
            Playback.Attach(comparison.CreatePlayback());
            Playback.CurrentStepPosition = scenario.ViewStep;
            Reference = DescribeReference(scenario, comparison);
            Status = $"Đã nạp {scenario.Name} · {comparison.StepCount} lượt truy cập mỗi tổ hợp.";
        }
        catch (InvalidOperationException error)
        {
            Status = $"Lỗi bất biến mô phỏng. {error.Message}";
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private async Task RunBenchmark()
    {
        Busy = true;
        Status = "Đang đo thời gian dựng trace…";
        try
        {
            var json = await File.ReadAllTextAsync(Path.Combine(AssetsPath, "config", "benchmark.json"));
            if (CpuMemoryFiles.ParseBenchmark(json) is not { } config)
            {
                Status = "Cấu hình benchmark cần đúng bốn cỡ N hợp lệ và khác nhau.";
                return;
            }

            BenchmarkRows = await Task.Run(() => _study.Benchmark(config));
            Status = $"Benchmark hoàn tất · seed {config.Seed} · {config.Repetitions} lần đo/cỡ N sau warm-up.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Status = error.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand]
    private async Task ExportBenchmark()
    {
        if (BenchmarkRows.Count == 0)
        {
            Status = "Chạy benchmark trước khi xuất.";
            return;
        }

        var dialog = new SaveFileDialog { FileName = "benchmark.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                await File.WriteAllTextAsync(dialog.FileName, CpuMemoryFiles.BenchmarkCsv(BenchmarkRows));
                Status = $"Đã xuất {dialog.FileName}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Status = error.Message;
            }
        }
    }

    [RelayCommand]
    private async Task ExportScenario()
    {
        if (_comparison is null || _scenario is null || Overview is null)
        {
            Status = "Tạo mô phỏng trước khi xuất.";
            return;
        }

        Playback.PauseCommand.Execute(null);
        var dialog = new OpenFolderDialog { Title = "Chọn thư mục chứa bộ kết quả" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        Busy = true;
        var step = Playback.CurrentStepPosition;
        var directory = Path.Combine(dialog.FolderName, $"ossim-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        try
        {
            var png = CpuMemoryOverview.RenderPng(Overview);
            var trace = CpuMemoryFiles.TraceCsv(_comparison, step);
            var summary = CpuMemoryFiles.SummaryCsv(_comparison, step);
            var scenario = CpuMemoryFiles.SerializeScenario(_scenario with { ViewStep = step });
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(Path.Combine(directory, "comparison.png"), png);
            await File.WriteAllTextAsync(Path.Combine(directory, "trace.csv"), trace);
            await File.WriteAllTextAsync(Path.Combine(directory, "summary.csv"), summary);
            await File.WriteAllTextAsync(Path.Combine(directory, "scenario.json"), scenario);
            Status = $"Đã xuất bước {step} vào {directory}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = $"Xuất gián đoạn. {error.Message}";
        }
        finally
        {
            Busy = false;
        }
    }

    private void RefreshSnapshot()
    {
        var current = Playback.CurrentSnapshot!;
        var comparison = _comparison!;
        var variants = comparison.Runs.Select(run => Variant(run)).ToArray();
        var rows = current.Runs.Select((state, index) => new CpuMemoryKpi(
            variants[index], state.Cpu.Time, state.Memory.PageFaults, state.Memory.AccessCount - state.Memory.PageFaults,
            state.Cpu.ContextSwitchCount, state.Cpu.Metrics?.AverageWaitingTime, state.Cpu.GanttSegments)).ToArray();
        var legend = comparison.Runs[0].Initial.Cpu.Processes.Select((process, index) =>
            new CpuMemoryLegend(process.Id, ProcessColors[index % ProcessColors.Length])).ToArray();
        Overview = new($"{_scenario!.Name} · bước {current.Index}/{comparison.StepCount}",
            rows, legend,
            comparison.Runs.Max(run => run.Steps[^1].Snapshot.Cpu.Time));
        Log = Enumerable.Range(0, current.Index).Reverse().SelectMany(step => comparison.Runs.Select((run, index) =>
        {
            var access = run.Steps[step].Snapshot.Access!;
            return new CpuMemoryLogRow(variants[index], step + 1, access.Reference.Tick.StartTime,
                DisplayPage(access.Reference.Page), access.Outcome == OsSim.Domain.Memory.MemoryAccessOutcome.PageFault ? "Fault" : "Hit",
                access.FrameIndex, DisplayPage(access.EvictedPage));
        })).ToArray();
    }

    private static string DisplayPage(ProcessPage? page) =>
        page is null ? "—" : string.Create(CultureInfo.InvariantCulture, $"{page.ProcessId} / {page.VirtualPageNumber}");

    private static string Variant(CpuMemoryRun run) =>
        $"{(run.Scheduling == CpuAlgorithm.Fcfs ? "FCFS" : "RR")} × {run.Replacement.ToString().ToUpperInvariant()}";

    private static string DescribeReference(CpuMemoryScenario scenario, CpuMemoryComparison comparison)
    {
        if (scenario.ExpectedFaults is not { Count: 4 } expected)
        {
            return "";
        }

        var actual = comparison.Runs.Select(run => run.Steps[^1].Snapshot.Memory.PageFaults);
        var match = expected.SequenceEqual(actual) ? "Khớp" : "Lệch";
        return $"{match} đối chứng lỗi trang [{string.Join(", ", expected)}] tại bước cuối. {scenario.Reference}";
    }
}
