using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Services;

// HTTPS rather than SMTP, for compatibility with Render web services.
// "Sent" means provider accepted the message; it does not guarantee inbox delivery.
public sealed class SchoolEmailDelivery(HttpClient client, IConfiguration config)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["SchoolEmail:ApiKey"]) &&
                                !string.IsNullOrWhiteSpace(config["SchoolEmail:From"]);

    public async Task<(string Status, string? ProviderId, string? Error)> SendAsync(
        SchoolEmailNotification notification, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["SchoolEmail:ApiKey"]!.Trim());
        request.Headers.Add("Idempotency-Key", $"school-email/{notification.Id}/{notification.Attempts}");
        request.Content = JsonContent.Create(new
        {
            from = config["SchoolEmail:From"]!.Trim(),
            to = new[] { notification.RecipientEmail! },
            subject = notification.Subject,
            text = notification.Body
        });

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (json.RootElement.TryGetProperty("id", out var id) && id.GetString() is string providerId &&
                providerId.Length is > 0 and <= 100)
                return ("Sent", providerId, null);
            return ("Unknown", null, "Nhà cung cấp trả kết quả thiếu mã email. Kiểm tra nhật ký gửi trước khi xử lý.");
        }

        // Only explicit rejection is safe to retry using a fresh attempt key.
        // Do not automatically resend after a timeout or an ambiguous provider response.
        var code = (int)response.StatusCode;
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or
            HttpStatusCode.Forbidden or HttpStatusCode.UnprocessableEntity or HttpStatusCode.TooManyRequests)
            return ("Failed", null, $"Nhà cung cấp từ chối yêu cầu (HTTP {code}). Kiểm tra cấu hình, email hoặc giới hạn gửi.");
        return ("Unknown", null, $"Không xác định kết quả gửi (HTTP {code}). Kiểm tra nhật ký nhà cung cấp.");
    }
}

public sealed class SchoolEmailWorker(IServiceScopeFactory scopeFactory, ILogger<SchoolEmailWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var delivery = scope.ServiceProvider.GetRequiredService<SchoolEmailDelivery>();
                var stale = DateTime.UtcNow.AddMinutes(-5);
                await db.SchoolEmailNotifications
                    .Where(x => x.Status == "Sending" && x.LastAttemptAtUtc < stale)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Unknown")
                        .SetProperty(x => x.Error, "Tiến trình gửi bị gián đoạn. Kiểm tra nhật ký nhà cung cấp."), stoppingToken);

                if (delivery.IsConfigured)
                {
                    // Claim one message atomically. Simultaneous workers cannot send the same pending row.
                    var ids = await db.SchoolEmailNotifications.AsNoTracking()
                        .Where(x => x.Status == "Pending").OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                        .Select(x => x.Id).Take(20).ToListAsync(stoppingToken);
                    foreach (var id in ids)
                    {
                        var claimed = await db.SchoolEmailNotifications.Where(x => x.Id == id && x.Status == "Pending")
                            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Sending")
                                .SetProperty(x => x.Attempts, x => x.Attempts + 1)
                                .SetProperty(x => x.LastAttemptAtUtc, DateTime.UtcNow)
                                .SetProperty(x => x.Error, (string?)null), stoppingToken);
                        if (claimed != 1) continue;
                        var email = await db.SchoolEmailNotifications.AsNoTracking()
                            .SingleAsync(x => x.Id == id, stoppingToken);
                        (string Status, string? ProviderId, string? Error) result;
                        try
                        {
                            // Do not send private tuition information to a stale/reassigned address.
                            var currentAddress = await db.Users.AsNoTracking()
                                .Where(x => x.Id == email.RecipientUserId)
                                .Select(x => x.Email).SingleOrDefaultAsync(stoppingToken);
                            if (!SchoolEmailQueue.IsValidEmail(currentAddress?.Trim()) ||
                                !string.Equals(currentAddress?.Trim(), email.RecipientEmail, StringComparison.OrdinalIgnoreCase))
                                result = ("MissingEmail", null, "Email tài khoản đã thay đổi hoặc không hợp lệ. Kiểm tra hồ sơ rồi gửi lại.");
                            else
                                result = await delivery.SendAsync(email, stoppingToken);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                            // If the process stops mid-request the result is unknown, never blindly resend.
                            throw;
                        }
                        catch (Exception ex)
                        {
                            logger.LogWarning("Email attempt {NotificationId} failed with {ErrorType}", id, ex.GetType().Name);
                            result = ("Unknown", null, "Không xác định được kết quả gửi. Kiểm tra nhật ký nhà cung cấp.");
                        }

                        var sentAt = result.Status == "Sent" ? DateTime.UtcNow : (DateTime?)null;
                        await db.SchoolEmailNotifications.Where(x => x.Id == id && x.Status == "Sending" && x.Attempts == email.Attempts)
                            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, result.Status)
                                .SetProperty(x => x.ProviderId, result.ProviderId)
                                .SetProperty(x => x.Error, result.Error)
                                .SetProperty(x => x.SentAtUtc, sentAt), stoppingToken);
                        // Respect provider rate limits without burdening the user request.
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError("Email worker error: {ErrorType}", ex.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
