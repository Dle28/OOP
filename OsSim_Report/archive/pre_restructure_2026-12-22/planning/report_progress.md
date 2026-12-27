# Tiến độ báo cáo

Trạng thái cho phép: `NOT_STARTED`, `OUTLINED`, `WAITING_FOR_USER`, `DRAFTED`, `UNDER_REVIEW`, `APPROVED`.

Giai đoạn hiện tại: **BẢN THẢO SƠ BỘ — WPF/WINDOWS LÀ SẢN PHẨM CHÍNH, AVALONIA/LINUX LÀ PHIÊN BẢN BỔ TRỢ.** Mục 2.3 ở trạng thái `DRAFTED`; chưa có mục nào là `APPROVED`.

| Phần | Các mục đã đặt khung | Trạng thái | Ghi chú |
|---|---|---|---|
| Trang bìa | Tên đề tài, học phần và trường; placeholders cho nhóm, sinh viên, giảng viên | OUTLINED | Chờ UI-01 |
| Lời mở đầu | Tiêu đề phần | OUTLINED | Chưa viết nội dung |
| Danh mục từ viết tắt | Tiêu đề phần | OUTLINED | Chưa thêm thuật ngữ |
| Chương 1 | 1.1--1.5 theo cấu trúc đã thống nhất | OUTLINED | Chưa viết đoạn văn |
| Chương 2.1 | Yêu cầu chức năng, phi chức năng, Use Case và đặc tả UC-07 | DRAFTED | Đã rà soát theo quy ước WPF chính/Avalonia bổ trợ và biên dịch XeLaTeX; còn thiếu log test, ảnh giao diện và kết quả thực nghiệm để bổ sung ở các phần sau. Chờ người dùng rà soát. |
| Chương 2.2 | Mô hình tiến trình, sáu policy lập lịch, chỉ số đánh giá | DRAFTED | Đã đối chiếu code và biên dịch XeLaTeX; cần rà soát học thuật và kiểm chứng thuật toán còn thiếu ở Chương 5. Chờ người dùng đánh giá. |
| Chương 2.3 | Producer--Consumer, Dining Philosophers, đồng bộ và Deadlock | DRAFTED | Đã điều chỉnh cách diễn giải trạng thái không thể tiếp tục tiến triển, cờ `IsDeadlocked` và bằng chứng chu trình trong mô hình tài nguyên đơn-instance. Đã đối chiếu code và biên dịch XeLaTeX; các test còn thiếu được ghi cho Chương 5. Chờ người dùng rà soát. |
| Chương 2.4--2.6 | Các mục và tiểu mục đã thống nhất | OUTLINED | Chưa viết nội dung chi tiết |
| Chương 3 | 3.1--3.7 và các sơ đồ UML dự kiến | OUTLINED | Chưa dựng hình hoặc khẳng định pattern |
| Chương 4 | 4.1--4.7 | OUTLINED | Chưa viết mô tả implementation |
| Chương 5 | 5.1--5.8 | OUTLINED | Chưa đưa kết quả hoặc số liệu |
| Kết luận và hướng phát triển | Tiêu đề phần | OUTLINED | Chưa viết nội dung |
| Tài liệu tham khảo | BibLaTeX/Biber đã cấu hình | DRAFTED | Đã khai báo checklist và hướng dẫn MI4090 được trích trong mục 2.1. |
| Phụ lục A--D | Rubric, test, hướng dẫn, phân công/Git | OUTLINED | Chưa có dữ liệu chi tiết |

## Nguyên tắc tiếp tục

1. Trước khi viết một mục, đọc `planning/user_inputs.md` và `planning/requirements_traceability.md`.
2. Chỉ chuyển mục sang `DRAFTED` sau khi đã viết nội dung có căn cứ.
3. Chỉ chuyển sang `APPROVED` sau khi người dùng xác nhận.
4. Nếu mã nguồn thay đổi, nêu rõ phần nào trong các chương/bảng truy vết bị ảnh hưởng trước khi sửa.
