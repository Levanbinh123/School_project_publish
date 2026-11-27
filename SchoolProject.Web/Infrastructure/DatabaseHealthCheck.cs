using Microsoft.Extensions.Diagnostics.HealthChecks;
using SchoolProject.Repositories;

namespace SchoolProject.Web.Infrastructure
{
    /// <summary>
    /// Health check cho load balancer / Docker / giám sát: kiểm tra kết nối database.
    /// </summary>
    public class DatabaseHealthCheck : IHealthCheck
    {
        private readonly ApplicationDbContext _context;

        public DatabaseHealthCheck(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var canConnect = await _context.Database
                    .CanConnectAsync(cancellationToken);

                return canConnect
                    ? HealthCheckResult.Healthy("Database OK")
                    : HealthCheckResult.Unhealthy("Không kết nối được database.");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Database lỗi.", ex);
            }
        }
    }
}
