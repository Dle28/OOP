
# Nguồn báo cáo OS Simulation Studio

`OS-Simulation-Studio-Tu-danh-gia.xlsx` là bản tự kiểm theo 20 tiêu chí, có minh chứng và việc cần xác nhận. Điểm trong bảng là ước lượng nội bộ, không phải kết quả của giảng viên; phần lịch sử Git và thực hành của TV1/TV2 chỉ được xác nhận từ hoạt động thật.

PDF hiện hành đã biên dịch từ nguồn LaTeX là [OsSim-Bao-cao.pdf](OsSim-Bao-cao.pdf). Workbook và PDF này được giữ cạnh nguồn để tải trực tiếp từ repository.

`OsSim-Bao-cao.tex` là tệp chính. Các phần đi kèm là đặc tả CPU–bộ nhớ, kiến trúc và UML, truy vết, số đo, ma trận 20 tiêu chí và kịch bản bảo vệ. Sơ đồ trong PDF được biên dịch từ TikZ trong `architecture.tex` và `behavior.tex`. UML chuẩn của sản phẩm nằm ở `../uml/`.

## Biên dịch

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
- Chạy lại 6 preset, benchmark, test, smoke và luồng WPF trên cùng bản nộp. Ghi điều kiện đo cùng CSV gốc. Thời gian thực thay đổi giữa các lượt chạy. Các chỉ số khoa học cần khớp khi cấu hình và môi trường sinh workload giống nhau.
- Cập nhật mục truy vết và ma trận khi thêm test hoặc có minh chứng UI. TC-01–11 là mã trong báo cáo, tên hàm tương ứng nằm trong `CpuMemoryStudyTests.cs`.
- Bổ sung lịch sử phân công và phần thực hành cá nhân từ công việc thực tế. Những thông tin này do hai thành viên xác nhận.
