using Gozcu.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

public sealed class GozcuDbContext : DbContext
{
    public GozcuDbContext(DbContextOptions<GozcuDbContext> options) : base(options) { }

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<ScanHistory> ScanHistories => Set<ScanHistory>();
    public DbSet<TrustedItem> TrustedItems => Set<TrustedItem>();
    public DbSet<DefinitionSet> DefinitionSets => Set<DefinitionSet>();
    public DbSet<QuarantineItem> QuarantineItems => Set<QuarantineItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppSetting>().HasKey(x => x.Key);

        // Aynı dosya iki kez eklenmesin, arama hızlı olsun.
        modelBuilder.Entity<TrustedItem>().HasIndex(x => x.FileHash).IsUnique();

        // Id'yi biz veriyoruz (her zaman 1), veritabanı otomatik artırmasın.
        modelBuilder.Entity<DefinitionSet>().Property(x => x.Id).ValueGeneratedNever();

        // Aynı dosya birden fazla kez karantinaya alınmış olabilir, bu yüzden benzersiz değil.
        modelBuilder.Entity<QuarantineItem>().HasIndex(x => x.FileHash);
    }
}
