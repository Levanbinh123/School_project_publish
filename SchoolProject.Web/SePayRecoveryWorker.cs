using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

public sealed class SePayRecoveryWorker(IServiceScopeFactory scopes, IHttpClientFactory clients,
    ILogger<SePayRecoveryWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var next = new Dictionary<int, DateTime>();
        using var client = clients.CreateClient("SePayRecovery");
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(20), ct);
            try
            {
                var now = DateTime.Now;
                var from = now.AddHours(-24);
                var until = now.AddSeconds(-15);
                await using var batch = scopes.CreateAsyncScope();
                var db = batch.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var rows = await db.Set<SePayPayment>().AsNoTracking()
                    .Where(p => (p.Status == "Pending" || p.Status == "Expired")
                        && p.CreatedAt >= from && p.CreatedAt <= until)
                    .Select(p => new { p.Id, p.CreatedAt }).ToListAsync(ct);
                var active = rows.Select(p => p.Id).ToHashSet();
                foreach (var key in next.Keys.Where(k => !active.Contains(k)).ToArray()) next.Remove(key);
                foreach (var row in rows.Where(p => next.GetValueOrDefault(p.Id) <= now)
                    .OrderBy(p => next.GetValueOrDefault(p.Id)).ThenByDescending(p => p.Id).Take(5))
                {
                    var age = now - row.CreatedAt;
                    next[row.Id] = now.AddSeconds(age.TotalMinutes < 5 ? 20 : age.TotalHours < 1 ? 180 : 1800);
                    try
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<SePayService>().RecoverAsync(row.Id, client, ct);
                    }
                    catch (HttpRequestException ex) {
                        log.LogWarning("SePay recovery payment {Id} HTTP {Status}", row.Id, ex.StatusCode);
                        if ((int?)ex.StatusCode is 401 or 403 or 429) {
                            await Task.Delay(TimeSpan.FromMinutes(2), ct);
                            break;
                        }
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested) {
                        log.LogWarning("SePay recovery payment {Id}: {Error}", row.Id, ex.GetType().Name);
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) {
                log.LogError("SePay recovery scan: {Error}", ex.GetType().Name);
            }
        }
    }
}
