using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>Bir başlangıç öğesi ve dosyasının imza sonucu.</summary>
public sealed record StartupScanResult(StartupItemInfo Item, SignatureResult Signature);

/// <summary>Bir kamera/mikrofon erişim kaydı ve uygulamasının imza sonucu.</summary>
/// <param name="FileMissing">
/// GOZ-32: Masaüstü uygulamasının dosyası artık diskte yok (program kaldırılmış ya da yeni sürüme
/// güncellenmiş). Windows eski erişim kaydını silmediği için bu durum sık görülür.
/// </param>
public sealed record MediaAccessScanResult(ErisimKaydi Record, SignatureResult Signature, bool FileMissing = false);

public interface IProcessSource
{
    Task<IReadOnlyList<ProcessScanResult>> GetProcessesAsync(CancellationToken cancellationToken);
}

public interface IStartupItemSource
{
    Task<IReadOnlyList<StartupScanResult>> GetStartupItemsAsync(CancellationToken cancellationToken);
}

public interface IMediaAccessSource
{
    Task<IReadOnlyList<MediaAccessScanResult>> GetMediaAccessAsync(CancellationToken cancellationToken);
}