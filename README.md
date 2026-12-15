# Gözcü – Casus Yazılım Tarayıcı

Gözcü, Windows bilgisayarlarda kullanıcının haberi olmadan **klavye, ekran, mikrofon ve kamerayı izleyen** yazılımları tespit eden bir masaüstü uygulamasıdır. Çalışan süreçleri, açılışta başlayan öğeleri ve kamera/mikrofon erişim kayıtlarını inceler. Her bulguyu sade Türkçe bir gerekçe ve risk seviyesiyle (Düşük / Orta / Yüksek / Kritik) gösterir.

> NDM Software staj projesi. Gözcü hiçbir veriyi kullanıcı izni olmadan bilgisayar dışına göndermez.

## Özellikler

- **Hızlı tarama:** Çalışan süreçler, başlangıç öğeleri, kamera ve mikrofon erişimi. Kısa sürer.
- **Tam tarama:** Tüm sürücüler, hizmetler ve zamanlanmış görevler. Duraklatılabilir, iptal edilebilir.
- **Puanlama:** İmza durumu, konum, ad taklidi, açılışta başlama, penceresiz kamera/mikrofon kullanımı, klavye dinleme ve ekran yakalama işlevleri.
- **İmzalı tanım dosyası:** Bilinen casus yazılımların listesi ECDSA ile imzalı gelir. İmzası bozuk dosya reddedilir.
- **Bulgu aksiyonları:** Yoksay, Güvenilir, Bu yanlış alarm, Karantina (geri alınabilir).
- **Arka plan izleme:** Bir uygulama kamerayı ya da mikrofonu ilk kez kullandığında Windows bildirimi gösterir.
- **Zamanlanmış tarama**, **tarama geçmişi** ve **PDF rapor**.

Kullanım için: [Kullanıcı kılavuzu](docs/kullanici-kilavuzu.md)

## Gereksinimler

| Ne | Sürüm |
|---|---|
| İşletim sistemi | Windows 10 (1809 ve üstü) ya da Windows 11, 64 bit |
| Geliştirme ortamı | Visual Studio 2022 (17.8+), **".NET masaüstü geliştirme"** iş yükü |
| SDK | .NET 8 SDK |
| Kurulum dosyası için (isteğe bağlı) | Inno Setup 7 |

## Çalıştırma

```powershell
git clone https://github.com/buse213/Gozcu-Desktop.git
cd Gozcu-Desktop
```

1. `Gozcu\Gozcu.sln` dosyasını Visual Studio ile aç.
2. Başlangıç projesi olarak **Gozcu.App**'i seç (Solution Explorer → sağ tık → *Set as Startup Project*).
3. **F5** ile çalıştır. NuGet paketleri ilk derlemede kendiliğinden iner.

Veritabanı ilk açılışta `%LocalAppData%\Gozcu` altında kendiliğinden oluşur, elle bir şey yapmak gerekmez.

Uygulama yönetici izni olmadan da çalışır. Bu durumda bazı sistem süreçleri okunamaz ve rapora "Sınırlı tarama" notu düşülür. Tam sonuç için Gözcü tarama sırasında yönetici izni ister.

Komut satırından:

```powershell
dotnet build Gozcu\Gozcu.sln
dotnet run --project Gozcu\Gozcu.App
```

## Testler

Visual Studio'da **Test → Run All Tests**, ya da:

```powershell
dotnet test Gozcu\Gozcu.sln
```

`ManualFullScanTest` gerçek diski taradığı için varsayılan olarak atlanır (`Skip`). Sonuçlar: [Test raporu](docs/test-raporu.md)

## Kurulum dosyası

```powershell
.\installer\build-installer.ps1 -Thumbprint <kod-imzalama-sertifikası-parmak-izi>
```

Sonuç: `installer\output\Gozcu-Kurulum-<sürüm>.exe` (self-contained, hedef bilgisayarda .NET gerekmez). Parmak izi verilmezse kurulum imzasız üretilir. Ayrıntılar `installer\build-installer.ps1` dosyasının başında.

## Klasör yapısı

```
Gozcu-Desktop/
├─ Gozcu/
│  ├─ Gozcu.sln
│  ├─ Gozcu.App/         WPF arayüz: pencereler, tepsi simgesi, bildirimler, PDF, zamanlanmış tarama
│  ├─ Gozcu.Scanner/     İşletim sisteminden ham bilgi toplar: süreçler, başlangıç öğeleri,
│  │                     hizmetler/görevler, kamera-mikrofon kayıtları, Authenticode imzası, import tablosu
│  ├─ Gozcu.Detection/   Puanlama ve karar: FindingEvaluator, ScoringWeights, tanım dosyası doğrulama,
│  │                     hızlı/tam tarama akışı, yanlış alarm bildirimi
│  ├─ Gozcu.Monitor/     Arka plan kamera/mikrofon izleyicisi (kayıt defteri değişiklik bildirimi)
│  ├─ Gozcu.Data/        SQLite (EF Core): ayarlar, güvenilir liste, karantina, tarama geçmişi, tanımlar
│  └─ Gozcu.Tests/       xUnit testleri
├─ installer/            Inno Setup betiği, derleme ve imzalama betikleri
├─ tools/
│  └─ Gozcu.DefinitionSigner/   Tanım dosyası anahtar üretme / imzalama / doğrulama aracı
└─ docs/                 Belgeler (aşağıda)
```

Proje bağımlılıkları: `App → Detection, Data, Monitor, Scanner`, `Detection → Scanner`, `Data → Detection`, `Monitor → Data, Scanner`.

## Belgeler

| Belge | İçerik |
|---|---|
| [Kullanıcı kılavuzu](docs/kullanici-kilavuzu.md) | Uygulamanın kullanımı |
| [Teknoloji belgesi](docs/teknoloji.md) | Kullanılan teknolojiler, sürümler, lisanslar, veri konumları |
| [Karar kayıtları](docs/karar-kayitlari.md) | Monitor mimarisi, imzanın Scanner'da olması, tanım dosyası ve diğer kararlar |
| [Tanım dosyası şeması](docs/tanim-dosyasi-semasi.md) | `definitions.json` biçimi ve imzası |
| [Test raporu](docs/test-raporu.md) | Otomatik testler, yanlış alarm denemesi, kurulum testi |
| [Yanlış alarm raporu](docs/yanlis-alarm-raporu.md) | GOZ-32 deneme sonuçları |

## Çalışma düzeni

Her iş bir Trello kartıdır (`GOZ-xx`). Kart için `develop`'tan `feature/GOZ-xx-kisa-ad` dalı açılır, PR ile `develop`'a birleştirilir. Commit mesajları kart numarasıyla başlar: `GOZ-xx: ...`

**Güvenlik:** Tanım dosyasını imzalayan özel anahtar (`*.pem`) ve kod imzalama sertifikası (`*.pfx`) asla depoya eklenmez. `.gitignore` bu dosyaları dışarıda tutar.

## Lisans

[MIT](LICENSE) © 2026 NDM Software

Kullanılan üçüncü taraf paketler kendi lisanslarıyla gelir (MIT ve Apache-2.0). Liste: [Teknoloji belgesi](docs/teknoloji.md#nuget-paketleri)
