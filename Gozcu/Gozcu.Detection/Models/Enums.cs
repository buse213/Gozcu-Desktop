namespace Gozcu.Detection;

// DİKKAT: RiskLevel burada YAZILMAZ. RiskScorer.cs içinde zaten var
// (Low, Medium, High, Critical). İkinci bir tane yazarsanız CS0101 hatası alırsınız.

/// <summary>Bulgunun hangi tür izlemeyle ilgili olduğu (rapor bu gruplara göre ayrılır).</summary>
public enum FindingCategory
{
    Keyboard,        // klavye
    Audio,           // ses (mikrofon)
    Camera,          // kamera
    ScreenRecording, // ekran kaydı
    Persistence,     // kalıcı yerleşim (açılışta kendini başlatma)
    Other            // diğer
}

public enum ScanType { Quick, Full }

/// <summary>Raporun en üstte gösterilecek genel sonucu (US-012).</summary>
public enum OverallResult
{
    Clean,              // Temiz
    SuspiciousFindings, // Şüpheli bulgu var
    ThreatFound         // Tehdit bulundu
}