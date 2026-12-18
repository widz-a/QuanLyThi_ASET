# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 18/12/2026 (Cập nhật quy tắc chuyên cần `20%` – `DEC-ADR-017`)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef migrations add AddTeachingScheduleAndChangeHistory --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --output-dir Persistence\Academic\Migrations --no-build
  dotnet ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration `20261217164237_AddTeachingScheduleAndChangeHistory` trên schema `[Academic]`.

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **90 / 90 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **82** | **82 Passed** | - **Attendance Eligibility 20% Rule Tests (17 mới – `DEC-ADR-017`):** Kiểm thử `AttendanceEligibilityEvaluator` cho công thức `AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods` (`<= 20%` đạt, `> 20%` không đạt, biên đúng `20%` như `9/45`, `6/30`, `3/15` vẫn đạt); xử lý an toàn khi `TotalPlannedPeriods` thiếu/`<= 0` (`UndeterminedMissingPlannedPeriods`, tuyệt đối không mặc định đạt); tổng hợp từ buổi học thực tế đã xác nhận, chặn cứng dữ liệu lẫn từ `CourseOffering` hoặc `Student` khác; giữ cấu hình hóa tiết vắng có lý do/không lý do; tích hợp lấy tổng tiết kế hoạch từ `TeachingSchedule` & `ScheduledLesson` của Slice 3A; bảo toàn đầy đủ các trường snapshot (`TotalPlannedPeriods`, `TotalAbsentPeriods`, `AttendanceRate`, `EligibilityResult`, `AssessedAt`).<br>- **Teaching Schedule Domain Rules Tests (4):** Chuẩn hóa khóa phòng học `NormalizeLocationKey`, kiểm tra giao đoạn tiết học và giải phóng slot khi `Cancelled`/`RescheduledOut`; kiểm tra phân công giảng viên buổi học (`FR-TT-003`); kiểm chứng tách biệt `TeachingSchedule`/`ScheduledLesson` với dữ liệu điểm danh thực tế (`FR-TT-009`); tính tiến độ tiết (`FR-TT-006`).<br>- **Slice 0–3 Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **7** | **7 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3 – bao gồm xác minh seed cấu hình `Eligibility.AttendanceRule`)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**.<br>- **Slice 3A End-to-End Teaching Schedule Lifecycle (1 kịch bản tích hợp toàn diện).** |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
