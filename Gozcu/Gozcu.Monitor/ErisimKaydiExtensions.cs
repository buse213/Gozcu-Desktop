using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Monitor;

/// <summary>
/// ErisimKaydi (Scanner'dan) için Monitor'un ihtiyaç duyduğu küçük yardımcılar.
/// ("Extension method": ErisimKaydi sınıfına dokunmadan ona yeni metotlar eklemenin yolu.)
/// </summary>
public static class ErisimKaydiExtensions
{
    /// <summary>
    /// Önbellekte (hafızada) bu kaydı tanımak için anahtar: aynı uygulama + aynı donanım = aynı anahtar.
    /// Büyük/küçük harf fark etmez.
    /// </summary>
    public static string GetCacheKey(this ErisimKaydi kayit)
        => $"{kayit.Cihaz}|{kayit.Ad.ToLowerInvariant()}";

    /// <summary>Masaüstü uygulamasında dosya yolu, Store uygulamasında null.</summary>
    public static string? GetAppPath(this ErisimKaydi kayit)
        => kayit.Tur == UygulamaTuru.Masaustu ? kayit.Ad : null;

    /// <summary>
    /// Bildirimde göstereceğimiz kısa ad.
    ///   Masaüstü: "C:\Program Files\Zoom\Zoom.exe"                  -> "Zoom.exe"
    ///   Store:    "Microsoft.WindowsCamera_8wekyb3d8bbwe"           -> "Microsoft.WindowsCamera"
    /// </summary>
    public static string GetAppName(this ErisimKaydi kayit)
    {
        string ad = kayit.Ad;

        if (kayit.Tur == UygulamaTuru.Store)
        {
            int altCizgi = ad.IndexOf('_');
            return altCizgi > 0 ? ad[..altCizgi] : ad;
        }

        int sonEgikCizgi = ad.LastIndexOf('\\');
        return sonEgikCizgi >= 0 && sonEgikCizgi < ad.Length - 1 ? ad[(sonEgikCizgi + 1)..] : ad;
    }
}
