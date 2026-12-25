# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 25/12/2026 (Hoàn thành **Slice 3C – Quản lý & Tổng hợp Chuyên cần** – `DEC-ADR-017` / `DEC-ADR-018`)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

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
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **107 / 107 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **97** | **97 Passed** | - **Student Course Attendance Summary Tests (11 mới – Slice 3C):** Kiểm thử ranh giới `20%` (`9/45 = 20%`, `6/30 = 20%` đạt; `10/45`, `7/30` không đạt), dải cảnh báo tiệm cận (`15%–20%`) và số tiết phép còn lại (`RemainingAllowedAbsentPeriods`); xử lý an toàn khi thiếu/`0` tiết kế hoạch (`MissingPlannedPeriods`); chặn trộn dữ liệu khác Học phần hoặc khác Học viên; kiểm chứng bằng Reflection không tồn tại public setter hay Command sửa tay chuyên cần (`FR-ATT-002`); kiểm thử ma trận 46 quyền hệ thống cho `Academic.Attendance.View` trên đủ 9 vai trò.<br>- **Class Journal Domain Rules Tests (4 – `DEC-ADR-018`).**<br>- **Attendance Eligibility 20% Rule Tests (17 – `DEC-ADR-017`).**<br>- **Teaching Schedule Domain Rules Tests (4).**<br>- **Slice 0–3 & Architecture Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **9** | **9 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**, **Slice 3A (1)**, **Slice 3B (1)**.<br>- **Slice 3C End-to-End Attendance Summary Lifecycle (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trên SQL Server việc xử lý an toàn học phần chưa có tiết kế hoạch (`0` tiết -> `UndeterminedMissingPlannedPeriods`) và tự động đối soát khi bổ sung kế hoạch; sổ nháp không cộng ảo vào chuyên cần; biên đúng `20%` (`9/45`) vẫn `Eligible` và `10/45` (`22,22%`) chuyển `Ineligible`; cô lập dữ liệu chuyên cần giữa học phần `PLATOON` và `CUSTOM`; `QLĐT` mở lại sổ đầu bài sửa điểm danh & xác nhận lại (`v2`) tự động cập nhật lại tổng chuyên cần; thay đổi cấu hình `IncludeExcusedAbsences` trong `BusinessConfigurations`; thống kê theo Học phần / Lớp / Khoa; xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`) có ghi `AuditLogs`; và kiểm tra chặt RBAC + Data Scope trên cả 9 vai trò (đặc biệt `HOC_VIEN` chỉ xem được của chính mình và bị chặn `ForbiddenAccessException` khi xem bạn cùng lớp). |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
