using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Monitor;

/// <summary>
/// GOZ-05'te yazılan Scanner'daki ConsentStoreOkuyucu'yu kullanan GERÇEK kaynak.
/// Kayıt defterini tekrar yazmıyoruz; takımın hazır kodu kullanılıyor (tek doğru kaynak).
/// Okuyucu hem "microphone" hem "webcam" anahtarlarını aynı kuralla okur (GOZ-34).
/// </summary>
public sealed class ScannerConsentStoreReader : IConsentStoreReader
{
    private readonly ConsentStoreOkuyucu _okuyucu = new();

    public IReadOnlyList<ErisimKaydi> ReadAll() => _okuyucu.TumunuOku();
}
