# Karar Kayıtları

Her kayıt: **bağlam** (sorun neydi), **karar**, **sonuçlar** (neyi kazandık, neyi kabul ettik).

---

## KK-1: Monitor mimarisi (GOZ-07, GOZ-09, GOZ-10)

**Bağlam.** Bir uygulama kamerayı ya da mikrofonu kullanmaya başladığında kullanıcıya hemen haber vermek istiyoruz (US-016). Windows bu bilgiyi kayıt defterinde, `HKCU\...\CapabilityAccessManager\ConsentStore` altında tutuyor. Seçenekler:
1. Ayrı bir Windows hizmeti (servis) yazmak.
2. Uygulamanın içinde, kayıt defterini birkaç saniyede bir kontrol etmek (döngü).
3. Uygulamanın içinde, kayıt defteri **değişince** Windows'tan haber almak.

**Karar.** 3. seçenek. `Gozcu.Monitor` ayrı bir süreç değil, App'in içinde çalışan bir **kütüphane**:
- `RegistryChangeWatcher`: `RegNotifyChangeKeyValue` ile anahtarı izler. Değişiklik olmadıkça iş parçacığı uyur, CPU harcamaz. Peş peşe gelen değişiklikler 250 ms içinde tek olay sayılır.
- `HardwareAccessMonitor`: Değişince kayıtları okur ve bir uygulama **ilk kez** göründüyse `HardwareAccessDetected` olayını üretir. Başlangıçta var olan uygulamalar sessizce "tanıdık" sayılır (`SeenAppCache`).
- Kayıtları okuma ve "şu an aktif mi" hesabı Scanner'daki hazır koddan gelir (`ConsentStoreOkuyucu`). Monitor bunu yeniden yazmaz.
- Monitor uyarıyı **göstermez**, sadece olay üretir. Bildirimi App'teki `ToastService` gösterir. İzleme ayarı (GOZ-10) açılıp kapanınca Monitor başlar ya da durur.

**Sonuçlar.**
- ✅ Yönetici izni ve hizmet kurulumu gerekmiyor: `ConsentStore` kullanıcının kendi kayıt defterinde (HKCU).
- ✅ Boşta CPU kullanımı sıfıra yakın. Okuyucu ve izleyici arayüzlerle (`IConsentStoreReader`, `IRegistryChangeWatcher`) bağlı olduğu için sahte nesnelerle test edilebiliyor (`HardwareAccessMonitorTests`, 15 test).
- ⚠️ İzleme sadece Gözcü açıkken (pencerede ya da tepside) çalışır. Bu yüzden "Windows ile başlat" seçeneği `-tray` ile tepside başlatır.
- ⚠️ Sadece **o anki kullanıcının** kamera/mikrofon kullanımı görülür. Başka bir kullanıcı oturumu izlenmez.

---

## KK-2: İmza doğrulamanın Scanner'da olması (GOZ-03)

**Bağlam.** Dijital imza puanlamada en önemli belirti. İmzayı kim doğrulamalı: bilgiyi toplayan Scanner mı, puanı veren Detection mı?

**Karar.** İmza **Scanner'da** doğrulanır (`Scanner/Signatures/AuthenticodeVerifier`). Scanner sonuçları imzayla birlikte verir (`ProcessScanResult(Process, Signature, Imports)`). Detection sadece hazır `SignatureResult` değerine bakıp puan verir. Katman kuralı şu:

| Katman | Görevi | İşletim sistemine dokunur mu? |
|---|---|---|
| Scanner | Ham bilgiyi toplar: süreç, yol, imza, import tablosu, kayıtlar | Evet (P/Invoke, kayıt defteri, WMI) |
| Detection | Kural ve puan: "imzasız + AppData = +4" | Hayır, sadece veri |

**Neden.**
- İmza doğrulama Windows'a özgü ve ağır bir iş (`WinVerifyTrust`, katalog imzası, zincir kontrolü). Diğer Windows çağrılarıyla aynı yerde durmalı.
- Detection saf bir hesap olarak kalıyor: testlerde gerçek dosya gerekmiyor, `new SignatureResult(SignatureStatus.Valid, "Microsoft Corporation")` yazmak yetiyor. Puanlama testlerinin büyük çoğunluğu bu sayede hızlı ve her bilgisayarda aynı sonucu veriyor.
- Aynı dosyanın imzası tek bir yerde, tek biçimde doğrulanıyor. Başlangıç öğeleri ve kamera/mikrofon kayıtları da aynı doğrulayıcıyı kullanıyor (`ScannerSources`).

**Sonuçlar.**
- ✅ Bağımlılık yönü tek: `Detection → Scanner`. Scanner Detection'ı bilmiyor.
- ⚠️ "Tanınan yayıncı" listesi (`KnownTrustedPublishers`) bir karar olduğu için Detection'da duruyor. Scanner sadece yayıncı adını okuyor.
- ⚠️ İmza okunamazsa (erişim engeli, Store kısayolu) sonuç `Unknown` olur ve **0 puan** alır. "Doğrulanamadı" ile "imzasız" aynı şey sayılmaz.

---

## KK-3: Tanım dosyası şeması ve imzası (GOZ-21)

**Bağlam.** Bilinen casus yazılımların listesi (özet + ad + kategori + seviye) uygulamayı yeniden kurmadan güncellenebilmeli. Ama bu liste değiştirilirse saldırgan kendi yazılımını listeden çıkarabilir ya da meşru programları "zararlı" gösterebilir.

**Karar.**
- Biçim: **JSON** (`definitions.json`). İnsan tarafından okunabilir, .NET'te ek paket gerektirmez. `schemaVersion` alanı var, uygulama tanımadığı sürümü reddeder.
- İmza: **ECDSA P-256 + SHA-256**, ayrı dosyada (`definitions.json.sig`, Base64). Dosyanın **baytları olduğu gibi** imzalanır, JSON yeniden biçimlendirilmez. `.gitattributes` satır sonu dönüşümünü kapatır (`Gozcu/Gozcu.App/Definitions/** -text`), aksi halde Git dosyayı değiştirip imzayı bozardı.
- Açık anahtar uygulamaya gömülü, özel anahtar **depo dışında**. İmzalama aracı (`tools/Gozcu.DefinitionSigner`) özel anahtarı bir Git deposunun içine yazmayı reddeder.
- İmzası geçersiz ya da bozuk dosya reddedilir, uygulama **son geçerli tanımlarla** devam eder.
- Kaynak arayüzle soyutlandı (`IDefinitionSource`): geliştirmede yerel dosya, ileride yalnızca **HTTPS** sunucu.

**Neden ECDSA?** RSA'ya göre imza ve anahtar çok daha kısa, .NET'te yerleşik geliyor. Authenticode (kod imzalama sertifikası) yerine kendi anahtarımızı kullanmak, sertifika satın almadan ve sertifika süresine bağlı kalmadan güncelleme imzalamayı sağlıyor.

**Sonuçlar.**
- ✅ Değiştirilmiş bir tanım dosyası tek bir bayt farkla bile reddediliyor (`DefinitionTests`, 13 test).
- ⚠️ Özel anahtar kaybolursa yeni anahtar uygulamaya gömülüp yeni sürüm çıkarılmalı.

Şema ayrıntıları: [Tanım dosyası şeması](tanim-dosyasi-semasi.md)

---

## Diğer kararlar (kısa)

| Kart | Karar | Neden |
|---|---|---|
| GOZ-30 | Bütün puan ağırlıkları tek dosyada (`ScoringWeights`). Eşikler: Orta 3, Yüksek 6, Kritik 9 | Puan değişikliği tek satır olsun, testler sabitlesin |
| GOZ-30 | Tanınan yayıncı + geçerli imza: −3 (puan sıfırlanmaz, diğer kurallar da uygulanır) | İmzalı ama penceresiz mikrofon kullanan program yine görünsün |
| GOZ-22 / 29 | Klavye/ekran işlevleri (import tablosu) **tek başına** puan getirmez. Sadece imzasız/geçersiz imza ya da riskli klasörle birlikte. Penceresizlik tek başına yetmez | Meşru programlar da bu işlevleri kullanıyor (Realtek ses servisi yanlış alarmı) |
| GOZ-16 | Güvenilir liste **dosya özetiyle** eşleşir, yolla değil | Aynı yola başka bir dosya konursa güven geçersiz olsun |
| GOZ-17 | Karantina dosyayı silmez, taşır ve özetini saklar. Geri yüklemede özet tutmazsa yüklemez | Geri alınabilir ve kurcalamaya karşı korumalı |
| GOZ-32 | Silinmiş dosyaya ait eski kamera/mikrofon kaydı Düşük sayılır (şu an aktifse kurallar yine uygulanır) | Güncellenen/kaldırılan programlar yanlış alarm veriyordu |
| GOZ-24 | Yanlış alarm bildirimi yalnızca onayla, yalnızca ad + yayıncı + özet. Adres boşken istek yapılmaz | Gizlilik. Gönderilen alanlar testle sabitlendi |
| GOZ-25 | Self-contained yayın, Program Files'a kurulum, kaldırırken kullanıcı verisi silinmez | Kullanıcıda .NET olmayabilir. AppData'ya kurulum Gözcü'nün kendi kuralına takılırdı. Karantina kaybolmasın |
