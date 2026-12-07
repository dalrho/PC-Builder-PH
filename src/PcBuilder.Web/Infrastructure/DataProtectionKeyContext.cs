using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace PcBuilder.Web.Infrastructure;

public sealed class DataProtectionKeyContext(DbContextOptions<DataProtectionKeyContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var keys = modelBuilder.Entity<DataProtectionKey>();
        keys.ToTable("data_protection_keys", "app_private");
        keys.HasKey(key => key.Id);
        keys.Property(key => key.Id).HasColumnName("id").ValueGeneratedOnAdd();
        keys.Property(key => key.FriendlyName).HasColumnName("friendly_name").HasColumnType("text");
        keys.Property(key => key.Xml).HasColumnName("xml").HasColumnType("text");
    }
}
