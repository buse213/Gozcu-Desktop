using Gozcu.Detection;
using Gozcu.Scanner.Models;

namespace Gozcu.Tests.Detection;

public class RiskScorerTests
{
    [Theory]
    [InlineData(SignatureStatus.Valid, 0, RiskLevel.Low, "Dijital imza geçerli.")]
    [InlineData(SignatureStatus.NotSigned, 2, RiskLevel.Low, "Dosyada dijital imza bulunamadı.")]
    [InlineData(SignatureStatus.Invalid, 4, RiskLevel.Medium, "Dijital imza geçersiz.")]
    [InlineData(SignatureStatus.Unknown, 0, RiskLevel.Low,
        "İmza doğrulanamadı. Dosyanın imzalı olup olmadığı bilinmiyor.")]
    public void EvaluatesSignatureStatus(SignatureStatus status, int score, RiskLevel level, string reason)
    {
        var process = new ProcessInfo(42, "Ornek", null);
        var signature = new SignatureResult(status, null);

        RiskResult result = RiskScorer.Evaluate(process, signature);

        Assert.Equal(score, result.Score);
        Assert.Equal(level, result.Level);
        Assert.Equal(reason, Assert.Single(result.Reasons));
    }
}
