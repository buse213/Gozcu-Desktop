using Gozcu.Scanner;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>
/// GOZ-12: ServiceAndTaskScanner'ı (hizmetler + zamanlanmış görevler) IStartupItemSource'a bağlar.
/// Tam taramada FullScanner'ın "persistentItems" parametresine verilir. ScannerStartupSource ile aynı yapı.
/// </summary>
public sealed class ScannerPersistentSource : IStartupItemSource
{
    private readonly bool _skipMicrosoftWindowsTasks;

    public ScannerPersistentSource(bool skipMicrosoftWindowsTasks = true)
        => _skipMicrosoftWindowsTasks = skipMicrosoftWindowsTasks;

    /// <summary>Okunamayan kaynaklar (rapor "sınırlı tarama" notu için kullanılabilir).</summary>
    public IReadOnlyList<string> Warnings { get; private set; } = Array.Empty<string>();

    public Task<IReadOnlyList<StartupScanResult>> GetStartupItemsAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<StartupScanResult>>(() =>
        {
            var scanner = new ServiceAndTaskScanner();
            var verifier = new AuthenticodeVerifier();
            var results = new List<StartupScanResult>();
            try
            {
                foreach (StartupItemInfo item in scanner.ScanPersistentItems(_skipMicrosoftWindowsTasks))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    results.Add(new StartupScanResult(item, verifier.Verify(item.ExePath)));
                }
            }
            catch (OperationCanceledException)
            {
                // İptal: şimdiye kadar toplananları döndür.
            }
            Warnings = scanner.Warnings.ToList();
            return results;
        }, cancellationToken);
}