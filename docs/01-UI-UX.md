# UI/UX và minh họa chuyển động

Tài liệu này mô tả cách áp dụng baseline vào giao diện WPF. `docs/00-BASELINE.md` vẫn là nguồn chuẩn cho hợp đồng mô phỏng và class ownership; thay đổi ở đây không tạo thêm luật Domain.

## Phong cách hiển thị

| Khu vực | Quy ước |
|---|---|
| Khung ứng dụng | Sidebar điều hướng năm màn hình và app bar thấp với badge đồng hồ ảo gọn. Workspace cuộn dọc liên tục: mô phỏng đang chọn chiếm vùng rộng bên trái, thẻ diễn giải cùng tối đa ba KPI nằm bên phải, gallery chuyển mô phỏng đặt sau nội dung. `MainWindowViewModel` giữ các phiên khi đổi phòng qua sidebar hoặc gallery. |
| Điều hướng | Phòng đang mở được đánh dấu bằng vạch màu và badge nổi bật ở sidebar; tile tương ứng trong gallery có nền nhấn và nhãn `ĐANG MỞ`. |
| Nền và bề mặt | Nền tím xám nhạt; primary indigo; xanh lá cho hit/hoạt động, đỏ cho fault/deadlock, cam cho chờ; bề mặt phẳng, Border/GroupBox bo nhẹ. |
| Nút chính | Một nút tạo mô phỏng trong nhóm cấu hình. Điều khiển còn lại dùng kiểu secondary. |
| Chữ | Segoe UI; tiêu đề module, mô tả ngắn, label; thuật ngữ CPU/TLB/FIFO giữ nguyên để thống nhất môn học. |
| Trạng thái | Luôn có nhãn văn bản; màu và animation chỉ hỗ trợ nhận biết, không là kênh thông tin duy nhất. |
| Mật độ | Tải sẵn một kịch bản nhỏ; thu gọn phần cấu hình và nhật ký; dành vùng đầu màn hình cho playback và visual mô phỏng. Thẻ bên phải dùng các hàng KPI gọn, đặt nhãn cạnh giá trị và chỉ giữ một dòng chi tiết. |
| CPU | Gantt chạy một hàng ngang toàn chiều rộng và có thể cuộn; màu theo PID thống nhất giữa Gantt, process card và ready queue. Bấm đoạn để tua tới cuối đoạn; chỉ hiện KPI tổng hợp khi trace hoàn tất. Quantum chỉ bật với Round Robin. |
| Kích thước | Màn hình cuộn khi thiếu chiều cao; input dùng WrapPanel/grid; chuỗi tham chiếu cuộn ngang; bảng và nhật ký có chiều cao gọn. |

## Phân cấp màn hình và lớp trình bày

```text
MainWindow
├── Sidebar ── MainWindowViewModel ── SimulationNavigationItem[]
├── App bar (tên phòng lab + thời gian ảo)
└── Workspace ScrollViewer
   ├── Workspace Grid
   │  ├── Cột chính rộng ── ContentControl / DataTemplate theo ActiveViewModel
   │  │  ├── CpuSchedulerView: CPU core / ready queue / tiến trình / Gantt
   │  │  ├── SynchronizationView: actor / resource / buffer / wait graph
   │  │  ├── BankerView: RAG rộng làm hình chính / ma trận thu gọn
   │  │  ├── VirtualMemoryView: tham chiếu / luồng dịch / RAM / swap
   │  │  └── CpuMemoryView: preset / playback / Gantt so sánh
   │  └── Thẻ bên phải (286 px): CurrentAction + tối đa ba KPI gọn
   └── Gallery “Khám phá mô phỏng khác” ── NavigateTo

Chi tiết theo màn hình:
├── CPU: preset và cấu hình trong Expander; Gantt ngang cuộn là vùng chính, segment có tooltip và bấm để tua;
│   core/process card/ready queue dùng màu PID nhất quán; KPI trống được ẩn tới khi trace hoàn tất
├── Đồng bộ: cấu hình trong Expander; bấm actor Ready để dispatch trực tiếp một bước
├── Banker: luôn dùng RAG dạng đồ thị cổ điển; process là nút tròn, resource là ô vuông có instance dạng chấm; hai loại cạnh đi theo dải cong riêng, nhãn chỉ hiện khi rê cạnh; node tự sắp xếp và có thể lọc Allocation/Need; ma trận Allocation/Max/Need, request test và step trace đặt trong các Expander
└── Bộ nhớ ảo: cấu hình trong Expander; bấm ô tham chiếu để tới lượt trong trace;
    bảng trang, TLB và nhật ký nằm trong các Expander thu gọn
```

Khi ứng dụng mở, mỗi ViewModel tạo một session mẫu xác định từ input mặc định. Mô phỏng ở trạng thái ban đầu và chờ người học bấm Phát hoặc Tiến bước; không tự chạy animation. Mục thiết lập được mở khi cần đổi kịch bản rồi tạo lại session. Trong đồng bộ, bấm thẻ actor Ready sẽ chọn actor đó và chạy một bước bằng playback hiện có. Trong bộ nhớ ảo, bấm ô tham chiếu sẽ tạm dừng rồi tua trace dựng sẵn tới vị trí được chọn. Các thao tác này không thêm luật mô phỏng mới.

`PlaybackControls` dùng chung cách bố trí kiểu trình phát video: Đầu, Lùi, Phát/Tạm dừng, Tiến; một timeline có nhãn vị trí bước; và thanh chỉnh nhịp phát. Trace dựng sẵn cho phép kéo timeline hoặc chọn ô tham chiếu để tua tới frame; `PlaybackController` đi qua session nhưng chỉ công bố snapshot ở đích để tránh phát dồn animation trung gian. Session tương tác chỉ công bố số bước đã đi và không cho tua tới tương lai chưa được tạo. Nhịp mặc định là 1.8 giây mỗi bước, có thể chỉnh từ 0.5 đến 5 giây; lời giải thích và KPI ngắn nằm trong thẻ bên phải vùng mô phỏng, pulse khi bước đổi và giữ nguyên khi tạm dừng.

Trong CPU, chọn một trong ba preset sẽ tạo session mới qua `SimulationCatalog`; cấu hình vẫn có thể chỉnh trong Expander. Gantt giữ một hàng ngang, cuộn khi lịch dài; mỗi segment ghi PID hoặc trạng thái, mốc bắt đầu/kết thúc và có tooltip thời lượng. Bấm segment tua playback tới ranh giới cuối của nó; `PlaybackController` chỉ công bố snapshot đích. Palette được gán theo thứ tự nhập và giữ nhất quán ở process card, ready queue và Gantt. Khi trace chưa hoàn tất, sidebar chỉ giữ số lượt chuyển ngữ cảnh đang có; KPI trung bình và sử dụng CPU xuất hiện khi đủ kết quả. Quantum bị vô hiệu hóa ngoài Round Robin.

## Minh họa theo snapshot

| Mô-đun | Dữ liệu quyết định visual | Cách minh họa |
|---|---|---|
| CPU | `RunningProcessId`, `DispatchingProcessId`, `ReadyQueue`, `Time`, process state và metrics | Gantt có đoạn CS theo overhead; utilization tính CPU execution và overhead; bộ đếm CS lấy từ snapshot. |
| Đồng bộ | `LastDispatchedActorId`, `StepNumber`, `WaitForGraph`, resource/buffer snapshot | Actor vừa dispatch pulse; thẻ có trạng thái bằng chữ; RAG chiếu actor yêu cầu resource và resource đang do actor giữ; deadlock cycles lấy từ snapshot. |
| Banker | `Available`, `Work`, `Processes[].Allocation/MaxDemand/Need`, `SafeSequence`, request result | RAG ba dải: resource chia cân bằng thành cột trái/phải, process nằm giữa. Thứ tự process/resource được tối ưu từ topology ban đầu và giữ ổn định trong playback; điểm nối của process được chia riêng trên hai cạnh trái/phải để các đường không dồn vào một phía. Nhãn chỉ hiện khi rê, tooltip giữ chiều và giá trị đầy đủ. Cạnh liền `R → P` là Allocation; cạnh đứt `P → R` là Need claim, không phải request đang chờ. Process hoàn tất pulse và hiện thứ tự an toàn. Tất cả chỉ chiếu snapshot Domain; request test không đổi phiên đang phát. |
| Bộ nhớ ảo | `AccessIndex`, `Outcome`, `Metrics`, VPN/offset/frame/address, `SwapPages` | Dòng tham chiếu ghi hit/fault; frame và swap disk phản ánh page replacement/swap I/O; pipeline có trạng thái và bước bỏ qua. |

`SimulationActionNarrator` ở WPF ánh xạ event mới nhất thành `SimulationActionVisual` gồm bước, tên hành động, mô tả từ Domain và phần giải thích ngắn. Đây là projection cho học tập, không phải luật mô phỏng; ViewModel thông báo binding khi snapshot đổi để lời giải thích đi cùng actor/frame/segment vừa được pulse.

`BankerRagProjector` tách bố cục RAG khỏi `BankerViewModel` và chỉ chiếu snapshot, không tính lại safety algorithm. Process hiển thị bằng nút tròn ở cột giữa; resource hiển thị bằng ô vuông có chấm instance, chia đều sang hai cột ngoài theo thứ tự đã tối ưu. Mỗi resource vẽ tối đa 24 chấm, phần còn lại ghi thành `+n`. Thứ tự nút được giữ ổn định trong playback. Các cạnh của process được chia riêng theo cột resource bên trái hoặc bên phải; Resource → Process và Process → Resource tiếp cận process từ hai phía, giảm việc chồng đường ở cùng một cổng. Allocation uốn lên, Need claim uốn xuống; hover một cạnh thì cạnh được nhấn và nhãn `A n`/`N n` mới hiện ra. Hai checkbox lọc riêng mỗi loại cạnh; bật cả hai khôi phục RAG đầy đủ. Need là claim theo nhu cầu tối đa, không phải request đang chờ.

Khi playback tới một `SAFE_STEP`, các hạt trên cạnh Need chạy ngược từ tài nguyên vào tiến trình để minh họa `Need ≤ Work`. Sau khi hạt tới, tiến trình pulse; tiếp đó hạt trên cạnh Allocation chạy ngược từ tiến trình về tài nguyên để minh họa lượng Allocation được trả vào Work. Cạnh của tiến trình vừa hoàn tất được giữ mờ trong lúc chuyển động rồi được bỏ ở bước sau. Hạt biểu diễn luồng minh họa, còn lượng Need/Allocation chính xác vẫn có trong tooltip cạnh và các chấm instance trong node. Không có hạt chạy khi safety check thất bại. Animation WPF chỉ bám vào `StepNumber` và snapshot Domain; nó không cấp phát tài nguyên hay sửa session. Ma trận Allocation/Max/Need riêng vẫn thu gọn để tra cứu.

Chỉ trình bày số liệu có trong hợp đồng hiện tại. Banker dùng safety algorithm độc lập, còn deadlock wait-for graph của mô-đun đồng bộ vẫn lấy từ snapshot actor/resource. Swap chỉ theo dõi trang bị đưa ra hoặc nạp lại; mô hình chưa mô phỏng dữ liệu byte, thao tác ghi hay dirty bit.

### Quy tắc animation

- `PulseAnimation.PulseVersion` là attached property ở lớp WPF. Lời dẫn lấy phiên bản từ event hiện tại; ViewModel chiếu thay đổi snapshot sang các visual bị tác động. Domain không gọi animation, dispatcher hoặc timer trình bày.
- `EdgeTravelAnimation` nội suy một ellipse dọc `PathGeometry` khi `MotionVersion` đổi; chiều chạy và pha trễ lấy từ Banker projection. Hạt Need đến trước pulse hoàn tất; hạt Allocation quay về Work sau pulse.
- Mỗi pulse phóng to tối đa 6% rồi trở lại trong 150 ms mỗi chiều; không lặp liên tục và không thay đổi thời gian mô phỏng.
- Thanh tiến độ CPU nội suy trong 220 ms tới tỷ lệ mới; hiệu ứng chỉ làm mượt giá trị hiển thị, không thay đổi tốc độ hay kết quả mô phỏng.
- Tự động phát chỉ tạo pulse khi snapshot đổi. Pause không tạo chuyển động mới; step backward làm visual phản ánh snapshot cũ.
- Tôn trọng `SystemParameters.ClientAreaAnimation`; nếu Windows tắt animation vùng nội dung thì visual vẫn giữ nguyên label/trạng thái nhưng không scale.
- Màu, kích thước và pulse không được làm mất chỉ báo bằng chữ. Trạng thái trong bảng/nhật ký vẫn là nguồn giải thích.
- Thẻ diễn giải luôn hiển thị kể cả khi Windows tắt animation; nó mô tả snapshot hiện tại và không tự tiến bước.
- Playback timeline phản ánh cursor của session: trace dựng sẵn cho phép tua theo bước; trace tương tác không giả định trước số bước và giữ slider ở trạng thái không tua được.

## Sơ đồ liên quan

Màn hình **CPU → Bộ nhớ** có sáu nút preset, cấu hình JSON thu gọn, playback chung và lệnh xuất cạnh playback. Gantt có bốn hàng trên cùng trục tick ảo, chú giải theo PID, idle và chuyển ngữ cảnh; bảng KPI phản ánh đúng cursor theo thứ tự tổ hợp. Nhật ký hiển thị bước mới trước, PID/VPN, thời điểm bắt đầu, hit/fault, frame và trang bị thay. Bảng benchmark ở vùng thu gọn, tách cột thời gian ảo và trung vị thực. PNG render phần tổng quan Gantt và KPI cùng bước đang xem.

- `docs/uml/ui-hierarchy.puml`: phân cấp cửa sổ và trách nhiệm các view.
- `docs/uml/ui-animation-sequence.puml`: luồng snapshot tới pulse presentation.
- `docs/uml/components.puml`: ranh giới WPF/Application/Domain.
- `docs/uml/classes.puml`: contract, module và model hiển thị.

