namespace Gozcu.Data.Entities;

public sealed class QuarantineItem
{
public int Id { get; set; }
public string OriginalPath { get; set; } = string.Empty;
public string QuarantinePath { get; set; } = string.Empty;
public string FileHash { get; set; } = string.Empty;
public DateTime QuarantinedAtUtc { get; set; }
public string? ProcessName { get; set; }
public string? Reason { get; set; }
}
