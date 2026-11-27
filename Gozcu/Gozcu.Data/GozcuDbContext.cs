using Gozcu.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

public sealed class GozcuDbContext : DbContext
{
public GozcuDbContext(DbContextOptions<GozcuDbContext> options) : base(options) { }

public DbSet<AppSetting> AppSettings => Set<AppSetting>();
public DbSet<ScanHistory> ScanHistories => Set<ScanHistory>();
public DbSet<TrustedItem> TrustedItems => Set<TrustedItem>();
public DbSet<QuarantineItem> QuarantineItems => Set<QuarantineItem>();
public DbSet<DefinitionSet> DefinitionSets => Set<DefinitionSet>();

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<AppSetting>().HasKey(x => x.Key);

    modelBuilder.Entity<TrustedItem>().HasIndex(x => x.FileHash).IsUnique();

    modelBuilder.Entity<QuarantineItem>().HasIndex(x => x.FileHash);

    modelBuilder.Entity<DefinitionSet>().Property(x => x.Id).ValueGeneratedNever();
}
}
