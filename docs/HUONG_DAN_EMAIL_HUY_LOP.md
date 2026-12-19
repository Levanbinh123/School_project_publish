# Thông báo email khi hủy lớp học phần và xác nhận hoàn tiền

Bản nâng cấp dựa trên BE/FE School Xét trình độ hàng loạt. Giữ nguyên 3 role Admin, Teacher, Student; không thêm kế toán.

## 1. Áp dụng mã nguồn

1. Sao lưu database và mã nguồn hiện tại. Đối chiếu thay đổi với các sửa đổi riêng của bạn trước khi ghi đè.
2. Giải nén 2 ZIP vào thư mục riêng, chép file vào BE/FE hiện tại, giữ .git và cấu hình môi trường cá nhân. Không chép đè bí mật, không xóa dữ liệu.
3. Từ thư mục BE chứa SchoolProject.sln, chạy:

    dotnet restore SchoolProject.sln
    dotnet build SchoolProject.sln
    dotnet test SchoolProject.Tests/SchoolProject.Tests.csproj
    dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web

Migration mới: 20261219220000_AddSchoolEmailNotifications. Thêm bảng SchoolEmailNotifications và 4 cột nullable lưu lý do, thời gian UTC, ID và tên Admin hủy lớp. Không yêu cầu xóa dữ liệu. Nếu Render tự migration, xác minh đã áp dụng trên đúng database. Nếu EF báo thiếu JWT/DB, giữ cấu hình môi trường/user-secrets đang dùng.

4. Từ thư mục FE:

    flutter pub get
    flutter analyze
    flutter test
    flutter build web --release

5. Commit/push BE và FE; deploy BE trước rồi FE. FE yêu cầu API mới khi hủy lớp.

## 2. Cấu hình gửi email thật trên Render

BE dùng Resend qua HTTPS (không cần SMTP). Render công bố chặn SMTP outbound trên free web services. API dùng API key và địa chỉ From được phép gửi. Không cần cài thêm NuGet package.

- Tạo tài khoản tại https://resend.com/ và tạo API key có quyền gửi.
- Xác thực domain gửi. Dùng địa chỉ From thuộc domain đã xác thực. Nếu dùng sender thử nghiệm của Resend, tuân thủ hạn chế về người nhận thử nghiệm của tài khoản.
- Render Dashboard → **dịch vụ Web API của BE** → Environment → Add Environment Variable:

| Key | Value |
|---|---|
| SchoolEmail__ApiKey | API key thật từ Resend (giữ bí mật) |
| SchoolEmail__From | Ví dụ: Phòng đào tạo <daotao@domain-da-xac-thuc-cua-ban> |

Lưu thay đổi và redeploy BE. Không thêm API key vào Flutter hoặc Git. Chưa có API key/domain: để trống cả hai, hủy lớp vẫn lưu và tạo hàng đợi email, chưa gửi thật. Local có thể dùng biến môi trường PowerShell hoặc user-secrets. Docker Compose có biến tùy chọn tương ứng trong .env.

Tham khảo:
- https://render.com/changelog/free-web-services-will-no-longer-allow-outbound-traffic-to-smtp-ports
- https://resend.com/docs/api-reference/emails/send-email
- https://resend.com/blog/engineering-idempotency-keys
- https://resend.com/features/email-api

Render free có thể ngủ khi không hoạt động; hàng đợi tiếp tục khi backend chạy. Không cam kết nhận email ngay lập tức. Sent chỉ xác nhận API nhà cung cấp tiếp nhận, chưa xác nhận thư vào inbox; chưa có webhook delivery/bounce.

## 3. Demo trực tiếp FE

Dùng database demo; sử dụng địa chỉ email thực do bạn kiểm soát nếu gửi ra ngoài. Không gửi thông báo thử cho người thật chưa đồng ý.

### A. Hủy lớp chưa bắt đầu

1. Admin → Quản lý đào tạo → Lớp học phần (hoặc Lớp/phòng học → Lớp học phần).
2. Chọn lớp trước giai đoạn giảng dạy; ví dụ C# 3 tín chỉ, 300.000 VNĐ/tín chỉ, 2 sinh viên đăng ký và 1 giảng viên.
3. Sinh viên A đã đóng 900.000 VNĐ, sinh viên B chưa đóng. Nếu chưa tạo được trạng thái này vì ngày đăng ký/thanh toán, test lớp chưa phát sinh học phí trước.
4. Chọn **Hủy lớp**. Dialog hiển thị 2 sinh viên, 1 khoản học phí dự kiến hoàn 900.000 VNĐ, email cho 2 sinh viên và 1 giảng viên. Tổng theo nghĩa vụ học phí còn phải hoàn, không gồm giao dịch nộp trùng (xử lý riêng).
5. Thử bỏ trống hoặc nhập lý do ít hơn 5 ký tự: bị từ chối. Nhập **Không đủ số lượng sinh viên tối thiểu để mở lớp**, rồi xác nhận.
6. Lớp Đã hủy, đăng ký còn hoạt động được giải phóng, B hết nghĩa vụ thanh toán; học phí A chờ hoàn. Chưa thực hiện chuyển tiền.
7. Màn hình Thông báo hủy lớp tự mở. Có thể mở lại từ menu của lớp đã hủy. Xem lý do, Admin, thời gian và từng email.
8. Khi BE chạy và đã cấu hình hợp lệ, nhấn Làm mới sau khoảng 10–30 giây (lớp lớn có thể lâu hơn). Kiểm tra hộp thư thử nghiệm.
9. Thử hủy lần hai hoặc 2 cửa sổ Admin đồng thời: chỉ một yêu cầu hủy được chấp nhận. Nếu số sinh viên, số khoản hoặc tổng học phí thay đổi sau preview, hệ thống yêu cầu xem lại.
10. Lớp đang giảng dạy/đã hoàn thành hoặc học kỳ đã hoàn thành không được hủy theo quy trình này. Chỉ tạo thông báo cho đăng ký còn hiệu lực Registered/Approved và giảng viên phụ trách, không gửi đến sinh viên đã rút hoặc hết hạn đăng ký trước đó.

### B. Hoàn tiền

1. Admin → Nghiệp vụ → Hoàn tiền học phí → chọn khoản chờ hoàn của A.
2. Sau khi thực hiện/kiểm tra việc hoàn tiền bên ngoài hệ thống, nhập mã chứng từ thực tế và xác nhận. Dữ liệu demo: DEMO-PC-A-001, 900.000 VNĐ (chỉ dùng môi trường thử nghiệm).
3. Kiểm tra lịch sử hoàn tiền, nhấn biểu tượng phong bì ở màn hình Hoàn tiền học phí để xem Email xác nhận hoàn tiền.
4. Email gửi riêng cho A có môn, mã học phí, tiền, phương thức, mã chứng từ, thời điểm ghi nhận. Hệ thống không tự chuyển tiền.

### C. Lỗi email

- Không cấu hình: Chờ gửi; giao dịch hủy/hoàn đã lưu.
- Thiếu địa chỉ hợp lệ: Thiếu email; cập nhật account người nhận rồi Gửi lại.
- Provider từ chối rõ ràng: Gửi thất bại; sửa cấu hình/địa chỉ/giới hạn rồi Gửi lại.
- Timeout hoặc kết quả mơ hồ: Cần kiểm tra. Kiểm tra dashboard của provider; không tự gửi lại mù để tránh trùng. Chưa có quy trình tự xử lý Unknown hay webhook delivery.
- Provider nhận thành công: Đã tiếp nhận gửi, có mã email của nhà cung cấp; không gửi lại.
- Địa chỉ email được lấy từ tài khoản người nhận, kiểm tra còn khớp trước khi gửi. Admin không nhập địa chỉ tùy ý trong yêu cầu gửi lại.

## 4. Kỹ thuật và giới hạn

- Outbox được thêm cùng transaction với việc hủy lớp/ghi nhận hoàn tiền; gửi nền sau commit.
- Unique EventKey chống tạo trùng theo lớp + người nhận hoặc phương thức + giao dịch hoàn tiền.
- Worker claim Pending → Sending bằng cập nhật có điều kiện, dùng Idempotency-Key và gửi thư riêng. Timeout/kết quả không rõ → Unknown, không tự gửi lại.
- Admin-only API: GET /api/admin/class/session/{id}/cancel-preview; POST /api/admin/class/session/{id}/cancel (reason, expectedStudents, expectedRefundCount, expectedRefundAmount); GET /api/admin/school-email; POST /api/admin/school-email/{id}/retry.
- Lớp đã hủy trước đây không được tự gửi thông báo hồi tố.
- Khi reset database demo: dừng BE/worker trước, sao lưu, xóa SchoolEmailNotifications cùng các bảng nghiệp vụ nếu thật sự muốn reset toàn bộ demo. Không xóa logs thật. Không giữ hàng đợi cũ nếu tái tạo demo có cùng ID.
- Test mới: SchoolProject.Tests/SchoolEmailTests.cs (chính sách hoàn tiền, email hợp lệ, HTTP contract với giả lập handler).
- Kiểm tra tĩnh trên mã nguồn và ZIP; chưa chạy build .NET/Flutter, test runtime, migration trên MySQL thật hoặc gửi email thật do môi trường làm việc thiếu SDK và tài khoản email. Cần chạy bước 1 trước deploy.

## 5. File sửa

BE: ClassSession.cs, SchoolEmailNotification.cs, ClassCancellationViewModels.cs, ClassService.cs/IClassService.cs, SchoolEmailQueue.cs, ApplicationDbContext.cs, migration/snapshot, ClassController.cs, RefundController.cs, SchoolEmailController.cs, SchoolEmailDelivery.cs, Program.cs, appsettings.json, .env.example, docker-compose.yml, SchoolEmailTests.cs, workflow chặn secret.

FE: school_api.dart, classes_screen.dart, school_email_screen.dart, refunds_screen.dart.

Vẫn duy trì 3 role: chỉ Admin hủy lớp, ghi nhận hoàn và xem trạng thái gửi; sinh viên/giảng viên nhận email liên quan bản thân.
