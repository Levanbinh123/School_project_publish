# Phiếu đối soát thanh toán học phí (PDF A4)

## Phạm vi
Giữ nguyên Admin, Teacher và Student. Phiếu là bản xác nhận đối chiếu nội bộ, tham khảo bố cục nội dung của Điều 16-17 Luật Kế toán 88/2015/QH13 và Điều 4 Thông tư 24/2024/TT-BTC về tự thiết kế chứng từ cho đơn vị hành chính, sự nghiệp. Không tuyên bố đây là chứng từ kế toán hợp lệ theo pháp luật, hóa đơn, chứng từ ngân hàng hoặc chữ ký điện tử có giá trị pháp lý. Quy định áp dụng thực tế còn phụ thuộc loại hình và quy chế của trường.

## Cập nhật
Sao lưu cơ sở dữ liệu; dùng đồng thời BE/FE mới. Giữ cấu hình JWT, MySQL và SePay hiện tại.
Từ thư mục BE chạy:

```powershell
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet run --project SchoolProject.Web
```

Migration `20261219150000_AddSettlementStatementSnapshot` thêm một cột longtext nullable vào FeeSettlementEvidences. Không xóa dữ liệu, không hồi tố bản ghi. Không tạo thêm migration. PDF dùng font Unicode Noto Sans Regular/Bold nhúng trong assembly, giấy phép OFL kèm mã nguồn; không cần cài thư viện PDF/thêm NuGet hoặc Internet. Các ký tự ngoài phạm vi font (ví dụ emoji hoặc chữ viết không được font hỗ trợ) được thay bằng dấu hỏi; dấu tiếng Việt được hỗ trợ.

Tên và địa chỉ trường lấy từ cấu hình BE `Reports:InstitutionName`, `Reports:InstitutionAddress`. Ví dụ PowerShell (đổi trước khi chạy):
```powershell
$env:Reports__InstitutionName = "TÊN TRƯỜNG THỰC TẾ"
$env:Reports__InstitutionAddress = "Địa chỉ trường"
```
Nếu bỏ trống tên, tiêu đề dùng "HỆ THỐNG QUẢN LÝ ĐÀO TẠO", không giả định tên trường. Có thể đặt biến môi trường tương ứng trên Render. Thời điểm hiển thị theo thời gian đã ghi ở server, thời điểm tra cứu SePay ghi rõ UTC. Giữ cấu hình thời gian của server nhất quán. File PDF có ký tự Unicode, giấy A4 dọc, nhiều trang nếu nội dung dài; trường số tiền canh phải, số nguyên VND có bằng chữ, có vị trí ký tay tùy yêu cầu. Hệ thống không tự tạo chữ ký hoặc đóng dấu.

## Cách sử dụng
1. Admin > Quản lý học phí > Chờ đối soát > Đối soát.
2. Kiểm tra dữ liệu học phí, giao dịch, sao kê/phiếu thu thực tế. Tra cứu SePay nếu có.
3. Nhập số tiền đã thực nhận, mã chứng từ thật (nếu chưa có mã SePay khớp chính xác), đính kèm tệp chứng từ và xác nhận. Giữ toàn bộ kiểm tra và khóa đồng thời của bản trước.
4. Khi thành công, màn Hồ sơ đối soát đã lưu có nút **Tải phiếu đối soát PDF (A4)**. Nút **Tải chứng từ gốc** vẫn riêng biệt.
5. Mở PDF và in A4. Phiếu tự hiện số phiếu, thời điểm xác nhận, thông tin sinh viên (ID nội bộ, không phải mã số sinh viên tự suy đoán), môn học/học kỳ/năm học nếu có, phương thức và mã giao dịch, số tiền, chứng từ đính kèm, người xác nhận theo audit và trạng thái hiện tại.
6. API GET /api/admin/fees/{id}/settlement-statement chỉ cấp PDF cho Admin đã đăng nhập; trả 404 nếu không có khoản, 409 nếu hồ sơ chưa đủ. Không dùng URL công khai và không nhận số tiền/nội dung từ FE. Tạo PDF theo yêu cầu (không lưu thêm bản PDF), chỉ dùng dữ liệu đọc từ DB; không làm phát sinh đối soát mới.

## Sau khi hoàn tiền / dữ liệu cũ
- Từ bản này, dữ liệu học phí, số tiền và mã giao dịch tại thời điểm đối soát được lưu trong StatementSnapshotJson cùng giao dịch DB xác nhận; thông tin Admin đã có trong AuditLogs. Bản phiếu dùng giá trị cố định này và ghi trạng thái hiện tại riêng, kể cả sau hoàn tiền. Tên/địa chỉ trường từ cấu hình lúc xuất; thời điểm xuất ở chân trang.
- Khoản từ bản mã tự động trước có mã, chứng từ, đúng một người xác nhận và vẫn Paid/Transferred, giao dịch khớp: cho tải bản trích xuất có ghi chú dữ liệu tên/môn/học kỳ lấy ở thời điểm hiện tại, không giả định ảnh chụp lịch sử.
- Khoản cũ thiếu mã, thiếu người xác nhận, thiếu chứng từ, hoặc đã hoàn tiền trước khi có snapshot: không tự tạo phiếu, không tạo mã hồi tố. Xem chứng từ gốc và lịch sử nếu có.
- Tên các tệp trên phiếu là chỉ mục minh chứng. Phiếu không chứa ảnh/bản sao kê ngân hàng; tệp gốc vẫn tải qua endpoint chứng từ riêng.

## Kiểm thử
- Chưa xác nhận: không có nút PDF; gọi trực tiếp API bằng Admin phải 409.
- Đã xác nhận: tải PDF, số phiếu đúng, tiếng Việt đúng, đủ 5 phần và số tiền, không nhập lại mã.
- Student/Teacher: endpoint không có quyền truy cập. Thử bằng JWT tương ứng.
- Cùng khoản, hai Admin xác nhận: chỉ một lần lưu, một mã, một người xác nhận. Admin khác tải phiếu vẫn hiện người ban đầu, không phải người tải.
- Sau hoàn tiền: phiếu mới vẫn giữ số tiền lúc đối soát, có trạng thái đã hoàn tiền riêng. Dữ liệu cũ chưa đủ thì không có phiếu.
- In giấy A4; thử tên/mã dài để kiểm tra xuống dòng, phân trang. 
- Kiểm tra môi trường thực tế sau nâng cấp: biên dịch .NET, MySQL migration, SePay sandbox, Flutter web. Đã kiểm tra ngoại tuyến biên dịch 6 project BE bằng Roslyn/.NET 8, tạo SQL migration, quy tắc phiếu/kiểm soát Admin, PDF thực tế và hồi quy model/logic. Chưa chạy MySQL, SePay merchant, toàn bộ Flutter build hoặc triển khai.
