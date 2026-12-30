# QuanLyThi_ASET – Các vấn đề tồn đọng & Lưu ý kỹ thuật (KNOWN ISSUES)

**Cập nhật gần nhất:** 30/12/2026 (Hoàn thành **Slice 5** – `DEC-ADR-020`, `DEC-ADR-022`, `DEC-ADR-023`)

## 1. Lưu ý môi trường phát triển hiện tại
- **SDK và Runtime trên máy trạm:** Máy trạm cài `.NET SDK 9.0.305` và `10.0.100` cùng `.NET Runtime 8.0.20`. Toàn bộ Solution khóa `TargetFramework = net8.0` trong `Directory.Build.props` và chạy trực tiếp trên `.NET 8.0.20 Runtime`.
- **Đã hoàn tất kết nối trực tiếp Điểm bộ phận (`IComponentGradeReadProvider`) từ Slice 4 sang Slice 3D:** Kể từ **Slice 4**, đăng ký DI mặc định đã chuyển từ `PreGradeModuleComponentGradeReadProvider` sang `GradeModuleComponentGradeReadProvider`, đọc trực tiếp `(RoundedBp, IsFacultyConfirmed)` từ `[Grade].[GradeSheets]` và `[Grade].[GradeEntries]`. Khi bảng điểm thành phần chưa được Khoa chuyên môn xác nhận (`IsFacultyConfirmed == false`) hoặc dòng học viên đang được Phòng QLĐT mở khóa có chọn lọc để sửa điểm, phân hệ Xét tư cách dự thi (Slice 3D) tự động nhận diện trung thực trạng thái `NeedsData` (`Chờ bổ sung dữ liệu`) mà không ảnh hưởng các `ApprovalSnapshot` lịch sử đã phê duyệt.
- **Lưu ý khi đang mở ứng dụng Web:** Nếu tiến trình `QuanLyThi_ASET.Web.exe` đang chạy trên máy, cần dừng ứng dụng trước khi chạy `dotnet build` trực tiếp vào `bin\Debug\net8.0` để tránh khóa tệp DLL (riêng các lệnh `dotnet tool run dotnet-ef ... --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Infrastructure` trên `GradeDbContext` và `ExaminationDbContext` đã có DesignTimeFactory riêng nên chạy độc lập không bị ảnh hưởng).

## 2. Lỗi chức năng trong phạm vi đã hoàn thành (Slice 0, Slice 1, Slice 2, Slice 3, Slice 3A, Slice 3B, Slice 3C, Slice 3D, Slice 4 & Slice 5)
- Chưa ghi nhận lỗi tồn đọng nào khác trong phạm vi `Slice 0`, `Slice 1`, `Slice 2`, `Slice 3`, `Slice 3A`, `Slice 3B`, `Slice 3C`, `Slice 3D`, `Slice 4` và `Slice 5`.
