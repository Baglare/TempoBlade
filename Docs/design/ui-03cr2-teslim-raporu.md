# UI-03C-R2: Bağımsız görsel revizyon: teslim raporu

Başlangıç `b7adb49b` · dal `feature/combat-v3` · main'e merge yok · UI-04 başlatılmadı.
Yeni çizim, silah ikonu ya da karakter modeli üretilmedi; Astra'nın üretim klasörlerine dokunulmadı. Mekanik, ekonomi, denge ve kayıt davranışı değişmedi.

## 1. Teşhis: iyi sanat neden geliştirici arayüzü gibi duruyordu?

UI-03C-R yazıyı ve panelleri büyütmüştü. Sorun ölçek değildi; sanat üç yerde görünmez oluyordu:

1. **Arka planlar kapalıydı.** Ekranı saran dış çerçevenin dolgusu opaktı. P25 atmosferleri yükleniyor ama oyuncu düz siyah görüyordu.
2. **Sahneler kutudaydı.** Örs, vitrin ve Edge kendi çerçeveli dikdörtgenlerinde duruyordu. Ekran bir sahne değil, yan yana üç form alanıydı.
3. **Düğme durumları çizilmiyordu.** Maske altındaki çerçeveler eski malzemede kalıyordu. Birincil düğmeler bu yüzden içi boş çizgiydi; ekranın en önemli eylemi en sönük öğeydi.

## 2. Tasarım kararlarım ve önceki yaklaşımdan ayrıldığım yerler

| Önceki yaklaşım | Bu turdaki karar | Gerekçe |
|---|---|---|
| Her ekranı çerçeve sarar | Dış çerçeve yok; sahne ekranın kendisi, yalnız okunacak bilgi levhada | Derinlik: arka plan, sahne, levha diye üç düzlem oluştu |
| Mor neon kenarlar | Obsidyen levha, ince altın çift hat; mor yalnız ortam ışığı | Mor her yerde olunca hiçbir şeyi vurgulamıyordu |
| İçi boş birincil düğme | Dövülmüş altın levha, koyu kalın yazı; ekranda tek tane | Göz eyleme kendiliğinden gitsin |
| Silah kendi ekseninde tam tur atar | Yassı yüzü çevresinde ağır salınım (±30°) ve silüet ışığı | İnce modeller turun yarısında çizgiye dönüp kayboluyordu |
| Bütün sekmeler aynı ortam ışığında | Ekranın ışığı eylemden gelir: Döv amber, Uyandır camgöbeği, Yemin mor, Dükkân altın | Sekme değişince yalnız yazı değil, mekân değişiyor |
| Kopuk dal saydamlaşır | Taş opak kalır, kararır | Saydam taş hayalet gibi duruyor, adlar okunmuyordu |

## 3. Ekranlar

### Perk Ağacı
- **Mühür:** taş parçalara kalınlık, alt gölge ve koyu oyuk verildi. Arkasında ağır dönen kazıma halkası var.
- **Düğüm adları:** koyu plaka üstünde. Bir yerleşim çözücü her ad için en az çakışan yönü seçer. Düğüm konumları ve ilişkileri aynı.
- **Kilitli perk:** rünü artık görünür; kilit, ikonu örtmek yerine rozet oldu. Bağ çizgileri kalınlaştı.
- **Sol panel:** çerçeveli levha, dört başlık, tuşlar ayrı küçük etikette.
- **Sağ kart:** ortalanmış madalyon, durum ve bedel şeridi, büyük metin. Boş önizleme alanının yerine **dalın gerçek perk dizisi** geldi.

### Demirci
- Halka, örs ve sunak büyüdü. Silah halkayı taşar ve sahnenin kahramanı olur; arkasında ışık huzmesi var.
- **Yemin seçimi artık sahnede yankılanır:** kazınan yuva büyür, oyma çember altına döner; ret gelirse kızıl titrer. Önceden yalnız metin değişiyordu.
- "Kuşanılmış" rozeti satırın üst kenarına oturdu; alt yazıyla çakışmıyor.
- Örsteki açık gri levha koyulaştırıldı ve kor ışığı güçlendirildi.

### Dükkân
- **Silah, kaidenin üstünde eğik sergilenir.** Dikilitaş ad ve alt satırın tamamen altında kalır ve sahnenin genişliğini kullanır.
- **Malzeme ve silah sergisi ayrıldı:** malzeme ahşap tezgâhta, silah örtülü kaidede. Eskiden iki masa üst üste çiziliyordu.
- Kefelerde düz renkli şekil yerine gerçek eşya ikonu ve silah modeli durur.
- Heybe satırları ikon kazandı.

### Envanter
- **Yanıltıcı "Kullanılabilir Perk Puanı" toplamı kaldırıldı.** Her ağacın kendi puanı kendi kartında.
- OVERDRIVE başlığı tam okunuyor; seviye, çubuk, puan ve uzmanlaşma ayrı satırlarda.
- Edge büyüdü; form renginde silüet ve huzme ışığı aldı.
- **Heybe:** seçili eşyada çift altın kenar, elmas ve alttan ışık. Sağ panelde eşya kaidenin üstünde durur. Izgara tüm eşyaları kaydırmadan gösterir.

### Altı Mühür
Yerleşime dokunulmadı. Ortak levha, başlık ve arka plan ışığı buraya da geçti.

### Savaş HUD'u
- Tempo kılıcına, Can'a, Nabız'a ve P19 çentiğine dokunulmadı; yeni çentik varsayılan.
- **Eski bir hata düzeltildi:** Silah Yeteneği yuvasının elması köşesinden dönüyordu. Çerçeve yetenek adına biniyor, simge çerçevenin dışında kalıyordu. Yuva yalnız yeteneği açık silahta görünür.

**HUD önerileri (uygulanmadı):**
- **Can:** çubuk ince; geniş ekranda göz ucuyla okunmuyor. Kılıcın yüksekliğine yaklaşan bir kalınlık öneririm.
- **Nabız:** halka içindeki simgeler yaklaşık 14 px. Sıradaki vuruş büyütülüp diğerleri sönük kalabilir.
- **Ölçü:** kartlardaki mor parıltı, "sıradaki adım" bilgisiyle yarışıyor. Yalnız ilerleyen kart parlamalı.
- **Yerleşim:** Can ve Tempo sol üstte, Nabız ve Ölçü altta. Konsept hepsini altta toplar. Bu karar oynanış denemesi ister.

## 4. Doğrulama

- **Derleme:** iki birim 0 hata (son değişiklikten sonra).
- **İzole kabul:** brief'teki komut, önünde `isolated.py sync` ile.

| Koşu | Süre | Sonuç | Geçerlilik |
|---|---|---|---|
| Eşitlemesiz | 81 sn | 52/52 | **Geçersiz:** `run` dosyaları eşitlemiyor, eski kod koştu |
| İlk tur | 121 sn | 58/58 | Geçerli |
| Düzeltme sonrası | 111 sn | 58/58 | Geçerli, galerinin kaynağı |

Toplam 5 dk 13 sn. Hedef 5 dk'ydı; fark eşitlemesiz koşudan. 10 dk sınırı içinde.

- **52 denetim korundu, 6 eklendi.** Yeni işlem denetimleri:
  - `ui:uyandirIslemi`: ilk turda başarı (Normal → Nadir), son turda başarısızlık (nadirlik değişmedi, ışık farkı 1,81). İki yol da görüldü.
  - `ui:yeminIslemi`: yemin gerçekten etkinleşti, oyma ışığı farkı 0,69. Silah, yalnız test oturumunda Efsanevi yapıldı.
- Koşular yalıtılmış test oturumundaydı; gerçek kayda dokunulmadı.

**Çalıştırılmadı:** build, uzun oynanış denemesi, kare hızı ölçümü, 16:9 dışı oranlar, gamepad ile gezinme. Yemin reddi (kızıl titreme) ve HUD Silah Yeteneği yuvasının düzeltilmiş hâli kodda var ama **karede görülmedi**: son turda kuşanılmış silahın yeteneği kapalıydı.

## 5. Kalan kusurlar

Tek düzeltme turu kullanıldı; bunlar açık:

1. **Perk Ağacı çekirdeği:** "Sağlam Duruş" ve "Hazır Kılıç" adları alt alta sıkışıyor, hangi düğüme ait oldukları bir bakışta belli değil. Düzeltme turunun yan etkisi. "İlk İzlenim" adı kendi işaretine, "Meydan Okuma" kırmızı çarpıya değiyor. Yalnız Parry ağacı görüldü; diğer beş ağaçta adlar ayrıca bakılmalı.
2. **Demirci olasılık yazısı:** "%95" hâlâ soluk. Aynı bilgi sağ panelde net; sahnedeki kopyası kaldırılabilir.
3. **Silah küçük resimleri birbirine benziyor.** Işık ve çerçeve iyileşti ama ince modeller bu boyutta ayırt edilmiyor. Sunumun sınırı burası; ikon gerekiyor.
4. **Perk kartında** kısa açıklamalı perklerde orta bölüm boş kalıyor. Temsili bilgiyle doldurmadım.
5. **Edge ve pelerin eteği** yakından düşük ayrıntılı. Işık bunu örtmüyor.
6. **Dört arka plan 832×468**; tam ekranda yumuşak görünüyor.
7. **Envanter Silahlar ve İstatistikler'de** orta sütunun altı boş. Arka plan göründüğü için delik gibi durmuyor, ama alan kullanılmıyor.

**Bu turda aldığım risk:** altın düğmeler bilerek baskın. Fazla gelirse ton `TempoSelectableVisual` içinde tek yerden iner.

## 6. Astra'nın üretmesi gereken kesin sanat listesi

Öncelik sırasıyla. Hepsi saydam PNG, metinsiz, yumuşak kenarlı; ışık sol üstten, palet Art Bible.

### A1 · Silah ikonları (en yüksek etki)
- **Kullanım:** Demirci listesi, Dükkân rafı ve kefesi, Envanter rafı.
- **İhtiyaç:** 12 silah ve 2 ebeveyn silahı (14 ikon). Bugün hiçbir silahta ikon atanmış değil. Silah 45° çapraz, kadrajın %85'i; her tür silüetinden tanınmalı.
- **Boyut:** 512×512; 70 px'te okunmalı.
- **Katman:** silah, ayrı emisyon maskesi. Nadirlik rengi yok; oyun veriyor.
- **Entegrasyon:** `WeaponSO.icon` alanına atanır. Kod atanan ikonu doğrudan kullanır.

### A2 · Perk simgeleri
- **Kullanım:** ağaç düğümleri, kart madalyonu, dal dizisi.
- **İhtiyaç:** 174 perk bugün yordamsal rünle çiziliyor. İlk paket: 6 ağacın 5'er Temel perki (30) ve 18 Ustalık perki. Tek fikir anlatan, kalın hatlı altın-gümüş kabartma.
- **Boyut:** 256×256; 40 px'te okunmalı.
- **Katman:** tek katman; durum rengini oyun veriyor.
- **Entegrasyon:** `Resources/UI/Perks/<perkId>.png`. Kod bu yolu zaten arıyor.

### A3 · Yüksek çözünürlüklü arka planlar
- **Kullanım:** Altı Mühür, Perk Ağacı, Demirci, Dükkân.
- **İhtiyaç:** P25'in dört arka planı aynı kompozisyonla, daha yüksek ayrıntıda. Merkez ve sağ üçte bir sakin kalmalı. Envanter arka planı (1536×864) yeterli.
- **Boyut:** 2560×1440.
- **Katman:** uzak plan, orta plan (saydam), sis (saydam).
- **Entegrasyon:** `p25_*_back` adıyla değişir. Orta plan için `UIScreenArt.Backdrop`'a katman eklenir.

### A4 · Perk kartı dal sahneleri
- **Kullanım:** Perk Ağacı sağ kartının üst bandı; §5.4'teki boşluğu çözer.
- **İhtiyaç:** 18 uzmanlaşma için birer sahne; konseptteki çarpışma anı gibi tek hareketli silüet.
- **Boyut:** 880×360, alt %30 koyuya söner.
- **Katman:** tek katman ve kenar maskesi.
- **Entegrasyon:** yeni yuva; kartın madalyonu bandın alt kenarına iner.

### A5 · Tüccar figürü
- **Kullanım:** Dükkân sol sahnesi. Konseptle aradaki en büyük fark bu.
- **İhtiyaç:** kukuletalı tüccar, göğüs üstü, tezgâha yaslanmış; ürüne ve teraziye yer bırakmalı.
- **Boyut:** 1200×1400.
- **Katman:** gövde, ön kol, gözler (kapalı ve açık), mum ışığı maskesi.
- **Entegrasyon:** terazinin arkasına yeni katman; hafif nefes hareketi kodla.

### A6 · Edge sunum modeli ya da portresi
- **Kullanım:** Envanter Silahlar ve İstatistikler.
- **İhtiyaç:** iki yoldan biri seçilmeli: yüz, saç ve etek ucu yüksek ayrıntılı sunum modeli ya da form başına yarım boy portre (Karma, İnsan, İblis).
- **Boyut:** model 40–60 bin üçgen, 2K doku; portre 1200×1600.
- **Katman:** portrede gövde, form ışığı maskesi.
- **Entegrasyon:** model mevcut `UIModelPreview` sahnesine girer ve silahı elinde tutar. **Önerim model:** aday silah önizlemesi yalnız onunla sürer.

### A7 · Örs işleme tablası
- **Kullanım:** Demirci Döv; `p22_workplate` yerine.
- **İhtiyaç:** örsün taşıyla aynı malzemede, ortası yanmış tabla. Mevcut gri metal sahneye ait durmuyor; koyulaştırarak gizledim.
- **Boyut:** 800×160.
- **Katman:** taban, kor maskesi.
- **Entegrasyon:** aynı adla birebir değişir.

### A8 · Silah Yeteneği simgeleri
- **Kullanım:** HUD, Silah Yeteneği yuvası.
- **İhtiyaç:** her silah yeteneği için bir simge; bugün hepsi aynı genel kılıç simgesini kullanıyor.
- **Boyut:** 192×192; 44 px'te okunmalı.
- **Katman:** tek katman, tek renge boyanabilir.
- **Entegrasyon:** `OlcuNabizHUD` yuvasına yetenek kimliğiyle bağlanır; küçük kod işi.

## 7. Dosyalar

- **Galeri:** `Docs/design/ui-03cr2-galeri/`, 25 kare, 1600×900. `09b…__ilk_tur.png` Uyandır başarısını düzeltme turundan önceki arayüzle gösterir; diğer 24 kare son koşudandır.
- **Dörtlü karşılaştırmalar:** `Docs/UIReferences/karsilastirma/ui03cr2/`, 12 ekran. Bu klasör git dışıdır, yalnız yereldedir.
- **Yeni kod:** `UIGradients.cs`, `UIAura.cs`, `TempoUIAura.shader` (build'de kaybolmaması için `TempoBuild` listesine eklendi).
