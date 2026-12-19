using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace SchoolProject.Web.Infrastructure
{
    /// <summary>
    /// Xử lý tập trung mọi exception CHƯA được controller bắt: ghi log đầy đủ phía máy chủ và
    /// trả ProblemDetails (JSON) có traceId cho client, không làm lộ chi tiết nội bộ.
    /// Trước đây production dùng UseExceptionHandler("/Home/Error") nhưng HomeController rỗng,
    /// nên client nhận phản hồi 500 trống và không có log nào.
    /// </summary>
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;
        private readonly IHostEnvironment _environment;

        public GlobalExceptionHandler(
            ILogger<GlobalExceptionHandler> logger,
            IHostEnvironment environment)
        {
            _logger = logger;
            _environment = environment;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            // Client đã ngắt kết nối: không còn ai để trả lời
            if (exception is OperationCanceledException &&
                httpContext.RequestAborted.IsCancellationRequested)
            {
                return true;
            }

            var (status, title) = exception switch
            {
                UnauthorizedAccessException =>
                    (StatusCodes.Status401Unauthorized,
                     "Bạn chưa đăng nhập hoặc không có quyền thực hiện thao tác này."),

                KeyNotFoundException =>
                    (StatusCodes.Status404NotFound,
                     "Không tìm thấy dữ liệu yêu cầu."),

                MySqlConnector.MySqlException { Number: 1205 or 1213 } =>
                    (StatusCodes.Status409Conflict,
                     "Dữ liệu đang được người khác xử lý. Vui lòng tải lại và kiểm tra trước khi thử lại."),

                DbUpdateConcurrencyException =>
                    (StatusCodes.Status409Conflict,
                     "Dữ liệu đã bị người khác thay đổi. Vui lòng tải lại và thử lại."),

                DbUpdateException =>
                    (StatusCodes.Status409Conflict,
                     "Không thể lưu dữ liệu do xung đột hoặc vi phạm ràng buộc dữ liệu."),

                BadHttpRequestException =>
                    (StatusCodes.Status400BadRequest,
                     "Yêu cầu không hợp lệ."),

                _ =>
                    (StatusCodes.Status500InternalServerError,
                     "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.")
            };

            if (status >= StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    exception,
                    "Unhandled exception. TraceId={TraceId}, Path={Path}",
                    httpContext.TraceIdentifier,
                    httpContext.Request.Path);
            }
            else
            {
                _logger.LogWarning(
                    exception,
                    "Request failed with {Status}. TraceId={TraceId}, Path={Path}",
                    status,
                    httpContext.TraceIdentifier,
                    httpContext.Request.Path);
            }

            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                Instance = httpContext.Request.Path,

                // Chỉ lộ thông điệp lỗi gốc khi chạy Development
                Detail = _environment.IsDevelopment()
                    ? exception.Message
                    : null
            };

            problem.Extensions["traceId"] = httpContext.TraceIdentifier;

            httpContext.Response.StatusCode = status;

            await httpContext.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: cancellationToken);

            return true;
        }
    }
}
