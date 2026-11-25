namespace Gozcu.Data.Entities;

public sealed class TrustedItem
{
public int Id { get; set; }
public string FilePath { get; set; } = string.Empty;
public string FileHash { get; set; } = string.Empty;
public string Publisher { get; set; } = string.Empty;
public DateTime TrustedAtUtc { get; set; }
}
