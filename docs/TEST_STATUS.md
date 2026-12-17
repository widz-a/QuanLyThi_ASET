# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 17/12/2026 (Slice 1)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --no-restore
  dotnet ef database update --context IdentityDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --no-build
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration `20261217061013_InitialIdentityRbacAndSessions` trên schema `[Identity]`.

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --no-restore --verbosity normal`
- **Kết quả tổng hợp:** **55 / 55 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **50** | **50 Passed** | - **Architecture Tests (4):** Ràng buộc Clean Architecture 4 tầng.<br>- **RBAC & Delegation Policy Tests (13):** Chặn gán quyền nhạy cảm trái nguyên tắc tách biệt trách nhiệm cho cả 9 vai trò (`BGD`, `ADMIN`, `COI_THI`, `GIANG_VIEN`, `PQLHV`, `CHU_NHIEM`, `KHOA`, `HOC_VIEN`); chặn `ADMIN` tự tạo tài khoản học viên mặc định; chặn `CHU_NHIEM` tạo tài khoản ngoài lớp được giao; chặn `KHOA` tạo tài khoản ngoài khoa hoặc leo thang lên `QLDT`.<br>- **Domain Grade, Time, BCrypt & Pipeline Tests (33):** Công thức điểm/làm tròn, múi giờ `UTC+7`, BCrypt hash, lọc `[REDACTED]` trong Audit, MediatR Authorization & Validation Behaviors. |
| `QuanLyThi_ASET.IntegrationTests` | **4** | **4 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3 tests):** Seed cấu hình idempotent, commit & rollback nguyên tử xuyên 2 `DbContext`, kiểm tra trạng thái 7 schemas.<br>- **Slice 1 End-to-End Lifecycle (1 kịch bản tích hợp toàn diện):** Xác minh `Production` tuyệt đối không sinh demo accounts; khởi tạo Admin lần đầu thành công và chặn cứng lần gọi thứ hai; đăng nhập bằng cả Username & Email; gộp quyền cán bộ đa vai trò (`PQLHV + CHU_NHIEM + COI_THI`); tạo tài khoản học viên có `Email = NULL`; cô lập Data Scope chéo Khoa và chéo Lớp (chặn `403 Forbidden`); cô lập Lịch sử hoạt động cá nhân; khóa tạm thời sau 5 lần sai mật khẩu; thu hồi phiên tức thời khi vô hiệu hóa tài khoản. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |
