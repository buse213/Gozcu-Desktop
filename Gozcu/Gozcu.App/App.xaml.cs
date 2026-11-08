using System;
using System.Linq;
using System.Windows;
using Gozcu.Data;

namespace Gozcu.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            
            if (e.Args.Any(a => a.Equals("-background", StringComparison.OrdinalIgnoreCase)))
            {
                AppLog.Write("-background modu: pencere açılmadan kapatıldı.");
                Shutdown();
                return;
            }

          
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

            // İlk açılışta karşılama ekranı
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
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
        }
    }
}