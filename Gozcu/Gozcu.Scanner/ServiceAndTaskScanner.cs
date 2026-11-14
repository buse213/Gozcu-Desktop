using System.Management;
using Microsoft.Win32.TaskScheduler;

namespace Gozcu.Scanner;

/// <summary>
/// GOZ-11 (US-010): Zamanlanmış görevleri ve otomatik başlayan hizmetleri okur.
/// Yalnızca okur, görev veya hizmet üzerinde hiçbir değişiklik yapmaz.
/// Sonuçlar GOZ-06'daki StartupItemInfo modeliyle döner.
/// </summary>
public class ServiceAndTaskScanner
{
    public const string ScheduledTaskTag = "ScheduledTask";
    public const string ServiceTag = "Service";

    // Okunamayan kaynaklar burada toplanır; rapor "sınırlı tarama" notunu buradan üretebilir.
    public List<string> Warnings { get; } = new();

    public List<StartupItemInfo> ScanPersistentItems(bool skipMicrosoftWindowsTasks = true)
    {
        Warnings.Clear();

        var items = new List<StartupItemInfo>();
        items.AddRange(ScanScheduledTasks(skipMicrosoftWindowsTasks));
        items.AddRange(ScanServices());
        return items;
    }

    private List<StartupItemInfo> ScanScheduledTasks(bool skipMicrosoftWindowsTasks)
    {
        var results = new List<StartupItemInfo>();
        int unreadable = 0;

        try
        {
            using var taskService = new TaskService();

            foreach (var task in taskService.AllTasks)
            {
                try
                {
                    if (!task.Enabled || ShouldSkipTask(task.Path, skipMicrosoftWindowsTasks))
                        continue;

                    foreach (var action in task.Definition.Actions)
                    {
                        // COM, e-posta gibi eylemler çalıştırılabilir bir dosya değildir
                        if (action is not ExecAction exec)
                            continue;

                        results.Add(new StartupItemInfo
                        {
                            Name = task.Path,   // örn. \GoogleUpdater\GoogleUpdaterTaskUser...
                            Command = $"{exec.Path} {exec.Arguments}".Trim(),
                            ExePath = StartupScanner.ExtractExePath(exec.Path),
                            LocationType = ScheduledTaskTag
                        });
                    }
                }
                catch (Exception)
                {
                    unreadable++;   // tek bir bozuk görev taramayı durdurmasın
                }
            }
        }
        catch (Exception ex)
        {
            Warnings.Add("Zamanlanmış görevler okunamadı: " + ex.Message);
        }

        if (unreadable > 0)
            Warnings.Add($"{unreadable} zamanlanmış görev okunamadı.");

        return results;
    }

    private List<StartupItemInfo> ScanServices()
    {
        var results = new List<StartupItemInfo>();
        string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        int unreadable = 0;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, PathName FROM Win32_Service WHERE StartMode = 'Auto'");
            using ManagementObjectCollection services = searcher.Get();

            foreach (ManagementObject service in services)
            {
                using (service)
                {
                    try
                    {
                        string? pathName = service["PathName"]?.ToString();
                        if (string.IsNullOrWhiteSpace(pathName))
                            continue;

                        string exePath = StartupScanner.ExtractExePath(pathName);
                        if (exePath.Length == 0 || IsUnderDirectory(exePath, windowsFolder))
                            continue;   // Windows'un kendi hizmetleri

                        results.Add(new StartupItemInfo
                        {
                            Name = service["Name"]?.ToString() ?? "Bilinmeyen hizmet",
                            Command = pathName,
                            ExePath = exePath,
                            LocationType = ServiceTag
                        });
                    }
                    catch (Exception)
                    {
                        unreadable++;   // tek bir bozuk kayıt taramayı durdurmasın
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Warnings.Add("Hizmetler okunamadı: " + ex.Message);
        }

        if (unreadable > 0)
            Warnings.Add($"{unreadable} hizmet okunamadı.");

        return results;
    }

    /// <summary>
    /// Yol, verilen klasörün ALTINDA mı? "C:\Windows" için "C:\WindowsApps\x.exe" false döner.
    /// </summary>
    public static bool IsUnderDirectory(string? path, string directory)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(directory))
            return false;

        string root = directory.TrimEnd('\\', '/') + "\\";
        return path.Replace('/', '\\').StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// \Microsoft\Windows\ altındaki görevler Windows'un kendi görevleridir, istenirse atlanır.
    /// </summary>
    public static bool ShouldSkipTask(string? taskPath, bool skipMicrosoftWindowsTasks)
        => skipMicrosoftWindowsTasks
           && !string.IsNullOrEmpty(taskPath)
           && taskPath.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase);
}