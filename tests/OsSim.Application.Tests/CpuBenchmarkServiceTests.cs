using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Application.Tests;

public sealed class CpuBenchmarkServiceTests
{
    [Fact]
    public void Built_in_benchmark_compares_all_cpu_policies_on_six_workloads()
    {
        var service = new CpuBenchmarkService(new CpuSchedulingModule());

        var report = service.RunAllPresets();

        Assert.Equal(6, service.Presets.Count);
        Assert.Equal(service.Presets.Count * Enum.GetValues<CpuAlgorithm>().Length, report.Results.Count);
        Assert.All(report.Results, result => Assert.True(result.Succeeded, result.Error));
        Assert.Equal(Enum.GetValues<CpuAlgorithm>().Length, report.Results
            .Where(result => result.PresetId == service.Presets[0].Id)
            .Select(result => result.Algorithm)
            .Distinct()
            .Count());
        Assert.True(report.Results.Select(result => result.ProcessCount).Distinct().Count() >= 4);
    }

    [Fact]
    public async Task Comparison_uses_the_same_process_workload_for_each_policy()
    {
        var input = new CpuSchedulingInput(
        [
            new CpuProcessInput("P1", 0, 8, 2),
            new CpuProcessInput("P2", 1, 2, 0),
            new CpuProcessInput("P3", 3, 5, 1)
        ], CpuAlgorithm.Fcfs, TimeQuantum: 2, ContextSwitchOverhead: 0.5m);
        var service = new CpuBenchmarkService(new CpuSchedulingModule());

        var results = await service.CompareAsync(input);

        Assert.Equal(Enum.GetValues<CpuAlgorithm>().Length, results.Count);
        Assert.All(results, result => Assert.True(result.Succeeded, result.Error));
        Assert.All(results, result => Assert.Equal(input.Processes, result.Workload.Processes));
        Assert.All(results, result => Assert.Equal(input.ContextSwitchOverhead, result.Workload.ContextSwitchOverhead));
    }

    [Fact]
    public async Task Export_includes_reproducible_workload_and_quotes_csv_fields()
    {
        var service = new CpuBenchmarkService(new CpuSchedulingModule());
        var results = await service.CompareAsync(
            new CpuSchedulingInput([new CpuProcessInput("P1", 0, 1)], CpuAlgorithm.Fcfs),
            presetId: "custom", presetName: "Tải nhỏ, có dấu phẩy");
        var result = results[0];
        var report = new CpuBenchmarkReport(DateTimeOffset.UnixEpoch, [result]);

        var csv = CpuBenchmarkService.ToCsv(report.Results);
        var json = CpuBenchmarkService.ToJson(report);

        Assert.Contains("\"Tải nhỏ, có dấu phẩy\"", csv);
        Assert.Contains("workload_json", csv);
        Assert.Contains("\"Algorithm\": \"Fcfs\"", json);
        Assert.Contains("\"Processes\"", json);
        Assert.Contains("\"P1\"", json);
    }
}
