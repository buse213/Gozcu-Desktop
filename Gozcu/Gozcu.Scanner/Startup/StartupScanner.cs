using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Gozcu.Scanner;

public class StartupItemInfo
{
    public string Name { get; set; } = string.Empty;

    // Kayıt defterindeki ham komut (Başlangıç klasöründe dosyanın yolu)
    public string Command { get; set; } = string.Empty;

    // Komuttan ayıklanan exe yolu
    public string ExePath { get; set; } = string.Empty;

    // HKCU-Run, HKCU-RunOnce, HKLM-Run, HKLM-RunOnce,
    // HKLM-32bit-Run, HKLM-32bit-RunOnce veya StartupFolder
    public string LocationType { get; set; } = string.Empty;
}

/// <summary>
/// GOZ-06 (US-010): Run/RunOnce anahtarlarını ve Başlangıç klasörlerini okur.
/// Kayıt defterine yazmaz, yalnızca okur. Yetki yoksa çökmez, o kaynağı atlar.
/// </summary>
public class StartupScanner
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunOncePath = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

    private static readonly Regex ExeRegex =
        new(@"^(.+?\.exe)(?=\s|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public List<StartupItemInfo> ScanStartupItems()
    {
        var items = new List<StartupItemInfo>();

        // 1. Kayıt defteri: kullanıcı ve makine
        items.AddRange(ReadRegistryValues(Registry.CurrentUser, RunPath, "HKCU-Run"));
        items.AddRange(ReadRegistryValues(Registry.CurrentUser, RunOncePath, "HKCU-RunOnce"));
        items.AddRange(ReadRegistryValues(Registry.LocalMachine, RunPath, "HKLM-Run"));
        items.AddRange(ReadRegistryValues(Registry.LocalMachine, RunOncePath, "HKLM-RunOnce"));

        // 2. 32 bit görünüm (WOW6432Node). 64 bit süreçte varsayılan görünüm 64 bit olduğu için ayrıca okunur.
        if (Environment.Is64BitProcess)
            items.AddRange(ScanRegistry32BitView());

        // 3. Başlangıç klasörleri
        items.AddRange(ScanStartupFolders());

        return items;
    }

    private static List<StartupItemInfo> ReadRegistryValues(
        RegistryKey baseKey, string subKeyPath, string locationTag)
    {
        var results = new List<StartupItemInfo>();
        try
        {
            using RegistryKey? key = baseKey.OpenSubKey(subKeyPath, false);
            if (key == null)
                return results;

            foreach (string valueName in key.GetValueNames())
            {
                string rawCommand = key.GetValue(valueName)?.ToString() ?? string.Empty;

                results.Add(new StartupItemInfo
                {
                    Name = valueName,
                    Command = rawCommand,
                    ExePath = ExtractExePath(rawCommand),
                    LocationType = locationTag
                });
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            // Yetki yoksa veya anahtar okunamıyorsa çökmeden devam eder
        }

        return results;
    }

    private static List<StartupItemInfo> ScanRegistry32BitView()
    {
        var results = new List<StartupItemInfo>();
        try
        {
            using RegistryKey baseKey =
                RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);

            results.AddRange(ReadRegistryValues(baseKey, RunPath, "HKLM-32bit-Run"));
            results.AddRange(ReadRegistryValues(baseKey, RunOncePath, "HKLM-32bit-RunOnce"));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            // Yetki veya erişim kısıtında çökmeden devam eder
        }

        return results;
    }

    private static List<StartupItemInfo> ScanStartupFolders()
    {
        var results = new List<StartupItemInfo>();

        string[] startupPaths =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
        };

        foreach (string path in startupPaths)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                    continue;

                foreach (string file in Directory.GetFiles(path))
                {
                    // Windows'un kendi gizli dosyası, başlangıç öğesi değil
                    if (Path.GetFileName(file).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                        continue;

                    results.Add(new StartupItemInfo
                    {
                        Name = Path.GetFileNameWithoutExtension(file),
                        Command = file,
                        ExePath = file,
                        LocationType = "StartupFolder"
                    });
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                // Bir klasör okunamazsa diğerine geçer
            }
        }

        return results;
    }

    /// <summary>
    /// Komut satırından yalnızca .exe yolunu ayıklar.
    /// "C:\Program Files\App\app.exe" /start  ->  C:\Program Files\App\app.exe
    /// C:\Program Files\App\app.exe /silent   ->  C:\Program Files\App\app.exe
    /// </summary>
    public static string ExtractExePath(string? rawCommand)
    {
        if (string.IsNullOrWhiteSpace(rawCommand))
            return string.Empty;

        string command = Environment.ExpandEnvironmentVariables(rawCommand.Trim());

        // Tırnak içindeyse tırnaklar arasını al
        if (command.StartsWith('"'))
        {
            int closingQuote = command.IndexOf('"', 1);
            return closingQuote > 0
                ? command.Substring(1, closingQuote - 1)
                : command.Substring(1);
        }

        // Tırnaksız: ilk ".exe" ifadesine kadar (yolda boşluk olabilir)
        Match match = ExeRegex.Match(command);
        if (match.Success)
            return match.Groups[1].Value;

        // .exe geçmiyorsa ilk boşluğa kadar
        int firstSpace = command.IndexOf(' ');
        return firstSpace > 0 ? command.Substring(0, firstSpace) : command;
    }
}