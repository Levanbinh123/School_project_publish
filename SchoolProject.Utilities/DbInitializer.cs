using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Utilities
{
    public class DbInitializer : IDblnitilizer
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly SeedSettings _settings;
        private readonly ILogger<DbInitializer> _logger;

        public DbInitializer(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context,
            IOptions<SeedSettings> options,
            ILogger<DbInitializer> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            _settings = options.Value;
            _logger = logger;
        }

        public void Initialize()
        {
            if (_settings.AutoMigrate)
            {
                MigrateDatabase();
            }

            EnsureRoles();
            EnsureInitialAdmin();
        }

        // Trước đây chỉ Migrate() khi đã có migration được áp dụng => database MỚI/TRỐNG
        // không bao giờ được tạo schema và ứng dụng lỗi ngay lúc seed role.
        // Bản này vẫn giữ an toàn cho database cũ được tạo thủ công (có bảng nhưng không có
        // lịch sử migration): không tự Migrate để tránh lỗi "table already exists".
        private void MigrateDatabase()
        {
            var database = _context.Database;

            // Database chưa tồn tại: Migrate() sẽ tạo database và toàn bộ schema.
            if (!database.CanConnect())
            {
                database.Migrate();
                return;
            }

            // Database do EF Migrations quản lý: áp dụng các migration còn thiếu.
            if (database.GetAppliedMigrations().Any())
            {
                database.Migrate();
                return;
            }

            // Database tồn tại nhưng hoàn toàn trống: tạo schema.
            var tableCount = database
                .SqlQueryRaw<long>(
                    "SELECT COUNT(*) AS `Value` FROM information_schema.tables " +
                    "WHERE table_schema = DATABASE()")
                .AsEnumerable()
                .First();

            if (tableCount == 0)
            {
                database.Migrate();
                return;
            }

            _logger.LogWarning(
                "Database đã có bảng nhưng chưa có lịch sử EF Migrations " +
                "(__EFMigrationsHistory). Bỏ qua tự động Migrate. " +
                "Hãy baseline migration thủ công rồi chạy lại.");
        }

        // Luôn đảm bảo đủ role (idempotent), kể cả khi sau này bổ sung role mới.
        private void EnsureRoles()
        {
            var roles = new[]
            {
                WebSiteRole.Website_Admin,
                WebSiteRole.Website_Accountant,
                WebSiteRole.Website_Student,
                WebSiteRole.Website_Teacher
            };

            foreach (var role in roles)
            {
                if (_roleManager.RoleExistsAsync(role).GetAwaiter().GetResult())
                    continue;

                var result = _roleManager
                    .CreateAsync(new IdentityRole(role))
                    .GetAwaiter()
                    .GetResult();

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Không thể tạo role '{role}': " +
                        string.Join("; ", result.Errors.Select(x => x.Description)));
                }
            }
        }

        // Chỉ tạo Admin đầu tiên khi CHƯA có Admin nào và đã cấu hình thông tin đăng nhập.
        // Không còn tài khoản mặc định admin@gmail.com / Admin@123 được ghi cứng trong mã.
        private void EnsureInitialAdmin()
        {
            var admins = _userManager
                .GetUsersInRoleAsync(WebSiteRole.Website_Admin)
                .GetAwaiter()
                .GetResult();

            if (admins.Count > 0)
                return;

            if (string.IsNullOrWhiteSpace(_settings.AdminEmail) ||
                string.IsNullOrWhiteSpace(_settings.AdminPassword))
            {
                _logger.LogWarning(
                    "Hệ thống chưa có tài khoản Admin và chưa cấu hình " +
                    "Seed:AdminEmail / Seed:AdminPassword. Bỏ qua bước tạo Admin ban đầu.");
                return;
            }

            var user = _userManager
                .FindByEmailAsync(_settings.AdminEmail)
                .GetAwaiter()
                .GetResult();

            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = _settings.AdminEmail,
                    Email = _settings.AdminEmail,
                    FullName = "System Administrator"
                };

                var createResult = _userManager
                    .CreateAsync(user, _settings.AdminPassword)
                    .GetAwaiter()
                    .GetResult();

                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Không thể tạo tài khoản Admin ban đầu: " +
                        string.Join("; ", createResult.Errors.Select(x => x.Description)));
                }
            }

            var roleResult = _userManager
                .AddToRoleAsync(user, WebSiteRole.Website_Admin)
                .GetAwaiter()
                .GetResult();

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Không thể gán role Admin: " +
                    string.Join("; ", roleResult.Errors.Select(x => x.Description)));
            }

            _logger.LogInformation(
                "Đã tạo tài khoản Admin ban đầu: {Email}", _settings.AdminEmail);
        }
    }
}
