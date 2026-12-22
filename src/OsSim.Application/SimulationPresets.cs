using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

public sealed record CpuPreset(string Key, string Label, string Description, CpuSchedulingInput Input);
public sealed record SynchronizationPreset(string Key, string Label, string Description, SynchronizationInput Input);
public sealed record BankerPreset(string Key, string Label, string Description, BankerInput Input);
public sealed record VirtualMemoryPreset(string Key, string Label, string Description, VirtualMemoryInput Input);

/// <summary>
/// Curated educational presets shared across all simulation modules.
/// </summary>
public static class SimulationPresets
{
    public static IReadOnlyList<CpuPreset> Cpu { get; } =
    [
        new("basic", "Cơ bản", "Ba tiến trình cơ bản với FCFS và overhead 0.5",
            new CpuSchedulingInput(
                [new("P1", 0, 7, 2), new("P2", 2, 4, 1), new("P3", 4, 1, 0)],
                CpuAlgorithm.Fcfs, TimeQuantum: 2, ContextSwitchOverhead: 0.5m)),
        new("idle", "CPU rỗi", "Khoảng trống giữa hai tiến trình làm giảm utilization",
            new CpuSchedulingInput(
                [new("P1", 0, 3, 1), new("P2", 7, 2, 0)],
                CpuAlgorithm.Fcfs, TimeQuantum: 2, ContextSwitchOverhead: 0.5m)),
        new("round-robin", "Round Robin", "Chia lát thời gian đều q = 2",
            new CpuSchedulingInput(
                [new("P1", 0, 5, 1), new("P2", 0, 3, 2), new("P3", 1, 4, 0)],
                CpuAlgorithm.RoundRobin, TimeQuantum: 2, ContextSwitchOverhead: 0.5m)),
        new("io-burst", "CPU + I/O Burst", "Minh họa tiến trình xen kẽ CPU và chờ I/O",
            new CpuSchedulingInput(
                [
                    new("P1", 0, 5, 1) { BurstSequence = [2, 3, 3] },
                    new("P2", 1, 4, 2) { BurstSequence = [2, 2, 2] },
                    new("P3", 2, 3, 0)
                ],
                CpuAlgorithm.Srtf, TimeQuantum: 2, ContextSwitchOverhead: 0m)),
        new("mlfq", "MLFQ 3 hàng", "Hạ mức ưu tiên khi tiến trình CPU-bound hết quantum",
            new CpuSchedulingInput(
                [new("P1", 0, 9, 1), new("P2", 1, 3, 0), new("P3", 3, 4, 2)],
                CpuAlgorithm.Mlfq, TimeQuantum: 2, ContextSwitchOverhead: 0.25m)
            { MlfqQuantum0 = 2, MlfqQuantum1 = 4 }),
        new("aging", "Priority Aging", "Ngăn đói tài nguyên bằng tăng ưu tiên dần",
            new CpuSchedulingInput(
                [new("P1", 0, 6, 4), new("P2", 1, 3, 1), new("P3", 2, 3, 1), new("P4", 4, 2, 0)],
                CpuAlgorithm.AgingPriority, TimeQuantum: 2, ContextSwitchOverhead: 0m)
            { AgingInterval = 3 })
    ];

    public static IReadOnlyList<SynchronizationPreset> Synchronization { get; } =
    [
        new("pc", "Sản xuất – Tiêu thụ", "Buffer hữu hạn 3 ô với semaphore empty/full và mutex",
            new SynchronizationInput(SynchronizationScenario.ProducerConsumer, 3, 1, 1, 3, 3)),
        new("dining-deadlock", "Triết gia (Deadlock)", "Mọi triết gia đều lấy đũa trái trước → dễ kẹt vòng chờ",
            new SynchronizationInput(SynchronizationScenario.DiningPhilosophers, PhilosopherCount: 5, MealsPerPhilosopher: 1, DiningMode: DiningPhilosophersMode.NaiveLeftFirst)),
        new("dining-safe", "Triết gia (An toàn)", "Sắp thứ tự lấy đũa để phá chu trình chờ, tránh deadlock",
            new SynchronizationInput(SynchronizationScenario.DiningPhilosophers, PhilosopherCount: 5, MealsPerPhilosopher: 2, DiningMode: DiningPhilosophersMode.ResourceOrdering)),
        new("rw", "Đọc – Ghi chung", "Nhiều người đọc đồng thời, người ghi chiếm quyền độc lập",
            new SynchronizationInput(SynchronizationScenario.ReadersWriters)
            { ReaderCount = 2, WriterCount = 2, OperationsPerReader = 2, OperationsPerWriter = 1 }),
        new("barber", "Thợ cắt tóc ngủ quên", "Thợ cắt ngủ khi vắng khách, khách đợi trên ghế chờ hữu hạn",
            new SynchronizationInput(SynchronizationScenario.SleepingBarber)
            { CustomerCount = 5, WaitingChairs = 2 })
    ];

    public static IReadOnlyList<BankerPreset> Banker { get; } =
    [
        new("safe", "Trạng thái an toàn", "Ví dụ chuẩn Silberschatz có safe sequence",
            new BankerInput(
                ["A", "B", "C", "D"],
                [1, 5, 2, 0],
                [
                    new("P0", [0, 0, 1, 2], [0, 0, 1, 2]),
                    new("P1", [1, 0, 0, 0], [1, 7, 5, 0]),
                    new("P2", [1, 3, 5, 4], [2, 3, 5, 6]),
                    new("P3", [0, 6, 3, 2], [0, 6, 5, 2]),
                    new("P4", [0, 0, 1, 4], [0, 6, 5, 6])
                ])),
        new("unsafe", "Trạng thái Unsafe", "Không đủ Available để hoàn tất bất kỳ tiến trình nào",
            new BankerInput(
                ["A", "B", "C"],
                [0, 1, 0],
                [
                    new("P0", [1, 0, 2], [3, 2, 4]),
                    new("P1", [2, 1, 1], [4, 3, 2]),
                    new("P2", [1, 1, 0], [3, 2, 3])
                ])),
        new("tight", "Tài nguyên sát biên", "3 tiến trình dễ kiểm tra bằng request test",
            new BankerInput(
                ["A", "B", "C"],
                [2, 1, 1],
                [
                    new("P0", [0, 1, 0], [2, 2, 1]),
                    new("P1", [2, 0, 1], [3, 1, 2]),
                    new("P2", [1, 1, 0], [2, 2, 1])
                ]))
    ];

    public static IReadOnlyList<VirtualMemoryPreset> VirtualMemory { get; } =
    [
        new("classic", "Cổ điển (Belady)", "Chuỗi 7,0,1,2,0,3,0,4,2,3,0,3,2 với 3 frame",
            new VirtualMemoryInput([7, 0, 1, 2, 0, 3, 0, 4, 2, 3, 0, 3, 2], 8, 1, 3, PageReplacementAlgorithm.Fifo, TlbCapacity: 2)),
        new("tlb", "Thân thiện TLB", "Truy cập lặp lại cùng tập trang để thấy TLB Hit",
            new VirtualMemoryInput([0, 4, 0, 8, 12, 4, 16, 0, 4, 8, 0, 4], 16, 4, 4, PageReplacementAlgorithm.Lru, TlbCapacity: 2)),
        new("thrashing", "Thrashing", "Working set lớn hơn số frame gây lỗi trang liên tục",
            new VirtualMemoryInput([0, 1, 2, 3, 4, 0, 1, 2, 3, 4, 0, 1, 2, 3, 4], 8, 1, 3, PageReplacementAlgorithm.Lru, TlbCapacity: 2)),
        new("enhanced-clock", "Enhanced Clock (R,M)", "Trang sạch/bẩn xen kẽ minh họa ghi đĩa khi thay trang",
            new VirtualMemoryInput([0, 4, 8, 12, 0, 16, 4, 20, 8, 24], 16, 4, 3, PageReplacementAlgorithm.EnhancedClock, TlbCapacity: 2)
            {
                AccessKinds =
                [
                    MemoryAccessKind.Write, MemoryAccessKind.Read, MemoryAccessKind.Write,
                    MemoryAccessKind.Read, MemoryAccessKind.Read, MemoryAccessKind.Read,
                    MemoryAccessKind.Write, MemoryAccessKind.Read, MemoryAccessKind.Read,
                    MemoryAccessKind.Write
                ]
            })
    ];
}
