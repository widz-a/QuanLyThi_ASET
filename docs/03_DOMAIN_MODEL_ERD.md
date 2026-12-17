# QuanLyThi_ASET – Domain Model & Conceptual ERD

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


> Đây là ERD khái niệm để định hướng thiết kế. Không phải schema vật lý cuối cùng. Tên bảng/cột có thể được chuẩn hóa khi tạo EF Core entities và migrations, nhưng không được làm mất các quy tắc lịch sử/roster snapshot.

## 1. Nhóm miền

1. Identity & Authorization
2. Personnel
3. Academic
4. Examination
5. Grade
6. Notification
7. Audit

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
- Cơ chế SQL-backed BackgroundJobs/Outbox.
- Chính sách concurrency token cho chỉnh sửa điểm và phân phòng.

## 6. Gợi ý chuẩn hóa
- Dùng `decimal` với precision rõ ràng cho điểm; không dùng float/double.
- Dùng UTC/offset-aware storage cho timestamp nếu cần, nhưng mọi quy tắc nghiệp vụ hiển thị theo `Asia/Ho_Chi_Minh`.
- Dùng enum/string code ổn định cho trạng thái; UI dịch sang tiếng Việt.
- Có `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy` cho entity phù hợp.
- Dùng concurrency token (ví dụ `rowversion`) cho các bản ghi có thể được nhiều người sửa.
- Tránh cascade delete với dữ liệu học thuật.
