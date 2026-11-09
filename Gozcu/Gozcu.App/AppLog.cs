using System;
using System.IO;

namespace Gozcu.App
{
    internal static class AppLog
    {
        public static string LogFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Gozcu", "logs", "gozcu.log");

        public static void Write(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
                File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch { /* log yazılamıyorsa uygulama çökmesin */ }
        }
    }
}