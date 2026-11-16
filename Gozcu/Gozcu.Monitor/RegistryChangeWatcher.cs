using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Gozcu.Monitor;

/// <summary>
/// Kayıt defterini DÖNGÜYLE KONTROL ETMEZ (her saniye bakmak CPU yer).
/// Bunun yerine Windows'a şunu söyler: "Bu anahtarda bir şey değişirse bana haber ver."
/// Windows'un bu özelliği RegNotifyChangeKeyValue fonksiyonudur.
/// Bu fonksiyon .NET'te hazır gelmediği için P/Invoke ile (advapi32.dll'den) çağırırız.
///
/// Çalışma şekli:
///   1) Windows'a "değişirse şu olayı (event) işaretle" deriz  -> Arm()
///   2) Thread uyur; değişiklik OLMADIKÇA hiç CPU harcamaz     -> WaitAny()
///   3) Değişince uyanır, kısa bekler, "Changed" olayını tetikler
///   4) Başa döner
/// </summary>
public sealed class RegistryChangeWatcher : IRegistryChangeWatcher
{
    // --- Windows'tan ödünç alınan fonksiyon (P/Invoke) ---
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern int RegNotifyChangeKeyValue(
        SafeRegistryHandle hKey,          // izlenecek anahtar
        [MarshalAs(UnmanagedType.Bool)] bool bWatchSubtree, // alt anahtarlar da izlensin mi?
        int dwNotifyFilter,               // ne tür değişiklikler?
        SafeWaitHandle hEvent,            // değişince işaretlenecek olay
        [MarshalAs(UnmanagedType.Bool)] bool fAsynchronous); // true = beklemeden dön

    private const int REG_NOTIFY_CHANGE_NAME = 0x1;      // alt anahtar eklendi/silindi
    private const int REG_NOTIFY_CHANGE_LAST_SET = 0x4;  // bir değer değişti (LastUsedTimeStart gibi)
    private const int NotifyFilter = REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET;

    /// <summary>İzlenen ana anahtar (Scanner'daki ConsentStoreOkuyucu ile aynı yol; mikrofon + kamera ikisini de kapsar).</summary>
    private const string WatchedPath =
        @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

    /// <summary>Peş peşe gelen değişiklikleri tek olarak saymak için bekleme (milisaniye).</summary>
    private const int DebounceMilliseconds = 250;

    private readonly object _gate = new();
    private Thread? _thread;
    private ManualResetEvent? _stopEvent;

    public event EventHandler? Changed;
    public event EventHandler<Exception>? Error;

    public void Start()
    {
        lock (_gate)
        {
            if (_thread is not null) return; // Zaten çalışıyor.

            // Anahtarı burada açıyoruz ki yoksa hata hemen Start'ı çağırana ulaşsın.
            RegistryKey key = Registry.CurrentUser.OpenSubKey(WatchedPath)
                ?? throw new InvalidOperationException(
                    "ConsentStore kayıt defteri anahtarı bulunamadı (Windows 10/11 gerekir).");

            var stopEvent = new ManualResetEvent(false);
            _stopEvent = stopEvent;

            // Özel bir iş parçacığı: arayüzü (UI) asla dondurmaz.
            _thread = new Thread(() => Run(key, stopEvent))
            {
                IsBackground = true, // Uygulama kapanınca bu thread uygulamayı tutmasın.
                Name = "Gozcu.RegistryWatcher"
            };
            _thread.Start();
        }
    }

    public void Stop()
    {
        Thread? thread;
        ManualResetEvent? stopEvent;
        lock (_gate)
        {
            thread = _thread;
            stopEvent = _stopEvent;
            _thread = null;
            _stopEvent = null;
        }

        if (thread is null || stopEvent is null) return; // Zaten durmuş.

        stopEvent.Set(); // "Dur" işareti ver; thread uyanıp döngüden çıkar.

        // Stop(), olay işleyicisinin içinden çağrılırsa kendi kendimizi beklememeliyiz (kilitlenir).
        if (thread != Thread.CurrentThread)
        {
            thread.Join(TimeSpan.FromSeconds(3));
            stopEvent.Dispose();
        }
    }

    private void Run(RegistryKey key, ManualResetEvent stopEvent)
    {
        try
        {
            using (key)
            using (var changedEvent = new AutoResetEvent(false))
            {
                var waitHandles = new WaitHandle[] { changedEvent, stopEvent };

                Arm(key, changedEvent);

                while (true)
                {
                    int signaled = WaitHandle.WaitAny(waitHandles); // Burada uyur, CPU harcamaz.
                    if (signaled == 1) break; // 1 = stopEvent -> çık.

                    // ÖNCE yeniden kur ki işlem sürerken olan değişiklikler kaçmasın.
                    Arm(key, changedEvent);

                    // Kısa bekle: Windows çoğu zaman art arda birkaç değişiklik yazar; hepsini tek say.
                    if (stopEvent.WaitOne(DebounceMilliseconds)) break;

                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }
        }
        catch (Exception ex)
        {
            // Thread içindeki yakalanmamış hata tüm uygulamayı çökertir; bu yüzden yakalayıp bildiriyoruz.
            Error?.Invoke(this, ex);
        }
    }

    private static void Arm(RegistryKey key, AutoResetEvent changedEvent)
    {
        int result = RegNotifyChangeKeyValue(
            key.Handle,
            true,                          // alt anahtarlar da izlensin
            NotifyFilter,
            changedEvent.SafeWaitHandle,
            true);                         // beklemeden dön (asenkron)

        if (result != 0) // 0 = başarılı
        {
            throw new Win32Exception(result);
        }
    }
}
