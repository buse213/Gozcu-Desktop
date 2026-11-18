using System;
using Gozcu.Monitor;
using Gozcu.Scanner.ConsentStore;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Gozcu.App
{
    /// <summary>
    /// GOZ-09 / US-016 — Kamera/mikrofon toast bildirimi.
    ///
    /// Görevi:
    ///   1) Arka plan izleme (GOZ-10 ayarı) açılınca Gozcu.Monitor'u başlatmak, kapanınca durdurmak.
    ///   2) Monitor "bir uygulama kamera/mikrofonu ilk kez kullandı" olayı üretince Windows toast'ı göstermek.
    ///   3) Toast'a tıklanınca ana pencereyi açmak (GOZ-08'in ShowMainWindow metodu).
    ///
    /// Monitor yalnızca olayı üretir; uyarıyı göstermek bu sınıfın (yani App'in) işidir.
    /// </summary>
    public sealed class ToastService : IDisposable
    {
        private readonly App app;
        private readonly HardwareAccessMonitor monitor;

        public ToastService(App app)
        {
            this.app = app;

            // Önbellek (SeenAppCache) monitor'un içinde; bu nesne uygulama boyunca yaşadığı için
            // izleme kapatılıp açılsa da aynı uygulama için tekrar uyarı çıkmaz.
            monitor = new HardwareAccessMonitor();
            monitor.HardwareAccessDetected += OnHardwareAccessDetected;
            monitor.ErrorOccurred += (_, ex) => AppLog.Write("Donanım izleyici hatası: " + ex.Message);

            // Toast'a tıklanınca Windows bu olayı ARKA PLAN iş parçacığında tetikler.
            // Pencereye dokunmak için arayüz iş parçacığına (Dispatcher) geçmek gerekir.
            ToastNotificationManagerCompat.OnActivated += _ =>
                app.Dispatcher.BeginInvoke(new Action(() => app.ShowMainWindow()));

            // GOZ-10: ayar açılıp kapanınca App bu olayı tetikler.
            app.MonitoringChanged += OnMonitoringChanged;

            // Nesne, izleme zaten açıkken oluşturulduysa hemen başla.
            if (app.MonitoringEnabled)
                StartMonitoring();

            System.Diagnostics.Debug.WriteLine("[GOZ-09] ToastService olusturuldu. Izleme acik mi: " + app.MonitoringEnabled);

        }

        private void OnMonitoringChanged(bool enabled)
        {
            if (enabled)
                StartMonitoring();
            else
                monitor.Stop();
        }

        private void StartMonitoring()
        {
            try
            {
                monitor.Start(); // İkinci kez çağrılırsa zararsız.
                System.Diagnostics.Debug.WriteLine("[GOZ-09] Monitor baslatildi.");
            }
            catch (Exception ex)
            {
                AppLog.Write("Donanım izleyici başlatılamadı: " + ex.Message);
            }
        }

        // DİKKAT: Bu metot arka plan iş parçacığından çağrılır. Toast göstermek bunun için sorun değil.
        private void OnHardwareAccessDetected(object? sender, HardwareAccessEventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[GOZ-09] Olay geldi: {e.AppName} / {e.DeviceDisplayName}");
                string donanim = e.Device == CihazTuru.Mikrofon ? "mikrofonu" : "kamerayı";

                new ToastContentBuilder()
                    .AddArgument("action", "openWindow")
                    .AddText($"{e.DeviceDisplayName} kullanımı algılandı")
                    .AddText($"{e.AppName} {donanim} kullanmaya başladı.")
                    .Show();
            }
            catch (Exception ex)
            {
                AppLog.Write("Toast gösterilemedi: " + ex.Message);
            }
        }

        public void Dispose()
        {
            app.MonitoringChanged -= OnMonitoringChanged;
            monitor.Dispose();
        }
    }
}