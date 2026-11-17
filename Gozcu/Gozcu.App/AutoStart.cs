using Microsoft.Win32;
using System.IO;
using System.Security;

namespace Gozcu.App
{
    /// <summary>
    /// Gözcü'nün kendi Windows açılış kaydı (HKCU\...\Run). Yönetici izni gerekmez.
    /// Yalnızca "Gozcu" adlı kendi değerimize dokunur, başka kayıtlara dokunmaz.
    /// </summary>
    internal static class AutoStart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Gozcu";

        public static bool Enable()
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                AppLog.Write("Açılış kaydı yazılamadı: uygulama yolu bulunamadı.");
                return false;
            }

            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
                key.SetValue(ValueName, $"\"{exePath}\" -tray");
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                AppLog.Write("Açılış kaydı yazılamadı: " + ex.Message);
                return false;
            }
        }

        public static bool Disable()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                key?.DeleteValue(ValueName, throwOnMissingValue: false);
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                AppLog.Write("Açılış kaydı silinemedi: " + ex.Message);
                return false;
            }
        }
    }
}