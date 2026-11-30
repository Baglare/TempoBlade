# Referans görsel üretimi — maliyet planı

Tarih: 2026-11-30. Üretim aracı: `Tools/AssetStudio/imagegen/tb-imagegen.mjs` (OpenAI-Image-Studio'nun `openai` paketi ve API anahtarıyla; anahtar hiçbir yere kopyalanmaz). Plan: `plan.json` (`Tools/AssetStudio/imagegen/build_plan.py` üretir). Defter: `ledger.json`.

## Sınırlar

| Sınır | Tutar | Kim uygular |
|---|---|---|
| Hesaptaki toplam bakiye (kullanıcı beyanı) | 8,26 USD | — |
| Kesin tavan | 7,50 USD | araç; çağrıdan önce `harcanan + tahmin > tavan` ise çağrı yapılmaz |
| Bu planın hedefi | en çok 2,80 USD | plan (34 görsel + yeniden üretim payı) |

Bakiye API'den doğrulanamadı: kullanım ve maliyet uç noktaları yönetici anahtarı ister, projede yalnız normal anahtar var. Bu yüzden tek güvence yerel defterdir. Başka ücretli servis kullanılmıyor.

## Doğrulanan fiyatlar

Kaynak: OpenAI resmî fiyat sayfası, 2026-11-30'da okundu (ayrıntı `Docs/AssetStudio/research/05-image-studio-ve-maliyet.md`). `gpt-image-2.6-sunburst`: metin girdisi 5 USD, görsel girdisi 8 USD, görsel çıktısı 30 USD (1 milyon token başına). Studio geçmişinden ölçülen çıktı: yüksek kalite 1536×1024 ya da 1024×1536 için 1.372 token; bir referans görsel yaklaşık 1.536 token.

Görsel başına: referanssız yaklaşık 0,047 USD, bir referanslı yaklaşık 0,06 USD. Araç tahmini %25 güvenlik payıyla yapar (0,055 ve 0,069).

## Kategori planı (en kötü durum tahmini)

| Kategori | Görsel | Referanslı | Tahmin (USD) | Ne için |
|---|---|---|---|---|
| Karakter | 5 | 5 | 0,35 | kahraman ön/yan/arka, İnsan ve İblis formu, Tempo kademeleri, Başkalaşım |
| Silah | 10 | 0 | 0,55 | sekiz türün turnaround sayfası, nadirlik merdiveni, tutuşlar |
| Düşman | 5 | 1 | 0,29 | iki fraksiyon silüetleri, elit işareti, iki boss, Dev anatomisi |
| Materyal | 2 | 0 | 0,11 | yüzey panosu, kumaş panosu |
| Mimari | 5 | 3 | 0,32 | modüler kit (mühürlü ve kırık), zemin desenleri, Hub planı, ışık kapları |
| Animasyon | 4 | 4 | 0,28 | kılıç, büyük kılıç, çift hançer key pose'ları; savunma duruşları |
| VFX | 3 | 2 | 0,19 | savunma efektleri, glitch ölçekleri, arena Tempo dönüşümü |
| **Toplam** | **34** | **15** | **2,08** | |
| Yeniden üretim payı | en çok ~10 | | 0,70 | hatalı ya da kullanılamaz çıkanlar için |
| **Plan tavanı** | | | **2,80** | |

Kalite `high`, boyut 1536×1024 (mızrak ve tırpan 1024×1536). `max` ve `auto` kalite araçta yasaktır.

## Yürütme kuralları

1. İlk çağrı tek görseldir (kahraman model sayfası). Gerçek maliyet ve kalite görülmeden devam edilmez.
2. Üretim kategori kategori ilerler; her kategoriden sonra çıktıya bakılır.
3. Bir görsel kullanılamazsa prompt düzeltilir ve en çok bir kez yeniden üretilir. İkinci kez tutmazsa bırakılır ve katalogda not edilir.
4. Başarısız çağrılar tahmini tutarıyla bütçeden düşülür.
5. Plan tavanına (2,80 USD) gelindiğinde durulur; kesin tavan (7,50 USD) araç tarafından ayrıca uygulanır.
6. Bütçeyi tüketmek hedef değildir. Kalan tutar harcanmaz.

## Kapsam dışı bırakılanlar

Araştırma raporu 124 görsellik bir plan önermişti (yaklaşık 5,44 USD). Bu plan onu 34'e indirir: düşük kaliteli taslak turu yok, kategori başına tekrar yok, yalnız 3D üretimde doğrudan işe yarayacak sayfalar var.
