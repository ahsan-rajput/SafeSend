using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SafeSend.Models;

namespace SafeSend.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        var utc = new ValueConverter<DateTime, string>(
            v => UtcDateConverter.ToStorage(v),
            v => UtcDateConverter.FromStorage(v));
        var utcNullable = new ValueConverter<DateTime?, string?>(
            v => v.HasValue ? UtcDateConverter.ToStorage(v.Value) : null,
            v => v == null ? null : (DateTime?)UtcDateConverter.FromStorage(v));

        builder.Entity<ShareLink>(e =>
        {
            e.ToTable("ShareLinks");
            e.HasKey(x => x.Id);
            e.Property(x => x.OwnerId).IsRequired();
            e.Property(x => x.Label).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasConversion(utc);
            e.Property(x => x.ExpiresAtUtc).HasConversion(utc);
            e.Property(x => x.FirstViewedAtUtc).HasConversion(utcNullable);
            e.HasIndex(x => x.OwnerId).HasDatabaseName("IX_ShareLinks_OwnerId");
            e.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("IX_ShareLinks_PublicId");
        });

        builder.Entity<Notification>(e =>
        {
            e.ToTable("Notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.UserId).IsRequired();
            e.Property(x => x.Title).IsRequired();
            e.Property(x => x.Message).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasConversion(utc);
            e.HasIndex(x => x.UserId).HasDatabaseName("IX_Notifications_UserId");
        });
    }
}
