# Nhiều Admin xác nhận học phí, đối soát, hoàn tiền

## 1. Các thay đổi

- Vẫn giữ duy nhất 3 role: Admin, Teacher, Student. Nhiều tài khoản khác nhau có thể cùng role Admin.
- Sử dụng khóa hàng MySQL/InnoDB (SELECT ... FOR UPDATE), không sử dụng chỉ khóa nút frontend hoặc khóa trong bộ nhớ một instance. Các thao tác xác nhận thu tiền mặt, đối soát và hoàn tiền đọc lại trạng thái sau khi lấy khóa trong transaction. Thu tiền/đối soát khóa lớp trước rồi khóa Fee; hoàn tiền khóa Fee. Đây là pessimistic concurrency, tận dụng cơ chế khóa đã có của dự án.
- Chỉ một yêu cầu xác nhận hợp lệ được lưu thành công cho cùng khoản thu/đối soát hoặc cùng giao dịch hoàn. Yêu cầu đến sau bị từ chối HTTP 409; với thao tác mới có audit, API trả tên/tài khoản người đã xử lý. Nếu bị timeout hoặc deadlock, kiểm tra lại trước khi thử lại.
- Mỗi thao tác tài chính lưu UserId từ JWT đã xác thực, tên và tài khoản lấy từ DB tại thời điểm xử lý, thời gian và mục tiêu nghiệp vụ (FeeId, FeeOperation, PaymentId nếu có) trong AuditLogs. Nhật ký được lưu cùng transaction với trạng thái, không tin dữ liệu người xác nhận từ FE. Không đưa AdminActions vào API sinh viên.
- Các thao tác có nhật ký chi tiết: thu tiền mặt, xác nhận đối soát, tạo yêu cầu hoàn do hủy lớp, xác nhận hoàn tiền mặt/SePay/VNPay theo từng giao dịch, điều chỉnh hạn đóng. Hủy lớp lần thứ hai bị từ chối. Hiện tại hệ thống không có một bước duyệt hoàn tiền độc lập; trường hợp cổng thanh toán tự đánh dấu RefundPending thì không có người duyệt (sự kiện tự động).
- Chi tiết khoản phí hiển thị lịch sử xử lý; màn hình chứng từ hiển thị người đối soát/tài khoản/ngày, các giao dịch hiển thị người thu tiền mặt hoặc xác nhận hoàn; lịch sử hoàn tiền hiển thị người xác nhận theo đúng giao dịch; nhật ký hỗ trợ tìm theo tên/tài khoản. Tự tải lại sau yêu cầu có thể đã được xử lý, kể cả lỗi 409.
- Với dữ liệu cũ, nhật ký nguyên bản vẫn giữ nhưng các trường cấu trúc mới để NULL. Không tự gán người xác nhận khi không có bản ghi cấu trúc; có thể tra cứu nhật ký cũ trong Nhật ký thao tác.

## 2. Cập nhật

Sao lưu cơ sở dữ liệu. Dùng cả BE và FE mới. Từ thư mục backend chứa SchoolProject.sln, đặt lại biến kết nối, Jwt__Key, Jwt__Issuer và Jwt__Audience hoặc user-secrets của môi trường đã dùng trước đó.

```powershell
dotnet restore
dotnet build
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet test
```

Migration mới: `20261219120000_AddFeeOperationAudit` (5 cột nullable + index trong AuditLogs). Các migration cũ vẫn giữ nguyên: hệ thống tự áp các migration chưa chạy. Không xóa DB. Khi triển khai nhiều instance, chỉ chạy migration theo một quy trình deploy có kiểm soát.

Frontend chạy với URL của backend test:

```powershell
flutter pub get
flutter analyze
flutter test
flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5000
```

Đổi port/URL theo backend thực tế. Nếu dùng Render, cập nhật BE và chạy migration trước khi publish FE.

## 3. Tạo Admin thứ hai để kiểm thử

Bản cũ chỉ tạo Admin đầu tiên theo Seed:AdminEmail/Seed:AdminPassword. Đã thêm lệnh cấp tài khoản mới chạy bởi người có quyền thực thi backend và truy cập DB/config của hệ thống; không tạo API công khai, không thêm role, không reset mật khẩu hay nâng quyền người dùng đang có. Cần database đã khởi tạo role Admin.

Chạy trên DB demo, cùng PowerShell có cấu hình kết nối/JWT phù hợp. Dùng email chưa tồn tại:

```powershell
$env:ProvisionAdmin__Email = "admin2@example.com"
$env:ProvisionAdmin__FullName = "Admin Demo 2"
$secure = Read-Host "Nhap mat khau Admin 2" -AsSecureString
$env:ProvisionAdmin__Password = [System.Net.NetworkCredential]::new("", $secure).Password
try {
  dotnet run --project SchoolProject.Web -- --provision-admin
} finally {
  Remove-Item Env:ProvisionAdmin__Password -ErrorAction SilentlyContinue
  Remove-Item Env:ProvisionAdmin__Email -ErrorAction SilentlyContinue
  Remove-Item Env:ProvisionAdmin__FullName -ErrorAction SilentlyContinue
  Remove-Variable secure -ErrorAction SilentlyContinue
}
```

Mật khẩu tuân theo Identity password policy. Không ghi mật khẩu vào source, lệnh command-line hay appsettings. Lệnh chỉ tạo tài khoản và thoát, không khởi động web; nếu email/tài khoản đã tồn tại thì từ chối và không sửa quyền. Sau đó khởi động backend như thường và đăng nhập bằng hai tài khoản khác nhau trên hai trình duyệt/profile.

## 4. Demo tình huống hai Admin

Chỉ dùng dữ liệu giả và chứng từ demo hợp lệ. Không chuyển tiền thật.

### Đối soát

1. Tạo lớp thử có sinh viên đăng ký, thanh toán đủ và đủ điều kiện mở lớp; Admin xác nhận mở lớp để Fee về TransferPending.
2. Admin A đăng nhập trình duyệt thường; Admin B đăng nhập cửa sổ ẩn danh hoặc profile khác. Kiểm tra hai tài khoản thực sự khác nhau.
3. Cùng mở một học phí tại Học phí > Chờ đối soát > Đối soát. Cùng nhập số tiền hợp lệ, mã chứng từ demo khác nhau, chọn PNG/JPG/PDF hợp lệ và đánh dấu đã kiểm tra.
4. Bấm xác nhận gần như đồng thời. Một bên thành công HTTP 200. Bên còn lại nhận HTTP 409 (mặc định hiển thị tên/tài khoản đã xác nhận nếu có log mới) và tự tải lại. Không giả định bên A luôn thắng.
5. Màn hình chứng từ phải hiển thị tên/tài khoản và thời gian của bên thực sự thành công; tải chứng từ chỉ có file bên thắng. Không được ghi đè chứng từ.
6. Admin > Nghiệp vụ bổ sung > Nhật ký thao tác: tìm tài khoản Admin đã thắng. Có đúng một nghiệp vụ Settlement thành công cho Fee.

### Thu tiền mặt
Với khoản phí khác chưa thanh toán, lớp đang mở thu, hai Admin cùng xác nhận ghi nhận thu tiền mặt. Chỉ một lần thành công và một lần audit CashCollection. UI tự tải lại; khoản sau không được ghi nhận thêm.

### Hoàn tiền
Với khoản phí demo đã thu, hủy lớp theo quy trình để tạo yêu cầu hoàn. Kiểm tra người hủy lớp được lưu ở lịch sử phí. Hai Admin mở cùng bản ghi RefundPending tại trang Hoàn tiền và cùng xác nhận với mã chứng từ demo. Chỉ một xác nhận thành công cho đúng provider + paymentId. Lịch sử hoàn tiền hiển thị người xác nhận, không tăng số tiền hoàn lần hai. Lặp lại với từng phương thức nếu có dữ liệu demo.

### Kiểm tra DB chỉ đọc

```sql
SELECT Id, FeeId, FeeOperation, PaymentId, UserId, ActorName, ActorUserName, CreatedAt
FROM AuditLogs
WHERE FeeId = 123
ORDER BY CreatedAt DESC, Id DESC;

SELECT FeeId, FeeOperation, PaymentId, COUNT(*) AS TimesConfirmed
FROM AuditLogs
WHERE FeeId = 123
  AND FeeOperation IN ('Settlement','CashCollection','RefundCash','RefundSePay','RefundVnPay')
GROUP BY FeeId, FeeOperation, PaymentId;
```

Thay 123 bằng FeeId test. Mỗi nhóm xác nhận đã thành công phải có duy nhất một bản ghi mới. Với vai trò Teacher/Student, API xác nhận và nhật ký admin phải từ chối HTTP 403 khi token hợp lệ.

## 5. Phạm vi và kiểm tra

- Đã kiểm tra biên dịch 6 project BE bằng Roslyn và assembly đã có; kiểm tra offline bằng EF Core/Pomelo: model/index, SQL migrate/downgrade, SQL truy vấn người thực hiện, hạn chế quyền, JWT principal không hợp lệ, JSON student không lộ dữ liệu Admin.
- Kiểm tra model Dart bằng Dart SDK; các Dart file chỉnh sửa parse/format thành công. Có thêm xUnit và Flutter test trong source.
- Chưa có MySQL server chạy thật tại môi trường sửa, chưa chạy full dotnet test (NuGet restore) hoặc full Flutter build/test (thiếu Flutter SDK). Cần demo hai tài khoản trên DB test để kiểm tra hai request đồng thời, cấp Admin CLI và upload chứng từ end-to-end. Chưa deploy.
- Chức năng chỉ ngăn xác nhận trùng trong CSDL; không khóa ngân hàng/cổng thanh toán hoặc ngăn hai người chuyển tiền thật ngoài hệ thống. Chưa thêm cơ chế giữ chỗ/nhận xử lý hoàn tiền trước khi chuyển; Admin phải phối hợp, kiểm tra sao kê thực tế trước khi thực hiện hoàn bên ngoài.
- Chứng từ đối soát vẫn do Admin tải lên; chưa gọi trực tiếp API SePay, chưa tạo chứng từ tự động, không phát hành chứng từ ngân hàng.
