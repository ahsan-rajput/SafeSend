using SafeSend.Models;

namespace SafeSend.Repositories;

// Share-link repository: inherits the generic CRUD operations and adds link-specific queries.
public interface IShareLinkRepository : IRepository<ShareLink>
{
    Task<IReadOnlyList<ShareLink>> GetByOwnerAsync(string ownerId);
    Task<ShareLink?> GetByIdAsync(int id, string ownerId);
    Task<int> CreateAsync(ShareLink link);
    Task<bool> RevokeAsync(int id, string ownerId);

    Task<ShareLink?> GetByPublicIdAsync(string publicId);
    /// <summary>Atomically burns a one-time link. Returns false if another request already consumed it.</summary>
    Task<bool> TryConsumeOneTimeAsync(int id, DateTime nowUtc);
    Task<bool> RecordViewAsync(int id, DateTime nowUtc);
    Task<int> DeleteByIdAsync(int id);
    Task<int> WipeInactivePayloadsAsync(DateTime nowUtc);
    Task<int> DeleteInactiveAnonymousAsync(DateTime nowUtc);
}
