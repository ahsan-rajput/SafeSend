using Microsoft.Extensions.Caching.Memory;

namespace SafeSend.Services;

public static class CacheKeys
{
    public static string Summary(string userId) => $"summary:{userId}";
    public static string UnreadNotifications(string userId) => $"notifications-unread:{userId}";

    public static void InvalidateUser(IMemoryCache cache, string? userId)
    {
        if (string.IsNullOrEmpty(userId) || userId == Models.ShareLink.AnonymousOwner) return;
        cache.Remove(Summary(userId));
        cache.Remove(UnreadNotifications(userId));
    }
}
