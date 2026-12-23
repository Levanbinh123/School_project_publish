using Amazon.Runtime;
using Amazon.S3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SchoolProject.Models;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;
using SchoolProject.Models;
using static SchoolProject.Servies.SePayGatewayReviewPolicy;
using SchoolProject.Repositories;
using SchoolProject.Servies;

using SchoolProject.Servies.Academiyear;
using SchoolProject.Utilities;
using SchoolProject.ViewModels;
using SchoolProject.Web.Infrastructure;
using System.Text;
using System.Threading.RateLimiting;

var provisionAdmin = args.Contains(AdminProvisioning.Switch, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(a => a != AdminProvisioning.Switch).ToArray());
var configuration = builder.Configuration;
var isDevelopment = builder.Environment.IsDevelopment();

// =========================
// Cấu hình bắt buộc (fail-fast)
// =========================
// Bí mật (chuỗi kết nối, khóa JWT, khóa cổng thanh toán, khóa R2...) KHÔNG được đặt trong
// appsettings.json đã commit. Hãy cung cấp bằng biến môi trường (dùng "__" thay cho ":",
// ví dụ Jwt__Key) hoặc `dotnet user-secrets` khi phát triển. Xem README.md.
string RequireConfig(string key)
{
    var value = configuration[key];

    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException(
            $"Thiếu cấu hình bắt buộc '{key}'. Đặt bằng biến môi trường " +
            $"'{key.Replace(":", "__")}' hoặc dotnet user-secrets (xem README.md).");
    }

    return value;
}

var connectionString = RequireConfig("ConnectionStrings:DefaultConnection");
var jwtKey = RequireConfig("Jwt:Key");
var jwtIssuer = RequireConfig("Jwt:Issuer");
var jwtAudience = RequireConfig("Jwt:Audience");

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key phải dài tối thiểu 32 ký tự (256-bit) cho HMAC-SHA256.");
}

var useReverseProxy = configuration.GetValue<bool>("ReverseProxy:Enabled");

builder.Services.Configure<VnPaySettings>(
    builder.Configuration.GetSection("VnPay"));
builder.Services.Configure<CloudflareR2Options>(
    builder.Configuration.GetSection("CloudflareR2"));
builder.Services.Configure<SeedSettings>(
    builder.Configuration.GetSection("Seed"));

// Không để lộ "Server: Kestrel"
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
});

// =========================
// Reverse proxy (Nginx / Cloudflare / ngrok / load balancer)
// =========================
// Bật bằng ReverseProxy:Enabled=true để Request.Scheme / Host / IP client lấy từ X-Forwarded-*.
// Nếu không, URL thanh toán sinh ra sẽ là http://... và rate-limit theo IP sẽ nhìn thấy IP của proxy.
if (useReverseProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor |
            ForwardedHeaders.XForwardedProto |
            ForwardedHeaders.XForwardedHost;

        // Chỉ bật khi ứng dụng KHÔNG mở trực tiếp ra Internet mà nằm sau proxy tin cậy
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

// =========================
// CORS
// =========================
// Production: khai báo danh sách origin được phép tại Cors:AllowedOrigins
// (Cors__AllowedOrigins__0=https://app.truong.edu.vn ...). Development: cho phép localhost.
var allowedOrigins = configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FlutterWeb", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }
        else if (isDevelopment)
        {
            policy
                .SetIsOriginAllowed(origin =>
                {
                    if (!Uri.TryCreate(
                        origin,
                        UriKind.Absolute,
                        out var uri))
                    {
                        return false;
                    }

                    // Flutter Web chạy trên nhiều port localhost khác nhau
                    return (uri.Host == "localhost" ||
                            uri.Host == "127.0.0.1")
                           &&
                           (uri.Scheme == "http" ||
                            uri.Scheme == "https");
                })
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        // Production mà chưa cấu hình Cors:AllowedOrigins => không cho origin nào (an toàn mặc định)
    });
});

// =========================
// Database
// =========================
// Trước đây ServerVersion.AutoDetect(...) nằm trong lambda cấu hình DbContext nên chạy lại
// (mở kết nối + SELECT VERSION()) cho MỖI request. Nay chỉ xác định đúng một lần.
// Khuyến nghị đặt Database:ServerVersion (ví dụ 8.0.36) để không cần kết nối lúc cấu hình.
var dbServerType = configuration["Database:ServerType"];
var dbServerVersionText = configuration["Database:ServerVersion"];

ServerVersion ResolveServerVersion()
{
    if (!string.IsNullOrWhiteSpace(dbServerVersionText) &&
        Version.TryParse(dbServerVersionText, out var version))
    {
        return string.Equals(
            dbServerType,
            "MariaDb",
            StringComparison.OrdinalIgnoreCase)
            ? new MariaDbServerVersion(version)
            : new MySqlServerVersion(version);
    }

    return ServerVersion.AutoDetect(connectionString);
}

var serverVersion = new Lazy<ServerVersion>(ResolveServerVersion);

// Lưu ý: KHÔNG bật EnableRetryOnFailure. Code dùng transaction do người dùng khởi tạo
// (BeginTransactionAsync) và execution strategy tự thử lại sẽ làm các transaction đó lỗi.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(
        connectionString,
        serverVersion.Value));

// =========================
// Identity
// =========================
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;

        // Khóa tạm thời khi nhập sai mật khẩu nhiều lần (AuthService bật lockoutOnFailure)
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddDefaultTokenProviders()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// =========================
// JWT Authentication
// =========================
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,

                ValidateAudience = true,

                ValidateLifetime = true,

                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,

                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey)
                    ),

                ClockSkew = TimeSpan.Zero
            };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var id = principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var stamp = principal?.FindFirst("security_stamp")?.Value;
                var manager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var user = string.IsNullOrEmpty(id) ? null : await manager.FindByIdAsync(id);
                if (user == null || string.IsNullOrEmpty(stamp) ||
                    stamp != await manager.GetSecurityStampAsync(user) || await manager.IsLockedOutAsync(user))
                {
                    context.Fail("Invalid session");
                    return;
                }
                var roles = await manager.GetRolesAsync(user);
                var tokenRoles = principal!.FindAll(System.Security.Claims.ClaimTypes.Role).Select(c => c.Value);
                if (!WebSiteRole.HasSupportedRoles(roles) ||
                    !new HashSet<string>(roles).SetEquals(tokenRoles))
                {
                    context.Fail("Roles changed");
                    return;
                }
                if (user.StudentId.HasValue)
                {
                    var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                    if (!await db.Students.AnyAsync(x => x.Id == user.StudentId.Value && !x.IsDeleted))
                        context.Fail("Inactive student");
                }
            }
        };
    });

// =========================
// Authorization
// =========================
// Mặc định AN TOÀN: endpoint nào không khai báo [Authorize]/[AllowAnonymous] vẫn yêu cầu đăng nhập.
// (StudentsController và StudyPeriodController từng bị bỏ sót [Authorize] nên mở cho mọi người.)
// Các endpoint công khai hợp lệ (đăng nhập, callback thanh toán, health check) đã có [AllowAnonymous].
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// =========================
// Rate limiting (chống dò mật khẩu)
// =========================
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Mỗi IP tối đa 10 lần đăng nhập / phút
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// =========================
// Lỗi tập trung + nén phản hồi + health check
// =========================
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddResponseCompression();

builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

// =========================
// Controllers
// =========================
builder.Services.AddControllers();

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var options = sp.GetRequiredService<
        IOptions<CloudflareR2Options>>().Value;

    var config = new AmazonS3Config
    {
        ServiceURL = $"https://{options.AccountId}.r2.cloudflarestorage.com",
        ForcePathStyle = true,
        AuthenticationRegion = "auto"
    };

    return new AmazonS3Client(
        options.AccessKeyId,
        options.SecretAccessKey,
        config
    );
});

builder.Services.AddSingleton<IFileStorageService, CloudflareR2StorageService>();
// =========================
// Dependency Injection
// =========================
builder.Services.AddScoped<IDblnitilizer, DbInitializer>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IEmailSender<ApplicationUser>, EmailSender>();
builder.Services.AddScoped<IVnPayService, VnPayService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ISessionService, SessionService>();
//builder.Services.AddScoped<IGradeService, GradeService>();
builder.Services.AddScoped<ITeacherService, TeacherService>();
builder.Services.AddScoped<SchoolEmailQueue>();
builder.Services.AddHttpClient<SchoolProject.Web.Services.SchoolEmailDelivery>(client =>
    client.Timeout = TimeSpan.FromSeconds(25));
builder.Services.AddHostedService<SchoolProject.Web.Services.SchoolEmailWorker>();
builder.Services.AddScoped<IClassService, ClassService>();
builder.Services.AddScoped<IAuthService,AuthService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IAttendanceService,AttendanceService>();
builder.Services.AddScoped<IFeeService, FeeService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<IMajorSubjectService, MajorSubjectService>();
builder.Services.AddScoped<IAcademicYearService, AcademicYearService>();
builder.Services.AddScoped<IStudyPeriodService, StudyPeriodService>();
builder.Services.AddHostedService<ClassSessionBackgroundService>();
builder.Services.AddScoped<IGpaService, GpaService>();
builder.Services.AddScoped<
    IAdminDashboardService,
    AdminDashboardService>();
builder.Services.AddScoped<
    ITuitionReportService,
    TuitionReportService>();
builder.Services.AddScoped<
    IAcademicReportService,
    AcademicReportService>();
builder.Services.AddScoped<
    IGradeConfigurationService,
    GradeConfigurationService>();
builder.Services.AddScoped<
    IStudentLeaveService,
    StudentLeaveService>();
builder.Services.AddScoped<
    IStudentScoreService,
    StudentScoreService>();
builder.Services.AddScoped<
    ITuitionRateService,
    TuitionRateService>();

builder.Services.AddScoped<
    IAssignmentService,
    AssignmentService>();
builder.Services.AddScoped<IMajorService, MajorService>();
builder.Services.Configure<SePaySettings>(
    builder.Configuration.GetSection("SePay"));
builder.Services.AddScoped<SePayService>();
builder.Services.AddHttpClient("SePayRecovery", c => { c.Timeout = TimeSpan.FromSeconds(12); c.MaxResponseContentBufferSize = 524288; })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
if (builder.Configuration.GetValue<bool>("SePay:RecoveryEnabled"))
    builder.Services.AddHostedService<SePayRecoveryWorker>();
builder.Services.AddScoped<ISePayService, SePayService>();
builder.Services.AddScoped<IYearMinutes, SchoolProject.Web.Reports.YearMinutesService>();
builder.Services.AddScoped<StudentPaymentEvidenceService>();
builder.Services.AddHttpClient<SePayVerificationService>(client =>
    client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
var app = builder.Build();
if (provisionAdmin)
{
    // Explicit local/server operator command; never start listening for HTTP requests.
    try { Environment.ExitCode = await AdminProvisioning.RunAsync(app.Services); }
    finally { await app.DisposeAsync(); }
    return;
}

// =========================
// HTTP Pipeline
// =========================
if (useReverseProxy)
{
    app.UseForwardedHeaders();
}

// Xử lý exception tập trung (trả ProblemDetails + ghi log) cho mọi môi trường
app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Bật khi ứng dụng tự phục vụ HTTPS. Nếu TLS kết thúc ở reverse proxy thì để tắt.
if (configuration.GetValue("Https:Redirect", false))
{
    app.UseHttpsRedirection();
}

app.UseResponseCompression();

app.UseStaticFiles();

DataSeeding();

app.UseRouting();

app.UseCors("FlutterWeb");

app.UseRateLimiter();

// QUAN TRỌNG
app.UseAuthentication();
app.UseAuthorization();

// Health check công khai (không lộ chi tiết): /health/live = tiến trình sống, /health/ready = có DB
app.MapHealthChecks(
        "/health/live",
        new HealthCheckOptions { Predicate = _ => false })
    .AllowAnonymous();

app.MapHealthChecks("/health/ready")
    .AllowAnonymous();

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// =========================
// Data Seeding
// =========================
void DataSeeding()
{
    using (var scope = app.Services.CreateScope())
    {
        var dbInitilizer =
            scope.ServiceProvider
                .GetRequiredService<IDblnitilizer>();

        dbInitilizer.Initialize();
    }
}
