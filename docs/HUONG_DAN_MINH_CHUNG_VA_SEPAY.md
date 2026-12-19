# Minh chứng sinh viên và đối chiếu trực tiếp SePay
Giữ nguyên 3 role Admin, Teacher, Student. Bản này kế thừa khóa đồng thời, nhật ký Admin và chứng từ đối soát của các phiên bản trước.

## 1. Sinh viên nộp minh chứng thanh toán

- Sinh viên > Học phí của tôi > khoản đã thanh toán hoặc có lần thanh toán trực tuyến nhưng chưa cập nhật > Nộp minh chứng.
- Chọn ảnh PNG/JPG/JPEG hoặc PDF tối đa 2 MiB và xác nhận gửi. Gửi đúng biên lai của khoản đó; nên che số dư, thông tin tài khoản/cá nhân không liên quan.
- Minh chứng không bắt buộc khi đã thanh toán thành công. Khoản chưa thanh toán chưa có lần tạo giao dịch online không được nộp. Khi đã hủy, hoàn, chờ hoàn hoặc đã đối soát, không nộp/thay tệp mới. File cũ nếu có vẫn xem được.
- Có thể thay file trước khi đối soát; chỉ giữ tệp mới nhất (ghi nhật ký nộp/thay), giới hạn một file/fee. Sinh viên tự tải lại được file của mình. Không thay đổi trạng thái thanh toán, số tiền, công nợ, lớp học chỉ vì có ảnh.
- Admin > Quản lý học phí > Minh chứng SV (hoặc bộ lọc Có minh chứng SV) > Kiểm tra / Chi tiết > Xem giao dịch và chứng từ.
- Tệp của sinh viên hiển thị ở phần Minh chứng sinh viên, độc lập với chứng từ Admin đính kèm khi đối soát. Tải xuống có xác thực; không có link công khai.
- Backend xác định chủ sở hữu Fee từ tài khoản Student đang đăng nhập, khóa hàng Fee khi nộp/thay để tránh cạnh tranh với việc đối soát. Kiểm tra phần mở rộng, dung lượng và chữ ký định dạng cơ bản. Không phải xác minh nội dung/chống virus/OCR. Không nên mở file không tin cậy trên máy quản trị.

## 2. Tra cứu SePay trực tiếp

Dự án tích hợp Cổng thanh toán SePay (Checkout/IPN), nên dùng REST API Cổng thanh toán, **không** dùng mã Checkout để tra nhầm API lịch sử ngân hàng SePay v2. Tài liệu chính thức:
- https://developer.sepay.vn/vi/cong-thanh-toan/API/tong-quan
- https://developer.sepay.vn/vi/cong-thanh-toan/API/don-hang/chi-tiet-don-hang
- https://developer.sepay.vn/vi/cong-thanh-toan/API/don-hang/danh-sach-don-hang
- https://developer.sepay.vn/vi/cong-thanh-toan/sandbox

Cấu hình giữ nguyên khóa merchant hiện có dùng ký Checkout; không dùng IPN Secret Key thay thế. Đặt trên BE bằng user-secrets hoặc biến môi trường Render (không đưa secret vào Git/FE, không gửi trong chat). Ví dụ Sandbox:

```powershell
$env:SePay__MerchantId = "<Merchant ID Sandbox đang dùng>"
$env:SePay__SecretKey = "<Merchant Secret Key Sandbox đang dùng>"
$env:SePay__CheckoutUrl = "https://pay-sandbox.sepay.vn/v1/checkout/init"
```

Nếu đã cấu hình 3 giá trị đúng thì không cần thay gì. Production dùng bộ merchant Production và URL Checkout https://pay.sepay.vn/v1/checkout/init. Backend tự ánh xạ host API đúng từ CheckoutUrl và chỉ cho phép host chính thức, dùng HTTPS Basic Auth, không theo redirect, timeout tối đa 12 giây. Không phải API tạo/chuyển tiền. Không cần token API giao dịch ngân hàng riêng cho tính năng này. Sandbox có dữ liệu giả lập, không nhận tiền thật.

Admin mở khai báo giao dịch SePay trong màn hình Kiểm tra giao dịch > mở giao dịch cụ thể > Đối chiếu trực tiếp SePay. So sánh các cột Nội bộ / SePay: mã hóa đơn, mã đơn, mã giao dịch, số tiền, trạng thái, ngày giao dịch và môi trường. Nếu chưa có mã đơn hoặc API chi tiết trả HTTP 404, tìm lại theo mã hóa đơn nội bộ và chỉ chấp nhận duy nhất một kết quả chính xác trên danh sách đã kiểm tra đầy đủ, sau đó lấy chi tiết đơn. Xem HUONG_DAN_TRA_CUU_SEPAY_404.md về giới hạn và yêu cầu khớp chính xác mã giao dịch IPN khi mã đơn khác nhau.

| Kết quả | Ý nghĩa và thao tác |
|---|---|
| Khớp giao dịch | Khớp cả mã đơn, hóa đơn, số tiền, VND, PAYMENT/APPROVED, CAPTURED và transaction_id (nếu API trả). |
| Khớp đơn - thiếu mã giao dịch | Khớp đơn, hóa đơn, tiền và trạng thái; API chi tiết có thể không trả transaction_id. Không dùng trường id thay transaction_id. Cần đối chiếu thêm. |
| SePay đã thu, nội bộ chưa khớp | Kiểm tra IPN, chứng từ; không tự ghi Paid hay chuyển tiền. |
| Không khớp / chưa thanh toán / không tìm thấy | Không xác nhận đối soát khi chưa xử lý nguyên nhân. |
| Chưa truy vấn được / chưa đủ dữ liệu | Kiểm tra cấu hình/mạng/SePay hoặc sử dụng quy trình đối chiếu thủ công có chứng từ độc lập. |

Khi lưu đối soát khoản SePay, backend tra cứu lại ngay trước khi khóa Fee (không giữ lock trong lúc chờ API), kiểm tra mã và số tiền giao dịch nội bộ sau khi lấy lock. Nếu SePay trả kết quả rõ ràng sai lệch, đơn chưa thanh toán, không tìm thấy hoặc cần kiểm tra hoàn/hủy thì từ chối HTTP 409. Với lỗi mạng, thiếu cấu hình, API từ chối xác thực hoặc dữ liệu chưa đủ, vẫn có phương án thủ công: Admin phải tự kiểm tra sao kê/phiếu thu và tải lên chứng từ thực tế. Kết quả tra cứu và thời gian kiểm tra được ghi tóm tắt vào AuditLog của lần đối soát thành công; không lưu toàn bộ payload chứa thông tin cá nhân. Không coi kết quả API Checkout là bằng chứng tiền đã vào tài khoản ngân hàng, kể cả CAPTURED. Không tự tạo phiếu PDF ngân hàng, không tự chuyển tiền/hoàn tiền.

Nút Điền số tiền đã tra cứu chỉ điền vào form, không tự xác nhận và không tự điền mã chứng từ ngân hàng thay người dùng. Từ bản mã đối soát tự động, nếu API trả transaction_id khớp chính xác, mã SePay được điền và lưu riêng, không bắt buộc nhập thêm mã ngân hàng. Nếu chưa đủ dữ liệu, Admin phải nhập mã chứng từ thực tế. Trong mọi trường hợp vẫn đính kèm file và đánh dấu đã kiểm tra.

## 3. Cập nhật và chạy

Sao lưu database, dùng cả BE/FE phiên bản này. Cấu hình đúng ConnectionStrings__DefaultConnection, Jwt__Key, Jwt__Issuer và Jwt__Audience như trước.

```powershell
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet build
dotnet test
```

Migration mới: 20261219130000_AddStudentPaymentEvidence (bảng StudentPaymentEvidences, khóa chính FeeId, FK restrict, mediumblob; không xóa dữ liệu cũ). Các migration trước vẫn giữ. Nếu triển khai Render, chạy migration/cập nhật BE trước rồi publish FE; xem hướng dẫn cũ cho deploy.

Frontend:
```powershell
flutter pub get
flutter analyze
flutter test
flutter run -d chrome
```

Chọn API_BASE_URL tương ứng môi trường backend demo khi chạy (xem README).

## 4. Kiểm thử sử dụng dữ liệu Sandbox/demo

1. Đăng nhập Student A, tạo lần thanh toán SePay rồi hoàn tất Sandbox. Xác nhận IPN cập nhật Paid.
2. Student A tải biên lai demo PNG/PDF dưới 2 MB. Học phí vẫn Paid, không thay đổi tiền.
3. Thử file sai đuôi, giả định dạng, quá dung lượng. Backend từ chối. Thử với Student B đổi FeeId của A trên request POST/GET: 404 hoặc từ chối, không tải/nộp được tệp.
4. Với khoản Pending có lần tạo đơn, Student A được nộp ảnh; trạng thái vẫn Pending. Khoản chưa tạo thanh toán không có nút. Với khoản đã đối soát, không được thay tệp.
5. Admin mở Học phí > Minh chứng SV > Kiểm tra. Tải đúng tệp, không tự thay trạng thái.
6. Mở bản ghi SePay > Đối chiếu trực tiếp SePay. Kiểm tra mã hóa đơn, đơn, khoản thu trên Sandbox. Nếu API thiếu transaction_id thì kết quả chỉ Khớp đơn.
7. Thử cấu hình sai trên backend demo hoặc lỗi kết nối: ghi rõ chưa truy vấn được, không hiển thị giả kết quả khớp. Không sửa cấu hình production thật để test.
8. Đối soát theo quy trình, kiểm tra trạng thái, chứng từ Admin và audit gatewayCheck. Với phản hồi sai lệch xác định được, API xác nhận phải từ chối. Với hai Admin, chỉ một người được xác nhận thành công.
9. Student/Teacher thử gọi GET /api/admin/fees/{feeId}/sepay/{paymentId}/verification và /student-evidence: HTTP 403 với token hợp lệ. Admin không thể truy vấn mã paymentId thuộc Fee khác (404).

## 5. API

- POST /api/student/fees/{feeId}/payment-evidence, multipart/form-data, field file.
- GET /api/student/fees/{feeId}/payment-evidence, chủ khoản phí.
- GET /api/admin/fees/{feeId}/student-evidence, chỉ Admin.
- GET /api/admin/fees/{feeId}/sepay/{paymentId}/verification, chỉ Admin, chỉ đọc.
- GET danh sách/chi tiết học phí và settlement-review thêm metadata studentEvidence; không tải nội dung blob trong danh sách. CanUploadStudentEvidence chỉ true cho sinh viên đủ điều kiện. Các trường AdminActions vẫn chỉ có ở admin.
- POST confirm-settlement vẫn yêu cầu chứng từ Admin, kiểm tra SePay trực tiếp lại cho giao dịch SePay hợp lệ trước khi ghi nhận.

## 6. Phạm vi kiểm tra

Biên dịch 6 project BE bằng Roslyn với assembly có sẵn; kiểm tra SQL migration, policy nộp minh chứng, so khớp payload mẫu, lựa chọn host, request mock có Basic Auth và lỗi, API hạn chế quyền, model Dart và parse/format. Có thêm xUnit và Flutter model tests. Chưa có MySQL/Flutter SDK đầy đủ hay merchant credentials để chạy giao dịch thật, chưa chạy full dotnet test/flutter test, chưa áp migration hoặc deploy. Cần test Sandbox và đồng thời hai Admin trên DB demo trước khi sử dụng thực tế.
