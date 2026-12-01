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

    private static async Task<(SqliteConnection, GozcuDbContext)> CreateDbAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<GozcuDbContext>().UseSqlite(connection).Options;
        var db = new GozcuDbContext(options);
        await db.Database.MigrateAsync();
        return (connection, db);
    }

    private static ScanReport Report(int day, bool withFinding) => new()
    {
        StartedAt = new DateTimeOffset(2026, 11, day, 10, 0, 0, TimeSpan.Zero),
        Findings = withFinding ? new() { new Finding { Name = "x.exe", Level = RiskLevel.Medium } } : new()
    };

    [Fact]
    public async Task History_is_listed_newest_first_with_labels()
    {
        var (connection, db) = await CreateDbAsync();
        using var _ = connection;
        await using var __ = db;
        var store = new ScanHistoryStore(db);

        await store.SaveAsync(Report(1, withFinding: false));
        await store.SaveAsync(Report(3, withFinding: true));
        await store.SaveAsync(Report(2, withFinding: false));

        var list = await store.GetAllAsync();

        Assert.Equal(new[] { 3, 2, 1 }, list.Select(e => e.StartedAtUtc.Day));
        Assert.True(list[0].HasFindings);
        Assert.False(list[1].HasFindings);
    }

    [Fact]
    public async Task Old_report_is_opened_and_corrupt_json_returns_null()
    {
        var (connection, db) = await CreateDbAsync();
        using var _ = connection;
        await using var __ = db;
        var store = new ScanHistoryStore(db);

        int id = await store.SaveAsync(Report(5, withFinding: true));
        var report = await store.GetReportAsync(id);
        Assert.NotNull(report);
        Assert.Single(report!.Findings);

        var row = await db.ScanHistories.SingleAsync(h => h.Id == id);
        row.ReportJson = "{ bozuk";
        await db.SaveChangesAsync();
        Assert.Null(await store.GetReportAsync(id));

        Assert.Null(await store.GetReportAsync(9999));   // olmayan kayıt
    }

    [Fact]
    public async Task Delete_all_clears_history()
    {
        var (connection, db) = await CreateDbAsync();
        using var _ = connection;
        await using var __ = db;
        var store = new ScanHistoryStore(db);
        await store.SaveAsync(Report(1, withFinding: false));
        await store.SaveAsync(Report(2, withFinding: true));

        int deleted = await store.DeleteAllAsync();

        Assert.Equal(2, deleted);
        Assert.Empty(await store.GetAllAsync());
    }
}