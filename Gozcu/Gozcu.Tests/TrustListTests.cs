using Gozcu.Data;
using Gozcu.Detection;
using Gozcu.Detection.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Gozcu.Tests;

public class TrustListTests
{
private static (GozcuDbContext Context, string DbPath) CreateSqliteContext()
{
    string dbPath = Path.Combine(Path.GetTempPath(), $"gozcu_trust_test_{Guid.NewGuid():N}.db");
    var options = new DbContextOptionsBuilder<GozcuDbContext>()
        .UseSqlite($"Data Source={dbPath}")
        .Options;

    var context = new GozcuDbContext(options);
    context.Database.EnsureCreated();
    return (context, dbPath);
}

private static void CleanupDb(string dbPath)
{
    try
    {
        if (File.Exists(dbPath))
        {
            File.Delete(dbPath);
        }
    }
    catch
    {
        // Dosya kilidi varsa test sonunda yoksayılır
    }
}

[Theory]
[InlineData("Microsoft Corporation", true)]
[InlineData("microsoft windows", true)]
[InlineData("Unknown Publisher", false)]
[InlineData(null, false)]
public void IsKnownPublisher_ReturnsExpectedResult(string? publisher, bool expected)
{
    bool actual = KnownTrustedPublishers.IsKnownPublisher(publisher);
    Assert.Equal(expected, actual);
}

[Fact]
public async Task MarkAsTrustedAsync_ThenIsTrustedAsync_ReturnsTrue()
{
    var (context, dbPath) = CreateSqliteContext();
    try
    {
        await using var _ = context;
        var store = new TrustStore(context);

        var entry = new TrustedEntry(
            FilePath: @"C:\Tools\SafeApp.exe",
            FileHash: "ABC123HASH",
            Publisher: "Safe Publisher",
            TrustedAtUtc: DateTime.UtcNow);

        await store.MarkAsTrustedAsync(entry);

        bool trustedByHash = await store.IsTrustedAsync(null, "abc123hash", null);
        bool trustedByPath = await store.IsTrustedAsync(@"c:\tools\safeapp.exe", null, null);
        bool unknown = await store.IsTrustedAsync(@"C:\Tools\Other.exe", "OTHERHASH", "Other");

        Assert.True(trustedByHash);
        Assert.True(trustedByPath);
        Assert.False(unknown);
    }
    finally
    {
        CleanupDb(dbPath);
    }
}

[Fact]
public async Task RemoveTrustedAsync_RemovesMatchingEntry()
{
    var (context, dbPath) = CreateSqliteContext();
    try
    {
        await using var _ = context;
        var store = new TrustStore(context);

        await store.MarkAsTrustedAsync(new TrustedEntry(
            @"C:\Tools\TempTool.exe",
            "HASH999",
            "TempPub",
            DateTime.UtcNow));

        await store.RemoveTrustedAsync(@"C:\Tools\TempTool.exe", "HASH999");

        bool stillTrusted = await store.IsTrustedAsync(@"C:\Tools\TempTool.exe", "HASH999", null);
        Assert.False(stillTrusted);
    }
    finally
    {
        CleanupDb(dbPath);
    }
}
}
