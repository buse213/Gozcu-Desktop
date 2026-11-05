namespace Gozcu.Data;
public enum ScanType { Quick, Full }
public class ScanHistory
{
    public int Id { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public ScanType ScanType { get; set; }
    public bool HasFindings { get; set; }
    public string? ReportJson { get; set; }
}