# TempoBlade — Astral Fracture (Astral Kırılma) Art Bible

Sürüm 0.2 · 2026-11-30 · Durum: taslak, kullanıcı onayı bekleyen kararlar içerir. 0.2: prototipin gerçek Unity sonuçları işlendi (4.4, 12.3, 15).

Bu belge TempoBlade'in resmî sanat yönünü tanımlar. Kaynağı kullanıcının onayladığı yedi konsept görseli (`01`–`07`), mevcut Claude Design UI/HUD panosu (`08`), Combat V3 tasarımı ve projenin bugünkü teknik gerçeğidir. Görseller hedeftir, motor çıktısı değildir; her bölüm hedefin Unity URP'de neye indiğini de söyler.

Okuma kuralı: **[KARAR]** kullanıcının verdiği karar, **[ÖNERİ]** bu belgenin getirdiği ve onay bekleyen karar, **[OLGU]** kodda ya da dosyada doğrulanmış durumdur. Öneriler kesinleşmiş sayılmaz; hepsi bölüm 17'de toplanmıştır.

---

## 1. Tek cümle ve iki doktrin

**Asil, karanlık ve kozmik bir dünyada, gerçeklik bir cam gibi çatlıyor; oyuncu o çatlağın kendisidir.**

[KARAR] Sanat yönü Astral Fracture'dır: stilize yarı gerçekçi, anime esintili 3D; anıtsal astral gotik mimari; obsidyen, koyu metal, kristal ve zarif kumaş; yerinde ve kontrollü mor/camgöbeği ışık; olay temelli, okunur glitch; kalabalıkta güçlü silüet. Ucuz low-poly görünüm, rastgele neon ve genel geçer fantastik RPG estetiği yoktur.

Bu belgenin bütün kuralları iki doktrinden türer. İkisi de bu proje için kurulmuştur.

### 1.1 Bütünlük Ekseni: Mühürlü ↔ Kırık [ÖNERİ]

Oyundaki her şey tek bir eksende bir yere oturur: bir uçta **mühürlü** (bütün, simetrik, ışığı içinde tutan), öbür uçta **kırık** (parçalanmış, asimetrik, ışığı dışarı sızdıran).

| Ne | Mühürlü uç | Kırık uç |
|---|---|---|
| Fraksiyon | İnsan Krallığı: tam halkalar, simetri, altın mühürler, fenerin içindeki ışık | İblis Diyarı: yarım halkalar, havada asılı parçalar, açıkta duran ışık |
| Kahraman formu | İnsan "Kırık Boynuz": sargılı boynuz kökü, kapalı palto, ışık yalnız bıçakta | İblis "Kana Teslim": tam boynuz, şeritlere ayrılmış etek, gövdede ışık dikişleri |
| Tempo | T0: bütün, sessiz | T3: silah ve arena çatlamış, parçalar havada |
| Nadirlik | Normal: fay hattı yok | Mitik: kabuk neredeyse yok, öz açıkta |
| Savunma | Parry: mühürleme anı, parçalar yerine oturur | Kanlı Kabul: gönüllü kırılma |

Aynı eksenin dört anlam taşıması bilinçli bir risktir (bkz. 17.1). Karışmaması için her anlam ayrı bir kanaldan konuşur: Tempo **zamanla değişen hareketle**, nadirlik **yalnız silahın üstündeki sabit fay hattı sayısıyla**, fraksiyon **mimari ve kostüm silüetiyle**, form **bedenle**.

Hub bu eksenin tam ortasıdır: ne mühürlü ne kırık, bir fay hattının üstünde. Dünyanın amblemi **kırık hale**dir (tamamlanmamış halka); konseptlerdeki dev astral halkalar, zemindeki altın çemberler ve kahramanın kılıç balçağı aynı şeklin ölçekleridir.

### 1.2 Kabuk ve Öz [ÖNERİ]

Her önemli nesnenin iki katmanı vardır: dışta koyu, sert, ışığı yutan bir **kabuk** (obsidyen, koyu metal), içte **öz** (ışık). Kırılma, kabuğun ayrılıp özü göstermesidir. Silah için bu tam anlamıyla geçerlidir: silahın asıl gövdesi ışıktan bir bıçaktır; obsidyen onun kınıdır ve Tempo yükseldikçe üstünden kayar.

Sonuçlar:
- Işık hiçbir zaman yüzeye "boyanmaz"; ya bir yarıktan görünür ya da bir kaptan (fener, kristal, hale) taşar. Rastgele neon şerit yoktur.
- Bir nesnede ışık ne kadar çok görünüyorsa o nesne eksenin kırık ucuna o kadar yakındır. Işık miktarı bilgi taşır.
- Teknik karşılığı tek bir shader parametresidir (`_Fracture`, 0–1): kabuk parçaları köşe verisindeki öteleme vektörleriyle ayrılır. Doku gerekmez.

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
| Kızıl | `#EF4444` | yalnız kritik tehdit: savunulamaz saldırı, ölüm tehlikesi | evet |
| Soluk altın | `#B8963E` | mühür, düzen, insan işçiliği; zemin kakması, filigran | **hayır** (metal) |
| Şarap | `#5C0D21` | cansız dekor: sancak, yaprak, kumaş astarı | **hayır** |
| Kemik | `#DCD6CC` | okunurluk bayrağı: kahramanın açık kumaşı, insan tarafı | hayır |

Kurallar:
1. **Kızıl dekor değildir.** Sancaklar ve ağaçlar kızıl değil şaraptır: koyu, doygunluğu düşük, ışımaz. Ekranda ışıyan kızıl görülüyorsa oyuncu bir şeyden kaçmalıdır. [OLGU] Bugün kod bu kuralı deliyor: T3 emisyonu kızıl (`TempoEmissionDriver.cs:25`), İblis ağacı `#DC2646`, iki mağaza ekranı nadirlik için kızıl kullanıyor (bkz. 17.3).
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

Kahraman yarı insan yarı iblistir [KARAR]; tasarımı da ikiye bölünmüştür [ÖNERİ]: bir yanı mühürlü (omuzluk, altın tokalı kayış, kapalı yaka), öbür yanı kırık (yırtık etek, açık ışık dikişi). Kılıcını tuttuğu taraf kırık taraftır.

Sabitler: koyu obsidyen-mor palto, kemik rengi iç etek/atkı (okunurluk bayrağı), soluk altın tokalar, küçük boynuzlar. [OLGU] Konsept 03 ve 05'te boynuz görünmüyor; boynuz hikâyenin çekirdeği olduğu için oyunda korunur (bkz. 17.4).

| Durum | Görünüş |
|---|---|
| Karma (seçim öncesi), T0 | boynuzlar küçük ve sönük, palto bütün, ışık yalnız kılıç balçağında ince bir damar |
| İnsan "Kırık Boynuz" | boynuz kökleri kırık ve sargılı; krallık zırh parçası ve mühür tokası; kumaş kemik ağırlıklı; ışık **yalnız bıçakta**, renk camgöbeğine yakın |
| İblis "Kana Teslim" | boynuzlar tam; etek şeritlere ayrılmış ve aralarında boşluk; göğüs ve kolda ışık dikişleri; kumaş koyu, kemik bayrağı yırtık |

Tempo, formun üstüne binen **hareketli** katmandır:

| Kademe | Kahraman | Silah (`_Fracture`) | Arena |
|---|---|---|---|
| T0 | sakin, ışık en az | 0,00 | bütün |
| T1 (40) | boynuz ucu ve göz hafif ışır | 0,10 | zemin kakmaları soluk parlar |
| T2 (70) | etek parçaları aralanır | 0,28 | kenar taşları yerinden oynar |
| T3 (90) | ışık dikişleri açık, etek havada | 0,55 | arena kenarı kopar, gökte yırtık |
| Olay anı | — | kısa süre 1,0'a kadar | yerel glitch |

T3'ün rengi kızıl değil, **beyaza yaklaşan mor ve camgöbeği kromatik ayrışmasıdır** [ÖNERİ; koddaki kızılla çelişir].

### 3.3 Başkalaşım [KARAR: fiziksel beden değişimi; görsel dili ÖNERİ]

Başkalaşım, kırılmanın **neyi açığa çıkardığıdır**. Üç aile, üç farklı cevap:

| Aile | Fikir | Görsel | Silüet etkisi |
|---|---|---|---|
| Kemik Kabuk | kırılan yer kemikle yeniden mühürlenir | kemik rengi plakalar, omuz ve göğüste; ışık yok | kalınlaşır, ağırlaşır |
| Yırtıcı Uzuvlar | kabuk koldan düşer, öz uzar | önkol kabuğu parçalı, altında uzamış ışık uzuv ve pençe | erişim gerçekten artar (hitbox ve soket eşleşir) |
| Gölge Damarları | bedenin bir kısmı yoktur | silüetin parçaları **astral boşluk** olarak çizilir (içinde yıldız alanı) | negatif alan; incelir |
| İlkel İblis (ustalık) | üçü birden, kısa süre | tam boynuz tacı, boşluk gövde, ışık uzuvlar | en büyük silüet |

Teknik yol: aynı iskelet, takılabilir parça ağları ve malzeme değişimi; "astral boşluk" ekran uzayı yıldız dokusuyla çizilen ışıksız bir malzemedir (ucuz). Eşikler ve üç eksenin üst üste binme kuralı henüz tasarım kararıdır (17.5).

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

### 4.2 Bireysel silah kimliği

Aynı türden iki silah üç şeyle ayrılır; üçü de üretim tarifinde alan olarak vardır:
1. **Silüet:** bıçak profili, balçak tipi (kırık hale, yıldız, pençe, çubuk), topuz.
2. **Kırılma karakteri:** desen, hat sayısı, parçaların dinlenme kayması, öz rengi.
3. **Hareket kimliği:** aynı mekanik hamlenin farklı "el yazısı" (bkz. 9.3).

Prototip dört silah:

| Silah | Tür | Nadirlik | Fikir | Hareket kimliği |
|---|---|---|---|---|
| Fay Hattı | Kılıç | Destansı | üç eğik fayla kaymış zarif düello bıçağı, kırık hale balçak, mor öz | tek çizgi: geç ve sert patlama, darbeden sonra ani duruş |
| Kırık Akor | Kılıç | Nadir | geniş tek ağızlı pala, basamaklı kayma, sırtta dikenler, yıldız balçak, camgöbeği öz | ağır sarkaç: geniş dolanan yay, taşan follow-through |
| Dikilitaş | Büyük Kılıç | Efsanevi | kırık sütundan levha, ucu paramparça, havada kristaller, pençe balçak | kütle önce gelir: bıçak geç kalır ve düşer |
| İkiz Kıymık | Çift Hançer | Destansı | aynı kristalden kopmuş iki kıymık | makas: iki bıçak hep karşıt yönde |

Adlar önerilerdir (17.6).

### 4.3 Beş nadirlik [ÖNERİ]

[OLGU] Adlar ve katmanlar: Normal (Çelik), Nadir (Akort), Destansı (Ses), Efsanevi (Yemin), Mitik (Açlık). Onaylı bir renk dili yoktur ve iki arayüz birbiriyle çelişir.

Öneri: **nadirlik bir renk değildir; kabuğun ne kadar kırıldığıdır.** Renk kanalı oynanışa aittir (mor, camgöbeği, kızıl); nadirlik onu işgal etmez.

| Nadirlik | Fay hattı | Kabuk | Öz | Süs | Arayüz çerçevesi |
|---|---|---|---|---|---|
| Normal | 0 | bütün, mat | yalnız kıl gibi bir damar | koyu metal | düz çerçeve |
| Nadir | 1 | hafif kayık | damar belirgin | bir altın halka | 1 çentik |
| Destansı | 2–3 | parçalar ayrık durur | yarıklardan öz görünür | kırık hale ya da yıldız motifi | 2 çentik, ince altın |
| Efsanevi | 3–4 + boyuna yarık | uç bölgesi havada, 1–3 serbest kristal | öz uçta açıkta | altın filigran | 3 çentik, altın köşe |
| Mitik | kabuk kalmamış | parçalar özün çevresinde döner | öz bıçağın kendisi, iki renkli (mor + camgöbeği) | altın yok; boşluk | kırık çerçeve |

Mitik silah bilerek silüet kuralını çiğner: bıçak ışıktır, kabuk enkazdır.

### 4.4 Oyun kamerasında silah: prototipin öğrettiği [OLGU + ÖNERİ]

[OLGU, 2026-11-30, izole Unity kopyasında Play Mode] Oyun kamerasında kahraman 104–148 piksel boyundadır; bir kılıç yaklaşık 90 piksel uzun ama yalnız **4–8 piksel geniştir**, çift hançer birkaç pikseldir. Yatay kesişte bıçağın yüzü yukarı bakar ve kamera onu eğik görür. Bu ölçekte fay hattı, balçak ve faset okunmaz; okunan üç şey kalır: **öz rengi** (mor ya da camgöbeği çizgi), **silahın boyu** ve **duruş**.

Bundan çıkan kurallar:
1. Her silah bıçak boyunca kesintisiz bir **ışık damarı** taşır (uzunluğun en az %80'i). Silahın uzaktan imzası budur; kabuk yakın çekim ve arayüz içindir.
2. Aynı türden iki silah oyun ölçeğinde **renk + duruş + iz** ile ayrılır, biçimle değil. Prototipte Fay Hattı mor ve alçak gard, Kırık Akor camgöbeği ve yüksek gard.
3. Savuruşu taşıyan şey modelin kendisi değil **izidir**. Her silahın iz profili (renk, genişlik, kırılma deseni) silah tarifinin parçası olmalıdır. Bu henüz yapılmadı (bkz. 17.13).
4. Koyu kabuk koyu zeminde kaybolur. Obsidyen yuvasında kenar ışığı güçlü tutulur; yine de kabuğun okunması Bloom'a ve zemin değerine bağlıdır (17.10).
5. Öz parlaklığı, post-processing çizilmediği sürece en parlak kanal 1 dolayında tutulur; aksi hâlde renk beyaza kırpılır ve mor ile camgöbeği ayrımı kaybolur.

---

## 5. Malzeme ve yüzey standartları

Dünya altı yüzeyden kurulur. Hepsi **dokusuz** tanımlıdır: düz değer + köşe rengi + shader. Bu, oyun kamerasındaki piksel yoğunluğunda [OLGU: karakter ~130 px] doğru ayrıntı düzeyidir ve otomatik üretimde tutarlılığı garanti eder.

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
- Aşınma, kir, gürültü dokusu yoktur. Yüzey temiz ve asildir; zenginlik kırılmadan ve ışıktan gelir.
- Islak zemin: gerçek yansıma değil (bkz. 12.3).

---

## 6. Düşmanlar

### 6.1 Fraksiyon dili [ÖNERİ]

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

### 6.3 Elitler [ÖNERİ]

Elit, başının üstünde **kırık bir hale** taşır: dönen, tamamlanmamış bir halka. Renk değil biçim olduğu için renk körlüğünde ve kalabalıkta okunur; turuncu işaret rengi kaldırılır. Halenin açıklık yönü elitin mekaniğine göre değişebilir. Ek olarak silüet %10 büyür ve ışık imzası iki katına çıkar.

### 6.4 Bosslar [ÖNERİ]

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
- **Tek organik öğe:** şarap rengi yapraklı ağaçlar. Güvenli alanı (Hub, dinlenme odası) ve kadraj kenarını işaretler; savaş alanının içinde bulunmaz.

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
- [OLGU] Kamera: perspektif, FOV 24, zemine etkin bakış ~30°, karakter merkezde ~124–148 px. Konseptler 45–55° gösterir. Öneri: açı korunur (dövüş okunurluğu ve mevcut `IsoStage` ayarı buna göre kurulu); konseptlerdeki "yukarıdan avlu" hissi Hub için ayrı bir kamera ön ayarıyla verilir (17.7).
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

Glitch kuralı: **glitch bir olaydır, hava durumu değildir.** Rastgele ya da sürekli glitch yoktur; her bozulmanın bir nedeni ve üç boyuttan biri vardır.

| Boy | Ne zaman | Kapsam | Süre |
|---|---|---|---|
| Mikro | vuruş, adım | yalnız silah ve hedef | 2–3 kare |
| Orta | Parry, Clash, Dash, elit ölümü | yerel ekran bölgesi (~%15) | 4–6 kare |
| Büyük | Tempo kademesi, boss fazı, Başkalaşım, Perfect Parry | tam kare | 6–10 kare |

[OLGU] Bugün `TempoNeonDirector` belirli yoğunluğun üstünde rastgele glitch sıçraması üretiyor; bu kural onu olay temelli yapmayı gerektirir (17.8).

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
| Savulamaz tehdit | yer işareti + silahta ışıma | **kızıl** | yok | kızılın tek kullanım yeri |
| Gerçeklik yırtığı | kadrajda ışıksız, içinde yıldız alanı olan kırık biçim | boşluk | — | boss fazı, T3 arena kenarı |

Ekran kaplama sınırı: normal dövüşte efektler ekranın %25'ini, kalabalık odada %15'ini geçmez; düşman yer işaretlerinin üstüne efekt çizilmez.

---

## 11. Arayüz ile bütünlük

[KARAR] Mevcut Claude Design UI/HUD korunur: stil panosu, kılıç Tempo sayacı, sekiz ekran, ikon seti, Kırık Mühür ağacı, Chakra Petch + Inter.

3D sanatın arayüze borcu:
- HUD düşman uyarılarını örtmez; 3D sahne HUD'un arkasında sol üst bölgeyi sakin bırakır.
- Sayacın biçimi (kılıç, boynuz, kanat) dünyadaki kahramanla aynı okunmalıdır; sayaç kahramanın özetidir.
- Arayüzdeki glitch başlık ve çizgisel ikon dili, dünyadaki olay temelli glitch ile aynı ailedendir; eski yöndeki "karalama/grafiti" dili Astral Fracture'da yoktur. Arayüzün yeniden tasarımı önerilmez; yalnız üç nokta uyum ister: nadirlik renkleri (4.3), İblis ağacının kızılı ve elit turuncusu (17.3).

---

## 12. Teknik standartlar

### 12.1 Model

| Varlık | Üçgen | Malzeme | Kemik | Doku |
|---|---|---|---|---|
| Kahraman | 12–18 bin | ≤ 3 | 52 (ortak) | 1024² atlas ya da dokusuz |
| Sıradan düşman | 6–10 bin (LOD1 3–5 bin) | ≤ 2 | ≤ 52 | 512² ya da dokusuz |
| Elit | 10–14 bin | ≤ 3 | ≤ 52 | — |
| Boss | 25–40 bin | ≤ 4 | serbest | 1024² |
| Silah parçası | ≤ 1.500 | ≤ 6 yuva, tek shader | 0 | dokusuz |
| Çevre modülü | 300–3.000 | ortak | 0 | ortak şerit ya da dokusuz |

[OLGU] Bugünkü durum bütçenin çok üstündedir: kahraman 44,3 bin üçgen, 23 ağ, 18 malzeme; düşmanlar 36,8–83,5 bin. 18 düşmanlı odada yaklaşık 900 bin skinned üçgen. Performans ölçülmemiştir; bütçe hedeftir, mevcut modellerin yeniden üretilmesi ayrı bir karardır (17.9).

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
| Karakter yüzeyi | `AstralLit` [ÖNERİ]: basamaklı ışık + kenar ışığı + ışıma maskesi | yazılmadı |
| Işıma parlaması | Bloom | [OLGU] varsayılan görüntü kipinde post-processing **çizilmiyor**: `UniversalRenderer3D.asset` içinde `postProcessData` boş (17.10) |
| Islak zemin | gerçek yansıma yok; zeminde ışık izi şeritleri + isteğe bağlı yalnız karakter katmanı düzlemsel yansıma | öneri |
| Kristal | HDR ışıma + Bloom | Bloom'a bağlı |
| Ekran glitch'i | Render Graph renderer feature, olay anında | yazılmadı |
| Gerçeklik yırtığı / astral boşluk | stencil ile ışıksız yıldız alanı | yazılmadı |

Yeni shader eklerken: `Resources/Shaders` altına, SRP Batcher uyumlu, `TempoBuild.ShaderKeeps` listesine kayıt.

### 12.4 Sahne bütçesi

Sahne ≤ 600 bin üçgen, ≤ 25 skinned renderer, ≤ ~400 batch, ≤ 8 nokta ışık, gerçek zamanlı gölge yalnız oyuncu ve bossta.

---

## 13. Konseptten motora: ne gelir, ne gelmez

| Konseptte | Oyunda | Neden |
|---|---|---|
| hacimsel sis, ışık huzmeleri | katmanlı kartlar | maliyet |
| her yüzeyde ıslak yansıma | ışık izi şeritleri, sınırlı düzlemsel yansıma | SSR yok, Forward |
| yoğun yüzey ayrıntısı, oyma | büyük biçim + kakma çizgisi | karakter 130 px |
| neredeyse siyah sahne | zemin %12–18 | okunurluk |
| doygun mor ortam | lavanta-gri ortam, doygun mor oynanışa | yer işaretleri |
| sinematik alçak kamera | 30° oyun kamerası; sinematik açı yalnız Hub ve boss girişinde | dövüş okunurluğu |
| kalabalık T3 sahnesindeki ışık yoğunluğu | efekt kaplama sınırı %15 | kalabalıkta okunurluk |

---

## 14. Üretim: Asset Studio ile ilişki

Bu belgedeki standartların çoğu üretim araçlarında alan ya da denetim olarak vardır (`Tools/AssetStudio/`, `Docs/AssetStudio/SOZLESMELER.md`):

- Kabuk ve Öz → silah tarifindeki `fracture`, `coreBlade`, `vein` alanları ve `_Fracture` shader parametresi.
- Nadirlik tablosu → fay hattı sayısı, `split`, `orbiters`.
- Bireysel silah kimliği → `identity`, `animationKey`, hamle tarifindeki `style`.
- Bütçeler ve oranlar → Quality Inspector denetimleri.

Yerel donanım (8 GB VRAM) ve lisans durumu nedeniyle görselden 3D model ve metinden hareket üreten AI modelleri bugün bu hatta **kullanılmıyor**; gerekçe `Docs/AssetStudio/research/07-dis-teknoloji-arastirmasi.md` içindedir. Üretim omurgası parametrik ve deterministiktir; AI ajanı tarifi yazar ve sonucu denetler.

---

## 15. Referans görseller

Ana referanslar: `01_concept_obsidian.png`, `02_concept_astral_architecture.png`, `03_concept_fractured_reality.png` (ana sanat), `04_hub.png`, `05_normal_combat.png`, `06_t3_crowd_combat.png`, `07_boss_encounter.png`, `08_existing_ui_overview.png`.

Üretilen ek referanslar: 34 görsel, yedi kategori (karakter 5, silah 10, düşman 5, materyal 2, mimari 5, animasyon 4, VFX 3). Kayıtlar: `referanslar/KATALOG.md` (amaç, prompt, model, maliyet, ilişkili standart), `referanslar/INCELEME.md` (hangi görsele bakıldı, sapmalar) ve `referanslar/ledger.json` (bütçe defteri; gerçek harcama 1,6484 USD).

Prototipin gerçek Unity görüntüleri: `Docs/AssetStudio/onizleme/unity/`; doğrulama raporu `Docs/AssetStudio/raporlar/unity-dogrulama.md`.

---

## 16. Kaçınılacaklar

- Rastgele neon şerit; yüzeye boyanmış ışık.
- Sürekli ya da rastgele ekran glitch'i.
- Dekor olarak ışıyan kızıl.
- Yuvarlatılmış, şişkin, "oyuncak" biçimler; gürültü dokusu ve kir.
- Genel fantastik RPG öğeleri: ejderha başlı kabza, kafatası yığını, alev efekti, rün yazılı parşömen.
- Değeri zemine eşit, kenar ışıksız karakter.
- Mekanik yayla uyuşmayan savuruş efekti.

---

## 17. Onay bekleyen kararlar

Bu belgenin önerdiği ve kullanıcının onaylamadığı her şey buradadır. Onaylanmadan hiçbiri kesin sayılmaz.

1. **Bütünlük Ekseni ve Kabuk ve Öz doktrinleri.** Aynı eksenin Tempo, nadirlik, fraksiyon ve formu birden taşıması karışıklık riski doğurur. Tutmazsa en olası kusur: yüksek nadirlikli silahın T0'da bile "yüksek Tempo" gibi okunması.
2. **Fraksiyon ayrımı (Mühürlü Düzen / Açık Yara).** Eski "insan = neon yok" kuralının yerini alır.
3. **Kızılın yalnız kritik tehdide ayrılması.** Koddaki T3 kızıl emisyonu, İblis ağacı rengi, mağaza nadirlik renkleri ve elit turuncusu bununla çelişir; değiştirilmedi.
4. **Kahramanda boynuzların korunması ve yarı mühürlü yarı kırık kostüm.** Konsept 03/05 boynuzsuz, beyaz saçlı bir figür gösteriyor.
5. **Başkalaşımın görsel dili** ve Tempo/Form/Başkalaşım üst üste binme kuralı.
6. **Nadirliğin renk yerine kırılma düzeyiyle anlatılması**; silah adları (Fay Hattı, Kırık Akor, Dikilitaş, İkiz Kıymık).
7. **Kamera açısının 30° korunması**, konsept açısının yalnız Hub ve boss girişinde kullanılması.
8. **Glitch'in tamamen olay temelli yapılması** (`TempoNeonDirector` davranış değişikliği).
9. **Model bütçeleri** ve mevcut 13 modelin bu bütçeye yeniden üretilmesi.
10. **Post-processing düzeltmesi:** `UniversalRenderer3D.asset` içine `PostProcessData` atanması ve Tonemapping açılması görünümü topluca değiştirir; proje ayarıdır, yapılmadı.
11. **Elit işareti olarak kırık hale**; boss motif tablosu.
12. **Eski sanat yönü belgelerinin güncellenmesi.** `CLAUDE.md` "Sanat yönü" bölümüne Art Bible işaretçisi eklendi; `Docs/art/claude_design_promptlari.md` TEMEL BLOK hâlâ eski yönü anlatıyor.
13. **Silah iz profili ve oyun ölçeği okunurluğu (4.4).** Silahı oyun kamerasında taşıyacak iz/VFX katmanı yapılmadı; silahların %125–150 genişlik abartısı da prototipte uygulanmadı (ölçüler gerçeğe yakın bırakıldı).
14. **Kahramanın yeni modeli.** Üretilen karakter sayfaları (`referanslar/karakter/`) mevcut `Hero.fbx`'ten farklı bir tasarım gösteriyor; mevcut model korunacak mı, yeniden mi üretilecek?
