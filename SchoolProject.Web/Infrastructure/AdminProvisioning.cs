using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Web.Infrastructure;

// Explicit operator-only CLI. Never registered as an HTTP endpoint or run at startup.
public static class AdminProvisioning
{
    public const string Switch = "--provision-admin";
    public static async Task<int> RunAsync(IServiceProvider services)
    {
        var email = Environment.GetEnvironmentVariable("ProvisionAdmin__Email")?.Trim();
        var fullName = Environment.GetEnvironmentVariable("ProvisionAdmin__FullName")?.Trim();
        var password = Environment.GetEnvironmentVariable("ProvisionAdmin__Password");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(password) || fullName.Length > 200)
        {
            Console.Error.WriteLine("Cần ProvisionAdmin__Email, ProvisionAdmin__FullName, ProvisionAdmin__Password.");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        // Require an initialized database. Do not seed/migrate or promote existing accounts here.
        if (!await roles.RoleExistsAsync("Admin"))
        {
            Console.Error.WriteLine("Chưa có role Admin. Hãy khởi tạo hệ thống trước.");
            return 1;
        }
        if (await users.FindByEmailAsync(email) != null || await users.FindByNameAsync(email) != null)
        {
            Console.Error.WriteLine("Email/tài khoản đã tồn tại. Không thay đổi quyền hoặc mật khẩu.");
            return 1;
        }
        var user = new ApplicationUser { Email = email, UserName = email, FullName = fullName };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            Console.Error.WriteLine("Không tạo được tài khoản: " + string.Join("; ", created.Errors.Select(e => e.Code)));
            return 1;
        }
        var assigned = await users.AddToRoleAsync(user, "Admin");
        if (!assigned.Succeeded)
        {
            Console.Error.WriteLine("Không gán được role Admin: " + string.Join("; ", assigned.Errors.Select(e => e.Code)));
            return 1;
        }
        await tx.CommitAsync();
        Console.WriteLine("Đã tạo một tài khoản Admin riêng biệt. Hãy đăng nhập bằng email đã cấu hình.");
        return 0;
    }
}
