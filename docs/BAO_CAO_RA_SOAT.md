# Báo cáo rà soát & tối ưu SchoolProject cho hệ thống thực tế

Phạm vi: toàn bộ mã nguồn trong `SchoolProject.zip` (≈21.300 dòng C# không tính migration, 6 project, ASP.NET Core 8 + MySQL,
JWT/Identity, SePay + VNPay, Cloudflare R2). Ký hiệu: ✅ đã sửa trong bản vá này · ⏳ chưa làm (xem mục 8).

## 1. Kết luận

Kiến trúc tách tầng hợp lý và nghiệp vụ tín chỉ khá đầy đủ (đăng ký, học phí, thanh toán, điểm danh, điểm, bảo lưu, báo cáo).
Tuy nhiên bản gốc **chưa dùng được cho hệ thống thật** vì bốn nhóm vấn đề:

1. **Bảo mật** — khoá bí mật nằm trong git; hai controller quản trị không có phân quyền; tài khoản Admin mặc định ghi cứng; đăng nhập không chống dò mật khẩu.
2. **Toàn vẹn tiền và sĩ số** — đăng ký đồng thời có thể vượt sĩ số; IPN thanh toán có thể "nuốt" tiền đã thu; hủy lớp để lại học phí/đăng ký mồ côi.
3. **Hiệu năng khi tải cao** — nhiều chỗ nạp cả bảng vào bộ nhớ rồi mới lọc; dò phiên bản MySQL ở mỗi request; tác vụ nền nạp toàn bộ đăng ký mỗi phút.
4. **Vận hành** — không kiểm tra cấu hình lúc khởi động, không log/health check, CORS chỉ cho localhost, không có Docker/CI, DB mới không tự tạo schema.

## 2. Đọc trước: giới hạn của bản vá

* Môi trường làm việc **không có .NET SDK và không có mạng**, nên bản vá **chưa được build và chưa chạy thử**. Những gì đã làm: đọc kỹ
  các luồng liên quan, đối chiếu tên kiểu/thuộc tính với model, kiểm tra cân bằng ngoặc của 100% file C# đã sửa. Hãy chạy
  `dotnet build` và các kịch bản ở mục 7 trước khi dùng. Nếu build báo lỗi, gửi nguyên văn lỗi để sửa tiếp.
* Khoá hàng dùng `SELECT … FOR UPDATE` của MySQL/InnoDB, giả định các bảng tên `ClassSessions`, `Students`, `Fees` (theo model snapshot).
* Luồng thanh toán được rà và sửa là **SePay**. `VnPayService` chưa được rà/sửa; nếu còn dùng VNPay, áp dụng cùng nguyên tắc ở mục 4 (#10–#12).
* Các mục cần đổi schema **không** đưa vào bản vá (xem `docs/EF_MIGRATIONS_TODO.md`).

## 3. Việc BẮT BUỘC làm ngay (ngoài mã nguồn)

1. **Xoay (rotate) mọi khoá đã từng nằm trong `appsettings.json`**: mật khẩu DB, `Jwt:Key`, VNPay `HashSecret`, SePay `SecretKey` và
   `IpnSecretKey`, Cloudflare R2 `AccessKeyId`/`SecretAccessKey`. File này có mặt trong **cả 3 commit** và repo có remote GitHub,
   nên phải coi các khoá đó đã lộ. Bản vá chỉ bỏ chúng khỏi file hiện tại; **lịch sử git vẫn còn**.
2. Xoá file khỏi lịch sử git rồi đẩy lại (làm **sau** khi đã xoay khoá):
   ```bash
   pip install git-filter-repo
   git filter-repo --invert-paths --path SchoolProject.Web/appsettings.json
   # commit lại appsettings.json bản sạch trong bản vá, rồi: git push --force-with-lease (mọi người clone lại)
   ```
3. Gỡ `bin/` và `obj/` đã bị commit (391 file, dù `.gitignore` đã có): `git rm -r --cached SchoolProject.*/bin SchoolProject.*/obj`.
4. **Đổi mật khẩu tài khoản `admin@gmail.com`** nếu đã tồn tại trên database thật: `DbInitializer` cũ luôn tạo tài khoản này với mật khẩu
   `Admin@123` ghi cứng trong mã nguồn. Bản vá không đụng vào tài khoản đã có trong DB. Dùng `POST api/auth/change-password`
   (mới) hoặc xoá tài khoản.
5. Đặt cấu hình bằng biến môi trường / user-secrets (xem `README.md`) và khai báo `Cors__AllowedOrigins__0`, `ReverseProxy__Enabled`.
6. Chạy SQL sửa dữ liệu cũ: `UPDATE Students SET Status = 1 WHERE Status = 0 AND IsDeleted = 0;` (xem `docs/EF_MIGRATIONS_TODO.md` mục 0).
7. Bật *GitHub secret scanning + push protection*; CI (`.github/workflows/ci.yml`) đã có bước chặn commit khoá vào appsettings.

## 4. Phát hiện chi tiết

| # | Mức | Vấn đề (bằng chứng) | Trạng thái |
|---|---|---|---|
| 1 | Nghiêm trọng | Bí mật trong git: `SchoolProject.Web/appsettings.json` được track ở 3/3 commit (DB, JWT, VNPay, SePay, R2) | ✅ gỡ khỏi file · ⏳ xoay khoá + xoá lịch sử (mục 3) |
| 2 | Nghiêm trọng | `StudentsController`: `//[Authorize(Roles = "Admin")]` bị comment ⇒ ai cũng tạo/sửa/xoá sinh viên (kèm tạo tài khoản). `StudyPeriodController`: không có `[Authorize]` | ✅ bật lại + thêm `[Authorize]` + *fallback policy* yêu cầu đăng nhập mặc định |
| 3 | Nghiêm trọng | `DbInitializer` tạo `admin@gmail.com` / `Admin@123` ghi cứng | ✅ lấy từ cấu hình `Seed:*`, chỉ tạo khi chưa có Admin |
| 4 | Cao | Đăng nhập: `lockoutOnFailure:false`, không giới hạn tần suất ⇒ dò mật khẩu thoải mái | ✅ khoá 15 phút sau 5 lần sai; 10 lần/phút/IP |
| 5 | Cao | Sinh viên bị xoá mềm vẫn đăng nhập và gọi API | ✅ chặn đăng nhập + khoá tài khoản khi xoá |
| 6 | Cao | **Vượt sĩ số**: `RegisterClassSession` đếm rồi mới thêm, không khoá ⇒ nhiều người cùng vào chỗ cuối đều thành công; vượt giới hạn tín chỉ khi bấm đúp | ✅ `SELECT … FOR UPDATE` theo lớp và theo sinh viên trong transaction |
| 7 | Cao | **IPN SePay nuốt tiền**: tiền đã thu nhưng học phí đã `Paid`/`Cancelled`/đổi số tiền ⇒ trả lỗi, không ghi gì; cổng thanh toán có thể gửi lại nhiều lần | ✅ luôn ghi nhận giao dịch; không áp dụng được ⇒ `RefundPending` + HTTP 200 + log lỗi |
| 8 | Cao | IPN `TRANSACTION_VOID` sau khi đã `Paid` bị bỏ qua ⇒ học phí vẫn "đã đóng" dù tiền đã bị huỷ | ✅ hoàn tác học phí nếu tiền còn `Held`; ngược lại log để đối soát thủ công |
| 9 | Cao | Hai yêu cầu "Thanh toán" đồng thời tạo hai hoá đơn `Pending`; hoá đơn cũ bị đánh `Expired` vẫn bị từ chối nếu đã được trả | ✅ khoá hàng `Fee`; IPN chấp nhận `Expired` |
| 10 | Cao | Hủy lớp: học phí chưa đóng **không** chuyển `Cancelled` (báo cáo và IPN đều kiểm tra trạng thái này nhưng không nơi nào gán); `Enroll` vẫn `Registered/Approved` ⇒ sinh viên kẹt tín chỉ, không đăng ký được lớp khác của môn | ✅ hủy học phí chưa đóng, giải phóng đăng ký, ghi audit |
| 11 | Trung bình | Hết hạn thanh toán: sinh viên bị gỡ khỏi lớp nhưng học phí vẫn `Unpaid` (nợ ảo; IPN muộn bị áp vào đăng ký đã hết hạn) | ✅ chuyển `Cancelled`; đăng ký lại sẽ kích hoạt lại học phí |
| 12 | Trung bình | `FeeService.UpdateFee` cho đặt trạng thái là chuỗi bất kỳ; `DeleteFee` xoá được học phí đã thu | ✅ validate, chặn sửa/xoá khoản có giao dịch cổng thanh toán, ghi audit |
| 13 | Trung bình | Sinh viên đình chỉ/bảo lưu/thôi học/đã xoá vẫn đăng ký được; `Students.Status` dữ liệu cũ = 0 (migration default 0, enum bắt đầu từ 1) | ✅ chặn các trạng thái xấu tường minh · ⏳ SQL sửa dữ liệu (mục 3.6) |
| 14 | Trung bình | `DbInitializer` chỉ `Migrate()` khi đã có migration áp dụng ⇒ DB mới/trống không tạo schema, app lỗi lúc seed | ✅ `Migrate()` đúng cho DB mới/EF-managed; vẫn né DB cũ tạo tay |
| 15 | Trung bình | `AddStudent`: truy cập `major.StudyDurationYears` trước khi kiểm tra `major == null` ⇒ NullReference | ✅ đổi thứ tự |
| 16 | Trung bình | `GenericRepository.Dispose()` dispose `DbContext` dùng chung của cả request | ✅ không dispose nữa |
| 17 | Trung bình | `AuditLog` có model nhưng **không bao giờ được ghi** | ✅ `AuditService` (học phí, hủy/xác nhận lớp, xoá sinh viên) · ⏳ sự kiện hệ thống (cần `UserId` nullable) |
| 18 | Hiệu năng | `ServerVersion.AutoDetect` nằm trong lambda `AddDbContext` ⇒ mở kết nối + `SELECT VERSION()` **mỗi request** | ✅ xác định một lần / đặt `Database:ServerVersion` |
| 19 | Hiệu năng | `GetAll()` nạp **cả bảng** rồi lọc trong bộ nhớ (khoảng 88 lời gọi `GetAll()` không điều kiện). Nặng nhất: `FeeService.GetMyFees` nạp toàn bộ `Students` và `Fees` cho mỗi lần sinh viên mở màn hình học phí | ✅ `FeeService`, `ClassService`, `StudentService` · ⏳ các chỗ còn lại |
| 20 | Hiệu năng | `GetAvailableClassSessions` nạp mọi lớp của học kỳ kèm toàn bộ `Enrolls` (lúc mở đăng ký, hàng nghìn sinh viên cùng gọi) | ✅ lọc trên DB + một truy vấn `GROUP BY` đếm sĩ số |
| 21 | Hiệu năng | Tác vụ nền mỗi phút `Include(Enrolls)` cho mọi lớp đang hoạt động | ✅ một truy vấn `GROUP BY` |
| 22 | Hiệu năng | 140 lời gọi `ToList()/ToArray()` đồng bộ vs 3 `ToListAsync`; không phân trang (`GetAllFees`…) | ⏳ |
| 23 | Vận hành | CORS chỉ cho `localhost` ⇒ không dùng được với tên miền thật | ✅ danh sách origin từ cấu hình |
| 24 | Vận hành | Không kiểm tra cấu hình lúc khởi động (`jwtSettings["Key"]!`); thiếu khoá ⇒ lỗi khó hiểu | ✅ fail-fast, thông báo rõ khoá nào thiếu |
| 25 | Vận hành | `UseExceptionHandler("/Home/Error")` nhưng `HomeController` rỗng ⇒ 500 trống, không log; 331 `throw new Exception`, 100 `catch (Exception)` trả `ex.Message` cho client; chỉ 4 tham chiếu `ILogger` trong toàn bộ mã | ✅ `GlobalExceptionHandler` (ProblemDetails + log) · ⏳ lỗi nghiệp vụ có kiểu riêng |
| 26 | Vận hành | `Jwt:ExpireMinutes = 60` bị bỏ qua (mã ghi cứng 8 giờ); không đổi/quên mật khẩu; đăng xuất không có tác dụng với JWT; `EmailSender` là hàm rỗng | ✅ đọc từ cấu hình (mặc định 480) + `POST api/auth/change-password` · ⏳ refresh token, quên mật khẩu |
| 27 | Vận hành | Không có health check, Docker, CI, README; `launchSettings.json` sai cú pháp; `appsettings.json` lẫn khối `profiles` | ✅ `/health/live`, `/health/ready`, Dockerfile, compose, CI, README, sửa JSON |
| 28 | Dữ liệu | Không có token đồng thời (0 chỗ); tiền tệ `decimal(65,30)`; `DateTime.Now` (46) lẫn `UtcNow` (3); trạng thái là chuỗi viết tay; không có chỉ mục cho các cột lọc nhiều | ⏳ `docs/EF_MIGRATIONS_TODO.md` |

## 5. Thay đổi theo file

| File | Thay đổi |
|---|---|
| `Repositories/IGenericRepository`, `GenericRepository` | Thêm `ExistsAsync`, `CountAsync`, `Query()`; sửa `Dispose` |
| `Repositories/IUnitOfWork`, `UnitOfWork` | Thêm `LockClassSessionAsync`, `LockStudentAsync`, `LockFeeAsync` |
| `Servies/RegistrationService` | Khoá lớp → sinh viên; chặn trạng thái sinh viên; đếm sĩ số trên DB; nạp `ClassSession` có theo dõi; kích hoạt lại học phí `Cancelled`; tối ưu danh sách lớp mở |
| `Servies/SePayService` (+ `SePayController`) | Tạo thanh toán trong transaction có khoá `Fee`; viết lại xử lý IPN (ghi nhận mọi khoản đã thu, `RefundPending`, VOID, idempotent, log); không trả `ex.Message` |
| `Servies/ClassService` | Hủy lớp: hủy học phí chưa đóng + giải phóng đăng ký; xác nhận lớp: hủy học phí của sinh viên hết hạn; lọc DB thay vì nạp cả bảng; audit |
| `Servies/FeeService` | Lọc DB; validate trạng thái; chặn sửa/xoá khoản đã có giao dịch; audit |
| `Servies/StudentService` | Sửa NullReference; khoá tài khoản khi xoá; audit |
| `Servies/AuthService`, `IAuthService`, `AuthController`, `ViewModels/ChangePasswordViewModel` | Khoá tài khoản khi sai mật khẩu; thời hạn token theo cấu hình; `jti`; chặn tài khoản sinh viên đã xoá; đổi mật khẩu; rate limit đăng nhập |
| `Servies/AuditService` | Mới: ghi `AuditLogs` cùng transaction với nghiệp vụ |
| `Servies/ClassSessionBackgroundService` | Đếm sĩ số bằng `GROUP BY` |
| `Utilities/DbInitializer`, `SeedSettings` | Migrate đúng; Admin ban đầu lấy từ cấu hình |
| `Web/Program.cs`, `Infrastructure/*` | Fail-fast cấu hình; CORS cấu hình được; fallback authorization; rate limiter; Identity lockout; xử lý lỗi tập trung; health check; reverse proxy; nén phản hồi; `ServerVersion` một lần; bỏ đăng ký trùng `IVnPayService` |
| `StudentsController`, `StudyPeriodController` | Bổ sung phân quyền |
| `appsettings.json`, `appsettings.Example.json`, `.gitignore`, `launchSettings.json`, `*.csproj` | Bỏ bí mật, mẫu cấu hình, `UserSecretsId`, sửa JSON |
| `Dockerfile`, `docker-compose.yml`, `.env.example`, `.dockerignore`, `.github/workflows/ci.yml`, `README.md`, `docs/*` | Mới |

## 6. Thay đổi hành vi cần biết (có thể ảnh hưởng ứng dụng Flutter)

* Ứng dụng **không khởi động** nếu thiếu `ConnectionStrings:DefaultConnection`, `Jwt:Key` (≥ 32 ký tự), `Jwt:Issuer`, `Jwt:Audience`.
* Endpoint nào không khai báo phân quyền nay **yêu cầu đăng nhập** mặc định. `api/admin/students` yêu cầu role Admin; ghi `study-periods` yêu cầu Admin (đọc: chỉ cần đăng nhập). Client quản trị phải gửi JWT.
* Production phải khai báo `Cors__AllowedOrigins__0…`; không khai báo ⇒ trình duyệt bị chặn (an toàn mặc định).
* Đăng nhập sai 5 lần ⇒ khoá 15 phút; quá 10 lần/phút/IP ⇒ HTTP 429.
* Token sống theo `Jwt:ExpireMinutes` (mặc định 480 phút = 8 giờ, giữ như hành vi cũ). Chưa có refresh token.
* Admin ban đầu không còn tự có: đặt `Seed:AdminEmail`/`Seed:AdminPassword` (chỉ tạo khi chưa có Admin nào).
* Học phí: Admin chỉ đặt được `Unpaid`, `Paid`, `Overdue`, `Cancelled`; không đổi trạng thái khoản đã thu qua cổng thanh toán; không xoá khoản đã có giao dịch.
* Sinh viên đình chỉ / bảo lưu / thôi học / tốt nghiệp / đã xoá không đăng ký học phần được.
* IPN SePay không áp dụng được vào học phí nay trả HTTP 200 (đã ghi nhận) và để `SePayPayments.Status = 'RefundPending'`; **cần quy trình hoàn tiền cho các dòng này** (mục 8).
* Email trở thành duy nhất ở mức Identity (`RequireUniqueEmail`).

## 7. Kiểm thử đề xuất (chạy trước khi dùng thật)

1. **Khởi động**: bỏ `Jwt__Key` ⇒ app dừng và nêu rõ khoá thiếu. DB trống + `Seed__AutoMigrate=true` ⇒ tự tạo schema, tạo Admin từ cấu hình.
2. **Phân quyền**: gọi `GET/POST api/admin/students` không token ⇒ 401; token Student ⇒ 403; token Admin ⇒ 200.
3. **Đăng nhập**: sai mật khẩu 5 lần ⇒ bị khoá; gửi > 10 request/phút ⇒ 429; tài khoản sinh viên đã xoá ⇒ không đăng nhập được.
4. **Sĩ số đồng thời**: lớp `MaxStudents = 1`, 20 sinh viên cùng `POST api/student/registration` (k6 hoặc `xargs -P20`) ⇒ đúng 1 thành công, `EnrolledCount = 1`.
5. **Bấm đúp**: một sinh viên gọi đăng ký hai lần song song ⇒ không tạo hai `Enroll`/hai `Fee`.
6. **Thanh toán**: `POST api/payment/sepay/create/{feeId}` hai lần song song ⇒ cùng một hoá đơn `Pending`.
7. **IPN trùng**: gửi cùng IPN `ORDER_PAID` hai lần ⇒ lần hai trả "đã xác nhận trước đó", học phí chỉ `Paid` một lần.
   ```bash
   curl -X POST https://<host>/api/payment/sepay/ipn -H "X-Secret-Key: $SEPAY_IPN_SECRET" -H "Content-Type: application/json" \
     -d '{"notification_type":"ORDER_PAID","order":{"order_id":"O1","order_invoice_number":"<invoice>","order_status":"CAPTURED","order_currency":"VND","order_amount":"<so_tien>"},"transaction":{"transaction_id":"T1","transaction_status":"APPROVED","transaction_amount":"<so_tien>","payment_method":"BANK_TRANSFER"}}'
   ```
8. **IPN không áp dụng được**: tạo hoá đơn, đặt học phí `Paid` (hoặc huỷ lớp), rồi gửi IPN ⇒ HTTP 200, `SePayPayments.Status = RefundPending`, có log mức Error.
9. **VOID**: sau IPN thành công gửi `TRANSACTION_VOID` ⇒ học phí về `Unpaid`, `FundsStatus = NotReceived`.
10. **Huỷ lớp** (`POST api/admin/Class/session/{id}/cancel`): học phí chưa đóng ⇒ `Cancelled`; học phí đã đóng ⇒ `FundsStatus = RefundPending`; đăng ký ⇒ `Dropped`; sinh viên đăng ký được lớp khác của cùng môn.
11. **Hết hạn thanh toán → xác nhận lớp**: sinh viên chưa đóng ⇒ `PaymentExpired` + học phí `Cancelled`; đăng ký lại ⇒ học phí về `Unpaid`.
12. **Học phí**: `PUT` trạng thái `abc` ⇒ lỗi; sửa/xoá khoản đã `Paid` qua SePay ⇒ bị chặn.
13. **Sinh viên bảo lưu/đình chỉ** đăng ký ⇒ bị chặn.
14. **Health**: `GET /health/live` 200; tắt MySQL ⇒ `/health/ready` 503.

## 8. Lộ trình tiếp theo (chưa làm), theo ưu tiên

1. Build, chạy kịch bản mục 7, thêm dự án test (xUnit; test sĩ số đồng thời và IPN trên MySQL thật bằng Testcontainers), bật bước test trong CI.
2. Migration trong `docs/EF_MIGRATIONS_TODO.md`: token đồng thời, `decimal(18,2)`, chỉ mục, enum trạng thái, bộ lọc soft-delete.
3. Rà `VnPayService` theo cùng nguyên tắc với SePay (ghi nhận mọi khoản đã thu, idempotent, khoá `Fee`).
4. Quy trình **hoàn tiền / đối soát**: màn hình và báo cáo cho `RefundPending`; lưu IPN thô để tra soát; cảnh báo khi có `RefundPending` hoặc IPN lỗi.
5. Thay 331 `throw new Exception` / 100 `catch (Exception)` bằng ngoại lệ nghiệp vụ có kiểu (400/404/409) để controller thôi trả `ex.Message` của lỗi hệ thống.
6. Thay các `GetAll()` còn lại bằng truy vấn lọc/async/phân trang (`StudentScoreService` có nhiều nhất).
7. Refresh token + thu hồi token; quên mật khẩu (cần cài đặt thật `EmailSender`).
8. `RegisterClassSession` chưa kiểm tra **trùng lịch** giữa các lớp sinh viên đã đăng ký (cần đối chiếu với `ScheduleService`/quy định trường).
9. Điểm số dùng `double` và `Math.Round` mặc định (làm tròn chẵn): nên dùng `decimal` + `MidpointRounding.AwayFromZero`.
10. Nhiều instance: tác vụ nền chạy trên mọi instance ⇒ dùng khoá phân tán (`GET_LOCK`) hoặc chạy một instance; đặt `Seed__AutoMigrate=false` và migrate bằng script.
11. Thống nhất múi giờ (lưu UTC, `TimeProvider`), tách `StudentLeaveService` khỏi project `ViewModels`, đổi tên `Servies` → `Services`.
12. Sao lưu MySQL định kỳ + thử khôi phục; log tập trung (Serilog/Seq/ELK) và giám sát.
