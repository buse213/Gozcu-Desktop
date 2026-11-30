using Gozcu.Detection;
using Gozcu.Detection.Models;

namespace Gozcu.Tests;

public sealed class HookAndCaptureDetectorTests
{
    [Fact]
    public void Evaluate_IgnoresTrustedProcessName()
    {
        HookAndCaptureDetector detector = new();
        ProcessSignalContext[] input =
        [
            new ProcessSignalContext(
                ProcessName: "snippingtool.exe",
                FilePath: @"C:\Windows\System32\SnippingTool.exe",
                HasKeyboardHookSignal: false,
                HasScreenCaptureSignal: true,
                HasVisibleWindow: false,
                IsDigitallySigned: true,
                IsInRiskyLocation: false)
        ];

        IReadOnlyList<Finding> findings = detector.Evaluate(input);

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_IgnoresSingleSignalWithoutCorroboratingContext()
    {
        HookAndCaptureDetector detector = new();
        ProcessSignalContext[] input =
        [
            new ProcessSignalContext(
                ProcessName: "app.exe",
                FilePath: @"C:\Program Files\App\app.exe",
                HasKeyboardHookSignal: true,
                HasScreenCaptureSignal: false,
                HasVisibleWindow: true,
                IsDigitallySigned: true,
                IsInRiskyLocation: false)
        ];

        IReadOnlyList<Finding> findings = detector.Evaluate(input);

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_DetectsSuspiciousProcessWithCorroboratingSignals()
    {
        HookAndCaptureDetector detector = new();
        ProcessSignalContext[] input =
        [
            new ProcessSignalContext(
                ProcessName: "capture.exe",
                FilePath: @"C:\Users\NEVRA\AppData\Local\Temp\capture.exe",
                HasKeyboardHookSignal: true,
                HasScreenCaptureSignal: true,
                HasVisibleWindow: false,
                IsDigitallySigned: false,
                IsInRiskyLocation: true)
        ];

        IReadOnlyList<Finding> findings = detector.Evaluate(input);

        Finding finding = Assert.Single(findings);
        Assert.Equal("capture.exe", finding.Name);
        Assert.Equal(@"C:\Users\NEVRA\AppData\Local\Temp\capture.exe", finding.Path);
        Assert.True(finding.Score >= 60);
        Assert.False(string.IsNullOrWhiteSpace(finding.Reason));
        Assert.True(finding.Score >= 60);
    }
}