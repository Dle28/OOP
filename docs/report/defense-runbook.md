# Kịch bản bảo vệ trực tiếp (Defense Runbook) — Nhóm 94 (MI4090)

Tài liệu này giúp nhóm thực hiện nhanh và chính xác các hạng mục trực tiếp của tiêu chí **5.1** và **5.3** trong buổi bảo vệ **OS Simulation Studio** (`OsSim.Avalonia` + `OsSim.Application` + `OsSim.Domain`).

---

## 1. Phân công sở hữu kiểm thử (trích từ `git log` và xác nhận của nhóm)

Ánh xạ tài khoản Git đã xác nhận:
- **TV1 — Lê Hoàng Dũng (`202418879`):** `Laxurie`, `DungLee28` *(ghi chú: 1 commit lịch sử `01b3c25` mang tên `DungLee28` nhưng email `vxhaitdvbhp47@gmail.com`)*.
- **TV2 — Vũ Xuân Hải (`202418891`):** `HaiVX-47`, `Hai-VX47`.

Tổng hợp số ca kiểm thử (`[Fact]`/`[Theory]`):
- **TV1 đứng tên riêng:** **38 ca** (ngưỡng rubric: ≥ 9 ca/thành viên) + đồng tác giả 28 ca.
- **TV2 đứng tên riêng:** **20 ca** (ngưỡng rubric: ≥ 9 ca/thành viên) + đồng tác giả 18 ca.

| Project kiểm thử | Tệp kiểm thử | Số ca | Tài khoản Git | Thành viên phụ trách |
|---|---|---:|---|---|
| `OsSim.Domain.Tests` | `BankerTests.cs` | 7 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Domain.Tests` | `UpgradedFeaturesTests.cs` | 8 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Application.Tests` | `ApplicationUpgradesTests.cs` | 5 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Application.Tests` | `CpuBenchmarkServiceTests.cs` | 3 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Application.Tests` | `CpuMemoryStudyTests.cs` | 11 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Application.Tests` | `EndToEndFileExportTests.cs` | 4 | `Laxurie` | TV1 (Lê Hoàng Dũng) |
| `OsSim.Application.Tests` | `CrossModuleMockTests.cs` | 4 | `Laxurie` / Nhóm | Mock/Stub/Spy chéo CPU ↔ VM ↔ Banker ↔ Factory |
| `OsSim.Domain.Tests` | `PlaybackTimelineTests.cs` | 5 | `HaiVX-47` | TV2 (Vũ Xuân Hải) |
| `OsSim.Application.Tests` | `CpuComparisonExportServiceTests.cs` | 4 | `HaiVX-47` | TV2 (Vũ Xuân Hải) |
| `OsSim.Application.Tests` | `SimulationConfigurationStateTests.cs` | 6 | `HaiVX-47` | TV2 (Vũ Xuân Hải) |
| `OsSim.Application.Tests` | `SimulationResultExportServiceTests.cs` | 5 | `HaiVX-47` | TV2 (Vũ Xuân Hải) |
| `OsSim.Domain.Tests` | `CpuSchedulingTests.cs` | 7 | `DungLee28`, `Hai-VX47` | TV1 & TV2 |
| `OsSim.Domain.Tests` | `SynchronizationTests.cs` | 8 | `DungLee28`, `HaiVX-47`, `Hai-VX47` | TV1 & TV2 |
| `OsSim.Domain.Tests` | `VirtualMemoryTests.cs` | 10 | `DungLee28`, `Laxurie` | TV1 |
| `OsSim.Application.Tests` | `SimulationCatalogTests.cs` | 3 | `DungLee28`, `HaiVX-47` | TV1 & TV2 |

---

## 2. Kịch bản Live Fault-Injection (đỏ → xanh)

Chạy kiểm thử trước khi tiêm lỗi để chứng minh đang xanh:
```bash
dotnet test OsSim.slnx -c Release
```

**Bài diễn tập 1 — Thay đổi thứ tự FIFO của bộ nhớ ảo:**
1. Mở `src/OsSim.Domain/Memory/PageReplacementPolicies.cs`, tìm `FifoPageReplacementPolicy.SelectVictim`.
2. Đổi tạm chọn trang nạp **muộn nhất** (`MaxBy`) thay vì **sớm nhất** (`MinBy`).
3. Chạy `dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj -c Release --filter VirtualMemoryTests` → báo **FAIL (đỏ)**.
4. Khôi phục lại `git checkout -- src/OsSim.Domain/Memory/PageReplacementPolicies.cs` → chạy lại test → **100% PASS (xanh)**.

**Kết quả diễn tập thực tế (29/12/2026):**
- **Pha tiêm lỗi (đỏ):** `Failed: 2, Passed: 11, Total: 13 (117 ms)` — `Fifo_has_ten_faults_for_the_classic_three_frame_reference_string` (`Expected: 10, Actual: 9`) và `Evicting_a_page_invalidates_its_tlb_entry`.
- **Pha khôi phục (xanh):** `Failed: 0, Passed: 13, Total: 13 (102 ms)`.

**Minh chứng xuất PNG & Deadlock UC-06 (29/12/2026):**
- Xuất PNG thật qua `CpuComparisonGantt.RenderPng`: `OsSim_Report/evidence/chapter05/cpu-comparison-gantt.png` (`21 209 bytes`).
- Chụp trực tiếp `SynchronizationView` trạng thái `NaiveLeftFirst` Deadlock tại bước 15: `OsSim_Report/figures/evidence/uc06_dining_deadlock_full.png` (`1120×1170`, `DEADLOCK: TG 1 → TG 2 → TG 3 → TG 4 → TG 5 → TG 1`, **`KẸT VÒNG!`**) và bản cắt RAG `uc06_dining_deadlock.png` (`1088×488`).

**Bài diễn tập 2 — Bỏ kiểm tra `Request <= Need` trong Banker:**
1. Mở `src/OsSim.Domain/ResourceAllocation/BankerModule.cs`, tạm vô hiệu hóa nhánh kiểm tra vượt `Need`.
2. Chạy `dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj --filter Banker` → test báo **FAIL**.
3. Khôi phục file bằng `git checkout -- src/OsSim.Domain/ResourceAllocation/BankerModule.cs` → chạy lại → **PASS**.

---

## 3. Kịch bản Debug Call Stack xuyên phân hệ (`Avalonia → Application → Domain`)

**Luồng khuyến nghị (UC-08 — Banker Resource Request):**
1. Đã tạo sẵn cấu hình `.vscode/launch.json` và `.vscode/tasks.json` (`Debug OsSim.Avalonia (UC-08 Call Stack)`). Đặt 3 breakpoint tại đúng các dòng sau:
   - `src/OsSim.Avalonia/ViewModels/BankerViewModel.cs:307` (`var result = _catalog.TestBankerRequest(input, request);`)
   - `src/OsSim.Application/SimulationCatalog.cs:80` (`_banker.TestRequest(input, request);`)
   - `src/OsSim.Domain/ResourceAllocation/BankerModule.cs:194` (`var granted = safety.State == BankerRunState.Safe;`)
2. Mở VS Code → nhấn **F5** (chọn cấu hình `Debug OsSim.Avalonia (UC-08 Call Stack)`), mở **Khóa & Deadlock (Banker)** → áp dụng mẫu mặc định → bấm **Kiểm tra yêu cầu cấp phát**.
3. Chỉ rõ trên **Call Stack** hướng phụ thuộc đi từ `Presentation (OsSim.Avalonia)` → `Application (SimulationCatalog)` → `Domain (BankerModule)` và chứng minh thao tác chạy trên **bản sao độc lập**, không sửa phiên gốc. Thêm các biểu thức **Watch**: `request.ProcessId`, `request.Amounts`, `availableAfter`, `safety.State`, `safety.SafeSequence`, rồi chụp màn hình lưu tại `OsSim_Report/figures/evidence/uc08_debugger_breakpoint.png`.

---

## 4. Bộ câu hỏi hỏi chéo TV1 ↔ TV2

1. **Tại sao `OsSim.Domain` không được tham chiếu `Avalonia` hay `DispatcherTimer`?**
   → Để thuật toán hoàn toàn xác định, kiểm thử tự động được độc lập không cần GUI (`OsSim.Domain.Tests` chạy trong ~200 ms) và tái sử dụng trên mọi nền tảng.
2. **Nếu thêm một thuật toán lập lịch CPU mới, cần sửa những gì?**
   → Tạo lớp con kế thừa `CpuSchedulingPolicy` (`ICpuSchedulingPolicy`), đăng ký vào từ điển chính sách của `CpuSchedulingModule` và thêm giá trị hiển thị tương ứng trên UI (`Open/Closed Principle`).
3. **Điểm khác biệt giữa `TimelineSimulationSession<T>` và `ReplayableSimulationSession<T>` là gì?**
   → `TimelineSimulationSession<T>` lưu trước toàn bộ frame xác định (`CPU`, `VM`, `Banker`, `CPU–Memory`) cho phép tua trực tiếp mọi bước. `ReplayableSimulationSession<T>` dành cho mô phỏng tương tác (`Synchronization`), chỉ ghi lịch sử các bước đã chạy và cắt bỏ nhánh tương lai khi người dùng quay lại quá khứ rồi chọn tác nhân khác.
4. **Tại sao `UC-08` (Resource Request) không làm thay đổi phiên Banker đang phát lại?**
   → `BankerModule.TestRequest` sao chép trạng thái cấu hình đã áp dụng, giả lập cấp phát và chạy `FinalSnapshot` trên bản sao độc lập; trả về một trong bốn kết quả `InvalidInput`, `WaitForResources`, `WouldBeUnsafe`, hoặc `Granted`.
5. **Làm thế nào `CpuMemoryModule` tránh phụ thuộc cứng vào lớp cụ thể?**
   → Nhận hai phụ thuộc qua interface generic `ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot>` và `ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot>` (Dependency Inversion Principle).
6. **Vì sao nhóm chọn `OsSim.Avalonia` làm giao diện duy nhất của sản phẩm?**
   → Bảo đảm kiến trúc MVVM thống nhất, không trùng lặp mã giao diện và đồng bộ 100% tính năng (như `SyncRagLiveCanvas` bàn tròn *Bàn ăn* kéo thả) trên cả Windows, Linux và macOS.

---

## 5. Kịch bản luyện tập Live OCP (2–3 phút, tắt AI)

**TV1 (Lê Hoàng Dũng) — Thêm chính sách thay trang `LifoPageReplacementPolicy`:**
1. Mở `src/OsSim.Domain/Memory/PageReplacementPolicies.cs`, tạo lớp `LifoPageReplacementPolicy : IPageReplacementPolicy` chọn `occupiedFrames.MaxBy(frame => frame.LoadedOrder)!.Index`.
2. Không sửa `VirtualMemoryModule` hay `CpuMemoryModule` — truyền/đăng ký qua từ điển policy là chạy ngay.

**TV2 (Vũ Xuân Hải) — Thêm chính sách lập lịch CPU `LongestJobFirstPolicy`:**
1. Mở `src/OsSim.Domain/Cpu/CpuSchedulingPolicies.cs`, kế thừa `CpuSchedulingPolicy` và chọn `ready.OrderByDescending(p => p.BurstTime).First()`.
2. Không sửa `CpuSchedulingModule` hay vòng mô phỏng `TimelineSimulationSession<T>`.
