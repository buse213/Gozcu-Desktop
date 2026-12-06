using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Gozcu.Data;

namespace Gozcu.App
{
    public partial class App : Application
    {
        private const string MutexName = @"Local\Gozcu.App.SingleInstance";
        private const string ShowEventName = @"Local\Gozcu.App.ShowWindow";
        private const string MonitoringSettingKey = "BackgroundMonitoring";   // SettingsWindow (GOZ-10) bu anahtarı yazar
        private const string TrayNoticeSettingKey = "TrayNoticeShown";

        private Mutex? instanceMutex;
        private bool ownsMutex;
        private EventWaitHandle? showEvent;
        private TrayService? tray;
        private ToastService? toast;
        private volatile bool exiting;

        // Arka plan izleme açıkken X programı kapatmaz, tepsiye indirir
        public bool MonitoringEnabled { get; private set; }

        public bool IsExiting => exiting;

        // GOZ-10: GOZ-09 (toast) bu olaya abone olup izleyiciyi başlatır/durdurur
        public event Action<bool>? MonitoringChanged;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Windows kapanırken veya oturum kapanırken program engel olmasın
            SessionEnding += (_, _) => exiting = true;

            // Zamanlanmış tarama (GOZ-20, US-017): pencere açmadan, düşük öncelikle tara, kaydet, gerekirse bildir, kapan.
            // Tek örnek kilidine dokunmaz: ana program açıkken de çalışabilir (aynı anda iki taramayı ScanLock engeller).
            if (HasArgument(e.Args, "-background"))
            {
                _ = RunBackgroundScanAndExitAsync();
                return;
            }

            bool resumeScan = ScanElevation.IsRestart(e.Args);
            if (resumeScan && !ScanElevation.WaitForPreviousInstance(e.Args[1]))
            {
                MessageBox.Show("Önceki Gözcü oturumu kapatılamadı. Lütfen Gözcü'yü yeniden açın.",
                    "Gözcü", MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            bool trayArgument = HasArgument(e.Args, "-tray", "--tray");

            // Tek örnek: ikinci başlatma yeni pencere açmaz, çalışanı öne getirir
            instanceMutex = new Mutex(true, MutexName, out bool createdNew);
            ownsMutex = createdNew;
            if (!createdNew)
            {
                if (!trayArgument)
                    SignalRunningInstance();
                Shutdown();
                return;
            }
            StartShowWindowListener();

            // İlk açılış bilgisi veritabanında (AppSetting tablosu)
            bool firstRunDone = false;
            try
            {
                DatabaseInitializer.Initialize();
                firstRunDone = SettingsStore.Get("FirstRunCompleted") == "true";
            }
            catch (Exception ex)
            {
                AppLog.Write("Veritabanı açılamadı: " + ex.Message);
            }

            if (!firstRunDone)
            {
                var welcome = new WelcomeWindow();
                if (welcome.ShowDialog() != true)
                {
                    Shutdown();
                    return;
                }

                try { SettingsStore.Set("FirstRunCompleted", "true"); }
                catch (Exception ex) { AppLog.Write("Ayar yazılamadı: " + ex.Message); }
            }

            var main = new MainWindow();
            MainWindow = main;

            toast = new ToastService(this);

            // Ayar "true" ise veya -tray ile başlatıldıysa izleme açık sayılır
            SetMonitoringEnabled(trayArgument || ReadMonitoringSetting());

            // GOZ-10: Ayar açıksa Windows açılış kaydını güncel tut (uygulama başka klasöre taşındıysa yol düzelir)
            if (ReadMonitoringSetting())
                AutoStart.Enable();

            // -tray ile başladıysak pencere açmadan tepside bekle
            if (!(firstRunDone && trayArgument))
                ShowMainWindow();

            if (resumeScan)
                _ = main.StartScanAsync(ScanElevation.RestartScanType(e.Args));
        }

        private async Task RunBackgroundScanAndExitAsync()
        {
            AppLog.Write("Zamanlanmış tarama başladı (-background).");
            await BackgroundScanRunner.RunAsync();   // hata fırlatmaz, sorunları log'a yazar
            ExitApplication();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            exiting = true;
            showEvent?.Set();   // dinleyici iş parçacığını serbest bırak
            tray?.Dispose();
            toast?.Dispose();

            if (ownsMutex)
                instanceMutex?.ReleaseMutex();
            instanceMutex?.Dispose();

            base.OnExit(e);
        }

        // SettingsWindow (GOZ-10) ayarı açıp kapatınca bu metodu çağırır
        public void SetMonitoringEnabled(bool enabled)
        {
            MonitoringEnabled = enabled;

            if (enabled)
            {
                if (tray == null)
                {
                    tray = new TrayService();
                    tray.OpenRequested += ShowMainWindow;
                    tray.ExitRequested += ExitApplication;
                }
                tray.Show();
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }
            else
            {
                tray?.Dispose();
                tray = null;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
            }

            // GOZ-10: izleme açıldı veya kapandı, abonelere (GOZ-09) haber ver
            MonitoringChanged?.Invoke(enabled);
        }

        public void ShowMainWindow()
        {
            if (MainWindow == null)
                return;

            MainWindow.Show();
            if (MainWindow.WindowState == WindowState.Minimized)
                MainWindow.WindowState = WindowState.Normal;

            MainWindow.Activate();
            MainWindow.Topmost = true;    // öne getirmek için kısa bir hile
            MainWindow.Topmost = false;
        }

        public void HideMainWindowToTray()
        {
            MainWindow?.Hide();
            ShowTrayNoticeOnce();
        }

        public void ExitApplication()
        {
            exiting = true;
            Shutdown();
        }

        private void ShowTrayNoticeOnce()
        {
            try
            {
                if (SettingsStore.Get(TrayNoticeSettingKey) == "true")
                    return;

                tray?.ShowBalloon("Gözcü",
                    "Gözcü arka planda çalışmaya devam ediyor. Tamamen kapatmak için tepsi simgesine sağ tıklayıp Çıkış'ı seçin.");
                SettingsStore.Set(TrayNoticeSettingKey, "true");
            }
            catch (Exception ex)
            {
                AppLog.Write("Tepsi bildirimi ayarı okunamadı: " + ex.Message);
            }
        }

        private static bool ReadMonitoringSetting()
        {
            try { return SettingsStore.Get(MonitoringSettingKey) == "true"; }
            catch (Exception ex)
            {
                AppLog.Write("İzleme ayarı okunamadı: " + ex.Message);
                return false;
            }
        }

        private static bool HasArgument(string[] args, params string[] names)
            => args.Any(a => names.Any(n => a.Equals(n, StringComparison.OrdinalIgnoreCase)));

        private static void SignalRunningInstance()
        {
            try
            {
                using var handle = EventWaitHandle.OpenExisting(ShowEventName);
                handle.Set();
            }
            catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException)
            {
                AppLog.Write("Çalışan örneğe sinyal gönderilemedi: " + ex.Message);
            }
        }

        // Çalışan örnek, ikinci başlatmadan gelen "pencereni göster" sinyalini bekler
        private void StartShowWindowListener()
        {
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            var listener = new Thread(() =>
            {
                while (!exiting)
                {
                    showEvent.WaitOne();
                    if (exiting)
                        break;

                    try { Dispatcher.Invoke(() => ShowMainWindow()); }
                    catch (Exception) { break; }   // uygulama kapanırken Dispatcher kapanmış olabilir
                }
            })
            {
                IsBackground = true,
                Name = "GozcuShowWindowListener"
            };
            listener.Start();
        }
    }
}