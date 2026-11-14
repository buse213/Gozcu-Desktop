namespace Gozcu.Monitor;

/// <summary>
/// Önbellek (hafıza): "Bu uygulama + donanım çiftini daha önce gördük mü?"
///
/// Mentor geri bildirimi: her değişiklikte her şeyi baştan taramak bilgisayarı yorar.
/// Bu sınıf sayesinde bir uygulama bir kez işlendikten sonra tekrar işlenmez;
/// yalnızca YENİ görülen uygulamalar için iş yapılır. Kullanıcı da aynı uygulama için
/// tekrar tekrar uyarılmaz.
///
/// Birden fazla iş parçacığı (thread) kullanabilir diye "lock" ile korunur.
/// Şimdilik sadece bellekte tutulur (uygulama kapanınca sıfırlanır).
/// Kalıcı hâle getirmek (SQLite) Gozcu.Data'nın işidir; sonra eklenebilir.
/// </summary>
public sealed class SeenAppCache
{
    private readonly HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public int Count
    {
        get { lock (_gate) return _keys.Count; }
    }

    public bool Contains(string key)
    {
        lock (_gate) return _keys.Contains(key);
    }

    /// <summary>Anahtarı ekler. İlk kez eklendiyse true, zaten varsa false döner.</summary>
    public bool TryAdd(string key)
    {
        lock (_gate) return _keys.Add(key);
    }

    public void Clear()
    {
        lock (_gate) _keys.Clear();
    }
}
