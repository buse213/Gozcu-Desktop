\# Tanım Dosyası Şeması (US-018)



Gözcü bilinen casus yazılımları iki dosyadan okur:



| Dosya | İçerik |

|---|---|

| `definitions.json` | Tanım listesi (aşağıdaki şema) |

| `definitions.json.sig` | `definitions.json` baytlarının imzası (Base64) |



\## İmza

\- Algoritma: \*\*ECDSA P-256 + SHA-256\*\*

\- `definitions.json` dosyasının \*\*baytları olduğu gibi\*\* imzalanır. Tek bir karakter değişirse imza geçersiz olur.

\- Açık anahtar uygulamaya gömülüdür. Özel anahtar \*\*asla\*\* depoya eklenmez.

\- İmzası geçersiz dosya reddedilir, mevcut tanımlarla devam edilir.



\## definitions.json

```json

{

&#x20; "schemaVersion": 1,

&#x20; "version": "2026.11.26.1",

&#x20; "createdAtUtc": "2026-11-26T09:00:00Z",

&#x20; "definitions": \[

&#x20;   {

&#x20;     "id": "GZ-0001",

&#x20;     "name": "ÖrnekKeylogger",

&#x20;     "sha256": "0000000000000000000000000000000000000000000000000000000000000000",

&#x20;     "category": "Keyboard",

&#x20;     "level": "Critical",

&#x20;     "description": "Tuş vuruşlarını kaydeden bilinen bir casus yazılım."

&#x20;   }

&#x20; ]

}

```



| Alan | Tür | Açıklama |

|---|---|---|

| `schemaVersion` | sayı | Şu an `1`. Uygulama tanımadığı sürümü reddeder. |

| `version` | metin | Tanım sürümü, raporda gösterilir. |

| `createdAtUtc` | tarih (UTC) | Dosyanın oluşturulma zamanı. |

| `definitions\[].id` | metin | Benzersiz kimlik (`GZ-0001`). |

| `definitions\[].name` | metin | Yazılımın adı. |

| `definitions\[].sha256` | metin | Dosya özeti, 64 karakter, küçük harf. |

| `definitions\[].category` | metin | `Keyboard`, `Audio`, `Camera`, `ScreenRecording`, `Persistence`, `Other` |

| `definitions\[].level` | metin | `Low`, `Medium`, `High`, `Critical` |

| `definitions\[].description` | metin | Rapora yazılacak açıklama. |

