# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 29/12/2026 (Gộp **Slice 3D** với phần bổ sung Slice 1–2 và Slice 3A)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`  
**Môi trường lần chạy gần nhất (mục 1.2):** Windows 11 x64 · `.NET Runtime 8.0.27` · `Microsoft SQL Server 2022 Developer Edition (16.0.4295.3)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --nologo
  dotnet tool run dotnet-ef migrations add AddExamEligibilityReviewsAndImmutableSnapshots --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web --output-dir Persistence/Academic/Migrations
  dotnet tool run dotnet-ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration hoàn toàn bổ sung `20261229050838_AddExamEligibilityReviewsAndImmutableSnapshots` trên schema `[Academic]` (bổ sung 5 bảng `ExamEligibilityApprovalRecords`, `ExamEligibilityAssessments`, `ExamEligibilityWorkflowHistories`, `ApprovalSnapshots`, `ApprovalSnapshotStudentItems`, giữ nguyên 100% các bảng của Slice 3, 3A, 3B và 3C).

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet build QuanLyThi_ASET.sln`, sau đó chạy toàn bộ test thành hai phần song song:
  ```powershell
  dotnet test QuanLyThi_ASET.sln --no-build --filter "FullyQualifiedName~IntegrationTests.Slice"
  dotnet test QuanLyThi_ASET.sln --no-build --filter "FullyQualifiedName!~IntegrationTests.Slice"
  ```
- **Kết quả tổng hợp (29/12/2026, sau khi gộp Slice 3D):** **234 / 234 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **121** | **121 Passed** | - **Exam Eligibility Domain & RBAC Separation-of-Duties Tests (24 mới – Slice 3D):** Kiểm thử đầy đủ bảng chân trị phân loại 3 nhóm (`Eligible` / `Ineligible` / `NeedsData`) của `ExamEligibilityEvaluator`: biên đúng `20%` (`9/45`) + `BP = 5,0` đã xác nhận + `Studying` -> `Eligible`; vượt `20%` (`10/45`) -> `Ineligible`; thiếu điểm `BP` hoặc `BP` chưa được Khoa xác nhận -> `NeedsData` (tuyệt đối không đánh trượt oan); `BP = 4,5 < 5,0` -> `Ineligible`; thiếu tổng tiết kế hoạch (`0` tiết), còn Sổ đầu bài chưa xác nhận hoặc thiếu sổ buổi đã qua -> `NeedsData`; trạng thái `OnLeave`/`DroppedOut`/`Graduated` -> `Ineligible`; chặn trộn dữ liệu chuyên cần khác Học phần; chặn Chủ nhiệm duyệt khi `NeedsDataCount > 0` (`ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA`); khóa sửa/xóa sau khi `Approved`; kiểm chứng `SHA-256` trên `ApprovalSnapshot` và dùng Reflection chứng minh `ApprovalSnapshot` + `ApprovalSnapshotStudentItem` không có bất kỳ public setter hay hàm sửa đổi nào; kiểm thử tách biệt nhiệm vụ 49 quyền hệ thống.<br>- **Student Course Attendance Summary Tests (11 – Slice 3C).**<br>- **Class Journal Domain Rules Tests (4 – Slice 3B).**<br>- **Attendance Eligibility 20% Rule Tests (17 – `DEC-ADR-017`).**<br>- **Teaching Schedule Domain Rules Tests (4 – Slice 3A).**<br>- **Slice 0–3 & Architecture Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **112** | **112 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Xếp lịch đồng thời (11 – Slice 3A, `FR-TT-005`):** `ScheduleConflictRace` kiểm tra các lệnh xếp, sửa và học bù chạy cùng lúc trên cùng phòng, giảng viên hoặc lớp chỉ lưu được một; buổi học bị đổi trong lúc chờ thì yêu cầu tải lại; hết thời gian chờ thì báo ngày đang có người xếp; ngày khác không phải chờ; hai buổi đổi ngày cho nhau không gây deadlock.<br>- **Quản lý tài khoản, phạm vi và hồ sơ (91 – `DEC-ADR-019`):** `AccountCredentialAuthorization` (đặt lại mật khẩu, khóa/mở), `AccountScopeAuthorization` (đổi vai trò và phạm vi), `AccountRoleScopeForm` (biểu mẫu Cấp tài khoản và Phân quyền, kể cả khi để trống phạm vi), `ProfileAccountCreation` (cấp tài khoản từ hồ sơ), `LecturerAccountLink` (liên kết và chuyển khoa hồ sơ giảng viên), `StudentProfileReadScope` (phạm vi xem hồ sơ học viên).<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**, **Slice 3A (1)**, **Slice 3B (1)**.<br>- **Slice 3C End-to-End Attendance Summary Lifecycle (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trên SQL Server việc xử lý an toàn học phần chưa có tiết kế hoạch (`0` tiết -> `UndeterminedMissingPlannedPeriods`) và tự động đối soát khi bổ sung kế hoạch; sổ nháp không cộng ảo vào chuyên cần; biên đúng `20%` (`9/45`) vẫn `Eligible` và `10/45` (`22,22%`) chuyển `Ineligible`; cô lập dữ liệu chuyên cần giữa học phần `PLATOON` và `CUSTOM`; `QLĐT` mở lại sổ đầu bài sửa điểm danh & xác nhận lại (`v2`) tự động cập nhật lại tổng chuyên cần; thay đổi cấu hình `IncludeExcusedAbsences` trong `BusinessConfigurations`; thống kê theo Học phần / Lớp / Khoa; xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`) có ghi `AuditLogs`; và kiểm tra chặt RBAC + Data Scope trên cả 9 vai trò (đặc biệt `HOC_VIEN` chỉ xem được của chính mình và bị chặn `ForbiddenAccessException` khi xem bạn cùng lớp).<br>- **Slice 3D End-to-End Exam Eligibility & Immutable ApprovalSnapshot Lifecycle (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trọn vẹn trên SQL Server: học phần `0` tiết kế hoạch và học phần chưa xác nhận điểm `BP` sinh `NeedsData`; tách biệt nhiệm vụ chặn `QLĐT` tự phê duyệt và chặn Chủ nhiệm lớp khác (`B2-D48`) duyệt lớp `B1-D48`; chặn Chủ nhiệm duyệt sớm khi `NeedsDataCount > 0` và luồng trả lại bổ sung có lý do; Khoa xác nhận `BP`, ghi chú đối chiếu không vượt rào kết luận tự động, Chủ nhiệm phê duyệt cả lớp `PLATOON` và lớp `CUSTOM`, đóng băng `ApprovalSnapshot` (`SHA-256`) + xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`); **chứng minh tính bất biến**: chặn can thiệp trực tiếp qua EF Core (`APPROVAL_SNAPSHOT_IMMUTABLE`) và khi mở lại Sổ đầu bài làm học viên vượt `20%` đồng thời đổi trạng thái học viên sang `OnLeave` sau khi duyệt thì biên bản `v1`, `ApprovalSnapshot` `v1` và `IEligibilityApprovedCandidateProvider` hoàn toàn không bị thay đổi; sau đó `QLĐT` lập phiên bản xét lại `v2` được Chủ nhiệm duyệt sẽ chuyển `v1` sang `Superseded` (giữ nguyên snapshot `v1` lịch sử) và tự động cấp danh sách thí sinh mới từ `v2` cho Slice 5; kiểm chứng RBAC Data Scope, `OutboxMessages` và `AuditLogs`. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |

### 1.3 Kiểm thử khói trực tiếp ứng dụng & Seeder Development
- Khởi chạy `QuanLyThi_ASET.Web.exe --environment=Development`:
  - `GET /health` → `HTTP 200 Healthy` (`19.57 ms`).
  - `GET /dang-nhap` → `HTTP 200 OK`.
- Kiểm tra `[Identity]` & `[Academic]` trên CSDL `QuanLyThi_ASET` bằng `sqlcmd`: `41` Quyền hệ thống, `3` `TeachingSchedules`, `9` `ScheduledLessons`, `14` `ScheduledLessonLecturers`, `1` `ScheduleChangeHistory` mẫu.
