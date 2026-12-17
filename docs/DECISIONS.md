# QuanLyThi_ASET – Nhật ký Quyết định Kiến trúc & Nghiệp vụ (DECISIONS)

**Tên project:** `QuanLyThi_ASET`  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh  
**Cập nhật gần nhất:** 17/12/2026 (Slice 0)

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
- **Bối cảnh:** Mở rộng phạm vi hệ thống theo Documentation Pack `v1.5` (`Slice 3A -> 3B -> 3C -> 3D` trước `Slice 4`), yêu cầu phân tách tuyệt đối Lịch học dự kiến với Buổi học thực tế, kiểm soát mở lại sổ đầu bài theo phiên bản, áp dụng ngưỡng chuyên cần vắng `> 8` tiết và đóng băng biên bản tư cách dự thi do Chủ nhiệm lớp phê duyệt cuối cùng.
- **Quyết định:**
  1. **Schema & Tính không phá hủy:** Đặt toàn bộ bảng mới của `Slice 3A–3D` trong schema `[Academic]` (`AcademicDbContext`), bảo toàn kiến trúc 7 Bounded Schemas / 7 DbContexts; giữ nguyên 100% thực thể `Subject` và `CourseOffering` của Slice 3 (không thêm cột tín chỉ/số tiết vào danh mục môn/học phần); quản lý số tiết kế hoạch – thực tế – còn thiếu tại `TeachingSchedule`, `ScheduledLesson` và `ActualLesson` (`PROP-1.4`).
  2. **Lộ trình & Tách phụ thuộc Điểm `BP` (`OQ-01`, `PROP-1.3`):** Giữ thứ tự `Slice 3A -> 3B -> 3C -> 3D -> Slice 4`; Slice 3D đọc `BP` qua `IComponentGradeReadProvider` (Production chưa có điểm trả `(null, false)` -> `NeedsData`; Development hỗ trợ dữ liệu mẫu chỉ đọc cho `HP-ATPM-261-B1` để nghiệm thu UI; Slice 4 nối trực tiếp dữ liệu từ `[Grade]`).
  3. **Phân quyền mặc định (`OQ-02`, `PROP-1.2`):** Quyền lập/điều chỉnh lịch (`Academic.Schedule.Manage`) thuộc `QLĐT`; quyền xác nhận sổ đầu bài cấp lớp (`Academic.Journal.VerifyClass`) cấp mặc định cho `CHU_NHIEM` + `QLĐT`; quyền mở lại sổ đầu bài đã xác nhận (`Academic.Journal.Reopen`) chỉ cấp cho `QLĐT`; quyền phê duyệt biên bản tư cách (`Academic.Eligibility.Approve`) cấp cho `CHU_NHIEM` (giữ bản ghi `Examination.Candidates.Confirm` cũ ở trạng thái ngừng dùng để tương thích ngược dữ liệu Slice 1).
  4. **Quy tắc Phòng học, Số tiết & Phê duyệt Biên bản (`OQ-03..06`):** Lưu `RoomOrLocationName` + `NormalizedLocationKey` trên `ScheduledLesson` để kiểm tra trùng phòng ở Slice 3A; bắt buộc nhập giải trình khi `ActualPeriodCount > ScheduledLesson.PeriodCount` (hoặc buổi phát sinh `> 6` tiết); lớp `CUSTOM` phải có `HomeroomAssignment` hiệu lực để Chủ nhiệm phê duyệt biên bản; bắt buộc xử lý hết trường hợp `Chờ bổ sung dữ liệu` (`NeedsDataCount == 0`) trước khi Chủ nhiệm phê duyệt chốt `ApprovalSnapshot` bất biến.
- **Tác động:** `docs/09_TEACHING_MANAGEMENT_TECHNICAL_DESIGN.md`, `Domain/Identity`, `Domain/Academic`, `Application/Features/Academic`, `Infrastructure/Persistence/Academic`, `Web/Components/Pages/Academic`, Unit & Integration Tests của Slice `3A–3D`.
- **Người xác nhận:** Người dùng (Phê duyệt ngày 17/12/2026).

---

## Phần 2. Các điểm nghiệp vụ còn mở – Chờ xác nhận trước Slice bị ảnh hưởng

Các mục dưới đây **chưa được tự ý suy diễn thành luật cứng**; cần xác nhận của người dùng trước khi chốt logic của Slice tương ứng:

| Mã | Chủ đề | Slice bị ảnh hưởng | Phương án an toàn đang giữ tạm |
|---|---|---|---|
| **OD-001** | Quyền chi tiết của `QLĐT` tạo tài khoản học viên (`INC-04`) và quyền `BGĐ`/`Admin` xem `Audit Log toàn hệ thống` | Slice 1 & Slice 8 | Least Privilege: mặc định chỉ `PQLHV` (toàn trường) và `Chủ nhiệm` (lớp giao) tạo tài khoản HV; `Admin` không có quyền nghiệp vụ mặc định; mọi user có `Audit.Self.View`. |
| **OD-002** | Quyền của `Khoa` đối với danh mục Môn học & Mở `Course Offering` (`INC-02`) | Slice 3 | Bám sát `FR-ACA-001`: chỉ `QLĐT` tạo môn học và mở `Course Offering`; `Khoa` xem môn/học phần thuộc khoa và quản lý giảng viên thuộc khoa. |
| **OD-003** | Cờ môn học `Có Thực hành (TH)`, thời điểm HV thấy điểm thành phần (`FR-GR-022`), bậc nhập điểm lẻ và quyền sửa điểm giữa GV chính/hỗ trợ | Slice 3 & Slice 4 | Đặt mặc định `HasPractice` ở `Subject` (cho phép hiển thị rõ trên `CourseOffering`); thiếu điểm giữ `NULL` (không gán `0`); chờ chốt mốc hiển thị điểm thành phần cho HV. |
| **OD-004** | Áp dụng quy tắc "Không trộn lớp trong phòng" (`FR-EX-008`) cho các kỳ Thi lại / Cải thiện / Bổ sung | Slice 5 & Slice 6 | Không tự ý bỏ kiểm tra trộn lớp cho đến khi người dùng xác nhận chế độ gom phòng của kỳ thi lại. |
| **OD-005** | Cơ chế cập nhật phòng khi tự động loại thí sinh mất điều kiện sau khi công bố / bắt đầu thi (`FR-EX-020` / `8.52B`) | Slice 5 | Đề xuất loại tại chỗ (`in-place removal`): giảm sĩ số phòng, giữ nguyên phòng và SBD của thí sinh còn lại, bảo toàn dữ liệu điểm danh đã ghi. |
| **OD-006** | Định tuyến Chủ nhiệm xác nhận danh sách dự thi / phúc khảo với lớp `CUSTOM` hoặc học viên đã chuyển `PLATOON` | Slice 5 & Slice 7 | Xác nhận theo lớp được phân công hợp lệ; cần chốt fallback về Chủ nhiệm `PLATOON` hiện hành hay `PQLHV` khi lớp `CUSTOM` không có chủ nhiệm riêng. |
| **OD-007** | Kế thừa vai trò của Thi bổ sung (vắng thi chính thức vs. vắng thi lại) và danh mục quyết định xử lý vắng không lý do/vi phạm của QLĐT | Slice 6 | Lưu `OriginAttemptId` để phân biệt nguồn vắng; không tự gán `CP = 0`, đưa vào hàng đợi quyết định có lý do của `QLĐT`. |
