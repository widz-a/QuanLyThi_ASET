# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 17/12/2026 (Slice 3A)  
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
- **Kết quả tổng hợp:** **73 / 73 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **65** | **65 Passed** | - **Teaching Schedule Domain Rules Tests (4 mới):** Chuẩn hóa khóa phòng học `NormalizeLocationKey` (`" p. 201 "` → `"P.201"`), kiểm tra giao đoạn tiết học `[StartPeriod, EndPeriod]` và giải phóng slot khi `Cancelled`/`RescheduledOut`; kiểm tra phân công giảng viên buổi học khớp `CourseOffering` hoặc bắt buộc điều động có thẩm quyền + lý do (`FR-TT-003`); kiểm chứng bằng reflection rằng `TeachingSchedule` và `ScheduledLesson` **không** chứa bất kỳ trường điểm danh/buổi học thực tế nào (`FR-TT-009`); tính toán tiến độ tiết kế hoạch – xác nhận – còn thiếu (`FR-TT-006`).<br>- **Slice 0–3 Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **7** | **7 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**.<br>- **Slice 3A End-to-End Teaching Schedule Lifecycle (1 kịch bản tích hợp toàn diện):** Xác minh `Production` khởi tạo 0 bản ghi thời khóa biểu demo; chặn toàn bộ vai trò ngoài `QLĐT` (`ADMIN`, `PQLHV`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN`, `HOC_VIEN`, `COI_THI`) chỉnh sửa lịch và chặn `ADMIN`/`COI_THI` xem lịch; lập lịch lặp hàng tuần; chặn gán GV ngoài danh sách học phần khi không có điều động hợp lệ; phát hiện chính xác cả **4 chiều xung đột** (Trùng Phòng chuẩn hóa, Trùng Giảng viên hỗ trợ, Trùng Lớp và **Trùng Học viên xuyên lớp `PLATOON` ↔ `CUSTOM`**); đổi phòng & phân công dạy thay, báo nghỉ giải phóng phòng cho lớp khác dùng lại, xếp lịch học bù liên kết buổi gốc, công bố TKB; kiểm chứng thống kê tiến độ số tiết, `ScheduleChangeHistories` lưu JSON before/after + snapshot học viên ảnh hưởng, chế độ xem Tuần/Tháng/Học kỳ, Data Scope cho từng vai trò (gồm buổi dạy thay riêng lẻ của `GIANG_VIEN` và ẩn mã học viên bạn cùng lớp đối với `HOC_VIEN`) và `AuditLogs`. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
