# UI/UX và minh họa chuyển động

Tài liệu này mô tả cách áp dụng baseline v1.4 vào giao diện thống nhất **Avalonia UI (`OsSim.Avalonia`, đa nền tảng Windows / Linux / macOS)**. `docs/00-BASELINE.md` vẫn là nguồn chuẩn cho hợp đồng mô phỏng và class ownership; thay đổi ở đây không tạo thêm luật Domain.

## Phong cách hiển thị (v1.4)

| Khu vực | Quy ước |
|---|---|
| Khung ứng dụng cố định 3 tầng | Sidebar điều hướng năm phòng thực hành (icon vector Path Geometry, bỏ số `01..05`). Bên phải bỏ ScrollViewer bao trùm toàn trang và bỏ gallery trùng lặp ở cuối trang; chia 3 tầng cố định: **Top bar** (tên phòng, Quiz toggle, nút `Thiết lập kịch bản`, badge đồng hồ ảo `t = ...`), **Playback bar ghim cố định** ngay dưới Top bar, và **thân 2 cột cố định chiều cao** (sân khấu mô phỏng cuộn nội bộ bên trái + thẻ sticky **ĐANG QUAN SÁT** rộng 304 px bên phải gồm tab `Quan sát & KPI` và `Nhật ký`). |
| Drawer Thiết lập kịch bản | Mở dạng panel trượt overlay bên phải (`ScenarioSetupControl`), không đẩy tụt sân khấu mô phỏng xuống dưới. Thay nhập liệu chuỗi/JSON thô bằng `DataGrid` sửa trực tiếp (CPU, CPU → Bộ nhớ), bảng ma trận Banker hợp nhất có kiểm tra `Allocation ≤ Max` tức thì theo từng dòng, các nút Preset nhanh, sinh ngẫu nhiên có Seed (gồm Locality of Reference cho Bộ nhớ ảo) và nút Nhập/Xuất JSON thống nhất. |
| Preset và tham số | Mỗi nhóm preset có tối đa một lựa chọn được đánh dấu bằng màu chủ đạo, chữ tương phản và viền rõ. Trạng thái chỉ đổi sau khi tạo mô phỏng thành công, khớp cấu hình đã áp dụng và được dùng chung giữa màn hình module với drawer. Trường cấu hình nêu đơn vị khi cần, tooltip giải thích tham số; dữ liệu dẫn xuất như Banker Need được trình bày chỉ đọc. |
| Icon & Visual Polish | Toàn bộ nút Sidebar, Playback (Reset, Back, Play, Pause, Forward), Alerts, Dice, Plus, Trash dùng icon vector từ `Icons.xaml`. Chuẩn hóa `ProgressBar` phẳng bo tròn cùng palette PID, thay `GroupBox` lồng nhau bằng `SurfaceCardStyle` phẳng và gắn chú giải (Legend) mini ngay cạnh tiêu đề đồ thị. |
| Playback timeline | Trace có số bước xác định hiển thị vị trí trên tổng số bước và cho tua trong toàn trace. Mô phỏng tương tác hiển thị vị trí cùng số bước lịch sử đã ghi, chỉ tua trong lịch sử và không biểu diễn lịch sử là phần trăm hoàn tất. Tua khôi phục snapshot chính xác; nút Tiến/Phát từ quá khứ thực thi tiếp theo quy tắc tạo nhánh của session. |
| CPU | Tab `Mô phỏng trực quan`: dải trạng thái gọn (Lõi CPU + Ready Queue + Process cards có nhãn P/Q/I/O) phía trên, biểu đồ Gantt `CpuTimelineGantt` toàn chiều rộng có thước trục thời gian ở cạnh dưới và kim chỉ thời gian ảo. Tab `So sánh đa thuật toán`: `CpuComparisonGantt` đối chiếu FCFS/SJF/SRTF/RR/MLFQ/Aging song song trên cùng bảng tiến trình. |
| Đồng bộ | Bỏ ComboBox `Actor:` dư thừa; giữ hướng dẫn bấm thẻ Actor Ready và nút `Chọn tự động`. Hỗ trợ 4 kịch bản (`Producer–Consumer`, `Dining Philosophers`, `Readers–Writers`, `Sleeping Barber`). Đồ thị chờ RAG vẽ bằng Canvas node–cạnh thực sự (`SynchronizationRagProjector`) kèm badge cảnh báo deadlock đỏ ngay trên đồ thị khi có chu trình. |
| Bộ nhớ ảo | Chuỗi tham chiếu ở trên cùng làm thanh nhảy bước; bên dưới là sơ đồ rẽ nhánh `VmTranslationDiagram` với mũi tên cong (`TLB Hit` đi tắt sang PFN, `PT Hit` bỏ qua Swap, `Page Fault` đi qua Swap/Replace). Đặt song song 3 cột **TLB | Bảng trang | Frame RAM + Swap Disk** cùng hiển thị bit `R / M (Dirty)`. |
| Banker | Tab `Đồ thị RAG tương tác` dùng toàn bộ chiều cao sân khấu cho RAG 3 dải kéo thả; tab `Ma trận & Thử Request` có vùng UC-08 riêng với PID lấy từ cấu hình đã áp dụng, thông tin Allocation/Max/Need, Available trước/sau, kết quả có sắc thái trạng thái và các nút xuất CSV/JSON/PNG chỉ mở sau khi kiểm tra request. |
| CPU → Bộ nhớ | Đồng nhất `Margin`, cỡ chữ tiêu đề, thẻ sticky `ĐANG QUAN SÁT` (CurrentAction + MetricCards + Pseudocode + Quiz) giống 4 phòng còn lại; tách `Benchmark bốn cỡ N` thành tab phụ riêng. |
| Học tập | Thẻ `ĐANG QUAN SÁT` tích hợp **Pseudocode Step-Highlighting** tô sáng bước thuật toán tương ứng event hiện tại và **Quiz nhanh** dự đoán/kiểm tra (bật/tắt từ Top bar). |

## Phân cấp màn hình

```text
MainWindow
├── Sidebar (224 px, vector icons) ── MainWindowViewModel ── SimulationNavigationItem[]
└── Workspace Grid (fixed 3 tiers)
    ├── Top Bar (56 px): Title + Subtitle + Quiz toggle + Thiết lập kịch bản + VirtualClockLabel
    ├── Pinned PlaybackControls (vector transport icons + timeline slider + speed + status)
    ├── Fixed-Height Split Body
    │   ├── Stage ScrollViewer (*) ── ContentControl / DataTemplate theo ActiveViewModel
    │   │   ├── CpuSchedulerView (Tabs: Mô phỏng trực quan | So sánh đa thuật toán)
    │   │   ├── SynchronizationView (Actors + Resources + Buffer/Chairs + RAG Canvas)
    │   │   ├── VirtualMemoryView (Ref strip + VmTranslationDiagram + 3 cols TLB/PT/RAM+Swap)
    │   │   ├── BankerView (Tabs: Đồ thị RAG tương tác | Ma trận & Thử Request)
    │   │   └── CpuMemoryView (Tabs: Mô phỏng so sánh | Benchmark bốn cỡ N)
    │   └── Sticky Inspector (304 px): Tabs [Quan sát & KPI | Nhật ký]
    │       ├── CurrentAction + MetricCards (thống nhất cả 5 phòng)
    │       ├── Pseudocode Step-Highlighting
    │       └── Optional Quiz Card
    └── Slide-over ScenarioSetupControl Drawer (540 px overlay)
```

Mọi quy tắc animation (`PulseAnimation`, `EdgeTravelAnimation`, `ProgressValueAnimation`) giữ nguyên: chỉ trình bày snapshot, không lặp vô hạn và tôn trọng `SystemParameters.ClientAreaAnimation`.

