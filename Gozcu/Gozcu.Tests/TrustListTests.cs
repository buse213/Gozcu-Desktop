using Gozcu.Data;
using Gozcu.Detection;
using Gozcu.Detection.Models;
using Gozcu.Scanner.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Gozcu.Tests.TestData;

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
        context.Database.Migrate();   // EnsureCreated değil: migration'ın kendisini de test etmiş oluruz
        return (context, dbPath);
    }

    private static void CleanupDb(string dbPath)
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
        catch
        {
            // Dosya kilidi varsa test sonunda yoksayılır
        }
    }

    // ---------- bilinen yayıncılar ----------

    [Theory]
    [InlineData("Microsoft Corporation", true)]
    [InlineData("microsoft windows", true)]
    [InlineData("Unknown Publisher", false)]
    [InlineData(null, false)]
    public void IsKnownPublisher_ReturnsExpectedResult(string? publisher, bool expected)
    {
        Assert.Equal(expected, KnownTrustedPublishers.IsKnownPublisher(publisher));
    }

    // ---------- TrustStore (veritabanı) ----------

    [Fact]
    public async Task MarkAsTrusted_ThenIsTrusted_MatchesByHash_CaseInsensitive()
    {
        var (context, dbPath) = CreateSqliteContext();
        try
        {
            await using var _ = context;
            var store = new TrustStore(context);

            await store.MarkAsTrustedAsync(new TrustedEntry(
                @"C:\Tools\SafeApp.exe", "ABC123HASH", "Safe Publisher", DateTime.UtcNow));

            Assert.True(await store.IsTrustedAsync("abc123hash"));
            Assert.False(await store.IsTrustedAsync("OTHERHASH"));
            Assert.False(await store.IsTrustedAsync(null));
        }
        finally
        {
            CleanupDb(dbPath);
        }
    }

    [Fact]
    public async Task MarkAsTrusted_WithoutHash_Throws()
    {
        var (context, dbPath) = CreateSqliteContext();
        try
        {
            await using var _ = context;
            var store = new TrustStore(context);

            await Assert.ThrowsAsync<ArgumentException>(() => store.MarkAsTrustedAsync(
                new TrustedEntry(@"C:\Tools\NoHash.exe", "", "Pub", DateTime.UtcNow)));
        }
        finally
        {
            CleanupDb(dbPath);
        }
    }

    [Fact]
    public async Task MarkingSameHashTwice_KeepsSingleRow()
    {
        var (context, dbPath) = CreateSqliteContext();
        try
        {
            await using var _ = context;
            var store = new TrustStore(context);

            await store.MarkAsTrustedAsync(new TrustedEntry(@"C:\A\app.exe", "HASH1", "Pub", DateTime.UtcNow));
            await store.MarkAsTrustedAsync(new TrustedEntry(@"C:\B\app.exe", "hash1", "Pub", DateTime.UtcNow));

            var all = await store.GetAllAsync();
            var entry = Assert.Single(all);
            Assert.Equal(@"C:\B\app.exe", entry.FilePath);   // en son yol bilgisi güncellendi
        }
        finally
        {
            CleanupDb(dbPath);
        }
    }

    [Fact]
    public async Task RemoveTrusted_UndoesTheMark()
    {
        var (context, dbPath) = CreateSqliteContext();
        try
        {
            await using var _ = context;
            var store = new TrustStore(context);

            await store.MarkAsTrustedAsync(new TrustedEntry(@"C:\Tools\TempTool.exe", "HASH999", "TempPub", DateTime.UtcNow));
            await store.RemoveTrustedAsync("hash999");

            Assert.False(await store.IsTrustedAsync("HASH999"));
        }
        finally
        {
            CleanupDb(dbPath);
        }
    }

    // ---------- taramaya etkisi (FindingEvaluator) ----------

    [Fact]
    public void Invalid_signature_with_known_publisher_name_is_not_trusted()
    {
        // Sahte: imza geçersiz ama yayıncı adı "Microsoft Corporation".
        var scan = Proc("update.exe", @"C:\Program Files\X\update.exe", SignatureStatus.Invalid, MsPublisher);

        Finding finding = new FindingEvaluator().EvaluateProcess(scan);

        Assert.True(finding.Level >= RiskLevel.Medium);
        Assert.DoesNotContain("güvenilir yayıncı", finding.Reason);
    }

    [Fact]
    public void Valid_signature_from_known_publisher_is_trusted_without_passing_a_list()
    {
        var scan = Proc("app.exe", @"C:\Program Files\X\app.exe", SignatureStatus.Valid, "Google LLC");

        Finding finding = new FindingEvaluator().EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
    }

    [Fact]
    public void User_trusted_file_does_not_warn_again_but_changed_file_does()
    {
        // Geçici klasör \AppData\ altında: imzasız + riskli klasör + başlangıç = Orta seviye.
        string file = Path.Combine(Path.GetTempPath(), $"gozcu_trust_{Guid.NewGuid():N}.exe");
        File.WriteAllText(file, "ilk surum");
        try
        {
            var scan = StartupItem("helper", file, SignatureStatus.NotSigned);
            string hash = FileHash.TryComputeSha256(file)!;

            Finding before = new FindingEvaluator().EvaluateStartupItem(scan);
            Finding trusted = new FindingEvaluator(userTrustedHashes: new[] { hash }).EvaluateStartupItem(scan);

            Assert.True(before.Level >= RiskLevel.Medium);
            Assert.Equal(RiskLevel.Low, trusted.Level);
            Assert.Contains("güvenilir olarak işaretlediniz", trusted.Reason);

            // Dosya değişti (aynı yola başka içerik yazıldı): güven artık geçerli değil.
            File.WriteAllText(file, "degistirilmis surum");
            Finding afterChange = new FindingEvaluator(userTrustedHashes: new[] { hash }).EvaluateStartupItem(scan);
            Assert.True(afterChange.Level >= RiskLevel.Medium);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
