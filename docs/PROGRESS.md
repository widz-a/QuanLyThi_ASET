# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 17/12/2026  
**Slice hiện tại:** Hoàn thành **Slice 0** – Sẵn sàng chuyển sang **Slice 1**

---

## 1. Tổng hợp trạng thái các Vertical Slices

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh; Web & `/health` chạy ổn định |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, quản lý tài khoản/vai trò | Chờ triển khai | Bước tiếp theo |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | Chưa bắt đầu | — |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | Chưa bắt đầu | — |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm | Chưa bắt đầu | — |
| **Slice 5** | Kỳ thi, ca/phòng thi, điều kiện dự thi, phân phòng tự động, SBD, cán bộ coi thi | Chưa bắt đầu | — |
| **Slice 6** | Điểm danh, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chưa bắt đầu | — |
| **Slice 7** | Phúc khảo `CP`, duyệt/khóa/công bố và mở khóa bảng điểm | Chưa bắt đầu | — |
| **Slice 8** | Thông báo, deadline, Dashboard theo vai trò, 6 báo cáo Excel/PDF, tìm kiếm, Audit UI | Chưa bắt đầu | — |
| **Slice 9** | Hardening bảo mật/hiệu năng, Seed Data hoàn chỉnh, E2E Playwright, đóng gói Windows | Chưa bắt đầu | — |

---

## 2. Chi tiết hạng mục đã hoàn thành ở Slice 0

1. **Tái cấu trúc Solution & Git:**
   - Khởi tạo Git trên nhánh `main`, `.gitignore` chuẩn `.NET`, `Directory.Build.props` (`net8.0`, C# 12, Nullable) và local tool `dotnet-ef 8.0.11`.
   - Hoàn thiện 4 tầng `QuanLyThi_ASET.Domain`, `QuanLyThi_ASET.Application`, `QuanLyThi_ASET.Infrastructure`, `QuanLyThi_ASET.Web` cùng 3 project test `UnitTests`, `IntegrationTests`, `UITests`.
2. **Domain & Application Core:**
   - Xây dựng `EntityBase`, `AuditableEntity`, `ISoftDeletable`, `IConcurrencyTracked`, `DomainException`, `Guard`, `BusinessTime` (`Asia/Ho_Chi_Minh`), `SystemRoles` (9 vai trò), `PermissionCatalog`, các enum vòng đời đã chốt trong SRS và `GradeCalculator` (công thức `BP`, `HP` và làm tròn `0,5`).
   - Xây dựng 4 MediatR pipeline behaviors: `CorrelationLoggingBehavior` → `ValidationBehavior` → `AuthorizationBehavior` → `TransactionBehavior`.
3. **Infrastructure & SQL Server (7 Schemas):**
   - Cài đặt 7 `DbContext` (`Identity`, `Personnel`, `Academic`, `Examination`, `Grade`, `Notification`, `Audit`) với bảng `[<Schema>].[__EFMigrationsHistory]` tách biệt và `DeleteBehavior.Restrict`.
   - Cài đặt `SharedSqlConnectionHolder` & `SharedConnectionTransactionCoordinator` đảm bảo giao dịch nguyên tử xuyên nhiều `DbContext` trên 1 kết nối SQL mà không cần MSDTC.
   - Tạo và áp dụng 2 EF Core Migrations đầu tiên lên SQL Server (`20261217045904_InitialAuditAndBusinessConfig` và `20261217045939_InitialDurableOutboxAndJobs`), tự động seed 5 tham số `BusinessConfigurations` đã chốt.
   - Cài đặt `BcryptPasswordHasher`, `AuditService` (tự động che mật khẩu/secret), `SmtpEmailService`, `DurableWorkHostedService`, `Serilog` (Console + Rolling File) và 3 Health Checks (`sqlserver`, `smtp`, `background_worker`).
4. **Giao diện Blazor Web App + Radzen:**
   - Thiết kế Shell giao diện tiếng Việt trang trọng (tông màu Navy/Trắng Học viện CAND), `IAppDispatcher` tạo `AsyncServiceScope` riêng cho từng thao tác UI, middleware gán `X-Correlation-Id` & security headers.
   - Hoàn thiện trang Tổng quan (`/`) và trang Trạng thái kỹ thuật hệ thống (`/he-thong/trang-thai`) có đủ trạng thái loading/error/success, không có bất kỳ nút giả hay menu chết nào.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 0
1. Chạy `dotnet test QuanLyThi_ASET.sln` để kiểm tra toàn bộ 41 tests (Unit, Architecture, SQL Server Integration, UI Smoke).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web` và mở trình duyệt:
   - Truy cập `/` để xem bảng tổng quan kết nối SQL Server, đồng bộ 7 Schemas và thời gian nghiệp vụ `UTC+7`.
   - Truy cập `/he-thong/trang-thai` và bấm **"Kiểm tra lại trạng thái"** để xác minh truy vấn trực tiếp hàng đợi Outbox/BackgroundJobs và lịch sử Migrations.
   - Truy cập `/health` để xem JSON báo cáo sức khỏe của `sqlserver`, `smtp` và `background_worker`.
