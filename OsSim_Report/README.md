# OS Simulation Studio -- bộ khung báo cáo LaTeX

Bản thảo sơ bộ được tổ chức lại thành sáu chương theo định hướng của báo cáo tham khảo, đồng thời điều chỉnh cho OS Simulation Studio. Chương 2 tập trung phân tích yêu cầu, chức năng và Use Case. Chương 3 tập trung thiết kế OOP/UML. Các tiêu đề và placeholder chưa đại diện cho nội dung đã hoàn thành hoặc tiêu chí đã đạt.

## Cấu trúc

- `main.tex` điều phối sáu chương, kết luận, bibliography và sáu phụ lục.
- `chapters/` chứa khảo sát, phân tích, thiết kế, hiện thực và đánh giá.
- `appendices/` dành cho rubric, giả mã/độ phức tạp, test, hướng dẫn, phân công/Git và khai báo AI.
- `planning/` chứa tiến độ, ma trận truy vết và thông tin cần xác nhận.
- `archive/pre_restructure_2026-12-22/` bảo toàn nguồn và PDF trước tái cấu trúc; không được import vào bản mới.

## Biên dịch

Cần XeLaTeX, `latexmk` và Biber. Tại thư mục dự án chạy:

```bash
latexmk -xelatex -interaction=nonstopmode -file-line-error -outdir=build main.tex
```

PDF đầu ra là `build/main.pdf`. Không cần `--shell-escape`.

## Nguyên tắc biên tập

- Đọc `planning/report_progress.md`, `planning/user_inputs.md` và hàng liên quan trong `planning/requirements_traceability.md` trước khi viết.
- Đối chiếu mọi mô tả implementation với revision của repository được dùng.
- Không tự tạo số liệu, kết quả test, ảnh chụp hoặc trạng thái PASS.
- Chỉ đánh dấu `APPROVED` sau khi người dùng duyệt.
- Báo cáo chính ưu tiên WPF/Windows; Avalonia/Linux là phiên bản bổ trợ theo thông tin đã xác nhận.
