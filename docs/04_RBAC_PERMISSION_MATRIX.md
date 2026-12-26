# QuanLyThi_ASET – RBAC & Data Scope Matrix

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


## 1. Nguyên tắc

- RBAC kết hợp Data Scope.
- Một người có thể có nhiều vai trò; quyền được tổng hợp.
- Quyền không được mở rộng vượt phạm vi dữ liệu được giao.
- UI ẩn/hiện theo quyền chỉ là hỗ trợ; backend/Application phải kiểm tra lại.
- Admin kỹ thuật không mặc nhiên có quyền quyết định nghiệp vụ.
- Mọi cấp/đổi/thu hồi vai trò và quyền phải ghi Audit Log.

## 2. Vai trò và phạm vi

| Vai trò | Phạm vi mặc định |
|---|---|
| BGĐ | Toàn trường, chủ yếu xem Dashboard/báo cáo |
| QLĐT | Toàn bộ dữ liệu học thuật, kỳ thi và điểm |
| PQLHV | Hồ sơ học viên, lớp và tổ chức học viên toàn trường |
| Trưởng khoa/Khoa | Dữ liệu giảng viên và kết quả thuộc khoa |
| Chủ nhiệm | Các lớp được phân công (PLATOON/CUSTOM) |
| Giảng viên | Course Offering được phân công |
| Cán bộ coi thi | Session/Room được phân công |
| Học viên | Dữ liệu cá nhân và các học phần/kỳ thi của bản thân |
| Admin | Tài khoản, cấu hình kỹ thuật và quyền hệ thống theo nguyên tắc tách biệt |

## 3. Ma trận quyền mức nghiệp vụ

Ký hiệu:
- **Quản lý:** tạo/sửa trong phạm vi được giao.
- **Xác nhận:** thực hiện bước xác nhận nghiệp vụ.
- **Thực hiện:** thao tác nghiệp vụ được giao.
- **Xem:** chỉ đọc.
- **—:** không có quyền mặc định.
- **Chưa chốt:** cần hoàn thiện Permission Matrix chi tiết; không tự cấp quyền.

| Chức năng | BGĐ | QLĐT | PQLHV | Khoa | Chủ nhiệm | Giảng viên | Coi thi | Học viên | Admin |
|---|---|---|---|---|---|---|---|---|---|
| Dashboard toàn trường | Xem | Xem | Theo scope | Theo khoa | Theo lớp | Theo phân công | Theo ca | Cá nhân | Chưa chốt |
| Quản lý học viên | Xem | Xem | Quản lý | — | Xem lớp | Xem lớp dạy | Danh sách ca | Hồ sơ mình | Không mặc định |
| Quản lý lớp/membership | Xem | Xem | Quản lý | — | Xem lớp giao | — | — | — | Không mặc định |
| Quản lý khoa/giảng viên | Xem | Xem | — | Quản lý khoa | — | Hồ sơ mình | — | — | Quản trị tài khoản |
| Quản lý môn/năm học/học kỳ | Xem | Quản lý | Xem | Theo khoa | Xem | Xem phân công | — | Xem môn mình | — |
| Mở Course Offering | Xem | Quản lý | Xem | Theo phân công | — | — | — | — | — |
| Chỉnh roster Course Offering | Xem | Quản lý | Quản lý | — | Theo quy trình xác nhận | Xem | — | — | — |
| Nhập KTTX/TH/GHP | Xem | Theo dõi | Xem | Xem/xác nhận | Xem | Thực hiện | — | Xem điểm mình | — |
| Xác nhận điểm thành phần | Xem | Theo dõi | — | Xác nhận | — | Gửi/sửa theo quy trình | — | — | — |
| Nhập CP/thi lại/cải thiện/bổ sung | Xem | Thực hiện | Xem | Xem | Xem | — | — | — | — |
| Tạo/công bố kỳ thi | Xem | Quản lý | Xem | Xem | Xem kết quả tư cách lớp giao | Xem phân công | Xem phân công | Xem lịch mình | — |
| Lập biên bản xét tư cách | — | Quản lý/khởi tạo đợt xét | Theo dõi | Theo khoa | Xem lớp giao | — | — | — | — |
| Phê duyệt tư cách dự thi | Xem tổng hợp | Theo dõi/tiếp nhận kết quả | Theo dõi | Xem theo khoa | Phê duyệt cuối cùng lớp được giao | — | — | — | — |
| Lập danh sách thí sinh từ biên bản đã duyệt | Xem | Thực hiện | Xem | Xem | Xem lớp giao | — | — | Xem lịch mình | — |
| Phân phòng/cán bộ coi thi | Xem | Quản lý | — | — | Xem | Có mặt nếu vấn đáp | Xem phân công | Xem phòng/SBD | — |
| Điểm danh/biên bản | Xem | Xem/xử lý | Xem | — | Xem lớp | — | Thực hiện | Xem trạng thái mình | — |
| Đăng ký thi lại/cải thiện | Xem | Duyệt | Xem | — | Xem lớp | — | — | Gửi/hủy trước hạn | — |
| Lập danh sách thi bổ sung | Xem | Thực hiện | Xem | — | Xem lớp | — | — | — | — |
| Gửi phúc khảo | Xem | Xử lý | — | — | Xác nhận | — | — | Gửi | — |
| Khóa/mở khóa bảng điểm | Xem | Thực hiện | — | — | — | — | — | Xem kết quả | — |
| Quản lý thời khóa biểu/lịch giảng dạy | Xem | Quản lý/theo dõi | Xem theo scope | Theo khoa | Xem lớp giao | Xem lịch được phân công | — | Xem lịch liên quan | — |
| Điều chỉnh lịch/đổi phòng/đổi giảng viên | — | Theo thẩm quyền | — | — | — | — | — | — | — |
| Lập sổ đầu bài | Xem | Theo dõi | Xem theo scope | Theo khoa | Xem lớp giao | Lập/xác nhận buổi dạy | — | — | — |
| Kiểm tra/xác nhận sổ đầu bài | Xem | Theo dõi/kiểm tra/mở lại | Xem theo scope | Theo khoa | Kiểm tra theo quyền được giao | Xác nhận buổi do mình dạy | — | — | — |
| Theo dõi chuyên cần | Xem tổng hợp | Xem toàn bộ | Quản lý/theo dõi | Theo khoa | Theo lớp giao | Theo học phần được phân công | — | Cá nhân | — |
| Lập biên bản xét tư cách | — | Quản lý/khởi tạo đợt xét | Theo dõi | Theo khoa | Xem lớp giao | — | — | — | — |
| Phê duyệt biên bản xét tư cách | Xem tổng hợp | Theo dõi | Theo dõi | Xem theo khoa | Phê duyệt cuối cùng lớp được giao | — | — | — | — |
| Báo cáo | Toàn trường | Toàn bộ nghiệp vụ | Học viên/lớp | Khoa | Lớp giao | Học phần giao | Ca giao | Cá nhân | Chưa chốt |
| Audit Log toàn hệ thống | — | Theo quyền | Theo quyền | Theo quyền | — | Cá nhân | Cá nhân | Cá nhân | Xem |
| Quản lý tài khoản nhân sự | — | Theo nhiệm vụ | Theo nhiệm vụ | Trong khoa | — | — | — | — | Quản lý kỹ thuật |
| Tạo tài khoản học viên | — | Theo phân công | Toàn trường | — | Lớp giao | — | — | — | Không mặc định |
| Đặt lại mật khẩu, khóa/mở tài khoản (*) | — | — | Học viên toàn trường | Giảng viên trong khoa | Học viên lớp giao | — | — | — | Nhân sự và kỹ thuật |
| Đổi vai trò và phạm vi dữ liệu (*) | — | Vai trò Coi thi và ca/phòng thi | Vai trò Chủ nhiệm và lớp | Vai trò Giảng viên và khoa mình phụ trách | — | — | — | — | Mọi tài khoản nhân sự |
| Liên kết tài khoản với hồ sơ giảng viên (*) | — | Toàn trường | — | Giảng viên trong khoa | — | — | — | — | Toàn trường |

(*) Quy tắc chi tiết tại `DEC-ADR-019` trong `docs/DECISIONS.md` (chờ chủ repo xác nhận). "Giảng viên trong khoa" là tài khoản chỉ có vai trò `GIANG_VIEN` và chỉ thuộc các khoa mà người thao tác phụ trách.

## 4. Quyền nhạy cảm

1. **BGĐ:** không trực tiếp sửa điểm, duyệt/khóa bảng điểm hoặc duyệt từng kỳ thi.
2. **QLĐT:** duyệt/khóa/mở khóa bảng điểm; nhập CP; xử lý phúc khảo; tổ chức thi.
3. **PQLHV:** quản lý hồ sơ học viên và tổ chức lớp; không được tự sửa điểm.
4. **Khoa:** xác nhận điểm thành phần; không tự mở khóa bảng điểm đã xác nhận.
5. **Chủ nhiệm:** phê duyệt cuối cùng biên bản xét duyệt tư cách dự thi trong phạm vi lớp được phân công; kiểm tra yêu cầu phúc khảo; kiểm tra sổ đầu bài theo quyền được giao; không sửa điểm. Không có bước xác nhận danh sách dự thi riêng.
6. **Giảng viên:** nhập KTTX/TH/GHP; không nhập CP.
7. **Cán bộ coi thi:** điểm danh và ghi biên bản; không nhập điểm.
8. **Học viên:** chỉ xem dữ liệu cá nhân, đăng ký và gửi phúc khảo.
9. **Admin:** quản trị kỹ thuật/tài khoản; không mặc nhiên được phép thực hiện thay QLĐT các thao tác nghiệp vụ.

## 5. Các quyết định còn mở
- Quyền chi tiết của BGĐ với Audit Log và yêu cầu giải trình.
- Quyền Admin xem dữ liệu nghiệp vụ ở mức nào.
- Quyền sửa điểm do giảng viên khác nhập trong cùng học phần.
- Người có quyền điều chỉnh lịch, lập/xác nhận/mở lại sổ đầu bài.
- Chi tiết quy trình mở lại/khởi tạo đợt xét lại sau khi biên bản tư cách đã được Chủ nhiệm phê duyệt.
- Chi tiết phân quyền theo trưởng khoa, người quản lý đơn vị và quyền cấp/thu hồi cụ thể (phần quản lý tài khoản: đã đề xuất tại `DEC-ADR-019`, chờ chủ repo xác nhận).
- Các quyền này phải được hoàn thiện bằng permission catalog có mã quyền rõ ràng; không dùng kiểm tra role hard-coded rải rác trong UI.
