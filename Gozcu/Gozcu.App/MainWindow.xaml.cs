using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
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
                    // Veritabanı ve migration'lar hazır olsun (karantina ve güvenilir liste tabloları dahil).
                    // Zaten güncelse hiçbir şey yapmaz.
                    Gozcu.Data.DatabaseInitializer.Initialize();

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

        /// <param name="preselectedType">
        /// Yönetici olarak yeniden başlatıldıysa kullanıcının önceki seçimi; verilirse tür sorusu atlanır.
        /// </param>
        internal async Task StartScanAsync(ScanType? preselectedType = null)
        {
            // GOZ-20: Zamanlanmış tarama şu an çalışıyorsa ikinci tarama başlatma.
            using var scanLock = ScanLock.TryAcquire();
            if (scanLock is null)
            {
                MessageBox.Show(this,
                    "Şu anda zamanlanmış bir tarama çalışıyor. Bitince tekrar deneyin.",
                    "Gözcü", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            using var cancellation = new CancellationTokenSource();
            scanCancellation = cancellation;
            ScanButton.IsEnabled = false;

            // Açılıştaki güncelleme hâlâ sürüyorsa bitmesini bekle, rapora doğru sürüm yazılsın.
            await definitionUpdateTask;
            string version = definitionVersion;

            try
            {
                ScanType? chosen = preselectedType ?? AskScanType();
                if (chosen is null) return;            // kullanıcı vazgeçti
                ScanType scanType = chosen.Value;

                bool limited = !ScanElevation.IsAdministrator();
                if (limited)
                {
                    var choice = MessageBox.Show(this,
                        "Derin tarama, Windows'un koruduğu bazı süreçlerin dosya bilgilerini okuyabilmek için yönetici izni ister. " +
                        "İzin vermezseniz Gözcü erişebildiği süreçleri taramaya devam eder. Yönetici izni istensin mi?",
                        "Derin tarama", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);

                    if (choice == MessageBoxResult.Yes && ScanElevation.TryRestart(scanType))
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
                _ = SaveToHistoryAsync(report);   // GOZ-18: elle yapılan taramalar da Geçmiş'te görünsün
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
        // internal: zamanlanmış tarama (BackgroundScanRunner, GOZ-20) da aynı ayarlarla tarasın.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static QuickScanner CreateQuickScanner(bool limited, string definitionVersion)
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
            QuarantinePanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Collapsed;
            HomePanel.Visibility = Visibility.Visible;
        }

        private void ShowScanning(string title, bool canPause)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Collapsed;
            QuarantinePanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Collapsed;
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

        /// <param name="fromHistory">
        /// Geçmişten açılan eski rapor mu (GOZ-18)? Öyleyse süre doğrudan rapordan alınır
        /// (duraklatma bilgisi son taramaya ait) ve ana ekrandaki "Son tarama" yazısı değiştirilmez.
        /// </param>
        private void ShowSummary(ScanReport report, bool fromHistory = false)
        {
            // GOZ-19: "PDF olarak kaydet" bu raporu ve ekranda görünen süreyi kullanır.
            TimeSpan duration = fromHistory ? report.Duration : ActiveDuration(report);
            currentReport = report;
            currentDuration = duration;

            HomePanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Collapsed;
            QuarantinePanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Visible;

            var (resultText, resultColor) = ResultStyle(report.Result);

            // İptal edilen taramada bulgu yoksa "Temiz" demek yanıltıcı olur: tarama tamamlanmadı.
            if (report.WasCancelled && report.Result == OverallResult.Clean)
                (resultText, resultColor) = ("Tarama yarıda kesildi", "#64748B");

            SummaryResultText.Text = resultText;
            SummaryResultText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(resultColor));

            string detail =
                $"Tarih: {report.StartedAt.LocalDateTime:dd.MM.yyyy HH:mm} · " +
                $"Tür: {(report.ScanType == ScanType.Full ? "Tam" : "Hızlı")} · " +
                $"Süre: {FormatDuration(duration)} · " +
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

            // GOZ-15: Bulgu yoksa boş tablo yerine açık bir mesaj göster.
            bool noFindings = report.Findings.Count == 0;
            NoFindingsText.Text = report.WasCancelled
                ? "Tarama iptal edildi; o ana kadar incelenenlerde izleme yazılımı bulunamadı."
                : "Tarama tamamlandı, izleme yazılımı bulunamadı.";
            NoFindingsText.Visibility = noFindings ? Visibility.Visible : Visibility.Collapsed;
            FindingsGrid.Visibility = noFindings ? Visibility.Collapsed : Visibility.Visible;

            // Tabloda Türkçe görünsün diye her bulguyu ekran satırına çeviriyoruz.
            // Sıra: kategori (Klavye, Ses, Kamera, Ekran kaydı, Kalıcı yerleşim, Diğer), her grupta en riskli üstte.
            // ObservableCollection: Yoksay / Güvenilir / Karantina sonrası satır tablodan kalkabilsin.
            findingRows = new ObservableCollection<FindingRow>(report.Findings
                .OrderBy(f => f.Category)
                .ThenByDescending(f => f.Level)
                .Select(f => new FindingRow(LevelText(f.Level), f.Name, CategoryText(f.Category),
                                            f.Path, f.Reason, f.RecommendedAction, f.Publisher)));

            // GOZ-15: Kategorilere göre grupla. Görünüm koleksiyona bağlı: satır silinince grup da güncellenir.
            var view = new ListCollectionView(findingRows);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(FindingRow.Category)));
            FindingsGrid.ItemsSource = view;

            if (!fromHistory)
                ScanStatus.Text = $"Son tarama: {report.StartedAt:g} · {resultText}";
        }

        // Sonucu Türkçe etikete ve renge çevirir. Enum ile yazıldığı için ad değişirse derleyici uyarır.
        internal static (string Text, string Color) ResultStyle(OverallResult result) => result switch
        {
            OverallResult.Clean => ("Temiz", "#16A34A"),
            OverallResult.SuspiciousFindings => ("Şüpheli bulgu var", "#D97706"),
            OverallResult.ThreatFound => ("Tehdit bulundu", "#DC2626"),
            _ => (result.ToString(), "#1E293B")
        };

        internal static string LevelText(RiskLevel level) => level switch
        {
            RiskLevel.Low => "Düşük",
            RiskLevel.Medium => "Orta",
            RiskLevel.High => "Yüksek",
            RiskLevel.Critical => "Kritik",
            _ => level.ToString()
        };

        internal static string CategoryText(FindingCategory category) => category switch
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
        // ---------- GOZ-17: bulgu aksiyonları (US-013) ----------

        /// <summary>Özet tablosundaki bir satır. Anonim tip yerine kayıt: aksiyon düğmeleri satırı güvenle okuyabilsin.</summary>
        /// <remarks>Publisher: imzadaki yayıncı (GOZ-24 yanlış alarm bildirimi için), imzasızsa boş.</remarks>
        public sealed record FindingRow(string Level, string Name, string Category, string Path, string Reason,
                                        string RecommendedAction, string Publisher = "");

        /// <summary>Karantina ekranındaki bir satır.</summary>
        public sealed record QuarantineRow(int Id, string OriginalPath, string Date, string Reason);

        private ObservableCollection<FindingRow> findingRows = new();

        private static FindingRow? RowOf(object sender) =>
            (sender as FrameworkElement)?.Tag as FindingRow;

        /// <summary>Yoksay: bulgu bu taramanın sonuçlarından kaldırılır, kalıcı bir şey değişmez.</summary>
        private void Yoksay_Click(object sender, RoutedEventArgs e)
        {
            if (RowOf(sender) is { } row)
                findingRows.Remove(row);
        }

        /// <summary>Güvenilir İşaretle: dosyanın özeti güvenilir listeye eklenir, sonraki taramalarda uyarı vermez (GOZ-16).</summary>
        private async void GuvenilirIsaretle_Click(object sender, RoutedEventArgs e)
        {
            if (RowOf(sender) is not { } row)
                return;

            if (!System.IO.File.Exists(row.Path))
            {
                MessageBox.Show(this, "Bu bulgu bir dosyaya ait değil ya da dosya artık yok.", "Güvenilir İşaretle",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(this,
                $"{row.Name} güvenilir olarak işaretlenecek ve sonraki taramalarda uyarı vermeyecek.\n\n" +
                "Dosya ileride değişirse (ör. yerine başka bir program konursa) bu işaret geçersiz olur.\n\n" +
                "Bu programı tanıyor ve güveniyor musunuz?",
                "Güvenilir İşaretle", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                await Task.Run(async () =>
                {
                    string hash = FileHash.TryComputeSha256(row.Path)
                        ?? throw new InvalidOperationException("Dosya okunamadı.");
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    await new Gozcu.Data.TrustStore(db).MarkAsTrustedAsync(
                        new Gozcu.Detection.Models.TrustedEntry(row.Path, hash, "", DateTime.UtcNow));
                });
                findingRows.Remove(row);
            }
            catch (Exception ex)
            {
                AppLog.Write("Güvenilir işaretlenemedi: " + ex);
                MessageBox.Show(this, "Güvenilir olarak işaretlenemedi: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        // ---------- GOZ-24: yanlış alarm bildirme (US-020) ----------

        /// <summary>Bildirim için tek HttpClient (her tıklamada yenisi açılmasın), kısa zaman aşımıyla.</summary>
        private static readonly System.Net.Http.HttpClient FalsePositiveHttpClient =
            new() { Timeout = TimeSpan.FromSeconds(10) };

        /// <summary>
        /// Bu yanlış alarm: öğe her durumda yerel güvenilir listeye eklenir (dosya özetiyle, GOZ-16 ile aynı liste).
        /// Kullanıcı ayrıca paylaşmayı onaylarsa yalnızca ad, yayıncı ve dosya özeti bildirim adresine gönderilir.
        /// Onay penceresinde İptal de vardır: yanlışlıkla basılırsa hiçbir şey değişmez.
        /// </summary>
        private async void YanlisAlarm_Click(object sender, RoutedEventArgs e)
        {
            if (RowOf(sender) is not { } row)
                return;

            // Özet olmadan güvenilir liste işe yaramaz (eşleşme özetle yapılır): onay sormadan önce hesaplanır.
            // Dosya yoksa ya da okunamıyorsa (ör. Microsoft Store kısayolu ms-teams.exe, GOZ-32) baştan söylenir.
            if (!System.IO.File.Exists(row.Path))
            {
                MessageBox.Show(this, "Bu bulgu bir dosyaya ait değil ya da dosya artık yok.", "Yanlış Alarm",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string? hash = await Task.Run(() => FileHash.TryComputeSha256(row.Path));
            if (hash is null)
            {
                MessageBox.Show(this,
                    "Bu dosya okunamadığı için güvenilir listeye eklenemiyor.\n\n" +
                    "Microsoft Store uygulamalarının kısayolları (ör. WindowsApps altındaki ms-teams.exe) böyle davranır. " +
                    "Bu bulguyu isterseniz Yoksay ile bu taramadan kaldırabilirsiniz.",
                    "Yanlış Alarm", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Bildirim adresi tanımlı değilse paylaşma özelliği kapalıdır (ilk sürüm kararı): paylaşma hiç sorulmaz.
            bool sharingAvailable = !string.IsNullOrWhiteSpace(Gozcu.Detection.Reporting.FalsePositiveReporting.EndpointUrl);
            bool userConsented;

            if (sharingAvailable)
            {
                var answer = MessageBox.Show(this,
                    $"{row.Name} yanlış alarm olarak işaretlenecek ve yerel güvenilir listeye eklenecek; sonraki taramalarda uyarı vermeyecek.\n\n" +
                    "Bu bilgiyi Gözcü ekibiyle paylaşmak ister misiniz? Paylaşırsanız yalnızca yazılım bilgisi gönderilir: " +
                    "program adı, yayıncı ve dosya özeti (SHA-256). Dosya yolu ve kişisel bilgileriniz gönderilmez.\n\n" +
                    "Evet: listeye ekle ve paylaş\n" +
                    "Hayır: yalnızca listeye ekle, hiçbir şey gönderme\n" +
                    "İptal: hiçbir şey yapma",
                    "Yanlış Alarm Bildirimi", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
                if (answer is not (MessageBoxResult.Yes or MessageBoxResult.No))
                    return;

                userConsented = answer == MessageBoxResult.Yes;
            }
            else
            {
                var answer = MessageBox.Show(this,
                    $"{row.Name} yanlış alarm olarak işaretlenecek ve güvenilir listeye eklenecek; sonraki taramalarda uyarı vermeyecek.\n\n" +
                    "Bu işlem yalnızca bu bilgisayarda yapılır, hiçbir bilgi gönderilmez.\n\nDevam edilsin mi?",
                    "Yanlış Alarm", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes)
                    return;

                userConsented = false;   // paylaşma kapalı: servis hiçbir şey göndermez
            }

            try
            {
                await definitionUpdateTask;   // veritabanı hazırlığı bitsin

                var result = await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    var reporter = new Gozcu.Detection.Reporting.FalsePositiveReporterService(
                        new Gozcu.Data.TrustStore(db),
                        new Gozcu.Detection.Reporting.HttpFalsePositiveSender(
                            FalsePositiveHttpClient, Gozcu.Detection.Reporting.FalsePositiveReporting.EndpointUrl));
                    return await reporter.ReportAsync(row.Name, row.Publisher, hash, row.Path, userConsented);
                });

                findingRows.Remove(row);
                MessageBox.Show(this, result.Message, "Yanlış Alarm", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLog.Write("Yanlış alarm işlenemedi: " + ex);
                MessageBox.Show(this, "Yanlış alarm işlenemedi: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Karantinaya Al: önce olası etki anlatılır ve onay alınır; çalışan süreç varsa ayrıca sorulur.</summary>
        private async void KarantinayaAl_Click(object sender, RoutedEventArgs e)
        {
            if (RowOf(sender) is not { } row)
                return;

            if (!System.IO.File.Exists(row.Path))
            {
                MessageBox.Show(this, "Bu bulgu bir dosyaya ait değil ya da dosya artık yok.", "Karantina",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (Gozcu.Data.QuarantineService.IsProtectedSystemFile(row.Path))
            {
                MessageBox.Show(this, "Windows klasöründeki sistem dosyaları karantinaya alınamaz.", "Karantina",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                await definitionUpdateTask;   // veritabanı hazırlığı bitsin

                using var db = Gozcu.Data.DatabaseInitializer.Create();
                var service = new Gozcu.Data.QuarantineService(db);

                var running = service.FindRunningProcessesForFile(row.Path);
                string runningText = running.Count == 0
                    ? ""
                    : $"\n\nBu program şu anda çalışıyor ({string.Join(", ", running.Take(5).Select(p => $"{p.Name} [PID {p.Id}]"))}). " +
                      "Devam ederseniz önce KAPATILACAK; kaydedilmemiş verileri varsa kaybolabilir.";

                var confirm = MessageBox.Show(this,
                    $"Dosya: {row.Path}\n\n" +
                    "Olası etkisi:\n" +
                    "• Dosya silinmez, korumalı karantina klasörüne taşınır.\n" +
                    "• Bu program artık çalışmaz; ona bağlı başka programlar da düzgün çalışmayabilir.\n" +
                    "• Bilgisayar açılışında başlıyorsa, açılışta hata mesajı görebilirsiniz.\n" +
                    "• İstediğiniz zaman ana ekrandaki \"Karantina\" bölümünden geri yükleyebilirsiniz." +
                    runningText +
                    "\n\nKarantinaya almak istiyor musunuz?",
                    "Karantinaya Alma Onayı", MessageBoxButton.YesNo,
                    running.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.No);
                if (confirm != MessageBoxResult.Yes)
                    return;

                // Süreç kapatma birkaç saniye sürebilir: pencere donmasın.
                await Task.Run(() => service.QuarantineFileAsync(
                    row.Path, row.Name, row.Reason, stopRunningProcesses: running.Count > 0));

                findingRows.Remove(row);
                MessageBox.Show(this, "Dosya karantinaya alındı. Ana ekrandaki \"Karantina\" bölümünden geri yükleyebilirsiniz.",
                    "Karantina", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLog.Write("Karantina başarısız: " + ex);
                MessageBox.Show(this, "Karantina işlemi başarısız oldu: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ---------- GOZ-17: karantina ekranı ve geri yükleme ----------

        private async void KarantinaEkrani_Click(object sender, RoutedEventArgs e)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Collapsed;
            QuarantinePanel.Visibility = Visibility.Visible;
            await LoadQuarantineAsync();
        }

        private async Task LoadQuarantineAsync()
        {
            try
            {
                await definitionUpdateTask;
                var items = await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    return await new Gozcu.Data.QuarantineService(db).GetAllAsync();
                });

                QuarantineGrid.ItemsSource = items
                    .Select(i => new QuarantineRow(i.Id, i.OriginalPath, i.QuarantinedAtUtc.ToLocalTime().ToString("g"), i.Reason ?? ""))
                    .ToList();
                QuarantineEmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                AppLog.Write("Karantina listesi okunamadı: " + ex);
                MessageBox.Show(this, "Karantina listesi okunamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void GeriYukle_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not QuarantineRow row)
                return;

            var confirm = MessageBox.Show(this,
                $"Dosya özgün yerine geri yüklenecek:\n{row.OriginalPath}\n\nDevam edilsin mi?",
                "Geri Yükle", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                var result = await RestoreAsync(row.Id, overwrite: false);

                if (result == Gozcu.Data.RestoreResult.TargetExists)
                {
                    var overwrite = MessageBox.Show(this,
                        "Özgün yolda şu anda başka bir dosya var. Üzerine yazılsın mı?",
                        "Geri Yükle", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    if (overwrite != MessageBoxResult.Yes)
                        return;
                    result = await RestoreAsync(row.Id, overwrite: true);
                }

                string message = result switch
                {
                    Gozcu.Data.RestoreResult.Restored => "Dosya özgün yerine geri yüklendi.",
                    Gozcu.Data.RestoreResult.HashMismatch => "Karantinadaki dosya değiştirilmiş görünüyor, güvenlik için geri yüklenmedi.",
                    Gozcu.Data.RestoreResult.NotFound => "Karantinadaki dosya bulunamadı.",
                    _ => "Geri yükleme yapılmadı."
                };
                MessageBox.Show(this, message, "Geri Yükle", MessageBoxButton.OK,
                    result == Gozcu.Data.RestoreResult.Restored ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppLog.Write("Geri yükleme başarısız: " + ex);
                MessageBox.Show(this, "Geri yükleme başarısız oldu: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            await LoadQuarantineAsync();
        }

        private static Task<Gozcu.Data.RestoreResult> RestoreAsync(int id, bool overwrite) =>
            Task.Run(async () =>
            {
                using var db = Gozcu.Data.DatabaseInitializer.Create();
                return await new Gozcu.Data.QuarantineService(db).RestoreFileAsync(id, overwrite);
            });

        // ---------- GOZ-18: Tarama geçmişi (US-015) ----------

        /// <summary>Geçmiş listesindeki bir satır.</summary>
        public sealed record HistoryRow(int Id, string Date, string Type, string Label, string LabelColor);

        /// <summary>Tamamlanan taramayı geçmişe yazar. Hata olursa sadece log'a yazar, kullanıcıyı rahatsız etmez.</summary>
        private static async Task SaveToHistoryAsync(ScanReport report)
        {
            try
            {
                await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    await new Gozcu.Data.ScanHistoryStore(db).SaveAsync(report);
                });
            }
            catch (Exception ex)
            {
                AppLog.Write("Tarama geçmişe kaydedilemedi: " + ex.Message);
            }
        }

        private async void GecmisEkrani_Click(object sender, RoutedEventArgs e)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            SummaryPanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Collapsed;
            QuarantinePanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Visible;
            await LoadHistoryAsync();
        }

        private async Task LoadHistoryAsync()
        {
            try
            {
                await definitionUpdateTask;   // veritabanı hazırlığı bitsin
                var entries = await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    return await new Gozcu.Data.ScanHistoryStore(db).GetAllAsync();
                });

                HistoryGrid.ItemsSource = entries.Select(h => new HistoryRow(
                    h.Id,
                    DateTime.SpecifyKind(h.StartedAtUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    h.ScanType == Gozcu.Data.ScanType.Full ? "Tam" : "Hızlı",
                    h.HasFindings ? "Bulgu var" : "Temiz",
                    h.HasFindings ? "#D97706" : "#16A34A")).ToList();

                bool empty = entries.Count == 0;
                HistoryEmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                HistoryGrid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                ClearHistoryButton.IsEnabled = !empty;
            }
            catch (Exception ex)
            {
                AppLog.Write("Tarama geçmişi okunamadı: " + ex);
                MessageBox.Show(this, "Tarama geçmişi okunamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void RaporuAc_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not HistoryRow row)
                return;

            try
            {
                ScanReport? report = await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    return await new Gozcu.Data.ScanHistoryStore(db).GetReportAsync(row.Id);
                });

                if (report is null)
                {
                    MessageBox.Show(this, "Bu taramanın raporu okunamadı.", "Tarama Geçmişi",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                ShowSummary(report, fromHistory: true);   // GOZ-15'teki rapor ekranı
            }
            catch (Exception ex)
            {
                AppLog.Write("Eski rapor açılamadı: " + ex);
                MessageBox.Show(this, "Rapor açılamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void GecmisiSil_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show(this,
                "Tüm tarama geçmişi kalıcı olarak silinecek. Eski raporlar bir daha açılamayacak.\n\n" +
                "Karantinadaki dosyalar ve güvenilir liste etkilenmez.\n\nDevam edilsin mi?",
                "Geçmişi Sil", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                await Task.Run(async () =>
                {
                    using var db = Gozcu.Data.DatabaseInitializer.Create();
                    await new Gozcu.Data.ScanHistoryStore(db).DeleteAllAsync();
                });
            }
            catch (Exception ex)
            {
                AppLog.Write("Geçmiş silinemedi: " + ex);
                MessageBox.Show(this, "Geçmiş silinemedi: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            await LoadHistoryAsync();
        }

        // ---------- GOZ-19: PDF dışa aktarma (US-014) ----------

        private ScanReport? currentReport;
        private TimeSpan currentDuration;

        private async void PdfKaydet_Click(object sender, RoutedEventArgs e)
        {
            if (currentReport is not { } report)
                return;

            // Kayıt yeri kullanıcıya sorulur; dosya başka hiçbir yere yazılmaz veya gönderilmez.
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Raporu PDF olarak kaydet",
                Filter = "PDF dosyası (*.pdf)|*.pdf",
                DefaultExt = ".pdf",
                AddExtension = true,
                FileName = $"Gozcu-Rapor-{report.StartedAt.LocalDateTime:yyyy-MM-dd-HHmm}.pdf"
            };
            if (dialog.ShowDialog(this) != true)
                return;

            string path = dialog.FileName;
            TimeSpan duration = currentDuration;
            try
            {
                await Task.Run(() => ReportPdfExporter.Export(report, duration, path));
                MessageBox.Show(this, "Rapor PDF olarak kaydedildi:\n" + path, "PDF",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLog.Write("PDF kaydedilemedi: " + ex);
                MessageBox.Show(this, "PDF kaydedilemedi: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}