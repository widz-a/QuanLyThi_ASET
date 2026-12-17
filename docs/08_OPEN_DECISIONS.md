# QuanLyThi_ASET – Open Decisions & Design Assumptions

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


Tài liệu này tách biệt nội dung **đã chốt** khỏi nội dung **chưa được người dùng xác nhận**. Không được dùng các điểm dưới đây như yêu cầu đã được duyệt.

## 1. Chưa được hỏi/được trả lời trong đợt rà soát cuối

Người dùng đã yêu cầu giảm câu hỏi lặp lại; câu 8.54 và 8.56–8.70 không được trả lời. Không được tự chọn thay người dùng.

| Chủ đề | Trạng thái | Hướng xử lý an toàn |
|---|---|---|
| Thiếu điểm thành phần | Chưa chốt | Không coi điểm thiếu là 0; không tính kết quả chính thức khi dữ liệu bắt buộc chưa đầy đủ |
| Điểm cải thiện thấp hơn điểm cũ | Chưa trả lời lại ở câu rà soát cuối; tài liệu gốc đã chốt CP chính thức là điểm cao nhất | Tuân theo quy tắc điểm cao nhất đã chốt; không thay bằng điểm thấp hơn |
| Quyền sửa điểm người khác nhập | Chưa chốt | Chỉ cho thao tác trong phạm vi Course Offering/grade sheet được phân công; yêu cầu correction workflow sau xác nhận |
| Khoa từ chối phiếu điểm | Chưa chốt chi tiết UI/state | Trả lại giảng viên kèm lý do là giả định an toàn, phải ghi là design assumption |
| Phúc khảo nhiều lần cùng attempt | Chưa chốt | Không tự cho phép nhiều yêu cầu đồng thời; dùng trạng thái chống duplicate và đưa ra quyết định khi thiết kế |
| Quyền quản trị nhân sự/tài khoản chi tiết | Chưa chốt hết | Tuân theo delegation đã thống nhất; không cấp quyền vượt đơn vị |
| Quyền chi tiết BGĐ/Admin với Audit | Chưa chốt | Least privilege; Admin không mặc nhiên có quyền nghiệp vụ |
| Quyền chủ nhiệm xác nhận roster | Đã chốt xác nhận trong phạm vi lớp được giao | Chỉ đúng lớp được phân công tại thời điểm thao tác |
| In danh sách phòng/biên bản, mẫu chữ ký | Chưa chốt | Hiện chỉ yêu cầu xuất Excel/PDF báo cáo/bảng điểm; không tự thêm biểu mẫu có chữ ký |
| Lưu lịch sử hồ sơ học viên/cán bộ | Audit Log đã chốt cho thao tác quan trọng; lịch sử field-by-field chưa chốt | Ghi audit các thay đổi quan trọng; không mặc định cần versioning mọi trường |
| Background jobs bền vững | Chưa chốt giải pháp cụ thể | Đề xuất SQL-backed job/outbox; không dùng in-memory-only cho tác vụ quan trọng |
| Quy trình mở lại Course Offering đã đóng | Chưa chốt | Không cho thao tác mở lại mặc định; cần quyền và audit nếu bổ sung |
| SBD khi trùng tên | Chưa chốt | Dùng mã học viên làm tie-breaker kỹ thuật sau khi sắp xếp tên; cần xác nhận quy tắc hiển thị cuối |
| Mốc nhắc deadline | Chưa chốt | Cấu hình mặc định trong code/config hoặc business settings nhưng phải ghi là giả định; không gửi quá dày |
| Điều kiện bổ sung dự thi | Đã chốt QLĐT cấu hình điều kiện; danh sách cụ thể chưa chốt | Không tự phát minh điều kiện; seed chỉ minh họa và phải đánh dấu demo |
| In báo cáo chính thức/chữ ký | Chưa chốt mẫu | Xuất Excel/PDF theo mẫu cơ bản; không giả định chữ ký số |
| Mapping DbContext/FK liên schema | Kiến trúc định hướng đã chốt, chi tiết chưa chốt | Lập ADR và kiểm thử migration trước khi hoàn thiện |

## 2. Các điểm phải giữ nguyên vì đã chốt

- BP được làm tròn trước khi tính HP.
- Thi cải thiện CP chính thức là điểm cao nhất.
- Mỗi học viên một lần thi lại CP và một lần cải thiện CP.
- Không tự động gán CP = 0 khi vắng.
- Không có bypass điều kiện dự thi.
- Nếu phát hiện mất điều kiện sau khi kỳ thi bắt đầu, tự động loại và cập nhật phân phòng; audit đầy đủ.
- Mỗi phòng đúng 2 cán bộ coi thi.
- Thi kết hợp dùng cùng phòng.
- Một lớp không bị chia nhiều ca cho cùng môn trong cùng kỳ thi.
- Một lớp có thể thi nhiều môn ở các ca khác nhau.
- SBD thi thường theo thứ tự lớp; thi lại/trường hợp tương tự theo thứ tự tên.
- Không có file attachments, backup/restore, timetable, seat map hoặc bulk import danh mục.

## 3. Cách xử lý quyết định mới

Mọi quyết định mới phải có:
- ID.
- Ngày.
- Bối cảnh.
- Quyết định.
- Tác động tới SRS/domain/schema/UI/tests.
- Người xác nhận.

Không chỉnh sửa âm thầm nội dung đã chốt trong tài liệu này.
