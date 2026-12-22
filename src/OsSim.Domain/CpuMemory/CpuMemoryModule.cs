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
            return ValidationResult.Invalid(Invalid("Thiếu cấu hình liên hợp CPU → bộ nhớ."));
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

        if (workload.TlbCapacity is < 0 or > 4096)
        {
            return ValidationResult.Invalid(Invalid("Sức chứa TLB phải từ 0 đến 4096."));
        }

        if (workload.PageFaultPenalty is < 0 or > 100)
        {
            return ValidationResult.Invalid(Invalid("Độ trễ lỗi trang phải từ 0 đến 100 tick."));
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

        if (input.Workload.PageFaultPenalty > 0)
        {
            return CreatePenalizedSession(input, processes);
        }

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

    /// <summary>
    /// Simulates coupled CPU + Virtual Memory where each page fault blocks the faulting process
    /// for <see cref="CpuMemoryWorkload.PageFaultPenalty"/> ticks, letting the CPU dispatch another ready process.
    /// </summary>
    private SimulationCreationResult<CpuMemorySnapshot> CreatePenalizedSession(
        CpuMemoryInput input,
        IReadOnlyList<ProcessWorkload> processes)
    {
        var pageToAddress = new Dictionary<ProcessPage, ulong>();
        var addressToPage = new List<ProcessPage>();
        ulong Encode(ProcessPage pp)
        {
            if (!pageToAddress.TryGetValue(pp, out var addr))
            {
                addr = (ulong)addressToPage.Count;
                pageToAddress[pp] = addr;
                addressToPage.Add(pp);
            }

            return addr;
        }

        var procStates = processes.Select((p, idx) => new CoupledProcess
        {
            Id = p.Id.Trim(),
            ArrivalTime = p.ArrivalTime,
            Pages = p.Pages,
            InputOrder = idx
        }).ToList();

        var ready = new List<CoupledProcess>();
        var gantt = new List<GanttSegment>();
        var events = new List<SimulationEvent>();
        var accessAddresses = new List<ulong>();
        var frames = new List<SimulationFrame<CpuMemorySnapshot>>();
        var now = 0m;
        var prevPid = (string?)null;
        var csCount = 0;
        var csTime = 0m;
        var faultPenaltyTotal = 0;
        var quantumUsed = 0L;
        CoupledProcess? running = null;

        // Track resident frames incrementally using the memory policy via per-step re-evaluation.
        var lastMemoryMetrics = new MemoryMetrics(0, 0, 0, 0, 0, 0);
        var lastResident = Array.AsReadOnly(new ProcessPage?[input.Workload.FrameCount]);
        var cpuSnapshotsInitial = new CpuSimulationSnapshot(
            0m,
            Array.AsReadOnly(procStates.Select(p => ToCpuProcessSnapshot(p)).ToArray()),
            Array.Empty<string>(),
            null,
            Array.Empty<GanttSegment>(),
            EventLogSlice.Empty,
            false,
            null);
        var initial = new CpuMemorySnapshot(cpuSnapshotsInitial, lastMemoryMetrics, lastResident, null);
        var sequence = 0;

        while (procStates.Any(p => p.State != CpuProcessState.Terminated))
        {
            // Wake processes whose page fault penalty has finished.
            foreach (var p in procStates.Where(p => p.State == CpuProcessState.WaitingIo && p.BlockedUntil <= now).OrderBy(p => p.InputOrder))
            {
                p.State = CpuProcessState.Ready;
                ready.Add(p);
                events.Add(new SimulationEvent(events.Count + 1, now, "PAGE_FAULT_DONE", $"Tiến trình {p.Id} nạp trang xong, quay lại Ready.", p.Id));
            }

            // Admit new arrivals.
            foreach (var p in procStates.Where(p => p.State == CpuProcessState.New && p.ArrivalTime <= now).OrderBy(p => p.ArrivalTime).ThenBy(p => p.InputOrder))
            {
                p.State = CpuProcessState.Ready;
                ready.Add(p);
                events.Add(new SimulationEvent(events.Count + 1, p.ArrivalTime, "ARRIVAL", $"Tiến trình {p.Id} đến tại {p.ArrivalTime}.", p.Id));
            }

            if (running is not null && input.Scheduling == CpuAlgorithm.RoundRobin && quantumUsed >= input.Workload.TimeQuantum)
            {
                prevPid = running.Id;
                running.State = CpuProcessState.Ready;
                ready.Add(running);
                running = null;
                quantumUsed = 0;
            }

            if (running is null && ready.Count == 0)
            {
                var nextWake = decimal.MaxValue;
                var hasBlocked = false;
                foreach (var p in procStates)
                {
                    if (p.State == CpuProcessState.New && p.ArrivalTime < nextWake) nextWake = p.ArrivalTime;
                    if (p.State == CpuProcessState.WaitingIo && p.BlockedUntil < nextWake) { nextWake = p.BlockedUntil; hasBlocked = true; }
                }

                if (nextWake > now && nextWake < decimal.MaxValue)
                {
                    var kind = hasBlocked ? GanttSegmentKind.IoWait : GanttSegmentKind.Idle;
                    AddGantt(gantt, null, now, nextWake, kind);
                    now = nextWake;
                    prevPid = null;
                }
                continue;
            }

            if (running is null)
            {
                var next = input.Scheduling == CpuAlgorithm.RoundRobin
                    ? ready[0]
                    : ready.OrderBy(p => p.ArrivalTime).ThenBy(p => p.InputOrder).First();
                ready.Remove(next);

                if (prevPid is not null && prevPid != next.Id)
                {
                    csCount++;
                    if (input.Workload.ContextSwitchOverhead > 0m)
                    {
                        AddGantt(gantt, null, now, now + input.Workload.ContextSwitchOverhead, GanttSegmentKind.ContextSwitch);
                        now += input.Workload.ContextSwitchOverhead;
                        csTime += input.Workload.ContextSwitchOverhead;
                    }
                }

                running = next;
                running.State = CpuProcessState.Running;
                running.FirstStartTime ??= now;
                quantumUsed = 0;
            }

            var page = new ProcessPage(running.Id, running.Pages[(int)running.PageCursor]);
            var addr = Encode(page);
            accessAddresses.Add(addr);
            var memResult = memory.CreateSession(ToMemoryInput(input, accessAddresses));
            if (!memResult.Succeeded)
            {
                return SimulationCreationResult<CpuMemorySnapshot>.Failed(memResult.Errors);
            }

            var memSession = memResult.Session!;
            VirtualMemorySnapshot? memSnap = null;
            while (memSession.CanStepForward)
            {
                memSnap = memSession.StepForward().Snapshot;
            }

            var frameIdx = memSnap!.FrameIndex!.Value;
            var outcome = memSnap.Outcome!.Value;
            var evicted = outcome == MemoryAccessOutcome.PageFault ? lastResident[frameIdx] : null;
            lastResident = Array.AsReadOnly(memSnap.Frames.Select(f => f.VirtualPageNumber is ulong p ? addressToPage[(int)p] : null).ToArray());
            lastMemoryMetrics = memSnap.Metrics;

            var start = now;
            var tick = new CpuExecutionTick(running.Id, running.PageCursor, start);
            sequence++;

            if (outcome == MemoryAccessOutcome.PageFault)
            {
                faultPenaltyTotal += input.Workload.PageFaultPenalty;
                running.BlockedUntil = now + input.Workload.PageFaultPenalty;
                running.State = CpuProcessState.WaitingIo;
                prevPid = running.Id;
                AddGantt(gantt, running.Id, start, start + 1m, GanttSegmentKind.Execution);
                now += 1m;
                running.PageCursor++;
                var faultEvent = new SimulationEvent(sequence, start, "PageFault",
                    $"{running.Id} · VPN {page.VirtualPageNumber} lỗi trang → chặn {input.Workload.PageFaultPenalty} tick (frame {frameIdx})", running.Id);
                events.Add(faultEvent);

                if (running.PageCursor >= running.Pages.Count)
                {
                    running.State = CpuProcessState.Terminated;
                    running.CompletionTime = now;
                }
                else
                {
                    running.BlockedUntil = now + input.Workload.PageFaultPenalty;
                }

                var snapFault = BuildCoupledSnapshot(now, procStates, ready, running.State == CpuProcessState.Running ? running.Id : null,
                    gantt, events, csCount, csTime, tick, lastMemoryMetrics, lastResident,
                    new CpuMemoryAccess(new ScheduledPageAccess(sequence, tick, page), outcome, frameIdx, evicted),
                    faultPenaltyTotal);
                frames.Add(new SimulationFrame<CpuMemorySnapshot>(snapFault, faultEvent));
                running = null;
                quantumUsed = 0;
            }
            else
            {
                running.PageCursor++;
                AddGantt(gantt, running.Id, start, start + 1m, GanttSegmentKind.Execution);
                now += 1m;
                quantumUsed++;
                var hitEvent = new SimulationEvent(sequence, start, outcome.ToString(),
                    $"{running.Id} · VPN {page.VirtualPageNumber} → frame {frameIdx} ({outcome})", running.Id);
                events.Add(hitEvent);

                var completedNow = running.PageCursor >= running.Pages.Count;
                if (completedNow)
                {
                    prevPid = running.Id;
                    running.State = CpuProcessState.Terminated;
                    running.CompletionTime = now;
                }

                var snapHit = BuildCoupledSnapshot(now, procStates, ready, completedNow ? null : running.Id,
                    gantt, events, csCount, csTime, tick, lastMemoryMetrics, lastResident,
                    new CpuMemoryAccess(new ScheduledPageAccess(sequence, tick, page), outcome, frameIdx, null),
                    faultPenaltyTotal);
                frames.Add(new SimulationFrame<CpuMemorySnapshot>(snapHit, hitEvent));
                if (completedNow)
                {
                    running = null;
                    quantumUsed = 0;
                }
            }
        }

        return SimulationCreationResult<CpuMemorySnapshot>.Created(
            new TimelineSimulationSession<CpuMemorySnapshot>(initial, Array.AsReadOnly(frames.ToArray())));
    }

    private static CpuMemorySnapshot BuildCoupledSnapshot(
        decimal now,
        IReadOnlyList<CoupledProcess> procs,
        IReadOnlyList<CoupledProcess> ready,
        string? runningId,
        IReadOnlyList<GanttSegment> gantt,
        IReadOnlyList<SimulationEvent> events,
        int csCount,
        decimal csTime,
        CpuExecutionTick tick,
        MemoryMetrics memMetrics,
        IReadOnlyList<ProcessPage?> resident,
        CpuMemoryAccess access,
        int faultPenaltyTotal)
    {
        var completed = procs.All(p => p.State == CpuProcessState.Terminated);
        CpuMetrics? metrics = null;
        if (completed)
        {
            var pm = procs.Select(p => new CpuProcessMetrics(
                p.Id,
                p.CompletionTime!.Value,
                p.CompletionTime.Value - p.ArrivalTime,
                Math.Max(0m, p.CompletionTime.Value - p.ArrivalTime - p.Pages.Count),
                p.FirstStartTime!.Value - p.ArrivalTime)).ToArray();
            var elapsed = gantt.Count == 0 ? 0m : gantt.Max(s => s.End) - gantt.Min(s => s.Start);
            var busy = gantt.Where(s => !s.IsIdle && !s.IsIoWait).Sum(s => s.Duration);
            metrics = new CpuMetrics(Array.AsReadOnly(pm),
                pm.Average(m => (double)m.TurnaroundTime),
                pm.Average(m => (double)m.WaitingTime),
                pm.Average(m => (double)m.ResponseTime),
                elapsed == 0m ? 0 : (double)(busy * 100m / elapsed),
                csCount, csTime);
        }

        var cpuSnap = new CpuSimulationSnapshot(
            now,
            Array.AsReadOnly(procs.Select(ToCpuProcessSnapshot).ToArray()),
            Array.AsReadOnly(ready.Select(p => p.Id).ToArray()),
            runningId,
            Array.AsReadOnly(gantt.ToArray()),
            Array.AsReadOnly(events.ToArray()),
            completed,
            metrics,
            csCount,
            csTime)
        { ExecutionTick = tick };

        return new CpuMemorySnapshot(cpuSnap, memMetrics, resident, access)
        {
            TotalFaultPenaltyTicks = faultPenaltyTotal
        };
    }

    private static CpuProcessSnapshot ToCpuProcessSnapshot(CoupledProcess p) => new(
        p.Id, p.ArrivalTime, p.Pages.Count, p.Pages.Count - p.PageCursor, 0, p.State,
        p.FirstStartTime, p.CompletionTime, p.InputOrder);

    private static void AddGantt(IList<GanttSegment> gantt, string? processId, decimal start, decimal end, GanttSegmentKind kind)
    {
        if (gantt.Count > 0 && gantt[^1].ProcessId == processId && gantt[^1].Kind == kind && gantt[^1].End == start)
        {
            gantt[^1] = gantt[^1] with { End = end };
        }
        else
        {
            gantt.Add(new GanttSegment(processId, start, end) { Kind = kind });
        }
    }

    private static CpuSchedulingInput ToCpuInput(CpuMemoryInput input) =>
        new(Array.AsReadOnly(input.Workload.Processes.Select(p =>
                new CpuProcessInput(p.Id, p.ArrivalTime, p.Pages.Count)).ToArray()),
            input.Scheduling, input.Workload.TimeQuantum, input.Workload.ContextSwitchOverhead);

    private static VirtualMemoryInput ToMemoryInput(CpuMemoryInput input, IReadOnlyList<ulong> addresses) =>
        new(addresses, 64, 1, input.Workload.FrameCount, input.Replacement, input.Workload.TlbCapacity);

    private static SimulationError Invalid(string message) => new(SimulationErrorCode.InvalidInput, message);

    private sealed class CoupledProcess
    {
        public required string Id { get; init; }
        public required long ArrivalTime { get; init; }
        public required IReadOnlyList<ulong> Pages { get; init; }
        public required int InputOrder { get; init; }
        public long PageCursor { get; set; }
        public decimal BlockedUntil { get; set; }
        public CpuProcessState State { get; set; } = CpuProcessState.New;
        public decimal? FirstStartTime { get; set; }
        public decimal? CompletionTime { get; set; }
    }
}
