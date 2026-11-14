using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using Microsoft.Win32.TaskScheduler;
using Gozcu.Scanner.Models;

namespace Gozcu.Scanner
{
    public class ServiceAndTaskScanner
    {
        public List<StartupItem> ScanPersistentItems()
        {
            var items = new List<StartupItem>();

            // 1. Zamanlanmış Görevler Taraması (TaskScheduler NuGet)
            try
            {
                using (TaskService ts = new TaskService())
                {
                    foreach (var task in ts.AllTasks)
                    {
                        try
                        {
                            if (task.Path.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase))
                                continue;

                            if (task.Definition.Actions != null)
                            {
                                foreach (var action in task.Definition.Actions)
                                {
                                    if (action is ExecAction execAction)
                                    {
                                        string command = $"{execAction.Path} {execAction.Arguments}".Trim();
                                        string exePath = ExtractExePath(execAction.Path);

                                        items.Add(new StartupItem
                                        {
                                            Name = task.Name,
                                            Path = task.Path,
                                            Command = command,
                                            ExePath = exePath,
                                            Category = "Zamanlanmış Görev",
                                            Tag = "kalıcı yerleşim"
                                        });
                                    }
                                }
                            }
                        }
                        catch (Exception)
                        {
                            // Tekil görev hatası yutulur
                        }
                    }
                }
            }
            catch (Exception)
            {
                // TaskScheduler genel hata koruması
            }

            // 2. Otomatik Başlayan Hizmetler Taraması (WMI - Win32_Service)
            try
            {
                string query = "SELECT * FROM Win32_Service WHERE StartMode = 'Auto'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject service in searcher.Get())
                    {
                        try
                        {
                            string pathName = service["PathName"]?.ToString();
                            if (string.IsNullOrEmpty(pathName)) continue;

                            string exePath = ExtractExePath(pathName);
                            string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

                            if (!string.IsNullOrEmpty(exePath) &&
                                !exePath.StartsWith(windowsFolder, StringComparison.OrdinalIgnoreCase))
                            {
                                items.Add(new StartupItem
                                {
                                    Name = service["Name"]?.ToString() ?? "Bilinmeyen Servis",
                                    Path = pathName,
                                    Command = pathName,
                                    ExePath = exePath,
                                    Category = "Otomatik Hizmet",
                                    Tag = "kalıcı yerleşim"
                                });
                            }
                        }
                        catch (Exception)
                        {
                            // Tekil servis hatası yutulur
                        }
                    }
                }
            }
            catch (Exception)
            {
                // WMI genel hata koruması
            }

            return items;
        }

        private string ExtractExePath(string pathInput)
        {
            if (string.IsNullOrWhiteSpace(pathInput)) return string.Empty;

            string cleaned = pathInput.Trim();
            if (cleaned.StartsWith("\""))
            {
                int closingIndex = cleaned.IndexOf('"', 1);
                if (closingIndex > 0)
                {
                    return cleaned.Substring(1, closingIndex - 1);
                }
            }

            int spaceIndex = cleaned.IndexOf(' ');
            if (spaceIndex > 0)
            {
                return cleaned.Substring(0, spaceIndex);
            }

            return cleaned;
        }
    }
}