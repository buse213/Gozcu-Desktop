# Teknoloji Belgesi

Son güncelleme: GOZ-33 (Aralık 2026). Sürümler `*.csproj` dosyalarıyla aynıdır. Bir paket güncellenirse bu tablo da güncellenmelidir.

## Platform

| Bileşen | Sürüm / Ayrıntı |
|---|---|
| Dil / çatı | C# 12, .NET 8 (LTS) |
| Hedef | `net8.0-windows`. Gozcu.App: `net8.0-windows10.0.17763.0` (toast bildirimleri için Windows 10 1809 API'leri) |
| Arayüz | WPF. Tepsi simgesi için WinForms `NotifyIcon` (yalnızca o kısım, `UseWindowsForms`) |
| Veritabanı | SQLite, Entity Framework Core 8 (migration'larla) |
| Test | xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.8.0 |
| Kurulum | Inno Setup 7, self-contained `win-x64` yayın |

## NuGet paketleri

| Paket | Sürüm | Proje | Ne için | Lisans |
|---|---|---|---|---|
| Microsoft.EntityFrameworkCore.Sqlite | 8.0.33 | Data | Veritabanı | MIT |
| Microsoft.EntityFrameworkCore.Design | 8.0.33 | Data | Migration üretimi (yalnızca geliştirme) | MIT |
| PeNet | 5.1.0 | Scanner | Exe import tablosu: klavye/ekran sinyali (GOZ-29) | Apache-2.0 |
| System.Management | 8.0.0 | Scanner | WMI: hizmet bilgileri | MIT |
| TaskScheduler | 2.12.2 | Scanner (App de kullanır) | Zamanlanmış görevleri okuma (tam tarama) ve zamanlanmış tarama oluşturma (GOZ-18) | MIT |
| Microsoft.Toolkit.Uwp.Notifications | 7.1.3 | App | Windows toast bildirimleri | MIT |
| PDFsharp | 6.2.4 | App | PDF rapor (GOZ-19) | MIT |
| xunit, xunit.runner.visualstudio, coverlet.collector | 2.9.3 / 4.0.1 / 6.0.0 | Tests | Testler | Apache-2.0 / MIT |

**Sürüm sabitlemeleri (bilinçli):**
- **PDFsharp 6.2.4:** 6.5.0 ve sonrası AGPL-3.0 lisanslı, bu yüzden güncellenmemeli.
- **PeNet 5.1.0:** 6.x sürümü .NET 10 gerektiriyor.

## Windows API'leri

| API | Nerede | Ne için |
|---|---|---|
| `WinVerifyTrust` (wintrust.dll) | Scanner/Signatures/AuthenticodeVerifier | Authenticode imza doğrulama (gömülü + katalog imzası) |
| `RegNotifyChangeKeyValue` (advapi32.dll) | Monitor/RegistryChangeWatcher | Kamera/mikrofon kayıtları değişince haber almak (döngüsüz bekleme) |
| Kayıt defteri `CapabilityAccessManager\ConsentStore` | Scanner/ConsentStore | Hangi uygulama kamera/mikrofonu ne zaman kullandı |
| Kayıt defteri `...\CurrentVersion\Run` | Scanner/Startup, App/AutoStart | Açılışta başlayan programlar, Gözcü'nün kendi açılış kaydı |
| user32.dll pencere işlevleri | Scanner/WindowScanner | Sürecin görünür penceresi var mı |
| WMI `Win32_Service` | Scanner/ServiceAndTaskScanner | Hizmetler ve çalıştırdıkları dosyalar |
| Görev Zamanlayıcı | App/ScheduledScanService | Zamanlanmış tarama görevi (`Gozcu Zamanlanmis Tarama`) |

## Güvenlik ve kriptografi

| Ne | Nasıl |
|---|---|
| Tanım dosyası imzası | ECDSA P-256 + SHA-256 (`System.Security.Cryptography`). Açık anahtar uygulamaya gömülü, özel anahtar depo dışında. Bkz. [Tanım dosyası şeması](tanim-dosyasi-semasi.md) |
| Dosya özeti | SHA-256, küçük harfli hex (`FileHash`). Güvenilir liste, karantina ve tanım eşleşmesinde aynı biçim |
| Uygulama ve kurulum imzası | Authenticode, `installer/sign.ps1` (`Set-AuthenticodeSignature`, zaman damgası: DigiCert). Şu an kendinden imzalı test sertifikası kullanılıyor |
| Yanlış alarm bildirimi | Yalnızca kullanıcı onayıyla, yalnızca ad + yayıncı + özet. Adres: `FalsePositiveReporting.EndpointUrl` (şimdilik boş, istek yapılmaz) |

## Veri konumları

| Konum | İçerik |
|---|---|
| `%LocalAppData%\Gozcu\gozcu.db` | SQLite veritabanı: ayarlar, güvenilir liste, karantina kayıtları, tarama geçmişi, tanımlar |
| `%LocalAppData%\Gozcu\Quarantine\` | Karantinaya alınan dosyalar |
| `%LocalAppData%\Gozcu\logs\gozcu.log` | Hata günlüğü |
| `C:\Program Files\Gozcu\` | Kurulum (salt okunur, uygulama buraya yazmaz) |
| `HKCU\...\CurrentVersion\Run` → `Gozcu` | "Windows ile başlat" açıksa: `"…\Gozcu.App.exe" -tray` |

## Komut satırı parametreleri (Gozcu.App)

| Parametre | Ne yapar |
|---|---|
| (yok) | Normal açılış |
| `-tray` | Pencere açmadan tepside başlar, arka plan izlemeyi açar (açılış kaydı bunu kullanır) |
| `-background` | Zamanlanmış tarama: pencere açmadan tarar, kaydeder, gerekirse bildirir, kapanır |

## Araçlar

| Araç | Kullanım |
|---|---|
| `tools/Gozcu.DefinitionSigner` | `keygen <klasör>` (depo dışına), `sign <json> <özel.pem>`, `verify <json> <açık.pem>` |
| `installer/build-installer.ps1` | Yayın, imzalama, Inno Setup paketleme |
| `dotnet ef migrations add <Ad> --project Gozcu\Gozcu.Data` | Yeni migration (Designer ve snapshot dosyalarıyla birlikte commit edilir) |
