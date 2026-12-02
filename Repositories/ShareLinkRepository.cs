using Microsoft.EntityFrameworkCore;
using SafeSend.Data;
using SafeSend.Models;

namespace SafeSend.Repositories;

public class ShareLinkRepository(ApplicationDbContext context)
    : Repository<ShareLink>(context), IShareLinkRepository
{
    public async Task<IReadOnlyList<ShareLink>> GetByOwnerAsync(string ownerId) =>
        await Set.AsNoTracking()
            .Where(x => x.OwnerId == ownerId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync();

    public Task<ShareLink?> GetByIdAsync(int id, string ownerId) =>
        Set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == ownerId);

    public async Task<int> CreateAsync(ShareLink link)
    {
        await AddAsync(link);
        await SaveChangesAsync();
        return link.Id;
    }

    // A user can revoke only their own link. Revoking also deletes the encrypted content.
    public async Task<bool> RevokeAsync(int id, string ownerId) =>
        await Set.Where(x => x.Id == id && x.OwnerId == ownerId && !x.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsRevoked, true)
                .SetProperty(x => x.CipherText, (string?)null)
                .SetProperty(x => x.Iv, (string?)null)) > 0;

    public Task<ShareLink?> GetByPublicIdAsync(string publicId) =>
        Set.AsNoTracking().FirstOrDefaultAsync(x => x.PublicId == publicId);

    // Multi-view links: count the view with conditional updates so a concurrent revoke is never overwritten.
    public async Task<bool> RecordViewAsync(int id, DateTime nowUtc)
    {
        var updated = await Set.Where(x => x.Id == id && !x.IsRevoked && !x.IsConsumed && x.CipherText != null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ViewCount, x => x.ViewCount + 1));
        if (updated == 0) return false;
        await Set.Where(x => x.Id == id && x.FirstViewedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FirstViewedAtUtc, (DateTime?)nowUtc));
        return true;
    }

    public async Task<bool> TryConsumeOneTimeAsync(int id, DateTime nowUtc) =>
        await Set.Where(x => x.Id == id && !x.IsConsumed && !x.IsRevoked && x.CipherText != null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsConsumed, true)
                .SetProperty(x => x.CipherText, (string?)null)
                .SetProperty(x => x.Iv, (string?)null)
                .SetProperty(x => x.ViewCount, x => x.ViewCount + 1)
                .SetProperty(x => x.FirstViewedAtUtc, (DateTime?)nowUtc)) == 1;

    public Task<int> DeleteByIdAsync(int id) => Set.Where(x => x.Id == id).ExecuteDeleteAsync();

    // Removes ciphertext from links that can no longer be opened (revoked, viewed or expired).
    public Task<int> WipeInactivePayloadsAsync(DateTime nowUtc) =>
        Set.Where(x => x.CipherText != null && (x.IsRevoked || x.IsConsumed || x.ExpiresAtUtc <= nowUtc))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.CipherText, (string?)null)
                .SetProperty(x => x.Iv, (string?)null));

    // Anonymous links have no dashboard, so their whole record is deleted once inactive.
    public Task<int> DeleteInactiveAnonymousAsync(DateTime nowUtc) =>
        Set.Where(x => x.OwnerId == ShareLink.AnonymousOwner && (x.IsRevoked || x.IsConsumed || x.ExpiresAtUtc <= nowUtc))
            .ExecuteDeleteAsync();
}
