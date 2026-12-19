# Cập nhật giao diện đối soát và chứng từ học phí
Ngày 19/12/2026. Dùng cặp FE/BE mới cùng nhau, giữ nguyên Admin, Teacher, Student.

## 1. Giao diện mới
- Admin > Học phí: tổng hợp theo học kỳ, nút Chờ đối soát và số khoản cần kiểm tra, bảng gọn 6 cột, giao diện dạng thẻ khi màn hình hẹp. Bấm Đối soát để vào thẳng màn hình kiểm tra; bấm Chi tiết để xem khoản phí.
- Admin > Nghiệp vụ bổ sung > Đối soát tài chính: thẻ tổng hợp tiền thu/hoàn, bảng số liệu từng trang thu gọn, nút Kiểm tra trong từng khoản phí.
- Màn hình Kiểm tra giao dịch: thông tin sinh viên, môn học, học kỳ; học phí, khoản thu khớp trong dữ liệu nội bộ và chênh lệch; lịch sử SePay/VNPay/tiền mặt, mã hóa đơn, mã đơn SePay, mã giao dịch, trạng thái, thời gian thu/hoàn.
- Admin kiểm tra sao kê hoặc phiếu thu thực tế (ngoài ứng dụng), nhập số tiền thực nhận và mã chứng từ, chọn 1 file PNG/JPG/JPEG/PDF tối đa 2 MiB, đánh dấu đã kiểm tra rồi bấm Lưu chứng từ và xác nhận.
- Ảnh có xem trước khi chọn; PDF không nhúng vào trang. Sau khi lưu, có thể tải chứng từ. Khoản đã đối soát từ phiên bản cũ có thể chưa có tệp, không tự tạo chứng từ giả.
- Các giao dịch chờ hoàn tiền, nhiều khoản thu còn hiệu lực, sai mã sinh viên/giao dịch/số tiền, hoặc giao dịch SePay VOID sau khi đã thu, cần kiểm tra trước. Lớp phải được xác nhận mở và khoản phí chưa đối soát.
- Giao diện không phải sao kê ngân hàng trực tiếp, không tự chuyển tiền, không tự xác minh tính xác thực của tệp. Không thêm role mới.

## 2. Backend và bảo mật
Các API thuộc FeeController, chỉ Admin:
- GET /api/admin/fees/{id}/settlement-review: trả về học phí, lịch sử giao dịch, khoản thu ghi nhận khớp, cảnh báo, điều kiện đối soát và metadata chứng từ.
- POST /api/admin/fees/{id}/confirm-settlement: multipart/form-data, trường reference (tối đa 80 ký tự), amount, evidence (bắt buộc). API cũ JSON không còn dùng cho xác nhận mới.
- GET /api/admin/fees/{id}/settlement-evidence: trả file dưới dạng tải xuống có xác thực, không cache, không đường dẫn công khai.

Backend kiểm tra kích thước, đuôi tệp và chữ ký định dạng cơ bản. Đây không phải kiểm duyệt antivirus, OCR hay xác minh chữ ký thật. Đính kèm được lưu trong bảng riêng FeeSettlementEvidences, khóa chính FeeId và khóa ngoại đến Fees, giới hạn một tệp cho một lần xác nhận. Khoản thu, chứng từ và AuditLog được lưu trong cùng transaction, không chuyển tiền. Không có API ghi đè/xóa chứng từ, không trả nội dung file hoặc metadata qua API Student. Dữ liệu file không được đọc bởi danh sách học phí và báo cáo.

## 3. Cập nhật cơ sở dữ liệu
Bản trước đã có migration:
- 20261219090000_AddAcademicOrganization
- 20261219091000_AddFeeSettlementReference

Bản này thêm:
- 20261219110000_AddFeeSettlementEvidence

Sao lưu cơ sở dữ liệu và thử trên DB staging. Bảng mới có cột dữ liệu mediumblob, file giới hạn 2 MiB; không cần R2 hoặc volume riêng. Đừng dùng DB chứa thông tin thật khi chạy giao dịch demo.

Từ thư mục backend chứa SchoolProject.sln, cấu hình các biến ConnectionStrings__DefaultConnection, Jwt__Key, Jwt__Issuer, Jwt__Audience như bản trước rồi:
```powershell
dotnet restore
dotnet build
dotnet test
dotnet ef migrations list --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
```
Nếu dùng Seed__AutoMigrate khi triển khai Render, kiểm tra bản sao lưu/migrations trước, chỉ chạy migration theo một phương thức có kiểm soát. Cập nhật backend trước và frontend sau.
Frontend:
```powershell
flutter pub get
flutter analyze
flutter test
flutter run -d chrome --dart-define=API_BASE_URL=https://schoolproject-api.onrender.com
```
Thay URL bằng backend test nếu cần.

## 4. Kịch bản kiểm tra
| Bước | Thao tác | Kết quả bắt buộc |
|---|---|---|
| 1 | Kiểm tra migration mới trong __EFMigrationsHistory | Có AddFeeSettlementEvidence |
| 2 | Tạo lớp test, sinh viên đóng học phí trong đợt thu | Fee Paid/Held |
| 3 | Kết thúc thời gian thu, đủ số sinh viên Paid tối thiểu và Admin xác nhận mở lớp | Fee TransferPending |
| 4 | Học phí > Chờ đối soát > Đối soát | Hiển thị sinh viên, khoản tiền, giao dịch thực tế đã ghi nhận nội bộ, chênh lệch |
| 5 | Nhập số tiền khác học phí | Cảnh báo, nút xác nhận bị vô hiệu; API cũng từ chối |
| 6 | Nhập số tiền đúng và mã chứng từ nhưng chưa tải tệp | Không được xác nhận |
| 7 | Thử tệp rỗng, quá 2 MiB, tệp .exe hoặc giả đuôi PDF | Bị từ chối |
| 8 | Trên dữ liệu demo, chọn tệp PNG/JPG/PDF hợp lệ, nhập mã và xác nhận đã kiểm tra | Lưu file, reference, thời gian, trạng thái Transferred và AuditLog |
| 9 | Tải lại trang và tải chứng từ | Tải đúng file ban đầu |
| 10 | Gửi lại yêu cầu xác nhận đã thành công hoặc xác nhận đồng thời | Không ghi đè, không tạo hai chứng từ |
| 11 | Teacher/Student gọi các API settlement-review/settlement-evidence/confirm-settlement | HTTP 403 với token hợp lệ (hoặc request không hợp lệ bị từ chối) |
| 12 | Khoản có giao dịch thu trùng/chờ hoàn/sai khoản thu | Cảnh báo, không cho xác nhận |
| 13 | Mở khoản đã đối soát ở bản trước | Hiện lịch sử, thông báo chưa có tệp cũ |
| 14 | Báo cáo đối soát > Chọn học kỳ > Xem báo cáo > Kiểm tra một khoản | Mở đúng màn hình giao dịch |
| 15 | So sánh báo cáo trước/sau đối soát | Tiền đã thu không tăng; chỉ thay đổi trạng thái dòng tiền |

## 5. Kiểm tra đã thực hiện và giới hạn
- Biên dịch 6 project backend bằng Roslyn với assembly reference sẵn có: thành công.
- Smoke test offline với .NET/Pomelo: chính sách khớp khoản thu, sai sinh viên/số tiền, thu trùng, chờ hoàn/VOID, tiền mặt/VNPay, file hợp lệ và sai định dạng, phân quyền Admin, khóa một file/Fee, khóa ngoại restrict, SQL migration MySQL, metadata query không đọc blob: đạt.
- Model Dart được chạy độc lập và các file Dart chỉnh sửa đã format/parse thành công. Đã thêm unit test backend và widget/model test Flutter.
- Chưa chạy full dotnet test vì môi trường thiếu NuGet restore; chưa có Flutter SDK đầy đủ để build/test giao diện thực tế. Chưa áp migration lên DB thật và chưa kiểm thử upload/download end-to-end hoặc cổng thanh toán thật.
- Không bổ sung hoàn tiền tự động, sinh phiếu hoàn học phí Student hoặc API ngân hàng. File chỉ xác nhận bằng chứng nội bộ do Admin cung cấp. Các quy tắc thu học phí, mở/hủy lớp và 3 role giữ nguyên.
