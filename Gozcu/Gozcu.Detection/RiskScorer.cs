using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

public enum RiskLevel
{
    Low,
    Medium,
    High,
    Critical
}

public sealed record RiskResult(int Score, RiskLevel Level, IReadOnlyList<string> Reasons);

public static class RiskScorer
{
    public static RiskResult Evaluate(ProcessInfo process, SignatureResult signature)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(signature);

        var (score, reason) = signature.Status switch
        {
            SignatureStatus.Valid => (0, "Dijital imza geçerli."),
            SignatureStatus.NotSigned => (2, "Dosyada dijital imza bulunamadı."),
            SignatureStatus.Invalid => (4, "Dijital imza geçersiz."),
            _ => (0, "İmza doğrulanamadı. Dosyanın imzalı olup olmadığı bilinmiyor.")
        };

        RiskLevel level = score switch
        {
            <= 2 => RiskLevel.Low,
            <= 5 => RiskLevel.Medium,
            <= 8 => RiskLevel.High,
            _ => RiskLevel.Critical
        };

        return new RiskResult(score, level, Array.AsReadOnly(new[] { reason }));
    }
}
