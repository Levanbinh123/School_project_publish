# syntax=docker/dockerfile:1
# Build:  docker build -t schoolproject-api .
# Run:    xem docker-compose.yml và README.md

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy file .csproj trước để tận dụng cache của bước restore
COPY SchoolProject.Models/SchoolProject.Models.csproj SchoolProject.Models/
COPY SchoolProject.Repositories/SchoolProject.Repositories.csproj SchoolProject.Repositories/
COPY SchoolProject.Utilities/SchoolProject.Utilities.csproj SchoolProject.Utilities/
COPY SchoolProject.ViewModels/SchoolProject.ViewModels.csproj SchoolProject.ViewModels/
COPY SchoolProject.Servies/SchoolProject.Servies.csproj SchoolProject.Servies/
COPY SchoolProject.Web/SchoolProject.Web.csproj SchoolProject.Web/
RUN dotnet restore SchoolProject.Web/SchoolProject.Web.csproj

COPY . .
RUN dotnet publish SchoolProject.Web/SchoolProject.Web.csproj \
    -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Mã nguồn dùng DateTime.Now (giờ máy chủ) cho hạn đăng ký / thanh toán,
# nên container phải chạy đúng múi giờ nghiệp vụ (xem docker-compose.yml: TZ).
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ReverseProxy__Enabled=true

COPY --from=build /app/publish .

# Chạy bằng user không phải root (có sẵn trong image .NET 8)
USER app
EXPOSE 8080

# Liveness:  GET /health/live    Readiness (kiểm tra DB):  GET /health/ready
ENTRYPOINT ["dotnet", "SchoolProject.Web.dll"]
