using OsSim.Domain.Cpu;
using OsSim.Domain.Simulation;

namespace OsSim.Domain.CpuMemory;

internal sealed class CpuPageTraceAdapter
{
    private readonly Dictionary<ProcessPage, ulong> _addresses = new();
    private readonly List<ProcessPage> _pages = new();

    public ProcessPage Decode(ulong address) => _pages[(int)address];

    public (ScheduledPageAccess Access, CpuSimulationSnapshot Cpu, ulong Address)[] Translate(
        ISimulationSession<CpuSimulationSnapshot> cpu,
        IReadOnlyList<ProcessWorkload> processes)
    {
        var byId = processes.ToDictionary(p => p.Id.Trim(), StringComparer.Ordinal);
        var consumed = byId.Keys.ToDictionary(id => id, _ => 0L, StringComparer.Ordinal);
        var trace = new List<(ScheduledPageAccess, CpuSimulationSnapshot, ulong)>();
        var lastEnd = 0m;
        while (cpu.CanStepForward)
        {
            var step = cpu.StepForward();
            if (!step.Succeeded)
            {
                throw new InvalidOperationException("Phiên CPU không thể tạo bước tiếp theo.");
            }

            if (step.Snapshot.ExecutionTick is not { } tick)
            {
                continue;
            }

            if (!byId.TryGetValue(tick.ProcessId, out var process)
                || tick.ProcessTick != consumed[tick.ProcessId] || tick.ProcessTick >= process.Pages.Count
                || tick.StartTime < lastEnd || tick.StartTime < process.ArrivalTime
                || step.Snapshot.Time - tick.StartTime != 1m)
            {
                throw new InvalidOperationException("Tick CPU sai tiến trình, thứ tự hoặc thời điểm.");
            }

            consumed[tick.ProcessId]++;
            lastEnd = step.Snapshot.Time;
            var page = new ProcessPage(tick.ProcessId, process.Pages[(int)tick.ProcessTick]);
            if (!_addresses.TryGetValue(page, out var address))
            {
                address = (ulong)_pages.Count;
                _addresses.Add(page, address);
                _pages.Add(page);
            }

            trace.Add((new ScheduledPageAccess(trace.Count + 1, tick, page), step.Snapshot, address));
        }

        if (!cpu.CurrentSnapshot.IsCompleted || trace.Count != processes.Sum(p => p.Pages.Count))
        {
            throw new InvalidOperationException("Trace CPU chưa thực thi đủ số tick đã khai báo.");
        }

        return trace.ToArray();
    }
}
