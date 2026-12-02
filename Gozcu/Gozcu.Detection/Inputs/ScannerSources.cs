using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>İlerlemeyi hemen listeye yazar; iptalde o ana kadarki sonuçlar kaybolmasın diye.</summary>
internal sealed class CollectingProgress<T> : IProgress<T>
{
    private readonly List<T> _items = new();

    public void Report(T value)
    {
        lock (_items) _items.Add(value);
    }

    public IReadOnlyList<T> Snapshot()
    {
        lock (_items) return _items.ToList();
    }
}

/// <summary>ProcessScanner'ı IProcessSource'a bağlar.</summary>
public sealed class ScannerProcessSource : IProcessSource
{
    private readonly ProcessScanner _scanner = new();

    public async Task<IReadOnlyList<ProcessScanResult>> GetProcessesAsync(CancellationToken cancellationToken)
    {
        var collector = new CollectingProgress<ProcessScanResult>();
        try
        {
            return await _scanner.ScanAsync(collector, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // İptal edildi: Scanner'ın o ana kadar bulduklarını geri veriyoruz.
            return collector.Snapshot();
        }
    }
}

/// <summary>StartupScanner'ı IStartupItemSource'a bağlar ve her öğenin imzasını doğrular.</summary>
public sealed class ScannerStartupSource : IStartupItemSource
{
    public Task<IReadOnlyList<StartupScanResult>> GetStartupItemsAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<StartupScanResult>>(() =>
        {
            var verifier = new AuthenticodeVerifier();
            var results = new List<StartupScanResult>();
            try
            {
                foreach (StartupItemInfo item in new StartupScanner().ScanStartupItems())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    results.Add(new StartupScanResult(item, verifier.Verify(item.ExePath)));
                }
            }
            catch (OperationCanceledException)
            {
                // İptal: şimdiye kadar toplananları döndür.
            }
            return results;
        }, cancellationToken);
}

/// <summary>ConsentStoreOkuyucu'yu IMediaAccessSource'a bağlar.</summary>
public sealed class ScannerMediaAccessSource : IMediaAccessSource
{
    public Task<IReadOnlyList<MediaAccessScanResult>> GetMediaAccessAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<MediaAccessScanResult>>(() =>
        {
            var verifier = new AuthenticodeVerifier();
            var results = new List<MediaAccessScanResult>();
            try
            {
                foreach (ErisimKaydi record in new ConsentStoreOkuyucu().TumunuOku())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Masaüstü uygulamasının Ad alanı dosya yoludur, imzası doğrulanabilir.
                    // Store uygulamasında dosya yolu yok; imza "Bilinmiyor" kalır.
                    // GOZ-32: Dosya artık yoksa (kaldırılmış/güncellenmiş program) imza okunamaz; eski kayıt olarak işaretlenir.
                    bool fileMissing = record.Tur == UygulamaTuru.Masaustu && !File.Exists(record.Ad);

                    SignatureResult signature = record.Tur == UygulamaTuru.Masaustu && !fileMissing
                        ? verifier.Verify(record.Ad)
                        : new SignatureResult(SignatureStatus.Unknown, null);

                    results.Add(new MediaAccessScanResult(record, signature, fileMissing));
                }
            }
            catch (OperationCanceledException)
            {
                // İptal: şimdiye kadar toplananları döndür.
            }
            return results;
        }, cancellationToken);
}