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
    string FileHash = "");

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
            if (!ctx.HasKeyboardHookSignal && !ctx.HasScreenCaptureSignal)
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

            if (ctx.HasKeyboardHookSignal)
            {
                signals.Add("klavye dinleme sinyali");
                reasons.Add("klavye dinleme sinyali tespit edildi");
                score += 25;
            }

            if (ctx.HasScreenCaptureSignal)
            {
                signals.Add("ekran yakalama sinyali");
                reasons.Add("ekran yakalama sinyali tespit edildi");
                score += 25;
            }

            if (!ctx.HasVisibleWindow)
            {
                reasons.Add("görünür penceresi bulunmuyor");
                score += 20;
            }

            if (!ctx.IsDigitallySigned)
            {
                reasons.Add("geçerli dijital imzası bulunmuyor");
                score += 20;
            }

            if (ctx.IsInRiskyLocation)
            {
                reasons.Add("riskli konumda çalışıyor");
                score += 15;
            }

            FindingCategory category = ctx.HasKeyboardHookSignal
                ? FindingCategory.Keyboard
                : FindingCategory.ScreenRecording;

            RiskLevel riskLevel = score >= 60
                ? RiskLevel.High
                : RiskLevel.Medium;

            string signalText = string.Join(" ve ", signals);
            string reasonText = $"{signalText} görüldü; {string.Join(", ", reasons)}.";

            Finding finding = new()
            {
                Name = ctx.ProcessName,
                Path = ctx.FilePath,
                Category = category,
                Reason = reasonText,
                RecommendedAction = "Süreci ve ilgili dosyayı doğrulayın; şüpheli ise karantinaya alın.",
                Score = score
            };

            SetRiskLevel(finding, riskLevel);
            findings.Add(finding);
        }

        return findings;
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