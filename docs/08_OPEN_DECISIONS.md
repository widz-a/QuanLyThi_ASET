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
| Vai trò Chủ nhiệm trong xét tư cách | Đã chốt: Chủ nhiệm lớp phê duyệt cuối cùng biên bản tư cách trong phạm vi lớp được giao | Kiểm tra Data Scope và phân công Chủ nhiệm còn hiệu lực tại thời điểm phê duyệt; không có bước xác nhận roster riêng |
| In danh sách phòng/biên bản, mẫu chữ ký | Chưa chốt | Hiện chỉ yêu cầu xuất Excel/PDF báo cáo/bảng điểm; không tự thêm biểu mẫu có chữ ký |
| Lưu lịch sử hồ sơ học viên/cán bộ | Audit Log đã chốt cho thao tác quan trọng; lịch sử field-by-field chưa chốt | Ghi audit các thay đổi quan trọng; không mặc định cần versioning mọi trường |
| Background jobs bền vững | Chưa chốt giải pháp cụ thể | Đề xuất SQL-backed job/outbox; không dùng in-memory-only cho tác vụ quan trọng |
| Quy trình mở lại Course Offering đã đóng | Chưa chốt | Không cho thao tác mở lại mặc định; cần quyền và audit nếu bổ sung |
| SBD khi trùng tên | Chưa chốt | Dùng mã học viên làm tie-breaker kỹ thuật sau khi sắp xếp tên; cần xác nhận quy tắc hiển thị cuối |
| Mốc nhắc deadline | Chưa chốt | Cấu hình mặc định trong code/config hoặc business settings nhưng phải ghi là giả định; không gửi quá dày |
| Điều kiện bổ sung dự thi | Đã chốt QLĐT cấu hình điều kiện; danh sách cụ thể chưa chốt | Không tự phát minh điều kiện; seed chỉ minh họa và phải đánh dấu demo |
| Ngưỡng chuyên cần | Đã chốt (cập nhật 18/12/2026): học viên có tỷ lệ tiết vắng vượt quá 20% tổng số tiết kế hoạch của Course Offering tương ứng (`AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 20%`) thì không đủ điều kiện dự thi theo tiêu chí chuyên cần; `AttendanceRate <= 20%` (kể cả đúng bằng `20%`) vẫn đạt tiêu chí chuyên cần. Nếu tổng số tiết kế hoạch bằng `0` hoặc thiếu, không được âm thầm coi là đủ điều kiện. Vắng có lý do/không lý do vẫn lưu tách biệt và giữ cấu hình hóa (mặc định tính trên tổng số tiết vắng). | Quy tắc ngưỡng số tiết cố định trước đây đã ngừng áp dụng. Khi triển khai, dùng số học `decimal` chính xác (`> 0.20m` vs `<= 0.20m`), cô lập dữ liệu theo đúng `CourseOfferingId`, và đóng băng `TotalPlannedPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `EligibilityResult`, `AssessedAt` trong snapshot. |
| Giới hạn hợp lý số tiết thực tế | Yêu cầu không vượt giới hạn nếu không giải trình; chưa có con số | Cấu hình ngưỡng sau khi xác nhận; không tự đặt giới hạn cứng |
| Quy trình và vai trò duyệt sổ đầu bài | Giảng viên lập/xác nhận; Chủ nhiệm hoặc cán bộ có thẩm quyền kiểm tra; QLĐT theo dõi | Chưa mặc định ai có quyền xác nhận cuối, ai được mở lại và ai duyệt ngoại lệ |
| Điều kiện bổ sung và trạng thái học viên | Có nguồn trạng thái học viên và điều kiện bổ sung; chi tiết chưa đủ | Không tự suy diễn rule; cấu hình có version và lưu lại rule set tại thời điểm xét |
| Xét lại sau phê duyệt | Biên bản cũ phải là snapshot bất biến | Thiết kế version/biên bản mới liên kết bản trước; cần xác nhận ai được yêu cầu mở đợt xét lại |
| Lịch phát sinh không có lịch dự kiến | Yêu cầu có học bù/học thay/nghỉ; chưa rõ buổi phát sinh có được tạo trực tiếp | Cho phép mô hình dữ liệu hỗ trợ; quy trình và quyền cần chốt |
| Mẫu biểu PDF/Excel | Yêu cầu xuất PDF/Excel; mẫu chính thức chưa có | Dùng mẫu cơ bản, không giả định logo/chữ ký/con dấu hay mẫu pháp quy |
| In báo cáo chính thức/chữ ký | Chưa chốt mẫu | Xuất Excel/PDF theo mẫu cơ bản; không giả định chữ ký số |
| Mapping DbContext/FK liên schema | Kiến trúc định hướng đã chốt, chi tiết chưa chốt | Lập ADR và kiểm thử migration trước khi hoàn thiện |

## 2. Các điểm phải giữ nguyên vì đã chốt

- BP được làm tròn trước khi tính HP.
- Thi cải thiện CP chính thức là điểm cao nhất.
- Mỗi học viên một lần thi lại CP và một lần cải thiện CP.
- Không tự động gán CP = 0 khi vắng.
- Không có bypass điều kiện dự thi.
- Lịch học dự kiến và buổi học thực tế là hai dữ liệu riêng.
- Sổ đầu bài đã xác nhận không sửa trực tiếp nếu chưa mở lại theo quy trình.
- Biên bản xét tư cách đã phê duyệt phải giữ snapshot bất biến; dữ liệu nguồn thay đổi không cập nhật ngược biên bản cũ.
- Nếu phát hiện mất điều kiện sau khi kỳ thi bắt đầu, tự động loại và cập nhật phân phòng; audit đầy đủ.
- Mỗi phòng đúng 2 cán bộ coi thi.
- Thi kết hợp dùng cùng phòng.
- Một lớp không bị chia nhiều ca cho cùng môn trong cùng kỳ thi.
- Một lớp có thể thi nhiều môn ở các ca khác nhau.
- SBD thi thường theo thứ tự lớp; thi lại/trường hợp tương tự theo thứ tự tên.
- Không có file attachments, backup/restore, seat map hoặc bulk import danh mục. Thời khóa biểu/lịch giảng dạy, sổ đầu bài và chuyên cần đã được bổ sung vào phạm vi.

## 3. Cách xử lý quyết định mới

Mọi quyết định mới phải có:
- ID.
- Ngày.
- Bối cảnh.
- Quyết định.
- Tác động tới SRS/domain/schema/UI/tests.
- Người xác nhận.

Không chỉnh sửa âm thầm nội dung đã chốt trong tài liệu này.
