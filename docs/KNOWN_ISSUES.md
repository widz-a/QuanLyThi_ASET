# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 29/12/2026 (Gộp **Slice 3D** với phần bổ sung Slice 1–2 và Slice 3A)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Cổng đọc Điểm bộ phận (`IComponentGradeReadProvider`) trước Slice 4:** Trước khi triển khai **Slice 4 (Quản lý Điểm thành phần `[Grade]`)**, adapter `PreGradeModuleComponentGradeReadProvider` trả về rỗng ở môi trường `Production` để mọi học viên chưa có điểm `BP` xác nhận đều trung thực rơi vào trạng thái `NeedsData` (`Chờ bổ sung dữ liệu`). Riêng ở `Development` (khi bật `Seed:EnableDevelopmentDemoAccounts = true`), adapter cung cấp điểm `BP` mẫu chỉ đọc cho học phần `HP-ATPM-261-B1` (có gắn nhãn rõ trên giao diện) để kiểm thử trọn vẹn luồng Chủ nhiệm phê duyệt và xuất biên bản, trong khi `HP-DTSO-261-B2` giữ trống để minh họa cảnh báo `NeedsData`. Khi triển khai **Slice 4**, chỉ cần thay thế đăng ký DI bằng `GradeModuleComponentGradeReadProvider` mà không phải sửa bất kỳ dòng mã nào của Slice 3D.
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` để tránh khóa tệp DLL trong `bin\Debug\net8.0`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2, Slice 3, Slice 3A, Slice 3B, Slice 3C & Slice 3D)
- Chưa ghi nhận lỗi tồn đọng nào khác trong phạm vi `Slice 0`, `Slice 1`, `Slice 2`, `Slice 3`, `Slice 3A`, `Slice 3B`, `Slice 3C` và `Slice 3D`.
