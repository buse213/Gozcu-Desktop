using Microsoft.EntityFrameworkCore;
namespace Gozcu.Data;
public static class DatabaseInitializer
{
    public static GozcuDbContext Create(string? dbFile = null)
    {
        var options = new DbContextOptionsBuilder<GozcuDbContext>()
            .UseSqlite($"Data Source={dbFile ?? DbPaths.DatabaseFile}")
            .Options;
        return new GozcuDbContext(options);
    }
    public static void Initialize(string? dbFile = null)
    {
        using var db = Create(dbFile);
        db.Database.Migrate();
    }
}