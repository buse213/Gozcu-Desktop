using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace Gozcu.App;

internal static class ScanElevation
{
    private const string RestartArgument = "--elevated-scan";
    private const int UserCancelled = 1223;

    internal static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// Gözcü'yü yönetici olarak yeniden başlatır. Kullanıcının seçtiği tarama türü de aktarılır,
    /// böylece yeni örnek "Hangi taramayı yapmak istersiniz?" sorusunu tekrar sormaz.
    /// </summary>
    internal static bool TryRestart(Gozcu.Detection.ScanType scanType)
    {
        // Use the apphost even when the original instance was started via dotnet.
        string appHost = Path.ChangeExtension(typeof(App).Assembly.Location, ".exe");
        var startInfo = new ProcessStartInfo(appHost)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add(RestartArgument);
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add(scanType.ToString());

        try
        {
            using Process? child = Process.Start(startInfo);
            return child != null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UserCancelled)
        {
            return false;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            AppLog.Write($"Gözcü yönetici olarak başlatılamadı: {ex.Message}");
            return false;
        }
    }

    // Biçim: --elevated-scan <önceki süreç no> [Quick|Full]. Tür yoksa (eski biçim) soru yeniden sorulur.
    internal static bool IsRestart(string[] args) =>
        args.Length is 2 or 3 && args[0] == RestartArgument && IsAdministrator();

    /// <summary>Yeniden başlatmada aktarılan tarama türü; yoksa ya da tanınmıyorsa null.</summary>
    internal static Gozcu.Detection.ScanType? RestartScanType(string[] args) =>
        args.Length == 3 && Enum.TryParse(args[2], ignoreCase: false, out Gozcu.Detection.ScanType type)
            && Enum.IsDefined(type)
            ? type
            : null;

    internal static bool WaitForPreviousInstance(string processId)
    {
        if (!int.TryParse(processId, out int id) || id <= 0 || id == Environment.ProcessId)
            return false;

        try
        {
            using Process previous = Process.GetProcessById(id);
            return previous.WaitForExit(10_000);
        }
        catch (ArgumentException)
        {
            // The previous instance has already exited.
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            AppLog.Write($"Önceki Gözcü örneği beklenemedi: {ex.Message}");
            return false;
        }
    }
}
