using System.Diagnostics;
using Gozcu.Detection;
using Gozcu.Detection.Definitions;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Gozcu.App
{
    /// <summary>
    /// GOZ-20 (US-017): "-background" ile başlatılınca pencere açmadan hızlı tarama yapar.
    /// Düşük öncelikle çalışır, sonucu ScanHistory'ye yazar, bulgu varsa bildirim gösterir.
    /// Hiçbir durumda hata fırlatmaz; sorunlar log'a yazılır (kullanıcı ortada yok).
    /// </summary>
    internal static class BackgroundScanRunner
    {
        public static async Task RunAsync()
        {
            // Ana pencerede tarama sürüyorsa bu sefer atla (aynı anda iki tarama olmasın).
            using var scanLock = ScanLock.TryAcquire();
            if (scanLock is null)
            {
                AppLog.Write("Zamanlanmış tarama atlandı: başka bir tarama sürüyor.");
                return;
            }

            try
            {
                // Bilgisayarı yavaşlatmasın: kullanıcının programları önce gelsin.
                using (var self = Process.GetCurrentProcess())
                    self.PriorityClass = ProcessPriorityClass.BelowNormal;

                ScanReport report = await Task.Run(async () =>
                {
                    Gozcu.Data.DatabaseInitializer.Initialize();

                    // Tanımları güncelle (internet yoksa mevcutlarla devam eder) ve sürümü rapora yaz.
                    string version;
                    using (var db = Gozcu.Data.DatabaseInitializer.Create())
                    {
                        var updater = new DefinitionUpdater(
                            new LocalFileDefinitionSource(
                                System.IO.Path.Combine(AppContext.BaseDirectory, "Definitions", "definitions.json")),
                            new Gozcu.Data.DefinitionStore(db),
                            new DefinitionVerifier());
                        version = (await updater.UpdateAsync()).Version;
                    }

                    // Ana penceredeki hızlı taramayla aynı ayarlar (güvenilir liste, pencere kontrolü dahil).
                    bool limited = !ScanElevation.IsAdministrator();
                    ScanReport result = await MainWindow.CreateQuickScanner(limited, version).RunQuickScanAsync();

                    using (var db = Gozcu.Data.DatabaseInitializer.Create())
                        await new Gozcu.Data.ScanHistoryStore(db).SaveAsync(result);

                    return result;
                });

                AppLog.Write($"Zamanlanmış tarama bitti: {report.Findings.Count} bulgu, sonuç {report.Result}.");

                if (report.Findings.Count > 0)
                    ShowFindingsToast(report);
            }
            catch (Exception ex)
            {
                AppLog.Write("Zamanlanmış tarama başarısız: " + ex);
            }
        }

        private static void ShowFindingsToast(ScanReport report)
        {
            try
            {
                string title = report.Result == OverallResult.ThreatFound
                    ? "Zamanlanmış tarama: tehdit bulundu"
                    : "Zamanlanmış tarama: şüpheli bulgu var";

                new ToastContentBuilder()
                    .AddArgument("action", "openWindow")   // tıklanınca Gözcü açılır
                    .AddText(title)
                    .AddText($"{report.Findings.Count} bulgu bulundu. Gözcü'yü açmak için tıklayın.")
                    .Show();
            }
            catch (Exception ex)
            {
                AppLog.Write("Zamanlanmış tarama bildirimi gösterilemedi: " + ex.Message);
            }
        }
    }
}