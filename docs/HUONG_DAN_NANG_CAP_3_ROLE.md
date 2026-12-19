# Phiên bản hoàn thiện nghiệp vụ – 3 vai trò

**Cập nhật mới:** Xem HUONG_DAN_DOI_SOAT_CHUNG_TU.md. Khi xác nhận đối soát mới phải có tệp chứng từ và migration AddFeeSettlementEvidence. Hướng dẫn confirm-settlement bản dưới đây đã được thay bằng multipart/form-data.
Ngày: 19/12/2026. Cặp BE và FE phải được cập nhật cùng nhau.

## 1. Phạm vi
Giữ nguyên Admin, Teacher và Student. Không thêm Accountant hay tài khoản trưởng khoa. Admin là vai trò quản trị nghiệp vụ của hệ thống; tại phạm vi đồ án, Admin ghi nhận tiền mặt, đối soát và hoàn tiền. Mọi khoản thu/hoàn/đối soát thủ công đều cần chứng từ đã phát sinh thực tế; hệ thống không tự chuyển tiền ngân hàng. Đây là mô hình đơn giản hóa, không thay thế phân công kiểm soát nội bộ của trường.

| Nghiệp vụ | Admin | Teacher | Student |
|---|---|---|---|
| Khoa, bộ môn, ngành, gán giảng viên | Quản lý | Không | Không |
| Duyệt thời gian thu, mở/hủy lớp | Có | Không | Không |
| Đóng học phí trực tuyến | Không trực tiếp thay sinh viên | Không | Khoản của mình |
| Xác nhận thu tiền mặt, đối soát, hoàn tiền | Có, có chứng từ | Không | Không |
| Điểm danh, nhập/chốt điểm | Quản lý theo chức năng sẵn có | Lớp được phân công | Xem của mình |
| Báo cáo, nhật ký thao tác | Có | Không đối với API Admin | Không |

## 2. Các thay đổi
- Khi lớp được xác nhận sau thời hạn thu và đủ sĩ số đã thanh toán tối thiểu, Fee đã thu chuyển từ Held sang TransferPending; không tự ghi nhận chuyển tiền.
- Admin > Quản lý học phí > lọc Chờ đối soát > Chi tiết > Xác nhận đối soát khoản thu. Nhập mã chứng từ và số tiền đúng. API khóa lớp rồi khóa Fee, kiểm tra đăng ký chính thức và chứng từ thu hợp lệ, lưu TransferredAt, SettlementReference và AuditLog. Trạng thái Transferred được diễn giải là đã đối soát nội bộ theo chứng từ, không tự xác minh số dư ngân hàng.
- Nếu lớp bị hủy, khoản đã thanh toán chuyển chờ hoàn tiền. Chỉ xác nhận hoàn sau khi hoàn thực tế; giữ lịch sử thanh toán và đối soát.
- Admin > Nghiệp vụ bổ sung > Đối soát tài chính: bao gồm cả giao dịch cổng thanh toán và phiếu thu tiền mặt. Cảnh báo giao dịch thu trùng, sai số tiền, VOID, thiếu phiếu thu.
- Admin > Quản lý > Khoa và bộ môn: thêm, sửa, xóa danh mục chưa có liên kết; gán ngành vào khoa và giảng viên vào bộ môn. Dữ liệu cũ được giữ nguyên, trường liên kết mới cho phép null.
- Admin > Quản lý > Nhật ký thao tác: tra cứu theo nội dung và mã người dùng, phân trang 25 bản ghi. Chỉ đọc. Các sự kiện hệ thống không có user đăng nhập vẫn được ghi log ứng dụng theo cơ chế hiện tại.
- Tổng quan và báo cáo học phí dùng chung định nghĩa khoản phải thu hợp lệ, loại các khoản đã hủy/chờ hoàn/đã hoàn. Số tiền chưa thu = tổng phải thu hợp lệ - đã thu hợp lệ. Tiền hoàn được báo cáo theo giao dịch, có thể bao gồm thu trùng. Đừng cộng lại chỉ tiêu con 'quá hạn' với 'chưa thu'. Báo cáo toàn trường/học kỳ có thêm tiền chờ đối soát và hoàn tiền. Excel/A4 lấy đúng các dòng trên giao diện.
- Tăng cường transaction và khóa hàng cho duyệt thời gian thu, xác nhận lớp, hủy lớp, xếp sinh viên; tác vụ nền khóa từng lớp, API GET chỉ tính trạng thái hiển thị, không ghi đè dữ liệu. Dashboard đếm theo trạng thái tại SQL, nhật ký phân trang server.
- Thêm kiểm thử chính sách học phí và sửa widget test Flutter mặc định.

## 3. Cập nhật cơ sở dữ liệu
Sao lưu DB hiện tại, thử trên DB riêng trước. Không xóa dữ liệu, không chạy rollback tùy tiện.
Hai migration mới:
- 20261219090000_AddAcademicOrganization: Faculties, Departments, Majors.FacultyId, Teachers.DepartmentId, chỉ mục và khóa ngoại restrict.
- 20261219091000_AddFeeSettlementReference: Fees.SettlementReference nullable, varchar(80).

Cấu hình connection string và JWT theo .env.example. Từ thư mục backend (chứa SchoolProject.sln), sau khi cài .NET 8 SDK và dotnet-ef tương thích EF Core 8:
```powershell
dotnet restore
dotnet build
dotnet test
dotnet ef migrations list --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet ef migrations script --idempotent --project SchoolProject.Repositories --startup-project SchoolProject.Web -o migrate_review.sql
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet run --project SchoolProject.Web
```
Nếu dự án Render đang bật Seed__AutoMigrate, kiểm tra migration và sao lưu trước thao tác deploy. Chỉ chạy migration bằng một phương thức có kiểm soát. Nếu DB chưa quản lý bằng EF thì không áp migration mù; rà soát schema, lịch sử migration trước.

Frontend (thư mục chứa pubspec.yaml):
```powershell
flutter pub get
flutter analyze
flutter test
flutter run -d chrome --dart-define=API_BASE_URL=https://schoolproject-api.onrender.com
flutter build web --release --dart-define=API_BASE_URL=https://schoolproject-api.onrender.com
```
Thay URL bằng backend thử nghiệm của bạn khi chạy staging. Deploy backend đã migrate trước rồi mới deploy FE.

## 4. Kịch bản demo/kiểm thử
| STT | Thực hiện | Mong đợi |
|---|---|---|
| 1 | Đăng nhập Admin, Teacher, Student | 3 role truy cập đúng trang; không Accountant |
| 2 | Teacher/Student gọi GET /api/admin/organization, /api/admin/audit-logs hoặc POST /api/admin/fees/{id}/confirm-settlement | HTTP 403 với token hợp lệ |
| 3 | Admin thêm khoa CNTT, thêm bộ môn Công nghệ phần mềm; gán ngành và GV | Danh mục và liên kết tồn tại sau tải lại; không xóa khoa có liên kết |
| 4 | SV đăng ký trùng môn, quá tín chỉ, trùng lịch, thiếu tiên quyết | Bị từ chối; không tạo học phí trùng |
| 5 | Admin duyệt thời gian thu khi đủ sĩ số đăng ký | Học phí có cửa sổ thu 7 ngày |
| 6 | Trong kỳ thu, Admin xác nhận tiền mặt bằng số tiền đúng trên DB thử | Paid/Held; có phiếu thu và AuditLog; thao tác lặp hoặc số tiền sai bị từ chối |
| 7 | Trước khi lớp xác nhận, gọi confirm-settlement | Bị từ chối |
| 8 | Kết thúc thời hạn thu, đủ SV Paid; Admin xác nhận lớp | Paid -> TransferPending; đăng ký đã thu Approved, chưa thu PaymentExpired và khoản phí hủy |
| 9 | Sau xác nhận, lọc Chờ đối soát, nhập chứng từ/số tiền hợp lệ | Transferred, lưu ngày và mã chứng từ; nhấn lặp bị từ chối |
| 10 | Hủy lớp trước khi dạy đã có khoản thu; xác nhận hoàn thực tế trên dữ liệu demo | RefundPending -> Refunded, có nhật ký; không thu lại sai |
| 11 | Callback gateway sandbox thành công, replay, callback đến quá hạn | Không nhân đôi thanh toán; giao dịch thừa/đến muộn cần hoàn |
| 12 | Thử song song hủy/xác nhận lớp, callback, thu tiền | Chỉ trạng thái nghiệp vụ hợp lệ được lưu; kiểm tra DB và audit |
| 13 | So sánh tổng quan và báo cáo toàn trường với cùng dữ liệu; xuất Excel và in | Tổng phải thu, đã thu, còn thu, hoàn tiền trùng định nghĩa và hiển thị |
| 14 | Teacher khác lớp gọi API điểm; SV khác gọi phí/GPA | Không sửa/xem dữ liệu ngoài quyền |
| 15 | Nhập điểm/chốt chưa đủ và đủ điểm | GPA chỉ tính khi đủ điểm chốt, đúng tín chỉ |
| 16 | Health endpoints, DB mới và DB staging khôi phục | Migration chạy đúng; hệ thống sẵn sàng |

## 5. Giới hạn và kết quả kiểm tra
- Trong môi trường chỉnh sửa: tất cả 6 project source backend đã được biên dịch bằng Roslyn/.NET SDK với assembly tham chiếu có sẵn; kiểm tra offline policy 3 role, Admin-only, ghi nhận/hoàn/đối soát, mô hình EF, sinh SQL migration bằng Pomelo, câu truy vấn phân trang/aggregate; model Dart chạy kiểm tra độc lập thành công.
- Full dotnet test chưa chạy do thiếu file assets NuGet (phải restore). Flutter SDK đầy đủ không có tại môi trường chỉnh sửa; các file Dart được format/parse, chưa kiểm thử Flutter web thật. Chưa áp migration vào MySQL/TiDB hay chạy giao dịch thực tế.
- Quy tắc 7 ngày và sĩ số tối thiểu đã thanh toán được giữ nguyên. Thanh toán quá hạn/không hợp lệ được xử lý hoàn; không tự áp phạt mới. Khi số đã thu không đạt tối thiểu, Admin không xác nhận mở lớp theo quy tắc hiện tại.
- Phiên bản này không cho đăng ký lại cùng môn, cùng học kỳ nếu Fee đã được thu/hoàn (do khóa duy nhất bảo toàn chứng từ). Muốn cho phép cần mô hình lượt thu/đăng ký riêng; không ghi đè lịch sử tài chính.
- Với giao dịch VOID sau đối soát, hệ thống hiển thị cảnh báo cần xử lý, chưa có quy trình tự động sửa sổ cái.
- Cơ cấu Khoa/Bộ môn chỉ là danh mục và liên kết tổ chức. Chương trình đào tạo vẫn theo phiên bản và tiên quyết; chưa thêm môn tương đương/song hành/thay thế. Không bổ sung role hoặc hệ thống kế toán độc lập.
- Tối ưu dashboard và nhật ký; chưa chuyển toàn bộ báo cáo và danh sách học phí sang phân trang server.
