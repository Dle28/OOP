using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;

namespace OsSim.Application;

/// <summary>
/// Deterministic, seeded workload generators for all simulation modules.
/// Uses explicit seed values so every generated scenario is reproducible.
/// </summary>
public static class WorkloadGenerator
{
    public static IReadOnlyList<CpuProcessInput> GenerateCpuProcesses(
        int seed,
        int processCount = 5,
        bool includeIoBursts = false)
    {
        var rng = new Random(seed);
        var count = Math.Clamp(processCount, 2, 12);
        var arrival = 0L;
        var list = new List<CpuProcessInput>(count);

        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                arrival += rng.Next(0, 4);
            }

            var priority = rng.Next(0, 5);
            if (includeIoBursts && i % 2 == 0)
            {
                var cpu1 = rng.Next(2, 6);
                var io1 = rng.Next(2, 5);
                var cpu2 = rng.Next(1, 5);
                list.Add(new CpuProcessInput($"P{i + 1}", arrival, cpu1 + cpu2, priority)
                {
                    BurstSequence = [cpu1, io1, cpu2]
                });
            }
            else
            {
                var burst = rng.Next(2, 10);
                list.Add(new CpuProcessInput($"P{i + 1}", arrival, burst, priority));
            }
        }

        return Array.AsReadOnly(list.ToArray());
    }

    public static (IReadOnlyList<ulong> Addresses, IReadOnlyList<MemoryAccessKind> AccessKinds) GenerateVirtualMemoryTrace(
        int seed,
        int length = 18,
        int pageSize = 4,
        int totalPages = 8,
        bool useLocality = true,
        double writeProbability = 0.25)
    {
        var rng = new Random(seed);
        var safeLength = Math.Clamp(length, 4, 256);
        var safePages = Math.Max(2, totalPages);
        var addresses = new List<ulong>(safeLength);
        var kinds = new List<MemoryAccessKind>(safeLength);

        var workingSetCenter = rng.Next(0, safePages);
        var workingSetRadius = Math.Max(1, Math.Min(2, safePages / 3));

        for (var i = 0; i < safeLength; i++)
        {
            ulong vpn;
            if (useLocality)
            {
                // Shift working set roughly every 6 accesses to demonstrate locality and thrashing.
                if (i > 0 && i % 6 == 0)
                {
                    workingSetCenter = (workingSetCenter + rng.Next(1, safePages)) % safePages;
                }

                var isJump = rng.NextDouble() < 0.15;
                if (isJump)
                {
                    vpn = (ulong)rng.Next(0, safePages);
                }
                else
                {
                    var delta = rng.Next(-workingSetRadius, workingSetRadius + 1);
                    vpn = (ulong)(((workingSetCenter + delta) % safePages + safePages) % safePages);
                }
            }
            else
            {
                vpn = (ulong)rng.Next(0, safePages);
            }

            var offset = (ulong)rng.Next(0, Math.Max(1, pageSize));
            addresses.Add(vpn * (ulong)pageSize + offset);
            kinds.Add(rng.NextDouble() < writeProbability ? MemoryAccessKind.Write : MemoryAccessKind.Read);
        }

        return (Array.AsReadOnly(addresses.ToArray()), Array.AsReadOnly(kinds.ToArray()));
    }

    public static BankerInput GenerateBankerScenario(
        int seed,
        int processCount = 5,
        int resourceCount = 3,
        bool preferSafe = true)
    {
        var rng = new Random(seed);
        var pCount = Math.Clamp(processCount, 2, 10);
        var rCount = Math.Clamp(resourceCount, 1, 6);
        var resourceNames = Enumerable.Range(0, rCount).Select(i => ((char)('A' + i)).ToString()).ToArray();
        var processes = new List<BankerProcessInput>(pCount);

        for (var p = 0; p < pCount; p++)
        {
            var alloc = new int[rCount];
            var max = new int[rCount];
            for (var r = 0; r < rCount; r++)
            {
                alloc[r] = rng.Next(0, 4);
                max[r] = alloc[r] + rng.Next(0, 5);
            }

            processes.Add(new BankerProcessInput($"P{p}", Array.AsReadOnly(alloc), Array.AsReadOnly(max)));
        }

        var available = new int[rCount];
        if (preferSafe)
        {
            // Guarantee at least one runnable process and plenty of slack for a safe sequence.
            for (var r = 0; r < rCount; r++)
            {
                var firstNeed = processes[0].MaxDemand[r] - processes[0].Allocation[r];
                var avgNeed = (int)Math.Ceiling(processes.Average(p => p.MaxDemand[r] - p.Allocation[r]));
                available[r] = Math.Max(firstNeed, avgNeed) + rng.Next(0, 2);
            }
        }
        else
        {
            // Tight pool likely to produce an unsafe state.
            for (var r = 0; r < rCount; r++)
            {
                available[r] = rng.Next(0, 2);
            }
        }

        return new BankerInput(
            Array.AsReadOnly(resourceNames),
            Array.AsReadOnly(available),
            Array.AsReadOnly(processes.ToArray()));
    }

    public static CpuMemoryWorkload GenerateCpuMemoryWorkload(
        int seed,
        int processCount = 3,
        int ticksPerProcess = 6,
        int frameCount = 3,
        int quantum = 2,
        decimal overhead = 0.5m,
        int tlbCapacity = 2,
        int pageFaultPenalty = 0)
    {
        var rng = new Random(seed);
        var pCount = Math.Clamp(processCount, 2, 6);
        var tCount = Math.Clamp(ticksPerProcess, 2, 32);
        var processes = new List<ProcessWorkload>(pCount);
        var arrival = 0L;

        for (var i = 0; i < pCount; i++)
        {
            if (i > 0) arrival += rng.Next(0, 3);
            var pages = new ulong[tCount];
            var baseVpn = rng.Next(0, 4);
            for (var t = 0; t < tCount; t++)
            {
                if (t > 0 && t % 4 == 0) baseVpn = rng.Next(0, 5);
                pages[t] = (ulong)Math.Clamp(baseVpn + rng.Next(-1, 2), 0, 7);
            }

            processes.Add(new ProcessWorkload($"P{i + 1}", arrival, Array.AsReadOnly(pages)));
        }

        return new CpuMemoryWorkload(
            Array.AsReadOnly(processes.ToArray()),
            Math.Clamp(frameCount, 1, 16),
            Math.Max(1, quantum),
            Math.Max(0m, overhead))
        {
            TlbCapacity = Math.Clamp(tlbCapacity, 0, 64),
            PageFaultPenalty = Math.Clamp(pageFaultPenalty, 0, 20)
        };
    }
}
