using System.Diagnostics;

namespace Gozcu.Detection;

public sealed class QuickScanner
{
    private readonly IProcessSource _processes;
    private readonly IStartupItemSource _startupItems;
    private readonly IMediaAccessSource _mediaAccess;
    private readonly FindingEvaluator _evaluator;
    private readonly string _definitionVersion;
    private readonly bool _isLimitedScan;

    public QuickScanner(
        IProcessSource processes,
        IStartupItemSource startupItems,
        IMediaAccessSource mediaAccess,
        FindingEvaluator evaluator,
        string definitionVersion,
        bool isLimitedScan)
    {
        _processes = processes;
        _startupItems = startupItems;
        _mediaAccess = mediaAccess;
        _evaluator = evaluator;
        _definitionVersion = definitionVersion;
        _isLimitedScan = isLimitedScan;
    }

    public async Task<ScanReport> RunQuickScanAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();

        var findings = new List<Finding>();   // try'ın DİŞINDA: iptalde bile kaybolmasın
        int reviewed = 0;
        int clean = 0;
        int lastPercent = 0;
        bool cancelled = false;

        void Report(int percent, string message)
        {
            lastPercent = percent;
            progress?.Report(new ScanProgress(percent, message));
        }

        void Collect(Finding finding)
        {
            reviewed++;
            if (finding.Level >= RiskLevel.Medium)
                findings.Add(finding);   // Orta ve üzeri = bulgu
            else
                clean++;                 // Düşük = sadece "temiz" sayısı
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Report(0, "Çalışan süreçler inceleniyor...");
            var processes = await _processes.GetProcessesAsync(cancellationToken);
            foreach (var process in processes)
                Collect(_evaluator.EvaluateProcess(process));

            cancellationToken.ThrowIfCancellationRequested();
            Report(40, "Başlangıç öğeleri inceleniyor...");
            var startupItems = await _startupItems.GetStartupItemsAsync(cancellationToken);
            foreach (var item in startupItems)
                Collect(_evaluator.EvaluateStartupItem(item));

            cancellationToken.ThrowIfCancellationRequested();
            Report(70, "Kamera ve mikrofon erişimleri inceleniyor...");
            var mediaAccesses = await _mediaAccess.GetMediaAccessAsync(cancellationToken);
            foreach (var access in mediaAccesses)
                Collect(_evaluator.EvaluateMediaAccess(access));

            // Son aşamada iptal edildiyse "tamamlandı" deme.
            cancellationToken.ThrowIfCancellationRequested();
            Report(100, "Tarama tamamlandı.");
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            Report(lastPercent, "Tarama iptal edildi; o ana kadarki sonuçlar raporlandı.");
        }

        stopwatch.Stop();

        var ordered = findings
            .OrderByDescending(f => f.Level)   // en riskli üstte
            .ThenBy(f => f.Category)
            .ToList();

        return new ScanReport
        {
            ScanType = ScanType.Quick,
            StartedAt = startedAt,
            Duration = stopwatch.Elapsed,
            Result = OverallResultCalculator.Calculate(ordered),
            IsLimitedScan = _isLimitedScan,
            WasCancelled = cancelled,
            DefinitionVersion = _definitionVersion,
            ReviewedCount = reviewed,
            CleanCount = clean,
            Findings = ordered
        };
    }
}