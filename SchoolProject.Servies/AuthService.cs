
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

using SchoolProject.Models;
using SchoolProject.ViewModels;
using SchoolProject.Utilities;
using SchoolProject.Repositories;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SchoolProject.Servies
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ApplicationDbContext _context;

        public AuthService(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _context = context;
        }

        // =========================================
        // LOGIN
        // =========================================
        public async Task<LoginResponseViewModel?> Login(
            LoginViewModel vm)
        {
            if (vm == null)
                throw new ArgumentNullException(nameof(vm));

            if (string.IsNullOrWhiteSpace(vm.Email) ||
                string.IsNullOrWhiteSpace(vm.Password))
                return null;

            var user = await _userManager.FindByEmailAsync(vm.Email);

            if (user == null)
                return null;

            // lockoutOnFailure: true -> khóa tạm thời tài khoản khi nhập sai mật khẩu nhiều lần
            // (chống dò mật khẩu). Ngưỡng cấu hình trong Program.cs (Identity Lockout).
            var result = await _signInManager.CheckPasswordSignInAsync(
                user,
                vm.Password,
                lockoutOnFailure: true);

            if (!result.Succeeded)
                return null;

            // Tài khoản gắn với sinh viên đã bị xóa mềm thì không được đăng nhập.
            if (user.StudentId != null)
            {
                var studentId = user.StudentId.Value;

                var studentActive = await _context.Students
                    .AnyAsync(x => x.Id == studentId && !x.IsDeleted);

                if (!studentActive)
                    return null;
            }

            // Lấy danh sách role
            var roles = await _userManager.GetRolesAsync(user);
            if (!WebSiteRole.HasSupportedRoles(roles))
                return null;

            var claims = new List<Claim>
            {
                new Claim(
                    JwtRegisteredClaimNames.Jti,
                    Guid.NewGuid().ToString()),

                new Claim(
                    ClaimTypes.NameIdentifier,
                    user.Id),

                new Claim(
                    ClaimTypes.Email,
                    user.Email ?? string.Empty),

                new Claim(
                    ClaimTypes.Name,
                    user.FullName ?? user.Email ?? string.Empty)
            };

            claims.Add(new Claim("security_stamp", await _userManager.GetSecurityStampAsync(user)));

            // Thêm role vào JWT
            foreach (var role in roles)
            {
                claims.Add(
                    new Claim(
                        ClaimTypes.Role,
                        role));
            }

            var jwtKey = _configuration["Jwt:Key"];

            if (string.IsNullOrWhiteSpace(jwtKey))
            {
                throw new Exception(
                    "Jwt:Key chưa được cấu hình.");
            }

            var issuer = _configuration["Jwt:Issuer"];
            var audience = _configuration["Jwt:Audience"];

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey));

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256);

            // Thời hạn token đọc từ cấu hình Jwt:ExpireMinutes (trước đây bị ghi cứng 8 giờ
            // và bỏ qua cấu hình). Mặc định 480 phút = 8 giờ để giữ nguyên hành vi cũ.
            var expireMinutes =
                int.TryParse(_configuration["Jwt:ExpireMinutes"], out var minutes) &&
                minutes > 0
                    ? minutes
                    : 480;

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expireMinutes),
                signingCredentials: credentials);

            var tokenString =
                new JwtSecurityTokenHandler().WriteToken(token);

            return new LoginResponseViewModel
            {
                Token = tokenString,
                UserId = user.Id,
                Email = user.Email,
                FullName = user.FullName,
                Roles = roles.ToList()
            };
        }

        // =========================================
        // LOGOUT
        // =========================================
        public async Task Logout(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "UserId không hợp lệ.");
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) throw new UnauthorizedAccessException();
            var result = await _userManager.UpdateSecurityStampAsync(user);
            if (!result.Succeeded) throw new InvalidOperationException("Không thể thu hồi phiên đăng nhập.");
            await _signInManager.SignOutAsync();
        }

        // =========================================
        // CHANGE PASSWORD
        // =========================================
        public async Task<(bool Succeeded, string[] Errors)> ChangePassword(
            string userId,
            string currentPassword,
            string newPassword)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "UserId không hợp lệ.");
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                throw new UnauthorizedAccessException(
                    "Không tìm thấy tài khoản.");
            }

            var result = await _userManager.ChangePasswordAsync(
                user,
                currentPassword,
                newPassword);

            return (
                result.Succeeded,
                result.Errors.Select(x => x.Description).ToArray());
        }

        // =========================================
        // GET USER ID FROM JWT
        // =========================================
        public string GetUserIdFromJwt()
        {
            var userId = _httpContextAccessor
                .HttpContext?
                .User
                .FindFirst(ClaimTypes.NameIdentifier)?
                .Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "Không tìm thấy UserId trong JWT.");
            }

            return userId;
        }

        // =========================================
        // GET STUDENT ID BY USER ID
        // =========================================
        public async Task<int> GetStudentIdByUserId(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "UserId không hợp lệ.");
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                throw new UnauthorizedAccessException(
                    "Không tìm thấy tài khoản.");
            }

            if (user.StudentId == null)
            {
                throw new UnauthorizedAccessException(
                    "Tài khoản này chưa được liên kết với Student.");
            }

            return user.StudentId.Value;
        }
    }
}
