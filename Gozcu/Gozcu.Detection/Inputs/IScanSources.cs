using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>Bir başlangıç öğesi ve dosyasının imza sonucu.</summary>
public sealed record StartupScanResult(StartupItemInfo Item, SignatureResult Signature);

/// <summary>Bir kamera/mikrofon erişim kaydı ve uygulamasının imza sonucu.</summary>
public sealed record MediaAccessScanResult(ErisimKaydi Record, SignatureResult Signature);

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