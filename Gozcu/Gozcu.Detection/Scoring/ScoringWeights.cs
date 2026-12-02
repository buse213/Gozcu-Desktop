namespace Gozcu.Detection;

/// <summary>
/// Puanlama ağırlıklarının TEK yeri. Bir puanı değiştirmek için sadece burayı düzenleyin.
/// Pozitif sayı = riski artırır, negatif sayı = riski azaltır.
/// </summary>
public static class ScoringWeights
{
    // --- İmza durumuna göre (GOZ-03) ---
    public const int SignatureValid = 0;
    public const int SignatureNotSigned = 2;
    public const int SignatureInvalid = 4;
    public const int SignatureUnknown = 0;   // "doğrulanamadı, imzasız demek değil"

    // --- Konum ve davranış kuralları (GOZ-30, karttaki değerler) ---
    public const int RunsFromUserFolder = 2;        // AppData, Masaüstü, Temp altından çalışıyor
    public const int NameSpoofing = 4;              // Sistem süreci adı ama Windows klasörü dışında (ad taklidi)
    public const int UnsignedAutoStart = 2;         // İmzasız ve açılışta otomatik başlıyor
    public const int HiddenMicOrCamera = 4;         // Penceresi yokken mikrofon/kamera kullanıyor
    public const int TrustedPublisherValidSig = -3; // Tanınan yayıncı ve geçerli imza

    // --- Klavye dinleme ve ekran yakalama (GOZ-29, GOZ-22 kararı) ---
    // Import tablosundaki sinyal TEK BAŞINA puan getirmez: yalnızca başka bir belirti varsa
    // (imzasız/geçersiz imza, riskli klasör, görünür penceresi yok) eklenir.
    // Tanınan yayıncı + geçerli imza (ör. ekran klavyesi osk.exe) hiç eklenmez.
    public const int KeyboardHookImports = 3;           // SetWindowsHookEx, GetAsyncKeyState, RawInput...
    public const int ScreenCaptureImports = 2;          // BitBlt, PrintWindow, DXGI...
    public const int HiddenWindowWithInputSignal = 2;   // sinyal var ve görünür penceresi yok

    // --- Mevcut kodda zaten olan puanlar ---
    public const int AutoStart = 1;                 // Açılışta otomatik başlıyor
    public const int MediaAccessHistory = 1;        // Mikrofon/kamera erişim kaydı var
    public const int ActiveNow = 1;                 // Şu anda mikrofon/kamera kullanıyor

    // --- Seviye sınırları: puan bu değere ulaşırsa o seviyeye girer ---
    public const int MediumMin = 3;     // 0-2 Düşük
    public const int HighMin = 6;       // 3-5 Orta
    public const int CriticalMin = 9;   // 6-8 Yüksek, 9+ Kritik
}
