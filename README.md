# QuanLyThi_ASET – Phần mềm quản lý điểm và quản lý thi

**Đơn vị:** Học viện Kỹ thuật và Công nghệ An ninh  
**Nền tảng:** C# 12 / .NET 8 (`net8.0`) · Blazor Web App · Radzen Components · SQL Server · EF Core 8  
**Kiến trúc:** Modular Monolith kết hợp Clean Architecture (7 Bounded Schemas / 7 DbContexts)

---

## 1. Cấu trúc Solution

```text
QuanLyThi_ASET/
├── Directory.Build.props
├── QuanLyThi_ASET.sln
├── docs/                                  # Hồ sơ SRS, Workflows, ERD, RBAC, Architecture, Progress & Decisions
├── QuanLyThi_ASET.Domain/                 # Lõi nghiệp vụ thuần túy (0 phụ thuộc hạ tầng)
├── QuanLyThi_ASET.Application/            # CQRS (MediatR), FluentValidation, Pipeline Behaviors, Abstractions
├── QuanLyThi_ASET.Infrastructure/         # 7 EF Core DbContexts, Cross-DbContext Transaction, BCrypt, SMTP, Outbox Worker, Serilog
├── QuanLyThi_ASET.Web/                    # Blazor Web App (Static SSR + Interactive Server) & Radzen UI
└── tests/
    ├── QuanLyThi_ASET.UnitTests/          # Unit Tests & NetArchTest Architecture Tests
    ├── QuanLyThi_ASET.IntegrationTests/   # Integration Tests trên SQL Server thực tế
    └── QuanLyThi_ASET.UITests/            # Playwright UI Smoke Tests
```

## 2. Danh mục Gói thư viện đã chọn (Tương thích .NET 8)

| Thành phần | Gói NuGet | Phiên bản |
|---|---|---|
| Giao diện Blazor | `Radzen.Blazor` | `5.6.8` |
| CQRS & Điều phối | `MediatR` | `12.4.1` |
| Kiểm tra dữ liệu | `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` | `11.11.0` |
| Truy cập dữ liệu | `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design` | `8.0.11` |
| Xác thực & Bảo mật | `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `BCrypt.Net-Next` | `8.0.11` / `4.0.3` |
| Xử lý Excel điểm/báo cáo | `ClosedXML` | `0.104.2` |
| Nhật ký kỹ thuật | `Serilog.AspNetCore`, `Serilog.Sinks.Console`, `Serilog.Sinks.File` | `8.0.3` / `6.0.0` |
| Kiểm thử | `xUnit` (`2.9.2`), `FluentAssertions` (`6.12.2`), `NSubstitute` (`5.3.0`), `NetArchTest.Rules` (`1.3.2`), `Microsoft.Playwright` (`1.49.0`) | Chuẩn .NET 8 |

## 3. Hướng dẫn Cài đặt, Migration và Chạy ứng dụng

### Yêu cầu môi trường
- Windows 10/11 hoặc Windows Server với **.NET 8 Runtime / Hosting Bundle** (và .NET 8+ SDK khi phát triển).
- **SQL Server** (Developer / Standard / Express). Mặc định cấu hình kết nối `localhost` qua Windows Integrated Authentication tại `QuanLyThi_ASET.Web/appsettings.json`.
- Để ghi đè chuỗi kết nối hoặc cấu hình SMTP không lưu vào Git, sử dụng **.NET User Secrets**:
  ```powershell
  dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=QuanLyThi_ASET;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" --project QuanLyThi_ASET.Web
  ```

### Khôi phục công cụ, Build và Cập nhật Database
```powershell
dotnet tool restore
dotnet restore QuanLyThi_ASET.sln
dotnet build QuanLyThi_ASET.sln --no-restore

dotnet ef database update --context AuditDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context NotificationDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context IdentityDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context PersonnelDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context AcademicDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context GradeDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
dotnet ef database update --context ExaminationDbContext --project QuanLyThi_ASET.Infrastructure --startup-project QuanLyThi_ASET.Web
```
*(Khi `Database:AutoMigrateOnStartup = true`, ứng dụng tự động áp dụng các migrations đang chờ trên cả 7 DbContexts, khởi tạo 9 vai trò + 49 quyền + 8 cấu hình `BusinessConfigurations`, đồng bộ hồ sơ chuyên cần và chỉ tạo dữ liệu mẫu [9 tài khoản, 3 Khoa, 4 Lớp, 4 Giảng viên, 8 Học viên, 2 Năm học, 3 Học kỳ, 4 Môn học, 3 Học phần kèm Snapshot Roster, 3 Thời khóa biểu học phần, dữ liệu mẫu Sổ đầu bài điện tử / Tổng hợp Chuyên cần, Bảng điểm thành phần `KTTX/TH/GHP -> BP`, Biên bản Xét tư cách dự thi kèm `ApprovalSnapshot` bất biến, cùng Danh mục Phòng thi cố định & Kỳ thi mẫu đã công bố kèm SBD `001`.. và phân công Cán bộ coi thi] khi chạy ở môi trường `Development`).*

### Chạy ứng dụng và Kiểm thử
```powershell
# Chạy toàn bộ Unit, Architecture, Authorization, Integration và UI Smoke Tests
dotnet test QuanLyThi_ASET.sln

# Khởi chạy ứng dụng Web
dotnet run --project QuanLyThi_ASET.Web
```
- Đăng nhập (Static SSR): `/dang-nhap` (Mật khẩu mẫu ở `Development`: `Aset@2026` cho `admin`, `bgd_demo`, `qldt_demo`, `pqlhv_demo`, `khoa_cntt`, `chunhiem_b1`, `giangvien_01`, `coithi_01`, `hocvien_01`)
- Khởi tạo Admin lần đầu (chỉ mở khi chưa có `ADMIN`): `/khoi-tao-admin`
- Tổ chức Kỳ thi, Lịch thi, Phân phòng tự động, Cấp SBD (`001`..), Phân công Coi thi / Vấn đáp & Xuất Excel/PDF: `/ky-thi/lich-thi-va-phan-phong`
- Quản lý Điểm thành phần (`KTTX, TH, GHP -> BP`), Xác nhận Khoa, Phiếu sửa điểm & Tra cứu HV: `/diem/diem-thanh-phan`
- Xét duyệt Tư cách Dự thi, Chủ nhiệm phê duyệt chốt danh sách & Xuất Excel/PDF: `/hoc-thuat/xet-tu-cach-du-thi`
- Hồ sơ Chuyên cần Học viên, Cảnh báo Ngưỡng 20%, Thống kê & Xuất Excel/PDF: `/hoc-thuat/chuyen-can`
- Sổ đầu bài điện tử, Điểm danh buổi học, Giám sát & Xuất Excel/PDF: `/hoc-thuat/so-dau-bai`
- Thời khóa biểu Tuần/Tháng/Học kỳ & Tiến độ Số tiết: `/hoc-thuat/thoi-khoa-bieu`
- Quản lý Học phần, Phân công Giảng viên & Snapshot Roster: `/hoc-thuat/hoc-phan`
- Quản lý Năm học, Học kỳ & Danh mục Môn học: `/hoc-thuat/nam-hoc-va-mon-hoc`
- Hồ sơ Học viên, Trạng thái & Chuyển lớp: `/nhan-su/hoc-vien`
- Quản lý Lớp (`PLATOON`/`CUSTOM`), Membership & Chủ nhiệm: `/nhan-su/lop-va-chu-nhiem`
- Quản lý Khoa, Cán bộ & Giảng viên: `/nhan-su/khoa-va-giang-vien`
- Hồ sơ, đổi mật khẩu & thu hồi phiên đăng nhập: `/ho-so-ca-nhan`
- Lịch sử hoạt động cá nhân: `/ho-so-ca-nhan/lich-su`
- Quản lý tài khoản & Data Scope theo đơn vị: `/quan-tri/tai-khoan`
- Ma trận Vai trò & Quyền hệ thống: `/quan-tri/vai-tro-quyen`
- Màn hình chẩn đoán hệ thống & 7 SQL Schemas: `/he-thong/trang-thai`
- Endpoint Health Checks (JSON): `/health`

## 4. Tài liệu Đặc tả & Quản lý tiến độ
Xem đầy đủ trong thư mục [`docs/`](docs/00_README.md), bao gồm:
- [`docs/PROGRESS.md`](docs/PROGRESS.md) – Trạng thái triển khai theo từng Vertical Slice.
- [`docs/DECISIONS.md`](docs/DECISIONS.md) – Nhật ký ADR đã chốt và các điểm nghiệp vụ đang chờ xác nhận.
- [`docs/TEST_STATUS.md`](docs/TEST_STATUS.md) – Kết quả thực thi kiểm thử thực tế.
- [`docs/KNOWN_ISSUES.md`](docs/KNOWN_ISSUES.md) – Lưu ý môi trường và giới hạn hiện tại.

## 5. Triển khai production bằng Docker Compose

Yêu cầu Docker Engine và Docker Compose v2 trên máy chủ Linux x64. Image SQL Server Developer phù hợp cho triển khai không thương mại; đặt `MSSQL_PID` theo edition/license SQL Server mà đơn vị sử dụng. Từ thư mục project, đặt mật khẩu SA mạnh trong môi trường triển khai (không commit vào Git), sau đó chạy:

```powershell
$env:MSSQL_SA_PASSWORD = "<mật-khẩu-mạnh-của-bạn>"
docker compose up -d --build
```

Web mặc định lắng nghe cổng `8080`; có thể đổi cổng máy chủ bằng `WEB_PORT`. Cấu hình SMTP bằng các biến `SMTP_ENABLED`, `SMTP_HOST`, `SMTP_PORT`, `SMTP_USE_SSL`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_DISPLAY_NAME`, `SMTP_USERNAME` và `SMTP_PASSWORD`. Đặt web sau reverse proxy có TLS khi đưa ra Internet. Compose bật migration lúc khởi động; SQL Server lưu dữ liệu trong volume `sqlserver_data`, cần đưa volume này vào chính sách backup/restore của máy chủ.
