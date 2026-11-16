using Gozcu.Monitor;
using Gozcu.Scanner.ConsentStore;
using Xunit;

namespace Gozcu.Tests.MonitorTests;

/// <summary>Uygulama adı, yol ve önbellek anahtarı üretiminin doğruluğunu sınar.</summary>
public class ErisimKaydiExtensionsTests
{
    [Fact]
    public void Desktop_App_NameIsFileName_AndPathIsFullPath()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Masaustu, @"C:\Program Files\Zoom\bin\Zoom.exe", 1, 0);

        Assert.Equal("Zoom.exe", kayit.GetAppName());
        Assert.Equal(@"C:\Program Files\Zoom\bin\Zoom.exe", kayit.GetAppPath());
    }

    [Fact]
    public void Store_App_NameIsPartBeforeUnderscore_AndHasNoPath()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Kamera, UygulamaTuru.Store, "Microsoft.WindowsCamera_8wekyb3d8bbwe", 1, 0);

        Assert.Equal("Microsoft.WindowsCamera", kayit.GetAppName());
        Assert.Null(kayit.GetAppPath());
    }

    [Fact]
    public void CacheKey_IsCaseInsensitive_AndSeparatesDevices()
    {
        ErisimKaydi a = ErisimKaydiHesaplayici.Olustur(CihazTuru.Kamera, UygulamaTuru.Masaustu, @"C:\A\X.exe", 1, 0);
        ErisimKaydi b = ErisimKaydiHesaplayici.Olustur(CihazTuru.Kamera, UygulamaTuru.Masaustu, @"c:\a\x.EXE", 1, 0);
        ErisimKaydi c = ErisimKaydiHesaplayici.Olustur(CihazTuru.Mikrofon, UygulamaTuru.Masaustu, @"C:\A\X.exe", 1, 0);

        Assert.Equal(a.GetCacheKey(), b.GetCacheKey());
        Assert.NotEqual(a.GetCacheKey(), c.GetCacheKey());
    }
}
