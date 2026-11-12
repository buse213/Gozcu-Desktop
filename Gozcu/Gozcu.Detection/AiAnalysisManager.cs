using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace Gozcu.Scanner
{
    public class StartupItemInfo
    {
        public string Name { get; set; }
        public string ExePath { get; set; }
        public string LocationType { get; set; } // Registry veya Folder
    }

    /// <summary>
    /// GOZ-06 (US-010) gereksinimlerine uygun olarak Run/RunOnce ve Başlangıç klasörlerini tarar.
    /// Yönetici yetkisi olmadığında çökmez (try-catch güvencesiyle).
    /// </summary>
    public class StartupScanner
    {
        public List<StartupItemInfo> ScanStartupItems()
        {
            var items = new List<StartupItemInfo>();

            // 1. Kayıt Defteri (Registry) Taraması: HKCU ve HKLM (32-bit/64-bit görünüm dahil)
            items.AddRange(ScanRegistryHive(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU-Run"));
            items.AddRange(ScanRegistryHive(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU-RunOnce"));
            items.AddRange(ScanRegistryHive(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKLM-Run"));
            items.AddRange(ScanRegistryHive(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM-RunOnce"));

            // 32-bit sistemler / WoW64 Redirection için 32-bit görünüm desteği
            items.AddRange(ScanRegistry32BitView());

            // 2. Başlangıç Klasörleri (Startup Folders) Taraması
            items.AddRange(ScanStartupFolders());

            return items;
        }

        private List<StartupItemInfo> ScanRegistryHive(RegistryKey hive, írus subKeyPath, string locationTag)
        // Metot imza düzeltmesi:
        private List<StartupItemInfo> ScanRegistryHive(RegistryKey hive, string subKeyPath, string locationTag)
        {
            var results = new List<StartupItemInfo>();
            try
            {
                using (var key = hive.OpenSubKey(subKeyPath, false))
                {
                    if (key != null)
                    {
                        foreach (string valueName in key.GetValueNames())
                        {
                            string rawData = key.GetValue(valueName)?.ToString();
                            string cleanPath = ExtractExePath(rawData);

                            results.Add(new StartupItemInfo
                            {
                                Name = valueName,
                                ExePath = cleanPath,
                                LocationType = locationTag
                            });
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Yönetici yetkisi yoksa çökmez, sessizce geçer (Trello kuralı)
            }
            catch (Exception)
            {
                // Diğer olası okuma hatalarında uygulamanın kararlılığını korur
            }
            return results;
        }

        private List<StartupItemInfo> ScanRegistry32BitView()
        {
            var results = new List<StartupItemInfo>();
            try
            {
                // 32-bit Registry Görünümü (RegistryView.Registry32)
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                {
                    using (var key = baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                    {
                        if (key != null)
                        {
                            foreach (string valueName in key.GetValueNames())
                            {
                                string rawData = key.GetValue(valueName)?.ToString();
                                results.Add(new StartupItemInfo
                                {
                                    Name = valueName,
                                    ExePath = ExtractExePath(rawData),
                                    LocationType = "HKLM-32bit-Run"
                                });
                            }
                        }
                    }
                }
            }
            catch
            {
                // Yetki veya erişim kısıtında çökme engellenir
            }
            return results;
        }

        private List<StartupItemInfo> ScanStartupFolders()
        {
            var results = new List<StartupItemInfo>();
            try
            {
                // Ortak Başlangıç ve Kullanıcı Başlangıç Klasörleri
                string[] startupPaths = {
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
                };

                foreach (string path in startupPaths)
                {
                    if (Directory.Exists(path))
                    {
                        foreach (string file in Directory.GetFiles(path))
                        {
                            results.Add(new StartupItemInfo
                            {
                                Name = Path.GetFileNameWithoutExtension(file),
                                ExePath = file,
                                LocationType = "StartupFolder"
                            });
                        }
                    }
                }
            }
            catch
            {
                // Klasör erişim hatalarında çökme engellenir
            }
            return results;
        }

        /// <summary>
        /// Kayıt defterindeki tırnak içli veya argümanlı komut satırından sadece .exe yolunu ayıklar.
        /// Örnek: "C:\App\test.exe" /start -> C:\App\test.exe
        /// </summary>
        private string ExtractExePath(string rawCommand)
        {
            if (string.IsNullOrWhiteSpace(rawCommand)) return string.Empty;

            rawCommand = rawCommand.Trim();

            // Eğer tırnak içine alınmışsa ("C:\Path\file.exe")
            if (rawCommand.StartsWith("\""))
            {
                int secondQuoteIndex = rawCommand.IndexOf('"', 1);
                if (secondQuoteIndex > 0)
                {
                    return rawCommand.Substring(1, secondQuoteIndex - 1);
                }
            }

            // Tırnak yoksa ilk boşluğa kadar olan kısmı al (argümanları temizle)
            int firstSpaceIndex = rawCommand.IndexOf(' ');
            if (firstSpaceIndex > 0)
            {
                return rawCommand.Substring(0, firstSpaceIndex);
            }

            return rawCommand;
        }
    }
}
