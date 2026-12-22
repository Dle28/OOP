using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Wpf.Playback;

namespace OsSim.Wpf.ViewModels;

public sealed record CpuMemoryResultRow(
    string Policy,
    decimal CpuTime,
    int PageFaults,
    int PageHits,
    IReadOnlyList<string> Frames,
    string LastAccess);

public sealed record CpuMemoryPresetOption(string Name, CpuMemoryWorkload Workload, string Json);

public partial class CpuMemoryViewModel : ObservableObject, ISimulationAreaViewModel
{
    private readonly CpuMemoryStudy _study;
    private CpuMemoryComparison? _comparison;
    private readonly CpuMemoryWorkload _fallbackWorkload = new(
        [
            new ProcessWorkload("P1", 0, [0, 1, 0, 2, 0, 1]),
            new ProcessWorkload("P2", 1, [1, 2, 1, 0])
        ],
        FrameCount: 3,
        TimeQuantum: 2,
        ContextSwitchOverhead: 0.25m);

    public CpuMemoryViewModel(CpuMemoryStudy study)
    {
        _study = study;
        Presets = LoadPresets();
        SelectedPreset = Presets.FirstOrDefault();
        Playback.SnapshotUpdated += RefreshRows;
        RunStudy();
    }

    public SimulationArea Area => SimulationArea.CpuMemory;

    public PlaybackController<CpuMemoryComparisonStep> Playback { get; } = new();

    public ObservableCollection<CpuMemoryResultRow> Results { get; } = [];

    public IReadOnlyList<CpuMemoryPresetOption> Presets { get; }

    [ObservableProperty]
    private CpuMemoryPresetOption? selectedPreset;

    [ObservableProperty]
    private string status = "Chạy cùng workload qua bốn tổ hợp chính sách.";

    [RelayCommand]
    private void RunStudy()
    {
        var result = _study.Compare(SelectedPreset?.Workload ?? _fallbackWorkload);
        if (result.Comparison is not { } comparison)
        {
            Status = string.Join(" • ", result.Errors.Select(error => error.Message));
            return;
        }

        _comparison = comparison;
        Playback.Attach(comparison.CreatePlayback());
        Status = $"{comparison.StepCount} tick truy cập · FCFS/RR × FIFO/LRU · workload tái lập cố định.";
    }

    [RelayCommand]
    private void OpenScenario()
    {
        var dialog = new OpenFileDialog { Filter = "Kịch bản JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var parsed = CpuMemoryFiles.ParseScenario(File.ReadAllText(dialog.FileName));
            if (parsed.Scenario is not { } scenario)
            {
                Status = parsed.Error?.Message ?? "Kịch bản không hợp lệ.";
                return;
            }

            SelectedPreset = new CpuMemoryPresetOption(scenario.Name, scenario.Workload,
                CpuMemoryFiles.SerializeScenario(scenario));
            RunStudy();
        }
        catch (IOException error)
        {
            Status = error.Message;
        }
        catch (UnauthorizedAccessException error)
        {
            Status = error.Message;
        }
    }

    [RelayCommand]
    private void ExportScenario()
    {
        if (SelectedPreset is not { } preset)
        {
            Status = "Chọn một workload trước khi xuất.";
            return;
        }

        var dialog = new SaveFileDialog { FileName = "cpu-memory-scenario.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, preset.Json);
            Status = $"Đã lưu kịch bản {preset.Name}.";
        }
        catch (IOException error)
        {
            Status = error.Message;
        }
        catch (UnauthorizedAccessException error)
        {
            Status = error.Message;
        }
    }

    private IReadOnlyList<CpuMemoryPresetOption> LoadPresets()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "assets", "presets");
        if (!Directory.Exists(directory))
        {
            return Array.Empty<CpuMemoryPresetOption>();
        }

        var presets = new List<CpuMemoryPresetOption>();
        foreach (var path in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                var json = File.ReadAllText(path);
                if (CpuMemoryFiles.ParseScenario(json).Scenario is { } scenario)
                {
                    presets.Add(new CpuMemoryPresetOption(scenario.Name, scenario.Workload, json));
                }
            }
            catch (IOException)
            {
                // A missing or unreadable preset does not prevent the built-in workload from running.
            }
            catch (UnauthorizedAccessException)
            {
                // A missing or unreadable preset does not prevent the built-in workload from running.
            }
        }

        return presets.AsReadOnly();
    }

    [RelayCommand]
    private void ExportCsv()
    {
        if (_comparison is null)
        {
            Status = "Chạy thí nghiệm trước khi xuất.";
            return;
        }

        var dialog = new SaveFileDialog { FileName = "cpu-memory-trace.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, CpuMemoryFiles.TraceCsv(_comparison, Playback.CurrentStepPosition));
            Status = $"Đã xuất trace tại bước {Playback.CurrentStepPosition}.";
        }
        catch (IOException error)
        {
            Status = error.Message;
        }
        catch (UnauthorizedAccessException error)
        {
            Status = error.Message;
        }
    }

    private void RefreshRows()
    {
        Results.Clear();
        if (_comparison is null || Playback.CurrentSnapshot is not { } step)
        {
            return;
        }

        foreach (var (run, state) in _comparison.Runs.Zip(step.Runs))
        {
            var access = state.Access;
            Results.Add(new CpuMemoryResultRow(
                $"{run.Scheduling} × {run.Replacement}",
                state.Cpu.Time,
                state.Memory.PageFaults,
                state.Memory.AccessCount - state.Memory.PageFaults,
                state.Frames.Select(page => page is null ? "—" : $"{page.ProcessId}/VPN {page.VirtualPageNumber}").ToArray(),
                access is null
                    ? "Chưa có tham chiếu trang"
                    : $"{access.Reference.Tick.ProcessId} · VPN {access.Reference.Page.VirtualPageNumber} → frame {access.FrameIndex} · {access.Outcome}"));
        }
    }
}
