# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 17/12/2026  
**Slice hiện tại:** Hoàn thành **Slice 3** – Sẵn sàng chuyển sang **Slice 4**

---

## 1. Tổng hợp trạng thái các Vertical Slices

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 63/63 tests xanh; Migration `[Personnel]` hoàn tất |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 68/68 tests xanh; Migration `[Academic]` hoàn tất |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm | Chờ triển khai | Bước tiếp theo |
| **Slice 5** | Kỳ thi, ca/phòng thi, điều kiện dự thi, phân phòng tự động, SBD, cán bộ coi thi | Chưa bắt đầu | — |
| **Slice 6** | Điểm danh, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chưa bắt đầu | — |
| **Slice 7** | Phúc khảo `CP`, duyệt/khóa/công bố và mở khóa bảng điểm | Chưa bắt đầu | — |
| **Slice 8** | Thông báo, deadline, Dashboard theo vai trò, 6 báo cáo Excel/PDF, tìm kiếm, Audit UI | Chưa bắt đầu | — |
| **Slice 9** | Hardening bảo mật/hiệu năng, Seed Data hoàn chỉnh, E2E Playwright, đóng gói Windows | Chưa bắt đầu | — |

---

## 2. Chi tiết hạng mục đã hoàn thành ở Slice 3

1. **Schema `[Academic]` & EF Core Migration (`20261217100936_InitialAcademicCatalogAndCourseOfferings`):**
   - Khởi tạo 7 bảng nghiệp vụ trong `[Academic]`: `AcademicYears`, `Semesters`, `Subjects`, `CourseOfferings`, `CourseOfferingLecturers`, `CourseOfferingStudents`, `CourseOfferingRosterHistories`.
   - Tuân thủ nghiêm ngặt phạm vi ngoài hệ thống (`SOURCE_REQUIREMENTS.md` Mục 3.2): `Subjects` và `CourseOfferings` **không** lưu số tín chỉ, số tiết lý thuyết/thực hành hay GPA; chỉ lưu cờ `DefaultHasPractice` / `HasPractice` để xác định công thức điểm `BP` 3 cột hay 4 cột (`FR-GR-007`).
   - Cài đặt **Filtered Unique Indexes & Ràng buộc dữ liệu trên SQL Server**:
     - `UX_CourseOfferings_Semester_Subject_Class`: chống mở trùng một môn học cho cùng một lớp (`PLATOON` hoặc `CUSTOM`) trong cùng học kỳ.
     - `UX_CourseOfferingLecturers_SingleMain` (`WHERE [Role] = 'Main' AND [IsActive] = 1`): khóa cứng mỗi Học phần chỉ có đúng **1 Giảng viên chính** hiệu lực tại mọi thời điểm (`FR-ACA-003`), cho phép gán nhiều Giảng viên hỗ trợ và giữ nguyên lịch sử khi thay đổi phân công.
     - `UX_CourseOfferingStudents_Course_Student`: bảo đảm mỗi học viên có một dòng snapshot duy nhất trên mỗi Học phần (rút tên chuyển sang `EnrollmentStatus = Removed`, tuyệt đối không xóa vật lý).
2. **Nghiệp vụ Danh mục Học thuật, Mở Học phần, Snapshot Roster Cô lập & Máy trạng thái 7 Bước:**
   - **Năm học – Học kỳ – Môn học:** Kiểm soát ngày Học kỳ nằm trọn trong Năm học, tự động gỡ cờ hiện hành cũ khi đặt `IsCurrent = true`, hỗ trợ tự sinh mã Môn học duy nhất khi để trống (`FR-DATA-009`), chặn xóa mềm Môn học đã từng mở Học phần.
   - **Mở Học phần (`QLĐT` độc quyền theo `FR-ACA-001`, `OD-002`):** Hỗ trợ mở theo cả lớp `PLATOON` và lớp `CUSTOM` (`FR-ACA-002`), xem trước danh sách học viên đương nhiệm (`PreviewClassCurrentRosterQuery`), chụp **Snapshot Roster** tại thời điểm mở với số thứ tự `STT` cố định theo khóa sắp xếp họ tên tiếng Việt (`FR-ACA-004`).
   - **Cô lập tuyệt đối Snapshot Roster trước biến động chuyển lớp (`FR-ACA-006`, `FR-ACA-007`):** Khi học viên chuyển lớp `PLATOON` sau thời điểm mở học phần, các học phần đã mở trước đó giữ nguyên học viên trong snapshot kèm cảnh báo đối chiếu lớp hiện tại (`HasTransferredPlatoonSinceSnapshot`), còn các học phần mở mới tự động lấy theo lớp mới.
   - **Chỉnh sửa Roster có kiểm soát (`FR-ACA-005`):** Chỉ `QLĐT` và `PQLHV` được thêm/rút/khôi phục học viên trên roster với lý do bắt buộc, ghi đầy đủ vào `CourseOfferingRosterHistories` và `[Audit].[AuditLogs]`.
   - **Đồng bộ `Data Scope` Liên Schema & Phân quyền Đọc:** Khi phân công hoặc cập nhật Giảng viên cho Học phần, hệ thống tự động cấp/thu hồi `UserDataScope(DataScopeType.CourseOffering)` trong `[Identity]` trên cùng giao dịch SQL nguyên tử; đồng thời mở rộng `PersonnelService` để `GIANG_VIEN` xem được hồ sơ các học viên đang thuộc Học phần mình giảng dạy (`04_RBAC_PERMISSION_MATRIX` L45).
   - **Vòng đời 7 trạng thái & Theo dõi nợ điểm cá nhân (`FR-ACA-008`, `FR-ACA-009`, `08_OPEN_DECISIONS` L28):** Kiểm soát chặt chẽ luồng `DRAFT -> OPEN -> TEACHING -> EXAMINATION -> FINALIZING -> COMPLETED -> CLOSED`; cho phép Học phần đạt `COMPLETED`/`CLOSED` ngay cả khi có học viên mang trạng thái `IncompleteDebt` (Còn nợ điểm), và khóa bất biến Học phần khi đã chuyển sang `CLOSED`.
3. **Hai màn hình Giao diện Nghiệp vụ trên Blazor Interactive Server:**
   - `/hoc-thuat/nam-hoc-va-mon-hoc`: Quản lý Năm học, Học kỳ và Danh mục Môn học theo Khoa phụ trách.
   - `/hoc-thuat/hoc-phan`: Mở Học phần mới kèm bảng xem trước & chọn học viên chụp Snapshot Roster, cập nhật phân công Giảng viên chính/hỗ trợ, chuyển trạng thái vòng đời 7 bước, thêm/rút/khôi phục học viên trong Roster, cập nhật trạng thái hoàn thành/nợ điểm từng học viên và tra cứu Nhật ký biến động Roster.
4. **Development Demo Seed Data (`AcademicDemoSeeder`):**
   - Khởi tạo nhất quán ở môi trường `Development` (không chạy ở `Production`): 2 Năm học (`2025-2026`, `2026-2027`), 3 Học kỳ, 4 Môn học và 3 Học phần mẫu (2 mở theo `PLATOON` `B1-D48`/`B2-D48`, 1 mở theo `CUSTOM` `ANH-N1-D48`) khớp trực tiếp với `DemoCourseOfferingId` của tài khoản `giangvien_01`.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 3
1. Chạy `dotnet test QuanLyThi_ASET.sln` (`68/68 Passed`).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/nam-hoc-va-mon-hoc` thêm Môn học mới (có thể bỏ trống Mã môn để hệ thống tự sinh); vào `/hoc-thuat/hoc-phan` bấm **"Mở học phần mới"**, chọn Học kỳ + Môn học + Lớp (`PLATOON` hoặc `CUSTOM`) để xem trước danh sách học viên trước khi chốt Snapshot Roster, đổi phân công giảng viên và chuyển trạng thái vòng đời học phần.
   - Đăng nhập `pqlhv_demo` (`Aset@2026`) → vào `/nhan-su/hoc-vien` chuyển lớp một học viên từ `B1-D48` sang `B2-D48`, sau đó sang `/hoc-thuat/hoc-phan` mở chi tiết học phần `HP-ATPM-261-B1` để kiểm chứng học viên vẫn nằm nguyên trong Snapshot Roster kèm nhãn đối chiếu lớp hiện tại, và thử bổ sung/rút học viên với lý do bắt buộc.
   - Đăng nhập `giangvien_01`, `khoa_cntt`, `chunhiem_b1`, `hocvien_01` (`Aset@2026`) → vào `/hoc-thuat/hoc-phan` kiểm chứng mỗi vai trò chỉ nhìn thấy đúng các Học phần và phạm vi Roster được phân quyền.
