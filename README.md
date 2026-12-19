# SCHOOLPROJECT – BACKEND API

## HỆ THỐNG QUẢN LÝ ĐÀO TẠO ĐẠI HỌC THEO HỆ THỐNG TÍN CHỈ

## 1. Giới thiệu dự án

SchoolProject là hệ thống hỗ trợ quản lý đào tạo đại học theo hệ thống tín chỉ, được xây dựng nhằm số hóa các nghiệp vụ quản lý đào tạo, tổ chức giảng dạy, đăng ký học phần, quản lý học phí và kết quả học tập của sinh viên.

Backend được phát triển bằng ASP.NET Core 8 Web API, cung cấp các RESTful API phục vụ ứng dụng Frontend được xây dựng bằng Flutter.

Hệ thống sử dụng MySQL làm cơ sở dữ liệu, Entity Framework Core để truy xuất dữ liệu, JWT để xác thực người dùng, Cloudflare R2 để lưu trữ tệp tin và tích hợp cổng thanh toán trực tuyến SePay/VNPay.

### Thông tin tác giả

- Sinh viên: Lê Văn Bình.
- Mã số sinh viên: 1150080086.
- Ngành: Công nghệ thông tin.
- Trường: Đại học Tài nguyên và Môi trường TP. Hồ Chí Minh.
- Giảng viên hướng dẫn: ThS. Từ Thanh Trí.
- Năm thực hiện: 2026.

## 2. Chức năng chính

### 2.1. Quản lý người dùng

- Đăng nhập và xác thực người dùng.
- Quản lý tài khoản.
- Phân quyền theo vai trò.
- Quản lý hồ sơ sinh viên và giảng viên.
- Kiểm soát quyền truy cập API.

### 2.2. Quản lý đào tạo

- Quản lý năm học và học kỳ.
- Quản lý ngành học.
- Quản lý môn học.
- Quản lý chương trình khung.
- Quản lý lớp học phần.
- Quản lý thời khóa biểu và tiết học.
- Quản lý đăng ký học phần.
- Kiểm soát số lượng sinh viên và giới hạn tín chỉ.
- Tự động cập nhật trạng thái lớp học phần.

### 2.3. Quản lý tài chính

- Quản lý đơn giá tín chỉ.
- Tính học phí theo học phần đăng ký.
- Quản lý công nợ sinh viên.
- Tích hợp thanh toán trực tuyến SePay/VNPay.
- Tiếp nhận thông báo giao dịch thanh toán.
- Cập nhật trạng thái học phí.
- Theo dõi và thống kê giao dịch.

### 2.4. Quản lý giảng dạy

- Quản lý lịch giảng dạy.
- Quản lý điểm danh.
- Quản lý tài liệu học tập.
- Quản lý bài tập và bài nộp.
- Lưu trữ tệp tin trên Cloudflare R2.
- Quản lý điểm thành phần.
- Cấu hình trọng số điểm.
- Chốt điểm học phần.

### 2.5. Quản lý kết quả học tập

- Tổng hợp điểm học phần.
- Quy đổi điểm chữ và điểm hệ 4.
- Tính điểm trung bình học kỳ.
- Tổng hợp kết quả học tập tích lũy.
- Theo dõi tín chỉ.
- Hỗ trợ nghiệp vụ bảo lưu.
- Thống kê và báo cáo.

## 3. Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Backend Framework | ASP.NET Core 8 Web API |
| Ngôn ngữ lập trình | C# |
| Cơ sở dữ liệu | MySQL 8 |
| Cơ sở dữ liệu đám mây | TiDB Cloud |
| ORM | Entity Framework Core |
| Database Provider | Pomelo Entity Framework Core MySQL |
| Xác thực | ASP.NET Core Identity |
| Token | JWT |
| Kiến trúc | Layered Architecture |
| Truy xuất dữ liệu | Repository Pattern |
| Quản lý giao dịch | Unit of Work |
| Tác vụ nền | Background Service |
| Thanh toán | SePay/VNPay |
| Lưu trữ tệp tin | Cloudflare R2 |
| Đóng gói | Docker |
| Điều phối container | Docker Compose |
| Triển khai | Render |
| Quản lý mã nguồn | Git, GitHub |

## 4. Kiến trúc hệ thống

Hệ thống được tổ chức theo kiến trúc phân lớp nhằm tách biệt trách nhiệm giữa các thành phần, hỗ trợ bảo trì, mở rộng và kiểm thử phần mềm.

Luồng xử lý tổng quát:

```text
Flutter Client
      |
      | HTTP / HTTPS
      v
ASP.NET Core Web API
      |
      v
Controllers
      |
      v
Service Layer
      |
      v
Repository / Unit of Work
      |
      v
Entity Framework Core
      |
      v
MySQL / TiDB Cloud
```

Backend đồng thời kết nối với các dịch vụ bên ngoài:

- SePay/VNPay: Xử lý thanh toán trực tuyến.
- Cloudflare R2: Lưu trữ tài liệu và bài nộp.
- Background Service: Tự động xử lý trạng thái lớp học phần theo thời gian.

## 5. Cấu trúc mã nguồn

```text
SchoolProject/
|
|-- SchoolProject.Web/
|-- SchoolProject.Servies/
|-- SchoolProject.Repositories/
|-- SchoolProject.Models/
|-- SchoolProject.ViewModels/
|-- SchoolProject.Utilities/
|
|-- docs/
|   |-- BAO_CAO_RA_SOAT.md
|   |-- EF_MIGRATIONS_TODO.md
|
|-- Dockerfile
|-- docker-compose.yml
|-- .env.example
|-- README.md
```

### Vai trò của các project

| Project | Vai trò |
|---|---|
| SchoolProject.Web | Controllers, cấu hình ứng dụng, middleware, health check và xử lý ngoại lệ |
| SchoolProject.Servies | Xử lý nghiệp vụ, đăng ký học phần, thanh toán, học phí, điểm số và tác vụ nền |
| SchoolProject.Repositories | DbContext, Repository, Unit of Work và Migration |
| SchoolProject.Models | Các thực thể dữ liệu Entity |
| SchoolProject.ViewModels | Các đối tượng truyền nhận dữ liệu DTO và ViewModel |
| SchoolProject.Utilities | Các lớp tiện ích, cấu hình JWT, SePay, R2 và khởi tạo dữ liệu |

## 6. Yêu cầu môi trường cài đặt

### 6.1. Phần mềm

| Phần mềm | Phiên bản đề xuất |
|---|---|
| Hệ điều hành | Windows 10/11 hoặc Linux |
| .NET SDK | 8.0 |
| MySQL Server | 8.0 |
| Visual Studio | 2022 |
| Visual Studio Code | Phiên bản tương thích |
| Git | 2.x |
| MySQL Workbench | 8.x |
| Postman | Phiên bản tương thích |
| Docker Desktop | Tùy chọn |

### 6.2. Phần cứng đề xuất

- CPU: Intel Core i3 hoặc tương đương trở lên.
- RAM: Tối thiểu 8 GB.
- Dung lượng ổ đĩa trống: Tối thiểu 10 GB.
- Kết nối Internet để tải thư viện và sử dụng dịch vụ đám mây.

## 7. Cài đặt môi trường phát triển

### Bước 1: Cài đặt .NET 8 SDK

Truy cập:

https://dotnet.microsoft.com/download/dotnet/8.0

Tải và cài đặt .NET 8 SDK phù hợp với hệ điều hành.

Kiểm tra phiên bản:

```bash
dotnet --version
```

Kiểm tra danh sách SDK đã cài đặt:

```bash
dotnet --list-sdks
```

### Bước 2: Cài đặt Visual Studio 2022

Truy cập:

https://visualstudio.microsoft.com/

Trong quá trình cài đặt, lựa chọn workload:

- ASP.NET and web development.

Có thể sử dụng Visual Studio Code thay thế.

### Bước 3: Cài đặt MySQL Server

Truy cập:

https://dev.mysql.com/downloads/mysql/

Cài đặt MySQL Server 8.0 và MySQL Workbench.

Thông số kết nối tham khảo:

| Thông số | Giá trị |
|---|---|
| Host | localhost |
| Port | 3306 |
| Username | root |
| Password | Mật khẩu đã thiết lập |
| Database | schoolproject |

### Bước 4: Cài đặt Git

Truy cập:

https://git-scm.com/downloads

Kiểm tra kết quả:

```bash
git --version
```

### Bước 5: Cài đặt công cụ Entity Framework Core

```bash
dotnet tool install --global dotnet-ef --version "8.*"
```

Kiểm tra:

```bash
dotnet ef --version
```

Nếu đã cài đặt, có thể cập nhật công cụ lên phiên bản tương thích với Entity Framework Core của dự án.

## 8. Hướng dẫn tải và cài đặt mã nguồn

### Bước 1: Tải mã nguồn

Tải mã nguồn từ GitHub hoặc sử dụng thư mục mã nguồn được cung cấp.

```bash
git clone <URL_REPOSITORY>
cd SchoolProject
```

Thay URL_REPOSITORY bằng địa chỉ kho lưu trữ thực tế.

### Bước 2: Khôi phục thư viện

Tại thư mục gốc của dự án:

```bash
dotnet restore
```

### Bước 3: Biên dịch dự án

```bash
dotnet build
```

Nếu quá trình biên dịch thành công, có thể tiếp tục cấu hình hệ thống.

## 9. Cấu hình cơ sở dữ liệu MySQL

Mở MySQL Workbench và kết nối đến MySQL Server.

Tạo cơ sở dữ liệu:

```sql
CREATE DATABASE IF NOT EXISTS schoolproject
CHARACTER SET utf8mb4
COLLATE utf8mb4_unicode_ci;
```

Kiểm tra cơ sở dữ liệu:

```sql
SHOW DATABASES;
```

Các bảng dữ liệu được khởi tạo thông qua Entity Framework Core Migration.

Không cần tạo từng bảng dữ liệu thủ công.

## 10. Cấu hình thông tin bảo mật

Các thông tin bí mật không được lưu trực tiếp trong appsettings.json hoặc đưa lên GitHub.

Trong môi trường phát triển, sử dụng .NET User Secrets.

### Bước 1: Di chuyển đến project Web

```bash
cd SchoolProject.Web
```

Nếu project chưa được cấu hình User Secrets, thực hiện:

```bash
dotnet user-secrets init
```

### Bước 2: Cấu hình chuỗi kết nối

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=schoolproject;User=root;Password=<mat_khau>;"
```

Thay giá trị mật khẩu bằng mật khẩu MySQL thực tế.

### Bước 3: Cấu hình JWT

```bash
dotnet user-secrets set "Jwt:Issuer" "SchoolProject"

dotnet user-secrets set "Jwt:Audience" "SchoolProjectClient"

dotnet user-secrets set "Jwt:Key" "<chuoi-ngau-nhien-toi-thieu-32-ky-tu>"

dotnet user-secrets set "Jwt:ExpireMinutes" "480"
```

Có thể tạo khóa ngẫu nhiên bằng OpenSSL:

```bash
openssl rand -base64 48
```

Khóa JWT cần được bảo mật và không sử dụng lại khóa đã công khai.

### Bước 4: Cấu hình tài khoản Admin khởi tạo

```bash
dotnet user-secrets set "Seed:AdminEmail" "admin@example.com"

dotnet user-secrets set "Seed:AdminPassword" "<mat-khau-manh>"
```

Tài khoản quản trị viên chỉ được khởi tạo khi hệ thống chưa có Admin.

### Bước 5: Cấu hình CORS

Ví dụ Frontend chạy tại cổng 3000:

```bash
dotnet user-secrets set "Cors:AllowedOrigins:0" "http://localhost:3000"
```

Origin phải phù hợp với địa chỉ thực tế của Frontend.

### Bước 6: Kiểm tra cấu hình

```bash
dotnet user-secrets list
```

Không công khai kết quả của lệnh này vì có thể chứa thông tin bí mật.

Các cấu hình bắt buộc:

- ConnectionStrings:DefaultConnection.
- Jwt:Key.
- Jwt:Issuer.
- Jwt:Audience.

Nếu thiếu cấu hình bắt buộc, ứng dụng sẽ dừng khi khởi động và thông báo khóa cấu hình còn thiếu.

## 11. Khởi tạo cơ sở dữ liệu bằng Migration

Quay lại thư mục gốc:

```bash
cd ..
```

Áp dụng Migration:

```bash
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
```

Kiểm tra danh sách Migration:

```bash
dotnet ef migrations list --project SchoolProject.Repositories --startup-project SchoolProject.Web
```

Kiểm tra các bảng trong MySQL:

```sql
USE schoolproject;

SHOW TABLES;
```

Nếu Seed:AutoMigrate được bật, hệ thống có thể tự động áp dụng Migration khi khởi động.

Không cần tạo Migration mới nếu mã nguồn đã có đầy đủ Migration.

## 12. Chạy Backend trên máy tính cá nhân

Tại thư mục gốc, thực hiện:

```bash
dotnet run --project SchoolProject.Web
```

Hoặc:

```bash
cd SchoolProject.Web
dotnet run
```

Sau khi khởi động thành công, Terminal sẽ hiển thị địa chỉ HTTP hoặc HTTPS mà ứng dụng đang sử dụng.

Ví dụ:

```text
Now listening on: http://localhost:8080
Application started.
```

Địa chỉ và cổng thực tế phụ thuộc vào cấu hình của dự án.

Nếu cần chạy HTTPS trong môi trường phát triển:

```bash
dotnet dev-certs https --trust
```

## 13. Kiểm tra hoạt động của Backend

Hệ thống cung cấp hai endpoint Health Check.

| Endpoint | Chức năng |
|---|---|
| GET /health/live | Kiểm tra tiến trình ứng dụng còn hoạt động |
| GET /health/ready | Kiểm tra khả năng kết nối cơ sở dữ liệu |

Ví dụ:

```bash
curl http://localhost:8080/health/live

curl http://localhost:8080/health/ready
```

Có thể sử dụng trình duyệt hoặc Postman để kiểm tra.

Nếu Swagger được bật trong môi trường phát triển, có thể truy cập:

```text
http://localhost:8080/swagger
```

Swagger hỗ trợ xem danh sách API, tham số đầu vào và kiểm thử các endpoint.

## 14. Cấu hình các dịch vụ tích hợp

### 14.1. Cấu hình SePay

Truy cập:

https://sepay.vn/

Đăng ký tài khoản và lấy thông tin tích hợp tương ứng với môi trường Sandbox hoặc Production.

Cấu hình các khóa thuộc nhóm:

```text
SePay:*
```

Ví dụ các thông tin bí mật:

- SecretKey.
- IpnSecretKey.

Sử dụng đúng tên thuộc tính được khai báo trong appsettings.json và lớp cấu hình SePay của dự án.

Đối với môi trường trực tuyến, địa chỉ IPN cần có khả năng truy cập công khai để cổng thanh toán gửi thông báo giao dịch về Backend.

Backend cần xác thực thông báo thanh toán trước khi cập nhật trạng thái học phí.

### 14.2. Cấu hình VNPay

Nếu sử dụng VNPay, đăng ký thông tin tích hợp tại:

https://sandbox.vnpayment.vn/

Cấu hình các khóa thuộc nhóm:

```text
VnPay:*
```

Thông tin cấu hình cần phù hợp với môi trường sử dụng và lớp cấu hình trong mã nguồn.

Không sử dụng thông tin Sandbox để xử lý giao dịch tài chính thực tế.

### 14.3. Cấu hình Cloudflare R2

Truy cập:

https://dash.cloudflare.com/

Thực hiện:

1. Tạo tài khoản Cloudflare.
2. Truy cập dịch vụ R2 Object Storage.
3. Tạo Bucket lưu trữ.
4. Tạo thông tin xác thực API tương thích S3.
5. Cấu hình thông tin kết nối trong Backend.

Nhóm cấu hình:

```text
CloudflareR2:*
```

Các thông tin bí mật bao gồm:

- AccessKeyId.
- SecretAccessKey.

Tên Bucket, Account ID, Endpoint và các thông số khác được thiết lập theo lớp cấu hình thực tế của dự án.

Cloudflare R2 được sử dụng để lưu trữ các tệp tin phục vụ nghiệp vụ học tập.

## 15. Danh sách biến môi trường

Trong môi trường triển khai, sử dụng biến môi trường thay cho User Secrets.

ASP.NET Core sử dụng hai dấu gạch dưới để thay thế dấu hai chấm trong khóa cấu hình.

| Biến môi trường | Ý nghĩa |
|---|---|
| ConnectionStrings__DefaultConnection | Chuỗi kết nối cơ sở dữ liệu |
| Database__ServerVersion | Phiên bản máy chủ cơ sở dữ liệu |
| Database__ServerType | Loại máy chủ MySql hoặc MariaDb |
| Jwt__Issuer | Đơn vị phát hành token |
| Jwt__Audience | Đối tượng sử dụng token |
| Jwt__Key | Khóa ký JWT |
| Jwt__ExpireMinutes | Thời hạn token |
| Cors__AllowedOrigins__0 | Origin Frontend thứ nhất |
| Cors__AllowedOrigins__1 | Origin Frontend thứ hai |
| ReverseProxy__Enabled | Bật xử lý thông tin Reverse Proxy |
| Https__Redirect | Bật chuyển hướng HTTPS |
| Seed__AutoMigrate | Tự động áp dụng Migration |
| Seed__AdminEmail | Email Admin khởi tạo |
| Seed__AdminPassword | Mật khẩu Admin khởi tạo |
| SePay__* | Cấu hình SePay |
| VnPay__* | Cấu hình VNPay |
| CloudflareR2__* | Cấu hình lưu trữ R2 |

Tham khảo cấu hình đầy đủ tại:

```text
SchoolProject.Web/appsettings.json
.env.example
```

## 16. Đóng gói và chạy Backend bằng Docker

### 16.1. Cài đặt Docker Desktop

Truy cập:

https://www.docker.com/products/docker-desktop/

Đối với Windows, cần bật WSL 2 và các tính năng ảo hóa theo yêu cầu của Docker Desktop.

Kiểm tra:

```bash
docker --version

docker compose version
```

### 16.2. Cấu hình biến môi trường

Tại thư mục gốc của dự án, sao chép file .env.example thành .env.

Trên Windows PowerShell:

```powershell
Copy-Item .env.example .env
```

Trên Linux hoặc Git Bash:

```bash
cp .env.example .env
```

Mở file .env và điền các thông tin thực tế theo mẫu.

Không đưa file .env chứa thông tin bí mật lên GitHub.

### 16.3. Khởi động hệ thống

```bash
docker compose up -d --build
```

Docker Compose


## Cập nhật nhiều Admin và đối soát

[Xem hướng dẫn cập nhật, tạo Admin thứ hai và kiểm thử đồng thời](docs/HUONG_DAN_NHIEU_ADMIN_DOI_SOAT.md).


## Minh chứng thanh toán và đối chiếu SePay

[Xem hướng dẫn minh chứng và SePay](docs/HUONG_DAN_MINH_CHUNG_VA_SEPAY.md).

- [Mã phiếu đối soát tự động](docs/HUONG_DAN_MA_DOI_SOAT_TU_DONG.md)

- [Phiếu đối soát học phí PDF A4](docs/HUONG_DAN_PHIEU_DOI_SOAT_PDF.md)

- [Tra cứu lại SePay khi HTTP 404](docs/HUONG_DAN_TRA_CUU_SEPAY_404.md)


## Email hủy lớp và xác nhận hoàn tiền
Xem [hướng dẫn cấu hình và demo](docs/HUONG_DAN_EMAIL_HUY_LOP.md).
