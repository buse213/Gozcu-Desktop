using System;
using System.Windows;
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