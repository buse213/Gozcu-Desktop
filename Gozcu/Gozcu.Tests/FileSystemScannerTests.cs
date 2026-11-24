using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gozcu.Scanner.FullScan;
using Xunit;

namespace Gozcu.Tests;

public sealed class FileSystemScannerTests : IDisposable
{
    private readonly string _root;

    public FileSystemScannerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "gozcu_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "alt", "derin"));

        File.WriteAllText(Path.Combine(_root, "a.exe"), "abc");
        File.WriteAllText(Path.Combine(_root, "b.DLL"), "x");            // büyük harf uzantı da sayılmalı
        File.WriteAllText(Path.Combine(_root, "notlar.txt"), "x");       // sayılmamalı
        File.WriteAllText(Path.Combine(_root, "alt", "c.sys"), "x");
        File.WriteAllText(Path.Combine(_root, "alt", "derin", "d.scr"), "x");
        File.WriteAllText(Path.Combine(_root, "alt", "derin", "resim.png"), "x");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* test temizliği */ }
    }

    private FullScanOptions Options() => new() { Roots = { _root }, ProgressInterval = TimeSpan.Zero };

    [Fact]
    public async Task KucukKlasorde_DogruSayidaDosyaBulur()
    {
        var result = await new FileSystemScanner().ScanAsync(Options());

        Assert.False(result.WasCancelled);
        Assert.Equal(4, result.Files.Count);
    }

    [Fact]
    public async Task Sha256_DogruHesaplanir()
    {
        var result = await new FileSystemScanner().ScanAsync(Options());
        var exe = result.Files.Single(f => f.Path.EndsWith("a.exe"));

        // SHA-256("abc")
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", exe.Sha256);
    }

    [Fact]
    public async Task OlmayanKlasor_TaramayiDurdurmaz()
    {
        var opts = Options();
        opts.Roots.Insert(0, Path.Combine(_root, "yok_boyle_klasor"));

        var result = await new FileSystemScanner().ScanAsync(opts);

        Assert.Single(result.SkippedDirectories);
        Assert.Equal(4, result.Files.Count);
    }

    [Fact]
    public async Task Iptal_KismiSonucDoner_ExceptionFirlatmaz()
    {
        using var cts = new CancellationTokenSource();
        int reports = 0;
        var progress = new SyncProgress<FullScanProgress>(p =>
        {
            if (p.Phase == FullScanPhase.Hashing && ++reports == 2) cts.Cancel();
        });

        var result = await new FileSystemScanner().ScanAsync(Options(), progress, default, cts.Token);

        Assert.True(result.WasCancelled);
        Assert.Equal(2, result.Files.Count); // iptalden önce işlenen 2 dosya korunur
    }

    [Fact]
    public async Task Duraklat_Devam_Calisir()
    {
        var pause = new PauseTokenSource();
        pause.Pause();

        var task = new FileSystemScanner().ScanAsync(Options(), null, pause.Token);
        await Task.Delay(300);
        Assert.False(task.IsCompleted); // duraklatılmışken ilerlemiyor

        pause.Resume();
        var result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(4, result.Files.Count);
    }

    [Fact]
    public async Task DuraklatilmisikenIptal_BeklemedenCikar()
    {
        var pause = new PauseTokenSource();
        pause.Pause();
        using var cts = new CancellationTokenSource();

        var task = new FileSystemScanner().ScanAsync(Options(), null, pause.Token, cts.Token);
        cts.Cancel();

        var result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(result.WasCancelled);
    }

    [Fact]
    public async Task IlerlemeBildirilir_SonundaYuzde100()
    {
        FullScanProgress? last = null;
        var progress = new SyncProgress<FullScanProgress>(p => last = p);

        await new FileSystemScanner().ScanAsync(Options(), progress);

        Assert.NotNull(last);
        Assert.Equal(FullScanPhase.Completed, last!.Phase);
        Assert.Equal(100, last.Percent);
    }

    [Fact]
    public void TahminiSure_HizaGoreHesaplanir()
    {
        // 10 sn'de 100 bayt => 10 bayt/sn, kalan 900 bayt => 90 sn
        var eta = FileSystemScanner.EstimateRemaining(TimeSpan.FromSeconds(10), 100, 1000);
        Assert.Equal(TimeSpan.FromSeconds(90), eta);
    }

    /// <summary>Progress&lt;T&gt; callback'i başka thread'e atar; testte senkron olsun diye.</summary>
    private sealed class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> _onReport;
        public SyncProgress(Action<T> onReport) => _onReport = onReport;
        public void Report(T value) => _onReport(value);
    }
}