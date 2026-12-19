# Bản cập nhật 3 vai trò và quản lý học phí

## Phân quyền

| Nghiệp vụ | Admin | Teacher | Student |
|---|---|---|---|
| Quản lý dữ liệu đào tạo, lớp, kỳ, mức phí | Có | Không | Không |
| Duyệt mở thu học phí, xác nhận hoặc hủy lớp | Có | Không | Không |
| Tra cứu toàn bộ phí, thu tiền mặt, đối soát, hoàn tiền | Có | Không | Không |
| Nhập điểm, điểm danh lớp được phân công | Theo quyền quản trị cũ | Theo lớp được phân công | Không |
| Tra cứu và thanh toán học phí cá nhân | Theo quyền quản trị | Không | Chỉ phí của mình |

- Chỉ seed 3 role Admin, Teacher, Student. Không còn chức năng tạo role/tài khoản Accountant.
- Tài khoản chỉ có role Accountant (hoặc có role ngoài danh sách) không đăng nhập được; token cũ không được chấp nhận. Không tự biến tài khoản cũ thành Admin.
- Bản nâng cấp không tự xóa tài khoản, role hay chứng từ trong DB đang chạy. DB mới chỉ được seed 3 role. Nếu DB cũ còn bản ghi Accountant, có thể kiểm tra trước bằng câu SQL **chỉ đọc**:

```sql
SELECT r.Name, COUNT(ur.UserId) AS SoTaiKhoan
FROM AspNetRoles r
LEFT JOIN AspNetUserRoles ur ON ur.RoleId = r.Id
GROUP BY r.Id, r.Name;
```

Nếu muốn xóa bản ghi role cũ khỏi DB hiện hữu, hãy sao lưu và xử lý riêng sau khi xác minh quyền tài khoản; không xóa người dùng (để giữ khóa ngoại nhật ký). Không cần migration mới cho bản cập nhật này.

## Nghiệp vụ học phí

1. Sinh viên đăng ký học phần, hệ thống tạo khoản phí theo tín chỉ.
2. Admin duyệt mở thu khi lớp đủ điều kiện. Cửa sổ thu vẫn là 7 ngày theo nghiệp vụ có sẵn. Hạn dự kiến trước mở thu có thể chỉnh, sau khi mở thu thì hạn lấy theo lớp.
3. Sinh viên thanh toán online bằng cổng đã cấu hình, hoặc Admin thu tiền mặt thật và nhập **mã phiếu thu + số tiền thực nhận** trên trang chi tiết. Backend kiểm tra lớp đang mở thu, đăng ký hợp lệ, số tiền đúng toàn bộ phí, không có khoản đã thu/giao dịch trực tuyến đang xử lý. Đã thu không thể đánh dấu trở lại chưa thu bằng PUT.
4. Admin xác nhận hoặc hủy lớp theo quy trình hiện có. Khi hủy lớp đã thu, phí chuyển chờ hoàn tiền.
5. Admin vào Hoàn tiền để ghi nhận sau khi đã thực hiện hoàn tiền thật. Hỗ trợ tiền mặt, SePay, VNPay; không tự chuyển/hạch toán ngân hàng. Phiếu thu gốc giữ nguyên, mã chứng từ hoàn tiền mặt ghi AuditLogs và hiển thị lịch sử.
6. Đối soát là nội bộ, không phải xác minh sao kê ngân hàng. Tiền mặt vẫn cần kiểm tra chứng từ thực tế. Các giao dịch online đã nhận nhưng không áp vào phí (ví dụ đã thu bằng cách khác hoặc lớp đã hủy) được đánh dấu chờ hoàn.
7. Không tính phí đã hủy/chờ hoàn/đã hoàn vào khoản thực phải thu trong danh sách học phí và báo cáo học phí. Tổng quan hệ thống giữ phạm vi tổng thống kê gốc có ghi chú. Không tự tính phí phạt mới, không tự ghi trạng thái chuyển tiền và không thay đổi thời hạn 7 ngày.
8. Trang Học phí: tổng hợp theo học kỳ, bảng phân trang tại client, tìm tên sinh viên/môn/mã phí/chứng từ, lọc trạng thái và phương thức; xem chi tiết, mở Hoàn tiền, Đối soát. Báo cáo tổng quan/học phí/học tập và xuất Excel, in A4 giữ bản trước.

## API Admin

- `GET /api/admin/fees` và `GET /api/admin/fees/{id}`: thông tin người học, môn, kỳ, phí gốc, phí trễ hạn, tổng tiền, thời gian thu, trạng thái dòng tiền.
- `POST /api/admin/fees/{id}/confirm-cash`: body `{"amount": 1200000, "reference": "PT-001"}`. Chỉ dùng trên DB demo/sandbox khi kiểm thử.
- `PUT /api/admin/fees/{id}`: giữ nguyên trạng thái; chỉnh hạn dự kiến nếu chưa mở thu và chưa có giao dịch.
- `GET /api/admin/refunds/pending`; `GET /api/admin/refunds/history?provider=cash` (hoặc sepay/vnpay).
- `POST /api/admin/refunds/{provider}/{feeId}/{paymentId}/confirm`: ghi nhận chứng từ hoàn thực tế (tiền mặt dùng paymentId = feeId). Body gồm reference và amount.
- `GET /api/admin/reconciliation?sessionId=1&page=1&pageSize=50` và `GET /api/admin/reconciliation/summary?sessionId=1`: Admin đối soát.
- API create-accountant và đường dẫn /api/accountant/... đã ngừng dùng. Phải triển khai Backend và Frontend cùng phiên bản.

## Kiểm thử local / demo

1. Sao lưu DB. Không dùng giao dịch ngân hàng thực để thử nghiệm.
2. Backend: mở solution trong Visual Studio hoặc terminal:
   ```powershell
   dotnet restore
   dotnet build
   dotnet test SchoolProject.Tests/SchoolProject.Tests.csproj
   dotnet run --project SchoolProject.Web
   ```
   Giữ cấu hình DB, JWT và gateway từ môi trường cũ. Cấu hình theo README (không ghi khóa bí mật vào mã nguồn).
3. Frontend:
   ```powershell
   flutter pub get
   flutter test test/fee_role_model_test.dart
   flutter test test/report_document_test.dart
   flutter run -d chrome
   ```
4. Admin đăng nhập: không thấy mục tạo Kế toán; vào Học phí kiểm tra lọc, bảng tiền và chi tiết. Mở Hoàn tiền/Đối soát. Kiểm tra tab Báo cáo và PDF.
5. Teacher/Student: gọi trực tiếp các API Admin bằng token của hai role này phải bị từ chối (403); Student chỉ xem phí của mình. Token/tài khoản Accountant cũ không đăng nhập hợp lệ.
6. DB demo có lớp đang trong cửa sổ thu: xác nhận tiền mặt đúng số và mã phiếu thu; thử số tiền sai, bỏ trống mã, xác nhận lần hai, lớp hết hạn: hệ thống phải từ chối.
7. Hủy một lớp demo có khoản đã thu: kiểm tra trạng thái chờ hoàn; nhập chứng từ hoàn trên màn hình, xem lịch sử. Thử xác nhận lại phải thất bại.
8. Cần kiểm thử tích hợp trên MySQL và môi trường sandbox của SePay/VNPay trước khi deploy production.

## Kết quả kiểm tra ở môi trường hỗ trợ

- Đã biên dịch nguồn ViewModels, Utilities, Servies và Web bằng trình biên dịch C# .NET 8 với các assembly phụ thuộc của bản gốc.
- Đã thực thi kiểm tra độc lập role policy / FeeViewModel C# và FeeItem / UserSession Dart.
- Chưa chạy dotnet build toàn solution qua NuGet/MSBuild, chưa chạy toàn bộ Flutter Web và chưa thử giao dịch hoặc DB MySQL thực tế.
