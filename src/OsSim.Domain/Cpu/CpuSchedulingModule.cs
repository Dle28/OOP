using OsSim.Domain.Simulation;

namespace OsSim.Domain.Cpu;

public sealed class CpuSchedulingModule : ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot>
{
    private const int MaxProcessCount = 50;
    private const long MaxTotalBurst = 10_000;
    private const long MaxArrivalTime = 1_000_000;
    private const int MlfqLevelCount = 3;
    private readonly IReadOnlyDictionary<CpuAlgorithm, ICpuSchedulingPolicy> _policies;

    public CpuSchedulingModule(IEnumerable<ICpuSchedulingPolicy>? additionalPolicies = null)
    {
        var policies = new Dictionary<CpuAlgorithm, ICpuSchedulingPolicy>
        {
            [CpuAlgorithm.Fcfs] = new FcfsSchedulingPolicy(),
            [CpuAlgorithm.Sjf] = new SjfSchedulingPolicy(),
            [CpuAlgorithm.Srtf] = new SrtfSchedulingPolicy(),
            [CpuAlgorithm.Priority] = new PrioritySchedulingPolicy(preemptive: false),
            [CpuAlgorithm.PreemptivePriority] = new PrioritySchedulingPolicy(preemptive: true),
            [CpuAlgorithm.RoundRobin] = new RoundRobinSchedulingPolicy(),
            [CpuAlgorithm.Mlfq] = new MlfqSchedulingPolicy(),
            [CpuAlgorithm.AgingPriority] = new AgingPrioritySchedulingPolicy()
        };
        foreach (var policy in additionalPolicies ?? [])
        {
            policies[policy.Algorithm] = policy;
        }

        _policies = policies;
    }

    public ValidationResult Validate(CpuSchedulingInput input)
    {
        if (input is null)
        {
            return ValidationResult.From([Invalid("Thiếu dữ liệu lập lịch CPU.")]);
        }

        var errors = new List<SimulationError>();
        if (input is null)
        {
            return ValidationResult.From([Invalid("Thiếu dữ liệu lập lịch CPU.")]);
        }

        if (input.Processes is null || input.Processes.Count == 0)
        {
            errors.Add(Invalid("Cần nhập ít nhất một tiến trình."));
            return ValidationResult.From(errors);
        }

        if (input.Processes.Count > MaxProcessCount)
        {
            errors.Add(Invalid($"Tối đa {MaxProcessCount} tiến trình được hỗ trợ."));
        }

        if (!_policies.ContainsKey(input.Algorithm))
        {
            errors.Add(new SimulationError(SimulationErrorCode.InvalidInput, "Hãy chọn thuật toán lập lịch CPU được hỗ trợ."));
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBurst = 0;
        foreach (var process in input.Processes)
        {
            if (process is null)
            {
                errors.Add(Invalid("Danh sách tiến trình không được chứa phần tử rỗng."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(process.Id))
            {
                errors.Add(Invalid("Mỗi tiến trình cần có mã không rỗng."));
            }
            else if (!ids.Add(process.Id.Trim()))
            {
                errors.Add(Invalid($"Mã tiến trình '{process.Id}' bị trùng."));
            }

            if (process.ArrivalTime < 0)
            {
                errors.Add(Invalid($"Tiến trình '{process.Id}' có thời điểm đến âm."));
            }
            else if (process.ArrivalTime > MaxArrivalTime)
            {
                errors.Add(Invalid($"Thời điểm đến của '{process.Id}' không được vượt quá {MaxArrivalTime}."));
            }

            var processCpuBurst = process.BurstTime;
            if (process.BurstSequence is { Count: > 0 } sequence)
            {
                if (sequence.Count % 2 == 0)
                {
                    errors.Add(Invalid($"Chuỗi burst của '{process.Id}' phải kết thúc bằng một CPU burst (số phần tử lẻ)."));
                }

                if (sequence.Any(duration => duration <= 0))
                {
                    errors.Add(Invalid($"Mọi đoạn CPU/I/O burst của '{process.Id}' phải lớn hơn 0."));
                }
                else
                {
                    processCpuBurst = 0;
                    for (var i = 0; i < sequence.Count; i += 2)
                    {
                        processCpuBurst += sequence[i];
                    }
                }
            }
            else if (process.BurstTime <= 0)
            {
                errors.Add(Invalid($"CPU burst của '{process.Id}' phải lớn hơn 0."));
            }

            if (process.Priority < 0)
            {
                errors.Add(Invalid($"Độ ưu tiên của '{process.Id}' không được âm."));
            }

            if (processCpuBurst > 0)
            {
                totalBurst = processCpuBurst > MaxTotalBurst || totalBurst > MaxTotalBurst - processCpuBurst
                    ? MaxTotalBurst + 1
                    : totalBurst + processCpuBurst;
            }
        }

        if (totalBurst > MaxTotalBurst)
        {
            errors.Add(Invalid($"Tổng CPU burst không được vượt quá {MaxTotalBurst} đơn vị thời gian."));
        }

        if (input.Algorithm == CpuAlgorithm.RoundRobin && input.TimeQuantum <= 0)
        {
            errors.Add(Invalid("Round Robin cần quantum lớn hơn 0."));
        }

        if (input.Algorithm == CpuAlgorithm.Mlfq && (input.MlfqQuantum0 <= 0 || input.MlfqQuantum1 <= 0))
        {
            errors.Add(Invalid("MLFQ cần quantum của Q0 và Q1 lớn hơn 0."));
        }

        if ((input.Algorithm == CpuAlgorithm.AgingPriority || input.EnablePriorityAging) && input.AgingInterval <= 0)
        {
            errors.Add(Invalid("Chu kỳ Aging phải lớn hơn 0."));
        }

        if (input.ContextSwitchOverhead < 0m || input.ContextSwitchOverhead > 1_000m)
        {
            errors.Add(Invalid("Chi phí chuyển ngữ cảnh phải nằm trong khoảng 0–1.000 đơn vị thời gian."));
        }

        return ValidationResult.From(errors);
    }

    public SimulationCreationResult<CpuSimulationSnapshot> CreateSession(CpuSchedulingInput input)
    {
        var validation = Validate(input);
        if (!validation.IsValid)
        {
            return SimulationCreationResult<CpuSimulationSnapshot>.Failed(validation.Errors);
        }

        var trace = BuildTrace(input, _policies[input.Algorithm]);
        return SimulationCreationResult<CpuSimulationSnapshot>.Created(
            new TimelineSimulationSession<CpuSimulationSnapshot>(trace.Initial, trace.Frames));
    }

    private static (CpuSimulationSnapshot Initial, IReadOnlyList<SimulationFrame<CpuSimulationSnapshot>> Frames) BuildTrace(
        CpuSchedulingInput input,
        ICpuSchedulingPolicy policy)
    {
        var isMlfq = policy.Algorithm == CpuAlgorithm.Mlfq;
        var agingEnabled = policy.Algorithm == CpuAlgorithm.AgingPriority ||
                           (input.EnablePriorityAging && policy.Algorithm is CpuAlgorithm.Priority or CpuAlgorithm.PreemptivePriority);

        var states = input.Processes.Select((p, index) =>
        {
            var seq = p.BurstSequence is { Count: > 0 } bs ? bs.ToArray() : [p.BurstTime];
            var totalCpu = 0L;
            var totalIo = 0L;
            for (var i = 0; i < seq.Length; i++)
            {
                if (i % 2 == 0) totalCpu += seq[i];
                else totalIo += seq[i];
            }

            return new MutableProcess
            {
                Id = p.Id.Trim(),
                ArrivalTime = p.ArrivalTime,
                BurstTime = totalCpu,
                RemainingTime = totalCpu,
                TotalIoTime = totalIo,
                BurstSequence = seq,
                BurstIndex = 0,
                PhaseRemaining = seq[0],
                Priority = p.Priority,
                EffectivePriority = p.Priority,
                InputOrder = index,
                QueueLevel = 0
            };
        }).ToList();

        var ready = new List<MutableProcess>();
        var gantt = new List<GanttSegment>();
        var events = new List<SimulationEvent>();
        var frames = new List<SimulationFrame<CpuSimulationSnapshot>>();
        var now = 0m;
        var running = (MutableProcess?)null;
        var quantumUsed = 0L;
        var previousProcessId = (string?)null;
        var contextSwitchCount = 0;
        var contextSwitchTime = 0m;
        var initial = CreateSnapshot(now, states, ready, running, gantt, events,
            contextSwitchCount, contextSwitchTime, dispatchingProcessId: null, isMlfq, agingEnabled);

        while (states.Any(p => p.State != CpuProcessState.Terminated))
        {
            CompleteIoAndAdmit(now, states, ready, events, isMlfq);
            AdmitArrivals(now, states, ready, events, isMlfq);

            if (running is not null && policy.UsesRoundRobinQueue)
            {
                var currentQuantum = isMlfq
                    ? QuantumForMlfqLevel(running.QueueLevel, input)
                    : input.TimeQuantum;
                if (currentQuantum > 0 && quantumUsed >= currentQuantum)
                {
                    previousProcessId = running.Id;
                    running.State = CpuProcessState.Ready;
                    running.ReadyWaitTicks = 0;
                    if (isMlfq && running.QueueLevel < MlfqLevelCount - 1)
                    {
                        running.QueueLevel++;
                        events.Add(new SimulationEvent(
                            events.Count + 1, now, "QUEUE_DEMOTE",
                            $"Tiến trình {running.Id} hết quantum tại Q{running.QueueLevel - 1}, hạ xuống Q{running.QueueLevel}.",
                            running.Id));
                    }
                    else
                    {
                        events.Add(new SimulationEvent(
                            events.Count + 1, now, "QUANTUM_EXPIRED",
                            $"Tiến trình {running.Id} đã hết quantum.",
                            running.Id));
                    }

                    InsertReady(ready, running, isMlfq);
                    running = null;
                    quantumUsed = 0;
                }
            }

            if (running is not null && policy.IsPreemptive && ready.Count > 0)
            {
                var candidate = policy.SelectNext(ready.Select(ToCandidate).ToArray());
                if (policy.ShouldPreempt(ToCandidate(running), candidate))
                {
                    previousProcessId = running.Id;
                    running.State = CpuProcessState.Ready;
                    running.ReadyWaitTicks = 0;
                    InsertReady(ready, running, isMlfq);
                    events.Add(new SimulationEvent(
                        events.Count + 1, now, "PREEMPT",
                        $"Tiến trình {running.Id} bị ngắt để nhường CPU cho {candidate.Id}.",
                        running.Id));
                    running = null;
                    quantumUsed = 0;
                }
            }

            if (running is null && ready.Count == 0)
            {
                var nextEventTime = NextWakeTime(now, states);
                if (nextEventTime > now)
                {
                    var hasIoWaiters = states.Any(p => p.State == CpuProcessState.WaitingIo);
                    var elapsed = nextEventTime - now;
                    var idleStart = now;
                    if (hasIoWaiters)
                    {
                        AdvanceIoWaiters(states, elapsed);
                        AddGantt(gantt, null, idleStart, nextEventTime, GanttSegmentKind.IoWait);
                        events.Add(new SimulationEvent(
                            events.Count + 1, nextEventTime, "IO_WAIT",
                            $"CPU chờ I/O hoàn tất từ {idleStart} đến {nextEventTime}."));
                    }
                    else
                    {
                        AddGantt(gantt, null, idleStart, nextEventTime, GanttSegmentKind.Idle);
                        events.Add(new SimulationEvent(
                            events.Count + 1, nextEventTime, "CPU_IDLE",
                            $"CPU rỗi từ {idleStart} đến {nextEventTime}."));
                    }

                    now = nextEventTime;
                    previousProcessId = null;
                    frames.Add(new SimulationFrame<CpuSimulationSnapshot>(
                        CreateSnapshot(now, states, ready, running, gantt, events,
                            contextSwitchCount, contextSwitchTime, dispatchingProcessId: null, isMlfq, agingEnabled),
                        events[^1]));
                }

                CompleteIoAndAdmit(now, states, ready, events, isMlfq);
                AdmitArrivals(now, states, ready, events, isMlfq);
            }

            if (running is null)
            {
                if (ready.Count == 0)
                {
                    continue;
                }

                var selectedCandidate = policy.SelectNext(ready.Select(ToCandidate).ToArray());
                var selected = ready.Single(p => p.Id == selectedCandidate.Id);
                ready.Remove(selected);

                if (previousProcessId is not null && !StringComparer.Ordinal.Equals(previousProcessId, selected.Id))
                {
                    contextSwitchCount++;
                    if (input.ContextSwitchOverhead > 0m)
                    {
                        selected.State = CpuProcessState.ContextSwitching;
                        var switchStart = now;
                        now += input.ContextSwitchOverhead;
                        contextSwitchTime += input.ContextSwitchOverhead;
                        AdvanceIoWaiters(states, input.ContextSwitchOverhead);
                        AddGantt(gantt, null, switchStart, now, GanttSegmentKind.ContextSwitch);
                        var switchEvent = new SimulationEvent(
                            events.Count + 1,
                            now,
                            "CONTEXT_SWITCH",
                            $"Chuyển ngữ cảnh từ {previousProcessId} sang {selected.Id} trong khoảng [{switchStart}, {now}).",
                            selected.Id);
                        events.Add(switchEvent);

                        CompleteIoAndAdmit(now, states, ready, events, isMlfq);
                        AdmitArrivals(now, states, ready, events, isMlfq);
                        frames.Add(new SimulationFrame<CpuSimulationSnapshot>(
                            CreateSnapshot(now, states, ready, running, gantt, events,
                                contextSwitchCount, contextSwitchTime, selected.Id, isMlfq, agingEnabled),
                            switchEvent));
                    }
                    else
                    {
                        events.Add(new SimulationEvent(
                            events.Count + 1,
                            now,
                            "CONTEXT_SWITCH",
                            $"Chuyển ngữ cảnh từ {previousProcessId} sang {selected.Id}; chi phí bằng 0.",
                            selected.Id));
                    }
                }

                running = selected;
                running.State = CpuProcessState.Running;
                running.ReadyWaitTicks = 0;
                if (running.FirstStartTime is null)
                {
                    running.FirstStartTime = now;
                }

                events.Add(new SimulationEvent(
                    events.Count + 1, now, "DISPATCH",
                    isMlfq
                        ? $"Tiến trình {running.Id} (Q{running.QueueLevel}) được cấp CPU."
                        : $"Tiến trình {running.Id} được cấp CPU.",
                    running.Id));
            }

            var start = now;
            var tick = new CpuExecutionTick(running.Id, running.BurstTime - running.RemainingTime, start);
            running.RemainingTime--;
            running.PhaseRemaining--;
            now += 1m;
            quantumUsed++;
            AddGantt(gantt, running.Id, start, now, GanttSegmentKind.Execution);

            // Advance waiting I/O bursts in parallel with CPU execution.
            AdvanceIoWaiters(states, 1m);

            // Apply priority aging to processes waiting in ready queue.
            if (agingEnabled && input.AgingInterval > 0)
            {
                foreach (var waiter in ready)
                {
                    waiter.ReadyWaitTicks += 1m;
                    if (waiter.EffectivePriority > 0 && waiter.ReadyWaitTicks >= input.AgingInterval)
                    {
                        waiter.ReadyWaitTicks = 0m;
                        waiter.EffectivePriority--;
                        events.Add(new SimulationEvent(
                            events.Count + 1, now, "AGING_BOOST",
                            $"Aging tăng ưu tiên của {waiter.Id} lên mức {waiter.EffectivePriority}.",
                            waiter.Id));
                    }
                }
            }

            if (running.PhaseRemaining == 0)
            {
                previousProcessId = running.Id;
                quantumUsed = 0;
                if (running.BurstIndex + 1 < running.BurstSequence.Length)
                {
                    // Enter I/O burst phase.
                    running.BurstIndex++;
                    running.PhaseRemaining = running.BurstSequence[running.BurstIndex];
                    running.IoRemainingDecimal = running.PhaseRemaining;
                    running.State = CpuProcessState.WaitingIo;
                    events.Add(new SimulationEvent(
                        events.Count + 1, now, "IO_REQUEST",
                        $"Tiến trình {running.Id} chuyển sang chờ I/O ({running.PhaseRemaining} đơn vị).",
                        running.Id));
                    running = null;
                }
                else
                {
                    running.State = CpuProcessState.Terminated;
                    running.CompletionTime = now;
                    events.Add(new SimulationEvent(
                        events.Count + 1, now, "COMPLETED",
                        $"Tiến trình {running.Id} hoàn thành tại thời điểm {now}.",
                        running.Id));
                    running = null;
                }
            }
            else
            {
                events.Add(new SimulationEvent(
                    events.Count + 1, start, "CPU_TICK",
                    $"CPU chạy tiến trình {running.Id} trong khoảng [{start}, {now}).",
                    running.Id));
            }

            var eventForFrame = events[^1];
            frames.Add(new SimulationFrame<CpuSimulationSnapshot>(
                CreateSnapshot(now, states, ready, running, gantt, events,
                    contextSwitchCount, contextSwitchTime, dispatchingProcessId: null, isMlfq, agingEnabled) with { ExecutionTick = tick },
                eventForFrame));
        }

        // Compact all slices onto one read-only backing list (O(N) memory instead of O(N^2)).
        var sharedEvents = Array.AsReadOnly(events.ToArray());
        var compactInitial = initial with { Events = EventLogSlice.Empty };
        var compactFrames = frames.Select(frame =>
            new SimulationFrame<CpuSimulationSnapshot>(
                frame.Snapshot with { Events = new EventLogSlice(sharedEvents, frame.Snapshot.Events.Count) },
                frame.Event)).ToArray();

        return (compactInitial, Array.AsReadOnly(compactFrames));
    }

    private static long QuantumForMlfqLevel(int level, CpuSchedulingInput input) => level switch
    {
        0 => input.MlfqQuantum0,
        1 => input.MlfqQuantum1,
        _ => 0 // Q2 is FCFS (run to completion or preemption).
    };

    private static void InsertReady(List<MutableProcess> ready, MutableProcess process, bool isMlfq)
    {
        if (!isMlfq)
        {
            ready.Add(process);
            return;
        }

        var insertAt = ready.FindIndex(p => p.QueueLevel > process.QueueLevel);
        if (insertAt < 0) ready.Add(process);
        else ready.Insert(insertAt, process);
    }

    private static decimal NextWakeTime(decimal now, IReadOnlyList<MutableProcess> states)
    {
        var next = decimal.MaxValue;
        foreach (var process in states)
        {
            if (process.State == CpuProcessState.New && process.ArrivalTime < next)
            {
                next = process.ArrivalTime;
            }
            else if (process.State == CpuProcessState.WaitingIo && now + process.IoRemainingDecimal < next)
            {
                next = now + process.IoRemainingDecimal;
            }
        }

        return next;
    }

    private static void AdvanceIoWaiters(IReadOnlyList<MutableProcess> states, decimal elapsed)
    {
        if (elapsed <= 0m) return;
        foreach (var process in states)
        {
            if (process.State == CpuProcessState.WaitingIo)
            {
                process.IoRemainingDecimal = Math.Max(0m, process.IoRemainingDecimal - elapsed);
                process.PhaseRemaining = (long)Math.Ceiling(process.IoRemainingDecimal);
            }
        }
    }

    private static void CompleteIoAndAdmit(
        decimal now,
        IReadOnlyList<MutableProcess> states,
        List<MutableProcess> ready,
        ICollection<SimulationEvent> events,
        bool isMlfq)
    {
        foreach (var process in states
                     .Where(p => p.State == CpuProcessState.WaitingIo && p.IoRemainingDecimal <= 0m)
                     .OrderBy(p => p.InputOrder))
        {
            process.BurstIndex++;
            process.PhaseRemaining = process.BurstSequence[process.BurstIndex];
            process.State = CpuProcessState.Ready;
            process.ReadyWaitTicks = 0m;
            if (isMlfq)
            {
                // Returning from I/O rewards interactive processes back to Q0.
                process.QueueLevel = 0;
            }

            InsertReady(ready, process, isMlfq);
            events.Add(new SimulationEvent(
                events.Count + 1, now, "IO_COMPLETE",
                $"Tiến trình {process.Id} hoàn tất I/O và quay lại hàng đợi Ready.",
                process.Id));
        }
    }

    private static void AdmitArrivals(
        decimal now,
        IReadOnlyList<MutableProcess> states,
        List<MutableProcess> ready,
        ICollection<SimulationEvent> events,
        bool isMlfq)
    {
        foreach (var process in states
                     .Where(p => p.State == CpuProcessState.New && p.ArrivalTime <= now)
                     .OrderBy(p => p.ArrivalTime)
                     .ThenBy(p => p.InputOrder))
        {
            process.State = CpuProcessState.Ready;
            process.ReadyWaitTicks = 0m;
            process.QueueLevel = 0;
            InsertReady(ready, process, isMlfq);
            events.Add(new SimulationEvent(
                events.Count + 1,
                process.ArrivalTime,
                "ARRIVAL",
                $"Tiến trình {process.Id} đến tại {process.ArrivalTime} và vào hàng đợi sẵn sàng.",
                process.Id));
        }
    }

    private static CpuProcessCandidate ToCandidate(MutableProcess process) => new(
        process.Id, process.ArrivalTime, process.BurstTime, process.RemainingTime, process.Priority, process.InputOrder)
    {
        QueueLevel = process.QueueLevel,
        EffectivePriority = process.EffectivePriority
    };

    private static CpuSimulationSnapshot CreateSnapshot(
        decimal now,
        IReadOnlyList<MutableProcess> processes,
        IReadOnlyList<MutableProcess> ready,
        MutableProcess? running,
        IReadOnlyList<GanttSegment> gantt,
        IReadOnlyList<SimulationEvent> events,
        int contextSwitchCount,
        decimal contextSwitchTime,
        string? dispatchingProcessId,
        bool isMlfq,
        bool agingEnabled)
    {
        var snapshots = processes.Select(p => new CpuProcessSnapshot(
            p.Id, p.ArrivalTime, p.BurstTime, p.RemainingTime, p.Priority, p.State,
            p.FirstStartTime, p.CompletionTime, p.InputOrder)
        {
            QueueLevel = isMlfq ? p.QueueLevel : null,
            EffectivePriority = agingEnabled ? p.EffectivePriority : null,
            RemainingIoTime = p.State == CpuProcessState.WaitingIo ? p.PhaseRemaining : 0L,
            TotalIoTime = p.TotalIoTime
        }).ToArray();
        var completed = processes.All(p => p.State == CpuProcessState.Terminated);
        var metrics = completed
            ? CalculateMetrics(processes, gantt, contextSwitchCount, contextSwitchTime)
            : null;
        // Store event count via temporary slice; BuildTrace compacts onto one immutable array at the end.
        return new CpuSimulationSnapshot(
            now,
            Array.AsReadOnly(snapshots),
            Array.AsReadOnly(ready.Select(p => p.Id).ToArray()),
            running?.Id,
            Array.AsReadOnly(gantt.ToArray()),
            new EventLogSlice(Array.Empty<SimulationEvent>(), 0),
            completed,
            metrics,
            contextSwitchCount,
            contextSwitchTime,
            dispatchingProcessId)
        {
            Events = new CountPlaceholderEvents(events.Count)
        };
    }

    private static CpuMetrics CalculateMetrics(
        IReadOnlyList<MutableProcess> processes,
        IReadOnlyList<GanttSegment> gantt,
        int contextSwitchCount,
        decimal contextSwitchTime)
    {
        var values = processes.Select(p => new CpuProcessMetrics(
            p.Id,
            p.CompletionTime!.Value,
            p.CompletionTime.Value - p.ArrivalTime,
            Math.Max(0m, p.CompletionTime.Value - p.ArrivalTime - p.BurstTime - p.TotalIoTime),
            p.FirstStartTime!.Value - p.ArrivalTime)).ToArray();
        var elapsed = gantt.Count == 0 ? 0 : gantt.Max(s => s.End) - gantt.Min(s => s.Start);
        var busy = gantt.Where(s => !s.IsIdle && !s.IsIoWait).Sum(s => s.Duration);
        return new CpuMetrics(
            Array.AsReadOnly(values),
            values.Average(m => (double)m.TurnaroundTime),
            values.Average(m => (double)m.WaitingTime),
            values.Average(m => (double)m.ResponseTime),
            elapsed == 0m ? 0 : (double)(busy * 100m / elapsed),
            contextSwitchCount,
            contextSwitchTime);
    }

    private static void AddGantt(
        IList<GanttSegment> gantt,
        string? processId,
        decimal start,
        decimal end,
        GanttSegmentKind kind)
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

    private static SimulationError Invalid(string message) => new(SimulationErrorCode.InvalidInput, message);

    private sealed class CountPlaceholderEvents(int count) : IReadOnlyList<SimulationEvent>
    {
        public int Count => count;
        public SimulationEvent this[int index] => throw new NotSupportedException();
        public IEnumerator<SimulationEvent> GetEnumerator() => Enumerable.Empty<SimulationEvent>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class MutableProcess
    {
        public required string Id { get; init; }
        public required long ArrivalTime { get; init; }
        public required long BurstTime { get; init; }
        public required long RemainingTime { get; set; }
        public required long TotalIoTime { get; init; }
        public required long[] BurstSequence { get; init; }
        public int BurstIndex { get; set; }
        public long PhaseRemaining { get; set; }
        public decimal IoRemainingDecimal { get; set; }
        public required int Priority { get; init; }
        public required int EffectivePriority { get; set; }
        public int QueueLevel { get; set; }
        public decimal ReadyWaitTicks { get; set; }
        public required int InputOrder { get; init; }
        public CpuProcessState State { get; set; } = CpuProcessState.New;
        public decimal? FirstStartTime { get; set; }
        public decimal? CompletionTime { get; set; }
    }
}
