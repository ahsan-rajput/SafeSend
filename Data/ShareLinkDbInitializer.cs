using Dapper;
using Microsoft.Data.Sqlite;

namespace SafeSend.Data;

// Creates the tables for databases made by Deliverable 3 (EnsureCreated does nothing on an
// existing database) and upgrades them in place by adding the Deliverable 4 columns.
public class ShareLinkDbInitializer(IConfiguration configuration)
{
    private static readonly (string Name, string Definition)[] ShareLinkColumns =
    [
        ("PublicId", "TEXT NULL"),
        ("CipherText", "TEXT NULL"),
        ("Iv", "TEXT NULL"),
        ("KeyCheck", "TEXT NULL"),
        ("ManageTokenHash", "TEXT NULL"),
        ("OneTimeView", "INTEGER NOT NULL DEFAULT 0"),
        ("ViewCount", "INTEGER NOT NULL DEFAULT 0"),
        ("FirstViewedAtUtc", "TEXT NULL"),
        ("IsConsumed", "INTEGER NOT NULL DEFAULT 0")
    ];

    public async Task InitializeAsync()
    {
        await using var connection = new SqliteConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        const string sql = """
            CREATE TABLE IF NOT EXISTS ShareLinks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OwnerId TEXT NOT NULL,
                Label TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                ExpiresAtUtc TEXT NOT NULL,
                IsRevoked INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS IX_ShareLinks_OwnerId ON ShareLinks(OwnerId);
            CREATE TABLE IF NOT EXISTS Notifications (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId TEXT NOT NULL,
                Title TEXT NOT NULL,
                Message TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                IsRead INTEGER NOT NULL DEFAULT 0,
                ShareLinkId INTEGER NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Notifications_UserId ON Notifications(UserId);
            """;
        await connection.ExecuteAsync(sql);

        var existing = (await connection.QueryAsync<string>("SELECT name FROM pragma_table_info('ShareLinks');"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, definition) in ShareLinkColumns)
        {
            if (!existing.Contains(name))
                await connection.ExecuteAsync($"ALTER TABLE ShareLinks ADD COLUMN {name} {definition};");
        }
        await connection.ExecuteAsync("CREATE UNIQUE INDEX IF NOT EXISTS IX_ShareLinks_PublicId ON ShareLinks(PublicId);");
    }
}
