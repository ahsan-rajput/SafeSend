using Dapper;
using Microsoft.Data.Sqlite;

namespace SafeSend.Repositories;

public class ShareLinkSummaryRepository(IConfiguration configuration) : IShareLinkSummaryRepository
{
    public async Task<ShareLinkSummary> GetSummaryAsync(string ownerId)
    {
        const string sql = """
            SELECT
                COUNT(*) AS Total,
                COALESCE(SUM(CASE WHEN IsRevoked = 0 AND IsConsumed = 0 AND datetime(ExpiresAtUtc) > datetime(@Now) THEN 1 ELSE 0 END), 0) AS Active,
                COALESCE(SUM(CASE WHEN IsRevoked = 1 OR IsConsumed = 1 OR datetime(ExpiresAtUtc) <= datetime(@Now) THEN 1 ELSE 0 END), 0) AS ExpiredOrRevoked
            FROM ShareLinks WHERE OwnerId = @OwnerId;
            """;
        await using var connection = new SqliteConnection(configuration.GetConnectionString("DefaultConnection"));
        // SQLite returns COUNT/SUM as Int64, so read into longs and convert.
        var row = await connection.QuerySingleAsync<SummaryRow>(sql, new
        {
            OwnerId = ownerId,
            Now = DateTime.UtcNow.ToString("O")
        });
        return new ShareLinkSummary((int)row.Total, (int)row.Active, (int)row.ExpiredOrRevoked);
    }

    private sealed class SummaryRow
    {
        public long Total { get; set; }
        public long Active { get; set; }
        public long ExpiredOrRevoked { get; set; }
    }
}
