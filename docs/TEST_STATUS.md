# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 24/12/2026 (Hoàn thành **Slice 3B – Sổ đầu bài điện tử** – `DEC-ADR-018`)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef migrations add AddActualLessonsAndElectronicClassJournals --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --output-dir Persistence\Academic\Migrations --no-build
  dotnet ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration hoàn toàn bổ sung `20261224152838_AddActualLessonsAndElectronicClassJournals` trên schema `[Academic]` (bổ sung 6 bảng mới, giữ nguyên 100% các bảng của Slice 3 và Slice 3A).

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **95 / 95 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **86** | **86 Passed** | - **Class Journal Domain Rules Tests (4 mới – `DEC-ADR-018`):** Kiểm thử phát hiện đủ 5 chiều sai lệch so với lịch dự kiến (`FR-LOG-009`) và chính sách phương sai số tiết `ClassJournalPeriodVariancePolicy` (`FR-LOG-010`); kiểm thử tổng tiết điểm danh học viên, bắt buộc chỉ Giảng viên đứng lớp xác nhận, khóa bất biến sau xác nhận, mở lại có lý do bắt buộc và bảo toàn Snapshot theo phiên bản `v1 -> v2` (`FR-LOG-004..012`); kiểm chứng bằng Reflection sự tách biệt hoàn toàn giữa `ScheduledLesson` và thực thi/điểm danh, cùng cầu nối `.ToEligibilitySessionEntry(...)` sang `AttendanceEligibilityEvaluator` (`20%`); kiểm thử 45 quyền hệ thống, quyền xem chỉ đọc của `BGD` và Separation of Duties.<br>- **Attendance Eligibility 20% Rule Tests (17 – `DEC-ADR-017`).**<br>- **Teaching Schedule Domain Rules Tests (4).**<br>- **Slice 0–3 & Architecture Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **8** | **8 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3 – bao gồm xác minh seed 7 cấu hình `BusinessConfigurations` gồm cả `ClassJournal.PeriodVariancePolicy`)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**, **Slice 3A (1)**.<br>- **Slice 3B End-to-End Electronic Class Journal Lifecycle (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trên SQL Server toàn bộ vòng đời lập sổ từ lịch dự kiến & dạy bù phát sinh cho lớp `PLATOON`/`CUSTOM` (không sửa `ScheduledLesson`, không sinh buổi lịch giả), kiểm soát quyền ghi theo `BQ-3B-01`, 4 nhóm cảnh báo giám sát (`FR-LOG-007..010`), xác nhận 2 tầng (`LecturerConfirmed` -> `ClassManagerVerified`), đồng bộ trực tiếp `ConfirmedActualPeriods` sang tiến độ tiết của Slice 3A (`BQ-3B-02` & `BQ-3B-04`), chặn sửa/xóa sau xác nhận, `QLĐT` mở lại tạo Snapshot `v2` song song `v1`, kết xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`), tích hợp đánh giá chuyên cần `20%` và kiểm tra Data Scope trên đủ các vai trò (`QLĐT`, `BGD`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN`, `HOC_VIEN`). |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
