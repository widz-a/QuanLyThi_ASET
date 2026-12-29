# QuanLyThi_ASET – Nhật ký Quyết định Kiến trúc & Nghiệp vụ (DECISIONS)

**Tên project:** `QuanLyThi_ASET`  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh  
- **Cập nhật gần nhất:** 29/12/2026 (Chốt quy tắc nghiệp vụ Slice 3D & Slice 4 – `DEC-ADR-019`)

> Mọi quyết định tuân thủ cấu trúc quy định tại `docs/08_OPEN_DECISIONS.md` Mục 3. Tuyệt đối không coi các mục ở Phần 2 (Đang chờ xác nhận) là yêu cầu nghiệp vụ đã chốt.

---

## Phần 1. Quyết định Kiến trúc & Kỹ thuật đã được phê duyệt (Technical Design Review – 17/12/2026)

### DEC-ADR-008 – Tác vụ nền bền vững trên SQL Server (Transactional Outbox & BackgroundJobs)
- **ID:** `DEC-ADR-008` (hoàn thiện `ADR-008`)
- **Ngày:** 17/12/2026
- **Bối cảnh:** Hệ thống cấm sử dụng Hangfire/Redis nhưng yêu cầu không làm mất thông báo quan trọng, email hoặc nhắc hạn khi Kestrel/IIS khởi động lại.
- **Quyết định:** Lưu bền vững `[Notification].[OutboxMessages]` và `[Notification].[BackgroundJobs]` trong SQL Server; xử lý qua `DurableWorkHostedService` (`BackgroundService`) dùng khóa đọc `WITH (UPDLOCK, READPAST, ROWLOCK)`, có retry cấp số nhân giới hạn (`MaxAttempts = 5`) và theo dõi nhịp hoạt động (`IBackgroundWorkerHeartbeat`).
- **Tác động:** Schema `Notification`, `NotificationDbContext`, màn hình `/he-thong/trang-thai`, Health Checks và Integration Tests.
- **Người xác nhận:** Người dùng (Phê duyệt Technical Design Review ngày 17/12/2026).

### DEC-ADR-009 – Phân hoạch 7 SQL Schemas, Vị trí `Classes` và Giao dịch Liên DbContext
- **ID:** `DEC-ADR-009`
- **Ngày:** 17/12/2026
- **Bối cảnh:** 7 `DbContext` cùng chia sẻ 1 CSDL SQL Server; cần đảm bảo commit nguyên tử giữa dữ liệu nghiệp vụ, `AuditLogs` và `OutboxMessages` mà không phát sinh MSDTC, đồng thời tránh phụ thuộc vòng giữa `Personnel` và `Academic`.
- **Quyết định:**
  1. Mỗi `DbContext` quản lý một SQL Schema độc lập (`Identity`, `Personnel`, `Academic`, `Examination`, `Grade`, `Notification`, `Audit`) với bảng `[<Schema>].[__EFMigrationsHistory]` riêng.
  2. Đặt `Classes` và `ClassMemberships` trong schema `Personnel` (cùng `Students` và `HomeroomAssignments`); đặt `BusinessConfigurations` trong schema `Audit`.
  3. Sử dụng `SharedSqlConnectionHolder` + `SharedConnectionTransactionCoordinator` chia sẻ một `SqlConnection` và `SqlTransaction` duy nhất trong mỗi scope xử lý Command (`ITransactionalCommand`).
  4. Cấm `Cascade Delete` mặc định (`DeleteBehavior.Restrict`).
- **Tác động:** Toàn bộ 7 `DbContext`, EF Core Migrations, `TransactionBehavior`, Integration Tests.
- **Người xác nhận:** Người dùng (Phê duyệt Technical Design Review ngày 17/12/2026).

### DEC-ADR-010 – Hash mật khẩu BCrypt, Kiểm soát RBAC + Data Scope và Cô lập Scope trên Blazor Server
- **ID:** `DEC-ADR-010`
- **Ngày:** 17/12/2026
- **Bối cảnh:** `PasswordHasher<T>` mặc định của ASP.NET Core Identity dùng PBKDF2 (không khớp yêu cầu BCrypt/Argon2id ở SRS Mục 5.2), và SignalR circuit dài hạn của Blazor Interactive Server cần cô lập `DbContext` cũng như kiểm tra quyền tại tầng Server.
- **Quyết định:**
  1. Cài đặt `BcryptPasswordHasher<TUser>` (BCrypt enhanced, work factor `12`).
  2. Kiểm tra quyền qua `AuthorizationBehavior` (`[RequirePermission]`) kết hợp `IDataScopeService` ở tầng Application.
  3. Mọi lời gọi từ Blazor UI đi qua `IAppDispatcher` tạo `AsyncServiceScope` riêng biệt cho từng thao tác.
- **Tác động:** `Infrastructure/Security`, `Application/Behaviors`, `Web/Services`, Unit Tests.
- **Người xác nhận:** Người dùng (Phê duyệt Technical Design Review ngày 17/12/2026).

### DEC-ADR-011..015 – Chuẩn hóa Snapshot, Điểm `decimal(4,2)`, Múi giờ `Asia/Ho_Chi_Minh`, Audit Log và Xuất Excel/PDF In-Memory
- **ID:** `DEC-ADR-011` đến `DEC-ADR-015`
- **Ngày:** 17/12/2026
- **Bối cảnh:** Đảm bảo không sai số dấu phẩy động, không lệch múi giờ server, không lộ mật khẩu/thông tin nhạy cảm vào Audit Log và không lưu file xuống ổ đĩa.
- **Quyết định:**
  - Dùng `decimal(4,2)` và công thức làm tròn bậc `0,5` trong `GradeCalculator` (`Round(score * 2m, 0, AwayFromZero) / 2m`), làm tròn `BP` trước khi tính `HP`.
  - Dùng `VietnamBusinessClock` neo vào `Asia/Ho_Chi_Minh` (`UTC+7`), định dạng UI `vi-VN` (`dd/MM/yyyy`, `HH:mm`, dấu phẩy thập phân).
  - `AuditService` tự động che (`[REDACTED]`) các trường mật khẩu/secret/token; tách biệt hoàn toàn với `Serilog` (Console + Rolling File).
  - Xuất/nhập Excel điểm và báo cáo xử lý trực tiếp trên `MemoryStream` (`ClosedXML`), không tạo dịch vụ lưu trữ file.
- **Tác động:** `Domain/Grade`, `Domain/Common`, `Infrastructure/Time`, `Infrastructure/Persistence/Audit`, `Web/Program.cs`.
- **Người xác nhận:** Người dùng (Phê duyệt Technical Design Review ngày 17/12/2026).

### DEC-ADR-016 – Kiến trúc Thời khóa biểu (3A), Sổ đầu bài điện tử (3B), Chuyên cần (3C) và Biên bản Tư cách dự thi Snapshot bất biến (3D)
- **ID:** `DEC-ADR-016`
- **Ngày:** 17/12/2026
- **Bối cảnh:** Mở rộng phạm vi hệ thống theo Documentation Pack `v1.5` (`Slice 3A -> 3B -> 3C -> 3D` trước `Slice 4`), yêu cầu phân tách tuyệt đối Lịch học dự kiến với Buổi học thực tế, kiểm soát mở lại sổ đầu bài theo phiên bản, áp dụng tiêu chí chuyên cần trên từng Học phần *(được cập nhật lên quy tắc tỷ lệ `> 20%` tổng số tiết kế hoạch tại `DEC-ADR-017`)* và đóng băng biên bản tư cách dự thi do Chủ nhiệm lớp phê duyệt cuối cùng.
- **Quyết định:**
  1. **Schema & Tính không phá hủy:** Đặt toàn bộ bảng mới của `Slice 3A–3D` trong schema `[Academic]` (`AcademicDbContext`), bảo toàn kiến trúc 7 Bounded Schemas / 7 DbContexts; giữ nguyên 100% thực thể `Subject` và `CourseOffering` của Slice 3 (không thêm cột tín chỉ/số tiết vào danh mục môn/học phần); quản lý số tiết kế hoạch – thực tế – còn thiếu tại `TeachingSchedule`, `ScheduledLesson` và `ActualLesson` (`PROP-1.4`).
  2. **Lộ trình & Tách phụ thuộc Điểm `BP` (`OQ-01`, `PROP-1.3`):** Giữ thứ tự `Slice 3A -> 3B -> 3C -> 3D -> Slice 4`; Slice 3D đọc `BP` qua `IComponentGradeReadProvider` (Production chưa có điểm trả `(null, false)` -> `NeedsData`; Development hỗ trợ dữ liệu mẫu chỉ đọc cho `HP-ATPM-261-B1` để nghiệm thu UI; Slice 4 nối trực tiếp dữ liệu từ `[Grade]`).
  3. **Phân quyền mặc định (`OQ-02`, `PROP-1.2`):** Quyền lập/điều chỉnh lịch (`Academic.Schedule.Manage`) thuộc `QLĐT`; quyền xác nhận sổ đầu bài cấp lớp (`Academic.Journal.VerifyClass`) cấp mặc định cho `CHU_NHIEM` + `QLĐT`; quyền mở lại sổ đầu bài đã xác nhận (`Academic.Journal.Reopen`) chỉ cấp cho `QLĐT`; quyền phê duyệt biên bản tư cách (`Academic.Eligibility.Approve`) cấp cho `CHU_NHIEM` (giữ bản ghi `Examination.Candidates.Confirm` cũ ở trạng thái ngừng dùng để tương thích ngược dữ liệu Slice 1).
  4. **Quy tắc Phòng học, Số tiết & Phê duyệt Biên bản (`OQ-03..06`):** Lưu `RoomOrLocationName` + `NormalizedLocationKey` trên `ScheduledLesson` để kiểm tra trùng phòng ở Slice 3A; bắt buộc nhập giải trình khi `ActualPeriodCount > ScheduledLesson.PeriodCount` (hoặc buổi phát sinh `> 6` tiết); lớp `CUSTOM` phải có `HomeroomAssignment` hiệu lực để Chủ nhiệm phê duyệt biên bản; bắt buộc xử lý hết trường hợp `Chờ bổ sung dữ liệu` (`NeedsDataCount == 0`) trước khi Chủ nhiệm phê duyệt chốt `ApprovalSnapshot` bất biến.
- **Tác động:** `docs/09_TEACHING_MANAGEMENT_TECHNICAL_DESIGN.md`, `Domain/Identity`, `Domain/Academic`, `Application/Features/Academic`, `Infrastructure/Persistence/Academic`, `Web/Components/Pages/Academic`, Unit & Integration Tests của Slice `3A–3D`.
- **Người xác nhận:** Người dùng (Phê duyệt ngày 17/12/2026).

### DEC-ADR-017 – Thay thế Ngưỡng Chuyên cần Cố định bằng Quy tắc Tỷ lệ 20% Tổng số tiết Kế hoạch của Học phần
- **ID:** `DEC-ADR-017`
- **Ngày:** 18/12/2026
- **Bối cảnh:** Sau khi hoàn thành `Slice 3A` (Thời khóa biểu & Tiến độ số tiết kế hoạch theo từng `CourseOffering`), quy tắc chuyên cần cố định cũ đã ngừng áp dụng và được thay bằng quy tắc tỷ lệ phần trăm dựa trên tổng số tiết kế hoạch của từng Học phần (`CourseOffering`).
- **Quyết định:**
  1. **Công thức & Biên xét điều kiện chuyên cần (`FR-ATT-007`):**
     - `AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods` (sử dụng số học `decimal` chính xác, không dùng `float`/`double`).
     - `AttendanceRate <= 0.20m` (`<= 20%`, bao gồm biên đúng bằng `20%`): **Đạt điều kiện chuyên cần** (`EligibleByAttendance`).
     - `AttendanceRate > 0.20m` (`> 20%`): **Không đủ điều kiện dự thi theo tiêu chí chuyên cần** (`IneligibleByAttendance`).
  2. **Nguồn mẫu số & Cô lập theo Học phần:**
     - `TotalPlannedPeriods` lấy trực tiếp từ tổng số tiết kế hoạch hiệu lực (`EffectivePlannedPeriods`) của đúng `CourseOffering` đang xét (từ `TeachingSchedule.TargetPlannedPeriods` hoặc tổng `PeriodCount` các `ScheduledLesson` hiệu lực của `Slice 3A`).
     - `TotalAbsentPeriods` tổng hợp nghiêm ngặt từ các buổi học thực tế đã xác nhận và bản ghi điểm danh của **đúng `CourseOfferingId` đó**; chặn cứng ở tầng Domain nếu phát hiện bản ghi chuyên cần khác `CourseOfferingId`.
     - Cách xử lý tiết vắng có lý do (`Excused`) và không lý do (`Unexcused`) được giữ cấu hình hóa qua `AttendanceEligibilityPolicyOptions` / `[Audit].[BusinessConfigurations]` (`Eligibility.AttendanceRule`, mặc định `IncludeExcusedAbsences = true`, `MaxAllowedAbsenceRate = 0.20m`).
  3. **Xử lý an toàn khi thiếu hoặc bằng 0 số tiết kế hoạch:**
     - Khi `TotalPlannedPeriods <= 0` (hoặc `null`), hệ thống trả về trạng thái `UndeterminedMissingPlannedPeriods` (`IsEligible = false`, dẫn tới `NeedsData` trong xét tư cách dự thi), tuyệt đối không âm thầm coi học viên là đủ điều kiện.
  4. **Bảo toàn Snapshot bất biến (`FR-ELG-008`, `FR-ELG-009`):**
     - `ExamEligibilityAssessment` và `ApprovalSnapshot` / `ApprovalSnapshotStudentItem` lưu đầy đủ `TotalPlannedPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `EligibilityResult` và `AssessedAt` (`AssessmentTimestamp`). Các snapshot lịch sử đã phê duyệt tuyệt đối không bị sửa ngược khi quy tắc hoặc dữ liệu nguồn thay đổi.
- **Tác động:** `QuanLyThi_ASET.Domain/Academic/AttendanceEligibilityEvaluator.cs`, `DatabaseInitializer.cs` (`Eligibility.AttendanceRule`), `docs/01_SRS.md`, `docs/02_BUSINESS_WORKFLOWS.md`, `docs/08_OPEN_DECISIONS.md`, `docs/09_TEACHING_MANAGEMENT_TECHNICAL_DESIGN.md`, `docs/PROGRESS.md`, `docs/SOURCE_REQUIREMENTS.md`, và Unit/Integration Tests của Slice `3B–3D`.
- **Người xác nhận:** Người dùng (Phê duyệt ngày 18/12/2026).

### DEC-ADR-018 – Chốt Thiết kế Chi tiết & Quy tắc Nghiệp vụ cho Slice 3B (Sổ đầu bài điện tử)
- **ID:** `DEC-ADR-018`
- **Ngày:** 22/12/2026
- **Bối cảnh:** Chuẩn bị triển khai `Slice 3B – Electronic Class Journal` nối tiếp sau `Slice 3A`, cần chốt 4 điểm nghiệp vụ (`BQ-3B-01..04`) về thẩm quyền lập sổ dạy thay, mốc cộng số tiết thực tế/điểm danh, quyền xem của `BGĐ` và điểm nối tiến độ tiết.
- **Quyết định:**
  1. **Thẩm quyền lập & xác nhận Sổ đầu bài khi dạy thay (`BQ-3B-01` – Phương án A):** Chỉ giảng viên đang được phân công hiệu lực trong `CourseOfferingLecturers` hoặc đã được `QLĐT` ghi nhận phân công trên buổi học dự kiến (`ScheduledLessonLecturers`) mới được lập/xác nhận Sổ đầu bài của Học phần đó.
  2. **Mốc hiệu lực tính số tiết thực tế và chuyên cần (`BQ-3B-02`):** Tính chính thức ngay từ mốc Giảng viên xác nhận (`Status IN (LecturerConfirmed, ClassManagerVerified)`), đồng thời giữ bước `ClassManagerVerified` làm mốc kiểm tra/hậu kiểm cấp quản lý lớp theo quyền `Academic.Journal.VerifyClass`.
  3. **Quyền xem Sổ đầu bài của Ban Giám đốc (`BQ-3B-03`):** Cấp mặc định quyền chỉ đọc `Academic.Journal.View` cho vai trò `BGD` (vẫn cấm tuyệt đối các quyền ghi/xác nhận/mở lại theo nguyên tắc Separation of Duties).
  4. **Kết nối tiến độ số tiết thực tế (`BQ-3B-04`):** Cho phép nối truy vấn tổng hợp chỉ đọc `ConfirmedActualPeriods` và `UnconfirmedDraftActualPeriods` từ Sổ đầu bài vào `TeachingScheduleService.BuildCourseProgressDtosAsync` để hoàn thiện `FR-TT-006` mà không sửa đổi thực thể, bảng hay migration của Slice 3A.
- **Tác động:** `docs/09_SLICE_3B_TECHNICAL_DESIGN.md`, `docs/04_RBAC_PERMISSION_MATRIX.md`, và làm căn cứ chuẩn khi triển khai `Slice 3B`.
- **Người xác nhận:** Người dùng (Chốt phương án ngày 22/12/2026).

### DEC-ADR-019 – Chốt Thẩm quyền Chủ nhiệm Duyệt Tư cách thi 1 Bước (Slice 3D) & Quy tắc Điểm thành phần `OD-003` (Slice 4)
- **ID:** `DEC-ADR-019`
- **Ngày:** 29/12/2026
- **Bối cảnh:** Hoàn thiện phân tách trách nhiệm giữa Chủ nhiệm lớp và Phòng QLĐT ở `Slice 3D`, đồng thời chốt dứt điểm 3 điểm mở thuộc `OD-003` trước khi triển khai `Slice 4 – Quản lý Điểm thành phần (KTTX/TH/GHP), Xác nhận Khoa & Yêu cầu sửa điểm`.
- **Quyết định:**
  1. **Thẩm quyền Xét & Duyệt Tư cách dự thi 1 bước (Slice 3D):** Chủ nhiệm lớp (`CHU_NHIEM`) đang giữ phân công `HomeroomAssignments` còn hiệu lực đảm nhiệm trọn vẹn việc lập, tổng hợp, ghi chú đối chiếu, xét lại và phê duyệt chốt 1 bước (`ApprovalSnapshot`) trong phạm vi lớp phụ trách (`PLATOON` & `CUSTOM`); Phòng QLĐT (`QLDT`) chỉ giữ quyền theo dõi (`Academic.Eligibility.View`) và tiếp nhận danh sách đã chốt qua `IEligibilityApprovedCandidateProvider` để tạo phòng thi, ấn định lịch thi ở Slice 5.
  2. **Bậc điểm nhập các cột thành phần `KTTX`, `TH`, `GHP` (`OD-003` – Phương án 1B):** Mọi điểm thành phần nhập tay hoặc nhập từ tệp Excel (`.xlsx`) bắt buộc thuộc thang `[0,0 .. 10,0]` và **phải đúng bội số của `0,5`** (`0,0`; `0,5`; `1,0`; ... `10,0`); từ chối rõ ràng các giá trị lẻ khác bậc `0,5` thay vì âm thầm tự làm tròn điểm nhập thô. Điểm `BP` sau công thức trung bình tiếp tục làm tròn bậc `0,5` theo `FR-GR-009..010`.
  3. **Quyền ngang nhau giữa Giảng viên chính và Giảng viên hỗ trợ (`OD-003` – Phương án 2B, `FR-GR-002`):** Cả Giảng viên chính (`Main`) và Giảng viên hỗ trợ (`Supporting`) đang được phân công hiệu lực trên `CourseOffering` đều có quyền ngang nhau trong việc nhập/sửa điểm `KTTX / TH / GHP`, nhập Excel, bấm **Gửi Khoa xác nhận** và tạo **Phiếu yêu cầu sửa điểm** sau xác nhận (lưu vết đầy đủ người thực hiện trên từng dòng lịch sử `GradeChangeHistories` và `AuditLogs`).
  4. **Mốc Học viên nhìn thấy điểm thành phần cá nhân (`OD-003` – Phương án 3A, `FR-GR-022`):** Học viên chỉ nhìn thấy điểm thành phần (`KTTX`, `TH`, `GHP`, `BP`) của chính mình từ khi bảng điểm đạt mốc **Khoa đã xác nhận (`FacultyConfirmed`)** (không hiển thị khi đang ở `Draft`, `SubmittedToFaculty` hoặc `FacultyReturned`).
- **Tác động:** `docs/DECISIONS.md`, `Domain/Grade`, `Application/Features/Grade`, `Infrastructure/Persistence/Grade`, `Web/Components/Pages/Grade`, và Unit/Integration Tests của `Slice 4`.
- **Người xác nhận:** Người dùng (Chốt phương án ngày 29/12/2026).

---

## Phần 2. Các điểm nghiệp vụ còn mở – Chờ xác nhận trước Slice bị ảnh hưởng

Các mục dưới đây **chưa được tự ý suy diễn thành luật cứng**; cần xác nhận của người dùng trước khi chốt logic của Slice tương ứng:

| Mã | Chủ đề | Slice bị ảnh hưởng | Phương án an toàn đang giữ tạm |
|---|---|---|---|
| **OD-001** | Quyền chi tiết của `QLĐT` tạo tài khoản học viên (`INC-04`) và quyền `BGĐ`/`Admin` xem `Audit Log toàn hệ thống` | Slice 1 & Slice 8 | Least Privilege: mặc định chỉ `PQLHV` (toàn trường) và `Chủ nhiệm` (lớp giao) tạo tài khoản HV; `Admin` không có quyền nghiệp vụ mặc định; mọi user có `Audit.Self.View`. |
| **OD-002** | Quyền của `Khoa` đối với danh mục Môn học & Mở `Course Offering` (`INC-02`) | Slice 3 | Bám sát `FR-ACA-001`: chỉ `QLĐT` tạo môn học và mở `Course Offering`; `Khoa` xem môn/học phần thuộc khoa và quản lý giảng viên thuộc khoa. |
| **OD-003** | Cờ môn học `Có Thực hành (TH)`, thời điểm HV thấy điểm thành phần (`FR-GR-022`), bậc nhập điểm lẻ và quyền sửa điểm giữa GV chính/hỗ trợ | Slice 3 & Slice 4 | **Đã chốt tại `DEC-ADR-019` (29/12/2026):** Nhập `KTTX/TH/GHP` theo đúng bội số `0,5` (`1B`); GV chính & GV hỗ trợ có quyền nhập, gửi Khoa và yêu cầu sửa điểm ngang nhau (`2B`); HV chỉ xem điểm thành phần cá nhân từ khi Khoa đã xác nhận `FacultyConfirmed` (`3A`); thiếu điểm giữ `NULL` (không gán `0`). |
| **OD-004** | Áp dụng quy tắc "Không trộn lớp trong phòng" (`FR-EX-008`) cho các kỳ Thi lại / Cải thiện / Bổ sung | Slice 5 & Slice 6 | Không tự ý bỏ kiểm tra trộn lớp cho đến khi người dùng xác nhận chế độ gom phòng của kỳ thi lại. |
| **OD-005** | Cơ chế cập nhật phòng khi tự động loại thí sinh mất điều kiện sau khi công bố / bắt đầu thi (`FR-EX-020` / `8.52B`) | Slice 5 | Đề xuất loại tại chỗ (`in-place removal`): giảm sĩ số phòng, giữ nguyên phòng và SBD của thí sinh còn lại, bảo toàn dữ liệu điểm danh đã ghi. |
| **OD-006** | Định tuyến Chủ nhiệm xác nhận danh sách dự thi / phúc khảo với lớp `CUSTOM` hoặc học viên đã chuyển `PLATOON` | Slice 5 & Slice 7 | Xác nhận theo lớp được phân công hợp lệ; cần chốt fallback về Chủ nhiệm `PLATOON` hiện hành hay `PQLHV` khi lớp `CUSTOM` không có chủ nhiệm riêng. |
| **OD-007** | Kế thừa vai trò của Thi bổ sung (vắng thi chính thức vs. vắng thi lại) và danh mục quyết định xử lý vắng không lý do/vi phạm của QLĐT | Slice 6 | Lưu `OriginAttemptId` để phân biệt nguồn vắng; không tự gán `CP = 0`, đưa vào hàng đợi quyết định có lý do của `QLĐT`. |
