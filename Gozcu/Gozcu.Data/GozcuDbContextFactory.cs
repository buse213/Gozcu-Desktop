using Microsoft.EntityFrameworkCore.Design;
namespace Gozcu.Data;
public class GozcuDbContextFactory : IDesignTimeDbContextFactory<GozcuDbContext>
{
    public GozcuDbContext CreateDbContext(string[] args) => DatabaseInitializer.Create();
}