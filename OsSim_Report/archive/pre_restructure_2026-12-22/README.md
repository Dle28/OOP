# OS Simulation Studio -- bộ khung báo cáo LaTeX

Dự án này chỉ thiết lập cấu trúc báo cáo theo 5 chương đã thống nhất. Hiện chưa viết nội dung chi tiết, chưa đưa kết quả thực nghiệm và chưa đánh dấu mục nào được duyệt.

## Cấu trúc

- `main.tex` điều phối trang bìa, phần đầu, 5 chương, kết luận, tài liệu tham khảo và phụ lục.
- `config/` tập trung gói LaTeX, định dạng và các macro.
- `frontmatter/`, `chapters/`, `backmatter/`, `appendices/` tách nội dung theo phần.
- `figures/` chứa hình thật từ ứng dụng/UML đã được xác minh.
- `tables/` dành cho bảng; ma trận truy vết ban đầu ở `planning/requirements_traceability.md`.
- `bibliography/references.bib` dùng BibLaTeX/Biber.
- `planning/` theo dõi rubric, tiến độ và thông tin cần người dùng cung cấp.

## Biên dịch

Cần XeLaTeX, `latexmk` và Biber. Tại thư mục dự án chạy:

```bash
latexmk -xelatex -interaction=nonstopmode -file-line-error -outdir=build main.tex
```

PDF đầu ra là `build/main.pdf`. Xóa file phụ trợ bằng:

```bash
latexmk -C -outdir=build main.tex
```

Không cần `--shell-escape`. Cấu hình dùng font TeX Gyre Termes có trong TeX Live, Unicode tiếng Việt qua XeLaTeX/Polyglossia. Lề, cỡ chữ và giãn dòng hiện là mặc định biên tập, chưa được xem là quy định chính thức của giảng viên.

## Thêm nội dung chương

1. Trước khi viết, đọc `planning/report_progress.md`, `planning/user_inputs.md` và hàng liên quan trong `planning/requirements_traceability.md`.
2. Đối chiếu mã nguồn/tài liệu/test được liệt kê trong bảng truy vết.
3. Chỉ thêm nội dung sau khi phân biệt được dữ kiện code, dữ liệu cần đo và phần cần người dùng xác nhận.
4. Giữ mỗi chương trong file `chapters/chapterNN.tex`. Chỉ tách mục nhỏ thành file riêng khi nội dung thực sự cần.
5. Cập nhật tiến độ sau khi soạn; chỉ đánh dấu `APPROVED` sau khi người dùng duyệt.

## Hình ảnh và bảng

- Lưu ảnh trong `figures/`, đặt tên dễ truy xuất, ví dụ `cpu-gantt-fcfs-step-05.png`.
- Chỉ dùng ảnh chụp/charts tạo từ phiên chạy thật. Ghi cấu hình, bước playback và nguồn tạo trong caption hoặc sổ thực nghiệm.
- Lưu bảng nội dung trong `tables/` khi bảng dài/tái sử dụng; dùng nhãn `\label{tab:...}` và tham chiếu bằng `\cref{tab:...}`.
- Thêm hình bằng `\includegraphics` trong môi trường `figure`, kèm `\caption` và `\label`.

## Tài liệu tham khảo

Thêm BibTeX entry đã xác minh vào `bibliography/references.bib`, trích dẫn bằng `\parencite{key}` hoặc `\textcite{key}`. Build với `latexmk` để chạy Biber tự động. Không thêm nguồn chỉ để làm đầy danh mục.

## Theo dõi rubric và phối hợp

- `planning/requirements_traceability.md` liên kết 20 tiêu chí rubric với chương, code và minh chứng còn thiếu.
- `planning/user_inputs.md` ghi từng thông tin cần người dùng cung cấp với trạng thái `NOT_REQUIRED`, `NEEDED`, `PROVIDED`, hoặc `VERIFIED`.
- `planning/report_progress.md` ghi trạng thái `NOT_STARTED`, `OUTLINED`, `WAITING_FOR_USER`, `DRAFTED`, `UNDER_REVIEW`, hoặc `APPROVED`.
- Rubric KHTT có các ngưỡng cho phương pháp số và phân công nhóm; cần xác nhận cách áp dụng cho OS simulator rời rạc trước khi viết kết luận tương ứng.
