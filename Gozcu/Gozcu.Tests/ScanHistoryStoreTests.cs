using Gozcu.Data;
using Gozcu.Detection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Gozcu.Tests;

public class ScanHistoryStoreTests
{
    [Fact]
    public async Task Saved_report_can_be_read_back_from_history()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<GozcuDbContext>().UseSqlite(connection).Options;
        await using var db = new GozcuDbContext(options);
        await db.Database.MigrateAsync();

        var report = new ScanReport
        {
            ScanType = Gozcu.Detection.ScanType.Quick,
            StartedAt = new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.FromHours(3)),
            Duration = TimeSpan.FromSeconds(30),
            DefinitionVersion = "2026.11.26.1",
            Findings = { new Finding { Name = "test.exe", Level = RiskLevel.Medium } }
        };

        int id = await new ScanHistoryStore(db).SaveAsync(report);

        var row = await db.ScanHistories.SingleAsync(h => h.Id == id);
        Assert.Equal(Gozcu.Data.ScanType.Quick, row.ScanType);
        Assert.True(row.HasFindings);
        Assert.Equal(new DateTime(2026, 11, 30, 11, 0, 0, DateTimeKind.Utc), row.StartedAtUtc);
        Assert.Equal(TimeSpan.FromSeconds(30), row.FinishedAtUtc - row.StartedAtUtc);

        var restored = ScanReportSerializer.FromJson(row.ReportJson!);
        Assert.Equal("2026.11.26.1", restored.DefinitionVersion);
        Assert.Single(restored.Findings);
    }
}