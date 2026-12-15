# UI-03E: Nihai sanat entegrasyonu ve kabul

Tarih: 2026-12-15 · Dal: `feature/combat-v3` · Başlangıç: `883086aa`

**Durum: 151 varlık oyuna alındı. Otomatik kabul 109/109.** Kullanıcının onayladığı ikinci ve son düzeltme turunda Perk Ağacı'ndaki üç ad kusuru giderildi. UI-03'ün kapanması için yalnız kullanıcının görsel kabulü kaldı.

## 1. Entegre edilen varlıklar

| Paket | PNG | Bağlandığı yer | Eşleşme |
|---|---|---|---|
| P26 silah ikonları | 32 (16 ikon + 16 emisyon) | Dükkân, Demirci, Envanter listeleri | 16/16 silah; ebeveyn silahlarının Alınan ve Verilen halleri ayrı |
| P27 perk ikonları | 48 | Perk Ağacı düğümleri, kart, karşılaştırma | 30 Temel + 18 Ustalık; 126 prosedürel glif duruyor |
| P28 atmosfer | 12 | Altı Mühür, Perk Ağacı, Demirci, Dükkân | 4 atmosfer × 3 katman; Envanter eski atmosferinde |
| P29 uzmanlaşma | 36 (18 çizim + 18 maske) | Perk kartı, dal karşılaştırması | 18/18 dal |
| P30 tüccar | 7 | Dükkân, tezgâhın arkası | 6 katman çizilir; `p30_base` statik alternatif, ekranda kullanılmaz |
| P31 tabla | 2 | Demirci Döv sahnesi | Tabla + kor maskesi |
| P32 yetenek ikonları | 14 | HUD yetenek yuvası | 14/14 kit; 16 silahın hepsi bir kit ikonuna gider |

Kaynak paket değiştirilmedi. `Tools/AssetStudio/ui03e_import.py` her dosyanın özetini, kimlikleri (`WeaponIds`, `SkillTreeIds`, `WeaponKitCatalog`, perk kataloğu) ve 16 silah varlığının GUID'ini denetleyip kopyalar; `--check` yalnız denetler.

**Sözleşmeden iki bilinçli sapma:**
- P26, P27, P30 ve P32'de mipmap açık. Bu görseller kaynağın 4–12'de biri boyda çiziliyor; mipmap olmadan kenarların titremesi beklenir.
- Tüccarın nefes genliği 0,002 yerine 0,006: önerilen değer bu boyutta bir pikselin altında kalır. Katman birleşiminde ölçülen en büyük fark 1 birimin altında.

Yerini P28 ve P31'in aldığı 11 eski görsel silindi (P25'ten 10, `p22_workplate`).

## 2. Düzeltilen kusurlar

| Ekran | Yapılan |
|---|---|
| Perk Ağacı | Ad yerleşimi yeniden yazıldı: ad kendi düğümüne yakın, başkasına uzak durur; birlikte görülebilen bütün dal durumlarında denenir. "Saklı Vuruş", "Öz Yutumu" ve "Avın Hafızası" düzeldi (ayrıntı 3. bölümde). "Sağlam Duruş" ve "Hazır Kılıç" ayrıldı. Bütün düğümler ve adlar taş parçaların üstünde ayrı katmanda çizilir. |
| İnsan ve İblis ağaçları | Merkez adlarını örten "MÜHÜRLÜ" bandı kalktı; durum çekirdekte ve mührün altında yazıyor. |
| Dal karşılaştırma | Her sütunun başında dalın çizimi ve Ustalık vaadi var. Alttaki iki toplam satırı artık çakışmıyor. |
| Demirci | Olasılık tek yerde, sahnenin altında ve okunur. İşlem kutusu yalnız nasıl oluştuğunu yazar. Kuşanılmış rozeti başlık çizgisinden ayrıldı. Beşinci silahta kesilen Silah Kimliği kutusunun metni sığıyor; daha fazla silahta sütun kayar. |
| Envanter | Edge'in mor kenar ışığı yaklaşık üçte bire indi. Model ve Heybe düzeni değişmedi. |
| HUD | Can kanalı 17 → 27 birim, arkasında yumuşak koyu zemin. Nabız jetonları büyüdü, sıradaki olmayanlar da okunuyor. Bekleyen Ölçü kartları parlamıyor. Tempo kılıcı ve P19 çentiği aynı. |

## 3. Doğrulama

| Kontrol | Sonuç |
|---|---|
| İki derleme birimi | 0 hata |
| Varlık denetimi (`--check`) | Geçti |
| 1. Unity koşusu, 129 sn | 94/101 |
| 2. Unity koşusu, 96 sn (düzeltme turu) | 99/101 |
| 3. Unity koşusu, 91 sn (yalnız video kadrajı düzeltildi) | 99/101 |
| 4. Unity koşusu, 107 sn (ikinci düzeltme turu) | **109/109** |

İlk üç koşu 5 dk 16 sn sürdü; 5 dakikalık hedefi 16 saniye aştı. Dördüncü koşu ek doğrulama için verilen 3 dakikanın altında. Çalışma zamanı hatası yok.

Önceki 101 denetim değiştirilmeden korundu ve geçti; 8 yeni denetim eklendi. Gerçek işlemler de koştu: malzeme ve silah satın alma, kuşanma, perk açma, Döv, Uyandır, Yemin. Gerçek kayıt klasörü değişmedi.

Düşük bütçe denetiminde senaryo verisi değişti: kese 40 yerine 5 altına iniyor. Artık 250 altınlık silah gerçekten satın alındığı için sıradaki 10 altınlık silah 40 altınla alınabiliyor, terazi eğilmiyordu.

**İkinci düzeltme turu (üç ad):**
- Yerleşim hesabı `SealLabelLayout` adlı saf sınıfa taşındı. Perk kimliğine özel kural ya da sabit koordinat yok.
- Adlar düğümün kenarı boyunca da kayabilir. Yeri kalmayan ad öne alınıp ağaç baştan denenir; en iyi sonuç kalır.
- Unity'den önce altı ağaç, dört dal durumu ve dört yazı genişliğiyle (96 durum) denendi: çakışma yok. Hesap ağaç başına en çok 84 ms ve oyun boyunca bir kez yapılır (geliştirme makinesi, Unity dışı).
- Yeni denetim `ui:adKesilmez`, gerçek çizim sırasında addan sonra çizilen taşın adı ne kadar örttüğünü ölçer: altı ağaç ve dal seçili Parry.
- `ui:adKesilmeDuyarli` eski kusuru geçici olarak kurar. Denetim "Avın Hafızası"nı %41 örtülü buldu, sonra iz kalmadı.

**Yetenek yuvası:** üç gerçek durumda (hazır, bekleme, boss) ad, ikon ve süre ayrı; ikon yuvanın ortasında. İki kit karede görüldü: `sword_rhythm` ve `dikilitas`. Diğer 12 kit yalnız kimlik eşleşmesiyle denetlendi.

**Tüccar:** 7,5 saniyede 2 göz kırpma, ölçek 1,000–1,006, baş hareketi yaklaşık yarım derece.

## 4. Kalan görsel kusurlar

1. Dükkân Silahlar'da seçili silah tüccarın göğsünün önünden geçiyor. Yüzü açık.
2. Perk kartında kısa açıklamalı perklerde orta bölüm boş kalıyor.

**Görsel olmayan iki not:**
- Sekiz silahın fiyatı verisinde 1 altın. Ekonomi kapsam dışı olduğu için dokunulmadı.
- P28'in 12 katmanı sıkıştırmasız 2560×1440; hepsi bellekteyken yaklaşık 177 MB (hesap, ölçüm değil).

## 5. UI-03 kapsam denetimi

| Ekran | Durum |
|---|---|
| Hub duraklatma | Tamam (UI-03); bu koşuda açıldı ve karesi alındı |
| Ayarlar: Görüntü, Kontroller | Tamam (UI-03); bu koşuda karesi alındı |
| Ayarlar: Ses, Oynanış | UI-03'te teslim edildi; bu koşuda karesi alınmadı |
| Altı Mühür | Tamam |
| Perk Ağacı | Tamam |
| Dükkân, Demirci, Envanter | Tamam |
| Normal ve boss HUD | Yerleşim ve yetenek yuvası tamam. Uyarı ve öğretici mesaj kaynakları yol haritasında UI-04/05'te |
| Savaş duraklatması: armağanlar, Olgunluk | UI-04 kapsamı, yapılmadı |

Büyük bir eksik ekran yok. Yol haritasının istediği 21:9, 16:10 ve 5:4 oranları bu görevde denenmedi.

**Kapanış için gereken:** kullanıcının görsel kabulü.

## 6. Nihai 3B üretime devredilenler

- Edge'in nihai modeli, pelerini ve eteği. Etek ucundaki parlak mor kenar ışığından ayrıdır ve duruyor.
- Silahların nihai 3B modelleri. Büyük sergiler yeni ikonlar kadar ayrıntılı değil ve biçimce onlardan ayrılıyor.

## 7. Yapılmayan doğrulamalar

- Dal seçili durum yalnız Parry karesinde görüldü; diğer ağaçlarda hesapla denetlendi.
- Windows build, uzun koşu, tam harness ve performans ölçümü.
- 16:9 dışındaki ekran oranları. Kareler 1600×900 alındı.
- İnsan ve İblis formu etkinken HUD ve ağaçlar.
- Azaltılmış hareket açıkken tüccar ve sis; kodda bağlı, karede denenmedi.
- Ebeveyn silahlarının ikonları gerçek ekranda; yalnız veri eşleşmesi denetlendi.

## 8. Görüntüler

- `Docs/design/ui-03e-galeri/`: gerçek Unity kareleri (4. koşu) ve `tuccar_nefes_goz.mp4` (3. koşu; tüccar kodu sonra değişmedi). Uyandır 4. koşuda %90 olasılıkla tutmadı: `09b_…_basarisiz` o koşudan, `09b_…_basari` 2. koşudan.
- `Docs/UIReferences/karsilastirma/ui03e/` (git dışı): üçlü karşılaştırmalar; orijinal konsept, UI-03C-R2, UI-03E. Altı ağaç için konsept ve R2 yalnız Parry örneğiyle var; karelerde yazıyor.
- Çevrimdışı montaj kullanılmadı.
