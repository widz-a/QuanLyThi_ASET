# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 27/12/2026 (Xếp lịch đồng thời – Slice 3A)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`  
**Môi trường lần chạy gần nhất (mục 1.2):** Windows 11 x64 · `.NET Runtime 8.0.27` · `Microsoft SQL Server 2022 Developer Edition (16.0.4295.3)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef migrations add AddStudentCourseAttendanceSummaries --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --output-dir Persistence\Academic\Migrations --no-build
  dotnet ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration hoàn toàn bổ sung `20261225062218_AddStudentCourseAttendanceSummaries` trên schema `[Academic]` (bổ sung bảng `StudentCourseAttendanceSummaries`, giữ nguyên 100% các bảng của Slice 3, 3A và 3B).

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet build QuanLyThi_ASET.sln`, sau đó chạy toàn bộ test thành hai phần song song:
  ```powershell
  dotnet test QuanLyThi_ASET.sln --no-build --filter "FullyQualifiedName~IntegrationTests.Slice"
  dotnet test QuanLyThi_ASET.sln --no-build --filter "FullyQualifiedName!~IntegrationTests.Slice"
  ```
- **Kết quả tổng hợp (27/12/2026):** **209 / 209 Passed (0 Failed, 0 Skipped)**. Nhóm `ScheduleConflictRace` chạy lặp 20 lần, đạt cả 20.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **97** | **97 Passed** | - **Student Course Attendance Summary Tests (11 mới – Slice 3C):** Kiểm thử ranh giới `20%` (`9/45 = 20%`, `6/30 = 20%` đạt; `10/45`, `7/30` không đạt), dải cảnh báo tiệm cận (`15%–20%`) và số tiết phép còn lại (`RemainingAllowedAbsentPeriods`); xử lý an toàn khi thiếu/`0` tiết kế hoạch (`MissingPlannedPeriods`); chặn trộn dữ liệu khác Học phần hoặc khác Học viên; kiểm chứng bằng Reflection không tồn tại public setter hay Command sửa tay chuyên cần (`FR-ATT-002`); kiểm thử ma trận 46 quyền hệ thống cho `Academic.Attendance.View` trên đủ 9 vai trò.<br>- **Class Journal Domain Rules Tests (4 – `DEC-ADR-018`).**<br>- **Attendance Eligibility 20% Rule Tests (17 – `DEC-ADR-017`).**<br>- **Teaching Schedule Domain Rules Tests (4).**<br>- **Slice 0–3 & Architecture Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **111** | **111 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Xếp lịch đồng thời (11 – Slice 3A, `FR-TT-005`):** `ScheduleConflictRace` kiểm tra các lệnh xếp, sửa và học bù chạy cùng lúc trên cùng phòng, giảng viên hoặc lớp chỉ lưu được một; buổi học bị đổi trong lúc chờ thì yêu cầu tải lại; hết thời gian chờ thì báo ngày đang có người xếp; ngày khác không phải chờ; hai buổi đổi ngày cho nhau không gây deadlock.<br>- **Quản lý tài khoản, phạm vi và hồ sơ (91 – `DEC-ADR-019`):** `AccountCredentialAuthorization` (đặt lại mật khẩu, khóa/mở), `AccountScopeAuthorization` (đổi vai trò và phạm vi), `AccountRoleScopeForm` (biểu mẫu Cấp tài khoản và Phân quyền, kể cả khi để trống phạm vi), `ProfileAccountCreation` (cấp tài khoản từ hồ sơ), `LecturerAccountLink` (liên kết và chuyển khoa hồ sơ giảng viên), `StudentProfileReadScope` (phạm vi xem hồ sơ học viên).<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**, **Slice 3A (1)**, **Slice 3B (1)**.<br>- **Slice 3C End-to-End Attendance Summary Lifecycle (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trên SQL Server việc xử lý an toàn học phần chưa có tiết kế hoạch (`0` tiết -> `UndeterminedMissingPlannedPeriods`) và tự động đối soát khi bổ sung kế hoạch; sổ nháp không cộng ảo vào chuyên cần; biên đúng `20%` (`9/45`) vẫn `Eligible` và `10/45` (`22,22%`) chuyển `Ineligible`; cô lập dữ liệu chuyên cần giữa học phần `PLATOON` và `CUSTOM`; `QLĐT` mở lại sổ đầu bài sửa điểm danh & xác nhận lại (`v2`) tự động cập nhật lại tổng chuyên cần; thay đổi cấu hình `IncludeExcusedAbsences` trong `BusinessConfigurations`; thống kê theo Học phần / Lớp / Khoa; xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`) có ghi `AuditLogs`; và kiểm tra chặt RBAC + Data Scope trên cả 9 vai trò (đặc biệt `HOC_VIEN` chỉ xem được của chính mình và bị chặn `ForbiddenAccessException` khi xem bạn cùng lớp). |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
