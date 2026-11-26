namespace Gozcu.Data.Entities;

/// <summary>Kullanıcının "Güvenilir İşaretle" dediği bir dosya (GOZ-16, US-013).</summary>
public sealed class TrustedItem
{
    public int Id { get; set; }

    /// <summary>Eşleşme bu alanla yapılır (küçük harfli SHA-256). Benzersizdir.</summary>
    public string FileHash { get; set; } = string.Empty;

    /// <summary>Bilgi amaçlı: işaretlendiği andaki yol.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Bilgi amaçlı: işaretlendiği andaki yayıncı.</summary>
    public string Publisher { get; set; } = string.Empty;

    public DateTime TrustedAtUtc { get; set; }
}
