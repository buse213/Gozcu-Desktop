using System.Reflection;
using Gozcu.Detection.Models;

namespace Gozcu.Detection;

public sealed record ProcessSignalContext(
    string ProcessName,
    string FilePath,
    bool HasKeyboardHookSignal,
    bool HasScreenCaptureSignal,
    bool HasVisibleWindow,
    bool IsDigitallySigned,
    bool IsInRiskyLocation,
    string FileHash = "",
    IReadOnlyCollection<string>? LoadedModules = null,
    IReadOnlyCollection<string>? ImportedApis = null);

public sealed class HookAndCaptureDetector
{
    private static readonly HashSet<string> TrustedProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "osk.exe",
        "tabtip.exe",
        "snippingtool.exe",
        "screenclippinghost.exe",
        "msctf.exe"
    };

    private readonly ITrustStore? _trustStore;

    public HookAndCaptureDetector(ITrustStore? trustStore = null)
    {
        _trustStore = trustStore;
    }

    public IReadOnlyList<Finding> Evaluate(IEnumerable<ProcessSignalContext> processes)
    {
        List<Finding> findings = [];

        foreach (ProcessSignalContext ctx in processes)
        {
            bool hasKeyboardSignal = ctx.HasKeyboardHookSignal || HasKeyboardIndicator(ctx);
            bool hasCaptureSignal = ctx.HasScreenCaptureSignal || HasCaptureIndicator(ctx);

            if (!hasKeyboardSignal && !hasCaptureSignal)
                continue;

            if (TrustedProcessNames.Contains(ctx.ProcessName))
                continue;

            if (!string.IsNullOrWhiteSpace(ctx.FileHash) &&
                _trustStore is not null &&
                IsTrustedHash(_trustStore, ctx.FileHash))
                continue;

            bool hasCorroboratingContext = !ctx.HasVisibleWindow || !ctx.IsDigitallySigned || ctx.IsInRiskyLocation;
            if (!hasCorroboratingContext)
                continue;

            List<string> signals = [];
            List<string> reasons = [];
            int score = 0;

            if (hasKeyboardSignal)
            {
                signals.Add("klavye dinleme");
                reasons.Add("klavye dinleme sinyali bulunuyor");
                score += 25;
            }

            if (hasCaptureSignal)
            {
                signals.Add("ekran yakalama");
                reasons.Add("ekran yakalama sinyali bulunuyor");
                score += 25;
            }

            if (!ctx.HasVisibleWindow)
            {
                reasons.Add("görünür penceresi yok");
                score += 20;
            }

            if (!ctx.IsDigitallySigned)
            {
                reasons.Add("dijital imzası yok");
                score += 20;
            }

            if (ctx.IsInRiskyLocation)
            {
                reasons.Add("riskli konumda çalışıyor");
                score += 15;
            }

            FindingCategory category = hasKeyboardSignal
                ? FindingCategory.Keyboard
                : FindingCategory.ScreenRecording;

            RiskLevel riskLevel = score >= 60
                ? RiskLevel.High
                : RiskLevel.Medium;

            string signalSummary = string.Join(" ve ", signals);
            string reasonText = $"{ctx.ProcessName} ({ctx.FilePath}) için {signalSummary} şüphesi var; {string.Join(", ", reasons)}.";

            Finding finding = new()
            {
                Name = ctx.ProcessName,
                Path = ctx.FilePath,
                Category = category,
                Reason = reasonText,
                RecommendedAction = "Süreci ve dosya konumunu kontrol edin; şüpheli ise karantinaya alın.",
                Score = score
            };

            SetRiskLevel(finding, riskLevel);
            findings.Add(finding);
        }

        return findings;
    }

    private static bool HasKeyboardIndicator(ProcessSignalContext ctx)
    {
        IEnumerable<string> items = (ctx.LoadedModules ?? []).Concat(ctx.ImportedApis ?? []);
        return items.Any(x =>
            x.Contains("SetWindowsHookEx", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("GetAsyncKeyState", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("GetKeyState", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("RawInput", StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasCaptureIndicator(ProcessSignalContext ctx)
    {
        IEnumerable<string> items = (ctx.LoadedModules ?? []).Concat(ctx.ImportedApis ?? []);
        return items.Any(x =>
            x.Contains("BitBlt", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("CopyFromScreen", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("dxgi", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("d3d11", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("GraphicsCapture", StringComparison.OrdinalIgnoreCase));
    }

    private static void SetRiskLevel(Finding finding, RiskLevel riskLevel)
    {
        PropertyInfo? prop = typeof(Finding).GetProperty("RiskLevel")
            ?? typeof(Finding).GetProperty("Level")
            ?? typeof(Finding).GetProperty("RiskLevelLevel");

        if (prop is not null && prop.CanWrite)
        {
            prop.SetValue(finding, riskLevel);
        }
    }

    private static bool IsTrustedHash(ITrustStore trustStore, string fileHash)
    {
        Type type = trustStore.GetType();
        MethodInfo? method = type.GetMethod("IsTrustedAsync") ?? type.GetMethod("IsTrusted");
        if (method is null)
            return false;

        object? result = method.Invoke(trustStore, [fileHash]);
        if (result is Task<bool> boolTask)
            return boolTask.GetAwaiter().GetResult();

        return result is bool b && b;
    }
}
