using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gozcu.Detection;

public static class ScanReportSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        // Türkçe karakterler ü gibi kaçış dizilerine dönmesin, veritabanında okunaklı kalsın.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // Enum'lar 2 yerine "High" olarak yazılsın: sonradan enum sırası değişse bile eski raporlar bozulmaz.
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ToJson(ScanReport report) =>
        JsonSerializer.Serialize(report, Options);

    public static ScanReport FromJson(string json) =>
        JsonSerializer.Deserialize<ScanReport>(json, Options)
        ?? throw new JsonException("Rapor JSON'u boş veya geçersiz.");
}