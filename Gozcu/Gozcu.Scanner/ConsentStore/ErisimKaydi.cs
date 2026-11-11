namespace Gozcu.Scanner.ConsentStore;

/// <summary>Bir uygulamanın mikrofon/kamera erişim kaydı.</summary>
public enum UygulamaTuru
{
    Masaustu,   // NonPackaged altındaki klasik .exe uygulamaları
    Store       // Microsoft Store (paketli) uygulamaları
}

public enum CihazTuru
{
    Mikrofon,
    Kamera
}

public sealed class ErisimKaydi
{
    public required CihazTuru Cihaz { get; init; }
    public required UygulamaTuru Tur { get; init; }

    /// <summary>Masaüstü için tam dosya yolu, Store için paket adı.</summary>
    public required string Ad { get; init; }

    /// <summary>Erişimin başladığı an (UTC). Bilinmiyorsa null.</summary>
    public DateTime? BaslangicUtc { get; init; }

    /// <summary>Erişimin bittiği an (UTC). Hâlâ kullanıyorsa null.</summary>
    public DateTime? BitisUtc { get; init; }

    /// <summary>Şu an cihazı kullanıyor mu? (Bitiş değeri 0 ise)</summary>
    public bool SuAnAktif { get; init; }
}
