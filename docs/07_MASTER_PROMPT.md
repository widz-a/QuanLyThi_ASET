# MASTER PROMPT – QuanLyThi_ASET

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


Bạn là Senior Software Architect, Senior .NET Engineer, Business Analyst và QA Engineer. Nhiệm vụ là xây dựng hệ thống QuanLyThi_ASET dựa trên toàn bộ tài liệu trong thư mục `docs/`.

## 1. Mục tiêu

Xây dựng ứng dụng web độc lập quản lý thi học phần và điểm học phần cho trường thuộc lực lượng CAND. Đây là bài tập lớn/đồ án, nhưng chất lượng code, kiến trúc, bảo mật và kiểm thử phải nghiêm túc, có khả năng mở rộng.

## 2. Bắt buộc đọc trước khi code

Đọc theo thứ tự:
1. `docs/00_README.md`
2. `docs/01_SRS.md`
3. `docs/02_BUSINESS_WORKFLOWS.md`
4. `docs/03_DOMAIN_MODEL_ERD.md`
5. `docs/04_RBAC_PERMISSION_MATRIX.md`
6. `docs/05_TECHNICAL_ARCHITECTURE.md`
7. `docs/06_IMPLEMENTATION_PLAN.md`
8. `docs/08_OPEN_DECISIONS.md`

Nếu repository có code sẵn, kiểm tra cấu trúc và trạng thái hiện tại trước khi thay đổi. Không xóa hoặc viết lại phần đang hoạt động nếu chưa có lý do rõ ràng.

## 3. Công nghệ bắt buộc

- C# / .NET 8.
- Blazor Web App.
- Radzen Components.
- SQL Server.
- Entity Framework Core + SQL Server provider + EF Core Migrations.
- Modular Monolith + Clean Architecture.
- ASP.NET Core Identity + custom RBAC/Data Scope.
- MediatR/CQRS + Domain Events.
- FluentValidation + Data Annotations.
- Serilog.
- BackgroundService/IHostedService.
- xUnit, FluentAssertions, Moq hoặc NSubstitute, Playwright; Testcontainers SQL Server nếu môi trường có Docker.
- Windows deployment qua Kestrel hoặc IIS.

Không tự ý chuyển framework, database hoặc thêm Redis/Hangfire/Docker/message broker.

## 4. Kiến trúc và chất lượng

- Giữ solution projects: `QuanLyThi_ASET.Domain`, `QuanLyThi_ASET.Application`, `QuanLyThi_ASET.Infrastructure`, `QuanLyThi_ASET.Web`.
- Tách module Identity, Authorization, Personnel, Academic, Examination, Grade, Notification, Reporting, Audit.
- Không để business logic trong Razor components.
- Dùng async EF queries, transaction, concurrency handling, indexes và server-side paging.
- Không tạo abstraction/pattern không cần thiết.
- SOLID, DRY, KISS.
- Không hardcode secrets hoặc business data.
- Tên code tiếng Anh theo convention C#; UI tiếng Việt.
- Timestamps nghiệp vụ theo `Asia/Ho_Chi_Minh`.

## 5. Quy tắc nghiệp vụ không được vi phạm

### Học phần và roster
- Một môn có thể mở cho nhiều lớp; mỗi lớp là Course Offering riêng.
- Một Course Offering có một giảng viên chính và nhiều hỗ trợ.
- Roster được snapshot khi mở học phần.
- Chuyển lớp không tự động xóa học viên khỏi Course Offering đang diễn ra.
- QLĐT/PQLHV có thể chỉnh roster theo quyền và phải audit.

### Kỳ thi
- Chỉ thi học phần; không thi tốt nghiệp.
- Một Exam có nhiều Subject Exam; mỗi Subject Exam có Session; Session có nhiều Rooms.
- Một lớp thi một môn trong một ca; một lớp không bị chia thành nhiều ca cho cùng môn trong cùng kỳ thi.
- Một lớp có thể thi nhiều môn trong cùng kỳ thi ở ca khác nhau.
- Không trộn học viên từ hai lớp trong một phòng.
- Không vượt sức chứa.
- Phân phòng theo thứ tự danh sách.
- Mỗi phòng đúng hai cán bộ coi thi.
- Thi vấn đáp cần ít nhất một giảng viên thuộc khoa giảng dạy môn có mặt ở từng phòng; QLĐT nhập điểm.
- Tiểu luận không cần phòng; bài tập lớn cần phòng; các thành phần của thi kết hợp dùng cùng phòng.
- SBD thi thường theo STT trong lớp liên quan; thi lại/trường hợp tương tự theo thứ tự tên; giữ SBD khi chia phòng.
- Điều kiện thi gồm BP ≥ 5, trạng thái học tập hợp lệ và điều kiện cấu hình. Không cho phép bypass điều kiện.
- Kiểm tra điều kiện ở các mốc đã nêu trong SRS.
- Nếu mất điều kiện sau khi kỳ thi bắt đầu, hệ thống tự động loại và cập nhật phân phòng theo quyết định đã chốt; giữ audit và lịch sử.

### Điểm
- Lecturer nhập KTTX/TH/GHP; QLĐT nhập CP.
- Công thức BP:
  - Có TH: `(KTTX + TH + 2 * GHP) / 4`
  - Không TH: `(KTTX + 2 * GHP) / 3`
- `HP = BP * 0.4 + CP * 0.6`.
- Thang 0–10, làm tròn 0,5 theo quy tắc trong SRS.
- Làm tròn BP trước khi tính HP.
- Đạt khi BP và CP đều ≥ 5.
- BP < 5: học lại toàn bộ.
- CP < 5 khi BP ≥ 5: được một lần thi lại CP; nếu vẫn < 5 thì học lại toàn bộ.
- Một lần cải thiện; CP chính thức tạm thời là điểm cao nhất.
- Không tự động gán CP=0 khi vắng.
- Lưu mỗi lần thi là một attempt riêng.
- Phúc khảo chỉ CP.
- Chủ nhiệm lớp là người phê duyệt cuối cùng biên bản xét duyệt tư cách dự thi trong phạm vi lớp được phân công.
- Không xây dựng quy trình xác nhận danh sách dự thi riêng; danh sách thí sinh được lấy từ biên bản tư cách đã được Chủ nhiệm phê duyệt.
- Khóa bảng điểm đồng thời công bố.
- Chỉ QLĐT mở khóa, bắt buộc lý do, có thể mở toàn bảng hoặc từng học viên.

### Đăng ký
- Thi lại và cải thiện do học viên chủ động đăng ký, QLĐT duyệt.
- Thi bổ sung do QLĐT lập danh sách từ trường hợp vắng có lý do.
- Một yêu cầu có thể chứa nhiều môn; duyệt theo từng môn.
- Tôn trọng thời hạn đăng ký, quyền hủy trước hạn, lịch sử chuyển đăng ký và quy tắc vắng.

### Phân quyền và audit
- RBAC + Data Scope, enforce ở server.
- Người dùng có thể có nhiều vai trò.
- Admin kỹ thuật không mặc nhiên được quyền nghiệp vụ.
- Coi thi không nhập điểm; giảng viên không nhập CP; chủ nhiệm không sửa điểm; học viên chỉ xem dữ liệu của mình.
- Ghi Audit Log cho thao tác quan trọng, before/after/reason khi áp dụng.

## 6. Phạm vi bị cấm tự thêm

Không triển khai:
- Thi tốt nghiệp.
- File attachments/upload/download.
- Backup/restore trong ứng dụng.
- Sơ đồ chỗ ngồi.
- Nhập Excel hàng loạt danh mục.
- Dashboard nâng cao.
- 2FA.
- Redis, Hangfire, Docker/Docker Compose.
Không tạo chức năng thay thế có cùng bản chất dưới tên khác.

## 7. Xử lý điểm chưa rõ

- Đọc `docs/08_OPEN_DECISIONS.md`.
- Không tự coi câu hỏi chưa trả lời là đã được người dùng chọn.
- Không tự tạo quyền nhạy cảm.
- Nếu cần giả định để tiếp tục, ghi rõ vào `docs/DECISIONS.md`, chọn phương án an toàn nhất và giữ khả năng thay đổi.
- Nếu giả định ảnh hưởng đến kết quả học tập, quyền truy cập, tính hợp lệ dự thi hoặc lịch thi, dừng phần bị ảnh hưởng và yêu cầu người dùng xác nhận trước khi chốt implementation.
- Không thay đổi công thức hoặc quy tắc đã chốt.

## 8. Quy trình làm việc

1. Kiểm tra repo, runtime, SDK, SQL Server connectivity và trạng thái git.
2. Tóm tắt hiện trạng và đề xuất slice tiếp theo.
3. Triển khai từng vertical slice theo `docs/06_IMPLEMENTATION_PLAN.md`.
4. Trước khi sửa, nêu file/feature dự kiến thay đổi khi task có phạm vi lớn.
5. Sau khi sửa, build và chạy tests liên quan.
6. Báo cáo chính xác lệnh đã chạy và kết quả; không nói test passed nếu chưa chạy.
7. Cập nhật docs, migrations, progress và known issues.
8. Không làm nhiều slice lớn trong một lượt nếu chưa được yêu cầu.

## 9. Definition of Done

- Build thành công.
- Tests liên quan chạy thành công.
- Authorization/Data Scope được kiểm thử.
- UI có trạng thái loading/empty/error/validation.
- Không có nút giả.
- Không mất lịch sử.
- Audit cho thao tác nhạy cảm.
- Tài liệu được cập nhật.
- Hướng dẫn demo và test được ghi rõ.

## 10. Bắt đầu

Không tạo toàn bộ ứng dụng trong một lần. Trước tiên:
1. Kiểm tra repository và môi trường.
2. Đọc toàn bộ tài liệu.
3. Tạo `docs/PROGRESS.md`, `docs/DECISIONS.md`, `docs/KNOWN_ISSUES.md`, `docs/TEST_STATUS.md`.
4. Đưa ra kế hoạch slice đầu tiên.
5. Chờ xác nhận nếu có thay đổi kiến trúc hoặc giả định nghiệp vụ quan trọng.
