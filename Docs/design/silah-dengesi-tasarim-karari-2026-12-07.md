# TempoBlade — Silah dengesi felsefesi (2026-12-07)

Kullanıcı kararı: B (durumsal üstünlük) ve C (ustalık odaklı denge) birlikte tercih edilir.
Dayanak: [Silah Kimliği](silah-kimligi.md), [Denge 1. tur](denge-1-tur.md), [Bible](game-design-bible-v1.0.md), [Manuel M18](manuel-oynanis-bulgulari-2026-12-07.md), [K20](kaynak-kod-inceleme-2-2026-12-07.md).

## Onaylı yön
- Silahlar farklı karşılaşma ve koşullarda üstün olabilmeli; hepsinin teorik DPS'ini tek dar aralıkta tutmak tasarımın ana amacı değil.
- Öğrenmesi zor/riskli bir silah, ona uygun davranışta ustalaşan oyuncuya anlamlı performans ödülü verebilmeli.
- Mevcut sistemleri cilalama, yeni büyük mekanik eklememe ve geniş refactoring yapmama ilkeleri korunur.

## Danışman yorumları (henüz ayrı ayrı onaylanmadı)
- B temel denge ilkesi, C kontrollü ustalık ödülü olarak yorumlanır. Hiçbir silah bütün karşılaşmalarda otomatik en iyi olmamalı; ustalık zamanlama, konumlanma, mesafe, ritim ve kararlarla ölçülebilir.
- Tür kimliği Normal/+0'da hissedilmeli; nadirlik katmanları o kimliği güçlendirmeli. Gerçek DPS, tehdit altında oynama, isabet/ıska, toparlanma, gard, Clash ve alan kontrolü birlikte değerlendirilmeli. Önceki ±%20 teorik DPS bandı tek başına bağlayıcı kabul ölçütü olmayacak; yeni sayısal bant onaylanmadı.
- Tek kılıç esneklik, çift hançer yakın mesafe/hareketlilik, katana zamanlama/karşılık, büyük kılıç ağır Clash, mızrak mesafe/doğrusal erişim, tırpan kalabalık, çekiç gard/denge, çift kılıç sürekli akış. Bunlar ilk tartışma hedefleri, nihai stat veya kit sözleşmesi değildir.
- Mevcut Yetim Çelik (Akort/Yankı/Kanon/Söz Kesmem/Nakarat/Bitmeyen Ölçü) ve İğne (Dikiş/Gergin İp/Sök/Makas/Teyel/Mekik) kodda mevcut; korunup cilalanmaları, diğer silahların kendine özgü kitlerinin tasarlanması değerlendirilecek. Bible'daki bireysel silah kimlikleri ve Normal/Nadir/Destansı/Efsanevi/Mitik katmanları korunur.
- Developer Mode ile aynı düşman/oda ve farklı silah/form/Tempo/nadirlik testleri yapılması önerilir. Sayısal hedefler ve bireysel yetenekler daha sonra tartışılacak.
- Hiçbir kod, asset, denge değeri veya yol haritası değişmedi; uygulama dalgası başlatılmadı.
