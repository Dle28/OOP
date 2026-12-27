# Thông tin cần người dùng cung cấp

Trạng thái được giới hạn theo quy ước dự án: `NOT_REQUIRED`, `NEEDED`, `PROVIDED`, `VERIFIED`.

## UI-01

- **Chương/Mục:** Trang bìa, Chương 1
- **Thông tin cần cung cấp:** Tên trường/đơn vị, mã nhóm hoặc lớp nếu cần, họ tên và MSSV thành viên, tên giảng viên hướng dẫn.
- **Lý do cần thông tin:** Các giá trị này không thể suy ra đáng tin cậy từ mã nguồn; rubric cũng để trống thông tin nhóm.
- **Nguồn hoặc tiêu chí liên quan:** Trang đầu `Checklist_BTL_KHTT_v2026.pdf`; placeholder trong `frontmatter/titlepage.tex`.
- **Hướng dẫn thực hiện:** Gửi nội dung chính xác muốn in trên trang bìa.
- **Trạng thái:** NEEDED

## TEAM-01

- **Chương/Mục:** 2.3, 3.5, 3.6, 5.1, 5.3, Phụ lục E
- **Thông tin cần cung cấp:** Phân công thực tế giữa các thành viên, phần việc mỗi người sở hữu và đóng góp Git cần dùng khi đối chiếu rubric.
- **Lý do cần thông tin:** Rubric yêu cầu truy vết phân công, git blame, đóng góp và hỏi đáp hai chiều; không thể suy ra trách nhiệm cá nhân chỉ từ kiến trúc hiện tại.
- **Nguồn hoặc tiêu chí liên quan:** Rubric `1.1`, `1.4`, `3.3`, `4.1`, `4.2`, `4.6`, `5.1`, `5.3`.
- **Hướng dẫn thực hiện:** Cung cấp bảng phân công đã thống nhất, gồm phân công tám Use Case (mỗi người tối thiểu bốn UC), và thông tin thành viên. Git log/blame sẽ được kiểm tra riêng khi viết phần tương ứng.
- **Trạng thái:** NEEDED

## SCOPE-01

- **Chương/Mục:** 2.8, 3.1, 5.4--5.5
- **Thông tin cần cung cấp:** Khi đối chiếu rubric cuối cùng, xác nhận cách áp tiêu chí KHTT về nghiệm chuẩn, sai số, hội tụ/điều kiện dừng và phân chia hai phân hệ đối với đồ án mô phỏng hệ điều hành rời rạc. Mục 2.2 hiện mô tả độ phức tạp và điều kiện kết thúc hữu hạn, không quy đổi sang hội tụ số học.
- **Lý do cần thông tin:** Rubric có ngưỡng dành cho phương pháp số và kiểm chứng hội tụ. Chưa có căn cứ để đồng nhất các tiêu chí này với so sánh chính sách/thuật toán OS.
- **Nguồn hoặc tiêu chí liên quan:** Rubric `1.1`, `1.3`, `3.1`, `3.3`, `5.2`.
- **Hướng dẫn thực hiện:** Xác nhận cách áp rubric đã trao đổi với giảng viên hoặc cung cấp hướng dẫn riêng cho đề tài.
- **Trạng thái:** NEEDED

## PLATFORM-01

- **Chương/Mục:** Toàn bộ báo cáo; ưu tiên Chương 2--5
- **Thông tin đã xác nhận:** WPF trên Windows là sản phẩm chính. Avalonia trên Linux là phiên bản bổ trợ, nhằm chạy ứng dụng trên Linux và minh họa khả năng tái sử dụng Domain/Application. Không yêu cầu hai UI có đầy đủ chức năng tương đương.
- **Lý do cần ghi nhận:** Làm căn cứ nhất quán khi mô tả, kiểm thử và đối chiếu rubric; chức năng chỉ có trên Avalonia không tự động được xem là hoàn thành trên WPF.
- **Trạng thái:** PROVIDED

## EVIDENCE-01

- **Chương/Mục:** 2.3, 4.5, 5.2--5.5
- **Thông tin đã cung cấp:** Ảnh thật từ Avalonia/Linux cho UC-01--UC-08 được lưu tại `figures/evidence/`. UC-01 dùng preset Cơ bản ở bước 5; UC-02 hiển thị Gantt sáu thuật toán và KPI; UC-03 chạy đến 12/12; UC-04 dùng workload Địa phương và tái sử dụng, fault penalty 4 tick, bước 6/6; UC-05 chụp buffer 1/3 ở bước 5; UC-06 chọn preset Triết gia (Deadlock), quan sát ở bước 23; UC-07 chụp Safe Sequence; UC-08 chụp P1 request `(0,1,0,0)` với kết quả Granted.
- **Giới hạn:** WPF/Windows chưa được chạy trực tiếp. Ở UC-06 phiên vẫn tiếp tục tiến triển nên ảnh chỉ cho thấy trạng thái actor/resource, không chứng minh deadlock. Đã thử bấm export CSV ở UC-08 nhưng không có hộp thoại lưu/tệp để hậu kiểm; chưa xác nhận file export.
- **Nguồn hoặc tiêu chí liên quan:** Rubric `1.2`, `2.1`; mã nguồn WPF/Avalonia trong OOP.
- **Trạng thái:** PROVIDED

## TEST-RESULT-01

- **Chương/Mục:** 5.2
- **Thông tin cần cung cấp:** Không cần người dùng cung cấp kết quả ngay. Trước khi viết Chương 5, cần chạy lại test và lưu log làm minh chứng của revision được báo cáo.
- **Lý do cần thông tin:** Có ghi nhận lần chạy trước đạt 62/62, nhưng log không được lưu kèm hồ sơ hiện tại nên chưa dùng làm kết quả xác thực trong nội dung báo cáo.
- **Nguồn hoặc tiêu chí liên quan:** `tests/OsSim.Application.Tests/`, `tests/OsSim.Domain.Tests/`, rubric 5.1--5.3.
- **Hướng dẫn thực hiện:** Trước khi viết Chương 5, chạy test từ commit/revision dùng để đóng báo cáo và lưu output lệnh.
- **Trạng thái:** NEEDED

## BENCH-RESULT-01

- **Chương/Mục:** 5.4--5.5
- **Thông tin cần cung cấp:** Kết quả benchmark thực tế nếu báo cáo dùng số liệu đo từ môi trường của nhóm thay vì chạy lại ở phiên viết.
- **Lý do cần thông tin:** Không được tự tạo số liệu. Kết quả phải gắn với cấu hình, dữ liệu, phiên bản và phần cứng thực tế.
- **Nguồn hoặc tiêu chí liên quan:** Rubric 1.3/5.2; `CpuMemoryStudy` và benchmark settings trong OOP.
- **Hướng dẫn thực hiện:** Ưu tiên chạy lại từ repo; lưu cấu hình N, seed, repetitions, frames, quantum, overhead, phần cứng và output.
- **Trạng thái:** NEEDED


## GUI-EXPORT-01

- **Chương/Mục:** 2.1, 4.4--4.5, 5.2--5.5
- **Thông tin còn cần xác minh:** Chạy WPF trên Windows và trực tiếp thử các nút xuất CSV/JSON/PNG, import/export JSON cấu hình, cùng CPU--Memory benchmark bốn cỡ N và xuất CSV.
- **Lý do:** Môi trường rà soát là Linux; WPF không chạy ở đây. Avalonia khởi chạy được nhưng Codex không có native GUI control/screenshot surface trong session này. Source binding không xác nhận file picker hoặc file contents runtime.
- **Nguồn/tiêu chí:** FR-12, FR-13, FR-15; rubric 1.2, 1.3, 2.1.
- **Trạng thái:** NEEDED
