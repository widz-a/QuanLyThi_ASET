# QuanLyThi_ASET – Business Workflows & Business Rules

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


## 1. Mở học phần

**Chủ thể:** QLĐT.

1. Chọn năm học và học kỳ.
2. Chọn môn học.
3. Chọn lớp PLATOON hoặc CUSTOM.
4. Chọn một giảng viên chính và các giảng viên hỗ trợ.
5. Hệ thống lấy membership hiện hành của lớp.
6. QLĐT rà soát roster và xác nhận.
7. Mở Course Offering; lưu roster snapshot.

**Quy tắc:** QLĐT và PQLHV có thể chỉnh roster theo quyền. Mọi thay đổi ghi actor/time/content. Chuyển lớp sau khi mở học phần không tự động xóa học viên khỏi roster hiện tại. Học phần mở sau thời điểm chuyển dùng membership mới.

## 2. Nhập và xác nhận điểm thành phần

**Chủ thể:** Giảng viên → Khoa → QLĐT.

1. Giảng viên chính/hỗ trợ nhập KTTX, TH, GHP.
2. Giảng viên gửi bảng điểm.
3. Khoa kiểm tra và xác nhận.
4. QLĐT theo dõi tiến độ.
5. Nếu cần sửa sau xác nhận:
   - Giảng viên gửi yêu cầu sửa kèm lý do.
   - Khoa xem xét.
   - QLĐT mở lại bảng điểm.
   - Giảng viên chỉnh sửa.
   - Khoa xác nhận lại.
6. Hệ thống lưu điểm cũ/mới, người thao tác, thời gian và lý do.

**Chưa chốt:** quyền sửa điểm do một giảng viên khác nhập trong cùng Course Offering. Không tự cấp quyền rộng hơn phân công đã có.

## 3. Lập kỳ thi và danh sách dự thi

**Chủ thể:** QLĐT; Chủ nhiệm xác nhận danh sách trong phạm vi được giao.

1. QLĐT tạo Exam.
2. Thêm các Subject Exam.
3. Chọn Course Offering/lớp và hình thức thi.
4. Hệ thống lấy roster và kiểm tra điều kiện.
5. Chủ nhiệm kiểm tra/xác nhận danh sách đủ điều kiện trong lớp được giao.
6. QLĐT bố trí Session, Rooms, cán bộ coi thi và giảng viên bắt buộc (nếu vấn đáp).
7. Hệ thống kiểm tra sức chứa và xung đột.
8. QLĐT công bố lịch.

**Điều kiện dự thi:** BP ≥ 5, trạng thái học tập hợp lệ và các điều kiện bổ sung do QLĐT cấu hình. Không có ngoại lệ bỏ qua điều kiện.

**Mốc kiểm tra:** khi tạo danh sách, trước công bố, trước khi kỳ thi bắt đầu. Không có thao tác khóa danh sách riêng; danh sách tiếp tục được cập nhật theo điều kiện cho đến khi thi bắt đầu.

## 4. Phân phòng, SBD và phân công coi thi

- Tự động phân theo sức chứa và thứ tự danh sách.
- Một phòng chỉ chứa thí sinh của một lớp.
- Một lớp không được chia thành nhiều ca cho cùng môn trong cùng kỳ thi.
- Một lớp có thể thi nhiều môn trong cùng kỳ thi ở ca khác nhau.
- Lần thi thông thường: SBD theo STT trong lớp PLATOON/CUSTOM liên quan đến học phần.
- Thi lại và trường hợp tương tự: xếp theo thứ tự tên học viên để cấp SBD.
- SBD giữ nguyên khi chia phòng; thay đổi lớp không làm thay đổi SBD của lần thi đã diễn ra.
- Mỗi phòng có đúng 2 cán bộ coi thi.
- Thi vấn đáp: ít nhất một giảng viên thuộc khoa giảng dạy môn phải hiện diện ở mỗi phòng; QLĐT nhập điểm.

**Chưa chốt:** cách xử lý trùng tên, định dạng SBD và quy tắc sắp xếp tên tiếng Việt khi có dấu/không dấu. Cần quy định thuật toán ổn định, có tie-breaker bằng mã học viên.

## 5. Mất điều kiện dự thi

### 5.1 Trước khi kỳ thi bắt đầu
Nếu học viên mất điều kiện:
- Tự động chuyển trạng thái không đủ điều kiện.
- Loại khỏi danh sách dự thi.
- Cập nhật phân phòng và số lượng.
- Giữ nguyên SBD của các thí sinh còn lại nếu có thể.
- Ghi lý do, before/after, thời điểm và nguồn phát hiện.
- Thông báo học viên, chủ nhiệm và QLĐT.

### 5.2 Sau khi kỳ thi đã bắt đầu
Quyết định đã chốt: hệ thống vẫn tự động loại học viên và cập nhật phân phòng. Phải:
- Bảo toàn lịch sử danh sách/phòng trước thay đổi.
- Ghi Audit Log.
- Thông báo các bên liên quan.
- Không xóa dữ liệu điểm danh/biên bản đã phát sinh.

**Ghi chú thiết kế:** vì thay đổi có thể xảy ra trong lúc ca thi vật lý đang diễn ra, UI phải hiển thị rõ thời điểm và phạm vi cập nhật. Không được xóa hoặc sửa ngược dữ liệu điểm danh đã ghi. Trường hợp thay đổi khác không phải mất điều kiện cần QLĐT phê duyệt.

## 6. Điểm danh và hoàn thành ca thi

1. Cán bộ coi thi mở ca/phòng được phân công.
2. Điểm danh từng học viên: có mặt, vắng có lý do, vắng không lý do.
3. Có thể ghi chú và lập nội dung vi phạm/sự cố dạng văn bản.
4. Cán bộ coi thi xác nhận hoàn thành.
5. Hệ thống lưu người thao tác, thời gian, phòng, điểm danh và biên bản; chuyển Session sang Đã hoàn thành.

**Vắng có lý do:** CP ở trạng thái Chưa có điểm, chờ thi bổ sung.  
**Vắng không lý do:** không tự gán CP = 0; đưa vào hàng đợi QLĐT xử lý.  
**Vi phạm:** chỉ ghi nhận; QLĐT quyết định kết quả.

## 7. Đăng ký thi lại/cải thiện/bổ sung

- Đợt đăng ký gắn với một Exam; Exam có thể có nhiều môn.
- Học viên có thể đăng ký nhiều môn trong một yêu cầu; duyệt theo từng môn.
- Thi lại: hệ thống xác định đủ điều kiện, học viên chủ động đăng ký, QLĐT duyệt/từ chối.
- Không đăng ký: học phần tiếp tục chưa hoàn thành.
- Thi cải thiện: học viên đã đạt chủ động đăng ký, QLĐT duyệt.
- Thi bổ sung: QLĐT lập danh sách từ người vắng có lý do.
- QLĐT cấu hình thời gian đăng ký.
- Học viên được tự hủy trước hạn; sau hạn liên hệ QLĐT.
- Sau khi được duyệt, học viên không tự sửa/hủy; QLĐT quyết định.
- Đăng ký có xung đột vẫn được gửi nhưng phải cảnh báo; QLĐT xử lý trước khi duyệt/chốt lịch.
- Khi Exam bị hủy, QLĐT chọn hủy đăng ký hoặc giữ để chuyển kỳ thi khác; có thể chuyển hàng loạt/từng môn, lưu nguồn/đích/lịch sử; QLĐT quyết định giữ duyệt cũ hay duyệt lại.
- QLĐT được hủy đăng ký đã duyệt với lý do bắt buộc, audit và thông báo.

### Giới hạn và trường hợp vắng
| Tình huống | Kết quả |
|---|---|
| Số lần thi lại CP | Một lần |
| Số lần thi cải thiện CP | Một lần |
| Vắng thi cải thiện | Giữ CP cũ; vẫn tính đã dùng quyền cải thiện |
| Vắng thi lại không lý do | Tính đã dùng quyền; nếu chưa đạt thì học lại toàn bộ |
| Vắng thi lại có lý do | Không tính đã dùng quyền; được thi bổ sung, kết quả tính là lần thi lại |
| Vắng thi bổ sung không lý do | Kết thúc quyền thi lại; nếu chưa đạt thì học lại toàn bộ |

Không tự động gán CP = 0 cho bất kỳ trường hợp vắng nào.

## 8. Tính điểm

### 8.1 Công thức
Có TH:
`BP = (KTTX + TH + 2 × GHP) / 4`

Không có TH:
`BP = (KTTX + 2 × GHP) / 3`

`HP = BP × 0.4 + CP × 0.6`

### 8.2 Làm tròn
- Thang 0–10, bước 0,5.
- 0,00–0,24 xuống .0.
- 0,25–0,74 thành .5.
- 0,75–0,99 lên số nguyên tiếp theo.
- Làm tròn BP trước khi tính HP; tính HP bằng BP đã làm tròn và CP, rồi làm tròn HP.

### 8.3 Đạt/trượt và thi lại
- BP < 5: không đủ điều kiện thi CP, phải học lại toàn bộ.
- BP ≥ 5: đủ điều kiện thi CP.
- Đạt khi BP và CP đều ≥ 5.
- CP thi lại ≥ 5: thay CP cũ bằng CP mới, giữ BP và tính lại HP.
- CP thi lại < 5: học lại toàn bộ.
- Thi cải thiện: CP chính thức tạm thời là điểm cao nhất giữa các lần thi; quy tắc phải cấu hình được.
- Lưu mọi attempt riêng biệt, không ghi đè.

## 9. Phúc khảo CP

1. Học viên gửi yêu cầu bất kỳ lúc nào; không có cutoff cố định.
2. Chủ nhiệm xác nhận/kiểm tra.
3. QLĐT quyết định tiếp nhận hoặc từ chối.
4. Nếu tiếp nhận, QLĐT xử lý và cập nhật CP khi cần.
5. Nếu bảng điểm đã khóa, QLĐT mở khóa trước.
6. Bắt buộc lý do và lưu điểm cũ/mới, actor/time.
7. Tính lại HP.
8. Trạng thái: PENDING_HOMEROOM, PENDING_REVIEW, ACCEPTED, REJECTED, PROCESSING, COMPLETED.

## 10. Duyệt, khóa và công bố bảng điểm

- QLĐT kiểm tra CP và kết quả tính toán.
- QLĐT duyệt/khóa bảng điểm.
- Khóa đồng thời là công bố chính thức.
- Chỉ QLĐT được mở khóa, có lý do.
- Mở khóa toàn bảng hoặc từng học viên.
- Mọi thay đổi lưu audit.
- BGĐ không trực tiếp duyệt/khóa/sửa bảng điểm.

## 11. Thông báo và deadline

Kênh: Notification Center + Email.  
Sự kiện: lịch thi công bố/thay đổi; thêm/xóa thí sinh; yêu cầu xác nhận; công bố điểm; phúc khảo; phân công coi thi; nhắc nhập điểm; nhắc xác nhận bảng điểm; nhắc hoàn thành ca; nhắc QLĐT xử lý vắng/vi phạm/phúc khảo.

QLĐT đặt deadline theo học phần/kỳ thi. Hệ thống hiển thị đúng hạn/quá hạn và nhắc việc; không tự khóa thao tác khi quá hạn. Mốc nhắc cụ thể chưa chốt.

## 12. Báo cáo

- Tỷ lệ đạt/trượt theo học phần.
- Điểm trung bình theo lớp/trung đội.
- Điểm cao nhất/thấp nhất.
- Danh sách không đủ điều kiện dự thi.
- Danh sách thi lại/cải thiện.
- Kết quả theo khoa.
- Xuất Excel/PDF; lọc theo năm học, học kỳ, khoa, lớp, môn, kỳ thi, trạng thái.
- Luôn áp dụng Data Scope.
