# Gözcü Kullanıcı Kılavuzu

Gözcü, bilgisayarınızda sizi izleyen yazılım olup olmadığını kontrol eder: tuşlarınızı kaydeden, ekranınızın görüntüsünü alan ya da kameranızı ve mikrofonunuzu gizlice kullanan programlar.

## 1. Kurulum

1. `Gozcu-Kurulum-1.0.0.exe` dosyasını çalıştırın.
2. "Windows bilgisayarınızı korudu" uyarısı çıkarsa **Ek bilgi → Yine de çalıştır** seçin. Test sürümü, şirket sertifikası yerine test sertifikasıyla imzalıdır.
3. İsterseniz **Masaüstü kısayolu** ve **Windows ile başlat** seçeneklerini işaretleyin.

**Kaldırmak için:** Ayarlar → Uygulamalar → Yüklü uygulamalar → Gözcü → Kaldır. Tarama geçmişiniz ve karantinadaki dosyalar silinmez (`%LocalAppData%\Gozcu`), böylece karantinadaki bir dosyayı sonra da geri alabilirsiniz.

## 2. Tarama yapmak

Ana ekranda **Taramayı Başlat**'a basın ve tarama türünü seçin:

| Seçim | Ne tarar | Süre |
|---|---|---|
| **Evet – Hızlı tarama** | Çalışan programlar, bilgisayar açılınca başlayanlar, kamera ve mikrofon erişim kayıtları | Kısa |
| **Hayır – Tam tarama** | Bunlara ek olarak tüm sürücülerdeki programlar, hizmetler ve zamanlanmış görevler | Uzun sürebilir |

Tam taramayı **Duraklat** ile durdurup devam ettirebilir, **İptal** ile bitirebilirsiniz. İptal ederseniz o ana kadar bulunanlar yine gösterilir.

Gözcü tarama sırasında yönetici izni isteyebilir. İzin vermezseniz tarama yine yapılır, ama bazı sistem programları okunamaz ve raporda "Sınırlı tarama" yazar.

## 3. Sonuçları okumak

Bulgular türüne göre gruplanır: **Klavye, Ses, Kamera, Ekran kaydı, Kalıcı yerleşim, Diğer.** Her grupta en riskli bulgu en üsttedir.

| Seviye | Anlamı |
|---|---|
| **Düşük** | Şüpheli bir belirti yok ya da tek başına önemsiz. Listede gösterilmez. |
| **Orta** | Dikkat edin. Programı tanıyorsanız büyük ihtimalle sorun yoktur. |
| **Yüksek** | Birden fazla şüpheli belirti var. Tanımıyorsanız karantinaya alın. |
| **Kritik** | Casus yazılım belirtileri güçlü. Tanımıyorsanız hemen karantinaya alın. |

**Gerekçe** sütunu bulgunun nedenini sade Türkçe ile açıklar, örneğin "Dijital imza yok", "Normalde program yüklenmeyen bir klasörde çalışıyor", "Klavyede basılan tuşları dinlemeye yarayan Windows işlevlerini kullanıyor".

Discord ve Teams gibi tanıdık programların "Orta" çıkması mümkündür, çünkü bu programlar kullanıcı klasörüne (AppData) kurulur. Programı tanıyorsanız aşağıdaki **Güvenilir** ya da **Bu yanlış alarm** seçeneklerini kullanabilirsiniz.

## 4. Bulgu aksiyonları

| Buton | Ne yapar |
|---|---|
| **Yoksay** | Bulguyu sadece bu taramanın listesinden kaldırır. Kalıcı bir şey değişmez. |
| **Güvenilir** | Programı güvenilir listeye ekler, sonraki taramalarda uyarmaz. Program dosyası değişirse (ör. yerine başka bir program konursa) bu işaret geçersiz olur. |
| **Bu yanlış alarm** | Güvenilir listeye ekler ve bu bilgiyi paylaşmak isteyip istemediğinizi sorar. **Evet:** yalnızca program adı, yayıncı ve dosya özeti gönderilir, dosya yolu ve kişisel bilgileriniz gönderilmez. **Hayır:** hiçbir şey gönderilmez. **İptal:** hiçbir şey yapılmaz. |
| **Karantina** | Dosyayı silmeden korumalı bir klasöre taşır, böylece program çalışamaz. Önce olası etkisi anlatılır ve onayınız alınır. |

Microsoft Store uygulamalarının kısayolları (ör. yeni Teams) okunamadığı için güvenilir listeye eklenemez. Bunlar için **Yoksay** kullanabilirsiniz.

## 5. Karantina

Ana ekrandaki **Karantina** butonu karantinadaki dosyaları listeler.

- **Geri yükle:** Dosyayı özgün yerine taşır. Aynı yerde başka bir dosya varsa üzerine yazmadan önce sorar.
- Karantinadaki dosya bu sırada değiştirilmişse güvenlik için geri yüklenmez.

## 6. Geçmiş ve PDF rapor

- **Geçmiş:** Önceki taramaları tarih sırasıyla listeler. Birine tıklayınca o taramanın sonuçları açılır.
- **PDF olarak kaydet:** Sonuç ekranındaki butonla rapor PDF olarak kaydedilir. Rapor yalnızca yazılım bilgisi içerir (program adı, konum, risk değerlendirmesi). Kişisel dosyalarınızın içeriği rapora eklenmez ve rapor hiçbir yere gönderilmez.

## 7. Ayarlar

| Ayar | Açıklama |
|---|---|
| **Arka plan izleme** | Açıkken pencereyi kapatsanız da Gözcü sistem tepsisinde çalışır ve Windows açılışında tepside başlar. Bir program kamerayı ya da mikrofonu **ilk kez** kullandığında bildirim gösterir. Bildirime tıklayınca Gözcü açılır. |
| **Zamanlanmış tarama** | Kapalı / Her gün / Her hafta / Her ay ve saat seçilir. Gözcü o saatte pencere açmadan, bilgisayarı yavaşlatmadan hızlı tarama yapar, bulgu olursa bildirim gösterir. Bilgisayar o saatte kapalıysa açıldığında tarar. |
| **Gizlilik Politikası** | Gözcü'nün hangi bilgileri neden okuduğunu açıklar. |

Tepsideki Gözcü simgesine sağ tıklayarak pencereyi açabilir ya da programdan çıkabilirsiniz.

## 8. Sık sorulanlar

**Gözcü bilgilerimi bir yere gönderiyor mu?**
Hayır. Tek istisna, "Bu yanlış alarm" penceresinde **Evet** derseniz gönderilen program adı, yayıncı ve dosya özetidir.

**Tanıdığım bir program neden şüpheli çıktı?**
Gözcü belirtilere bakar: imzasız olmak, kullanıcı klasöründen çalışmak, açılışta başlamak gibi. Meşru programlar da bazen bu belirtileri taşır. Tanıyorsanız **Güvenilir** deyin.

**Karantinaya aldığım program artık çalışmıyor.**
Karantina → ilgili satır → **Geri yükle**.
