using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gozcu.Data;

namespace Gozcu.App
{
    public partial class SettingsWindow : Window
    {
        private const string MonitoringKey = "BackgroundMonitoring";

        public SettingsWindow()
        {
            InitializeComponent();
            MonitoringCheckBox.IsChecked = ReadMonitoringSetting();
            LoadSchedule();
        }

        // ---------- GOZ-20: Zamanlanmış tarama ----------

        private void LoadSchedule()
        {
            // Saat seçenekleri: 00:00, 01:00 ... 23:00
            for (int hour = 0; hour < 24; hour++)
                TimeCombo.Items.Add(new TimeSpan(hour, 0, 0).ToString(@"hh\:mm"));

            var (schedule, time) = ScheduledScanService.Load();
            ScheduleCombo.SelectedItem = ScheduleCombo.Items.Cast<ComboBoxItem>()
                .First(i => (string)i.Tag == schedule.ToString());
            TimeCombo.SelectedIndex = Math.Clamp(time.Hours, 0, 23);
            ScheduleStatusText.Text = ScheduledScanService.Describe(schedule, time, DateTime.Now);
        }

        private void PlaniKaydet_Click(object sender, RoutedEventArgs e)
        {
            var schedule = Enum.Parse<ScanSchedule>((string)((ComboBoxItem)ScheduleCombo.SelectedItem).Tag);
            var time = new TimeSpan(TimeCombo.SelectedIndex, 0, 0);

            bool ok = ScheduledScanService.Apply(schedule, time, out string message);
            ScheduleStatusText.Text = message;
            ScheduleStatusText.Foreground = ok
                ? new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A))    // yeşil
                : new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));   // turuncu
        }

        private static bool ReadMonitoringSetting()
        {
            try { return SettingsStore.Get(MonitoringKey) == "true"; }
            catch (Exception ex)
            {
                AppLog.Write("İzleme ayarı okunamadı: " + ex.Message);
                return false;
            }
        }

        // Click olayı yalnızca kullanıcı tıklayınca çalışır (pencere açılırken tetiklenmez)
        private void MonitoringCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool enable = MonitoringCheckBox.IsChecked == true;
            StatusText.Visibility = Visibility.Collapsed;

            try
            {
                SettingsStore.Set(MonitoringKey, enable ? "true" : "false");
            }
            catch (Exception ex)
            {
                AppLog.Write("Ayar yazılamadı: " + ex.Message);
                MonitoringCheckBox.IsChecked = !enable;   // eski hâline döndür
                ShowStatus("Ayar kaydedilemedi, tekrar deneyin.");
                return;
            }

            bool autoStartOk = enable ? AutoStart.Enable() : AutoStart.Disable();
            if (!autoStartOk)
                ShowStatus("İzleme ayarı kaydedildi, ama Windows açılış kaydı güncellenemedi.");

            if (Application.Current is App app)
                app.SetMonitoringEnabled(enable);
        }

        private void ShowStatus(string text)
        {
            StatusText.Text = text;
            StatusText.Visibility = Visibility.Visible;
        }

        private void Gizlilik_Click(object sender, RoutedEventArgs e)
        {
            new PrivacyWindow { Owner = this }.ShowDialog();
        }

        private void Kapat_Click(object sender, RoutedEventArgs e) => Close();
    }
}