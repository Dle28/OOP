# Tiến độ báo cáo

Trạng thái cho phép: `NOT_STARTED`, `OUTLINED`, `WAITING_FOR_USER`, `DRAFTED`, `UNDER_REVIEW`, `APPROVED`.

Giai đoạn hiện tại: **Toàn bộ Chương 1--6, Tài liệu tham khảo và Phụ lục A--F đã có bản thảo đồng bộ (DRAFTED); chưa mục nào APPROVED.** Revision OOP đối chiếu: `0ee686998df8d80f0fa61994136a1e7a9b065f01` (`main`). Các mục còn thiếu bằng chứng thực tế (WPF/Windows, GUI export, deadlock UC-06, phân công TV1--TV2, quy đổi rubric KHTT rời rạc và ngưỡng 24 commit Git) được ghi rõ ở Phụ lục A/E và Chương 5--6.

| Phần | Trạng thái | Ghi chú |
|---|---|---|
| Trang bìa | OUTLINED | Placeholder thông tin; chờ UI-01. |
| Lời mở đầu và viết tắt | OUTLINED | Chưa đưa vào `main.tex`. |
| Chương 1 | DRAFTED | Đã rút gọn còn 4 mục (1.1--1.4), thay bảng 4W1H bằng khảo sát 4 công cụ thực tế (Smart CPU Scheduler, Xikai OS Lab, Semicolony, OS-Projects), bỏ bảng phân công và chuyển đối chiếu rubric sang Phụ lục A. |
| Chương 2 | DRAFTED | Đổi tên thành *Phân tích yêu cầu và chức năng hệ thống*; giữ nguyên 2.1--2.3 (FR, NFR 7 dòng, Hình 2.1--2.3, 8 Use Case kèm dẫn nhập) và chuyển 2.4--2.8 sang Chương 3. |
| Chương 3 | DRAFTED | Đổi tên thành *Phân tích đối tượng và thiết kế hệ thống* (3.1--3.6): bổ sung sơ đồ mô hình miền (Hình 3.1), 1 kiến trúc (Hình 3.2), 4 sơ đồ động (Hình 3.3--3.6), 1 Class Diagram tổng thể (Hình 3.7: 25 class/record, 6 interface, 6 quan hệ UML) + 4 Class Diagram chi tiết (Hình 3.8--3.11), Bảng 3.3 (14 lớp/interface cốt lõi), trích đoạn C\# từ `CpuSchedulingPolicies.cs`, OOP, SOLID và Design Patterns. Kiểm toán tại `planning/class_audit.md`. |
| Chương 4 | DRAFTED | Giữ nguyên 8 ảnh minh chứng Avalonia/Linux; sửa chú thích và mô tả Hình 4.7 thành *"Trạng thái tài nguyên và chuỗi an toàn của Banker"*. |
| Chương 5 | DRAFTED | Bảo toàn 97/97 unit test PASS (52 Domain, 45 Application), 12 ca kiểm chứng, 2 tham chiếu độc lập và benchmark 16 hàng; đã sửa lỗi định dạng/backtick và wording. |
| Chương 6 | DRAFTED | Rút gọn khoảng 1 trang (6.1--6.3); đồng bộ số lượng sơ đồ Chương 3; giữ nguyên giới hạn WPF/export/UC-06/rubric. |
| Tài liệu tham khảo | DRAFTED | 8 nguồn thực tế (2 tài liệu MI4090, Silberschatz 2018, Coffman 1971 và 4 website khảo sát mục 1.2), đều được trích dẫn trong văn bản. |
| Phụ lục A--F | DRAFTED | Thay thế toàn bộ khung trống: A (rubric 4 trạng thái), B (giả mã & độ phức tạp), C (truy vết TC-01--TC-12), D (hướng dẫn build/run), E (thống kê 16 commit `main` / 17 `--all`), F (ghi nhận hỗ trợ AI). |
| Bản thảo trước tái cấu trúc | DRAFTED | Sao lưu nguyên trạng tại `archive/pre_restructure_2026-12-22/`. |

## Ngân sách trang sau khi hoàn thiện Chương 5

Build XeLaTeX hiện tại có **47 trang A4**, gồm bìa, mục lục, Chương 2–5, các khung còn lại và sáu phụ lục. Chương 4 chiếm 5 trang in (25--29); Chương 5 chiếm 5 trang in (30--34). Chương 1, Chương 6 và một số phụ lục còn cần nội dung.

| Hạng mục còn lại | Trang hiện có/placeholder | Tăng ròng dự kiến | Ghi chú |
|---|---:|---:|---|
| Chương 1 | Có trang khung | +2 đến +3 | Bài toán, mục tiêu, phạm vi và tổ chức báo cáo. |
| Chương 4 | 5 trang | 0 | Đã có ảnh thật UC-01--UC-08 và mô tả ngắn; không lặp đặc tả Chương 2. |
| Chương 5 | 5 trang | 0 | Đã có log/TRX, TC-01--TC-12, bảng Use Case, benchmark 16 số đo và biểu đồ nguồn. |
| Chương 6 | Có khung | 0 đến +1 | Kết luận và hướng phát triển ngắn. |
| Tài liệu tham khảo | Bibliography rỗng hiện tại | 0 đến +1 | Chỉ thêm nguồn thực sự được trích dẫn. |
| Phụ lục A–F | Sáu trang khung | 0 đến +4 | Giữ minh chứng rubric bắt buộc, ưu tiên bảng tổng hợp thay raw log lặp lại. |
| **Dự báo toàn báo cáo** | **47 hiện tại** | **+2 đến +9** | **Khoảng 49–56 trang; vẫn dưới trần 60 nếu phần còn lại nằm trong dự kiến.** |

PDF hiện còn 13 trang trước trần 60. Ước lượng phần còn lại gồm Chương 1 (+2 đến +3), Chương 6 (+0 đến +1), tài liệu tham khảo (+0 đến +1) và phụ lục (+0 đến +4). Tiếp tục theo dõi số trang khi bổ sung minh chứng rubric.

## Nguyên tắc tiếp tục

1. Trước khi viết, đọc `planning/user_inputs.md` và `planning/requirements_traceability.md`.
2. Chỉ chuyển mục sang `DRAFTED` sau khi đã viết nội dung có căn cứ.
3. Chỉ chuyển sang `APPROVED` sau khi người dùng xác nhận.
4. Nếu mã nguồn thay đổi, nêu rõ phần/bảng truy vết bị ảnh hưởng trước khi cập nhật nội dung.

## Kiểm tra sau khi hoàn thiện toàn bộ Chương 2

- Build: `latexmk -xelatex -interaction=nonstopmode -file-line-error -outdir=build main.tex` thành công.
- PDF hiện tại: 33 trang A4; Chương 2 bắt đầu ở trang in 2 và kết thúc ở trang in 14. Các chương sau và phụ lục vẫn chủ yếu là khung.
- Sơ đồ nguồn: `figures/use-case-diagram.tex`; bản xuất PDF: `figures/use-case-diagram.pdf`; đã được nhúng vào mục 2.3.2. Sơ đồ phân rã và luồng CPU--Memory có nguồn TikZ chỉnh sửa được.
- Build XeLaTeX thành công. Bibliography hiện rỗng nên vẫn có cảnh báo; nội dung NFR dùng bảng ngắn hơn, không còn ba bảng FR/two bảng NFR tách thủ công như bản trước. Còn cảnh báo underfull ở một số ô bảng hẹp; cần rà khi hoàn thiện toàn tài liệu.
- Sau khi tối ưu Chương 4 và hoàn thiện bản thảo Chương 5, build XeLaTeX thành công. PDF hiện có 47 trang A4; Chương 4 chiếm trang in 25--29 và Chương 5 chiếm 30--34. Chương 4 giữ tám ảnh thật Avalonia/Linux; Chương 5 có bảng TRX, TC-01--TC-12 và biểu đồ từ benchmark đã lưu. Bibliography còn rỗng; một số overfull hbox cũ ở sơ đồ Chương 3 còn trong log.
- Ảnh mới được chụp trực tiếp từ Avalonia/Linux. WPF/Windows chưa được chạy. Đã bấm xuất CSV tại UC-08 nhưng không có hộp thoại lưu hoặc tệp để hậu kiểm; chưa xác nhận CSV/JSON/PNG được tạo.

## Hoàn thiện Chương 5

- OOP revision: `0ee686998df8d80f0fa61994136a1e7a9b065f01`. Unit tests: Domain 52/52 PASS, Application 45/45 PASS; tổng 97 PASS, 0 FAIL, 0 SKIP. Lưu TRX/console log tại `evidence/chapter05/test-results/`.
- Chương 5 gồm kế hoạch/môi trường, bảng tổng hợp Unit Test, 12 ca kiểm chứng, bảng đối chiếu UC-01--UC-08, benchmark CPU--Memory theo N=32/64/128/256 và bảng đánh giá. Hai phép tính độc lập FCFS và FIFO/LRU đối chiếu đúng module.
- Benchmark lấy cấu hình hiện có (seed 4090, 7 lần đo, 4 frame, quantum 2, overhead 0,25), đo median wall-clock trong `CpuMemoryModule.CreateSession`, không đo `StepForward` hay GUI. CSV, JSON, runner source và chart TikZ lưu trong `evidence/chapter05/`, `figures/cpu-memory-benchmark.tex`.
- Build XeLaTeX thành công; Chương 5 chiếm 5 trang in (30--34), tổng PDF 47 trang A4. Render đã rà trực quan trang 30--34; bảng, caption và biểu đồ không tràn lề. Cảnh báo còn lại là overfull ở một số identifier/sơ đồ Chương 3 và bibliography rỗng.
- Rubric 5.1--5.3 đều chỉ đạt một phần: thiếu phân công/mock theo người, chưa xác nhận cách áp sai số/hội tụ vào mô phỏng rời rạc, và chưa có bằng chứng live debugger/hỏi chéo. WPF/Windows, export file qua UI và E2E GUI trong lần kiểm thử này chưa xác minh. Chương 5: DRAFTED, chưa APPROVED.


## Hoàn thiện Chương 3.5–3.8

- Nội dung: `chapters/chapter03.tex` có đủ tám mục chính. Mục 3.5 phân tích đóng gói session, abstraction module, kế thừa policy và dispatch đa hình; 3.6 đánh giá năm nguyên lý SOLID kèm giới hạn; 3.7 xác nhận Strategy, Abstract Factory và Observer, tách `CpuPageTraceAdapter` thành ứng viên Adapter; 3.8 mô tả MVVM, Playback, projection trực quan và export.
- Nguồn code đối chiếu: `/home/haivx/Desktop/20261/programming_to_objects/big_assignment/OOP`, commit `0ee686998df8d80f0fa61994136a1e7a9b065f01`; không chỉnh source OOP.
- Trace chi tiết các class/phương thức và mức xác minh đã bổ sung ở cuối `requirements_traceability.md`.
- Build kiểm tra tại giai đoạn Chương 3.5–3.8: XeLaTeX thành công, `/tmp/osim_build/main.pdf` 48 trang A4. Các trang Chương 3.5–3.8 đã render để rà; các bảng dễ đọc, không có trang trắng nội bộ. WPF/Windows và thao tác export chưa được kiểm thử runtime tại thời điểm đó. Bibliography rỗng và một số overfull hbox cũ ở identifier/sơ đồ còn cần theo dõi.
- Trạng thái Chương 3: DRAFTED, chưa APPROVED. Pattern bridge và Live OCP chưa đủ bằng chứng để đánh dấu rubric 4.6 đạt.

## Hoàn thiện Chương 3.1–3.4

- Nội dung: `chapters/chapter03.tex` gồm 3.1.1–3.1.3, 3.2.1–3.2.4, 3.3.1–3.3.4 và 3.4.1–3.4.6. Chương 3.5–3.8 chưa viết.
- Sơ đồ nguồn: `figures/architecture-overview.tex`, `sequence-uc01.tex`, `sequence-uc08.tex`, `activity-sync.tex`, `state-sync-actor.tex`, `sequence-uc04.tex`, `class-overview.tex`. Năm hình động gồm UC-01, UC-08, UC-06 activity, actor state và UC-04 tích hợp CPU–Memory.
- Đối chiếu source: OOP commit `0ee686998df8d80f0fa61994136a1e7a9b065f01` trên `main`. Không sửa mã nguồn OOP.
- Build tại giai đoạn 3.1–3.4: 46 trang A4. Sau khi hoàn thiện 3.5–3.8, PDF hiện tại là 48 trang. Dự báo toàn báo cáo khoảng 56–67 trang, vùng giữa vượt trần 60 khoảng 1–2 trang; xem bảng ngân sách phía trên.
- Rà soát hình: Hình 3.1–3.9 đã được render để kiểm tra. Sửa nhánh guards UC-01/UC-08, tách hai đường penalty UC-04, mở rộng class detail cho policy và module/session. Activity, State, kiến trúc và overview được giữ vì quan hệ chính khớp code. Hình PDF là vector TikZ nhúng trực tiếp; bản xuất riêng nằm trong `figures/exported/` tương ứng Hình 3.1–3.9. Còn cảnh báo overfull hbox ở một số identifier dài trong node/message labels và cảnh báo bibliography rỗng; không có lỗi TeX/TikZ trong lần build cuối.
- Giới hạn: chưa có runtime WPF/Windows; chưa chạy automated tests trong lượt viết này. Các sơ đồ thể hiện code đã đọc, không phải bằng chứng kiểm thử GUI. Rubric class/UML chưa đánh dấu đạt cho đến khi rà lại quan hệ và khả năng đọc cuối cùng.
