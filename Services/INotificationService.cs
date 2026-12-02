using SafeSend.Models;

namespace SafeSend.Services;

public interface INotificationService
{
    Task NotifyLinkOpenedAsync(ShareLink link);
    Task NotifyLinkExpiredAsync(ShareLink link);
    Task<int> GetUnreadCountAsync(string userId);
    Task<IReadOnlyList<Notification>> GetForUserAsync(string userId, int take = 50);
    Task<int> MarkAllReadAsync(string userId);
}
