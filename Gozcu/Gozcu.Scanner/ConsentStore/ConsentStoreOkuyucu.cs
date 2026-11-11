using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Gozcu.Scanner.ConsentStore;

/// <summary>
/// Windows ConsentStore kayıtlarını okuyup mikrofon/kamera erişim listesi üretir.
/// Sadece OKUR, Kayıt Defteri'nde hiçbir şeyi değiştirmez.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ConsentStoreOkuyucu
{
    private const string TemelYol =
        @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

    /// <summary>Mikrofon ve kamera kayıtlarının hepsini döndürür.</summary>
    public List<ErisimKaydi> TumunuOku()
    {
        var sonuc = new List<ErisimKaydi>();
        sonuc.AddRange(Oku(CihazTuru.Mikrofon, "microphone"));
        sonuc.AddRange(Oku(CihazTuru.Kamera, "webcam"));
        return sonuc;
    }

    private static List<ErisimKaydi> Oku(CihazTuru cihaz, string anahtarAdi)
    {
        var liste = new List<ErisimKaydi>();

        using RegistryKey? kok =
            Registry.CurrentUser.OpenSubKey($@"{TemelYol}\{anahtarAdi}");
        if (kok == null) return liste; // anahtar yoksa boş liste

        // 1) Store uygulamaları: doğrudan alt anahtarlar
        foreach (string ad in kok.GetSubKeyNames())
        {
            if (ad == "NonPackaged") continue;
            EkleKayit(liste, kok, ad, ad, cihaz, UygulamaTuru.Store);
        }

        // 2) Masaüstü uygulamaları: NonPackaged altı, yoldaki # → \
        using RegistryKey? masaustu = kok.OpenSubKey("NonPackaged");
        if (masaustu != null)
        {
            foreach (string ad in masaustu.GetSubKeyNames())
            {
                string gercekYol = ErisimKaydiHesaplayici.YoldanDuzelt(ad);
                EkleKayit(liste, masaustu, ad, gercekYol, cihaz, UygulamaTuru.Masaustu);
            }
        }

        return liste;
    }

    private static void EkleKayit(
        List<ErisimKaydi> liste, RegistryKey ust, string altAnahtarAdi,
        string gosterilecekAd, CihazTuru cihaz, UygulamaTuru tur)
    {
        try
        {
            using RegistryKey? uygulama = ust.OpenSubKey(altAnahtarAdi);
            if (uygulama == null) return;

            long baslangic = LongOku(uygulama, "LastUsedTimeStart");
            long bitis = LongOku(uygulama, "LastUsedTimeStop");

            if (!ErisimKaydiHesaplayici.KullanilmisMi(baslangic, bitis)) return;

            liste.Add(ErisimKaydiHesaplayici.Olustur(
                cihaz, tur, gosterilecekAd, baslangic, bitis));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException
                                      or IOException
                                      or UnauthorizedAccessException)
        {
            // Tek bir bozuk/erişilemeyen kayıt tüm taramayı durdurmasın.
        }
    }

    // REG_QWORD değeri C#'ta long olarak gelir. Yoksa veya başka türdeyse 0.
    private static long LongOku(RegistryKey anahtar, string degerAdi)
        => anahtar.GetValue(degerAdi) is long l ? l : 0;
}
