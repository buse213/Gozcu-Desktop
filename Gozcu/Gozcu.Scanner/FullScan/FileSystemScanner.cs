using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Gozcu.Scanner.FullScan;

/// <summary>
/// GOZ-12: Tam taramanın dosya sistemi kısmı.
/// 1) Sayma: hedef uzantılı dosyaları ve toplam boyutu bulur.
/// 2) Özet: her dosyanın SHA-256'sını hesaplar; tahmini süre işlenen bayta göre hesaplanır.
/// İptal edilirse exception fırlatmaz, o ana kadarki sonucu WasCancelled=true ile döner (GOZ-27 ile aynı davranış).
/// </summary>
public sealed class FileSystemScanner
{
    private readonly Action<string>? _log;

    public FileSystemScanner(Action<string>? log = null) => _log = log;

    public async Task<FullScanResult> ScanAsync(
        FullScanOptions options,
        IProgress<FullScanProgress>? progress = null,
        PauseToken pause = default,
        CancellationToken ct = default)
    {
        var result = new FullScanResult();
        var sw = Stopwatch.StartNew();
        TimeSpan? lastReport = null;

        void Report(FullScanProgress p, bool force = false)
        {
            if (progress == null) return;
            if (!force && lastReport != null && sw.Elapsed - lastReport.Value < options.ProgressInterval) return;
            lastReport = sw.Elapsed;
            progress.Report(p);
        }

        try
        {
            // ---------- 1) Sayma ----------
            var targets = new List<(string Path, long Size)>();
            long totalBytes = 0;

            foreach (var root in options.ResolveRoots())
            {
                var stack = new Stack<string>();
                stack.Push(root);

                while (stack.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    await pause.WaitWhilePausedAsync(ct);

                    var dir = stack.Pop();
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        var opts = new EnumerationOptions
                        {
                            IgnoreInaccessible = false,
                            // Junction / symlink döngülerine girmemek için
                            AttributesToSkip = FileAttributes.ReparsePoint
                        };

                        foreach (var f in di.EnumerateFiles("*", opts))
                        {
                            if (!options.Extensions.Contains(f.Extension)) continue;
                            targets.Add((f.FullName, f.Length));
                            totalBytes += f.Length;
                        }

                        foreach (var sub in di.EnumerateDirectories("*", opts))
                            stack.Push(sub.FullName);
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException
                                                  or IOException
                                                  or System.Security.SecurityException)
                    {
                        // Erişilemeyen klasör taramayı durdurmaz.
                        result.SkippedDirectories.Add(dir);
                        _log?.Invoke($"Klasör atlandı: {dir} ({ex.GetType().Name})");
                    }

                    Report(new FullScanProgress(FullScanPhase.Counting, targets.Count, 0, dir, sw.Elapsed, null));
                }
            }

            // ---------- 2) SHA-256 ----------
            long bytesDone = 0;
            var hashingWatch = new Stopwatch(); // duraklatma süresini tahmine katmamak için ayrı sayaç

            for (int i = 0; i < targets.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                await pause.WaitWhilePausedAsync(ct);
                hashingWatch.Start();

                var (path, size) = targets[i];
                var (hash, error) = await ComputeHashAsync(path, size, options, ct);
                result.Files.Add(new ScannedFile(path, size, hash, error));

                bytesDone += size;
                hashingWatch.Stop();

                Report(new FullScanProgress(
                    FullScanPhase.Hashing, i + 1, targets.Count, path, sw.Elapsed,
                    EstimateRemaining(hashingWatch.Elapsed, bytesDone, totalBytes)));
            }

            Report(new FullScanProgress(FullScanPhase.Completed, targets.Count, targets.Count, null,
                sw.Elapsed, TimeSpan.Zero), force: true);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            result.WasCancelled = true; // o ana kadarki Files ve SkippedDirectories korunur
        }

        result.Elapsed = sw.Elapsed;
        return result;
    }

    private async Task<(string? Hash, string? Error)> ComputeHashAsync(
        string path, long size, FullScanOptions options, CancellationToken ct)
    {
        if (options.MaxHashFileSizeBytes > 0 && size > options.MaxHashFileSizeBytes)
            return (null, "Çok büyük, özet atlandı");

        try
        {
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 81920, useAsync: true);
            using var sha = SHA256.Create();
            var bytes = await sha.ComputeHashAsync(fs, ct);
            return (Convert.ToHexString(bytes).ToLowerInvariant(), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Invoke($"Özet hesaplanamadı: {path} ({ex.GetType().Name})");
            return (null, ex is UnauthorizedAccessException ? "Erişim reddedildi" : "Dosya kilitli / okunamadı");
        }
    }

    public static TimeSpan? EstimateRemaining(TimeSpan activeElapsed, long bytesDone, long totalBytes)
    {
        if (bytesDone <= 0 || activeElapsed.TotalSeconds < 1) return null; // ilk saniyede tahmin güvenilmez
        var bytesPerSec = bytesDone / activeElapsed.TotalSeconds;
        var remaining = Math.Max(0, totalBytes - bytesDone);
        return TimeSpan.FromSeconds(remaining / bytesPerSec);
    }
}