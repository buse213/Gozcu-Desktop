# Test Raporu

Tarih: Aralık 2026 · Dal: `develop` (GOZ-33 öncesi son durum) · Tanım sürümü: 2026.11.26.1

## 1. Otomatik testler (xUnit)

Çalıştırma: Visual Studio → **Test → Run All Tests** ya da `dotnet test Gozcu\Gozcu.sln`

**Sonuç (06.12.2026):** 199 testten **198 başarılı, 0 başarısız**, 1 atlandı (`ManualFullScanTest`, gerçek diski taradığı için elle çalıştırılır). Toplam süre 7,6 sn.

| Alan | Test dosyası | Test sayısı | Neyi doğrular |
|---|---|---|---|
| Puanlama | `FindingEvaluatorTests` | 20 + 10 durum | Kart puanları, eşikler, ad taklidi, tanınan yayıncı −3 |
| | `ScoringWeightsTests`, `RiskScorerTests` | 1 + 4 durum | Ağırlıklar ve imza puanı |
| | `HiddenMediaRuleTests` | 5 | Penceresiz kamera/mikrofon +4, bilinmeyen pencere durumu |
| | `InputSignalTests` | 11 | Klavye/ekran sinyali (gerçek osk.exe dahil), Realtek yanlış alarmı |
| | `FalseAlarmTests` | 6 | GOZ-32: silinmiş dosya kaydı, Discord güvenilir yayıncı |
| Tarama | `QuickScannerTests`, `FullScannerTests`, `FileSystemScannerTests` | 9 + 5 + 8 | Akış, iptal, duraklatma, kalan süre, atlanan klasörler |
| | `ScannerTests`, `StartupScannerTests`, `ServiceAndTaskScannerTests`, `WindowScannerTests` | 9 + 12 + 16 + 2 | Süreç/başlangıç/hizmet/görev okuma, pencere kontrolü |
| Kamera/mikrofon | `ErisimKaydiHesaplayiciTests` | 9 + 4 durum | "Şu an aktif mi" hesabı |
| | `HardwareAccessMonitorTests`, `ErisimKaydiExtensionsTests` | 15 + 3 | İlk kullanım olayı, tanıdık uygulamalar, başlat/durdur |
| Tanımlar | `DefinitionTests` | 13 | İmza doğrulama, bozuk/değiştirilmiş dosya reddi, sürüm |
| Veri | `TrustListTests` | 7 + 4 durum | Güvenilir liste, özetle eşleşme |
| | `QuarantineServiceTests` | 8 | Karantinaya alma, geri yükleme, özet uyuşmazlığı |
| | `ScanHistoryStoreTests`, `ScanReportSerializerTests`, `DatabaseTests` | 4 + 5 + 1 | Geçmiş, rapor JSON'u, migration |
| Gizlilik | `FalsePositiveReporterTests` | 7 | Onaysız ya da adres boşken **ağa hiç istek çıkmıyor**. Giden pakette yalnızca `name`, `publisher`, `fileHash` var, dosya yolu yok |

## 2. Yanlış alarm denemesi (GOZ-32)

Meşru programlar kurulu bir bilgisayarda (Discord, Teams, Chrome, Edge) normal ve yönetici olarak hızlı tarama yapıldı.

| | Bulgu sayısı |
|---|---|
| Düzeltme öncesi | 5 (hepsi Orta, hepsi meşru) |
| Düzeltme sonrası | 1 (yeni Teams Store kısayolu, bilinen sınırlama) |

Chrome ve Edge iki taramada da temiz çıktı. Ayrıntılar, imza kontrolleri ve yapılan düzeltmeler: [Yanlış alarm raporu](yanlis-alarm-raporu.md)

Ek gözlem (GOZ-29): İlk taramada imzalı Realtek ses servisi `RtkAudUService` klavye sinyali yüzünden Orta çıkıyordu. "Penceresizlik tek başına yetmez" kuralıyla giderildi.

## 3. Kurulum testi (GOZ-25)

Önce geliştirici bilgisayarında (Windows 11 Home) yapıldı. 31.12.2026'da ayrıca .NET kurulu olmayan başka bir bilgisayarda kurulum, hızlı tarama, PDF ve kaldırma denendi.

| Kontrol | Sonuç |
|---|---|
| Kurulum tamamlanıyor, uygulama `C:\Program Files\Gozcu` altından açılıyor | ✅ |
| Başlat menüsü ve masaüstü kısayolu | ✅ |
| "Windows ile başlat" → `HKCU\...\Run\Gozcu = "…\Gozcu.App.exe" -tray` | ✅ |
| `Gozcu.App.exe` ve kurulum dosyası imzalı (`CN=Gozcu Test (NDM Staj)`) | ✅ |
| Kaldırma: kısayollar, kurulum klasörü, açılış kaydı silindi | ✅ |
| Kaldırma: `%LocalAppData%\Gozcu` (geçmiş, karantina) korundu | ✅ (bilinçli) |
| .NET kurulu olmayan temiz bilgisayarda kurulum, hızlı tarama, PDF ve kaldırma | ✅ (31.12.2026). Yayıncı uyarısı test sertifikası nedeniyle beklendiği gibi çıktı |

## 4. Elle yapılan diğer testler

| Özellik | Kart | Sonuç |
|---|---|---|
| Yanlış alarm bildirimi: İptal satırı bırakıyor, Hayır güvenilir listeye ekleyip hiçbir şey göndermiyor, Store kısayolunda anlaşılır uyarı | GOZ-24 | ✅ |
| PDF rapor (Türkçe karakterler dahil) | GOZ-19 | ✅ |
| Zamanlanmış tarama (`-background`), kilit nedeniyle aynı anda iki tarama yok | GOZ-20, GOZ-18 | ✅ |
| Karantinaya alma ve geri yükleme | GOZ-17 | ✅ |

## 5. Bilinen sınırlamalar

- **Microsoft Store kısayolları** (ör. `WindowsApps\…\ms-teams.exe`): imza ve özet okunamıyor. Açılışta başlıyorsa Orta çıkıyor ve güvenilir listeye eklenemiyor. Öneri: kısayolun hedef paketinden doğrulama (ayrı kart).
- **AppData'ya kurulan meşru programlar** (OneDrive, Discord): imzalı ama yayıncısı listede değilse Orta çıkabiliyor. Kullanıcı **Güvenilir** ile kapatabilir.
- **Test sertifikası:** Başka bilgisayarlarda "bilinmeyen yayıncı" uyarısı çıkıyor. Şirket sertifikası gelirse sadece parmak izi değişir.
- **Bildirim adresi** tanımlı değil. Yanlış alarm bildirimi onaylansa da gönderilmiyor ve kullanıcıya bu açıkça söyleniyor.
