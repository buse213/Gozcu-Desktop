using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Gozcu.Scanner.FullScan;

public enum FullScanPhase
{
    Counting,   // dosyalar sayılıyor (toplam boyut -> tahmini süre için)
    Hashing,    // SHA-256 hesaplanıyor
    Completed
}

public sealed class FullScanOptions
{
    /// <summary>Boş bırakılırsa hazır olan tüm sabit sürücüler taranır.</summary>
    public List<string> Roots { get; set; } = new();

    public HashSet<string> Extensions { get; set; } =
        new(StringComparer.OrdinalIgnoreCase) { ".exe", ".dll", ".scr", ".sys" };

    /// <summary>Bu boyuttan büyük dosyaların özeti hesaplanmaz (0 = sınırsız).</summary>
    public long MaxHashFileSizeBytes { get; set; } = 512L * 1024 * 1024;

    /// <summary>İlerleme bildirimleri arasındaki en kısa süre (UI'ı boğmamak için).</summary>
    public TimeSpan ProgressInterval { get; set; } = TimeSpan.FromMilliseconds(200);

    internal IEnumerable<string> ResolveRoots() =>
        Roots.Count > 0
            ? Roots
            : DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                .Select(d => d.RootDirectory.FullName);
}

public sealed record ScannedFile(
    string Path,
    long SizeBytes,
    string? Sha256,        // null => hesaplanamadı
    string? HashError);    // ör. "Dosya kilitli", "Çok büyük"

public sealed record FullScanProgress(
    FullScanPhase Phase,
    int FilesDone,
    int TotalFiles,
    string? CurrentPath,
    TimeSpan Elapsed,
    TimeSpan? EstimatedRemaining)
{
    public double Percent => TotalFiles == 0 ? 0 : 100.0 * FilesDone / TotalFiles;
}

public sealed class FullScanResult
{
    public List<ScannedFile> Files { get; } = new();
    public List<string> SkippedDirectories { get; } = new();
    public bool WasCancelled { get; set; }
    public TimeSpan Elapsed { get; set; }
}