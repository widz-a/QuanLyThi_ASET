# QuanLyThi_ASET – Slice 3B Technical Design: Electronic Class Journal (*Sổ đầu bài điện tử*)

**Tên project:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Đơn vị:** Học viện Kỹ thuật và Công nghệ An ninh  
**Phiên bản tài liệu:** `1.0` – `22/12/2026`  
**Slice trước đã hoàn thành:** `Slice 3A – Teaching Schedule` (`90/90` kiểm thử đạt, `0 Warning`, `0 Error`)  
**Phạm vi tài liệu này:** Thiết kế kỹ thuật chi tiết cho **`Slice 3B – Sổ đầu bài điện tử (Electronic Class Journal)`** (`SRS FR-LOG-001..013`, `FR-TT-006..010`, `FR-ATT-002`)  
**Trạng thái:** **Đã chốt toàn bộ phương án thiết kế & câu hỏi nghiệp vụ (`BQ-3B-01..04`) ngày 22/12/2026** — *Chưa triển khai mã nguồn/migration, chờ lệnh bắt đầu code từ người dùng.*

---

## Mục lục

1. [Kiểm tra Hiện trạng Mã nguồn & CSDL Thực tế (Source Code Inspection)](#1-kiểm-tra-hiện-trạng-mã-nguồn--csdl-thực-tế-source-code-inspection)
2. [Thiết kế Mô hình Miền Slice 3B (Domain Model Design)](#2-thiết-kế-mô-hình-miền-slice-3b-domain-model-design)
3. [Luồng Nghiệp vụ Chi tiết (7 Business Workflows)](#3-luồng-nghiệp-vụ-chi-tiết-7-business-workflows)
4. [Thiết kế Cơ sở Dữ liệu & Quan hệ Thực thể (Database & ERD)](#4-thiết-kế-cơ-sở-dữ-liệu--quan-hệ-thực-thể-database--erd)
5. [Use Cases, Validation, Phân quyền RBAC/Data Scope, UI & Audit](#5-use-cases-validation-phân-quyền-rbacdata-scope-ui--audit)
6. [Chiến lược Kiểm thử (Unit & SQL Server Integration Tests)](#6-chiến-lược-kiểm-thử-unit--sql-server-integration-tests)
7. [Các Quy tắc Nghiệp vụ Chưa chốt vs. Quyết định Kỹ thuật (Open Questions)](#7-các-quy-tắc-nghiệp-vụ-chưa-chốt-vs-quyết-định-kỹ-thuật-open-questions)
8. [Danh sách Kiểm tra Triển khai (Concise Implementation Checklist)](#8-danh-sách-kiểm-tra-triển-khai-concise-implementation-checklist)

---

## 1. Kiểm tra Hiện trạng Mã nguồn & CSDL Thực tế (Source Code Inspection)

Kết quả đối chiếu **trực tiếp từ mã nguồn C#, `.csproj` và các file EF Core Migrations thực tế** trong repository (không suy đoán từ tài liệu):

### 1.1 Các thực thể Lịch giảng dạy & Học phần đang tồn tại trong `QuanLyThi_ASET.Domain.Academic`
- **`CourseOffering` (`CourseOfferingEntities.cs`):**
  - Bảng `[Academic].[CourseOfferings]`; khóa duy nhất `(SemesterId, SubjectId, ClassId)` (`UX_CourseOfferings_Semester_Subject_Class`).
  - Máy trạng thái 7 bước: `Draft -> Open -> Teaching -> Examination -> Finalizing -> Completed -> Closed` (`EnsureNotClosed()` chặn mọi chỉnh sửa khi `Closed`).
  - Không chứa cột tín chỉ hoặc số tiết chương trình (được kiểm tra khóa cứng bằng unit test reflection trong `AcademicDomainRulesTests`).
- **`CourseOfferingLecturer` (`CourseOfferingEntities.cs`):**
  - Bảng `[Academic].[CourseOfferingLecturers]`; quản lý `1` Giảng viên chính (`Role = Main`, khóa bởi filtered unique index `UX_CourseOfferingLecturers_SingleMain`) và `0..N` Giảng viên hỗ trợ (`Role = Supporting`), có cờ `IsActive` và lịch sử gỡ phân công (`RemovedAt`, `RemovedBy`, `RemoveReason`).
- **`CourseOfferingStudent` (`CourseOfferingEntities.cs`):**
  - Bảng `[Academic].[CourseOfferingStudents]`; giữ **Snapshot Roster** độc lập với biến động chuyển lớp `PLATOON` sau khi mở học phần (`FR-ACA-006`).
  - Lưu `StudentId`, `SnapshotStudentCode`, `SnapshotStudentFullName`, `SnapshotGivenName`, `SnapshotFamilyMiddleName`, `SnapshotClassId`, `SnapshotClassCode`, `RosterOrderNumber` (`STT`), `EnrollmentStatus` (`Active | Removed`) và `CompletionStatus`.
- **`TeachingSchedule`, `ScheduledLesson`, `ScheduledLessonLecturer`, `ScheduleChangeHistory` (`TeachingScheduleEntities.cs` – Slice 3A):**
  - Bảng `[Academic].[TeachingSchedules]` (`1-1` với `CourseOffering` qua `UX_TeachingSchedules_CourseOfferingId`), lưu `Status` (`Draft | Published | Archived`) và `TargetPlannedPeriods` (`int?`, `1..500`).
  - Bảng `[Academic].[ScheduledLessons]` lưu từng buổi học dự kiến: `LessonDate` (`DateOnly`), `StartPeriod`, `EndPeriod`, `PeriodCount`, `LessonKind` (`Regular | MakeUp | Substitute | Rescheduled`), `Status` (`Draft | Scheduled | RescheduledOut | Cancelled`), `ReferenceScheduledLessonId`, `MainLecturerId`, `RoomOrLocationName`, `NormalizedLocationKey`, `PlannedContent`, `IsAuthorizedAssignmentOverride`, `AssignmentOverrideReason`.
  - Bảng `[Academic].[ScheduledLessonLecturers]` lưu `1 Main + 0..N Supporting` trên từng buổi dự kiến (`UX_ScheduledLessonLecturers_SingleMain`).
  - **Ràng buộc cốt lõi đã kiểm chứng bằng test (`TeachingScheduleDomainRulesTests`):** `TeachingSchedule` và `ScheduledLesson` hoàn toàn **không** chứa bất kỳ trường thực thi buổi dạy thực tế hay điểm danh nào (`ActualDate`, `ActualPeriodCount`, `PresentCount`, `AbsentCount`, `JournalStatus`...).
- **`CoursePeriodProgressSummary` (`TeachingScheduleEntities.cs`) & `TeachingScheduleService.cs` (dòng 1848–1853):**
  - Value object tính tiến độ tiết học đã có sẵn tham số `confirmedActualPeriods` và `unconfirmedDraftActualPeriods`.
  - Tại `TeachingScheduleService.BuildCourseProgressDtosAsync` (dòng 1848), mã nguồn hiện tại đang truyền tạm `confirmedActualPeriods: 0, unconfirmedDraftActualPeriods: 0` kèm chú thích: `// Slice 3B will supply live ConfirmedActualPeriods & UnconfirmedDraftActualPeriods from ActualLessons / ElectronicClassJournals`.

### 1.2 Hiện trạng Quản lý Phòng học (Room Assignments)
- Không có bảng danh mục phòng học cho lịch giảng dạy (danh mục `ExamRooms` chỉ dành cho phòng thi ở Slice 5).
- Ở Slice 3A, phòng/địa điểm học trên `ScheduledLesson` được lưu bằng cặp chuỗi `RoomOrLocationName` (`NVARCHAR(200)`) + khóa chuẩn hóa `NormalizedLocationKey` (`NVARCHAR(80)`, tạo bởi hàm tĩnh `ScheduledLesson.NormalizeLocationKey(...)`, ví dụ `" p. 201 "` → `"P.201"`). Slice 3B sẽ tái sử dụng chính hàm `ScheduledLesson.NormalizeLocationKey(...)` để đối chiếu lệch phòng giữa thực tế và kế hoạch (`FR-LOG-009`).

### 1.3 Hiện trạng Thành phần Chuyên cần (Attendance-Related Components)
- `QuanLyThi_ASET.Domain/Examination/ExaminationEnums.cs`: Có `enum AttendanceStatus { Present = 1, ExcusedAbsence = 2, UnexcusedAbsence = 3 }` dùng cho **điểm danh phòng thi** của Cán bộ coi thi (`FR-EX-023`). Không nên dùng chung enum của schema `Examination` cho buổi học `Academic` để giữ ranh giới module độc lập.
- `QuanLyThi_ASET.Domain/Academic/AttendanceEligibilityEvaluator.cs`: Dịch vụ miền thuần túy vừa hoàn thiện (`DEC-ADR-017`) định nghĩa `TeachingSessionStudentAttendanceEntry` (gồm `SessionId`, `CourseOfferingId`, `StudentId`, `SessionActualPeriods`, `AttendedPeriods`, `ExcusedAbsentPeriods`, `UnexcusedAbsentPeriods`, `IsSessionConfirmed`) và quy tắc tỷ lệ vắng `20%` tổng tiết kế hoạch.
- **Chưa tồn tại** thực thể hay bảng CSDL nào lưu buổi học thực tế (`ActualLesson`), sổ đầu bài (`ElectronicClassJournal`) hay điểm danh buổi học (`AttendanceRecord`).

### 1.4 Hiện trạng Cơ chế Phân quyền (Authorization), Giao dịch (Transactions) & Kiểm toán (Audit)
- **RBAC + Data Scope:**
  - `PermissionCatalog` (`IdentityConstants.cs`) hiện có **41 mã quyền** (tới hết `Academic.Schedule.View` và `Academic.Schedule.Manage`). **Chưa có** các mã quyền `Academic.Journal.*`.
  - `AuthorizationBehavior<TRequest, TResponse>` kiểm tra `[RequirePermission]` trước khi vào Handler; Handler gọi `IDataScopeService.GetCurrentUserScopeAsync()` (`UserDataScopeContext`) để lọc dữ liệu tại SQL Server.
  - Trên Blazor Interactive Server, `AppDispatcher` tạo `AsyncServiceScope` mới cho mỗi thao tác và gọi `ValidateAndHydrateSessionAsync` kiểm tra phiên sống từ `[Identity].[UserSessions]`.
- **Giao dịch nguyên tử & Soft Delete:**
  - Mọi Command cài `ITransactionalCommand` được `TransactionBehavior` bọc trong `SharedConnectionTransactionCoordinator` (dùng chung 1 `SqlConnection` + `SqlTransaction` xuyên suốt `AcademicDbContext`, `PersonnelDbContext`, `AuditDbContext`, `NotificationDbContext`).
  - `BoundedDbContextBase` khóa toàn cục `DeleteBehavior.Restrict`; `AuditableEntitySaveChangesInterceptor` tự động chuyển lệnh xóa trên `ISoftDeletable` thành `SoftDelete` và gán `CreatedAt/By`, `UpdatedAt/By` theo `IBusinessClock.BusinessNow` (`Asia/Ho_Chi_Minh`, `UTC+7`).
- **Audit Log & Cấu hình Nghiệp vụ:**
  - `IAuditService.RecordAsync(...)` ghi vào `[Audit].[AuditLogs]` kèm JSON `beforeState`/`afterState`, `reason`, `ipAddress`, `correlationId`.
  - `[Audit].[BusinessConfigurations]` hiện đang seed 6 khóa cấu hình trong `DatabaseInitializer.cs` (chưa seed `ClassJournal.PeriodVariancePolicy`).
- **Thư viện xuất báo cáo hiện có trong `.csproj`:**
  - `QuanLyThi_ASET.Infrastructure.csproj` **đã cài sẵn `ClosedXML` (`0.104.2`)** cho xuất Excel `.xlsx`, nhưng **chưa cài thư viện kết xuất PDF nào** (như QuestPDF/PdfSharp). Xem chi tiết phương án không thêm dependency ngoài tại Mục 5.6 và Mục 7.

### 1.5 Hiện trạng Database Schemas & Lịch sử EF Core Migrations
Hệ thống có đúng **7 Bounded DbContexts / 7 SQL Schemas** với **6 bản ghi Migration** đã áp dụng:
1. `[Audit]` (`AuditDbContext`): `20261217045904_InitialAuditAndBusinessConfig` (2 bảng)
2. `[Notification]` (`NotificationDbContext`): `20261217045939_InitialDurableOutboxAndJobs` (2 bảng)
3. `[Identity]` (`IdentityDbContext`): `20261217061013_InitialIdentityRbacAndSessions` (11 bảng)
4. `[Personnel]` (`PersonnelDbContext`): `20261217093540_InitialPersonnelClassesAndStudents` (8 bảng)
5. `[Academic]` (`AcademicDbContext`):
   - `20261217100936_InitialAcademicCatalogAndCourseOfferings` (7 bảng Slice 3)
   - `20261217164237_AddTeachingScheduleAndChangeHistory` (4 bảng Slice 3A: `TeachingSchedules`, `ScheduledLessons`, `ScheduledLessonLecturers`, `ScheduleChangeHistories`)
6. `[Examination]` (`ExaminationDbContext`): 0 bảng (chờ Slice 5)
7. `[Grade]` (`GradeDbContext`): 0 bảng (chờ Slice 4)

---

## 2. Thiết kế Mô hình Miền Slice 3B (Domain Model Design)

### 2.1 Phân tách rạch ròi 4 Khái niệm Cốt lõi (`FR-TT-009`, `FR-TT-010`, `FR-LOG-001..012`, `FR-ATT-002`)

| Khái niệm | Thực thể C# & Bảng vật lý | Trạng thái trong Codebase | Trách nhiệm & Ranh giới bất biến |
|---|---|---|---|
| **1. Scheduled Lesson** *(Buổi học dự kiến)* | `ScheduledLesson`<br>`[Academic].[ScheduledLessons]` | **Đã có ở Slice 3A** *(Giữ nguyên 100%, không sửa)* | Biểu diễn kế hoạch/ý định thời khóa biểu (dự kiến dạy ngày nào, tiết nào, phòng nào, ai dạy, nội dung dự kiến). Không chứa dữ liệu thực thi hay điểm danh. |
| **2. Actual Lesson** *(Buổi học thực tế)* | `ActualLesson` (+ `ActualLessonLecturer`)<br>`[Academic].[ActualLessons]` | **Tạo mới ở Slice 3B** | Ghi nhận sự kiện buổi giảng dạy thực tế đã diễn ra: ngày/tiết thực tế, số tiết thực tế, phòng thực tế, giảng viên trực tiếp đứng lớp, giảng viên hỗ trợ thực tế, cờ dạy thay, liên kết tùy chọn `ScheduledLessonId NULL` (cho phép buổi phát sinh không tự tạo lịch dự kiến giả), phát hiện sai khác với lịch dự kiến (`FR-LOG-009`) và giải trình vượt tiết (`FR-LOG-010`). |
| **3. Class Journal** *(Sổ đầu bài điện tử)* | `ElectronicClassJournal` (+ `ClassJournalVersionSnapshot`, `ClassJournalConfirmationEvent`)<br>`[Academic].[ElectronicClassJournals]` | **Tạo mới ở Slice 3B** | Hồ sơ nghiệp vụ Sổ đầu bài gắn `1-1` với `ActualLesson`: nội dung bài dạy thực tế, mức độ hoàn thành nội dung, nhận xét tình hình học tập/kỷ luật, ghi chú, tổng hợp sĩ số (`RosterCount`, `PresentCount`, `ExcusedAbsentCount`, `UnexcusedAbsentCount`), máy trạng thái xác nhận (`Draft -> LecturerConfirmed -> ClassManagerVerified` / `Reopened`), khóa chống sửa trực tiếp sau xác nhận và bảo toàn lịch sử snapshot từng phiên bản (`Version 1, 2...`). |
| **4. Attendance Record** *(Bản ghi điểm danh HV)* | `AttendanceRecord`<br>`[Academic].[AttendanceRecords]` | **Tạo mới ở Slice 3B** | Ghi nhận chuyên cần chi tiết của từng học viên thuộc `CourseOfferingStudents` trong buổi học thực tế đó: trạng thái (`Present`, `ExcusedAbsence`, `UnexcusedAbsence`), số tiết có mặt (`AttendedPeriods`), số tiết vắng có lý do (`ExcusedAbsentPeriods`), số tiết vắng không lý do (`UnexcusedAbsentPeriods`) và lý do/ghi chú vắng. Là **nguồn dữ liệu gốc duy nhất** để Slice 3C tổng hợp chuyên cần (`FR-ATT-002`). |

### 2.2 Ma trận Thực thể: Đã có vs. Tạo mới vs. Tích hợp Đọc

| Thành phần | Hành động ở Slice 3B | Ghi chú tuân thủ ràng buộc |
|---|---|---|
| `CourseOffering`, `CourseOfferingLecturer`, `CourseOfferingStudent` | **Không sửa đổi** | Chỉ đọc (`AsNoTracking`) để kiểm tra trạng thái học phần (`!= Closed`, `!= Draft`), kiểm tra phân công giảng viên và nạp danh sách học viên điểm danh. |
| `TeachingSchedule`, `ScheduledLesson`, `ScheduledLessonLecturer`, `ScheduleChangeHistory` | **Không sửa đổi** | Giữ nguyên 100% thực thể, bảng, migration và UI của Slice 3A. |
| `ActualLesson`, `ActualLessonLecturer` | **Tạo mới** (`Domain/Academic/ClassJournalEntities.cs`) | Tách riêng khỏi `ScheduledLesson`; tham chiếu `ScheduledLessonId` là `Guid?` (`NULL` cho buổi phát sinh). |
| `ElectronicClassJournal`, `ClassJournalVersionSnapshot`, `ClassJournalConfirmationEvent` | **Tạo mới** (`Domain/Academic/ClassJournalEntities.cs`) | Quản lý vòng đời xác nhận, mở lại có lý do và lưu trữ bất biến mọi snapshot đã xác nhận. |
| `AttendanceRecord` | **Tạo mới** (`Domain/Academic/ClassJournalEntities.cs`) | Lưu điểm danh cấp buổi học; cung cấp hàm chuyển đổi trực tiếp sang `TeachingSessionStudentAttendanceEntry` cho `AttendanceEligibilityEvaluator` ở Slice 3C/3D. |
| `StudentCourseAttendanceSummary` | **KHÔNG tạo ở Slice 3B** | Thuộc phạm vi **Slice 3C** (tuân thủ nghiêm ngặt yêu cầu không triển khai trước Slice 3C/3D). |
| `TeachingScheduleService.BuildCourseProgressDtosAsync` | **Điểm nối đọc nhỏ (4 dòng)** *(Xem Mục 7 – Câu hỏi xác nhận)* | Thay giá trị tạm `confirmedActualPeriods: 0` bằng tổng `ActualPeriodCount` từ các Sổ đầu bài đã xác nhận để bảng Tiến độ tiết (`FR-TT-006`) phản ánh số tiết thực tế ngay khi GV xác nhận sổ, không sửa bất kỳ thực thể hay API nào của Slice 3A. |

### 2.3 Chi tiết Thuộc tính và Bất biến Miền của các Thực thể Tạo mới

#### 1. Các Enum mới (`QuanLyThi_ASET.Domain.Academic.ClassJournalEnums.cs`)
- `ActualLessonOriginType`:
  - `ScheduledSlot = 1` *(Thực hiện theo buổi lịch dự kiến đã xếp)*
  - `UnscheduledMakeUp = 2` *(Buổi học bù phát sinh chưa có slot dự kiến riêng)*
  - `AuthorizedAdHoc = 3` *(Buổi học phát sinh theo quy trình được duyệt)*
- `LessonContentCompletionStatus` (`FR-LOG-003`):
  - `Completed = 1` *(Hoàn thành đầy đủ nội dung)*
  - `PartiallyCompleted = 2` *(Hoàn thành một phần)*
  - `DeferredOrAdjusted = 3` *(Điều chỉnh / Chuyển nội dung sang buổi sau)*
- `ClassJournalStatus` (`FR-LOG-004`, `FR-LOG-005`, `FR-LOG-011`, `FR-LOG-012`):
  - `Draft = 1` *(Bản nháp – Giảng viên đang lập, chưa xác nhận)*
  - `LecturerConfirmed = 2` *(Giảng viên đã xác nhận – Đã khóa chỉnh sửa & chụp Version Snapshot)*
  - `ClassManagerVerified = 3` *(Cán bộ quản lý lớp / Chủ nhiệm đã kiểm tra xác nhận)*
  - `Reopened = 4` *(Đã được QLĐT mở lại có lý do – Cho phép chỉnh sửa để xác nhận lên Version mới)*
- `ClassJournalEventType` (`FR-LOG-012`):
  - `Created = 1`, `DraftUpdated = 2`, `LecturerConfirmed = 3`, `ClassManagerVerified = 4`, `Reopened = 5`, `UpdatedAfterReopen = 6`
- `LessonAttendanceStatus` (`FR-LOG-002`, `FR-ATT-003`):
  - `Present = 1` *(Có mặt đủ số tiết của buổi học)*
  - `ExcusedAbsence = 2` *(Vắng có lý do – toàn buổi hoặc một số tiết)*
  - `UnexcusedAbsence = 3` *(Vắng không lý do – toàn buổi hoặc có tiết vắng không phép)*

#### 2. Thực thể `ActualLesson` (`AuditableEntity, ISoftDeletable, IConcurrencyTracked`)
- **Trường dữ liệu:**
  - `Id` (`Guid`), `CourseOfferingId` (`Guid`), `ClassId` (`Guid`), `ScheduledLessonId` (`Guid?`), `OriginType` (`ActualLessonOriginType`)
  - `ActualDate` (`DateOnly`), `ActualStartPeriod` (`int`), `ActualEndPeriod` (`int`), `ActualPeriodCount` (`int` = `ActualEndPeriod - ActualStartPeriod + 1`)
  - `TaughtByLecturerId` (`Guid` – giảng viên trực tiếp đứng lớp giảng dạy)
  - `IsSubstituteTeaching` (`bool`), `ReplacedLecturerId` (`Guid?`), `SubstituteOrAdHocReason` (`string?`, `NVARCHAR(500)`)
  - `ActualRoomOrLocationName` (`string`, `NVARCHAR(200)`), `NormalizedActualLocationKey` (`string?`, `NVARCHAR(80)`)
  - **Cờ đối chiếu lịch dự kiến (`FR-LOG-009`):** `HasScheduleDiscrepancy` (`bool`), `DiscrepancyDetailsJson` (`string?`), `DiscrepancySummary` (`string?`, `NVARCHAR(1000)`)
  - **Cờ kiểm soát vượt ngưỡng số tiết (`FR-LOG-010`):** `ExceedsPeriodThreshold` (`bool`), `PeriodVarianceExplanation` (`string?`, `NVARCHAR(500)`)
  - `IsDeleted`, `DeletedAt`, `DeletedBy`, `RowVersion`
- **Thực thể con `ActualLessonLecturer` (`EntityBase`):**
  - Lưu giảng viên hỗ trợ thực tế cùng tham gia buổi dạy (`ActualLessonId`, `LecturerId`, `Role = Main | Supporting`).
- **Bất biến miền (`Domain Invariants`):**
  - `1 <= ActualStartPeriod <= ActualEndPeriod <= maxPeriodsPerDay`.
  - Nếu `OriginType == ScheduledSlot` thì `ScheduledLessonId` bắt buộc khác `null`; nếu `ScheduledLessonId == null` thì bắt buộc có `SubstituteOrAdHocReason` giải trình nguồn gốc buổi phát sinh (`FR-TT-010`).
  - Nếu `IsSubstituteTeaching == true` thì bắt buộc có `SubstituteOrAdHocReason` (`FR-LOG-003`).
  - **Hàm miền `EvaluateDiscrepancyAgainstSchedule(ScheduledLesson? planned)` (`FR-LOG-009`):** Tự động so sánh 5 chiều khi có `ScheduledLesson`:
    1. Khác ngày (`ActualDate != planned.LessonDate`)
    2. Khác khung tiết (`ActualStartPeriod != planned.StartPeriod || ActualEndPeriod != planned.EndPeriod`)
    3. Khác tổng số tiết (`ActualPeriodCount != planned.PeriodCount`)
    4. Khác phòng chuẩn hóa (`NormalizedActualLocationKey != planned.NormalizedLocationKey`)
    5. Khác giảng viên chính dự kiến (`TaughtByLecturerId != planned.MainLecturerId`)
  - **Hàm miền `EnforceReasonablePeriodPolicy(...)` (`FR-LOG-010`, `DEC-ADR-016` / `OQ-03`):** Đọc ngưỡng từ cấu hình `ClassJournal.PeriodVariancePolicy` (không hard-code cố định): nếu buổi gắn lịch mà `ActualPeriodCount > Planned.PeriodCount + AllowedExtraScheduledPeriods` (mặc định `AllowedExtra = 0`), hoặc buổi phát sinh không có lịch mà `ActualPeriodCount > MaxAdHocPeriodsWithoutExplanation` (mặc định `6`), hoặc `ActualPeriodCount > AbsoluteMaxPeriodsPerSession`, hệ thống bật `ExceedsPeriodThreshold = true` và **bắt buộc** `PeriodVarianceExplanation` không được rỗng (`JOURNAL_PERIOD_VARIANCE_EXPLANATION_REQUIRED`).

#### 3. Thực thể `ElectronicClassJournal` (`AuditableEntity, ISoftDeletable, IConcurrencyTracked`)
- **Trường dữ liệu:**
  - `Id` (`Guid`), `ActualLessonId` (`Guid`, Unique `1-1`), `CourseOfferingId` (`Guid`), `ClassId` (`Guid`)
  - `LessonContent` (`string`, `NVARCHAR(2000)`)
  - `ContentCompletionStatus` (`LessonContentCompletionStatus`), `ContentAdjustmentOrIncompleteReason` (`string?`, `NVARCHAR(500)`)
  - `LearningAndDisciplineRemarks` (`string?`, `NVARCHAR(1000)`), `GeneralNotes` (`string?`, `NVARCHAR(1000)`)
  - `RosterCount` (`int`), `PresentCount` (`int`), `AbsentCount` (`int`), `ExcusedAbsentCount` (`int`), `UnexcusedAbsentCount` (`int`)
  - `Status` (`ClassJournalStatus`), `CurrentVersionNumber` (`int`, bắt đầu từ `1`, tăng lên khi xác nhận lại sau `Reopened`)
  - `LecturerConfirmedAt` (`DateTimeOffset?`), `LecturerConfirmedBy` (`string?`), `LecturerConfirmedByUserId` (`Guid?`)
  - `ClassManagerVerifiedAt` (`DateTimeOffset?`), `ClassManagerVerifiedBy` (`string?`), `ClassManagerVerifiedByUserId` (`Guid?`), `ClassManagerVerificationNote` (`string?`, `NVARCHAR(500)`)
  - `LastReopenedAt` (`DateTimeOffset?`), `LastReopenedBy` (`string?`), `LastReopenedByUserId` (`Guid?`), `LastReopenReason` (`string?`, `NVARCHAR(500)`)
  - `IsDeleted`, `DeletedAt`, `DeletedBy`, `RowVersion`
- **Bất biến miền (`Domain Invariants`):**
  - `ExcusedAbsentCount + UnexcusedAbsentCount == AbsentCount` và `PresentCount + AbsentCount == RosterCount`.
  - Nếu `ContentCompletionStatus != Completed` thì bắt buộc nhập `ContentAdjustmentOrIncompleteReason` (`FR-LOG-003`).
  - **Khóa bất biến sau xác nhận (`FR-LOG-011`):** Khi `Status` là `LecturerConfirmed` hoặc `ClassManagerVerified`, mọi lời gọi chỉnh sửa nội dung, buổi học thực tế hoặc điểm danh đều bị từ chối với mã lỗi `CLASS_JOURNAL_CONFIRMED_IMMUTABLE`. Chỉ được phép sửa khi `Status` là `Draft` hoặc `Reopened`.
  - `SoftDelete` chỉ được phép khi `Status == Draft` và `CurrentVersionNumber == 1` (chưa từng xác nhận lần nào). Sổ đầu bài đã từng được Giảng viên xác nhận không bao giờ được xóa (`SRS Mục 6`).

#### 4. Hai Thực thể Lịch sử Bất biến (`Write-Once / Append-Only`)
- **`ClassJournalVersionSnapshot` (`EntityBase` – `FR-LOG-012`):**
  - `ElectronicClassJournalId`, `CourseOfferingId`, `VersionNumber` (`int`), `SnapshotStage` (`LecturerConfirmed | ClassManagerVerified`), `SnapshotPayloadJson` (`NVARCHAR(MAX)` chụp toàn bộ thông tin `ActualLesson` + `ElectronicClassJournal` + danh sách `AttendanceRecords` tại thời điểm xác nhận), `CapturedAt` (`DateTimeOffset`), `CapturedBy` (`string`), `CapturedByUserId` (`Guid?`).
  - Không có phương thức `Update` hay `Delete`; mỗi lần mở lại và xác nhận lại sẽ tăng `CurrentVersionNumber` lên `v + 1` và chèn dòng snapshot mới, giữ nguyên `v1..v`.
- **`ClassJournalConfirmationEvent` (`EntityBase` – `FR-LOG-011`, `FR-LOG-012`):**
  - `ElectronicClassJournalId`, `CourseOfferingId`, `EventType` (`ClassJournalEventType`), `VersionNumber` (`int`), `FromStatus` (`ClassJournalStatus?`), `ToStatus` (`ClassJournalStatus`), `ReasonOrNote` (`string?`), `BeforeSummaryJson` (`string?`), `AfterSummaryJson` (`string?`), `OccurredAt` (`DateTimeOffset`), `ActorUserName` (`string`), `ActorUserId` (`Guid?`).

#### 5. Thực thể `AttendanceRecord` (`AuditableEntity, IConcurrencyTracked`)
- **Trường dữ liệu:**
  - `Id` (`Guid`), `ElectronicClassJournalId` (`Guid`), `ActualLessonId` (`Guid`), `CourseOfferingId` (`Guid`), `StudentId` (`Guid`)
  - `RosterOrderNumber` (`int`), `SnapshotStudentCode` (`string`, `NVARCHAR(50)`), `SnapshotStudentFullName` (`string`, `NVARCHAR(200)`), `SnapshotClassCode` (`string`, `NVARCHAR(40)`)
  - `Status` (`LessonAttendanceStatus`)
  - `AttendedPeriods` (`int`), `ExcusedAbsentPeriods` (`int`), `UnexcusedAbsentPeriods` (`int`)
  - `AbsenceReasonOrNote` (`string?`, `NVARCHAR(500)`)
  - `RowVersion`
- **Bất biến miền (`Domain Invariants`):**
  - Học viên bắt buộc thuộc `CourseOfferingStudents` của đúng `CourseOfferingId` (chống tuyệt đối việc ghi điểm danh học viên ngoài học phần).
  - `AttendedPeriods >= 0`, `ExcusedAbsentPeriods >= 0`, `UnexcusedAbsentPeriods >= 0`.
  - **Tổng số tiết bảo toàn tuyệt đối:** `AttendedPeriods + ExcusedAbsentPeriods + UnexcusedAbsentPeriods == ActualLesson.ActualPeriodCount`.
  - Nhất quán trạng thái – số tiết:
    - Nếu `ExcusedAbsentPeriods == 0 && UnexcusedAbsentPeriods == 0` → `Status == Present`.
    - Nếu `UnexcusedAbsentPeriods > 0` → `Status == UnexcusedAbsence` (bất kể có tiết vắng có phép trong cùng buổi hay không, số tiết từng loại vẫn được giữ tách bạch chính xác!).
    - Nếu `ExcusedAbsentPeriods > 0 && UnexcusedAbsentPeriods == 0` → `Status == ExcusedAbsence`.

---

## 3. Luồng Nghiệp vụ Chi tiết (7 Business Workflows)

```mermaid
stateDiagram-v2
    [*] --> Draft : 1. GV lập Sổ đầu bài (từ ScheduledLesson hoặc buổi phát sinh)
    Draft --> Draft : 2 & 3. GV cập nhật nội dung, số tiết, điểm danh HV
    Draft --> LecturerConfirmed : 4. GV trực tiếp dạy Xác nhận (Chụp Snapshot v1 & Khóa sửa)
    LecturerConfirmed --> ClassManagerVerified : 5. Chủ nhiệm / CB quản lý lớp Kiểm tra & Xác nhận
    LecturerConfirmed --> Reopened : 7a. QLĐT Mở lại có lý do bắt buộc + Audit
    ClassManagerVerified --> Reopened : 7b. QLĐT Mở lại có lý do bắt buộc + Audit
    Reopened --> Reopened : GV chỉnh sửa nội dung / điểm danh trên bản mở lại
    Reopened --> LecturerConfirmed : 7c. GV Xác nhận lại (Version = v + 1, giữ nguyên Snapshot cũ)
```

### Luồng 1: Giảng viên khởi tạo Sổ đầu bài (`Create Class Journal Entry`)
1. Giảng viên mở màn hình `/hoc-thuat/so-dau-bai`, chọn Học phần (`CourseOffering` ở trạng thái `Open` hoặc `Teaching`, chưa `Closed`).
2. **Hai phương thức khởi tạo (`FR-TT-010`):**
   - **Theo buổi lịch dự kiến (`ScheduledLessonId != null`):** Chọn một buổi `ScheduledLesson` của học phần (chưa bị `Cancelled`/`RescheduledOut` và chưa có Sổ đầu bài hiệu lực gắn với nó). Hệ thống tự điền sẵn Ngày học, Tiết bắt đầu – kết thúc, Phòng học, Giảng viên chính/hỗ trợ và Nội dung dự kiến sang biểu mẫu thực tế để Giảng viên đối chiếu/điều chỉnh theo thực tế diễn ra.
   - **Buổi phát sinh / Học bù chưa có slot dự kiến (`ScheduledLessonId == null`):** Chọn chế độ buổi phát sinh (`UnscheduledMakeUp` hoặc `AuthorizedAdHoc`), nhập thông tin thực tế kèm lý do phát sinh bắt buộc. Hệ thống **tuyệt đối không tự sinh bản ghi `ScheduledLesson` giả** vào bảng thời khóa biểu dự kiến (`FR-TT-010`).
3. Hệ thống nạp toàn bộ học viên đang `Active` trong `CourseOfferingStudents` của Học phần (theo thứ tự `RosterOrderNumber`), mặc định tất cả `Present` (`AttendedPeriods = ActualPeriodCount`, `Excused = 0`, `Unexcused = 0`), và lưu bản ghi ở trạng thái `Draft` (`CurrentVersionNumber = 1`).

### Luồng 2: Ghi nhận nội dung giảng dạy và số tiết thực tế (`Record Content & Actual Periods`)
1. Giảng viên ghi nhận `ActualDate`, `ActualStartPeriod`, `ActualEndPeriod`, `ActualRoomOrLocationName`, `LessonContent`, `ContentCompletionStatus` (nếu chọn *Hoàn thành một phần* hoặc *Chuyển nội dung* thì bắt buộc nhập lý do), `LearningAndDisciplineRemarks` và thông tin dạy thay (nếu giảng viên trực tiếp đứng lớp khác với giảng viên chính dự kiến).
2. Hệ thống tự động chạy 2 bộ kiểm tra miền:
   - **Đối chiếu lệch lịch (`FR-LOG-009`):** Nếu có `ScheduledLessonId`, tự động phát hiện và lưu chi tiết mọi khác biệt về Ngày, Khung tiết, Số tiết, Phòng học hoặc Giảng viên vào `HasScheduleDiscrepancy` & `DiscrepancySummary`.
   - **Kiểm soát giới hạn tiết hợp lý (`FR-LOG-010`):** Đối chiếu với cấu hình `ClassJournal.PeriodVariancePolicy`. Nếu vượt ngưỡng cho phép mà chưa nhập `PeriodVarianceExplanation`, hệ thống chặn lưu/xác nhận và yêu cầu Giảng viên nhập giải trình rõ ràng.

### Luồng 3: Điểm danh học viên trong buổi học (`Record Student Attendance`)
1. Trên lưới điểm danh của Sổ đầu bài (đang ở `Draft` hoặc `Reopened`), Giảng viên tích chọn trạng thái cho từng học viên trong `CourseOfferingStudents`:
   - **Có mặt (`Present`):** Tự động gán `AttendedPeriods = ActualPeriodCount`, `ExcusedAbsentPeriods = 0`, `UnexcusedAbsentPeriods = 0`.
   - **Vắng có lý do (`ExcusedAbsence`):** Mặc định vắng cả buổi (`ExcusedAbsentPeriods = ActualPeriodCount`, `AttendedPeriods = 0`), cho phép chỉnh số tiết vắng thực tế (ví dụ buổi `4` tiết, xin về sớm `2` tiết → `Attended = 2, Excused = 2`) kèm ghi chú lý do.
   - **Vắng không lý do (`UnexcusedAbsence`):** Mặc định vắng cả buổi (`UnexcusedAbsentPeriods = ActualPeriodCount`, `AttendedPeriods = 0`), cho phép chỉnh chi tiết số tiết (hỗ trợ cả trường hợp phức tạp trong 1 buổi nếu có) miễn sao tổng đúng bằng `ActualPeriodCount`.
2. Nếu Giảng viên thay đổi `ActualStartPeriod`/`ActualEndPeriod` làm đổi `ActualPeriodCount`, hệ thống tự động đồng bộ lại `AttendedPeriods` của các học viên đang `Có mặt` và kiểm tra tổng tiết của các học viên vắng trước khi lưu.
3. Header của `ElectronicClassJournal` luôn tự tính lại chính xác `RosterCount`, `PresentCount`, `AbsentCount`, `ExcusedAbsentCount`, `UnexcusedAbsentCount` từ tập `AttendanceRecords` (không cho nhập tay con số tổng lệch với danh sách vắng).

### Luồng 4: Giảng viên xác nhận Sổ đầu bài (`Lecturer Confirmation`)
1. Chỉ **Giảng viên trực tiếp giảng dạy buổi học đó** (`TaughtByLecturerId == CurrentLecturerId`) — hoặc người được phân quyền đặc biệt nếu có quy định — mới được bấm **Xác nhận buổi học đã thực hiện** (`FR-LOG-004`).
2. Trước khi chuyển sang `LecturerConfirmed`, hệ thống kiểm tra toàn bộ điều kiện bắt buộc: đầy đủ nội dung bài dạy, đủ bản ghi điểm danh khớp 100% sĩ số active, giải trình vượt tiết (nếu có), lý do dạy thay / chưa hoàn thành nội dung (nếu có).
3. Trong cùng một SQL Transaction:
   - Chuyển `Status = LecturerConfirmed`, ghi `LecturerConfirmedAt`, `LecturerConfirmedBy`.
   - Nếu xác nhận từ trạng thái `Reopened`, tăng `CurrentVersionNumber` lên `+1`.
   - Chụp bản ghi bất biến `ClassJournalVersionSnapshot` (JSON đầy đủ của phiên bản vừa xác nhận).
   - Ghi `ClassJournalConfirmationEvent` và `AuditLog` (`CLASS_JOURNAL_LECTURER_CONFIRMED`).
   - Nếu `CourseOffering.Status == Open`, có thể giữ nguyên hoặc hỗ trợ `QLĐT` theo dõi tiến độ tiết xác nhận tăng lên ngay lập tức.

### Luồng 5: Cán bộ quản lý lớp / Chủ nhiệm kiểm tra xác nhận (`Class-Management Verification`)
1. Cán bộ có quyền `Academic.Journal.VerifyClass` (mặc định cấp cho `CHU_NHIEM` và `QLĐT` theo `DEC-ADR-016` / `OQ-02`, cấu hình được trong Ma trận Vai trò – Quyền đúng theo `FR-LOG-005`) mở Sổ đầu bài đang ở trạng thái `LecturerConfirmed` trong phạm vi Data Scope lớp được giao.
2. Kiểm tra quân số có mặt, danh sách học viên vắng có phép/không phép, nhận xét kỷ luật lớp và bấm **Xác nhận kiểm tra cấp quản lý lớp** (kèm ghi chú kiểm tra tùy chọn).
3. Hệ thống chuyển `Status = ClassManagerVerified`, chụp snapshot mốc `ClassManagerVerified`, ghi `ClassJournalConfirmationEvent` và `AuditLog` (`CLASS_JOURNAL_MANAGER_VERIFIED`).

### Luồng 6: Phòng QLĐT giám sát tiến độ & 4 nhóm cảnh báo bất thường (`QLĐT Monitoring`)
`QLĐT` (và các vai trò có quyền xem theo Scope) theo dõi bảng điều khiển giám sát Sổ đầu bài với **4 bộ phát hiện cảnh báo tự động (`FR-LOG-006..010`)**:
1. **Thiếu sổ đầu bài (`MissingJournalForPastSchedule` – `FR-LOG-007`):** Các buổi `ScheduledLesson` có `Status == Scheduled`, `LessonDate < BusinessToday` (hoặc đến hết ngày hiện tại) nhưng chưa có bất kỳ `ActualLesson` hiệu lực nào tham chiếu tới.
2. **Chưa được Giảng viên xác nhận (`UnconfirmedJournal` – `FR-LOG-008`):** Các bản ghi `ElectronicClassJournal` đang nằm ở `Draft` hoặc `Reopened` chưa hoàn tất xác nhận.
3. **Lệch so với lịch dự kiến (`ScheduleDiscrepancy` – `FR-LOG-009`):** Các buổi có `HasScheduleDiscrepancy == true` (khác ngày, khác tiết, khác phòng, khác giảng viên, hoặc buổi phát sinh ngoài lịch dự kiến).
4. **Vượt giới hạn tiết hợp lý (`ExcessivePeriodVariance` – `FR-LOG-010`):** Các buổi có `ExceedsPeriodThreshold == true` kèm nội dung giải trình `PeriodVarianceExplanation` để `QLĐT` hậu kiểm.

### Luồng 7: Mở lại có kiểm soát và chỉnh sửa theo phiên bản (`Controlled Reopening & Versioned Correction`)
1. Khi phát hiện sai sót trên Sổ đầu bài đã ở `LecturerConfirmed` hoặc `ClassManagerVerified`, Giảng viên hoặc Chủ nhiệm **không thể sửa trực tiếp** (`FR-LOG-011`).
2. Người có quyền `Academic.Journal.Reopen` (mặc định chỉ `QLĐT` theo `DEC-ADR-016` / `OQ-02`) thực hiện thao tác **Mở lại Sổ đầu bài** với `ReopenReason` bắt buộc.
3. Hệ thống chuyển `Status = Reopened`, ghi `LastReopenedAt/By/Reason`, ghi `ClassJournalConfirmationEvent(Reopened)` và `AuditLog` (`CLASS_JOURNAL_REOPENED`), đồng thời **giữ nguyên tuyệt đối** toàn bộ các dòng `ClassJournalVersionSnapshot` đã chụp trước đó (`FR-LOG-012`).
4. Giảng viên chỉnh sửa thông tin cần thiết và bấm **Xác nhận lại**: hệ thống tăng `CurrentVersionNumber` (ví dụ từ `1` lên `2`), chuyển lại sang `LecturerConfirmed` (yêu cầu quản lý lớp kiểm tra lại nếu áp dụng) và chèn bản chụp `ClassJournalVersionSnapshot` `Version 2` mới bên cạnh `Version 1`.

---

## 4. Thiết kế Cơ sở Dữ liệu & Quan hệ Thực thể (Database & ERD)

### 4.1 Chiến lược Schema & Migration Cộng thêm (Strictly Additive)
- Toàn bộ bảng mới đặt trong schema **`[Academic]`** do `AcademicDbContext` quản lý, giữ nguyên kiến trúc **7 Bounded Schemas / 7 DbContexts** (`Slice0InfrastructureIntegrationTests` tiếp tục xanh 100%).
- **Một migration cộng thêm duy nhất cho Slice 3B:** `AddActualLessonsAndElectronicClassJournals` trên `AcademicDbContext`.
- **0 lệnh `ALTER TABLE` hay `DROP`** lên 11 bảng `[Academic]` đã có của Slice 3 và Slice 3A.
- Mọi khóa ngoại vật lý trong nội bộ `[Academic]` dùng `DeleteBehavior.Restrict` (`ON DELETE NO ACTION`). Các tham chiếu sang `[Personnel]` (`ClassId`, `TaughtByLecturerId`, `StudentId`) và `[Identity]` (`UserId`) lưu `Guid` kèm Index theo đúng chuẩn của Slice 3 & Slice 3A.

### 4.2 Cấu trúc 6 Bảng Vật lý Đề xuất trong Schema `[Academic]`

| STT | Bảng vật lý (`[Academic].*`) | Khóa chính & Khóa ngoại vật lý (`Restrict`) | Ràng buộc Unique / Filtered Unique Index & Index Truy vấn |
|---|---|---|---|
| 1 | `ActualLessons` | - `PK_ActualLessons (Id)`<br>- `FK -> CourseOfferings(Id)`<br>- `FK -> ScheduledLessons(Id)` *(Nullable)* | - `UX_ActualLessons_ScheduledLessonId_Active` (`[ScheduledLessonId] WHERE [ScheduledLessonId] IS NOT NULL AND [IsDeleted] = 0`) *(Mỗi slot lịch dự kiến gắn tối đa 1 buổi thực tế hiệu lực; buổi bù/tách tạo buổi riêng)*<br>- `IX_ActualLessons_Course_ActualDate` (`CourseOfferingId, ActualDate, ActualStartPeriod`)<br>- `IX_ActualLessons_TaughtByLecturer_Date` (`TaughtByLecturerId, ActualDate`) |
| 2 | `ActualLessonLecturers` | - `PK_ActualLessonLecturers (Id)`<br>- `FK -> ActualLessons(Id)` | - `UX_ActualLessonLecturers_SingleMain` (`[ActualLessonId] WHERE [Role] = 'Main'`)<br>- `UX_ActualLessonLecturers_Lesson_Lecturer` (`ActualLessonId, LecturerId`)<br>- `IX_ActualLessonLecturers_LecturerId` (`LecturerId`) |
| 3 | `ElectronicClassJournals` | - `PK_ElectronicClassJournals (Id)`<br>- `FK -> ActualLessons(Id)`<br>- `FK -> CourseOfferings(Id)` | - `UX_ElectronicClassJournals_ActualLessonId` (`[ActualLessonId] WHERE [IsDeleted] = 0`) *(Quan hệ 1-1 chặt chẽ với `ActualLesson`)*<br>- `IX_ElectronicClassJournals_Course_Status` (`CourseOfferingId, Status`)<br>- `IX_ElectronicClassJournals_Class_Status` (`ClassId, Status`) |
| 4 | `AttendanceRecords` | - `PK_AttendanceRecords (Id)`<br>- `FK -> ElectronicClassJournals(Id)`<br>- `FK -> ActualLessons(Id)`<br>- `FK -> CourseOfferings(Id)` | - `UX_AttendanceRecords_Journal_Student` (`ElectronicClassJournalId, StudentId`) *(Mỗi học viên chỉ có đúng 1 dòng điểm danh trong 1 buổi học)*<br>- `IX_AttendanceRecords_Course_Student` (`CourseOfferingId, StudentId`) *(Tối ưu hóa sẵn cho Slice 3C/3D truy vấn theo học phần + học viên)* |
| 5 | `ClassJournalVersionSnapshots` | - `PK_ClassJournalVersionSnapshots (Id)`<br>- `FK -> ElectronicClassJournals(Id)`<br>- `FK -> CourseOfferings(Id)` | - `UX_ClassJournalVersionSnapshots_Journal_Version_Stage` (`ElectronicClassJournalId, VersionNumber, SnapshotStage`)<br>- `IX_ClassJournalVersionSnapshots_Course_CapturedAt` (`CourseOfferingId, CapturedAt DESC`) |
| 6 | `ClassJournalConfirmationEvents` | - `PK_ClassJournalConfirmationEvents (Id)`<br>- `FK -> ElectronicClassJournals(Id)` | - `IX_ClassJournalConfirmationEvents_Journal_OccurredAt` (`ElectronicClassJournalId, OccurredAt DESC`) |

### 4.3 Sơ đồ Quan hệ Thực thể (ERD Slice 3 + 3A + 3B)

```mermaid
erDiagram
    COURSE_OFFERING ||--o{ COURSE_OFFERING_LECTURER : "assigned lecturers (Slice 3)"
    COURSE_OFFERING ||--o{ COURSE_OFFERING_STUDENT : "roster snapshot (Slice 3)"
    COURSE_OFFERING ||--o| TEACHING_SCHEDULE : "planned timetable (Slice 3A)"
    TEACHING_SCHEDULE ||--o{ SCHEDULED_LESSON : "planned slots (Slice 3A)"

    COURSE_OFFERING ||--o{ ACTUAL_LESSON : "actual sessions (Slice 3B)"
    SCHEDULED_LESSON o|--o| ACTUAL_LESSON : "optional link (FR-TT-009..010)"
    ACTUAL_LESSON ||--o{ ACTUAL_LESSON_LECTURER : "1 Main + N Supporting"
    ACTUAL_LESSON ||--|| ELECTRONIC_CLASS_JOURNAL : "1-1 class journal"
    ELECTRONIC_CLASS_JOURNAL ||--o{ ATTENDANCE_RECORD : "1 per active roster student"
    COURSE_OFFERING_STUDENT ||--o{ ATTENDANCE_RECORD : "validates StudentId in offering"
    ELECTRONIC_CLASS_JOURNAL ||--o{ CLASS_JOURNAL_VERSION_SNAPSHOT : "immutable version snapshots"
    ELECTRONIC_CLASS_JOURNAL ||--o{ CLASS_JOURNAL_CONFIRMATION_EVENT : "append-only workflow trail"
```

---

## 5. Use Cases, Validation, Phân quyền RBAC/Data Scope, UI & Audit

### 5.1 Application Use Cases (`QuanLyThi_ASET.Application/Features/Academic/`)

Tách riêng vào 2 tệp sạch sẽ `ClassJournalContracts.cs` (`IClassJournalService` + DTOs) và `ClassJournalUseCases.cs` (MediatR Queries/Commands + FluentValidation):

#### Queries
1. `GetClassJournalsPagedQuery` (`[RequirePermission(requireAll: false, View, WriteConfirm, VerifyClass, Reopen)]`):
   - Phân trang phía server, lọc theo Năm học, Học kỳ, Khoa, Lớp (`PLATOON`/`CUSTOM`), Học phần, Giảng viên, Khoảng ngày học thực tế, Trạng thái (`Draft`, `LecturerConfirmed`, `ClassManagerVerified`, `Reopened`), Cờ lệch lịch (`HasScheduleDiscrepancy`), Cờ vượt tiết (`ExceedsPeriodThreshold`).
2. `GetClassJournalDetailQuery(Guid ElectronicClassJournalId)`:
   - Trả về đầy đủ thông tin `ActualLesson`, đối chiếu song song với `ScheduledLesson` (nếu có), thông tin `ElectronicClassJournal`, danh sách `AttendanceRecords` (sắp theo `RosterOrderNumber`), danh sách các phiên bản `ClassJournalVersionSnapshots` đã chụp và dòng thời gian `ClassJournalConfirmationEvents`.
3. `GetPendingScheduledLessonsForJournalQuery(Guid CourseOfferingId)`:
   - Trả về các buổi `ScheduledLesson` hiệu lực của Học phần chưa có Sổ đầu bài để Giảng viên chọn nhanh khi lập sổ mới.
4. `GetClassJournalMonitoringSummaryQuery` (`FR-LOG-006..010`):
   - Trả về các chỉ số KPI giám sát và danh sách chi tiết 4 nhóm cảnh báo: (1) Buổi dự kiến đã qua ngày chưa lập sổ; (2) Sổ đang nháp/mở lại chưa được GV xác nhận; (3) Sổ có sai khác với lịch dự kiến; (4) Sổ vượt ngưỡng số tiết kèm giải trình.
5. `ExportClassJournalsExcelQuery` & `ExportClassJournalDetailReportQuery` (`FR-LOG-013`):
   - Xuất báo cáo Sổ đầu bài theo bộ lọc (tuân thủ Data Scope) ra tệp `.xlsx` (`ClosedXML` trên `MemoryStream`) và biểu mẫu in/PDF (xem Mục 5.6).

#### Commands (Tất cả đều đánh dấu `ITransactionalCommand`)
1. `CreateClassJournalCommand`:
   - Khởi tạo đồng thời `ActualLesson`, `ActualLessonLecturers`, `ElectronicClassJournal` (`Status = Draft`, `Version = 1`), tự động sinh `AttendanceRecords` từ `CourseOfferingStudents` (`EnrollmentStatus == Active`), kiểm tra đối chiếu lệch lịch & giải trình vượt tiết, ghi `ClassJournalConfirmationEvent(Created)` + `AuditLog`.
2. `UpdateClassJournalCommand`:
   - Chỉ cho phép khi `Status` là `Draft` hoặc `Reopened`. Cập nhật thông tin buổi học thực tế, nội dung giảng dạy và danh sách điểm danh học viên; tính lại quân số và cờ cảnh báo lệch lịch/vượt tiết; ghi `ClassJournalConfirmationEvent` + `AuditLog`.
3. `ConfirmClassJournalByLecturerCommand`:
   - Chuyển `Draft | Reopened -> LecturerConfirmed` (nếu từ `Reopened` thì `CurrentVersionNumber++`), chụp `ClassJournalVersionSnapshot` bất biến, ghi `ClassJournalConfirmationEvent(LecturerConfirmed)` + `AuditLog`.
4. `VerifyClassJournalByClassManagerCommand`:
   - Kiểm tra quyền `Academic.Journal.VerifyClass` + Data Scope lớp → chuyển `LecturerConfirmed -> ClassManagerVerified`, chụp `ClassJournalVersionSnapshot` mốc kiểm tra lớp, ghi `ClassJournalConfirmationEvent(ClassManagerVerified)` + `AuditLog`.
5. `ReopenClassJournalCommand`:
   - Kiểm tra quyền `Academic.Journal.Reopen` + `Reason` bắt buộc → chuyển `LecturerConfirmed | ClassManagerVerified -> Reopened` (không xóa/ghi đè snapshot cũ), ghi `ClassJournalConfirmationEvent(Reopened)` + `AuditLog`.
6. `DeleteDraftClassJournalCommand`:
   - Chỉ cho phép xóa mềm bản nháp lần đầu (`Status == Draft && CurrentVersionNumber == 1`) khi tạo nhầm buổi; từ chối tuyệt đối nếu sổ đã từng được xác nhận.

### 5.2 Quy tắc Kiểm tra Hợp lệ (`FluentValidation` & Domain Guards)
- `CourseOffering` phải tồn tại, không ở trạng thái `Draft` (chưa mở) và không ở trạng thái `Closed` (`COURSE_OFFERING_CLOSED_IMMUTABLE`).
- `ActualStartPeriod >= 1`, `ActualEndPeriod >= ActualStartPeriod`, `ActualEndPeriod <= MaxPeriodsPerDay` (mặc định `16`, đọc từ `BusinessConfigurations`).
- `LessonContent` bắt buộc không rỗng (`<= 2000` ký tự); `ActualRoomOrLocationName` bắt buộc không rỗng (`<= 200` ký tự).
- Nếu `ScheduledLessonId != null`: buổi dự kiến đó phải thuộc **đúng cùng `CourseOfferingId`**, không ở trạng thái `Cancelled`/`RescheduledOut`, và chưa gắn với một `ActualLesson` hiệu lực khác.
- Nếu `ScheduledLessonId == null`: bắt buộc nhập `SubstituteOrAdHocReason` nêu rõ lý do phát sinh buổi học ngoài lịch dự kiến (`FR-TT-010`).
- Nếu giảng viên trực tiếp dạy (`TaughtByLecturerId`) không nằm trong danh sách giảng viên đang active của `CourseOfferingLecturers` (hoặc `ScheduledLessonLecturers` đã được duyệt điều động ở Slice 3A): bắt buộc bật `IsSubstituteTeaching = true` và nhập `SubstituteOrAdHocReason` (`FR-LOG-003`).
- Nếu `ExceedsPeriodThreshold == true`: bắt buộc nhập `PeriodVarianceExplanation` tối thiểu 10 ký tự (`FR-LOG-010`).
- Danh sách điểm danh khi lưu/xác nhận phải khớp **chính xác tập học viên đang `Active` trong `CourseOfferingStudents`** của học phần đó (không thiếu, không thừa, không lẫn học viên của học phần khác); với từng dòng: `AttendedPeriods + ExcusedAbsentPeriods + UnexcusedAbsentPeriods == ActualPeriodCount`.
- Khi mở lại (`ReopenClassJournalCommand`): `Reason` bắt buộc không rỗng (`<= 500` ký tự).

### 5.3 Thiết kế Phân quyền RBAC & Data Scope (`FR-IAM-004`, `FR-LOG-004..006`, `FR-LOG-011`, `DEC-ADR-016`)

#### Bổ sung 4 mã quyền vào `PermissionCatalog.ClassJournal` (tổng số quyền hệ thống tăng từ `41` lên `45`)

| Hằng số C# | Mã quyền lưu DB | Vai trò được gán mặc định | Ràng buộc `ValidateRolePermissionsAssignment` (Separation of Duties) |
|---|---|---|---|
| `ClassJournal.View` | `"Academic.Journal.View"` | `BGD`, `QLDT`, `PQLHV`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN` *(Đã chốt `BQ-3B-03`: cấp quyền chỉ đọc cho `BGĐ`)* | Chặn `HOC_VIEN`, `COI_THI`, `ADMIN` kỹ thuật mặc định. |
| `ClassJournal.WriteAndConfirm` | `"Academic.Journal.WriteConfirm"` | `GIANG_VIEN` | Cấm gán cho `BGD`, `ADMIN`, `COI_THI`, `HOC_VIEN`, `PQLHV`, `CHU_NHIEM`. |
| `ClassJournal.VerifyClass` | `"Academic.Journal.VerifyClass"` | `CHU_NHIEM`, `QLDT` *(cấu hình được qua Ma trận Vai trò – `FR-LOG-005`)* | Cấm gán cho `HOC_VIEN`, `COI_THI`, `ADMIN`, `BGD`. |
| `ClassJournal.Reopen` | `"Academic.Journal.Reopen"` | `QLDT` | Cấm gán cho `GIANG_VIEN` (GV không tự mở khóa sổ đã xác nhận), `CHU_NHIEM`, `HOC_VIEN`, `COI_THI`, `ADMIN`, `BGD`. |

#### Thực thi Data Scope ở Tầng Server (`ClassJournalService`)
- `QLDT` / `PQLHV` (với quyền `.View`): truy vấn giám sát toàn Học viện.
- `KHOA`: chỉ xem Sổ đầu bài của các `CourseOffering` thuộc Khoa mình (`Subject.FacultyId IN scope.FacultyIds`).
- `CHU_NHIEM`: chỉ xem và chỉ được `VerifyClass` trên các Sổ đầu bài có `CourseOffering.ClassId` thuộc lớp mình đang có phân công Chủ nhiệm hiệu lực (`HomeroomAssignment.EndAt == null` và `ClassId IN scope.HomeroomClassIds`).
- `GIANG_VIEN`:
  - **Xem (`View`):** Các Sổ đầu bài thuộc `CourseOffering` mình được phân công (`CourseOfferingLecturers.IsActive`) **hoặc** các buổi mình được phân công dạy thay trên `ScheduledLessonLecturers` / `ActualLesson`.
  - **Lập & Sửa (`Create` / `Update`):** Thuộc phân công giảng dạy của Học phần hoặc buổi dạy thay được phân công.
  - **Xác nhận (`ConfirmByLecturer`):** Bắt buộc `currentUser` chính là `ActualLesson.TaughtByLecturerId` (người trực tiếp đứng lớp giảng dạy buổi đó xác nhận theo `FR-LOG-004`).
- `HOC_VIEN`, `COI_THI`, `ADMIN` kỹ thuật: không có quyền truy cập Sổ đầu bài (bị chặn `403 ForbiddenAccessException` ngay tại `AuthorizationBehavior`).

### 5.4 Thiết kế Giao diện Người dùng (`QuanLyThi_ASET.Web`)
- **Tuyến trang mới:** `/hoc-thuat/so-dau-bai` (`Components/Pages/Academic/ElectronicClassJournalManagement.razor`, `@rendermode InteractiveServer`, gọi 100% qua `IAppDispatcher`, không chứa logic nghiệp vụ trong `.razor`).
- **Đăng ký Menu (`NavigationCatalog.cs`):** Thêm mục `"Sổ đầu bài điện tử"` (`Icon = "fact_check"`, nhóm `"QUẢN LÝ HỌC THUẬT"`) ngay dưới `"Thời khóa biểu & Tiến độ tiết"`, hiển thị khi người dùng có bất kỳ quyền nào trong `Academic.Journal.*`.
- **Bố cục màn hình gồm 4 khu vực chức năng rõ ràng:**
  1. **Thanh KPI & Bảng Cảnh báo Giám sát (`FR-LOG-006..010`):** Hiển thị 4 thẻ đếm số buổi *Quá hạn chưa lập sổ*, *Chưa xác nhận GV*, *Lệch lịch dự kiến*, *Vượt ngưỡng số tiết* (bấm vào từng thẻ để lọc/xem danh sách cảnh báo chi tiết; nút *"Lập sổ ngay"* trên dòng lịch dự kiến thiếu sổ dành cho Giảng viên).
  2. **Bộ lọc & Lưới Danh sách Sổ đầu bài (`RadzenDataGrid` server-side paging):** Lọc theo Học kỳ, Học phần, Lớp (`PLATOON`/`CUSTOM`), Trạng thái, Chỉ hiện lệch lịch/vượt tiết; nút Xuất báo cáo `.xlsx` và Xuất bản in/PDF.
  3. **Biểu mẫu Lập / Chỉnh sửa Sổ đầu bài & Lưới Điểm danh Học viên nhanh:**
     - Chọn Học phần → Chọn buổi từ Thời khóa biểu dự kiến (tự điền thông tin kế hoạch và hiển thị hộp so sánh Kế hoạch vs. Thực tế theo thời gian thực) hoặc chọn Buổi phát sinh.
     - Nhập ngày/tiết thực tế, phòng, giảng viên trực tiếp/dạy thay, nội dung, mức độ hoàn thành, nhận xét học tập và giải trình vượt tiết (tự động hiện ô bắt buộc khi vượt tiết).
     - **Lưới điểm danh nhanh:** Nút *"Đánh dấu tất cả Có mặt"*, nút chọn nhanh `Có mặt | Vắng có lý do | Vắng không lý do` trên từng học viên, ô chỉnh số tiết vắng (khi vắng 1 phần buổi học) và ô ghi chú lý do vắng; thanh tổng kết trực tiếp: `Sĩ số: X | Có mặt: Y | Vắng có phép: Z1 | Vắng không phép: Z2`.
  4. **Ngăn Chi tiết Phiên bản, Đối chiếu Lịch sử Snapshot & Thao tác Quy trình:**
     - Nút **Giảng viên xác nhận**, **Quản lý lớp xác nhận kiểm tra**, **QLĐT Mở lại sổ (có hộp nhập lý do bắt buộc)**.
     - Xem danh sách các phiên bản `Version 1, Version 2...` đã đóng băng và dòng thời gian `ClassJournalConfirmationEvents`.

### 5.5 Yêu cầu Kiểm toán & Bảo toàn Lịch sử (`Audit & History Requirements`)
Mọi thao tác thay đổi trạng thái dữ liệu đều ghi **hai tầng vết bất biến** trong cùng một giao dịch:
1. **Lịch sử nghiệp vụ chuyên biệt (`[Academic].[ClassJournalConfirmationEvents]` & `[Academic].[ClassJournalVersionSnapshots]`):** Phục vụ hiển thị trực tiếp trên giao diện Sổ đầu bài cho Giảng viên, Chủ nhiệm, Khoa và QLĐT đối chiếu từng phiên bản trước/sau khi mở lại.
2. **Nhật ký kiểm toán hệ thống (`[Audit].[AuditLogs]` qua `IAuditService`):**
   - `CLASS_JOURNAL_CREATED`
   - `CLASS_JOURNAL_UPDATED`
   - `CLASS_JOURNAL_DRAFT_DELETED`
   - `CLASS_JOURNAL_LECTURER_CONFIRMED`
   - `CLASS_JOURNAL_MANAGER_VERIFIED`
   - `CLASS_JOURNAL_REOPENED` (bắt buộc lưu `reason`, `beforeState`, `afterState`)
   - `CLASS_JOURNAL_REPORT_EXPORTED`

### 5.6 Xử lý Xuất Excel và PDF Không thêm Thư viện Ngoài Không cần thiết (`FR-LOG-013`)
- **Xuất Excel (`.xlsx`):** Sử dụng gói `ClosedXML` (`0.104.2`) **đã có sẵn** trong `QuanLyThi_ASET.Infrastructure.csproj`, kết xuất trực tiếp trên `MemoryStream` và trả về trình duyệt tải xuống (không lưu file vật lý xuống đĩa theo `ADR-006` / `DEC-ADR-015`).
- **Xuất PDF (`FR-LOG-013`):** Hiện tại solution chưa cài gói thư viện PDF bên thứ ba nào (và một số thư viện như QuestPDF có ràng buộc giấy phép thương mại, hoặc iText7 nặng nề). Chúng ta có thể viết một **bộ tạo tệp PDF bảng cơ bản thuần C# (`SimpleTabularPdfBuilder` ~250 dòng dùng chuẩn PDF 1.4 hỗ trợ font Unicode TrueType hệ thống Windows `Arial`/`Times New Roman` nhúng hoặc luồng in PDF chuẩn trên `MemoryStream`)** để không phải cài thêm bất kỳ gói NuGet mới nào, tuân thủ tuyệt đối ràng buộc *"Do not introduce unnecessary dependencies"* và *"mẫu biểu cơ bản, không giả định con dấu/chữ ký pháp quy"* (`08_OPEN_DECISIONS.md` dòng 38).

---

## 6. Chiến lược Kiểm thử (Unit & SQL Server Integration Tests)

### 6.1 Unit Tests (`tests/QuanLyThi_ASET.UnitTests/Domain/ClassJournalDomainRulesTests.cs`)
1. **Phân tách `ScheduledLesson` và `ActualLesson` (`FR-TT-009`, `FR-TT-010`):**
   - Khởi tạo `ActualLesson` gắn `ScheduledLessonId` và khởi tạo buổi phát sinh `ScheduledLessonId == null` (bắt buộc có lý do phát sinh; không đụng tới `ScheduledLesson`).
2. **Phát hiện sai khác 5 chiều (`FR-LOG-009`):**
   - Kiểm chứng `HasScheduleDiscrepancy == false` khi khớp ngày, tiết, phòng chuẩn hóa (`"p. 201"` vs `"P.201"`) và giảng viên chính; bật `true` kèm mô tả chính xác khi lệch bất kỳ tiêu chí nào.
3. **Kiểm soát giới hạn tiết hợp lý (`FR-LOG-010`):**
   - Chặn lưu/xác nhận khi `ActualPeriodCount` vượt số tiết kế hoạch của buổi dự kiến (hoặc vượt ngưỡng buổi phát sinh) mà không có `PeriodVarianceExplanation`; cho phép khi có giải trình hợp lệ và bật cờ `ExceedsPeriodThreshold = true` để cảnh báo `QLĐT`.
4. **Bất biến sĩ số & tổng số tiết điểm danh (`FR-LOG-002`, `FR-ATT-003`):**
   - Từ chối khi `Attended + Excused + Unexcused != ActualPeriodCount` hoặc âm; kiểm chứng cả trường hợp nghỉ cả buổi và nghỉ 1 phần số tiết trong buổi; kiểm chứng `PresentCount + ExcusedAbsentCount + UnexcusedAbsentCount == RosterCount`.
5. **Máy trạng thái xác nhận, khóa bất biến & bảo toàn Version Snapshot (`FR-LOG-011`, `FR-LOG-012`):**
   - Sau khi `ConfirmByLecturer`, mọi thao tác sửa nội dung, sửa tiết, sửa điểm danh hoặc xóa mềm đều ném `DomainException` (`CLASS_JOURNAL_CONFIRMED_IMMUTABLE`).
   - Sau khi `Reopen` (bắt buộc có lý do) và sửa rồi `ConfirmByLecturer` lại: `CurrentVersionNumber` tăng từ `1` lên `2`, cả Snapshot `v1` và Snapshot `v2` đều còn nguyên vẹn, dữ liệu bên trong Snapshot `v1` không bị thay đổi.
6. **Tương thích đầu vào với `AttendanceEligibilityEvaluator` (`DEC-ADR-017`):**
   - Chuyển đổi `AttendanceRecord` từ Sổ đầu bài đã xác nhận vs. Sổ đang nháp sang `TeachingSessionStudentAttendanceEntry` và kiểm chứng `AttendanceEligibilityEvaluator.EvaluateFromSessions` chỉ cộng tiết vắng của buổi đã xác nhận.

### 6.2 SQL Server Integration Tests (`tests/QuanLyThi_ASET.IntegrationTests/Slice3BElectronicClassJournalIntegrationTests.cs`)
Chạy trên database SQL Server thật được khởi tạo và dọn sạch cô lập (`IAsyncLifetime`):
1. **Khởi tạo môi trường sạch:** Xác minh môi trường `Production` có `0` Sổ đầu bài mẫu và cấu hình `ClassJournal.PeriodVariancePolicy` cùng 4 mã quyền `Academic.Journal.*` được seed idempotent.
2. **Kiểm thử Phân quyền & Data Scope nghiêm ngặt:**
   - `ADMIN`, `COI_THI`, `HOC_VIEN` bị chặn `403` khi xem hoặc lập Sổ đầu bài.
   - Giảng viên `GV3` không thuộc Học phần `HP-ATPM-B1` bị chặn lập sổ cho học phần đó; Giảng viên `GV1` lập được sổ; Giảng viên `GV2` (hỗ trợ) không thể bấm xác nhận thay cho buổi mà `GV1` là người trực tiếp giảng dạy.
   - Chủ nhiệm `B1-D48` xác nhận kiểm tra (`VerifyClass`) thành công cho sổ của lớp `B1-D48`, nhưng bị chặn `403` khi cố xác nhận sổ của lớp `B2-D48` hoặc lớp `CUSTOM` không do mình chủ nhiệm.
   - Giảng viên và Chủ nhiệm bị chặn `403` khi cố gọi `ReopenClassJournalCommand`; chỉ `QLĐT` mở lại được.
3. **Luồng E2E Kế hoạch → Thực tế → Cảnh báo → Mở lại theo Phiên bản:**
   - Lập 2 buổi `ScheduledLesson` (1 buổi ngày hôm qua, 1 buổi tuần trước) cho học phần `PLATOON` và 1 buổi cho học phần `CUSTOM`.
   - Truy vấn `GetClassJournalMonitoringSummaryQuery`: phát hiện đúng 2 buổi quá hạn chưa có Sổ đầu bài (`FR-LOG-007`).
   - Giảng viên lập Sổ đầu bài cho buổi 1 ở trạng thái `Draft` (có đổi phòng sang phòng khác và vượt 1 tiết có giải trình) + lập thêm 1 buổi phát sinh `ScheduledLessonId == null` → xác minh bảng `ScheduledLessons` **không** bị chèn thêm dòng giả (`FR-TT-010`), đồng thời bảng giám sát báo đúng cảnh báo *Chưa xác nhận* (`FR-LOG-008`), *Lệch lịch* (`FR-LOG-009`) và *Vượt tiết* (`FR-LOG-010`).
   - Giảng viên xác nhận → Chủ nhiệm lớp xác nhận → thử gọi `UpdateClassJournalCommand` bị chặn cứng → `QLĐT` mở lại có lý do → Giảng viên sửa 1 học viên từ `Vắng không lý do` sang `Vắng có lý do` và xác nhận lại lên `Version 2`.
   - Truy vấn trực tiếp SQL Server chứng minh: `ClassJournalVersionSnapshots` lưu đủ cả `Version 1` và `Version 2` bất biến; `ClassJournalConfirmationEvents` và `[Audit].[AuditLogs]` ghi đủ toàn bộ chuỗi sự kiện; bảng Tiến độ tiết (`GetCourseTeachingProgressPagedQuery`) cập nhật đúng `ConfirmedActualPeriods`; xuất báo cáo `.xlsx` và PDF trả về mảng byte hợp lệ không rỗng.

---

## 7. Các Quy tắc Nghiệp vụ Chưa chốt vs. Quyết định Kỹ thuật (Open Questions)

Tuân thủ nguyên tắc **không tự ý suy diễn quy tắc nghiệp vụ còn thiếu**, dưới đây là sự phân tách rõ ràng giữa các câu hỏi cần bạn quyết định và các quyết định kỹ thuật thuần túy:

### 7.1 Các Quyết định Nghiệp vụ đã Chốt cho Slice 3B (`BQ-3B-01..04` – Ngày 22/12/2026)

Toàn bộ 4 điểm nghiệp vụ của Slice 3B đã được người dùng xác nhận chốt trước khi triển khai:

| Mã quyết định | Nội dung nghiệp vụ | Phương án đã Chốt |
|---|---|---|
| **`BQ-3B-01`** | Quyền lập & xác nhận Sổ đầu bài khi có dạy thay (`FR-LOG-003`, `FR-LOG-004`) | **Chốt Phương án A (Phân quyền chặt chẽ):** Chỉ những giảng viên đang được phân công hiệu lực trong `CourseOfferingLecturers` **hoặc** đã được `QLĐT` ghi nhận phân công trên buổi học dự kiến (`ScheduledLessonLecturers`) mới được lập/xác nhận Sổ đầu bài cho Học phần đó. |
| **`BQ-3B-02`** | Mốc hiệu lực cộng số tiết thực tế đã dạy và dữ liệu điểm danh (`FR-LOG-004`, `FR-LOG-005`) | **Chốt tính ngay từ mốc `LecturerConfirmed` (bao gồm cả `ClassManagerVerified`):** Ngay khi Giảng viên trực tiếp đứng lớp xác nhận Sổ đầu bài, sổ bị khóa chỉnh sửa, chụp `Version Snapshot`, cộng số tiết vào `ConfirmedActualPeriods` và ghi nhận bản ghi điểm danh hiệu lực. Bước `ClassManagerVerified` là mốc kiểm tra/hậu kiểm cấp quản lý lớp (có danh sách lọc theo dõi riêng cho Chủ nhiệm và `QLĐT`). |
| **`BQ-3B-03`** | Quyền xem Sổ đầu bài của Ban Giám đốc (`BGD`) | **Chốt cấp quyền chỉ đọc `Academic.Journal.View` cho `BGD`:** Ban Giám đốc được xem dữ liệu Sổ đầu bài toàn Học viện (tuyệt đối giữ nguyên ràng buộc Separation of Duties: `BGĐ` không có quyền lập, sửa, xác nhận hay mở lại sổ). |
| **`BQ-3B-04`** | Kết nối `ConfirmedActualPeriods` vào bảng Tiến độ tiết (`FR-TT-006`) | **Chốt đồng ý nối truy vấn tổng hợp chỉ đọc:** Cập nhật 4 dòng placeholder chỉ đọc trong `TeachingScheduleService.BuildCourseProgressDtosAsync` để tổng hợp trực tiếp `ConfirmedActualPeriods` (trạng thái `LecturerConfirmed`/`ClassManagerVerified`) và `UnconfirmedDraftActualPeriods` (`Draft`/`Reopened`) từ bảng Sổ đầu bài, giữ nguyên 100% thực thể, bảng, migration và giao diện của Slice 3A. |

### 7.2 Các Quyết định Triển khai Kỹ thuật (Đã theo sát Kiến trúc hiện hành – Không làm phiền nghiệp vụ)
- **Schema & DbContext:** Đặt 6 bảng mới trong schema `[Academic]` (`AcademicDbContext`), không tạo schema thứ 8 (`DEC-ADR-009`, `DEC-ADR-016`).
- **Tái sử dụng chuẩn hóa phòng học:** Gọi trực tiếp `ScheduledLesson.NormalizeLocationKey(...)` để so sánh phòng thực tế với phòng dự kiến.
- **Cấu hình ngưỡng vượt tiết (`FR-LOG-010`):** Lưu JSON trong `[Audit].[BusinessConfigurations]` với khóa `ClassJournal.PeriodVariancePolicy` (`{"maxExtraPeriodsOverScheduled":0,"maxAdHocPeriodsWithoutExplanation":6,"absoluteMaxPeriodsPerSession":12}`), không hard-code số tiết cứng.
- **Xuất Excel & PDF In-Memory (`FR-LOG-013`):** Dùng `ClosedXML` có sẵn cho `.xlsx` và bộ kết xuất PDF bảng cơ bản thuần .NET trên `MemoryStream` (không cài thêm gói NuGet ngoài, không ghi file tạm ra ổ đĩa).

---

## 8. Danh sách Kiểm tra Triển khai (Concise Implementation Checklist)

Sau khi bạn phê duyệt thiết kế này và chốt 4 câu hỏi `BQ-3B-01..04`, quá trình triển khai Slice 3B sẽ thực hiện tuần tự theo checklist sau:

- [ ] **Bước 1 – Domain Layer (`QuanLyThi_ASET.Domain`):**
  - [ ] Tạo `Academic/ClassJournalEnums.cs` (`ActualLessonOriginType`, `LessonContentCompletionStatus`, `ClassJournalStatus`, `ClassJournalEventType`, `LessonAttendanceStatus` + nhãn tiếng Việt).
  - [ ] Tạo `Academic/ClassJournalEntities.cs` (`ActualLesson`, `ActualLessonLecturer`, `ElectronicClassJournal`, `AttendanceRecord`, `ClassJournalVersionSnapshot`, `ClassJournalConfirmationEvent`) kèm đầy đủ bất biến miền, đối chiếu lệch lịch 5 chiều, kiểm tra giải trình vượt tiết và khóa chống sửa sau xác nhận.
  - [ ] Bổ sung 4 hằng số quyền `PermissionCatalog.ClassJournal` (`View`, `WriteAndConfirm`, `VerifyClass`, `Reopen`), gán quyền mặc định cho các vai trò và cập nhật `ValidateRolePermissionsAssignment` trong `IdentityConstants.cs`.
- [ ] **Bước 2 – Application Layer (`QuanLyThi_ASET.Application`):**
  - [ ] Tạo `Features/Academic/ClassJournalContracts.cs` (DTOs danh sách, chi tiết, điểm danh, phiên bản snapshot, 4 nhóm cảnh báo giám sát, kết quả xuất file và interface `IClassJournalService`).
  - [ ] Tạo `Features/Academic/ClassJournalUseCases.cs` (MediatR Queries, `ITransactionalCommand` Commands và `FluentValidation` Validators).
- [ ] **Bước 3 – Infrastructure Layer (`QuanLyThi_ASET.Infrastructure`):**
  - [ ] Đăng ký 6 `DbSet` và cấu hình Fluent API + Filtered Unique Indexes trong `AcademicDbContext.cs`.
  - [ ] Tạo EF Core Migration cộng thêm `AddActualLessonsAndElectronicClassJournals` trên `AcademicDbContext` và cập nhật CSDL SQL Server.
  - [ ] Cài đặt `ClassJournalService.cs` (enforce Data Scope, giao dịch nguyên tử, chụp snapshot JSON bất biến, truy vấn 4 nhóm cảnh báo `FR-LOG-007..010`, xuất `.xlsx` bằng `ClosedXML` và xuất PDF bảng cơ bản trên `MemoryStream`).
  - [ ] Kết nối số tổng `ConfirmedActualPeriods` / `UnconfirmedDraftActualPeriods` (nếu được duyệt ở `BQ-3B-04`), seed `ClassJournal.PeriodVariancePolicy` trong `DatabaseInitializer.cs`, và mở rộng dữ liệu mẫu Development idempotent trong `AcademicDemoSeeder.cs`.
- [ ] **Bước 4 – Web UI Layer (`QuanLyThi_ASET.Web`):**
  - [ ] Tạo trang `/hoc-thuat/so-dau-bai` (`ElectronicClassJournalManagement.razor`) với đầy đủ trạng thái loading/empty/error/validation, bảng cảnh báo giám sát, biểu mẫu lập sổ + lưới điểm danh nhanh, xác nhận GV/Quản lý lớp, mở lại có lý do, xem đối chiếu Version Snapshots và tải xuống Excel/PDF.
  - [ ] Đăng ký mục menu `"Sổ đầu bài điện tử"` vào `NavigationCatalog.cs`.
- [ ] **Bước 5 – Kiểm thử & Hồ sơ Bàn giao (`tests/*` & `docs/*`):**
  - [ ] Viết `ClassJournalDomainRulesTests.cs` (Unit Tests) và `Slice3BElectronicClassJournalIntegrationTests.cs` (Integration Tests trên SQL Server thật).
  - [ ] Cập nhật kiểm thử phân quyền nếu số lượng quyền mặc định thay đổi; chạy `dotnet build` (`0 Warning`, `0 Error`) và `dotnet test` (`100% Passed`).
  - [ ] Cập nhật `docs/PROGRESS.md`, `docs/DECISIONS.md`, `docs/TEST_STATUS.md`, `docs/KNOWN_ISSUES.md` và `README.md`.
