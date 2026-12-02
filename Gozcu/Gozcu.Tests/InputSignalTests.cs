using Gozcu.Detection;
using Gozcu.Scanner;
using Gozcu.Scanner.Models;
using Xunit;

namespace Gozcu.Tests;

/// <summary>GOZ-29: klavye dinleme ve ekran yakalama sinyalleri (import tablosu) ve puanlaması.</summary>
public class InputSignalTests
{
    private sealed class FakeWindowChecker : IWindowChecker
    {
        private readonly bool? _result;
        public FakeWindowChecker(bool? result) => _result = result;
        public bool? HasVisibleWindow(string exePath) => _result;
    }

    private static readonly ImportSignals KeyboardOnly =
        new(new[] { "SetWindowsHookExW", "GetAsyncKeyState" }, Array.Empty<string>());

    private static readonly ImportSignals ScreenOnly =
        new(Array.Empty<string>(), new[] { "BitBlt" });

    private static ProcessScanResult Proc(string name, string path, SignatureStatus status,
        string? publisher, ImportSignals imports) =>
        new(new ProcessInfo(1, name, path), new SignatureResult(status, publisher), imports);

    private static FindingEvaluator Evaluator(bool? hasWindow = true) =>
        new(windowChecker: new FakeWindowChecker(hasWindow));

    // ---------- ImportSignalReader ----------

    [Fact]
    public void Classify_finds_keyboard_and_screen_apis_and_ignores_GetKeyState()
    {
        var signals = ImportSignalReader.Classify(new[]
        {
            "GetKeyState", "CreateFileW", null, "getasynckeystate", "SetWindowsHookExW", "BitBlt"
        });

        Assert.Equal(new[] { "SetWindowsHookExW", "GetAsyncKeyState" }, signals.KeyboardApis);
        Assert.Equal(new[] { "BitBlt" }, signals.ScreenCaptureApis);
    }

    [Fact]
    public void Classify_with_only_common_apis_returns_none()
    {
        var signals = ImportSignalReader.Classify(new[] { "GetKeyState", "LoadLibraryW", "GetProcAddress" });

        Assert.False(signals.HasKeyboard);
        Assert.False(signals.HasScreenCapture);
    }

    [Fact]
    public void Reader_finds_keyboard_signal_in_real_on_screen_keyboard()
    {
        // GOZ-22 ölçümü: osk.exe import tablosunda SetWindowsHookExW var.
        string osk = Path.Combine(Environment.SystemDirectory, "osk.exe");
        if (!File.Exists(osk)) return;

        Assert.True(new ImportSignalReader().Read(osk).HasKeyboard);
    }

    [Fact]
    public void Reader_returns_none_for_missing_or_non_pe_files()
    {
        string text = Path.Combine(Path.GetTempPath(), $"gozcu_{Guid.NewGuid():N}.exe");
        File.WriteAllText(text, "PE degil");
        try
        {
            var reader = new ImportSignalReader();
            Assert.Same(ImportSignals.None, reader.Read(text));
            Assert.Same(ImportSignals.None, reader.Read(@"C:\yok\boyle\bir\dosya.exe"));
            Assert.Same(ImportSignals.None, reader.Read(null));
        }
        finally
        {
            File.Delete(text);
        }
    }

    // ---------- FindingEvaluator ----------

    [Fact]
    public void Unsigned_hidden_keylogger_in_appdata_is_critical_keyboard_finding()
    {
        var scan = Proc("helper.exe", @"C:\Users\ali\AppData\Roaming\helper.exe",
            SignatureStatus.NotSigned, null, KeyboardOnly);

        var finding = Evaluator(hasWindow: false).EvaluateProcess(scan);

        Assert.Equal(FindingCategory.Keyboard, finding.Category);
        // 2 (imzasız) + 2 (riskli klasör) + 3 (klavye) + 2 (pencere yok) = 9
        Assert.Equal(9, finding.Score);
        Assert.Equal(RiskLevel.Critical, finding.Level);
        Assert.Contains("tuşları dinlemeye yarayan", finding.Reason);
        Assert.Contains("SetWindowsHookExW", finding.Reason);
        Assert.Contains("penceresi yok", finding.Reason);
    }

    [Fact]
    public void Real_on_screen_keyboard_signed_by_microsoft_is_not_flagged()
    {
        var scan = Proc("osk.exe", @"C:\Windows\System32\osk.exe",
            SignatureStatus.Valid, "Microsoft Windows", KeyboardOnly);

        var finding = Evaluator(hasWindow: false).EvaluateProcess(scan);

        Assert.Equal(RiskLevel.Low, finding.Level);
        Assert.Equal(FindingCategory.Other, finding.Category);
        Assert.DoesNotContain("tuşları dinlemeye", finding.Reason);
    }

    [Fact]
    public void Fake_on_screen_keyboard_outside_windows_is_flagged()
    {
        // Adı güvenilir araçla aynı ama imzasız ve AppData'da: ada güvenilmez.
        var scan = Proc("osk.exe", @"C:\Users\ali\AppData\Local\osk.exe",
            SignatureStatus.NotSigned, null, KeyboardOnly);

        var finding = Evaluator().EvaluateProcess(scan);

        Assert.Equal(FindingCategory.Keyboard, finding.Category);
        Assert.True(finding.Level >= RiskLevel.High);   // 2 + 2 + 3 = 7
    }

    [Fact]
    public void Signal_alone_without_other_signs_adds_no_points()
    {
        // Geçerli imzalı (ama listede olmayan yayıncı), Program Files'ta, penceresi görünür.
        var scan = Proc("editor.exe", @"C:\Program Files\Editor\editor.exe",
            SignatureStatus.Valid, "Some Vendor Ltd", KeyboardOnly);

        var finding = Evaluator(hasWindow: true).EvaluateProcess(scan);

        Assert.Equal(0, finding.Score);
        Assert.Equal(FindingCategory.Other, finding.Category);
    }

    [Fact]
    public void Screen_capture_with_invalid_signature_is_screen_recording_finding()
    {
        var scan = Proc("rec.exe", @"C:\Program Files\Rec\rec.exe",
            SignatureStatus.Invalid, null, ScreenOnly);

        var finding = Evaluator().EvaluateProcess(scan);

        Assert.Equal(FindingCategory.ScreenRecording, finding.Category);
        Assert.Equal(ScoringWeights.SignatureInvalid + ScoringWeights.ScreenCaptureImports, finding.Score);
        Assert.Contains("Ekran görüntüsü almaya yarayan", finding.Reason);
    }

    [Fact]
    public void Signed_background_service_without_window_is_not_flagged()
    {
        // Ölçümde yanlış alarm: Realtek ses servisi (ses tuşları için klavye işlevleri, servis olduğu için pencere yok).
        var scan = Proc("RtkAudUService64.exe",
            @"C:\Windows\System32\DriverStore\FileRepository\realtek\RtkAudUService64.exe",
            SignatureStatus.Valid, "Realtek Semiconductor Corp.",
            new ImportSignals(new[] { "SetWindowsHookExW", "RegisterRawInputDevices", "GetRawInputData" },
                              Array.Empty<string>()));

        var finding = Evaluator(hasWindow: false).EvaluateProcess(scan);

        Assert.Equal(0, finding.Score);
        Assert.Equal(FindingCategory.Other, finding.Category);
    }

    [Fact]
    public void Unknown_window_state_is_not_treated_as_hidden()
    {
        var scan = Proc("editor.exe", @"C:\Program Files\Editor\editor.exe",
            SignatureStatus.Valid, "Some Vendor Ltd", KeyboardOnly);

        var finding = Evaluator(hasWindow: null).EvaluateProcess(scan);

        Assert.Equal(0, finding.Score);
    }
}
