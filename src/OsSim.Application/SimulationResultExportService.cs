using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

/// <summary>Snapshot captured from one valid simulation state for platform-neutral export.</summary>
public sealed record SimulationExportData(string Module, string Title, object Configuration, object Result);

public interface ISimulationExportContext
{
    bool CanExportResult(string target);
    bool TryCaptureExportData(string target, out SimulationExportData? data, out string? error);
    void SetExportStatus(string message);
}

public sealed record BankerExportResult(
    BankerSnapshot Snapshot,
    BankerResourceRequest? Request = null,
    BankerRequestResult? RequestResult = null);

public sealed record BankerRequestVectorSnapshot(
    IReadOnlyList<int> Available,
    IReadOnlyList<int> Allocation,
    IReadOnlyList<int> MaxDemand,
    IReadOnlyList<int> Need);

public sealed record BankerRequestExportResult(
    string ProcessId,
    string RequestInputText,
    BankerResourceRequest? Request,
    BankerRequestResult Result,
    BankerRequestVectorSnapshot? Before,
    BankerRequestVectorSnapshot? After)
{
    public static BankerRequestExportResult Create(BankerInput input, string processId, string requestInputText,
        BankerResourceRequest? request, BankerRequestResult result)
    {
        var process = input.Processes.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Id.Trim(), processId.Trim()));
        BankerRequestVectorSnapshot? before = process is null ? null : new(
            Array.AsReadOnly(input.Available.ToArray()), Array.AsReadOnly(process.Allocation.ToArray()),
            Array.AsReadOnly(process.MaxDemand.ToArray()),
            Array.AsReadOnly(process.MaxDemand.Select((value, index) => value - process.Allocation[index]).ToArray()));
        var hasTentativeAfter = process is not null && request is not null && request.Amounts.Count == input.ResourceNames.Count &&
            result.AvailableAfterEvaluation.Count == input.ResourceNames.Count &&
            result.Disposition is BankerRequestDisposition.Granted or BankerRequestDisposition.WouldBeUnsafe;
        BankerRequestVectorSnapshot? after = !hasTentativeAfter ? null : new(
            Array.AsReadOnly(result.AvailableAfterEvaluation.ToArray()),
            Array.AsReadOnly(process!.Allocation.Select((value, index) => value + request!.Amounts[index]).ToArray()),
            Array.AsReadOnly(process.MaxDemand.ToArray()),
            Array.AsReadOnly(process.MaxDemand.Select((value, index) => value - process.Allocation[index] - request!.Amounts[index]).ToArray()));
        return new(processId, requestInputText, request, result, before, after);
    }
}

public sealed record CpuMemoryExportResult(
    CpuMemoryScenario Scenario,
    CpuMemoryComparison Comparison,
    int SelectedStep);

public sealed record SimulationExportTimelineRow(string Label, IReadOnlyList<GanttSegment> Segments);

public sealed record SimulationExportTable(
    string Title,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);

public sealed record SimulationExportVisualModel(
    string Title,
    IReadOnlyList<(string Label, string Value)> Metrics,
    IReadOnlyList<SimulationExportTimelineRow> TimelineRows,
    IReadOnlyList<SimulationExportTable> Tables,
    decimal AxisEnd = 0m);

/// <summary>
/// Shared CSV/JSON/visual-model export mapping for actual simulation input and result snapshots.
/// Configuration-file serializers remain separate so their existing import schemas are unchanged.
/// </summary>
public static class SimulationResultExportService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string? Validate(SimulationExportData? data)
    {
        if (data is null || data.Configuration is null || data.Result is null)
            return "Chưa có kết quả mô phỏng hợp lệ để xuất.";

        return data.Result switch
        {
            CpuSimulationSnapshot snapshot when snapshot.GanttSegments.Count > 0 => null,
            CpuComparisonResult comparison when comparison.Succeeded && comparison.Rows.All(row => row.GanttSegments.Count > 0) => null,
            SynchronizationSnapshot snapshot when snapshot.Actors.Count > 0 => null,
            BankerExportResult result when result.Snapshot.Processes.Count > 0 => null,
            BankerRequestExportResult => null,
            VirtualMemorySnapshot snapshot when snapshot.Metrics.AccessCount > 0 || snapshot.IsCompleted => null,
            CpuMemoryExportResult result when result.Comparison.Runs.Count > 0 && result.SelectedStep >= 0 && result.SelectedStep <= result.Comparison.StepCount => null,
            _ => "Snapshot không có dữ liệu kết quả phù hợp để xuất."
        };
    }

    public static string ToJson(SimulationExportData data)
    {
        EnsureValid(data);
        return JsonSerializer.Serialize(new SimulationResultDocument(
            $"os-simulation-studio/{data.Module}-result", 1, data.Module, data.Title, data.Configuration, data.Result), JsonOptions);
    }

    public static string ToCsv(SimulationExportData data)
    {
        EnsureValid(data);
        return data.Result switch
        {
            CpuSimulationSnapshot snapshot => CpuCsv(snapshot),
            CpuComparisonResult comparison => CpuComparisonExportService.ToCsv(
                new CpuComparisonExportData((CpuSchedulingInput)data.Configuration, comparison)),
            SynchronizationSnapshot snapshot => SynchronizationCsv(snapshot),
            BankerExportResult result => BankerCsv(result),
            BankerRequestExportResult result => BankerRequestCsv((BankerInput)data.Configuration, result),
            VirtualMemorySnapshot snapshot => VirtualMemoryCsv(snapshot),
            CpuMemoryExportResult result => CpuMemoryFiles.TraceCsv(result.Comparison, result.SelectedStep),
            _ => throw new ArgumentException("Loại kết quả mô phỏng không được hỗ trợ.", nameof(data))
        };
    }

    public static bool ConfigurationEquals<T>(T? left, T? right)
    {
        if (left is null || right is null) return false;
        return JsonSerializer.Serialize(left, JsonOptions) == JsonSerializer.Serialize(right, JsonOptions);
    }

    public static SimulationExportVisualModel CreateVisualModel(SimulationExportData data)
    {
        EnsureValid(data);
        return data.Result switch
        {
            CpuSimulationSnapshot snapshot => CpuVisual(data.Title, snapshot),
            CpuComparisonResult comparison => ComparisonVisual(data.Title, comparison),
            SynchronizationSnapshot snapshot => SynchronizationVisual(data.Title, snapshot),
            BankerExportResult result => BankerVisual(data.Title, result),
            BankerRequestExportResult result => BankerRequestVisual(data.Title, (BankerInput)data.Configuration, result),
            VirtualMemorySnapshot snapshot => VirtualMemoryVisual(data.Title, snapshot),
            CpuMemoryExportResult result => CpuMemoryVisual(data.Title, result),
            _ => throw new ArgumentException("Loại kết quả mô phỏng không được hỗ trợ.", nameof(data))
        };
    }

    private static SimulationExportVisualModel CpuVisual(string title, CpuSimulationSnapshot snapshot)
    {
        var metrics = snapshot.Metrics;
        return new(title,
            [
                ("Thời điểm", Number(snapshot.Time)), ("Tiến trình", snapshot.Processes.Count.ToString(CultureInfo.InvariantCulture)),
                ("Trạng thái", snapshot.IsCompleted ? "Hoàn tất" : "Đang chạy"),
                ("CPU sử dụng", metrics is null ? "—" : Number(metrics.CpuUtilizationPercent) + "%"),
                ("Chờ TB", metrics is null ? "—" : Number(metrics.AverageWaitingTime)),
                ("TAT TB", metrics is null ? "—" : Number(metrics.AverageTurnaroundTime))
            ],
            [new("CPU", snapshot.GanttSegments)],
            [new("Metrics theo tiến trình", ["ProcessId", "CompletionTime", "TurnaroundTime", "WaitingTime", "ResponseTime"],
                (metrics?.Processes ?? []).Select(process => (IReadOnlyList<string>)[process.ProcessId, Number(process.CompletionTime), Number(process.TurnaroundTime), Number(process.WaitingTime), Number(process.ResponseTime)]).ToArray())],
            snapshot.Time);
    }

    private static SimulationExportVisualModel ComparisonVisual(string title, CpuComparisonResult comparison) => new(title,
        [("Thuật toán", comparison.Rows.Count.ToString(CultureInfo.InvariantCulture)), ("Trục thời gian", Number(comparison.AxisEnd))],
        comparison.Rows.Select(row => new SimulationExportTimelineRow(row.Label, row.GanttSegments)).ToArray(),
        [new("KPI", ["Algorithm", "Makespan", "AverageWaitingTime", "AverageTurnaroundTime", "AverageResponseTime", "CpuUtilizationPercent", "ContextSwitchCount"],
            comparison.Rows.Select(row => (IReadOnlyList<string>)[row.Label, Number(row.FinishTime), Number(row.Metrics.AverageWaitingTime), Number(row.Metrics.AverageTurnaroundTime), Number(row.Metrics.AverageResponseTime), Number(row.Metrics.CpuUtilizationPercent), row.Metrics.ContextSwitchCount.ToString(CultureInfo.InvariantCulture)]).ToArray())],
        comparison.AxisEnd);

    private static SimulationExportVisualModel SynchronizationVisual(string title, SynchronizationSnapshot snapshot) => new(title,
        [("Bước", snapshot.StepNumber.ToString(CultureInfo.InvariantCulture)), ("Trạng thái", snapshot.IsDeadlocked ? "Deadlock" : snapshot.IsCompleted ? "Hoàn tất" : "Đang chạy"),
         ("Actor", snapshot.Actors.Count.ToString(CultureInfo.InvariantCulture)), ("Chu trình", snapshot.DeadlockCycles.Count.ToString(CultureInfo.InvariantCulture))], [],
        [new("Actors", ["Id", "Role", "State", "ProgramCounter", "CompletedWork", "WaitingFor", "HeldResources"],
             snapshot.Actors.Select(actor => (IReadOnlyList<string>)[actor.Id, actor.Role, actor.State.ToString(), actor.ProgramCounter.ToString(CultureInfo.InvariantCulture), actor.CompletedWork.ToString(CultureInfo.InvariantCulture), actor.WaitingFor ?? "", string.Join(";", actor.HeldResources)]).ToArray()),
         new("Resources and wait queues", ["Id", "Count", "OwnerActorId", "WaitQueue"],
             snapshot.Resources.Select(resource => (IReadOnlyList<string>)[resource.Id, resource.Count.ToString(CultureInfo.InvariantCulture), resource.OwnerActorId ?? "", string.Join(";", resource.WaitQueue)]).ToArray())]);

    private static SimulationExportVisualModel BankerVisual(string title, BankerExportResult result)
    {
        var snapshot = result.Snapshot;
        var tables = new List<SimulationExportTable>
        {
            new("Banker process matrix", ["ProcessId", "Allocation", "MaxDemand", "Need", "Finished"],
                snapshot.Processes.Select(process => (IReadOnlyList<string>)[process.Id, Vector(process.Allocation), Vector(process.MaxDemand), Vector(process.Need), process.IsFinished.ToString()]).ToArray()),
            new("Resource totals", ["Resource", "Available", "Work"],
                snapshot.ResourceNames.Select((name, index) => (IReadOnlyList<string>)[name, snapshot.Available[index].ToString(CultureInfo.InvariantCulture), snapshot.Work[index].ToString(CultureInfo.InvariantCulture)]).ToArray())
        };
        if (result.RequestResult is not null)
            tables.Add(new("Resource request", ["ProcessId", "Request", "Disposition", "Granted", "Reason", "SafeSequence"],
                [[result.Request?.ProcessId ?? "", result.Request is null ? "" : Vector(result.Request.Amounts), result.RequestResult.Disposition?.ToString() ?? "InvalidInput", result.RequestResult.Succeeded.ToString(), result.RequestResult.Message, string.Join(" -> ", result.RequestResult.SafeSequence)]]));
        return new(title,
            [("State", snapshot.State.ToString()), ("Safe sequence", string.Join(" → ", snapshot.SafeSequence)), ("Request", result.RequestResult?.Message ?? "—")],
            [], tables);
    }

    private static SimulationExportVisualModel BankerRequestVisual(string title, BankerInput input, BankerRequestExportResult result)
    {
        var request = result.Request?.Amounts;
        var disposition = result.Result.Disposition?.ToString() ?? SimulationErrorCode.InvalidInput.ToString();
        var rows = new List<IReadOnlyList<string>>();
        for (var index = 0; index < input.ResourceNames.Count; index++)
        {
            var before = result.Before;
            var after = result.After;
            rows.Add([input.ResourceNames[index], before is null ? "—" : before.Available[index].ToString(CultureInfo.InvariantCulture),
                after is null ? "—" : after.Available[index].ToString(CultureInfo.InvariantCulture),
                before is null ? "—" : before.Allocation[index].ToString(CultureInfo.InvariantCulture),
                after is null ? "—" : after.Allocation[index].ToString(CultureInfo.InvariantCulture),
                before is null ? "—" : before.Need[index].ToString(CultureInfo.InvariantCulture),
                after is null ? "—" : after.Need[index].ToString(CultureInfo.InvariantCulture),
                request is null || index >= request.Count ? "—" : request[index].ToString(CultureInfo.InvariantCulture)]);
        }
        return new(title,
            [("PID", result.ProcessId), ("Request", result.RequestInputText), ("Kết quả", disposition), ("Nguyên nhân", result.Result.Message),
             ("Safe sequence", result.Result.SafeSequence.Count == 0 ? "—" : string.Join(" → ", result.Result.SafeSequence))], [],
            [new("Request check by resource", ["Resource", "Available before", "Available after", "Allocation before", "Allocation after", "Need before", "Need after", "Request"], rows)]);
    }

    private static SimulationExportVisualModel VirtualMemoryVisual(string title, VirtualMemorySnapshot snapshot) => new(title,
        [("Access index", snapshot.AccessIndex.ToString(CultureInfo.InvariantCulture)), ("Address", snapshot.VirtualAddress?.ToString(CultureInfo.InvariantCulture) ?? "—"),
         ("Outcome", snapshot.Outcome?.ToString() ?? "—"), ("Page faults", snapshot.Metrics.PageFaults.ToString(CultureInfo.InvariantCulture)),
         ("TLB hits", snapshot.Metrics.TlbHits.ToString(CultureInfo.InvariantCulture)), ("Replacements", snapshot.Metrics.Replacements.ToString(CultureInfo.InvariantCulture))], [],
        [new("Frames", ["Frame", "VPN", "Referenced", "Dirty"], snapshot.Frames.Select(frame => (IReadOnlyList<string>)[frame.Index.ToString(CultureInfo.InvariantCulture), frame.VirtualPageNumber?.ToString(CultureInfo.InvariantCulture) ?? "—", frame.Referenced.ToString(), frame.Dirty.ToString()]).ToArray()),
         new("Page table", ["VPN", "Frame", "Dirty"], snapshot.PageTable.Select(entry => (IReadOnlyList<string>)[entry.VirtualPageNumber.ToString(CultureInfo.InvariantCulture), entry.FrameIndex.ToString(CultureInfo.InvariantCulture), entry.Dirty.ToString()]).ToArray()),
         new("TLB", ["VPN", "Frame", "LastUsedOrder"], snapshot.Tlb.Select(entry => (IReadOnlyList<string>)[entry.VirtualPageNumber.ToString(CultureInfo.InvariantCulture), entry.FrameIndex.ToString(CultureInfo.InvariantCulture), entry.LastUsedOrder.ToString(CultureInfo.InvariantCulture)]).ToArray())]);

    private static SimulationExportVisualModel CpuMemoryVisual(string title, CpuMemoryExportResult result)
    {
        var comparison = result.Comparison;
        var rows = comparison.Runs.Select(run =>
        {
            var snapshot = run.At(result.SelectedStep);
            var segments = snapshot.Cpu.GanttSegments;
            return new SimulationExportTimelineRow($"{run.Scheduling} / {run.Replacement}", segments);
        }).ToArray();
        var axis = rows.SelectMany(row => row.Segments).Select(segment => segment.End).DefaultIfEmpty(0m).Max();
        return new(title,
            [("Scenario", result.Scenario.Name), ("Step", result.SelectedStep.ToString(CultureInfo.InvariantCulture)), ("Runs", comparison.Runs.Count.ToString(CultureInfo.InvariantCulture))],
            rows,
            [new("Run metrics", ["Scheduling", "Replacement", "CPU time", "Page faults", "TLB hits", "Context switches"],
                comparison.Runs.Select(run =>
                {
                    var snapshot = run.At(result.SelectedStep);
                    return (IReadOnlyList<string>)[run.Scheduling.ToString(), run.Replacement.ToString(), Number(snapshot.Cpu.Time), snapshot.Memory.PageFaults.ToString(CultureInfo.InvariantCulture), snapshot.Memory.TlbHits.ToString(CultureInfo.InvariantCulture), snapshot.Cpu.ContextSwitchCount.ToString(CultureInfo.InvariantCulture)];
                }).ToArray())], axis);
    }

    private static string CpuCsv(CpuSimulationSnapshot snapshot)
    {
        var csv = new StringBuilder("RecordType,ProcessId,Kind,Start,End,Duration,CompletionTime,TurnaroundTime,WaitingTime,ResponseTime\r\n");
        foreach (var segment in snapshot.GanttSegments)
            csv.Append("Gantt,").Append(Csv(segment.ProcessId ?? "")).Append(',').Append(segment.Kind).Append(',').Append(Number(segment.Start)).Append(',').Append(Number(segment.End)).Append(',').Append(Number(segment.Duration)).Append(",,,,\r\n");
        foreach (var process in snapshot.Metrics?.Processes ?? [])
            csv.Append("Process,").Append(Csv(process.ProcessId)).Append(",,,,,").Append(Number(process.CompletionTime)).Append(',').Append(Number(process.TurnaroundTime)).Append(',').Append(Number(process.WaitingTime)).Append(',').Append(Number(process.ResponseTime)).Append("\r\n");
        return csv.ToString();
    }

    private static string SynchronizationCsv(SynchronizationSnapshot snapshot)
    {
        var csv = new StringBuilder("RecordType,Id,RoleOrCount,StateOrOwner,ProgramCounter,CompletedWork,WaitingFor,HeldResourcesOrQueue\r\n");
        foreach (var actor in snapshot.Actors)
            csv.Append("Actor,").Append(Csv(actor.Id)).Append(',').Append(Csv(actor.Role)).Append(',').Append(actor.State).Append(',').Append(actor.ProgramCounter).Append(',').Append(actor.CompletedWork).Append(',').Append(Csv(actor.WaitingFor ?? "")).Append(',').Append(Csv(string.Join(";", actor.HeldResources))).Append("\r\n");
        foreach (var resource in snapshot.Resources)
        {
            var queue = string.Join(";", resource.WaitQueue);
            csv.Append("Resource,").Append(Csv(resource.Id)).Append(',').Append(resource.Count).Append(',').Append(Csv(resource.OwnerActorId ?? "")).Append(",,,");
            if (queue.Length == 0) csv.Append(','); else csv.Append(Csv(queue));
            csv.Append("\r\n");
        }
        foreach (var edge in snapshot.WaitForGraph)
            csv.Append("WaitForEdge,").Append(Csv(edge.WaiterActorId)).Append(',').Append(Csv(edge.ResourceId)).Append(',').Append(Csv(edge.OwnerActorId ?? "")).Append(",,,,,\r\n");
        return csv.ToString();
    }

    private static string BankerCsv(BankerExportResult result)
    {
        var csv = new StringBuilder("RecordType,ProcessId,Resource,Allocation,MaxDemand,Need,Available,Work,Finished,Request,RequestDisposition,RequestGranted,SafeSequence\r\n");
        foreach (var process in result.Snapshot.Processes)
            for (var index = 0; index < result.Snapshot.ResourceNames.Count; index++)
                csv.Append("Process,").Append(Csv(process.Id)).Append(',').Append(Csv(result.Snapshot.ResourceNames[index])).Append(',').Append(process.Allocation[index]).Append(',').Append(process.MaxDemand[index]).Append(',').Append(process.Need[index]).Append(',').Append(result.Snapshot.Available[index]).Append(',').Append(result.Snapshot.Work[index]).Append(',').Append(process.IsFinished).Append(",,,,").Append(Csv(string.Join(";", result.Snapshot.SafeSequence))).Append("\r\n");
        if (result.Request is not null && result.RequestResult is not null)
            for (var index = 0; index < result.Request.Amounts.Count; index++)
                csv.Append("Request,").Append(Csv(result.Request.ProcessId)).Append(',').Append(Csv(result.Snapshot.ResourceNames[index])).Append(",,,,,,,").Append(result.Request.Amounts[index]).Append(',').Append(result.RequestResult.Disposition).Append(',').Append(result.RequestResult.Succeeded).Append(',').Append(Csv(string.Join(";", result.RequestResult.SafeSequence))).Append("\r\n");
        return csv.ToString();
    }

    private static string BankerRequestCsv(BankerInput input, BankerRequestExportResult result)
    {
        var csv = new StringBuilder("RecordType,ProcessId,Resource,RequestInput,Request,Disposition,Reason,AvailableBefore,AvailableAfter,AllocationBefore,AllocationAfter,NeedBefore,NeedAfter,SafeSequence\r\n");
        var request = result.Request?.Amounts;
        var disposition = result.Result.Disposition?.ToString() ?? SimulationErrorCode.InvalidInput.ToString();
        var sequence = Csv(string.Join(";", result.Result.SafeSequence));
        for (var index = 0; index < input.ResourceNames.Count; index++)
        {
            var before = result.Before;
            var after = result.After;
            csv.Append("ResourceRequest,").Append(Csv(result.ProcessId)).Append(',').Append(Csv(input.ResourceNames[index])).Append(',')
                .Append(Csv(result.RequestInputText)).Append(',').Append(request is null || index >= request.Count ? "" : request[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(disposition).Append(',').Append(Csv(result.Result.Message)).Append(',').Append(before is null ? "" : before.Available[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(after is null ? "" : after.Available[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(before is null ? "" : before.Allocation[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(after is null ? "" : after.Allocation[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(before is null ? "" : before.Need[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(after is null ? "" : after.Need[index].ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(sequence).Append("\r\n");
        }
        if (input.ResourceNames.Count == 0)
            csv.Append("ResourceRequest,").Append(Csv(result.ProcessId)).Append(",,").Append(Csv(result.RequestInputText)).Append(",,")
                .Append(disposition).Append(',').Append(Csv(result.Result.Message)).Append(",,,,,,,").Append(sequence).Append("\r\n");
        return csv.ToString();
    }

    private static string VirtualMemoryCsv(VirtualMemorySnapshot snapshot)
    {
        var csv = new StringBuilder("RecordType,Index,VirtualAddress,VPN,Frame,Outcome,Referenced,Dirty,PageFaults,Replacements,TLBHits,PageTableHits\r\n");
        csv.Append("Access,").Append(snapshot.AccessIndex).Append(',').Append(snapshot.VirtualAddress?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',').Append(snapshot.VirtualPageNumber?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',').Append(snapshot.FrameIndex?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',').Append(snapshot.Outcome).Append(",,,").Append(snapshot.Metrics.PageFaults).Append(',').Append(snapshot.Metrics.Replacements).Append(',').Append(snapshot.Metrics.TlbHits).Append(',').Append(snapshot.Metrics.PageTableHits).Append("\r\n");
        foreach (var frame in snapshot.Frames)
            csv.Append("Frame,").Append(frame.Index).Append(",,").Append(frame.VirtualPageNumber?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',').Append(frame.Index).Append(",,").Append(frame.Referenced).Append(',').Append(frame.Dirty).Append(",,,,\r\n");
        return csv.ToString();
    }

    private static void EnsureValid(SimulationExportData data)
    {
        var error = Validate(data);
        if (error is not null) throw new ArgumentException(error, nameof(data));
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string Vector(IReadOnlyList<int> values) => string.Join(";", values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
    private static string Csv(string value) => value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;

    private sealed record SimulationResultDocument(string Schema, int Version, string Module, string Title, object Configuration, object Result);
}
