# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 17/12/2026 (Slice 1)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Thời gian khởi động lần đầu ở `Development`:** Khi CSDL trống trong môi trường `Development`, `IdentityCatalogAndDemoSeeder` băm mật khẩu cho 9 tài khoản mẫu bằng **BCrypt (work factor 12)** nên lần khởi động đầu tiên mất thêm ~3 giây; các lần khởi động sau bỏ qua bước này (idempotent).
- **Liên kết thực thể Nhân sự/Học viên với `UserDataScopes`:** Ở Slice 1, các phạm vi dữ liệu mẫu (`DemoFacultyCnttId`, `DemoPlatoonB1D48Id`) sử dụng GUID cố định trong `IdentityCatalogAndDemoSeeder`. Khi triển khai **Slice 2 (`PersonnelDbContext`)**, bộ Seeder của Khoa/Lớp/Học viên/Giảng viên sẽ dùng đúng các GUID cố định này và cung cấp dropdown chọn Khoa/Lớp trực tiếp từ danh mục `[Personnel]`.

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0 & Slice 1)
- Hiện **không có lỗi tồn đọng** trong phạm vi `Slice 0` và `Slice 1`.
