# QuanLyThi_ASET – Documentation Pack

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


**Phiên bản:** 1.4 – 17/12/2026  
**Nguồn yêu cầu:** `SOURCE_REQUIREMENTS.md`

## Mục đích

Bộ tài liệu này chuyển các quyết định nghiệp vụ đã thống nhất thành tài liệu có thể dùng để:
- Phân tích, thiết kế và phát triển hệ thống QuanLyThi_ASET.
- Giao việc cho Codex, Claude Code hoặc coding agent tương đương.
- Theo dõi các quyết định, giả định và điểm còn mở trong quá trình triển khai.

## Danh mục

| Tệp | Nội dung |
|---|---|
| `01_SRS.md` | Software Requirements Specification – yêu cầu chức năng và phi chức năng |
| `02_BUSINESS_WORKFLOWS.md` | Quy trình nghiệp vụ và quy tắc xử lý |
| `03_DOMAIN_MODEL_ERD.md` | Mô hình miền, thực thể, quan hệ và ERD khái niệm |
| `04_RBAC_PERMISSION_MATRIX.md` | Vai trò, quyền và phạm vi dữ liệu |
| `05_TECHNICAL_ARCHITECTURE.md` | Kiến trúc phần mềm, công nghệ và ADR |
| `06_IMPLEMENTATION_PLAN.md` | Lộ trình Vertical Slice, kiểm thử và Definition of Done |
| `07_MASTER_PROMPT.md` | Prompt tổng thể để giao coding agent |
| `08_OPEN_DECISIONS.md` | Các điểm chưa được người dùng xác nhận; không được tự coi là yêu cầu |
| `SOURCE_REQUIREMENTS.md` | Bản tổng hợp yêu cầu gốc được dùng làm nguồn |

## Nguyên tắc đọc tài liệu

1. Yêu cầu đã xác nhận được ghi là **Đã chốt**.
2. Chi tiết chưa được xác nhận được ghi là **Chưa chốt / Giả định thiết kế**.
3. Coding agent không được tự ý thay đổi quy tắc nghiệp vụ đã chốt.
4. Khi phát hiện mâu thuẫn, phải dừng ở phạm vi bị ảnh hưởng, nêu rõ mâu thuẫn và đề xuất cách xử lý; không âm thầm chọn một phương án.
5. Không triển khai chức năng đã bị loại khỏi phạm vi.
6. Mọi thay đổi về nghiệp vụ, schema hoặc kiến trúc phải cập nhật tài liệu liên quan.

## Trạng thái

Đây là bộ tài liệu thiết kế khởi tạo, chưa phải bằng chứng rằng hệ thống đã được triển khai hoặc kiểm thử. ERD hiện là mô hình khái niệm; schema vật lý cần được hoàn thiện trong giai đoạn thiết kế chi tiết.
