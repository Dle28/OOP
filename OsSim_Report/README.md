# Báo cáo bài tập lớn OOP — OS Simulation Studio (LaTeX)

Mã nguồn LaTeX cho báo cáo bài tập lớn môn **Lập trình hướng đối tượng** đề tài **OS Simulation Studio — Phần mềm mô phỏng các thuật toán hệ điều hành**.

- **Đơn vị:** Đại học Bách Khoa Hà Nội — Khoa Toán - Tin
- **Giảng viên hướng dẫn:** TS. Trần Ngọc Thăng
- **Nhóm thực hiện:** Nhóm 94 — Lê Hoàng Dũng (`202418879`), Vũ Xuân Hải (`202418891`)
- **Bản PDF đầu ra:** `build/main.pdf` (**72 trang**, khổ A4)

## Cấu trúc nội dung báo cáo

Báo cáo gồm 6 chương chính, tài liệu tham khảo và 2 phụ lục:

1. **Chương 1 — Khảo sát và xác định bài toán:** Bối cảnh, mục đích và phạm vi khảo sát, phân tích 4W+1H, quy trình khảo sát, khảo sát công cụ hiện có, đầu ra cho bước phân tích, mục tiêu, phạm vi và định hướng giải pháp.
2. **Chương 2 — Phân tích yêu cầu và chức năng hệ thống:** Yêu cầu chức năng (`FR`), yêu cầu phi chức năng (`NFR`), sơ đồ phân rã chức năng, Use Case Diagram và đặc tả 8 Use Case (`UC-01`–`UC-08`).
3. **Chương 3 — Phân tích đối tượng và thiết kế hệ thống:** Mô hình miền, kiến trúc phân tầng, 8 Sequence Diagram (`UC-01`–`UC-08`), Activity & State Diagram, Class Diagram tổng thể và chi tiết, OOP/SOLID/Design Patterns và thiết kế giao diện MVVM.
4. **Chương 4 — Hiện thực hóa sản phẩm:** Giao diện tổng quan, minh chứng 8 Use Case, điều khiển Playback và xuất kết quả.
5. **Chương 5 — Kiểm thử và đánh giá hệ thống:** Kế hoạch kiểm thử, Unit Test (**97/97 PASS**), kiểm chứng thuật toán và ca biên, kiểm thử chức năng theo Use Case, thực nghiệm benchmark CPU–Memory và đánh giá.
6. **Chương 6 — Kết luận và hướng phát triển:** Kết quả đạt được, hạn chế thực tế và hướng phát triển.
7. **Tài liệu tham khảo** (BibLaTeX + Biber).
8. **Phụ lục A — Một số ví dụ kiểm chứng thuật toán:** FCFS, FIFO/LRU và Banker (đã đối chiếu với `OsSim.Domain`).
9. **Phụ lục B — Hướng dẫn cài đặt và sử dụng chương trình:** Yêu cầu môi trường, lệnh biên dịch/chạy WPF, Avalonia, Unit Test và quy trình thao tác cơ bản.

## Cấu trúc thư mục

```text
OsSim_Report/
├── main.tex                   # Tệp điều khiển chính
├── config/
│   ├── packages.tex           # Gói LaTeX (XeLaTeX, polyglossia, indentfirst, tikz, biblatex)
│   ├── formatting.tex         # Căn lề, header/footer, titlesec (unstarred \titlespacing)
│   └── commands.tex           # Thông tin trang bìa và macro dùng chung
├── frontmatter/
│   └── titlepage.tex          # Trang bìa (logo HUST, thông tin nhóm & GVHD)
├── chapters/                  # chapter01.tex – chapter06.tex
├── appendices/
│   ├── appendix_a_verify.tex  # Phụ lục A đang dùng trong PDF
│   ├── appendix_b_guide.tex   # Phụ lục B đang dùng trong PDF
│   └── appendix_[a-f].tex     # Bản phụ lục cũ (giữ lại trên đĩa, không import vào main.tex)
├── bibliography/
│   └── references.bib         # Nguồn tham khảo
├── figures/                   # Hình PNG, PDF và sơ đồ vector TikZ
├── evidence/chapter05/        # Log TRX và dữ liệu benchmark gốc
└── build/main.pdf             # PDF đã biên dịch
```

## Biên dịch báo cáo

Yêu cầu **XeLaTeX**, **Biber** và **latexmk**. Chạy tại thư mục `OsSim_Report/`:

```bash
latexmk -synctex=1 -xelatex -interaction=nonstopmode -file-line-error -outdir=build main.tex
```

Hoặc biên dịch thủ công theo thứ tự:

```bash
xelatex -synctex=1 -interaction=nonstopmode -output-directory=build main.tex
biber build/main
xelatex -synctex=1 -interaction=nonstopmode -output-directory=build main.tex
xelatex -synctex=1 -interaction=nonstopmode -output-directory=build main.tex
```

**Trên VS Code (LaTeX Workshop):** Cấu hình đã đặt sẵn tại `.vscode/settings.json` (`Ctrl+Alt+B` để biên dịch, `Ctrl+Alt+V` để mở PDF, `Ctrl+Click` để SyncTeX).

## Quy ước trình bày

- Dùng `\usepackage{indentfirst}` cùng `\titlespacing` (không dấu `*`) để thụt đầu dòng đoạn đầu sau mỗi tiêu đề.
- Các bảng dùng `longtable` với `\endhead` rỗng để không lặp lại dòng tiêu đề khi tách trang và không khóa cứng cả bảng bằng `samepage`.
- Toàn bộ báo cáo dùng thống nhất cách gọi **"bài tập lớn"**.
- Không tự tạo số liệu khảo sát, kết quả kiểm thử hoặc ảnh chụp giao diện chưa kiểm chứng.
