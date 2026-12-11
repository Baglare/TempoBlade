# TempoBlade — UI tasarım arşivi ve bütünleşik uygulama şartnamesi

**12 Aralık 2026 | Konsept kapanışı | Dal: `feature/combat-v3`**  
Kaynak olarak doğrulanan commit: `26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f` (Faz 1–2 belgeleri ve hikâye kodu). Faz 3'ün bu sohbette tamamlanan görsel kararları henüz repoya işlenmedi. Bu dosya uygulama emri, test sonucu veya merge izni değildir.

## 0. Kapsam ve gerçek durum

| Bölüm | Konsept durumu | Görsel dizini |
|---|---|---|
| Faz 1 — ana oyun UI | 12/12 ana ekran + üç Can varyantı | 01_Faz_1 (13 dosya; Can paftasında üç varyant) |
| Faz 2 — diğer oyun içi UI | 8/8 grup | 02_Faz_2 (15 dosya) |
| Faz 3.1 — ana menü | 3/3 | 03_Faz_3/3.1_Ana_Menu |
| Faz 3.2 — diyalog | 5/5 | 03_Faz_3/3.2_Diyalog |
| Faz 3.3 — hikâye | 6/6 grup, 12 ana görünüm + 1 ek seçim varyantı | 03_Faz_3/3.3_Hikaye |
| Faz 3.4–3.8 | 5/5 ana grup, 21 görünüm | 03_Faz_3/3.4–3.8 |

Toplam 70 konsept dosyası (69 ana + 1 ek anlatı varyantı); 3 yardımcı referans ve 14 eski gerçek oyun ekranı ayrı klasörlerde. Üç görsel dizin paftası yalnız arşivde gezinme içindir. CSV dosyası kaynak adı, hedef yol, boyut, durum notu ve SHA-256 içerir. Görseldeki sayılar, model, örnek eşya/tuşlar ve replikler gerçek mekanik kanıtı değildir. Bazı kabul edilmiş görünüm dosyaları orijinal PNG, iki Pencere görünümü önceki arşivdeki WebP'dir. Orijinal el çizimi Tempo kılıcı bu pakette ayrıca teşhis edilemedi; mevcut kabul edilmiş normal/boss HUD referansları mevcuttur. Başka denemeler ve reddedilmiş tasarımlar nihai dizine alınmadı. Yardımcı Nabız varyantı bağımsız kesin kabul değil. Perk ağacında tek resim yerine bileşik kabul ve yazılı kurallar esastır.

**Kaynak önceliği:** mevcut kod/aktif SO ve açık kullanıcı kararları > geçerli yazılı tasarım şartnamesi > konsept görseli. Yazılı öneriler yeni denge veya kanon kabulü değildir. Gerçek kaynak ile uyuşmazlığı sessizce çözme; önce raporla. Faz 2 için Faz 1 günlüğündeki tarihsel ön kararlar yerine Faz 2 kapanış belgesi esas.

## 1. Ortak görsel ve etkileşim sözleşmesi

- Obsidian Astral Dark Fantasy: obsidyen, karartılmış dövme metal, kırık mühür/astral taş, gotik mimari, koyu mor çevre, fildişi serif başlık ve sade okunur gövde. Camgöbeği bilgi/Tempo, altın odak/ödül, kırmızı tehlike/İblis. Dash camgöbeği, Parry altın, Cadence mor, Overdrive kızıl, İnsan fildişi, İblis kırmızı. İnsan siyah-gümüş geometrik; İblis kızıl-organik; Karma ortak iki kalp/iki doğa. Renk tek anlam taşıyıcısı olmaz; ikon, kontur ve metin destekler.
- 1920×1080 temel; 21:9, 16:10 ve 5:4 gerçek yerleşim testi. Özellikle HUD'da dekorasyon/FX oyun alanı ve saldırı işaretini kapatmaz. Türkçe metinler, gerçek atanmış input. Sahte debug/slot/para/stat/menü yok. Tüm menüler gerçek veri ve model kullanır.
- Bilgi üç katman: anlık karar, Obsidian usulü terim bağlantısı (denge hasarı, Clash, Akort, Açlık, Tempo, Nabız, Olgunluk vb.), genişletilebilir ayrıntı/TempoPedia. Hover veya klavye odağı, küçük bağlamsal tooltip, uzun bilgi ayrı; kontrolsüz zincirleme popup yok. Savaşta nişanı engelleme. Gizli ve keşfedilmemiş veriyi gösterme.
- Ortak kart/sekme/CTA, durum rozetleri, bağımsız scroll, filtre/arama, gerçek kaynak/stock göstergesi, onay ve bildirim. CTA ve maliyet sabit, liste bağımsız kayar; wheel duyarlılığı. Uzun açıklamayı katla, yazıyı okunmaz küçültme. Aktif/aday/kilitli/mühürlü/kuşanılan ve ödül durumlarını ayır. UI hesaplama veya mekanik kopyalamaz.
- Glitch & Displacement: olay bazlı büyüsel mekân kırılması, yerel kromatik ayrışma, cam kırılması, asılı parça, yansıma kayması. Teknolojik scanline, rastgele bozulma, sürekli yoğun titreşim yok. Yüzler, metinler, HUD ve telegraph temiz kalır. Menüde atmosfer güçlü olabilir; savaşta düşük yoğunluk. Final sonlarında neredeyse dinmiş.
- Hareket dili: seçim ince ışık; erişim damar aydınlanması; başarı bütünleşme/dengelenme; kayıp ayrılma/sönme; tehlike sınırlı kırmızı tepki. Önerilen süreler: menü 160–240 ms, sekme 100–180 ms, hover 80–140 ms, tepki 120–300 ms, işlem 350–700 ms, büyük form/faz 500–900 ms; mevcut olay sürelerini aşma, yeni girdi kilidi ekleme. Tooltip 250–350 ms öneri. UI zamanı ve gerçek savaş zamanı ayrı; gerekiyorsa unscaled UI. Pause'da gerçek cooldown/ilerleme sahte devam etmez. Atlamada aynı sonuç, iptalde geçersiz callback yok, kapanan ekranda animasyon ve abonelik durur.
- Özgün/lisansı doğrulanmış varlıklar; kaldırılmış eski lisanslı 2D paketler geri gelmez. Kullanıcının müziği ve iyi Parry SFX korunur. Yeni sesler öneri; mevcut altyapı ve ticari kullanım lisansı doğrulanır. Mevcut Unity kodu, ekonomisi, savaş, kayıt ve ilerleme değiştirilmez; tasarım dışında mekanik revizyon ayrı yetki gerektirir.

## 2. Faz 1 — ana oyun ekranları

### 2.1 Altı Mühür ve Perk Ağacı
- Altı Mühür 3×2 kırık taş kartı: altı ağaç, seviyeler, ağaç başına puan, uzmanlaşma, gerçek erişim/kilit nedeni. Son 3×2 tekil görsel; global harcanabilir puan yok, Tempo kılıcı bu ekrana taşınmaz.
- Perk ağacı: ayrı ekran; büyük üç parçalı fiziksel obsidyen mühür, gerçek düğüm/kenar geometrisi ve dallar. Parry örneği Düellocu/Ayna/Çelik. Sol ağaç geçişi, seviye/XP/puan, uzmanlaşma, filtre/arama, plan/favori. Merkez zoom/pan/sığdır, erişilebilir/kilitli/alınmış/seçili/planlı/favori. Sağ seçili perk, kısa etki, gerçek önkoşul, maliyet, teknik ayrıntı, sabit CTA; animasyon önizlemesi varsa gerçek, yoksa zorunlu değil. İrade örneği saklanan mermiyi sonraki saldırı girdisiyle hedefe salar; örnek görsel yüzdeleri gerçek değildir. K24 çift tıklamayla alım kabulü korunur, zorunlu yeni plan onayı/undo ekleme.

### 2.2 Normal ve boss HUD / Can
- Kullanıcının özgün kılıç Tempo silueti savaş HUD'una özeldir. Sol daire kademe, sağa yatay kılıç gövdesi, mavi dolum ve organik kademe damarları; form amblemi farklılaşır. Kademe, sayı, maske dolumu tutarlı. Kılıç görseli menü logosu, silah modeli veya shop/skill simgesi değildir.
- Sol üst ayrı Can ve Tempo. Can tek HP havuzu, kırmızı current/max. Karma iki anatomik siyah/kızıl kalp birleşik motif; İnsan siyah kalp, gümüş rim; İblis kızıl kalp organik damar. Form eşlemesi gerçek kanonla doğrulanır; Can–Tempo ölçeği açık kullanıcı konusu. Kalp atımı hafif; form seçiminde seçilen kalp güçlenir, diğeri mühürlenir; tek can havuzu korunur.
- Alt sol iki Nabız halkası (gerçek kapasite, jeton, boş/dolu, etkin/pasif/mühürlü, dinlenme, sıradaki yuva); alt orta üç ayrı yatay silaha özgü Ölçü kalıbı; gerçek eylem simgeleri, sıradaki/tamamlanan eylem, Es müzikal sus işareti, Vurgu otomatik. Alt sağ yalnız açılmış gerçek aktif yetenek ve input/cooldown; yoldaş çağırma ayrı bağlamsal üst bölge. Ödül, uyarı ve öğretici ayrı öncelikli yerleşim. Normal savaşta boss barı yok, minimap/mana/XP/hotbar ekleme.
- Boss: üst merkez uzun kırmızı gerçek HP, gerçek ad ve özgün küçük arma, iki faz elması; mevcut faz parlak, tamamlanan soluk/işaretli, gelecek sönük. Sağ üst kısa faz bildirimi; çatlayıp birleşen çerçeve öneri. Görseldeki yanlış ilk faz elması düzeltilir; üçüncü faz veya yeni mekanik eklenmez. Gerçek boss akışları iki elmas örneğinden farklıysa kaynağa uy.

### 2.3 Dükkân — malzeme ve silah
- Tek ortak ekran; sol küçük tüccar ve işlevsel terazi, orta gerçek kategoriler/ikonlu ürünler ve bağımsız kaydırma, sağ seçili ayrıntı ve sabit satın al CTA. Malzeme: mevcut miktar, stok, fiyat, mevcut altın ve işlem sonrası bakiye, gerçek kullanım; radar yok. Silah: gerçek siluet/nadirlik/sahip olunan, seçili ve kuşanılanı karşılaştıran ortak radar (Hız, Erişim, Clash, Gard Baskısı, Alan Kontrolü, Akıcılık) ve gerçek sayısal fark; silah kimliği/kit ayrıntısı öneri. Kategoriler gerçek stok; sahte satış/takas/çoklu alım yok.
- Terazi: bir kefede seçili eşya, diğerinde gereken altın; uygunluk/stock ve bakiye tepkisi, başarılı satın almada dengelenme; animasyon işlemi geciktirmez. Tüccar, eşya isimleri ve fiyatlar gerçek veriden. Sınırsız stok doğru gösterilir.

### 2.4 Demirci — Döv / Uyandır / Yemin
- Ortak gerçek silah listesi, merkez gerçek silah/obsidyen halka, sağ sabit kaynak/işlem ve üst sekmeler. Döv: mevcut→sonraki +seviye/nitelikler, gerçek başarı ihtimali ve taş bonusu, gerçek sınır/bedel. +9 ve üstü hedefte başarısızlıkta seviye kaybı olabilen mevcut kural korunur. Uyandır: gerçek nadirlik ve gelişim sınırı, açılan katman; sahte yeni Akort sekmesi yok. Yemin: etkin, aday, kilitli, koşul/etki ve gerçek maliyet; ilk ücretsiz, değişiklik için tarihsel 400 altın kuralı kaynakla doğrulanır. Gerçek silah kitleri, nadirlik ve sayılar. Doğum Pençesi gerçek pençe olmalı. Kullanıcının kesin Doğum Pençesi kararı B: her formda kullanılabilir, İblis özgün davranış kazanır.
- Animasyon: seçimde gerçek silah ve sağ panel birlikte; Döv çekiç/halka/başarı veya başarısızlık tepkisi, Uyandır katman/enerji, Yemin mühür etkileşimi. Önizleme kaynak tüketmez; sonuç yalnız gerçek işlemden. Başarısızlık yanlış başarı efekti üretmez.

### 2.5 Envanter — Silahlar / Heybe / İstatistikler
- Silahlar: sol aynı Edge gerçek zamanlı model önizlemesi, mevcut form ve kuşanılan silah; orta sahip olunan liste, sağ aday ve ortak radar/sayısal fark, gerçek kit/Ölçü/aktif yetenek bilgisi. Adaya bakarken kuşanılan silah değişmez; kuşanılan camgöbeği, seçim altın; nadirlik bağımsız. Önerilen filtre/sıralama/yeni işareti gerçek veriye dayanır.
- Heybe: kategoriler ve altın, kompakt ikon ızgarası (5 sütun öneri, 4–6 test), gerçek tek hücre/toplam miktar, sınırsız kapasite; boş sabit hücreleri doldurma. Sağ sabit ayrıntı, kullanım ve doğrulanmış elde edilme, keşif/spoiler korunur. Arama/sıralama önerisi. Edge tam boy model gereksiz.
- İstatistikler: Silahlar ile aynı gerçek karakter bileşeni, form/kuşanılan silah/dönüş açısı tutarlılığı. Gerçek Can, Hasar, Menzil, Saldırı Aralığı, Hasar Çarpanı ve desteklenen ek nitelikler; kaynağı ayrıştırılabiliyorsa gerçek katkı dökümü. Altı Mühür gelişimi, gözlenen savaş kimliği, sahte stat veya radar puanı yok.

## 3. Faz 2 — oyun içi diğer ekranlar

### 3.1 Mühürdar kapıları
Fiziksel kapılar korunur. Kıvılcım/Kızıl Örs (kızıl örs), Kütle/Dipsiz Kuyu (turkuaz girdap), Son Söz/Yankı Korosu (mor dalga) örnekleri. Yakın kart gerçek konum/yakınlık (önceki inceleme 2,6 m), uzak bilgi oda sonu Tempo ile açılır: T0 kapı tipi, T1 Mühürdar, T2 armağan, T3 nadirlik/elit, T4 yalnız kaynakta varsa. Kapı seçimi ödül kazanımı değildir; ilgili oda temizlenince kazanılır; Ön-Tempo özel durumunu koru. Gerçek armağan ve kilit/boş koşulları. Özgün lisanslı kilit ikonu gerekiyor. Portal/çizgi/enerji ve kart animasyonu giriş gecikmesi yaratmaz.

### 3.2 Armağan kazanımı / NEFES AL. / Olgunluk
Üst merkez kısa gerçek kazanım bildirimi, armağan ve Mühürdar kimliği, gerçek nadirlik; tek gerçek olay. Duraklatma içindeki koleksiyon ve Olgunluk aynı doğru state'e bağlı, kazanılanlar ve mevcut olgunluk ayrı. Açıklama, kaynak ve gerçek etkiler; görseldeki değerler bağlayıcı değil. Kartlar gerçek kazanım anında görünür; sırf kapı seçildi diye gösterme. Kalıcı yeniden açılışta tekrar kazanım sesi yok. Faz 3.4 tam pause redesign konsept olarak kapandı; bkz. §5.1.

### 3.3 Kalıp Defteri
Gerçek silaha bağlı üç ayrı kalıp, katman/nadirlik ve doğru eylem sırası; Sokul (Atılma→Vuruş), Karşılık (Savuşturma→Vuruş), Çelik Cevap (Çarpışma→Vuruş) örnekleri. Vurgu otomatik son vuruş sonucudur, ayrı tuş değil. Es yalnız gerçek kalıpta; ortak müzikal sus işareti. Gerçek aktif kit ve timing; önizleme savaşa girdi/ödül üretmez. Eski örnek çarpan ve hasarlar yeni denge kararı değildir.

### 3.4 TempoPedia — Ebe'nin Defteri
Üç sütun: kategori, arama/okunmamış ve girdi listesi, seçili parşömen sayfası (gerçek ad, illüstrasyon, kısa bilgi, varsa Ebe notu). Gerçek keşif/okunma durumları; spoiler ve kilit korunur. Liste ve içerik bağımsız kayar; mürekkep/kenar notu/ince fade, yalnız gerçek yeni keşifte rozet. Aynı parşömen bileşeni Donan Saniye ve rapor önerilerinde kullanılabilir; rapor önerisi otomatik Ebe repliği sayılmaz.

### 3.5 Donan Saniye / DENE
Gerçek yeni tehdide özel freeze, mor örtü, odak merceği, duran saat, bağ çizgisi ve Ebe kısa notu. Mevcut tehdidi/oyuncuyu/telegraph'ı gizleme. K59 manuel iki aşama (ilk basış yazıyı bitir, sonraki kapat; otomatik seçenek korunur); K60 gösterildi/öğrenildi ayrı. Yeni hitstop veya eski otomatik 2,8 sn varsayımı yok. Hub DENE bağımsız alıştırma; doğru yankıya gerçek geçerli eylem, hasarsız yankı ve sayaç, tekrar/yeniden oluşma/çıkma, gerçek savaşa ve ödüle etkisi yok. İki ayrı görsel referansın HUD'u Faz 1'e uyarlanır.

### 3.6 Savaşın Yankıları — Genel Bakış / Gelişim / Savaş Analizi
Ölüm/zafer, aynı üç sekme ve sabit Hub'a Dön/Ana Menü. Gerçek XP ve kayıp, seviye/koruma/puan ağaç başına, gerçek ganimet, doğru oranlar. Koşu süresi M23 veri tanımı olmadan eklenmez. Gelişim: başlangıç/son seviye, net ve gerçek kayıp; nominal ceza/engellenen/gerçekleşen ayrımı, seviye koruması. Gerçek telemetri yoksa kaynak dağılımı icat etme. Parry ve kusursuz Parry gibi alt kümeleri çift sayma. Savaş analizi: gerçek baskın/ikincil tarz (en az 8 tehdit örneği ve mevcut eşik), altı arma Savunmacı, Dansçı, Saldırgan, Mesafeci, Çarpışmacı, Fırsatçı. Gerçek temel eylemler, dolaylı öldürme ayrı, çarpışma sonuçları toplam üzerinden. En sık 5 hata ve gerçek öneri; hata yoksa gerçek boş durum; hata sayısını başarısızlık oranı gibi sunma. DÜŞTÜN./ZAFER, mühür sönüşü/bütünleşmesi, gerçek XP artışı, kayıp kadar gerileme, gerçek seviye artışında kısa vurgu. Sekme tekrarı kazanım animasyonunu tekrar etmez. Not/rank/retry icat etme.

### 3.7 Nabız Odası
İki sekme, tek kalp düzenleme. İnsan anatomik siyah-gümüş geometrik, İblis kırmızı-organik; gerçek jeton/Plak koleksiyonu, yuva, normal/Çakışma/dinlenme. Gerçek kapasite: asgari 3, mevcut açılabilir üst sınır 5, altyapı 8; UI 8'i kullanılabilir göstermemeli. Non-Es bir kez, Es tekrar serbest. Halka adımı görsel animasyonla ilerlemez. Kaydet gerçek değişiklik, Vazgeç düzeni geri alır; Plak açma anlık kalıcı tüketimdir, geri dönmek iade etmez. Sürükle-bırak ve önizleme öneri, tek yol değil.
- İblis: Kıvılcım, Yarık, Patlama, Kanatma, Yankı, Açlık, Es; isabet eden saldırı ile adım, uygun Vurgu isabeti Çakışma. Gerçek katalog/modifier. İnsan: Nefes, Duruş, Okuma, Soğukkanlılık, Es. Başarılı/kusursuz Parry, gerçek/son anda kaçınma, kazanılan/ezici Clash; Kanlı Kabul, gardla karşılama, berabere Clash, başarısız Parry ve tehditsiz Dash ilerletmez. Aynı eylem tek doğal adım. Çakışma temel 1 sn içinde başlayan Vurgu ve gerçek taahhüt; vazgeçme koşulu korunur.
- Uykuda İnsan: 10 geçerli savunma, 7/10 temsili; düzenleme ve yapay Uyandır CTA yok. Form seçimi otomatik uyanış değildir. Mühürlü: zincir/mühür, salt okunur, dizilim korunur, düzenleme/Plak/Kaydet yok; Ebeveynin Mührü gerçek açılım. İkincil yeniden açılmış: normal etki açık, kendi Çakışması kapalı, uygun Çapraz Nabız açık; otomatik zayıflama veya diğer form ağacı açılımı yok. Ayrı ikincil görsel zorunlu değil. Çapraz Nabız temel 1,2 sn/6 sn bekleme kaynakla doğrulanır: Savunma×Saldırı Sarsıntı, Savunma×İyileşme/Tempo Kabuk, İyileşme×Saldırı Kan Bağı, Tempo×Saldırı Sükûnet. Gerçek etkiler ve iki etkin kalp koşulu. Kalp atımı, halka oturma, açılım/mühür/çözülme gerçek geçişte bir kez. Önizleme gameplay simülasyonu değildir.

### 3.8 Form Seçimi — KİM OLACAKSIN?
Büyük şeytan sonrası iki doğa, mevcut giriş metni: “Şeytan yere serildi. Herkes sana bakıyor.” Kalıcı seçim, Çatlak Ayna özel değişim istisnasını ifşa etme, mutlak geri alınamaz yazma. İnsan Kırık Boynuz — Ritimli Vuruşlar, Genişletilmiş Parry, Adım, İstikrarlı Tempo, Şeytan Kalesi, BOYNUZU KIR. İblis Kana Teslim — Hızlanan Zincir Kombo, Kanlı Kabul (Parry yerine), Gölge Atılması, Hızlı Tempo Akışı (görseldeki Güçlü Tempo Patlaması düzeltilecek), İnsan Krallığı, KANINA TESLİM OL. Aynı yüz/beden/saç/gerçek silah; iki doğanın eşit görsel gücü, ahlaki etiket yok. İki kalp merkez, başlangıçta aday yok; hover yalnız önizleme. İlk girdi aday, ikinci ayrı bilinçli onay/Vazgeç; istemsiz çift tıklama kalıcı seçim yapmaz. Gerçek form, rota, HUD, perk ve kalp eşgüdümü; animasyon atlama çift kayıt oluşturmaz.

## 4. Faz 3.1–3.3 — menü, diyalog ve hikâye

### 4.1 Dinamik ana menüler
Karma/İnsan/İblis aynı kompozisyon: sol navigasyon, sağ Edge, gotik katedral ve tutulma. Gerçek seçenekler Oyuna Başla, Nasıl Oynanır, Ayarlar, Çıkış; mevcut davranış ve save seçimi korunur. Form durumu kayıttan, yoksa Karma. Logo geometrisi sabit, enerji form bazlı. Karma mor ve iki çözülmemiş doğa, İnsan gümüş-cyan ve kırık boynuz (daha belirgin), İblis kızıl ve sağlam boynuzlar. Gümüş-beyaz saç, aynı yüz ve fizik. Arka plan/karakter/ön plan/FX/logo/navigasyon bağımsız katman; tek videoya gömülü UI değil. Hareketli pelerin/saç, tutulma, geçici hayalet yankı ve sınırlı parça; navigasyon sakin/okunur. Müzik form motifleri öneri, kayıt değişiminde kontrollü geçiş. Yeni menü seçenekleri veya save işlemleri icat etme.

### 4.2 Diyalog ailesi (beş sunum, tek ortak diyalog sistemi)
| Tür | Görsel ve davranış |
|---|---|
| Gündelik | Ebe örneği; kompakt panel, portre/isim ve gerçek replik; HUD/çevre önceliği. |
| Gümüş | Elyra örneği; anı, gümüş çerçeve, gerçek ifade ve çift hançer kimliği; sahte görev/ilişki verisi yok. |
| Altın | Lilith örneği; dönüm noktası, altın odak; kısa repliğe gereksiz büyük panel yok. |
| Romantik | Ametist vurgu, ilk aday ve ayrı bilinçli onay; gerçek seçenek ve gizli ilişkiyi ifşa etme. Görseldeki altın dekor yazılı mor önerinin yerine geçmez. |
| Savaş içi kısa | Küçük portresiz balon, konuşan NPC'yi takip eder; savaş HUD/telegraf üst öncelik, gerçek olay ve süre. |

Aynı veri kaynağı ve ortak görünüm bileşeni, beş ayrı diyalog motoru değil. NPC olay/ilişki gizliliği, romantizm isteğe bağlı, gerçek replik ve seçenek. Portre gerçek karakter kimliğine bağlı. Yeni kanonik replik, görünür gizli puan veya ilişki barı yok. Metin uzunluğu ve odak/atlama gerçek kuralla doğrulanır.

### 4.3 Saniye Anı — Heroine / Demon King
Aynı geçmiş anı ve aynı doğum odası: kapı, gotik pencere, beşik, yatak, Ebe'nin donmuş iskelet elleri. İki ebeveynin bakışı, ayrı atmosfer. Heroine olgun kadın, gümüş saç, fildişi-gümüş zırh, bordo ve altın hale. Demon King olgun asil kral, sağlam boynuz, obsidyen zırh, kızıl pelerin; baba tarafında halkın donmuş anı parçaları, fiziksel ek düşman değil. Gerçek otomatik altyazı ve mevcut koşullu replikler; örnek “Onlara dokunmadın. Halkım için. Senin için bile.” tek koşul, tüm durumlara sabitlenmez. Duran saat, kontrollü parçalar, aynı mekân/çıpalar. Combat HUD ve gerçek olay sınırları kaynakta doğrulanır.

### 4.4 Pencere — iki ebeveyn
Beş Yük ve gerçek savaş sonrası açıklık; oyuncu kontrolü sürer. Ağır saldırı veya bekleme ile mevcut karar, modal Öldür/Bırak ekranı eklenmez. Ebeveyn zayıflığı/arena çözümleri mevcut set-piece ve telegrafla uyumlu. İlk ebeveyn açıklıkta öldürülürse ikinci karar paneli atlanır, diğer ebeveyn odası eklenir; ikinci ebeveynin Pencere sonucu dalı değiştirmez. Görseldeki kırık platformu yeni düşme/tehlike mekaniğine dönüştürme. Gerçek form ve silah kimliği, model/kemik/animasyon korunur.

### 4.5 İkinci Büyük Karar — iki rota
Tek Edge, iki sembolik yol; karşı ebeveyn yansıması fiziksel NPC değil. Eşit görsel ağırlık, seçim ve ayrı onay, ikinci seçime gerçek tıklama. İlk ebeveyn öldürüldüyse yukarıdaki Pencere kuralı. Bırak seçeneği otomatik iyi son gibi aydınlatılmaz. Mevcut iki Türkçe seçenek ve kaynak repliği değişmez.

İnsan rotası: **DEMON KING DÜŞTÜ**; ANNENİ DE ÖLDÜR / BIRAK, GİT. Metin:
> “Annen seni benden kaçırdı. Haklıydı. Kahraman partisi yalnız beni değil, halkımın çocuklarını da yakacaktı; o bunu görünce kılıcını onlara çevirdi. Ben seni bir silah olarak yetiştirmek istedim. O, seçebilmeni istedi.”
>
> Krallık hâlâ onun yalanına inanıyor. Annen orada, sarayda.

İblis rotası: **HEROINE DÜŞTÜ**; BABANI DA ÖLDÜR / KALEYE DÖNME. Metin:
> “Seni ondan kaçırdım ki kimsenin silahı olma. Bak... yine de birinin kılıcı oldun.”
>
> Kral kadrosu yerde. Baban kalede seni bekliyor: varisini, silahını.

Görsel uyarı “Bu seçim geri alınamaz.” ikinci karar bağlamında. Form seçimi ile karıştırılmaz. Mevcut `StoryPanelUI` iki tıklama ve etiket yenileme davranışı; ayrı bilinçli onay tasarımı uygulama önerisidir, callback bir kez, veri değişimi yalnız gerçek karar anında.

### 4.6 Reddedilen Yarı — iki rota
ZAMAN DURDU başlığı, aşağıdaki mevcut anlatım ve tek **Devam**. Oyuncu solda, karşısında reddedilen aynı Edge sağda. İnsan: siyah-gümüş, kırık boynuz ve cyan; İblis: tam boynuz, kızıl göz/organik zırh ve kızıl pelerin. Aynı yüz/yaş/fizik/ölçek; canavara dönüşüm, üçüncü kopya, form seçimi veya ahlaki üstünlük yok. Kırılmış Yansıma: kesintisiz dairesel reflektif obsidyen, gotik kemer, gümüş-cyan/kızıl tutulma, durmuş saat, merkez astral kırık. Aynı kompozisyon, rolleri ve enerji tarafını gerçekten değiştir. Yoğun kırılma açılışta kısa; yüz/arayüz ve saldırı işareti korunur. Görseldeki dekoratif logo ve “Reddedilen Yarı: …” alt başlığı gerçek UI zorunluluğu değil; yalnız mevcut başlık/metin/Devam. Boss barı girişte yok, normal savaş başladığında gösterilir. Kamera gameplay'e dönme önerisi mevcut akışı geciktirmez.

İnsan rotası — Reddedilen İblis:
> Kılıcın havada kaldı. Rüzgâr durdu, alevler dondu. Karşında biri duruyor: boynuzları kırılmamış, gözleri kızıl. Reddettiğin yarın.

İblis rotası — Reddedilen İnsan:
> Kan damlası yere düşmeden durdu. Zaman nefesini tuttu. Karşında biri duruyor: kırık boynuzlu, gümüş zırhlı, gözlerinde senin bir zamanki korkun. Reddettiğin yarın.

Savaş: Reddedilen İblis saldırgan (Gölge Atılması, Kanlı Kabul, hızlanan zincir); İnsan kontrollü (Adım, gard/karşılık, gecikmeli vuruş). Oyuncuya uyum ve Yankı Kombosu, ikinci faz %50 HP; devir notundaki önceki kaynak incelemesi, uygulama öncesi yeniden doğrula. Faz II modeli değiştirmek yerine duruş/enerji/yerel yansıma önerisi. OKUYOR/Yankı gerçek saldırı ile karıştırılmasın. Faz replikleri sırasıyla “Kanımı sen döktün. Şimdi tadına bak.” ve “Her darbene bir cevabım var.”

### 4.7 Dört Kader — hikâye sonları
Doğrulanan `RouteFlow.cs`: final boss odası temizlenince `routeSecondChoice == KillOther` ise Kill metni, değilse Spare; `StoryPanelUI.ShowMessage(..., "Son", finish)`. Son ekranı gerçek olaydan önce açılmaz. Tek **Son** düğmesi; ödül, istatistik, New Game+, iyi/kötü son etiketi, ek navigasyon, son sıralaması yok. Kullanıcı istediği kadar okur; otomatik kapanmaz. Dört farklı kompozisyon, aynı tipografi/altın çerçeve, okunur anlatı paneli. Gerçek metinler `RouteChapter.asset` ile `RouteChapterSetup.cs` eşleşiyor. Aşağıdaki mezar/saray/taht/kale ve çevre, sahne/ışık/müzik önerisidir; ek kanonik olay ilanı değildir.

#### Kimsenin Çocuğu — İnsan / KillOther (konsept 9,5/10)
> İki ebeveynini de kendi elinle gömdün. İnsanlar seni kahraman diye anıyor, ama bunu yüksek sesle söylemeye kimse cesaret edemiyor. Kırık boynuzlarının yerinde artık yalnız sessizlik var.

Tek İnsan Edge, iki mezar arasında. Baba koyu obsidyen/boynuzlu taç, anne gümüş/kırık altın hale; çiçekler korunur. Yıkık gotik anıt avlusu, soğuk sis, gece ve sönmekte olan gümüş tutulma. Zafer coşkusu değil yalnızlık ve vakar; kılıç enerjisi daha sönük. Köşe logosu zorunlu değil. Hafif sis/rüzgâr, seyrek melankolik müzik önerisi.

#### Seçilmiş Yol — İnsan / SpareOther (9,8/10)
> Annen saraydan çıkıp sana baktı; ne af diledi ne açıklama yaptı. Sen de sormadın. İnsan olmayı seçtin; bunun ne demek olduğunu artık sen belirleyeceksin.

Saray avlusu, Heroine sol tarafta uzakta, Edge ön planda açık ufka dönük; affetme veya sarılma yok. Gümüş, solgun altın, şafak ve dağlar; duygusal mesafe. Hafif saç/pelerin ve dağılan sis; piyano/yaylı önerisi. Kırık boynuz daha belirgin; metin ve Son dışında fazladan kontrol yok.

#### Kimsenin Silahı — İblis / KillOther (9,6/10)
> Babanın tahtı boş, annenin mezarı isimsiz. Artık seni kullanacak kimse kalmadı. Kanına teslim oldun; ama efendisi yine sensin.

Tek İblis Edge, boş tahtın önünde ama tahta yönelmemiş, kırık zincirler ve yerde bırakılan taç; taç giyme yok. Obsidyen ve koyu kızıl, solgun altın, sönümlenen közler. Kılıç/zırh enerjisi konseptten daha düşük/yavaş. Logo zorunlu değil. Derin çello ve ölçülü koro, zafer marşı değil.

#### Varis — İblis / SpareOther (9,9/10)
> Kaleye dönmedin, ama kalenin kapıları senin için hep açık kalacak. Babanın istediği silah olmadın; onun korktuğu şey oldun: kendi kararını veren bir iblis.

Tek İblis Edge dışarıda yüksek yol üzerinde; solda yaşayan, sağlam kale ve açık kapılar, sağda uzak ufuk. Baba fiziksel olarak görünmez, Edge geri dönmez. Kızıl-mor alacakaranlık, altın kapı ışığı. Gurur ve özgür irade; pelerin ve kızıl nabız ölçülü. Derin yaylı, ölçülü koro ve açık melodik tema. Dört son birbirinin basit renk varyantı değil; eşit arayüz hiyerarşisi.

## 5. Faz 3.4–3.8 — kapanış kararları

Tüm ana konsept grupları tamamlandı; bu, alt sekmelerin tamamının ayrı görseli veya runtime uygulaması anlamına gelmez. Örnek istatistik, tuş, sayaç, NPC yerleşimi ve efektler gerçek kod/asset doğrulamasına tabidir. Faz 3.3 için ek İki Yarı, Tek Kader varyantı görsel referanstır; tek başına yeni form seçimi veya akış değişikliği yetkisi değildir.

### 5.1 — 3.4 Duraklatma
Savaş: Mevcut Koşu, Mühürdar Armağanları ve Olgunluk; seçili armağanın gerçek açıklaması, bağımsız kaydırma. Hub: yalnız mevcut form/can ve dört eylem (Devam Et, Ayarlar, Kontroller, Ana Menü). Gerçek duraklatma, Esc geri, koşuyu terk için kritik onay; normal kayıt davranışı korunur. Görseldeki örnek üst HUD gerçek HUD sözleşmesini geçersiz kılmaz.

### 5.2 — 3.5 Ayarlar ve Kontroller
Dört sekme: Görüntü, Ses, Oynanış, Kontroller. Sol bağımsız kaydırma, sağ bağlamsal önizleme, sabit footer; varsayılana dönüş sekme kapsamına göre onaylı. Görüntü: pencere modu, çözünürlük, VSync, FPS sınırı, grafik kalite. Ses: ana/efekt/müzik, kendi savaş, düşman, ortam ve mermi; arka planda sessiz. Oynanış: sarsıntı, parlama, neon/glitch, hitstop, sinematik yoğunluk, hasar sayıları ve menzil seçenekleri; gerçek kaynakla uyumlu olanlar. Kontroller: gerçek action binding, yeniden atama, çakışma, Esc iptal, sabit tuş. Önizlemeler üretim state'ini değiştirmez; desteklenmeyen seçenek gösterilmez. Kritik ekran değişiminde güvenli geri dönüş önerisi; ayarlar kayda ve pause sahipliğine uygun.

### 5.3 — 3.6 Öğretici
DENE temel savaş (Parry 3/3 örneği), Ayaz sekiz form eğitimi, Ölçü/Vurgu (Karşılık örneği), tamamlanma geribildirimi. Gerçek eylem sonucu ve gerçek input gösterilir; yankı zarar ve ödül üretmez; eğitim çıkışı, sonraki alıştırma ve tamamlandı olayı bir kez. Eğitim ile gerçek karşılaşma ayrı. Konseptlerde E/Q ve HUD konumu farklılıkları mevcut; kaynak binding ve Faz 1 HUD öncelikli. Vurgu otomatik, Es ve gerçek kalıp korunur.

### 5.4 — 3.7 Ortak UI sistemi
Altı pafta: panel/çerçeve (ana, alt, anlatı, kompakt, başarı, kritik), düğmeler/kontroller (normal, hover, odak, seçili, basılı, devre dışı, kilitli), tooltip/bilgi kartları, modal/onay (standart, kritik, maliyet, engel, hikâye), bildirim/durum/ilerleme, glitch/displacement. Modüler kenar/köşe, 9-slice uygunluğu uygulamada doğrulanır; etkileşim ve semantik renk metin/ikonla desteklenir. Bildirimler gerçek event ve gerçek süre; modal kritik varsayılanı güvenli Vazgeç. Efekt aileleri: astral kırılma, displacement, zamansal yankı, enerji akışı, kristal parçalanma, rezonans. Ambient/Interaction/Event/Cinematic yoğunluk, kontrollü başlangıç-gelişme-zirve-sönüm. Ayarlara bağlı azaltma ve okunabilirlik. Paftalar üretime hazır kesilmiş sprite veya atlas değildir.

### 5.5 — 3.8 Developer Mode
Sabit dokuz kategori: Genel, Karakter, Savaş, Düşmanlar, Bosslar, İlerleme, Dünya/Hikâye, Asset Lab, Telemetri. Üst sandbox/build/FPS, sol navigasyon, sağ inspector, merkezi gerçek arena/Hub, ortak zaman kontrolü ve filtrelenebilir olay kaydı. HUD yalnız normal sahne koşulunda; Faz 1 sözleşmesi öncelikli. F12 benzeri geliştirici kısayolu, release erişimi kapalı; normal kayıt kopyası veya bağımsız profil, mutasyondan önce yalıtım. Ayrı sandbox arena değil, gerçek odalar. Asset Lab ayrıca ayrı laboratuvar sahnesi olabilir. Kaynak: [onaylı altı karar](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Docs/design/developer-mode-tasarim-kararlari-2026-12-07.md).

- **3.8.1 Genel:** test profili, seed, arena, form, test build'i, olay kaydı, açık izolasyon, dışa aktarım ve güvenli çıkış. Kaydı ve üretim assetini otomatik değiştirme. Test build'i kavramı yapılandırma snapshot'ı, Unity executable build ile karıştırılmaz.
- **3.8.2 Karakter/Savaş:** can/gard/form/hareket/etki; Tempo T0–T3 ve ayrı T4 taşma; silah, savunma, Ölçü, Nabız, canlı dengeleme. Orijinal/uygulanan/bekleyen değer ayrımı, doğrulanmış tip güvenli adaptör, geri alma. Gerçek collider, hitbox, saldırı alanı ve nişan vektörü; siluet yalnız takip görseli. Zaman kontrolü pause/hitstop ile sahiplik uyumu; tek adım doğrulanana dek etkin sayılmaz. Silah kuşanma kayıt etkisi yalıtılır. Değişiklik mevcut saldırı snapshot'ını bozmadan sonraki saldırıda uygulanır (öneri).
- **3.8.3 Düşman/Boss:** gerçek katalog, spawn, seçme, kaldırma, can, AI, mevcut/olası sonraki hamle, tehdit rezervasyonu. Gerçek geometri; slash temel örnek 420/160/550 ms, runtime değerleri ayrı. Savunma uygunluğu başarı garantisi değil. CombatDirector bütçesi korunur; zorlanmış test etiketlenir. Boss faz geçişi gerçek zincir, can dışında diğer koşullar; kaldırmada tehdit/rezervasyon/sayaç temizliği, ödül/XP/oda etkileri yalıtılır. Aynı seed tam determinizm garantisi değildir.
- **3.8.4 İlerleme/Dünya:** koşu ve kalıcı kaynak ayrımı; gerçek envanter, Demirci/Yemin, perk, Nabız, Mühürdar; NPC/ilişki/yoldaş/rota/sonlar. Demirci normal/sabit zar ve salt sonuç önizlemesi ayrı; zar [0,1), hedef mevcut +1, taş başına +10 yüzde puanı, hedef +9 ve üzeri seviye kaybı ve nadirlik tabanı; gerçek maliyet/uygunluk koddan. Salt önizleme kaynak harcamaz. Mühürdar üst olgunluk 3; mevcut Nabız üst sınırı 5 (gelecek 8 tasarımından ayrı). Ortak form XP, ayrı perk kitapları; ilişki puanı, anı, görev şartı. Hikâye görsel önizleme gerçek callback çalıştırmaz; mekanik test gerçek geçiş zincirini kullanır.
- **3.8.5 Telemetri/Asset Lab:** canlı/capture/benchmark; unscaled kare süresi, P50/P95/P99/maksimum; 10 sn geçmiş ve hedef bütçe, gerçek CPU/GPU, Unity bellek/render sayaçları, eksik veri Ölçülemedi; grafik belleği toplam donanım VRAM değildir. Benchmark build, seed, arena, çözünürlük, ayarlar, donanım ve ölçüm yükü ile kaydedilir. Savaş birincil olayları çift sayılmaz. Savaş Okuyucu gerçek koşu/kalıcı profil, n/(n+20) ağırlık, arketip ve karşı taktik; normal kalıcı profil korunur. RunReplayLog mevcut 64 oda ve 4096 olay sınırı; zamanlı olay kaydı tam girdi replay değildir. Önce dışa aktarım, sonra doğrulanmış input replay ve sapma raporu. Asset Lab model, materyal, animasyon, VFX, SFX, UI; mevcut Editor Asset Studio yeniden kullanılır, runtime adaptör ayrı, yayın build'ine Editor kodu taşınmaz.

### 5.6 — Açık teknik işler
K/M ayrı hat: K01–K63 ve M01–M23 korunur; otomatik test manuel kabul değildir. K11 askıya alma erteli, K53 yayın öncesi lisans; M19 Elyra kök neden, M05 Şövalye/Heroine, M12/M18 temas/klip, M23 koşu süresi, açık denge ve ekran oranları. Yeni konseptler bunları çözmüş sayılmaz. Önce güncel SHA ve gap analizi, sonra kullanıcı tarafından yetkilendirilen uygulama paketleri. Runtime araçları, gerçek sprite üretimi, animasyon, testler ve Unity build henüz yapılmadı.

## 6. Uygulama için varlık / mimari matrisi (öneri)

| Ortak alan | Tek bileşen veya varlık ailesi |
|---|---|
| UI kabuğu | Kart, sekme, sabit CTA, scroll, focus, filtre, tooltip, kaynak ve onay |
| Oyun içi HUD | Can (3 varyant), özgün Tempo kılıcı, Nabız, Ölçü, gerçek boss ve bağlamsal göstergeler |
| İkon kütüphanesi | Kalıcı ID eşya/silah (16 eksik silah ikonu), Altı Mühür, Mühürdar, armağan, Yemin, eylem/Vurgu, Nabız jetonları ve Es, nadirlik, gerçek kilit ve Ebeveynin Mührü |
| Karakter | Aynı Edge 3 form, gerçek Elyra/Lilith/Ebe, Heroine ve Demon King; gerçek model/portre kimliği |
| Anlatım | Ortak dialog ailesi, StoryPanel mesaj/karar/son, ayrı gerçek savaş altyazısı ve Pencere |
| Hareket / VFX | Form bazlı materyal, kalp atımı, mühür, portal, terazi, parşömen, geçiş, sınırlı astral displacement |
| Ses | Mevcut kullanıcı müziği/Parry korunur; form/portal/armağan/yankı/kalp/final motifleri öneri |

Gerçek veri ve UI presentation ayrımı: mevcut model/service state tek doğruluk kaynağı; görsel event/callback işleyişi değişiklik yapmaz. Asenkron animasyonda eski seçime bağlı callback iptal edilir. Gerçek asset, sprite atlas ve çözünürlük, render/bellek maliyeti hedefleri uygulamada profillenir; henüz ölçüm yok.

## 7. Kabul planı (testler henüz çalıştırılmadı)

- [ ] Her UI görünümü gerçek 1920×1080 ve diğer oranlar; okunur Türkçe, uzun metin, klavye odağı/gerçek input; kaydırma bağımsız, sabit CTA; HUD çakışması yok.
- [ ] Tempo kademe/dolum/sayı düşüşü ve reset, Can current/max ve form değişimi, gerçek Nabız kapasite ve sıradaki jeton, Ölçü üç bağımsız kalıp, aktif yetenek/yoldaş yalnız geçerli durumda. Boss faz elması ve gerçek HP, HUD normal savaşta boss barı yok.
- [ ] Altı Mühür gerçek puan/kilit; plan/favori/filtre/zoom/uzmanlaşma; gerçek perk alım koşulları. Dükkan stok, sınırsız stok, yetersiz altın, bakiye ve işlem; malzemede radar yok. Demirci gerçek başarı/başarısızlık, malzeme ve seviye kaybı, Uyandır/Yemin. Envanter kuşanma ve aday farkı, sınırsız Heybe, stat gerçek kaynak.
- [ ] Kapı gerçek yakınlık/Tempo bilgi eşiği/kilit; kazanım doğru oda; Ön-Tempo istisnası; pause ve Olgunluk tutarlı. Kalıp Defteri gerçek silah/Es/Vurgu/input, önizleme izolasyonu. TempoPedia keşif/gösterildi/öğrenildi, spoiler, arama ve boş durum.
- [ ] Donan Saniye yeni/eski tehdit, manuel/otomatik, gerçek freeze ve geri dönüş, DENE ayrı ve ödül izolasyonu. Rapor gerçek XP, nominal/engellenen/gerçek kayıp, seviye, azami, ayrı puan; gerçek loot/telemetri, doğru oran ve hata yok durumları.
- [ ] Nabız tüm durumlar, 3/5 ve gelecekte 8, Es tekrar ve diğerleri tek, Kaydet/Vazgeç, Plak tüketimi kalıcı, gerçek adım/Çakışma/dinlenme/Çapraz Nabız; ikincil normal etki ve mühürlü düzenleme yasağı; önizleme izolasyonu.
- [ ] Form aday/iptal/ayrı onay, yanlış çift tık, atlama, gerçek kayıt/rota/kalp/uyanış/perk; reload ve Çatlak Ayna. Ana menü üç save formu, doğru geçiş, logo/FX/input, kaydı değiştirmeme.
- [ ] Diyalog beş tür, gerçek metin/portre, gizli ilişki/spoiler, gerçek onay, savaş balonu telegrafı örtmez. Saniye Anı otomatik altyazı ve iki ebeveyn; Pencere ağır saldırı veya bekleme, gerçek oyuncu kontrolü; ikinci karar atlama/iki aşama ve bir kez callback.
- [ ] Reddedilen Yarı her rota tek Devam, girişte savaş HUD yok, normal savaşa doğru dönüş. Dört son gerçek KillOther/SpareOther × form; tam Türkçe metin ve tek Son, erken açılma/yanlış son/otomatik kapanma yok.
- [ ] Menü/sekme/hover/atlama/geri/pause, kapalı UI'da tween/abonelik yok, gerçek event tekrar etmez; p50/p95 ve render maliyeti. Gerçek Unity build, smoke, mevcut Omurga/Overhaul senaryoları + manuel kabul. K/M raporlarını koru; test edilmemiş sonucu PASS yazma.

- [ ] Savaş/Hub pause gerçek durum, dört ayar sekmesi ve input yeniden atama; önizleme ve varsayılanların güvenliği; DENE/Ayaz/Ölçü ve tamamlanma gerçek olaylar.
- [ ] Ortak altı UI paftasının modüler uygulanması, focus/disabled/locked, modal, bildirim ve yoğunluk; gerçek ekran oranları ve erişilebilirlik.
- [ ] Developer Mode normal save/asset izolasyonu, release kilidi, gerçek state, güvenli reset, gerçek geometri ve zaman sahipliği; demirci salt önizleme, gerçek rota, ölçüm doğruluğu, sınırlı tampon ve replay doğrulama. Asset Lab üretim varlıklarını yazmaz.

## 8. Kaynaklar ve devam

Aşağıdaki iki özgün repo belgesi, bu bütünleştirmedeki özetlerin ayrıntılı doğruluk kaynağıdır. Tam dosya kopyası olarak arşive eklenmedi; sabit commit bağlantıları korunmuştur:
- [Faz 1 UI yeniden tasarım günlüğü](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Docs/design/ui-yeniden-tasarim-gunlugu-2026-12-09.md) — özellikle §3, §10–12.
- [Faz 2 kapanışı ve uygulama şartnamesi](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Docs/design/ui-faz-2-kapanis-ve-uygulama-sartnamesi-2026-12-10.md) — sekiz grup ve açık Faz 3 yol haritası.
- [RouteFlow.cs](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Assets/_Project/Scripts/Core/RouteFlow.cs), [RouteChapterSetup.cs](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Assets/_Project/Scripts/Editor/RouteChapterSetup.cs), [RouteChapter.asset](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Assets/_Project/Resources/RouteChapter.asset), [StoryPanelUI.cs](https://github.com/Baglare/TempoBlade/blob/26a59d0f38b32c556dd1fb2334ae7a7e649c9d1f/Assets/_Project/Scripts/UI/StoryPanelUI.cs) — bu sohbette doğrulanan hikâye koşulları/metinleri.
- [K nihai durum](https://github.com/Baglare/TempoBlade/blob/5c21e4de/Docs/design/kaynak-kod-inceleme-nihai-durum-2026-12-09.md) — önceki devirde kayıtlı rapor; bu arşiv için yeni test çalıştırılmadı.
- [TempoBlade Plan 2](https://chatgpt.com/c/6b170424-79a0-83ea-926f-ef598cac1a1b) ve arşiv içindeki tarihsel devir notu. Devir notunun 4/6 sayacı ve Reddedilen Yarı üretim bekliyor durumu tarihseldir; bu belge ile güncellendi.

**Devam talimatı:** “Devam” tasarım adımıdır; otomatik Git/Unity uygulaması değildir. Faz 1–3 konsept aşaması kapandı; sıradaki adım salt okunur uygulama gap analizi. Kabul edilen konseptin kendisi runtime UI asseti veya bitmiş uygulama değildir. Şartnameyi ve arşivi ayrı tut; kullanıcı açıkça uygulama isterse tek Türkçe Claude Code görevi hazırla ve güncel dalı tekrar doğrula.
