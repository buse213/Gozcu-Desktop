namespace Gozcu.Data.Entities;

/// <summary>Karantinaya alınmış bir dosya (GOZ-17, US-013).</summary>
public sealed class QuarantineItem
{
    public int Id { get; set; }

    /// <summary>Dosyanın karantinadan önceki tam yolu; geri yükleme buraya yapılır.</summary>
    public string OriginalPath { get; set; } = string.Empty;

    /// <summary>Karantina klasöründeki yolu (rastgele ad, .qtn uzantılı).</summary>
    public string QuarantinePath { get; set; } = string.Empty;

    /// <summary>SHA-256 (küçük harf). Geri yüklerken dosyanın değişmediği bununla kontrol edilir.</summary>
    public string FileHash { get; set; } = string.Empty;

    public DateTime QuarantinedAtUtc { get; set; }
    public string? ProcessName { get; set; }
    public string? Reason { get; set; }
}
