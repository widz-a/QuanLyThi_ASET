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

## 3. Tổ chức thi từ kết quả phê duyệt tư cách dự thi

**Chủ thể:** Chủ nhiệm lớp phê duyệt tư cách dự thi; QLĐT tổ chức kỳ thi.

1. Hệ thống tổng hợp và đánh giá điều kiện dự thi theo từng học viên/Course Offering từ dữ liệu nguồn.
2. Hệ thống lập biên bản xét duyệt tư cách, phân loại đủ điều kiện, chưa đủ điều kiện và chờ bổ sung dữ liệu.
3. Chủ nhiệm lớp kiểm tra, đối chiếu trường hợp đặc biệt và phê duyệt cuối cùng trong phạm vi lớp được phân công. Nếu dữ liệu chưa đầy đủ hoặc cần chỉnh sửa, Chủ nhiệm trả lại kèm lý do.
4. Khi phê duyệt, hệ thống lưu snapshot bất biến của biên bản và kết quả xét duyệt.
5. QLĐT tạo Exam/Subject Exam, chọn Course Offering và sử dụng danh sách học viên đủ điều kiện từ biên bản đã được Chủ nhiệm phê duyệt để lập danh sách thí sinh. Không có bước xác nhận danh sách dự thi độc lập lần thứ hai.
6. QLĐT bố trí Session, Rooms, cán bộ coi thi và giảng viên bắt buộc (nếu vấn đáp).
7. Hệ thống kiểm tra sức chứa và xung đột.
8. QLĐT công bố lịch.

**Điều kiện dự thi:** BP ≥ 5, trạng thái học tập hợp lệ, điều kiện chuyên cần đã được xác nhận và các điều kiện bổ sung do QLĐT cấu hình. Không có ngoại lệ thủ công bỏ qua điều kiện. Biên bản đã duyệt là căn cứ chính thức; thay đổi dữ liệu nguồn sau đó không được âm thầm sửa snapshot mà phải kích hoạt quy trình xét lại/tạo phiên bản mới.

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


## 13. Lập và điều chỉnh thời khóa biểu/lịch giảng dạy

**Chủ thể:** QLĐT và các vai trò được phân quyền theo quy trình Học viện.

1. Lập lịch dự kiến cho Course Offering, xác định lớp, học phần, giảng viên chính/hỗ trợ, phòng/địa điểm, ngày, tiết và nội dung dự kiến.
2. Xem lịch theo tuần, tháng hoặc học kỳ.
3. Trước khi lưu/công bố, hệ thống kiểm tra xung đột giảng viên, lớp và phòng.
4. Khi đổi lịch, đổi phòng, đổi giảng viên, nghỉ, học thay hoặc học bù, tạo phiên bản thay đổi; không ghi đè lịch sử.
5. Lưu lịch cũ/mới, người thay đổi, thời gian, lý do và các lớp/học viên chịu ảnh hưởng.
6. Theo dõi tổng số tiết kế hoạch, thực tế và còn thiếu theo Course Offering.

**Nguyên tắc dữ liệu:** lịch dự kiến là kế hoạch; sổ đầu bài là bằng chứng buổi học thực tế. Hai loại bản ghi không được hợp nhất.

## 14. Lập, xác nhận và kiểm tra sổ đầu bài

**Chủ thể:** Giảng viên; Chủ nhiệm/cán bộ quản lý lớp có thẩm quyền; QLĐT theo dõi.

1. Sau buổi học, giảng viên lập sổ đầu bài, ghi ngày/tiết thực tế, nội dung, số tiết, sĩ số, có mặt, danh sách vắng và ghi chú.
2. Nếu có giảng viên dạy thay, nghỉ/chuyển lịch hoặc nội dung chưa hoàn thành, ghi nhận rõ thông tin và lý do.
3. Giảng viên xác nhận buổi học.
4. Chủ nhiệm hoặc cán bộ được phân quyền kiểm tra/xác nhận theo quy trình đã được Học viện phê duyệt.
5. QLĐT theo dõi các buổi thiếu sổ, chưa xác nhận, lệch lịch hoặc bất thường về số tiết.
6. Nếu bản ghi đã xác nhận cần sửa, người có thẩm quyền thực hiện mở lại có lý do; mọi phiên bản cũ vẫn được bảo toàn.

**Cảnh báo/validation:**
- Lịch dự kiến đã qua nhưng chưa có sổ đầu bài.
- Buổi học đã có sổ nhưng chưa được giảng viên xác nhận.
- Thông tin thực tế không khớp lịch dự kiến.
- Số tiết thực tế vượt giới hạn hợp lý mà không có giải trình.

## 15. Tổng hợp chuyên cần

1. Dữ liệu có mặt/vắng được lấy từ sổ đầu bài của từng buổi thực tế.
2. Hệ thống tổng hợp theo học viên và Course Offering.
3. Phân biệt vắng có lý do và vắng không lý do; tính số buổi/số tiết vắng và số tiết tham gia.
4. Cung cấp tra cứu lịch sử, thống kê theo lớp/trung đội/toàn trường và cảnh báo bất thường.
5. Dữ liệu chuyên cần được đóng băng theo snapshot khi lập/duyệt biên bản xét tư cách; các chỉnh sửa sau đó không làm thay đổi snapshot đã duyệt.

**Ngưỡng chuyên cần đã được xác nhận:** học viên không đủ điều kiện dự thi theo tiêu chí chuyên cần nếu tổng số tiết vắng vượt quá **20% tổng số tiết theo kế hoạch** của Course Offering tương ứng (`AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 20%`). Trường hợp `AttendanceRate <= 20%` (bao gồm biên đúng bằng `20%`) đạt tiêu chí chuyên cần. Nếu Course Offering chưa có hoặc có tổng số tiết kế hoạch bằng `0`, hệ thống tuyệt đối không tự coi là đủ điều kiện mà xếp vào trạng thái chờ bổ sung dữ liệu (`NeedsData`). Hệ thống vẫn phân biệt vắng có lý do và vắng không lý do (việc tính vắng có lý do vào tổng tiết vắng xét điều kiện được giữ cấu hình hóa, mặc định tính trên tổng số tiết vắng).

## 16. Lập và phê duyệt biên bản xét duyệt tư cách dự thi

**Nguồn dữ liệu:** sổ đầu bài, chuyên cần, BP, trạng thái học viên và điều kiện bổ sung đã cấu hình.

1. Hệ thống tổng hợp dữ liệu theo học viên/Course Offering.
2. Đánh giá thành ba nhóm: Đủ điều kiện, Chưa đủ điều kiện, Chờ bổ sung dữ liệu.
3. Chủ nhiệm lớp kiểm tra, đối chiếu trường hợp đặc biệt và là người phê duyệt cuối cùng trong phạm vi lớp được phân công. Chủ nhiệm có thể trả lại biên bản kèm lý do để bổ sung dữ liệu hoặc chỉnh sửa.
4. Hệ thống tạo biên bản có thông tin Học viện/khoa/lớp/học phần/học kỳ/năm học; tổng số học viên; các danh sách và lý do; trường hợp cần xem xét; người lập, người phê duyệt; thời gian và trạng thái.
5. Khi Chủ nhiệm phê duyệt, hệ thống lưu snapshot bất biến của toàn bộ dữ liệu xét duyệt và kết quả.
6. Chỉ biên bản đã được Chủ nhiệm lớp phê duyệt mới được chuyển sang phân hệ tổ chức thi; không yêu cầu xác nhận danh sách dự thi riêng lần nữa.
7. Nếu dữ liệu nguồn thay đổi sau phê duyệt, biên bản cũ giữ nguyên. Muốn xét lại phải lập phiên bản/biên bản mới, liên kết bản trước và ghi lý do.
8. Hỗ trợ xuất PDF/Excel.

**Không được phép:** tự động cập nhật biên bản đã duyệt theo điểm/chuyên cần mới; thiếu dữ liệu bị tự động coi là không đủ điều kiện; sửa bản ghi sổ đầu bài đã xác nhận mà không qua mở lại.
