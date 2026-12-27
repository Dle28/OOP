# Vấn đề cần xác minh qua kiểm thử

## V-UC06-01 — Kết quả GUI của preset Dining Philosophers Deadlock

**Quan sát:** Trong một phiên Avalonia/Linux đã ghi nhận trước đó, chọn preset **Triết gia (Deadlock)** nhưng mô phỏng đi đến bước 35 và báo hoàn tất bình thường. Ảnh `figures/uc-06-dining-philosophers.png` hiện có dùng preset an toàn ở bước 22, nên không phải minh chứng cho deadlock.

**Đối chiếu source:** `SynchronizationModule` đặt `IsDeadlocked` khi mô phỏng chưa hoàn tất và không còn actor ở trạng thái Ready. `SynchronizationSnapshot` đồng thời lưu `DeadlockCycles` do phân tích Wait-for Graph. Hai dữ liệu có liên quan nhưng không đồng nhất. Test source `SynchronizationTests.Naive_dining_philosophers_reports_a_deadlock_cycle` và `Resource_ordering_allows_philosophers_to_finish` có sẵn; kết quả PASS chưa được chạy lại trong đợt viết báo cáo này.

**Phạm vi sản phẩm:** UI cho phép chọn `NaiveLeftFirst` hoặc `ResourceOrdering` cho từng phiên. Chưa thấy luồng hiển thị kết quả hai mode song song trong ViewModel/UI; so sánh được mô tả là tạo hai phiên riêng và đối chiếu trace.

**Việc cần xác minh:** Chạy lại preset với cấu hình đúng, lưu cấu hình và chuỗi actor dispatch, ghi nhận `IsCompleted`, `IsDeadlocked`, `DeadlockCycles` và trạng thái actor tại điểm dừng. Nếu GUI hoàn tất bình thường, đối chiếu preset JSON, mode được áp dụng và hành vi của session trước khi nêu kết luận. Chỉ chụp ảnh deadlock khi giao diện thực sự hiển thị trạng thái đó hoặc chu trình RAG.

**Lần quan sát khi hoàn thiện Chương 4:** Avalonia/Linux hiển thị preset Triết gia (Deadlock) ở bước 23, đũa 4 do triết gia 4 giữ và 2/5 tác nhân sẵn sàng. Phiên còn tiến triển; ảnh không được gắn nhãn deadlock và không xác nhận chu trình Wait-for Graph.


## V-FR12-01 — Avalonia chưa có UI mở/xuất JSON cấu hình

**Đối chiếu:** WPF Setup Drawer có Import/Export JSON cho năm module. Avalonia `ScenarioSetupControl` không có binding import/export tương ứng; Application có serializer nhưng không phải bằng chứng UI.

**Ảnh hưởng:** FR-12 chưa đồng nhất giữa WPF và Avalonia. Không tự xem phần Avalonia là đã hoàn thiện.

**Việc cần xử lý:** Nếu yêu cầu nền tảng phụ phải có round-trip cấu hình, bổ sung/kiểm thử UI commands riêng trong giai đoạn sửa sản phẩm; ngoài phạm vi rà soát báo cáo này.

## V-FR15-01 — CPU benchmark chưa nối giao diện

**Đối chiếu:** `CpuBenchmarkService` hiện ở Application, nhưng không có ViewModel/UI command sử dụng service trong WPF hoặc Avalonia.

**Ảnh hưởng:** Benchmark CPU chưa thể chạy như chức năng UI. Không ghi FR-15 CPU benchmark là hoàn thiện.

## V-FR15-02 — Avalonia thiếu export kết quả CPU--Memory benchmark

**Đối chiếu:** Hai UI có tab benchmark bốn cỡ N; WPF có nút xuất CSV, Avalonia chưa có lệnh xuất. `BuildMilliseconds` là thời gian đồng hồ thực đo, không phải thời gian mô phỏng.

**Ảnh hưởng:** Khả năng lưu kết quả benchmark chưa tương đương; chưa có GUI evidence hoặc số liệu benchmark được lưu ở revision này.

## V-GUI-01 — Export chưa được xác minh qua hộp thoại lưu

**Quan sát:** Trong lượt hoàn thiện Chương 4, Avalonia được build và chạy trên Linux; tám UC được thao tác trực tiếp và ảnh thật đã chụp. Nút xuất CSV UC-08 đã được bấm khi kết quả Granted đang hiển thị, nhưng không thấy hộp thoại lưu, trạng thái hoàn tất hoặc tệp được tạo để kiểm tra. Nút CSV/JSON/PNG hiện diện trong các màn hình.

**Giới hạn kết luận:** Chương 4 chỉ ghi nhận các lệnh xuất xuất hiện trong UI, không xác nhận việc tạo nội dung CSV/JSON/PNG. WPF/Windows chưa được chạy. Không suy rộng bằng chứng runtime Avalonia thành xác nhận WPF.

**Việc cần xác minh:** Trên Avalonia và WPF, tạo kết quả thật cho từng phân hệ, dùng lệnh lưu, kiểm tra tệp CSV/JSON/PNG và nội dung; kiểm tra thêm import JSON cấu hình rồi áp dụng/tái lập. Chạy benchmark bốn cỡ N và hậu kiểm CSV riêng.
