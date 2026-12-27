# OS Simulation Studio

Ứng dụng mô phỏng lập lịch CPU, đồng bộ tiến trình, cấp phát tài nguyên Banker, bộ nhớ ảo và thí nghiệm liên hợp **CPU → Bộ nhớ** — hỗ trợ **cả Windows lẫn Linux** với hai đầu giao diện đồng bộ kiến trúc 3 tầng:
- **`src/OsSim.Avalonia` (`net10.0`)**: Chạy native trên **Linux, Windows và macOS**.
- **`src/OsSim.Wpf` (`net10.0-windows`)**: Đầu giao diện chuyên biệt cho **Windows** (đã bật `EnableWindowsTargeting` để solution vẫn đọc/build test sạch trên Linux).

## Chạy nhanh đa nền tảng

### Linux / macOS (Avalonia)
```bash
./scripts/run-avalonia.sh
# hoặc:
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
```

### Windows (Avalonia hoặc WPF)
```powershell
.\scripts\run-windows.ps1 -Ui avalonia   # hoặc -Ui wpf
# hoặc:
dotnet run --project src/OsSim.Wpf/OsSim.Wpf.csproj
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
```

### Kiểm thử headless (Linux & Windows)
```bash
dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj
dotnet test tests/OsSim.Application.Tests/OsSim.Application.Tests.csproj
```

## Read first

Read [`docs/00-BASELINE.md`](docs/00-BASELINE.md) before changing code. It is the authoritative architecture and behavior specification. The root [`AGENTS.md`](AGENTS.md) enforces the read-first and change-synchronization rules.

## Solution map

| Project | Responsibility |
|---|---|
| `src/OsSim.Domain` | Simulation contracts, CPU/synchronization/Banker/memory rules, sessions, and snapshots. |
| `src/OsSim.Application` | Module catalog and application-facing session creation/use cases. |
| `src/OsSim.Wpf` | WPF views, MVVM view models, playback timer, and composition root. |
| `src/OsSim.Avalonia` | Cross-platform Avalonia views, view models, and composition root (Linux/macOS/Windows). |
| `tests/OsSim.Domain.Tests` | Algorithm, validation, state-transition, and session contract tests. |
| `tests/OsSim.Application.Tests` | Catalog and module wiring tests. |

## Build and run

Cần Windows và .NET SDK theo `global.json` (10.0.404). Chạy từ thư mục gốc, ở một bản sao nguồn sạch.

```powershell
dotnet build OsSim.slnx -c Release
dotnet test OsSim.slnx -c Release --no-build
dotnet run --project src/OsSim.Wpf/OsSim.Wpf.csproj -c Release --no-build
```

Các phiên chạy trong tiến trình ứng dụng, dùng thời gian ảo. Để tạo gói Windows chạy với **.NET Desktop Runtime 10** đã cài, giữ nguyên toàn bộ thư mục publish rồi chạy `OsSim.Wpf.exe`.

```powershell
dotnet publish src/OsSim.Wpf/OsSim.Wpf.csproj -c Release --no-build --no-self-contained -o output/publish
```

## Chạy thí nghiệm CPU → bộ nhớ

1. Chọn **CPU → Bộ nhớ** trên thanh bên. Ca **Đối chứng hai tiến trình** được nạp ban đầu. Có sáu preset đọc từ [assets/presets](assets/presets).
2. Bấm **Tiến** từng bước; dùng **Lùi**, **Đầu**, **Phát/Tạm dừng**, thanh tua hoặc nhịp phát. Ở bước 4, tùy chọn FCFS/FIFO, FCFS/LRU, RR/FIFO, RR/LRU có lần lượt **2, 2, 4, 4 lỗi trang**. Gantt hiển thị P1–P1–P2–P2 cho FCFS và P1–P2–P1–P2 cho RR. Hai tiến trình cùng tham chiếu VPN 0 trong không gian trang riêng.
3. Trong **Cấu hình workload**, sửa mỗi danh sách `pages`, thời điểm đến, `frameCount`, `timeQuantum` hoặc `contextSwitchOverhead`, rồi bấm **Tạo so sánh**. Mỗi phần tử trong `pages` là một tham chiếu và một tick thực thi. Thử `frameCount = 0` khi đang ở bước 4 để kiểm tra cảnh báo và việc giữ phiên.
4. **Xuất bước đang xem** tạo `trace.csv`, `summary.csv`, `comparison.png` và `scenario.json` trong một thư mục mới. Dùng **Mở JSON…** để dựng lại workload và khôi phục cursor `viewStep`. Tại bước k, trace có 4k dòng dữ liệu và summary có bốn dòng KPI. PNG hiển thị Gantt cùng KPI của bước k.
5. Mở **Benchmark bốn cỡ N**, bấm **Chạy benchmark** rồi **Xuất benchmark CSV…**. Tham số nằm trong [benchmark.json](assets/config/benchmark.json). Bản đã publish đọc `assets/config/benchmark.json` ngay bên cạnh executable, có thể sửa tệp này và đo lại từ giao diện.

### Kết quả benchmark tham chiếu

Đo ngày 20/11/2026 trên Windows 11, AMD Ryzen 7 H 260, bản Release. Mỗi N là tổng số lượt truy cập từ hai tiến trình. Dùng cùng workload cho bốn tổ hợp tại từng N, seed 4090, 4 frame, quantum 2, overhead 0,25 tick. Đo `CreateSession` bằng `Stopwatch`, lấy trung vị 7 lần sau một lượt warm-up mỗi N. Thời gian thực bao gồm dựng snapshot và ghép hai trace. Giá trị có thể thay đổi theo tải máy và GC.

| N | FCFS/FIFO | FCFS/LRU | RR/FIFO | RR/LRU | Thời gian ảo FCFS / RR (tick) |
|---:|---:|---:|---:|---:|---:|
| 32 | 14 lỗi / 0,420 ms | 16 / 0,524 ms | 24 / 0,653 ms | 24 / 0,621 ms | 32,25 / 35,75 |
| 64 | 25 / 0,689 ms | 25 / 0,687 ms | 44 / 0,817 ms | 42 / 0,885 ms | 64,25 / 71,75 |
| 128 | 52 / 1,974 ms | 49 / 1,650 ms | 88 / 1,859 ms | 87 / 2,130 ms | 128,25 / 143,75 |
| 256 | 89 / 4,348 ms | 98 / 3,719 ms | 183 / 17,047 ms | 181 / 5,874 ms | 256,25 / 287,75 |

Ở workload benchmark này, RR chuyển ngữ cảnh nhiều hơn và có nhiều lỗi trang hơn FCFS. FIFO và LRU đổi thứ hạng tùy dãy tham chiếu. Mức 17,047 ms ở một ô là số đo tại lần nghiệm thu. Bốn cỡ N và một lượt nghiệm thu chưa đủ để quy chênh lệch thời gian cho riêng thao tác chọn victim. Dựng trace sao chép lịch sử sự kiện theo prefix, nên kích thước snapshot lưu giữ có thể tăng bậc hai theo N.

## Kiểm tra và bàn giao

- Hợp đồng tick, ánh xạ, giới hạn và chủ sở hữu nằm ở [baseline §15](docs/00-BASELINE.md#15-thí-nghiệm-liên-hợp-cpu--bộ-nhớ-nhánh-c-n94). Luồng thực thi ở [cpu-memory-sequence.puml](docs/uml/cpu-memory-sequence.puml). Luồng trạng thái ở [cpu-memory-state.puml](docs/uml/cpu-memory-state.puml).
- [CpuMemoryStudyTests.cs](tests/OsSim.Application.Tests/CpuMemoryStudyTests.cs) kiểm chứng đối chứng, timestamp, FIFO/LRU, phiên nhập sai, rewind/reset, tái lập CSV, preset, seed và đăng ký Strategy. Chạy headless toàn solution. Số test xác nhận cho bản bàn giao là **45/45** (24 Domain, 21 Application).
- Điểm lắp ráp Strategy nằm ở [App.xaml.cs](src/OsSim.Wpf/App.xaml.cs). Hai mô-đun nhận danh sách policy qua constructor, bổ sung theo khóa `Algorithm`. Policy mới với khóa chưa dùng có thể chạy qua module API/headless. Màn hình thí nghiệm hiển thị bốn tổ hợp chuẩn. Test `New_policy_key_runs_via_registration_without_runner_changes` minh họa đăng ký một policy trang bổ sung.
- Điểm quan sát Debugger là đoạn tạo `CpuExecutionTick` trong `CpuSchedulingModule.BuildTrace`, chuyển đổi trong `CpuPageTraceAdapter.Translate`, chọn victim trong `VirtualMemoryModule.BuildTrace` và ghép tại `CpuMemoryModule.CreateSession`. `PlaybackController.SnapshotUpdated` cập nhật ViewModel trong lúc phát lại trace đã dựng.
- Fault-injection chạy trên bản sao sạch. Đổi `LoadedOrder` thành `LastAccessOrder` trong FIFO làm ca `Fifo_and_lru_evict_different_process_pages_after_a_hit` thất bại vì trang bị đẩy đổi từ VPN 0 sang VPN 1. Phục hồi mã và chạy lại cho kết quả PASS.
- Minh chứng cục bộ được tạo dưới `output/validation/cpu-memory/`. Bản sao nguồn sạch build trong **7,45 giây** với cache NuGet của máy kiểm định và cửa sổ bản publish mở sau khoảng **1,58 giây**. Xem `build.log`, `test.log`, `validated-tests/`, `launch.log`, `fault-red.log`, `fault-green.log`, `benchmark.csv` và gói `OsSim-Windows.zip`. Mẫu xuất sau nghiệm thu nằm trong `control/`. Mở JSON trên WPF trở lại bước 4 và ba tệp CSV/JSON giữa các lần xuất trùng SHA-256 theo `replay-check.log`. Các tệp dưới `output/` nằm ngoài Git.
- Kiểm tra lại ngày **01/12/2026** trên bản sao sạch của nhánh tích hợp từ `origin/main` (`1cae3d3`): Release build thành công trong **6,24 giây**, **0 cảnh báo/0 lỗi**; **45/45 test** (24 Domain, 21 Application) qua trong **3,10 giây**; publish Windows trong **0,93 giây**. Log mới và gói chạy ở `output/final-delivery/`, thư mục này không được commit.

Các kết quả trên là minh chứng triển khai và chạy thử sản phẩm. Đóng góp mã, lịch sử Git, Live OCP, Debugger, Fault-Injection và vấn đáp của từng thành viên cần được xác nhận bằng phần việc và buổi kiểm định thực tế của hai thành viên.

## Báo cáo và tự đánh giá

- [Báo cáo phân tích và kiểm chứng PDF](docs/report/OsSim-Bao-cao.pdf), cùng [nguồn LaTeX](docs/report/OsSim-Bao-cao.tex).
- [Bảng tự đánh giá 20 tiêu chí](docs/report/OS-Simulation-Studio-Tu-danh-gia.xlsx). Điểm là tự chấm dựa trên bằng chứng hiện có; phân công, lịch sử Git và trình diễn cá nhân chưa xác nhận được thì được ghi là việc cần bổ sung.

For presentation hierarchy, visual style, and animation behavior, see [`docs/01-UI-UX.md`](docs/01-UI-UX.md).

## Architecture diagrams

PlantUML sources live in [`docs/uml/`](docs/uml/). Update them with the baseline whenever a contract, class relationship, or user flow changes.

## Report bundle

The 40-slide presentation, first self-evaluation checklist, and the deck-generation source are in [`docs/report/`](docs/report/).
