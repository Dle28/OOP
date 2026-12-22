using System.Globalization;
using System.Text;
using System.Text.Json;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Simulation;

namespace OsSim.Application;

public sealed record CpuMemoryScenario(
    int SchemaVersion, string Name, CpuMemoryWorkload Workload, int ViewStep = 0,
    IReadOnlyList<int>? ExpectedFaults = null, string? Reference = null);

public sealed record CpuMemoryBenchmark(
    IReadOnlyList<int> Sizes, int Seed, int Repetitions, int Frames, int Quantum, decimal ContextSwitchOverhead)
{
    public bool IsValid => Sizes is { Count: 4 } && Sizes.Distinct().Count() == Sizes.Count
        && Sizes.All(size => size is >= 2 and <= CpuMemoryModule.MaxAccessCount)
        && Repetitions is >= 1 and <= 15 && Frames is >= 1 and <= 1024 && Quantum > 0
        && ContextSwitchOverhead is >= 0 and <= 1000;
}

public static class CpuMemoryFiles
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static (CpuMemoryScenario? Scenario, SimulationError? Error) ParseScenario(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (null, new(SimulationErrorCode.InvalidInput, "JSON kịch bản không được để trống."));
        }

        try
        {
            var scenario = JsonSerializer.Deserialize<CpuMemoryScenario>(json, JsonOptions);
            if (scenario is { SchemaVersion: 1, Workload.Processes: { Count: > 0 }, ViewStep: >= 0 }
                && scenario.Workload.Processes.All(p => p?.Pages is { Count: > 0 })
                && scenario.ViewStep <= scenario.Workload.Processes.Sum(p => (long)p.Pages.Count))
            {
                return (scenario, null);
            }

            return (null, new(SimulationErrorCode.InvalidInput, "Kịch bản cần schemaVersion = 1, workload và viewStep hợp lệ."));
        }
        catch (JsonException error)
        {
            return (null, new(SimulationErrorCode.InvalidInput, $"JSON không hợp lệ tại {error.Path ?? "$"}."));
        }
    }

    public static CpuMemoryBenchmark? ParseBenchmark(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<CpuMemoryBenchmark>(json, JsonOptions) is { IsValid: true } settings
                ? settings
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string SerializeScenario(CpuMemoryScenario scenario) => JsonSerializer.Serialize(scenario, JsonOptions);

    public static string TraceCsv(CpuMemoryComparison comparison, int step)
    {
        var csv = new StringBuilder("scheduler,replacement,step,start_tick,end_tick,pid,local_tick,vpn,frame,outcome,evicted_pid,evicted_vpn,faults,hits,context_switches\r\n");
        foreach (var run in comparison.Runs)
        {
            foreach (var frame in run.Steps.Take(step))
            {
                var state = frame.Snapshot;
                var access = state.Access!;
                var reference = access.Reference;
                var hitCount = state.Memory.AccessCount - state.Memory.PageFaults;
                csv.Append(CultureInfo.InvariantCulture,
                    $"{run.Scheduling},{run.Replacement},{reference.Sequence},{reference.Tick.StartTime},{state.Cpu.Time},{Quote(reference.Tick.ProcessId)},{reference.Tick.ProcessTick},{reference.Page.VirtualPageNumber},{access.FrameIndex},{access.Outcome},{Quote(access.EvictedPage?.ProcessId)},{access.EvictedPage?.VirtualPageNumber},{state.Memory.PageFaults},{hitCount},{state.Cpu.ContextSwitchCount}\r\n");
            }
        }

        return csv.ToString();
    }

    public static string BenchmarkCsv(IReadOnlyList<CpuMemoryBenchmarkRow> rows)
    {
        var csv = new StringBuilder("n,scheduler,replacement,virtual_ticks,page_faults,median_ms\r\n");
        foreach (var row in rows)
        {
            csv.Append(CultureInfo.InvariantCulture,
                $"{row.N},{row.Scheduling},{row.Replacement},{row.VirtualTime},{row.PageFaults},{row.MedianMilliseconds:F6}\r\n");
        }

        return csv.ToString();
    }

    public static string SummaryCsv(CpuMemoryComparison comparison, int step)
    {
        var csv = new StringBuilder("scheduler,replacement,step,virtual_ticks,page_faults,hits,context_switches,average_wait_ticks\r\n");
        foreach (var run in comparison.Runs)
        {
            var state = run.At(step);
            csv.Append(CultureInfo.InvariantCulture,
                $"{run.Scheduling},{run.Replacement},{step},{state.Cpu.Time},{state.Memory.PageFaults},{state.Memory.AccessCount - state.Memory.PageFaults},{state.Cpu.ContextSwitchCount},{state.Cpu.Metrics?.AverageWaitingTime}\r\n");
        }

        return csv.ToString();
    }

    private static string Quote(string? value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
