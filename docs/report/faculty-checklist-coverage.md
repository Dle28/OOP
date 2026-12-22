# Đối chiếu hướng dẫn giảng viên với sản phẩm OS Simulation Studio

Ngày rà soát: 20-12-2026
Nguồn: `Checklist_BTL_KHTT_v2026.pdf`, `HuongdanXDKHTT_v2026.pdf`, mã nguồn và test trong repository.

## Phạm vi áp dụng

Rubric gốc viết cho nhóm Khoa học Tính toán hai sinh viên. Đề tài này là mô phỏng Hệ điều hành rời rạc. Các điều kiện về sai số tích phân, bước `h`, hội tụ nghiệm vi phân, chuẩn SI, ma trận kỳ dị, seed ngẫu nhiên và phân công hai thành viên không thể được suy ra hợp lệ từ hệ mô phỏng này. Bảng dưới đối chiếu yêu cầu chức năng có thể áp dụng vào sản phẩm và đánh dấu riêng phần cần xác nhận với giảng viên hoặc bằng chứng hoạt động nhóm.

## Đối chiếu rubric

| Mã rubric | Yêu cầu | Hiện trạng sau cập nhật | Trạng thái |
|---|---|---|---|
| 1.1 | Nhiều thuật toán lõi, nhiều use case, các phân hệ có liên hệ | CPU có FCFS, SJF, SRTF, Priority hai chế độ và RR. `CpuMemoryModule` truyền từng execution tick qua Adapter vào `VirtualMemoryModule`; UI so sánh FCFS/RR × FIFO/LRU trên cùng workload. Đồng bộ và Banker vẫn là các mô-đun riêng | Đạt với liên kết CPU–Memory; chưa có workflow xuyên cả bốn mô-đun |
| 1.2 | Nhiều góc nhìn, so sánh phương pháp, xuất dữ liệu | UI có Gantt, queue, process cards, ma trận/RAG, frame/page table/TLB, wait graph và màn hình CPU–Memory bốn tổ hợp. CPU–Memory UI xuất trace CSV, mở/lưu scenario JSON; PNG chưa được tích hợp vào màn hình | Một phần |
| 1.3 | Tối thiểu 6 preset, nhiều cỡ N, ground truth và benchmark | Có sáu preset CPU–Memory với expected page-fault totals, test đối chiếu cả sáu preset và conservation. `CpuMemoryStudy.Benchmark` chạy bốn cỡ N với seed/repetitions; benchmark chưa có UI và ground truth chỉ bao phủ các preset/test hiện có | Một phần |
| 1.4 | README, demo, clean-room, Git nhóm, phân công thành viên | README, slide và mã nguồn có trong repository. Video, thời gian clean-room, số commit yêu cầu và tỷ lệ `git blame` cần nhóm tự cung cấp bằng chứng | Cần minh chứng nhóm |
| 2.1 | Điều khiển playback, giao diện/đồ thị rõ ràng | Playback Start/Pause/Step/Back/Reset, chỉnh tốc độ và các trực quan hóa chuyên biệt đã có. Bảng benchmark thêm so sánh metric CPU | Đạt ở chức năng code |
| 2.2 | Dữ liệu biên, lỗi có kiểm soát, không để trạng thái lỗi lọt ra UI | Các module trả lỗi typed validation, test null payload và biên số lượng đã có; benchmark ghi nhận lỗi từng lượt thay vì làm hỏng toàn báo cáo | Đạt ở chức năng code |
| 2.3 | Cấu hình tái lập, benchmark chạy nền | Mô phỏng dùng workload xác định. CPU–Memory mở/lưu JSON scenario; API benchmark CPU và CPU–Memory nhận workload/config có seed. Chưa có một file config chung áp dụng cho cả bốn mô-đun | Một phần |
| 2.4 | Quy ước mã, DRY, không dead code | Có baseline, project boundary và interface dùng chung. Đánh giá phong cách tổng thể cần rà soát tiếp cùng toàn nhóm | Một phần |
| 3.1 | Mô hình miền và luồng dữ liệu có đặc tả | Baseline mô tả CPU, semaphore, Banker, paging, contract và luật deterministic | Đạt ở tài liệu/code |
| 3.2 | Value Object và class/domain đủ quy mô theo nhóm | Có record input/snapshot, typed errors, policies, sessions và projections. Đếm lớp theo rubric cần loại lớp UI sinh tự động và đối chiếu sơ đồ trước khi tự kê khai | Cần đối chiếu thủ công |
| 3.3 | Thuật toán lõi và điều kiện dừng | Có sáu policy CPU, bốn policy thay trang, safety algorithm Banker và hai kịch bản đồng bộ. Mỗi mô phỏng có điều kiện hoàn tất/boundary rõ | Đạt ở phạm vi đề tài |
| 4.1 | UML đồng bộ với code | `docs/uml/` có use case, component, class, sequence, state và UI hierarchy; benchmark mới được đăng ký ở baseline và sơ đồ | Đạt sau cập nhật, cần render đối chiếu |
| 4.2 | State/activity/sequence | Có state tiến trình, sequence tạo và chạy mô phỏng, các sơ đồ use case và UI flow | Đạt ở tài liệu |
| 4.3 | Tách Model–Solver–View | `Domain → Application → WPF`, Domain không tham chiếu WPF; benchmark orchestration thuộc Application | Đạt ở kiến trúc |
| 4.4 | Đóng gói, trừu tượng, đa hình | Snapshot bất biến, module contracts và strategy interfaces hỗ trợ thay policy | Đạt ở kiến trúc |
| 4.5 | Giao tiếp qua interface/event và injection | Application dùng factory/injection; ViewModel dùng catalog và playback events | Đạt ở kiến trúc |
| 4.6 | GoF và mở rộng | Strategy, Abstract Factory, Command và Observer có vai trò cụ thể. Chứng minh mở rộng tại runtime cần live demo | Một phần |
| 5.1 | Unit test AAA, mock, ma trận truy vết | Automated tests bao phủ CPU, synchronization, Banker, memory, benchmark và Application. Phân chia tác giả test và tỷ lệ mock theo thành viên cần minh chứng Git | Một phần |
| 5.2 | Kiểm chứng chuẩn, bất biến và so sánh | Có ca chuẩn Banker, policy replacement, quy tắc CPU và benchmark so sánh cùng input. Sai số/hội tụ liên tục không áp dụng. Chưa có ma trận truy vết đầy đủ cho từng tiêu chí giảng viên | Một phần |
| 5.3 | Fault injection, debugger và hỏi chéo | Regression tests kiểm tra một số lỗi đầu vào và policy. Fault injection live, call stack và phần hỏi đáp cần thực hiện lúc bảo vệ | Cần minh chứng bảo vệ |

## Chức năng bổ sung theo phần thiếu có thể áp dụng

`CpuBenchmarkService` cung cấp sáu workload xác định với số tiến trình từ 4 đến 48. Mỗi workload chạy trên cả sáu thuật toán CPU. `CpuMemoryStudy` nối CPU tick và page reference thật, rồi so FCFS/RR × FIFO/LRU cùng input; UI cung cấp sáu preset CPU–Memory, playback, scenario JSON và trace CSV. Benchmark CPU–Memory có API bốn cỡ N, seed, warm-up và median nhưng hiện chưa có điều khiển trong UI.

Các test kiểm tra benchmark CPU, bốn tổ hợp tích hợp, sáu preset với expected faults, conservation, replay, JSON và injection policy. Thời gian đo phụ thuộc máy, do đó chỉ dùng để so xu hướng tương đối trên cùng môi trường, không phải ground truth tuyệt đối.

Sau chỉnh sửa, Domain tests có 35 ca và Application tests có 27 ca; tổng cộng 62 automated tests PASS. `dotnet build OOP/OsSim.slnx --no-restore -m:1 -p:EnableWindowsTargeting=true` thành công trên Linux, 0 warning. Giao diện WPF cần chạy xác nhận trên Windows.

## Việc còn lại trước khi nộp

1. Hỏi giảng viên cách quy đổi rubric KHTT hai thành viên sang đề tài OS rời rạc, đặc biệt các mục benchmark chéo, ground truth và sai số/hội tụ.
2. Chạy màn hình CPU–Memory và xác nhận playback/open-save trên Windows; thêm PNG và benchmark controls vào UI nếu rubric chấm trực tiếp các chức năng xuất/benchmark ở giao diện. Liên kết synchronization/Banker vào workflow chung vẫn chưa triển khai.
3. Tạo ma trận `TC-ID → yêu cầu → test → ảnh/video`, rồi điền tên hai thành viên, MSSV, phân công và xác nhận git blame từ lịch sử thật.
4. Quay demo 3–5 phút và diễn tập clean-room theo README trên máy khác.
5. Render toàn bộ PlantUML sau thay đổi và kèm ảnh ứng dụng chạy trên Windows vào báo cáo nộp.
