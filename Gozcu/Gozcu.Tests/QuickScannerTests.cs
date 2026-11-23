using Gozcu.Detection;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;
using Xunit;
using static Gozcu.Tests.TestData;

namespace Gozcu.Tests;

public class QuickScannerTests
{
    // ---------- sahte (fake) kaynaklar: gerçek Windows'a gerek yok ----------
    private sealed class FakeProcessSource : IProcessSource
    {
        private readonly IReadOnlyList<ProcessScanResult> _items;
        public FakeProcessSource(params ProcessScanResult[] items) => _items = items;
        public Task<IReadOnlyList<ProcessScanResult>> GetProcessesAsync(CancellationToken ct) =>
            Task.FromResult(_items);
    }

    private sealed class FakeStartupSource : IStartupItemSource
    {
        private readonly IReadOnlyList<StartupScanResult> _items;
        public FakeStartupSource(params StartupScanResult[] items) => _items = items;
        public Task<IReadOnlyList<StartupScanResult>> GetStartupItemsAsync(CancellationToken ct) =>
            Task.FromResult(_items);
    }

    private sealed class FakeMediaSource : IMediaAccessSource
    {
        private readonly IReadOnlyList<MediaAccessScanResult> _items;
        public FakeMediaSource(params MediaAccessScanResult[] items) => _items = items;
        public Task<IReadOnlyList<MediaAccessScanResult>> GetMediaAccessAsync(CancellationToken ct) =>
            Task.FromResult(_items);
    }

    /// <summary>Başlangıç öğelerini okurken kullanıcının İptal'e bastığını simüle eder.</summary>
    private sealed class CancellingStartupSource : IStartupItemSource
    {
        private readonly CancellationTokenSource _cts;
        public CancellingStartupSource(CancellationTokenSource cts) => _cts = cts;

        public Task<IReadOnlyList<StartupScanResult>> GetStartupItemsAsync(CancellationToken ct)
        {
            _cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<StartupScanResult>>(Array.Empty<StartupScanResult>());
        }
    }

    /// <summary>Son aşamada iptal gelir ama kaynak (gerçek köprüler gibi) eldekini döndürür.</summary>
    private sealed class CancellingMediaSource : IMediaAccessSource
    {
        private readonly CancellationTokenSource _cts;
        private readonly IReadOnlyList<MediaAccessScanResult> _items;

        public CancellingMediaSource(CancellationTokenSource cts, params MediaAccessScanResult[] items)
        {
            _cts = cts;
            _items = items;
        }

        public Task<IReadOnlyList<MediaAccessScanResult>> GetMediaAccessAsync(CancellationToken ct)
        {
            _cts.Cancel();
            return Task.FromResult(_items);
        }
    }

    // Progress<T> sonuçları başka bir iş parçacığında gönderir ve testi kararsız yapar; bu yüzden eşzamanlı sürümü.
    private sealed class SyncProgress<T> : IProgress<T>
    {
        public List<T> Items { get; } = new();
        public void Report(T value) => Items.Add(value);
    }

    // ---------- örnek veriler ----------
    private static readonly ProcessScanResult SafeProcess =
        Proc("explorer.exe", @"C:\Windows\explorer.exe", SignatureStatus.Valid, MsPublisher);

    private static readonly ProcessScanResult SuspiciousProcess =
        Proc("updater.exe", @"C:\Users\ali\AppData\Roaming\updater.exe", SignatureStatus.NotSigned);

    private static readonly StartupScanResult SuspiciousStartup =
        StartupItem("helper", @"C:\Users\ali\AppData\Local\Temp\helper.exe", SignatureStatus.NotSigned);

    private static readonly MediaAccessScanResult SafeMeeting =
        Media(CihazTuru.Mikrofon, UygulamaTuru.Masaustu, @"C:\Program Files\Zoom\zoom.exe",
            SignatureStatus.Valid, Zoom, activeNow: true);

    private static readonly MediaAccessScanResult HiddenCamera =
        Media(CihazTuru.Kamera, UygulamaTuru.Masaustu, @"C:\Users\ali\AppData\Local\rec\rec.exe",
            SignatureStatus.NotSigned, activeNow: true);

    private static QuickScanner CreateScanner(
        IProcessSource processes, IStartupItemSource startup, IMediaAccessSource media, bool limited = false) =>
        new(processes, startup, media, new FindingEvaluator(TrustedPublishers), "test-1.0", limited);

    // ---------- testler ----------
    [Fact]
    public async Task Quick_scan_builds_findings_from_processes_startup_and_media()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(SafeProcess, SuspiciousProcess),
            new FakeStartupSource(SuspiciousStartup),
            new FakeMediaSource(SafeMeeting, HiddenCamera));

        var report = await scanner.RunQuickScanAsync(null, CancellationToken.None);

        Assert.Equal(ScanType.Quick, report.ScanType);
        Assert.Equal(5, report.ReviewedCount);
        Assert.Equal(2, report.CleanCount);               // Explorer ve Zoom temiz
        Assert.Equal(3, report.Findings.Count);           // sadece Orta ve üzeri
        Assert.Equal("rec.exe", report.Findings[0].Name); // en riskli (Yüksek) üstte
        Assert.Contains(report.Findings, f => f.Category == FindingCategory.Persistence);
        Assert.Contains(report.Findings, f => f.Category == FindingCategory.Camera);
    }

    [Fact]
    public async Task Low_items_are_counted_as_clean_not_listed_as_findings()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(SafeProcess),
            new FakeStartupSource(),
            new FakeMediaSource(SafeMeeting));

        var report = await scanner.RunQuickScanAsync(null, CancellationToken.None);

        Assert.Empty(report.Findings);
        Assert.Equal(2, report.CleanCount);
        Assert.Equal(OverallResult.Clean, report.Result);
    }

    [Fact]
    public async Task Overall_result_is_suspicious_when_highest_level_is_medium()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(SuspiciousProcess), new FakeStartupSource(), new FakeMediaSource());

        var report = await scanner.RunQuickScanAsync(null, CancellationToken.None);

        Assert.Equal(OverallResult.SuspiciousFindings, report.Result);
    }

    [Fact]
    public async Task Overall_result_is_threat_when_a_high_finding_exists()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(), new FakeStartupSource(), new FakeMediaSource(HiddenCamera));

        var report = await scanner.RunQuickScanAsync(null, CancellationToken.None);

        Assert.Equal(OverallResult.ThreatFound, report.Result);
    }

    [Fact]
    public async Task Cancellation_keeps_findings_collected_so_far()
    {
        using var cts = new CancellationTokenSource();
        var scanner = CreateScanner(
            new FakeProcessSource(SuspiciousProcess),     // bu aşama bitiyor
            new CancellingStartupSource(cts),             // iptal burada geliyor
            new FakeMediaSource(HiddenCamera));           // buna hiç geçilmemeli

        var report = await scanner.RunQuickScanAsync(null, cts.Token);

        Assert.True(report.WasCancelled);
        var finding = Assert.Single(report.Findings);
        Assert.Equal("updater.exe", finding.Name);
        Assert.Equal(OverallResult.SuspiciousFindings, report.Result);
    }

    [Fact]
    public async Task Cancellation_during_last_stage_is_still_reported_as_cancelled_and_keeps_partial_results()
    {
        using var cts = new CancellationTokenSource();
        var scanner = CreateScanner(
            new FakeProcessSource(),
            new FakeStartupSource(),
            new CancellingMediaSource(cts, HiddenCamera));

        var report = await scanner.RunQuickScanAsync(null, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.Single(report.Findings);
    }

    [Fact]
    public async Task Scan_cancelled_before_start_returns_an_empty_cancelled_report()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(SuspiciousProcess), new FakeStartupSource(), new FakeMediaSource());

        var report = await scanner.RunQuickScanAsync(null, new CancellationToken(canceled: true));

        Assert.True(report.WasCancelled);
        Assert.Empty(report.Findings);
    }

    [Fact]
    public async Task Report_carries_limited_flag_and_definition_version()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(), new FakeStartupSource(), new FakeMediaSource(), limited: true);

        var report = await scanner.RunQuickScanAsync(null, CancellationToken.None);

        Assert.True(report.IsLimitedScan);
        Assert.Equal("test-1.0", report.DefinitionVersion);
    }

    [Fact]
    public async Task Progress_starts_at_zero_and_ends_at_one_hundred()
    {
        var progress = new SyncProgress<ScanProgress>();
        var scanner = CreateScanner(
            new FakeProcessSource(SafeProcess), new FakeStartupSource(), new FakeMediaSource());

        await scanner.RunQuickScanAsync(progress, CancellationToken.None);

        Assert.Equal(0, progress.Items.First().Percent);
        Assert.Equal(100, progress.Items.Last().Percent);
    }
}