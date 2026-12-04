namespace Gozcu.Detection;

/// <summary>Taramada bulunan tek bir şüpheli öğe.</summary>
public sealed class Finding
{
    public string Name { get; init; } = "";                 // program adı (örn. updater.exe)
    public string Path { get; init; } = "";                 // dosya yolu
    public FindingCategory Category { get; init; }
    public RiskLevel Level { get; init; }
    public string Reason { get; init; } = "";               // "Neden şüpheli?" (sade Türkçe)
    public string RecommendedAction { get; init; } = "";    // önerilen aksiyon
    public int Score { get; init; }                         // seviyeyi üreten ham puan (testi ve açıklamayı kolaylaştırır)
    public string Publisher { get; init; } = "";            // GOZ-24: imzadaki yayıncı (yoksa boş); yanlış alarm bildiriminde kullanılır
}