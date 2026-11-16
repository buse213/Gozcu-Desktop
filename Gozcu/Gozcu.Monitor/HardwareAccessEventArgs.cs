using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Monitor;

/// <summary>
/// "Bir uygulama kamera/mikrofonu ilk kez kullandı" olayının taşıdığı bilgi.
/// Monitor yalnızca bu bilgiyi üretir; uyarıyı (toast) göstermek Gozcu.App'in işidir.
/// </summary>
public sealed class HardwareAccessEventArgs : EventArgs
{
    public HardwareAccessEventArgs(
        string appName,
        string? appPath,
        bool isPackagedApp,
        CihazTuru device,
        bool isCurrentlyInUse,
        DateTime detectedAtUtc)
    {
        AppName = appName;
        AppPath = appPath;
        IsPackagedApp = isPackagedApp;
        Device = device;
        IsCurrentlyInUse = isCurrentlyInUse;
        DetectedAtUtc = detectedAtUtc;
    }

    /// <summary>Uygulamanın adı. Örn: "Zoom.exe"</summary>
    public string AppName { get; }

    /// <summary>Dosya yolu (Store uygulamalarında null).</summary>
    public string? AppPath { get; }

    /// <summary>Microsoft Store (paketli) uygulaması mı?</summary>
    public bool IsPackagedApp { get; }

    /// <summary>Mikrofon mu, Kamera mı? (Scanner'ın CihazTuru'su)</summary>
    public CihazTuru Device { get; }

    /// <summary>Bildirimde yazacak Türkçe donanım adı: "Mikrofon" veya "Kamera".</summary>
    public string DeviceDisplayName => Device == CihazTuru.Mikrofon ? "Mikrofon" : "Kamera";

    /// <summary>Olay yakalandığında uygulama hâlâ donanımı kullanıyor muydu?</summary>
    public bool IsCurrentlyInUse { get; }

    public DateTime DetectedAtUtc { get; }
}
