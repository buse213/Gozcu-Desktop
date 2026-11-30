using System.Threading;

namespace Gozcu.App
{
    /// <summary>
    /// GOZ-20: Aynı anda yalnızca bir tarama çalışsın (ana pencere ve zamanlanmış tarama ayrı süreçler).
    /// Tarama süresince kilit tutulur; Dispose edilince bırakılır.
    /// Mutex'i alan thread bırakmalı: bu yüzden alma ve bırakma aynı (arayüz) thread'inde yapılır.
    /// </summary>
    internal sealed class ScanLock : IDisposable
    {
        private const string Name = @"Local\Gozcu.App.ScanLock";
        private readonly Mutex _mutex;

        private ScanLock(Mutex mutex) => _mutex = mutex;

        /// <summary>Kilit boştaysa alır; başka bir tarama sürüyorsa null döner (beklemez).</summary>
        public static ScanLock? TryAcquire()
        {
            var mutex = new Mutex(false, Name);
            try
            {
                if (mutex.WaitOne(0))
                    return new ScanLock(mutex);
            }
            catch (AbandonedMutexException)
            {
                // Önceki tarama süreci kilidi bırakmadan kapanmış (ör. çöktü): kilit artık bizde.
                return new ScanLock(mutex);
            }

            mutex.Dispose();
            return null;
        }

        public void Dispose()
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }
}