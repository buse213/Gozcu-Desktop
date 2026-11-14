using Gozcu.Scanner.ConsentStore;

namespace Gozcu.Monitor;

/// <summary>
/// GOZ-07 / US-016 — Kamera ve mikrofon izleyicisi (ana sınıf).
///
/// Görevi:  Bir uygulama kamera/mikrofonu İLK KEZ kullandığında HardwareAccessDetected olayını üretmek.
/// Görevi DEĞİL: Uyarıyı ekranda göstermek (o, Gozcu.App'in işi).
///
/// Akış:
///   Start()  -> mevcut kayıtlar okunur, eski uygulamalar önbelleğe "tanıdık" diye yazılır (sessizce)
///            -> RegistryChangeWatcher başlar (CPU harcamadan bekler)
///   Kayıt defteri değişince -> Scan() -> önbellekte OLMAYAN kayıt varsa olay üretilir
///   Stop()   -> izleme durur
///
/// Kayıtların okunması ve "şu an aktif mi?" kararı Scanner'daki hazır koddan gelir
/// (ConsentStoreOkuyucu + ErisimKaydiHesaplayici); burada tekrar yazılmadı.
/// </summary>
public sealed class HardwareAccessMonitor : IDisposable
{
    private readonly IConsentStoreReader _reader;
    private readonly IRegistryChangeWatcher _watcher;
    private readonly SeenAppCache _cache;

    private readonly object _stateGate = new(); // Start/Stop durumunu korur
    private readonly object _scanGate = new();  // Aynı anda iki tarama çalışmasın
    private bool _isRunning;
    private bool _isDisposed;

    /// <summary>Gerçek (üretim) kullanım için: Scanner'ın okuyucusu ve gerçek kayıt defteri izleyicisi.</summary>
    public HardwareAccessMonitor()
        : this(new ScannerConsentStoreReader(), new RegistryChangeWatcher(), new SeenAppCache())
    {
    }

    /// <summary>Test için: sahte okuyucu/izleyici verilebilir.</summary>
    public HardwareAccessMonitor(
        IConsentStoreReader reader,
        IRegistryChangeWatcher watcher,
        SeenAppCache? cache = null)
    {
        _reader = reader;
        _watcher = watcher;
        _cache = cache ?? new SeenAppCache();
    }

    /// <summary>
    /// Bir uygulama kamera/mikrofonu ilk kez kullandığında tetiklenir.
    /// DİKKAT: Arka plan iş parçacığından gelir. WPF'te pencereye dokunacaksanız
    /// Dispatcher.Invoke / BeginInvoke ile arayüz iş parçacığına geçin.
    /// </summary>
    public event EventHandler<HardwareAccessEventArgs>? HardwareAccessDetected;

    /// <summary>İzleme sırasında oluşan hatalar (uygulamayı çökertmeden bildirilir).</summary>
    public event EventHandler<Exception>? ErrorOccurred;

    public bool IsRunning
    {
        get { lock (_stateGate) return _isRunning; }
    }

    /// <summary>Önbellekte kaç uygulama/donanım çifti var (bilgi amaçlı).</summary>
    public int KnownAppCount => _cache.Count;

    public void Start()
    {
        lock (_stateGate)
        {
            ThrowIfDisposed();
            if (_isRunning) return; // İkinci kez Start() zararsız.
            _isRunning = true;
        }

        try
        {
            // 1) Başlangıç görüntüsü: geçmişte kullanım yapmış ama şu an kullanılmayan uygulamalar
            //    "tanıdık" sayılır. (Geçmişin incelenmesi Tarayıcı'nın - US-006/007 - işidir.)
            Scan(isBaseline: true);

            // 2) Değişiklik haberlerini dinlemeye başla.
            _watcher.Changed += OnRegistryChanged;
            _watcher.Error += OnWatcherError;
            _watcher.Start();

            // 3) Adım 1 ile adım 2 arasındaki çok kısa boşlukta olmuş bir değişikliği kaçırmamak için
            //    bir kez daha bak. Önbellek sayesinde aynı şey iki kez bildirilmez.
            Scan(isBaseline: false);
        }
        catch
        {
            // Başlatma yarıda kalırsa temiz bir duruma dön, hatayı çağırana ilet.
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        lock (_stateGate)
        {
            if (!_isRunning) return;
            _isRunning = false;
        }

        _watcher.Changed -= OnRegistryChanged;
        _watcher.Error -= OnWatcherError;
        _watcher.Stop();
    }

    /// <summary>
    /// Kayıtları okur, YALNIZCA önbellekte olmayanları işler.
    /// Testlerde doğrudan da çağrılabilir (public).
    /// </summary>
    /// <param name="isBaseline">
    /// true  = ilk görüntü: şu an kullanılmayan eski kayıtlar sessizce önbelleğe yazılır.
    /// false = normal tarama: önbellekte olmayan, kullanılmış her kayıt için olay üretilir.
    /// </param>
    public void Scan(bool isBaseline = false)
    {
        var detections = new List<HardwareAccessEventArgs>();

        lock (_scanGate)
        {
            foreach (ErisimKaydi kayit in _reader.ReadAll())
            {
                // Hiç kullanılmamış kayıt (başlangıç da bitiş de yok): ilgilenme.
                if (kayit.BaslangicUtc is null && kayit.BitisUtc is null) continue;

                string key = kayit.GetCacheKey();
                if (_cache.Contains(key)) continue; // HIZLI YOL: zaten tanıyoruz, hiçbir iş yapma.

                if (isBaseline && !kayit.SuAnAktif)
                {
                    _cache.TryAdd(key); // Eski uygulama: sessizce "tanıdık" yap.
                    continue;
                }

                // Buraya gelen kayıt = bu izleme boyunca İLK KEZ görülen kullanım.
                if (_cache.TryAdd(key))
                {
                    detections.Add(new HardwareAccessEventArgs(
                        kayit.GetAppName(),
                        kayit.GetAppPath(),
                        kayit.Tur == UygulamaTuru.Store,
                        kayit.Cihaz,
                        kayit.SuAnAktif,
                        DateTime.UtcNow));
                }
            }
        }

        // Olayları kilidin DIŞINDA tetikle: dinleyen kod yavaşsa tarama kilitli kalmasın.
        foreach (HardwareAccessEventArgs detection in detections)
        {
            try
            {
                HardwareAccessDetected?.Invoke(this, detection);
            }
            catch (Exception ex)
            {
                // Dinleyicinin hatası izlemeyi öldürmesin.
                ErrorOccurred?.Invoke(this, ex);
            }
        }
    }

    private void OnRegistryChanged(object? sender, EventArgs e)
    {
        if (!IsRunning) return;

        try
        {
            Scan(isBaseline: false);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, ex);
        }
    }

    private void OnWatcherError(object? sender, Exception ex) => ErrorOccurred?.Invoke(this, ex);

    private void ThrowIfDisposed()
    {
        if (_isDisposed) throw new ObjectDisposedException(nameof(HardwareAccessMonitor));
    }

    public void Dispose()
    {
        lock (_stateGate)
        {
            if (_isDisposed) return;
        }

        Stop();

        lock (_stateGate)
        {
            _isDisposed = true;
        }

        (_watcher as IDisposable)?.Dispose();
    }
}
