# Báo cáo bài tập lớn OOP — OS Simulation Studio (LaTeX)

Mã nguồn LaTeX cho báo cáo bài tập lớn môn **Lập trình hướng đối tượng (MI4090)** đề tài **OS Simulation Studio — Phần mềm mô phỏng các thuật toán hệ điều hành**.

- **Đơn vị:** Đại học Bách Khoa Hà Nội — Khoa Toán - Tin
- **Giảng viên hướng dẫn:** TS. Trần Ngọc Thăng
- **Nhóm thực hiện:** Nhóm 94 — Lê Hoàng Dũng (`202418879`), Vũ Xuân Hải (`202418891`)
- **Bản PDF đầu ra:** `OsSim_Report/main.pdf` (đồng bộ từ `build/main.pdf`, **86 trang**, khổ A4)

## Cấu trúc nội dung báo cáo

1. **Phần đầu báo cáo:** Trang bìa, Mục lục, Danh mục hình vẽ, Danh mục bảng biểu, **Danh mục thuật ngữ và từ viết tắt**, và **Tự kiểm chứng checklist và minh chứng** (20 tiêu chí `1.1–5.3`).
2. **Chương 1 — Khảo sát và xác định bài toán:** Bối cảnh, mục đích và phạm vi khảo sát, phân tích 4W+1H, khảo sát công cụ hiện có, mục tiêu và định hướng giải pháp.
3. **Chương 2 — Phân tích yêu cầu và chức năng hệ thống:** Yêu cầu `FR`/`NFR`, phân rã chức năng 6 cột ngang, biểu đồ Use Case, đặc tả 8 UC (`UC-01`–`UC-08`), **8 sơ đồ hoạt động dọc đánh số theo đặc tả** (`2.4`) và **4 sơ đồ tuần tự nghiệp vụ BCE** (`2.5`).
4. **Chương 3 — Phân tích đối tượng và thiết kế hệ thống:** Mô hình miền, kiến trúc 3 tầng thống nhất trên `OsSim.Avalonia`, **8 sơ đồ tuần tự kỹ thuật dùng tên lớp C# thực tế** (`UC-01`–`UC-08`), sơ đồ lớp tổng thể & chi tiết, OOP/SOLID/Design Patterns và thiết kế giao diện Avalonia UI.
5. **Chương 4 — Hiện thực hóa sản phẩm:** Giao diện tổng quan `OsSim.Avalonia`, minh chứng 8 Use Case, điều khiển Playback và xuất kết quả.
6. **Chương 5 — Kiểm thử và đánh giá hệ thống:** Unit Test (**108/108 PASS** gồm kiểm thử E2E, LSP và Mock/Stub/Spy chéo phân hệ), kiểm chứng thuật toán, benchmark CPU–Memory 16 điểm và đánh giá.
7. **Chương 6 — Kết luận và hướng phát triển:** Kết quả đạt được, hạn chế thực tế và hướng phát triển.
8. **Tài liệu tham khảo** (trang riêng, BibLaTeX + Biber).
9. **Phụ lục A — Một số ví dụ kiểm chứng thuật toán:** FCFS, FIFO/LRU và Banker.
10. **Phụ lục B — Hướng dẫn cài đặt và sử dụng chương trình:** Lệnh build/chạy **`OsSim.Avalonia`** trên Windows/Linux/macOS, Unit Test, thao tác cơ bản và **liên kết video hướng dẫn Google Drive (`B.4`)**.

## Biên dịch báo cáo

Yêu cầu **XeLaTeX** và **Biber**. Chạy tại thư mục `OsSim_Report/`:

```bash
xelatex -interaction=nonstopmode -output-directory=build main.tex
biber --output-directory build main
xelatex -interaction=nonstopmode -output-directory=build main.tex
xelatex -interaction=nonstopmode -output-directory=build main.tex
```
