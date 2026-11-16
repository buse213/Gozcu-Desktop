using System;
using System.Collections.Generic;
using System.Linq;
using Gozcu.Monitor;
using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Tests.MonitorTests;

/// <summary>Gerçek kayıt defteri yerine, testin istediği kayıtları veren SAHTE kaynak.</summary>
internal sealed class FakeConsentStoreReader : IConsentStoreReader
{
    public List<ErisimKaydi> Entries { get; } = new();

    public IReadOnlyList<ErisimKaydi> ReadAll() => Entries.ToList();
}

/// <summary>"Kayıt defteri değişti" haberini testin elle vermesini sağlayan SAHTE izleyici.</summary>
internal sealed class FakeRegistryChangeWatcher : IRegistryChangeWatcher
{
    public event EventHandler? Changed;
    public event EventHandler<Exception>? Error;

    public int StartCount { get; private set; }
    public int StopCount { get; private set; }
    public bool IsStarted { get; private set; }

    public void Start() { StartCount++; IsStarted = true; }
    public void Stop() { StopCount++; IsStarted = false; }

    /// <summary>Testte "Windows değişiklik haberi verdi" demek için.</summary>
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public void RaiseError(Exception ex) => Error?.Invoke(this, ex);
}

/// <summary>
/// Test kayıtları, Scanner'ın kendi ErisimKaydiHesaplayici.Olustur metoduyla üretilir;
/// böylece "aktif" kuralı (başlangıç var, bitiş 0) gerçek koddakiyle birebir aynı olur.
/// </summary>
internal static class TestData
{
    // Geçerli bir FILETIME sayısı (değeri önemli değil, 0'dan büyük olması yeterli).
    public const long Start = 133_000_000_000_000_000;
    public const long Stop = 133_000_000_100_000_000;

    /// <summary>Şu an kullanımda olan masaüstü uygulaması (bitiş = 0).</summary>
    public static ErisimKaydi InUse(CihazTuru cihaz, string path = @"C:\Tools\Spy.exe")
        => ErisimKaydiHesaplayici.Olustur(cihaz, UygulamaTuru.Masaustu, path, Start, 0);

    /// <summary>Kullanımı bitmiş masaüstü uygulaması (bitiş dolu).</summary>
    public static ErisimKaydi Finished(CihazTuru cihaz, string path = @"C:\Tools\Old.exe")
        => ErisimKaydiHesaplayici.Olustur(cihaz, UygulamaTuru.Masaustu, path, Start, Stop);

    /// <summary>Hiç kullanılmamış kayıt (iki değer de 0).</summary>
    public static ErisimKaydi NeverUsed(CihazTuru cihaz, string path = @"C:\Tools\Never.exe")
        => ErisimKaydiHesaplayici.Olustur(cihaz, UygulamaTuru.Masaustu, path, 0, 0);

    /// <summary>Şu an kullanımda olan Microsoft Store uygulaması.</summary>
    public static ErisimKaydi StoreInUse(CihazTuru cihaz, string packageName = "Microsoft.WindowsCamera_8wekyb3d8bbwe")
        => ErisimKaydiHesaplayici.Olustur(cihaz, UygulamaTuru.Store, packageName, Start, 0);
}
