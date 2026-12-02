using Microsoft.Extensions.Caching.Memory;
using SafeSend.Services;

namespace SafeSend.Repositories;

// In-memory cache decorator around the Dapper summary repository.
// Entries are removed whenever a user's links change (see CacheKeys.InvalidateUser).
public class CachedShareLinkSummaryRepository(ShareLinkSummaryRepository inner, IMemoryCache cache)
    : IShareLinkSummaryRepository
{
    public async Task<ShareLinkSummary> GetSummaryAsync(string ownerId)
    {
        var summary = await cache.GetOrCreateAsync(CacheKeys.Summary(ownerId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60); // expiry is time based, so keep it short
            return inner.GetSummaryAsync(ownerId);
        });
        return summary!;
    }
}
