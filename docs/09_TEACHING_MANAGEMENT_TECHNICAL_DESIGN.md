# QuanLyThi_ASET – Teaching Management & Exam Eligibility Technical Design (Slices 3A–3D)

**Tên project:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Đơn vị:** Học viện Kỹ thuật và Công nghệ An ninh  
**Phiên bản tài liệu:** `1.1` (Cập nhật ngày `18/12/2026` theo `DEC-ADR-017` – Quy tắc chuyên cần tỷ lệ `20%` tổng số tiết kế hoạch của Học phần)  
**Phạm vi thiết kế:**
- **Slice 3A:** Quản lý Thời khóa biểu & Lịch giảng dạy (*Teaching Schedule*)
- **Slice 3B:** Sổ đầu bài điện tử (*Electronic Class Journal*)
- **Slice 3C:** Quản lý Chuyên cần (*Attendance Management*)
- **Slice 3D:** Xét duyệt Tư cách dự thi & Biên bản Snapshot (*Exam Eligibility Approval*)

**Trạng thái:** **Đã phê duyệt chính thức (Approved – 17/12/2026)** — *Toàn bộ quyết định `OQ-01..06` và `PROP-1.2..1.4` đã được người dùng chốt.*

---

## Mục lục

1. [Current Architecture Assessment](#1-current-architecture-assessment)
2. [Existing Domain Model Analysis](#2-existing-domain-model-analysis)
3. [Proposed Domain Model](#3-proposed-domain-model)
4. [Database Design](#4-database-design)
5. [Entity Relationships](#5-entity-relationships)
6. [Business Workflow](#6-business-workflow)
7. [Authorization Design](#7-authorization-design)
8. [Migration Strategy](#8-migration-strategy)
9. [Implementation Plan (Slices 3A, 3B, 3C, 3D)](#9-implementation-plan-slices-3a-3b-3c-3d)
10. [Risks, Contradictions and Open Questions](#10-risks-contradictions-and-open-questions)

---

## 1. Current Architecture Assessment

### 1.1 Cấu trúc Solution và Phân tầng hiện tại

Hệ thống hiện tại đã hoàn thành **Slice 0, Slice 1, Slice 2 và Slice 3** (commit `633b1ba`, **68/68 kiểm thử tự động đạt 100%**, `0 Warning`, `0 Error`), tuân thủ mô hình **Modular Monolith kết hợp Clean Architecture** trên nền **.NET 8 (`net8.0`) / C# 12**:

| Project | Vai trò kiến trúc | Hiện trạng sau Slice 3 |
|---|---|---|
| `QuanLyThi_ASET.Domain` | Thực thể nghiệp vụ, Enum, Value Logic, Domain Exceptions, bất biến miền; **0 phụ thuộc hạ tầng** (được kiểm chứng tự động bởi `NetArchTest`). | Đã cài đặt các mô-đun `Common`, `Identity`, `Personnel`, `Academic`, `Audit`, `Notification` và các Enum/Calculator nền của `Examination`, `Grade`. |
| `QuanLyThi_ASET.Application` | CQRS (`MediatR 12.4.1`), `FluentValidation 11.11.0`, Pipeline Behaviors (`CorrelationLoggingBehavior`, `AuthorizationBehavior`, `ValidationBehavior`, `TransactionBehavior`), DTOs và Contracts. | Đã hoàn thiện Use Cases cho `System`, `Identity`, `Audit`, `Personnel` (Khoa, Cán bộ, Giảng viên, Lớp `PLATOON`/`CUSTOM`, Học viên, Chủ nhiệm) và `Academic` (Năm học, Học kỳ, Môn học, Học phần, Phân công GV, Snapshot Roster). |
| `QuanLyThi_ASET.Infrastructure` | 7 `BoundedDbContextBase` chia theo 7 SQL Schemas, `SharedSqlConnectionHolder`, `SharedConnectionTransactionCoordinator`, `AuditableEntitySaveChangesInterceptor`, `BcryptPasswordHasher`, `DurableWorkHostedService`, `Serilog`. | Đã có 5 schema có bảng và migrations thực tế; 2 schema (`Examination`, `Grade`) đã đăng ký `DbContext` sẵn sàng cho các slice kế tiếp. |
| `QuanLyThi_ASET.Web` | Blazor Web App (`Radzen.Blazor 5.6.8`): Static SSR cho `/khoi-tao-admin`, `/dang-nhap`, `/tai-khoan/dang-xuat`; Interactive Server cho các màn hình nghiệp vụ điều phối qua `IAppDispatcher` (tạo `AsyncServiceScope` cô lập mỗi thao tác). | Đã hoàn thiện 11 tuyến giao diện thật, không chứa logic nghiệp vụ trong `.razor`, điều hướng động theo quyền qua `NavigationCatalog`. |
| `tests/*.UnitTests`, `*.IntegrationTests`, `*.UITests` | Kiểm thử đơn vị, kiến trúc, phân quyền, tích hợp SQL Server thực tế và khói giao diện Playwright. | `61` Unit Tests + `6` SQL Server Integration Tests + `1` UI Smoke Test (`68/68 Passed`). |

### 1.2 Hiện trạng Database Schema và Lịch sử Migration trên SQL Server

Đối chiếu trực tiếp trên SQL Server (`QuanLyThi_ASET`), hệ thống đang duy trì đúng **7 Bounded Schemas** theo `ADR-002` và `DEC-ADR-009`:

| SQL Schema | `DbContext` quản lý | Bảng lịch sử Migration riêng | Các Migration đã áp dụng (`EF Core 8.0.11`) | Các bảng nghiệp vụ hiện có (31 bảng) |
|---|---|---|---|---|
| `[Audit]` | `AuditDbContext` | `[Audit].[__EFMigrationsHistory]` | `20261217045904_InitialAuditAndBusinessConfig` | `AuditLogs`, `BusinessConfigurations` |
| `[Notification]` | `NotificationDbContext` | `[Notification].[__EFMigrationsHistory]` | `20261217045939_InitialDurableOutboxAndJobs` | `BackgroundJobs`, `OutboxMessages` |
| `[Identity]` | `IdentityDbContext` | `[Identity].[__EFMigrationsHistory]` | `20261217061013_InitialIdentityRbacAndSessions` | `Users`, `Roles`, `UserRoles`, `UserClaims`, `RoleClaims`, `UserLogins`, `UserTokens`, `Permissions`, `RolePermissions`, `UserDataScopes`, `UserSessions` |
| `[Personnel]` | `PersonnelDbContext` | `[Personnel].[__EFMigrationsHistory]` | `20261217093540_InitialPersonnelClassesAndStudents` | `Faculties`, `Staff`, `Lecturers`, `Classes`, `Students`, `StudentStatusHistories`, `ClassMemberships`, `HomeroomAssignments` |
| `[Academic]` | `AcademicDbContext` | `[Academic].[__EFMigrationsHistory]` | `20261217100936_InitialAcademicCatalogAndCourseOfferings` | `AcademicYears`, `Semesters`, `Subjects`, `CourseOfferings`, `CourseOfferingLecturers`, `CourseOfferingStudents`, `CourseOfferingRosterHistories` |
| `[Grade]` | `GradeDbContext` | `[Grade].[__EFMigrationsHistory]` | *(Chưa tạo migration – dự kiến Slice 4/6/7)* | *(Trống)* |
| `[Examination]` | `ExaminationDbContext` | `[Examination].[__EFMigrationsHistory]` | *(Chưa tạo migration – dự kiến Slice 5/6)* | *(Trống)* |

**Các đặc tính hạ tầng cốt lõi đang vận hành ổn định (bắt buộc bảo toàn):**
1. **Giao dịch nguyên tử liên `DbContext` không cần MSDTC (`SharedConnectionTransactionCoordinator`):** Mọi Command gắn `ITransactionalCommand` đều dùng chung một `SqlConnection` và `SqlTransaction` (`IsolationLevel.ReadCommitted`) cho toàn bộ 7 `DbContext` trong cùng một DI scope.
2. **Chống mất lịch sử ở tầng ORM & CSDL:** `BoundedDbContextBase` áp đặt toàn cục `DeleteBehavior.Restrict`, kết hợp `AuditableEntitySaveChangesInterceptor` tự động chuyển lệnh xóa vật lý trên thực thể `ISoftDeletable` thành xóa mềm (`IsDeleted = true`) và điền `CreatedAt/By`, `UpdatedAt/By` theo `VietnamBusinessClock` (`Asia/Ho_Chi_Minh`, `UTC+7`).
3. **Kiểm tra sức khỏe 7 Schemas:** `SystemHealthQueryService` và bài kiểm thử tích hợp `Slice0InfrastructureIntegrationTests.GetSystemStatusQuery_Should_Report_Connected_SqlServer_And_All_Seven_Schemas_Ready` đang kiểm chứng chính xác `Schemas.Count == 7`.

### 1.3 Hiện trạng Authentication, RBAC và Data Scope

1. **Xác thực & Quản lý phiên (`[Identity].[UserSessions]`):**
   - Hash mật khẩu bằng `BcryptPasswordHasher` (`workFactor = 12`).
   - Hỗ trợ thu hồi phiên tức thời trên cả HTTP Request (`CookieAuthenticationEvents.OnValidatePrincipal`) và Blazor Interactive Server (`SessionRevalidatingAuthStateProvider` + `AppDispatcher`).
2. **Mô hình RBAC + Data Scope 2 lớp (`FR-IAM-003`, `FR-IAM-004`):**
   - **Lớp 1 – Quyền chức năng (`AuthorizationBehavior`):** Kiểm tra thuộc tính `[RequirePermission]` trên từng Command/Query với danh mục `PermissionCatalog` (hiện có **9 vai trò chuẩn** và **38 mã quyền** lưu trong `[Identity].[Permissions]` & `[Identity].[RolePermissions]`).
   - **Lớp 2 – Phạm vi dữ liệu (`IDataScopeService` / `UserDataScopeContext`):** Tổng hợp từ `[Identity].[UserDataScopes]` (`Institution`, `Faculty`, `Class`, `CourseOffering`, `SessionRoom`, `Self`) kết hợp đối chiếu trực tiếp liên kết nhân sự/học viên (`Staff.UserId`, `Lecturers.StaffId`, `Students.UserId`).
   - **Tự động nâng cấp danh mục quyền (`IdentityCatalogAndDemoSeeder`):** Cơ chế seed hiện tại đã hỗ trợ tự động chèn các mã quyền mới phát sinh ở các slice sau (`newlyCreatedPermissionCodes`) và gán mặc định cho vai trò tương ứng mà không ghi đè cấu hình quyền cũ.

---

## 2. Existing Domain Model Analysis

### 2.1 Rà soát các Thực thể đã hoàn thành liên quan trực tiếp tới Slice 3A–3D

| Schema / Mô-đun | Thực thể hiện có | Thuộc tính & Bất biến cốt lõi đang hoạt động | Vai trò đối với Slice 3A–3D |
|---|---|---|---|
| `[Personnel]` | `Faculty`, `Staff`, `Lecturer` | `Lecturer` liên kết `1-1` với `Staff` (`Staff.UserId`), bắt buộc thuộc đúng 1 `Faculty` (`FR-DATA-004`). | Nguồn định danh Giảng viên chính, Giảng viên hỗ trợ, Giảng viên dạy thay và Cán bộ quản lý/Chủ nhiệm. |
| `[Personnel]` | `SchoolClass` (`Classes`), `ClassMembership` | Bảng thống nhất `Type = Platoon | Custom` (`FR-DATA-005`); Filtered Unique Index `UX_ClassMemberships_Student_ActivePlatoon` đảm bảo mỗi học viên chỉ có 1 `PLATOON` hiệu lực nhưng có thể tham gia nhiều `CUSTOM` (`FR-DATA-006`). | Xác định lớp của Học phần, kiểm tra xung đột lịch theo lớp và thống kê chuyên cần theo lớp/trung đội. |
| `[Personnel]` | `HomeroomAssignment` | Lưu lịch sử `StartAt`, `EndAt`, `StaffId`, `ClassId`; Filtered Unique Index `UX_HomeroomAssignments_Class_Active` (`EndAt IS NULL`) + `EnsureNoTimeOverlap` (`FR-DATA-008`); đồng bộ tự động vai trò `CHU_NHIEM` và `DataScopeType.Class`. | **Căn cứ pháp lý trực tiếp cho Slice 3D (`FR-ELG-004`, `FR-ELG-006`):** Kiểm chứng Chủ nhiệm lớp đang có phân công còn hiệu lực tại đúng thời điểm phê duyệt biên bản tư cách dự thi. |
| `[Personnel]` | `Student`, `StudentStatusHistory` | Trạng thái `Studying | OnLeave | DroppedOut | Graduated`, khóa sắp xếp tên tiếng Việt (`GivenName`, `FamilyAndMiddleName`, `StudentCode`). | Nguồn kiểm tra điều kiện *"trạng thái học tập hợp lệ"* khi xét tư cách dự thi (`FR-EX-016`, `FR-ELG-001`). |
| `[Academic]` | `AcademicYear`, `Semester`, `Subject` | Phân cấp `AcademicYear -> Semester`; `Subject` thuộc `Faculty`, có `DefaultHasPractice`, **không** chứa cột tín chỉ hay số tiết chương trình (`SOURCE_REQUIREMENTS` 3.2). | Khung thời gian năm học/học kỳ cho Thời khóa biểu (`FR-TT-001`) và thông tin tiêu đề Biên bản xét tư cách (`FR-ELG-005`). |
| `[Academic]` | `CourseOffering` | Kết hợp duy nhất `(SemesterId, SubjectId, ClassId)` (`UX_CourseOfferings_Semester_Subject_Class`), cờ `HasPractice`, máy trạng thái 7 bước (`Draft -> Open -> Teaching -> Examination -> Finalizing -> Completed -> Closed`), khóa bất biến khi `Closed`. | ** Thực thể gốc (Anchor Aggregate)** của toàn bộ Lịch giảng dạy (`3A`), Sổ đầu bài (`3B`), Hồ sơ chuyên cần (`3C`) và Biên bản xét tư cách dự thi (`3D`). |
| `[Academic]` | `CourseOfferingLecturer` | Filtered Unique Index `UX_CourseOfferingLecturers_SingleMain` (`Role = 'Main' AND IsActive = 1`) + `UX_CourseOfferingLecturers_ActivePair`; đồng bộ tự động `DataScopeType.CourseOffering`. | Ràng buộc danh sách Giảng viên chính và Giảng viên hỗ trợ hợp lệ khi xếp lịch (`FR-TT-003`) và lập sổ đầu bài (`FR-LOG-002..004`). |
| `[Academic]` | `CourseOfferingStudent`, `CourseOfferingRosterHistory` | Snapshot Roster cô lập với biến động chuyển lớp `PLATOON` sau thời điểm mở (`FR-ACA-006`); giữ `RosterOrderNumber` (`STT`), `SnapshotClassId/Code`, `EnrollmentStatus` (`Active | Removed`), `CompletionStatus`. | **Danh sách học viên chuẩn** dùng để điểm danh buổi học (`3B`), tính sĩ số/vắng mặt (`3C`) và đánh giá tư cách dự thi từng học viên (`3D`). |

### 2.2 Đánh giá Tác động (Impact Assessment) của Slice 3A–3D lên Hệ thống hiện hữu

> [!IMPORTANT]
> Nguyên tắc thiết kế bắt buộc: **Mở rộng theo hướng bổ sung thuần túy (Strictly Additive / Open-Closed Principle)** — tuyệt đối không xóa, không đổi tên cột, không sửa đổi các migration đã áp dụng và không phá vỡ 68 bài kiểm thử của Slice 0–3.

1. **Tác động lên các Thực thể hiện có (`Existing Entities`):**
   - **Không sửa đổi cấu trúc** bất kỳ thực thể nào của Slice 0, 1, 2, 3 (`AcademicYear`, `Semester`, `Subject`, `CourseOffering`, `CourseOfferingLecturer`, `CourseOfferingStudent`, `Student`, `SchoolClass`, `HomeroomAssignment`).
   - Đặc biệt: **Không thêm** các thuộc tính `Credits`, `LectureHours`, `PracticeHours`, `TotalHours` vào `Subject` hoặc `CourseOffering` — bảo toàn 100% ràng buộc phạm vi tại `SOURCE_REQUIREMENTS.md` Mục 3.2 và bài test `AcademicDomainRulesTests`. Số tiết kế hoạch và thực tế được quản lý chuyên biệt tại mô-đun `TeachingSchedule` và `ActualLesson`.
2. **Tác động lên Quan hệ CSDL & Phân hoạch Schema (`Database Relationships & Schemas`):**
   - Đặt toàn bộ các bảng mới của Slice `3A`, `3B`, `3C`, `3D` vào schema **`[Academic]`** (do `AcademicDbContext` quản lý), phù hợp hoàn toàn với kiến trúc **7 Bounded Schemas / 7 DbContexts** tại `05_TECHNICAL_ARCHITECTURE.md` Mục 4 và giữ nguyên kiểm thử `Schemas.Count == 7`.
   - Trong nội bộ schema `[Academic]`, các bảng mới liên kết khóa ngoại vật lý (`FOREIGN KEY ... ON DELETE NO ACTION`) tới `[Academic].[CourseOfferings]` và `[Academic].[CourseOfferingStudents]`.
   - Đối với các tham chiếu sang `[Personnel]` (`ClassId`, `LecturerId`, `StudentId`, `StaffId`, `HomeroomAssignmentId`) và `[Identity]` (`UserId`), tiếp tục áp dụng chuẩn của Slice 2–3: **lưu khóa định danh logic (`Guid`) kèm Index và kiểm tra toàn vẹn trong cùng giao dịch `SharedConnectionTransactionCoordinator`**, không tạo FK vật lý xuyên schema để giữ tính độc lập mô-đun (`DEC-ADR-009`).
3. **Tác động lên Existing Migrations:**
   - **0 tác động** lên 5 bản ghi migration hiện hành. Mọi thay đổi CSDL của Slice `3A–3D` là các bản migration mới nối tiếp trên `AcademicDbContext` (`[Academic].[__EFMigrationsHistory]`).
4. **Tác động lên Existing Services:**
   - `IdentityAccountService`, `PersonnelService`, `AuditService` và `AcademicService` (các hàm danh mục & học phần của Slice 3) **giữ nguyên không đổi**.
   - Thay vì làm phình to `AcademicService.cs` (hiện đã dài 1.565 dòng), tách riêng các dịch vụ ứng dụng mới theo đúng nguyên tắc Single Responsibility:
     - `ITeachingScheduleService` (Slice 3A)
     - `IClassJournalService` (Slice 3B)
     - `IAttendanceService` (Slice 3C)
     - `IExamEligibilityService` (Slice 3D)
   - Bổ sung duy nhất một kiểm tra bảo vệ bổ sung khi xóa mềm/đóng thực thể: không cho phép chuyển `CourseOffering` sang `Closed` nếu đang có thao tác dở dang trái quy tắc (hoặc cảnh báo rõ trên UI), không làm ảnh hưởng luồng mở học phần hiện tại.
5. **Tác động lên Existing Authorization Policies:**
   - Giữ nguyên toàn bộ 38 mã quyền hiện có trong `PermissionCatalog`.
   - Bổ sung các mã quyền mới theo từng nhóm nghiệp vụ (`TeachingSchedule.*`, `ClassJournal.*`, `Attendance.*`, `Eligibility.*`) vào `PermissionCatalog` và mở rộng `ValidateRolePermissionsAssignment` để bảo vệ nguyên tắc phân tách nhiệm vụ (`Separation of Duties`).
   - Ghi nhận sự thay đổi nghiệp vụ của tài liệu v1.5 đối với mã quyền cũ `Examination.Candidates.Confirm` (xem chi tiết tại Mục 7.4 và Mục 10.1): **giữ mã quyền cũ trong DB để không phá dữ liệu/test Slice 1**, nhưng sử dụng bộ quyền `Eligibility.*` rõ nghĩa cho Slice 3D và không xây dựng bước xác nhận danh sách dự thi độc lập lần thứ hai ở Slice 5 (`FR-EX-015`, `FR-ELG-010`).
6. **Tác động lên các chức năng đã hoàn thành & các Slice kế tiếp (Slice 4, Slice 5):**
   - Các màn hình Slice 0–3 tiếp tục hoạt động nguyên vẹn.
   - Kết nối với **Slice 4 (Điểm thành phần `BP`)**: Slice 3D đọc điểm `BP` và trạng thái Khoa xác nhận thông qua interface đọc `IComponentGradeReadProvider` (tránh phụ thuộc cứng giữa `Academic` và `Grade`).
   - Kết nối với **Slice 5 (Tổ chức kỳ thi)**: Slice 5 sẽ lấy danh sách học viên `Eligible` trực tiếp từ `ApprovalSnapshot` đã được Chủ nhiệm lớp phê duyệt thông qua interface `IEligibilityApprovedCandidateProvider` (`FR-ELG-010`, `FR-EX-015`).

---

## 3. Proposed Domain Model

### 3.1 Nguyên tắc phân tách cốt lõi: Lịch học dự kiến vs. Buổi học thực tế

Tuân thủ tuyệt đối `FR-TT-009`, `FR-TT-010`, `02_BUSINESS_WORKFLOWS.md` Mục 13 và `03_DOMAIN_MODEL_ERD.md` Mục 4:

| Tiêu chí | Dữ liệu Lịch học dự kiến (`TeachingSchedule` & `ScheduledLesson`) | Dữ liệu Buổi học thực tế (`ActualLesson`, `ElectronicClassJournal` & `AttendanceRecord`) |
|---|---|---|
| **Bản chất nghiệp vụ** | Kế hoạch thời khóa biểu (dự kiến dạy ngày nào, tiết nào, phòng nào, ai dạy, nội dung dự kiến gì). | Bằng chứng thực thi buổi giảng dạy thực tế đã diễn ra (thực tế dạy ngày/tiết nào, ai trực tiếp đứng lớp, nội dung hoàn thành tới đâu, sĩ số/ai vắng). |
| **Lưu trữ vật lý** | Bảng riêng `[Academic].[TeachingSchedules]`, `[Academic].[ScheduledLessons]`, `[Academic].[ScheduleChangeHistories]`. | Bảng riêng `[Academic].[ActualLessons]`, `[Academic].[ElectronicClassJournals]`, `[Academic].[AttendanceRecords]`. |
| **Quan hệ liên kết** | Không chứa cột sĩ số thực tế, không chứa danh sách học viên vắng, không chứa trạng thái xác nhận sổ đầu bài. | Có khóa ngoại tùy chọn `ScheduledLessonId NULL` trỏ về `ScheduledLesson` nếu buổi học thực hiện theo lịch dự kiến; bằng `NULL` nếu là buổi phát sinh độc lập theo quy trình (`FR-TT-010` — **tuyệt đối không tự sinh lịch dự kiến giả**). |
| **Nguồn tính toán** | Tính **Số tiết theo kế hoạch (`PlannedPeriods`)** và kiểm tra **Trùng lịch dự kiến** (`FR-TT-005`, `FR-TT-006`). | Tính **Số tiết thực tế đã thực hiện (`CompletedActualPeriods`)**, **Chuyên cần học viên** và **Đầu vào xét tư cách dự thi** (`FR-ATT-002`, `FR-ELG-001`). |

### 3.2 Thiết kế chi tiết 9 Thực thể trung tâm và các Thực thể lịch sử/phiên bản bổ trợ

Toàn bộ thực thể đặt tại namespace `QuanLyThi_ASET.Domain.Academic` (hoặc các sub-namespace `TeachingSchedule`, `ClassJournal`, `Attendance`, `Eligibility` thuộc `Domain.Academic`).

#### (1) `TeachingSchedule` *(Thời khóa biểu / Kế hoạch giảng dạy của Học phần – Slice 3A)*
- **Vai trò:** Aggregate Root quản lý khung kế hoạch giảng dạy của một `CourseOffering` (`1-1` với `CourseOffering`).
- **Kế thừa:** `AuditableEntity, ISoftDeletable, IConcurrencyTracked`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `CourseOfferingId` (`Guid`, Unique – gắn với đúng 1 Học phần)
  - `SemesterId` (`Guid`) – phục vụ truy vấn nhanh lịch theo Học kỳ/Năm học (`FR-TT-001`)
  - `ClassId` (`Guid`) – lớp `PLATOON` hoặc `CUSTOM` của Học phần
  - `Status` (`TeachingScheduleStatus`: `Draft = 1`, `Published = 2`, `Archived = 3`)
  - `TargetPlannedPeriods` (`int?`) – tổng định mức tiết kế hoạch dự kiến của học phần (tùy chọn; nếu để trống, tổng số tiết kế hoạch được tổng hợp từ tổng `PeriodCount` của các `ScheduledLesson` hiệu lực)
  - `PublishedAt` (`DateTimeOffset?`), `PublishedBy` (`string?`)
  - `Notes` (`string?`), `IsDeleted`, `RowVersion`
- **Hành vi miền:** Khởi tạo kế hoạch cho học phần chưa `Closed`; công bố kế hoạch (`Publish`); kiểm tra tính hợp lệ trước khi thêm/điều chỉnh buổi học dự kiến.

#### (2) `ScheduledLesson` *(Buổi học dự kiến – tương ứng `TeachingScheduleEntries` & `TeachingScheduleExceptions` – Slice 3A)*
- **Vai trò:** Một buổi học cụ thể trên thời khóa biểu dự kiến (`FR-TT-002..005`).
- **Kế thừa:** `AuditableEntity, ISoftDeletable, IConcurrencyTracked`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `TeachingScheduleId` (`Guid`, FK -> `TeachingSchedule`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `ClassId` (`Guid`)
  - `LessonDate` (`DateOnly`) – ngày học dự kiến
  - `StartPeriod` (`int`) – tiết bắt đầu (ví dụ `1..16`)
  - `EndPeriod` (`int`) – tiết kết thúc (`EndPeriod >= StartPeriod`)
  - `PeriodCount` (`int`) – số tiết dự kiến (`EndPeriod - StartPeriod + 1`, luôn `> 0`)
  - `LessonKind` (`ScheduledLessonKind`: `Regular = 1` [Lịch thường], `MakeUp = 2` [Lịch học bù], `Substitute = 3` [Lịch dạy thay], `Rescheduled = 4` [Lịch dời ngày/tiết]) (`FR-TT-004`)
  - `Status` (`ScheduledLessonStatus`: `Draft = 1`, `Scheduled = 2`, `RescheduledOut = 3`, `Cancelled = 4`)
  - `ReferenceScheduledLessonId` (`Guid?`, Self-FK -> `ScheduledLesson`) – liên kết buổi học bù / buổi dời lịch với buổi lịch gốc bị nghỉ/dời (`FR-TT-004`, ERD `TeachingScheduleExceptions`)
  - `MainLecturerId` (`Guid`) – giảng viên chính của buổi học (`FR-TT-002..003`)
  - `RoomOrLocationName` (`string`, `NVARCHAR(200)`) – tên phòng học hoặc địa điểm huấn luyện
  - `NormalizedLocationKey` (`string?`, `NVARCHAR(80)`) – mã chuẩn hóa chữ hoa không khoảng trắng thừa (dùng để kiểm tra trùng phòng chính xác theo `FR-TT-005`)
  - `PlannedContent` (`string`, `NVARCHAR(1000)`) – nội dung bài giảng dự kiến
  - `IsAuthorizedAssignmentOverride` (`bool`) – đánh dấu trường hợp phân công giảng viên buổi học khác với danh sách phân công mặc định của `CourseOffering` theo thẩm quyền (`FR-TT-003`)
  - `AssignmentOverrideReason` (`string?`) – lý do điều động/dạy thay có thẩm quyền
  - `CancellationOrChangeReason` (`string?`)
  - **Thực thể con đi kèm:** `ScheduledLessonLecturer` (`Id`, `ScheduledLessonId`, `LecturerId`, `Role = Main | Supporting`) để hỗ trợ 1 Giảng viên chính + `0..N` Giảng viên hỗ trợ trên từng buổi học (`FR-TT-002`, `FR-TT-003`).

#### (3) `ScheduleChangeHistory` *(Lịch sử thay đổi lịch giảng dạy – tương ứng `TeachingScheduleChangeHistories` – Slice 3A)*
- **Vai trò:** Bản ghi lịch sử **bất biến (append-only)** mỗi khi tạo lịch bù/học thay, điều chỉnh ngày/tiết, đổi phòng, đổi giảng viên hoặc hủy buổi học (`FR-TT-008`).
- **Kế thừa:** `EntityBase`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `TeachingScheduleId` (`Guid`)
  - `CourseOfferingId` (`Guid`)
  - `ScheduledLessonId` (`Guid`)
  - `RelatedScheduledLessonId` (`Guid?`) – buổi học bù/gốc liên quan (nếu có)
  - `ChangeType` (`ScheduleChangeType`: `LessonCreated`, `TimeAdjusted`, `RoomChanged`, `LecturerChanged`, `SubstituteScheduled`, `LessonCancelled`, `MakeUpScheduled`, `SchedulePublished`)
  - `BeforeSnapshotJson` (`string?`) – dữ liệu lịch cũ (ngày, tiết, phòng, giảng viên, nội dung, trạng thái)
  - `AfterSnapshotJson` (`string`) – dữ liệu lịch mới
  - `Reason` (`string`, bắt buộc đối với mọi chỉnh sửa/hủy/đổi phòng/đổi GV)
  - `AffectedClassId` (`Guid`), `AffectedClassCode` (`string`)
  - `AffectedStudentCount` (`int`)
  - `AffectedStudentsSnapshotJson` (`string`) – snapshot danh sách mã + họ tên học viên đang `Active` trong `CourseOfferingStudents` chịu ảnh hưởng tại đúng thời điểm thay đổi (`FR-TT-008`)
  - `ChangedAt` (`DateTimeOffset`), `ChangedBy` (`string`), `ChangedByUserId` (`Guid?`)

#### (4) `ActualLesson` *(Buổi học thực tế – tương ứng `TeachingSessions` – Slice 3B)*
- **Vai trò:** Ghi nhận sự kiện một buổi học thực tế đã diễn ra, tách biệt hoàn toàn khỏi `ScheduledLesson` (`FR-TT-009`, `FR-TT-010`).
- **Kế thừa:** `AuditableEntity, ISoftDeletable, IConcurrencyTracked`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `ClassId` (`Guid`) – lớp `PLATOON` hoặc `CUSTOM` theo Học phần (`FR-LOG-001`)
  - `ScheduledLessonId` (`Guid?`, FK -> `ScheduledLesson`) – tham chiếu lịch dự kiến nếu buổi học gắn với lịch đã xếp; `NULL` nếu là buổi phát sinh ngoài lịch dự kiến (`FR-TT-010`)
  - `OriginType` (`ActualLessonOriginType`: `LinkedToSchedule = 1`, `MakeUpWithoutPriorSlot = 2`, `AdHocAuthorized = 3`)
  - `ActualDate` (`DateOnly`)
  - `ActualStartPeriod` (`int`), `ActualEndPeriod` (`int`), `ActualPeriodCount` (`int`)
  - `TaughtByLecturerId` (`Guid`) – giảng viên trực tiếp đứng lớp giảng dạy (`FR-LOG-002`)
  - `SupportingLecturerIdsJson` / bảng phụ `ActualLessonLecturer` – giảng viên hỗ trợ cùng tham gia buổi dạy (nếu có)
  - `IsSubstituteTeaching` (`bool`) – đánh dấu dạy thay (`FR-LOG-003`)
  - `ReplacedLecturerId` (`Guid?`), `SubstituteReason` (`string?`)
  - `ActualRoomOrLocation` (`string`, `NVARCHAR(200)`)
  - `HasScheduleDiscrepancy` (`bool`) – tự động bật `true` nếu khác ngày, khác tiết, khác phòng, khác giảng viên hoặc lệch số tiết so với `ScheduledLesson` được duyệt (`FR-LOG-009`)
  - `DiscrepancySummary` (`string?`) – mô tả chi tiết các điểm lệch so với lịch dự kiến
  - `ExceedsReasonablePeriodThreshold` (`bool`) – bật khi vượt ngưỡng cấu hình hợp lý (`FR-LOG-010`)
  - `PeriodVarianceExplanation` (`string?`) – giải trình bắt buộc khi vượt ngưỡng hoặc phát sinh không khớp lịch (`FR-LOG-010`)

#### (5) `ElectronicClassJournal` *(Sổ đầu bài điện tử – tương ứng `TeachingLogs` – Slice 3B)*
- **Vai trò:** Hồ sơ nghiệp vụ Sổ đầu bài gắn `1-1` với `ActualLesson`, quản lý nội dung bài dạy, quân số, quy trình xác nhận, mở lại có kiểm soát và bảo toàn lịch sử phiên bản (`FR-LOG-001..012`).
- **Kế thừa:** `AuditableEntity, ISoftDeletable, IConcurrencyTracked`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `ActualLessonId` (`Guid`, Unique FK -> `ActualLesson`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `ClassId` (`Guid`)
  - `LessonContent` (`string`, `NVARCHAR(2000)`) – nội dung bài học thực tế đã giảng (`FR-LOG-002`)
  - `ContentCompletionStatus` (`LessonContentCompletionStatus`: `Completed = 1`, `PartiallyCompleted = 2`, `AdjustedOrDeferred = 3`) (`FR-LOG-003`)
  - `IncompleteOrAdjustmentReason` (`string?`) – lý do chưa hoàn thành nội dung / chuyển lịch (`FR-LOG-003`)
  - `LearningSituationRemarks` (`string?`, `NVARCHAR(1000)`) – nhận xét tình hình học tập, kỷ luật lớp (`FR-LOG-003`)
  - `GeneralNotes` (`string?`, `NVARCHAR(1000)`) – ghi chú bổ sung (`FR-LOG-002`)
  - `RosterCount` (`int`) – tổng sĩ số học viên active của học phần tại buổi học
  - `PresentCount` (`int`) – số học viên có mặt
  - `AbsentCount` (`int`) – tổng số học viên vắng (`ExcusedAbsentCount + UnexcusedAbsentCount`; bất biến `PresentCount + AbsentCount == RosterCount`)
  - `ExcusedAbsentCount` (`int`), `UnexcusedAbsentCount` (`int`)
  - `Status` (`ClassJournalStatus`: `Draft = 1`, `LecturerConfirmed = 2`, `ClassManagerVerified = 3`, `Reopened = 4`)
  - `CurrentVersionNumber` (`int`, khởi tạo `1`)
  - `LecturerConfirmedAt` (`DateTimeOffset?`), `LecturerConfirmedBy` (`string?`), `LecturerConfirmedByUserId` (`Guid?`)
  - `ClassManagerVerifiedAt` (`DateTimeOffset?`), `ClassManagerVerifiedBy` (`string?`), `ClassManagerVerifiedByUserId` (`Guid?`)
  - `LastReopenedAt` (`DateTimeOffset?`), `LastReopenedBy` (`string?`), `LastReopenReason` (`string?`)
- **Hai thực thể lịch sử bất biến đi kèm trong cùng Aggregate (`FR-LOG-011`, `FR-LOG-012`, ERD L59–60):**
  1. `ClassJournalVersionSnapshot` *(tương ứng `TeachingLogVersions`)*: Lưu bản chụp JSON bất biến (`VersionNumber`, `SnapshotPayloadJson`, `CapturedAt`, `CapturedBy`, `CaptureStage`) mỗi khi Giảng viên hoặc Cán bộ quản lý lớp xác nhận. Khi mở lại để sửa, phiên bản cũ **không bao giờ bị ghi đè**, lần xác nhận lại sẽ sinh `VersionNumber + 1`.
  2. `ClassJournalConfirmationEvent` *(tương ứng `TeachingLogConfirmations`)*: Lưu vết từng bước chuyển trạng thái (`Created`, `LecturerConfirmed`, `ClassManagerVerified`, `Reopened`, `UpdatedAfterReopen`) kèm `ActorUserId`, `ActorName`, `Reason`, `OccurredAt`.

#### (6) `AttendanceRecord` *(Bản ghi điểm danh chuyên cần theo buổi học thực tế – Slice 3B & 3C)*
- **Vai trò:** Ghi nhận trạng thái chuyên cần chi tiết của từng học viên trong từng buổi học thực tế (`ActualLesson` / `ElectronicClassJournal`), đóng vai trò **nguồn dữ liệu gốc duy nhất** cho quản lý chuyên cần (`FR-ATT-002`).
- **Kế thừa:** `AuditableEntity, IConcurrencyTracked` *(không xóa vật lý; cập nhật chỉ được phép khi `ElectronicClassJournal` đang ở `Draft` hoặc `Reopened`)*.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `ElectronicClassJournalId` (`Guid`, FK -> `ElectronicClassJournal`)
  - `ActualLessonId` (`Guid`, FK -> `ActualLesson`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `StudentId` (`Guid`) – bắt buộc thuộc `CourseOfferingStudents` của Học phần
  - `SnapshotStudentCode` (`string`), `SnapshotStudentFullName` (`string`)
  - `Status` (`LessonAttendanceStatus`: `Present = 1` [Có mặt], `ExcusedAbsence = 2` [Vắng có lý do], `UnexcusedAbsence = 3` [Vắng không lý do] — đồng bộ hỗ trợ trường hợp vắng một phần số tiết của buổi học nếu số tiết vắng `< ActualPeriodCount`)
  - `AttendedPeriods` (`int`) – số tiết tham gia thực tế (`>= 0`)
  - `ExcusedAbsentPeriods` (`int`) – số tiết vắng có lý do (`>= 0`)
  - `UnexcusedAbsentPeriods` (`int`) – số tiết vắng không lý do (`>= 0`)
  - **Bất biến miền nghiêm ngặt:** `AttendedPeriods + ExcusedAbsentPeriods + UnexcusedAbsentPeriods == ActualLesson.ActualPeriodCount`; nếu `Status == Present` thì `ExcusedAbsentPeriods == 0 && UnexcusedAbsentPeriods == 0`; nếu `Status == ExcusedAbsence` thì `ExcusedAbsentPeriods > 0 && UnexcusedAbsentPeriods == 0`; nếu `Status == UnexcusedAbsence` thì `UnexcusedAbsentPeriods > 0`.
  - `AbsenceReasonOrNote` (`string?`, `NVARCHAR(500)`)
- **Thực thể tổng hợp chiếu (Read/Projection Entity) phục vụ Slice 3C (`03_DOMAIN_MODEL_ERD.md` L61):**
  - `StudentCourseAttendanceSummary` *(Hồ sơ chuyên cần tổng hợp theo Học viên + Học phần – `FR-ATT-001`, `FR-ATT-003`)*:
    - Khóa duy nhất `(CourseOfferingId, StudentId)`.
    - Được cập nhật đồng bộ trong cùng transaction mỗi khi `ElectronicClassJournal` được xác nhận hoặc xác nhận lại sau mở khóa (**tuyệt đối không cho phép sửa tay độc lập** để tuân thủ `FR-ATT-002`).
    - Các trường tổng hợp từ các buổi đã được Giảng viên xác nhận (`Status IN (LecturerConfirmed, ClassManagerVerified)`): `ConfirmedSessionsCount`, `TotalConfirmedPeriods`, `TotalPlannedPeriods`, `TotalAttendedPeriods`, `ExcusedAbsentSessionsCount`, `UnexcusedAbsentSessionsCount`, `ExcusedAbsentPeriods`, `UnexcusedAbsentPeriods`, `TotalAbsentPeriods`, `AttendanceRate` (`DECIMAL(6,4)?` = `TotalAbsentPeriods / TotalPlannedPeriods`, `NULL` nếu `TotalPlannedPeriods <= 0`), `ExceedsAbsenceLimit` (`= TotalPlannedPeriods > 0 && AttendanceRate > 0.20m` theo `FR-ATT-007`, `DEC-ADR-017`), `HasAbnormalWarning`, `LastCalculatedAt`.

#### (7) `ExamEligibilityAssessment` *(Kết quả đánh giá tư cách dự thi từng Học viên – tương ứng `EligibilityReviewItems` – Slice 3D)*
- **Vai trò:** Dòng đánh giá chi tiết của một Học viên trong một phiên/biên bản xét tư cách dự thi (`ExamEligibilityApprovalRecord`) (`FR-ELG-001..003`).
- **Kế thừa:** `EntityBase`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `ApprovalRecordId` (`Guid`, FK -> `ExamEligibilityApprovalRecord`)
  - `CourseOfferingId` (`Guid`)
  - `StudentId` (`Guid`)
  - `RosterOrderNumber` (`int`), `SnapshotStudentCode` (`string`), `SnapshotStudentFullName` (`string`), `SnapshotClassId` (`Guid`), `SnapshotClassCode` (`string`)
  - `Classification` (`EligibilityClassification`: `Eligible = 1` [Đủ điều kiện], `Ineligible = 2` [Chưa đủ điều kiện], `NeedsData = 3` [Chờ bổ sung dữ liệu]) (`FR-ELG-002`)
  - **Các chỉ số dữ liệu nguồn tại thời điểm đánh giá:**
    - `StudentStatusAtEvaluation` (`StudentStatus`) & `IsStudentStatusValid` (`bool`)
    - `ConfirmedJournalSessionsCount` (`int`), `UnconfirmedJournalSessionsCount` (`int`), `MissingScheduleJournalCount` (`int`)
    - `TotalPlannedPeriods` (`int`), `AttendedPeriods` (`int`), `ExcusedAbsentPeriods` (`int`), `UnexcusedAbsentPeriods` (`int`), `TotalAbsentPeriods` (`int`), `AttendanceRate` (`decimal(6,4)?`)
    - `IsAttendanceEligible` (`bool?` — `null` khi `TotalPlannedPeriods <= 0` hoặc sổ đầu bài chưa xác nhận đầy đủ -> dẫn tới `NeedsData`; `true` khi dữ liệu đầy đủ và `AttendanceRate <= 0.20m`; `false` khi `AttendanceRate > 0.20m` theo `FR-ATT-007`, `DEC-ADR-017`)
    - `AssessedAt` (`DateTimeOffset` – thời điểm đánh giá)
    - `ComponentGradeBp` (`decimal(4,2)?`) & `IsComponentGradeConfirmed` (`bool`)
    - `IsBpEligible` (`bool?` — `null` nếu chưa có/chưa xác nhận `BP` -> dẫn tới `NeedsData`; `true` nếu `BP >= 5.0m`; `false` nếu `BP < 5.0m` theo `FR-EX-016`, `FR-ELG-003`)
    - `AdditionalConditionsEvaluatedJson` (`string?`) & `AreAdditionalConditionsMet` (`bool?`)
  - `ReasonCodesJson` (`string`) – danh sách mã lý do chuẩn hóa (ví dụ: `ABSENCE_RATE_OVER_20_PERCENT`, `MISSING_OR_ZERO_PLANNED_PERIODS`, `BP_BELOW_5`, `STUDENT_STATUS_NOT_STUDYING`, `MISSING_CONFIRMED_BP`, `UNCONFIRMED_CLASS_JOURNALS`)
  - `ReasonDisplaySummary` (`string`, `NVARCHAR(1000)`) – diễn giải tiếng Việt hiển thị trên biên bản (`FR-ELG-005`)
  - `ReviewerComparisonNote` (`string?`, `NVARCHAR(500)`) – ghi chú đối chiếu trường hợp đặc biệt khi rà soát (`FR-ELG-004`, **không được phép ghi đè/bypass kết quả điều kiện cứng** theo `FR-EX-016`)

#### (8) `ExamEligibilityApprovalRecord` *(Biên bản xét duyệt tư cách dự thi – tương ứng `EligibilityReviewCases` & `EligibilityReviewApprovals` – Slice 3D)*
- **Vai trò:** Aggregate Root đại diện cho một phiên bản Biên bản xét duyệt tư cách dự thi của một `CourseOffering` (`FR-ELG-004..011`).
- **Kế thừa:** `AuditableEntity, ISoftDeletable, IConcurrencyTracked`.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `Code` (`string`, Unique – ví dụ `BBTC-HP-ATPM-261-B1-V1`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `AcademicYearId` (`Guid`), `SemesterId` (`Guid`), `SubjectId` (`Guid`), `FacultyId` (`Guid`), `ClassId` (`Guid`)
  - `VersionNumber` (`int`, bắt đầu từ `1`) (`FR-ELG-009`, `FR-ELG-011`)
  - `PreviousApprovalRecordId` (`Guid?`, Self-FK -> `ExamEligibilityApprovalRecord`) – liên kết tới biên bản phiên bản trước khi lập đợt xét lại (`FR-ELG-009`)
  - `ReevaluationReason` (`string?`, bắt buộc khi `VersionNumber > 1`)
  - `Status` (`EligibilityApprovalStatus`: `Draft = 1`, `PendingApproval = 2`, `Returned = 3`, `Approved = 4`, `Superseded = 5`) (`FR-ELG-011`)
  - `TotalStudentsCount` (`int`), `EligibleCount` (`int`), `IneligibleCount` (`int`), `NeedsDataCount` (`int`)
  - `PreparedAt` (`DateTimeOffset`), `PreparedByUserId` (`Guid`), `PreparedByFullName` (`string`)
  - `SubmittedAt` (`DateTimeOffset?`), `SubmittedByUserId` (`Guid?`), `SubmittedByFullName` (`string?`)
  - `ReturnedAt` (`DateTimeOffset?`), `ReturnedByUserId` (`Guid?`), `ReturnedByFullName` (`string?`), `ReturnReason` (`string?`)
  - `ApprovedAt` (`DateTimeOffset?`), `ApprovedByUserId` (`Guid?`), `ApprovedByStaffId` (`Guid?`), `ApprovedByFullName` (`string?`)
  - `VerifiedHomeroomAssignmentId` (`Guid?`) – lưu ID bản ghi `[Personnel].[HomeroomAssignments]` đang hiệu lực của Chủ nhiệm lớp tại thời điểm phê duyệt (`FR-ELG-006`)
  - `ApprovalNotes` (`string?`)
- **Thực thể lịch sử quy trình đi kèm:** `ExamEligibilityWorkflowHistory` *(tương ứng `EligibilityReviewHistory` – `FR-ELG-011`)*: lưu bất biến mọi thao tác `Created`, `Recalculated`, `SubmittedToHomeroom`, `ReturnedByHomeroom`, `ApprovedByHomeroom`, `SupersededByNewVersion`.

#### (9) `ApprovalSnapshot` *(Snapshot bất biến của Biên bản xét tư cách đã phê duyệt – tương ứng `EligibilityReviewSnapshots` – Slice 3D)*
- **Vai trò:** Bản ghi đóng băng **hoàn toàn bất biến (Immutable Write-Once Entity)** được sinh ra trong cùng transaction ngay khi Chủ nhiệm lớp phê duyệt `ExamEligibilityApprovalRecord` (`FR-ELG-008..010`).
- **Kế thừa:** `EntityBase` *(cố ý **KHÔNG** có phương thức `Update`, **KHÔNG** có `SoftDelete`, chỉ cho phép `INSERT` một lần duy nhất)*.
- **Thuộc tính chính:**
  - `Id` (`Guid`)
  - `ApprovalRecordId` (`Guid`, Unique FK -> `ExamEligibilityApprovalRecord`)
  - `CourseOfferingId` (`Guid`, FK -> `CourseOffering`)
  - `ClassId` (`Guid`), `VersionNumber` (`int`)
  - **Thông tin hành chính đóng băng của Biên bản (`FR-ELG-005`, `FR-ELG-008`):**
    - `InstitutionName` (`"Học viện Kỹ thuật và Công nghệ An ninh"`)
    - `AcademicYearCode`, `AcademicYearName`, `SemesterCode`, `SemesterName`
    - `FacultyCode`, `FacultyName`, `SubjectCode`, `SubjectName`, `CourseOfferingCode`
    - `ClassCode`, `ClassName`, `ClassType` (`Platoon | Custom`)
  - **Quy tắc xét duyệt đóng băng tại thời điểm duyệt (`08_OPEN_DECISIONS.md` L35, `DEC-ADR-017`):**
    - `MaxAllowedAbsenceRate` (`0.2000m` – quy tắc `AttendanceRate > 20%`)
    - `IncludeExcusedAbsencesInLimit` (`bool`, mặc định `true`, cấu hình hóa)
    - `MinRequiredBp` (`5.00m` – quy tắc `BP >= 5`)
    - `AdditionalRulesSnapshotJson` (`string`)
  - **Thống kê & Chữ ký phê duyệt đóng băng:**
    - `TotalStudentsCount`, `EligibleCount`, `IneligibleCount`, `NeedsDataCount`
    - `PreparedByUserId`, `PreparedByFullName`, `PreparedAt`
    - `ApprovedByUserId`, `ApprovedByStaffId`, `ApprovedByFullName`, `HomeroomAssignmentId`, `ApprovedAt`
  - `FullDocumentSnapshotJson` (`string`, `NVARCHAR(MAX)`) – toàn bộ nội dung biên bản để tái tạo báo cáo PDF/Excel bất biến ở mọi thời điểm trong tương lai
  - `IntegrityHashSha256` (`string`, `CHAR(64)`) – mã băm SHA-256 kiểm chứng toàn vẹn snapshot
- **Thực thể dòng con bất biến:** `ApprovalSnapshotStudentItem` (`Id`, `ApprovalSnapshotId`, `CourseOfferingId`, `StudentId`, `RosterOrderNumber`, `StudentCode`, `StudentFullName`, `SnapshotClassCode`, `Classification`, `StudentStatus`, `ComponentGradeBp`, `IsComponentGradeConfirmed`, `TotalPlannedPeriods`, `AttendedPeriods`, `ExcusedAbsentPeriods`, `UnexcusedAbsentPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `IsAttendanceEligible`, `AssessedAt`, `ReasonSummary`) — giúp **Slice 5 (`Examination`)** truy vấn danh sách `StudentId` đủ điều kiện (`Classification = 'Eligible'`) từ phiên bản `ApprovalSnapshot` mới nhất bằng câu lệnh SQL có Index mà không cần giải tuần tự JSON!

---

## 4. Database Design

### 4.1 Chiến lược Đặt Schema và Ràng buộc CSDL

- **Schema sở hữu:** Toàn bộ các bảng của Slice `3A`, `3B`, `3C`, `3D` đặt trong **`[Academic]`** (`AcademicDbContext`).
- **Kiểu dữ liệu & Định dạng:**
  - Chuỗi tiếng Việt dùng `NVARCHAR(n)`; mã code dùng `NVARCHAR(32..80)` chuẩn hóa In Hoa.
  - Điểm số (`ComponentGradeBp`) dùng `DECIMAL(4, 2)` (`DEC-ADR-012`, tuyệt đối không dùng `FLOAT`/`REAL`).
  - Thời điểm hành động dùng `DATETIMEOFFSET(7)` ghi theo giờ nghiệp vụ `Asia/Ho_Chi_Minh` (`+07:00`); ngày lịch học dùng `DATE` (`DateOnly`).
  - Các thực thể có thể chỉnh sửa đồng thời (`TeachingSchedules`, `ScheduledLessons`, `ActualLessons`, `ElectronicClassJournals`, `AttendanceRecords`, `ExamEligibilityApprovalRecords`) đều có cột `RowVersion ROWVERSION NOT NULL` để kiểm soát Optimistic Concurrency.
  - Mọi khóa ngoại vật lý trong `[Academic]` cấu hình `ON DELETE NO ACTION` (`DeleteBehavior.Restrict`).

### 4.2 Danh mục Bảng vật lý đề xuất trong Schema `[Academic]`

| STT | Tên bảng vật lý (`[Academic].*`) | Slice | Mục đích | Khóa duy nhất / Filtered Unique Index & Index hiệu năng |
|---|---|---|---|---|
| 1 | `TeachingSchedules` | `3A` | Header thời khóa biểu của từng `CourseOffering` | - `UX_TeachingSchedules_CourseOfferingId` (`[CourseOfferingId] WHERE [IsDeleted] = 0`)<br>- `IX_TeachingSchedules_SemesterId_ClassId` |
| 2 | `ScheduledLessons` | `3A` | Từng buổi học dự kiến (gồm lịch thường, bù, dạy thay, dời lịch) | - `IX_ScheduledLessons_Course_Date_Start` (`CourseOfferingId, LessonDate, StartPeriod`)<br>- `IX_ScheduledLessons_Class_Date_Period` (`ClassId, LessonDate, StartPeriod, EndPeriod`) *(kiểm tra trùng lớp)*<br>- `IX_ScheduledLessons_Room_Date_Period` (`NormalizedLocationKey, LessonDate, StartPeriod, EndPeriod WHERE NormalizedLocationKey IS NOT NULL AND Status <> 'Cancelled' AND IsDeleted = 0`) *(kiểm tra trùng phòng)* |
| 3 | `ScheduledLessonLecturers` | `3A` | Phân công 1 GV chính + N GV hỗ trợ trên buổi học dự kiến | - `UX_ScheduledLessonLecturers_Lesson_SingleMain` (`[ScheduledLessonId] WHERE [Role] = 'Main'`)<br>- `UX_ScheduledLessonLecturers_Lesson_Lecturer` (`ScheduledLessonId, LecturerId`)<br>- `IX_ScheduledLessonLecturers_LecturerId` *(kiểm tra trùng lịch GV)* |
| 4 | `ScheduleChangeHistories` | `3A` | Nhật ký bất biến before/after + danh sách lớp/HV bị ảnh hưởng | - `IX_ScheduleChangeHistories_Course_ChangedAt` (`CourseOfferingId, ChangedAt DESC`)<br>- `IX_ScheduleChangeHistories_Lesson_ChangedAt` (`ScheduledLessonId, ChangedAt DESC`) |
| 5 | `ActualLessons` | `3B` | Buổi học thực tế đã diễn ra (tách riêng `ScheduledLessons`) | - `IX_ActualLessons_Course_ActualDate` (`CourseOfferingId, ActualDate, ActualStartPeriod`)<br>- `IX_ActualLessons_ScheduledLessonId` (`ScheduledLessonId WHERE ScheduledLessonId IS NOT NULL AND IsDeleted = 0`)<br>- `IX_ActualLessons_TaughtByLecturerId_ActualDate` |
| 6 | `ElectronicClassJournals` | `3B` | Sổ đầu bài điện tử gắn `1-1` với `ActualLessons` | - `UX_ElectronicClassJournals_ActualLessonId` (`[ActualLessonId] WHERE [IsDeleted] = 0`)<br>- `IX_ElectronicClassJournals_Course_Status` (`CourseOfferingId, Status`)<br>- `IX_ElectronicClassJournals_Class_Status` (`ClassId, Status`) |
| 7 | `ClassJournalVersionSnapshots` | `3B` | Lưu các phiên bản snapshot sổ đầu bài đã xác nhận trước khi mở lại | - `UX_ClassJournalVersionSnapshots_Journal_Version` (`ElectronicClassJournalId, VersionNumber`) |
| 8 | `ClassJournalConfirmationEvents` | `3B` | Lịch sử lập, xác nhận GV, xác nhận quản lý lớp, mở lại, sửa | - `IX_ClassJournalConfirmationEvents_Journal_OccurredAt` (`ElectronicClassJournalId, OccurredAt DESC`) |
| 9 | `AttendanceRecords` | `3B/3C` | Điểm danh từng học viên theo từng buổi học thực tế | - `UX_AttendanceRecords_Journal_Student` (`ElectronicClassJournalId, StudentId`)<br>- `IX_AttendanceRecords_Course_Student` (`CourseOfferingId, StudentId`) |
| 10 | `StudentCourseAttendanceSummaries` | `3C` | Tổng hợp chuyên cần theo `(CourseOfferingId, StudentId)` phục vụ tra cứu/thống kê nhanh | - `UX_StudentCourseAttendanceSummaries_Course_Student` (`CourseOfferingId, StudentId`)<br>- `IX_StudentCourseAttendanceSummaries_Student_Exceeds` (`StudentId, ExceedsAbsenceLimit`) |
| 11 | `ExamEligibilityApprovalRecords` | `3D` | Biên bản xét duyệt tư cách dự thi theo `CourseOffering` và `VersionNumber` | - `UX_ExamEligibilityApprovalRecords_Code` (`[Code] WHERE [IsDeleted] = 0`)<br>- `UX_ExamEligibilityApprovalRecords_Course_Version` (`CourseOfferingId, VersionNumber`)<br>- `UX_ExamEligibilityApprovalRecords_SingleOpenDraftOrPending` (`[CourseOfferingId] WHERE [Status] IN ('Draft', 'PendingApproval', 'Returned') AND [IsDeleted] = 0`) *(chống tạo 2 biên bản đang xử lý song song cho cùng 1 học phần)* |
| 12 | `ExamEligibilityAssessments` | `3D` | Kết quả đánh giá `Eligible / Ineligible / NeedsData` từng HV trong biên bản | - `UX_ExamEligibilityAssessments_Record_Student` (`ApprovalRecordId, StudentId`)<br>- `IX_ExamEligibilityAssessments_Record_Classification` (`ApprovalRecordId, Classification`) |
| 13 | `ExamEligibilityWorkflowHistories` | `3D` | Lịch sử lập, gửi Chủ nhiệm, trả lại, phê duyệt, tạo version mới | - `IX_ExamEligibilityWorkflowHistories_Record_OccurredAt` (`ApprovalRecordId, OccurredAt DESC`) |
| 14 | `ApprovalSnapshots` | `3D` | Snapshot bất biến toàn bộ biên bản tại thời điểm Chủ nhiệm phê duyệt | - `UX_ApprovalSnapshots_ApprovalRecordId` (`ApprovalRecordId`)<br>- `UX_ApprovalSnapshots_Course_Version` (`CourseOfferingId, VersionNumber`)<br>- `IX_ApprovalSnapshots_Course_ApprovedAt` (`CourseOfferingId, ApprovedAt DESC`) |
| 15 | `ApprovalSnapshotStudentItems` | `3D` | Dòng học viên bất biến thuộc `ApprovalSnapshot` (đầu vào cho Slice 5) | - `UX_ApprovalSnapshotStudentItems_Snapshot_Student` (`ApprovalSnapshotId, StudentId`)<br>- `IX_ApprovalSnapshotStudentItems_Snapshot_Classification` (`ApprovalSnapshotId, Classification, RosterOrderNumber`) |

---

## 5. Entity Relationships

### 5.1 Sơ đồ ERD Mở rộng cho Slice 3A–3D (Kết nối với Slice 2, Slice 3, Slice 4 và Slice 5)

```mermaid
erDiagram
    COURSE_OFFERING ||--o| TEACHING_SCHEDULE : "1-1 owns plan"
    TEACHING_SCHEDULE ||--o{ SCHEDULED_LESSON : "1-N planned slots"
    SCHEDULED_LESSON ||--o{ SCHEDULED_LESSON_LECTURER : "1 Main + N Supporting"
    SCHEDULED_LESSON o|--o{ SCHEDULED_LESSON : "make-up / rescheduled ref"
    TEACHING_SCHEDULE ||--o{ SCHEDULE_CHANGE_HISTORY : "audit history"
    SCHEDULED_LESSON ||--o{ SCHEDULE_CHANGE_HISTORY : "before / after"

    COURSE_OFFERING ||--o{ ACTUAL_LESSON : "1-N actual sessions"
    SCHEDULED_LESSON o|--o{ ACTUAL_LESSON : "0..1 optional ref (FR-TT-009..010)"
    ACTUAL_LESSON ||--|| ELECTRONIC_CLASS_JOURNAL : "1-1 journal"
    ELECTRONIC_CLASS_JOURNAL ||--o{ CLASS_JOURNAL_VERSION_SNAPSHOT : "1-N frozen versions"
    ELECTRONIC_CLASS_JOURNAL ||--o{ CLASS_JOURNAL_CONFIRMATION_EVENT : "1-N workflow log"
    ELECTRONIC_CLASS_JOURNAL ||--o{ ATTENDANCE_RECORD : "1-N student check-in"

    COURSE_OFFERING ||--o{ COURSE_OFFERING_STUDENT : "roster snapshot (Slice 3)"
    COURSE_OFFERING_STUDENT ||--o{ ATTENDANCE_RECORD : "enrolled student"
    COURSE_OFFERING ||--o{ STUDENT_COURSE_ATTENDANCE_SUMMARY : "per-course summary"

    COURSE_OFFERING ||--o{ EXAM_ELIGIBILITY_APPROVAL_RECORD : "1-N versioned reviews"
    EXAM_ELIGIBILITY_APPROVAL_RECORD o|--o| EXAM_ELIGIBILITY_APPROVAL_RECORD : "previous version ref"
    EXAM_ELIGIBILITY_APPROVAL_RECORD ||--o{ EXAM_ELIGIBILITY_ASSESSMENT : "per-student evaluation"
    EXAM_ELIGIBILITY_APPROVAL_RECORD ||--o{ EXAM_ELIGIBILITY_WORKFLOW_HISTORY : "approval trail"
    EXAM_ELIGIBILITY_APPROVAL_RECORD ||--o| APPROVAL_SNAPSHOT : "1-1 when Approved"
    APPROVAL_SNAPSHOT ||--o{ APPROVAL_SNAPSHOT_STUDENT_ITEM : "frozen eligible input for Slice 5"
```

### 5.2 Ma trận Quan hệ Liên Mô-đun (Cross-Module Contracts)

Để không tạo phụ thuộc vòng giữa `[Academic]`, `[Personnel]`, `[Grade]` và `[Examination]`:

1. **`[Academic]` → `[Personnel]` (Đã có từ Slice 3):**
   - Đọc `Classes`, `Students`, `Lecturers`, `Staff` và `HomeroomAssignments` (`AsNoTracking()`) để kiểm tra hiệu lực giảng viên, trạng thái học tập của học viên (`Student.Status`) và phân công Chủ nhiệm lớp đang hiệu lực tại thời điểm phê duyệt (`HomeroomAssignment.EndAt == null`).
2. **`[Academic]` (Slice 3D) → `[Grade]` (Slice 4) qua `IComponentGradeReadProvider`:**
   - Khai báo tại `QuanLyThi_ASET.Application.Abstractions`:
     - Đầu vào: `Guid courseOfferingId`.
     - Đầu ra: `IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>` gồm `(decimal? RoundedBp, bool IsFacultyConfirmed)`.
   - Khi chưa có bảng điểm thành phần hoặc Khoa chưa xác nhận: trả về `IsFacultyConfirmed = false` → thuật toán Slice 3D tự động xếp học viên vào nhóm **`NeedsData` (`Chờ bổ sung dữ liệu`)** đúng theo `FR-ELG-003` (không bao giờ đánh trượt oan). Khi Slice 4 hoàn thành, `GradeService` cung cấp implementation đọc dữ liệu thực từ `[Grade]`.
3. **`[Examination]` (Slice 5) → `[Academic]` (Slice 3D) qua `IEligibilityApprovedCandidateProvider`:**
   - Khai báo tại `QuanLyThi_ASET.Application.Abstractions`:
     - Trả về phiên bản `ApprovalSnapshot` có trạng thái `Approved` mới nhất của một `CourseOffering` cùng danh sách học viên có `Classification == Eligible`.
   - Bảo đảm `FR-ELG-010` và `FR-EX-015`: QLĐT chỉ lập được danh sách dự thi chính thức từ biên bản đã được Chủ nhiệm lớp phê duyệt, không tồn tại bước xác nhận danh sách dự thi độc lập lần thứ hai.

---

## 6. Business Workflow

### 6.1 Luồng tổng thể từ Mở Học phần đến Phê duyệt Tư cách dự thi

```mermaid
flowchart TD
    CO["Slice 3: CourseOffering (OPEN / TEACHING)<br/>1 GV chính + N GV hỗ trợ + Snapshot Roster"] --> S3A["Slice 3A: Lập TeachingSchedule & ScheduledLesson<br/>Kiểm tra trùng GV / Lớp & Roster / Phòng"]
    S3A --> S3B["Slice 3B: Ghi nhận ActualLesson & ElectronicClassJournal<br/>Điểm danh AttendanceRecord từng học viên"]
    S3B --> CONF["GV xác nhận Sổ đầu bài (Capture Version Snapshot)<br/>Cán bộ quản lý lớp kiểm tra/xác nhận theo quyền"]
    CONF --> S3C["Slice 3C: Tổng hợp StudentCourseAttendanceSummary<br/>Tách vắng có lý do / không lý do & Cảnh báo > 20% tiết KH"]
    S3C --> S3D["Slice 3D: Khởi tạo ExamEligibilityApprovalRecord<br/>Kết hợp Sổ đầu bài + Chuyên cần + BP + Trạng thái HV"]
    S3D --> EVAL{"Phân loại từng HV"}
    EVAL -->|"Đủ dữ liệu & BP >= 5 & Tỷ lệ vắng <= 20% & Đang học"| G1["ELIGIBLE (Đủ điều kiện)"]
    EVAL -->|"Tỷ lệ vắng > 20% HOẶC BP < 5 HOẶC Trạng thái không hợp lệ"| G2["INELIGIBLE (Chưa đủ điều kiện)"]
    EVAL -->|"Thiếu/chưa xác nhận BP, Sổ đầu bài hoặc Tiết KH = 0"| G3["NEEDS_DATA (Chờ bổ sung dữ liệu)"]
    G1 & G2 & G3 --> HR{"Chủ nhiệm lớp rà soát<br/>(Kiểm tra Data Scope & HomeroomAssignment)"}
    HR -->|"Trả lại kèm lý do"| RET["RETURNED -> Bổ sung dữ liệu & Gửi lại"]
    RET --> S3D
    HR -->|"Phê duyệt cuối cùng"| SNAP["APPROVED -> Đóng băng ApprovalSnapshot bất biến<br/>Chuyển danh sách ELIGIBLE sang Slice 5 (Tổ chức thi)"]
```

### 6.2 Kiểm tra chi tiết các Quy tắc Nghiệp vụ đã xác nhận

1. **Giảng viên chính và Giảng viên hỗ trợ (`FR-ACA-003`, `FR-TT-002..003`, `FR-LOG-002..004`):**
   - Khi xếp `ScheduledLesson`, hệ thống mặc định nạp Giảng viên chính và các Giảng viên hỗ trợ đang hiệu lực từ `CourseOfferingLecturers`.
   - Nếu người lập lịch chọn giảng viên ngoài danh sách phân công của `CourseOffering` (ví dụ điều động dạy thay theo `FR-TT-003`), hệ thống bắt buộc kiểm tra quyền điều chỉnh lịch và yêu cầu nhập `AssignmentOverrideReason`, đồng thời ghi nhận `IsAuthorizedAssignmentOverride = true` vào `ScheduleChangeHistory` và `AuditLogs`.
   - Khi lập `ActualLesson` & `ElectronicClassJournal`, bắt buộc chỉ định rõ `TaughtByLecturerId` (giảng viên trực tiếp giảng dạy). Nếu người trực tiếp dạy khác với giảng viên chính/phân công trên buổi dự kiến thì đánh dấu `IsSubstituteTeaching = true` kèm `SubstituteReason` (`FR-LOG-003`).

2. **Thuật toán phát hiện trùng lịch (`FR-TT-005`):**
   - Hai khung tiết `[StartA, EndA]` và `[StartB, EndB]` trong cùng ngày `LessonDate` giao nhau khi và chỉ khi: `StartA <= EndB && StartB <= EndA` (chỉ xét các buổi có `Status != Cancelled` và `!IsDeleted`).
   - Kiểm tra đồng thời 3 chiều trước khi lưu hoặc công bố:
     - **Trùng Giảng viên:** Bất kỳ giảng viên nào (cả `Main` và `Supporting`) thuộc buổi đang lưu xuất hiện trong `ScheduledLessonLecturers` của một buổi hiệu lực khác có khung tiết giao nhau.
     - **Trùng Lớp và Học viên liên lớp (`PLATOON` ↔ `CUSTOM`):** Trùng trực tiếp `ClassId`, **hoặc** hai `CourseOffering` khác lớp (ví dụ 1 lớp `PLATOON` và 1 lớp `CUSTOM` ngoại ngữ) nhưng có giao tập học viên đang `Active` trong `CourseOfferingStudents`!
     - **Trùng Phòng học:** Trùng `NormalizedLocationKey` (khi buổi học có chỉ định mã phòng/địa điểm độc lập) trong cùng ngày và khung tiết giao nhau.
   - **Nhiều người lưu cùng lúc:** Lệnh xếp, sửa và học bù khóa các ngày liên quan (`sp_getapplock`, chủ khóa là giao dịch) theo ngày tăng dần, trước mọi lệnh ghi, rồi mới kiểm tra trùng. Hai ngày khác nhau không phải chờ nhau. Mỗi lệnh chờ tối đa 10 giây; hết giờ thì báo ngày đang có người xếp. Lệnh sửa đọc lại buổi học sau khi có khóa; nếu buổi đó đã bị người khác đổi thì yêu cầu tải lại, không ghi đè.

3. **Theo dõi số tiết và Ngưỡng số tiết hợp lý (`FR-TT-006`, `FR-TT-007`, `FR-LOG-010`):**
   - Tiến độ theo từng `CourseOffering`:
     - `PlannedPeriods = SUM(ScheduledLesson.PeriodCount)` với `Status != Cancelled`.
     - `ConfirmedActualPeriods = SUM(ActualLesson.ActualPeriodCount)` với `ElectronicClassJournal.Status IN (LecturerConfirmed, ClassManagerVerified)`.
     - `MissingPeriods = MAX(0, PlannedPeriods - ConfirmedActualPeriods)`.
   - Kiểm soát `FR-LOG-010`: Không đặt con số cứng trong mã nguồn (`08_OPEN_DECISIONS.md` L33). Lưu cấu hình trong `[Audit].[BusinessConfigurations]` với khóa `ClassJournal.PeriodVariancePolicy` (mặc định chỉ yêu cầu bắt buộc nhập `PeriodVarianceExplanation` khi `ScheduledLessonId != null` mà `ActualPeriodCount > ScheduledLesson.PeriodCount`, hoặc khi quản trị cấu hình ngưỡng trần `maxExtraPeriodsWithoutExplanation`).

4. **Quy trình xác nhận và mở lại Sổ đầu bài (`FR-LOG-004..012`):**
   - **Máy trạng thái `ElectronicClassJournal`:**
     - `Draft` → *(Giảng viên trực tiếp giảng dạy xác nhận)* → `LecturerConfirmed` (chụp `ClassJournalVersionSnapshot` `v1` + cập nhật `StudentCourseAttendanceSummary`).
     - `LecturerConfirmed` → *(Cán bộ quản lý lớp / Chủ nhiệm có quyền `ClassJournal.Verify` xác nhận)* → `ClassManagerVerified` (chụp `ClassJournalVersionSnapshot` ở mốc kiểm tra lớp).
     - `LecturerConfirmed | ClassManagerVerified` → *(Người có thẩm quyền `ClassJournal.Reopen` mở lại kèm lý do bắt buộc)* → `Reopened` (giữ nguyên toàn bộ `ClassJournalVersionSnapshot` cũ, ghi `ClassJournalConfirmationEvent` + `AuditLog`).
     - `Reopened` → *(Giảng viên chỉnh sửa và xác nhận lại)* → `LecturerConfirmed` với `CurrentVersionNumber = CurrentVersionNumber + 1` và sinh bản `ClassJournalVersionSnapshot` mới.
   - **4 nhóm cảnh báo tự động cho `QLĐT` (`FR-LOG-007..010`):**
     1. Buổi dự kiến đã qua ngày học (`LessonDate < BusinessToday`, `Status == Scheduled`) nhưng chưa có `ActualLesson` tham chiếu (`FR-LOG-007`).
     2. Đã tạo `ElectronicClassJournal` ở trạng thái `Draft` hoặc `Reopened` nhưng chưa được Giảng viên xác nhận (`FR-LOG-008`).
     3. Dữ liệu `ActualLesson` lệch ngày/tiết/phòng/giảng viên/số tiết so với `ScheduledLesson` (`FR-LOG-009`).
     4. Số tiết thực tế vượt ngưỡng hợp lý kèm thông tin giải trình (`FR-LOG-010`).

5. **Chuyên cần theo Học phần và Quy tắc tỷ lệ vắng trên 20% tổng số tiết kế hoạch (`FR-ATT-001..007`, `08_OPEN_DECISIONS.md` L32, `DEC-ADR-017`):**
   - Tính riêng cho từng `(StudentId, CourseOfferingId)` từ các `AttendanceRecord` thuộc Sổ đầu bài đã được Giảng viên xác nhận của **đúng `CourseOfferingId` đó** (ngăn chặn tuyệt đối việc trộn dữ liệu chuyên cần từ học phần khác).
   - Lưu tách bạch `ExcusedAbsentPeriods` (số tiết vắng có lý do) và `UnexcusedAbsentPeriods` (số tiết vắng không lý do); việc tính tiết vắng có lý do vào tổng tiết vắng xét điều kiện giữ cấu hình hóa (`IncludeExcusedAbsences`, mặc định `true`).
   - Mẫu số `TotalPlannedPeriods` lấy từ tổng số tiết kế hoạch hiệu lực (`EffectivePlannedPeriods`) của đúng `CourseOffering`. Nếu `TotalPlannedPeriods <= 0` hoặc chưa xác lập, hệ thống đánh dấu chưa đủ dữ liệu kế hoạch (`UndeterminedMissingPlannedPeriods` -> `NeedsData`), không bao giờ âm thầm coi là đủ điều kiện.
   - **Công thức ngưỡng bắt buộc đã chốt (`FR-ATT-007`):**
     $$\text{AttendanceRate} = \frac{\text{TotalAbsentPeriods}}{\text{TotalPlannedPeriods}}$$
     - Nếu $\text{AttendanceRate} > 0.20$ (`> 20%`): **Không đủ điều kiện dự thi** theo tiêu chí chuyên cần (`IsAttendanceEligible = false`).
     - Nếu $\text{AttendanceRate} \le 0.20$ (`<= 20%`, bao gồm trường hợp **đúng bằng 20%**): **Đạt tiêu chí chuyên cần** (`IsAttendanceEligible = true`).

6. **Quy trình xét duyệt Tư cách dự thi và Snapshot bất biến (`FR-ELG-001..011`, `FR-EX-015`):**
   - **Quy tắc phân loại 3 nhóm (`FR-ELG-002`, `FR-ELG-003`):**
     1. `Ineligible` (*Chưa đủ điều kiện*): Khi có ít nhất một tiêu chí vi phạm đã được xác thực rõ ràng:
        - `TotalPlannedPeriods > 0` và `AttendanceRate > 0.20m` (từ các sổ đầu bài đã xác nhận của đúng học phần); **hoặc**
        - `IsComponentGradeConfirmed == true && ComponentGradeBp < 5.0m`; **hoặc**
        - `Student.Status != StudentStatus.Studying` (Bảo lưu / Thôi học / Đã tốt nghiệp); **hoặc**
        - Vi phạm điều kiện bổ sung đã được `QLĐT` cấu hình.
     2. `NeedsData` (*Chờ bổ sung dữ liệu*): Khi chưa rơi vào `Ineligible`, nhưng dữ liệu nguồn còn thiếu, chưa khớp hoặc chưa được xác nhận (ví dụ: `TotalPlannedPeriods <= 0` / thiếu định mức tiết kế hoạch; chưa có điểm `BP` hoặc Khoa chưa xác nhận bảng điểm `BP`; còn buổi học dự kiến đã diễn ra chưa lập sổ đầu bài hoặc còn sổ đầu bài đang ở `Draft`/`Reopened`). **Tuyệt đối không biến thiếu dữ liệu thành `Eligible` hay `Ineligible` (`FR-ELG-003`).**
     3. `Eligible` (*Đủ điều kiện*): Toàn bộ dữ liệu nguồn đã đầy đủ, được xác nhận và thỏa mãn đồng thời: `Student.Status == Studying`, `TotalPlannedPeriods > 0`, `AttendanceRate <= 0.20m`, `ComponentGradeBp >= 5.0m` (đã xác nhận), và đạt mọi điều kiện bổ sung.
   - **Thẩm quyền phê duyệt cuối cùng của Chủ nhiệm lớp (`FR-ELG-004`, `FR-ELG-006`, `FR-EX-015` – Đã chốt):**
     - `ExamEligibilityApprovalRecord` chuyển qua: `Draft -> PendingApproval -> (Returned -> PendingApproval)* -> Approved`.
     - **Điều kiện tiên quyết để phê duyệt (Đã chốt mục `2.5`):** Hệ thống bắt buộc **`NeedsDataCount == 0`** (phải xử lý dứt điểm toàn bộ các trường hợp `Chờ bổ sung dữ liệu` trước khi Chủ nhiệm lớp phê duyệt chốt biên bản). Nếu còn bất kỳ học viên nào ở trạng thái `NeedsData`, thao tác `Approve` bị chặn ở tầng Domain/Application (`ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA`), Chủ nhiệm chỉ có thể yêu cầu trả lại (`Returned`) để bổ sung đủ dữ liệu nguồn.
     - Khi Chủ nhiệm bấm **Phê duyệt**, backend kiểm tra đồng thời:
       1. `Record.NeedsDataCount == 0`.
       2. Người dùng có quyền `Academic.Eligibility.Approve`.
       3. `DataScope` chứa `CourseOffering.ClassId`.
       4. Tồn tại bản ghi `[Personnel].[HomeroomAssignments]` gắn với `Staff.UserId == CurrentUser.UserId`, `ClassId == CourseOffering.ClassId` (áp dụng thống nhất cho cả lớp `PLATOON` và lớp `CUSTOM` theo quyết định đã chốt mục `2.4`), `StartAt <= BusinessNow` và `EndAt == null`!
     - Ngay khi duyệt: ghi `ApprovalSnapshot` + `ApprovalSnapshotStudentItems` bất biến. Không có bước PQLHV duyệt lần 2; không có bước xác nhận danh sách dự thi riêng ở Slice 5.
   - **Xét lại sau khi đã phê duyệt (`FR-ELG-009`, `FR-ELG-011`):**
     - Mọi thay đổi điểm `BP`, mở lại sổ đầu bài, thay đổi chuyên cần hay trạng thái học viên sau thời điểm `ApprovedAt` **không sửa đổi** `ExamEligibilityApprovalRecord` đã `Approved` và **không đụng tới** `ApprovalSnapshot` cũ.
     - Để xét lại, người có thẩm quyền khởi tạo biên bản mới `VersionNumber = v + 1` có `PreviousApprovalRecordId = Id_cũ` kèm `ReevaluationReason`. Khi biên bản `v + 1` được Chủ nhiệm phê duyệt, biên bản `v` chuyển nhãn quản lý `Superseded` (snapshot `v` vẫn giữ nguyên bất biến để đối chiếu lịch sử), và Slice 5 sẽ đọc snapshot `Approved` mới nhất (`v + 1`).

---

## 7. Authorization Design

### 7.1 Danh mục Mã quyền (`PermissionCatalog`) đề xuất bổ sung

Tuân thủ nguyên tắc tại `04_RBAC_PERMISSION_MATRIX.md` Mục 5 (*không kiểm tra role hard-coded rải rác trong UI; cấu hình rõ bằng Permission Catalog*), đề xuất bổ sung **12 mã quyền mới** chia theo 4 nhóm:

| Nhóm mô-đun | Hằng số C# trong `PermissionCatalog` | Mã quyền lưu DB | Ý nghĩa nghiệp vụ |
|---|---|---|---|
| **Slice 3A – Thời khóa biểu** | `TeachingSchedule.View` | `"Academic.Schedule.View"` | Xem thời khóa biểu tuần/tháng/học kỳ và tiến độ tiết học theo Data Scope |
| | `TeachingSchedule.Manage` | `"Academic.Schedule.Manage"` | Lập lịch dự kiến, lịch bù, học thay, đổi phòng/giảng viên, hủy buổi học |
| **Slice 3B – Sổ đầu bài** | `ClassJournal.View` | `"Academic.Journal.View"` | Xem sổ đầu bài điện tử, cảnh báo thiếu sổ/lệch lịch và xuất PDF/Excel theo Scope |
| | `ClassJournal.WriteAndConfirm` | `"Academic.Journal.WriteConfirm"` | Giảng viên lập sổ đầu bài, điểm danh buổi dạy và xác nhận buổi học đã thực hiện (`FR-LOG-004`) |
| | `ClassJournal.VerifyClass` | `"Academic.Journal.VerifyClass"` | Chủ nhiệm / cán bộ quản lý lớp kiểm tra, xác nhận sổ đầu bài theo quy trình (`FR-LOG-005`) |
| | `ClassJournal.Reopen` | `"Academic.Journal.Reopen"` | Mở lại sổ đầu bài đã xác nhận kèm lý do bắt buộc và ghi Audit (`FR-LOG-011`) |
| **Slice 3C – Chuyên cần** | `Attendance.View` | `"Academic.Attendance.View"` | Xem hồ sơ chuyên cần theo học phần, thống kê theo lớp/trung đội/toàn trường và cảnh báo (`FR-ATT-004`) |
| **Slice 3D – Tư cách dự thi** | `Eligibility.View` | `"Academic.Eligibility.View"` | Xem biên bản xét duyệt tư cách dự thi, snapshot và xuất PDF/Excel theo Data Scope |
| | `Eligibility.Manage` | `"Academic.Eligibility.Manage"` | Khởi tạo đợt xét, tổng hợp dữ liệu, gửi Chủ nhiệm lớp và khởi tạo phiên bản xét lại (`FR-ELG-001`, `FR-ELG-009`) |
| | `Eligibility.ApproveHomeroom` | `"Academic.Eligibility.Approve"` | Chủ nhiệm lớp trả lại hoặc phê duyệt cuối cùng biên bản xét tư cách trong phạm vi lớp được giao (`FR-ELG-004`, `FR-ELG-006`) |

### 7.2 Ma trận Gán quyền mặc định theo 9 Vai trò và các ô "Chưa chốt"

Đối chiếu chặt chẽ với `04_RBAC_PERMISSION_MATRIX.md` (dòng 55–57, 64–70, 88–95) và `08_OPEN_DECISIONS.md` (dòng 34, 36):

| Mã quyền | `BGD` | `QLDT` | `PQLHV` | `KHOA` | `CHU_NHIEM` | `GIANG_VIEN` | `COI_THI` | `HOC_VIEN` | `ADMIN` | Trạng thái đặc tả |
|---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|---|
| `Academic.Schedule.View` | Có | Có | Có | Có | Có | Có | — | Có | — | **Đã chốt** (RBAC L64) |
| `Academic.Schedule.Manage` | — | **Có** | — | — | — | — | — | — | — | **Đã chốt (Mục 2.2):** Thẩm quyền lập & điều chỉnh lịch thuộc `QLĐT` |
| `Academic.Journal.View` | — | Có | Có | Có | Có | Có | — | — | — | **Đã chốt** (RBAC L66) |
| `Academic.Journal.WriteConfirm` | — | — | — | — | — | **Có** | — | — | — | **Đã chốt** (`FR-LOG-004`, RBAC L66–67) |
| `Academic.Journal.VerifyClass` | — | **Có** | — | — | **Có** | — | — | — | — | **Đã chốt (Mục 2.2):** Cấu hình qua Permission, mặc định cấp cho `CHU_NHIEM` và `QLĐT` |
| `Academic.Journal.Reopen` | — | **Có** | — | — | — | — | — | — | — | **Đã chốt (Mục 2.2):** Chỉ `QLĐT` có quyền mở lại sổ đầu bài đã xác nhận |
| `Academic.Attendance.View` | Có | Có | Có | Có | Có | Có | — | Có *(Cá nhân)* | — | **Đã chốt** (RBAC L68) |
| `Academic.Eligibility.View` | Có *(Tổng hợp)* | Có | Có | Có | Có | — | — | — | — | **Đã chốt** (RBAC L55–56, L69–70) |
| `Academic.Eligibility.Manage` | — | **Có** | — | — | — | — | — | — | — | **Đã chốt** (RBAC L55, L69: `QLĐT` khởi tạo/quản lý đợt xét) |
| `Academic.Eligibility.Approve` | — | — | — | — | **Có** | — | — | — | — | **Đã chốt (Mục 1.2 & 2.4):** Chủ nhiệm lớp phê duyệt cuối cùng trong phạm vi lớp (`PLATOON`/`CUSTOM`) được giao |

### 7.3 Quy tắc Phân tách nhiệm vụ (`ValidateRolePermissionsAssignment`) và Kiểm soát Data Scope Server-Side

1. **Ràng buộc Separation of Duties bổ sung trong `PermissionCatalog.ValidateRolePermissionsAssignment`:**
   - `BGD` và `ADMIN` kỹ thuật: không được gán `Academic.Schedule.Manage`, `Academic.Journal.WriteConfirm`, `Academic.Journal.Reopen`, `Academic.Eligibility.Manage`, `Academic.Eligibility.Approve`.
   - `HOC_VIEN` và `COI_THI`: tuyệt đối không được gán bất kỳ quyền ghi nào của Thời khóa biểu, Sổ đầu bài, Chuyên cần hoặc Xét tư cách.
   - `GIANG_VIEN`: không được tự giữ `Academic.Eligibility.Approve` trên vai trò `GIANG_VIEN` và không tự mở lại sổ đầu bài (`Academic.Journal.Reopen`).
   - `CHU_NHIEM` / `PQLHV`: giữ nguyên lệnh cấm sửa điểm; riêng `Academic.Eligibility.Approve` chỉ hợp lệ cho vai trò quản lý lớp (`CHU_NHIEM`) kèm kiểm tra `HomeroomAssignment` thực tế.
2. **Kiểm tra Data Scope ở tầng Application/Infrastructure:**
   - `QLDT`: toàn bộ Học phần toàn Học viện.
   - `BGD`: chỉ đọc tổng hợp toàn Học viện (theo các quyền `.View` được cấp).
   - `PQLHV`: đọc hồ sơ chuyên cần, lịch, sổ đầu bài, tiến độ xét tư cách toàn trường theo phạm vi quản lý học viên.
   - `KHOA`: chỉ truy cập các `CourseOffering` mà `Subject.FacultyId` thuộc `scope.FacultyIds`.
   - `CHU_NHIEM`: chỉ truy cập (và chỉ được phê duyệt biên bản tư cách của) các `CourseOffering` có `ClassId` nằm trong `scope.HomeroomClassIds` **và** đang có `HomeroomAssignment` hiệu lực (`EndAt == null`).
   - `GIANG_VIEN`: chỉ truy cập lịch, sổ đầu bài và chuyên cần của các `CourseOffering` được phân công trong `CourseOfferingLecturers` (hoặc buổi dạy thay được phân công hợp lệ).
   - `HOC_VIEN`:
     - Xem Thời khóa biểu (`3A`): chỉ các buổi thuộc `CourseOffering` mà học viên đang `Active` trong `CourseOfferingStudents`.
     - Xem Chuyên cần (`3C`): chỉ dòng `StudentCourseAttendanceSummary` và các `AttendanceRecord` của **chính bản thân học viên đó** (`StudentId == SelfStudentId`), tuyệt đối không lộ danh sách vắng của học viên khác trong lớp!

### 7.4 Xử lý tương thích ngược đối với quyền `Examination.Candidates.Confirm` (Slice 1)

Trong Slice 1, hệ thống đã seed mã quyền `Examination.Candidates.Confirm` cho `CHU_NHIEM` theo bản đặc tả cũ. Sang Documentation Pack `v1.5` (`FR-EX-015`, `FR-ELG-010`), nghiệp vụ xác nhận danh sách dự thi được hợp nhất hoàn toàn vào bước **Chủ nhiệm phê duyệt Biên bản xét duyệt tư cách dự thi (`Academic.Eligibility.Approve`)**.
- **Phương án an toàn không phá vỡ hệ thống hiện hữu:** Giữ nguyên hằng số `Examination.Candidates.Confirm` trong `PermissionCatalog` để không làm gãy dữ liệu `[Identity].[RolePermissions]` đã lưu và các Unit Test của Slice 1; cập nhật mô tả hiển thị của quyền này thành *"(Đã hợp nhất vào Phê duyệt biên bản tư cách dự thi)"* và dùng `Academic.Eligibility.Approve` cho toàn bộ luồng phê duyệt của Slice 3D.

---

## 8. Migration Strategy

### 8.1 Chuỗi Migration tuần tự, không phá hủy trên `AcademicDbContext`

Toàn bộ 5 migrations đã áp dụng của Slice 0–3 được giữ nguyên tuyệt đối. Bổ sung tuần tự 3 hoặc 4 migrations cộng thêm (additive-only) trên `AcademicDbContext` tương ứng với từng Vertical Slice:

1. **Slice 3A Migration (`AddTeachingScheduleAndChangeHistory` trên `AcademicDbContext`):**
   - Tạo mới các bảng `[Academic].[TeachingSchedules]`, `[Academic].[ScheduledLessons]`, `[Academic].[ScheduledLessonLecturers]`, `[Academic].[ScheduleChangeHistories]` cùng đầy đủ Indexes.
   - Không có bất kỳ lệnh `ALTER TABLE` hay `DROP` nào lên 7 bảng `[Academic]` hiện có của Slice 3.
2. **Slice 3B Migration (`AddActualLessonsAndElectronicClassJournals` trên `AcademicDbContext`):**
   - Tạo mới các bảng `[Academic].[ActualLessons]`, `[Academic].[ElectronicClassJournals]`, `[Academic].[ClassJournalVersionSnapshots]`, `[Academic].[ClassJournalConfirmationEvents]`, `[Academic].[AttendanceRecords]`.
3. **Slice 3C Migration (`AddStudentCourseAttendanceSummaries` trên `AcademicDbContext`):**
   - Tạo mới bảng `[Academic].[StudentCourseAttendanceSummaries]` và đồng bộ khởi tạo dữ liệu tổng hợp từ các sổ đầu bài đã xác nhận (nếu có).
4. **Slice 3D Migration (`AddExamEligibilityReviewsAndImmutableSnapshots` trên `AcademicDbContext`):**
   - Tạo mới các bảng `[Academic].[ExamEligibilityApprovalRecords]`, `[Academic].[ExamEligibilityAssessments]`, `[Academic].[ExamEligibilityWorkflowHistories]`, `[Academic].[ApprovalSnapshots]`, `[Academic].[ApprovalSnapshotStudentItems]`.

### 8.2 Cập nhật Cấu hình Nghiệp vụ & Seed Dữ liệu Mẫu (`Development-Only`)

1. **`[Audit].[BusinessConfigurations]` (Idempotent trên mọi môi trường):**
   - Bổ sung cấu hình `Teaching.PeriodDefinitions` (số tiết tối đa trong ngày, mặc định `1..12` hoặc `1..16`, cấu hình được).
   - Bổ sung cấu hình `ClassJournal.PeriodVariancePolicy` (yêu cầu giải trình khi số tiết thực tế vượt số tiết lịch dự kiến).
   - Bổ sung cấu hình `Eligibility.AttendanceRule` (`maxAllowedAbsenceRate = 0.20`, `includeExcusedAbsences = true`) và `Eligibility.DefaultRules` (`minComponentScoreBp = 5.0`, `additionalConditions = []`).
2. **`[Identity].[Permissions]` & `[Identity].[RolePermissions]`:**
   - `IdentityCatalogAndDemoSeeder` tự động chèn các mã quyền mới và gán quyền mặc định cho các vai trò mà không làm ảnh hưởng tài khoản đang hoạt động.
3. **`AcademicDemoSeeder` (Chỉ chạy khi `Environment == Development`):**
   - Mở rộng seeder theo từng slice một cách idempotent (kiểm tra `if (!await academicDb.TeachingSchedules.AnyAsync())`), tạo lịch mẫu tuần/học kỳ cho `HP-ATPM-261-B1` (`PLATOON`, `45` tiết kế hoạch) và `HP-TACN-261-N1` (`CUSTOM`, `30` tiết kế hoạch), các buổi sổ đầu bài đã xác nhận/chưa xác nhận, hồ sơ chuyên cần (có học viên vắng đúng `9/45 = 20%` và học viên vắng `10/45 = 22,22%` để kiểm chứng biên `20%`), và biên bản xét tư cách mẫu.
   - Môi trường `Production` giữ nguyên **0 bản ghi demo**.

---

## 9. Implementation Plan (Slices 3A, 3B, 3C, 3D)

### 9.1 Slice 3A – Quản lý Thời khóa biểu & Lịch giảng dạy (*Teaching Schedule*)

- **Database changes:**
  - Migration `AddTeachingScheduleAndChangeHistory` tạo 4 bảng: `TeachingSchedules`, `ScheduledLessons`, `ScheduledLessonLecturers`, `ScheduleChangeHistories`.
- **Domain changes:**
  - Thêm `TeachingSchedule`, `ScheduledLesson`, `ScheduledLessonLecturer`, `ScheduleChangeHistory` và các Enum `TeachingScheduleStatus`, `ScheduledLessonKind`, `ScheduledLessonStatus`, `ScheduleChangeType`.
  - Cài đặt logic miền kiểm tra giao khung tiết `[StartPeriod, EndPeriod]`, bất biến `1 Main + N Supporting` và tính toán tiến độ tiết kế hoạch.
- **Application use cases (`Features/Academic/TeachingSchedule/`):**
  - Queries: `GetTeachingScheduleCalendarQuery` (xem theo tuần / tháng / học kỳ, lọc theo Khoa, Lớp, Giảng viên, Học phần theo Data Scope), `GetCourseTeachingProgressQuery` (số tiết kế hoạch / thực tế / còn thiếu theo `FR-TT-006..007`), `GetScheduleChangeHistoriesQuery`, `CheckScheduleConflictsQuery`.
  - Commands (`ITransactionalCommand`): `EnsureTeachingScheduleCommand`, `CreateScheduledLessonCommand`, `RescheduleOrUpdateLessonCommand` (đổi ngày/tiết, đổi phòng, đổi giảng viên), `CancelScheduledLessonCommand` (nghỉ/hủy buổi), `CreateMakeUpOrSubstituteLessonCommand` (lịch học bù/dạy thay liên kết buổi gốc), `PublishTeachingScheduleCommand`.
- **API / UI changes (`QuanLyThi_ASET.Web`):**
  - Trang mới `/hoc-thuat/thoi-khoa-bieu` (`TeachingScheduleManagement.razor`): chế độ xem Lịch Tuần / Tháng / Học kỳ, thẻ tiến độ số tiết theo Học phần, hộp thoại xếp lịch có cảnh báo xung đột trực tiếp, hộp thoại báo nghỉ/xếp lịch bù/dạy thay và ngăn xem Lịch sử biến động lịch + danh sách học viên ảnh hưởng.
  - Đăng ký mục menu `"Thời khóa biểu & Tiến độ tiết"` vào `NavigationCatalog`.
- **Authorization & Validation:**
  - Quyền `Academic.Schedule.View` và `Academic.Schedule.Manage`; kiểm tra Data Scope cho cả 8 vai trò nghiệp vụ (chặn `ADMIN` kỹ thuật và `COI_THI`).
  - `FluentValidation`: `StartPeriod >= 1`, `EndPeriod >= StartPeriod`, `LessonDate` nằm trong khung `Semester` (hoặc có lý do điều chỉnh học bù), bắt buộc `Reason` cho mọi thao tác sửa/đổi phòng/đổi GV/hủy, bắt buộc `AssignmentOverrideReason` khi phân công GV ngoài danh sách `CourseOfferingLecturers`, chặn lưu khi trùng lịch GV / Lớp & Roster liên lớp / Phòng.
- **Unit tests:**
  - Kiểm tra thuật toán giao đoạn tiết học (chạm biên, lồng nhau, tách rời, bỏ qua buổi `Cancelled`).
  - Kiểm tra bắt buộc lý do khi đổi lịch/hủy lịch/phân công GV ngoài danh sách học phần.
  - Kiểm tra công thức tổng hợp tiết kế hoạch / còn thiếu khi có buổi hủy và buổi học bù.
- **Integration tests (SQL Server thực tế):**
  - Tạo lịch cho lớp `PLATOON` và lớp `CUSTOM`; chứng minh hệ thống phát hiện trùng lịch Giảng viên, trùng Phòng và **trùng Học viên xuyên lớp `PLATOON` ↔ `CUSTOM`**.
  - Đổi phòng, đổi giảng viên, hủy buổi và tạo buổi học bù → xác minh `ScheduleChangeHistories` lưu đầy đủ JSON before/after + đúng snapshot học viên của `CourseOffering` tại thời điểm đổi + `AuditLogs`.
  - Kiểm thử phân quyền & Data Scope cho `QLĐT`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN`, `HOC_VIEN`, `ADMIN`.

---

### 9.2 Slice 3B – Sổ đầu bài điện tử (*Electronic Class Journal*)

- **Database changes:**
  - Migration `AddActualLessonsAndElectronicClassJournals` tạo 5 bảng: `ActualLessons`, `ElectronicClassJournals`, `ClassJournalVersionSnapshots`, `ClassJournalConfirmationEvents`, `AttendanceRecords`.
- **Domain changes:**
  - Thêm `ActualLesson`, `ElectronicClassJournal`, `ClassJournalVersionSnapshot`, `ClassJournalConfirmationEvent`, `AttendanceRecord` và các Enum trạng thái.
  - Cài đặt máy trạng thái `Draft -> LecturerConfirmed -> ClassManagerVerified` và nhánh `Reopened -> LecturerConfirmed (Version + 1)`; khóa cứng mọi thay đổi trực tiếp trên bản ghi đã xác nhận (`JOURNAL_CONFIRMED_IMMUTABLE`).
  - Cài đặt bộ đối chiếu sai khác giữa `ActualLesson` và `ScheduledLesson` (`FR-LOG-009`) và kiểm tra giải trình số tiết (`FR-LOG-010`).
- **Application use cases (`Features/Academic/ClassJournal/`):**
  - Queries: `GetClassJournalsPagedQuery`, `GetClassJournalDetailQuery` (kèm các phiên bản snapshot cũ và lịch sử xác nhận), `GetJournalMonitoringAlertsQuery` (4 loại cảnh báo `FR-LOG-007..010` cho `QLĐT`), `ExportClassJournalsReportQuery` (xuất Excel `.xlsx` và PDF in-memory theo `FR-LOG-013`).
  - Commands (`ITransactionalCommand`): `CreateClassJournalEntryCommand` (từ `ScheduledLesson` hoặc buổi phát sinh hợp lệ — không sinh `ScheduledLesson` giả), `UpdateDraftOrReopenedJournalCommand` (cập nhật nội dung + danh sách điểm danh `AttendanceRecords`), `ConfirmClassJournalByLecturerCommand`, `VerifyClassJournalByManagerCommand`, `ReopenClassJournalCommand` (bắt buộc quyền mở lại + lý do).
- **API / UI changes (`QuanLyThi_ASET.Web`):**
  - Trang mới `/hoc-thuat/so-dau-bai` (`ElectronicClassJournalManagement.razor`): danh sách buổi học & sổ đầu bài, bảng cảnh báo theo dõi cho `QLĐT` (thiếu sổ, chưa xác nhận, lệch lịch, vượt tiết), biểu mẫu lập sổ đầu bài & lưới điểm danh học viên nhanh (mặc định `Có mặt`, tích chọn `Vắng có lý do` / `Vắng không lý do` + số tiết vắng), nút Xác nhận Giảng viên, Xác nhận Quản lý lớp, Mở lại có lý do, xem đối chiếu các phiên bản Snapshot và xuất Excel/PDF.
- **Authorization & Validation:**
  - Quyền `Academic.Journal.View`, `Academic.Journal.WriteConfirm`, `Academic.Journal.VerifyClass`, `Academic.Journal.Reopen`.
  - Kiểm tra Giảng viên lập/xác nhận phải thuộc phân công của Học phần/buổi dạy; kiểm tra `PresentCount + AbsentCount == RosterCount`; kiểm tra tổng tiết `Attended + Excused + Unexcused == ActualPeriodCount`; bắt buộc giải trình khi `ActualPeriodCount` vượt ngưỡng hợp lý so với lịch dự kiến.
- **Unit tests:**
  - Kiểm tra bất biến quân số & số tiết trên `ElectronicClassJournal` và `AttendanceRecord`.
  - Kiểm tra phát hiện lệch ngày/tiết/phòng/giảng viên giữa `ActualLesson` và `ScheduledLesson`.
  - Kiểm tra chặn sửa trực tiếp sau khi `LecturerConfirmed` và bảo toàn `ClassJournalVersionSnapshot` `v1` khi mở lại lên `v2`.
- **Integration tests (SQL Server thực tế):**
  - Luồng đầy đủ: Xếp lịch dự kiến → Giảng viên lập sổ đầu bài (cả buổi theo lịch và buổi phát sinh không tự tạo lịch dự kiến giả) → Giảng viên xác nhận → chặn sửa trực tiếp → Mở lại có thẩm quyền & lý do → sửa điểm danh & xác nhận lại → chứng minh cả 2 phiên bản snapshot `v1`, `v2` cùng tồn tại nguyên vẹn trong SQL Server.
  - Kiểm chứng 4 truy vấn cảnh báo giám sát của `QLĐT` (`FR-LOG-007..010`) và xuất luồng byte Excel/PDF không rỗng.

---

### 9.3 Slice 3C – Quản lý Chuyên cần (*Attendance Management*)

- **Database changes:**
  - Migration `AddStudentCourseAttendanceSummaries` tạo bảng `[Academic].[StudentCourseAttendanceSummaries]` kèm unique index `(CourseOfferingId, StudentId)`.
- **Domain changes:**
  - Thêm thực thể `StudentCourseAttendanceSummary` và sử dụng dịch vụ miền tập trung `AttendanceEligibilityEvaluator`:
    - Tổng hợp chính xác số buổi/tiết tham gia, số buổi/tiết vắng có lý do, số buổi/tiết vắng không lý do từ các buổi học thực tế của đúng `CourseOfferingId`.
    - Áp dụng đúng bất đẳng thức tỷ lệ `AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 0.20m` (`FR-ATT-007`, `DEC-ADR-017`: `<= 20%` → đạt điều kiện chuyên cần; `> 20%` → mất điều kiện chuyên cần; `TotalPlannedPeriods <= 0` → chưa xác định / chờ bổ sung dữ liệu).
- **Application use cases (`Features/Academic/Attendance/`):**
  - Đồng bộ tự động `StudentCourseAttendanceSummary` bên trong transaction khi xác nhận / xác nhận lại `ElectronicClassJournal` (**không cung cấp bất kỳ Command nhập/sửa tay tổng chuyên cần độc lập nào** theo `FR-ATT-002`).
  - Queries: `GetCourseAttendanceRosterQuery` (bảng chuyên cần học phần), `GetStudentCourseAttendanceDetailQuery` (lịch sử chi tiết từng buổi có mặt/vắng của 1 học viên trong học phần), `GetAttendanceStatisticsPagedQuery` (thống kê theo lớp `PLATOON`/`CUSTOM`, trung đội, khoa, toàn trường theo Data Scope – `FR-ATT-004`), `GetAbnormalAttendanceAlertsQuery` (`FR-ATT-005`), `ExportAttendanceReportQuery` (Excel/PDF).
- **API / UI changes (`QuanLyThi_ASET.Web`):**
  - Trang mới `/hoc-thuat/chuyen-can` (`AttendanceManagement.razor`): thẻ KPI cảnh báo chuyên cần, bộ lọc theo Năm học / Học kỳ / Khoa / Lớp (`PLATOON` & `CUSTOM`) / Học phần / Trạng thái vượt ngưỡng, bảng tổng hợp tổng tiết kế hoạch – số tiết có mặt / vắng có lý do / vắng không lý do / tổng tiết vắng / tỷ lệ vắng (`%`), huy hiệu cảnh báo mốc `> 20%`, hộp thoại xem chi tiết nhật ký từng buổi học nguồn từ Sổ đầu bài.
- **Authorization & Validation:**
  - Quyền `Academic.Attendance.View` kết hợp chặt với Data Scope: `HOC_VIEN` chỉ xem được đúng bản ghi chuyên cần của chính mình; `CHU_NHIEM` xem theo lớp được giao; `GIANG_VIEN` xem theo học phần giảng dạy; `KHOA` xem theo khoa; `PQLHV`/`QLĐT`/`BGĐ` xem toàn trường.
- **Unit tests:**
  - Kiểm thử biên ranh giới tỷ lệ chuyên cần `20%` (ví dụ học phần `45` tiết: `0`, `8`, **`9` [`20,00%` -> Đạt]**, **`10` [`22,22%` -> Không đạt]**; học phần `30` tiết: **`6` [`20,00%` -> Đạt]**, **`7` [`23,33%` -> Không đạt]**), trường hợp thiếu/`0` tiết kế hoạch (không bao giờ đánh Đạt), cô lập `CourseOfferingId` và cấu hình vắng có lý do/không lý do.
- **Integration tests (SQL Server thực tế):**
  - Lập nhiều buổi Sổ đầu bài trên SQL Server → xác nhận → kiểm chứng `StudentCourseAttendanceSummaries` tự động khớp từng tiết; mở lại 1 buổi Sổ đầu bài để sửa từ vắng không lý do sang có mặt → xác nhận lại → kiểm chứng tổng chuyên cần cập nhật chính xác; kiểm chứng phân quyền đọc của `HOC_VIEN` không thể truy cập chuyên cần của bạn cùng lớp.

---

### 9.4 Slice 3D – Xét duyệt Tư cách dự thi & Biên bản Snapshot (*Exam Eligibility Approval*)

- **Database changes:**
  - Migration `AddExamEligibilityReviewsAndImmutableSnapshots` tạo 5 bảng: `ExamEligibilityApprovalRecords`, `ExamEligibilityAssessments`, `ExamEligibilityWorkflowHistories`, `ApprovalSnapshots`, `ApprovalSnapshotStudentItems`.
- **Domain changes:**
  - Thêm `ExamEligibilityApprovalRecord`, `ExamEligibilityAssessment`, `ExamEligibilityWorkflowHistory`, `ApprovalSnapshot`, `ApprovalSnapshotStudentItem` và `ExamEligibilityEvaluator` (Domain Service thuần túy đánh giá 3 trạng thái `Eligible | Ineligible | NeedsData` không có bypass thủ công).
- **Application use cases (`Features/Academic/Eligibility/`):**
  - Abstractions: `IComponentGradeReadProvider` (đọc `BP` đã xác nhận từ mô-đun Điểm) và `IEligibilityApprovedCandidateProvider` (cung cấp danh sách thí sinh `Eligible` từ `ApprovalSnapshot` cho Slice 5).
  - Queries: `GetEligibilityReviewsPagedQuery`, `GetEligibilityReviewDetailQuery`, `GetApprovalSnapshotDetailQuery`, `ExportEligibilityApprovalRecordQuery` (xuất Biên bản PDF và Excel theo `FR-ELG-007`).
  - Commands (`ITransactionalCommand`):
    - `CreateOrRefreshEligibilityReviewCommand`: Tổng hợp dữ liệu nguồn mới nhất vào bản `Draft` (hoặc `Returned`).
    - `UpdateAssessmentReviewerNoteCommand`: Ghi chú đối chiếu trường hợp đặc biệt (chỉ ghi chú văn bản, tuyệt đối không cho phép đổi kết quả phân loại trái điều kiện).
    - `SubmitEligibilityReviewToHomeroomCommand`: Chuyển `Draft / Returned -> PendingApproval`.
    - `ReturnEligibilityReviewByHomeroomCommand`: Chủ nhiệm trả lại kèm lý do bắt buộc (`PendingApproval -> Returned`).
    - `ApproveEligibilityReviewByHomeroomCommand`: Kiểm tra `HomeroomAssignment` đang hiệu lực tại thời điểm duyệt + Data Scope lớp → chuyển `Approved` + đóng băng `ApprovalSnapshot` & `ApprovalSnapshotStudentItems` + ghi `AuditLog` + đẩy thông báo `OutboxMessage` cho `QLĐT`.
    - `CreateReevaluationVersionCommand`: Tạo phiên bản `VersionNumber + 1` liên kết `PreviousApprovalRecordId` kèm lý do bắt buộc khi cần xét lại sau phê duyệt (`FR-ELG-009`).
- **API / UI changes (`QuanLyThi_ASET.Web`):**
  - Trang mới `/hoc-thuat/xet-tu-cach-du-thi` (`ExamEligibilityManagement.razor`): danh sách đợt xét tư cách theo Học phần & Phiên bản, màn hình chi tiết Biên bản hiển thị đầy đủ thông tin Học viện/Khoa/Lớp/Học phần/Học kỳ/Năm học, 3 tab phân loại (`Đủ điều kiện`, `Chưa đủ điều kiện kèm lý do`, `Chờ bổ sung dữ liệu`), khu vực phê duyệt/trả lại dành riêng cho Chủ nhiệm lớp được phân công, chế độ xem Snapshot bất biến kèm mã kiểm chứng toàn vẹn, nút Tạo phiên bản xét lại và nút Xuất PDF / Xuất Excel.
- **Authorization & Validation:**
  - Quyền `Academic.Eligibility.View`, `Academic.Eligibility.Manage` (`QLĐT`), `Academic.Eligibility.Approve` (`CHU_NHIEM`).
  - Kiểm tra cứng ở tầng Server (`FR-ELG-006`): Chủ nhiệm lớp `B1-D48` duyệt biên bản của `B2-D48` (hoặc Chủ nhiệm đã hết hạn phân công `EndAt != null`) phải bị chặn `ForbiddenAccessException`!
- **Unit tests:**
  - Kiểm thử toàn bộ bảng chân trị phân loại `Eligible / Ineligible / NeedsData`:
    - Thiếu `BP` hoặc `BP` chưa xác nhận nhưng tỷ lệ vắng `<= 20%` → `NeedsData` (không đánh `Ineligible` – `FR-ELG-003`).
    - Thiếu hoặc `TotalPlannedPeriods == 0` → `NeedsData` (không âm thầm coi là `Eligible`).
    - Vắng `10/45` tiết (`22,22% > 20%`) → `Ineligible`.
    - Vắng `9/45` tiết (`20,00% <= 20%`) + `BP = 5,0` (đã xác nhận) + `Studying` → `Eligible`.
    - `BP = 4,5` (đã xác nhận) → `Ineligible`.
    - Học viên `OnLeave` / `DroppedOut` → `Ineligible`.
  - Kiểm thử tính bất biến của `ApprovalSnapshot` (lưu đủ `TotalPlannedPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `Classification`, `AssessedAt`) và quy tắc liên kết `PreviousApprovalRecordId` khi tạo `Version 2`.
- **Integration tests (SQL Server thực tế):**
  - Kịch bản E2E hoàn chỉnh trên SQL Server:
    1. Lập biên bản `v1` → gửi Chủ nhiệm → Chủ nhiệm lớp khác duyệt bị chặn `403` → Chủ nhiệm đúng lớp trả lại có lý do → cập nhật bổ sung dữ liệu → gửi lại → Chủ nhiệm đúng lớp phê duyệt thành công → sinh `ApprovalSnapshot` `v1`.
    2. **Chứng minh tính bất biến của Snapshot (`FR-ELG-008`, `FR-ELG-009`):** Sau khi `v1` đã `Approved`, mở lại Sổ đầu bài sửa số tiết vắng của học viên vượt `20%` tổng tiết kế hoạch (hoặc đổi định mức tiết kế hoạch / trạng thái học viên sang `OnLeave`) → truy vấn lại biên bản `v1` và `ApprovalSnapshot` `v1` → chứng minh dữ liệu và danh sách trong `v1` **không hề thay đổi một byte nào**!
    3. Khởi tạo biên bản xét lại `v2` liên kết `v1` → đánh giá lại phản ánh học viên mới bị `Ineligible` → Chủ nhiệm phê duyệt `v2` → `IEligibilityApprovedCandidateProvider` trả về danh sách `Eligible` mới nhất từ `v2`, đồng thời `v1` vẫn được lưu giữ nguyên vẹn trong lịch sử!

---

## 10. Risks, Contradictions and Open Questions

### 10.1 Trạng thái Xử lý các điểm Mâu thuẫn & Đề xuất Phương án Tốt nhất chờ Phê duyệt cuối (`PROP-1.3`, `PROP-1.4`)

| Mã | Nội dung đối chiếu | Trạng thái | Phương án Kỹ thuật Tốt nhất đề xuất (Recommended Best Option) |
|---|---|---|---|
| **CONF-01** | Dòng loại trừ cũ *"Thời khóa biểu/lịch học"* trong `07_MASTER_PROMPT.md` & `SOURCE_REQUIREMENTS.md` Mục 1 | **Đã giải quyết (User đã cập nhật docs)** | `07_MASTER_PROMPT.md` và `SOURCE_REQUIREMENTS.md` Mục 1 đã được đồng bộ với `v1.5`. *(Ghi chú nhỏ: Mục 18 dòng 634 và bảng 20.1 dòng 683 ở cuối `SOURCE_REQUIREMENTS.md` là lịch sử khảo sát cũ, đã được ghi đè chính thức bởi phần Bổ sung ngày 17/12/2026 ở dòng 743–775)*. |
| **CONF-02** | Thẩm quyền phê duyệt Biên bản xét tư cách dự thi & mã quyền cũ `Examination.Candidates.Confirm` từ Slice 1 | **Đã chốt nghiệp vụ (Chủ nhiệm lớp phê duyệt cuối cùng)** | **Đề xuất kỹ thuật (`PROP-1.2`):** Giữ nguyên hằng số `Examination.Candidates.Confirm` trong DB `[Identity].[Permissions]` với nhãn *"(Ngừng dùng – Đã hợp nhất vào Phê duyệt biên bản tư cách)"* để không phá vỡ dữ liệu/test Slice 1; bổ sung và sử dụng quyền chuyên biệt `Academic.Eligibility.Approve` cho `CHU_NHIEM` ở Slice 3D; không xây dựng màn hình xác nhận roster dự thi độc lập ở Slice 5. |
| **CONF-03** | **Phụ thuộc điểm `BP` đã xác nhận giữa `Slice 3D` và `Slice 4`** khi kết hợp 2 quyết định đã chốt:<br>- Thứ tự: `Slice 3A → 3B → 3C → 3D → Slice 4` (`2.1`)<br>- Bắt buộc `NeedsDataCount == 0` mới cho Chủ nhiệm phê duyệt (`2.5`) | **Đề xuất Phương án Tốt nhất chờ Duyệt (`PROP-1.3`)** | **Phương án Kiến trúc Adapter 2 Giai đoạn qua `IComponentGradeReadProvider` (Zero Throwaway Code):**<br>1. `ExamEligibilityService` (Slice 3D) chỉ đọc điểm `BP` qua `IComponentGradeReadProvider` trả về `(decimal? RoundedBp, bool IsFacultyConfirmed)`. Luật miền giữ cố định 100%: thiếu hoặc chưa xác nhận `BP` → `NeedsData` → chặn phê duyệt (`NeedsDataCount > 0`).<br>2. **Ở Slice 3D (trước khi có bảng `[Grade]`):**<br>   - **Production:** `PreGradeModuleComponentGradeReadProvider` trả về `(null, false)` trung thực tuyệt đối (không bao giờ giả lập điểm ở Production).<br>   - **Unit & Integration Tests:** Bơm `TestComponentGradeReadProvider` kiểm thử đầy đủ 100% các ca `BP >= 5`, `BP < 5`, `BP == null`, chặn duyệt khi còn `NeedsData`, Chủ nhiệm duyệt khi `NeedsData == 0`, sinh `ApprovalSnapshot` bất biến và tạo `Version 2`.<br>   - **Development UI Demo (`IsDevelopment == true`):** Cung cấp dữ liệu `BP` demo chỉ đọc cho đúng 1 học phần mẫu `HP-ATPM-261-B1` (gắn nhãn rõ dữ liệu mẫu Development) để có thể demo trực tiếp luồng Chủ nhiệm `chunhiem_b1` phê duyệt & xuất PDF/Excel ngay ở Slice 3D, trong khi học phần mẫu thứ hai `HP-DTSO-261-B2` để trống `BP` để demo luồng chặn duyệt do `NeedsData`!<br>3. **Ngay khi lên Slice 4:** Chỉ cần trỏ DI của `IComponentGradeReadProvider` sang `GradeModuleComponentGradeReadProvider` đọc trực tiếp từ `[Grade].[GradeSheets]`/`[Grade].[GradeEntries]` — **không phải sửa bất kỳ dòng code nào của Slice 3D**. |
| **CONF-04** | Theo dõi số tiết kế hoạch, thực tế và còn thiếu (`FR-TT-006`, `FR-TT-007`) nhưng không lưu tín chỉ/số tiết chương trình trên `Subject` & `CourseOffering` (`SOURCE_REQUIREMENTS` 3.2) | **Đề xuất Phương án Tốt nhất chờ Duyệt (`PROP-1.4`)** | **Phương án Tách bạch Tiến độ Tiết ở Tầng Kế hoạch & Thực thi (`PROP-1.4`):**<br>1. Giữ nguyên 100% thực thể & bảng `Subject`, `CourseOffering` của Slice 3 (không thêm cột tín chỉ/số tiết).<br>2. Đặt trường tùy chọn `TargetPlannedPeriods` (`int?`) trên `TeachingSchedule` và tính tự động:<br>   - `ScheduledPlannedPeriods` = tổng `PeriodCount` các `ScheduledLesson` hiệu lực (`Status != Cancelled && Status != RescheduledOut`).<br>   - `EffectivePlannedPeriods = TargetPlannedPeriods ?? ScheduledPlannedPeriods`.<br>   - `ConfirmedActualPeriods` = tổng `ActualPeriodCount` của các `ActualLesson` có Sổ đầu bài đã được Giảng viên xác nhận (`LecturerConfirmed` hoặc `ClassManagerVerified`) — tách riêng số tiết đang nháp (`Draft`/`Reopened`) để không cộng ảo.<br>   - `RemainingPeriods = Max(0, EffectivePlannedPeriods - ConfirmedActualPeriods)`. |

### 10.2 Bảng Phân biệt Yêu cầu Đã xác nhận vs. Giả định Kỹ thuật An toàn

| Hạng mục | Phân loại | Chi tiết |
|---|---|---|
| Tách riêng bản ghi Lịch dự kiến (`ScheduledLesson`) và Buổi học thực tế (`ActualLesson` / `ElectronicClassJournal`), không tự sinh lịch dự kiến giả | **Yêu cầu đã xác nhận** (`FR-TT-009`, `FR-TT-010`) | Hai bảng vật lý độc lập; khóa ngoại `ActualLesson.ScheduledLessonId` cho phép `NULL`. |
| Ngưỡng chuyên cần: tỷ lệ tiết vắng **`> 20%` tổng số tiết kế hoạch** của `CourseOffering` tương ứng (`AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 0.20m`) thì không đủ điều kiện dự thi; `<= 20%` (kể cả đúng `20%`) đạt tiêu chí chuyên cần; `TotalPlannedPeriods <= 0` chuyển sang `NeedsData` | **Yêu cầu đã xác nhận** (`FR-ATT-007`, `08_OPEN_DECISIONS` L32, `DEC-ADR-017`) | Cài đặt tập trung trong `AttendanceEligibilityEvaluator` bằng `decimal` chính xác, cô lập theo `CourseOfferingId`, lưu & đóng băng `TotalPlannedPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `EligibilityResult`, `AssessedAt`. |
| Thiếu dữ liệu nguồn hoặc dữ liệu chưa xác nhận phải xếp vào `Chờ bổ sung dữ liệu (NeedsData)` và **phải xử lý hết `NeedsData` (`NeedsDataCount == 0`)** trước khi Chủ nhiệm phê duyệt | **Yêu cầu đã xác nhận** (`FR-ELG-003`, Quyết định người dùng `2.5`) | Cài đặt phân loại 3 giá trị `Eligible | Ineligible | NeedsData` và khóa thao tác `Approve` khi `NeedsDataCount > 0`. |
| Chủ nhiệm lớp phê duyệt cuối cùng biên bản xét tư cách trong phạm vi lớp (`PLATOON` hoặc `CUSTOM`) được phân công; lưu `ApprovalSnapshot` bất biến; xét lại tạo phiên bản mới | **Yêu cầu đã xác nhận** (`FR-ELG-004..011`, Quyết định người dùng `1.2`, `2.4`) | Kiểm tra `DataScope` + `HomeroomAssignment` hiệu lực tại thời điểm duyệt; bảng `ApprovalSnapshots` chỉ cho phép ghi 1 lần (`Write-Once`). |
| Đặt các bảng của Slice `3A–3D` trong schema `[Academic]` (`AcademicDbContext`) thay vì mở thêm schema thứ 8–9 | **Giả định kỹ thuật** (bám sát `05_TECHNICAL_ARCHITECTURE.md` Mục 4 & `DEC-ADR-009`) | Bảo toàn cấu trúc 7 Bounded Schemas / 7 DbContexts và các bài test hạ tầng Slice 0, đồng thời cho phép khóa ngoại trực tiếp tới `[Academic].[CourseOfferings]`. |
| Dùng thư viện tạo PDF/Excel thuần .NET trên `MemoryStream` (không lưu file xuống đĩa, không tạo biểu mẫu có con dấu/chữ ký pháp quy) | **Giả định kỹ thuật** (`08_OPEN_DECISIONS` L38–39, `DEC-ADR-015`) | `ClosedXML` cho `.xlsx` và bộ kết xuất PDF in-memory gọn nhẹ tương thích `.NET 8` theo mẫu bảng cơ bản, không thêm `IFileStorageService`. |

### 10.3 Nhật ký Phản hồi đã Chốt của Người dùng cho toàn bộ 6 Câu hỏi Mở (`OQ-01..OQ-06`)

Toàn bộ 6 câu hỏi mở ở vòng rà soát 1 đã được người dùng xác nhận ngày `17/12/2026`:

| Mã | Chủ đề | Quyết định đã được Người dùng chốt |
|---|---|---|
| **`OQ-01` (`2.1`)** | Thứ tự triển khai các Slice | Giữ đúng thứ tự: **`Slice 3A → Slice 3B → Slice 3C → Slice 3D → Slice 4`**. |
| **`OQ-02` (`2.2`)** | Phân quyền mặc định Slice 3A & 3B | - Lập & điều chỉnh lịch (`Academic.Schedule.Manage`): **thuộc `QLĐT`**. <br>- Kiểm tra/xác nhận sổ đầu bài cấp lớp (`Academic.Journal.VerifyClass`): **`CHU_NHIEM` và `QLĐT`** (cấu hình qua Permission).<br>- Mở lại sổ đầu bài đã xác nhận (`Academic.Journal.Reopen`): **chỉ `QLĐT`**. |
| **`OQ-03` (`2.3`)** | Ngưỡng số tiết thực tế hợp lý (`FR-LOG-010`) | Giữ nguyên cấu hình trong `BusinessConfigurations`: bắt buộc nhập giải trình (`PeriodVarianceExplanation`) khi `ActualPeriodCount > ScheduledLesson.PeriodCount` (hoặc buổi phát sinh `> 6` tiết) và phát cảnh báo để `QLĐT` theo dõi. |
| **`OQ-04` (`2.4`)** | Phê duyệt biên bản cho học phần mở theo lớp `CUSTOM` | Lớp `CUSTOM` phải được `PQLHV` phân công một Cán bộ Chủ nhiệm đang hiệu lực trong `HomeroomAssignments` để Chủ nhiệm đó phê duyệt biên bản theo đúng `FR-ELG-006`. |
| **`OQ-05` (`2.5`)** | Xử lý trường hợp `Chờ bổ sung dữ liệu (NeedsData)` khi duyệt biên bản | **Bắt buộc xử lý hết (`NeedsDataCount == 0`)** trước khi Chủ nhiệm lớp được phép phê duyệt chốt biên bản. |
| **`OQ-06` (`2.6`)** | Quản lý Phòng học ở Slice 3A | Lưu trực tiếp `RoomOrLocationName` + khóa chuẩn hóa `NormalizedLocationKey` trên `ScheduledLesson` để kiểm tra trùng phòng ở Slice 3A, không tạo danh mục Phòng học mới ngoài SRS. |
