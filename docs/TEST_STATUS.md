# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 17/12/2026 (Slice 3)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef migrations add InitialAcademicCatalogAndCourseOfferings --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --output-dir Persistence\Academic\Migrations --no-build
  dotnet ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration `20261217100936_InitialAcademicCatalogAndCourseOfferings` trên schema `[Academic]`.

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **68 / 68 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **61** | **61 Passed** | - **Academic Domain Rules Tests (4 mới):** Ràng buộc ngày Năm học/Học kỳ và thứ tự học kỳ 1–4; sinh mã Môn học/Học phần và kiểm chứng bằng reflection rằng `Subject`/`CourseOffering` **không** có trường tín chỉ/số tiết/GPA; vòng đời 7 trạng thái (bắt buộc đúng 1 GV chính, chặn xóa mềm sau `DRAFT`, khóa cờ `HasPractice` sau `OPEN`, cho phép `COMPLETED -> FINALIZING` khi mở khóa, khóa bất biến `CLOSED`); rút/khôi phục roster bắt buộc lý do, không đổi trạng thái khi thiếu lý do, hỗ trợ `IncompleteDebt`.<br>- **Slice 0–2 Tests (57).** |
| `QuanLyThi_ASET.IntegrationTests` | **6** | **6 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**.<br>- **Slice 3 End-to-End Academic & Roster Snapshot (1 kịch bản tích hợp toàn diện):** `Production` không sinh demo học thuật; tự gỡ cờ năm học hiện hành cũ; chặn học kỳ vượt khung năm học; tự sinh mã môn `CNTT-002`; `ADMIN`/`PQLHV`/`KHOA`/`GIANG_VIEN` bị chặn mở học phần; GV chưa được phân công thấy 0 môn/0 học phần; snapshot chỉ lấy học viên `Đang học` theo đúng thứ tự tên; đổi GV hỗ trợ đồng bộ cấp/thu hồi `DataScope` trong `[Identity]`; SQL Server chặn cứng GV chính thứ hai; **chuyển lớp không làm thay đổi snapshot học phần cũ** nhưng học phần mở sau lấy theo lớp mới; học phần theo lớp `CUSTOM`; `CHU_NHIEM`/`GIANG_VIEN`/`KHOA` bị chặn sửa roster, `PQLHV` thêm/rút/khôi phục ghi đủ 4 loại lịch sử; Data Scope đọc của `GIANG_VIEN` (gồm hồ sơ học viên được dạy), `KHOA`, `CHU_NHIEM`, `HOC_VIEN` (chỉ thấy dòng của mình); học phần đạt `CLOSED` dù có học viên nợ điểm và không mở lại được; xác minh `AuditLogs`. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

> Lần chạy đầu phát hiện 1 Unit Test thất bại: `CourseOfferingStudent.RemoveFromRoster` đổi trạng thái sang `Removed` **trước** khi kiểm tra lý do, nên khi thiếu lý do thực thể vẫn bị chuyển trạng thái. Đã sửa (kiểm tra người thực hiện + lý do trước khi thay đổi trạng thái, áp dụng tương tự cho `ReinstateToRoster` và `CourseOfferingLecturer.RemoveAssignment`) và chạy lại toàn bộ: 68/68 Passed.

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (SQL Server, SMTP mô phỏng, Background Worker đều `Healthy`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `2` Năm học, `3` Học kỳ, `4` Môn học, `3` Học phần, `4` phân công Giảng viên, `12` dòng Snapshot Roster; 8 unique index gồm `UX_CourseOfferingLecturers_SingleMain` (`[Role]='Main' AND [IsActive]=(1)`) và `UX_CourseOfferings_Semester_Subject_Class`.
