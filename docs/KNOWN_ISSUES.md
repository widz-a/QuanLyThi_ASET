# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 27/12/2026 (Bổ sung lỗi xếp lịch đồng thời của Slice 3A)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Đồng bộ dữ liệu mẫu Development qua Slice 3C:** Các GUID mẫu của Khoa, Lớp `PLATOON`/`CUSTOM`, Học phần, Thời khóa biểu mẫu (`TeachingSchedules`, `ScheduledLessons`, `ScheduleChangeHistories`), Sổ đầu bài điện tử mẫu (`ActualLessons`, `ElectronicClassJournals`, `AttendanceRecords`, `ClassJournalVersionSnapshots`, `ClassJournalConfirmationEvents`) và Bảng tổng hợp chuyên cần (`StudentCourseAttendanceSummaries`) liên kết nhất quán 100% giữa `[Identity]`, `[Personnel]` và `[Academic]`. *(Biên bản xét duyệt tư cách dự thi & `ApprovalSnapshot` bất biến sẽ được triển khai ở **Slice 3D** tiếp theo).*
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` để tránh khóa tệp DLL trong `bin\Debug\net8.0`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2, Slice 3, Slice 3A, Slice 3B & Slice 3C)
- **Slice 3A – Hai người xếp lịch cùng lúc:** Khi hai người cùng lúc xếp hai buổi trùng phòng, trùng lớp hoặc trùng giảng viên, hệ thống vẫn lưu cả hai. Khi lưu lần lượt, hệ thống chặn đúng. Bước công bố thời khóa biểu kiểm tra lại mọi buổi của học phần nên phát hiện được buổi trùng nếu lịch chưa công bố. **Hướng xử lý:** kiểm tra trùng trong cùng giao dịch với lệnh ghi, có khóa theo ngày.
- Chưa ghi nhận lỗi tồn đọng nào khác trong phạm vi `Slice 0`, `Slice 1`, `Slice 2`, `Slice 3`, `Slice 3A`, `Slice 3B` và `Slice 3C`.
