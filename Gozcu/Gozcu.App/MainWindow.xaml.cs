using System.Runtime.CompilerServices;
using System.Windows;
using Gozcu.Detection;
using Gozcu.Scanner;
using Gozcu.Scanner.Models;

namespace Gozcu.App
{
    public partial class MainWindow : Window
    {
        private CancellationTokenSource? scanCancellation;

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

        private async void TaramayiBaslat_Click(object sender, RoutedEventArgs e)
            => await StartScanAsync();

        internal async Task StartScanAsync()
        {
            using var cancellation = new CancellationTokenSource();
            scanCancellation = cancellation;
            ScanButton.IsEnabled = false;

            try
            {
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

                ScanStatus.Text = limited
                    ? "Sınırlı tarama sürüyor…"
                    : "Çalışan süreçler ve imzaları denetleniyor…";
                var (rows, count) = await BuildProcessRowsAsync(cancellation.Token);
                ProcessResults.ItemsSource = rows;
                ProcessResults.Visibility = Visibility.Visible;
                ScanStatus.Text = limited
                    ? $"Sınırlı tarama · Listelenen süreç sayısı: {count}. Bazı sistem süreçlerinin dosya bilgileri okunamayabilir."
                    : $"Listelenen süreç sayısı: {count}";
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // The window has closed.
            }
            catch (Exception ex)
            {
                AppLog.Write($"Süreç taraması tamamlanamadı: {ex}");
                ProcessResults.ItemsSource = null;
                ProcessResults.Visibility = Visibility.Collapsed;
                ScanStatus.Text = ex.HResult == unchecked((int)0x800711C7)
                    ? "Windows Uygulama Denetimi tarayıcıyı engelledi."
                    : "Süreç taraması tamamlanamadı. Tekrar deneyin.";
            }
            finally
            {
                scanCancellation = null;
                ScanButton.IsEnabled = true;
            }
        }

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
