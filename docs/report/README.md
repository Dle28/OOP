# Báo cáo OS Simulation Studio

Thư mục này chứa bộ slide 40 trang, checklist tự đánh giá ban đầu, nguồn tạo slide, workbook tự đánh giá và báo cáo LaTeX/PDF về sản phẩm.

## Bộ slide 40 trang

`OsSim_Bao_cao_40_slide_hoan_chinh.pptx` là bộ slide trình bày. `Checklist_tu_danh_gia_lan_1.pdf` ghi lại checklist tự đánh giá. Checklist tổng hợp bằng chứng đã được xem xét, không khẳng định test suite đã chạy hoặc đạt.

Nguồn tạo slide nằm trong `build_deck.mjs`. Generator dùng package `@oai/artifact-tool` và presentation skill đã cài. Đặt `PRESENTATIONS_SKILL_DIR` tới thư mục skill trước khi chạy. File trung gian được ghi dưới `.build-validation/report-40-slides/`.

## Báo cáo LaTeX và workbook

`OsSim-Bao-cao.tex` là file chính của báo cáo LaTeX. `OsSim-Bao-cao.pdf` là bản PDF kèm theo. `OS-Simulation-Studio-Tu-danh-gia.xlsx` là workbook tự đánh giá theo 20 tiêu chí, có minh chứng và việc cần xác nhận. Điểm trong workbook là ước lượng nội bộ, không phải kết quả của giảng viên. Lịch sử Git và phần thực hành cá nhân chỉ được ghi nhận khi có xác nhận từ người thực hiện.

Các phần LaTeX đi kèm mô tả đặc tả CPU–bộ nhớ, kiến trúc và UML, truy vết, số đo, ma trận tiêu chí và kịch bản bảo vệ. Sơ đồ trong PDF được biên dịch từ TikZ trong `architecture.tex` và `behavior.tex`. UML chuẩn của sản phẩm nằm ở `../uml/`.

### Biên dịch PDF

Chạy từ thư mục gốc bằng PowerShell, với XeLaTeX và các phông Arial, Consolas.

```powershell
$osSimReportBuild = Join-Path $env:TEMP 'ossim-report-pdf'
New-Item -ItemType Directory -Path $osSimReportBuild -Force | Out-Null
Push-Location docs/report
try {
    1..2 | ForEach-Object {
        xelatex -interaction=nonstopmode -halt-on-error "-output-directory=$osSimReportBuild" OsSim-Bao-cao.tex
        if ($LASTEXITCODE) { throw 'XeLaTeX không biên dịch được báo cáo.' }
    }
} finally {
    Pop-Location
}
New-Item -ItemType Directory -Path 'output/pdf' -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $osSimReportBuild 'OsSim-Bao-cao.pdf') -Destination 'output/pdf/OsSim-Bao-cao.pdf'
```

## Cập nhật trước khi nộp

- Điền tên, MSSV, mã nhóm và repo thật trên bìa. Gắn revision hoặc checksum bản nộp vào `evidence.tex`.
- Chạy lại preset, benchmark, test, smoke và luồng WPF trên cùng bản nộp. Ghi điều kiện đo cùng CSV gốc. Thời gian thực thay đổi giữa các lượt chạy. Các chỉ số khoa học cần khớp khi cấu hình và môi trường sinh workload giống nhau.
- Cập nhật mục truy vết và ma trận khi thêm test hoặc có minh chứng UI. TC-01–11 là mã trong báo cáo, tên hàm tương ứng nằm trong `CpuMemoryStudyTests.cs`.
- Bổ sung lịch sử phân công và phần thực hành cá nhân từ công việc thực tế. Những thông tin này cần được xác nhận bởi các thành viên liên quan.