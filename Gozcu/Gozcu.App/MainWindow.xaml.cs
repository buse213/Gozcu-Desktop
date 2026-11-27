using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Gozcu.Detection;
using Gozcu.Detection.Definitions;
using Gozcu.Scanner;
using Gozcu.Scanner.FullScan;
using Gozcu.Scanner.Models;

namespace Gozcu.App
{
    public partial class MainWindow : Window
            {
    private readonly Gozcu.Data.QuarantineService _quarantineService;
        private CancellationTokenSource? scanCancellation;
        private DispatcherTimer? elapsedTimer;
        private DateTime scanStartedAt;
        private DateTime? pausedAt;                 // duraklatıldıysa duraklatma anı
        private TimeSpan pausedTotal;               // şimdiye kadar duraklatılarak geçen toplam süre
        private PauseTokenSource? pauseSource;

        // GOZ-21: tanım güncelleme. Rapora yazılacak sürüm burada tutulur.
        private static readonly TimeSpan DefinitionCheckInterval = TimeSpan.FromHours(6);
        private string definitionVersion = DefinitionUpdateResult.NoDefinitionsVersion;
        private Task definitionUpdateTask = Task.CompletedTask;
        private DispatcherTimer? definitionTimer;

        public MainWindow()
        {
            InitializeComponent();
        var appData = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gozcu"); System.IO.Directory.CreateDirectory(appData); var opts = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Gozcu.Data.GozcuDbContext>().UseSqlite("Data Source=" + System.IO.Path.Combine(appData, "gozcu.db")).Options; var ctx = new Gozcu.Data.GozcuDbContext(opts); ctx.Database.EnsureCreated(); _quarantineService = new Gozcu.Data.QuarantineService(ctx);

            // Açılışta bir kez, sonra belirli aralıklarla tanımları kontrol et (US-018).
            Loaded += (_, _) =>
            {
                definitionUpdateTask = UpdateDefinitionsAsync();
                definitionTimer = new DispatcherTimer { Interval = DefinitionCheckInterval };
                definitionTimer.Tick += (_, _) => definitionUpdateTask = UpdateDefinitionsAsync();
                definitionTimer.Start();
            };
        }

        /// <summary>
        /// Tanımları günceller. Hiçbir durumda hata fırlatmaz: internet yoksa veya dosya bozuksa
        /// mevcut tanımlarla devam edilir, sadece log'a yazılır.
        /// </summary>
        private async Task UpdateDefinitionsAsync()
        {
            try
            {
                DefinitionUpdateResult result = await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    var updater = new DefinitionUpdater(
                       new LocalFileDefinitionSource(
    System.IO.Path.Combine(AppContext.BaseDirectory, "Definitions", "definitions.json")),
                        new Gozcu.Data.DefinitionStore(db),
                        new DefinitionVerifier());
                    return await updater.UpdateAsync();
                });

                definitionVersion = result.Version;
                AppLog.Write("Tanım güncelleme: " + result.Message);
            }
            catch (Exception ex)
            {
                AppLog.Write("Tanım güncelleme başarısız: " + ex.Message);
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Arka plan izleme açıkken X programı kapatmaz, tepsiye indirir
            if (Application.Current is App app && app.MonitoringEnabled && !app.IsExiting)
            {
                e.Cancel = true;
                app.HideMainWindowToTray();
                return;
            }

            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            scanCancellation?.Cancel();
            definitionTimer?.Stop();
            base.OnClosed(e);
        }

        private void Ayarlar_Click(object sender, RoutedEventArgs e)
        {
            new SettingsWindow { Owner = this }.ShowDialog();
        }

        private void Iptal_Click(object sender, RoutedEventArgs e)
        {
            CancelButton.IsEnabled = false;
            PauseButton.IsEnabled = false;   // iptal sürerken duraklatma anlamsız
            ScanMessageText.Text = "İptal ediliyor...";
            scanCancellation?.Cancel();   // iptal sinyalini gönderir
        }

        private void AnaEkranaDon_Click(object sender, RoutedEventArgs e)
        {
            ShowHome();
        }

        private async void TaramayiBaslat_Click(object sender, RoutedEventArgs e)
            => await StartScanAsync();

        internal async Task StartScanAsync()
        {
            using var cancellation = new CancellationTokenSource();
            scanCancellation = cancellation;
            ScanButton.IsEnabled = false;

            // Açılıştaki güncelleme hâlâ sürüyorsa bitmesini bekle, rapora doğru sürüm yazılsın.
            await definitionUpdateTask;
            string version = definitionVersion;

            try
            {
                ScanType? chosen = AskScanType();
                if (chosen is null) return;            // kullanıcı vazgeçti
                ScanType scanType = chosen.Value;

                bool limited = !ScanElevation.IsAdministrator();
                if (limited)
                {
                    var choice = MessageBox.Show(this,
                        "Derin tarama, Windows'un koruduğu bazı süreçlerin dosya bilgilerini okuyabilmek için yönetici izni ister. " +
                        "İzin vermezseniz Gözcü erişebildiği süreçleri taramaya devam eder. Yönetici izni istensin mi?",
                        "Derin tarama", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);

                    if (choice == MessageBoxResult.Yes && ScanElevation.TryRestart())
                    {
                        ((App)Application.Current).ExitApplication();
                        return;
                    }
                }

                ShowScanning(scanType == ScanType.Full ? "Tam tarama çalışıyor" : "Hızlı tarama çalışıyor",
                             canPause: scanType == ScanType.Full);
                StartElapsedTimer();

                // Progress<T> pencere thread'inde oluşturulduğu için bildirimler pencereye taşınır.
                var progress = new Progress<ScanProgress>(p =>
                {
                    if (scanCancellation is null) return;   // tarama bitti, geç gelen bildirimi yok say
                    ScanProgressBar.Value = p.Percent;
                    ScanPercentText.Text = $"%{p.Percent}";
                    ScanMessageText.Text = p.Message;
                });

                pauseSource = new PauseTokenSource();
                PauseTokenSource pause = pauseSource;   // arka plandaki lambda için yerel kopya

                // Task.Run: tarama arka plan thread'inde çalışır, pencere donmaz.
                ScanReport report = await Task.Run(() => scanType == ScanType.Full
                    ? CreateFullScanner(limited, version).RunFullScanAsync(progress, pause.Token, cancellation.Token)
                    : CreateQuickScanner(limited, version).RunQuickScanAsync(progress, cancellation.Token));

                ShowSummary(report);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // Pencere kapandı.
            }
            catch (Exception ex)
            {
                AppLog.Write($"Tarama tamamlanamadı: {ex}");
                ShowHome();
                ScanStatus.Text = ex.HResult == unchecked((int)0x800711C7)
                    ? "Windows Uygulama Denetimi tarayıcıyı engelledi."
                    : "Tarama tamamlanamadı. Tekrar deneyin.";
            }
            finally
            {
                elapsedTimer?.Stop();
                pauseSource = null;
                scanCancellation = null;
                ScanButton.IsEnabled = true;
            }
        }

        private ScanType? AskScanType()
        {
            var choice = MessageBox.Show(this,
                "Hangi taramayı yapmak istersiniz?\n\n" +
                "EVET: Hızlı tarama. Çalışan süreçler, başlangıç öğeleri, kamera ve mikrofon erişimi. Birkaç dakika sürer.\n\n" +
                "HAYIR: Tam tarama. Tüm sürücüler, hizmetler ve zamanlanmış görevler. Uzun sürebilir.",
                "Tarama türü", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes);

            return choice switch
            {
                MessageBoxResult.Yes => ScanType.Quick,
                MessageBoxResult.No => ScanType.Full,
                _ => null
            };
        }

        // Scanner tipleri yalnızca try içinde yüklensin diye ayrı ve NoInlining.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static QuickScanner CreateQuickScanner(bool limited, string definitionVersion)
        {
            return new QuickScanner(
                new ScannerProcessSource(),
                new ScannerStartupSource(),
                new ScannerMediaAccessSource(),
                new FindingEvaluator(userTrustedHashes: LoadTrustedHashes(), windowChecker: new ProcessWindowChecker()),
                definitionVersion,
                limited);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FullScanner CreateFullScanner(bool limited, string definitionVersion)
        {
            return new FullScanner(
                new ScannerProcessSource(),
                new ScannerStartupSource(),
                new ScannerPersistentSource(),
                new ScannerMediaAccessSource(),
                new FileSystemSource(),
                new FindingEvaluator(userTrustedHashes: LoadTrustedHashes(), windowChecker: new ProcessWindowChecker()),
                definitionVersion,
                limited);
        }

        // Gozcu.Data tam adla yazıldı: "using Gozcu.Data" eklenirse ScanType iki projede de olduğu için karışıyor.
        // Kullanıcının "Güvenilir İşaretle" dediği dosyaların özetleri (GOZ-16).
        // Okunamazsa tarama yine yapılır, sadece işaretli öğeler de uyarı verir.
        private static IReadOnlyList<string> LoadTrustedHashes()
        {
            try
            {
                using var db = Gozcu.Data.DatabaseInitializer.Create();
                var entries = new Gozcu.Data.TrustStore(db).GetAllAsync().GetAwaiter().GetResult();
                return entries.Select(e => e.FileHash).ToList();
            }
            catch (Exception ex)
            {
                AppLog.Write("Güvenilir liste okunamadı: " + ex.Message);
                return Array.Empty<string>();
            }
        }

        private void Duraklat_Click(object sender, RoutedEventArgs e)
        {
            if (pauseSource is null) return;

            if (pauseSource.IsPaused)
            {
                pauseSource.Resume();
                if (pausedAt is { } since)
                    pausedTotal += DateTime.Now - since;   // duraklatma süresini toplama ekle
                pausedAt = null;
                PauseButton.Content = "Duraklat";
            }
            else
            {
                pauseSource.Pause();
                pausedAt = DateTime.Now;
                PauseButton.Content = "Devam Et";
                ScanMessageText.Text = "Duraklatıldı.";
            }
        }

        private void ShowHome()
        {
            ScanningPanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Visible;
        }

        private void ShowScanning(string title, bool canPause)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Visible;

            ScanTitle.Text = title;
            ScanProgressBar.Value = 0;
            ScanPercentText.Text = "%0";
            ScanMessageText.Text = "Hazırlanıyor...";
            CancelButton.IsEnabled = true;
            PauseButton.Content = "Duraklat";
            PauseButton.IsEnabled = canPause;   // hızlı taramada duraklatma yok
            PauseButton.Visibility = canPause ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowSummary(ScanReport report)
        {
            ScanningPanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Visible;

            var (resultText, resultColor) = ResultStyle(report.Result);
            SummaryResultText.Text = resultText;
            SummaryResultText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(resultColor));

            string detail =
                $"Tür: {(report.ScanType == ScanType.Full ? "Tam" : "Hızlı")} · " +
                $"Süre: {FormatDuration(ActiveDuration(report))} · " +
                $"İncelenen: {report.ReviewedCount} · Temiz: {report.CleanCount} · Bulgu: {report.Findings.Count} · " +
                $"Tanım sürümü: {report.DefinitionVersion}";
            if (report.ScanType == ScanType.Full)
                detail += $" · Taranan dosya: {report.ScannedFileCount} · Atlanan klasör: {report.SkippedDirectoryCount}";
            SummaryDetailText.Text = detail;

            var notes = new List<string>();
            if (report.WasCancelled)
                notes.Add("Tarama iptal edildi; yalnızca o ana kadar incelenenler gösteriliyor.");
            if (report.IsLimitedScan)
                notes.Add("Sınırlı tarama: yönetici izni olmadan bazı sistem süreçleri okunamadı.");
            SummaryNoteText.Text = string.Join(" ", notes);

            // Tabloda Türkçe görünsün diye her bulguyu ekran satırına çeviriyoruz.
            FindingsGrid.ItemsSource = report.Findings.Select(f => new
            {
                Level = LevelText(f.Level),
                f.Name,
                Category = CategoryText(f.Category),
                f.Path,
                f.Reason
            }).ToList();

            ScanStatus.Text = $"Son tarama: {report.StartedAt:g} · {resultText}";
        }

        // Sonucu Türkçe etikete ve renge çevirir. Enum ile yazıldığı için ad değişirse derleyici uyarır.
        private static (string Text, string Color) ResultStyle(OverallResult result) => result switch
        {
            OverallResult.Clean => ("Temiz", "#16A34A"),
            OverallResult.SuspiciousFindings => ("Şüpheli bulgu var", "#D97706"),
            OverallResult.ThreatFound => ("Tehdit bulundu", "#DC2626"),
            _ => (result.ToString(), "#1E293B")
        };

        private static string LevelText(RiskLevel level) => level switch
        {
            RiskLevel.Low => "Düşük",
            RiskLevel.Medium => "Orta",
            RiskLevel.High => "Yüksek",
            RiskLevel.Critical => "Kritik",
            _ => level.ToString()
        };

        private static string CategoryText(FindingCategory category) => category switch
        {
            FindingCategory.Keyboard => "Klavye",
            FindingCategory.Audio => "Ses",
            FindingCategory.Camera => "Kamera",
            FindingCategory.ScreenRecording => "Ekran kaydı",
            FindingCategory.Persistence => "Kalıcı yerleşim",
            FindingCategory.Other => "Diğer",
            _ => category.ToString()
        };

        private void StartElapsedTimer()
        {
            scanStartedAt = DateTime.Now;
            pausedAt = null;
            pausedTotal = TimeSpan.Zero;
            ElapsedText.Text = "00:00";
            elapsedTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            elapsedTimer.Tick -= ElapsedTimer_Tick;
            elapsedTimer.Tick += ElapsedTimer_Tick;
            elapsedTimer.Start();
        }

        private void ElapsedTimer_Tick(object? sender, EventArgs e)
        {
            // Duraklatılmışsa sayaç duraklatma anında donar.
            DateTime end = pausedAt ?? DateTime.Now;
            ElapsedText.Text = FormatDuration(end - scanStartedAt - pausedTotal);
        }

        // Raporun süresi duraklatma süresini de içerir; kullanıcıya yalnızca çalışılan süreyi gösteriyoruz.
        private TimeSpan ActiveDuration(ScanReport report)
        {
            TimeSpan paused = pausedTotal;
            if (pausedAt is { } since) paused += DateTime.Now - since;
            TimeSpan active = report.Duration - paused;
            return active < TimeSpan.Zero ? TimeSpan.Zero : active;
        }

        private static string FormatDuration(TimeSpan t)
            => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
        private async void KarantinayaAl_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { Tag: not null } element)
                return;

            dynamic row = element.Tag;
            string? filePath = row.Path as string;
            string? processName = row.Name as string;
            string? reason = row.Reason as string;

            if (string.IsNullOrWhiteSpace(filePath))
            {
                MessageBox.Show(this, "Bu bulgu için geçerli bir dosya yolu bulunamadı.", "Karantina", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_quarantineService.IsProtectedSystemProcess(processName) || _quarantineService.IsProtectedSystemProcess(filePath))
            {
                MessageBox.Show(this, "Kritik Windows sistem süreçleri ve dosyaları karantinaya alınamaz.", "Güvenlik Uyarısı", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var runningProcesses = _quarantineService.FindRunningProcessesForFile(filePath);
            string processWarning = runningProcesses.Count > 0
                ? $"\n\nUyarı: Bu dosyayla ilişkili {runningProcesses.Count} çalışan süreç tespit edildi ({string.Join(", ", runningProcesses.Select(p => $"{p.ProcessName} [PID:{p.Id}]").Take(5))}). Devam ederseniz ilgili süreçleri kapatmanız gerekebilir."
                : string.Empty;

            string message =
                $"Dosya kalıcı olarak silinmeyecek; yetkileri kısıtlanmış karantina klasörüne taşınacak ve istendiğinde geri yüklenebilecektir.\n\n" +
                $"Dosya: {filePath}{processWarning}\n\n" +
                $"Karantinaya almak istiyor musunuz?";

            MessageBoxResult confirm = MessageBox.Show(
                this,
                message,
                "Karantinaya Alma Onayı",
                MessageBoxButton.YesNo,
                runningProcesses.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                await _quarantineService.QuarantineFileAsync(filePath, processName, reason);
                MessageBox.Show(this, "Dosya karantina klasörüne taşındı ve kayıt altına alındı.", "Karantina", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Karantina işlemi başarısız oldu: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

