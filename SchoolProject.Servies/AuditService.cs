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
