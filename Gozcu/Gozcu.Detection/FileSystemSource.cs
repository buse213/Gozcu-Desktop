using Gozcu.Scanner.FullScan;

namespace Gozcu.Detection;

/// <summary>
/// Tam taramanın dosya sistemi kısmı. Testlerde sahtesi verilebilsin diye arayüz.
/// </summary>
public interface IFileSystemSource
{
    Task<FullScanResult> ScanFilesAsync(
        IProgress<FullScanProgress>? progress,
        PauseToken pause,
        CancellationToken cancellationToken);
}

/// <summary>Gerçek uygulama: Gozcu.Scanner'daki FileSystemScanner'ı çağırır.</summary>
public sealed class FileSystemSource : IFileSystemSource
{
    private readonly FileSystemScanner _scanner;
    private readonly FullScanOptions _options;

    public FileSystemSource(FullScanOptions? options = null, Action<string>? log = null)
    {
        _options = options ?? new FullScanOptions();
        _scanner = new FileSystemScanner(log);
    }

    public Task<FullScanResult> ScanFilesAsync(
        IProgress<FullScanProgress>? progress,
        PauseToken pause,
        CancellationToken cancellationToken)
        => _scanner.ScanAsync(_options, progress, pause, cancellationToken);
}