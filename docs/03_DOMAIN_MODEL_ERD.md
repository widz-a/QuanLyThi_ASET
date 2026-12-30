# QuanLyThi_ASET – Domain Model & Conceptual ERD

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


> Đây là ERD khái niệm để định hướng thiết kế. Không phải schema vật lý cuối cùng. Tên bảng/cột có thể được chuẩn hóa khi tạo EF Core entities và migrations, nhưng không được làm mất các quy tắc lịch sử/roster snapshot.

## 1. Nhóm miền

1. Identity & Authorization
2. Personnel
3. Academic & Timetable
4. Teaching Log & Attendance
5. Eligibility Review
6. Examination
7. Grade
8. Notification
9. Audit

## 2. Thực thể chính

### Identity & Authorization
- `Users`: tài khoản, username/email, password hash, trạng thái.
- `Roles`: vai trò.
- `Permissions`: quyền chức năng.
- `UserRoles`: gán nhiều vai trò cho một người dùng.
- `RolePermissions`: quyền thuộc vai trò.
- `UserDataScopes`: phạm vi dữ liệu cụ thể được giao (có thể chuẩn hóa thành các bảng assignment theo domain).
- `UserSessions`: phiên đăng nhập/revocation nếu cần quản lý phiên chủ động.

### Personnel
- `Students`: hồ sơ học viên.
- `Staff`: hồ sơ cán bộ.
- `Lecturers`: thông tin giảng viên, liên kết Staff và Faculty.
- `Faculties`: khoa.
- `StudentStatusHistories`: lịch sử trạng thái học viên.
- `HomeroomAssignments`: lịch sử chủ nhiệm theo lớp, có StartAt/EndAt và người thực hiện.

### Academic
- `AcademicYears`.
- `Semesters`.
- `Subjects`.
- `Classes`: `Type = PLATOON | CUSTOM`.
- `ClassMemberships`: Student-Class theo thời gian; PLATOON chỉ một membership active, CUSTOM có thể nhiều.
- `CourseOfferings`: Subject + Semester + Class.
- `CourseOfferingStudents`: roster snapshot/enrollment của học phần.
- `CourseOfferingLecturers`: một Main Lecturer và nhiều Supporting Lecturer.
- `TeachingScheduleEntries`: lịch học dự kiến theo Course Offering, lớp, ngày, tiết, phòng/địa điểm, giảng viên, nội dung dự kiến và trạng thái.
- `TeachingScheduleChangeHistories`: lịch cũ/mới, actor, timestamp, reason và snapshot lớp/học viên chịu ảnh hưởng.
- `TeachingScheduleExceptions`: nghỉ, học bù, học thay, đổi phòng/giảng viên; có liên kết lịch gốc nếu áp dụng.

### Teaching Log & Attendance
- `TeachingSessions`: buổi học thực tế; tách biệt `TeachingScheduleEntries`; có thể tham chiếu lịch dự kiến hoặc đánh dấu buổi phát sinh.
- `TeachingLogs`: nội dung giảng dạy, số tiết thực tế, sĩ số, có mặt, ghi chú, tình trạng hoàn thành nội dung, giảng viên trực tiếp/dạy thay.
- `TeachingLogAbsences`: danh sách học viên vắng theo buổi, số tiết và loại vắng có lý do/không lý do.
- `TeachingLogVersions`: snapshot các phiên bản trước/sau khi mở lại và chỉnh sửa.
- `TeachingLogConfirmations`: xác nhận của giảng viên và các bước kiểm tra/xác nhận theo thẩm quyền.
- `StudentCourseAttendanceSummaries`: số buổi/tiết tham gia, vắng có lý do/không lý do theo Student + Course Offering; có thể tính từ dữ liệu nguồn, nhưng phải lưu snapshot khi lập biên bản.

### Eligibility Review
- `EligibilityReviewCases`: đợt/phiên xét tư cách theo Course Offering.
- `EligibilityReviewItems`: kết quả theo học viên: ELIGIBLE, INELIGIBLE, NEEDS_DATA; lý do và nguồn dữ liệu.
- `EligibilityReviewApprovals`: người lập và người phê duyệt cuối cùng (Chủ nhiệm lớp), trạng thái, thời gian, lý do trả lại/từ chối; lưu tham chiếu phân công Chủ nhiệm/Data Scope có hiệu lực tại thời điểm phê duyệt.
- `EligibilityReviewSnapshots`: snapshot bất biến dữ liệu nguồn và kết quả tại thời điểm phê duyệt; gắn version.
- `EligibilityReviewHistory`: lịch sử gửi Chủ nhiệm, trả lại, phê duyệt, từ chối và tạo phiên bản mới.

### Examination
- `Exams`: kỳ/đợt thi.
- `SubjectExams`: môn/học phần được tổ chức trong Exam.
- `ExamSessions`: ca thi.
- `ExamRooms`: danh mục phòng thi.
- `SessionRooms`: phòng được dùng trong ca.
- `ExamCandidates`: thí sinh trong một Subject Exam/Session; lưu class, SBD và snapshot cần thiết.
- `InvigilatorAssignments`: hai cán bộ coi thi/phòng.
- `RequiredLecturerAssignments`: giảng viên bắt buộc hiện diện ở phòng vấn đáp.
- `AttendanceRecords`: điểm danh từng thí sinh.
- `IncidentReports`: vi phạm/sự cố dạng văn bản.
- `ExamRegistrationPeriods`: thời gian đăng ký gắn với Exam.
- `ExamRegistrationRequests`: yêu cầu đăng ký của học viên.
- `ExamRegistrationItems`: từng môn trong yêu cầu; trạng thái duyệt độc lập.
- `RegistrationTransferHistories`: lịch sử chuyển đăng ký giữa các Exam.

### Grade
- `GradeSheets`: bảng điểm theo Course Offering và loại/thành phần.
- `GradeEntries`: điểm KTTX/TH/GHP/CP và trạng thái.
- `GradeChangeHistories`: before/after, actor, time, reason.
- `GradeSheetApprovals`: trạng thái gửi/xác nhận/khóa/công bố.
- `GradeAttempts`: mỗi lần thi CP là một attempt riêng.
- `StudentCourseResults`: kết quả chính thức theo học viên/học phần; lưu trạng thái còn nợ/đạt/trượt.
- `GradeAppeals`: yêu cầu phúc khảo CP và trạng thái xử lý.
- `GradeCorrectionRequests`: yêu cầu sửa điểm thành phần sau xác nhận.

### Notification & Audit
- `Notifications`: thông báo in-app.
- `NotificationDeliveries`: trạng thái gửi email và retry.
- `NotificationPreferences`: tùy chọn thông báo thường.
- `BusinessDeadlines`: hạn nhập điểm/xác nhận/phúc khảo.
- `AuditLogs`: actor, action, object, timestamp, before/after, reason, IP.
- `BackgroundJobs`: nếu chọn lưu trạng thái tác vụ nền bền vững trong SQL Server (quyết định thiết kế cần chốt).

## 3. ERD khái niệm

```mermaid
erDiagram
    FACULTY ||--o{ LECTURER : has
    STAFF ||--o| LECTURER : profile
    USER ||--o| STAFF : account
    USER ||--o{ USER_ROLE : assigned
    ROLE ||--o{ USER_ROLE : contains
    ROLE ||--o{ ROLE_PERMISSION : grants
    PERMISSION ||--o{ ROLE_PERMISSION : included

    STUDENT ||--o| USER : account
    STUDENT ||--o{ CLASS_MEMBERSHIP : joins
    CLASS ||--o{ CLASS_MEMBERSHIP : membership
    CLASS ||--o{ HOMEROOM_ASSIGNMENT : assigned
    STAFF ||--o{ HOMEROOM_ASSIGNMENT : homeroom

    ACADEMIC_YEAR ||--o{ SEMESTER : contains
    SEMESTER ||--o{ COURSE_OFFERING : opens
    SUBJECT ||--o{ COURSE_OFFERING : offered
    CLASS ||--o{ COURSE_OFFERING : targets
    COURSE_OFFERING ||--o{ COURSE_OFFERING_STUDENT : roster
    STUDENT ||--o{ COURSE_OFFERING_STUDENT : enrolled
    COURSE_OFFERING ||--o{ COURSE_OFFERING_LECTURER : taught_by
    LECTURER ||--o{ COURSE_OFFERING_LECTURER : assigned
    COURSE_OFFERING ||--o{ TEACHING_SCHEDULE_ENTRY : planned
    TEACHING_SCHEDULE_ENTRY ||--o{ TEACHING_SCHEDULE_CHANGE_HISTORY : changed
    COURSE_OFFERING ||--o{ TEACHING_SESSION : actual
    TEACHING_SCHEDULE_ENTRY o|--o{ TEACHING_SESSION : may_generate
    TEACHING_SESSION ||--o| TEACHING_LOG : documented
    TEACHING_LOG ||--o{ TEACHING_LOG_ABSENCE : records
    STUDENT ||--o{ TEACHING_LOG_ABSENCE : absent
    COURSE_OFFERING ||--o{ ELIGIBILITY_REVIEW_CASE : reviewed
    ELIGIBILITY_REVIEW_CASE ||--o{ ELIGIBILITY_REVIEW_ITEM : contains
    STUDENT ||--o{ ELIGIBILITY_REVIEW_ITEM : evaluated
    ELIGIBILITY_REVIEW_CASE ||--o{ ELIGIBILITY_REVIEW_SNAPSHOT : snapshots

    EXAM ||--o{ SUBJECT_EXAM : includes
    COURSE_OFFERING ||--o{ SUBJECT_EXAM : assessed
    SUBJECT_EXAM ||--o{ EXAM_SESSION : scheduled
    EXAM_SESSION ||--o{ SESSION_ROOM : uses
    EXAM_ROOM ||--o{ SESSION_ROOM : allocated
    SUBJECT_EXAM ||--o{ EXAM_CANDIDATE : lists
    STUDENT ||--o{ EXAM_CANDIDATE : sits
    EXAM_CANDIDATE ||--o| ATTENDANCE_RECORD : attendance
    SESSION_ROOM ||--o{ INVIGILATOR_ASSIGNMENT : staffed
    STAFF ||--o{ INVIGILATOR_ASSIGNMENT : invigilates

    COURSE_OFFERING ||--o{ GRADE_SHEET : has
    GRADE_SHEET ||--o{ GRADE_ENTRY : contains
    STUDENT ||--o{ GRADE_ENTRY : receives
    STUDENT ||--o{ GRADE_ATTEMPT : attempts
    COURSE_OFFERING ||--o{ GRADE_ATTEMPT : for_course
    STUDENT ||--o{ GRADE_APPEAL : submits
    GRADE_ATTEMPT ||--o{ GRADE_APPEAL : appealed

    USER ||--o{ NOTIFICATION : receives
    USER ||--o{ AUDIT_LOG : performs
```

## 4. Quan hệ và ràng buộc cần triển khai

| Ràng buộc | Cách thể hiện |
|---|---|
| Một giảng viên thuộc đúng một khoa | `Lecturer.FacultyId` required |
| Một học viên có một PLATOON active | Domain validation + filtered unique index phù hợp SQL Server |
| Học viên có thể thuộc nhiều CUSTOM | Nhiều ClassMembership active cho CUSTOM |
| Một lớp có một chủ nhiệm tại một thời điểm | HomeroomAssignments với khoảng thời gian không overlap |
| Lịch dự kiến và buổi học thực tế tách biệt | `TeachingScheduleEntries` và `TeachingSessions/TeachingLogs` là thực thể riêng; chỉ liên kết tham chiếu, không dùng chung một bản ghi |
| Thay đổi lịch phải truy vết | `TeachingScheduleChangeHistories` lưu before/after, actor, timestamp, reason và đối tượng ảnh hưởng |
| Sổ đầu bài đã xác nhận không sửa trực tiếp | `TeachingLogVersions` + quy trình reopen/confirmation; giữ phiên bản cũ |
| Biên bản tư cách đã duyệt bất biến | `EligibilityReviewSnapshots` lưu dữ liệu nguồn/kết quả theo version; tạo phiên bản mới khi xét lại |
| Course Offering giữ roster snapshot | CourseOfferingStudents được tạo khi mở; membership thay đổi không cascade sang roster |
| Một Course Offering có một giảng viên chính | Unique constraint/validation cho role Main |
| Có thể có nhiều giảng viên hỗ trợ | CourseOfferingLecturers |
| Mỗi phòng có đúng hai cán bộ coi thi | Validation trước khi công bố; không chỉ dựa vào UI |
| Không trộn lớp trong phòng | Mọi ExamCandidate thuộc SessionRoom phải cùng ClassId |
| Không vượt sức chứa | Count candidates ≤ ExamRoom.Capacity |
| Không trùng lịch | Domain validation cho room, invigilator, student và required lecturer |
| Không ghi đè attempt | Mỗi lần thi tạo GradeAttempt mới |
| Không xóa lịch sử điểm | GradeChangeHistories/AuditLogs bất biến theo nghiệp vụ |
| Khóa bảng điểm đồng thời công bố | Một transition duy nhất trong GradeSheet lifecycle |

## 5. Các điểm schema chưa chốt

- Chi tiết mapping IdentityDbContext và các DbContext nghiệp vụ trong một SQL Server database.
- Quan hệ FK liên schema và cách tránh coupling giữa module.
- Chi tiết bảng Permission/Data Scope.
- Cách biểu diễn thành phần điểm không áp dụng/không có TH.
- Snapshot chính xác của roster, tên lớp, SBD và thông tin thí sinh tại thời điểm công bố.
- Cấu trúc snapshot biên bản xét tư cách và chính sách lưu dữ liệu nguồn chi tiết.
- Quy tắc quy đổi buổi học/tiết học và ngưỡng vắng chính xác.
- Ngưỡng “số tiết thực tế vượt giới hạn hợp lý” và người có thẩm quyền duyệt giải trình.
- Ma trận người lập/kiểm tra/xác nhận sổ đầu bài; người phê duyệt biên bản tư cách đã chốt là Chủ nhiệm lớp trong phạm vi được giao.
- Cơ chế SQL-backed BackgroundJobs/Outbox.
- Chính sách concurrency token cho chỉnh sửa điểm và phân phòng.

## 6. Gợi ý chuẩn hóa
- Dùng `decimal` với precision rõ ràng cho điểm; không dùng float/double.
- Dùng UTC/offset-aware storage cho timestamp nếu cần, nhưng mọi quy tắc nghiệp vụ hiển thị theo `Asia/Ho_Chi_Minh`.
- Dùng enum/string code ổn định cho trạng thái; UI dịch sang tiếng Việt.
- Có `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy` cho entity phù hợp.
- Dùng concurrency token (ví dụ `rowversion`) cho các bản ghi có thể được nhiều người sửa.
- Tránh cascade delete với dữ liệu học thuật.
