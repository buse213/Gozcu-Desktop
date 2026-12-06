# Tanım Dosyası Şeması (US-018)

Gözcü bilinen casus yazılımları iki dosyadan okur:

| Dosya | İçerik |
|---|---|
| `definitions.json` | Tanım listesi (aşağıdaki şema) |
| `definitions.json.sig` | `definitions.json` baytlarının imzası (Base64) |

Konum: `Gozcu/Gozcu.App/Definitions/`. Satır sonu dönüşümü `.gitattributes` ile kapalıdır (`-text`), Git dosyayı değiştirip imzayı bozmasın.

## İmza

- Algoritma: **ECDSA P-256 + SHA-256**
- `definitions.json` dosyasının **baytları olduğu gibi** imzalanır. Tek bir karakter değişirse imza geçersiz olur.
- Açık anahtar uygulamaya gömülüdür. Özel anahtar **asla** depoya eklenmez.
- İmzası geçersiz dosya reddedilir, mevcut tanımlarla devam edilir.

## definitions.json

```json
{
  "schemaVersion": 1,
  "version": "2026.11.26.1",
  "createdAtUtc": "2026-11-26T09:00:00Z",
  "definitions": [
    {
      "id": "GZ-0001",
      "name": "ÖrnekKeylogger",
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000",
      "category": "Keyboard",
      "level": "Critical",
      "description": "Tuş vuruşlarını kaydeden bilinen bir casus yazılım."
    }
  ]
}
```

| Alan | Tür | Açıklama |
|---|---|---|
| `schemaVersion` | sayı | Şu an `1`. Uygulama tanımadığı sürümü reddeder. |
| `version` | metin | Tanım sürümü, raporda gösterilir. |
| `createdAtUtc` | tarih (UTC) | Dosyanın oluşturulma zamanı. |
| `definitions[].id` | metin | Benzersiz kimlik (`GZ-0001`). |
| `definitions[].name` | metin | Yazılımın adı. |
| `definitions[].sha256` | metin | Dosya özeti, 64 karakter, küçük harf. |
| `definitions[].category` | metin | `Keyboard`, `Audio`, `Camera`, `ScreenRecording`, `Persistence`, `Other` |
| `definitions[].level` | metin | `Low`, `Medium`, `High`, `Critical` |
| `definitions[].description` | metin | Rapora yazılacak açıklama. |

## Yeni tanım yayınlamak

```powershell
# 1) definitions.json'u düzenle, "version" değerini artır
# 2) İmzala (özel anahtar depo DIŞINDA durur)
dotnet run --project tools\Gozcu.DefinitionSigner -- sign Gozcu\Gozcu.App\Definitions\definitions.json <özel-anahtar.pem>
# 3) Kontrol et
dotnet run --project tools\Gozcu.DefinitionSigner -- verify Gozcu\Gozcu.App\Definitions\definitions.json <açık-anahtar.pem>
```

İki dosya (`definitions.json` ve `.sig`) birlikte commit edilir.

Karar gerekçesi: [Karar kayıtları – KK-3](karar-kayitlari.md#kk-3-tanım-dosyası-şeması-ve-imzası-goz-21)
