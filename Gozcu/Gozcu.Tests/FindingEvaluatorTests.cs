using Gozcu.Detection;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;
using Xunit;
using static Gozcu.Tests.TestData;

namespace Gozcu.Tests;

public class FindingEvaluatorTests
{
    private readonly FindingEvaluator _evaluator = new(TrustedPublishers);

    [Fact]
    public void Unsigned_process_in_appdata_is_medium()
    {
        var scan = Proc("updater.exe", @"C:\Users\ali\AppData\Roaming\updater.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Medium, finding.Level);
        Assert.Equal(4, finding.Score);                    // imza yok 2 + riskli klasör 2
        Assert.Contains("imza bulunamadı", finding.Reason);
    }

    [Fact]
    public void Unsigned_process_in_program_files_stays_low()
    {
        var scan = Proc("tool.exe", @"C:\Program Files\Tool\tool.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Equal(2, finding.Score);
    }

    [Fact]
    public void Unsigned_process_on_desktop_is_medium()
    {
        var scan = Proc("tool.exe", @"C:\Users\ali\Desktop\tool.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Medium, finding.Level);
        Assert.Equal(4, finding.Score);                    // imza yok 2 + riskli klasör 2
    }

    [Fact]
    public void Trusted_signed_process_is_low_and_marked_safe()
    {
        var scan = Proc("explorer.exe", @"C:\Windows\explorer.exe", SignatureStatus.Valid, MsPublisher);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Equal(0, finding.Score);
        Assert.Contains("muhtemelen güvenli", finding.Reason);
    }

    [Fact]
    public void Unsigned_system_process_name_in_temp_folder_is_high()
    {
        var scan = Proc("svchost.exe", @"C:\Users\ali\AppData\Local\Temp\svchost.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.High, finding.Level);       // 2 + 2 + 4 (ad taklidi) = 8
        Assert.Contains("ad taklidi", finding.Reason);
    }

    [Fact]
    public void System_process_name_in_system32_is_not_called_an_impostor()
    {
        var scan = Proc("svchost.exe", @"C:\Windows\System32\svchost.exe", SignatureStatus.Valid);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.DoesNotContain("ad taklidi", finding.Reason);
    }

    [Fact]
    public void Process_with_unreadable_path_does_not_crash_and_stays_low()
    {
        var scan = Proc("Idle", null, SignatureStatus.Unknown);

        var finding = _evaluator.EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
    }

    [Fact]
    public void Camera_use_right_now_by_unsigned_app_in_appdata_is_high()
    {
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Masaustu,
            @"C:\Users\ali\AppData\Local\rec\rec.exe", SignatureStatus.NotSigned, activeNow: true);

        var finding = _evaluator.EvaluateMediaAccess(scan);

        Assert.Equal(FindingCategory.Camera, finding.Category);
        Assert.Equal("rec.exe", finding.Name);
        Assert.Equal(RiskLevel.High, finding.Level);       // 1 + 1 + 2 + 2 = 6
    }

    [Fact]
    public void Trusted_meeting_app_using_microphone_is_not_suspicious()
    {
        var scan = Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            @"C:\Program Files\Zoom\zoom.exe", SignatureStatus.Valid, Zoom, activeNow: true);

        var finding = _evaluator.EvaluateMediaAccess(scan);

        Assert.Equal(FindingCategory.Audio, finding.Category);
        Assert.Equal(RiskLevel.Low, finding.Level);
    }

    [Fact]
    public void Store_app_using_camera_stays_low()
    {
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Store,
            "Microsoft.WindowsCamera_8wekyb3d8bbwe", SignatureStatus.Unknown, activeNow: true);

        var finding = _evaluator.EvaluateMediaAccess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);        // 1 + 1 = 2
    }

    [Fact]
    public void Unsigned_startup_item_in_temp_is_high_persistence()
    {
        var scan = StartupItem("helper", @"C:\Users\ali\AppData\Local\Temp\helper.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateStartupItem(scan);

        Assert.Equal(FindingCategory.Persistence, finding.Category);
        Assert.Equal(RiskLevel.High, finding.Level);       // 1 + 2 + 2 (imzasız+otomatik) + 2 = 7
    }

    [Fact]
    public void Unsigned_startup_item_gets_the_unsigned_autostart_points()
    {
        const string path = @"C:\Program Files\Tool\helper.exe";

        var unsigned = _evaluator.EvaluateStartupItem(StartupItem("helper", path, SignatureStatus.NotSigned));
        var signed = _evaluator.EvaluateStartupItem(StartupItem("helper", path, SignatureStatus.Valid));

        Assert.Equal(
            signed.Score + ScoringWeights.SignatureNotSigned + ScoringWeights.UnsignedAutoStart,
            unsigned.Score);
        Assert.Contains("İmzasız bir program olduğu halde", unsigned.Reason);
    }

    // ---------- Kartın örnekleri (GOZ-30 checklist) ----------

    [Fact]
    public void Card_example_chrome_signed_by_google_is_low()
    {
        var scan = Proc("chrome.exe", @"C:\Program Files\Google\Chrome\Application\chrome.exe",
            SignatureStatus.Valid, "Google LLC");

        var finding = new FindingEvaluator().EvaluateProcess(scan);   // KnownTrustedPublishers'tan

        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Contains("muhtemelen güvenli", finding.Reason);
    }

    [Fact]
    public void Card_example_unsigned_autostart_service_in_program_files_is_medium()
    {
        var scan = StartupItem("UpdaterService", @"C:\Program Files\Updater\svc.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateStartupItem(scan);

        Assert.Equal(RiskLevel.Medium, finding.Level);     // 1 + 2 + 2 = 5 (kart güncellendi: Orta)
    }

    [Fact]
    public void Unsigned_autostart_service_in_user_folder_is_high()
    {
        var scan = StartupItem("UpdaterService", @"C:\Users\ali\AppData\Roaming\svc.exe", SignatureStatus.NotSigned);

        var finding = _evaluator.EvaluateStartupItem(scan);

        Assert.Equal(RiskLevel.High, finding.Level);       // 1 + 2 + 2 + 2 = 7
    }

    [Fact]
    public void Known_publisher_with_valid_signature_lowers_the_score_by_three()
    {
        const string path = @"C:\Users\ali\AppData\Roaming\Zoom\bin\Zoom.exe";

        var known = _evaluator.EvaluateMediaAccess(Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            path, SignatureStatus.Valid, Zoom, activeNow: true));
        var unknown = _evaluator.EvaluateMediaAccess(Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            path, SignatureStatus.Valid, "Bilinmeyen Yayinci", activeNow: true));

        Assert.Equal(4, unknown.Score);                    // 1 + 1 + 2
        Assert.Equal(1, known.Score);                      // 1 + 1 + 2 - 3
        Assert.Equal(RiskLevel.Low, known.Level);
        Assert.Contains("muhtemelen güvenli", known.Reason);
    }

    [Theory]
    [InlineData(0, RiskLevel.Low)]
    [InlineData(2, RiskLevel.Low)]
    [InlineData(3, RiskLevel.Medium)]
    [InlineData(5, RiskLevel.Medium)]
    [InlineData(6, RiskLevel.High)]
    [InlineData(8, RiskLevel.High)]
    [InlineData(9, RiskLevel.Critical)]
    [InlineData(20, RiskLevel.Critical)]
    public void Score_maps_to_the_expected_level(int score, RiskLevel expected)
    {
        Assert.Equal(expected, FindingEvaluator.LevelFromScore(score));
    }
}

public class OverallResultCalculatorTests
{
    private static Finding F(RiskLevel level) => new Finding { Name = "x", Level = level };

    [Fact]
    public void No_findings_is_clean() =>
        Assert.Equal(OverallResult.Clean, OverallResultCalculator.Calculate(Array.Empty<Finding>()));

    [Fact]
    public void Only_low_findings_is_clean() =>
        Assert.Equal(OverallResult.Clean, OverallResultCalculator.Calculate(new[] { F(RiskLevel.Low) }));

    [Fact]
    public void Medium_is_suspicious() =>
        Assert.Equal(OverallResult.SuspiciousFindings, OverallResultCalculator.Calculate(new[] { F(RiskLevel.Medium) }));

    [Theory]
    [InlineData(RiskLevel.High)]
    [InlineData(RiskLevel.Critical)]
    public void High_or_critical_is_threat(RiskLevel level) =>
        Assert.Equal(OverallResult.ThreatFound, OverallResultCalculator.Calculate(new[] { F(level) }));

    [Fact]
    public void Highest_level_wins()
    {
        var findings = new[] { F(RiskLevel.Medium), F(RiskLevel.High), F(RiskLevel.Low) };
        Assert.Equal(OverallResult.ThreatFound, OverallResultCalculator.Calculate(findings));
    }
}