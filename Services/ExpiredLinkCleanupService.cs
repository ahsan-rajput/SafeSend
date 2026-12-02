using Microsoft.Extensions.Caching.Memory;
using SafeSend.Repositories;

namespace SafeSend.Services;

// Background cleanup: deletes encrypted content of expired links, notifies their owners,
// and removes inactive anonymous records. Runs at startup and then every Cleanup:IntervalSeconds.
public class ExpiredLinkCleanupService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<ExpiredLinkCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Max(10, configuration.GetValue("Cleanup:IntervalSeconds", 60));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Expired link cleanup failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Application is shutting down.
        }
    }

    public async Task RunOnceAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var links = scope.ServiceProvider.GetRequiredService<IShareLinkRepository>();
        var notifier = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
        var now = DateTime.UtcNow;

        var expired = await links.FindAsync(x => x.CipherText != null && !x.IsRevoked && !x.IsConsumed && x.ExpiresAtUtc <= now);
        foreach (var link in expired)
        {
            link.CipherText = null;
            link.Iv = null;
        }
        if (expired.Count > 0) await links.SaveChangesAsync();
        foreach (var link in expired)
        {
            CacheKeys.InvalidateUser(cache, link.OwnerId);
            await notifier.NotifyLinkExpiredAsync(link);
        }

        var wiped = await links.WipeInactivePayloadsAsync(now);
        var deleted = await links.DeleteInactiveAnonymousAsync(now);
        if (expired.Count + wiped + deleted > 0)
            logger.LogInformation("Cleanup: {Expired} expired, {Wiped} payloads wiped, {Deleted} anonymous records deleted",
                expired.Count, wiped, deleted);
    }
}
