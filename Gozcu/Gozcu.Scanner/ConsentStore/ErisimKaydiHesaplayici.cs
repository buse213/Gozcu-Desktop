namespace Gozcu.Scanner.ConsentStore;

/// <summary>
/// Kayıt Defteri'nden gelen ham FILETIME sayılarını ErisimKaydi'na çevirir.
/// Registry'ye dokunmaz, bu yüzden kolayca test edilir.
/// </summary>
public static class ErisimKaydiHesaplayici
{
    // Kart kuralı: masaüstü yollarında '\' karakteri '#' olarak saklanır.
    public static string YoldanDuzelt(string anahtarAdi)
        => anahtarAdi.Replace('#', '\\');

    /// <summary>
    /// Uygulama mikrofon/kamerayı hiç kullanmış mı? İkisi de 0 ise "izin var ama erişim yok" demektir.
    /// </summary>
    public static bool KullanilmisMi(long baslangicHam, long bitisHam)
        => baslangicHam > 0 || bitisHam > 0;

    public static ErisimKaydi Olustur(
        CihazTuru cihaz,
        UygulamaTuru tur,
        string ad,
        long baslangicHam,
        long bitisHam)
    {
        // 0 veya geçersiz sayı "zaman yok" demektir.
        DateTime? baslangic = HamdanUtc(baslangicHam);
        DateTime? bitis = HamdanUtc(bitisHam);

        // Kart kuralı: Başlangıç var, bitiş 0 ise => şu an aktif.
        bool aktif = baslangicHam > 0 && bitisHam == 0;

        return new ErisimKaydi
        {
            Cihaz = cihaz,
            Tur = tur,
            Ad = ad,
            BaslangicUtc = baslangic,
            BitisUtc = bitis,
            SuAnAktif = aktif
        };
    }

    // 0 => null. Aralık dışı sayılar da çökmesin diye null döner.
    private static DateTime? HamdanUtc(long ham)
    {
        if (ham <= 0) return null;
        try
        {
            return DateTime.FromFileTimeUtc(ham);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
