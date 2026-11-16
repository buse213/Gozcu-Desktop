using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Monitor;

/// <summary>
/// "Kamera/mikrofon erişim kayıtlarını ver" işinin sözleşmesi.
///
/// Neden arayüz (interface)? Testlerde gerçek kayıt defteri yerine SAHTE (fake) bir kaynak
/// verebilmek için. Böylece testler bilgisayarınızın gerçek ayarlarına bağlı kalmaz.
/// Gerçek uygulaması: ScannerConsentStoreReader (Scanner'daki hazır okuyucuyu kullanır).
/// </summary>
public interface IConsentStoreReader
{
    /// <summary>Kullanılmış tüm mikrofon ve kamera kayıtlarını döndürür.</summary>
    IReadOnlyList<ErisimKaydi> ReadAll();
}
