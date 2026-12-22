using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OsSim.Domain.Cpu;

namespace OsSim.Application;

/// <summary>Immutable input/result pair captured when an algorithm comparison is run.</summary>
public sealed record CpuComparisonExportData(
    CpuSchedulingInput Configuration,
    CpuComparisonResult Comparison);

/// <summary>
/// Framework-independent serializers for UC-02 comparison results. The JSON contract is
/// deliberately separate from the CPU scenario/configuration JSON contract.
/// </summary>
public static class CpuComparisonExportService
{
    private const string ResultSchema = "os-simulation-studio/cpu-comparison";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string? Validate(CpuComparisonExportData? data)
    {
        if (data?.Configuration is null || data.Comparison is null)
            return "Không có kết quả so sánh để xuất.";

        var input = data.Configuration;
        var comparison = data.Comparison;
        if (input.Processes is null || input.Processes.Count == 0)
            return "Workload CPU đang rỗng.";
        if (!comparison.Succeeded || comparison.Rows.Count == 0 || comparison.AxisEnd <= 0)
            return "Hãy chạy so sánh CPU thành công trước khi xuất.";

        var inputIds = input.Processes.Select(p => p.Id).ToArray();
        if (inputIds.Any(string.IsNullOrWhiteSpace) || inputIds.Distinct(StringComparer.Ordinal).Count() != inputIds.Length)
            return "Workload có mã tiến trình rỗng hoặc trùng lặp.";

        foreach (var row in comparison.Rows)
        {
            if (row.Metrics is null || row.GanttSegments is null || row.GanttSegments.Count == 0)
                return $"Kết quả {row.Label} chưa có KPI hoặc dữ liệu Gantt.";
            if (row.Metrics.Processes.Count != inputIds.Length ||
                !row.Metrics.Processes.Select(p => p.ProcessId).ToHashSet(StringComparer.Ordinal).SetEquals(inputIds))
                return $"KPI của {row.Label} không khớp workload hiện tại.";

            decimal previousEnd = 0m;
            foreach (var segment in row.GanttSegments)
            {
                if (segment.Start < previousEnd || segment.End <= segment.Start || segment.End > row.FinishTime)
                    return $"Dữ liệu Gantt của {row.Label} không hợp lệ.";
                previousEnd = segment.End;
            }
        }

        return null;
    }

    public static bool ConfigurationEquals(CpuSchedulingInput? left, CpuSchedulingInput? right)
    {
        if (left is null || right is null || left.Algorithm != right.Algorithm ||
            left.TimeQuantum != right.TimeQuantum || left.ContextSwitchOverhead != right.ContextSwitchOverhead ||
            left.EnablePriorityAging != right.EnablePriorityAging || left.AgingInterval != right.AgingInterval ||
            left.MlfqQuantum0 != right.MlfqQuantum0 || left.MlfqQuantum1 != right.MlfqQuantum1 ||
            left.Processes.Count != right.Processes.Count)
            return false;

        for (var i = 0; i < left.Processes.Count; i++)
        {
            var a = left.Processes[i];
            var b = right.Processes[i];
            if (a.Id != b.Id || a.ArrivalTime != b.ArrivalTime || a.BurstTime != b.BurstTime || a.Priority != b.Priority)
                return false;
            if (a.BurstSequence is null != (b.BurstSequence is null)) return false;
            if (a.BurstSequence is not null && !a.BurstSequence.SequenceEqual(b.BurstSequence!)) return false;
        }

        return true;
    }

    public static string ToCsv(CpuComparisonExportData data)
    {
        EnsureValid(data);
        var builder = new StringBuilder();
        builder.Append("Algorithm,Makespan,AverageWaitingTime,AverageTurnaroundTime,AverageResponseTime,CpuUtilizationPercent,ContextSwitchCount,ContextSwitchTime\r\n");
        foreach (var row in data.Comparison.Rows)
        {
            builder.Append(Csv(row.Label)).Append(',')
                .Append(Number(row.FinishTime)).Append(',')
                .Append(Number(row.Metrics.AverageWaitingTime)).Append(',')
                .Append(Number(row.Metrics.AverageTurnaroundTime)).Append(',')
                .Append(Number(row.Metrics.AverageResponseTime)).Append(',')
                .Append(Number(row.Metrics.CpuUtilizationPercent)).Append(',')
                .Append(row.Metrics.ContextSwitchCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Number(row.Metrics.ContextSwitchTime)).Append("\r\n");
        }

        return builder.ToString();
    }

    public static string ToJson(CpuComparisonExportData data)
    {
        EnsureValid(data);
        var document = new CpuComparisonExportDocument(ResultSchema, 1, data.Configuration, data.Comparison.AxisEnd, data.Comparison.Rows);
        return JsonSerializer.Serialize(document, JsonOptions);
    }

    private static void EnsureValid(CpuComparisonExportData data)
    {
        var error = Validate(data);
        if (error is not null) throw new ArgumentException(error, nameof(data));
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Csv(string value) => value.IndexOfAny([',', '"', '\r', '\n']) >= 0
        ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
        : value;
}

public sealed record CpuComparisonExportDocument(
    string Schema,
    int Version,
    CpuSchedulingInput Configuration,
    decimal AxisEnd,
    IReadOnlyList<CpuAlgorithmComparisonRow> Algorithms);
