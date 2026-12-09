# SchoolProject — Hệ thống quản lý đào tạo tín chỉ (ASP.NET Core 8 + MySQL)

API cho ứng dụng Flutter: đăng ký học phần, học phí & thanh toán (SePay/VNPay), điểm danh, điểm số,
bài tập (lưu file trên Cloudflare R2), bảo lưu, báo cáo.

## Cấu trúc

| Project | Vai trò |
|---|---|
| `SchoolProject.Web` | API (controllers, `Program.cs`, health check, xử lý lỗi tập trung) |
| `SchoolProject.Servies` | Nghiệp vụ (đăng ký, học phí, thanh toán, điểm…) + tác vụ nền chuyển trạng thái lớp |
| `SchoolProject.Repositories` | EF Core `DbContext`, Unit of Work, repository, migrations |
| `SchoolProject.Models` / `ViewModels` / `Utilities` | Entity, DTO, tiện ích (JWT/SePay/R2 settings, khởi tạo DB) |

## Chạy trên máy phát triển

Yêu cầu: .NET 8 SDK, MySQL 8.

**Bí mật không nằm trong `appsettings.json`.** Dùng user-secrets:

```bash
cd SchoolProject.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=schoolproject;User=root;Password=<mat_khau>;"
dotnet user-secrets set "Jwt:Issuer" "SchoolProject"
dotnet user-secrets set "Jwt:Audience" "SchoolProjectClient"
dotnet user-secrets set "Jwt:Key" "<chuoi-ngau-nhien-toi-thieu-32-ky-tu>"      # openssl rand -base64 48
dotnet user-secrets set "Seed:AdminEmail" "admin@example.com"                    # chỉ dùng khi chưa có Admin
dotnet user-secrets set "Seed:AdminPassword" "<mat-khau-manh>"
# Tuỳ chọn: SePay / VNPay / Cloudflare R2 (xem bảng bên dưới)
dotnet run
```

Thiếu cấu hình bắt buộc (`ConnectionStrings:DefaultConnection`, `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience`)
thì ứng dụng **dừng ngay khi khởi động** và nói rõ thiếu khoá nào.

## Cấu hình (biến môi trường dùng `__` thay cho `:`)

| Khoá | Ý nghĩa |
|---|---|
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối MySQL (**bí mật**) |
| `Database__ServerVersion` / `Database__ServerType` | Ví dụ `8.0.36` / `MySql` (hoặc `MariaDb`). Nên đặt để không phải dò phiên bản |
| `Jwt__Key` | Khoá ký JWT, ≥ 32 ký tự (**bí mật**) |
| `Jwt__ExpireMinutes` | Thời hạn token (mặc định 480 = 8 giờ) |
| `Cors__AllowedOrigins__0`, `__1`… | Origin của Flutter Web được gọi API (production **bắt buộc**) |
| `ReverseProxy__Enabled` | `true` khi chạy sau Nginx/Cloudflare/ngrok/load balancer (đọc `X-Forwarded-*`) |
| `Https__Redirect` | `true` nếu chính ứng dụng phục vụ HTTPS (để `false` khi TLS kết thúc ở proxy) |
| `Seed__AutoMigrate` | `true` (mặc định) tự áp dụng migration lúc khởi động; chạy nhiều instance thì đặt `false` |
| `Seed__AdminEmail`, `Seed__AdminPassword` | Admin đầu tiên, chỉ tạo khi hệ thống **chưa có Admin** |
| `SePay__*`, `VnPay__*` | Thông tin cổng thanh toán (**bí mật**: `SecretKey`, `IpnSecretKey`, `HashSecret`) |
| `CloudflareR2__*` | Lưu file bài tập (**bí mật**: `AccessKeyId`, `SecretAccessKey`) |

Mẫu đầy đủ: `SchoolProject.Web/appsettings.json` và `.env.example`.

## Chạy bằng Docker

```bash
cp .env.example .env        # điền giá trị thật
docker compose up -d --build
curl http://localhost:8080/health/ready
```

Container đặt `TZ=Asia/Ho_Chi_Minh` vì nghiệp vụ dùng giờ máy chủ (`DateTime.Now`) cho hạn đăng ký/thanh toán.

## Health check

* `GET /health/live`  — tiến trình còn sống.
* `GET /health/ready` — kiểm tra kết nối database.

## Migration cơ sở dữ liệu

```bash
# tạo migration mới
dotnet ef migrations add TenMigration --project SchoolProject.Repositories --startup-project SchoolProject.Web
# sinh script idempotent để chạy trên production (khi Seed__AutoMigrate=false)
dotnet ef migrations script --idempotent --project SchoolProject.Repositories --startup-project SchoolProject.Web -o deploy.sql
```

## Trước khi đưa vào dùng thật — checklist

Xem `docs/BAO_CAO_RA_SOAT.md` (mục "Việc bắt buộc làm ngay") và `docs/EF_MIGRATIONS_TODO.md`.
Tóm tắt: xoay (rotate) toàn bộ khoá đã từng nằm trong git, xoá chúng khỏi lịch sử git, đặt cấu hình bằng biến
môi trường, đặt `Cors__AllowedOrigins`, bật HTTPS ở proxy, cấu hình sao lưu MySQL, và chạy thử các kịch bản
trong mục "Kiểm thử đề xuất" của báo cáo.
