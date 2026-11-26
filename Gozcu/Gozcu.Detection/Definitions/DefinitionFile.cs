using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gozcu.Detection.Definitions;

/// <summary>
/// definitions.json dosyasının C# karşılığı (US-018).
/// Şema: docs/tanim-dosyasi-semasi.md
/// </summary>
public sealed class DefinitionFile
{
    /// <summary>Şema değişirse artar; uygulama tanımadığı şemayı reddeder.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Tanım sürümü, rapora yazılır (ör. "2026.11.26.1").</summary>
    public string Version { get; init; } = "";

    public DateTime CreatedAtUtc { get; init; }

    public List<DefinitionEntry> Definitions { get; init; } = new();

    /// <summary>Bu uygulamanın anladığı şema sürümü.</summary>
    public const int SupportedSchemaVersion = 1;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }   // "Keyboard", "Critical" gibi yazı olarak
    };
}

/// <summary>Bilinen tek bir casus yazılım.</summary>
public sealed class DefinitionEntry
{
    public string Id { get; init; } = "";            // ör. "GZ-0001"
    public string Name { get; init; } = "";          // ör. "ÖrnekKeylogger"
    public string Sha256 { get; init; } = "";        // küçük harfli, 64 karakter
    public FindingCategory Category { get; init; }   // Keyboard, Audio, Camera, ...
    public RiskLevel Level { get; init; }            // Low, Medium, High, Critical
    public string Description { get; init; } = "";   // rapora yazılacak sade Türkçe açıklama
}