using System.Globalization;
using System.Text.Json;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Application.Tests;

public sealed class CpuComparisonExportServiceTests
{
    private static readonly CpuSchedulingInput Input = new(
        [new CpuProcessInput("Tiến trình, P1", 0, 4, 1), new CpuProcessInput("P2", 2, 3, 0)],
        CpuAlgorithm.RoundRobin, 2, 0.5m)
    {
        AgingInterval = 5,
        MlfqQuantum0 = 3,
        MlfqQuantum1 = 6
    };

    private static CpuComparisonExportData Data() => new(Input,
        CpuComparisonService.CompareAll(new SimulationCatalog(), Input.Processes, Input.TimeQuantum,
            Input.ContextSwitchOverhead, Input.AgingInterval, Input.MlfqQuantum0, Input.MlfqQuantum1));

    [Fact]
    public void Csv_has_header_one_row_per_policy_and_exact_model_values()
    {
        var data = Data();
        var csv = CpuComparisonExportService.ToCsv(data);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("Algorithm,Makespan,AverageWaitingTime,AverageTurnaroundTime,AverageResponseTime,CpuUtilizationPercent,ContextSwitchCount,ContextSwitchTime", lines[0]);
        Assert.Equal(data.Comparison.Rows.Count + 1, lines.Length);
        using var json = JsonDocument.Parse(CpuComparisonExportService.ToJson(data));
        Assert.Equal("Tiến trình, P1", json.RootElement.GetProperty("configuration").GetProperty("processes")[0].GetProperty("id").GetString());
        Assert.Contains(data.Comparison.Rows[0].Metrics.AverageWaitingTime.ToString("R", CultureInfo.InvariantCulture), lines[1]);
        Assert.Contains(data.Comparison.Rows[0].Metrics.ContextSwitchCount.ToString(CultureInfo.InvariantCulture), lines[1]);
    }

    [Fact]
    public void Json_contains_configuration_parameters_each_policy_kpi_and_exact_gantt_segments()
    {
        var data = Data();
        using var json = JsonDocument.Parse(CpuComparisonExportService.ToJson(data));
        var root = json.RootElement;

        Assert.Equal("os-simulation-studio/cpu-comparison", root.GetProperty("schema").GetString());
        Assert.Equal("roundRobin", root.GetProperty("configuration").GetProperty("algorithm").GetString());
        Assert.Equal(5, root.GetProperty("configuration").GetProperty("agingInterval").GetInt64());
        Assert.Equal(Input.Processes.Count, root.GetProperty("configuration").GetProperty("processes").GetArrayLength());
        var rows = root.GetProperty("algorithms").EnumerateArray().ToArray();
        Assert.Equal(data.Comparison.Rows.Count, rows.Length);
        Assert.Equal(data.Comparison.Rows[0].Metrics.AverageWaitingTime,
            rows[0].GetProperty("metrics").GetProperty("averageWaitingTime").GetDouble());
        Assert.Equal(data.Comparison.Rows[1].GanttSegments.Count,
            rows[1].GetProperty("ganttSegments").GetArrayLength());
        Assert.Equal(data.Comparison.Rows[1].GanttSegments[0].Start,
            rows[1].GetProperty("ganttSegments")[0].GetProperty("start").GetDecimal());
    }

    [Fact]
    public void Repeated_exports_are_deterministic_and_do_not_mix_algorithm_rows()
    {
        var first = Data();
        var second = Data();
        Assert.Equal(CpuComparisonExportService.ToCsv(first), CpuComparisonExportService.ToCsv(second));
        Assert.Equal(CpuComparisonExportService.ToJson(first), CpuComparisonExportService.ToJson(second));
        Assert.Equal(first.Comparison.Rows.Select(r => r.Algorithm), second.Comparison.Rows.Select(r => r.Algorithm));
        Assert.Equal(first.Comparison.Rows.Select(r => r.Metrics.Processes[0].ProcessId),
            second.Comparison.Rows.Select(r => r.Metrics.Processes[0].ProcessId));
    }

    [Fact]
    public void Empty_or_invalid_data_is_rejected()
    {
        Assert.NotNull(CpuComparisonExportService.Validate(null));
        Assert.Throws<ArgumentException>(() => CpuComparisonExportService.ToCsv(null!));

        var data = Data();
        var invalid = data with { Comparison = new CpuComparisonResult([], 0m, []) };
        Assert.NotNull(CpuComparisonExportService.Validate(invalid));
        Assert.Throws<ArgumentException>(() => CpuComparisonExportService.ToJson(invalid));
    }
}
