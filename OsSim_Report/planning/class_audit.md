# Kiểm toán lớp, interface và quan hệ UML (Chương 3)

**Nguồn đối chiếu:** `/home/haivx/Desktop/20261/programming_to_objects/big_assignment/OOP/src/` (nhánh `main`, HEAD `0ee686998df8d80f0fa61994136a1e7a9b065f01`; working tree có chỉnh sửa đồng bộ giao diện WPF/Avalonia — **không** thay đổi `OsSim.Domain` hay `OsSim.Application`).

## Kiểm toán quan hệ UML (Source → Target)

| Source | Target | UML Relation | Code evidence | Kết luận |
|---|---|---|---|---|
| `DefaultSimulationModuleFactory` | `ISimulationModuleFactory` | Realization | `public sealed class DefaultSimulationModuleFactory : ISimulationModuleFactory` (`DefaultSimulationModuleFactory.cs:12`) | Đã xác minh |
| `SimulationCatalog` | `ISimulationModuleFactory` | Dependency | Constructor `SimulationCatalog(ISimulationModuleFactory)` (`SimulationCatalog.cs:22`) | Đã xác minh |
| `TimelineSimulationSession<T>` | `ISimulationSession<T>` | Realization | `: ISimulationSession<TSnapshot>` (`TimelineSimulationSession.cs:3`) | Đã xác minh |
| `ReplayableSimulationSession<T>` | `ISimulationSession<T>` | Realization | `: ISimulationSession<TSnapshot>` (`ReplayableSimulationSession.cs:10`) | Đã xác minh |
| `ReplayableSimulationSession<T>` | `SimulationTransition<T>` | Composition | `private readonly List<SimulationTransition<TSnapshot>> _history = [];` — tạo nội bộ, không lộ ra ngoài, xóa trên `Reset()` và cắt nhánh khi chạy từ quá khứ (`ReplayableSimulationSession.cs:18,67,107`) | Đã xác minh |
| `TimelineSimulationSession<T>` | `SimulationFrame<T>` | Dependency / ref | Field `IReadOnlyList<SimulationFrame<TSnapshot>> _frames` truyền từ ngoài, không defensive copy (`TimelineSimulationSession.cs:7`) | Không gán composition |
| `PlaybackController<T>` | `ISimulationSession<T>` | Association (0..1) | Field `private ISimulationSession<TSnapshot>? _session;` (`OsSim.Wpf/Playback/PlaybackController.cs:12` & bản Avalonia tương đương) | Đã xác minh |
| `CpuSchedulingPolicy` (abstract) | `ICpuSchedulingPolicy` | Realization | `public abstract class CpuSchedulingPolicy : ICpuSchedulingPolicy` (`CpuSchedulingPolicies.cs:3`) | Đã xác minh |
| 7 lớp policy CPU cụ thể | `CpuSchedulingPolicy` | Generalization | `: CpuSchedulingPolicy` (`CpuSchedulingPolicies.cs:26,34,42,53,65,76,88`) | Đã xác minh |
| `CpuSchedulingModule` | `ICpuSchedulingPolicy` | Association | `IReadOnlyDictionary<CpuAlgorithm, ICpuSchedulingPolicy> _policies;` (`CpuSchedulingModule.cs:11`) | Đã xác minh |
| 5 lớp policy thay trang cụ thể | `IPageReplacementPolicy` | Realization | `: IPageReplacementPolicy` (`PageReplacementPolicies.cs:3,14,25,60,98`) | Đã xác minh |
| `VirtualMemoryModule` | `IPageReplacementPolicy` | Association | `IReadOnlyDictionary<PageReplacementAlgorithm, IPageReplacementPolicy> _policies;` (`VirtualMemoryModule.cs:10`) | Đã xác minh |
| `IBankerModule` | `ISimulationModule<BankerInput, BankerSnapshot>` | Generalization | `public interface IBankerModule : ISimulationModule<BankerInput, BankerSnapshot>` (`IBankerModule.cs:5`) | Đã xác minh |
| `BankerModule` | `IBankerModule` | Realization | `public sealed class BankerModule : IBankerModule` (`BankerModule.cs:5`) | Đã xác minh |
| `CpuMemoryModule` | `ISimulationModule` (CPU, VM) | Association / DIP | Primary constructor nhận 2 `ISimulationModule` (`CpuMemoryModule.cs:8-9`) | Đã xác minh |
| `CpuMemoryModule` | `CpuPageTraceAdapter` | Dependency | `var adapter = new CpuPageTraceAdapter();` chỉ dùng trong nhánh `PageFaultPenalty == 0` (`CpuMemoryModule.cs:79`) | Đã xác minh |
| `CpuMemoryStudy` | `ISimulationModule<CpuMemoryInput, CpuMemorySnapshot>` | Association | Primary constructor `CpuMemoryStudy(ISimulationModule<CpuMemoryInput, CpuMemorySnapshot> module)` (`CpuMemoryStudy.cs:41`) | Đã xác minh |

## Bảng đối chiếu ngược với sơ đồ Chương 3

| Lớp / Interface | File C# | Sơ đồ | Quan hệ đã kiểm tra | Trạng thái |
|---|---|---|---|---|
| `ISimulationModule<TInput, TSnapshot>` | `OsSim.Domain/Simulation/SimulationContracts.cs` | 3.6, 3.7 | Base của `IBankerModule`; hiện thực bởi 5 module | Đã xác minh |
| `ISimulationSession<TSnapshot>` | `OsSim.Domain/Simulation/SimulationContracts.cs` | 3.6, 3.7 | Hiện thực bởi `TimelineSimulationSession<T>`, `ReplayableSimulationSession<T>`; association từ `PlaybackController<T>` | Đã xác minh |
| `TimelineSimulationSession<TSnapshot>` | `OsSim.Domain/Simulation/TimelineSimulationSession.cs` | 3.6, 3.7 | Realization `ISimulationSession<T>`; giữ `IReadOnlyList<SimulationFrame<T>>` (không defensive copy) | Đã xác minh |
| `ReplayableSimulationSession<TSnapshot>` | `OsSim.Domain/Simulation/ReplayableSimulationSession.cs` | 3.6, 3.7 | Realization `ISimulationSession<T>`; **composition** với `List<SimulationTransition<T>>` (khởi tạo và hủy theo phiên) | Đã xác minh |
| `SimulationTransition<TSnapshot>` | `OsSim.Domain/Simulation/ReplayableSimulationSession.cs` | 3.6, 3.7 | Record chứa `(Succeeded, Snapshot, Event, Error)` | Đã xác minh |
| `SimulationFrame<TSnapshot>` | `OsSim.Domain/Simulation/SimulationContracts.cs` | 3.7 | Record chứa `(Snapshot, Event)` | Đã xác minh |
| `PlaybackController<TSnapshot>` | `OsSim.Wpf/Playback/PlaybackController.cs` (và bản tương đương ở `OsSim.Avalonia/Playback/`) | 3.6, 3.7 | Tham chiếu `ISimulationSession<T>?`; phát `event Action? SnapshotUpdated` | Đã xác minh |
| `CpuSchedulingModule` | `OsSim.Domain/Cpu/CpuSchedulingModule.cs` | 3.6, 3.8, 3.10 | Realization `ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot>`; dictionary 8 khóa `CpuAlgorithm` → `ICpuSchedulingPolicy` | Đã xác minh |
| `ICpuSchedulingPolicy` | `OsSim.Domain/Cpu/ICpuSchedulingPolicy.cs` | 3.6, 3.8 | 3 thuộc tính (`Algorithm`, `IsPreemptive`, `UsesRoundRobinQueue`), 2 phương thức (`SelectNext`, `ShouldPreempt`) | Đã xác minh |
| `CpuSchedulingPolicy` (abstract) | `OsSim.Domain/Cpu/CpuSchedulingPolicies.cs` | 3.6, 3.8 | Realization `ICpuSchedulingPolicy`; abstract `SelectNext`, virtual `ShouldPreempt` (mặc định `false`), protected static `First(...)` | Đã xác minh |
| `FcfsSchedulingPolicy`, `SjfSchedulingPolicy`, `SrtfSchedulingPolicy`, `PrioritySchedulingPolicy`, `AgingPrioritySchedulingPolicy`, `RoundRobinSchedulingPolicy`, `MlfqSchedulingPolicy` | `OsSim.Domain/Cpu/CpuSchedulingPolicies.cs` | 3.8 (2 lớp đại diện ở 3.6) | Generalization từ `CpuSchedulingPolicy`; 7 lớp cụ thể đáp ứng 8 giá trị `CpuAlgorithm` (`PrioritySchedulingPolicy(bool preemptive)`) | Đã xác minh |
| `VirtualMemoryModule` | `OsSim.Domain/Memory/VirtualMemoryModule.cs` | 3.6, 3.8, 3.10 | Realization `ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot>`; dictionary 5 `IPageReplacementPolicy` | Đã xác minh |
| `IPageReplacementPolicy` | `OsSim.Domain/Memory/IPageReplacementPolicy.cs` | 3.6, 3.8 | Thuộc tính `Algorithm`; phương thức `SelectVictim(...)` trả `PageReplacementDecision` | Đã xác minh |
| `FifoPageReplacementPolicy`, `LruPageReplacementPolicy`, `OptimalPageReplacementPolicy`, `ClockPageReplacementPolicy`, `EnhancedClockPageReplacementPolicy` | `OsSim.Domain/Memory/PageReplacementPolicies.cs` | 3.8 (FIFO ở 3.6) | Realization `IPageReplacementPolicy` | Đã xác minh |
| `SynchronizationModule` | `OsSim.Domain/Synchronization/SynchronizationModule.cs` | 3.6, 3.9 | Realization `ISimulationModule<SynchronizationInput, SynchronizationSnapshot>`; hỗ trợ 4 kịch bản (`ProducerConsumer`, `DiningPhilosophers`, `ReadersWriters`, `SleepingBarber`) | Đã xác minh |
| `IBankerModule` | `OsSim.Domain/ResourceAllocation/IBankerModule.cs` | 3.6, 3.9 | Generalization từ `ISimulationModule<BankerInput, BankerSnapshot>`; thêm `TestRequest(...)` | Đã xác minh |
| `BankerModule` | `OsSim.Domain/ResourceAllocation/BankerModule.cs` | 3.6, 3.9 | Realization `IBankerModule` | Đã xác minh |
| `CpuMemoryModule` | `OsSim.Domain/CpuMemory/CpuMemoryModule.cs` | 3.6, 3.10 | Realization `ISimulationModule<CpuMemoryInput, CpuMemorySnapshot>`; primary constructor nhận `ISimulationModule` cho CPU & Memory; gọi `CpuPageTraceAdapter` khi `PageFaultPenalty == 0` | Đã xác minh |
| `CpuPageTraceAdapter` (`internal sealed`) | `OsSim.Domain/CpuMemory/CpuPageTraceAdapter.cs` | 3.6, 3.10 | Không hiện thực Target interface riêng (không kết luận GoF Adapter); `Translate(...)` và `Decode(...)` | Đã xác minh |
| `CpuMemoryStudy` | `OsSim.Application/CpuMemoryStudy.cs` | 3.6, 3.10 | Nhận `ISimulationModule<CpuMemoryInput, CpuMemorySnapshot>`; `Compare(...)`, `Benchmark(...)` | Đã xác minh |
| `ISimulationModuleFactory` / `DefaultSimulationModuleFactory` | `OsSim.Application/ISimulationModuleFactory.cs`, `DefaultSimulationModuleFactory.cs` | 3.6 | Chỉ có 1 concrete factory mặc định; tạo 4 module Domain | Đã xác minh |
| `SimulationCatalog` | `OsSim.Application/SimulationCatalog.cs` | 3.6 | Constructor nhận `ISimulationModuleFactory` hoặc các module trực tiếp; điều phối tạo phiên cho 5 phân hệ và `TestBankerRequest` | Đã xác minh |

## Sai lệch cũ đã phát hiện và sửa
- Báo cáo cũ từng ghi tên file `CpuSchedulingPolicy.cs` — thực tế là `CpuSchedulingPolicies.cs`.
- `CpuPageTraceAdapter` có access modifier là `internal sealed class`, không có Target interface → chỉ ghi nhận là **lớp chuyển đổi dữ liệu nội bộ (ứng viên cầu nối)**, không kết luận là GoF Adapter.
- `OsSim.Avalonia.csproj` tham chiếu cả `OsSim.Application` và `OsSim.Domain`; `OsSim.Wpf.csproj` chỉ tham chiếu `OsSim.Application`.
- Đã kiểm tra `DefaultSimulationModuleFactory` là concrete factory duy nhất → ghi nhận rõ giới hạn khi đối chiếu Abstract Factory GoF.
