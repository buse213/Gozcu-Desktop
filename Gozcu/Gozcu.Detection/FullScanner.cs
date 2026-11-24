using System.Diagnostics;
using Gozcu.Scanner.FullScan;

namespace Gozcu.Detection;

/// <summary>
/// GOZ-12 (US-004): Tam tarama.
/// Hızlı taramadaki her şey + hizmetler ve zamanlanmış görevler + tüm sürücülerdeki dosyalar (SHA-256).
/// Duraklat/devam (PauseToken) ve iptal (CancellationToken) destekler; iptalde o ana kadarki sonuçlar rapora girer.
/// </summary>
public sealed class FullScanner
{
    private readonly IProcessSource _processes;
    private readonly IStartupItemSource _startupItems;
    private readonly IStartupItemSource _persistentItems; // hizmetler + zamanlanmış görevler (ServiceAndTaskScanner)
    private readonly IMediaAccessSource _mediaAccess;
    private readonly IFileSystemSource _fileSystem;
    private readonly FindingEvaluator _evaluator;
    private readonly string _definitionVersion;
    private readonly bool _isLimitedScan;

    public FullScanner(
        IProcessSource processes,
        IStartupItemSource startupItems,
        IStartupItemSource persistentItems,
        IMediaAccessSource mediaAccess,
        IFileSystemSource fileSystem,
        FindingEvaluator evaluator,
        string definitionVersion,
        bool isLimitedScan)
    {
        _processes = processes;
        _startupItems = startupItems;
        _persistentItems = persistentItems;
        _mediaAccess = mediaAccess;
        _fileSystem = fileSystem;
        _evaluator = evaluator;
        _definitionVersion = definitionVersion;
        _isLimitedScan = isLimitedScan;
    }

    // Dosya taraması en uzun süren kısım, yüzdenin çoğunu ona veriyoruz.
    private const int FilesStartPercent = 20;

    public async Task<ScanReport> RunFullScanAsync(
        IProgress<ScanProgress>? progress = null,
        PauseToken pause = default,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();

        var findings = new List<Finding>();   // try'ın DIŞINDA: iptalde bile kaybolmasın
        int reviewed = 0;
        int clean = 0;
        int lastPercent = 0;
        bool cancelled = false;
        FullScanResult? fileResult = null;

        void Report(int percent, string message)
        {
            lastPercent = percent;
            progress?.Report(new ScanProgress(percent, message));
        }

        void Collect(Finding finding)
        {
            reviewed++;
            if (finding.Level >= RiskLevel.Medium)
                findings.Add(finding);
            else
                clean++;
        }

        // Her aşamadan önce: iptal edildi mi, duraklatıldı mı?
        async Task CheckpointAsync()
        {
            cancellationToken.ThrowIfCancellationRequested();
            await pause.WaitWhilePausedAsync(cancellationToken);
        }

        try
        {
            await CheckpointAsync();
            Report(0, "Çalışan süreçler inceleniyor...");
            foreach (var process in await _processes.GetProcessesAsync(cancellationToken))
                Collect(_evaluator.EvaluateProcess(process));

            await CheckpointAsync();
            Report(5, "Başlangıç öğeleri inceleniyor...");
            foreach (var item in await _startupItems.GetStartupItemsAsync(cancellationToken))
                Collect(_evaluator.EvaluateStartupItem(item));

            await CheckpointAsync();
            Report(10, "Hizmetler ve zamanlanmış görevler inceleniyor...");
            foreach (var item in await _persistentItems.GetStartupItemsAsync(cancellationToken))
                Collect(_evaluator.EvaluateStartupItem(item));

            await CheckpointAsync();
            Report(15, "Kamera ve mikrofon erişimleri inceleniyor...");
            foreach (var access in await _mediaAccess.GetMediaAccessAsync(cancellationToken))
                Collect(_evaluator.EvaluateMediaAccess(access));

            await CheckpointAsync();
            Report(FilesStartPercent, "Dosyalar sayılıyor...");
            // Progress<T> değil: o, bildirimleri sonradan başka thread'de gönderir ve
            // "Tarama tamamlandı"dan sonra eski bir yüzde gelebilir. Bu sınıf hemen iletir.
            var fileProgress = new ActionProgress<FullScanProgress>(p => Report(MapFilePercent(p), FileMessage(p)));
            fileResult = await _fileSystem.ScanFilesAsync(fileProgress, pause, cancellationToken);

            // FileSystemScanner iptalde exception fırlatmaz, bayrakla döner.
            if (fileResult.WasCancelled)
                throw new OperationCanceledException(cancellationToken);

            Report(100, "Tarama tamamlandı.");
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            Report(lastPercent, "Tarama iptal edildi; o ana kadarki sonuçlar raporlandı.");
        }

        stopwatch.Stop();

        var ordered = findings
            .OrderByDescending(f => f.Level)
            .ThenBy(f => f.Category)
            .ToList();

        return new ScanReport
        {
            ScanType = ScanType.Full,
            StartedAt = startedAt,
            Duration = stopwatch.Elapsed,
            Result = OverallResultCalculator.Calculate(ordered),
            IsLimitedScan = _isLimitedScan,
            WasCancelled = cancelled,
            DefinitionVersion = _definitionVersion,
            ReviewedCount = reviewed,
            CleanCount = clean,
            Findings = ordered,
            ScannedFileCount = fileResult?.Files.Count ?? 0,
            SkippedDirectoryCount = fileResult?.SkippedDirectories.Count ?? 0
        };
    }

    internal static int MapFilePercent(FullScanProgress p) => p.Phase switch
    {
        FullScanPhase.Counting => FilesStartPercent,
        FullScanPhase.Completed => 99,
        _ => FilesStartPercent + (int)(p.Percent * (99 - FilesStartPercent) / 100.0)
    };

    internal static string FileMessage(FullScanProgress p) => p.Phase switch
    {
        FullScanPhase.Counting => $"Dosyalar sayılıyor... ({p.FilesDone} dosya bulundu)",
        FullScanPhase.Hashing when p.EstimatedRemaining is { } eta =>
            $"Dosyalar inceleniyor: {p.FilesDone}/{p.TotalFiles} · kalan süre ~{FormatEta(eta)}",
        FullScanPhase.Hashing => $"Dosyalar inceleniyor: {p.FilesDone}/{p.TotalFiles}",
        _ => "Dosya taraması bitti."
    };

    private static string FormatEta(TimeSpan t) =>
        t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes} dk" : $"{Math.Max(1, (int)t.TotalSeconds)} sn";

    private sealed class ActionProgress<T> : IProgress<T>
    {
        private readonly Action<T> _onReport;
        public ActionProgress(Action<T> onReport) => _onReport = onReport;
        public void Report(T value) => _onReport(value);
    }
}