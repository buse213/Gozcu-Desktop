namespace Gozcu.Detection;

public static class OverallResultCalculator
{
    /// <summary>En yüksek seviye: Düşük/yok = Temiz, Orta = Şüpheli, Yüksek/Kritik = Tehdit.</summary>
    public static OverallResult Calculate(IEnumerable<Finding> findings)
    {
        RiskLevel highest = findings
            .Select(f => f.Level)
            .DefaultIfEmpty(RiskLevel.Low)   // hiç bulgu yoksa Düşük say
            .Max();

        return highest switch
        {
            RiskLevel.Low => OverallResult.Clean,
            RiskLevel.Medium => OverallResult.SuspiciousFindings,
            _ => OverallResult.ThreatFound
        };
    }
}