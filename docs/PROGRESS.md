# QuanLyThi_ASET – Tiến độ Triển khai (PROGRESS)

**Tên project:** `QuanLyThi_ASET`  
**Cập nhật gần nhất:** 30/12/2026 (Hoàn thành **Slice 5** – `DEC-ADR-020`, `DEC-ADR-022`, `DEC-ADR-023`)  
**Slice hiện tại:** Hoàn thành **Slice 5** – Sẵn sàng chuyển sang **Slice 6 (Điểm danh ca thi, biên bản coi thi, đăng ký thi lại/cải thiện, nhập điểm `CP`, `GradeAttempts` và tính điểm tổng kết `HP`)**

---

## 1. Tổng hợp trạng thái các Vertical Slices (theo Documentation Pack v1.5)

| Slice | Phạm vi | Trạng thái | Ghi chú |
|---|---|---|---|
| **Slice 0** | Solution Clean Architecture, cấu hình, logging, error handling, SQL Server, 7 DbContexts nền, UI shell Radzen, migrations đầu tiên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 41/41 tests xanh |
| **Slice 1** | Identity, RBAC, Data Scope, khởi tạo Admin, đăng nhập Static SSR, thu hồi phiên, hồ sơ & lịch sử cá nhân, quản lý tài khoản/vai trò | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 55/55 tests xanh |
| **Slice 2** | Khoa, cán bộ, giảng viên, học viên, lớp (`PLATOON`/`CUSTOM`), membership, chủ nhiệm | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 63/63 tests xanh; Migration `[Personnel]` hoàn tất |
| **Slice 3** | Năm học, học kỳ, môn học, Course Offering, snapshot roster, giảng viên | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 68/68 tests xanh; Migration `[Academic]` cơ sở hoàn tất |
| **Slice 3A** | Quản lý thời khóa biểu/lịch giảng dạy, kiểm tra xung đột 4 chiều, tiến độ tiết kế hoạch và lịch sử thay đổi | **Hoàn thành (17/12/2026)** | Build 0 warnings/0 errors; 90/90 tests xanh; Migration `AddTeachingScheduleAndChangeHistory` hoàn tất |
| **Slice 3B** | Sổ đầu bài điện tử, xác nhận 2 tầng, giám sát 4 nhóm cảnh báo, mở lại có kiểm soát theo phiên bản & xuất Excel/PDF | **Hoàn thành (24/12/2026)** | Build 0 warnings/0 errors; 95/95 tests xanh; Migration `AddActualLessonsAndElectronicClassJournals` hoàn tất |
| **Slice 3C** | Tổng hợp chuyên cần theo học viên/Course Offering (`> 20%` tổng số tiết kế hoạch), thống kê, cảnh báo & xuất Excel/PDF | **Hoàn thành (25/12/2026)** | Build 0 warnings/0 errors; 107/107 tests xanh; Migration `AddStudentCourseAttendanceSummaries` hoàn tất |
| **Bổ sung Slice 1–2** | Quy tắc quản lý tài khoản, vai trò, phạm vi dữ liệu, liên kết hồ sơ giảng viên và phạm vi xem hồ sơ học viên | **Hoàn thành (26/12/2026)**, theo `DEC-ADR-022` | Build 0 warnings/0 errors; **198/198 tests xanh**; không có migration mới |
| **Bổ sung Slice 3A** | Kiểm tra trùng lịch khi nhiều người lưu cùng lúc (`FR-TT-005`) | **Hoàn thành (27/12/2026)** | Build 0 warnings/0 errors; **209/209 tests xanh**; không có migration mới |
| **Slice 3D** | Xét tư cách dự thi, Chủ nhiệm phê duyệt cuối cùng và biên bản `ApprovalSnapshot` bất biến | **Hoàn thành (29/12/2026)** | Build 0 warnings/0 errors; 132/132 tests xanh; Migration `AddExamEligibilityReviewsAndImmutableSnapshots` hoàn tất |
| **Slice 4** | Điểm thành phần (`KTTX/TH/GHP`), xác nhận khoa, yêu cầu sửa điểm & nối trực tiếp `BP` sang Xét tư cách dự thi | **Hoàn thành (29/12/2026)** | Build 0 warnings/0 errors; **148/148 tests xanh**; Migration `[Grade]` `InitialComponentGradesAndCorrectionWorkflow` hoàn tất |
| **Slice 5** | Kỳ thi, ca/phòng thi, lập thí sinh từ `ApprovalSnapshot`, phân phòng tự động, SBD, cán bộ coi thi | **Hoàn thành (30/12/2026)** | Build 0 warnings/0 errors; **264/264 tests xanh**; Migration `[Examination]` `InitialExaminationSchedulingAndAllocation` hoàn tất |
| **Slice 6** | Điểm danh ca thi, biên bản, nhập `CP`, attempts, công thức `HP`, thi lại/cải thiện/bổ sung | Chờ triển khai | Bước tiếp theo |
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
     3. **Trùng lịch Học viên liên lớp (`PLATOON` ↔ `CUSTOM`):** Phát hiện xung đột khi hai học phần mở cho hai lớp khác nhau (ví dụ `B8-D14` và `NN1-N1-D14`) nhưng có chung học viên đang `Active` trong `CourseOfferingStudents`.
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
   - `AcademicDemoSeeder` khởi tạo idempotent ở `Development` thời khóa biểu cho 4 học phần mẫu (`HP-CTDL-261-B8`, `HP-PTTKHT-261-B7`, `HP-NN1-261-N1`, `HP-NN1-261-N2`), bao gồm lịch cho cả hai nhóm CUSTOM Ngoại ngữ 1 và kịch bản dời lịch & học bù mẫu.

---

## 3. Hướng dẫn Demo & Kiểm tra Slice 3A
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`95/95 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/thoi-khoa-bieu`, chuyển đổi giữa chế độ **Theo Tuần / Theo Tháng / Theo Học kỳ**; bấm **"Xếp buổi học dự kiến"**, thử chọn trùng phòng `P.201` hoặc trùng khung tiết với lớp `CUSTOM` Ngoại ngữ 1 để xem cảnh báo xung đột trực tiếp; thử sửa phòng, báo nghỉ, xếp lịch bù và mở **"Lịch sử đổi lịch"** để kiểm tra snapshot trước/sau + số học viên ảnh hưởng.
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
   - Đăng nhập `chunhiem_b1` (`Aset@2026`) → vào `/hoc-thuat/so-dau-bai`, mở sổ ở trạng thái `GV đã xác nhận` của lớp `B8-D14` và thực hiện **"Chủ nhiệm xác nhận lớp"**.
   - Đăng nhập `qldt_demo` (`Aset@2026`) → vào `/hoc-thuat/so-dau-bai`, theo dõi 4 nhóm cảnh báo giám sát, xuất báo cáo **Excel / PDF**, mở lại một sổ đã xác nhận kèm lý do bắt buộc để kiểm chứng phiên bản Snapshot `v1` được bảo toàn nguyên vẹn bên cạnh `v2`; đồng thời mở `/hoc-thuat/thoi-khoa-bieu` (tab Tiến độ số tiết) để thấy số tiết thực tế đã xác nhận tự động đồng bộ trực tiếp.
   - Đăng nhập `bgd_demo` (`Aset@2026`) → kiểm chứng quyền xem và xuất báo cáo toàn trường ở chế độ chỉ đọc (`BQ-3B-03`).

---

## 6. Chi tiết hạng mục đã hoàn thành ở Slice 3C

1. **Mở rộng Schema `[Academic]` hoàn toàn bổ sung (`20261225062218_AddStudentCourseAttendanceSummaries`):**
   - Bổ sung bảng `[Academic].[StudentCourseAttendanceSummaries]` kèm khóa duy nhất `UX_StudentCourseAttendanceSummaries_Course_Student` (`CourseOfferingId, StudentId`) và các Composite Indexes tối ưu truy vấn theo Lớp/Trung đội, Học phần và Học viên (giữ nguyên 100% các bảng của Slice 3, 3A và 3B).
   - Tuân thủ tuyệt đối `FR-ATT-002`: **Không tồn tại bất kỳ Command hay phương thức sửa tay tổng chuyên cần độc lập nào** (được kiểm chứng tự động bằng Reflection Unit Test trên cả tầng Domain và tầng Application).
2. **Đồng bộ tự động từ Sổ đầu bài & Quy tắc tỷ lệ vắng `20%` (`FR-ATT-001..007`, `DEC-ADR-017`):**
   - Mọi phép tính chuyên cần đều ủy quyền tập trung qua `AttendanceEligibilityEvaluator` (0 trùng lặp logic):
     - Mẫu số `TotalPlannedPeriods` lấy trực tiếp từ kế hoạch tiết (`TeachingSchedule` / `ScheduledLesson`) của đúng `CourseOfferingId` (ngăn chặn cứng mọi trường hợp trộn dữ liệu giữa các Học phần hoặc giữa các Học viên).
     - Chỉ các buổi Sổ đầu bài đã xác nhận (`LecturerConfirmed` / `ClassManagerVerified`) mới cộng vào tổng tiết có mặt/vắng chính thức; các buổi `Draft` / `Reopened` được hiển thị tách riêng ở chỉ số buổi chưa xác nhận.
     - Áp dụng chính xác ranh giới `AttendanceRate = EvaluatedAbsentPeriods / TotalPlannedPeriods <= 20%` (bao gồm biên đúng `20%` vẫn **Đạt**; `> 20%` **Không đủ điều kiện**; `TotalPlannedPeriods <= 0` chuyển trạng thái **Chờ bổ sung tiết kế hoạch**, tuyệt đối không âm thầm coi là Đạt).
     - Giữ nguyên khả năng cấu hình hóa cách tính tiết vắng có lý do (`IncludeExcusedAbsences`) qua `BusinessConfigurations` (`Eligibility.AttendanceRule`).
   - Tự động đồng bộ tức thời ngay trong giao dịch khi xác nhận / mở lại / cập nhật Sổ đầu bài (`IAttendanceSummarySynchronizer`) và tự động đối soát khi có thay đổi định mức tiết kế hoạch, roster hoặc cấu hình quy tắc.
3. **Cảnh báo bất thường, Thống kê đa chiều & Xuất Excel/PDF (`FR-ATT-003..005`):**
   - Cảnh báo chủ động 4 mức: Vượt ngưỡng `> 20%` (cấm thi), Tiệm cận ngưỡng (`15%–20%`), Có tiết vắng không lý do, và Học phần thiếu tổng số tiết kế hoạch.
   - Thống kê chuyên cần nhóm theo **Học phần**, **Lớp / Trung đội (`PLATOON` & `CUSTOM`)** và **Khoa chuyên môn**.
   - Xuất báo cáo tổng hợp chuyên cần kèm sheet thống kê theo lớp ra **Excel (`.xlsx`)** và **PDF (`%PDF-1.4`)** trên RAM có ghi `AuditLogs` (`ATTENDANCE_REPORT_EXPORTED`).
4. **Phân quyền RBAC + Data Scope & Giao diện `/hoc-thuat/chuyen-can`:**
   - Bổ sung mã quyền `Academic.Attendance.View` (nâng danh mục lên **46 quyền**): cấp cho `BGD`, `QLDT`, `PQLHV`, `KHOA`, `CHU_NHIEM`, `GIANG_VIEN` và `HOC_VIEN` (chặn `ADMIN` kỹ thuật và `COI_THI`).
   - Cô lập nghiêm ngặt Data Scope: đặc biệt vai trò `HOC_VIEN` hoạt động ở chế độ cá nhân (`IsStudentSelfView`), chỉ xem được duy nhất hồ sơ chuyên cần và lịch sử từng buổi học của chính mình, chặn `403 Forbidden` nếu truy vấn sang học viên khác cùng lớp.

---

## 7. Hướng dẫn Demo & Kiểm tra Slice 3C
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`107/107 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web` và truy cập `/hoc-thuat/chuyen-can`:
   - Đăng nhập `qldt_demo` hoặc `pqlhv_demo` (`Aset@2026`) → xem 5 thẻ KPI chuyên cần, bảng cảnh báo bất thường, chuyển qua lại giữa tab **Hồ sơ chi tiết theo Học viên** và tab **Thống kê theo Học phần / Lớp – Trung đội / Khoa**, bấm **"Chi tiết buổi"** để đối chiếu lịch sử điểm danh từng buổi từ Sổ đầu bài, và bấm **"Xuất Excel (.xlsx)"** / **"Xuất PDF"**.
   - Đăng nhập `chunhiem_b1`, `khoa_cntt`, `giangvien_01` (`Aset@2026`) → kiểm chứng phạm vi dữ liệu chuyên cần theo đúng lớp chủ nhiệm / khoa / học phần giảng dạy.
   - Đăng nhập `hocvien_01` (`Aset@2026`) → vào `/hoc-thuat/chuyen-can` để kiểm chứng giao diện **Hồ sơ Chuyên cần Cá nhân** chỉ hiển thị dữ liệu của riêng `hocvien_01`.

---

## 8. Bổ sung cho Slice 1–2: Quy tắc quản lý tài khoản (`DEC-ADR-022`)

1. **Đã hoàn thành:**
   - Đặt lại mật khẩu, khóa/mở tài khoản, đổi vai trò và phạm vi dùng chung `AccountDelegationPolicy`, kiểm tra ở phía server.
   - Biểu mẫu Phân quyền giữ nguyên các phạm vi không được chỉnh sửa, cho phép thêm hoặc gỡ từng phạm vi.
   - Tài khoản nhân sự được lưu khi chưa có phạm vi; biểu mẫu không tự gán phạm vi `Toàn Học viện`.
   - Cấp tài khoản từ hồ sơ tự gán phạm vi theo phân công đã ghi nhận.
   - Liên kết tài khoản và chuyển khoa của hồ sơ giảng viên áp dụng cùng thẩm quyền quản lý tài khoản.
   - Học viên xem hồ sơ của chính mình; Chủ nhiệm xem hồ sơ học viên các lớp được phân công.
2. **Việc còn lại:** Không có. `DEC-ADR-022` (gồm `OD-008`) đã được Nhóm trưởng phê duyệt ngày 26/12/2026.

---

## 9. Chi tiết hạng mục đã hoàn thành ở Slice 3D

1. **Mở rộng Schema `[Academic]` hoàn toàn bổ sung (`20261229050838_AddExamEligibilityReviewsAndImmutableSnapshots`):**
   - Bổ sung 5 bảng mới vào `[Academic]`: `ExamEligibilityApprovalRecords`, `ExamEligibilityAssessments`, `ExamEligibilityWorkflowHistories`, `ApprovalSnapshots`, `ApprovalSnapshotStudentItems` (giữ nguyên 100% các bảng của Slice 3, 3A, 3B và 3C).
   - Cài đặt Filtered Unique Index `UX_ExamEligibilityApprovalRecords_SingleOpenDraftOrPending` đảm bảo tại một thời điểm mỗi `CourseOffering` chỉ có tối đa 1 biên bản đang mở (`Draft` / `PendingApproval` / `Returned`), cùng các khóa duy nhất `UX_ExamEligibilityApprovalRecords_Course_Version`, `UX_ApprovalSnapshots_ApprovalRecordId` và `UX_ApprovalSnapshots_Course_Version`.
   - Khóa bất biến cứng `ApprovalSnapshots` và `ApprovalSnapshotStudentItems` ở cả 2 lớp: (1) Domain write-once không có bất kỳ public setter hay hàm sửa/xóa nào (được kiểm chứng tự động bằng Reflection Unit Test), và (2) `AcademicDbContext.EnforceImmutableApprovalSnapshots()` chặn mọi `EntityState.Modified` / `EntityState.Deleted` với mã lỗi `APPROVAL_SNAPSHOT_IMMUTABLE`.
2. **Động cơ Phân loại 3 Nhóm (`Eligible` / `Ineligible` / `NeedsData`) Không Cho Phép Vượt Rào Thủ Công (`FR-ELG-001..004`, `FR-EX-016`):**
   - Tập trung hóa toàn bộ quy tắc tại `ExamEligibilityEvaluator` kết hợp ủy quyền 100% phép tính chuyên cần cho `AttendanceEligibilityEvaluator` (0 trùng lặp logic tính tỷ lệ vắng `20%`).
   - Đọc điểm bộ phận (`BP`) qua cổng `IComponentGradeReadProvider` (`DEC-ADR-016 PROP-1.3`): khi học phần chưa có điểm `BP` hoặc điểm `BP` chưa được Khoa xác nhận thì học viên (nếu chưa vi phạm điều kiện cứng khác) bắt buộc phân loại vào **`NeedsData` (Chờ bổ sung dữ liệu)**, tuyệt đối không âm thầm coi là `Ineligible` hay `Eligible` (`FR-ELG-003`).
   - Kiểm tra đồng thời trạng thái học tập (`Studying`), tính đầy đủ của Sổ đầu bài đã xác nhận (cảnh báo sổ nháp/mở lại hoặc buổi lịch đã qua chưa lập sổ -> `NeedsData`), thiếu tổng tiết kế hoạch (`TotalPlannedPeriods <= 0` -> `NeedsData`), và danh sách điều kiện bổ sung cấu hình hóa `Eligibility.DefaultRules`.
   - Ghi chú đối chiếu (`ReviewerComparisonNote`) chỉ lưu văn bản giải trình trong giai đoạn `Draft`/`Returned`, hoàn toàn không làm thay đổi kết luận `Classification` (`FR-EX-016`).
3. **Luồng Chủ nhiệm lớp Phê duyệt Cuối cùng, Bản chốt `ApprovalSnapshot` & Đánh phiên bản Xét lại (`FR-ELG-004..011`, `FR-EX-015`):**
   - Thực thi chặt điều kiện tiên quyết `NeedsDataCount == 0` trước khi Chủ nhiệm lớp phê duyệt cuối cùng (`ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA`); nếu còn thiếu dữ liệu nguồn, Chủ nhiệm lớp trả lại kèm lý do bắt buộc (`Returned`).
   - Xác thực thẩm quyền Chủ nhiệm lớp đa lớp ở tầng máy chủ (`FR-ELG-006`): người duyệt phải có quyền `Academic.Eligibility.Approve`, có `ClassId` trong `DataScope.HomeroomClassIds` **và** đang giữ bản ghi `[Personnel].[HomeroomAssignments]` còn hiệu lực (`EndAt == null`) trên đúng lớp của Học phần (hỗ trợ đồng nhất cả lớp `PLATOON` và lớp `CUSTOM`).
   - Ngay khi phê duyệt, đóng băng nguyên tử `ApprovalSnapshot` + `ApprovalSnapshotStudentItems` kèm mã kiểm chứng toàn vẹn `IntegrityHashSha256` (`SHA-256`), đẩy sự kiện bền vững `OutboxMessage` (`EXAM_ELIGIBILITY_APPROVED_BY_HOMEROOM`) và ghi `AuditLog`.
   - Mọi thay đổi dữ liệu nguồn sau khi duyệt (mở lại Sổ đầu bài, đổi trạng thái học viên...) không làm biến đổi biên bản và `ApprovalSnapshot` đã chốt (`FR-ELG-009`). Khi cần xét lại, `QLĐT` khởi tạo phiên bản mới (`VersionNumber + 1`) liên kết `PreviousApprovalRecordId` kèm lý do bắt buộc; khi bản mới được Chủ nhiệm duyệt, bản cũ chuyển sang `Superseded` nhưng vẫn giữ nguyên vẹn `ApprovalSnapshot` lịch sử, đồng thời `IEligibilityApprovedCandidateProvider` tự động cung cấp danh sách thí sinh `Eligible` từ bản `Approved` mới nhất cho Slice 5 (`FR-ELG-010`).
4. **Phân quyền RBAC (49 quyền), Xuất Excel/PDF & Giao diện Tiếng Việt `/hoc-thuat/xet-tu-cach-du-thi`:**
   - Bổ sung 3 mã quyền mới (`Academic.Eligibility.View`, `Academic.Eligibility.Manage`, `Academic.Eligibility.Approve`, nâng tổng danh mục lên **49 quyền**): **`CHU_NHIEM`** đảm nhiệm trọn vẹn khâu xét và duyệt tư cách dự thi trong đúng phạm vi lớp đang giữ phân công Chủ nhiệm còn hiệu lực (`HomeroomAssignments` với `EndAt == null`, cả `PLATOON` và `CUSTOM`), bao gồm chủ động lập biên bản, tổng hợp lại dữ liệu, ghi chú đối chiếu, lập phiên bản xét lại và **phê duyệt chốt 1 bước** (`ApprovalSnapshot`) ngay khi đủ dữ liệu nguồn; **`QLDT`** chỉ giữ quyền xem/theo dõi (`View`) toàn Học viện (tách biệt nhiệm vụ, không lập hay phê duyệt tư cách dự thi) và tiếp nhận danh sách thí sinh đã chốt qua `IEligibilityApprovedCandidateProvider` ở Slice 5 để tạo phòng thi, ấn định lịch thi.
   - Xuất biên bản xét tư cách dự thi ra **Excel (`.xlsx`)** và **PDF (`%PDF-1.4`)** trực tiếp từ `ApprovalSnapshot` đã đóng băng khi biên bản đã được phê duyệt (`FR-ELG-007`).
   - Xây dựng giao diện tiếng Việt dễ sử dụng tại `/hoc-thuat/xet-tu-cach-du-thi` (kèm cảnh báo nổi bật nếu lớp chưa được phân công Chủ nhiệm đương nhiệm).

---

## 10. Hướng dẫn Demo & Kiểm tra Slice 3D
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`132/132 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web` và truy cập `/hoc-thuat/xet-tu-cach-du-thi`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → xem 5 thẻ chỉ số tổng quan, mở chi tiết biên bản đã chốt `BBTC-HP-CTDL-261-B8-V1`, bấm **"Xem bản chốt đã phê duyệt"** để kiểm tra chữ ký Chủ nhiệm lớp + mã kiểm chứng toàn vẹn `SHA-256`, bấm **"Xuất Excel (.xlsx)"** / **"Xuất PDF"**, hoặc thử bấm **"Lập phiên bản xét lại mới"** để thấy hệ thống sinh `Phiên bản 2` trong khi giữ nguyên bản chốt `Phiên bản 1`.
   - Mở biên bản nháp `BBTC-HP-PTTKHT-261-B7-V1` → thêm ghi chú đối chiếu, bấm **"Gửi Chủ nhiệm lớp phê duyệt"**.
   - Đăng nhập `chunhiem_b1` (`Aset@2026`) → kiểm chứng phạm vi chỉ hiển thị biên bản của Trung đội `B8-D14`, rà soát/trả lại yêu cầu bổ sung khi còn học viên thiếu dữ liệu hoặc phê duyệt chính thức khi đủ dữ liệu nguồn.


---

## 11. Chi tiết hạng mục đã hoàn thành ở Slice 4

1. **Khởi tạo Schema `[Grade]` đầu tiên (`20261229150456_InitialComponentGradesAndCorrectionWorkflow`):**
   - Khởi tạo 5 bảng nghiệp vụ trên `GradeDbContext` (`[Grade]`): `GradeSheets`, `GradeEntries`, `GradeChangeHistories`, `GradeCorrectionRequests`, `GradeCorrectionRequestItems` với kiểu số `decimal(4,2)` chính xác tuyệt đối và `rowversion` kiểm soát đồng thời.
   - Thiết lập các Filtered Unique Indexes: `UX_GradeSheets_Code`, `UX_GradeSheets_CourseOfferingId`, `UX_GradeEntries_Sheet_Student`, `UX_GradeCorrectionRequests_SingleOpenPerSheet` (tại một thời điểm mỗi bảng điểm chỉ có tối đa 1 phiếu yêu cầu sửa điểm đang mở) và `UX_GradeCorrectionRequestItems_Request_Entry`.
   - Khóa bất biến cứng bảng nhật ký `GradeChangeHistories` ngay tại `GradeDbContext.EnforceImmutableGradeChangeHistories()` (`GRADE_HISTORY_IMMUTABLE` – `FR-GR-006`, SRS Mục 4 `#7 & #10`).
2. **Quy tắc Điểm bậc `0,5`, Công thức `BP` & Thẩm quyền Ngang nhau cho Giảng viên Chính và Hỗ trợ (`FR-GR-001..012`, `DEC-ADR-019`):**
   - **Kiểm tra bậc `0,5` nghiêm ngặt (`1B` – `DEC-ADR-019 #2`):** Mọi điểm `KTTX`, `TH`, `GHP` nhập từ giao diện hoặc từ tệp Excel `.xlsx` đều bắt buộc nằm trong `[0,0 .. 10,0]` và chia hết cho `0,5` (`0,0; 0,5; 1,0 ... 10,0`); từ chối rõ ràng mọi số lẻ sai bậc (không âm thầm làm tròn dữ liệu thô). Ô trống luôn giữ nguyên `NULL` (tuyệt đối không tự gán `0`).
   - **Tự động tính `BP` làm tròn bậc `0,5` (`FR-GR-007`, `FR-GR-009..012`):** Học phần có thực hành tính `BP = Làm tròn 0,5 của (KTTX + TH + 2*GHP) / 4`; học phần không thực hành cấm nhập `TH` và tính `BP = Làm tròn 0,5 của (KTTX + 2*GHP) / 3`; xác định điều kiện `BP >= 5,0`.
   - **Thẩm quyền ngang nhau giữa Giảng viên chính và Giảng viên hỗ trợ (`2B` – `DEC-ADR-019 #3`):** Cả `Main` và `Supporting` đang giữ phân công hiệu lực trong `CourseOfferingLecturers` đều có quyền mở bảng điểm, nhập điểm trực tiếp, tải mẫu / nhập tệp Excel `.xlsx`, gửi Khoa xác nhận và lập phiếu yêu cầu sửa điểm sau xác nhận; giảng viên không được phân công (kể cả cùng Khoa) bị chặn `403 Forbidden`.
3. **Xác nhận Khoa, Quy trình 3 Bên Mở khóa Sửa điểm Có Chọn Lọc & Tra cứu Cá nhân Học viên (`FR-GR-004..006`, `FR-GR-022`, `DEC-ADR-019 #4`, `DEC-ADR-020 #1`):**
   - Khoa chuyên môn quản lý môn học kiểm tra bảng điểm để **Xác nhận chính thức** (`FacultyConfirmed`, tự động tăng `ConfirmationVersion`) hoặc **Trả lại Giảng viên chỉnh sửa** kèm lý do bắt buộc (`FacultyReturned`).
   - **Mở khóa có chọn lọc theo từng học viên (`DEC-ADR-020 #1`):** Khi bảng điểm đã được Khoa xác nhận cần sửa điểm, Giảng viên lập `GradeCorrectionRequest` chọn đích danh học viên kèm lý do bắt buộc -> Khoa xem xét đồng ý/từ chối -> Phòng `QLĐT` (`Grades.Sheet.LockUnlock`) phê duyệt kèm lý do bắt buộc. Khi `QLĐT` duyệt mở khóa, **chỉ đúng các dòng `GradeEntry` của những học viên nằm trong phiếu được mở khóa (`IsUnlockedForCorrection = true`, `IsFacultyConfirmed = false`)**, trong khi toàn bộ học viên còn lại trên bảng điểm giữ nguyên `IsFacultyConfirmed = true` và bị khóa không cho sửa (`GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST`).
   - **Cổng tra cứu cá nhân Học viên (`3A` – `DEC-ADR-019 #4`, `FR-GR-022`):** Học viên (`HOC_VIEN`) chỉ nhìn thấy điểm thành phần `KTTX / TH / GHP / BP` của riêng mình đối với những dòng đang có `IsFacultyConfirmed == true`, chặn `403` mọi truy vấn danh sách bảng điểm cả lớp.
4. **Kết nối Trực tiếp `GradeModuleComponentGradeReadProvider` sang Xét tư cách dự thi Slice 3D & Xuất Excel/PDF:**
   - Thay thế hoàn toàn `PreGradeModuleComponentGradeReadProvider` bằng `GradeModuleComponentGradeReadProvider` đọc trực tiếp `(RoundedBp, IsFacultyConfirmed)` từ `[Grade].[GradeEntries]` mà không phải sửa bất kỳ dòng mã nào của Slice 3D; bảo toàn nguyên vẹn mọi `ApprovalSnapshot` lịch sử đã đóng băng.
   - Hỗ trợ tải tệp mẫu Excel `.xlsx`, nhập điểm hàng loạt từ Excel `.xlsx` (`ClosedXML`), xuất bảng điểm ra **Excel (`.xlsx`)** và **PDF (`%PDF-1.4`)**, cùng giao diện tiếng Việt thân thiện tại `/diem/diem-thanh-phan` và dữ liệu mẫu `GradeDemoSeeder` ở `Development`.

---

## 12. Hướng dẫn Demo & Kiểm tra Slice 4
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`148/148 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web` và truy cập `/diem/diem-thanh-phan`:
   - Đăng nhập `giangvien_01` (`Aset@2026`) → chọn lớp học phần được phân công để nhập điểm theo bậc `0,5`, tải tệp mẫu Excel `.xlsx` / nhập điểm từ Excel, gửi Khoa xác nhận, hoặc lập **Phiếu yêu cầu sửa điểm sau xác nhận** trên bảng điểm đã chốt.
   - Đăng nhập `khoa_cntt` (`Aset@2026`) → kiểm tra, trả lại hoặc xác nhận chính thức bảng điểm thuộc Khoa K12, và duyệt bước 1 các phiếu yêu cầu sửa điểm.
   - Đăng nhập `qldt_demo` (`Aset@2026`) → chuyển sang tab **Phiếu yêu cầu sửa điểm sau xác nhận** để mở khóa có chọn lọc học viên trong phiếu kèm lý do bắt buộc, xuất bảng điểm Excel/PDF.
   - Đăng nhập `chunhiem_b1` (`Aset@2026`) → vào `/hoc-thuat/xet-tu-cach-du-thi` kiểm chứng điểm bộ phận `BP` thật từ phân hệ `[Grade]` tự động đồng bộ trực tiếp sang biên bản xét tư cách dự thi.
   - Đăng nhập `hocvien_01` (`Aset@2026`) → vào `/diem/diem-thanh-phan` để xem giao diện **Tra cứu Điểm thành phần Cá nhân** chỉ hiển thị các học phần đã được Khoa xác nhận.

---

## 13. Chi tiết hạng mục đã hoàn thành ở Slice 5

1. **Khởi tạo Schema `[Examination]` đầu tiên (`20261230020907_InitialExaminationSchedulingAndAllocation`):**
   - Khởi tạo 9 bảng nghiệp vụ trên `ExaminationDbContext` (`[Examination]`): `ExamRooms`, `Exams`, `SubjectExams`, `ExamSessions`, `SessionRooms`, `ExamCandidates`, `InvigilatorAssignments`, `RequiredLecturerAssignments`, `ExamScheduleChangeHistories` với `decimal(4,2)` cho `SnapshotComponentGradeBp`, `rowversion` kiểm soát đồng thời và `DeleteBehavior.Restrict`.
   - Cài đặt hệ thống Filtered Unique Indexes khóa chặt các bất biến ở tầng CSDL: `UX_ExamRooms_Code`, `UX_Exams_Code`, `UX_SubjectExams_Exam_CourseOffering` (mỗi lớp học phần xuất hiện tối đa 1 lần trong 1 kỳ thi – không bao giờ chia 1 lớp ra 2 ca của cùng môn theo `FR-EX-006`), `UX_ExamSessions_SubjectExamId`, `UX_SessionRooms_Session_ExamRoom`, `UX_ExamCandidates_SubjectExam_Student`, `UX_ExamCandidates_SubjectExam_Sbd`, `UX_InvigilatorAssignments_ActiveSlot` và `UX_RequiredLecturerAssignments_ActiveRoomLecturer`.
   - Khóa bất biến cứng bảng nhật ký `ExamScheduleChangeHistories` tại `ExaminationDbContext.EnforceImmutableExamScheduleHistories()` (`EXAM_HISTORY_IMMUTABLE` – `FR-EX-019..022`).
2. **Tiếp nhận Bản chốt `ApprovalSnapshot`, Cấp SBD 3 chữ số (`001`..) & Phân phòng Tuần tự Không Ghép Lớp (`FR-EX-001..011`, `DEC-ADR-020 #2`, `DEC-ADR-023 #1`):**
   - Chỉ cho phép đưa Lớp học phần vào Kỳ thi khi đã có **Biên bản xét tư cách dự thi do Chủ nhiệm lớp phê duyệt chốt** (`IEligibilityApprovedCandidateProvider`, mã lỗi `EXAM_MISSING_HOMEROOM_APPROVED_SNAPSHOT`).
   - **Định dạng SBD 3 chữ số (`1.B` – `DEC-ADR-023 #1`):** Đánh số thứ tự `001`, `002`, `003`... (`D3`) cố định trong phạm vi từng lớp/môn thi, giữ nguyên không đổi khi tách sang nhiều phòng thi:
     - Kỳ thi kết thúc học phần (`EndOfCourse`): sắp xếp theo thứ tự danh sách lớp học phần (`RosterOrderNumber`), tie-break theo `StudentCode`.
     - Kỳ thi lại / cải thiện / bổ sung (`Retake` / `Improvement` / `Supplementary`): sắp xếp theo tên tiếng Việt (`GivenName -> FamilyAndMiddleName` theo chuẩn `vi-VN`), tie-break theo `StudentCode`.
   - **Phân phòng tuần tự tuyệt đối không trộn nhiều lớp (`DEC-ADR-020 #2`):** Mọi `SessionRoom` ở cả 4 loại kỳ thi đều gắn cứng với duy nhất 1 `ClassId`, lấp đầy tuần tự từ SBD `001` không vượt `ExamRoom.Capacity`, chặn chọn thiếu sức chứa (`EXAM_INSUFFICIENT_ROOM_CAPACITY`) hoặc chọn thừa phòng trống (`EXAM_SURPLUS_EMPTY_ROOM`), đồng thời xử lý đúng quy tắc `Tiểu luận` không dùng phòng vật lý (`FR-EX-005`).
3. **Khóa Ngày `sp_getapplock`, Kiểm tra Xung đột 4 Chiều, Cảnh báo Tham khảo Thời khóa biểu Slice 3A & Đồng bộ Quyền `COI_THI` (`FR-EX-012..014`, `DEC-ADR-022`, `DEC-ADR-023 #2`):**
   - Tuần tự hóa các thao tác xếp ca thi / phân công coi thi / công bố lịch thi theo ngày thi bằng `ExamScheduleDateLock` (`sp_getapplock` trên khóa `"ExaminationSchedule:{yyyy-MM-dd}"` sắp xếp tăng dần theo ngày trong `SqlTransaction`), chống triệt để race condition khi nhiều cán bộ `QLĐT` lưu đồng thời.
   - Chặn cứng xung đột 4 chiều giữa các Ca thi: (1) Phòng thi, (2) Học viên liên lớp (`PLATOON` ↔ `CUSTOM`), (3) Cán bộ coi thi (cố định đúng 2 cán bộ khác nhau / phòng), (4) Giảng viên Khoa chuyên môn bắt buộc hiện diện tại phòng thi Vấn đáp (`ORAL_LECTURER_WRONG_FACULTY`, `ORAL_EXAM_LECTURER_REQUIRED`).
   - Đối chiếu không chặn (`TimetableAdvisoryWarnings` – `2.A`, `DEC-ADR-023 #2`) với Thời khóa biểu giảng dạy Slice 3A khi ngày thi trùng ngày có buổi học dự kiến chưa hủy của cùng Lớp, Phòng hoặc Giảng viên vấn đáp.
   - Tự động đồng bộ nguyên tử vai trò `COI_THI` kèm phạm vi `DataScopeType.SessionRoom` cho tài khoản liên kết của cán bộ coi thi (`DEC-ADR-022 #3`), đồng thời tự động gán ngay vai trò `COI_THI` + `SessionRoom` khi tạo mới tài khoản cho hồ sơ nhân sự đã được phân công coi thi trước đó (`DEC-ADR-022 #4`) và bổ sung bộ chọn phạm vi **Phòng thi theo ca** trên màn hình Quản lý tài khoản `/quan-tri/tai-khoan`.
4. **Rút Thí sinh Tại chỗ (`In-Place Removal`), Công bố Chuyển trạng thái Học phần, Tra cứu Phân quyền & Xuất Excel/PDF (`FR-EX-017..022`, `DEC-ADR-020 #3`, `DEC-ADR-023 #3`):**
   - Đối soát liên tục điều kiện dự thi trước công bố, tại mốc bắt đầu kỳ thi và trong suốt quá trình `InProgress`: khi học viên mất điều kiện (ví dụ đổi trạng thái sang `Bảo lưu`/`Thôi học` hoặc mất xác nhận `BP`), hệ thống rút thí sinh **tại chỗ** (`RemovedIneligible`, lưu `PreviousSessionRoomCode`, giảm sĩ số phòng), **giữ nguyên tuyệt đối phòng thi và SBD của toàn bộ thí sinh còn lại**, ghi `ExamScheduleChangeHistories` (JSON Trước/Sau), `AuditLogs` và `OutboxMessages`.
   - Khi công bố chính thức kỳ thi `EndOfCourse`, tự động chuyển trạng thái các `CourseOffering` thuộc kỳ thi từ `Open`/`Teaching` sang `Examination` (`Đang tổ chức thi` – `3: Có`, `DEC-ADR-023 #3`). Mọi chỉnh sửa sau công bố bắt buộc nhập lý do lưu vết Trước/Sau.
   - Xây dựng giao diện tiếng Việt dễ sử dụng tại `/ky-thi/lich-thi-va-phan-phong` (chế độ cá nhân cho `HOC_VIEN`, tab nhiệm vụ coi thi trực diện cho `COI_THI`, không gian điều phối đầy đủ cho `QLĐT`, xuất lịch thi & danh sách phòng thi kèm SBD ra **Excel `.xlsx`** và **PDF `%PDF-1.4`**) cùng `ExaminationDemoSeeder` khớp `DemoSessionRoomId` cho tài khoản mẫu `coithi_01`.

---

## 14. Hướng dẫn Demo & Kiểm tra Slice 5
1. Chạy `dotnet test QuanLyThi_ASET.sln` (**`264/264 Passed`**).
2. Chạy `dotnet run --project QuanLyThi_ASET.Web` và truy cập `/ky-thi/lich-thi-va-phan-phong`:
   - Đăng nhập `qldt_demo` (`Aset@2026`) → xem 5 thẻ KPI kỳ thi, quản lý **Danh mục Phòng thi cố định**, mở kỳ thi mẫu hoặc tạo kỳ thi mới, đưa lớp học phần đã được Chủ nhiệm phê duyệt tư cách dự thi vào kỳ thi để cấp SBD (`001, 002...`), xếp ca thi & tự động phân phòng tuần tự, bấm **"Kiểm tra xung đột 4 chiều"**, phân công 2 cán bộ coi thi / phòng (và giảng viên Khoa cho môn Vấn đáp), đối soát điều kiện dự thi, công bố chính thức lịch thi và kết xuất **Excel (`.xlsx`) / PDF** theo toàn kỳ, từng môn hoặc từng phòng thi.
   - Đăng nhập `coithi_01` (`Aset@2026`) → hệ thống mở thẳng tab **Lịch coi thi & Vấn đáp của tôi**, chỉ hiển thị đúng phòng thi `P.101` được giao coi thi và cho phép xem/tải danh sách SBD của riêng phòng `P.101`.
   - Đăng nhập `hocvien_01` (`Aset@2026`) → xem màn hình **Tra cứu Lịch thi, Phòng thi & Số báo danh Cá nhân** hiển thị ngày giờ thi, phòng thi và SBD `001` nổi bật của riêng mình.
