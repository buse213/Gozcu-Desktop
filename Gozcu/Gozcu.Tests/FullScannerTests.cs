using Gozcu.Detection;
using Gozcu.Scanner.FullScan;
using Gozcu.Scanner.Models;
using Xunit;
using static Gozcu.Tests.TestData;

namespace Gozcu.Tests;

public class FullScannerTests
{
    // ---------- sahte kaynaklar (QuickScannerTests ile aynı mantık) ----------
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

    /// <summary>Dosya taraması yerine hazır sonuç döner; istenirse iptal simüle eder.</summary>
    private sealed class FakeFileSource : IFileSystemSource
    {
        private readonly int _fileCount;
        private readonly int _skippedDirs;
        private readonly CancellationTokenSource? _cancelDuringScan;

        public FakeFileSource(int fileCount, int skippedDirs = 0, CancellationTokenSource? cancelDuringScan = null)
        {
            _fileCount = fileCount;
            _skippedDirs = skippedDirs;
            _cancelDuringScan = cancelDuringScan;
        }

        public Task<FullScanResult> ScanFilesAsync(
            IProgress<FullScanProgress>? progress, PauseToken pause, CancellationToken ct)
        {
            var result = new FullScanResult();
            for (int i = 0; i < _skippedDirs; i++)
                result.SkippedDirectories.Add($@"C:\kilitli{i}");

            for (int i = 0; i < _fileCount; i++)
            {
                result.Files.Add(new ScannedFile($@"C:\test\f{i}.exe", 10, "abc", null));
                progress?.Report(new FullScanProgress(
                    FullScanPhase.Hashing, i + 1, _fileCount * 2, null, TimeSpan.Zero, null));
            }

            // Gerçek FileSystemScanner gibi: iptalde exception değil, bayrak.
            if (_cancelDuringScan != null)
            {
                _cancelDuringScan.Cancel();
                result.WasCancelled = true;
            }

            return Task.FromResult(result);
        }
    }

    private sealed class SyncProgress<T> : IProgress<T>
    {
        public List<T> Items { get; } = new();
        public void Report(T value) => Items.Add(value);
    }

    // ---------- örnek veriler ----------
    private static readonly ProcessScanResult SuspiciousProcess =
        Proc("updater.exe", @"C:\Users\ali\AppData\Roaming\updater.exe", SignatureStatus.NotSigned);

    private static readonly StartupScanResult SuspiciousService =
        StartupItem("gizli-hizmet", @"C:\Users\ali\AppData\Local\svc\svc.exe", SignatureStatus.NotSigned);

    private static FullScanner CreateScanner(
        IProcessSource? processes = null,
        IStartupItemSource? persistent = null,
        IFileSystemSource? files = null) =>
        new(processes ?? new FakeProcessSource(),
            new FakeStartupSource(),
            persistent ?? new FakeStartupSource(),
            new FakeMediaSource(),
            files ?? new FakeFileSource(0),
            new FindingEvaluator(TrustedPublishers),
            "test-1.0",
            isLimitedScan: false);

    // ---------- testler ----------
    [Fact]
    public async Task Full_scan_includes_services_tasks_and_file_counts()
    {
        var scanner = CreateScanner(
            new FakeProcessSource(SuspiciousProcess),
            new FakeStartupSource(SuspiciousService),
            new FakeFileSource(fileCount: 3, skippedDirs: 1));

        var report = await scanner.RunFullScanAsync();

        Assert.Equal(ScanType.Full, report.ScanType);
        Assert.False(report.WasCancelled);
        Assert.Equal(3, report.ScannedFileCount);
        Assert.Equal(1, report.SkippedDirectoryCount);
        Assert.Contains(report.Findings, f => f.Name.Contains("gizli-hizmet") || f.Name.Contains("svc"));
        Assert.Contains(report.Findings, f => f.Name == "updater.exe");
    }

    [Fact]
    public async Task Cancel_during_file_scan_keeps_earlier_findings_and_files()
    {
        using var cts = new CancellationTokenSource();
        var scanner = CreateScanner(
            new FakeProcessSource(SuspiciousProcess),
            files: new FakeFileSource(fileCount: 2, cancelDuringScan: cts));

        var report = await scanner.RunFullScanAsync(null, default, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.Single(report.Findings);            // süreç aşamasındaki bulgu kaybolmadı
        Assert.Equal(2, report.ScannedFileCount);  // iptale kadar taranan dosyalar raporda
    }

    [Fact]
    public async Task Paused_scan_waits_and_continues_after_resume()
    {
        var pause = new PauseTokenSource();
        pause.Pause();
        var scanner = CreateScanner(files: new FakeFileSource(fileCount: 1));

        var task = scanner.RunFullScanAsync(null, pause.Token);
        await Task.Delay(200);
        Assert.False(task.IsCompleted);

        pause.Resume();
        var report = await task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(report.WasCancelled);
        Assert.Equal(1, report.ScannedFileCount);
    }

    [Fact]
    public async Task Cancel_while_paused_finishes_as_cancelled()
    {
        var pause = new PauseTokenSource();
        pause.Pause();
        using var cts = new CancellationTokenSource();
        var scanner = CreateScanner();

        var task = scanner.RunFullScanAsync(null, pause.Token, cts.Token);
        cts.Cancel();
        var report = await task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Progress_maps_file_phase_between_20_and_99_and_ends_at_100()
    {
        var progress = new SyncProgress<ScanProgress>();
        var scanner = CreateScanner(files: new FakeFileSource(fileCount: 5)); // 5/10 dosya => %50

        await scanner.RunFullScanAsync(progress);

        Assert.Equal(0, progress.Items.First().Percent);
        Assert.Contains(progress.Items, p => p.Percent == 59); // 20 + 50 * 79 / 100
        Assert.Equal(100, progress.Items.Last().Percent);
    }
}
