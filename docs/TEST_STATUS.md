# QuanLyThi_ASET – Trạng thái Kiểm thử (TEST STATUS)

**Cập nhật gần nhất:** 29/12/2026 (Hoàn thành **Slice 4 – Quản lý Điểm thành phần `KTTX / TH / GHP -> BP`, Xác nhận Khoa, Quy trình 3 bên sửa điểm có chọn lọc & Kết nối trực tiếp sang Slice 3D** – `DEC-ADR-019` / `DEC-ADR-020`)  
**Môi trường thực thi:** Windows 10 x64 · `.NET Runtime 8.0.20` · `Microsoft SQL Server 2025 Developer Edition (17.0.1000.7)` tại `localhost`

---

## 1. Lệnh kiểm tra đã chạy và kết quả thực tế

### 1.1 Biên dịch & Cập nhật EF Core Migrations
- **Lệnh:**
  ```powershell
  dotnet build QuanLyThi_ASET.sln --nologo
  dotnet tool run dotnet-ef migrations add InitialComponentGradesAndCorrectionWorkflow --context GradeDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Infrastructure --output-dir Persistence/Grade/Migrations
  dotnet tool run dotnet-ef database update --context GradeDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Infrastructure
  ```
- **Kết quả:** `Build succeeded. 0 Warning(s), 0 Error(s)` · Áp dụng thành công migration đầu tiên `20261229150456_InitialComponentGradesAndCorrectionWorkflow` trên schema `[Grade]` (khởi tạo 5 bảng `GradeSheets`, `GradeEntries`, `GradeChangeHistories`, `GradeCorrectionRequests`, `GradeCorrectionRequestItems` với `decimal(4,2)`, `rowversion` và các Filtered Unique Indexes).

### 1.2 Chạy toàn bộ bộ kiểm thử tự động
- **Lệnh:** `dotnet test D:\BaiTap\QuanLyThi_ASET\QuanLyThi_ASET.sln --nologo`
- **Kết quả tổng hợp:** **148 / 148 Passed (0 Failed, 0 Skipped)**.

| Project kiểm thử | Số lượng Test | Kết quả | Nội dung bao phủ |
|---|---|---|---|
| `QuanLyThi_ASET.UnitTests` | **136** | **136 Passed** | - **Component Grade Domain & 0.5-Step Rules Tests (15 mới – Slice 4):** Kiểm thử nghiêm ngặt kiểm tra bậc `0,5` (`IsHalfStepMultiple`, `ValidateHalfStepScore` từ chối `7,3`, `7,25`, `8,25` không âm thầm làm tròn); `TryCalculateComponentAverage` giữ `null` khi thiếu cột điểm bắt buộc (tuyệt đối không gán `0`) và chặn nhập `TH` khi `HasPractice = false` (`GRADE_PRACTICE_NOT_APPLICABLE`); phát sinh bản ghi `GradeChangeHistory` cho từng cột điểm thay đổi; chặn `SubmitToFaculty` khi còn học viên thiếu điểm (`GRADE_SHEET_INCOMPLETE_SCORES`); chặn xóa bảng điểm đã xác nhận (`GRADE_SHEET_CONFIRMED_CANNOT_DELETE`); chứng minh quy trình 3 bên mở khóa sửa điểm có chọn lọc (`DEC-ADR-020 #1`) chỉ mở đúng học viên nằm trong phiếu và ném `GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST` nếu sửa sang học viên khác.<br>- **Exam Eligibility Domain & RBAC Separation-of-Duties Tests (24 – Slice 3D).**<br>- **Student Course Attendance Summary Tests (11 – Slice 3C).**<br>- **Class Journal Domain Rules Tests (4 – Slice 3B).**<br>- **Attendance Eligibility 20% Rule Tests (17 – `DEC-ADR-017`).**<br>- **Teaching Schedule Domain Rules Tests (4 – Slice 3A).**<br>- **Slice 0–3 & Architecture Tests (61).** |
| `QuanLyThi_ASET.IntegrationTests` | **11** | **11 Passed** | Chạy trên CSDL SQL Server thực tế tạo/xóa cô lập:<br>- **Slice 0 (3)**, **Slice 1 (1)**, **Slice 2 (1)**, **Slice 3 (1)**, **Slice 3A (1)**, **Slice 3B (1)**, **Slice 3C (1)**, **Slice 3D (1)**.<br>- **Slice 4 End-to-End Component Grades, Excel Codec, Selective 3-Party Correction & Live Slice 3D Eligibility Integration (1 kịch bản tích hợp toàn diện mới):** Kiểm chứng trọn vẹn trên SQL Server: thẩm quyền ngang nhau giữa Giảng viên chính và Giảng viên hỗ trợ (`2B` – `DEC-ADR-019 #3`), chặn `403` giảng viên cùng Khoa nhưng không được phân công; từ chối điểm lệch bậc `0,5` cả qua Command (`ValidationAppException`) lẫn qua tệp Excel `.xlsx` (`GRADE_EXCEL_VALIDATION_FAILED`); giữ `NULL` cho ô trống và chặn gửi Khoa khi chưa đủ điểm; kiểm chứng môn không có thực hành (`HasPractice = false`); trước khi Khoa xác nhận: Học viên tra cứu cá nhân (`3A`) nhận rỗng + bị chặn truy vấn cả lớp, đồng thời Chủ nhiệm lớp lập biên bản Xét tư cách dự thi Slice 3D thấy `NeedsData` và bị chặn duyệt (`ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA`); chặn Khoa khác (`ANM`) duyệt bảng điểm `CNTT`, Khoa `CNTT` trả lại kèm lý do -> Giảng viên hỗ trợ gửi lại -> Khoa `CNTT` xác nhận chính thức -> ngay lập tức Học viên thấy điểm của riêng mình và Chủ nhiệm lớp phê duyệt chốt 1 bước biên bản tư cách dự thi (`ApprovalSnapshot` `v1`) đọc trực tiếp `BP` từ `[Grade]`; tiếp theo chứng minh **quy trình 3 bên sửa điểm có chọn lọc** (`FR-GR-005`, `DEC-ADR-020 #1`): chỉ dòng học viên trong phiếu được mở khóa (học viên ngoài phiếu vẫn thấy điểm đã xác nhận và bị chặn sửa `GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST`), sau khi Khoa xác nhận lại (`ConfirmationVersion = 2`) thì `ApprovalSnapshot` lịch sử `v1` giữ nguyên bất biến trong khi biên bản xét lại `v2` cập nhật `BP` mới; xuất Excel (`.xlsx`) & PDF (`%PDF-1.4`), kiểm chứng bất biến `GradeChangeHistory` tại `GradeDbContext` (`GRADE_HISTORY_IMMUTABLE`), `AuditLogs` và `OutboxMessages`. |
| `QuanLyThi_ASET.UITests` | **1** | **1 Passed** | Khung Playwright E2E smoke test. |
