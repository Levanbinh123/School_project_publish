using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SchoolProject.Models;
using SchoolProject.Repositories;
using System.Security.Claims;

namespace SchoolProject.Servies
{
    /// <summary>
    /// Ghi nhật ký thao tác nhạy cảm (học phí, hủy/xác nhận lớp, xóa sinh viên...).
    /// Bảng AuditLogs đã có sẵn trong mô hình nhưng trước đây chưa từng được ghi.
    /// </summary>
    public interface IAuditService
    {
        /// <summary>
        /// Thêm một bản ghi nhật ký cho người dùng đang đăng nhập.
        /// KHÔNG tự lưu: bản ghi được lưu cùng lần SaveAsync()/Save() của nghiệp vụ đang gọi,
        /// nên nằm trong cùng transaction với thay đổi dữ liệu mà nó mô tả.
        /// </summary>
        void Record(string action);

        // Require a real authenticated admin; do not accept actor data from request bodies.
        Task RecordFeeOperationAsync(int feeId, string operation, int? paymentId, string action);
    }

    public class AuditService : IAuditService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<AuditService> _logger;

        public AuditService(
            IUnitOfWork unitOfWork,
            IHttpContextAccessor httpContextAccessor,
            ILogger<AuditService> logger)
        {
            _unitOfWork = unitOfWork;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        public async Task RecordFeeOperationAsync(int feeId, string operation, int? paymentId, string action)
        {
            var principal = _httpContextAccessor.HttpContext?.User;
            var userId = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (principal?.Identity?.IsAuthenticated != true || !principal.IsInRole("Admin") ||
                string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException("Cần tài khoản Admin hợp lệ để xác nhận nghiệp vụ học phí.");

            var actor = await _unitOfWork.GenericRepository<ApplicationUser>().Query()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Id, u.FullName, u.UserName }).SingleOrDefaultAsync();
            if (actor == null)
                throw new UnauthorizedAccessException("Không tìm thấy tài khoản thực hiện.");

            _unitOfWork.GenericRepository<AuditLog>().Add(new AuditLog
            {
                UserId = actor.Id, ActorName = actor.FullName, ActorUserName = actor.UserName,
                FeeId = feeId, FeeOperation = operation, PaymentId = paymentId,
                Action = action, CreatedAt = DateTime.Now
            });
        }

        public void Record(string action)
        {
            var userId = _httpContextAccessor.HttpContext?
                .User
                .FindFirst(ClaimTypes.NameIdentifier)?
                .Value;

            // AuditLogs.UserId là khóa ngoại bắt buộc tới AspNetUsers nên chỉ lưu được thao tác
            // của người dùng đã đăng nhập; sự kiện hệ thống chỉ ghi vào log ứng dụng.
            if (string.IsNullOrWhiteSpace(userId))
            {
                _logger.LogInformation("AUDIT (system): {Action}", action);
                return;
            }

            _logger.LogInformation("AUDIT user={UserId}: {Action}", userId, action);

            _unitOfWork
                .GenericRepository<AuditLog>()
                .Add(new AuditLog
                {
                    UserId = userId,
                    Action = action,
                    CreatedAt = DateTime.Now
                });
        }
    }
}
