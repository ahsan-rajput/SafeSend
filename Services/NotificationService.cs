using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using SafeSend.Hubs;
using SafeSend.Models;
using SafeSend.Repositories;

namespace SafeSend.Services;

public class NotificationService(
    IRepository<Notification> notifications,
    IHubContext<NotificationHub> hub,
    IMemoryCache cache,
    ILogger<NotificationService> logger) : INotificationService
{
    public Task NotifyLinkOpenedAsync(ShareLink link)
    {
        var message = link.OneTimeView
            ? $"\"{link.Label}\" was opened and its content has now been deleted."
            : $"\"{link.Label}\" was opened ({link.ViewCount} view{(link.ViewCount == 1 ? "" : "s")} so far).";
        return SendAsync(link, "opened", "Your link was opened", message);
    }

    public Task NotifyLinkExpiredAsync(ShareLink link)
    {
        var message = link.ViewCount == 0
            ? $"\"{link.Label}\" expired without being opened. Its content has been deleted."
            : $"\"{link.Label}\" expired. Its content has been deleted.";
        return SendAsync(link, "expired", "Your link expired", message);
    }

    public async Task<int> GetUnreadCountAsync(string userId) =>
        await cache.GetOrCreateAsync(CacheKeys.UnreadNotifications(userId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return notifications.CountAsync(n => n.UserId == userId && !n.IsRead);
        });

    public async Task<IReadOnlyList<Notification>> GetForUserAsync(string userId, int take = 50)
    {
        var items = await notifications.FindAsync(n => n.UserId == userId);
        return items.OrderByDescending(n => n.CreatedAtUtc).Take(take).ToList();
    }

    public async Task<int> MarkAllReadAsync(string userId)
    {
        var unread = await notifications.FindAsync(n => n.UserId == userId && !n.IsRead);
        foreach (var n in unread) n.IsRead = true;
        await notifications.SaveChangesAsync();
        CacheKeys.InvalidateUser(cache, userId);
        return unread.Count;
    }

    private async Task SendAsync(ShareLink link, string type, string title, string message)
    {
        try
        {
            // Live update for whoever is watching this link (e.g. the sender still on the create page).
            if (!string.IsNullOrEmpty(link.PublicId))
            {
                await hub.Clients.Group(NotificationHub.LinkGroup(link.PublicId))
                    .SendAsync("linkEvent", new { type, publicId = link.PublicId, title, message });
            }

            if (link.OwnerId == ShareLink.AnonymousOwner) return;

            var notification = new Notification
            {
                UserId = link.OwnerId,
                Title = title,
                Message = message,
                CreatedAtUtc = DateTime.UtcNow,
                ShareLinkId = link.Id
            };
            await notifications.AddAsync(notification);
            await notifications.SaveChangesAsync();
            CacheKeys.InvalidateUser(cache, link.OwnerId);

            var unread = await GetUnreadCountAsync(link.OwnerId);
            await hub.Clients.User(link.OwnerId).SendAsync("notification", new
            {
                type,
                title,
                message,
                createdAt = notification.CreatedAtUtc.ToString("O"),
                unreadCount = unread
            });
        }
        catch (Exception ex)
        {
            // A notification failure must never break viewing or cleanup.
            logger.LogError(ex, "Failed to send {Type} notification for link {LinkId}", type, link.Id);
        }
    }
}
