# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 17/12/2026  
**Slice hiện tại:** Hoàn thành **Slice 1** – Sẵn sàng chuyển sang **Slice 2**

---

## 1. Tổng hợp trạng thái các Vertical Slices

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh; Migration `[Identity]` hoàn tất |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | Chờ triển khai | Bước tiếp theo |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | Chưa bắt đầu | — |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm | Chưa bắt đầu | — |
| **Slice 5** | Kỳ thi, ca/phòng thi, điều kiện dự thi, phân phòng tự động, SBD, cán bộ coi thi | Chưa bắt đầu | — |
| **Slice 6** | Điểm danh, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chưa bắt đầu | — |
| **Slice 7** | Phúc khảo `CP`, duyệt/khóa/công bố và mở khóa bảng điểm | Chưa bắt đầu | — |
| **Slice 8** | Thông báo, deadline, Dashboard theo vai trò, 6 báo cáo Excel/PDF, tìm kiếm, Audit UI | Chưa bắt đầu | — |
| **Slice 9** | Hardening bảo mật/hiệu năng, Seed Data hoàn chỉnh, E2E Playwright, đóng gói Windows | Chưa bắt đầu | — |

---

## 2. Chi tiết hạng mục đã hoàn thành ở Slice 1

1. **Schema `[Identity]` & EF Core Migration (`20261217061013_InitialIdentityRbacAndSessions`):**
   - Tích hợp `ASP.NET Core Identity` (`Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `RoleClaims`, `UserTokens`) với `BcryptPasswordHasher` (work factor `12`) và filtered unique index cho `NormalizedEmail` (cho phép học viên có email tùy chọn `NULL`).
   - Bổ sung 4 bảng RBAC/DataScope/Session chuyên biệt: `[Identity].[Permissions]`, `[Identity].[RolePermissions]`, `[Identity].[UserDataScopes]` (lưu lịch sử cấp/thu hồi, không xóa vật lý), `[Identity].[UserSessions]`.
2. **Mô hình RBAC + Data Scope + Phân cấp ủy quyền:**
   - Khởi tạo tự động 9 vai trò chuẩn (`BGD`, `QLDT`, `PQLHV`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN`, `COI_THI`, `HOC_VIEN`, `ADMIN`) và 35 mã quyền chuẩn trong `PermissionCatalog`.
   - Khóa cứng rào cản tách biệt trách nhiệm (`ValidateRolePermissionsAssignment`) và chính sách phân cấp tạo tài khoản/vai trò theo đơn vị (`AccountDelegationPolicy`).
   - Hỗ trợ đa vai trò tổng hợp quyền tự động, nạp quyền & `Data Scope` trực tiếp mỗi phiên thao tác (không cache quyền cũ).
3. **Khởi tạo Admin, Đăng nhập Static SSR, Lockout & Thu hồi phiên tức thời:**
   - Trang `/khoi-tao-admin` (Static SSR) chỉ cho phép tạo Admin khi hệ thống chưa có `ADMIN` nào, tự động khóa vĩnh viễn ngay sau khi tạo và ghi `AuditLog` (hỗ trợ cả bootstrap qua biến môi trường/User Secrets).
   - Trang `/dang-nhap` (Static SSR) hỗ trợ đăng nhập bằng `username` hoặc `email` (không có tự đăng ký), tự động khóa tạm thời 15 phút sau 5 lần nhập sai liên tiếp (`Auth.LockoutPolicy`), tạo `UserSession` bền vững.
   - Cơ chế thu hồi phiên tức thời trên cả HTTP (`CookieAuthenticationEvents.OnValidatePrincipal`) và Blazor Interactive Server (`SessionRevalidatingAuthStateProvider` + `AppDispatcher`) khi vô hiệu hóa tài khoản, đặt lại mật khẩu hoặc bấm *"Đăng xuất tất cả thiết bị"*.
   - Seeder tạo 9 tài khoản mẫu đại diện cho 9 vai trò **chỉ trong môi trường `Development`**, tuyệt đối không tạo ở `Production`.
4. **Các màn hình Nghiệp vụ & Quản trị của Slice 1:**
   - `/ho-so-ca-nhan`: Xem thông tin tổ chức/vai trò/scope (chỉ đọc), cập nhật Email & SĐT, đổi mật khẩu (≥ 8 ký tự), xem & thu hồi phiên đăng nhập / đăng xuất tất cả thiết bị.
   - `/ho-so-ca-nhan/lich-su`: Tra cứu lịch sử hoạt động cá nhân của chính mình (`FR-AUD-003`, phân trang server-side).
   - `/quan-tri/tai-khoan`: Tạo tài khoản mới, phân vai trò/Data Scope, đặt lại mật khẩu, kích hoạt/vô hiệu hóa tài khoản với bộ lọc server-side tuân thủ chặt `Data Scope` và bắt buộc nhập lý do ghi `AuditLog`.
   - `/quan-tri/vai-tro-quyen`: Xem và điều chỉnh ma trận quyền cho 9 vai trò có rào cản bảo vệ quyền nhạy cảm và ghi `AuditLog` trước/sau.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 1
1. Chạy bộ test tự động: `dotnet test QuanLyThi_ASET.sln` (`55/55 Passed`).
2. Chạy ứng dụng: `dotnet run --project QuanLyThi_ASET.Web`:
   - Truy cập `/dang-nhap` (môi trường Development đã seed sẵn 9 tài khoản mẫu, mật khẩu `Aset@2026`: `admin`, `bgd_demo`, `qldt_demo`, `pqlhv_demo`, `khoa_cntt`, `chunhiem_b1`, `giangvien_01`, `coithi_01`, `hocvien_01`).
   - Đăng nhập bằng `admin` để kiểm tra `/quan-tri/tai-khoan`, `/quan-tri/vai-tro-quyen`, `/he-thong/trang-thai`.
   - Đăng nhập bằng `khoa_cntt` hoặc `chunhiem_b1` để kiểm chứng danh sách tài khoản tự động giới hạn trong đúng Khoa CNTT hoặc Trung đội B1-D48.
   - Vào `/ho-so-ca-nhan` và `/ho-so-ca-nhan/lich-su` để thử cập nhật SĐT, đổi mật khẩu, xem lịch sử hoạt động cá nhân và thu hồi phiên đăng nhập.
