# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 17/12/2026 (Slice 0)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` theo đúng yêu cầu kiến trúc và biên dịch/chạy trực tiếp trên `.NET 8.0.20 Runtime`. Không đặt `global.json` khóa cứng SDK `8.0.x` để tránh lỗi thiếu SDK 8 trên máy trạm.
- **Playwright Browser Binaries (`QuanLyThi_ASET.UITests`):** Bài kiểm thử giao diện tự động (`SmokeUiTests`) chỉ kích hoạt trình duyệt thực tế khi biến môi trường `ASET_E2E_BASE_URL` được cung cấp (sẽ chạy đầy đủ ở giai đoạn kiểm thử E2E / Slice 9 sau khi cài browser binaries của Playwright).

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0)
- Hiện **không có lỗi tồn đọng** trong phạm vi `Slice 0`.

## 3. Các giới hạn theo lộ trình Slice (Chưa triển khai ở Slice 0 – Theo đúng kế hoạch)
- Xác thực đăng nhập, khởi tạo Admin lần đầu và quản trị tài khoản/RBAC sẽ được triển khai ở **Slice 1**.
- Các `DbContext` của `Identity`, `Personnel`, `Academic`, `Examination`, `Grade` đã được đăng ký khung kết nối chia sẻ và kiểm tra trạng thái ở Slice 0; các bảng thực thể và EF Core Migrations tương ứng sẽ được bổ sung tuần tự từ **Slice 1 đến Slice 7**.
