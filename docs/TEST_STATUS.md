# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 17/12/2026 (Slice 2)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef database update --context PersonnelDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration `20261217093540_InitialPersonnelClassesAndStudents` trên schema `[Personnel]`.

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **63 / 63 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **57** | **57 Passed** | - **Personnel Domain Rules Tests (7 mới):** Chuẩn hóa & tách khóa sắp xếp họ tên tiếng Việt (`VietnameseNameParser`); bắt buộc `Lecturer` thuộc đúng 1 `Faculty`; đổi trạng thái học viên bắt buộc lý do & sinh lịch sử bất biến; kiểm tra chống chồng lấn thời gian chủ nhiệm (`EnsureNoTimeOverlap`); sinh mã lớp tự động cho `PLATOON`/`CUSTOM`.<br>- **Slice 0 & Slice 1 Tests (50):** Clean Architecture, RBAC & Delegation Policy, Công thức điểm & làm tròn `0,5`, BCrypt, Audit redaction, Múi giờ `UTC+7`. |
| `QuanLyThi_ASET.IntegrationTests` | **5** | **5 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3 tests)** & **Slice 1 (1 kịch bản E2E)**.<br>- **Slice 2 End-to-End Personnel & Organization Lifecycle (1 kịch bản tích hợp toàn diện):** Xác minh `Production` không sinh demo nhân sự/học viên; chặn `ADMIN` kỹ thuật xem hồ sơ học viên mặc định; `KHOA` chỉ thêm được giảng viên trong khoa mình (chặn `403` chéo khoa) và chặn xóa mềm Khoa đang có giảng viên; tự sinh mã lớp `CUSTOM` duy nhất khi để trống; gán 1 cán bộ chủ nhiệm cho nhiều lớp, đổi chủ nhiệm lưu đủ lịch sử & tự động đồng bộ `CHU_NHIEM` + `DataScope` trong `[Identity]`; học viên tham gia đồng thời 1 `PLATOON` + 2 `CUSTOM`, chuyển lớp `PLATOON` bảo toàn đủ 4 bản ghi lịch sử & cập nhật `DataScope`; xác minh SQL Server Filtered Unique Index chặn cứng việc chèn 2 `PLATOON` active cho 1 học viên; xác minh Chủ nhiệm và Học viên chỉ truy cập đúng phạm vi dữ liệu của mình. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe` ở môi trường `Development`:
  - `GET /health` → `HTTP 200 Healthy` (`10.01 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
  - Kiểm tra dữ liệu `[Personnel]` trên CSDL `QuanLyThi_ASET`: `3` Khoa, `4` Lớp (`2 PLATOON`, `2 CUSTOM`), `4` Giảng viên, `8` Học viên.
