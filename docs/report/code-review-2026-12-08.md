# Rà soát mã nguồn — 08-12-2026, cập nhật 17-12-2026

Nguồn: clone mới nhất của nhánh `main`, commit gốc `896c257`.

## Lỗi phát hiện và sửa

| Khu vực | Vấn đề | Cách sửa |
|---|---|---|
| CPU scheduling | `Validate` dereference input null; phần tử null trong danh sách process cũng làm ném `NullReferenceException` thay vì trả lỗi đầu vào | Trả `InvalidInput` khi payload hoặc process entry null; `CreateSession` vì thế trả kết quả thất bại có kiểu |
| Virtual memory | `Validate(null)` dereference payload trước khi kiểm tra địa chỉ | Thêm kiểm tra null và lỗi `InvalidInput` |
| Synchronization | `Validate(null)` dereference payload khi đọc scenario | Thêm kiểm tra null và lỗi `InvalidInput` |
| Banker test | Expected safe sequence không đúng quy tắc ở baseline: chọn process runnable đầu tiên theo thứ tự nhập. Sau P1 và P3, P0 cũng runnable trước P4 | Cập nhật kỳ vọng thành `P1 → P3 → P0 → P2 → P4`; trạng thái vẫn Safe và Work cuối `[10, 5, 7]` |

## Kiểm chứng

- Build `OsSim.Domain`: thành công, 0 warning, 0 error.
- `OsSim.Domain.Tests`: 34/34 test đạt, bao gồm bước quét Clock xóa reference bit trước khi thay frame đầu tiên.
- `OsSim.Application.Tests`: 3/3 test đạt.
- Build `OsSim.Wpf` trên Linux với `EnableWindowsTargeting=true`: thành công, 0 warning, 0 error.

Các test bao gồm payload null cho ba module, process entry null cho CPU, và kiểm tra lại chuỗi Banker theo quy tắc xác định của baseline.
