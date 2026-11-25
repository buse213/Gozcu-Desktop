using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Gozcu.Detection;
using Gozcu.Scanner;
using Gozcu.Scanner.FullScan;
using Gozcu.Scanner.Models;

namespace Gozcu.App
{
    public partial class MainWindow : Window
    {
        private CancellationTokenSource? scanCancellation;
        private DispatcherTimer? elapsedTimer;
        private DateTime scanStartedAt;
        private PauseTokenSource? pauseSource;
        private static readonly string[] TrustedPublishers =
            { "Microsoft Corporation", "Google LLC", "Mozilla Corporation" };

        public MainWindow()
        {
            InitializeComponent();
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
            base.OnClosed(e);
        }

        private void Ayarlar_Click(object sender, RoutedEventArgs e)
        {
            new SettingsWindow { Owner = this }.ShowDialog();
        }

        private void Iptal_Click(object sender, RoutedEventArgs e)
        {
            CancelButton.IsEnabled = false;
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
                    ? CreateFullScanner(limited).RunFullScanAsync(progress, pause.Token, cancellation.Token)
                    : CreateQuickScanner(limited).RunQuickScanAsync(progress, cancellation.Token));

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
        private static QuickScanner CreateQuickScanner(bool limited)
        {
            return new QuickScanner(
                new ScannerProcessSource(),
                new ScannerStartupSource(),
                new ScannerMediaAccessSource(),
                new FindingEvaluator(TrustedPublishers),
                "yerel-1.0",
                limited);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FullScanner CreateFullScanner(bool limited)
        {
            return new FullScanner(
                new ScannerProcessSource(),
                new ScannerStartupSource(),
                new ScannerPersistentSource(),
                new ScannerMediaAccessSource(),
                new FileSystemSource(),
                new FindingEvaluator(TrustedPublishers),
                "yerel-1.0",
                limited);
        }

        private void Duraklat_Click(object sender, RoutedEventArgs e)
        {
            if (pauseSource is null) return;

            if (pauseSource.IsPaused)
            {
                pauseSource.Resume();
                PauseButton.Content = "Duraklat";
            }
            else
            {
                pauseSource.Pause();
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
            ProcessResults.Visibility = Visibility.Collapsed;   // geçici tablo
            ScanningPanel.Visibility = Visibility.Visible;

            ScanTitle.Text = title;
            ScanProgressBar.Value = 0;
            ScanPercentText.Text = "%0";
            ScanMessageText.Text = "Hazırlanıyor...";
            CancelButton.IsEnabled = true;
            PauseButton.Content = "Duraklat";
            PauseButton.IsEnabled = canPause;   // hızlı taramada duraklatma yok
        }

        private void ShowSummary(ScanReport report)
        {
            ScanningPanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Visible;

            var (resultText, resultColor) = ResultStyle(report.Result.ToString());
            SummaryResultText.Text = resultText;
            SummaryResultText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(resultColor));

            string detail =
                $"Tür: {(report.ScanType == ScanType.Full ? "Tam" : "Hızlı")} · " +
                $"Süre: {FormatDuration(report.Duration)} · " +
                $"İncelenen: {report.ReviewedCount} · Temiz: {report.CleanCount} · Bulgu: {report.Findings.Count}";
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
                Level = LevelText(f.Level.ToString()),
                f.Name,
                Category = CategoryText(f.Category.ToString()),
                f.Path,
                f.Reason
            }).ToList();

            ScanStatus.Text = $"Son tarama: {report.StartedAt:g} · {resultText}";
        }

        // Sonuç adını Türkçe etikete ve renge çevirir. Tanımadığı ad olduğu gibi görünür.
        private static (string Text, string Color) ResultStyle(string name) => name switch
        {
            "Clean" => ("Temiz", "#16A34A"),
            "SuspiciousFindings" or "Suspicious" => ("Şüpheli bulgu var", "#D97706"),
            "ThreatFound" or "Threat" or "ThreatDetected" => ("Tehdit bulundu", "#DC2626"),
            _ => (name, "#1E293B")
        };

        private static string LevelText(string name) => name switch
        {
            "Low" => "Düşük",
            "Medium" => "Orta",
            "High" => "Yüksek",
            "Critical" => "Kritik",
            _ => name
        };

        private static string CategoryText(string name) => name switch
        {
            "Keyboard" => "Klavye",
            "Audio" => "Ses",
            "Camera" => "Kamera",
            "ScreenRecording" => "Ekran kaydı",
            "Persistence" => "Kalıcı yerleşim",
            "Other" => "Diğer",
            _ => name
        };

        private void StartElapsedTimer()
        {
            scanStartedAt = DateTime.Now;
            ElapsedText.Text = "00:00";
            elapsedTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            elapsedTimer.Tick -= ElapsedTimer_Tick;
            elapsedTimer.Tick += ElapsedTimer_Tick;
            elapsedTimer.Start();
        }

        private void ElapsedTimer_Tick(object? sender, EventArgs e)
            => ElapsedText.Text = FormatDuration(DateTime.Now - scanStartedAt);

        private static string FormatDuration(TimeSpan t)
            => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

        // GEÇİCİ süreç tablosu (GOZ-02'den kalma). GOZ-13'ün sonunda bu metot ve ProcessResults tablosu kaldırılacak.
        // Scanner types must only be loaded after the button handler has entered its try block.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static async Task<(System.Collections.IEnumerable Rows, int Count)> BuildProcessRowsAsync(CancellationToken cancellationToken)
        {
            var processes = await new ProcessScanner().ScanAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var rows = processes.Select(result =>
            {
                RiskResult risk = RiskScorer.Evaluate(result.Process, result.Signature);
                return new
                {
                    result.Process.Pid,
                    result.Process.Name,
                    result.Process.Path,
                    Publisher = result.Signature.Publisher,
                    Signature = result.Signature.Status switch
                    {
                        SignatureStatus.Valid => "Geçerli",
                        SignatureStatus.NotSigned => "İmzasız",
                        SignatureStatus.Invalid => "Geçersiz",
                        _ => "Doğrulanamadı"
                    },
                    RiskScore = risk.Score,
                    RiskLevel = risk.Level switch
                    {
                        RiskLevel.Low => "Düşük",
                        RiskLevel.Medium => "Orta",
                        RiskLevel.High => "Yüksek",
                        _ => "Kritik"
                    },
                    RiskReason = string.Join(" ", risk.Reasons)
                };
            }).ToList();

            return (rows, processes.Count);
        }
    }
}
