using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Servies
{
    public class ClassSessionBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ClassSessionBackgroundService> _logger;

        public ClassSessionBackgroundService(
            IServiceScopeFactory scopeFactory,
            ILogger<ClassSessionBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            _logger.LogInformation(
                "ClassSessionBackgroundService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await UpdateClassSessionStatuses(stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error updating ClassSession statuses.");
                }

                try
                {
                    await Task.Delay(
                        TimeSpan.FromMinutes(1),
                        stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.LogInformation(
                "ClassSessionBackgroundService stopped.");
        }

        private async Task UpdateClassSessionStatuses(
     CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();

            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            DateTime now = DateTime.Now;

            var classSessions = await db.ClassSessions
                .Where(x =>
                    x.Status == ClassSessionStatus.Planned ||
                    x.Status == ClassSessionStatus.OpenForRegistration ||
                    x.Status == ClassSessionStatus.Full ||
                    x.Status == ClassSessionStatus.RegistrationClosed ||
                    x.Status == ClassSessionStatus.AwaitingPaymentApproval ||
                    x.Status == ClassSessionStatus.PaymentOpen ||
                    x.Status == ClassSessionStatus.PaymentClosed ||
                    x.Status == ClassSessionStatus.Confirmed ||
                    x.Status == ClassSessionStatus.InProgress)
                .ToListAsync(cancellationToken);

            var classSessionIds = classSessions
                .Select(x => x.Id)
                .ToList();

            var seatCounts = await db.Enrolls
                .AsNoTracking()
                .Where(x =>
                    x.ClassSessionId != null &&
                    classSessionIds.Contains(x.ClassSessionId.Value) &&
                    x.Status != EnrollStatus.Dropped &&
                    x.Status != EnrollStatus.PaymentExpired)
                .GroupBy(x => x.ClassSessionId!.Value)
                .Select(g => new
                {
                    ClassSessionId = g.Key,
                    Count = g.Count()
                })
                .ToDictionaryAsync(
                    x => x.ClassSessionId,
                    x => x.Count,
                    cancellationToken);

            bool changed = false;

            foreach (var entity in classSessions)
            {
                seatCounts.TryGetValue(entity.Id, out int actualCount);

                // Cập nhật sĩ số thực tế
                if (entity.EnrolledCount != actualCount)
                {
                    entity.EnrolledCount = actualCount;
                    changed = true;
                }

                // Không xử lý lớp đã hủy hoặc hoàn thành
                if (entity.Status == ClassSessionStatus.Cancelled ||
                    entity.Status == ClassSessionStatus.Completed)
                {
                    continue;
                }

                // =========================================
                // 1. PLANNED -> OPEN / REGISTRATION CLOSED
                // =========================================
                if (entity.Status == ClassSessionStatus.Planned)
                {
                    if (now >= entity.RegistrationEnd)
                    {
                        entity.Status =
                            ClassSessionStatus.RegistrationClosed;

                        changed = true;
                    }
                    else if (now >= entity.RegistrationStart)
                    {
                        entity.Status =
                            ClassSessionStatus.OpenForRegistration;

                        changed = true;
                    }
                }

                // =========================================
                // 2. OPEN / FULL -> REGISTRATION CLOSED
                // =========================================
                if ((entity.Status == ClassSessionStatus.OpenForRegistration ||
                     entity.Status == ClassSessionStatus.Full) &&
                    now >= entity.RegistrationEnd)
                {
                    entity.Status =
                        ClassSessionStatus.RegistrationClosed;

                    changed = true;

                    _logger.LogInformation(
                        "Registration closed for ClassSession {Id}. Count: {Count}, Minimum: {Min}",
                        entity.Id,
                        actualCount,
                        entity.MinStudents);
                }

                // =========================================
                // 3. OPEN -> FULL
                // =========================================
                if (entity.Status == ClassSessionStatus.OpenForRegistration &&
                    actualCount >= entity.MaxStudents)
                {
                    entity.Status = ClassSessionStatus.Full;
                    changed = true;
                }

                // =========================================
                // 4. FULL -> OPEN
                // Chỉ mở lại nếu vẫn còn thời hạn đăng ký
                // =========================================
                if (entity.Status == ClassSessionStatus.Full &&
                    actualCount < entity.MaxStudents &&
                    now < entity.RegistrationEnd)
                {
                    entity.Status =
                        ClassSessionStatus.OpenForRegistration;

                    changed = true;
                }

                // =========================================
                // 5. REGISTRATION CLOSED -> AWAITING PAYMENT
                // Chỉ chuyển nếu đủ số lượng tối thiểu
                // =========================================
                if (entity.Status == ClassSessionStatus.RegistrationClosed &&
                    now >= entity.RegistrationEnd)
                {
                    if (actualCount >= entity.MinStudents)
                    {
                        entity.Status =
                            ClassSessionStatus.AwaitingPaymentApproval;

                        changed = true;

                        _logger.LogInformation(
                            "ClassSession {Id} has enough students. Waiting for Admin payment approval. Count: {Count}",
                            entity.Id,
                            actualCount);
                    }
                    else
                    {
                        // Không đủ sinh viên:
                        // Giữ RegistrationClosed để Admin quyết định.
                        // Không tự động hủy lớp.
                        _logger.LogInformation(
                            "ClassSession {Id} does not have enough students. Waiting for Admin decision. Count: {Count}, Minimum: {Min}",
                            entity.Id,
                            actualCount,
                            entity.MinStudents);
                    }
                }

                // =========================================
                // 6. PAYMENT OPEN -> PAYMENT CLOSED
                // =========================================
                if (entity.Status == ClassSessionStatus.PaymentOpen &&
                    entity.PaymentEndDate.HasValue &&
                    now >= entity.PaymentEndDate.Value)
                {
                    entity.Status = ClassSessionStatus.PaymentClosed;
                    changed = true;

                    _logger.LogInformation(
                        "Payment period closed for ClassSession {Id}.",
                        entity.Id);
                }

                // =========================================
                // 7. CONFIRMED -> IN PROGRESS
                // =========================================
                if (entity.Status == ClassSessionStatus.Confirmed &&
                    now.Date >= entity.StartDate.Date)
                {
                    entity.Status = ClassSessionStatus.InProgress;
                    changed = true;
                }

                // =========================================
                // 8. IN PROGRESS -> COMPLETED
                // =========================================
                if (entity.Status == ClassSessionStatus.InProgress &&
                    now.Date > entity.EndDate.Date)
                {
                    var official = db.Enrolls.Where(x => x.ClassSessionId == entity.Id &&
                        (x.Status == EnrollStatus.Approved || x.Status == EnrollStatus.Completed || x.Status == EnrollStatus.Failed));
                    if (await official.AnyAsync(cancellationToken) &&
                        !await official.AnyAsync(x => x.Status == EnrollStatus.Approved ||
                            !db.StudentScores.Any(score => score.EnrollId == x.Id && score.IsFinalized), cancellationToken))
                    {
                        entity.Status = ClassSessionStatus.Completed;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "Updated ClassSession statuses at {Time}.",
                    now);
            }
        }
    }
}