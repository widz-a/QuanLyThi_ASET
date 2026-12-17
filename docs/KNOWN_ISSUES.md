# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 17/12/2026 (Slice 3A)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Đồng bộ dữ liệu mẫu Development qua Slice 3A:** Các GUID mẫu của Khoa, Lớp `PLATOON`/`CUSTOM`, Học phần và Thời khóa biểu mẫu (`TeachingSchedules`, `ScheduledLessons`, `ScheduleChangeHistories`) liên kết nhất quán 100% giữa `[Identity]`, `[Personnel]` và `[Academic]`. *(Cột `ConfirmedActualPeriods` trên bảng Tiến độ tiết hiện hiển thị `0` và sẽ tự động cộng dồn từ Sổ đầu bài điện tử đã xác nhận ngay khi triển khai Slice 3B).*
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` để tránh khóa tệp DLL trong `bin\Debug\net8.0`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2, Slice 3 & Slice 3A)
- Hiện **không có lỗi tồn đọng** trong phạm vi `Slice 0`, `Slice 1`, `Slice 2`, `Slice 3` và `Slice 3A`.
