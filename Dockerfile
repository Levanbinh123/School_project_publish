
# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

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

ENV ASPNETCORE_ENVIRONMENT=Production \
    ReverseProxy__Enabled=true \
    TZ=Asia/Ho_Chi_Minh

COPY --from=build /app/publish .

USER app

# Render sẽ truyền PORT vào container.
EXPOSE 10000

ENTRYPOINT ["dotnet", "SchoolProject.Web.dll"]
