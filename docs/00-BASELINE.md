# OS Simulation Studio — Baseline v1.4

>Tài liệu này là nguồn chuẩn duy nhất về phạm vi, kiến trúc, quy tắc nghiệp vụ, hợp đồng và quyền sở hữu class/API. Đọc file này trước khi sửa mã. Tài liệu và UML phải được cập nhật trong cùng thay đổi với mã làm thay đổi hợp đồng hoặc hành vi.

## Cập nhật v1.4 (Nâng cấp Domain, Application & Tái thiết kế UI-UX)

| Khu vực | API / Thành phần mới (Implemented) | Mô tả |
|---|---|---|
| `Domain/Simulation` | `EventLogSlice` | Slice chỉ đọc trỏ chung vào mảng `SimulationEvent[]` bất biến của trace; giảm bộ nhớ lịch sử event từ $O(N^2)$ xuống $O(N)$ cho CPU, Memory và Banker. |
| `Domain/Cpu` | `CpuAlgorithm.Mlfq`, `CpuAlgorithm.AgingPriority`, `MlfqSchedulingPolicy`, `AgingPrioritySchedulingPolicy`, `CpuProcessInput.BurstSequence`, `CpuProcessState.WaitingIo`, `GanttSegmentKind.IoWait` | Bổ sung MLFQ 3 hàng đợi (Q0/Q1/Q2), Priority Aging chống starvation và mô hình xen kẽ CPU–I/O burst. |
| `Domain/Synchronization` | `SynchronizationScenario.ReadersWriters`, `SynchronizationScenario.SleepingBarber` | Bổ sung 2 kịch bản kinh điển (Readers–Writers và Sleeping Barber) giữ nguyên WaitForGraph và FIFO wake-up. |
| `Domain/Memory` | `PageReplacementAlgorithm.EnhancedClock`, `EnhancedClockPageReplacementPolicy`, `MemoryAccessKind`, `Dirty`, `DirtyEvictions`, `CleanEvictions` | Bổ sung cờ Read/Write (R/W), Dirty Bit (M), Enhanced Clock (R, M) và phân biệt thay trang bẩn/sạch. |
| `Domain/CpuMemory` | `CpuMemoryWorkload.TlbCapacity`, `CpuMemoryWorkload.PageFaultPenalty`, `CpuMemorySnapshot.TotalFaultPenaltyTicks` | Cho phép bật TLB và trễ nạp trang (chặn tiến trình khi page fault và chuyển CPU sang tiến trình khác). |
| `Application` | `ISimulationModuleFactory`, `DefaultSimulationModuleFactory`, `CpuBenchmarkService`, `WorkloadGenerator`, `SimulationPresets`, `ScenarioJsonFiles`, `CpuComparisonService` | Abstract Factory tạo bộ module cho `SimulationCatalog`, benchmark so sánh tất cả policy CPU kèm xuất CSV/JSON, sinh workload tất định theo Seed (gồm Locality of Reference), bộ preset chuẩn, JSON import/export thống nhất 5 mô-đun và dịch vụ so sánh 6 thuật toán CPU. |
| `Avalonia` (`net10.0`) | `src/OsSim.Avalonia` (`MainWindow`, 5 ViewModels, `PlaybackController<T>`, `Icons.axaml`, `ScenarioSetupControl`, `CpuSchedulerView`, `SynchronizationView`, `VirtualMemoryView`, `BankerView`, `CpuMemoryView`) | Đầu giao diện đa nền tảng chạy trên **Windows & Linux** đồng bộ 1:1 với bố cục 3 tầng cố định, icon vector, palette màu, `PlaybackController` (1.8s, delta seek), Sticky Inspector (`Quan sát & KPI` / `Nhật ký`), Pseudocode highlighting, Quiz nhanh và Setup Drawer từ `OsSim.Wpf`. |
| `Wpf` (`net10.0-windows`) | `Icons.xaml`, `ScenarioSetupControl`, `CpuTimelineGantt`, `CpuComparisonGantt`, `VmTranslationDiagram`, `SynchronizationRagProjector`, `PseudocodeLineVisual`, `QuizPromptVisual` | Bố cục cố định 3 tầng (Top bar + Playback ghim + Stage/Sticky Inspector 2 tab), Drawer thiết lập cấu trúc thay text/JSON thô, icon vector, biểu đồ Gantt có thước/kim, sơ đồ rẽ nhánh TLB/PT/Swap, RAG node–cạnh cho Đồng bộ, Pseudocode highlighting và Quiz nhanh. Có `EnableWindowsTargeting=true` để solution nạp được trên Linux. |

(Mở rộng dài hạn ngoài phạm vi v1.4: đầu Web Blazor WebAssembly tái sử dụng `OsSim.Domain` và `OsSim.Application`.)

## 1. Phạm vi và quyết định kỹ thuật

| Quyết định | Chuẩn hiện tại |
|---|---|
| Mục tiêu | Ứng dụng học tập mô phỏng lập lịch CPU, đồng bộ tiến trình, cấp phát tài nguyên Banker, bộ nhớ ảo và thí nghiệm liên hợp CPU → bộ nhớ. |
| Nền tảng | C# WPF, Windows, `net10.0-windows`; solution `OsSim.slnx`. |
| SDK | `global.json` pin .NET SDK `10.0.404`, cho phép roll-forward trong feature band. |
| Kiến trúc | Modular monolith gồm `OsSim.Domain`, `OsSim.Application`, `OsSim.Wpf`; kiểm thử Domain và Application. |
| UI | MVVM với CommunityToolkit.Mvvm 8.4.0; resource dictionary của WPF giữ palette/control style; không chứa nghiệp vụ mô phỏng trong code-behind. |
| Trạng thái | Phiên giữ trong bộ nhớ. Thí nghiệm CPU → bộ nhớ có mở kịch bản JSON và xuất bộ kết quả cục bộ. |
| Thời gian | Thời gian ảo, có thể lặp lại; actor mô phỏng không phải OS process/thread. |
| Tích hợp | Không điều khiển tiến trình thật hay truy cập bộ nhớ thật của hệ điều hành. |

## 2. Quy tắc đọc trước và quản lý thay đổi

1. Đọc tài liệu này trước khi sửa mã; `README.md` và `AGENTS.md` dẫn tới quy tắc này.
2. Tìm class/API hiện có trong bảng trách nhiệm và trong solution trước khi tạo thành phần mới.
3. Mỗi nghiệp vụ có một chủ sở hữu. Hợp đồng chung thuộc `Domain/Simulation`; luật riêng giữ trong module tương ứng.
4. Cập nhật tài liệu chuẩn, API registry và sơ đồ UML liên quan trong cùng thay đổi với hợp đồng, phụ thuộc, class ownership, thuật toán hoặc luồng UI.
5. Trạng thái API: `Planned` là thiết kế chưa có mã; `Implemented` có mã tương ứng; `Deprecated` không dùng cho mã mới và cần kế hoạch di chuyển. Không trình bày API Planned như thể đã chạy được.
6. `Domain` và `Application` không tham chiếu WPF. Timer và hiển thị thuộc `Wpf`.
7. Đầu vào hoặc lệnh không hợp lệ trả lỗi có kiểu và không làm đổi snapshot hiện tại. Exception chỉ dành cho lỗi bất biến nội bộ.
8. Không thêm trạng thái global mutable, randomness ẩn, thread/process thật, cơ sở dữ liệu hoặc một playback controller thứ hai.
9. Thay đổi thứ tự ưu tiên, quy tắc hòa, thứ tự hàng đợi, hoặc cách tính số liệu là thay đổi hợp đồng: cập nhật baseline, kiểm thử và UML liên quan.

## 3. Phân cấp solution, module và class

```text
OsSim.slnx
├── src/OsSim.Domain                         # Không phụ thuộc WPF
│   ├── Simulation                           # Contract, lỗi, event, session
│   ├── Cpu                                  # Policy, lịch chạy, Gantt, metrics
│   ├── Synchronization                      # Actor ảo, tài nguyên, wait graph
│   ├── ResourceAllocation                   # Banker safety algorithm và kiểm tra request
│   ├── Memory                               # Dịch địa chỉ, page table, TLB, thay trang
│   └── CpuMemory                            # Ghép tick CPU và kết quả thay trang
├── src/OsSim.Application                    # Ranh giới use case
│   ├── SimulationCatalog
│   └── CpuMemoryStudy / CpuMemoryFiles
├── src/OsSim.Wpf                            # Composition root, UI, MVVM
│   ├── Views                                # MainWindow shell và 5 màn hình mô phỏng
│   ├── ViewModels                           # Điều hướng shell, từng mô-đun, model hiển thị
│   └── Playback                             # PlaybackController dùng chung
└── tests
    ├── OsSim.Domain.Tests
    └── OsSim.Application.Tests
```

Phụ thuộc được phép: `Wpf → Application → Domain`. Mỗi project kiểm thử tham chiếu project sản phẩm cần kiểm tra. `Domain` không tham chiếu `CommunityToolkit.Mvvm`; package MVVM chỉ ở WPF.

## 4. Bảng mô-đun, thuật toán và hợp đồng vào/ra

| Mô-đun | Thuật toán / kịch bản | Đầu vào chính | Đầu ra chính | Chủ sở hữu |
|---|---|---|---|---|
| Lập lịch CPU | FCFS; SJF không ngắt; SRTF; Priority không ngắt/có ngắt; Round Robin | Danh sách mã tiến trình, thời điểm đến, CPU burst, độ ưu tiên; quantum cho RR; overhead chuyển ngữ cảnh dạng số thập phân | Snapshot theo tick CPU và đoạn context switch, Gantt gồm đoạn rỗi/CS, hàng đợi ready, completion/turnaround/waiting/response, số lần/ tổng overhead chuyển ngữ cảnh | `CpuSchedulingModule`, `ICpuSchedulingPolicy` |
| Đồng bộ tiến trình | Producer–Consumer với buffer hữu hạn, semaphore và mutex; Dining Philosophers kiểu lấy trái trước hoặc phân cấp tài nguyên | Sức chứa; số producer/consumer và số sản phẩm; hoặc số triết gia/bữa; lệnh chọn actor tùy chọn | Trạng thái actor, buffer/tài nguyên/hàng đợi, event, wait-for graph, chu trình deadlock | `SynchronizationModule`, `SynchronizationSnapshot` |
| Cấp phát tài nguyên | Banker safety algorithm; kiểm tra cấp phát request trên trạng thái tạm | Tên tài nguyên, Available, Allocation, Max và request theo tiến trình | Need, Work, Finish, safe sequence hoặc unsafe state; kết quả request Granted/Wait/WouldBeUnsafe | `BankerModule`, `IBankerModule` |
| Bộ nhớ ảo | Paging, dịch địa chỉ, TLB bật/tắt; FIFO, LRU, Optimal, Clock; TLB LRU; swap-in/out các trang bị thay | Chuỗi địa chỉ ảo, số bit địa chỉ, page size, frame count, chính sách, sức chứa TLB | VPN/offset/PFN/địa chỉ vật lý, page table, frame, TLB, swap pages, hit/miss/fault, replacement và swap I/O | `VirtualMemoryModule`, `IPageReplacementPolicy` |

**Quy ước CPU:** số ưu tiên nhỏ hơn chạy trước; hòa được giải quyết ổn định theo thời điểm đến rồi thứ tự nhập. RR nhận tiến trình đến tại thời điểm quantum kết thúc vào ready queue trước khi đưa tiến trình vừa hết lượt về cuối hàng đợi. SRTF và Priority có ngắt chỉ ngắt khi ứng viên mới có khóa ưu tiên tốt hơn.

Overhead được cộng khi CPU chuyển trực tiếp từ một tiến trình sang tiến trình khác; không tính khi vừa hết khoảng CPU rỗi hoặc khi RR chọn lại cùng tiến trình. Tiến trình được chọn tại thời điểm bắt đầu chuyển; tiến trình đến trong khoảng overhead vào ready queue và được xét ở quyết định kế tiếp. Gantt có đoạn `CS` riêng khi overhead > 0. CPU utilization tính cả thời gian overhead là CPU bận; `ContextSwitchCount` vẫn đếm lượt đổi tiến trình khi overhead bằng 0.

**Quy ước đồng bộ:** mô phỏng theo bước nguyên tử của actor ảo. Bước tay chọn actor Ready; tự phát chọn actor Ready tiếp theo theo vòng tròn xác định. Hàng đợi resource đánh thức FIFO. Kịch bản deadlock khi còn việc nhưng không actor nào Ready; snapshot báo cả cạnh chờ và chu trình nếu có.

**Quy ước bộ nhớ:** địa chỉ hợp lệ được tách thành VPN và offset; TLB hit, page-table hit và page fault là ba kết quả riêng. Khi thay trang, page table và mục TLB cũ cùng bị xóa; trang bị thay được đưa vào danh sách swap, truy cập lại sẽ swap-in trang đó. Mô hình swap theo dõi trang và lượt I/O, không mô phỏng nội dung byte, ghi trang hay dirty bit. Clock đặt bit tham chiếu khi truy cập, quét từ clock hand và bỏ bit đã đặt trước khi chọn victim. Optimal dùng toàn bộ chuỗi tham chiếu tương lai và là chính sách so sánh offline.

**Quy ước Banker:** tại mỗi bước chọn tiến trình chưa Finish đầu tiên có `Need ≤ Work`, đánh dấu hoàn tất rồi cộng Allocation vào Work. Nếu không tìm được tiến trình nhưng vẫn còn tiến trình chưa Finish, snapshot kết thúc ở `Unsafe`. Request được kiểm tra theo thứ tự `Request ≤ Need`, `Request ≤ Available`, rồi chạy safety check trên bản sao trạng thái; không sửa session gốc. `WaitForResources` là request hợp lệ nhưng phải chờ, còn request vượt Need trả lỗi đầu vào có kiểu.

## 5. Ma trận yêu cầu – mô-đun – class/UI

| Mã | Yêu cầu người học | Mô-đun / hợp đồng | Class chính | Màn hình / hiển thị |
|---|---|---|---|---|
| R-CPU-01 | Chọn một trong sáu biến thể lập lịch | `CpuSchedulingInput` → `CpuSimulationSnapshot` | `CpuSchedulingModule`, các `ICpuSchedulingPolicy` | `CpuSchedulerView`, `CpuSchedulerViewModel` |
| R-CPU-02 | Xem từng bước, CPU rỗi, Gantt và metric | `ISimulationSession<CpuSimulationSnapshot>` | `TimelineSimulationSession<T>` | Playback chung; Gantt ngang có cuộn, bấm segment để tua; ready queue theo PID; KPI cuối kỳ, bảng metric và nhật ký thu gọn |
| R-SYNC-01 | Minh họa producer/consumer, buffer đầy/rỗng và FIFO wake-up | `SynchronizationInput` scenario Producer–Consumer | `SynchronizationModule` | Actor, buffer, semaphore/mutex và wait queue |
| R-SYNC-02 | So sánh deadlock và tránh deadlock | Dining Philosophers naive/resource-ordering | `SynchronizationModule` | Actor, forks, wait-for edges, deadlock cycles |
| R-SYNC-03 | Chọn actor bằng tay hoặc chạy tự động xác định | `SimulationCommand` | `ReplayableSimulationSession<T>` | Chọn actor Ready; timer dùng dispatch tự động |
| R-RES-01 | Xem Allocation, Max, Need, Available/Work, safe sequence và quan hệ tài nguyên | `BankerInput` → `BankerSnapshot` | `BankerModule` | Ma trận Banker và RAG có hướng: Allocation, Need claim, Work/tổng tài nguyên |
| R-RES-02 | Thử request mà không sửa trạng thái mô phỏng | `BankerResourceRequest` → `BankerRequestResult` | `IBankerModule.TestRequest` | Granted/Wait/WouldBeUnsafe và safe sequence giả định |
| R-MEM-01 | Dịch địa chỉ và phân biệt TLB hit/page-table hit/page fault | `VirtualMemoryInput` → snapshot | `VirtualMemoryModule` | Chuỗi tham chiếu, dịch địa chỉ, KPI, frame, page table |
| R-MEM-02 | So sánh FIFO/LRU/Optimal/Clock, TLB và swap | `IPageReplacementPolicy` | Bốn policy; `VirtualMemoryModule` | Frame RAM, swap disk, mục TLB và nhật ký I/O |
| R-PLAY-01 | Đầu/đặt lại, phát/tạm dừng, tiến/lùi, tua trace xác định và lịch sử tương tác đã ghi, chỉnh nhịp diễn giải | `ISimulationSession<T>` | `PlaybackController<T>` | `PlaybackControls` dùng chung ở năm màn hình. Timeline tương tác chỉ tua trong lịch sử đã ghi; tương tác mới từ quá khứ tạo nhánh theo session. |
| R-ERR-01 | Báo lỗi đầu vào/lệnh mà không đổi trạng thái | `ValidationResult`, `SimulationError`, `SimulationStepResult<T>` | Module/session tương ứng | Status text của từng ViewModel |

## 6. Phân cấp màn hình và trách nhiệm UI

| Màn hình | Phân cấp thành phần | Đầu vào | Khu vực kết quả |
|---|---|---|---|
| Cửa sổ chính | `MainWindow` → sidebar/app bar → workspace cuộn dọc; vùng mô phỏng chính chiếm phần rộng, thẻ diễn giải/KPI gọn nằm bên phải; sidebar và gallery đánh dấu rõ phòng đang mở; danh mục phòng mô phỏng ở cuối trang | `MainWindowViewModel.NavigateTo` đổi vùng đang xem từ sidebar hoặc thẻ danh mục | Giữ nguyên các ViewModel phiên khi chuyển vùng; vùng phải chỉ chiếu trạng thái hiện tại; không chạy nghiệp vụ |
| Lập lịch CPU | Kịch bản mẫu tải sẵn hoặc chọn preset → playback → diễn giải hành động → CPU core/ready queue/process cards/Gantt ngang toàn chiều rộng; cấu hình, metric cuối kỳ và event log thu gọn | Dòng `mã, đến, burst, ưu tiên` và overhead số thập phân trong mục cấu hình; Quantum chỉ bật với Round Robin | Ready queue giữ đúng thứ tự snapshot và màu theo PID; Gantt giữ màu PID, có tooltip và bấm đoạn để tua tới ranh giới cuối qua playback dùng chung; lõi CPU và process card phản ánh cùng snapshot; KPI trung bình chỉ hiện sau hoàn tất |
| Đồng bộ tiến trình | Kịch bản mẫu tải sẵn → playback hoặc bấm actor Ready để dispatch → actor/resource/buffer/wait graph; cấu hình và event log thu gọn | Producer/consumer hoặc philosopher trong mục cấu hình; actor Ready được chọn trực tiếp trên thẻ | Actor vừa dispatch pulse; actor không Ready không nhận lệnh; buffer và hàng đợi phản ánh snapshot; RAG lấy từ `WaitForEdge`; lời giải thích/KPI nằm ở thẻ bên phải |
| Cấp phát tài nguyên | Kịch bản mẫu tải sẵn → playback → diễn giải hành động → RAG rộng ở vùng chính; ma trận Allocation/Max/Need, cấu hình, request test và step log thu gọn | Resource names, Available, process IDs, Allocation/Max, request vector trong mục cấu hình/chi tiết | Luôn dùng đồ thị RAG cổ điển ba dải: process là nút tròn ở giữa; resource là ô vuông có chấm instance, chia đều sang cột trái/phải theo thứ tự quan hệ đã tối ưu. Điểm nối phân bố riêng theo từng phía của process; Allocation và Need claim dùng hai làn cong và hướng mũi tên luôn giữ đúng `R → P` / `P → R`. Có thể kéo nút trong dải của nó để đổi vị trí theo hai chiều; các cạnh được tính lại ngay trong lúc kéo, vị trí giữ nguyên qua playback và đặt lại khi tạo kịch bản mới. Thao tác chỉ đổi bố cục hiển thị, không sửa snapshot hay luật Banker. Nhãn chỉ hiện khi rê; hai bộ lọc A/Allocation và N/Need cho phép xem từng lớp hoặc cả hai. Need là claim, không phải request đang chờ. Khi safety check qua, hạt chạy ngược claim vào process để minh họa Work đáp ứng Need, process pulse, rồi hạt Allocation quay ngược về resource để minh họa trả về Work. Animation chỉ chiếu trace snapshot, không thay đổi luật Banker |
| Bộ nhớ ảo | Kịch bản mẫu tải sẵn → playback hoặc bấm ô tham chiếu để tới lượt đó → chuỗi tham chiếu/luồng dịch/frame/swap; cấu hình, bảng trang, TLB và event log thu gọn | Địa chỉ thập phân hoặc `0x` hex trong mục thiết lập; chọn một tham chiếu của trace cố định | Tua theo vị trí truy cập; thẻ bên phải giải thích TLB hit, page-table hit, page fault, replacement và swap; frame và swap disk phản ánh snapshot |

Code-behind hiện chỉ được dùng cho hook vòng đời của view khi binding không đáp ứng được. Parse input đơn giản, gọi use case, quản lý timer và chuyển snapshot sang chuỗi hiển thị thuộc ViewModel/controller; lỗi parse đầu vào được biểu diễn bằng `SimulationError` mã `InvalidInput`, còn thuật toán và luật validation vẫn ở Domain.

## 7. API registry và trạng thái

Các API bên dưới là hợp đồng nội bộ ổn định của v1. API công khai mới phải được đăng ký tại đây. Thí nghiệm CPU → bộ nhớ đã hỗ trợ mở kịch bản JSON và xuất CSV/PNG cục bộ; hợp đồng tệp này được đăng ký ở mục 15.

| API | Owner | Chữ ký / trách nhiệm chính | Trạng thái |
|---|---|---|---|
| `ISimulationModule<TInput, TSnapshot>` | Domain/Simulation | `Validate(TInput)`; `CreateSession(TInput)` | Implemented |
| `ISimulationSession<TSnapshot>` | Domain/Simulation | Snapshot hiện tại; `StepCount` tổng bước cố định hoặc null, `StepPosition`, `HistoryStepCount`, `CurrentTerminalError`; cờ tiến/lùi; `StepForward`, `StepBackward`, `SeekToStep`, `Reset` | Implemented |
| `SimulationCreationResult<T>` | Domain/Simulation | Session thành công hoặc danh sách lỗi có kiểu | Implemented |
| `SimulationStepResult<T>` | Domain/Simulation | Thành công, hoàn tất, snapshot, event và lỗi tùy chọn | Implemented |
| `SimulationError`, `SimulationErrorCode`, `ValidationResult` | Domain/Simulation | Mã lỗi: InvalidInput, InvalidCommand, BoundaryReached, Deadlocked, InvariantViolation | Implemented |
| `SimulationEvent`, `SimulationCommand`, `SimulationFrame<T>` | Domain/Simulation | Event có thứ tự/thời điểm ảo dạng decimal; command dispatch; frame của timeline | Implemented |
| `TimelineSimulationSession<T>` | Domain/Simulation | Phát lại trace dựng sẵn; tua chính xác tới frame hợp lệ, lùi và reset; `StepCount == HistoryStepCount` | Implemented |
| `ReplayableSimulationSession<T>` | Domain/Simulation | Chạy chuyển trạng thái theo command; lưu `HistoryStepCount`; tua chính xác trong history không dispatch actor; `StepForward` từ quá khứ bỏ nhánh cũ; công bố deadlock qua `CurrentTerminalError` riêng với completion | Implemented |
| `CpuSchedulingInput`, `CpuSimulationSnapshot`, `CpuProcessState`, `GanttSegment`, `GanttSegmentKind`, `CpuMetrics` | Domain/Cpu | Thời gian CPU decimal; process state có ContextSwitching; Gantt phân biệt execution/idle/context switch; metrics số lượt và tổng overhead | Implemented |
| `CpuSchedulingModule`, `ICpuSchedulingPolicy` | Domain/Cpu | Validate/tạo timeline; chọn tiến trình, quyết định ngắt và áp overhead khi đổi tiến trình | Implemented |
| `SynchronizationModule` | Domain/Synchronization | Validate/tạo replayable session cho Producer–Consumer, Dining Philosophers (naive/resource-ordering), Readers–Writers và Sleeping Barber | Implemented |
| `BankerInput`, `BankerProcessInput`, `BankerResourceRequest`, `BankerProcessSnapshot`, `BankerSnapshot`, `BankerRunState`, `BankerRequestDisposition`, `BankerRequestResult` | Domain/ResourceAllocation | Ma trận cấp phát, trạng thái Work/Finish, safe sequence và kết quả request test có kiểu | Implemented |
| `IBankerModule`, `BankerModule` | Domain/ResourceAllocation | Safety algorithm theo từng bước; kiểm tra request trên bản sao trạng thái | Implemented |
| `VirtualMemoryModule`, `IPageReplacementPolicy` | Domain/Memory | Validate/tạo trace truy cập; chọn victim trang; theo dõi swap-in/out | Implemented |
| `MemoryMetrics`, `VirtualMemorySnapshot` | Domain/Memory | Đếm swap-in/out và công khai danh sách trang hiện đang ở swap disk | Implemented |
| `SimulationCatalog` | Application | Tạo session theo module và gọi Banker request test; constructor cho composition/injection | Implemented |
| `BankerRequestExportResult`, `BankerRequestVectorSnapshot` | Application | Kết quả xuất UC-08 gồm cấu hình đã áp dụng, request gốc, disposition/lý do/safe sequence cùng vector trước và vector cấp phát giả định sau nếu có | Implemented |
| `SimulationResultExportService` | Application | Dùng chung mapping kết quả sang CSV/JSON/visual model; UC-08 có target riêng, dùng chung renderer PNG của từng framework; không thay schema JSON cấu hình | Implemented |
| `SimulationConfigurationStatus`, `SimulationConfigurationApplyTicket<T>`, `SimulationConfigurationState<T>`, `SimulationConfigurationPresenter<T>`, `SimulationConfigurationText` | Application | Theo dõi draft, cấu hình gắn với session, lỗi và revision khi bất đồng bộ; cung cấp nhãn/màu/cảnh báo/tóm tắt dùng chung, không phụ thuộc UI | Implemented |
| `PlaybackController<T>` | Wpf/Playback | Điều khiển timer và timeline; tua trace cố định hoặc history đã ghi; đồng bộ giới hạn trước khi đổi slider value; tự dừng khi hoàn tất/deadlock | Implemented |
| `SynchronizationViewModel.DispatchActorCommand` | Wpf/ViewModels | Bấm actor Ready; chọn ID rồi dùng `Playback.StepForwardCommand`; lệnh không tự mô phỏng hay thay luật Domain | Implemented |
| `VirtualMemoryViewModel.SelectReferenceCommand` | Wpf/ViewModels | Chọn ô tham chiếu và tua `Playback.CurrentStepPosition` tới lượt tương ứng trong trace dựng sẵn | Implemented |
| `CpuSchedulerViewModel.LoadPresetCommand` | Wpf/ViewModels | Nạp một workload mẫu có sẵn và tạo phiên mới qua catalog; không bổ sung quy tắc lập lịch | Implemented |
| `CpuSchedulerViewModel.SeekGanttSegmentCommand` | Wpf/ViewModels | Bấm đoạn Gantt để tua `PlaybackController` đến thời điểm cuối của đoạn; chỉ công bố snapshot đích | Implemented |
| `MainWindowViewModel`, `SimulationArea`, `SimulationNavigationItem`, `ISimulationAreaViewModel` | Wpf/ViewModels | Composition năm ViewModel, chọn vùng đang xem và cung cấp interface cho DataTemplate | Implemented |
| `ISimulationAreaViewModel.ConfigurationStatus*`, Avalonia `ISimulationAreaViewModel` | Wpf/Avalonia ViewModels | Công khai trạng thái cấu hình, cảnh báo và tóm tắt applied/draft để header hiển thị | Implemented |
| `PresetChoice<T>` | Wpf/Avalonia ViewModels | Giữ key, nhãn, mô tả, giá trị preset và cờ selected cho binding. Mỗi module chỉ đánh dấu preset khớp cấu hình sau khi áp dụng mô phỏng thành công; cùng collection được hiển thị ở view chính và drawer | Implemented |
| `MetricCardVisual`, `MetricTone` | Wpf/ViewModels | Projection chung cho một KPI có nhãn, giá trị, ghi chú và sắc thái hiển thị | Implemented |
| `SimulationActionVisual`, `SimulationActionNarrator` | Wpf/ViewModels | Chuyển event Domain mới nhất thành tiêu đề, mô tả nguyên nhân, sắc thái trình bày và phiên bản pulse; chỉ dùng cho binding, không thay đổi session | Implemented |
| `MemoryReferenceVisual`, `MemoryFrameVisual` | Wpf/ViewModels | Projection UI của chuỗi địa chỉ/trang theo access và các frame RAM hiện tại | Implemented |
| `WaitGraphEdgeVisual` | Wpf/ViewModels | Projection cạnh yêu cầu actor→resource và cạnh đang giữ resource→actor; không sở hữu luật deadlock | Implemented |
| `BankerViewModel` | Wpf/Avalonia ViewModels | UC-08 dùng danh sách PID từ Banker input đã áp dụng; gửi request qua `SimulationCatalog`; hiển thị disposition và vector giả định; không đổi session playback | Implemented |
| `SimulationExportBar` | Wpf/Avalonia Views | CSV/JSON/PNG qua `ISimulationExportContext`; Banker dùng target `banker-request` cho kết quả UC-08, còn target `default` giữ nguyên xuất UC-07 | Implemented |
| `BankerRagProjector`, `BankerRagGraphVisual`, `BankerRagNodeVisual`, `BankerGraphEdgeVisual` | Wpf/ViewModels | Chiếu snapshot Banker thành RAG ba dải resource/process/resource; tối ưu thứ tự nút, chia resource cân bằng hai bên, cho kéo thả node trong dải và tính lại cạnh trực tiếp, lưu vị trí qua playback trong cùng kịch bản; lọc cạnh, biểu diễn instance bằng chấm và tạo pha hạt theo safety trace; không tính lại safety algorithm | Implemented |
| `RagNodeDragBehavior`, `BankerRagNodeDragDelta` | Wpf/Interactions + Wpf/ViewModels | Nhận DragDelta từ Thumb và chuyển thành lệnh di chuyển node cho BankerViewModel; không gọi/sửa Domain hay session; node được giới hạn trong dải và canvas của nó | Implemented |
| `BankerProcessVisual` | Wpf/ViewModels | Projection một hàng matrix chi tiết Banker và pulse khi process hoàn tất | Implemented |
| `PulseAnimation.PulseVersion`, `PulseAnimation.DelayMilliseconds` | Wpf/Animations | Attached property phát xung scale ngắn theo phiên bản, có thể trễ để theo sau hạt Need đến tiến trình; tắt theo `SystemParameters.ClientAreaAnimation` | Implemented |
| `EdgeTravelAnimation` | Wpf/Animations | Di chuyển ellipse dọc `PathGeometry` theo `MotionVersion`, chiều thuận/ngược, thời gian chờ và thời lượng; chỉ trình bày snapshot, tôn trọng thiết lập tắt animation của Windows | Implemented |
| `ProgressValueAnimation.TargetValue` | Wpf/Animations | Attached property làm mượt `ProgressBar.Value` tới giá trị chiếu từ snapshot; tắt theo `SystemParameters.ClientAreaAnimation` | Implemented |
| `CpuProcessVisual` | Wpf/ViewModels | Observable display model giữ thẻ tiến trình ổn định giữa các snapshot, thứ tự trong ready queue và palette index theo input order | Implemented |
| `GanttSegmentVisual`, `SynchronizationActorDisplay`, `SynchronizationResourceDisplay`, `BufferSlotVisual`, `MemoryFlowStageVisual` | Wpf/ViewModels | Projection chỉ dành cho UI: đoạn Gantt có palette index, tooltip, vị trí cursor và thời điểm tua; actor/tài nguyên, ô buffer hữu hạn và bước dịch địa chỉ có trạng thái hiển thị | Implemented |
| Mở/xuất kịch bản CPU → bộ nhớ | Application/CpuMemoryFiles + Wpf | Schema JSON v1, CSV trace/KPI/benchmark, PNG tổng quan | Implemented |

Không có API `Deprecated` trong v1. Nếu API bị thay, giữ dòng registry ở trạng thái Deprecated cho đến khi caller được di chuyển và mã cũ được gỡ.

## 8. Bảng class, quyền sở hữu và hàm chính

| Namespace / class | Sở hữu | Hàm / cộng tác viên chính | Trạng thái |
|---|---|---|---|
| `Domain.Simulation.ISimulationModule<TInput,T>` | Vòng đời module | `Validate`, `CreateSession`; trả `ValidationResult`/`SimulationCreationResult<T>` | Implemented |
| `Domain.Simulation.ISimulationSession<T>` | Điều khiển snapshot và vị trí phát lại | `StepCount?` (tổng cố định), `StepPosition`, `HistoryStepCount`, `CurrentTerminalError`, cờ CanStep, `SeekToStep` và điều khiển bước | Implemented |
| `TimelineSimulationSession<T>` | Cursor trên trace dựng sẵn | `StepCount == HistoryStepCount`; seek đổi cursor và snapshot mà không chạy lại thuật toán | Implemented |
| `ReplayableSimulationSession<T>` | History và cursor của chuyển trạng thái tương tác | `StepCount == null`; history count tăng theo transition đã tạo; seek khôi phục transition đã ghi; dispatch từ quá khứ tạo nhánh mới; deadlock không báo completed | Implemented |
| `CpuSchedulingModule` | Validate CPU, mô phỏng từng đơn vị CPU và overhead đổi tiến trình, tính Gantt/metrics | Dùng policy qua `ICpuSchedulingPolicy`; context switch được ghi thành segment/event riêng | Implemented |
| `FcfsSchedulingPolicy`, `SjfSchedulingPolicy`, `SrtfSchedulingPolicy`, `PrioritySchedulingPolicy`, `RoundRobinSchedulingPolicy` | Thứ tự chọn tiến trình và điều kiện preempt | `SelectNext`, `ShouldPreempt`; do module gọi | Implemented |
| `SynchronizationModule` | Mô hình Producer–Consumer, Dining Philosophers, semaphore/mutex, FIFO wait queue, cycle detection | Tạo `ReplayableSimulationSession<SynchronizationSnapshot>`; nhận `SimulationCommand`; ghi `LastDispatchedActorId` trong snapshot để UI nêu rõ actor vừa chạy | Implemented |
| `BankerModule` | Ma trận Allocation/Max/Need, Work/Finish, safe sequence và request grant/wait/deny | Tạo timeline safety; request chạy trên trạng thái giả định riêng và không sửa session đang mở | Implemented |
| `VirtualMemoryModule` | Tách địa chỉ, page table/frame/TLB/swap, metrics và trace truy cập | Dùng `IPageReplacementPolicy`; tạo timeline và theo dõi các trang page-out/page-in | Implemented |
| `FifoPageReplacementPolicy`, `LruPageReplacementPolicy`, `OptimalPageReplacementPolicy`, `ClockPageReplacementPolicy` | Chọn frame nạn nhân | `SelectVictim`; không quản lý page table/TLB | Implemented |
| `SimulationCatalog` | Điểm vào Application cho UI | Tạo bốn loại session; `TestBankerRequest` | Implemented |
| `PlaybackController<T>` | Timer, play/pause, forward/back/reset, tua trace/history đã ghi và tới giá trị ảo, nhịp phát và nhãn timeline | Dùng `SeekToStep` để tua snapshot có sẵn, không dùng bước hiện tại làm tổng số bước; cập nhật slider range trước cursor để tránh coercion; tự dừng và hiển thị `CurrentTerminalError` | Implemented |
| `MainWindowViewModel` | Điều hướng và composition năm ViewModel | Đổi `SelectedArea` và cung cấp `ISimulationAreaViewModel` cho DataTemplate | Implemented |
| `SynchronizationViewModel.DispatchActor` | WPF điều phối thao tác trên actor card | Chỉ nhận actor có trong `ReadyActorIds`, đặt `SelectedActorId`, rồi gọi lệnh tiến bước playback dùng chung | Implemented |
| `VirtualMemoryViewModel.SelectReference` | WPF điều phối thao tác trên tham chiếu bộ nhớ | Tạm dừng và chuyển cursor playback tới vị trí tham chiếu được chọn | Implemented |
| `ISimulationAreaViewModel` | Hợp đồng viewmodel của một mô-đun ở lớp WPF | Cung cấp `Area`; các module ViewModel thực thi để MainWindow chọn đúng DataTemplate | Implemented |
| `SimulationNavigationItem` | Label và selected state của một mục sidebar | Được `MainWindowViewModel` sở hữu; không chứa logic mô phỏng | Implemented |
| `CpuSchedulerViewModel`, `SynchronizationViewModel`, `VirtualMemoryViewModel`, `BankerViewModel` | Tạo kịch bản mẫu mặc định, parse input, gọi catalog, chiếu snapshot/event/metrics thành binding và display record; cung cấp preset CPU, tua Gantt, dispatch actor, chọn tham chiếu hoặc sắp vị trí node RAG | Không chứa thuật toán mô phỏng; lỗi parse trả `SimulationError`; lệnh tương tác gọi playback/session hiện có hoặc chỉ cập nhật vị trí hiển thị RAG | Implemented |
| Năm ViewModel module của WPF và Avalonia | Mỗi module giữ `SimulationConfigurationPresenter<TInput>` riêng, theo dõi thay đổi draft và chỉ cập nhật applied sau khi tạo session thành công; kết quả chiếu từ input/session đã áp dụng | Playback, benchmark, xuất file/ảnh và tùy chọn trình bày không đánh dấu draft là applied; lỗi giữ session hợp lệ trước đó | Implemented |
| `CpuMemoryViewModel` (WPF/Avalonia) | `ApplyFormWorkloadCommand` tạo lại bốn tổ hợp FCFS/RR × FIFO/LRU từ workload đang có cùng tiến trình/arrival/reference string và tham số draft | Avalonia áp dụng workload đang sửa mà không sinh ngẫu nhiên; session/playback mới chỉ gắn sau khi so sánh thành công | Implemented |
| `ConfigurationStatusBadge`, `ScenarioSetupControl`, `MainWindow` | WPF/Avalonia hiển thị trạng thái cấu hình cạnh lệnh áp dụng và trong header module, cùng warning, applied summary và danh sách trường thay đổi | Dùng cùng nhãn/màu/trạng thái từ Application; nhãn nút áp dụng thống nhất | Implemented |
| `MetricCardVisual`, `SimulationActionVisual`, `MemoryReferenceVisual`, `MemoryFrameVisual`, `WaitGraphEdgeVisual`, `BankerProcessVisual`, `BankerRagGraphVisual`, `BankerRagNodeVisual`, `BankerGraphEdgeVisual` | Projection UI; gắn nhãn/trạng thái, diễn giải hành động và pulse khi bước thay đổi; tham chiếu bộ nhớ mang vị trí có thể chọn | Actor card mang ID Domain và trạng thái được phép dispatch; Domain không tham chiếu các projection | Implemented |
| `CpuProcessVisual`, `GanttSegmentVisual`, `SynchronizationActorDisplay`, `BufferSlotVisual`, `MemoryFlowStageVisual` | Mô hình hiển thị của WPF; `CpuProcessVisual` giữ binding ổn định, palette index và thứ tự queue; `GanttSegmentVisual` giữ màu PID, ranh giới thời gian, tooltip, trạng thái cursor và pulse | Chiếu từ snapshot; không được Domain dùng làm đầu vào | Implemented |
| `PulseAnimation` | Hiệu ứng trình bày dùng attached property | Scale pulse tối đa 6% trong 150 ms mỗi chiều, không lặp; áp dụng cho visual bị tác động và thẻ diễn giải hiện tại; tôn trọng thiết lập Windows tắt animation | Implemented |
| `ProgressValueAnimation` | Hiệu ứng trình bày cho tiến độ CPU | Nội suy ProgressBar trong 220 ms; không đổi thời gian hoặc kết quả mô phỏng; tôn trọng thiết lập Windows tắt animation | Implemented |
| `MainWindow`, `CpuSchedulerView`, `SynchronizationView`, `VirtualMemoryView`, `BankerView`, `CpuMemoryView`, `PlaybackControls` | Hiển thị vùng mô phỏng rộng, thẻ diễn giải/KPI gọn bên cạnh và gallery điều hướng phía dưới; binding actor card/tham chiếu gọi lệnh ViewModel | Không sở hữu trạng thái domain | Implemented |

DTO đầu vào/đầu ra là immutable record: `CpuSchedulingInput`/`CpuSimulationSnapshot`, `SynchronizationInput`/`SynchronizationSnapshot`, `VirtualMemoryInput`/`VirtualMemorySnapshot`, `BankerInput`/`BankerSnapshot`. Snapshot và các collection tạo từ Domain cần giữ bất biến với caller; không thay đổi collection history của session từ bên ngoài.

## 9. Luồng UI – Application – Domain

```text
Sidebar button → MainWindowViewModel.SelectedArea → ContentControl DataTemplate → ViewModel mô-đun
Form → Module ViewModel → SimulationCatalog → ISimulationModule → ISimulationSession
Form draft → SimulationConfigurationPresenter<TInput> → SimulationConfigurationState<TInput>
Áp dụng → Applying(ticket) → tạo session/so sánh → CompleteApply(config) hoặc FailApply(error); kết quả UI tiếp tục chiếu applied session khi draft lỗi/dirty
Banker request → BankerViewModel → SimulationCatalog → IBankerModule.TestRequest → immutable tentative state → safety result
Khi ViewModel được tạo, nó nạp kịch bản mẫu xác định trước; người học bấm playback để tiến/lùi hoặc phát.
Playback button/timer → PlaybackController → ISimulationSession.StepForward/StepBackward/Reset
Timeline slider → PlaybackController → ISimulationSession.SeekToStep → snapshot đã ghi (không chạy transition mới)
`StepCount` + `HistoryStepCount` + `StepPosition` + terminal reason → PlaybackController timeline/status → ViewModel projection → visual + SimulationActionNarrator → UI binding
```

Timer thuộc WPF Dispatcher. Bước tay, tua và timer gọi cùng hợp đồng session; chỉ command factory cho biết dispatch actor tay hay tự động. Tua chỉ áp dụng cho trace có tổng số bước cố định; luồng tương tác báo vị trí đang chạy và không hứa trước thời lượng. Nhịp mặc định 1.8 giây mỗi bước, cho phép điều chỉnh 0.5–5 giây để đọc phần diễn giải. Domain không ngủ, không biết dispatcher, và không tự chạy nền.

## 10. Kiểm tra đầu vào và biên phiên

| Mô-đun | Luật đầu vào và giới hạn hiện triển khai |
|---|---|
| CPU | 1–50 tiến trình; mã không rỗng/duy nhất không phân biệt hoa thường; đến 0–1,000,000; burst > 0; tổng burst ≤ 10,000; ưu tiên ≥ 0; quantum > 0 cho RR; overhead từ 0 đến 1.000 đơn vị. |
| Producer–Consumer | Capacity ≥ 1; producer và consumer mỗi loại 1–20; sản phẩm mỗi actor 1–100; tổng số sản xuất phải bằng tổng số tiêu thụ. |
| Dining Philosophers | 3–20 triết gia; 1–100 bữa mỗi người; chỉ chấp nhận hai mode đã định nghĩa. |
| Banker | 1–8 tài nguyên, 1–20 tiến trình; vector đủ chiều, ID không trùng; đơn vị không âm; Allocation ≤ Max; request không vượt Need; request vượt Available trả `WaitForResources`. |
| Bộ nhớ ảo | Có 1–5,000 tham chiếu; địa chỉ 1–64 bit; page size lũy thừa 2 và không vượt không gian địa chỉ; 1–1,024 frame; TLB 0–4,096; địa chỉ trong miền; policy đã hỗ trợ. |
| Lệnh/session | Actor chỉ được chọn khi Ready; lệnh tay cần actor ID; step ở biên trả typed error; lỗi lệnh không làm đổi snapshot hoặc xóa nhánh tương lai. |

Khi lùi rồi tiến bằng command khác, session tương tác bỏ nhánh lịch sử phía trước chỉ sau khi transition mới thành công. Reset đưa cursor về trạng thái đầu. Cùng input và cùng command sequence phải cho cùng snapshot/event.

## 11. UML và các bảng phân cấp

`docs/uml/` chứa PlantUML làm hình chiếu của các hợp đồng phía trên:

| Sơ đồ | Mục đích |
|---|---|
| `use-cases.puml` | Actor người học và thao tác cấu hình, chạy, xem kết quả |
| `components.puml` | Ranh giới project và hướng phụ thuộc |
| `classes.puml` | Contract, module, session, policy, Catalog và các view projection |
| `simulation-sequence.puml` | Tạo session và một bước playback qua UI/domain |
| `process-state.puml` | Trạng thái tiến trình CPU, actor đồng bộ và trạng thái deadlock của scenario |
| `ui-hierarchy.puml` | Phân cấp MainWindow → sidebar/app bar → ContentControl/DataTemplate → view/ViewModel/control dùng chung |
| `ui-animation-sequence.puml` | Snapshot → view projection → pulse minh họa; animation không điều khiển Domain |

Nếu UML và baseline không khớp, sửa cả hai cùng mã. Không để diagram mô tả trạng thái hoặc method không tồn tại trong contract.

## 12. Ma trận nghiệm thu

| Khu vực | Ca kiểm tra bắt buộc |
|---|---|
| CPU | Timeline mẫu cho FCFS/SJF/SRTF/Priority/RR; ngắt; tie; idle; RR arrival tại biên; overhead 0 và phân số; CS sau idle/cùng PID; metric; input sai. |
| Đồng bộ | Buffer đầy/rỗng; đánh thức FIFO; chọn actor tay/tự động; deadlock và wait cycle; resource ordering; lệnh actor sai không đổi state. |
| Banker | Safe/unsafe state; Need/Work/Finish theo bước; request được cấp, phải chờ, gây unsafe và sai chiều; trạng thái gốc không đổi sau request test. |
| Bộ nhớ | Tách/dịch địa chỉ; 4 replacement policies; TLB hit/miss tách page fault; xóa mapping cũ; swap-out/in; TLB tắt; đầu vào sai. |
| Session | Forward/back/reset; chạy lại xác định; branch mới sau rewind; failed command bảo toàn history và snapshot. |
| Tích hợp | Mỗi mô-đun tạo đúng module; điều hướng không làm mất ViewModel phiên; play/pause/step/back/reset chỉ chiếu snapshot; không có luật nghiệp vụ trong code-behind. |

## 13. Thứ tự phát triển đã áp dụng

1. Chốt tài liệu chuẩn, read-first rule, bảng phân cấp và UML.
2. Dựng solution, contract và project skeleton.
3. Dựng WPF shell và bốn màn hình MVVM.
4. Tích hợp CPU, Banker, bộ nhớ và đồng bộ vào cùng ranh giới Application/Domain.
5. Đồng bộ registry/UML với mã và kiểm tra build, test, luồng UI.

Phiên bản đầu gồm bốn màn hình độc lập. Phiên bản 1.3 ghép CPU → bộ nhớ và bổ sung trao đổi tệp cục bộ cho thí nghiệm.

## 14. Lộ trình phân tích thiết kế hướng đối tượng

| Khái niệm | Nơi quan sát | Bằng chứng trong thiết kế |
|---|---|---|
| Đóng gói | `Domain/Cpu`, `Domain/Synchronization`, `Domain/ResourceAllocation`, `Domain/Memory`, `Domain/Simulation` | Module sở hữu luật chuyển trạng thái; session sở hữu cursor/history; snapshot công khai dưới dạng record và collection chỉ đọc. |
| Trừu tượng | `ISimulationModule<TInput,TSnapshot>`, `ISimulationSession<TSnapshot>`, `ICpuSchedulingPolicy`, `IPageReplacementPolicy`, `IBankerModule`, `ISimulationAreaViewModel` | Caller dựa vào hợp đồng module/session/policy; shell dùng hợp đồng vùng mô phỏng để chọn DataTemplate; request test tách khỏi session playback. |
| Đa hình | `CpuSchedulingPolicies.cs`, `PageReplacementPolicies.cs` | Module chọn chiến lược qua interface; FCFS/SJF/SRTF/Priority/Round Robin và FIFO/LRU/Optimal/Clock thay thế lẫn nhau trong vai trò policy tương ứng. |
| Kết hợp đối tượng | `Wpf/ViewModels/MainWindowViewModel.cs`, `Application/SimulationCatalog.cs`, `Wpf/App.xaml.cs`, `Wpf/Playback/PlaybackController.cs` | Shell composition năm ViewModel. Catalog và pipeline dùng module do composition root truyền vào. Playback điều khiển phiên qua `ISimulationSession<TSnapshot>`. |
| Trách nhiệm và phụ thuộc | Các project `OsSim.Domain`, `OsSim.Application`, `OsSim.Wpf` | Domain xử lý mô phỏng, Application tạo phiên, WPF nhận input/chiếu snapshot/điều khiển timer; phụ thuộc đi theo `Wpf → Application → Domain`. |
| Kế thừa | `Wpf/ViewModels` | ViewModel kế thừa `ObservableObject` để hỗ trợ binding; Domain không thêm cây lớp cơ sở để chia sẻ thuật toán, mà dùng interface và composition. |

Sơ đồ `docs/uml/classes.puml` cho quan hệ contract–module–policy–session; `docs/uml/components.puml` cho hướng phụ thuộc giữa project. Bảng class ownership tại mục 8 vẫn là chuẩn khi cần xác định nơi sửa một trách nhiệm cụ thể.

## 15. Thí nghiệm liên hợp CPU → bộ nhớ (nhánh C, N94)

### Hợp đồng và quy tắc

- Workload có 1–50 tiến trình. Mỗi tiến trình khai báo mã, thời điểm đến nguyên và danh sách VPN cục bộ kiểu `ulong`. Số phần tử là CPU burst. Tổng số phần tử N trong khoảng 1–1.024. Quantum dương dùng cho RR. Giới hạn frame, thời điểm đến và overhead kế thừa hai mô-đun hiện có.
- `CpuSimulationSnapshot.ExecutionTick` có giá trị ở mỗi frame thực thi, kể cả tick cuối tiến trình. Tick mang PID đã trim, chỉ số tick cục bộ bắt đầu từ 0 và thời điểm bắt đầu ảo dạng decimal. Mỗi tick dài 1. Frame idle/chuyển ngữ cảnh có tick null. RR tiếp tục áp dụng quy tắc nhận tiến trình tại biên quantum ở mục 4.
- `CpuPageTraceAdapter` đọc CPU session theo thứ tự, kiểm tra PID hợp lệ, thứ tự tick từng PID, thời điểm đến, độ dài tick, không chồng thời gian và đủ N tick. Adapter đánh số truy cập từ 1 và ánh xạ song ánh từng cặp `(PID, VPN)` xuất hiện sang một số nguyên dày. Hai PID có cùng VPN đại diện hai trang. Ánh xạ chỉ tồn tại trong một lần tạo phiên.
- Memory nhận dãy số đã ánh xạ tại cấu hình page size 1, 64 bit và TLB tắt. Bộ nhớ dùng pool frame chung giữa các PID. Phiên giữ trang của tiến trình đã kết thúc cho đến khi policy thay; các lỗi trang không thêm độ trễ CPU. Timestamp công khai ở luồng liên hợp là thời điểm **bắt đầu** tick CPU, không phải chỉ số thời gian nội bộ của bộ nhớ.
- Một bước liên hợp ghép CPU tại cuối tick với kết quả truy cập theo cùng thứ tự. Snapshot mang số liệu bộ nhớ, danh sách frame đã giải mã và trang bị thay nếu có. Gantt lưu cả khoảng rỗi và chuyển ngữ cảnh trên trục thời gian ảo. Snapshot và frame history thuộc phiên, xuất qua read-only collection. Input trang được sao chép trước khi dựng trace.
- So sánh theo thứ tự FCFS/FIFO, FCFS/LRU, RR/FIFO, RR/LRU trên cùng workload. Khi xem bước k, bốn hàng cùng đã thực thi k truy cập, nhưng thời điểm ảo tại bước đó có thể khác. Số lỗi trang cộng với hit bằng k. N tick tạo đúng N truy cập. Thời gian kết thúc bằng tổng độ dài idle, execution và context switch.
- Bốn tổ hợp được xây trước khi gắn phiên mới. Lỗi cấu hình trả `SimulationError` và giữ phiên đang xem. Khi dữ liệu từ module vi phạm hợp đồng liên kết, pipeline ném `InvalidOperationException` và WPF báo lỗi bất biến. Playback dùng chung Step/Back/Play/Pause/Reset/tua và nhịp diễn giải.

### API và chủ sở hữu

| Hợp đồng hoặc class | Chủ sở hữu và trách nhiệm | Trạng thái |
|---|---|---|
| `CpuExecutionTick`, `CpuSimulationSnapshot.ExecutionTick` | Domain/Cpu phát quan sát theo tick chạy thật của mô hình | Implemented |
| `ProcessWorkload`, `CpuMemoryWorkload`, `CpuMemoryInput` | Domain/CpuMemory mô tả input workload và cặp policy | Implemented |
| `ProcessPage`, `ScheduledPageAccess`, `CpuMemoryAccess`, `CpuMemorySnapshot` | Domain/CpuMemory sở hữu định danh trang, dữ liệu cầu nối, kết quả truy cập/frame | Implemented |
| `CpuPageTraceAdapter` | Domain/CpuMemory chuyển CPU timeline sang trace trang, ánh xạ và giải mã ranh giới | Implemented |
| `CpuMemoryModule` | Domain/CpuMemory tạo phiên liên hợp, nhận hai `ISimulationModule` qua constructor và ghép kết quả theo sequence | Implemented |
| Constructor của `CpuSchedulingModule` và `VirtualMemoryModule` | Nhận danh sách Strategy đăng ký bổ sung theo khóa `Algorithm`. Trùng khóa thay policy đã có ở mô-đun; khóa đăng ký mới gọi được từ API headless. | Implemented |
| `CpuMemoryStudy`, `CpuMemoryComparison`, `CpuMemoryRun`, `CpuMemoryComparisonStep`, `CpuMemoryStudyResult` | Application chạy so sánh và tạo playback đồng bộ bốn tổ hợp | Implemented |
| `CpuMemoryScenario`, `CpuMemoryBenchmark`, `CpuMemoryBenchmarkRow`, `CpuMemoryFiles` | Application sở hữu schema JSON và phép chiếu CSV định dạng invariant | Implemented |
| `CpuMemoryViewModel`, `CpuMemoryOverviewModel`, `CpuMemoryKpi`, `CpuMemoryLegend`, `CpuMemoryLogRow`, `CpuMemoryPreset` | WPF sở hữu lệnh, I/O cục bộ, projection và lắng nghe `PlaybackController.SnapshotUpdated` | Implemented |
| `CpuMemoryView`, `CpuMemoryOverview`, `CpuMemoryGantt`, `CpuMemoryKpiTable` | WPF trình bày cấu hình, playback, Gantt cùng trục, KPI, nhật ký và benchmark. PNG render lại overview từ cùng model tại cursor. | Implemented |

### Use case và nghiệm thu

Nạp một trong sáu preset, sửa workload, mở JSON, tạo bảng so sánh, phát/tạm dừng, tiến/lùi một bước, tua, về đầu, đổi tốc độ, xem Gantt/KPI/nhật ký, xuất bước hiện tại và đo/xuất benchmark. `assets/presets` chứa cấu hình và đối chứng tính tay. `assets/config/benchmark.json` đặt bốn N, seed, warm-up qua lần so sánh đầu và số lượt đo sau warm-up. Với mỗi tổ hợp, đo trung vị wall-clock của `CreateSession` bằng Stopwatch, gồm dựng snapshot, cộng thêm thời gian validate nội bộ và chuyển đổi trace. Benchmark tách thời gian ảo, lỗi trang và thời gian thật; WPF chạy việc dựng so sánh/benchmark qua `Task.Run`.

| Ca | Điều kiện đạt |
|---|---|
| Đối chứng 2×2 tick, một frame, quantum 1 | FCFS có PID P1,P1,P2,P2 và 2 fault. RR có P1,P2,P1,P2 và 4 fault. VPN 0 của hai tiến trình vẫn là hai trang. |
| Địa phương, hai frame | Chuỗi 0,1,0,2,0,1 của một PID cho FIFO 5 fault và LRU 4 fault. Tại truy cập thứ tư, FIFO đẩy 0 và LRU đẩy 1. |
| Biên liên phân hệ | Idle/overhead không tạo tham chiếu. Overhead phân số dịch timestamp. Mọi phép đổi policy, load preset, back/reset và tái lập JSON giữ các bất biến trên. |
| Xuất tại bước k | `trace.csv` có 4k lượt; `summary.csv` có bốn dòng tại k. `comparison.png` có cùng Gantt và KPI với UI. Mở lại `scenario.json` đưa cursor về k. |
| Lỗi đầu vào | Tạo so sánh với frame 0 trả lỗi có kiểu. Phiên đã gắn được giữ lại. |

Sơ đồ `cpu-memory-sequence.puml` theo call flow từ WPF đến domain và hai mô-đun. `cpu-memory-state.puml` theo trace, tra trang, nạp trang và playback. `simulation-sequence.puml` mô tả Catalog gọi `CreateSession` và chính module gọi `Validate`.

