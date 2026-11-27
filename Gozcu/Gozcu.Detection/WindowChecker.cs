using System.Diagnostics;
using Gozcu.Scanner;

namespace Gozcu.Detection;

/// <summary>
/// "Bu programın ekranda görünür penceresi var mı?" sorusunu cevaplar.
/// Arayüz olarak tutuyoruz ki testlerde sahte (fake) bir sürümünü kullanabilelim.
/// </summary>
public interface IWindowChecker
{
    /// <returns>true: penceresi var, false: yok, null: bilinemedi (kural uygulanmaz).</returns>
    bool? HasVisibleWindow(string exePath);
}

public sealed class ProcessWindowChecker : IWindowChecker
{
    private readonly WindowScanner _scanner = new();

    public bool? HasVisibleWindow(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return null;

        string processName = Path.GetFileNameWithoutExtension(exePath);
        bool foundRunning = false;

        foreach (Process process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                string? file = TryGetPath(process);
                if (file is null) continue;   // yol okunamadı, bu süreci atla
                if (!string.Equals(file, exePath, StringComparison.OrdinalIgnoreCase)) continue;

                foundRunning = true;
                if (_scanner.HasVisibleWindow(process.Id)) return true;
            }
        }

        // Çalışan süreç bulunduysa ve hiçbirinin penceresi yoksa: false. Hiç bulunamadıysa: bilinmiyor.
        return foundRunning ? false : null;
    }

    private static string? TryGetPath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch { return null; }   // Yönetici izni gerekiyorsa çökmeyelim, sadece "bilinmiyor" diyelim
    }
}