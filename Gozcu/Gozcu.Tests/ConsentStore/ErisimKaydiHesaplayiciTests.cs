using Gozcu.Scanner.ConsentStore;
using Xunit;

namespace Gozcu.Tests.ConsentStore;

public class ErisimKaydiHesaplayiciTests
{
    // ---------- Yol düzeltme (# -> \) ----------

    [Fact]
    public void YoldanDuzelt_HashIsaretleriniTersBolmeyeCevirir()
    {
        string sonuc = ErisimKaydiHesaplayici.YoldanDuzelt(
            "C:#Program Files#Zoom#bin#Zoom.exe");

        Assert.Equal(@"C:\Program Files\Zoom\bin\Zoom.exe", sonuc);
    }

    [Fact]
    public void YoldanDuzelt_HashYoksa_AdiDegistirmez()
    {
        // Store uygulama adlarında # yoktur
        string ad = "Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe";

        Assert.Equal(ad, ErisimKaydiHesaplayici.YoldanDuzelt(ad));
    }

    // ---------- Tarih çevirme (gerçek değerlerle) ----------

    [Fact]
    public void Olustur_GercekFileTimeDegerleri_DogruTariheCevrilir()
    {
        // Steam kaydı: 29.04.2026 19:58:28 -> 20:28:31 (UTC)
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Masaustu,
            @"C:\Program Files (x86)\Steam\Steam.exe",
            134219663084937243, 134219681112340734);

        Assert.Equal(new DateTime(2026, 4, 29, 19, 58, 28), Saniyeye(kayit.BaslangicUtc));
        Assert.Equal(new DateTime(2026, 4, 29, 20, 28, 31), Saniyeye(kayit.BitisUtc));
        Assert.Equal(DateTimeKind.Utc, kayit.BaslangicUtc!.Value.Kind);
    }

    [Fact]
    public void Olustur_ChromeKaydi_DogruTariheCevrilir()
    {
        // Chrome mikrofon: 20.10.2026 11:01:32 -> 11:17:14 (UTC)
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Masaustu, "chrome.exe",
            134369676923006642, 134369686343570844);

        Assert.Equal(new DateTime(2026, 10, 20, 11, 1, 32), Saniyeye(kayit.BaslangicUtc));
        Assert.Equal(new DateTime(2026, 10, 20, 11, 17, 14), Saniyeye(kayit.BitisUtc));
    }

    // ---------- "Şu an aktif" kuralı ----------

    [Fact]
    public void Olustur_BitisSifirsa_SuAnAktifTrueOlur()
    {
        long simdi = DateTime.UtcNow.ToFileTimeUtc();

        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Store,
            "Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe",
            simdi, 0);

        Assert.True(kayit.SuAnAktif);
        Assert.Null(kayit.BitisUtc);          // bitiş henüz yok
        Assert.NotNull(kayit.BaslangicUtc);
    }

    [Fact]
    public void Olustur_BitisDoluysa_SuAnAktifFalseOlur()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Kamera, UygulamaTuru.Masaustu, "zoom.exe",
            134346420056499376, 134346430897302984);

        Assert.False(kayit.SuAnAktif);
        Assert.NotNull(kayit.BitisUtc);
    }

    [Fact]
    public void Olustur_IkisiDeSifirsa_AktifDegilVeTarihlerNull()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Store, "ornek", 0, 0);

        Assert.False(kayit.SuAnAktif);
        Assert.Null(kayit.BaslangicUtc);
        Assert.Null(kayit.BitisUtc);
    }

    // ---------- Bozuk veri: çökmemeli ----------

    [Fact]
    public void Olustur_AralikDisiSayi_CokmezVeTarihNullOlur()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Mikrofon, UygulamaTuru.Masaustu, "bozuk.exe",
            long.MaxValue, long.MaxValue);

        Assert.Null(kayit.BaslangicUtc);
        Assert.Null(kayit.BitisUtc);
    }

    // ---------- Cihaz ve tür bilgisi korunuyor mu ----------

    [Fact]
    public void Olustur_CihazVeTurBilgisiniKorur()
    {
        ErisimKaydi kayit = ErisimKaydiHesaplayici.Olustur(
            CihazTuru.Kamera, UygulamaTuru.Store, "ornek", 1, 2);

        Assert.Equal(CihazTuru.Kamera, kayit.Cihaz);
        Assert.Equal(UygulamaTuru.Store, kayit.Tur);
        Assert.Equal("ornek", kayit.Ad);
    }

    // ---------- Hiç kullanılmamış uygulamaları ayıklama ----------

    [Theory]
    [InlineData(0, 0, false)]   // izin var, erişim yok -> listeleme
    [InlineData(1, 0, true)]    // başladı, bitmedi (aktif)
    [InlineData(0, 1, true)]
    [InlineData(134219663084937243, 134219681112340734, true)]
    public void KullanilmisMi_DogruKararVerir(long baslangic, long bitis, bool beklenen)
    {
        Assert.Equal(beklenen, ErisimKaydiHesaplayici.KullanilmisMi(baslangic, bitis));
    }

    // Küsurat (100 ns) farkı testi bozmasın diye saniyeye yuvarlar
    private static DateTime Saniyeye(DateTime? d)
    {
        Assert.NotNull(d);
        return new DateTime(d!.Value.Year, d.Value.Month, d.Value.Day,
                            d.Value.Hour, d.Value.Minute, d.Value.Second);
    }
}