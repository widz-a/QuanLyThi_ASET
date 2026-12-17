# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 17/12/2026 (Slice 3)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Đã hoàn tất đồng bộ GUID phạm vi dữ liệu giữa `[Identity]`, `[Personnel]` và `[Academic]`:** Các GUID mẫu của Khoa (`DemoFacultyCnttId`, `DemoFacultyAnNinhMangId`), Lớp (`DemoPlatoonB1D48Id`, `DemoPlatoonB2D48Id`) và Học phần (`DemoCourseOfferingId` = `HP-ATPM-261-B1`) trong `IdentityCatalogAndDemoSeeder` đã liên kết khớp 100% với các bản ghi thực tế trong `[Personnel]` và `[Academic]`. *(Riêng `DemoSessionRoomId` cho `coithi_01` sẽ được liên kết khi triển khai schema `[Examination]` ở Slice 5).*
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` để tránh khóa tệp DLL trong `bin\Debug\net8.0`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2 & Slice 3)
- Hiện **không có lỗi tồn đọng** trong phạm vi `Slice 0`, `Slice 1`, `Slice 2` và `Slice 3`.
