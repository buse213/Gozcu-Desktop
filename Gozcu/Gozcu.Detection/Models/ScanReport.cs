namespace Gozcu.Detection;

/// <summary>Bir taramanın tüm sonucu. JSON'a çevrilip veritabanında saklanacak.</summary>
public sealed class ScanReport
{
    public ScanType ScanType { get; init; }
    public int ScannedFileCount { get; init; }
    public int SkippedDirectoryCount { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public TimeSpan Duration { get; init; }
    public OverallResult Result { get; init; }

    /// <summary>Yönetici yetkisi yoksa true: rapor "sınırlı tarama" notunu gösterir (US-002).</summary>
    public bool IsLimitedScan { get; init; }

    /// <summary>Kullanıcı taramayı yarıda kestiyse true.</summary>
    public bool WasCancelled { get; init; }

    /// <summary>Taramada kullanılan tanım sürümü (US-018).</summary>
    public string DefinitionVersion { get; init; } = "";

    /// <summary>İncelenen toplam öğe sayısı.</summary>
    public int ReviewedCount { get; init; }

    /// <summary>İncelenen ve temiz bulunan (Düşük seviyeli) öğe sayısı.</summary>
    public int CleanCount { get; init; }

    /// <summary>Yalnızca Orta ve üzeri bulgular.</summary>
    public List<Finding> Findings { get; init; } = new();
}