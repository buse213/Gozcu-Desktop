using Gozcu.Detection;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;
using Xunit;
using static Gozcu.Tests.TestData;

namespace Gozcu.Tests;

/// <summary>
/// GOZ-32: Yanlış alarm denemesinde (Discord, Teams, Chrome, Edge kurulu bilgisayar) çıkan
/// meşru programlar için yapılan düzeltmelerin testleri. Rapor: docs/yanlis-alarm-raporu.md
/// </summary>
public class FalseAlarmTests
{
    private const string Discord = "Discord Inc.";
    private const string OldDiscordPath = @"C:\Users\buse8\AppData\Local\Discord\app-1.0.9268\Discord.exe";

    private sealed class FakeWindowChecker : IWindowChecker
    {
        private readonly bool? _answer;
        public FakeWindowChecker(bool? answer) => _answer = answer;
        public bool? HasVisibleWindow(string exePath) => _answer;
    }

    // ---------- Silinmiş dosyaya ait eski erişim kaydı ----------

    [Fact]
    public void Old_record_of_deleted_file_is_low_with_note()
    {
        var scan = Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu, OldDiscordPath, SignatureStatus.Unknown)
            with { FileMissing = true };

        var finding = new FindingEvaluator(TrustedPublishers).EvaluateMediaAccess(scan);

        Assert.Equal(ScoringWeights.MediaAccessHistory, finding.Score);
        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Contains("artık yok", finding.Reason);
        Assert.DoesNotContain("klasörde", finding.Reason);
    }

    [Fact]
    public void Same_record_with_existing_file_still_gets_folder_points()
    {
        // Denemedeki ilk durum: dosya varmış gibi değerlendirilince 1 + 2 = 3 (Orta) çıkıyordu.
        var scan = Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu, OldDiscordPath, SignatureStatus.Unknown);

        var finding = new FindingEvaluator(TrustedPublishers).EvaluateMediaAccess(scan);

        Assert.Equal(3, finding.Score);
        Assert.Equal(RiskLevel.Medium, finding.Level);
    }

    [Fact]
    public void Deleted_file_that_is_active_without_window_is_still_flagged()
    {
        // "Dosya yok" kuralı bir kaçış yolu olmamalı: şu an kullanılıyorsa aktif ve penceresiz kuralları geçerli.
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Masaustu, OldDiscordPath, SignatureStatus.Unknown,
            activeNow: true) with { FileMissing = true };

        var finding = new FindingEvaluator(TrustedPublishers, null, new FakeWindowChecker(false))
            .EvaluateMediaAccess(scan);

        Assert.Equal(ScoringWeights.MediaAccessHistory + ScoringWeights.ActiveNow + ScoringWeights.HiddenMicOrCamera,
            finding.Score);
        Assert.True(finding.Level >= RiskLevel.High);
    }

    // ---------- Discord güvenilir yayıncı ----------

    [Fact]
    public void Discord_is_a_known_publisher()
    {
        Assert.True(KnownTrustedPublishers.IsKnownPublisher(Discord));
    }

    [Fact]
    public void Signed_Discord_startup_item_in_AppData_is_low()
    {
        // Açılış +1, AppData +2, tanınan yayıncı -3 = 0
        var scan = StartupItem("Discord", @"C:\Users\buse8\AppData\Local\Discord\Discord.exe",
            SignatureStatus.Valid, Discord);

        var finding = new FindingEvaluator().EvaluateStartupItem(scan);

        Assert.Equal(0, finding.Score);
        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Contains("muhtemelen güvenli", finding.Reason);
    }

    [Fact]
    public void Unsigned_fake_Discord_startup_item_is_still_flagged()
    {
        // Adı Discord ama imzasız: açılış +1, imzasız +2, imzasız açılış +2, AppData +2 = 7 (Yüksek)
        var scan = StartupItem("Discord", @"C:\Users\buse8\AppData\Local\Discord\Discord.exe",
            SignatureStatus.NotSigned);

        var finding = new FindingEvaluator().EvaluateStartupItem(scan);

        Assert.Equal(7, finding.Score);
        Assert.Equal(RiskLevel.High, finding.Level);
    }
}
