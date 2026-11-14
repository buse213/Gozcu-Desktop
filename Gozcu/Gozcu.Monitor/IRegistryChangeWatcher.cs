namespace Gozcu.Monitor;

/// <summary>
/// "Kayıt defterinde bir şey değişti" haberini veren bileşenin sözleşmesi.
/// Gerçeği RegistryChangeWatcher; testlerde sahtesi kullanılır.
/// </summary>
public interface IRegistryChangeWatcher
{
    /// <summary>Kayıt defterinde değişiklik olduğunda tetiklenir (arka plan iş parçacığından!).</summary>
    event EventHandler? Changed;

    /// <summary>İzleme sırasında beklenmeyen bir hata olursa tetiklenir.</summary>
    event EventHandler<Exception>? Error;

    void Start();
    void Stop();
}
