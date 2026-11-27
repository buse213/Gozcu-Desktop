using Gozcu.Detection;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;
using Xunit;
using static Gozcu.Tests.TestData;

namespace Gozcu.Tests;

/// <summary>
/// GOZ-30: "Penceresi olmadan mikrofon/kamera kullanan +4" kuralının testleri.
/// Gerçek pencere kontrolü yerine, önceden belirlenmiş cevap veren sahte bir kontrolcü kullanıyoruz.
/// </summary>
public class HiddenMediaRuleTests
{
    /// <summary>Sahte pencere kontrolcüsü: true = pencere var, false = yok, null = bilinmiyor.</summary>
    private sealed class FakeWindowChecker : IWindowChecker
    {
        private readonly bool? _answer;
        public FakeWindowChecker(bool? answer) => _answer = answer;
        public bool? HasVisibleWindow(string exePath) => _answer;
    }

    private static FindingEvaluator EvaluatorWith(bool? windowAnswer) =>
        new(TrustedPublishers, null, new FakeWindowChecker(windowAnswer));

    private const string UnsignedAppPath = @"C:\Users\ali\AppData\Local\rec\rec.exe";

    [Fact]
    public void Active_camera_use_without_visible_window_adds_hidden_media_points()
    {
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Masaustu,
            UnsignedAppPath, SignatureStatus.NotSigned, activeNow: true);

        var withWindow = EvaluatorWith(true).EvaluateMediaAccess(scan);
        var withoutWindow = EvaluatorWith(false).EvaluateMediaAccess(scan);

        Assert.Equal(withWindow.Score + ScoringWeights.HiddenMicOrCamera, withoutWindow.Score);
        Assert.Contains("penceresi yokken", withoutWindow.Reason);
    }

    [Fact]
    public void Active_camera_use_with_visible_window_gets_no_extra_points()
    {
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Masaustu,
            UnsignedAppPath, SignatureStatus.NotSigned, activeNow: true);

        var baseline = new FindingEvaluator(TrustedPublishers).EvaluateMediaAccess(scan);
        var withWindow = EvaluatorWith(true).EvaluateMediaAccess(scan);

        Assert.Equal(baseline.Score, withWindow.Score);
        Assert.DoesNotContain("penceresi yokken", withWindow.Reason);
    }

    [Fact]
    public void Unknown_window_state_does_not_apply_the_rule()
    {
        // Pencere durumu okunamazsa (ör. erişim engeli) tahmin yürütmeyiz, yanlış alarmı önleriz.
        var scan = Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            UnsignedAppPath, SignatureStatus.NotSigned, activeNow: true);

        var baseline = new FindingEvaluator(TrustedPublishers).EvaluateMediaAccess(scan);
        var unknown = EvaluatorWith(null).EvaluateMediaAccess(scan);

        Assert.Equal(baseline.Score, unknown.Score);
    }

    [Fact]
    public void Past_access_that_is_not_active_now_does_not_apply_the_rule()
    {
        // Eski bir kayıt için "o sırada pencere var mıydı" bilemeyiz; kural yalnızca şu an aktif olanlara uygulanır.
        var scan = Media(CihazTuru.Kamera, UygulamaTuru.Masaustu,
            UnsignedAppPath, SignatureStatus.NotSigned, activeNow: false);

        var baseline = new FindingEvaluator(TrustedPublishers).EvaluateMediaAccess(scan);
        var noWindow = EvaluatorWith(false).EvaluateMediaAccess(scan);

        Assert.Equal(baseline.Score, noWindow.Score);
    }

    [Fact]
    public void Trusted_meeting_app_without_window_gets_both_rules()
    {
        // Kart: penceresiz +4, tanınan yayıncı -3. İkisi birlikte uygulanır: 1 + 1 + 4 - 3 = 3 (Orta).
        var scan = Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            @"C:\Program Files\Zoom\zoom.exe", SignatureStatus.Valid, Zoom, activeNow: true);

        var finding = EvaluatorWith(false).EvaluateMediaAccess(scan);

        Assert.Equal(3, finding.Score);
        Assert.Equal(RiskLevel.Medium, finding.Level);
        Assert.Contains("penceresi yokken", finding.Reason);
        Assert.Contains("tanınan bir yayıncıya", finding.Reason);
    }
}
