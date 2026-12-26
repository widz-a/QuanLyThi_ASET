# Software Requirements Specification (SRS) – QuanLyThi_ASET

**Tên project:** `QuanLyThi_ASET`  
**Project ID:** `QuanLyThi_ASET`  
**Tên hiển thị:** Phần mềm quản lý điểm và quản lý thi  
**Tên trường:** Học viện Kỹ thuật và Công nghệ An ninh


**Phiên bản:** 1.0  
**Ngày:** 16/12/2026  
**Trạng thái:** Baseline yêu cầu từ các quyết định đã thống nhất

## 1. Giới thiệu

### 1.1 Mục đích
QuanLyThi_ASET là ứng dụng web độc lập phục vụ tổ chức thi học phần và quản lý điểm học phần tại trường thuộc lực lượng CAND. Tài liệu xác định phạm vi, tác nhân, yêu cầu chức năng, yêu cầu phi chức năng và giới hạn của hệ thống.

### 1.2 Phạm vi sản phẩm
Hệ thống quản lý dữ liệu nền tối thiểu phục vụ:
- Học viên, cán bộ, giảng viên, khoa, lớp.
- Năm học, học kỳ, môn học, học phần.
- Kỳ thi, môn thi, ca thi, phòng thi, danh sách thí sinh, phân công cán bộ coi thi.
- Điểm thành phần, điểm cuối kỳ, tính điểm học phần, thi lại, cải thiện, bổ sung và phúc khảo.
- Thời khóa biểu/lịch giảng dạy, sổ đầu bài điện tử, chuyên cần, biên bản xét duyệt tư cách dự thi.
- Thông báo, hạn xử lý, báo cáo, dashboard, RBAC và Audit Log.

### 1.3 Ngoài phạm vi
- Quản trị toàn bộ hoạt động nhà trường.
- Thi tốt nghiệp.
- Điểm tích lũy toàn khóa hoặc GPA/học kỳ.

- Upload/download tài liệu đính kèm.
- Backup/restore.
- Sơ đồ chỗ ngồi.
- Nhập Excel hàng loạt danh mục học viên/cán bộ/lớp/môn/phòng.
- Dashboard phân tích nâng cao, phân tích xu hướng nhiều học kỳ, phát hiện bất thường.
- 2FA, Redis, Hangfire, Docker/Docker Compose trong triển khai mục tiêu.

### 1.4 Thuật ngữ
| Thuật ngữ | Ý nghĩa |
|---|---|
| QLĐT | Phòng Quản lý đào tạo và bồi dưỡng nâng cao |
| PQLHV | Phòng Quản lý học viên |
| BGĐ | Ban Giám đốc |
| KTTX | Kiểm tra thường xuyên |
| TH | Thực hành |
| GHP | Giữa học phần |
| CP | Cuối học phần |
| BP | Điểm bộ phận |
| HP | Điểm học phần |
| SBD | Số báo danh |
| PLATOON | Lớp quản lý/trung đội |
| CUSTOM | Lớp riêng phục vụ giảng dạy, ví dụ nhóm ngoại ngữ |
| Course Offering | Một lần mở môn cho một lớp trong học kỳ/năm học |
| Exam | Một kỳ/đợt thi có thể bao gồm nhiều môn |
| Data Scope | Phạm vi dữ liệu mà người dùng được phép truy cập |

## 2. Người dùng và tác nhân

1. **BGĐ:** xem dashboard và dữ liệu tổng thể; không trực tiếp duyệt/khóa bảng điểm hoặc sửa điểm.
2. **QLĐT:** chủ trì quy trình học phần, thi, điểm CP, phúc khảo, khóa/mở khóa, báo cáo.
3. **PQLHV:** quản lý học viên, lớp/trung đội và tổ chức học viên; tạo tài khoản học viên.
4. **Khoa:** quản lý giảng viên thuộc khoa, phân công theo thẩm quyền, kiểm tra/xác nhận điểm thành phần.
5. **Chủ nhiệm lớp/trung đội:** cán bộ thuộc PQLHV, được giao quản lý một hay nhiều lớp; kiểm tra và phê duyệt cuối cùng biên bản xét duyệt tư cách dự thi trong phạm vi lớp được giao; kiểm tra yêu cầu phúc khảo.
6. **Giảng viên:** nhập KTTX/TH/GHP trong học phần được phân công.
7. **Cán bộ coi thi:** điểm danh, ghi nhận vi phạm/sự cố và xác nhận hoàn thành ca thi; không nhập điểm.
8. **Học viên:** xem lịch thi/điểm, đăng ký thi lại/cải thiện và gửi phúc khảo.
9. **Admin hệ thống:** quản trị kỹ thuật, tài khoản và quyền hệ thống; không mặc nhiên thay thế quyền nghiệp vụ.

## 3. Yêu cầu chức năng

### 3.1 Tài khoản và phân quyền
- **FR-IAM-001:** Đăng nhập bằng username hoặc email và mật khẩu.
- **FR-IAM-002:** Không cung cấp tự đăng ký.
- **FR-IAM-003:** Một người dùng có thể có nhiều vai trò; quyền được tổng hợp.
- **FR-IAM-004:** Mọi truy cập và thao tác phải kiểm tra cả Permission và Data Scope ở phía server.
- **FR-IAM-005:** Admin/cán bộ có thẩm quyền tạo tài khoản nhân sự; PQLHV tạo tài khoản học viên toàn trường; chủ nhiệm tạo tài khoản học viên trong lớp được giao.
- **FR-IAM-006:** Trưởng khoa quản lý tài khoản/vai trò trong khoa; PQLHV quản lý vai trò chủ nhiệm; QLĐT phân công cán bộ coi thi trong phạm vi nghiệp vụ.
- **FR-IAM-007:** Cho phép đổi mật khẩu, cập nhật email/số điện thoại cá nhân; không cho người dùng tự sửa dữ liệu tổ chức như mã học viên, khoa, lớp, chức vụ.
- **FR-IAM-008:** Hỗ trợ khóa tạm thời sau đăng nhập sai; mặc định đề xuất 5 lần sai liên tiếp/15 phút, cấu hình được.
- **FR-IAM-009:** Hỗ trợ vô hiệu hóa tài khoản, thu hồi phiên đăng nhập và đăng xuất tất cả thiết bị.
- **FR-IAM-010:** Ghi Audit Log đối với tạo tài khoản, thay đổi trạng thái, vai trò và quyền.

### 3.2 Quản lý nhân sự, học viên và cơ cấu học thuật
- **FR-DATA-001:** PQLHV quản lý hồ sơ học viên và trạng thái học viên.
- **FR-DATA-002:** Hồ sơ học viên gồm mã, họ tên, ngày sinh, giới tính, quê quán, điện thoại/email tùy chọn, lớp PLATOON hiện tại và trạng thái.
- **FR-DATA-003:** Trạng thái học viên gồm đang học, bảo lưu, thôi học, đã tốt nghiệp. PQLHV thay đổi trạng thái, lưu ngày và lý do.
- **FR-DATA-004:** Quản lý khoa; mỗi giảng viên thuộc đúng một khoa.
- **FR-DATA-005:** Quản lý lớp bằng một danh mục `Classes`, có loại PLATOON hoặc CUSTOM.
- **FR-DATA-006:** Mỗi học viên có đúng một PLATOON đang hiệu lực; có thể thuộc một hoặc nhiều CUSTOM.
- **FR-DATA-007:** Lưu lịch sử membership và lịch sử phân công chủ nhiệm.
- **FR-DATA-008:** Mỗi lớp có một chủ nhiệm tại một thời điểm; một chủ nhiệm có thể quản lý nhiều lớp.
- **FR-DATA-009:** Mã môn học/lớp có thể do người dùng nhập hoặc hệ thống sinh, phải duy nhất.

### 3.3 Quản lý học phần
- **FR-ACA-001:** QLĐT tạo năm học, học kỳ, môn học và mở Course Offering.
- **FR-ACA-002:** Một môn có thể mở cho nhiều lớp trong cùng kỳ; mỗi lớp có Course Offering riêng.
- **FR-ACA-003:** Course Offering có một giảng viên chính và nhiều giảng viên hỗ trợ.
- **FR-ACA-004:** Khi mở học phần, hệ thống lấy roster hiện tại; QLĐT kiểm tra và xác nhận.
- **FR-ACA-005:** QLĐT và PQLHV có thể chỉnh sửa roster học phần; mọi thay đổi phải lưu actor, timestamp và nội dung.
- **FR-ACA-006:** Học phần đã mở giữ snapshot roster. Chuyển lớp không tự động xóa học viên khỏi học phần đang diễn ra.
- **FR-ACA-007:** Học phần mới mở sau chuyển lớp sử dụng membership mới.
- **FR-ACA-008:** Trạng thái học phần: DRAFT, OPEN, TEACHING, EXAMINATION, FINALIZING, COMPLETED, CLOSED.
- **FR-ACA-009:** Theo dõi trạng thái hoàn thành riêng từng học viên; học phần vẫn có thể công bố/hoàn thành khi một số học viên còn nợ điểm.

### 3.4 Quản lý kỳ thi và lịch thi
- **FR-EX-001:** Chỉ QLĐT được tạo và công bố kỳ thi/lịch thi chính thức.
- **FR-EX-002:** Một Exam có nhiều Subject Exam; Subject Exam có Session; Session có nhiều Rooms.
- **FR-EX-003:** Hỗ trợ thi kết thúc học phần, thi cải thiện, thi lại và thi bổ sung.
- **FR-EX-004:** Hỗ trợ tự luận, thực hành, vấn đáp, tiểu luận, bài tập lớn và kết hợp.
- **FR-EX-005:** Tiểu luận không cần phòng; bài tập lớn cần phòng. Với thi kết hợp, các thành phần sử dụng cùng một phòng.
- **FR-EX-006:** Một lớp thi một môn trong một ca; một lớp có thể thi nhiều môn trong cùng kỳ thi ở các ca khác nhau.
- **FR-EX-007:** Phòng thi có mã duy nhất, tên, vị trí, sức chứa và trạng thái đang sử dụng/ngừng sử dụng.
- **FR-EX-008:** Không xếp vượt sức chứa; một phòng không chứa học viên của nhiều lớp khác nhau.
- **FR-EX-009:** Tự động phân phòng theo thứ tự danh sách, không ngẫu nhiên.
- **FR-EX-010:** Với lần thi thông thường, SBD theo thứ tự học viên trong lớp liên quan đến học phần (PLATOON/CUSTOM); SBD không đổi khi chia phòng.
- **FR-EX-011:** Với thi lại và trường hợp tương tự, sắp xếp theo thứ tự tên học viên để xác định SBD.
- **FR-EX-012:** Mỗi phòng có đúng 2 cán bộ coi thi theo quyết định hiện tại.
- **FR-EX-013:** Thi vấn đáp yêu cầu ít nhất một giảng viên thuộc khoa giảng dạy môn học hiện diện ở mỗi phòng; QLĐT vẫn nhập điểm.
- **FR-EX-014:** Kiểm tra trùng phòng, cán bộ coi thi, học viên và giảng viên bắt buộc có mặt.
- **FR-EX-015:** Không duy trì quy trình xác nhận danh sách dự thi độc lập. Việc Chủ nhiệm phê duyệt tư cách dự thi được thực hiện thông qua biên bản xét duyệt tư cách; danh sách học viên đủ điều kiện từ biên bản đã phê duyệt là đầu vào chính thức để QLĐT tổ chức thi. Không cần PQLHV duyệt lần hai.
- **FR-EX-016:** Điều kiện dự thi gồm BP ≥ 5, trạng thái học tập hợp lệ và điều kiện bổ sung do QLĐT cấu hình. Không cho phép bỏ qua điều kiện bằng ngoại lệ thủ công.
- **FR-EX-017:** Kiểm tra điều kiện khi tạo danh sách, trước công bố và trước khi thi bắt đầu.
- **FR-EX-018:** Không có bước khóa danh sách dự thi riêng; danh sách được cập nhật đến khi kỳ thi bắt đầu.
- **FR-EX-019:** Nếu mất điều kiện sau công bố nhưng trước thi, tự động loại học viên, cập nhật phân phòng, giữ SBD của thí sinh còn lại khi có thể, ghi audit và thông báo.
- **FR-EX-020:** Nếu phát hiện mất điều kiện sau khi kỳ thi bắt đầu, vẫn tự động loại và cập nhật phân phòng theo quyết định đã chốt; phải bảo toàn lịch sử, audit và thông báo.
- **FR-EX-021:** Với các thay đổi khác sau khi kỳ thi bắt đầu, QLĐT phê duyệt trước khi cập nhật.
- **FR-EX-022:** QLĐT được sửa lịch sau công bố; lưu before/after, actor, timestamp, reason; thông báo đối tượng ảnh hưởng và chạy lại kiểm tra xung đột/sức chứa.
- **FR-EX-023:** Cán bộ coi thi điểm danh có mặt/vắng có lý do/vắng không lý do; ghi chú tùy chọn.
- **FR-EX-024:** Cán bộ coi thi xác nhận hoàn thành ca; lưu thời điểm, điểm danh và biên bản sự cố/vi phạm.
- **FR-EX-025:** Vắng có lý do giữ CP ở trạng thái Chưa có điểm đến thi bổ sung; vắng không lý do không tự động gán 0, chuyển QLĐT xử lý.
- **FR-EX-026:** Vi phạm chỉ được ghi nhận; QLĐT quyết định kết quả, hệ thống không tự động hủy điểm/đình chỉ.

### 3.5 Đăng ký thi lại, cải thiện, bổ sung
- **FR-REG-001:** Mỗi đợt đăng ký gắn với một Exam; một Exam có thể chứa nhiều môn.
- **FR-REG-002:** Học viên có thể đăng ký nhiều môn trong một yêu cầu; trạng thái duyệt được quản lý riêng theo môn.
- **FR-REG-003:** Thi lại: hệ thống xác định người đủ điều kiện, thông báo; học viên chủ động đăng ký; QLĐT duyệt/từ chối.
- **FR-REG-004:** Học viên đủ điều kiện nhưng không đăng ký thì học phần tiếp tục chưa hoàn thành.
- **FR-REG-005:** Thi cải thiện: học viên đã đạt được đăng ký; QLĐT phê duyệt.
- **FR-REG-006:** Thi bổ sung do QLĐT lập danh sách từ các trường hợp vắng có lý do.
- **FR-REG-007:** QLĐT cấu hình thời gian bắt đầu/kết thúc đăng ký.
- **FR-REG-008:** Học viên tự hủy trước hạn; sau hạn liên hệ QLĐT. Sau khi được duyệt, học viên không tự sửa/hủy.
- **FR-REG-009:** QLĐT duyệt/từ chối riêng lẻ hoặc hàng loạt; từ chối phải có lý do.
- **FR-REG-010:** Cho phép gửi đăng ký có xung đột lịch nhưng cảnh báo; QLĐT phải xử lý trước khi duyệt/chốt lịch.
- **FR-REG-011:** Khi hủy Exam đã có đăng ký, QLĐT chọn hủy đăng ký hoặc giữ để chuyển kỳ thi khác; hỗ trợ chuyển hàng loạt/theo học viên-môn, lưu nguồn/đích/actor/time/reason và lịch sử.
- **FR-REG-012:** Khi chuyển đăng ký, QLĐT chọn giữ trạng thái duyệt cũ hoặc yêu cầu duyệt lại.
- **FR-REG-013:** QLĐT được hủy đăng ký đã duyệt, bắt buộc lý do, audit và thông báo học viên/chủ nhiệm.
- **FR-REG-014:** Mỗi học viên chỉ có một lần thi lại CP và một lần thi cải thiện CP.
- **FR-REG-015:** Vắng cải thiện: giữ CP chính thức cũ nhưng tính là đã dùng quyền cải thiện.
- **FR-REG-016:** Vắng thi lại không lý do: tính đã dùng quyền; nếu chưa đạt thì học lại toàn bộ.
- **FR-REG-017:** Vắng thi lại có lý do: không tính đã dùng quyền; được thi bổ sung, kết quả bổ sung tính là lần thi lại.
- **FR-REG-018:** Vắng thi bổ sung không lý do: kết thúc quyền thi lại; nếu chưa đạt thì học lại toàn bộ.
- **FR-REG-019:** Không tự động gán CP = 0 cho các trường hợp vắng.

### 3.6 Quản lý điểm
- **FR-GR-001:** Thành phần điểm gồm KTTX, TH, GHP, CP; hệ thống tính BP và HP.
- **FR-GR-002:** Giảng viên chính và hỗ trợ nhập KTTX/TH/GHP như nhau.
- **FR-GR-003:** QLĐT nhập CP và điểm các lần thi lại/cải thiện/bổ sung.
- **FR-GR-004:** Giảng viên gửi bảng điểm; khoa kiểm tra/xác nhận.
- **FR-GR-005:** Sửa điểm sau xác nhận: giảng viên yêu cầu kèm lý do → khoa xem xét → QLĐT mở lại → giảng viên sửa → khoa xác nhận lại.
- **FR-GR-006:** Lưu lịch sử điểm cũ/mới, actor, timestamp, reason.
- **FR-GR-007:** Công thức BP: nếu có TH, `(KTTX + TH + 2 × GHP) / 4`; nếu không có TH, `(KTTX + 2 × GHP) / 3`.
- **FR-GR-008:** Công thức HP: `BP × 40% + CP × 60%`.
- **FR-GR-009:** Thang điểm 0–10; bước làm tròn 0,5; 0,00–0,24 xuống .0; 0,25–0,74 thành .5; 0,75–0,99 lên số nguyên.
- **FR-GR-010:** Làm tròn BP đến 0,5 trước khi tính HP; tính HP từ BP đã làm tròn và CP, sau đó làm tròn HP đến 0,5.
- **FR-GR-011:** BP < 5: không đủ điều kiện thi CP, phải học lại toàn bộ học phần.
- **FR-GR-012:** BP ≥ 5: đủ điều kiện thi CP.
- **FR-GR-013:** Để đạt, BP và CP đều phải ≥ 5.
- **FR-GR-014:** Nếu CP thi lại ≥ 5, dùng CP mới thay CP cũ, giữ BP và tính lại HP; nếu CP thi lại < 5 thì học lại toàn bộ.
- **FR-GR-015:** CP chính thức khi cải thiện là điểm cao nhất trong các lần thi; quy tắc phải cấu hình được.
- **FR-GR-016:** Mỗi lần thi là bản ghi riêng; không ghi đè lịch sử.
- **FR-GR-017:** Phúc khảo chỉ áp dụng CP; học viên gửi bất kỳ lúc nào; chủ nhiệm xác nhận trước khi QLĐT xử lý.
- **FR-GR-018:** QLĐT cập nhật CP phúc khảo nếu cần, có lý do; nếu bảng điểm khóa thì phải mở khóa trước; tính lại HP.
- **FR-GR-019:** QLĐT duyệt và khóa bảng điểm; khóa đồng thời là công bố chính thức.
- **FR-GR-020:** Chỉ QLĐT mở khóa; hỗ trợ mở toàn bảng hoặc riêng từng học viên; bắt buộc lý do và audit.
- **FR-GR-021:** Đổi công thức không tự động tính lại bảng điểm đã khóa/công bố; QLĐT phải chủ động yêu cầu tính lại có lịch sử.
- **FR-GR-022:** Học viên xem điểm thành phần trước CP; khi thấy sai liên hệ giảng viên để yêu cầu chỉnh sửa.

### 3.7 Thông báo và hạn xử lý
- **FR-NOT-001:** Kênh Notification Center và Email.
- **FR-NOT-002:** Thông báo quan trọng không thể tắt; thông báo thường có thể cấu hình theo sở thích, không cần UI cấu hình từng loại.
- **FR-NOT-003:** Thông báo lịch thi công bố/thay đổi; thêm/xóa thí sinh; yêu cầu xác nhận danh sách; công bố điểm; trạng thái phúc khảo; phân công cán bộ coi thi.
- **FR-NOT-004:** Nhắc giảng viên nhập điểm, khoa xác nhận, cán bộ coi thi hoàn thành ca, QLĐT xử lý vắng/vi phạm/phúc khảo.
- **FR-NOT-005:** QLĐT đặt deadline nhập điểm, xác nhận bảng điểm và xử lý phúc khảo theo học phần/kỳ thi.
- **FR-NOT-006:** Hiển thị đúng hạn/quá hạn; không tự động khóa thao tác khi hết hạn.

### 3.8 Báo cáo, dashboard, tìm kiếm
- **FR-REP-001:** Báo cáo tỷ lệ đạt/trượt, điểm trung bình theo lớp/trung đội, cao nhất/thấp nhất, không đủ điều kiện, thi lại/cải thiện, kết quả theo khoa.
- **FR-REP-002:** Xuất Excel `.xlsx` và PDF; có mẫu dựng sẵn và bộ lọc năm học, học kỳ, khoa, lớp, môn, kỳ thi, trạng thái.
- **FR-REP-003:** Báo cáo luôn tuân thủ Data Scope.
- **FR-REP-004:** Dashboard gồm tổng học viên, tổng học phần, kỳ thi sắp diễn ra, bảng điểm chưa hoàn thành, tỷ lệ đạt/trượt và công việc/thông báo cần xử lý.
- **FR-REP-005:** Dashboard dùng chung shell, widget theo vai trò và scope; cá nhân có thể ẩn/hiện widget.
- **FR-REP-006:** Tìm kiếm toàn hệ thống theo mã/tên học viên, mã/tên học phần, mã kỳ thi; kết quả tuân thủ quyền và Data Scope.
- **FR-REP-007:** Không lưu lịch sử tìm kiếm hoặc autocomplete nâng cao.

### 3.9 Quản lý thời khóa biểu và lịch giảng dạy
- **FR-TT-001:** Quản lý lịch giảng dạy theo năm học, học kỳ và Course Offering; hỗ trợ xem theo tuần, tháng và học kỳ.
- **FR-TT-002:** Lịch dự kiến phải xác định Course Offering/học phần, lớp, giảng viên chính, giảng viên hỗ trợ (nếu có), phòng/địa điểm, ngày học, tiết bắt đầu/kết thúc, số tiết và nội dung dự kiến.
- **FR-TT-003:** Cho phép phân công giảng viên chính và giảng viên hỗ trợ cho buổi/lịch học; phải phù hợp với phân công Course Offering hoặc được ghi nhận là thay đổi có thẩm quyền.
- **FR-TT-004:** Cho phép điều chỉnh lịch, đổi phòng, đổi giảng viên; quản lý riêng lịch học bù, học thay và nghỉ/hủy buổi học.
- **FR-TT-005:** Kiểm tra xung đột lịch của giảng viên, lớp và phòng học trước khi lưu/công bố thay đổi.
- **FR-TT-006:** Theo dõi số tiết theo kế hoạch, số tiết thực tế đã thực hiện và số tiết còn thiếu theo từng Course Offering.
- **FR-TT-007:** Thống kê tiến độ giảng dạy theo học phần.
- **FR-TT-008:** Mỗi lần thay đổi lịch phải lưu lịch cũ, lịch mới, người thay đổi, thời gian, lý do và danh sách lớp/học viên chịu ảnh hưởng tại thời điểm thay đổi.
- **FR-TT-009:** Lịch học dự kiến và buổi học thực tế là hai loại dữ liệu riêng biệt; không được dùng một bản ghi để đại diện đồng thời cho cả kế hoạch và thực tế.
- **FR-TT-010:** Việc ghi nhận buổi học thực tế phải tham chiếu lịch dự kiến nếu có; cho phép ghi nhận buổi phát sinh/học bù theo quy trình, không tự tạo lịch dự kiến giả.

### 3.10 Quản lý sổ đầu bài điện tử
- **FR-LOG-001:** Mỗi buổi học thực tế có bản ghi sổ đầu bài gắn với học phần/Course Offering và lớp; lớp có thể là PLATOON hoặc CUSTOM theo học phần.
- **FR-LOG-002:** Bản ghi gồm ngày học thực tế, tiết bắt đầu/kết thúc, giảng viên trực tiếp giảng dạy, nội dung bài học, số tiết thực tế, sĩ số, số có mặt, danh sách học viên vắng và ghi chú.
- **FR-LOG-003:** Hỗ trợ thông tin giảng viên dạy thay, tình trạng hoàn thành nội dung, lý do nghỉ/chuyển lịch và nhận xét tình hình học tập.
- **FR-LOG-004:** Giảng viên lập sổ đầu bài và xác nhận thông tin buổi học đã thực hiện.
- **FR-LOG-005:** Chủ nhiệm hoặc cán bộ quản lý lớp có thẩm quyền kiểm tra/xác nhận theo quy trình được Học viện phê duyệt. Vai trò xác nhận cụ thể phải được cấu hình theo permission; không mặc định mọi chủ nhiệm đều có quyền phê duyệt cuối.
- **FR-LOG-006:** QLĐT theo dõi tình trạng lập sổ, xác nhận, tiến độ giảng dạy và các trường hợp bất thường.
- **FR-LOG-007:** Cảnh báo buổi học dự kiến đã diễn ra nhưng chưa có sổ đầu bài.
- **FR-LOG-008:** Cảnh báo buổi học đã có sổ nhưng chưa được giảng viên xác nhận.
- **FR-LOG-009:** Phát hiện và cảnh báo khác biệt giữa lịch dự kiến được duyệt và dữ liệu buổi học thực tế.
- **FR-LOG-010:** Không cho phép số tiết thực tế vượt giới hạn hợp lý so với lịch tương ứng nếu không có giải trình. Ngưỡng và cách phê duyệt ngoại lệ cần được cấu hình/chốt; không tự đặt con số cố định.
- **FR-LOG-011:** Bản ghi đã xác nhận không được sửa trực tiếp; phải qua quy trình mở lại có thẩm quyền, lý do và audit.
- **FR-LOG-012:** Lưu lịch sử tạo, xác nhận, mở lại và chỉnh sửa; không ghi đè snapshot đã xác nhận.
- **FR-LOG-013:** Có thể xuất sổ đầu bài/báo cáo ra PDF và Excel; mẫu biểu chính thức cần được xác nhận riêng.

### 3.11 Quản lý chuyên cần và quá trình học tập
- **FR-ATT-001:** Mỗi học viên có hồ sơ chuyên cần riêng theo từng Course Offering.
- **FR-ATT-002:** Chuyên cần được ghi nhận từ buổi học thực tế/sổ đầu bài; không nhập lại độc lập làm nguồn dữ liệu thứ hai nếu đã có dữ liệu điểm danh tại buổi học.
- **FR-ATT-003:** Theo dõi số buổi và số tiết vắng có lý do, không lý do; số tiết tham gia thực tế; lịch sử theo học phần.
- **FR-ATT-004:** Thống kê chuyên cần theo lớp, trung đội và toàn trường theo Data Scope.
- **FR-ATT-005:** Cảnh báo học viên có tình trạng chuyên cần bất thường.
- **FR-ATT-006:** Chuyên cần là một nguồn dữ liệu đầu vào của hồ sơ xét duyệt tư cách dự thi.
- **FR-ATT-007:** Học viên có tỷ lệ tiết vắng vượt quá 20% tổng số tiết theo kế hoạch của Course Offering tương ứng (`AttendanceRate = TotalAbsentPeriods / TotalPlannedPeriods > 20%`) thì không đủ điều kiện dự thi theo tiêu chí chuyên cần. Trường hợp tỷ lệ tiết vắng nhỏ hơn hoặc đúng bằng 20% (`AttendanceRate <= 20%`) được tính là đạt điều kiện chuyên cần. Nếu tổng số tiết theo kế hoạch của Course Offering bằng 0 hoặc chưa được xác lập, hệ thống không được mặc định coi là đủ điều kiện mà phải chuyển sang trạng thái chờ bổ sung dữ liệu. Hệ thống vẫn lưu, phân biệt số tiết vắng có lý do và không lý do; cách tính tiết vắng có lý do/không lý do vào tổng tiết vắng xét điều kiện giữ cấu hình được (mặc định áp dụng trên tổng số tiết vắng cho đến khi có quy định khác).

### 3.12 Quản lý biên bản xét duyệt tư cách dự thi
- **FR-ELG-001:** Hệ thống tổng hợp dữ liệu xét tư cách từ sổ đầu bài, chuyên cần, điểm bộ phận (BP), trạng thái học viên và các điều kiện dự thi bổ sung đã được cấu hình/phê duyệt.
- **FR-ELG-002:** Hệ thống đánh giá từng học viên theo từng Course Offering và phân loại: Đủ điều kiện, Chưa đủ điều kiện, Chờ bổ sung dữ liệu.
- **FR-ELG-003:** Trạng thái Chờ bổ sung dữ liệu được dùng khi thiếu/sai/không được xác nhận dữ liệu nguồn; không được tự suy diễn thiếu dữ liệu thành không đạt.
- **FR-ELG-004:** Chủ nhiệm lớp là người kiểm tra và phê duyệt cuối cùng biên bản xét duyệt tư cách dự thi trong phạm vi lớp được phân công. Chủ nhiệm đối chiếu danh sách đủ điều kiện, không đủ điều kiện, các trường hợp chờ bổ sung dữ liệu và lý do; có thể trả lại để bổ sung/chỉnh sửa kèm lý do.
- **FR-ELG-005:** Hệ thống lập biên bản gồm thông tin Học viện, khoa, lớp, học phần, học kỳ, năm học, tổng số học viên, danh sách đủ điều kiện, danh sách không đủ điều kiện kèm lý do, trường hợp cần xem xét bổ sung, thời gian lập, người lập, Chủ nhiệm lớp phê duyệt và trạng thái phê duyệt.
- **FR-ELG-006:** Người phê duyệt cuối cùng là Chủ nhiệm lớp được phân công quản lý lớp tại thời điểm phê duyệt. Hệ thống phải kiểm tra Data Scope và hiệu lực phân công Chủ nhiệm; không cho phép Chủ nhiệm phê duyệt lớp ngoài phạm vi được giao.
- **FR-ELG-007:** Biên bản hỗ trợ xuất PDF và Excel.
- **FR-ELG-008:** Khi phê duyệt, hệ thống phải lưu snapshot bất biến của dữ liệu và kết quả xét duyệt tại thời điểm phê duyệt, bao gồm tổng số tiết theo kế hoạch (`TotalPlannedPeriods`), tổng số tiết vắng (`TotalAbsentPeriods`, kèm tách tiết vắng có lý do/không lý do), tỷ lệ vắng (`AttendanceRate`), kết quả xét điều kiện (`EligibilityResult`), thời điểm đánh giá (`AssessmentTimestamp`), điểm bộ phận (`BP`), trạng thái học viên, lý do, danh sách, người thực hiện và thời điểm phê duyệt.
- **FR-ELG-009:** Thay đổi điểm, chuyên cần, trạng thái học viên hoặc dữ liệu nguồn sau phê duyệt không được làm thay đổi biên bản đã duyệt. Nếu cần xét lại, phải tạo phiên bản/biên bản mới, liên kết với biên bản trước và lưu lý do.
- **FR-ELG-010:** Chỉ danh sách/phiên bản biên bản đã được Chủ nhiệm phê duyệt mới được chuyển làm đầu vào chính thức cho phân hệ tổ chức thi. QLĐT sử dụng kết quả đã duyệt để lập Exam/Candidate list; không yêu cầu một bước xác nhận roster riêng lần nữa.
- **FR-ELG-011:** Lưu toàn bộ lịch sử lập, gửi Chủ nhiệm, trả lại, phê duyệt, từ chối và tạo phiên bản mới. Trạng thái tối thiểu gồm Draft, PendingApproval, Returned, Approved; việc xét lại sau phê duyệt tạo phiên bản mới, không sửa snapshot cũ.

### 3.13 Audit và lịch sử
- **FR-AUD-001:** Ghi login/logout, login thất bại, CRUD, tạo tài khoản, đổi role/permission, sửa danh sách thi/lịch thi, nhập/sửa/xác nhận điểm, yêu cầu sửa điểm, khóa/mở khóa, phúc khảo, xuất dữ liệu quan trọng, đổi trạng thái học viên và phân công chủ nhiệm/nghiệp vụ.
- **FR-AUD-002:** Audit record có actor, action, object, timestamp, before/after khi có, reason khi có, IP.
- **FR-AUD-003:** Người dùng xem lịch sử hoạt động cá nhân của chính mình; không xem lịch sử người khác trừ quyền Audit được cấp.
- **FR-AUD-004:** Phân biệt Audit Log nghiệp vụ với Application Log kỹ thuật.

## 4. Quy tắc nghiệp vụ trọng yếu

1. Không được trộn học viên của hai lớp trong một phòng thi.
2. Không vượt sức chứa phòng.
3. Không chia một lớp thành nhiều ca cho cùng môn trong cùng kỳ thi.
4. Hai cán bộ coi thi cố định mỗi phòng.
5. Không bỏ qua điều kiện dự thi.
6. BP và CP đều phải đạt từ 5 trở lên.
7. Mọi lần thi và mọi thay đổi điểm phải có lịch sử riêng.
8. Không gán điểm 0 tự động khi vắng.
9. Khóa bảng điểm đồng thời công bố điểm.
10. Dữ liệu học thuật đã phát sinh không được xóa vật lý.
11. Quyền phải được kiểm tra server-side theo Permission và Data Scope.
12. Lịch dự kiến, buổi học thực tế, chuyên cần và biên bản xét tư cách dự thi phải là các bản ghi riêng có liên kết rõ ràng.
13. Biên bản xét tư cách đã phê duyệt là snapshot bất biến; thay đổi dữ liệu nguồn chỉ tác động phiên bản xét duyệt mới.
14. Không triển khai các chức năng đã loại khỏi phạm vi.

## 5. Yêu cầu phi chức năng

### 5.1 Công nghệ và nền tảng
- C#, .NET 8, Blazor Web App, Radzen Components.
- SQL Server, EF Core, EF Core Migrations.
- Modular Monolith + Clean Architecture.
- Windows deployment qua Kestrel hoặc IIS.

### 5.2 Bảo mật
- Hash mật khẩu bằng Argon2id hoặc BCrypt; không lưu plaintext.
- HTTPS; chống SQL Injection, XSS, CSRF; rate limiting; CSP, HSTS và security headers.
- Least Privilege; không ghi secrets hoặc dữ liệu nhạy cảm không cần thiết vào log.
- Mã hóa dữ liệu nhạy cảm khi phù hợp.
- Không triển khai 2FA trong phạm vi hiện tại.

### 5.3 Hiệu năng
- Server-side paging/filter/sort cho dữ liệu lớn.
- EF Core async; index phù hợp; tránh N+1.
- IMemoryCache cho danh mục ít thay đổi; không cache điểm, quyền hoặc trạng thái cần chính xác tức thời.
- Theo dõi slow queries.

### 5.4 Khả dụng và tác vụ nền
- BackgroundService/IHostedService cho email, export, import và aggregation.
- Có retry giới hạn và theo dõi trạng thái.
- Phương án lưu trạng thái job bền vững trong SQL Server cần được quyết định ở thiết kế chi tiết; không được giả định in-memory queue là đủ cho tác vụ không thể mất.

### 5.5 Giao diện
- Tiếng Việt.
- Phong cách hiện đại, trang trọng, navy/trắng/trung tính.
- Sidebar trái, header trên.
- Desktop/Tablet ưu tiên; mobile tập trung lịch thi, điểm, thông báo và phúc khảo.
- Radzen DataGrid; shared design system.

### 5.6 Định dạng và thời gian
- Múi giờ nghiệp vụ `Asia/Ho_Chi_Minh` (UTC+7).
- UI ngày `dd/MM/yyyy`, giờ `HH:mm`, số thập phân dùng dấu phẩy.
- API dùng ISO 8601 và JSON Number.
- Unicode/NVARCHAR.

### 5.7 Kiểm thử
- Unit, Integration, Authorization, Functional và UI automation cơ bản.
- xUnit, FluentAssertions, Moq hoặc NSubstitute, Testcontainers SQL Server, Playwright.
- Ưu tiên kiểm thử công thức điểm, phân phòng, RBAC/Data Scope và sửa điểm sau công bố.

## 6. Ràng buộc dữ liệu
- Dữ liệu quan trọng dùng Soft Delete; Hard Delete chỉ cho dữ liệu tạm/chưa liên kết.
- Không hard-delete điểm, kỳ thi, lịch sử học tập.
- Không dùng Cascade Delete gây mất lịch sử nghiệp vụ.
- Lưu lịch sử trước/sau cho thao tác nhạy cảm.
- Excel chỉ dùng nhập điểm và xuất báo cáo; không dùng nhập danh mục hàng loạt.

## 7. Tiêu chí nghiệm thu cấp hệ thống
- Các luồng chính chạy end-to-end từ UI đến DB.
- Không có nút giả hoặc thao tác chỉ hiển thị mà không lưu dữ liệu.
- Mọi thao tác nhạy cảm được xác thực quyền server-side.
- Các quy tắc tính điểm và phân phòng có unit/integration tests.
- Không mất lịch sử khi chuyển lớp, thi lại, cải thiện, phúc khảo hoặc mở khóa.
- Các báo cáo tôn trọng Data Scope.
- Seed data nhất quán; demo accounts chỉ ở Development.
- Có hướng dẫn cài đặt, cấu hình, kiểm thử và triển khai Windows.
