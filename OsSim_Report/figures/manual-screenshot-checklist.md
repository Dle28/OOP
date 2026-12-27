# Checklist chụp ảnh giao diện OS Simulation Studio

## Tình trạng lần kiểm tra

Đã chụp trực tiếp cửa sổ Avalonia đang chạy trên Linux bằng XWayland/XTest, rồi kiểm tra các PNG. CUA không liệt kê được desktop, nên dùng XTest để điều khiển và ImageMagick `import` để chụp riêng cửa sổ ứng dụng. Ảnh không được dựng lại hoặc chỉnh sửa nội dung.

`dotnet run` chưa dùng được vì `global.json` yêu cầu SDK `10.0.404`, trong khi máy hiện có `10.0.116`. Đã chạy binary Avalonia build sẵn. Cài `xdotool` không thành công do xác thực sudo và DNS kho Ubuntu, nhưng XTest và ImageMagick đã có sẵn.

Các ảnh đã chụp:

- UC-01 `uc-01-cpu-scheduling.png` — preset Cơ bản, mô phỏng hoàn tất.
- UC-02 `uc-02-cpu-comparison.png` và `uc-02-cpu-comparison-kpi.png` — workload Cơ bản; ảnh thứ hai có vùng KPI sau khi cuộn.
- UC-03 `uc-03-virtual-memory.png` — preset Cổ điển (Belady), bước 12/13.
- UC-04 `uc-04-cpu-memory.png` — preset Địa phương và tái sử dụng, mô phỏng hoàn tất ở bước 6/6.
- UC-05 `uc-05-producer-consumer.png` — snapshot Producer–Consumer ở bước 4.
- UC-06 `uc-06-dining-philosophers.png` — preset Triết gia (An toàn), snapshot bước 22.
- UC-07 `uc-07-banker-safety.png` — trạng thái Banker an toàn, bước 5/5.
- UC-08 `uc-08-resource-request.png` — P1, request `0,1,0,0`, kết quả Granted.

Đã thử preset Triết gia (Deadlock), nhưng lần chạy quan sát được kết thúc bình thường với trạng thái Hoàn tất ở bước 35. Ảnh UC-06 hiện có minh họa kịch bản an toàn, không phải bằng chứng deadlock. Cần kiểm tra riêng preset/kịch bản deadlock trước khi kết luận đã xác minh trạng thái đó.

## Chuẩn chung khi chụp

1. Chạy Avalonia trên Linux bằng `dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj` sau khi dùng SDK tương thích, hoặc chạy binary đã build sẵn nếu phù hợp với môi trường.
2. Phóng to cửa sổ đủ để thấy nội dung chính. Đóng menu thả xuống, tooltip, hộp thoại lưu tệp và con trỏ khỏi vùng cần minh họa.
3. Trong thanh bên chọn module, mở **Thiết lập kịch bản**, chọn preset hoặc nhập dữ liệu, rồi bấm **Áp dụng & Tạo mô phỏng**. Chờ trạng thái cấu hình hiển thị đã áp dụng.
4. Chụp bằng screenshot hệ điều hành sau khi giao diện đã ổn định. Chỉ dùng ảnh chụp trực tiếp cửa sổ đang chạy.
5. Lưu PNG theo tên tệp ở từng UC bên dưới. Nếu nội dung vượt viewport, ưu tiên bố trí cửa sổ để phần kết quả quan trọng cùng hiện trong khung hình. Không ghép các ảnh khác thời điểm thành một ảnh.
6. Ghi lại preset/cấu hình đã dùng và, với ảnh có bước playback, ghi số bước đang hiển thị.

## Ảnh theo Use Case

### UC-01 — Mô phỏng lập lịch CPU

- Tên tệp: `uc-01-cpu-scheduling.png`
- Điều hướng: thanh bên **Lập lịch CPU** → tab **Mô phỏng trực quan** → **Thiết lập kịch bản**.
- Kịch bản tái lập: chọn preset **Cơ bản**, bấm **Áp dụng & Tạo mô phỏng**. Trong playback chạy đến khi hoàn tất.
- Cần thấy: preset/configuration đã áp dụng, Gantt Chart với P1/P2/P3, trạng thái tiến trình và các KPI CPU. Nếu không thể đưa các phần này vào một khung hình, chụp khung tổng quan kết quả, không ghép ảnh.

### UC-02 — So sánh thuật toán lập lịch CPU

- Tên tệp: `uc-02-cpu-comparison.png`
- Điều hướng: **Lập lịch CPU** → **Thiết lập kịch bản** → preset **Cơ bản** → **Áp dụng & Tạo mô phỏng** → tab **So sánh đa thuật toán**.
- Cần thấy: workload dùng chung, Gantt chart tổng hợp và bảng KPI có tên thuật toán, Makespan, WT/TAT/RT trung bình, CPU utilization và context switch. Nếu có thanh xuất CSV/PNG/JSON, giữ nó trong ảnh khi vẫn đọc rõ kết quả.

### UC-03 — Mô phỏng bộ nhớ ảo

- Tên tệp: `uc-03-virtual-memory.png`
- Điều hướng: thanh bên **Bộ nhớ ảo** → **Thiết lập kịch bản**.
- Kịch bản tái lập: chọn preset **Cổ điển (Belady)**, bấm **Áp dụng & Tạo mô phỏng**. Chạy đến cuối chuỗi truy cập.
- Cần thấy: policy FIFO, chuỗi tham chiếu trang với HIT/FAULT, frame hiện tại, bảng trang/TLB và KPI hoặc số page fault. Nên để bước cuối đã hoàn tất để snapshot thể hiện đủ trạng thái kết quả.

### UC-04 — Mô phỏng tích hợp CPU → Bộ nhớ

- Tên tệp: `uc-04-cpu-memory.png`
- Điều hướng: thanh bên **CPU → Bộ nhớ** → **Thiết lập kịch bản**.
- Kịch bản tái lập: chọn preset **Địa phương và tái sử dụng** (`02-locality.json`), bấm **Áp dụng & Tạo mô phỏng**. Nếu cần minh họa page-fault penalty, dùng cấu hình đã áp dụng có penalty lớn hơn 0 và ghi lại giá trị.
- Cần thấy: cùng workload trên bốn tổ hợp FCFS/Round Robin × FIFO/LRU, trục thời gian chung, trạng thái truy cập CPU/page và các chỉ số fault/TLB. Với ảnh minh họa penalty, chụp khi một tiến trình đang chờ phạt trang và tiến trình Ready khác đang sử dụng CPU.

### UC-05 — Mô phỏng Producer–Consumer

- Tên tệp: `uc-05-producer-consumer.png`
- Điều hướng: thanh bên **Đồng bộ tiến trình** → preset **Sản xuất – Tiêu thụ**. Nếu preset chỉ nằm trong drawer, mở **Thiết lập kịch bản** rồi chọn preset. Bấm **Áp dụng & Tạo mô phỏng**.
- Cần thấy: producer và consumer, buffer hữu hạn, semaphore/mutex hoặc resource state, snapshot/event hiện tại và RAG nếu đang ở tab đó. Chạy vài bước để buffer có nội dung và cả hai vai trò có trạng thái dễ đọc; không cần đưa mô phỏng đến trạng thái kết thúc.

### UC-06 — Mô phỏng Dining Philosophers

- Tên tệp hiện có: `uc-06-dining-philosophers.png`.
- Ảnh được chụp với preset **Triết gia (An toàn)** tại bước 22.
- Ảnh hiện có không chứng minh deadlock. Ghi nhận lần chạy GUI preset Deadlock và bước kiểm tra tiếp theo tại `planning/verification_issues.md`.

### UC-07 — Kiểm tra trạng thái an toàn bằng Banker

- Tên tệp: `uc-07-banker-safety.png`
- Điều hướng: thanh bên **Khóa & Deadlock** → preset **Trạng thái an toàn** → **Áp dụng & Tạo mô phỏng** → tab **Ma trận & Thử Request** hoặc **Đồ thị RAG Live**.
- Cần thấy: Available, Allocation, Max, Need, trạng thái an toàn và safe sequence. Ưu tiên chụp ma trận cùng safe sequence. Nếu safe sequence chỉ nằm ở tab RAG, chụp tab đó và bảo đảm trạng thái kết quả an toàn hiển thị.

### UC-08 — Kiểm tra yêu cầu cấp phát tài nguyên

- Tên tệp: `uc-08-resource-request.png`
- Điều hướng: **Khóa & Deadlock** → preset Banker **Trạng thái an toàn** → **Áp dụng & Tạo mô phỏng** → **Ma trận & Thử Request**.
- Dữ liệu tái lập: chọn tiến trình **P1**, nhập Request vector `0, 1, 0, 0` theo thứ tự tài nguyên được giao diện hiển thị, rồi bấm **Kiểm tra yêu cầu cấp phát**.
- Cần thấy: PID và vector request, kết quả Granted, lý do/trạng thái, Available trước/sau, Allocation/Need trước/sau và safe sequence. Không bấm nút playback sau khi tạo request vì UC-08 phải giữ độc lập với phiên mô phỏng UC-07.
- Ảnh tùy chọn nhánh khác: dùng vector vượt Available để minh họa WaitForResources hoặc vector vượt Need để minh họa InvalidInput. Ghi đúng input và kết quả thực tế trên ảnh.

## Kiểm tra sau khi chụp

- Mở từng PNG để xác nhận chữ không bị mờ, che hoặc cắt.
- Đối chiếu tên preset và trạng thái trên ảnh với ghi chú tái lập.
- Chỉ đưa ảnh vào nội dung báo cáo sau khi xác nhận ảnh là screenshot trực tiếp từ ứng dụng và nội dung nhìn thấy khớp Use Case.
