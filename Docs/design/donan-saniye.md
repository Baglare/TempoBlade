# Donan saniye: bağlamsal eğitim (Dalga 3, Hat 3B)

Durum: 2026-12-05, dal `hat-3b/donan-saniye`. Kodlandı ve izole Unity'de denendi (aşağıda "Doğrulama"); oyunda elle oynanmadı.
Onay: yol haritası Dalga 3 "3B"; kullanıcı 2026-12-04 "Eğitim önerisi kabul (2B, 3B)". Seçilen anlar, kart metinleri ve sayılar asistanın önerisidir.
Kaynaklar: `tempopedia.md` (defter, Dene), `bosslar-3f.md` (saniye anı), `geri-bildirim-dili.md` (yazı bütçesi), `kosu-yapisi.md` (oda sırası), `ors-muhur.md`.

## 1. Fikir: Ebe dünyanın kenarına not düşer

Kalıp eğitim penceresi yoktur: ekranın ortasında kutu, "Tamam" düğmesi, oyunu durduran bir metin sayfası yok.
Bunun yerine **tehdidin kendisi** eğitimin sahnesidir. Yeni bir tehdit ilk kez uyarısını verdiği anda, uyarı ekranda okunur olduğunda dünya durur.
Durma Hub'ın donmuş anının ve 3F saniye anının aynı dilidir: koyu mor ton, durmuş saat ibresi, bitişte tek "tik".

O donmuş karede Ebe dünyayı defterinin bir sayfası gibi kullanır:

- Ekran mor tona boğulur, yalnız **tehdidin çevresi açık kalır** (mercek). Mercek önce geniş açılır, sonra tehdide kapanır; göz oraya gider.
- Tehdidin çevresine **mürekkeple bir halka** çizilir, yazılır gibi dolar; ikinci, biraz eğik ve soluk bir halka arkasından gelir (elle çizilmiş iz).
- Halkanın tepesinden **durmuş ibre** çıkar (3F'deki ibre). An bitince bir saniye ilerler.
- Halkadan bir mürekkep çizgisi karta uzanır. Kart **ne tehdidi ne oyuncuyu örter**: saldıran düşman çoğu zaman oyuncunun dibindedir; kart sırayla tehdidin oyuncudan uzak yanını, ikilinin altını, üstünü, oyuncunun ötesini dener ve ekrana sığan ilk boş yere oturur. Kartta başlık ("DONAN SANİYE · ER") ve tek satır; satır harf harf yazılır.
- Kartın altında kısa bir süre çizgisi akar: an kendiliğinden biter. İpucu satırı: "Bir tuşa bas: devam · Deftere yazıldı · Ayarlar → Donan saniye".

Bitişte saniye bir anda değil, **çözülerek** geri gelir: 0,3 gerçek saniye boyunca oyun hızı 0,3, sonra 0,6 saniyeye kadar 0,6, sonra tam hız.
Uyarının adil süresinden hiçbir şey eksilmez (oyun zamanı durmuştu); çözülme yalnız gözün karttan dövüşe dönüşünü yumuşatır.

Kart, aynı cümleyle **deftere de yazılır**: tehdidin sayfasına Ebe'nin kenar notu ("Donan saniye: …"). Not an gösterilene kadar defterde görünmez; iz bırakmaz.
Yeni satır olağan yoldan duyurulur ("DEFTERE YAZILDI · ER", tek duyuru servisi, aynı yazı bütçesi). Sayfa kendi **Dene** alıştırmasını taşır.
Böylece an üç yerde aynı şeydir: dövüşte bir saniye, defterde bir satır, Hub'da bir alıştırma.

## 2. Ne zaman çıkar, ne zaman çıkmaz

Tetik **tehdit defteridir** (`CombatCore.Threats`): düşman saldırıları, mermiler ve alan tehlikeleri hep buradan geçer; dövüş koduna yeni olay eklenmedi.
Her karede açık tehditler okunur; tehdidin sahibi, Parry'lenip Parry'lenmediği, alan mı mermi mi olduğu ve sahibin Mühürlü elit olup olmadığı anlara eşlenir.

An başlar, eğer:
- uyarı en az 0,12 sn açıktır (işaret ekranda) ve darbeye en az 0,18 sn vardır (tepki payı);
- ayar açıktır (Ayarlar → Oyun → "Donan saniye", varsayılan açık);
- oyuncu **ilk 5 koşusundadır** (`SaveData.totalRunsPlayed`);
- bu koşuda en çok 4 an gösterilmiştir; son andan beri en az 25 gerçek saniye geçmiştir;
- oyun boyunca en çok 10 an.

An çıkmaz: Hub'da, Dene alıştırması sürerken, boss'un saniye anı sürerken, oyun duraklatılmışken ya da bir pencere açıkken.
Boss'un saniye anı başlarsa donan saniye sessizce kapanır (iki donma üst üste binmez).

**Yalnız bir kez.** Gösterilen an bir daha gelmez. Aynı tehdide birden çok an uyarsa en özel olan kazanır (Mühürlü elit > tür + Parry şartı > tür > genel kızıl); en özel an gösterildiyse genele düşülmez.
**Bilen oyuncuya gösterilmez.** Eski kayıtta bir türden 8 ya da daha çok öldüren oyuncu o tehdidi biliyor sayılır: an kapanır, sayılmaz, defter notu sessizce yazılır.
**Yeniden göster** (Ayarlar): gösterilenler silinir ve "ilk koşular" o anki koşudan yeniden sayılır; defterdeki notlar kalır.

Aralık yüzünden ilk oda bütün anları bir arada açmaz: Kırık Eşik'te (A1) Er, Atılgan, Büyücü ve Kor birlikte çıkar, ama 25 saniyelik aralık en çok bir iki anı geçirir.
Kaçan an, tehdit sonraki odada yeniden göründüğünde gelir. Anlar kendiliğinden ilk birkaç odaya yayılır.

## 3. Seçilen on an (ilk koşunun akışıyla)

Seçim ölçütü: ilk koşuda oyuncunun **okuması gereken yeni bir işaret** getiren ve yanlış okununca can alan tehdit.
Defterin zaten anlattığı, ama dövüşün ortasında öğrenilmesi pahalı olan şeyler. Her türü değil, her yeni okuma biçimini seçtim.

| # | An | Tetik | İlk göründüğü yer | Kart | Sayfa · Dene |
|---|---|---|---|---|---|
| 1 | Er | Er'in Parry'lenir saldırısı | A1 Kırık Eşik | Kılıç kalkıyor. İndiği an Parry: açılan o olur, sen değil. | Er · Parry (Temel Savaş) |
| 2 | Atılgan | Atılgan'ın Parry'lenir atışı | A1 | Mermi yolda. Değdiği an Parry: geri döner, sahibini bulur. | Atılgan · Saptırma |
| 3 | Büyücü | Büyücünün büyüsü | A1 | Çember dolunca büyü kopar. Gardı yok: dolmadan üstüne yürü. | Büyücü · Çember |
| 4 | Kor | Kor'un alan fitili | A1 (2. dalga) | Kırmızı halka onun fitili. Halkanın dışına Dash at. | Kor · Halkadan Çık |
| 5 | Kızıl Uyarı | herhangi bir Parry'lenmez yakın darbe (alan ve mermi değil) | ilk kızıl (çoğu zaman A2–B2) | Kızıl gelen Parry'lenmez. Yolundan Dash ile çık. | Kızıl Uyarı · Kızıldan Çık |
| 6 | Nişancı | Nişancının Parry'lenir atışı | A2 Fay Geçidi | Yerdeki çizgi merminin yolu. Çizgiden çık ya da Parry'le geri yolla. | Nişancı · Çizgiden Çık |
| 7 | Suikastçı | Suikastçının Parry'lenir atılması | A2 | Görünmeyen göründü: atılmak üzere. Siluete dön, Parry'le. | Suikastçı · Siluete Dön |
| 8 | Örs Parçası | Örs'ün kızıl darbesi (faz 2) | A4 mini boss | Son ışık kızıl yandı: zincirin son darbesi Parry'lenmez. Dash ile çık. | Örs Parçası · Kızıldan Çık |
| 9 | Muhafız | Muhafızın saldırısı | B1/B2 | Kalkan önden geleni yutar. Yanına dolan: yandan denge çabuk kırılır. | Muhafız · Yandan Kır |
| 10 | Mühürlü Elit | Mühürlü elitin herhangi bir saldırısı | B3 elit odası (armağan aldıysan) | Başındaki mühür senin son armağanın. O güç şimdi onun elinde. | Mühürlü Elit · (Dene yok) |

Gerekçeler:
- **Er ilk:** oyunun ilk tehdidi ve Parry'nin ilk anıdır. Kart Parry'nin neden iyi olduğunu da söyler ("açılan o olur").
- **Er'in kızıl darbesi Er anı almaz:** Er anı Parry'lenir saldırıya bağlıdır; elit Er'in kızıl üçüncü darbesi Kızıl Uyarı anını alır. Kart hiçbir zaman yanlış şey söylemez.
- **Kızıl Uyarı genel bir an:** kızılın kaynağı koşuya göre değişir (Düellocunun inişi, Muhafızın ceza vuruşu, elit Er). Kural tek, kaynak çok.
- **Örs kızıl darbesi ayrı:** Örs'ün kızılı ağır darbeyle aynı kalkışı kullanır (`ors-muhur.md` §5); farkı yalnız kızıl ışık ve kalp sesi taşır. En çok yanlış okunacak an budur. Örs'ün sendeleme kuralını (tam Kusursuz Parry) seçmedim: o bir fırsat, tehdit değil; defter sayfası anlatır.
- **Muhafız:** önden vurmanın işe yaramadığı ilk düşman. Kalkanı okumayan oyuncu "hasar vermiyorum" sanır.
- **Mühürlü elit:** armağanın bedelini gösterir; kendi armağanını düşmanın elinde görmek, ilk kez görüldüğünde açıklanmazsa haksız gelir.
- **Seçilmeyenler:** Düellocu (gardı defter anlatır; kızıl inişi Kızıl Uyarı'ya düşer), Tuzakçı, Rezonatör, Bağlayıcı, Zemberek, Kıyıcı (ilk koşunun ortak bölümünde ya hiç yok ya da işareti zaten başka bir anın diliyle okunur), yarık (tehdit defterinde yok; yarığa düşmek bir an değil bir sonuç), boss mekanikleri (Saniye Bekçisi'nin donan alanı ve ebeveynlerin saniye anları zaten 3F'nin kendi anlatımıyla gelir; ikinci bir donma onları bozar).

## 4. Sayılar (deneme değerleri)

`DonanSaniyeAyar.Default` (kodda; ScriptableObject'e taşınmadı):

| Değer | Sayı | Neden |
|---|---|---|
| En çok an | 10 | Öneri "~10". Tanımlı an sayısı da 10. |
| İlk koşular | 5 | 5 koşuda görülmeyen tehdidi oyuncu artık defterden öğrenir. |
| Koşu başına | 4 | Bir koşuyu 4'ten çok kesmesin. |
| İki an arası | 25 gerçek sn | Aynı odada iki donma olmasın. |
| Bilinen tehdit | 8 öldürme | Defterin 1. kademesi (5) ile 2. kademesi (15) arası. |
| Uyarı en az | 0,12 sn | İşaret çizilsin. |
| Darbeye en az | 0,18 sn | Dönüşte tepki payı kalsın. |
| Süre | 2,8 gerçek sn | Bir satırı okumaya yeter; daha uzunu akışı bozar. |
| Atlama | 0,35 sn sonra | Basılı duran tuş anı yutmasın. |

## 5. Dene

Yeni alıştırmalar "Donan Saniye" izindedir; sıra yoktur, sayfa açılınca (tehdit görülünce) Dene açılır. Temel Savaş sırası (Parry → Dash → Kusursuz) değişmedi.

| Alıştırma | Hedef | Yankı | Sayılan |
|---|---|---|---|
| Saptırma | 2 mermiyi Parry'le geri yolla | Atılgan | `deflect` (mermi geri dönüp çarpınca) |
| Çember | 2 büyüyü Parry'le geri yolla | Büyücü | `deflect` |
| Halkadan Çık | 2 patlamadan Dash ile çık | Kor | `dodge.area` (yeni) |
| Kızıldan Çık | 2 kızıl darbeden Dash ile çık | Düellocu | `dodge.red` (yeni) |
| Çizgiden Çık | 2 atıştan kaç ya da geri yolla | Nişancı | `dodge`, `dodge.lastmoment`, `deflect` |
| Siluete Dön | 2 atılmayı Parry'le | Suikastçı | `parry`, `parry.perfect` |
| Yandan Kır | dengesini kır | Muhafız | `balance` (yeni) |

Yeni sayaçlar mevcut olguların ikinci okunuşudur (yeni olay yok): Dash olgusunun tehdidi alan ise `dodge.area`, Parry'lenmez yakın darbe ise `dodge.red`; `BalanceBroken` olgusu `balance`.
Er anı mevcut Parry alıştırmasını gösterir; Örs anı Kızıldan Çık'ı (Hub'da Örs canlandırılamaz). Saptırma mekanik sayfası da Saptırma alıştırmasını gösterir (2B'den kalan "mermili yankı").
**Mühürlü elitin Dene'si yok:** mühür oyuncunun koşudaki armağanından gelir; Hub'da yankıya mühür takmak ayrı bir iş olurdu. Bilinçli istisna.

## 6. Kod

| Parça | Dosya |
|---|---|
| Kurallar (saf) | `UI/DonanSaniye/DonanSaniyeRules.cs`: an tanımları, eşleşme ve özel olanın önceliği, tavanlar, bilinen tehdit, kayıt, Yeniden göster, kart yeri |
| Çalışma ve görünüm | `UI/DonanSaniye/DonanSaniye.cs`: tehdit defterini izler, `GamePause`, `EscapeRouter`, çalışma anında kurulan katman (mercek, mürekkep halkası, ibre, kart), çözülme (`HitStopManager.RequestSlowMotion`) |
| Defter | `TempoPediaRules`: `PediaGate.Moment` (yazılana kadar görünmez kenar notu), yeni sayaç anahtarları, `NextTrial` iz süzgeci. `TempoPediaCatalog`: an notları, 7 alıştırma. `TempoPediaBook.Write` (dış yazma, olağan duyuru) ve türetilmiş sayaçlar |
| Ayar | `TempoSettings.DonanSaniye` (PlayerPrefs `TempoBlade.DonanSaniye`), `TempoSettingsPanel` Oyun sekmesi: aç/kapa ve "Gösterilen donan saniyeler → Yeniden göster" |
| Veri | `Resources/TempoPedia/TempoPediaAyar.asset` yankı listesine 7 düşman |
| Kayıt | Yeni alan yok: bayraklar ve sayaçlar `SaveData.pedia` içinde (`an.gosterildi:*`, `an.bilinen:*`, `an:*`, `an.sayac`, `an.kosu.taban`). Kayıt sürümü değişmedi |

Batch testleri (izole Unity) anı yalnız `-tbDonanSaniye` bayrağıyla görür: diğer gerileme koşularının ölçtüğü zamanlamalar (Parry pencereleri, Örs darbeleri) bir donmayla bozulmasın. Oyun derlemesi batch değildir; etkisi yoktur.

## 7. Riskler (açıkça)

1. **Akışı bölebilir.** En büyük risk budur. İlk koşu 4 kez durabilir. Tavan, aralık ve "ilk 5 koşu" bunu sınırlar, ama hissi yalnız elle oynamak söyler. İlk ayar noktaları: süre (2,8 sn), koşu başına 4, aralık 25 sn.
2. **Çözülme oyuncuya ilk seferde biraz yardım eder.** Dönüşteki 0,6 saniyelik yavaş akış, o tek darbeye karşı tepki süresini uzatır. Bilerek: ilk karşılaşmada başarı daha olası. Ama "oyun beni kandırdı" gibi hissettirebilir; kötü gelirse çözülme kaldırılır (tek satır).
3. **Kart ekranda başka bir düşmanı örtebilir.** Kart tehdidi ve oyuncuyu örtmez (ilk denemede kart oyuncunun üstüne düşüyordu, düzeltildi), ama kalabalık odada üçüncü bir düşmanın üstüne düşebilir. Zaman durduğu için zararsız, yalnız görüntü.
4. **Tuşla atlama girdiyi dövüşe taşıyabilir.** Atlamak için basılan tuş (örneğin Dash) dönüşte gerçekten çalışabilir. Oyuncuya "tuş = devam ve hareket" gibi gelebilir; denenmedi.
5. **Yanlış an, yanlış tehdit.** An tehdidin sahibine bağlanır. Birden çok düşman aynı anda uyarırsa an listede önce gelen açık tehdide bağlanır; mercek o düşmanı gösterir, öbürü karanlıkta kalır.
6. **Kızıl Uyarı'nın kaynağı her koşuda farklı.** Kart genel konuşur ("Kızıl gelen…"); bazı kızıl darbeler (Muhafızın ceza vuruşu) çarpışılabilir de. Kart yalnız Dash'i söyler: en güvenli karşılık.
7. **Yankıların davranışı Hub'da denenmemiş türler:** Kor yankısı patlayıp ölür, yeniden kurulur; Muhafız yankısı yalnızken korunacak yoldaş arar. Dene'lerin başladığı ve doğru türün doğduğu sınandı; bitirilebilirlikleri elle denenmedi.

## 8. Doğrulama

Hepsi 2026-12-05, dal `hat-3b/donan-saniye`, izole kopyalarda (A ve B). Oyunda elle oynanmadı.

- **Derleme:** `Tools/compile-check.sh` 0 hata (oyun ve editör).
- **OmurgaHarness:** 1675 geçti, 0 düştü. 3B grupları: an seçimi ve özel olanın önceliği, tavanlar (10 / 5 koşu / 4 / aralık), bilinen tehdit, defter yazımı ve Yeniden göster, kart yeri (tehdit ve oyuncu örtülmez, ekrandan taşmaz).
- **OverhaulHarness:** 5356/5356.
- **Yeni izole kip `donansaniye`** (`kos.py`; `AstralGameplayPlaytest.DonanSaniye.cs`): 49 kontrolün hepsi geçti (A'da ds6, B'de ds7; B'de ayar hiç yazılmamıştı, "varsayılan açık" ilk açılışla sınandı). Sınananlar:
  - Hub'da an yok; ilk odada **doğal an** (Er'in gerçek saldırısı), ilk an ilk odanın tehditlerinden;
  - an sürerken oyun zamanı **tam durur** (oyun saati 0,000 ilerler), katman ve kart görünür, tehdit açık kalır;
  - an kendiliğinden 2,8 sn'de biter; zaman **çözülerek** döner (0,3), sonra tam hız;
  - deftere yazılır (kenar notu açılır, sayaç 1), 25 sn aralık içinde ikinci an yok, ikinci an farklı tehditten;
  - **Bosluk ile atlanır** (yarım saniyede), oyun sürer; **Esc atlar ve duraklatma menüsünü açmaz**;
  - **ayardan kapalıyken** tehditler gelir ama an gelmez; açılınca yine gelir;
  - on anın hepsi elle oynatılır: her biri görünür, biter, deftere yazılır;
  - **defter penceresi** anın sayfasında açılır, donan saniye notu çizilir, **Dene** düğmesi vardır; yedi yeni alıştırma Hub'da doğru yankıyla başlar.
- **Gerileme (izole):** oyun 71, koşu 125, TempoPedia 66, menüler 122, odalar 219 kontrolün hepsi geçti. Odalar ilk iki koşuda gerçek saniyeye bağlı birer ölçümde düştü (`elitTutunma` itme ölçüsü; `HangSlab` levhanın 3 sn'de düşmesi); iki koşu da makine yüklüyken (dört Unity açık) aldı. Üçüncü koşu temiz geçti. İki ölçüm de 3B'ye dokunmaz: batch koşularında donan saniye bayraksız kapalıdır.
- **Kayıtlar:** her koşuda kullanıcı kaydı ve ayarları (`TempoBlade`, `TempoBlade_Izole`) bayt bayt aynı kaldı.
- **Görüntüler:** `Docs/design/donan-saniye-goruntu/` (an, defter notu, kızıl alıştırma).

Testte bulunan ve düzeltilenler:
- Sahne kamerası yalnız 3B katmanlarını çizdiği için test görüntüsünde an katmanı hiç çıkmıyordu; eski görüntü kontrolü yalnız parlaklık yayılımına baktığından yine de geçiyordu. Katman artık ayrı kamerayla siyah ve beyaz zeminde çizilip oyun karesine bindiriliyor; kontrol katmanın ekranın en az %5'ini örttüğünü ister (ölçülen %42).
- Kart, saldıran düşmanın yanındaki oyuncunun üstüne düşüyordu: yerleşim oyuncuyu da hesaba katar (yukarıda).
- Doğal an ilk odada bazen 40 sn gelmiyordu: düşmanlar başlangıçta oyuncuyu fark etmiyordu (3 düşman, 0 tehdit). Test 3 sn tehdit gelmezse oyuncuyu en yakın düşmanın yanına koyar; anı yine gerçek saldırı tetikler.
- Çözülme hızı yüklü makinede geç okunuyordu (iki kare 0,6 sn'den uzun sürdü): artık an biterken okunuyor.
- Çalışma sınıfı son karede kuralın nerede durduğunu `DonanSaniye.Durum`'da tutar (test raporuna yazılır).

Çalıştırılmayanlar: elle oynama, gerçek pencerede görüntü (görüntüler batch'te kamerayla alındı), yedi Dene alıştırmasının sonuna kadar oynanması, V1 gerilemesi, bosslar ve Örs/Mühür kipleri.

## 9. Açık kararlar

1. Süre ve sayılar (2,8 sn; 10 / 5 koşu / 4 / 25 sn) elle oynanınca ayarlanmalı.
2. Çözülme kalsın mı (risk 2)?
3. Mühürlü elit için Hub'da mühürlü yankı istenir mi (şimdi Dene yok)?
4. Kart metinleri yazı masasında değiştirilebilir taslaktır.
