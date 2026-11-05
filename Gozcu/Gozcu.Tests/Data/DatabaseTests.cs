using Gozcu.Data;
using Microsoft.Data.Sqlite;
using Xunit; 

namespace Gozcu.Tests.Data;

public class DatabaseTests
{
    [Fact]
    public void Can_write_and_read_a_setting()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"gozcu-test-{Guid.NewGuid()}.db");
        DatabaseInitializer.Initialize(dbFile);
        Assert.True(File.Exists(dbFile));

        using (var db = DatabaseInitializer.Create(dbFile))
        {
            db.AppSettings.Add(new AppSetting { Key = "Theme", Value = "Dark" });
            db.SaveChanges();
        }

        using (var db = DatabaseInitializer.Create(dbFile))
        {
            var setting = db.AppSettings.Find("Theme");
            Assert.NotNull(setting);
            Assert.Equal("Dark", setting!.Value);
        }

        SqliteConnection.ClearAllPools();
        File.Delete(dbFile);
    }
}