# Rà soát kiến trúc và checklist — OOP_main_latest

Ngày rà soát: 03-12-2026

## So sánh hai kiến trúc

Đối chiếu `OOP/src` với `OOP_main_latest/src`, `tests` và `docs/uml` trước khi sửa cho thấy không có khác biệt nội dung. Hai thư mục có cùng kiến trúc sản phẩm: modular monolith với `OsSim.Domain`, `OsSim.Application`, `OsSim.Wpf`; hướng phụ thuộc `Wpf → Application → Domain`; MVVM ở WPF; policy interface cho CPU và thay trang; session mô phỏng xác định. Các khác biệt hiện hữu chủ yếu là lịch sử nhánh và gói báo cáo được bổ sung ở nhánh làm báo cáo, không phải một kiến trúc ứng dụng thứ hai.

## Kết quả rà soát và hoàn thiện

| Mục | Trước rà soát | Thay đổi trong `OOP_main_latest` |
|---|---|---|
| Tách lớp và phụ thuộc | Catalog mặc định tự `new` các module Domain; chưa có factory contract ở ranh giới Application | Thêm `ISimulationModuleFactory`, `DefaultSimulationModuleFactory`; WPF composition root truyền factory vào `SimulationCatalog`; constructor injection được xác định rõ |
| Banker | Có mô phỏng và request test nhưng không có bộ unit test độc lập cho safety/request | Thêm 6 ca: safe sequence kinh điển, unsafe state, request Granted, Wait, WouldBeUnsafe không đổi input, và request vượt Need trả lỗi có kiểu |
| Kiểm thử tích hợp | Catalog chưa chứng minh việc tạo session Banker cùng các module còn lại | Integration test kiểm tra tạo session của cả bốn mô-đun và request Banker |
| Tài liệu kiến trúc | Chưa phản ánh factory mới | Cập nhật baseline v1.3 và class/component UML |
| Design pattern | Có Strategy; WPF có command và property notification theo MVVM/binding | Bổ sung Abstract Factory ở Application; baseline ghi vai trò Strategy, Abstract Factory, Command, Observer và phân biệt MVVM là kiến trúc |

## Đối chiếu sáu đầu việc báo cáo

1. **Khảo sát:** gói báo cáo có nội dung khảo sát và mô tả bối cảnh/yêu cầu trong deck; cần nhóm xác nhận lại nguồn khảo sát, người tham gia và ngày thực hiện nếu giảng viên yêu cầu bằng chứng khảo sát thực tế.
2. **Phân tích:** baseline và `docs/uml/` có phân rã module, use case, component, class và luồng mô phỏng.
3. **Thiết kế giao diện:** thể hiện qua WPF Views/ViewModels và ảnh/minh họa trong bộ slide; có thể chạy ứng dụng để chụp bằng chứng giao diện thực tế.
4. **Cài đặt hai pattern:** Strategy được dùng cho policy CPU/thay trang; Abstract Factory được dùng để tạo nhóm module Domain. Không tính MVVM là GoF pattern.
5. **Checklist kiểm thử:** các ca nghiệm thu được liệt kê trong baseline; test tự động bao phủ CPU, Banker, bộ nhớ, đồng bộ và Application. Với Banker, bổ sung 6 unit test nêu trên.
6. **Rà soát và tự đánh giá lần 1:** PDF checklist đi kèm là bản đánh giá ban đầu. Tài liệu này là nhật ký rà soát mã bổ sung ngày 03-12-2026, không sửa ngược kết quả tự đánh giá ban đầu.

## Giới hạn và việc cần bằng chứng bên ngoài mã

- Không thể suy ra từ repository số lượng thành viên, vai trò từng người, lịch sử họp, khảo sát người dùng hoặc phân công thực tế; cần đối chiếu với hồ sơ nhóm trước khi nộp.
- Một số dòng checklist mẫu nói về mô hình toán học liên tục (ví dụ sai số, bước tích phân, hội tụ hoặc seed ngẫu nhiên). Đây là checklist chung không phù hợp với mô phỏng tiến trình rời rạc xác định của đề tài; không thêm các khái niệm này vào sản phẩm để đánh dấu hoàn thành giả.
- Build Domain, test Domain/Application và build WPF đã được chạy ở các phiên rà soát sau. Số kiểm thử mới nhất cùng trạng thái push được ghi trong `faculty-checklist-coverage.md` và lịch sử Git.
- Chưa có video demo, ma trận chia phần theo thành viên hoặc kết quả clean-room trên máy khác. Đây là bằng chứng nhóm cần bổ sung trước khi tự kê khai rubric.
