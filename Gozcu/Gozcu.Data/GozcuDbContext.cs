using Gozcu.Data.Entities;
using Microsoft.EntityFrameworkCore;
namespace Gozcu.Data;
public class GozcuDbContext : DbContext
{
    public GozcuDbContext(DbContextOptions<GozcuDbContext> options) : base(options) { }
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<ScanHistory> ScanHistories => Set<ScanHistory>();
    public DbSet<TrustedItem> TrustedItems => Set<TrustedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppSetting>().HasKey(x => x.Key);
    }
}
