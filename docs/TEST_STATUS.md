# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 17/12/2026 (Slice 0)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch toàn bộ Solution
- **Lệnh:** `dotnet build D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-restore`
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` (7/7 projects).

### 1.2 Cập nhật EF Core Migrations lên SQL Server
- **Lệnh:**
  ```powershell
  dotnet ef database update --context AuditDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  dotnet ef database update --context NotificationDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** Áp dụng thành công `20261217045904_InitialAuditAndBusinessConfig` (`[Audit]`) và `20261217045939_InitialDurableOutboxAndJobs` (`[Notification]`).

### 1.3 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-build --verbosity normal`
- **Kết quả tổng hợp:** **41 / 41 Passed (0 Failed, 0 Skipped)** – Tổng thời gian `9.15s`.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **37** | **37 Passed** | - **Architecture Tests (4):** Ràng buộc phụ thuộc Clean Architecture giữa `Domain`, `Application`, `Infrastructure`, `Web`.<br>- **Domain Grade Tests (19):** Mọi biên làm tròn `0,5` (`0,24/0,25/0,74/0,75`), công thức `BP` có/không `TH`, chặn điểm thiếu gán `0`, làm tròn `BP` trước khi tính `HP` (`8.55A`), điều kiện đạt `BP >= 5` & `CP >= 5`.<br>- **Time, Security & Exam Format Tests (10):** Múi giờ `Asia/Ho_Chi_Minh`, quy tắc phòng thi/giảng viên vấn đáp theo 6 hình thức thi, BCrypt password hashing, lọc thông tin nhạy cảm (`[REDACTED]`) trong `AuditService`.<br>- **Pipeline Behavior Tests (4):** Chặn user chưa đăng nhập, chặn Admin kỹ thuật không có quyền nghiệp vụ `QLĐT`, gộp quyền đa vai trò, FluentValidation lỗi tiếng Việt. |
| `QuanLyThi_ASET.IntegrationTests` | **3** | **3 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- Khởi tạo migrations & seed idempotent 5 tham số `BusinessConfigurations` đã chốt.<br>- Commit nguyên tử và Rollback nguyên tử xuyên 2 `DbContext` (`AuditDbContext` + `NotificationDbContext`) qua `SharedConnectionTransactionCoordinator`.<br>- Truy vấn end-to-end `GetSystemStatusQuery` xác nhận 7/7 schemas sẵn sàng. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.4 Kiểm thử vận hành trực tiếp (Live HTTP Smoke Test)
- **Lệnh:** Khởi chạy `QuanLyThi_ASET.Web` và kiểm tra HTTP tới `/health`, `/`, `/he-thong/trang-thai`.
- **Kết quả thực tế:**
  - `GET /health` → `HTTP 200 OK`, `status: "Healthy"` cho cả 3 hạng mục `sqlserver`, `smtp`, `background_worker`; phản hồi có header `X-Correlation-Id` và `X-Frame-Options: DENY`.
  - `GET /` → `HTTP 200 OK` (giao diện Tổng quan kết xuất đầy đủ).
  - `GET /he-thong/trang-thai` → `HTTP 200 OK` (giao diện Trạng thái kỹ thuật kết xuất đầy đủ).
