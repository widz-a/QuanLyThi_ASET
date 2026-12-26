# QuanLyThi_ASET – Implementation Plan

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


## 1. Phương pháp

Vertical Slice: hoàn thiện từng luồng nghiệp vụ từ database → domain/application → UI → test. Mỗi slice phải build/test được trước khi chuyển tiếp. Không tạo UI giả, nút vô tác dụng hoặc TODO trong phần tuyên bố hoàn thành.

## 2. Các giai đoạn

| Slice | Phạm vi | Kết quả có thể demo |
|---|---|---|
| 0 | Solution, Clean Architecture, cấu hình, logging, error handling, SQL Server | Ứng dụng chạy, migration đầu tiên |
| 1 | Identity, RBAC, Data Scope, khởi tạo Admin | Login, quản lý tài khoản/vai trò, kiểm thử quyền |
| 2 | Khoa, cán bộ, giảng viên, học viên, lớp, membership, chủ nhiệm | CRUD và lịch sử phân công |
| 3 | Năm học, học kỳ, môn học, Course Offering, roster snapshot, giảng viên | Mở học phần và chỉnh roster — **đã hoàn thành theo tiến độ người dùng cung cấp** |
| 3A | Quản lý thời khóa biểu/lịch giảng dạy, kiểm tra xung đột và lịch sử thay đổi | Lập lịch tuần/tháng/học kỳ, điều chỉnh lịch, báo cáo kế hoạch tiết |
| 3B | Sổ đầu bài điện tử, xác nhận, mở lại có kiểm soát | Ghi nhận buổi học thực tế, nội dung, quân số, tiết thực tế và audit |
| 3C | Tổng hợp chuyên cần theo học viên/Course Offering | Hồ sơ chuyên cần, thống kê và cảnh báo |
| 3D | Xét tư cách dự thi và biên bản snapshot | Tự động phân loại; Chủ nhiệm lớp phê duyệt cuối cùng trong phạm vi được giao; PDF/Excel; snapshot bất biến; cung cấp danh sách đủ điều kiện cho Slice 5 |
| 4 | KTTX/TH/GHP, grade sheet, xác nhận khoa, yêu cầu sửa | Nhập và xác nhận điểm thành phần |
| 5 | Exam, Subject Exam, Session, Room, candidate allocation, invigilators | Tạo/công bố lịch thi và phân phòng từ kết quả biên bản tư cách đã được Chủ nhiệm phê duyệt; không xây dựng bước xác nhận roster độc lập |
| 6 | Attendance, incidents, CP entry, attempts, formula, retake/improvement/supplementary | Xử lý kết quả và các lần thi |
| 7 | Appeals, grade lock/unlock/publication | Phúc khảo và công bố bảng điểm |
| 8 | Notifications, deadlines, dashboard, reports, global search, personal history | Luồng thông báo và báo cáo |
| 9 | Hardening, security, performance, end-to-end tests, Windows deployment | Bản bàn giao hoàn chỉnh |

## 3. Definition of Done cho mỗi slice

- [ ] Domain rules có unit tests.
- [ ] Use cases có validation và authorization.
- [ ] Data Scope được áp dụng server-side.
- [ ] Database migration được tạo và kiểm tra.
- [ ] UI có loading, empty, validation, success và error states.
- [ ] Không có button/action inert.
- [ ] Có audit cho thao tác nhạy cảm.
- [ ] Không xóa hoặc ghi đè lịch sử.
- [ ] Build thành công.
- [ ] Tests liên quan chạy thành công.
- [ ] README/docs cập nhật nếu có thay đổi thiết kế.
- [ ] Slice có hướng dẫn demo/test.

## 4. Chiến lược kiểm thử

### Unit tests
- Công thức BP/HP và rounding boundaries.
- Điều kiện đủ tư cách thi (BP, trạng thái học viên, chuyên cần, thiếu dữ liệu).
- Kiểm tra xung đột lịch giảng viên/lớp/phòng.
- Đối chiếu lịch dự kiến với buổi học thực tế.
- Ngưỡng chuyên cần và quy đổi buổi/tiết.
- Snapshot biên bản xét tư cách bất biến sau phê duyệt.
- Attempt limits.
- Quy tắc vắng thi.
- Candidate allocation, không trộn lớp và không quá capacity.
- SBD và giữ SBD khi loại thí sinh.
- State transitions của Exam, Course Offering, GradeSheet, Appeal.

### Integration tests
- EF Core mapping và migrations với SQL Server.
- Tạo Course Offering và snapshot roster.
- Tạo lịch dự kiến, thay đổi lịch và lưu lịch sử before/after.
- Lập sổ đầu bài, xác nhận, mở lại và kiểm tra audit.
- Tổng hợp chuyên cần từ sổ đầu bài.
- Lập/gửi/trả lại/phê duyệt biên bản tư cách bởi Chủ nhiệm; xác minh snapshot không đổi khi dữ liệu nguồn đổi và không có bước xác nhận roster độc lập.
- Chuyển đăng ký thi giữa Exam.
- Publish/unpublish/lock/unlock grade sheet.
- Audit log trong transaction.
- Notifications và background job persistence.

### Authorization tests
- Role aggregation.
- Data Scope theo khoa/lớp/course offering/room.
- Học viên không thể xem dữ liệu người khác.
- Chủ nhiệm không truy cập lớp ngoài phân công.
- Giảng viên không nhập CP.
- Cán bộ coi thi không nhập điểm.
- Admin không mặc nhiên có quyền nghiệp vụ QLĐT.

### UI tests
- Login/logout.
- Tạo học phần.
- Lập thời khóa biểu và sổ đầu bài.
- Nhập/xác nhận điểm.
- Tạo kỳ thi, phân phòng, điểm danh.
- Đăng ký thi lại/cải thiện.
- Phúc khảo và công bố điểm.

## 5. Seed data

Chỉ tạo seed/demo accounts trong Development:
- Một tài khoản đại diện cho mỗi vai trò.
- Nhiều khoa.
- PLATOON và CUSTOM classes.
- Học viên, cán bộ, giảng viên, chủ nhiệm, cán bộ coi thi.
- Nhiều năm học/học kỳ/môn/course offerings.
- Exam nhiều hình thức, nhiều ca/phòng.
- Điểm thành phần, CP, retake, improvement, supplementary, appeals.
- Notifications và Audit Logs.
Dữ liệu phải nhất quán và không ghi đè dữ liệu người dùng.

## 6. Handoff giữa các phiên coding agent

Mỗi phiên phải cập nhật:
- `docs/PROGRESS.md`: slice hiện tại, việc hoàn thành, việc còn lại.
- `docs/DECISIONS.md`: quyết định mới và lý do.
- `docs/KNOWN_ISSUES.md`: lỗi còn tồn tại.
- `docs/TEST_STATUS.md`: lệnh test và kết quả thực tế.

Agent tiếp theo phải đọc các tệp này trước khi sửa code.
