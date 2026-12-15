# UI-03C-R: Kompozisyon ve görsel cila: teslim raporu

Başlangıç `125da025` (UI-03C) · dal `feature/combat-v3` · main'e merge yok · UI-04 başlatılmadı.
Yeni görsel üretilmedi, Astra'ya görev açılmadı, P20–P25 kaynaklarına dokunulmadı. Oyun mekaniği, ekonomi, denge ve kayıt davranışı değişmedi.

UI-03C'nin sorunu sanat değil kompozisyondu. 12 konsept karşılaştırmasında ortak kök şuydu:

- Tuval 1920×1080 referanslı ve galeri 1600×900 yakalanıyor. 13–14 pt metin ekranda 11 pt'ye iniyordu; "geliştirici arayüzü" hissi buradan geliyordu.
- Ortak kabuk içeri çekilmişti. Sahne kutusu siyah bir panel gibi duruyordu.
- Sahneler (örs, kaide, vitrin) kendi sütununun yarısını kullanıyordu.

Bu yüzden ilk iş ortak kabuk (`AtelierKit`) oldu; ekranlar onun üstünde ayrıca düzenlendi.

## 1. Ortak kabuk ve tipografi (`AtelierKit.cs`)

- **Kabuk:** ekranın %98'i; başlık Cinzel 38 pt.
- **Sütunlar:** liste, sahne ve ayrıntı aynı yatay ritimde (yan sütun 0,666–0,984).
- **Sahne kutusu:** arka plan opaklığı 0,55 → 0,16. Sahne atmosferle birleşir, kutu gibi durmaz.
- **`Readable()`:** 22 pt altındaki gövde metni en az 15 pt ve 1,12 kat büyür.
- **Sekmeler:** 50 px, Cinzel 21 pt.
- **Satırlar:**
  - Kutu başlığı 18 pt.
  - Satır yüksekliği 30–40.
  - İkonlu satır 78 px yüksek, 64 px ikonlu.
  - Eylem düğmesi 70 px yüksek, 25 pt.
- **Rozet:**
  - Satırın sağ alt köşesinde. Uzun Cinzel adın ("Yetim Çelik +1") üstüne binmez.
  - `Enlarge()` Envanter rafında satırı büyütür.
- **Silah ikonları:**
  - `WeaponSO.icon` hiçbir silahta yok.
  - `UIModelPreview.WeaponThumbnail` mevcut 3B modelden 42° çapraz pozda, ortografik kamerayla bir kez ikon çizer ve önbelleğe alır.
  - Geçici kaynaklar aynı çağrıda yok edilir. Silahın `icon`'u atanırsa o kullanılır.
  - Harf yer tutucularının yerini aldılar: Demirci listesi, Dükkân silah teklifleri, Envanter rafı.

## 2. Ekranlar

### P0 · Perk Ağacı (`SkillTreePanel.cs`, `PerkNodeView.cs`)

- **Mühür baskın:**
  - Sol panel 262 px'e, kart 420 px'e indi. Görüş alanı aradaki tüm genişliği alır.
  - Sığdırma payı dal adları ve XP satırı kırpılmayacak kadar (`+84`).
  - Taş sektörler ve düğümler bu ölçekle büyüdü. Düğüm aralığı ve bağlar aynı oranla açıldı.
- **YENİ kalabalığı:**
  - Her düğümdeki "YENİ" hapı kaldırıldı. Yerine düğüm tepesinde 11 px altın elmas geldi.
  - Gerçek "yeni erişim" durumu aynı kaynaktan gelir. İşaretler listesinde "Yeni erişim" olarak anlatılır.
- **Sol panel:**
  - Çerçeveli obsidyen levha, Cinzel altın başlıklar.
  - İki sütun süzgeç çipleri ve iki sütun eylem düğmeleri: Sığdır / Karşılaştır, Plan kipi / Onayla, Geri al / Planı temizle, Sıfırla / Mühürler.
  - İki sütun işaret listesi.
  - Uzun tuş satırı tek satırlık ipucuna indi.
- **Sağ kart, hiyerarşi sırası:**
  1. Cinzel 28 başlık ve dal alt satırı.
  2. Altın çizgi.
  3. Durum ve sağda "◆ N Beceri Puanı".
  4. Açıklama.
  5. Altın "Ön koşullar" / "Tetikleme" başlıkları.
  6. Önizleme.
  7. 54 px "Perki Aç · N Puan".
  8. Uzmanlaşma.
  9. Plan / Favori.
- **Arka plan:** ağaçta parlaklık 0,46; sarmaşık 0,30 ve harabe 0,32 opaklıkta.
- **Korunan etkileşimler:** yakınlaştırma, kaydırma, süzgeç, favori, plan kipi, çift tıkla satın alma. Kod yolları aynı ve bu turda ilk kez otomatik denendi (§4).

### P0 · Demirci (`BlacksmithUI.cs`, `AtelierForge.cs`)

- **Sahne:**
  - Sahne sütunu ekranın yaklaşık %41'i.
  - P22 kompozisyonu 640×122'lik ölçü sahnesine oturur ve 212 birim yukarı kaldırılır.
  - Örs ve sunak sütunun altına basar.
- **Tek kompozisyon:**
  - Arkada yumuşak ışık havuzu (1180²).
  - Yerde koyu gölge elipsi ve sekmenin renginde zemin ışığı. Darbe ve işlem anında nabız atar.
  - Örs, halka, sunak ve kristaller aynı ışık havuzunun içinde. Yemin halkası 1,25 genişlikle sığar.
  - Sanat varken eski 2B kılıç parçaları çizilmez.
- **3B silah:** varsayılan bakış açısı 252°; bıçak düzlemi kameraya döner.
- **Sol liste:**
  - "Sahip Olduğun Silahlar" Cinzel 22.
  - Satırlar "Ad +seviye", nadirlik renginde alt satır ve model ikonu.
  - Silah Kimliği kutusu liste sütununa taşındı. Boş kalan alt yarıyı doldurur, sağ panel taşmaz.
- **Sağ panel:**
  - Başlık 30, değerler 17 pt.
  - Sonraki seviye "Özellik / Mevcut / Sonraki" tablosu.
  - Olasılık satırı 17 pt.
  - Eylem, maliyet ve bakiye 70 px eylem bloğunda.
- **Sekme kimlikleri:** Döv amber örs, Uyandır camgöbeği sunak ve kristal, Yemin mor kazıma halkası.
- **Gerçek işlem animasyonu:** kabul turu Döv sekmesinde gerçek `Strike()` çağırır. Işık değişimi, kıvılcım ve sonuç metni ölçülür (`ui:dovAnimasyonu`, kare 08b).

### P0 · Envanter İstatistikler (`StatsPanel.cs`)

- **Altı Mühür 2×3 kart ızgarası.** Her kartta:
  - P24 madalyon (84) ve P12 ikonu.
  - Cinzel ad, "Sv. x / 25".
  - Ağaç renginde seviye çubuğu ve "◆ puan".
  - Alt satır: "Kilitli · aktif form değil" / "Uzmanlaşma yok" / "Uzmanlaşma: X".
  - Başlık satırında "Kullanılabilir Perk Puanı".
- **Hiyerarşi:**
  - Solda karakter (Edge, Cinzel 36, form, silah).
  - Ortada Karakter İstatistikleri ve Hasar Dökümü.
  - Sağda Savaş Kimliği ve yeni "Uzmanlaşmalar" satırı.
  - Başlıklar tek `Heading()` yardımcısından, Cinzel Fildişi.
- **Veri:** kaynak aynı. Uzmanlaşma satırı gerçek `State.Book(ağaç).activeSpecId`; temsilî değer yok.

### P1 · Dükkân (`ShopUI.cs`)

- **Vitrin:**
  - Sahne sütunu genişledi, vitrin %60.
  - Arkada altın ışık havuzu, altta zemin gölgesi.
  - Raf 500, kaide 420, vitrin ikonu 300.
- **Ad ve alt satır:**
  - Vitrinin tepesinde, 36/18 pt.
  - Artık kantar direğine binmez.
- **Silah önizlemesi:**
  - Kaidenin üst yüzeyinden başlar; yüzey sanatın kaynak oranından hesaplanır.
  - Dikilitaş artık kaidenin içinden geçmez.
- **Liste:**
  - "Tezgâh · Gün N" Cinzel 23.
  - Katman başlıkları altın.
  - Silah teklifleri gerçek model ikonu taşır.
- **Çatlak Ayna:** Silah sekmesinde gizli. Silah Kimliği kutusu sağ panelin altında kesilmez. Malzeme ve Sat sekmelerinde yerinde.
- **Korunan:** satın alma, satma, bakiye, düşük bütçe uyarısı (kare 18) ve fiyata bağlı kantar eğimi. Yeni tüccar ya da ekonomi yok.

### P1 · Envanter Silahlar (`StatsPanel.cs`, `UIModelPreview.cs`)

- **Edge'in ayağı:** kaideye basar. Kadraj skinned bounds yerine Humanoid ayak ve parmak kemiklerinden taban hesaplar.
- **Bakış:** 300° (yüz kameraya dönük, hafif sola, üçte bir görünüş). Önceki 24° profil gösteriyordu.
- **Raf:** satırlar 98 px, model ikonları 84 px. Liste sütunu dolar.
- **Sağ panel:**
  - Sıra: silah adı (Cinzel 32), nadirlik ve "aday · kuşanılmadı" / "kuşanılmış" satırı.
  - Altında Silah Kimliği radarı ve sayısal karşılaştırma.
  - En altta ayrı kutuda Kuşan eylemi.
- **Korunan:** seçili ve kuşanılmış ayrımı (altın aday, camgöbeği kuşanılmış); radar ve sayılar korundu.

### P2 · Altı Mühür ve Heybe (sınırlı)

- **Altı Mühür:**
  - Mor sarmaşık 0,46 genişlik, 0,42 opaklık; artık baskın değil.
  - Ortak kabuk başlık ve kontrol metinlerini büyüttü.
  - Seçici kartları 590×326; mini mühür 1,44 ölçekli; ad Cinzel; başlık Cinzel 46.
  - Taş mühür tasarımına dokunulmadı.
- **Heybe:**
  - Izgara ve kompakt kategoriler korundu. Ortak tipografi ve satır ölçeği buraya da geçti.
  - Sağ eşya ayrıntısı ve seçili eşya çerçevesi bu turda ayrıca güçlendirilmedi (§5).

### HUD

Tasarım değişmedi; Tempo kılıcı aynı.

- **Temiz kareler:** kabul turu oyuncuyu geçici dokunulmaz ve tam canlı yapar, 1,6 sn bekleyip yakalar (`ui:temizHud`). 14 ve 17'de hasar ekran efekti yok.
- **P19 çifti:** `GamePause.Hold` altında aynı kare, aynı Tempo ve aynı kamerayla alınır (`ui:p19AyniDurum`). İki kare arasındaki tek fark çentiktir.
- Dokunulmazlık tur sonunda kapatılır.

## 3. Galeri ve karşılaştırmalar

- `Docs/design/ui-03cr-galeri/`: 20 kare. 01–19 UI-03C ile aynı sıra ve adlar. Ek olarak `08b_demirci_dov_basari.png`: gerçek dövme sonrası ışık ve kıvılcım anı.
- `Docs/UIReferences/karsilastirma/ui03cr/*__uclu.jpg`: konsept | UI-03C | UI-03C-R, 12 ekran. `Docs/UIReferences/` git dışı olduğu için yereldir (UI-03C ile aynı).

## 4. Doğrulama

- **Derleme:** `bash Tools/compile-check.sh` ile iki derleme birimi 0 hata (son değişiklikten sonra).
- **İzole UI Kabul:** bilinen iyi komutla koşuldu (`--timeout 600` yalnız üst sınır):

  ```
  py -3 Tools/AssetStudio/unity/isolated.py run --method AstralGameplayPlaytest.StartBatch --no-quit --expect-result -- -tbGameplayLook -tbUI03B
  ```

  | Koşu | Süre | Kontrol | Hata / istisna |
  |---|---|---|---|
  | 1. tur (düzeltme öncesi) | 84,5 sn | 52/52 | 0 / 0 |
  | Son tur (tek düzeltme turundan sonra) | ~77 sn | 52/52 | 0 / 0 |

  - UI-03C'nin 38 kontrolü korundu, şema `tb.ui03cr/1`. Library temizliği ve tekrar koşusu yapılmadı.
- **Yeni kontroller (14):**
  - **Perk Ağacı:**
    - `ui:perkPanel`, `perkYakinlastir` (tekerlek yolu), `perkKaydir` (sürükleme yolu), `perkSuzgec` (Alınabilir süzgeci düğümleri soldurur).
    - `perkAlinabilirVar`.
    - `perkFavori`: iki kez çevrilir, eski durum geri gelir.
    - `perkPlan`: plan kipinde tık plana ekler, puan harcamaz.
    - `perkCiftTikSatinAl`: çift tık gerçek satın alma; düğüm Alınmış olur. İzole kopyanın kaydında kalır, gerçek kayıt etkilenmez.
  - **Demirci:** `ui:dovSahnesi` ve `ui:dovAnimasyonu`. Gerçek `Strike()` sonrası ışık farkı, kıvılcım opaklığı ve sonuç metni ölçülür.
  - **HUD:** `ui:temizHud` (normal ve boss), `ui:p19Varsayilan`, `ui:p19Yeni`, `ui:p19AyniDurum`.

## 5. Kalan görsel boşluklar ve eksik sanat

Tek düzeltme turundan sonra son karelerde kalanlar. Bunlar için ikinci bir tur açılmadı.

- **Dükkân Silah (07):**
  - Ad yukarı taşınınca kantar çakışması bitti.
  - Ancak dikey Dikilitaş modeli vitrinin üstüne kadar uzanıyor ve "seçili aday" alt satırına biniyor.
  - Önizlemenin üst payı (`offsetMax -54`) alt satırın altına (-84) indirilmeli. Tek satırlık düzeltme, bir sonraki turda.
- **Demirci listesi (08–10):**
  - Rozet sağ alta inince başlıktan kurtuldu.
  - Dar liste satırında "sınır +2" alt satırının ucuna biniyor.
  - Liste sütunu 0,21 genişlikte; ya rozet alt satırın yerine geçmeli ya da sütun genişlemeli.
- **Envanter Silahlar (11):**
  - Raf satırları büyüdü. Edge üçte bir önden görünüyor; ayakları kaideye basıyor.
  - Liste yalnız 4 silah olduğu için sütunun alt yarısı hâlâ boş. Temsilî silah eklenmedi.
  - Öneri: kuşanılmış silahın özet kutusu ya da yemin satırı, yalnız gerçek veriyle.
- **Envanter İstatistikler (13):**
  - 2×3 mühür kartları ve hiyerarşi konsepte yaklaştı.
  - Orta sütunun altı boş. Konseptteki "İstatistik Detayı" açılır dökümü yok.
  - "OVERDRİVE" adı ◆ puan rozetine değiyor.
- **Heybe (12):** sağ ayrıntı kutusu ve seçili eşya çerçevesi ayrıca güçlendirilmedi (P2 kapsamında bırakıldı).
- **Perk Ağacı (05):**
  - Taş üstündeki düğüm adları (Kusursuz Düello, Kırılan Çember...) düşük kontrastlı.
  - Sağ kartın orta kısmı boş: önizleme alanı bu perk için içerik taşımıyor.
- **Eksik sanat ve modeller (mevcut sanatla çözülemeyen):**
  - **2B silah ikonları yok.** Çalışma anında model ikonu üretiliyor; ince ve uzun bıçaklar küçük boyda çizgiye dönüşüyor. Gerçek ikon seti gerekir.
  - **Silah modelleri ince.** Yetim Çelik ve Dikilitaş her açıdan ince görünüyor; Demirci ve Dükkân vitrinini dolduramıyor. Nihai silah modeli kapsam dışı.
  - **Edge yer tutucu model:** konsept karakterinin silueti ve pelerini yok.
  - **Perk düğüm etiketleri** için taş üstünde okunacak bir etiket plakası sanatı yok.

## 6. Çalıştırılmayanlar

- Tam harness (`OverhaulHarness`, `OmurgaHarness`), soak, uzun test, Windows build, performans ölçümü.
- Uyandır ve Yemin'in gerçek işlem animasyonu. Otomatik olarak yalnız Döv'ün `Strike()` yolu denendi; üçü aynı `forge.Strike` kapısını kullanır.
- Elle (fare ile) oynanış denemesi yok. Perk etkileşimleri gerçek `OnNodeClick` / kaydırma / yakınlaştırma yollarından otomatik çağrıldı.
