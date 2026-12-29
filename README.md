# OS Simulation Studio

Ứng dụng desktop mô phỏng và trực quan hóa các thuật toán hệ điều hành, xây dựng cho **bài tập lớn môn Lập trình hướng đối tượng (OOP)**.

- **Đơn vị:** Đại học Bách Khoa Hà Nội — Khoa Toán - Tin
- **Giảng viên hướng dẫn:** TS. Trần Ngọc Thăng
- **Nhóm thực hiện:** Nhóm 94
  - Lê Hoàng Dũng — `202418879`
  - Vũ Xuân Hải — `202418891`

## Các phân hệ và Use Case

Hệ thống gồm năm phân hệ mô phỏng được tổ chức thành tám Use Case (`UC-01`–`UC-08`):

| Phân hệ | Use Case | Chức năng chính |
|---|---|---|
| **Lập lịch CPU** | UC-01, UC-02 | Mô phỏng và so sánh 6 thuật toán mặc định (FCFS, SJF, SRTF, RR, MLFQ, Aging) qua biểu đồ Gantt và các chỉ số. |
| **Quản lý bộ nhớ ảo** | UC-03 | Dịch địa chỉ, tra cứu TLB/bảng trang và thay thế trang (FIFO, LRU, Optimal, Clock, Enhanced Clock). |
| **Tích hợp CPU–Memory** | UC-04 | Kết hợp lượt thực thi CPU với truy cập trang, hỗ trợ `PageFaultPenalty = 0` và `> 0`, so sánh 4 tổ hợp (FCFS/RR × FIFO/LRU). |
| **Đồng bộ tiến trình** | UC-05, UC-06 | Mô phỏng Producer–Consumer, Dining Philosophers (hai chế độ lấy đũa) cùng bảng semaphore và đồ thị chờ. |
| **Thuật toán Banker** | UC-07, UC-08 | Kiểm tra trạng thái an toàn, tìm chuỗi an toàn và đánh giá yêu cầu cấp phát tài nguyên (`Resource Request`) trên bản sao cấu hình. |

## Cấu trúc repository

```text
OOP/
├── OsSim.slnx                         # Solution .NET 10
├── global.json                        # Phiên bản SDK (10.0.100, rollForward: latestFeature)
├── src/
│   ├── OsSim.Domain/                  # Lõi thuật toán, hợp đồng, session, snapshot (net10.0)
│   ├── OsSim.Application/             # Catalog, so sánh, benchmark, xuất dữ liệu (net10.0)
│   └── OsSim.Avalonia/                # Giao diện desktop đa nền tảng (net10.0)
├── tests/
│   ├── OsSim.Domain.Tests/            # 53 Unit Test tầng Domain
│   └── OsSim.Application.Tests/       # 55 Unit Test tầng Application
├── assets/
│   ├── presets/                       # 6 kịch bản JSON cho CPU–Memory (01–06)
│   └── config/benchmark.json          # Cấu hình benchmark CPU–Memory
├── scripts/
│   ├── run-avalonia.sh                # Chạy Avalonia trên Linux/macOS
│   ├── run-windows.ps1                # Chạy Avalonia trên Windows
│   └── demos/                         # 3 script Python kiểm chứng độc lập (FCFS, FIFO/LRU, Banker)
├── docs/                              # Baseline kiến trúc, UI/UX và sơ đồ PlantUML
└── OsSim_Report/                      # Báo cáo bài tập lớn LaTeX (xem OsSim_Report/README.md)
```

## Yêu cầu môi trường

- **.NET SDK:** Theo `global.json` (`10.0.100`, `rollForward: latestFeature`).
- **Avalonia (Windows / Linux / macOS):** Giao diện desktop duy nhất của sản phẩm, dùng chung `OsSim.Domain` và `OsSim.Application`.
- **Python 3 (tùy chọn):** Chỉ dùng khi chạy các script tham chiếu trong `scripts/demos/`.

## Biên dịch và khởi chạy

Chạy tất cả lệnh từ thư mục gốc repository (`OOP/`).

### Avalonia (Linux / macOS)

```bash
./scripts/run-avalonia.sh
# hoặc:
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
```

### Chạy trên Windows (PowerShell)

```powershell
dotnet build OsSim.slnx -c Release
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj -c Release
# hoặc dùng script:
.\scripts\run-windows.ps1
```

### Đóng gói bản chạy (tùy chọn)

```powershell
dotnet publish src/OsSim.Avalonia/OsSim.Avalonia.csproj -c Release --no-self-contained -o output/publish
```

### Chạy kiểm thử tự động (Linux và Windows)

```bash
dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj
dotnet test tests/OsSim.Application.Tests/OsSim.Application.Tests.csproj
```

Kết quả kiểm thử đã chạy xác nhận: **108/108 PASS** (`OsSim.Domain.Tests`: 53/53 PASS; `OsSim.Application.Tests`: 55/55 PASS; 0 FAIL, 0 SKIP).

### Chạy script Python kiểm chứng độc lập

```bash
python3 scripts/demos/fcfs_scheduler.py
python3 scripts/demos/page_replacement.py
python3 scripts/demos/banker_safety.py
```

## Video hướng dẫn và báo cáo LaTeX

- **Video hướng dẫn & minh họa:** [Thư mục Google Drive](https://drive.google.com/drive/folders/1EehD0hLQC8ux9bemZZvIsZWJvsy0zurX?usp=sharing)

Mã nguồn báo cáo và bản PDF nằm trong thư mục [`OsSim_Report/`](OsSim_Report/README.md).
- Bản PDF: `OsSim_Report/main.pdf` (86 trang, đồng bộ với `OsSim_Report/build/main.pdf`).
- Tài liệu kiến trúc chi tiết: [`docs/00-BASELINE.md`](docs/00-BASELINE.md), [`docs/01-UI-UX.md`](docs/01-UI-UX.md) và kịch bản bảo vệ [`docs/report/defense-runbook.md`](docs/report/defense-runbook.md).

## Lưu ý hiện trạng

- Dự án sử dụng duy nhất giao diện đa nền tảng `OsSim.Avalonia`, biên dịch sạch ở chế độ Release (0 lỗi, 0 cảnh báo) và đạt 108/108 Unit Test.
- Hộp thoại lưu tệp (CSV/JSON/PNG) trên giao diện chưa được kiểm thử tự động (phần ghi/đọc CSV/JSON trên đĩa đã được kiểm chứng qua `EndToEndFileExportTests`).
