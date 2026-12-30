# QuanLyThi_ASET – QuanLyThi_ASET

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


**Bản cập nhật:** 16/12/2026  
**Trạng thái:** Tài liệu tổng hợp làm việc, chưa phải SRS cuối cùng.  
**Mục đích:** Làm cơ sở hoàn thiện SRS/PRD, kiến trúc, ERD, ma trận phân quyền và prompt cho AI coding agent.

## 1. Tổng quan dự án

Xây dựng ứng dụng web độc lập phục vụ tổ chức **thi học phần** và quản lý **điểm học phần** tại trường thuộc lực lượng CAND. Đây là bài tập lớn/đồ án, không phải triển khai production ngay, nhưng thiết kế cần có khả năng mở rộng và dữ liệu mẫu.

Phạm vi:
- Quản lý dữ liệu cần thiết: học viên, cán bộ, giảng viên, khoa, lớp, môn học, năm học, học kỳ, học phần.
- Tổ chức kỳ thi, ca thi, phòng thi, danh sách dự thi, phân công cán bộ coi thi.
- Nhập, kiểm tra, xác nhận, tính, công bố và khóa điểm.
- Thi lại, thi cải thiện, thi bổ sung, phúc khảo.
- Thông báo, báo cáo, Dashboard, phân quyền và Audit Log.

Không bao gồm:
- Quản trị toàn bộ nhà trường.
- Thi tốt nghiệp.
- Quản lý điểm tích lũy toàn khóa/điểm trung bình học kỳ.
- Tài liệu đính kèm.
- Backup/restore.
- Sơ đồ chỗ ngồi.
- Nhập Excel hàng loạt cho danh mục.

Tất cả mục tiêu nghiệp vụ ban đầu A–J đều được chọn: tự động hóa thi; quản lý thí sinh; phòng/ca thi và cán bộ coi thi; nhập/tính/tổng hợp điểm; hạn chế sai sót và gian lận; phê duyệt/công bố; phúc khảo/ngoại lệ; báo cáo; thay thế Excel/giấy; Dashboard BGĐ.

Dữ liệu danh mục được tạo trực tiếp trong ứng dụng. Excel được dùng cho nhập điểm và xuất báo cáo.

## 2. Người dùng, vai trò và phân quyền

### 2.1 Nhóm người dùng
1. Ban Giám đốc (BGĐ).
2. Phòng Quản lý đào tạo và bồi dưỡng nâng cao (QLĐT).
3. Phòng Quản lý học viên (PQLHV).
4. Khoa.
5. Chủ nhiệm lớp/trung đội.
6. Giảng viên.
7. Cán bộ coi thi.
8. Học viên.
9. Admin hệ thống (quản trị kỹ thuật/tài khoản, tách biệt trách nhiệm nghiệp vụ).

### 2.2 Mô hình phân quyền
- RBAC kết hợp Data Scope.
- Một người có thể có nhiều vai trò; quyền tổng hợp nhưng giới hạn theo phạm vi dữ liệu.
- Phân biệt đơn vị công tác, vai trò/trách nhiệm và phạm vi dữ liệu/phân công.
- Một cán bộ có thể đồng thời là nhân sự PQLHV, chủ nhiệm và cán bộ coi thi.
- Chủ nhiệm lớp/trung đội là cán bộ thuộc PQLHV, không phải đơn vị tổ chức độc lập.
- Không có tự đăng ký tài khoản.

### 2.3 Tạo tài khoản và quản trị vai trò
- Admin/cán bộ có thẩm quyền tạo tài khoản nhân sự.
- Chủ nhiệm tạo tài khoản học viên trong lớp được giao.
- PQLHV tạo tài khoản cho toàn bộ học viên.
- Trưởng khoa quản lý tài khoản/vai trò trong khoa mình.
- PQLHV quản lý vai trò cán bộ chủ nhiệm.
- QLĐT phân công cán bộ coi thi.
- Admin quản lý tài khoản nhân sự và quyền hệ thống.
- QLĐT/PQLHV tạo tài khoản học viên theo phạm vi.
- Mọi cấp, đổi, thu hồi vai trò phải ghi Audit Log.

### 2.4 Quyền theo vai trò
**BGĐ**
- Xem Dashboard và dữ liệu tổng thể.
- Không phê duyệt từng kỳ thi.
- Không trực tiếp sửa điểm, phê duyệt hoặc khóa từng bảng điểm.
- QLĐT kiểm tra, phê duyệt và khóa bảng điểm theo thẩm quyền BGĐ giao.
- Quyền chi tiết về Audit Log/yêu cầu giải trình cần hoàn thiện trong Permission Matrix.

**QLĐT**
- Quản lý môn học/học phần, kỳ thi, ca thi, phòng thi, danh sách dự thi, phân công coi thi.
- Nhập CP và điểm các lần thi lại/cải thiện/bổ sung.
- Theo dõi nhập điểm, tổng hợp điểm, xử lý phúc khảo, phê duyệt/khóa/mở khóa bảng điểm.
- Báo cáo, thống kê.
- Là đơn vị nhập điểm cho tất cả hình thức thi.

**PQLHV**
- Quản lý hồ sơ học viên, lớp/trung đội, tổ chức học viên.
- Quản lý danh sách đủ điều kiện dự thi, theo dõi vắng thi và kết quả.
- Thống kê theo lớp/trung đội.
- Phê duyệt biên bản xét duyệt tư cách dự thi trong phạm vi lớp được phân công; kết quả đã duyệt là căn cứ lập danh sách thí sinh.
- Tạo tài khoản học viên toàn trường.
- Được chỉnh sửa roster học phần theo quy trình đã thống nhất.

**Khoa**
- Quản lý thông tin giảng viên thuộc khoa.
- Quản lý môn học thuộc khoa trong phạm vi được giao.
- Phân công giảng viên theo thẩm quyền.
- Theo dõi tiến độ nhập điểm.
- Kiểm tra/xác nhận điểm thành phần do giảng viên nhập.
- Tổng hợp kết quả thuộc khoa.

**Giảng viên**
- Xem học phần/học viên được phân công.
- Một học phần có một giảng viên chính và nhiều giảng viên hỗ trợ.
- Giảng viên chính và hỗ trợ đều được nhập KTTX, TH, GHP như nhau.
- Gửi bảng điểm để khoa xác nhận.
- Đề nghị sửa điểm sau khi xác nhận.
- Không nhập CP; QLĐT nhập CP.

**Chủ nhiệm lớp/trung đội**
- Là cán bộ thuộc PQLHV.
- Có thể quản lý nhiều lớp PLATOON/CUSTOM; mỗi lớp chỉ có một chủ nhiệm tại một thời điểm.
- Tạo tài khoản học viên thuộc lớp.
- Xem chi tiết điểm thành phần và điểm học phần.
- Xem lịch thi, tình trạng dự thi, thống kê, thi lại và báo cáo trong phạm vi.
- Phê duyệt cuối cùng biên bản xét duyệt tư cách dự thi trong phạm vi lớp được phân công; không có bước xác nhận danh sách dự thi riêng.
- Kiểm tra/xác nhận yêu cầu phúc khảo trước khi chuyển QLĐT.
- Không tự sửa điểm.
- Lưu lịch sử phân công chủ nhiệm: lớp, cán bộ, thời gian bắt đầu/kết thúc, người thực hiện.

**Cán bộ coi thi**
- Không nhập điểm.
- Xem lịch thi, phòng, danh sách được phân công.
- Điểm danh: có mặt, vắng có lý do, vắng không lý do.
- Ghi nhận vi phạm/sự cố; xác nhận hoàn thành buổi thi.
- Mỗi phòng bố trí cố định 2 cán bộ coi thi.
- Thi vấn đáp: mỗi phòng phải có ít nhất một giảng viên thuộc khoa phụ trách môn hiện diện; QLĐT nhập điểm.

**Học viên**
- Xem lịch thi, phòng, SBD, điểm thành phần và điểm học phần.
- Gửi phúc khảo CP, theo dõi trạng thái.
- Đăng ký thi cải thiện; đăng ký thi lại theo điều kiện và quy trình.

## 3. Cơ cấu học thuật và dữ liệu

### 3.1 Khoa, năm học, học kỳ
- Chỉ có cấp Khoa, không có Bộ môn.
- Mỗi giảng viên thuộc đúng một khoa.
- Cấu trúc: Năm học → Học kỳ → Học phần.
- Một môn học có thể mở ở nhiều học kỳ/năm học.

### 3.2 Môn học và học phần
- Subject là danh mục chung: mã, tên, khoa phụ trách, trạng thái.
- Course Offering là một lần mở môn cho một lớp trong một học kỳ/năm học, có roster và giảng viên riêng.
- Một môn có thể có nhiều học phần ở các lớp khác nhau.
- Không quản lý tín chỉ hoặc số tiết lý thuyết/thực hành.

### 3.3 Lớp PLATOON và CUSTOM
Dùng một bảng `Classes` với loại:
- `PLATOON`: lớp quản lý/trung đội.
- `CUSTOM`: lớp riêng phục vụ giảng dạy, ví dụ nhóm ngoại ngữ theo trình độ.

Quy tắc:
- Mỗi học viên có đúng một PLATOON đang hiệu lực.
- Học viên có thể thuộc một hoặc nhiều CUSTOM.
- Membership có lịch sử thời gian.
- Chuyển lớp có hiệu lực ngay tại thời điểm chuyển.
- Học phần đã mở giữ nguyên roster tại thời điểm mở; chuyển lớp không tự động xóa học viên khỏi học phần đang diễn ra.
- Học phần mở sau chuyển lớp lấy roster lớp mới.
- Không xóa/ghi đè điểm, lịch sử thi và dữ liệu đã phát sinh.

Mô hình dự kiến:
- `Classes(Id, Code, Name, Type)`.
- `ClassMemberships(StudentId, ClassId, StartDate, EndDate, CreatedBy, Reason)`.
- Với PLATOON, một membership active/học viên; CUSTOM có thể nhiều membership đồng thời.

### 3.4 Chủ nhiệm lớp
- Có thể được giao PLATOON hoặc CUSTOM.
- Một chủ nhiệm có thể phụ trách nhiều lớp.
- Mỗi lớp một chủ nhiệm tại một thời điểm.
- Lưu lịch sử phân công.

### 3.5 Hồ sơ học viên
- Mã học viên, họ tên, ngày sinh, giới tính, quê quán.
- Điện thoại/email tùy chọn.
- Lớp quản lý PLATOON hiện tại.
- Trạng thái: đang học, bảo lưu, thôi học, đã tốt nghiệp.
- PQLHV thay đổi trạng thái; lưu lý do và ngày thay đổi; không cần quy trình phê duyệt.
- Thao tác vẫn ghi Audit Log.
- Không làm mất dữ liệu học tập/điểm/thi cũ.

### 3.6 Mã danh mục
Mã môn học và mã lớp do người dùng nhập hoặc hệ thống sinh; phải duy nhất.

## 4. Quản lý học phần

### 4.1 Mở học phần
Chỉ QLĐT:
1. Chọn năm học/học kỳ.
2. Chọn môn học.
3. Chọn lớp PLATOON hoặc CUSTOM.
4. Chọn một giảng viên chính và các giảng viên hỗ trợ.
5. Hệ thống lấy danh sách học viên hiện tại.
6. QLĐT kiểm tra và xác nhận roster.
7. Mở học phần.

### 4.2 Roster
- QLĐT và PQLHV có thể chỉnh sửa danh sách học viên.
- Mọi thay đổi lưu người thực hiện, thời gian và nội dung.
- Không xóa lịch sử học tập/kết quả.
- Roster học phần đã mở được giữ nguyên snapshot.
- Chuyển lớp không tự động đổi roster học phần đang diễn ra; học phần mới dùng lớp mới.

### 4.3 Trạng thái học phần
1. `DRAFT` – Bản nháp.
2. `OPEN` – Đang mở, đã xác nhận roster và giảng viên.
3. `TEACHING` – Đang giảng dạy/nhập điểm thành phần.
4. `EXAMINATION` – Đang tổ chức thi.
5. `FINALIZING` – Đang hoàn thiện điểm.
6. `COMPLETED` – Đã công bố điểm chính thức.
7. `CLOSED` – Đã đóng, không còn thao tác thông thường.

Phân biệt trạng thái học phần với trạng thái kỳ thi và bảng điểm.

### 4.4 Học viên còn nợ điểm
- Theo dõi trạng thái riêng từng học viên trong học phần.
- Học phần vẫn có thể công bố điểm/hoàn thành dù một số học viên còn nợ điểm.
- Các trường hợp tồn đọng được theo dõi riêng và tiếp tục xử lý sau.

## 5. Quản lý kỳ thi

### 5.1 Phạm vi và loại thi
Chỉ thi học phần, không thi tốt nghiệp:
- Thi kết thúc học phần.
- Thi cải thiện.
- Thi lại.
- Thi bổ sung.

### 5.2 Hình thức thi
- Tự luận, thực hành, vấn đáp, tiểu luận, bài tập lớn, kết hợp.
- Tiểu luận không cần phòng thi.
- Bài tập lớn có yêu cầu phòng thi.
- Hình thức khác nhìn chung cần phòng.
- Với thi kết hợp, các thành phần thi sử dụng cùng một phòng (8.49B).

### 5.3 Cấu trúc
`Exam → Subject Exam → Session → Rooms`
- Một lớp thi một môn trong một ca; một lớp không bị chia thành nhiều ca cho cùng một môn trong cùng kỳ thi (8.47B).
- Một lớp có thể thi nhiều môn trong cùng kỳ thi, các môn có thể được xếp vào các ca khác nhau (8.48A).
- Một ca có nhiều phòng.
- Cấu trúc kỳ thi: `Exam → Subject Exam → Session → Rooms`.

### 5.4 Phòng thi
Danh mục cố định:
- Mã phòng duy nhất.
- Tên phòng.
- Vị trí.
- Sức chứa tối đa.
- Trạng thái đang sử dụng/ngừng sử dụng.
Không quản lý thiết bị/cơ sở vật chất. Phòng được tái sử dụng nếu không trùng lịch; không xếp vượt sức chứa.

### 5.5 Danh sách dự thi
- Danh sách thí sinh được tạo từ kết quả biên bản xét duyệt tư cách đã được Chủ nhiệm lớp phê duyệt.
- Chủ nhiệm lớp kiểm tra và phê duyệt cuối cùng biên bản xét duyệt tư cách trong phạm vi lớp được phân công; không cần PQLHV duyệt lần hai.
- Nếu phát hiện sai sót, Chủ nhiệm trả lại biên bản kèm lý do để bổ sung/chỉnh sửa; mọi thay đổi phải được audit.
- QLĐT tổ chức thi từ danh sách học viên đủ điều kiện trong biên bản đã duyệt.
- Không duy trì bước xác nhận danh sách dự thi riêng sau bước phê duyệt tư cách.
- Điều kiện dự thi cơ bản gồm BP ≥ 5, trạng thái học tập hợp lệ và các điều kiện bổ sung do QLĐT cấu hình (8.53C). Không cho phép QLĐT bỏ qua điều kiện bằng ngoại lệ thủ công.
- Nếu hệ thống phát hiện học viên không đủ điều kiện: tự động chuyển trạng thái `Không đủ điều kiện`, ghi lý do, loại khỏi danh sách dự thi và thông báo QLĐT.
- Điều kiện dự thi được kiểm tra khi tạo danh sách, trước công bố và trước khi kỳ thi bắt đầu.
- Không có bước khóa danh sách dự thi riêng. Danh sách tiếp tục được cập nhật theo kiểm tra điều kiện cho đến khi kỳ thi bắt đầu (8.45C).
- Trước công bố có thể chỉnh sửa; sau công bố chỉ người có quyền được sửa, có audit và thông báo.
- Nếu học viên mất điều kiện sau khi danh sách đã công bố nhưng trước khi thi, tự động loại khỏi danh sách, cập nhật phân phòng/roster phòng, điều chỉnh số lượng; giữ nguyên SBD của các thí sinh còn lại nếu có thể và ghi Audit Log.
- Nếu phát hiện học viên không đủ điều kiện sau khi kỳ thi đã bắt đầu, hệ thống vẫn tự động loại học viên và cập nhật phân phòng theo quyết định 8.52B; mọi thay đổi phải được ghi nhận, thông báo và bảo toàn lịch sử. Đây là quy tắc đặc biệt được ưu tiên hơn nguyên tắc không tự cập nhật danh sách sau khi kỳ thi bắt đầu.

### 5.6 Phân phòng tự động
- Tự động phân theo sức chứa.
- Một phòng chỉ chứa học viên của một lớp, tuyệt đối không trộn lớp.
- Theo thứ tự danh sách, không random.
- Ví dụ lớp A 29, lớp B 31, sức chứa 30: phòng 101 A29; phòng 102 B30; phòng 103 B1.

### 5.7 Số báo danh
- Với lần thi thông thường, SBD dựa trên thứ tự/STT của thí sinh trong lớp liên quan đến học phần (PLATOON/CUSTOM); mỗi lớp có dãy riêng.
- Khi chia phòng, SBD không thay đổi.
- Với các trường hợp thi lại và trường hợp thi tương tự, danh sách được sắp xếp theo thứ tự tên học viên để xác định SBD (8.50).
- Khi học viên chuyển lớp, SBD của kỳ thi/học phần phát sinh sau đó có thể thay đổi theo lớp mới; phải giữ nguyên SBD và lịch sử của lần thi đã diễn ra.

### 5.8 Cán bộ coi thi và xung đột
- Mỗi phòng bố trí cố định 2 cán bộ coi thi (8.51A).
- Không phân công cùng cán bộ vào hai phòng trùng giờ.
- Kiểm tra trùng phòng, trùng cán bộ coi thi, trùng lịch học viên, trùng giảng viên bắt buộc có mặt ở phòng vấn đáp.

### 5.9 Điểm danh và hoàn thành
- Cán bộ coi thi đánh dấu có mặt/vắng có lý do/vắng không lý do, ghi chú tùy chọn.
- Lưu người thực hiện, thời gian, phòng.
- Cán bộ coi thi xác nhận hoàn thành; lưu thời điểm, điểm danh, vi phạm/sự cố; ca thi chuyển Đã hoàn thành.

### 5.10 Vắng thi và vi phạm
- Vắng có lý do: CP = Chưa có điểm đến kỳ thi bổ sung.
- Vắng không lý do: trạng thái `Vắng không lý do`, không tự gán CP=0; chuyển QLĐT xử lý.
- Vi phạm: chỉ ghi biên bản/nội dung; QLĐT quyết định điểm/kết quả.
- Không tự động đình chỉ hoặc hủy điểm.

### 5.11 Trạng thái kỳ thi
Bản nháp → Đã công bố → Đang diễn ra → Đã hoàn thành → Đã khóa.

### 5.12 Công bố và sửa lịch
- Chỉ QLĐT tạo và công bố lịch chính thức.
- Sau công bố, học viên xem lịch cá nhân; chủ nhiệm xem lớp được giao; cán bộ coi thi xem ca được phân công.
- QLĐT có thể sửa sau công bố; lưu before/after, actor, timestamp, reason.
- Thông báo các đối tượng bị ảnh hưởng và chạy lại kiểm tra xung đột/sức chứa.

### 5.13 Chỗ ngồi
Không quản lý sơ đồ/số thứ tự chỗ ngồi. Chỉ phân phòng và cấp SBD; cán bộ coi thi tự sắp xếp.

## 6. Quản lý điểm

### 6.1 Thành phần và quyền nhập
- KTTX, TH, GHP, CP, BP, HP.
- Giảng viên chính/hỗ trợ nhập KTTX, TH, GHP.
- QLĐT nhập CP và điểm thi lại/cải thiện/bổ sung.
- Khoa kiểm tra/xác nhận điểm thành phần.
- Cán bộ coi thi không nhập điểm.

### 6.2 Quy trình điểm thành phần
1. Giảng viên nhập KTTX/TH/GHP.
2. Giảng viên gửi bảng điểm.
3. Khoa kiểm tra/xác nhận.
4. QLĐT theo dõi.
5. Nếu cần sửa sau xác nhận: giảng viên gửi yêu cầu kèm lý do → khoa duyệt → QLĐT mở lại → giảng viên sửa → khoa xác nhận lại.
6. Lưu điểm cũ/mới, actor, timestamp, reason.

Giảng viên chính và giảng viên hỗ trợ đều có quyền nhập điểm như nhau. Phạm vi sửa điểm do người khác nhập chưa được người dùng xác nhận riêng; khi triển khai cần áp dụng quyền theo phiếu/bảng điểm được phân công và không tự suy diễn quyền vượt quá phân công.

### 6.3 Công thức
Nếu có TH:
`BP = (KTTX + TH + 2 × GHP) / 4`

Nếu không có TH:
`BP = (KTTX + 2 × GHP) / 3`

`HP = BP × 40% + CP × 60%`

- Thang 0–10.
- Làm tròn bước 0,5.
- 0,00–0,24 → xuống .0.
- 0,25–0,74 → .5.
- 0,75–0,99 → lên số nguyên.
- Ví dụ 7,24→7,0; 7,25→7,5; 7,75→8,0.
- Quy tắc áp dụng cho KTTX, TH, GHP, CP và HP.
- BP được làm tròn đến 0,5 trước khi tính HP; sau đó HP được tính từ BP đã làm tròn và CP, rồi tiếp tục làm tròn đến 0,5 (8.55A).

### 6.4 Điều kiện đạt và thi lại
- BP < 5: không đủ điều kiện thi CP, phải học lại toàn bộ học phần.
- BP ≥ 5: đủ điều kiện thi CP.
- CP < 5: không đạt; nếu BP ≥ 5 được thi lại CP mà không phải học lại toàn bộ.
- CP thi lại ≥ 5: dùng CP mới thay CP cũ, giữ BP và tính lại HP.
- CP thi lại vẫn < 5: phải học lại toàn bộ.
- Theo quy tắc hiện tại BP và CP đều phải ≥ 5 để đạt.

### 6.5 Thi cải thiện
- Học viên đã đạt có thể đăng ký thi cải thiện CP.
- Lưu tất cả lần thi.
- Quy tắc tạm thời: CP chính thức là điểm cao nhất trong các lần thi.
- Quy tắc cần cấu hình/thay đổi được.

### 6.6 Thi bổ sung
- Vắng có lý do: CP Chưa có điểm đến khi thi bổ sung.
- QLĐT lập danh sách dựa trên trường hợp vắng có lý do.
- Không tự động gán 0.

### 6.7 Phúc khảo
- Chỉ phúc khảo CP, không phúc khảo KTTX/TH/GHP.
- Học viên gửi bất cứ lúc nào; không áp đặt cutoff cố định.
- Quy trình: học viên gửi → chủ nhiệm xác nhận → QLĐT tiếp nhận/từ chối → QLĐT xử lý.
- QLĐT cập nhật CP nếu cần, phải có lý do.
- Bảng điểm khóa phải mở khóa trước khi sửa.
- Lưu điểm cũ/mới, actor, timestamp, reason; tính lại HP.

Trạng thái:
- `PENDING_HOMEROOM`: Chờ chủ nhiệm xác nhận.
- `PENDING_REVIEW`: Chờ QLĐT xem xét.
- `ACCEPTED`: Đã tiếp nhận.
- `REJECTED`: Bị từ chối.
- `PROCESSING`: Đang xử lý.
- `COMPLETED`: Đã có kết quả.

### 6.8 Khóa/mở khóa và công bố
- QLĐT phê duyệt và khóa bảng điểm.
- Khóa và công bố là một hành động.
- Chỉ QLĐT mở khóa, bắt buộc lý do.
- Hỗ trợ mở khóa cả bảng hoặc riêng một học viên.
- Lưu actor, thời gian, trạng thái trước/sau và mọi thay đổi điểm.
- BGĐ không trực tiếp duyệt/khóa từng bảng.

### 6.9 Lịch sử thi
- Mỗi lần thi là một bản ghi riêng.
- Lưu ngày thi, loại thi, điểm, trạng thái, kết quả.
- Hiển thị lịch sử theo học viên/học phần.
- Không ghi đè lần thi trước.
- Điểm chính thức xác định theo quy tắc thi lại/cải thiện.
- Điều chỉnh ghi Audit Log.

## 7. Đăng ký thi lại/cải thiện/bổ sung

### 7.1 Mô hình đăng ký
- Mỗi đợt đăng ký gắn với một kỳ thi cụ thể; một kỳ thi có thể gồm nhiều môn.
- Học viên có thể chọn nhiều môn đủ điều kiện trong một yêu cầu đăng ký; QLĐT có thể xử lý toàn yêu cầu hoặc từng môn riêng, trạng thái duyệt được lưu theo từng môn.
- Thi lại: hệ thống xác định học viên đủ điều kiện, thông báo để học viên chủ động đăng ký; QLĐT phê duyệt/từ chối. Học viên đủ điều kiện nhưng không đăng ký thì học phần tiếp tục ở trạng thái chưa hoàn thành, không tự động xử lý.
- Thi cải thiện: học viên đã đạt được đăng ký; QLĐT phê duyệt.
- Thi bổ sung: QLĐT lập danh sách dựa trên học viên vắng có lý do.
- QLĐT thiết lập thời gian bắt đầu/kết thúc đăng ký theo từng kỳ thi/đợt đăng ký.
- Học viên được tự hủy đăng ký trước hạn; sau hạn phải liên hệ QLĐT. Sau khi được duyệt, học viên không thể tự sửa/hủy; phải gửi yêu cầu để QLĐT quyết định.
- QLĐT có thể duyệt/từ chối từng đăng ký hoặc duyệt/từ chối hàng loạt. Từ chối bắt buộc có lý do.
- Đăng ký nhiều môn có xung đột lịch vẫn được phép gửi nhưng hệ thống cảnh báo học viên và QLĐT; QLĐT phải giải quyết trước khi duyệt và không được chốt lịch thi nếu còn xung đột chưa xử lý.
- Nếu QLĐT hủy kỳ thi đã có đăng ký, QLĐT chọn hủy đăng ký và thông báo hoặc giữ đăng ký ở trạng thái chờ chuyển sang kỳ thi khác. Việc chuyển có thể thực hiện hàng loạt hoặc theo từng học viên/môn; lưu kỳ thi nguồn/đích, người thực hiện, thời gian, lý do và lịch sử gốc. QLĐT chọn giữ trạng thái duyệt cũ hay yêu cầu duyệt lại.
- QLĐT có thể hủy đăng ký đã duyệt; bắt buộc có lý do, ghi trạng thái trước/sau và thông báo học viên/chủ nhiệm.

### 7.2 Giới hạn số lần và trường hợp vắng
- Mỗi học viên chỉ có một lần thi lại CP.
- Mỗi học viên chỉ có một lần thi cải thiện CP.
- Vắng thi cải thiện: giữ CP chính thức trước đó, không có điểm CP mới, nhưng tính là đã sử dụng quyền cải thiện.
- Vắng thi lại không lý do: tính là đã sử dụng quyền thi lại; nếu vẫn chưa đạt thì phải học lại toàn bộ học phần.
- Vắng thi lại có lý do: không tính đã sử dụng quyền thi lại; được thi bổ sung và kết quả thi bổ sung được tính là lần thi lại.
- Vắng thi bổ sung không lý do: kết thúc quyền thi lại; nếu chưa đạt thì phải học lại toàn bộ học phần.
- Không tự động gán CP = 0 cho các trường hợp vắng; trạng thái vắng và quyết định xử lý được lưu riêng.

### 7.3 Kiểm tra điều kiện và danh sách dự thi
- Kiểm tra điều kiện khi tạo danh sách, trước công bố và trước khi kỳ thi bắt đầu.
- Không có cơ chế ngoại lệ cho phép QLĐT bỏ qua điều kiện dự thi.
- Nếu mất điều kiện sau công bố, hệ thống tự loại khỏi danh sách, cập nhật phòng/roster và thông báo các bên liên quan; bảo toàn SBD của các thí sinh còn lại khi có thể.
- Nếu phát hiện mất điều kiện sau khi kỳ thi đã bắt đầu, hệ thống vẫn tự động loại và cập nhật phân phòng theo quyết định 8.52B; mọi thay đổi phải được audit và thông báo.

## 8. Thông báo và thời hạn

### 8.1 Kênh
Notification Center + Email.
- Thông báo quan trọng không được tắt.
- Thông báo thông thường có thể cấu hình theo sở thích người dùng.

### 8.2 Sự kiện thông báo
- Lịch thi công bố/thay đổi.
- Học viên được thêm/xóa khỏi danh sách dự thi.
- Yêu cầu xác nhận danh sách.
- Công bố bảng điểm.
- Phúc khảo tiếp nhận/từ chối/có kết quả.
- Phân công cán bộ coi thi.
- Nhắc giảng viên nhập điểm.
- Nhắc khoa xác nhận bảng điểm.
- Nhắc cán bộ coi thi xác nhận hoàn thành.
- Nhắc QLĐT xử lý vắng thi, vi phạm, phúc khảo.
Không xây dựng UI cấu hình tùy chỉnh từng loại thông báo.

### 8.3 Thời hạn
- QLĐT thiết lập hạn nhập điểm, xác nhận bảng điểm và xử lý phúc khảo theo học phần/kỳ thi.
- Hiển thị đúng hạn/quá hạn và gửi nhắc nhở.
- Không tự động khóa thao tác khi hết hạn.
- Mốc nhắc cụ thể chưa chốt.

## 9. Báo cáo và Dashboard

### 9.1 Báo cáo
- Tỷ lệ đạt/trượt theo học phần.
- Điểm trung bình theo lớp/trung đội.
- Điểm cao nhất/thấp nhất.
- Danh sách không đủ điều kiện dự thi.
- Danh sách thi lại/cải thiện.
- Kết quả theo khoa.
- Xuất bảng điểm Excel `.xlsx` và PDF.
- Có mẫu dựng sẵn và bộ lọc: năm học, học kỳ, khoa, lớp, môn, kỳ thi, trạng thái.
- Báo cáo luôn tôn trọng Data Scope.

### 9.2 Dashboard
Chỉ mức cơ bản:
- Tổng số học viên.
- Tổng số học phần.
- Số kỳ thi sắp diễn ra.
- Số bảng điểm chưa hoàn thành.
- Tỷ lệ đạt/trượt.
- Thông báo/công việc cần xử lý.

Không phân tích xu hướng nhiều học kỳ, phân bố điểm chuyên sâu hay phát hiện bất thường.
Dashboard dùng chung shell, widget theo vai trò/scope. Có thể ẩn/hiện widget theo cá nhân nhưng không đổi quyền dữ liệu.

## 10. UX và giao diện

- Phong cách hiện đại, trang trọng, phù hợp trường CAND.
- Màu navy, trắng, trung tính.
- Sidebar trái, Header trên.
- KPI cards, biểu đồ cơ bản, bảng dữ liệu.
- Radzen Components và design system nhất quán.
- Desktop/Tablet ưu tiên; mobile tập trung lịch thi, điểm, thông báo, phúc khảo.
- Menu tự động theo quyền, phân nhóm nghiệp vụ; không tùy chỉnh/ghim/sắp xếp menu.
- Người nhiều vai trò có quyền tổng hợp, không chuyển giao diện.
- Tìm kiếm toàn hệ thống trên Header theo mã/họ tên học viên, mã/tên học phần, mã kỳ thi; kết quả luôn theo Role/Permission/Data Scope; không lưu lịch sử/gợi ý nâng cao.
- Hồ sơ cá nhân: xem thông tin, đổi mật khẩu, cập nhật email/số điện thoại; không tự sửa mã học viên, khoa, lớp, chức vụ.
- Lịch sử hoạt động cá nhân: xem hoạt động của chính mình, không xem người khác.

## 11. Danh mục và tệp

### 11.1 Đơn vị quản lý danh mục
| Đơn vị | Danh mục |
|---|---|
| QLĐT | Môn học, năm học, học kỳ, học phần, phòng thi, danh mục học thuật |
| PQLHV | Học viên, lớp, trung đội, tổ chức học viên |
| Khoa | Giảng viên thuộc khoa |
| Vai trò khác | Chỉ xem theo quyền |

### 11.2 Nhập dữ liệu
- Không nhập Excel hàng loạt danh mục.
- Tạo/sửa danh mục trực tiếp trong ứng dụng.
- Excel dùng cho nhập điểm và xuất báo cáo.

### 11.3 Tệp đính kèm
Không có upload/download. Biên bản, nội dung phúc khảo và ghi chú lưu dạng văn bản. Không quản lý phiên bản/trạng thái duyệt tài liệu. Loại `IFileStorageService`/File Storage khỏi phạm vi hiện tại.

## 12. Audit Log

Ghi các hành động quan trọng:
- Login/logout, login thất bại.
- CRUD.
- Tạo tài khoản, đổi role/permission.
- Sửa danh sách dự thi.
- Tạo/sửa/công bố/đổi lịch thi.
- Nhập/sửa/xác nhận điểm.
- Yêu cầu sửa điểm.
- Khóa/mở khóa.
- Xử lý phúc khảo.
- Xuất báo cáo/dữ liệu quan trọng.
- Đổi trạng thái học viên.
- Đổi phân công chủ nhiệm và phân công nghiệp vụ.

Trường log: actor, action, object, timestamp, before/after (nếu có), reason (nếu có), IP. Phân biệt Audit Log với Application Log.

## 13. Xác thực và bảo mật

- Đăng nhập username hoặc email + password.
- Không tự đăng ký.
- Mật khẩu tối thiểu 8 ký tự; không bắt buộc hoa/thường/số/ký tự đặc biệt.
- Hash bằng Argon2id hoặc BCrypt; không plaintext.
- Reset qua email hoặc qua cán bộ có quyền sau xác minh.
- Session timeout cấu hình được; mặc định đề xuất 30 phút.
- Hỗ trợ logout all devices và revoke session khi disable account/đổi thông tin bảo mật.
- Không 2FA.
- Lockout cấu hình được; mặc định 5 lần sai liên tiếp → khóa 15 phút.
- Trạng thái account: `ACTIVE`, `TEMPORARILY_LOCKED`, `DISABLED`.
- Ghi Audit Log khi đổi trạng thái.
- HTTPS, least privilege, chống SQLi/XSS/CSRF, validation, rate limiting, CSP, HSTS, security headers; không ghi secrets vào log; mã hóa dữ liệu nhạy cảm khi phù hợp.

## 14. Cấu hình nghiệp vụ

- Cấu hình kỹ thuật trong appsettings/environment/User Secrets: connection string, SMTP, logging, deployment.
- Cấu hình nghiệp vụ trong SQL Server/UI: session timeout, lockout, công thức/làm tròn, quy tắc thi lại/cải thiện, notification preferences.
- Cấu hình chỉ người có quyền được đổi, phải validate và ghi Audit Log.
- Một bộ cấu hình hiện hành duy nhất, không version theo năm học/học kỳ.
- Đổi công thức không tự động tính lại bảng điểm đã khóa/công bố; QLĐT phải thực hiện thao tác tính lại có thẩm quyền và lưu lịch sử.

## 15. Kiến trúc và công nghệ

- Web Application; C#; .NET 8.0; Blazor; Radzen Components.
- Blazor Web App (.NET 8).
- Render mode kết hợp: Login Static SSR; dashboard/nghiệp vụ Interactive Server; WASM chỉ khi có lý do cụ thể.
- Modular Monolith + Clean Architecture.
- Solution dự kiến:
  - `QuanLyThi_ASET.Domain`
  - `QuanLyThi_ASET.Application`
  - `QuanLyThi_ASET.Infrastructure`
  - `QuanLyThi_ASET.Web`
  - `QuanLyThi_ASET.sln`
- Modules: Identity, Authorization, StudentManagement, StaffManagement, AcademicManagement, ExaminationManagement, GradeManagement, Notification, Reporting, Audit.
- SQL Server + EF Core + `Microsoft.EntityFrameworkCore.SqlServer` + EF Core Migrations.
- Một database, nhiều DbContext: IdentityDbContext, PersonnelDbContext, AcademicDbContext, ExaminationDbContext, GradeDbContext, NotificationDbContext, AuditDbContext.
- Mỗi module có schema riêng: Identity, Personnel, Academic, Examination, Grade, Notification, Audit.
- MediatR/CQRS + Domain Events.
- DI qua Extension Methods từng layer/module.
- Data Annotations + FluentValidation; Global Exception Handler.
- API hybrid: Interactive Server gọi Application Services qua DI; REST API khi thực sự cần; Swagger/OpenAPI.
- Serilog; Console/File sinks; Health Checks; có thể bổ sung OpenTelemetry.
- Frontend feature-based + shared components; không để business logic trong Razor.
- State management hybrid: Component State + Scoped State Services; không lưu dữ liệu nghiệp vụ quan trọng chỉ ở frontend.
- DataGrid hybrid: server-side paging/filter/sort cho dữ liệu lớn; kiểm tra quyền server-side.
- Nhập điểm: inline editing, Tab/Enter, Excel template/import preview/validation/export, lưu nháp và lịch sử.
- Cache `IMemoryCache` cho danh mục ít đổi; không Redis; không cache điểm/quyền/trạng thái cần chính xác tức thời.
- Background jobs: `BackgroundService`/`IHostedService` cho email, export, import, aggregation; retry giới hạn; không Hangfire/Redis. Cần cân nhắc SQL-backed durable job state để không mất job khi restart.
- Email: `IEmailService`, SMTP mặc định, có thể thay provider, gửi nền, theo dõi lỗi/retry.
- File Storage ban đầu dự kiến có nhưng đã loại do không cần file đính kèm.
- Full Seed Data nhất quán cho vai trò, khoa, lớp, học viên, giảng viên, năm học, học kỳ, môn, học phần, kỳ thi, điểm, phúc khảo, thông báo, Audit.
- Demo accounts chỉ Development; Production không tạo demo account.
- Khởi tạo Admin qua Environment Variables/User Secrets hoặc Setup UI chỉ khi chưa có Admin; tắt Setup sau khi tạo; không hardcode credentials; ghi Audit.
- Error pages, business/system error distinction, Error Code, Correlation ID, Admin System Status theo dõi SQL Server, SMTP và Background Jobs.

## 16. Quy ước kỹ thuật

- UI/thông báo/báo cáo tiếng Việt; source code, class, method, table, API tiếng Anh.
- Unicode; NVARCHAR phù hợp.
- C# naming: PascalCase types/methods/properties/enums; camelCase locals/parameters; `_camelCase` private fields; interface prefix `I`.
- Timezone cố định `Asia/Ho_Chi_Minh` (UTC+7).
- UI date `dd/MM/yyyy`, time `HH:mm`, decimal comma (`7,5`); API ISO 8601 và JSON Number.
- Xóa dữ liệu kết hợp Soft Delete/Hard Delete; dữ liệu học tập/điểm/thi không xóa vật lý; restore bởi người có quyền; audit; tránh cascade delete.
- Hiệu năng: server-side paging/search/filter/sort, EF async, SQL indexes, tránh N+1, cache danh mục, theo dõi slow queries.

## 17. Kiểm thử, triển khai và quy trình code

### Kiểm thử
- Balanced Testing: Unit, Integration, Authorization, Functional, basic UI automation.
- Ưu tiên công thức điểm, phân phòng, phân quyền, sửa điểm sau công bố.
- Stack: xUnit, FluentAssertions, Moq hoặc NSubstitute, Testcontainers SQL Server (Docker cần thiết cho Testcontainers), Playwright.
- Nếu không có Docker, có thể dùng SQL Server cài riêng.

### Môi trường và triển khai
- Development và Production.
- `appsettings.json`, `appsettings.Development.json`; không hardcode secrets; .NET User Secrets ở Development.
- Windows deployment trực tiếp qua Kestrel hoặc IIS.
- .NET 8 Runtime/Hosting Bundle; SQL Server cài riêng.
- Không yêu cầu Docker/Docker Compose.

### Git
- Một branch `main`.
- Commit theo feature/nhóm logic.
- Không yêu cầu PR/review/Git Flow.
- `.gitignore` .NET/Visual Studio.
- Không commit secrets.

### Implementation
Vertical Slice:
1. Solution, kiến trúc, DB, Identity, RBAC.
2. Khoa, cán bộ, giảng viên, học viên.
3. Năm học, học kỳ, môn, lớp, học phần.
4. Điểm thành phần.
5. Kỳ thi, ca, phòng, phân phòng.
6. CP, HP, thi lại/cải thiện.
7. Phúc khảo, khóa/mở khóa, công bố.
8. Thông báo, Dashboard, báo cáo, Audit.
9. Bảo mật, kiểm thử tổng thể, triển khai.

Mỗi slice phải chạy/build/test được. Không fake UI, không nút vô tác dụng, không TODO trong phần đã tuyên bố hoàn thành.

### Chất lượng và tài liệu
- SOLID, DRY, KISS, Clean Code; tránh abstraction thừa.
- Transaction/concurrency đúng; logging/validation/error handling thống nhất.
- README, SRS/PRD, Architecture/ADR, ERD/Schema/Migration Guide, nghiệp vụ/module, RBAC Matrix, API docs, installation/configuration/testing/deployment, seed/demo docs, CHANGELOG, progress/DoD và handoff cho coding agent.
- Mọi thay đổi nghiệp vụ/kiến trúc/database phải cập nhật tài liệu.

## 18. Những nội dung đã loại khỏi phạm vi
1. Thi tốt nghiệp.
2. Thời khóa biểu, lịch học, theo dõi tiến độ giảng dạy.
3. Tài liệu đính kèm/upload/download.
4. Sơ đồ chỗ ngồi.
5. Nhập Excel hàng loạt danh mục.
6. Dashboard phân tích nâng cao/xu hướng/phát hiện bất thường.
7. Menu tùy chỉnh.
8. Tìm kiếm nâng cao/lịch sử tìm kiếm.
9. 2FA.
10. Backup/restore (đã yêu cầu bỏ hoàn toàn).
11. Docker/Docker Compose như yêu cầu triển khai.
12. Redis/Hangfire.
13. Quản lý toàn bộ hành chính nhà trường.

## 19. Các điểm cần xác định trong giai đoạn thiết kế chi tiết

Các nội dung dưới đây không phải câu hỏi cần tiếp tục phỏng vấn ngay. Đây là các chi tiết triển khai chưa được quy định đủ cụ thể; BA/Architect cần đề xuất mặc định, ghi rõ giả định trong SRS/ADR và chỉ xin xác nhận nếu ảnh hưởng đáng kể đến nghiệp vụ:

1. Chi tiết Permission Matrix của BGĐ, Admin, trưởng khoa và từng nhóm người dùng; nguyên tắc đã chốt là RBAC + Data Scope, không tự cấp quyền vượt phạm vi.
2. Quy tắc chính xác để tạo mã/SBD cho từng loại kỳ thi; hiện đã chốt thứ tự theo lớp ở lần thi thông thường và theo tên ở thi lại/trường hợp tương tự. Cần quy định cách xử lý trùng tên và cách định dạng SBD.
3. Các điều kiện bổ sung ngoài BP ≥ 5 và trạng thái học tập hợp lệ; QLĐT được cấu hình điều kiện nhưng không được bỏ qua điều kiện.
4. Danh sách trạng thái chi tiết của từng học viên trong học phần, đăng ký thi và từng lần thi; cần nhất quán với các quy tắc vắng, thi lại, thi bổ sung và nợ điểm.
5. Mốc gửi nhắc nhở trước hạn/quá hạn; người dùng đã yêu cầu có nhắc nhở nhưng chưa chốt số ngày/giờ cụ thể.
6. Công thức/cách tính chính xác cho trường hợp thiếu một thành phần điểm, hoặc môn không có TH; không được tự coi điểm thiếu là 0.
7. Cơ chế thay đổi cấu hình công thức/điều kiện: chỉ một bộ cấu hình hiện hành; thay đổi không tự tính lại bảng điểm đã khóa/công bố; QLĐT phải chủ động thực hiện tính lại có lịch sử.
8. Chi tiết cấu hình SMTP, địa chỉ email gửi, chính sách retry và nội dung mẫu email theo môi trường.
9. Chi tiết lưu trữ bền vững tác vụ nền trong SQL Server; định hướng dùng BackgroundService/IHostedService, cần đảm bảo tác vụ không bị mất sau khi ứng dụng khởi động lại.
10. Quy trình mở lại học phần đã đóng và vai trò được phép thực hiện; không được xóa dữ liệu học thuật đã phát sinh.
11. Quy tắc xóa mềm/khôi phục theo từng loại entity; dữ liệu điểm, kỳ thi và lịch sử học tập không được hard-delete.
12. Cách xử lý thay đổi lớp đang diễn ra và snapshot roster ở cấp CourseOffering; giữ nguyên dữ liệu đã phát sinh, không tự chuyển điểm/thi sang roster mới.
13. Hình thức báo cáo/in chính thức, mẫu chữ ký, mẫu biên bản và bố cục biểu mẫu; phạm vi hiện tại có xuất Excel/PDF, nhưng chưa chốt mẫu văn bản có chữ ký.
14. Quy tắc nghiệp vụ cho thi vấn đáp: phân công giảng viên thuộc khoa phụ trách có mặt tại từng phòng; QLĐT nhập điểm.
15. Cơ chế đồng bộ/nhất quán liên module khi xử lý sự kiện nghiệp vụ, notification và audit; cần idempotency và transaction/outbox phù hợp.

## 20. Tiến độ và trạng thái đặc tả

- Phase 1: Tổng quan dự án – hoàn thành.
- Phase 2: Vai trò/RBAC – hoàn thành ở mức nghiệp vụ; Permission Matrix chi tiết sẽ được hoàn thiện trong tài liệu thiết kế.
- Phase 3: Quản lý kỳ thi – hoàn thành.
- Phase 4: Quản lý điểm – hoàn thành.
- Phase 5: Dữ liệu/cơ cấu học thuật – hoàn thành.
- Phase 6: Quy trình nghiệp vụ – hoàn thành.
- Phase 7: Kiến trúc kỹ thuật – hoàn thành ở mức định hướng.
- Phase 8: Nghiệp vụ bổ sung/UX – hoàn thành đến câu 8.55.

### 20.1 Các quyết định Phase 8 đã xác nhận

| Mục | Nội dung | Quyết định |
|---|---|---|
| 8.1 | Lịch học/tiến độ giảng dạy | Không quản lý |
| 8.2 | Trạng thái học viên | Quản lý đơn giản; PQLHV cập nhật, lưu lý do/ngày |
| 8.3 | Tệp đính kèm | Không hỗ trợ upload/download |
| 8.4 | Thông báo | Notification Center + Email; nhắc việc đầy đủ |
| 8.5 | Thời hạn | QLĐT đặt hạn theo học phần/kỳ thi; không tự khóa khi quá hạn |
| 8.6 | Đăng ký thi lại/cải thiện/bổ sung | Kết hợp: học viên đăng ký thi lại/cải thiện; QLĐT lập danh sách thi bổ sung |
| 8.7 | Lịch sử thi | Lưu riêng từng lần thi, không ghi đè |
| 8.8 | Roster khi chuyển lớp | Giữ nguyên roster đã xác nhận của học phần đang mở |
| 8.9 | Trạng thái học phần | Bản nháp, Đang mở, Đang giảng dạy, Đang tổ chức thi, Đang hoàn thiện điểm, Đã hoàn thành, Đã đóng |
| 8.10 | Học viên còn nợ điểm | Theo dõi trạng thái riêng; học phần vẫn có thể công bố/hoàn thành |
| 8.11 | Danh mục phòng thi | Mã, tên, vị trí, sức chứa, trạng thái |
| 8.12 | Sơ đồ chỗ ngồi | Không quản lý |
| 8.13 | Dashboard | Chỉ số cơ bản, không phân tích nâng cao |
| 8.14 | Menu | Hiển thị theo quyền và phạm vi dữ liệu |
| 8.15 | Tìm kiếm | Tìm kiếm toàn hệ thống, tôn trọng Data Scope |
| 8.16 | Lịch sử cá nhân | Người dùng xem hoạt động của chính mình |
| 8.17 | Hồ sơ cá nhân | Xem hồ sơ, đổi mật khẩu, cập nhật email/điện thoại |
| 8.18 | Quản lý danh mục | Theo đơn vị chịu trách nhiệm |
| 8.19 | Quản lý tài khoản/phân quyền | Phân quyền quản lý theo đơn vị; Admin giữ quyền kỹ thuật |
| 8.20 | Nhập danh mục hàng loạt | Không hỗ trợ; Excel chỉ nhập/xuất điểm và xuất báo cáo |
| 8.21 | Đăng ký thi lại | Học viên phải chủ động đăng ký, QLĐT phê duyệt |
| 8.22 | Không đăng ký thi lại | Học phần tiếp tục chưa hoàn thành; không tự xử lý |
| 8.23 | Số lần thi lại | Một lần |
| 8.24 | Số lần thi cải thiện | Một lần |
| 8.25 | Vắng thi cải thiện | Giữ điểm CP chính thức cũ; vẫn tính đã dùng quyền cải thiện |
| 8.26 | Vắng thi lại không lý do | Tính đã dùng quyền thi lại; nếu chưa đạt thì học lại toàn bộ |
| 8.27 | Vắng thi lại có lý do | Không tính đã dùng quyền; được thi bổ sung, kết quả tính là lần thi lại |
| 8.28 | Vắng thi bổ sung không lý do | Kết thúc quyền thi lại; nếu chưa đạt thì học lại toàn bộ |
| 8.29 | Thời gian đăng ký | QLĐT cấu hình thời gian bắt đầu/kết thúc theo đợt thi |
| 8.30 | Hủy đăng ký trước hạn | Học viên tự hủy trước hạn; sau hạn liên hệ QLĐT |
| 8.31 | Duyệt đăng ký | QLĐT duyệt/từ chối cá nhân hoặc hàng loạt; từ chối phải có lý do |
| 8.32 | Thông báo đăng ký | Notification Center + Email; thông báo từ chối có lý do |
| 8.33 | Phạm vi đợt đăng ký | Gắn với kỳ thi cụ thể; một kỳ thi có nhiều môn |
| 8.34 | Đăng ký nhiều môn | Một yêu cầu có thể gồm nhiều môn; duyệt theo từng môn |
| 8.35 | Xung đột lịch đăng ký | Cho đăng ký nhưng cảnh báo; phải xử lý trước khi duyệt/chốt lịch |
| 8.36 | Thay đổi sau khi duyệt | Học viên không tự hủy/sửa; QLĐT quyết định |
| 8.37 | Hủy kỳ thi đã có đăng ký | QLĐT chọn hủy hoặc giữ đăng ký chờ chuyển kỳ thi khác |
| 8.38 | Chuyển đăng ký | Chuyển hàng loạt hoặc từng học viên/môn; lưu nguồn/đích/lịch sử |
| 8.39 | Trạng thái duyệt khi chuyển | QLĐT chọn giữ duyệt cũ hoặc yêu cầu duyệt lại |
| 8.40 | QLĐT hủy đăng ký đã duyệt | Được phép, bắt buộc lý do, audit và thông báo |
| 8.41 | Phát hiện không đủ điều kiện | Tự động đánh dấu không đủ điều kiện, ghi lý do, loại khỏi danh sách |
| 8.42 | Ngoại lệ điều kiện | Không cho phép bỏ qua điều kiện dự thi |
| 8.43 | Thời điểm kiểm tra điều kiện | Khi tạo danh sách, trước công bố, trước khi thi bắt đầu |
| 8.44 | Mất điều kiện sau công bố | Tự loại, cập nhật phòng, giữ SBD của thí sinh còn lại khi có thể, audit/thông báo |
| 8.45 | Khóa danh sách dự thi | Không có bước khóa riêng; cập nhật đến khi thi bắt đầu |
| 8.46 | Thay đổi sau khi thi bắt đầu | Cơ chế kết hợp; tự động xử lý trường hợp mất điều kiện, trường hợp khác cần QLĐT duyệt |
| 8.47 | Một lớp/nhiều ca cho cùng môn | Một lớp chỉ thi một ca cho một môn trong kỳ thi |
| 8.48 | Một lớp/nhiều môn trong kỳ thi | Có thể thi nhiều môn, xếp ca khác nhau |
| 8.49 | Phòng thi kết hợp | Các thành phần thi dùng cùng phòng |
| 8.50 | Quy tắc SBD | Lần thi thông thường theo thứ tự trong lớp; thi lại/trường hợp tương tự theo thứ tự tên |
| 8.51 | Cán bộ coi thi/phòng | Cố định 2 người |
| 8.52 | Mất điều kiện sau khi thi bắt đầu | Tự động loại và cập nhật phân phòng kể cả khi ca đã bắt đầu |
| 8.53 | Điều kiện dự thi | BP ≥ 5, trạng thái học tập hợp lệ và điều kiện bổ sung do QLĐT cấu hình |
| 8.55 | Làm tròn BP | Làm tròn BP đến 0,5 trước khi tính HP; HP tiếp tục làm tròn đến 0,5 |

**Ghi chú:** Câu 8.54 và các câu 8.56–8.70 không được hỏi tiếp sau khi người dùng yêu cầu giảm câu hỏi lặp lại. Không được tự coi các phương án chưa trả lời là quyết định đã được người dùng xác nhận. Khi cần triển khai, áp dụng nguyên tắc an toàn: không tự suy diễn quyền nhạy cảm; lưu lịch sử; giữ nguyên dữ liệu cũ; và nêu rõ giả định trong SRS/ADR.


---

# Bổ sung yêu cầu nghiệp vụ – Thời khóa biểu, sổ đầu bài, chuyên cần và xét tư cách dự thi

Nguồn: nội dung người dùng cung cấp trong cuộc trao đổi ngày 17/12/2026. Nội dung dưới đây được giữ sát ý nguồn; các điểm cần làm rõ được ghi tại `08_OPEN_DECISIONS.md`.

## Quản lý thời khóa biểu và lịch giảng dạy
- Lập thời khóa biểu theo tuần, tháng, học kỳ.
- Phân công giảng viên chính và giảng viên hỗ trợ.
- Phân công phòng học, địa điểm học.
- Xác định môn học, lớp học, số tiết và nội dung dự kiến.
- Điều chỉnh lịch học, đổi phòng, đổi giảng viên.
- Quản lý lịch học bù, học thay, nghỉ học.
- Kiểm tra trùng lịch giảng viên, lớp và phòng học.
- Theo dõi số tiết đã thực hiện và số tiết còn thiếu.
- Thống kê tiến độ giảng dạy theo từng học phần.
- Khi thay đổi lịch, lưu lịch cũ, lịch mới, người thực hiện, thời gian, lý do và lớp/học viên chịu ảnh hưởng.

## Quản lý sổ đầu bài điện tử
Mỗi bản ghi gồm học phần, lớp, ngày học thực tế, tiết bắt đầu/kết thúc, giảng viên trực tiếp giảng dạy, nội dung, số tiết thực tế, sĩ số, số có mặt, danh sách học viên vắng và ghi chú. Có thể bổ sung giảng viên dạy thay, tình trạng hoàn thành nội dung, lý do nghỉ/chuyển lịch, nhận xét tình hình học tập, xác nhận giảng viên và xác nhận cán bộ quản lý lớp theo quy trình được Học viện phê duyệt.

Quy trình: giảng viên lập sổ; giảng viên xác nhận buổi học; chủ nhiệm/cán bộ có thẩm quyền kiểm tra; QLĐT theo dõi; tổng hợp dữ liệu cho báo cáo tiến độ và hồ sơ xét tư cách dự thi.

Yêu cầu kiểm soát: không ghi nhận số tiết thực tế vượt giới hạn hợp lý so với lịch mà không có giải trình; cảnh báo buổi đã diễn ra chưa có sổ; cảnh báo chưa xác nhận; phát hiện lịch thực tế không khớp lịch được duyệt; không sửa bản ghi đã xác nhận nếu chưa mở lại; lưu toàn bộ lịch sử chỉnh sửa; phân biệt lịch dự kiến với buổi học thực tế, không nhập chung hai dữ liệu.

## Quản lý chuyên cần và quá trình học tập
Liên kết trực tiếp với sổ đầu bài làm căn cứ lập biên bản xét duyệt tư cách thi. Mỗi học viên có hồ sơ chuyên cần riêng theo từng học phần; theo dõi chuyên cần, số buổi vắng có lý do/không lý do, số tiết tham gia thực tế, lịch sử theo học phần, thống kê theo lớp/trung đội/toàn trường và cảnh báo bất thường.

Ngưỡng đã được người dùng xác nhận (cập nhật 18/12/2026): học viên có tổng số tiết vắng vượt quá 20% tổng số tiết theo kế hoạch của học phần/Course Offering tương ứng (`AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 20%`) thì không đủ điều kiện dự thi theo tiêu chí chuyên cần. Trường hợp `AttendanceRate <= 20%` (bao gồm biên đúng bằng `20%`) chưa làm mất tư cách dự thi theo riêng tiêu chí này. Khi tổng số tiết kế hoạch của học phần chưa xác định hoặc bằng `0`, hệ thống không được mặc định coi là đủ điều kiện. Hệ thống vẫn phân biệt vắng có lý do và không lý do; cách tính tiết vắng có lý do vào tổng tiết vắng xét điều kiện giữ cấu hình được (mặc định áp dụng trên tổng số tiết vắng).

## Quản lý biên bản xét duyệt tư cách dự thi
Nguồn dữ liệu: sổ đầu bài, chuyên cần, điểm bộ phận (BP), trạng thái học viên và điều kiện dự thi bổ sung.

Hệ thống phân loại từng học viên: đủ điều kiện, chưa đủ điều kiện, chờ bổ sung dữ liệu. Chủ nhiệm lớp kiểm tra, đối chiếu trường hợp đặc biệt và là người phê duyệt cuối cùng trong phạm vi lớp được phân công. Nếu chưa đạt yêu cầu rà soát, Chủ nhiệm trả lại biên bản kèm lý do. Hệ thống lập biên bản gồm thông tin Học viện/khoa/lớp, học phần, học kỳ/năm học, tổng số học viên, danh sách đủ điều kiện, danh sách không đủ điều kiện và lý do, trường hợp cần xem xét bổ sung, thời gian lập, người lập, người phê duyệt và trạng thái. Hỗ trợ xuất PDF và Excel. Danh sách thí sinh cho phân hệ tổ chức thi được lấy trực tiếp từ biên bản đã phê duyệt; không có bước xác nhận danh sách dự thi riêng.

Yêu cầu snapshot: biên bản phải lưu snapshot dữ liệu tại thời điểm phê duyệt. Nếu điểm hoặc chuyên cần thay đổi sau đó, biên bản cũ không được âm thầm thay đổi theo.
