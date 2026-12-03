# GOZ-32 – Yanlış Alarm Denemesi Raporu

**Tarih:** 02.12.2026
**Tanım sürümü:** 2026.11.26.1
**Tarama:** Hızlı tarama, bir kez normal kullanıcı, bir kez yönetici olarak
**Test edilen programlar (bilgisayarda kurulu olanlar):** Discord, Microsoft Teams (yeni + eski klasik kaydı), Google Chrome, Microsoft Edge
**Zararlı yazılım örneği kullanılmadı.**

## 1. Düzeltme öncesi sonuçlar

Normal ve yönetici taramalarında aynı 5 bulgu çıktı (335 / 334 öğe incelendi). Hepsi meşru programlar, hepsi **Orta**.

| # | Program | Yol | Kategori | Seviye | Puan | Neden |
|---|---|---|---|---|---|---|
| 1 | Discord.exe | `AppData\Local\Discord\app-1.0.9268\Discord.exe` | Ses | Orta | 3 | Mikrofon kaydı +1, AppData +2. **Dosya artık yok** (Discord güncellenmiş, eski sürüm klasörü silinmiş). İmza okunamadığı için yayıncı indirimi uygulanmadı. |
| 2 | Discord.exe | aynı yol | Kamera | Orta | 3 | Kamera kaydı +1, AppData +2. Aynı neden. |
| 3 | Teams.exe (klasik) | `AppData\Local\Microsoft\Teams\current\Teams.exe` | Ses | Orta | 3 | Mikrofon kaydı +1, AppData +2. **Dosya artık yok** (klasik Teams kaldırılmış). |
| 4 | Discord | `AppData\Local\Discord\Discord.exe` | Kalıcı yerleşim | Orta | 3 | Açılışta başlıyor +1, AppData +2. İmza **geçerli** ama yayıncı (`Discord Inc.`) güvenilir listede değildi. |
| 5 | Teams (yeni) | `AppData\Local\Microsoft\WindowsApps\MSTeams_8wekyb3d8bbwe\ms-teams.exe` | Kalıcı yerleşim | Orta | 3 | Açılışta başlıyor +1, AppData +2. Bu dosya Store uygulama kısayolu, imza okunamıyor ("Sistem dosyaya erişemiyor"). |

Chrome ve Edge bulgu vermedi (doğru sonuç).

İmzalar `Get-AuthenticodeSignature` ile ayrıca kontrol edildi:

| Dosya | Sonuç |
|---|---|
| `Discord\app-1.0.9268\Discord.exe` | Dosya bulunamadı |
| `Discord\Discord.exe` | Valid, `CN=Discord Inc.` |
| `Teams\current\Teams.exe` | Dosya bulunamadı |
| `WindowsApps\MSTeams_8wekyb3d8bbwe\ms-teams.exe` | Sistem dosyaya erişemiyor (kısayol) |

## 2. Yapılan düzeltmeler

| Sorun | Düzeltme | Etkilenen bulgular |
|---|---|---|
| Silinmiş dosyaya ait eski mikrofon/kamera kaydı Orta çıkıyor | **Kural:** Dosya diskte yoksa imza ve klasör puanı verilmez. Sadece kayıt puanı (+1) kalır, sonuç **Düşük** olur. Gerekçeye "Program dosyası artık yok" notu eklenir. Kayıt **şu an aktifse** aktif ve penceresiz kuralları yine uygulanır, yani kaçış yolu olmaz. | 1, 2, 3 |
| Discord imzalı ama tanınmıyor | **Liste:** `Discord Inc.` `KnownTrustedPublishers` listesine eklendi. 1 + 2 − 3 = 0, sonuç **Düşük**. İmzasız sahte bir "Discord" yine Yüksek çıkar. | 4 |

Kod: `FindingEvaluator.EvaluateMediaAccess`, `MediaAccessScanResult.FileMissing`, `ScannerMediaAccessSource`, `KnownTrustedPublishers`
Testler: `Gozcu.Tests/FalseAlarmTests.cs` (6 test)

## 3. Düzeltilmeyen / bilinen sınırlama

| Bulgu | Neden düzeltilmedi | Öneri |
|---|---|---|
| 5 – Yeni Teams (`ms-teams.exe`, WindowsApps kısayolu) | Kısayolun imzası okunamıyor. `WindowsApps` klasörünü güvenli saymak doğru olmaz, çünkü kullanıcının yazabildiği bir klasör ve zararlı yazılım buraya dosya koyabilir. | Ayrı kart: Kısayolun hedef paketini (`C:\Program Files\WindowsApps\...`) okuyup imzayı oradan doğrulamak. O zamana kadar kullanıcı **Güvenilir** butonunu kullanabilir. |

## 4. Düzeltme sonrası beklenen sonuç

| # | Program | Önce | Sonra |
|---|---|---|---|
| 1–3 | Silinmiş Discord / klasik Teams kayıtları | Orta | Düşük |
| 4 | Discord (açılış) | Orta | Düşük |
| 5 | Yeni Teams (açılış) | Orta | Orta (bilinen sınırlama) |

Doğrulama: Düzeltmeden sonra aynı bilgisayarda hızlı tarama tekrarlandı (normal: 340 öğe, yönetici: 341 öğe). Sonuç: 5 bulgu → 1 bulgu. Kalan tek bulgu yeni Teams kısayolu (bilinen sınırlama, Bölüm 3). Chrome ve Edge yine temiz.