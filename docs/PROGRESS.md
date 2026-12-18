# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 18/12/2026 (Hoàn tất cập nhật quy tắc chuyên cần `20%` – `DEC-ADR-017`)  
**Slice hiện tại:** Hoàn thành **Slice 3A** – Sẵn sàng chuyển sang **Slice 3B (Sổ đầu bài điện tử)**

---

## 1. Tổng hợp trạng thái các Vertical Slices (theo Documentation Pack v1.5)

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 63/63 tests xanh; Migration `[Personnel]` hoàn tất |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 68/68 tests xanh; Migration `[Academic]` cơ sở hoàn tất |
| **Slice 3A** | Quản lý thời khóa biểu/lịch giảng dạy, kiểm tra xung đột 4 chiều, tiến độ tiết kế hoạch và lịch sử thay đổi | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; **90/90 tests xanh**; Migration `AddTeachingScheduleAndChangeHistory` hoàn tất |
| **Slice 3B** | Sổ đầu bài điện tử, xác nhận, mở lại có kiểm soát theo phiên bản | Chờ triển khai | Bước tiếp theo |
| **Slice 3C** | Tổng hợp chuyên cần theo học viên/Course Offering (`> 20%` tổng số tiết kế hoạch của Học phần) | Chưa bắt đầu | Đã hoàn thiện `AttendanceEligibilityEvaluator` ở Domain + Config + Unit Tests |
| **Slice 3D** | Xét tư cách dự thi, Chủ nhiệm phê duyệt cuối cùng và biên bản `ApprovalSnapshot` bất biến | Chưa bắt đầu | — |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm | Chưa bắt đầu | — |
| **Slice 5** | Kỳ thi, ca/phòng thi, lập thí sinh từ `ApprovalSnapshot`, phân phòng tự động, SBD, cán bộ coi thi | Chưa bắt đầu | — |
| **Slice 6** | Điểm danh ca thi, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chưa bắt đầu | — |
| **Slice 7** | Phúc khảo `CP`, duyệt/khóa/công bố và mở khóa bảng điểm | Chưa bắt đầu | — |
| **Slice 8** | Thông báo, deadline, Dashboard theo vai trò, báo cáo Excel/PDF, tìm kiếm, Audit UI | Chưa bắt đầu | — |
| **Slice 9** | Hardening bảo mật/hiệu năng, Seed Data hoàn chỉnh, E2E Playwright, đóng gói Windows | Chưa bắt đầu | — |

---

## 2. Chi tiết hạng mục đã hoàn thành ở Slice 3A

1. **Mở rộng Schema `[Academic]` không phá hủy (`20261217164237_AddTeachingScheduleAndChangeHistory`):**
   - Bổ sung 4 bảng mới vào `[Academic]`: `TeachingSchedules`, `ScheduledLessons`, `ScheduledLessonLecturers`, `ScheduleChangeHistories` (giữ nguyên 100% 7 bảng của Slice 3 và không thêm cột tín chỉ/số tiết vào `Subjects` hay `CourseOfferings` theo `DEC-ADR-016`).
   - Tuân thủ nghiêm ngặt `FR-TT-009`: `TeachingSchedule` và `ScheduledLesson` chỉ đại diện cho kế hoạch dự kiến, hoàn toàn không chứa cột quân số/điểm danh thực tế hay trạng thái sổ đầu bài (được khóa bằng Unit Test reflection).
   - Cài đặt Filtered Unique Indexes `UX_TeachingSchedules_CourseOfferingId`, `UX_ScheduledLessonLecturers_SingleMain` (`WHERE [Role] = 'Main'`) và các Composite Indexes phục vụ kiểm tra trùng lịch theo Giảng viên, Lớp và mã Phòng chuẩn hóa (`NormalizedLocationKey`).
2. **Động cơ Kiểm tra Xung đột 4 Chiều & Nghiệp vụ Điều chỉnh Thời khóa biểu (`FR-TT-001..008`):**
   - **Xem lịch đa chế độ (`FR-TT-001`):** Hỗ trợ chế độ xem **Theo Tuần** (Thứ Hai – Chủ Nhật), **Theo Tháng** và **Theo Học kỳ**.
   - **Phân công Giảng viên chính/hỗ trợ trên buổi học (`FR-TT-002`, `FR-TT-003`):** Kiểm tra giảng viên thuộc danh sách `CourseOfferingLecturers`; nếu điều động/dạy thay bởi giảng viên ngoài danh sách mặc định của Học phần thì bắt buộc xác nhận `IsAuthorizedAssignmentOverride = true` kèm lý do điều động.
   - **Kiểm tra trùng lịch 4 chiều trước khi lưu và trước khi công bố (`FR-TT-005`):**
     1. Trùng lịch Giảng viên (cả `Main` và `Supporting`).
     2. Trùng lịch Lớp học trực tiếp (`ClassId`).
     3. **Trùng lịch Học viên liên lớp (`PLATOON` ↔ `CUSTOM`):** Phát hiện xung đột khi hai học phần mở cho hai lớp khác nhau (ví dụ `B1-D48` và `ANH-N1-D48`) nhưng có chung học viên đang `Active` trong `CourseOfferingStudents`.
     4. Trùng Phòng / Địa điểm học theo mã chuẩn hóa (`NormalizedLocationKey`, ví dụ `" p. 201 "` khớp `"P.201"`).
   - **Điều chỉnh lịch, Nghỉ/Hủy buổi, Lịch học bù/Dạy thay & Lưu vết bất biến (`FR-TT-004`, `FR-TT-008`):**
     - Buổi đã hủy (`Cancelled`) hoặc đã dời sang buổi khác (`RescheduledOut`) được giữ nguyên trong lịch sử và giải phóng ngay phòng/giảng viên/lớp cho lịch khác.
     - Mọi thay đổi đều ghi vào `ScheduleChangeHistories` kèm JSON lịch cũ/lịch mới, người thực hiện, thời điểm, lý do bắt buộc và **snapshot danh sách lớp/học viên đang thuộc học phần tại thời điểm thay đổi**, đồng thời ghi `AuditLogs`.
   - **Theo dõi số tiết & Tiến độ giảng dạy (`FR-TT-006`, `FR-TT-007`):** Thống kê theo từng Học phần gồm định mức kế hoạch (`TargetPlannedPeriods`), số tiết đã xếp lịch (`ScheduledPlannedPeriods`), số tiết thực tế đã xác nhận (sẵn sàng tích hợp trực tiếp từ Slice 3B) và số tiết còn thiếu (`RemainingPeriods`).
3. **Phân quyền RBAC + Data Scope (`DEC-ADR-016` / `OQ-02`):**
   - Bổ sung 2 mã quyền `Academic.Schedule.View` và `Academic.Schedule.Manage` (tổng danh mục nâng lên 41 quyền).
   - Chỉ `QLĐT` giữ mặc định `Academic.Schedule.Manage`; `GIANG_VIEN` xem lịch các học phần mình dạy **cộng thêm các buổi dạy thay riêng lẻ** được phân công cho mình; `KHOA` xem theo khoa; `CHU_NHIEM` xem theo lớp được giao; `HOC_VIEN` xem lịch các học phần mình theo học (và ẩn danh sách mã học viên khác trong lịch sử đổi lịch); `ADMIN` kỹ thuật và `COI_THI` không có quyền truy cập thời khóa biểu.
4. **Giao diện Nghiệp vụ `/hoc-thuat/thoi-khoa-bieu` & Development Seeder:**
   - Cung cấp bảng lịch trực quan 7 ngày trong tuần + lưới chi tiết Tuần/Tháng/Học kỳ, kiểm tra xung đột trực tiếp trước khi lưu, biểu mẫu xếp lịch lặp hàng tuần, đổi phòng/giảng viên, báo nghỉ, xếp lịch bù liên kết buổi gốc, bảng thống kê tiến độ số tiết, công bố TKB và ngăn tra cứu Nhật ký thay đổi lịch.
   - `AcademicDemoSeeder` khởi tạo idempotent ở `Development` thời khóa biểu cho cả 3 học phần mẫu (`HP-ATPM-261-B1`, `HP-DTSO-261-B2`, `HP-TACN-261-N1`), bao gồm cả kịch bản dời lịch & học bù mẫu.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 3A
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`90/90 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/thoi-khoa-bieu`, chuyển đổi giữa chế độ **Theo Tuần / Theo Tháng / Theo Học kỳ**; bấm **"Xếp buổi học dự kiến"**, thử chọn trùng phòng `P.201` hoặc trùng khung tiết với lớp `CUSTOM` Tiếng Anh để xem cảnh báo xung đột trực tiếp; thử sửa phòng, báo nghỉ, xếp lịch bù và mở **"Lịch sử đổi lịch"** để kiểm tra snapshot trước/sau + số học viên ảnh hưởng.
   - Đăng nhập `giangvien_01`, `chunhiem_b1`, `khoa_cntt`, `hocvien_01` (`Aset@2026`) → vào `/hoc-thuat/thoi-khoa-bieu` kiểm chứng mỗi vai trò chỉ thấy đúng lịch trong phạm vi Data Scope của mình và không hiển thị các nút chỉnh sửa của `QLĐT`.
