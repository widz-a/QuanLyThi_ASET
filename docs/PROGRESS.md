# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 24/12/2026 (Hoàn thành **Slice 3B – Sổ đầu bài điện tử** – `DEC-ADR-018`)  
**Slice hiện tại:** Hoàn thành **Slice 3B** – Sẵn sàng chuyển sang **Slice 3C (Tổng hợp chuyên cần theo học viên / Course Offering)**

---

## 1. Tổng hợp trạng thái các Vertical Slices (theo Documentation Pack v1.5)

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 63/63 tests xanh; Migration `[Personnel]` hoàn tất |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 68/68 tests xanh; Migration `[Academic]` cơ sở hoàn tất |
| **Slice 3A** | Quản lý thời khóa biểu/lịch giảng dạy, kiểm tra xung đột 4 chiều, tiến độ tiết kế hoạch và lịch sử thay đổi | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 90/90 tests xanh; Migration `AddTeachingScheduleAndChangeHistory` hoàn tất |
| **Slice 3B** | Sổ đầu bài điện tử, xác nhận 2 tầng, giám sát 4 nhóm cảnh báo, mở lại có kiểm soát theo phiên bản & xuất Excel/PDF | **Hoàn thành (24/12/2026)** | Build 0 warnings/0 errors; **95/95 tests xanh**; Migration `AddActualLessonsAndElectronicClassJournals` hoàn tất |
| **Slice 3C** | Tổng hợp chuyên cần theo học viên/Course Offering (`> 20%` tổng số tiết kế hoạch của Học phần) | Chờ triển khai | Bước tiếp theo (đã hoàn thiện `AttendanceEligibilityEvaluator` + `.ToEligibilitySessionEntry(...)`) |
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
   - **Theo dõi số tiết & Tiến độ giảng dạy (`FR-TT-006`, `FR-TT-007`):** Thống kê theo từng Học phần gồm định mức kế hoạch (`TargetPlannedPeriods`), số tiết đã xếp lịch (`ScheduledPlannedPeriods`), số tiết thực tế đã xác nhận (tích hợp trực tiếp từ Slice 3B) và số tiết còn thiếu (`RemainingPeriods`).
3. **Phân quyền RBAC + Data Scope (`DEC-ADR-016` / `OQ-02`):**
   - Bổ sung 2 mã quyền `Academic.Schedule.View` và `Academic.Schedule.Manage` (tổng danh mục nâng lên 41 quyền ở Slice 3A).
   - Chỉ `QLĐT` giữ mặc định `Academic.Schedule.Manage`; `GIANG_VIEN` xem lịch các học phần mình dạy **cộng thêm các buổi dạy thay riêng lẻ** được phân công cho mình; `KHOA` xem theo khoa; `CHU_NHIEM` xem theo lớp được giao; `HOC_VIEN` xem lịch các học phần mình theo học (và ẩn danh sách mã học viên khác trong lịch sử đổi lịch); `ADMIN` kỹ thuật và `COI_THI` không có quyền truy cập thời khóa biểu.
4. **Giao diện Nghiệp vụ `/hoc-thuat/thoi-khoa-bieu` & Development Seeder:**
   - Cung cấp bảng lịch trực quan 7 ngày trong tuần + lưới chi tiết Tuần/Tháng/Học kỳ, kiểm tra xung đột trực tiếp trước khi lưu, biểu mẫu xếp lịch lặp hàng tuần, đổi phòng/giảng viên, báo nghỉ, xếp lịch bù liên kết buổi gốc, bảng thống kê tiến độ số tiết, công bố TKB và ngăn tra cứu Nhật ký thay đổi lịch.
   - `AcademicDemoSeeder` khởi tạo idempotent ở `Development` thời khóa biểu cho cả 3 học phần mẫu (`HP-ATPM-261-B1`, `HP-DTSO-261-B2`, `HP-TACN-261-N1`), bao gồm cả kịch bản dời lịch & học bù mẫu.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 3A
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`95/95 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/thoi-khoa-bieu`, chuyển đổi giữa chế độ **Theo Tuần / Theo Tháng / Theo Học kỳ**; bấm **"Xếp buổi học dự kiến"**, thử chọn trùng phòng `P.201` hoặc trùng khung tiết với lớp `CUSTOM` Tiếng Anh để xem cảnh báo xung đột trực tiếp; thử sửa phòng, báo nghỉ, xếp lịch bù và mở **"Lịch sử đổi lịch"** để kiểm tra snapshot trước/sau + số học viên ảnh hưởng.
   - Đăng nhập `giangvien_01`, `chunhiem_b1`, `khoa_cntt`, `hocvien_01` (`Aset@2026`) → vào `/hoc-thuat/thoi-khoa-bieu` kiểm chứng mỗi vai trò chỉ thấy đúng lịch trong phạm vi Data Scope của mình và không hiển thị các nút chỉnh sửa của `QLĐT`.

---

## 4. Chi tiết hạng mục đã hoàn thành ở Slice 3B

1. **Mở rộng Schema `[Academic]` hoàn toàn bổ sung (`20261224152838_AddActualLessonsAndElectronicClassJournals`):**
   - Bổ sung 6 bảng mới vào `[Academic]`: `ActualLessons`, `ActualLessonLecturers`, `ElectronicClassJournals`, `AttendanceRecords`, `ClassJournalVersionSnapshots`, `ClassJournalConfirmationEvents` (giữ nguyên 100% các bảng của Slice 3 và Slice 3A, không làm thay đổi lịch kế hoạch `ScheduledLessons`).
   - Bảo đảm tách biệt nghiêm ngặt giữa **Buổi học dự kiến** (`ScheduledLesson`) và **Buổi học thực tế / Sổ đầu bài / Điểm danh** (`ActualLesson` + `ElectronicClassJournal` + `AttendanceRecord` – `FR-TT-009`, `FR-TT-010`, `FR-LOG-001..003`, `FR-ATT-002`).
   - Cài đặt Filtered Unique Indexes `UX_ActualLessons_ScheduledLessonId_Active` (mỗi buổi kế hoạch tối đa 1 buổi thực tế đang hoạt động, trong khi vẫn cho phép `ScheduledLessonId = NULL` cho buổi dạy bù/phát sinh ngoài TKB mà không sinh buổi lịch giả), `UX_ElectronicClassJournals_ActualLessonId`, `UX_AttendanceRecords_Journal_Student` và `UX_ClassJournalVersionSnapshots_Journal_Version_Stage`.
2. **Nghiệp vụ Ghi sổ, Điểm danh, Đối chiếu sai lệch & Kiểm soát phương sai số tiết (`FR-LOG-001..010`, `DEC-ADR-018`):**
   - Hỗ trợ ghi nhận buổi dạy từ lịch dự kiến (`ScheduledSlot`) hoặc buổi bù/phát sinh ngoài lịch (`AdHocMakeUp` / `AdHocExtra`), hỗ trợ cả lớp `PLATOON` và lớp `CUSTOM` dựa trên snapshot sĩ số `CourseOfferingStudents`.
   - Kiểm tra chặt chẽ tổng tiết điểm danh của từng học viên (`AttendedPeriods + ExcusedAbsentPeriods + UnexcusedAbsentPeriods == ActualPeriodCount`), phân biệt vắng có phép / không phép và bắt buộc ghi chú khi học viên vắng.
   - Tự động đối chiếu 5 chiều sai lệch so với lịch dự kiến (ngày dạy, khung tiết, tổng số tiết, giảng viên đứng lớp, phòng/địa điểm học theo khóa chuẩn hóa `NormalizedActualLocationKey`) và áp dụng chính sách phương sai số tiết cấu hình hóa `ClassJournal.PeriodVariancePolicy` (bắt buộc nhập giải trình khi vượt ngưỡng tiêu chuẩn).
   - Cung cấp bảng giám sát tập trung 4 nhóm cảnh báo: (1) Buổi lịch đã qua chưa lập sổ (`FR-LOG-007`), (2) Sổ nháp/mở lại chưa xác nhận (`FR-LOG-008`), (3) Sổ có sai lệch so với lịch dự kiến (`FR-LOG-009`), (4) Sổ vượt ngưỡng số tiết hợp lý (`FR-LOG-010`).
   - Kết nối trực tiếp tổng số tiết thực tế đã xác nhận (`ConfirmedActualPeriods` tính ngay từ mốc `LecturerConfirmed` theo `BQ-3B-02` & `BQ-3B-04`) và số tiết nháp (`UnconfirmedDraftActualPeriods`) vào truy vấn tiến độ giảng dạy của Slice 3A.
3. **Xác nhận 2 tầng, Khóa bất biến, Mở lại có kiểm soát & Lưu phiên bản Snapshot (`FR-LOG-004`, `FR-LOG-005`, `FR-LOG-011`, `FR-LOG-012`):**
   - **Tầng 1 (`LecturerConfirmed`):** Chỉ chính Giảng viên trực tiếp đứng lớp (`TaughtByLecturerId`) mới được xác nhận buổi dạy, tự động chụp `ClassJournalVersionSnapshot` bất biến (`v1`) và khóa chỉnh sửa/xóa trực tiếp.
   - **Tầng 2 (`ClassManagerVerified`):** Chủ nhiệm lớp / bộ phận quản lý lớp được phân công kiểm tra xác nhận kèm ghi chú nhận xét và lưu snapshot giai đoạn kiểm tra lớp.
   - **Mở lại có kiểm soát (`Reopened`):** Chỉ `QLĐT` (`Academic.Journal.Reopen`) được mở lại kèm lý do bắt buộc; khi Giảng viên sửa và xác nhận lại sẽ sinh phiên bản mới (`v2, v3...`) mà không ghi đè các snapshot cũ.
4. **Phân quyền RBAC + Data Scope & Xuất báo cáo Excel/PDF (`DEC-ADR-018`, `FR-LOG-013`):**
   - Nâng tổng danh mục hệ thống lên **45 quyền** với 4 quyền mới (`Academic.Journal.View`, `Academic.Journal.WriteConfirm`, `Academic.Journal.VerifyClass`, `Academic.Journal.Reopen`); cấp mặc định quyền xem chỉ đọc cho `BGD` (`BQ-3B-03`) và siết chặt Separation of Duties cho `ADMIN`, `COI_THI`, `HOC_VIEN` và `BGD`.
   - Hỗ trợ kết xuất Sổ đầu bài kèm danh sách học viên vắng ra tệp **Excel (`.xlsx`)** và **PDF (`%PDF-1.4`)** hoàn toàn trên bộ nhớ RAM (không thêm thư viện NuGet mới).
5. **Giao diện Nghiệp vụ `/hoc-thuat/so-dau-bai` & Development Seeder:**
   - Cung cấp trang quản lý Sổ đầu bài điện tử với 7 thẻ chỉ số giám sát, bảng cảnh báo 4 nhóm, bộ lọc đa chiều, hộp thoại lập/sửa sổ kèm bảng điểm danh nhanh toàn lớp, hộp thoại chi tiết đối chiếu Kế hoạch vs Thực tế, dòng thời gian xác nhận/mở lại, trình xem JSON từng phiên bản Snapshot (`v1, v2...`) và nút xuất Excel/PDF.
   - `AcademicDemoSeeder` khởi tạo idempotent dữ liệu mẫu Sổ đầu bài ở `Development` cho cả lớp `PLATOON` và `CUSTOM` (bao gồm sổ đã xác nhận 2 tầng, sổ dạy bù phát sinh, sổ nháp có sai lệch phòng/vượt tiết và lịch sử mở lại `v1 -> v2`).

---

## 5. Hướng dẫn Demo & Kiểm tra Slice 3B
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`95/95 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `giangvien_01` (`Aset@2026`) → vào `/hoc-thuat/so-dau-bai`, bấm **"Ghi sổ đầu bài mới"**, chọn học phần được phân công, chọn buổi từ lịch dự kiến hoặc buổi dạy bù phát sinh, điểm danh học viên, lưu nháp và bấm **"Giảng viên xác nhận"**; kiểm tra việc khóa sửa sau xác nhận.
   - Đăng nhập `chunhiem_b1` (`Aset@2026`) → vào `/hoc-thuat/so-dau-bai`, mở sổ ở trạng thái `GV đã xác nhận` của lớp `B1-D48` và thực hiện **"Chủ nhiệm xác nhận lớp"**.
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/so-dau-bai`, theo dõi 4 nhóm cảnh báo giám sát, xuất báo cáo **Excel / PDF**, mở lại một sổ đã xác nhận kèm lý do bắt buộc để kiểm chứng phiên bản Snapshot `v1` được bảo toàn nguyên vẹn bên cạnh `v2`; đồng thời mở `/hoc-thuat/thoi-khoa-bieu` (tab Tiến độ số tiết) để thấy số tiết thực tế đã xác nhận tự động đồng bộ trực tiếp.
   - Đăng nhập `bgd_demo` (`Aset@2026`) → kiểm chứng quyền xem và xuất báo cáo toàn trường ở chế độ chỉ đọc (`BQ-3B-03`).
