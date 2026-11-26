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
            SignatureStatus.Valid => (ScoringWeights.SignatureValid, "Dijital imza geçerli."),
            SignatureStatus.NotSigned => (ScoringWeights.SignatureNotSigned, "Dosyada dijital imza bulunamadı."),
            SignatureStatus.Invalid => (ScoringWeights.SignatureInvalid, "Dijital imza geçersiz."),
            _ => (ScoringWeights.SignatureUnknown, "İmza doğrulanamadı. Dosyanın imzalı olup olmadığı bilinmiyor.")
        };

        RiskLevel level = score switch
        {
            < ScoringWeights.MediumMin => RiskLevel.Low,
            < ScoringWeights.HighMin => RiskLevel.Medium,
            < ScoringWeights.CriticalMin => RiskLevel.High,
            _ => RiskLevel.Critical
        };

        return new RiskResult(score, level, Array.AsReadOnly(new[] { reason }));
    }
}
