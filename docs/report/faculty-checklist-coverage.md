# Đối chiếu hướng dẫn giảng viên với sản phẩm OS Simulation Studio

Ngày rà soát: 17-12-2026
Nguồn: `Checklist_BTL_KHTT_v2026.pdf`, `HuongdanXDKHTT_v2026.pdf`, mã nguồn và test trong repository.

## Phạm vi áp dụng

Rubric gốc viết cho nhóm Khoa học Tính toán hai sinh viên. Đề tài này là mô phỏng Hệ điều hành rời rạc. Các điều kiện về sai số tích phân, bước `h`, hội tụ nghiệm vi phân, chuẩn SI, ma trận kỳ dị, seed ngẫu nhiên và phân công hai thành viên không thể được suy ra hợp lệ từ hệ mô phỏng này. Bảng dưới đối chiếu yêu cầu chức năng có thể áp dụng vào sản phẩm và đánh dấu riêng phần cần xác nhận với giảng viên hoặc bằng chứng hoạt động nhóm.

## Đối chiếu rubric

| Mã rubric | Yêu cầu | Hiện trạng sau cập nhật | Trạng thái |
|---|---|---|---|
| 1.1 | Nhiều thuật toán lõi, nhiều use case, các phân hệ có liên hệ | CPU có FCFS, SJF, SRTF, Priority hai chế độ và RR. Bộ nhớ có FIFO, LRU, Optimal, Clock. 4 mô-đun CPU, đồng bộ, Banker và bộ nhớ chia sẻ playback/event; tuy nhiên chưa có workflow ghép cấu hình liên mô-đun | Một phần |
| 1.2 | Nhiều góc nhìn, so sánh phương pháp, xuất dữ liệu | UI có Gantt, queue, process cards, ma trận/RAG, frame/page table/TLB, wait graph. Benchmark mới so sánh 6 CPU policy trên cùng workload và hiển thị 6 preset. Kết quả xuất CSV/JSON kèm workload | Một phần |
| 1.3 | Tối thiểu 6 preset, nhiều cỡ N, ground truth và benchmark | Có 6 preset CPU với N = 4, 8, 12, 16, 32, 48, cho 36 lượt benchmark policy/preset. Chưa có ground truth độc lập cho mọi metrics và chưa benchmark liên mô-đun | Một phần |
| 1.4 | README, demo, clean-room, Git nhóm, phân công thành viên | README, slide và mã nguồn có trong repository. Video, thời gian clean-room, số commit yêu cầu và tỷ lệ `git blame` cần nhóm tự cung cấp bằng chứng | Cần minh chứng nhóm |
| 2.1 | Điều khiển playback, giao diện/đồ thị rõ ràng | Playback Start/Pause/Step/Back/Reset, chỉnh tốc độ và các trực quan hóa chuyên biệt đã có. Bảng benchmark thêm so sánh metric CPU | Đạt ở chức năng code |
| 2.2 | Dữ liệu biên, lỗi có kiểm soát, không để trạng thái lỗi lọt ra UI | Các module trả lỗi typed validation, test null payload và biên số lượng đã có; benchmark ghi nhận lỗi từng lượt thay vì làm hỏng toàn báo cáo | Đạt ở chức năng code |
| 2.3 | Cấu hình tái lập, benchmark chạy nền | Mô phỏng dùng workload xác định. Benchmark CPU chạy qua `Task.Run`; export JSON/CSV chứa workload và policy để có thể tái lập. Chưa có file config chung áp dụng cho 4 mô-đun | Một phần |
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

`CpuBenchmarkService` cung cấp sáu workload xác định với số tiến trình từ 4 đến 48. Mỗi workload chạy trên cả sáu thuật toán CPU. Bảng kết quả hiển thị thời gian chờ, quay vòng, đáp ứng, mức sử dụng CPU và thời gian benchmark. Chạy benchmark không chiếm UI thread. CSV có header và trường cấu hình workload được quote đúng chuẩn. JSON chứa workload cùng enum dưới dạng tên để người học đọc lại cấu hình.

Các test của benchmark kiểm tra 36 kết quả thành công, tối thiểu bốn cỡ N, mọi policy cùng nhận một process workload, và cấu hình trong file xuất đọc được. Thời gian đo phụ thuộc máy, do đó chỉ dùng để so xu hướng tương đối trên cùng môi trường, không phải ground truth tuyệt đối.

Sau khi thêm benchmark, Domain tests có 34 ca và Application tests có 6 ca. Tổng cộng 40 automated tests đang đạt. Build WPF với Windows targeting pack trên môi trường Linux thành công, không cảnh báo.

## Việc còn lại trước khi nộp

1. Hỏi giảng viên cách quy đổi rubric KHTT hai thành viên sang đề tài OS rời rạc, đặc biệt các mục benchmark chéo, ground truth và sai số/hội tụ.
2. Nếu giảng viên yêu cầu liên thông workflow, bổ sung preset có chuỗi CPU → synchronization → Banker → virtual memory, cùng định dạng cấu hình chung. Bản hiện tại chỉ benchmark CPU và không tuyên bố đã hoàn thành workflow này.
3. Tạo ma trận `TC-ID → yêu cầu → test → ảnh/video`, rồi điền tên hai thành viên, MSSV, phân công và xác nhận git blame từ lịch sử thật.
4. Quay demo 3–5 phút và diễn tập clean-room theo README trên máy khác.
5. Render toàn bộ PlantUML sau thay đổi và kèm ảnh ứng dụng chạy trên Windows vào báo cáo nộp.
