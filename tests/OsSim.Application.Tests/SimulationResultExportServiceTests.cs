using System.Text.Json;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;

namespace OsSim.Application.Tests;

public sealed class SimulationResultExportServiceTests
{
    [Fact]
    public void Every_supported_module_exports_actual_configuration_snapshot_csv_json_and_visual_model()
    {
        var catalog = new SimulationCatalog();
        var samples = new List<SimulationExportData>();

        var cpuInput = SimulationPresets.Cpu[0].Input;
        var cpu = catalog.CreateCpuSession(cpuInput).Session!;
        while (cpu.CanStepForward) cpu.StepForward();
        samples.Add(new("cpu-scheduling", "CPU", cpuInput, cpu.CurrentSnapshot));

        var comparison = CpuComparisonService.CompareAll(catalog, cpuInput.Processes, cpuInput.TimeQuantum,
            cpuInput.ContextSwitchOverhead, cpuInput.AgingInterval, cpuInput.MlfqQuantum0, cpuInput.MlfqQuantum1);
        samples.Add(new("cpu-comparison", "CPU comparison", cpuInput, comparison));

        var syncInput = SimulationPresets.Synchronization[0].Input;
        var sync = catalog.CreateSynchronizationSession(syncInput).Session!;
        while (sync.CanStepForward && sync.CurrentSnapshot.ReadyActorIds.Count > 0) sync.StepForward(new(AutomaticDispatch: true));
        samples.Add(new("synchronization", "Sync", syncInput, sync.CurrentSnapshot));

        var bankerInput = SimulationPresets.Banker[0].Input;
        var banker = catalog.CreateBankerSession(bankerInput).Session!;
        var request = new OsSim.Domain.ResourceAllocation.BankerResourceRequest(bankerInput.Processes[0].Id,
            Enumerable.Repeat(0, bankerInput.ResourceNames.Count).ToArray());
        var requestResult = catalog.TestBankerRequest(bankerInput, request);
        samples.Add(new("banker", "Banker", bankerInput, new BankerExportResult(banker.CurrentSnapshot, request, requestResult)));

        var vmInput = SimulationPresets.VirtualMemory[0].Input;
        var vm = catalog.CreateVirtualMemorySession(vmInput).Session!;
        while (vm.CanStepForward) vm.StepForward();
        samples.Add(new("virtual-memory", "VM", vmInput, vm.CurrentSnapshot));

        var workload = new CpuMemoryWorkload([new("P1", 0, [0, 1, 0, 2]), new("P2", 1, [1, 2, 3])], 3, 2, 0m);
        var study = catalog.CreateCpuMemoryStudy();
        var cpuMemory = study.Compare(workload).Comparison!;
        var cpuMemoryScenario = new CpuMemoryScenario(1, "Test", workload);
        samples.Add(new("cpu-memory", "CPU memory", cpuMemoryScenario,
            new CpuMemoryExportResult(cpuMemoryScenario, cpuMemory, cpuMemory.StepCount)));

        foreach (var sample in samples)
        {
            Assert.Null(SimulationResultExportService.Validate(sample));
            var csv = SimulationResultExportService.ToCsv(sample);
            Assert.Contains('\n', csv);
            var csvRows = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            var columns = csvRows[0].Split(',').Length;
            Assert.All(csvRows.Skip(1), row => Assert.Equal(columns, row.Split(',').Length));
            using var json = JsonDocument.Parse(SimulationResultExportService.ToJson(sample));
            Assert.Equal($"os-simulation-studio/{sample.Module}-result", json.RootElement.GetProperty("schema").GetString());
            Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32());
            Assert.True(json.RootElement.TryGetProperty("configuration", out _));
            Assert.True(json.RootElement.TryGetProperty("result", out _));
            var visual = SimulationResultExportService.CreateVisualModel(sample);
            Assert.False(string.IsNullOrWhiteSpace(visual.Title));
            Assert.True(visual.Tables.Count > 0 || visual.TimelineRows.Count > 0);
        }
    }

    [Fact]
    public void Result_json_uses_distinct_schema_and_does_not_change_configuration_file_schema()
    {
        var input = SimulationPresets.VirtualMemory[0].Input;
        var session = new SimulationCatalog().CreateVirtualMemorySession(input).Session!;
        while (session.CanStepForward) session.StepForward();
        var resultJson = SimulationResultExportService.ToJson(new("virtual-memory", "VM", input, session.CurrentSnapshot));
        var configJson = ScenarioJsonFiles.SerializeVirtualMemory("VM", input);

        using var result = JsonDocument.Parse(resultJson);
        using var config = JsonDocument.Parse(configJson);
        Assert.Equal("os-simulation-studio/virtual-memory-result", result.RootElement.GetProperty("schema").GetString());
        Assert.Equal(1, config.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("memory", config.RootElement.GetProperty("module").GetString());
        Assert.NotEqual(result.RootElement.GetProperty("schema").GetString(), config.RootElement.GetProperty("module").GetString());
        Assert.NotNull(ScenarioJsonFiles.ParseVirtualMemory(configJson).Input);
    }

    [Fact]
    public void Configuration_comparison_rejects_modified_inputs_and_invalid_snapshots()
    {
        var input = SimulationPresets.Cpu[0].Input;
        Assert.True(SimulationResultExportService.ConfigurationEquals(input, input with { Processes = input.Processes.ToArray() }));
        Assert.False(SimulationResultExportService.ConfigurationEquals(input, input with { TimeQuantum = input.TimeQuantum + 1 }));
        Assert.NotNull(SimulationResultExportService.Validate(null));
    }

    [Fact]
    public void Banker_request_export_contains_request_disposition_reason_and_before_after_vectors()
    {
        var catalog = new SimulationCatalog();
        var input = new BankerInput(["A", "B"], [1, 1],
        [
            new BankerProcessInput("P0", [0, 0], [2, 1]),
            new BankerProcessInput("P1", [1, 0], [2, 1])
        ]);
        var waitingInput = input with { Available = [0, 1] };
        var cases = new[]
        {
            (input, new BankerResourceRequest("P1", [0, 1]), BankerRequestDisposition.Granted),
            (waitingInput, new BankerResourceRequest("P1", [1, 0]), BankerRequestDisposition.WaitForResources),
            (input, new BankerResourceRequest("P0", [1, 0]), BankerRequestDisposition.WouldBeUnsafe)
        };

        foreach (var (caseInput, request, disposition) in cases)
        {
            var result = catalog.TestBankerRequest(caseInput, request);
            Assert.Equal(disposition, result.Disposition);
            var data = new SimulationExportData("banker-request", "Resource Request", caseInput,
                BankerRequestExportResult.Create(caseInput, request.ProcessId, string.Join(", ", request.Amounts), request, result));
            var csv = SimulationResultExportService.ToCsv(data);
            Assert.Contains(disposition.ToString(), csv);
            Assert.Contains("AvailableBefore", csv);
            Assert.Contains("AllocationAfter", csv);
            Assert.Contains("NeedAfter", csv);
            Assert.Contains(result.Message, csv);
            using var json = JsonDocument.Parse(SimulationResultExportService.ToJson(data));
            Assert.Equal("banker-request", json.RootElement.GetProperty("module").GetString());
            Assert.Equal(JsonNamingPolicy.CamelCase.ConvertName(disposition.ToString()),
                json.RootElement.GetProperty("result").GetProperty("result").GetProperty("disposition").GetString());
            Assert.True(json.RootElement.GetProperty("result").GetProperty("before").GetProperty("allocation").GetArrayLength() > 0);
            Assert.Equal(disposition is BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe,
                json.RootElement.GetProperty("result").GetProperty("after").ValueKind != JsonValueKind.Null);
            var visual = SimulationResultExportService.CreateVisualModel(data);
            Assert.Contains(visual.Metrics, item => item.Label == "Kết quả" && item.Value == disposition.ToString());
            Assert.Contains(visual.Tables.Single().Headers, header => header == "Available after");
        }

        var invalid = new BankerRequestResult(false, null, [], [],
            [new SimulationError(SimulationErrorCode.InvalidInput, "Request vượt Need.")], "Request vượt Need.");
        var invalidData = new SimulationExportData("banker-request", "Resource Request", input,
            BankerRequestExportResult.Create(input, "P0", "3, 0", new BankerResourceRequest("P0", [3, 0]), invalid));
        var invalidCsv = SimulationResultExportService.ToCsv(invalidData);
        Assert.Contains("InvalidInput", invalidCsv);
        Assert.Contains("Request vượt Need.", invalidCsv);
        var invalidVisual = SimulationResultExportService.CreateVisualModel(invalidData);
        Assert.Contains(invalidVisual.Metrics, item => item.Label == "Kết quả" && item.Value == "InvalidInput");

        var malformedData = new SimulationExportData("banker-request", "Resource Request", input,
            BankerRequestExportResult.Create(input, "P0", "not a vector", null, invalid));
        Assert.Contains("not a vector", SimulationResultExportService.ToCsv(malformedData));
        using var malformedJson = JsonDocument.Parse(SimulationResultExportService.ToJson(malformedData));
        Assert.Equal("not a vector", malformedJson.RootElement.GetProperty("result").GetProperty("requestInputText").GetString());
    }

    [Fact]
    public void Cpu_memory_quantum_change_recalculates_round_robin_without_changing_workload()
    {
        var catalog = new SimulationCatalog();
        var study = catalog.CreateCpuMemoryStudy();
        var workload = new CpuMemoryWorkload(
            [new("P1", 0, [0, 1, 2, 3]), new("P2", 0, [3, 2, 1, 0])], 3, 1, 0m)
        { TlbCapacity = 1, PageFaultPenalty = 0 };
        var quantumOne = study.Compare(workload).Comparison!;
        var quantumFifty = study.Compare(workload with { TimeQuantum = 50 }).Comparison!;

        Assert.Equal(workload.Processes.Select(p => (p.Id, p.ArrivalTime, string.Join(";", p.Pages))),
            quantumFifty.Runs[2].Initial.Cpu.Processes.Select(p => (p.Id, p.ArrivalTime, string.Join(";", workload.Processes.Single(w => w.Id == p.Id).Pages))));
        Assert.NotEqual(
            quantumOne.Runs[2].Steps[^1].Snapshot.Cpu.GanttSegments.Where(segment => segment.Kind == OsSim.Domain.Cpu.GanttSegmentKind.Execution).Select(segment => segment.ProcessId),
            quantumFifty.Runs[2].Steps[^1].Snapshot.Cpu.GanttSegments.Where(segment => segment.Kind == OsSim.Domain.Cpu.GanttSegmentKind.Execution).Select(segment => segment.ProcessId));
    }
}
