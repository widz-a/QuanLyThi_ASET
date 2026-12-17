# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 17/12/2026  
**Slice hiện tại:** Hoàn thành **Slice 2** – Sẵn sàng chuyển sang **Slice 3**

---

## 1. Tổng hợp trạng thái các Vertical Slices

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 63/63 tests xanh; Migration `[Personnel]` hoàn tất |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | Chờ triển khai | Bước tiếp theo |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm | Chưa bắt đầu | — |
| **Slice 5** | Kỳ thi, ca/phòng thi, điều kiện dự thi, phân phòng tự động, SBD, cán bộ coi thi | Chưa bắt đầu | — |
| **Slice 6** | Điểm danh, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chưa bắt đầu | — |
| **Slice 7** | Phúc khảo `CP`, duyệt/khóa/công bố và mở khóa bảng điểm | Chưa bắt đầu | — |
| **Slice 8** | Thông báo, deadline, Dashboard theo vai trò, 6 báo cáo Excel/PDF, tìm kiếm, Audit UI | Chưa bắt đầu | — |
| **Slice 9** | Hardening bảo mật/hiệu năng, Seed Data hoàn chỉnh, E2E Playwright, đóng gói Windows | Chưa bắt đầu | — |

---

## 2. Chi tiết hạng mục đã hoàn thành ở Slice 2

1. **Schema `[Personnel]` & EF Core Migration (`20261217093540_InitialPersonnelClassesAndStudents`):**
   - Khởi tạo 8 bảng nghiệp vụ: `Faculties`, `Staff`, `Lecturers` (1-1 với `Staff`, bắt buộc thuộc đúng 1 `Faculty` theo `FR-DATA-004`), `Classes` (`PLATOON` | `CUSTOM`), `Students`, `StudentStatusHistories`, `ClassMemberships`, `HomeroomAssignments`.
   - Cài đặt **Filtered Unique Indexes trực tiếp trên SQL Server**:
     - `UX_ClassMemberships_Student_ActivePlatoon` (`WHERE [ClassType] = 'Platoon' AND [EndDate] IS NULL`): khóa cứng mỗi học viên có đúng 1 `PLATOON` hiệu lực tại một thời điểm (`FR-DATA-006`).
     - `UX_ClassMemberships_Student_Class_Active` (`WHERE [EndDate] IS NULL`): chống trùng thành viên hiệu lực trong cùng lớp `CUSTOM`.
     - `UX_HomeroomAssignments_Class_Active` (`WHERE [EndAt] IS NULL`): khóa cứng mỗi lớp có tối đa 1 chủ nhiệm tại một thời điểm (`FR-DATA-008`), cho phép 1 chủ nhiệm phụ trách nhiều lớp.
   - Bổ sung `VietnameseNameParser` tách chuẩn hóa `GivenName` và `FamilyAndMiddleName` kèm index sắp xếp họ tên tiếng Việt + tie-breaker `StudentCode` (`ADR-013`).
2. **Nghiệp vụ Nhân sự, Học viên, Chuyển lớp & Đồng bộ Liên Schema:**
   - Tạo danh mục lớp hỗ trợ cả nhập mã thủ công hoặc tự sinh mã duy nhất khi để trống (`FR-DATA-009`).
   - Chuyển lớp `PLATOON` có hiệu lực tức thời, đóng `EndDate` của lớp cũ (tuyệt đối không xóa lịch sử), mở membership lớp mới, cập nhật `CurrentPlatoonClassId` và tự động đồng bộ `UserDataScopes` trong `[Identity]` trên cùng một giao dịch SQL nguyên tử.
   - Đổi trạng thái học viên (`Đang học`, `Bảo lưu`, `Thôi học`, `Đã tốt nghiệp`) lưu ngày hiệu lực + lý do bắt buộc vào `StudentStatusHistories` và `AuditLogs` (`FR-DATA-003`).
   - Phân công / thay đổi Chủ nhiệm lưu lịch sử không chồng lấn thời gian và tự động cấp/thu hồi vai trò `CHU_NHIEM` + `DataScopeType.Class` trong `[Identity]`.
   - Áp dụng Soft Delete có kiểm tra ràng buộc (chặn xóa Khoa đang có Giảng viên, chặn xóa Lớp đang có Học viên) và tuyệt đối không cung cấp import Excel hàng loạt cho danh mục (`SRS Mục 6`).
3. **Ba màn hình Giao diện Nghiệp vụ trên Blazor Interactive Server:**
   - `/nhan-su/khoa-va-giang-vien`: Quản lý Khoa, Cán bộ nghiệp vụ và Giảng viên (giới hạn `KHOA` chỉ thấy/thao tác trong Khoa mình, `GIANG_VIEN` xem hồ sơ mình).
   - `/nhan-su/lop-va-chu-nhiem`: Quản lý Lớp `PLATOON`/`CUSTOM`, thêm/kết thúc thành viên lớp `CUSTOM`, phân công/đổi Chủ nhiệm và xem toàn bộ lịch sử Membership & Chủ nhiệm.
   - `/nhan-su/hoc-vien`: Quản lý hồ sơ Học viên, đổi trạng thái có ngày/lý do, chuyển lớp `PLATOON` và xem chi tiết toàn bộ lịch sử trạng thái/lớp (tôn trọng `Data Scope`: `PQLHV`/`QLDT`/`BGD` toàn trường, `CHU_NHIEM` theo lớp được giao, `HOC_VIEN` chỉ xem hồ sơ chính mình, `ADMIN` không có quyền mặc định).
4. **Development Demo Seed Data (`PersonnelDemoSeeder`):**
   - Khởi tạo nhất quán ở môi trường `Development` (không chạy ở `Production`): 3 Khoa, 2 lớp `PLATOON` (`B1-D48`, `B2-D48`), 2 lớp `CUSTOM` Tiếng Anh, 7 Cán bộ, 4 Giảng viên, 2 Phân công Chủ nhiệm và 8 Học viên liên kết trực tiếp với các tài khoản demo của Slice 1.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 2
1. Chạy `dotnet test QuanLyThi_ASET.sln` (`63/63 Passed`).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `pqlhv_demo` (`Aset@2026`) → vào `/nhan-su/hoc-vien` thử tiếp nhận học viên mới, đổi trạng thái sang `Bảo lưu`, chuyển lớp từ `B1-D48` sang `B2-D48` và bấm **"Lịch sử"** để xem vết lưu lại; vào `/nhan-su/lop-va-chu-nhiem` tạo lớp `CUSTOM` không nhập mã (kiểm tra tự sinh mã) và đổi Chủ nhiệm.
   - Đăng nhập `chunhiem_b1` (`Aset@2026`) → vào `/nhan-su/hoc-vien` kiểm chứng chỉ thấy học viên thuộc `B1-D48`.
   - Đăng nhập `khoa_cntt` (`Aset@2026`) → vào `/nhan-su/khoa-va-giang-vien` kiểm chứng chỉ quản lý được giảng viên thuộc `Khoa Công nghệ thông tin và ATTT`.
   - Đăng nhập `hocvien_01` (`Aset@2026`) → vào `/nhan-su/hoc-vien` kiểm chứng chỉ thấy duy nhất hồ sơ và lịch sử của chính mình (`HV480001`).
