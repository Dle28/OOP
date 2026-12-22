using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.Simulation;

namespace OsSim.Domain.CpuMemory;

public sealed class CpuMemoryModule(
    ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> cpu,
    ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> memory)
    : ISimulationModule<CpuMemoryInput, CpuMemorySnapshot>
{
    public const int MaxAccessCount = 1024;

    public ValidationResult Validate(CpuMemoryInput input)
    {
        if (input is null)
        {
            return ValidationResult.Invalid(Invalid("Thiếu cấu hình thí nghiệm CPU–bộ nhớ."));
        }

        var workload = input.Workload;
        if (workload?.Processes is not { Count: > 0 }
            || workload.Processes.Any(p => p?.Pages is not { Count: > 0 }))
        {
            return ValidationResult.Invalid(Invalid("Mỗi tiến trình cần ít nhất một trang tham chiếu."));
        }

        var count = workload.Processes.Sum(p => (long)p.Pages.Count);
        if (count > MaxAccessCount)
        {
            return ValidationResult.Invalid(Invalid($"Thí nghiệm hỗ trợ tối đa {MaxAccessCount} tick."));
        }

        if (workload.TimeQuantum <= 0)
        {
            return ValidationResult.Invalid(Invalid("Quantum phải lớn hơn 0."));
        }

        return ValidationResult.From(cpu.Validate(ToCpuInput(input)).Errors.Concat(
            memory.Validate(ToMemoryInput(input, [0])).Errors));
    }

    public SimulationCreationResult<CpuMemorySnapshot> CreateSession(CpuMemoryInput input)
    {
        var validation = Validate(input);
        if (!validation.IsValid)
        {
            return SimulationCreationResult<CpuMemorySnapshot>.Failed(validation.Errors);
        }

        var processes = input.Workload.Processes.Select(p => p with
        {
            Pages = Array.AsReadOnly(p.Pages.ToArray())
        }).ToArray();
        input = input with { Workload = input.Workload with { Processes = Array.AsReadOnly(processes) } };
        var cpuResult = cpu.CreateSession(ToCpuInput(input));
        if (!cpuResult.Succeeded)
        {
            return SimulationCreationResult<CpuMemorySnapshot>.Failed(cpuResult.Errors);
        }

        var cpuSession = cpuResult.Session!;
        var initialCpu = cpuSession.CurrentSnapshot;
        var adapter = new CpuPageTraceAdapter();
        var trace = adapter.Translate(cpuSession, processes);
        var memoryResult = memory.CreateSession(ToMemoryInput(input,
            Array.AsReadOnly(trace.Select(item => item.Address).ToArray())));
        if (!memoryResult.Succeeded)
        {
            return SimulationCreationResult<CpuMemorySnapshot>.Failed(memoryResult.Errors);
        }

        var memorySession = memoryResult.Session!;
        var initial = new CpuMemorySnapshot(initialCpu, memorySession.CurrentSnapshot.Metrics,
            Array.AsReadOnly(new ProcessPage?[input.Workload.FrameCount]), null);
        var frames = new List<SimulationFrame<CpuMemorySnapshot>>(trace.Length);
        var previous = initial;
        foreach (var entry in trace)
        {
            var step = memorySession.StepForward();
            var current = step.Snapshot;
            if (!step.Succeeded || current.AccessIndex != entry.Access.Sequence
                || current.VirtualPageNumber != entry.Address
                || current.FrameIndex is not int frame || current.Outcome is not { } outcome
                || frame < 0 || frame >= previous.Frames.Count)
            {
                throw new InvalidOperationException("Bộ nhớ trả kết quả không khớp trace CPU.");
            }

            var replaced = outcome == MemoryAccessOutcome.PageFault ? previous.Frames[frame] : null;
            var access = new CpuMemoryAccess(entry.Access, outcome, frame, replaced);
            var resident = Array.AsReadOnly(current.Frames.Select(f => f.VirtualPageNumber is ulong page
                ? adapter.Decode(page) : null).ToArray());
            var snapshot = new CpuMemorySnapshot(entry.Cpu, current.Metrics, resident, access);
            var tick = entry.Access.Tick;
            var simulationEvent = new SimulationEvent(entry.Access.Sequence, tick.StartTime, outcome.ToString(),
                $"{tick.ProcessId} · VPN {entry.Access.Page.VirtualPageNumber} → frame {frame}", tick.ProcessId);
            frames.Add(new SimulationFrame<CpuMemorySnapshot>(snapshot, simulationEvent));
            previous = snapshot;
        }

        if (memorySession.CanStepForward || !memorySession.CurrentSnapshot.IsCompleted)
        {
            throw new InvalidOperationException("Bộ nhớ chưa kết thúc tại bước cuối của trace CPU.");
        }

        return SimulationCreationResult<CpuMemorySnapshot>.Created(
            new TimelineSimulationSession<CpuMemorySnapshot>(initial, Array.AsReadOnly(frames.ToArray())));
    }

    private static CpuSchedulingInput ToCpuInput(CpuMemoryInput input) =>
        new(Array.AsReadOnly(input.Workload.Processes.Select(p =>
                new CpuProcessInput(p.Id, p.ArrivalTime, p.Pages.Count)).ToArray()),
            input.Scheduling, input.Workload.TimeQuantum, input.Workload.ContextSwitchOverhead);

    private static VirtualMemoryInput ToMemoryInput(CpuMemoryInput input, IReadOnlyList<ulong> addresses) =>
        new(addresses, 64, 1, input.Workload.FrameCount, input.Replacement);

    private static SimulationError Invalid(string message) => new(SimulationErrorCode.InvalidInput, message);
}
