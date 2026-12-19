# TempoBlade — Astral Fracture (Astral Kırılma) Art Bible

Sürüm 0.3 · 2026-11-30 · Durum: **TempoBlade'in tek güncel sanat kaynağı.** 0.3: kullanıcının 0.2 değerlendirmesindeki kararları işlendi (karar kaydı bölüm 17). 0.2: prototipin gerçek Unity sonuçları işlendi (4.4, 12.3, 15).

Bu belge TempoBlade'in resmî sanat yönünü tanımlar. Kaynağı kullanıcının onayladığı yedi konsept görseli (`01`–`07`), mevcut Claude Design UI/HUD panosu (`08`), Combat V3 tasarımı ve projenin bugünkü teknik gerçeğidir. Görseller hedeftir, motor çıktısı değildir; her bölüm hedefin Unity URP'de neye indiğini de söyler.

Okuma kuralı: **[KARAR]** kullanıcının verdiği karar, **[ÖNERİ]** bu belgenin getirdiği ve kesinleşmemiş öneri, **[HEDEF]** ölçüme göre revize edilebilen sayı, **[OLGU]** kodda ya da dosyada doğrulanmış durumdur. Açık kalan her şey bölüm 17.2'dedir.

**Yetki sınırı [KARAR].** Bu belge görünüşü yönetir. Combat V3 mekaniğini, sayılarını, zamanlamasını, perk ve dönüşüm kurallarını bu belge değiştiremez. Görünüş ile mekanik çelişirse mekanik belge (`Docs/design/combat-v3-tasarim.md`) ve kod geçerlidir, görünüş ona uyar.

### 3B üretim tercihleri [KARAR] · CH-R08

| Sınıf | İlk tercih | Kullanım |
| --- | --- | --- |
| S | H3.5 Detailed | Ana karakterler ve kritik bosslar |
| A | H3.5 Standard | Önemli NPC’ler, mini bosslar ve özel varlıklar |
| B | H3.1 veya H3.0 | Normal düşmanlar ve standart varlıklar |
| C | H2.5 | Küçük, düşük önemdeki dekorlar |
| D | Yerel Blender üretimi | Basit geometrik varlıklar |

Sınıf başlangıç tercihidir. Gerçek oyun kamerasında siluet, yüz veya malzeme ayrımı yetersizse sınıf yükseltilebilir. Lilith bu çalışmada S sınıfındadır. Smart Mesh P1 ve P2 ayrı değerlendirilecek. [Asset Studio uygulama adımları](../../AssetStudio/V2_SOZLESMESI.md#3b-üretim-sınıfı).

---

## 1. Tek cümle ve iki doktrin

**Asil, karanlık ve kozmik bir dünyada, gerçeklik bir cam gibi çatlıyor; oyuncu o çatlağın kendisidir.**

[KARAR] Sanat yönü Astral Fracture'dır: stilize yarı gerçekçi, anime esintili 3D; anıtsal astral gotik mimari; obsidyen, koyu metal, kristal ve zarif kumaş; yerinde ve kontrollü mor/camgöbeği ışık; olay temelli, okunur glitch; kalabalıkta güçlü silüet. Ucuz low-poly görünüm, rastgele neon ve genel geçer fantastik RPG estetiği yoktur.

İki doktrin bu dünyanın ortak dilini kurar. **[KARAR] İkisi de onaylıdır ama hiçbir varlık için zorunlu tasarım biçimi değildir.** Doktrin yol göstericidir, kalıp değildir: kırılmasız, özsüz ya da eksenle ilgisiz bir silah, yapı ya da düşman da Astral Fracture'a ait olabilir. Ölçüt dünyayla uyumdur. Bir varlık doktrinden ayrılıyorsa tarifinde kendi tasarım fikri yazılı olmalıdır.

### 1.1 Bütünlük Ekseni: Mühürlü ↔ Kırık [KARAR: onaylı, zorunlu değil]

Varlıklar çoğunlukla tek bir eksende bir yere oturur: bir uçta **mühürlü** (bütün, simetrik, ışığı içinde tutan), öbür uçta **kırık** (parçalanmış, asimetrik, ışığı dışarı sızdıran).

| Ne | Mühürlü uç | Kırık uç |
|---|---|---|
| Fraksiyon | İnsan Krallığı: tam halkalar, simetri, altın mühürler, fenerin içindeki ışık | İblis Diyarı: yarım halkalar, havada asılı parçalar, açıkta duran ışık |
| Kahraman formu | İnsan "Kırık Boynuz": sargılı boynuz kökü, kapalı palto, ışık yalnız bıçakta | İblis "Kana Teslim": tam boynuz, şeritlere ayrılmış etek, gövdede ışık dikişleri |
| Tempo | T0: bütün, sessiz | T3: silah ve arena çatlamış, parçalar havada |
| Savunma | Parry: mühürleme anı, parçalar yerine oturur | Kanlı Kabul: gönüllü kırılma |

Nadirlik bu eksenin parçası **değildir** (bkz. 4.3). Aynı eksenin birden çok anlam taşıması bilinçli bir risktir. Karışmaması için her anlam ayrı bir kanaldan konuşur: Tempo **zamanla değişen hareketle**, fraksiyon **mimari ve kostüm silüetiyle**, form **bedenle**.

Hub bu eksenin tam ortasıdır: ne mühürlü ne kırık, bir fay hattının üstünde. Dünyanın amblemi **kırık hale**dir (tamamlanmamış halka); konseptlerdeki dev astral halkalar, zemindeki altın çemberler ve kahramanın kılıç balçağı aynı şeklin ölçekleridir.

### 1.2 Kabuk ve Öz [KARAR: onaylı, zorunlu değil]

Kabuk ve Öz dilini kullanan nesnelerin iki katmanı vardır: dışta koyu, sert, ışığı yutan bir **kabuk** (obsidyen, koyu metal), içte **öz** (ışık). Kırılma, kabuğun ayrılıp özü göstermesidir. Astral aileden bir silahta bu tam anlamıyla geçerlidir: silahın asıl gövdesi ışıktan bir bıçaktır; obsidyen onun kınıdır ve Tempo yükseldikçe üstünden kayar. Öbür aileler (4.2) kendi gramerini kullanır.

Sonuçlar:
- Işık hiçbir zaman yüzeye "boyanmaz"; ya bir yarıktan görünür ya da bir kaptan (fener, kristal, hale) taşar. Rastgele neon şerit yoktur.
- Bir nesnede ışık ne kadar çok görünüyorsa o nesne eksenin kırık ucuna o kadar yakındır. Işık miktarı bilgi taşır.
- Teknik karşılığı tek bir shader parametresidir (`_Fracture`, 0–1): kabuk parçaları köşe verisindeki öteleme vektörleriyle ayrılır. Parçalanmayan silahta bu parametre biçimi değiştirmez; Tempo, damar ışıması ve izle anlatılır.

---

## 2. Renk, değer ve ışık dili

### 2.1 Palet

Çekirdek beş renk [KARAR, 2026-11-26] korunur; Astral Fracture iki cansız yardımcı ton ekler [ÖNERİ].

| Ad | Hex | Görev | Işır mı |
|---|---|---|---|
| Boşluk | `#0A0A0A` | en koyu kabuk, gökyüzü tabanı | hayır |
| Grafit | `#292929` | taş, zemin, ikincil kabuk | hayır |
| Mor | `#8B5CF6` | oyuncunun enerjisi, saldırı, Tempo | evet |
| Camgöbeği | `#22D3EE` | savunma ve zaman: Dash, Parry çizgisi, kare atlama | evet |
| Kızıl | `#EF4444` | savaş alanında yalnız kritik tehdit; dışında kontrollü (aşağıda) | evet |
| Soluk altın | `#B8963E` | mühür, düzen, insan işçiliği; zemin kakması, filigran | **hayır** (metal) |
| Şarap | `#5C0D21` | cansız dekor: sancak, yaprak, kumaş astarı | **hayır** |
| Kemik | `#DCD6CC` | okunurluk bayrağı: kahramanın açık kumaşı, insan tarafı | hayır |

Kurallar:
1. **[KARAR] Savaş alanında parlak kırmızı kritik tehdide ayrılmıştır.** Sancak, ağaç ve yaprak şaraptır: koyu ve ışımaz. İblis formunda, arayüzde, nadirlikte ve özel efektlerde kırmızı **kontrollü** kullanılabilir: küçük alan, düşük parlaklık ya da tehdit işaretlerinden açıkça farklı bir biçim. Sınama sorusu: bu kırmızı dövüş sırasında bir düşman uyarısıyla karışabilir mi? Karışabiliyorsa kullanılmaz. [OLGU] Bugünkü kodda T3 emisyonu kızıldır (`TempoEmissionDriver.cs:25`); dilimde bu değer değişir, oyunun geri kalanına dilim onayından sonra bakılır.
2. **Mor ve camgöbeği aynı anda aynı işi yapmaz.** Mor "ben vuruyorum", camgöbeği "ben zamanı büküyorum". Kromatik ayrışmada ikisi birlikte görünür; bu yalnız glitch anıdır.
3. **Altın ışımaz.** Altın mühürdür; ışıyan sarı/turuncu yoktur. [OLGU] Elitlerin ortak işaret rengi turuncu (`eliteCueColor`) palet dışıdır (bkz. 6.3).
4. **Ortam moru doygun değildir.** Konseptlerdeki mor sis ve ay ışığı oyunda lavanta-griye iner (doygunluk %25 altı). Doygun mor oynanışa aittir. Aksi hâlde mor yer işaretleri mor zeminde kaybolur.

### 2.2 Değer (açıklık) kuralı: siyah üstüne siyah savaşmaz

Konseptler neredeyse siyahtır; oyun öyle olamaz. Oynanış alanında:

| Katman | Açıklık (yaklaşık) | Not |
|---|---|---|
| Zemin (oynanış) | %12–18 | saf siyah değil; ıslak parlama yalnız vurgu çizgilerinde |
| Duvar, sütun, arka plan | %4–10 | zeminden koyu; derinlik koyuya gider |
| Karakter kabuğu | %5–10 | zeminden koyu ama her zaman kenar ışıklı |
| Kemik kumaş, açık zırh | %55–75 | karakteri zeminden ayıran "bayrak" |
| Işıyan öz | HDR | küçük alan |

Karakter zeminden **değerle değil kenar ışığıyla** ayrılır; bu yüzden karakter shader'ında kenar ışığı (rim) zorunludur ve Neon ayarı 0 iken de çalışır [OLGU: neon ayarı 0'da okunurluk mevcut tasarım kuralıdır].

### 2.3 Işık imzası

Her düşman arketipi tek bir **ışık imzası** taşır: küçük, sabit biçimli, ışıyan bir işaret. Oyun kamerasında karakter 80–190 piksel boyundadır [OLGU: 1080p, IsoStage]; yüz ve zırh ayrıntısı okunmaz, silüet + kumaş bayrağı + ışık imzası okunur. İmzalar bölüm 6'dadır.

Bir düşmanın T0'daki ışıyan alanı silüetinin %3'ünü geçmez. Ekrandaki en parlak mor her zaman oyuncudur.

---

## 3. Karakterler

### 3.1 Anatomi ve oran

- Stilize yarı gerçekçi, anime esintili: yaklaşık **7,2 baş** boy, uzun bacak, dar bel, geniş omuz hattı kumaşla (pelerin, omuzluk) kurulur.
- [OLGU] Kahraman 1,87 m; 1 birim = 1 m; iskelet 52 kemikli, `mixamorig:` adlı ortak insansı iskelet. Bütün insansı düşmanlar aynı iskeleti kullanır.
- **Okunurluk abartısı:** eller %110, silahlar %125–150 genişlik (uzunluk değil), boynuz ve omuz hattı %115. Oyun kamerasında 3 pikselin altında kalan hiçbir ayrıntı modellenmez.
- Yüz: geometriyle değil saç kütlesi ve göz ışığıyla okunur. Ayrıntılı yüz modellemesi bütçe dışıdır.
- Kumaş karakterin ikinci silüetidir: etek uçları, pelerin ve sancak şeritleri **düzlemsel parçalardır** (kırık cam gibi), yumuşak kıvrım değil. Hareket ederken geç kalır; iblis formunda parçalar birbirinden ayrılır.

### 3.2 Kahraman

Kahraman yarı insan yarı iblistir [KARAR]; boynuzları ve yarı mühürlü/yarı kırık tasarımı da onaylıdır [KARAR]. Hedef tasarım `referanslar/karakter/kr-01-kahraman-model-sheet.png` sayfasıdır; **nihai model kullanıcı onayına tabidir.** Yeni model dilimde prototiplenir, mevcut `Hero.fbx` silinmez ve oyunun geri kalanında kullanılmaya devam eder. Bir yanı mühürlü (omuzluk, altın tokalı kayış, kapalı yaka), öbür yanı kırık (yırtık etek, açık ışık dikişi). Kılıcını tuttuğu taraf kırık taraftır.

Sabitler: koyu obsidyen-mor palto, kemik rengi iç etek/atkı (okunurluk bayrağı), soluk altın tokalar, küçük boynuzlar. Konsept 03 ve 05'teki boynuzsuz figür atmosfer referansıdır, karakter tasarımı değildir.

| Durum | Görünüş |
|---|---|
| Karma (seçim öncesi), T0 | boynuzlar küçük ve sönük, palto bütün, ışık yalnız kılıç balçağında ince bir damar |
| İnsan "Kırık Boynuz" | boynuz kökleri kırık ve sargılı; krallık zırh parçası ve mühür tokası; kumaş kemik ağırlıklı; ışık **yalnız bıçakta**, renk camgöbeğine yakın |
| İblis "Kana Teslim" | boynuzlar tam; etek şeritlere ayrılmış ve aralarında boşluk; göğüs ve kolda ışık dikişleri; kumaş koyu, kemik bayrağı yırtık |

Tempo, formun üstüne binen **hareketli** katmandır. [KARAR] T0–T3 farkı güçlüdür: ekran görüntüsünde arayüz kapalıyken bile hangi kademede olunduğu anlaşılmalıdır. Her kademe yalnız daha parlak olmakla kalmaz, yeni bir **davranış** ekler:

| Kademe | Kahraman | Silah | Arena | Işık ve kare |
|---|---|---|---|---|
| T0 · Sessizlik | kapalı, ışık en az | kabuk bütün | bütün; yalnız hafif toz ve sis | soğuk ve sakin, en düşük doygunluk |
| T1 · Uyanış (40) | göz ve boynuz ucu ışır | damar akmaya başlar, iz görünür | altın kakmalar ışığı içeriden taşır | mor kenar ışığı belirir |
| T2 · Çatlama (70) | etek parçaları aralanır, ışık dikişi açılır | parçalar kıpırdar, iz genişler ve ikinci renk alır | kenar taşları yerinden oynar, yapraklar akıntıya kapılır | gölgeler derinleşir, kontrast artar |
| T3 · Kırılma (90) | dikişler açık, kumaş havada, kısa kare izi | öz açıkta, iz kareler hâlinde kopar | zemin çatlakları ışır, kenar parçaları yükselir, gökte yırtık | beyaza yaklaşan mor ve camgöbeği ayrışması |
| **T4 · yalnız Taşkın** | aşağıya bakın | | | |

**T4 · Sessiz Tutulma [KARAR: yalnız Taşkın'a ait, özgün kimlikli; biçimi ÖNERİ].** T3 ışığın taşmasıdır. T4 onun daha parlağı değil, **tersidir**: ışık kesilir. Gök ve arena kenarı neredeyse renksizleşir; kahraman, içinde yıldız alanı olan koyu bir tutulma silüetine döner, çevresini ince ve soluk altın bir **kırık hale** sarar. Hareket kesik karelerle değil, izsiz ve pürüzsüz akar. Ekranda tek parlak şey halenin halkasıdır. Halka T4 süresi bittikçe kapanır, yani süreyi de o anlatır. Altın normalde ışımaz; ışıdığı tek yer burasıdır, böylece T4 başka hiçbir şeyle karışmaz. Düşman uyarıları bu durumda da tam renktedir. [OLGU] T4 durumunu Taşkın perk katmanı yazar (`TempoManager`), görsel yalnız okur. Risk: koyu kahraman kalabalıkta kaybolabilir. Dilimde okunmazsa silüetin dolgusu değil, hale kalınlığı artırılır.

T3'ün savaş alanındaki rengi kızıl değildir; kızıl kritik tehdide ayrılmıştır (2.1).

### 3.3 Başkalaşım [KARAR: fiziksel beden değişimi ve görsel aileler]

Başkalaşım, kırılmanın **neyi açığa çıkardığıdır**. Üç aile, üç farklı cevap:

| Aile | Fikir | Görsel | Silüet etkisi |
|---|---|---|---|
| Kemik Kabuk | kırılan yer kemikle yeniden mühürlenir | kemik rengi plakalar, omuz ve göğüste; ışık yok | kalınlaşır, ağırlaşır |
| Yırtıcı Uzuvlar | kabuk koldan düşer, öz uzar | önkol kabuğu parçalı, altında uzamış ışık uzuv ve pençe | erişim gerçekten artar (hitbox ve soket eşleşir) |
| Gölge Damarları | bedenin bir kısmı yoktur | silüetin parçaları **astral boşluk** olarak çizilir (içinde yıldız alanı) | negatif alan; incelir |
| İlkel İblis (ustalık) | üçü birden, kısa süre | tam boynuz tacı, boşluk gövde, ışık uzuvlar | en büyük silüet |

Teknik yol: aynı iskelet, takılabilir parça ağları ve malzeme değişimi; "astral boşluk" ekran uzayı yıldız dokusuyla çizilen ışıksız bir malzemedir (ucuz). **[KARAR] Mekanik korunur:** baskın aile bedenin dönüşümünü belirler, ikincil dönüşüm **sınırlıdır**. Görsel buna uyar: silüeti baskın aile taşır; ikincil aile en çok bir bölgede ve baskın aileden daha küçük görünür. Histerezis, enerji ve tutuş/IK/hitbox eşleşmesi `Docs/design/combat-v3-tasarim.md` (I26 ve Başkalaşım bölümü) içindedir. Başkalaşım T4'ten bağımsızdır.

---

## 4. Silahlar

### 4.1 Sekiz tür: oran, tutuş, kırılma dili

[OLGU] Türler `WeaponType` enum'ındadır; yay ve darbe gecikmesi `WeaponArchetypeDefaults`'tadır. Hasar prosedürel yaydan gelir; 3D uzunluk hasarı değiştirmez. Bu yüzden silah ölçüsü **okunurluk ve tutarlılık** içindir: görsel erişim mekanik erişime yakın olmalıdır (`attackOffset + range`).

| Tür | Toplam boy (m) | Tutuş | Yay° / gecikme | Silüet fikri | Kırılma deseni |
|---|---|---|---|---|---|
| Kılıç (Sword) | 1,10–1,20 | tek el | 100 / 0,07 | dengeli düz bıçak | eğik fay (shear), 1–3 hat |
| Çift Hançer (DualBlades) | 0,45–0,55 ×2 | çift | 70 / 0,04 | asimetrik iki kıymık | tek eğik hat; iki bıçak birbirinin yarısı |
| Büyük Kılıç (Greatsword) | 1,75–1,90 | iki el | 140 / 0,18 | levha, sütun | uçta paramparça (shatter) + serbest kristaller |
| Mızrak (Spear) | 2,10–2,40 | iki el, aralıklı | 35 / 0,08 | uzun sap, kısa kristal baş | yalnız başta; sap bütün |
| Katana | 1,05–1,15 | tek/iki el | 110 / 0,06 | ince, tek ağızlı, hafif eğri | tek ince hat, çok dar boşluk |
| Tırpan (Scythe) | 1,90–2,10 | iki el, aralıklı | 160 / 0,14 | büyük hilal | hilal boyunca basamaklı (step) |
| Savaş Çekici (WarHammer) | 1,40–1,60 | iki el | 140 / 0,18 | kütle uçta | baş çatlak blok; öz çekirdekte |
| Çift Kılıç (DualSwords) | 0,85–0,95 ×2 | çift | 70 / 0,04 | iki ince kılıç, ayna | karşılıklı ayna hatlar |

İblis Eli (DemonHand) bir silah türü değil form silahıdır [OLGU]; görseli Yırtıcı Uzuvlar ailesiyle aynı dildedir.

Tutuş standardı: silahın kökeni ana elin avuç merkezidir (`Grip`); iki elli silahlar ikinci tutuş noktası (`GripOff`) taşır. Kabza yarıçapı 13–17 mm, tek el kabzası en az 11 cm, iki el en az 30 cm.

### 4.2 Tasarım aileleri ve bireysel silah kimliği

**[KARAR] Silahlar farklı tasarım ailelerinden gelir.** Aşağıdaki altı aile **genişletilebilir örneklerdir**, kapalı bir liste değildir. Aile bir renk teması değil bir **tasarım grameridir**: biçim kuralı, kesit, balçak ve kabza dili, işçilik, malzeme, öz davranışı ve iz karakteri. Yeni aile üretim hattına veri olarak eklenir. Ayrıntılı gramerler [ÖNERİ] `Tools/AssetStudio/specs/weapons/families/` dosyalarındadır.

| Aile | Fikir |
|---|---|
| Astral | Kabuk ve Öz dili: obsidyen, fay hattı, kırık hale |
| Kraliyet | mühürlü, simetrik, ustaca: altın filigran, yıldız arması, bütün ve dövülmüş çelik |
| İblis | asimetrik ve organik: boynuz, kemik, yarık, pençe |
| Boşluk | eksiltilmiş biçim: pencereli ve delikli silüet, içinde yıldız alanı |
| Kadim | yontulmuş taş ve koyu bronz, ağır kütle, aşınmış oyma |
| Paradoks | kendisiyle çelişen biçim: kaymış kopyalar, aynı anda iki durum |

[KARAR] Silahlar renk ve duruşun yanında **silüetleriyle de ayrılabilmelidir**. Aynı türden iki silah dört şeyle ayrılır:
1. **Silüet:** renksiz ve tek ton çizildiğinde bile ayırt edilmelidir.
2. **Malzeme ve işçilik:** aileye özgü yüzey, süs ve yapı.
3. **Hareket kimliği:** aynı mekanik hamlenin farklı "el yazısı" (bkz. 9.3).
4. **İz ve VFX profili [KARAR]:** silah türüne, gerekiyorsa tek bir silaha özgü. Çözüm sırası: silah → tür → varsayılan.

Prototip dört silah:

| Silah | Tür | Nadirlik | Fikir | Hareket kimliği |
|---|---|---|---|---|
| Fay Hattı | Kılıç | Destansı | üç eğik fayla kaymış zarif düello bıçağı, kırık hale balçak, mor öz | tek çizgi: geç ve sert patlama, darbeden sonra ani duruş |
| Kırık Akor | Kılıç | Nadir | geniş tek ağızlı pala, basamaklı kayma, sırtta dikenler, yıldız balçak, camgöbeği öz | ağır sarkaç: geniş dolanan yay, taşan follow-through |
| Dikilitaş | Büyük Kılıç | Efsanevi | kırık sütundan levha, ucu paramparça, havada kristaller, pençe balçak | kütle önce gelir: bıçak geç kalır ve düşer |
| İkiz Kıymık | Çift Hançer | Destansı | aynı kristalden kopmuş iki kıymık | makas: iki bıçak hep karşıt yönde |

[KARAR] Bu prototip adları geçici olarak korunur.

### 4.3 Beş nadirlik

[OLGU] Adlar ve katmanlar: Normal (Çelik), Nadir (Akort), Destansı (Ses), Efsanevi (Yemin), Mitik (Açlık).

**[KARAR] Nadirlik yalnızca kırılma miktarıyla anlatılmaz.** Altı kanalın bileşimidir: **işçilik, özgün silüet, malzeme, animasyon, VFX** ve aileye uyuyorsa kırılma. Bir silah bütün kanalları aynı anda yükseltmek zorunda değildir. Kanalların hangisini kullanacağını ailesi ve kendi fikri belirler.

| Nadirlik | Beklenen fark [ÖNERİ] |
|---|---|
| Normal | türünün temiz ve sade hâli; ortak hamleler, ortak iz |
| Nadir | bir belirgin işçilik ya da malzeme öğesi; türünden ayrılan bir silüet ayrıntısı |
| Destansı | kendi silüeti ve ikincil malzemesi; en az bir bireysel hamle ya da iz |
| Efsanevi | uzaktan tanınan silüet, karmaşık yapı; bireysel hamle seti ve iz profili |
| Mitik | türün tanımını zorlayan tek bir fikir; silüet, hareket ve VFX bu fikre bağlıdır |

**[KARAR] Mühürlü ve hiç parçalanmamış Mitik silahlar mümkündür.** Örneğin gücünü kusursuz bütünlüğünden ve işçiliğinden alan bir kraliyet kılıcı.

Arayüzde nadirlik çerçeve biçimiyle birlikte kontrollü renkle de anlatılabilir. Kırmızı 2.1'deki sınamadan geçmelidir.

### 4.4 Oyun kamerasında silah: prototipin öğrettiği [OLGU + ÖNERİ]

[OLGU, 2026-11-30, izole Unity kopyasında Play Mode] Oyun kamerasında kahraman 104–148 piksel boyundadır; bir kılıç yaklaşık 90 piksel uzun ama yalnız **4–8 piksel geniştir**, çift hançer birkaç pikseldir. Yatay kesişte bıçağın yüzü yukarı bakar ve kamera onu eğik görür. Bu ölçekte fay hattı, balçak ve faset okunmaz; okunan üç şey kalır: **öz rengi** (mor ya da camgöbeği çizgi), **silahın boyu** ve **duruş**.

Bundan çıkan kurallar:
1. Her silahın uzaktan okunan bir **imzası** vardır. Astral ailede bu, bıçak boyunca uzanan ışık damarıdır. Öbür ailelerde parlak bir kenar, belirgin bir boşluk ya da büyük bir biçim olabilir.
2. [KARAR, 0.2'deki kuralın yerine] Aynı türden iki silah bu ölçekte **silüet + renk + duruş + iz** ile ayrılır. Silüetin okunabilmesi için bıçak ve balçak genişliği %125–150 abartılır.
3. Savuruşu taşıyan şey modelin kendisi değil **izidir**. Her silahın iz profili (renk, genişlik, kırılma deseni) silah tarifinin parçası olmalıdır. Profiller `tb.vfx/1` tarifleridir.
4. Koyu kabuk koyu zeminde kaybolur. Obsidyen yuvasında kenar ışığı güçlü tutulur; yine de kabuğun okunması Bloom'a ve zemin değerine bağlıdır.
5. Öz parlaklığı, post-processing çizilmediği sürece en parlak kanal 1 dolayında tutulur; aksi hâlde renk beyaza kırpılır ve mor ile camgöbeği ayrımı kaybolur.

---

## 5. Malzeme ve yüzey standartları

**[KARAR] Dokusuz malzeme zorunluluğu kaldırıldı.** Gerektiğinde PBR dokular, normal map, yüzey ayrıntısı ve nitelikli malzeme kullanılır. Kanal düzeni ve dosya adları `Docs/AssetStudio/V2_SOZLESMESI.md` bölüm 3'tedir. Ölçüt, ayrıntının oyun kamerasında işe yaramasıdır: zemin, duvar ve kumaşta doku belirleyicidir; 3 pikselin altında kalan ayrıntı performans harcar.

Silahların temel yüzeyleri aşağıdadır. Yeni aileler yeni yüzeyler ekleyebilir.

| Yuva | Görünüm | Taban renk | Metalik | Pürüzsüzlük | Not |
|---|---|---|---|---|---|
| `AF_Obsidian` | volkanik cam, yontulmuş yüzeyler | `#06050A`–`#0E0C16` | 0,5 | 0,85 | fresnel kenar ışığı zorunlu; düz yüzey, sert kenar |
| `AF_DarkMetal` | dövme koyu çelik | `#14141A` | 0,95 | 0,65 | balçak, toka, zırh |
| `AF_Core` | öz: ışık | öz rengi | 0 | 0,7 | HDR ışıma; yalnız yarık ve damarlarda |
| `AF_Crystal` | yarı ışıyan kristal | öz rengi koyu | 0,1 | 0,9 | ışıma özün %45'i |
| `AF_Trim` | soluk altın, pirinç | `#B8963E` | 1,0 | 0,7 | ışımaz |
| `AF_Wrap` | sargı deri, kumaş | `#1C1217` | 0 | 0,15 | mat |

Kumaş (karakter): `AF_Cloth_Dark` (obsidyen mor), `AF_Cloth_Bone` (kemik), `AF_Cloth_Wine` (şarap); hepsi mat, kenarı yırtık geometriyle.

Yüzey kuralları:
- **Obsidyen yontulur, yuvarlanmaz.** Sert kenar, düz yüzey, büyük faset. Faset rastgele değil, kırılma yönünü izler. "Ucuz low-poly" ile fark şudur: fasetler az ama kasıtlıdır, her kenarda kenar ışığı ve yarıkta öz vardır.
- Yüzey asildir ama steril değildir: kenar aşınması, taş damarı, kumaş dokuması ve su izi kullanılabilir. Amaçsız gürültü ve kir kullanılmaz.
- Islak zemin: ıslaklık maskesi ve bütçeli bir yansıma yöntemi (bkz. 12.3).

---

## 6. Düşmanlar

### 6.1 Fraksiyon dili [KARAR]

[KARAR, 2026-11-26] İki fraksiyon bir bakışta ayrılmalıdır. Eski kural "insan = neon yok" idi; Astral Fracture tek bir dünyadır. Ayrım Bütünlük Ekseni'yle kurulur:

| | İnsan Krallığı — "Mühürlü Düzen" | İblis Diyarı — "Açık Yara" |
|---|---|---|
| Silüet | simetrik, dik, kapalı | asimetrik, eğik, açık |
| Malzeme | koyu çelik + kemik kumaş + şarap sancak + altın mühür | obsidyen + kemik + açık öz |
| Işık | bir kabın içinde: fener, mühür, tam hale | yarıktan sızan, kabsız |
| Motif | tam halka, dört köşeli yıldız | yarım halka, boynuz, kıymık |
| Ölüm | mühür söner, zırh yere yığılır | parçalara ayrılıp boşluğa çekilir |

### 6.2 Arketipler

[OLGU] 13 normal düşman, 12 model; hepsi ortak insansı iskelette. Aşağıdaki silüet ve imza sütunları önerilerdir.

| Düşman (kod → model) | Taraf | Rol | Boyut | Silüet fikri | Işık imzası |
|---|---|---|---|---|---|
| Melee → Footman | İnsan | temel asker | 1,0× | yuvarlak kalkan + balta, kısa pelerin | kalkan göbeğinde tek nokta |
| Duelist → Duelist | İnsan | sahte hamle, Parry | 1,05× | ince, uzun, tek kılıç, yan duruş | kılıç boyunca ince dikey çizgi |
| Deadeye → Marksman | İnsan | nişanlı atış | 1,0× | geniş arbalet yatay çizgisi | nişan çizgisi (ince, uzun) |
| Trapper → Trapper | İnsan | tuzak, alan | 1,0× | kambur, zincir ve ağ sarkar | kemerde üç küçük nokta |
| Warden → Paladin | İnsan | yönlü kalkan | 1,2× | kule kalkanı dikdörtgeni | kalkanda tam halka |
| WardenLinker → Inquisitor | İnsan | bağ, çağırma | 1,1× | uzun cüppe, buhurdan | sallanan fener |
| Berserker "Vahşi" | İnsan | momentum | 1,25× | geniş omuz, çıplak kol, büyük balta | göğüste kırık mühür |
| Caster → Warlock | İblis | mermi, alan | 1,0× | cüppe, havada küre | küre |
| Kamikaze → Imp | İblis | fitil | 0,7× | küçük, şiş gövde | atan çekirdek |
| Assassin → Shade | İblis | gizli atılma | 0,95× | ince, yarı boşluk | iki göz, başka hiçbir şey |
| Dasher → Skirmisher | İblis | sıyrılma | 1,0× | boynuzlu, öne eğik | arkasında kısa kare izi |
| Resonator → Chanter | İblis | destek | 1,05× | açık kollar, yüksek yaka | yayılan halka (yarım) |
| Colossus "Dev" | İblis | bölgesel zırh | 1,9× | uzuvlar gövdeden büyük | eklemlerde yarıklar |

[OLGU] Berserker ve Colossus kendi modeline sahip değildir (varyanttır); Demon Soldier hiç yapılmamıştır.

### 6.3 Elitler [KARAR: kırık hale]

Elit, başının üstünde **kırık bir hale** taşır: dönen, tamamlanmamış bir halka. Renk değil biçim olduğu için renk körlüğünde ve kalabalıkta okunur; turuncu işaret rengi kaldırılır. Halenin açıklık yönü elitin mekaniğine göre değişebilir. Ek olarak silüet %10 büyür ve ışık imzası iki katına çıkar.

### 6.4 Bosslar [KARAR: her bossun özgün geometrik motifi; tablo ayrıntısı ÖNERİ]

Kural: **her boss bir mimari parçadır.** Boss arenanın bir öğesi gibi durur ve tek bir geometrik motifin sahibidir. [OLGU] Bugün altı boss da aynı modeli kullanıyor.

| Boss | Motif | Görsel fikir | Faz 2 |
|---|---|---|---|
| Büyük Şeytan | kırık zincir | kaba, kütlesel, çatlak gövde; form seçimi dövüşü | çatlaklar açılır, öz taşar |
| Yankı | kaymış kareler | Büyük Şeytan'ın art arda kopyalarından oluşan beden | kopyalar ayrı ayrı saldırır |
| Demon King | boynuz tacı = tam halka | asil, uzun; pelerini astral boşluk malzemesi | iblis formu: taç kırılır |
| Heroine | bütün mühür | oyundaki en "mühürlü" varlık: gümüş-kemik zırh, altın mühür, kutsal kılıç | mühür çatlar, altından mor sızar |
| Reddedilen Yarı (İblis / İnsan) | ayna | kahramanın öbür formu, ters çevrilmiş | donmuş parçalar harekete geçer |

Konsept 07 belirli bir bossun tasarımı değildir [KARAR]; ondan alınan şey ölçek ilişkisidir: boss kadrajın üçte birini kaplar, oyuncu küçük ve parlak kalır.

---

## 7. Çevre: mimari ve modüler kit

### 7.1 Mimari dil

- **Anıtsal ve dikey.** Sivri kemer, payanda, kule; her şey oyuncudan büyüktür.
- **Parçalanmış ama asil.** Kırık parçalar yere düşmez, havada asılı kalır; yıkıntı değil, durmuş bir an.
- **Halkalar.** Gökyüzünde dev kırık halkalar, zeminde altın çemberler.
- **[KARAR] Organik öğeler ve geleneksel fantastik motifler serbesttir** (ağaç, sarmaşık, heykel, rün, zincir, alev vb.); ölçüt Astral Fracture ile uyumdur. Şarap yapraklı ağaçlar ve dökülmüş yapraklar kadrajın kenarını zenginleştirir. Oynanış alanında engel sanılacak hacimli öğe bulunmaz.

### 7.2 Oynanış alanı kuralları

[OLGU] Odalar 50×25 ve 55×30 birim; 2 m karo; kamera zemine yaklaşık 30° bakar; kameraya bakan kenar alçak korkuluktur.

1. Kameraya bakan kenarda yüksek geometri yoktur.
2. Zemin değeri %12–18; zemin çatlakları varsayılan olarak **ışımaz**. Zemindeki ışık yalnız üç şeydir: Tempo (kakmalar), Nabız (halkalar) ve düşman yer işaretleri.
3. Ayrıntı yoğunluğu kenarlara gider; merkez sakindir.
4. Oynanış alanının sınırı her zaman okunur: korkuluk, basamak ya da boşluk.

### 7.3 Modüler kit (2 m ızgara)

| Aile | Parçalar | Üçgen | Not |
|---|---|---|---|
| Zemin | düz, kakmalı, çatlak, kenar, köşe, basamak | 50–300 | kakma ayrı malzeme yuvası |
| Duvar | düz, kemerli, pencereli, kırık üst | 300–1.500 | 4 m ve 8 m yükseklik |
| Sütun | taban, gövde, başlık, kırık gövde | 200–800 | havada asılı parça seti |
| Korkuluk | düz, köşe, kırık | 100–400 | kamera kenarı |
| Işık kabı | mangal, fener, kristal kaide | 150–500 | insan tarafı kapalı, iblis tarafı açık |
| Anıt | heykel, dev kristal, sunak | 1.000–3.000 | oda başına en çok bir |
| Asılı | sancak, zincir, havada taş kümesi | 100–600 | sancak şarap + altın yıldız |
| Gök | uzak kule silüetleri, kırık halka | kart/düşük | oynanış dışı |

Fraksiyon varyantı aynı parçanın iki hâlidir: bütün (insan) ve kırık (iblis). Üretim tarafında bu tek bir `fracture` parametresidir.

### 7.4 Hub

[KARAR] Yedi yapı: Demirci, Nabız Odası, Cephanelik, Eğitim Alanı, Arşiv, Dükkân, Sefer Kapısı. [OLGU] Sahnede bugün üçü ve iki portal var.

Hub, konsept 04'teki gibi dairesel bir avludur: merkezde dev kristal ve çevresinde dönen kırık halka (Sefer Kapısı), çevrede yapılar. Hub yaşar: açılan her yapı bir ışık kabı yakar. Form seçimi Hub'ın eksendeki yerini kaydırır: İnsan rotasında halkalar tamamlanmaya, İblis rotasında parçalar yükselmeye başlar.

---

## 8. Işık, kamera, kompozisyon

- **Ana ışık:** soğuk ay ışığı, üst-sol, düşük doygunluk. **Kenar ışığı:** arkadan mor. **Karşı kenar:** çok zayıf camgöbeği. Oyuncunun kendi nokta ışığı Tempo ile güçlenir.
- Konseptlerdeki hacimsel sis ve ışık huzmeleri oyunda **katmanlı düz kartlarla** verilir; gerçek hacimsel ışık yoktur.
- [OLGU] Kamera bugün perspektif, FOV 24, zemine etkin bakış ~30° (`IsoStage.extraPitch = 5`). **[KARAR] Kamera açısı kesinleşmedi.** 30°, 35°, 40° ve 45° (`extraPitch` 5, 0, −5, −10) aynı sahnede ve aynı dövüşte karşılaştırılır. Değerlendirilecek şeyler: uyarı okunurluğu, karakter silüeti, arkadaki düşmanların görünürlüğü, mimarinin görünen payı ve nişan alma. Varlıklar dört açıda da çalışmalıdır.
- Kompozisyon: oyuncu ekranın en parlak mor noktasıdır; kadrajın alt kenarı koyu ve boş bırakılır (HUD ve okunurluk); boss karşılaşmasında boss üst üçte bire, oyuncu alt üçte bire düşer.

---

## 9. Animasyon ve dövüş koreografisi

### 9.1 İlkeler

1. **Mekanik saat yetkilidir.** [OLGU] Zamanlama `ActionTimeline`'dadır; klip yalnız darbe anına hizalanır ve hızı 0,75–8 arasında sıkıştırılır. Bu yüzden klipler mekanik süreye yakın yazılır (hız çarpanı 0,85–1,25 hedef).
2. **Önce bıçak.** Hamle, bıçağın uzaydaki yoluyla tanımlanır; gövde ondan çözülür. Darbe karesi ve yay açısı tanım gereği doğrudur.
3. **Okunur kurulum.** Kurulum pozu silüette görünür olmalıdır: silah gövdenin dışına çıkar. Oyuncu saldırısında kısa, düşman saldırısında uyarı süresi kadar uzun.
4. **Kare gibi dur.** Astral Fracture'ın hareket imzası yumuşak geçiş değil, **kesik**tir: darbe anında poz bir-iki kare kilitlenir (hitstop [OLGU: yalnız `ImpactDirector`]), sonra devam eder. Glitch estetiğinin animasyondaki karşılığı budur.
5. **İkincil hareket kumaşla.** Gövde kesik durur, kumaş ve kabuk parçaları geç kalarak akar.

### 9.2 Silah türü duruşları

| Tür | Bekleme duruşu | Ağırlık | Karakter |
|---|---|---|---|
| Kılıç | yan duruş, bıçak önde orta | ortada | dengeli, kesin |
| Çift Hançer | alçak, öne yüklü, kollar açık | ön ayak | hızlı, makas |
| Büyük Kılıç | bıçak omuzda ya da yerde | arka ayak | geç, ağır, kütle önde |
| Mızrak | yan, uç ileri | ortada | doğrusal, saplama |
| Katana | bıçak geride, kında | arka ayak | çekiş ve tek çizgi |
| Tırpan | sap çapraz | geniş duruş | dairesel, dolanan |
| Savaş Çekici | baş yerde | arka ayak | kaldır ve düşür |
| Çift Kılıç | iki bıçak çapraz | ortada | akış, dönüş |

### 9.3 Üç katman

| Katman | İçerik | Bugün |
|---|---|---|
| Ortak | bekleme, koşu, Dash, vurulma, ölüm, Parry duruşu | [OLGU] 11 Mixamo klibi |
| Silah türü | o türün temel hamleleri | [OLGU] yalnız varsayılan set; türler aynı üç klibi paylaşıyor |
| Bireysel silah | aynı hamlenin o silaha özgü el yazısı | [OLGU] kanca var (`attackId`), kahraman için kullanılmıyordu |

Bireysel kimlik beş değişkenle yazılır: kurulumun genişliği, patlamanın sertliği, yayın düzlüğü, darbe sonrası taşma, duruşun sertliği. Fay Hattı ve Kırık Akor aynı hamleyi (sağdan sola kesiş, aynı süreler) bu değişkenlerin iki ucunda oynar.

### 9.4 Mekaniklerin hareket dili

| Mekanik | Hareket |
|---|---|
| Parry | bıçak gelen saldırının çizgisine dik girer; temas anında bir kare kilit; başarıda gövde geri değil **ileri** basar |
| Perfect Parry | aynı, artı zaman durması; kabuk parçaları yerine oturur |
| Clash | iki bıçak kilitlenir, gövdeler yüklenir; kazanan devam eder, kaybeden savrulur [OLGU: `ClashChoreography`] |
| Dash | kurulum yok; gövde bir karede yer değiştirir, kumaş arkada kalır |
| Kanlı Kabul | savunma değil kabul: gövde darbeye **doğru** eğilir, kol açılır |
| Vurgu | kombonun vurgulu adımı: daha uzun kurulum, tek sert çizgi |

---

## 10. VFX: mekanik başına görsel sözleşme

Glitch kuralı [KARAR]: **güçlü glitch bir olaydır.** Her güçlü bozulmanın bir nedeni ve aşağıdaki üç boydan biri vardır. **Sürekli çalışan hafif astral çevre efektleri serbesttir** (toz, sis, yavaş dönen halkalar, kristalde nefes alan ışık, uzakta hafif kırılma). Bunlar kareyi bozmaz, oynanış işaretlerinin önüne geçmez ve düşman uyarısı sanılmaz.

| Boy | Ne zaman | Kapsam | Süre |
|---|---|---|---|
| Mikro | vuruş, adım | yalnız silah ve hedef | 2–3 kare |
| Orta | Parry, Clash, Dash, elit ölümü | yerel ekran bölgesi (~%15) | 4–6 kare |
| Büyük | Tempo kademesi, boss fazı, Başkalaşım, Perfect Parry | tam kare | 6–10 kare |

[OLGU] `TempoNeonDirector` belirli yoğunluğun üstünde rastgele glitch sıçraması üretiyor. Olay temelli davranış önce dilimde uygulanır; oyunun geri kalanına dilim onayından sonra bakılır.

| Mekanik | Biçim | Renk | Glitch | Not |
|---|---|---|---|---|
| Normal vuruş | bıçak yolunu izleyen ince yay; darbe noktasında kısa kıymık saçılması | mor | mikro | yay, mekanik yayla aynı açıda |
| Vurgu | tek kalın çizgi, ekranı kesen | beyaz-mor | mikro + 1 kare ters renk | ritim vurgusu |
| Parry | temas noktasında kapanan **mühür halkası** | camgöbeği çizgi, altın kıvılcım | orta | halka dışarıdan içeri kapanır |
| Perfect Parry | halka tam kapanır, zaman durur, silah parçaları yerine oturur | beyaz-camgöbeği | büyük | `_Fracture` anlık 0 |
| Clash | iki rengin çarpıştığı dikey kırık çizgi, iki yana kromatik ayrışma | mor ↔ düşman rengi | orta | `_Fracture` anlık 1 |
| Dash | çıkış noktasında kalan kare izi (karakterin 2–3 donmuş kopyası) | camgöbeği | orta | iz geometri değil, kopya |
| Kanlı Kabul | içe çöken koyu halka, ardından dışa patlayan öz | şarap → mor | orta | altın yok |
| Nabız | zemindeki altın çemberlerden yayılan halka | altın → mor | yok | arenanın kendisi konuşur |
| Tempo kademesi | silah kabuğu bir basamak açılır; arena kenarı tepki verir | mor | büyük | yukarı ve aşağı farklı |
| Savulamaz tehdit | yer işareti + silahta ışıma | **kızıl** | yok | savaş alanında parlak kızılın yeri |
| Gerçeklik yırtığı | kadrajda ışıksız, içinde yıldız alanı olan kırık biçim | boşluk | — | boss fazı, T3 arena kenarı |

Ekran kaplama sınırı: normal dövüşte efektler ekranın %25'ini, kalabalık odada %15'ini geçmez; düşman yer işaretlerinin üstüne efekt çizilmez.

---

## 11. Arayüz ile bütünlük

[KARAR] Mevcut Claude Design UI/HUD korunur: stil panosu, kılıç Tempo sayacı, sekiz ekran, ikon seti, Kırık Mühür ağacı, Chakra Petch + Inter.

[GÜNCELLEME 2026-12-14 · UI-K01, UI-K03, UI-K13] Yukarıdaki karar ve bu bölümdeki "arayüzün yeniden tasarımı önerilmez" cümlesi UI için aşıldı: arayüz 3.7 konseptleriyle yeniden kurulur ([UI kararları](../../design/ui-uretim-kararlari-2026-12-14.md)). Tipografi: başlıkta gotik karakterli serif (adaylar Cinzel ve Grenze Gotisch, kesin seçim UI-02 galerisinin görsel kabulünde), gövdede Inter; Chakra Petch mevcut ekranlarda UI-03 geçişine kadar kalır ([font lisansları](../../design/ui-font-lisanslari.md)). Kılıç Tempo sayacının fikri, mekaniği, mavi dolumu, kademe noktaları ve form kimliği korunur; görselleri nihai değildir (Astra P19 adayları, [varlık sözleşmesi](../../design/ui-asset-sozlesmesi.md)). Can, sayaçtan ayrı kalp göstergesidir.

3D sanatın arayüze borcu:
- HUD düşman uyarılarını örtmez; 3D sahne HUD'un arkasında sol üst bölgeyi sakin bırakır.
- Sayacın biçimi (kılıç, boynuz, kanat) dünyadaki kahramanla aynı okunmalıdır; sayaç kahramanın özetidir.
- Arayüzdeki glitch başlık ve çizgisel ikon dili, dünyadaki olay temelli glitch ile aynı ailedendir; eski yöndeki "karalama/grafiti" dili Astral Fracture'da yoktur. Arayüzün yeniden tasarımı önerilmez; yalnız üç nokta uyum ister: nadirlik renkleri (4.3), İblis ağacının kızılı (kontrollü kırmızı olarak kalabilir) ve elit turuncusu (yerini kırık hale alır).

---

## 12. Teknik standartlar

### 12.1 Model [HEDEF]

**[KARAR · CH-R07] Karakter başına sabit üçgen alt veya üst sınırı yoktur.** Kahraman, NPC, düşman, elit ve boss için siluet, yüz ve hareket kalitesini gözet. Yüksek ayrıntılı kaynağı koru, gereksiz geometri ekleme. Üçgenleri ve gerçek oyun kamerasında kare süresini raporla. LOD ve sadeleştirme kararını hedef donanım ve sahne ölçümüyle gerekçelendir. Kapsamlı optimizasyon ayrı bir üretim aşamasıdır. Manifest tutarlılığı, topoloji, UV, malzeme, rig, deformasyon ve performans kontrolleri sürer.

| Varlık | Üçgen | Malzeme | Kemik | Doku |
|---|---|---|---|---|
| Kahraman ve NPC | Ölçülür | ≤ 4 | 52 ortak + kumaş kemikleri | 2048² atlas |
| Sıradan düşman | Ölçülür | ≤ 4 | 52 ortak + kumaş kemikleri | 1024²–2048² |
| Elit | Ölçülür | ≤ 3 | ≤ 52 | — |
| Boss | Ölçülür | ≤ 4 | serbest | 1024² |
| Silah parçası | ≤ 8 bin | ≤ 6 yuva | 0 | 1024² atlas |
| Çevre modülü | 300–6.000 | ortak | 0 | ortak trim sheet ve döşenebilir yüzeyler |

[OLGU] Önceki ölçümler — kahraman 44,3 bin üçgen, 23 ağ, 18 malzeme; düşmanlar 36,8–83,5 bin. 18 düşmanlı odada yaklaşık 900 bin skinned üçgen. Mevcut modellerin yeniden üretilmesi dilim onayından sonra ele alınır. Dilimin yeni modelleri: kahraman 51.689 üçgen (aynı anda yaklaşık 39–41 bin), düşmanlar 15–21 bin. Dilimde 14 düşmanlı sabit sahne yaklaşık 49 ms sürüyor (RTX 4060 Laptop, 1080p development build; kesin hedef ölçümü değil).

Standartlar: 1 birim = 1 m; karakter kökeni ayak tabanı ortası; silah kökeni `Grip`; adlandırılmış çerçeveler zorunlu; çerçeveler eksen adıyla değil fiziksel noktalarla tanımlanır (`Docs/AssetStudio/SOZLESMELER.md`).

### 12.2 Rig ve animasyon

- İnsansılar ortak 52 kemikli iskeleti paylaşır; Unity'de Humanoid. Yeni klipler `Hero.fbx` avatarını kopyalar.
- İnsansı olmayan düşmanlar (ileride) kemik yerine rijit parça hiyerarşisiyle kurulur; otomatik rig araçları bu iş için bugün güvenilir değildir.
- Klipler 30 fps, kök hareketsiz; ayak kayması 1 cm altı, tutuş hatası 2 cm altı.
- Ad kuralı: `Hero_[Tür_]Hareket[N][_silahAnahtarı]`.

### 12.3 Render ve shader (URP 17.6)

[OLGU] Forward; iki renderer; renderer feature yok; Depth ve Opaque dokuları kapalı; 106 malzemenin tamamı URP Lit ve dokusuz; beş özel shader.

| İhtiyaç | Yol | Durum |
|---|---|---|
| Silah kırılması | `TempoBlade/AstralWeapon`: köşe ötelemesi + öz ışıması + kenar ışığı + olay anı glitch | yazıldı; Unity 6000.6.5f1 / URP 17.6'da derlendi ve Play Mode'da Tempo kademesiyle sürüldü (izole kopya) |
| Karakter yüzeyi | `TempoBlade/AstralSurface` | dilimde yazıldı |
| Işıma parlaması | Bloom | [OLGU] varsayılan görüntü kipinde post-processing **çizilmiyor**: `UniversalRenderer3D.asset` içinde `postProcessData` boş (izole düzeltme aşağıda) |
| Islak zemin | gerçek yansıma yok; zeminde ışık izi şeritleri + isteğe bağlı yalnız karakter katmanı düzlemsel yansıma | dilimde yarı çözünürlüklü düzlemsel yansıma ve ışık izleri var |
| Kristal | `TempoBlade/AstralCrystal` + Bloom | dilimde yazıldı |
| Ekran glitch'i | Render Graph renderer feature, olay anında | dilimde yazıldı; uyarı alanları maskeli |
| Gerçeklik yırtığı / astral boşluk | `AstralRift`, `AstralVoid` | dilimde yazıldı |

**[KARAR] Post-processing, Bloom, tonemapping ve ışıklandırma iyileştirmeleri onaylıdır; önce izole ortamda denenir.** Dilim kendi pipeline ve renderer asset'ini kullanır. Ortak URP asset'leri ve ProjectSettings değişmez, dilim onaylanırsa oyuna geçiş ayrı bir iş olur.

Yeni dilim shader'ı: `Resources/Shaders` altına, SRP Batcher uyumlu. Dilim onaylanana kadar `TempoBuild.ShaderKeeps` değişmez; varyant koruması dilimin kendi build adımındadır.

### 12.4 Sahne bütçesi [HEDEF]

Sahne ≤ 600 bin üçgen, ≤ 25 skinned renderer, ≤ ~400 batch, ≤ 8 nokta ışık, gerçek zamanlı gölge yalnız oyuncu ve bossta.

---

## 13. Konseptten motora: ne gelir, ne gelmez

| Konseptte | Oyunda | Neden |
|---|---|---|
| hacimsel sis, ışık huzmeleri | katmanlı kartlar | maliyet |
| her yüzeyde ıslak yansıma | zeminde bütçeli yansıma ve ıslaklık maskesi | SSR deneysel, Forward |
| yoğun yüzey ayrıntısı, oyma | normal map ve trim sheet; büyük biçim önce | karakter 130 px |
| neredeyse siyah sahne | zemin %12–18 | okunurluk |
| doygun mor ortam | lavanta-gri ortam, doygun mor oynanışa | yer işaretleri |
| yukarıdan sinematik kamera | 30–45° arası adaylar, karar açık | dövüş okunurluğu oynanarak ölçülmeli |
| kalabalık T3 sahnesindeki ışık yoğunluğu | efekt kaplama sınırı %15 | kalabalıkta okunurluk |

---

## 14. Üretim: Asset Studio ile ilişki

Bu belgedeki standartların çoğu üretim araçlarında alan ya da denetim olarak vardır (`Tools/AssetStudio/`, `Docs/AssetStudio/SOZLESMELER.md`):

- Kabuk ve Öz → silah tarifindeki `fracture`, `coreBlade`, `vein` alanları ve `_Fracture` shader parametresi.
- Nadirlik tablosu → fay hattı sayısı, `split`, `orbiters`.
- Bireysel silah kimliği → `identity`, `animationKey`, hamle tarifindeki `style`.
- Bütçeler ve oranlar → Quality Inspector denetimleri.

Üretim yöntemleri (parametrik, AI destekli, hibrit, harici) ve lisans/maliyet kararları `Docs/AssetStudio/research/08-uretim-teknolojileri-v2.md` içindedir. Yöntem değişse de ölçüt bu belgedir.

---

## 15. Referans görseller

Ana referanslar: `01_concept_obsidian.png`, `02_concept_astral_architecture.png`, `03_concept_fractured_reality.png` (ana sanat), `04_hub.png`, `05_normal_combat.png`, `06_t3_crowd_combat.png`, `07_boss_encounter.png`, `08_existing_ui_overview.png`.

Üretilen ek referanslar: 34 görsel, yedi kategori (karakter 5, silah 10, düşman 5, materyal 2, mimari 5, animasyon 4, VFX 3). Kayıtlar: `referanslar/KATALOG.md` (amaç, prompt, model, maliyet, ilişkili standart), `referanslar/INCELEME.md` (hangi görsele bakıldı, sapmalar) ve `referanslar/ledger.json` (bütçe defteri; gerçek harcama 1,6484 USD).

Prototipin gerçek Unity görüntüleri: `Docs/AssetStudio/onizleme/unity/`; doğrulama raporu `Docs/AssetStudio/raporlar/unity-dogrulama.md`.

---

## 16. Kaçınılacaklar

- Rastgele neon şerit; yüzeye boyanmış ışık.
- Nedensiz güçlü ekran glitch'i (hafif çevre efektleri serbesttir).
- Savaş alanında düşman uyarısıyla karışabilecek parlak kırmızı.
- Yuvarlatılmış, şişkin, "oyuncak" biçimler; amaçsız gürültü.
- Astral Fracture'a uyarlanmadan olduğu gibi alınmış hazır fantastik motifler. Motifin kendisi yasak değildir.
- Mekanik görünen, ağırlıksız ya da anatomik olarak bozuk hareket.
- Değeri zemine eşit, kenar ışıksız karakter.
- Mekanik yayla uyuşmayan savuruş efekti.

---

## 17. Karar kaydı ve açık konular

### 17.1 Kullanıcı kararları (2026-11-30, Art Bible 0.2 değerlendirmesi)

| # | Karar | Bölüm |
|---|---|---|
| 1 | Bütünlük Ekseni ve Kabuk/Öz onaylı, bütün varlıklar için zorunlu değil | 1 |
| 2 | Mühürlü Düzen (İnsan Krallığı) ve Açık Yara (İblis Diyarı) onaylı | 6.1 |
| 3 | Savaş alanında parlak kırmızı kritik tehdide ayrılır; İblis formu, arayüz, nadirlik ve özel efektlerde kontrollü kullanılabilir | 2.1 |
| 4 | Boynuzlar ve yarı mühürlü/yarı kırık kahraman onaylı; hedef kr-01, nihai model kullanıcı onayına tabi | 3.2 |
| 5 | Başkalaşım görsel aileleri onaylı; baskın ve sınırlı ikincil dönüşüm mekaniği korunur | 3.3 |
| 6 | Nadirlik yalnız kırılma değildir; mühürlü ve parçalanmamış Mitik mümkün | 4.3 |
| 7 | Prototip silah adları geçici olarak korunur | 4.2 |
| 8 | Kamera açısı kesinleşmedi; 30/35/40/45° karşılaştırılır | 8 |
| 9 | Güçlü glitch olay temelli; sürekli hafif astral çevre efektleri serbest | 10 |
| 10 | Karakter üçgen sayısı ölçülür, sabit kabul sınırı yoktur | 12 |
| 11 | Post-processing, Bloom, tonemapping ve ışık iyileştirmeleri onaylı; önce izole ortamda | 12.3 |
| 12 | Elitlerde kırık hale, bosslarda özgün geometrik motif | 6.3, 6.4 |
| 13 | Eski sanat belgeleri güncellenir; Astral Fracture tek güncel sanat kaynağıdır | 15 |
| 14 | Silah türüne ve tek bir silaha özgü iz/VFX profilleri desteklenir | 4.2, 10 |
| 15 | Kahramanın yeni modele geçişi prototiplenir; mevcut model silinmez | 3.2 |
| 16 | Dokusuz malzeme zorunluluğu kaldırıldı | 5 |
| 17 | Organik öğe ve geleneksel fantastik motif yasakları kaldırıldı | 7.1, 16 |
| 18 | Silahlar silüetleriyle de ayrılabilmeli; genişletilebilir tasarım aileleri | 4.2 |
| 19 | T0–T3 dönüşümü güçlenir; T4 yalnız Taşkın'a ait, özgün kimlikli | 3.2 |
| 20 | Sanat rehberi Combat V3 mekaniklerini değiştiremez | giriş |

**Dilim kararları (2026-12-01, kullanıcı: "Hepsine evet").** Altı öneriyi kabul etti. Bu, bütün dilimin onayı, commit, ana projeye ekleme, GPU skinning ya da dönüşüm izni değildir.

| # | Karar |
|---|---|
| 21 | Yeni kahraman modeli dilimin temelidir (oyunun geri kalanına geçiş onayı değildir) |
| 22 | Muhafız'ın kısa pelerini kalır; yakın planda görünen köşeli yüzeyler seri üretimden önce giderilecek ayrı bir kalite sorunudur |
| 23 | Yeni başlangıç noktası (8,5; 2) kalır; düşman zamanlaması değişmez |
| 24 | Dört fikrin ilk denemesi yapılır: sakinken 30° ve dövüşte 40° kamera, çözülen boynuz sargısı, T4 ışık gölgesi, uyarının kanal ışığını emmesi. Her biri ayrı anahtarlıdır; görülmeden kalıcı sayılmaz |
| 25 | Boynuz sargısı denemesi Unity kareleri görüldükten sonra çıkarıldı. Kamera, T4 ışık gölgesi ve kanal ışığının yumuşak dönüşü kullanıcının deneme kopyasına kapalı olarak eklendi |
| 26 | Kamera (sakinken 30°, dövüşte 40°), T4 ışık gölgesi ve kanal ışığının yumuşak dönüşü dilimde kalır (kullanıcı: "Üçü de kalsın"). Dilim kodunda varsayılan AÇIK. Bütün dilimin onayı ya da oyunun geri kalanına geçiş değildir |
| 27 | **Vertical Slice onaylandı.** Kullanıcı üç dalgayı deneme kopyasında oynadı: "okey gibiydi şu anlık kalabilir. içime çok fazlasıyla sindi". Görünüş ve oynanış kapısı geçildi; bilinen kusurlar ve test kırmızıları sürüyor. Kullanıcı, ana oyun geliştirilmeden önce entegrasyon gerektiğini belirtti ve doğrudan eklemeyi sordu. Yöntem ve kapsam ayrıca onaylanır; onay seri üretim izni değildir |

### 17.2 Açık konular

1. **Kamera açısı:** dilimde sakinken 30°, dövüşte 40° (karar 26); sabit profiller F5'te kalır. Oyunun geri kalanı için karar açıktır.
2. **Boynuz sargısı:** deneme kötü göründüğü için çıkarıldı (Dash sonunda yüzün önüne geliyordu). İnsan formunun sarılı boynuzunun yakından yaya benzemesi sorunu açıktır.
3. **T4 "Sessiz Tutulma"** [ÖNERİ]: görünüşün bütünü ve kalabalıkta okunurluk kullanıcı onayı bekler. Işık gölge dilimde kalır (karar 26) ama kahramanı az öne çıkarır; okunurluk sorununu tek başına çözmez.
4. **Silah aileleri gramerleri** [ÖNERİ]: ailelerin varlığı karardır, ayrıntılı biçim kuralları öneridir.
5. **Boss motif tablosu** (6.4) ve **düşman ışık imzaları** (6.2): ilke onaylı, tek tek tasarımlar öneri.
6. **Arayüzde nadirlik renkleri:** biçim ve kontrollü renk birlikte kullanılacak; kesin palet yok.
7. **Tempo Kanalları:** kullanıcı çizgilerin kalmasını kabul etti. [OLGU] Uyarının altındaki kanal ışığı zaten hemen söner (`AstralWarningShade`). Uyarı bitince ışık yavaşça geri gelir (karar 26). Uyarı alanının dışında her karede uyarıdan sönük değil.
8. **Muhafız'ın köşeli yüzeyleri:** seri üretimden önce ele alınacak.
9. **Performans:** GPU skinning ayarı normal oyunu da etkiler; kapalıdır, kullanıcı kararı bekler.
10. **Ana oyuna entegrasyon:** kullanıcı doğrudan entegrasyonun ilk aşamasını onayladı (kahraman, mevcut dört düşman, silahlar, efektler, kamera; yalnız worktree, kapalı başlar). Kod kısa izole Unity testinden geçti (hız ve gerçek oynanış ölçülmedi); kullanıcı deneme kopyasında gördü ve "güzeller" dedi (2026-12-01); kullanıcı ardından bütün odaların dilim odası olmasını ve kırılan mühür kapılarının denenmesini istedi. Aşama 2 yazıldı ve kısa izole Unity testinden geçti. Deneme kopyası kullanıcıya verildikten sonra kullanıcı "Güzel, devam" dedi (2026-12-02); hız, denge ve boss'lar için ayrıntılı yorum yok. Kalan düşman ve silahlar ile Hub ayrı onay bekler; dilim odasından farklı yeni odalar da ayrı karardır; seri içerik üretimi ayrı karardır.
