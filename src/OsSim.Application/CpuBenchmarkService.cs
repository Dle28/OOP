using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;

namespace OsSim.Application;

public sealed record CpuBenchmarkPreset(string Id, string Name, string Description, CpuSchedulingInput Input);

public sealed record CpuBenchmarkResult(
    string PresetId,
    string PresetName,
    int ProcessCount,
    CpuSchedulingInput Workload,
    CpuAlgorithm Algorithm,
    bool Succeeded,
    double ElapsedMilliseconds,
    double? AverageWaitingTime,
    double? AverageTurnaroundTime,
    double? AverageResponseTime,
    double? CpuUtilizationPercent,
    int? ContextSwitchCount,
    decimal? ContextSwitchTime,
    string? Error);

public sealed record CpuBenchmarkReport(DateTimeOffset CreatedAt, IReadOnlyList<CpuBenchmarkResult> Results);

/// <summary>Runs the same deterministic workloads against every in-house CPU policy.</summary>
public sealed class CpuBenchmarkService
{
    private static readonly CpuAlgorithm[] Algorithms = Enum.GetValues<CpuAlgorithm>();
    private readonly ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> _module;

    public CpuBenchmarkService(ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> module)
    {
        ArgumentNullException.ThrowIfNull(module);
        _module = module;
    }

    public IReadOnlyList<CpuBenchmarkPreset> Presets { get; } = Array.AsReadOnly(
    [
        CreatePreset("small", "Tải nhỏ", "4 tiến trình, đến tuần tự và burst ngắn.", 4, 1, 3),
        CreatePreset("staggered", "Đến lệch nhịp", "8 tiến trình đến theo từng đợt.", 8, 2, 5),
        CreatePreset("mixed", "Burst hỗn hợp", "16 tiến trình với burst ngắn và dài xen kẽ.", 16, 3, 7),
        CreatePreset("simultaneous", "Đến đồng thời", "32 tiến trình cùng đến tại thời điểm 0.", 32, 0, 4),
        CreatePreset("dense", "Tải dày", "48 tiến trình có thời điểm đến dày và ưu tiên đa dạng.", 48, 1, 6),
        CreatePreset("long", "Burst dài", "12 tiến trình có burst dài để làm rõ Round Robin.", 12, 4, 12)
    ]);

    public async Task<CpuBenchmarkReport> RunAllPresetsAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(() => RunAllPresets(cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    public CpuBenchmarkReport RunAllPresets(CancellationToken cancellationToken = default)
    {
        var results = new List<CpuBenchmarkResult>(Presets.Count * Algorithms.Length);
        foreach (var preset in Presets)
        {
            foreach (var algorithm in Algorithms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                results.Add(RunCase(preset, algorithm));
            }
        }

        return new CpuBenchmarkReport(DateTimeOffset.UtcNow, Array.AsReadOnly(results.ToArray()));
    }

    public async Task<IReadOnlyList<CpuBenchmarkResult>> CompareAsync(
        CpuSchedulingInput workload,
        string presetId = "custom",
        string presetName = "Kịch bản hiện tại",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workload);
        return await Task.Run(() =>
        {
            var preset = new CpuBenchmarkPreset(presetId, presetName, "So sánh mọi policy trên cùng dữ liệu.", workload);
            var results = new List<CpuBenchmarkResult>(Algorithms.Length);
            foreach (var algorithm in Algorithms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                results.Add(RunCase(preset, algorithm));
            }

            return (IReadOnlyList<CpuBenchmarkResult>)Array.AsReadOnly(results.ToArray());
        }, cancellationToken).ConfigureAwait(false);
    }

    public static string ToCsv(IEnumerable<CpuBenchmarkResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var builder = new StringBuilder();
        builder.AppendLine("preset_id,preset_name,process_count,algorithm,succeeded,elapsed_ms,avg_waiting,avg_turnaround,avg_response,cpu_utilization_percent,context_switch_count,context_switch_time,workload_json,error");
        foreach (var result in results)
        {
            builder.Append(Csv(result.PresetId)).Append(',')
                .Append(Csv(result.PresetName)).Append(',')
                .Append(result.ProcessCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(result.Algorithm).Append(',')
                .Append(result.Succeeded ? "true" : "false").Append(',')
                .Append(Number(result.ElapsedMilliseconds)).Append(',')
                .Append(Number(result.AverageWaitingTime)).Append(',')
                .Append(Number(result.AverageTurnaroundTime)).Append(',')
                .Append(Number(result.AverageResponseTime)).Append(',')
                .Append(Number(result.CpuUtilizationPercent)).Append(',')
                .Append(result.ContextSwitchCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append(',')
                .Append(Number(result.ContextSwitchTime)).Append(',')
                .Append(Csv(JsonSerializer.Serialize(result.Workload, new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() }
                }))).Append(',')
                .Append(Csv(result.Error ?? string.Empty)).AppendLine();
        }

        return builder.ToString();
    }

    public static string ToJson(CpuBenchmarkReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        });
    }

    private CpuBenchmarkResult RunCase(CpuBenchmarkPreset preset, CpuAlgorithm algorithm)
    {
        var input = preset.Input with { Algorithm = algorithm };
        var stopwatch = Stopwatch.StartNew();
        var creation = _module.CreateSession(input);
        if (!creation.Succeeded)
        {
            stopwatch.Stop();
            return Failed(preset, algorithm, stopwatch.Elapsed.TotalMilliseconds,
                string.Join("; ", creation.Errors.Select(error => error.Message)));
        }

        var session = creation.Session!;
        var transitionCount = 0;
        while (session.CanStepForward)
        {
            if (++transitionCount > 20_000)
            {
                stopwatch.Stop();
                return Failed(preset, algorithm, stopwatch.Elapsed.TotalMilliseconds,
                    "Mô phỏng vượt giới hạn 20.000 bước của benchmark.");
            }

            var step = session.StepForward();
            if (!step.Succeeded)
            {
                stopwatch.Stop();
                return Failed(preset, algorithm, stopwatch.Elapsed.TotalMilliseconds,
                    step.Error?.Message ?? "Không thể tiến mô phỏng.");
            }
        }

        stopwatch.Stop();
        var metrics = session.CurrentSnapshot.Metrics;
        if (metrics is null)
        {
            return Failed(preset, algorithm, stopwatch.Elapsed.TotalMilliseconds,
                "Mô phỏng kết thúc nhưng không có metrics.");
        }

        return new CpuBenchmarkResult(
            preset.Id, preset.Name, input.Processes.Count, input, algorithm, true,
            stopwatch.Elapsed.TotalMilliseconds, metrics.AverageWaitingTime,
            metrics.AverageTurnaroundTime, metrics.AverageResponseTime,
            metrics.CpuUtilizationPercent, metrics.ContextSwitchCount, metrics.ContextSwitchTime, null);
    }

    private static CpuBenchmarkResult Failed(CpuBenchmarkPreset preset, CpuAlgorithm algorithm, double elapsed, string error) =>
        new(preset.Id, preset.Name, preset.Input.Processes.Count, preset.Input with { Algorithm = algorithm }, algorithm, false, elapsed,
            null, null, null, null, null, null, error);

    private static CpuBenchmarkPreset CreatePreset(string id, string name, string description, int processCount, int arrivalStep, int burstSpan)
    {
        var processes = Enumerable.Range(0, processCount)
            .Select(index => new CpuProcessInput(
                $"P{index + 1}",
                arrivalStep == 0 ? 0 : (long)(index % 6) * arrivalStep,
                1L + (long)((index * 7 + processCount) % burstSpan),
                (index * 3 + processCount) % 8))
            .ToArray();
        return new CpuBenchmarkPreset(id, name, description,
            new CpuSchedulingInput(Array.AsReadOnly(processes), CpuAlgorithm.Fcfs, 3, 0.25m));
    }

    private static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Csv(string value) => value.IndexOfAny([',', '"', '\r', '\n']) >= 0
        ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
        : value;
}
