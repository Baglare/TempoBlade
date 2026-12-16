# UI-04: Koşu ekranları, uygulama ve nihai entegrasyon

Tarih: 2026-12-16 · Dal: `feature/combat-v3` · Başlangıç: `429ede30`

**Durum: sekiz ekran ailesi oyunda. UI-04 kabulü 115/115, UI-03 kabulü 109/109.** Nihai görsel kabul kullanıcının.

## 1. Ekranlar

| Ekran | Yapılan |
|---|---|
| Mühürdar Kapıları | P33 kemer, göz akışı ve tepe arması 3B kapıda. Uzaktan ad ve nadirlik, yaklaşınca armağan kartı. Kart "Kazanım: sonraki oda temizlenince" der. |
| Armağan ve Olgunluk | 18 armağanın hepsinin görseli bağlı. Kazanım kartı Mühürdar renginde, süresi dolunca kapanır. |
| NEFES AL | Mevcut koşu, armağan listesi ve ayrıntısı, dört Mühürdarın Olgunluğu. Ayarlar ve Kontroller aynı ekrandan açılır. |
| Kalıp Defteri | Kuşanılmış silah, gerçek kalıplar, eylem dizisi, Vurgu ve gerçek tuşlar. Kapalı kalıplar kilitli görünür. |
| TempoPedia | Parşömen sayfa, mürekkep çizimler, altı bölüm, arama ve Okunmamış süzgeci. Yaşanmamış sayfanın adı ve görseli yazılmaz. |
| Donan Saniye ve DENE | P36 mercek tehdidin üstüne kapanır. DENE kartı hedefi, ilerlemeyi ve çıkışı gösterir. |
| Savaşın Yankıları | Üç sekme, P38 zafer/yenilgi çizimi. Nominal ceza, engellenen ceza ve gerçek kayıp ayrı satırda. Yer değiştirme (İkiz Geçiş) kaçınması ayrı satırda. |
| Nabız Odası | Kalpler, P39 halkalar, gerçek yuvalar ve jetonlar; İblis, İnsan, Mühürlü ve Uykuda durumları. |

Eski koşu raporu, Nabız paneli ve kapı yazılarının kodu yenisiyle değişti; yanında eski yol bırakılmadı.

## 2. Varlıklar

65 yeni PNG `Assets/_Project/Resources/UI/ScreenArt/P33`–`P39` altında: P33 6, P34 18, P35 26, P36 1, P37 6, P38 6, P39 2. Paketteki 103 mevcut varlık eşleştirmesi yol ve özet olarak doğrulandı; hiçbiri değiştirilmedi. Denetim: `py -3 Tools/AssetStudio/ui04_import.py --check`.

**Sözleşmeden bilinçli sapma:** P33, P34, P35 ve P37'de mipmap açık. Bu görseller kaynaktan çok küçük çiziliyor; mipmap olmadan kenarların titremesi beklenir.

## 3. Doğrulama

| Kontrol | Sonuç |
|---|---|
| İki derleme birimi | 0 hata |
| Varlık denetimi | Geçti |
| UIHarness / OverhaulHarness / OmurgaHarness | 125 / 7205 / 2663 geçti, 0 kaldı |
| UI-04, 1. koşu, 151 sn | 102/108 |
| UI-04, 2. koşu, 127 sn (tek ürün düzeltme turu) | 110/112 |
| UI-03 regresyonu, 82 sn | **109/109** |
| UI-04, 3. koşu, 108 sn (yalnız senaryo düzeltildi) | 114/115 |
| UI-04, 4. koşu, 105 sn (yalnız senaryo düzeltildi) | **115/115** |

**Süre:** Unity koşuları toplam 9 dk 33 sn. 5 dakikalık hedef aşıldı, 10 dakikalık sınırın altında kalındı. Çalışma zamanı hatası yok.

Ürün kodu 2. koşudan sonra değişmedi; UI-03 regresyonu aynı ürün koduyla geçti. Son iki koşuda yalnız kabul senaryosu değişti: kemer kimliği bir kare erken soruluyordu, ikinci raporda önceki koşunun gizli tuvali bulunuyordu, kayıt karşılaştırmasına TempoPedia'nın periyodik keşif taraması karışıyordu.

**Özellikle denetlenenler:**
- **Ödül tekrarı:** kapı seçimi (iki kez basılsa da) armağan vermez. Oda bitince tek armağan gelir, aynı armağan ikinci kez verilmez.
- **Kayıt:** Vazgeç ve Esc taslağı atar. Plak önce onay ister, tam bir plak harcar, tekrar harcamaz. Kaydet yalnız değişiklik varsa açıktır.
- **Rapor:** sekme değiştirmek kaydı ve koşu sayısını değiştirmez. Her koşu bir kez sayılır.
- **Modal ve girdi:** Esc her ekranı kapatır, kilit geride kalmaz. Ayarlardan Esc, NEFES AL'a döner.
- **K59:** ilk basış yazıyı tamamlar, ayrı basış kapatır, Esc hemen kapatır.
- **K60:** gösterilmek öğrenme sayılmaz; Er eşiği 3.
- **K63:** DENE'de yalnız kendi yankısının olgusu sayılır; denemeyi bırakmak TempoPedia kaydını değiştirmez.
- **Gerçek kayıt:** klasörün parmak izi değişmedi. Test oturumu kaydı bilerek bellekte tutar; "kaydedildi" denetimi bellekteki kaydın yazılıp geri okunmuş hâlidir, diske yazma bu koşuda denenmedi.

**Düzeltme turunda giderilenler:** NEFES AL başlığının üstünden geçen çizgi, sayfa adına binen okunmamış rozeti, çakışan Çarpışma satırı, yeniden çizilen satırların ilk karede parlaması, "Çakışma" sözcüğünün tekrarı, Yoldaş kartının altında kalan kapı yazısı.

## 4. Davranışta değişenler

Mekanik, ekonomi, denge ve kayıt şeması değişmedi. Arayüz davranışında şunlar yeni:

- Arama kutusuna yazarken oyun kısayolları çalışmaz.
- Kalıp Defteri açıkken Hub'da yürünmez.
- Plak kullanımı onay ister.
- Halkada zaten olan jetona basmak onun yuvasını seçer.
- Nabız yardım metni kodla eşitlendi: İnsan halkasını Kanlı Kabul ilerletmediği için metinden çıktı.
- Üç eski test, değişen düğme ve ganimet yazılarına göre güncellendi.

## 5. 14 durumun kareleri

Hepsi gerçek Unity karesi, montaj yok; 1600×900. Ancak şu durumlar doğal oyunla değil, senaryo yardımıyla kuruldu:

| Kare | Nasıl kuruldu |
|---|---|
| 01, 01b kapılar | Tempo T3'e çekildi, teklifler yeniden dağıtıldı. 01c ve 01d ilk odanın yan duvarı. |
| 03 NEFES AL | Beş armağan doğrudan verildi. |
| 06 Donan Saniye | An test girişiyle açıldı, mercek gerçek düşmanda. |
| 07 DENE | İlerleme olgusu doğrudan verildi. |
| 08, 10 yenilgi | Ölüm gerçek; Parry ve kaçınma olguları gerçek olgu yolundan, elle yayımlandı. |
| 08b, 09 zafer | İlk oda temizlendikten sonra son odanın bitiş çağrısı elle yapıldı. |
| 11–14 Nabız | Form, uyanış ve eşya durumu test kaydında ayarlandı. |

## 6. Kalan görsel kusurlar

> 1–4 numaralı kusurlar 2026-12-16 düzeltme turunda ele alındı: [ui-04-duzeltme-raporu.md](ui-04-duzeltme-raporu.md).

1. Yan duvardaki kapılarda P33 kemeri kameraya neredeyse dik; ince bir çizgi gibi görünüyor (01c, 01d). Arka duvarda cepheden görünüyor.
2. Armağan kartı açıkken arkasındaki kapı adları kartın üst kenarından taşıyor (02).
3. Oyuncu kapıya çok yakınken kart kemerin büyük bölümünü örtüyor (01b).
4. TempoPedia'da uzun sayfanın son satırı kaydırma sınırında yarım görünüyor (05).
5. Kalıp Defteri'nde sağ panelin altı boş kalıyor (04).

## 7. Yapılmayan doğrulamalar

- Windows build, uzun koşu, performans ve bellek ölçümü.
- 16:9 dışındaki ekran oranları ve gamepad.
- İnsan ve Karma kahraman çizimleri, altı tarz arması, ikiz armağanlar ve dolu Olgunluk karede görülmedi; yalnız eşleşmeleri denetlendi.
- Boss odası yenilerek doğal yoldan ulaşılan zafer.

## 8. Dosyalar

- Galeri: `Docs/design/ui-04-galeri/` (22 kare, 4. koşu)
- Karşılaştırma: `Docs/UIReferences/karsilastirma/ui04/` (14 ikili, git dışı)
- Kabul senaryosu: `-tbGameplayLook -tbUI04 -tbDonanSaniye` (`AstralGameplayPlaytest.UI04.cs`)
