# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 24/12/2026 (Slice 3B)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Đồng bộ dữ liệu mẫu Development qua Slice 3B:** Các GUID mẫu của Khoa, Lớp `PLATOON`/`CUSTOM`, Học phần, Thời khóa biểu mẫu (`TeachingSchedules`, `ScheduledLessons`, `ScheduleChangeHistories`) và Sổ đầu bài điện tử mẫu (`ActualLessons`, `ElectronicClassJournals`, `AttendanceRecords`, `ClassJournalVersionSnapshots`, `ClassJournalConfirmationEvents`) liên kết nhất quán 100% giữa `[Identity]`, `[Personnel]` và `[Academic]`. Cột `ConfirmedActualPeriods` và `UnconfirmedDraftActualPeriods` trên bảng Tiến độ tiết đã tự động cộng dồn trực tiếp từ các Sổ đầu bài điện tử theo quyết định `DEC-ADR-018` (`BQ-3B-02` & `BQ-3B-04`). *(Bảng tổng hợp chuyên cần theo từng Học viên / Học phần `StudentCourseAttendanceSummary` sẽ được triển khai ở **Slice 3C** tiếp theo).*
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` để tránh khóa tệp DLL trong `bin\Debug\net8.0`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2, Slice 3, Slice 3A & Slice 3B)
- Hiện **không có lỗi tồn đọng** trong phạm vi `Slice 0`, `Slice 1`, `Slice 2`, `Slice 3`, `Slice 3A` và `Slice 3B`.
