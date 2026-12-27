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
├── global.json                        # Phiên bản SDK (10.0.404, rollForward: latestFeature)
├── src/
│   ├── OsSim.Domain/                  # Lõi thuật toán, hợp đồng, session, snapshot (net10.0)
│   ├── OsSim.Application/             # Catalog, so sánh, benchmark, xuất dữ liệu (net10.0)
│   ├── OsSim.Wpf/                     # Giao diện chính cho Windows (net10.0-windows)
│   └── OsSim.Avalonia/                # Giao diện bổ trợ đa nền tảng (net10.0)
├── tests/
│   ├── OsSim.Domain.Tests/            # 52 Unit Test tầng Domain
│   └── OsSim.Application.Tests/       # 45 Unit Test tầng Application
├── assets/
│   ├── presets/                       # 6 kịch bản JSON cho CPU–Memory (01–06)
│   └── config/benchmark.json          # Cấu hình benchmark CPU–Memory
├── scripts/
│   ├── run-avalonia.sh                # Chạy Avalonia trên Linux/macOS
│   ├── run-windows.ps1                # Chạy WPF hoặc Avalonia trên Windows
│   └── demos/                         # 3 script Python kiểm chứng độc lập (FCFS, FIFO/LRU, Banker)
├── docs/                              # Baseline kiến trúc, UI/UX và sơ đồ PlantUML
└── OsSim_Report/                      # Báo cáo bài tập lớn LaTeX (xem OsSim_Report/README.md)
```

## Yêu cầu môi trường

- **.NET SDK:** Theo `global.json` (`10.0.404`, `rollForward: latestFeature`).
  - *Lưu ý:* Nếu máy chỉ cài SDK nhánh khác (ví dụ `10.0.116` trên Linux), cần điều chỉnh `global.json` cục bộ hoặc dùng SDK tương ứng.
- **WPF (Windows):** Giao diện chính, yêu cầu Windows và **.NET Desktop Runtime 10**. Không chạy trực tiếp trên Linux.
- **Avalonia (Linux/macOS/Windows):** Giao diện bổ trợ dùng chung `OsSim.Domain` và `OsSim.Application`.
- **Python 3 (tùy chọn):** Chỉ dùng khi chạy các script tham chiếu trong `scripts/demos/`.

## Biên dịch và khởi chạy

Chạy tất cả lệnh từ thư mục gốc repository (`OOP/`).

### Avalonia (Linux / macOS)

```bash
./scripts/run-avalonia.sh
# hoặc:
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
```

### WPF (Windows PowerShell)

```powershell
dotnet build OsSim.slnx -c Release
dotnet run --project src/OsSim.Wpf/OsSim.Wpf.csproj -c Release
# hoặc dùng script:
.\scripts\run-windows.ps1 -Ui wpf
```

### Đóng gói bản chạy Windows (tùy chọn)

```powershell
dotnet publish src/OsSim.Wpf/OsSim.Wpf.csproj -c Release --no-self-contained -o output/publish
```

### Chạy kiểm thử tự động (Linux và Windows)

```bash
dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj
dotnet test tests/OsSim.Application.Tests/OsSim.Application.Tests.csproj
```

Kết quả kiểm thử đã chạy xác nhận: **97/97 PASS** (`OsSim.Domain.Tests`: 52/52 PASS; `OsSim.Application.Tests`: 45/45 PASS; 0 FAIL, 0 SKIP).

### Chạy script Python kiểm chứng độc lập

```bash
python3 scripts/demos/fcfs_scheduler.py
python3 scripts/demos/page_replacement.py
python3 scripts/demos/banker_safety.py
```

## Báo cáo LaTeX

Mã nguồn báo cáo và bản PDF nằm trong thư mục [`OsSim_Report/`](OsSim_Report/README.md).
- Bản PDF: `OsSim_Report/build/main.pdf` (72 trang).
- Tài liệu kiến trúc chi tiết: [`docs/00-BASELINE.md`](docs/00-BASELINE.md) và [`docs/01-UI-UX.md`](docs/01-UI-UX.md).

## Lưu ý hiện trạng

- `OsSim.Avalonia` đã build thành công ở chế độ Release (0 lỗi, 0 cảnh báo) và có ảnh minh họa vận hành trong báo cáo.
- `OsSim.Wpf` chưa được thực thi kiểm thử trực tiếp trên Windows trong môi trường Linux hiện tại.
- Thao tác hộp thoại lưu tệp (CSV/JSON/PNG) trên giao diện chưa được kiểm thử tự động.
