# TempoBlade — UI yeniden tasarım günlüğü ve devam noktası
**Tarih:** 2026-12-09  
**Durum:** Tasarım çalışması sürüyor; 7/12 ana ekran konsepti kabul edildi. Uygulama emri değildir.  
**Hedef dal:** feature/combat-v3

Bu belge, TempoBlade Plan 2 sohbetinde yapılan UI görüşmelerinin kalıcı devam kaydıdır. Kullanıcının açık kararları, tasarımsal kabul edilen konseptler, öneriler ve bekleyen işler ayrıdır. Görsellerden çıkan temsili değerler kanon veya yeni mekanik değildir. Mevcut kaynak kodu ve onaylı tasarım belgeleri mekaniklerin doğruluk kaynağıdır.

## 1. Çalışma yöntemi ve kapsam

- Önce ekranları tasarla, kullanıcıyla değerlendir, kararları kaydet. Sonra K görevi tamamlandıktan sonra M01–M23 ve UI işlerini bütünleşik bir uygulama planına dönüştür.
- Şu an yalnızca konsept ve dokümantasyon; Unity kodu/assetleri, ekonomi, savaş, kayıt sistemi veya mevcut çalışma ağaçları değiştirilmeyecek.
- K görevi ile UI tasarımı paralel ilerleyebilir fakat aynı anda UI uygulaması başlatılmaz. Claude yerelde uygulayıcıdır; bu sohbet tasarım/inceleme ve tek bütünleşik görev promptu içindir.
- Nihai görsel referanslar tek ekran, 16:9 (1920×1080 hedefi); kolajlar yalnızca sanat yönü içindir. Bir ekranı üret, değerlendir, ardından sıradakine geç. Görsel araç önceki ekranı tekrar ederse bağımsız yeni görsel sohbeti kullan; ilgili kaynak ekran görüntüsü ve yalnızca ilgili referansı yükle.
- Konseptlerdeki örnek sayılar, isimler, görseller, tuşlar, perk bonusları, düşmanlar, silahlar ve NPC kimlikleri bağlayıcı değildir. Gerçek veri/asset/atanmış input kullanılır. Uygulanabilirlik, performans ve okunabilirlik Unity'de doğrulanacak.
- Kullanıcının özgün Tempo çizimi sadece savaş HUD'u içindir. Skill Tree, silah modeli, Demirci, Dükkân veya menü logosuna konulması hatadır. Bu şekilde çıkan görseller reddedilmiştir.
- Görsel üretim sürecinde birinci tur beş ayrı konsept; ikinci tur beş pafta; üçüncü turda tekrarlar ve yanlış referans kullanımı oldu. Üçüncü turun tamamı kabul edilmedi. Sonraki tekil üretimler ve yazılı düzeltmeler bu belgedeki geçerli referanstır.
- Görsel dosyaları bu commit'e eklenmemiştir. Aşağıdaki referans tarifleri ve promptlar konseptleri yeniden oluşturmak için saklanmıştır; görsellerin kendisi önceki sohbetlerde/üretim sohbetinde bulunur.

## 2. Ortak sanat yönü — tasarımsal kabul

**Obsidian Astral Dark Fantasy:** asil, karanlık, seçkin, kırılmış mühür/astral taş temalı. Koyu obsidyen, karartılmış dövme metal, koyu mor cam/yüzeyler, mor enerji damarları. Camgöbeği bilgi/akış; altın önemli seçim/ödül; kırmızı tehlike/iblis; fildişi okunaklı metin. Ağaçların kendi renkleri korunur (Dash camgöbeği, Parry altın, Cadence mor, Overdrive kızıl, İnsan fildişi, İblis kırmızı). Köşeli zarif başlık ve sade gövde yazısı. İnce çatlak, kontrollü glitch, ölçülü ışık/parlama. İkonlar ortak görsel ailede ve ayırt edilebilir. Menüde atmosfer güçlü olabilir; HUD çok daha ölçülü, merkezi savaş alanı açık.

Kaçınılacaklar: genel ortaçağ kahverengi-altın RPG görünümü, neon bilimkurgu, mobil oyun tarzı plastik paneller, her düğmede altın işleme, gereksiz devasa arka plan/dekor, debug yer tutucuları, yoğun metin, gerçekte olmayan mekanik/slot/para birimleri.

### İşlevsel ortak kurallar
- Üç bilgi katmanı: (1) anlık karar için temel bilgi; (2) Obsidian tarzı terim tooltip'i; (3) açılabilir teknik ayrıntılar veya TempoPedia.
- Denge hasarı, Clash, Akort, Açlık, Tempo, Nabız, Olgunluk gibi terimler metin içinde hafif renk/alt çizgi/işaretle belirginleşir. Fare üstünde küçük bağlamsal açıklama, klavye odağıyla da erişim. Bilgi ağırlığına göre tooltip boyutu değişebilir. Uzun açıklama TempoPedia'ya yönlenir. Zincirleme tooltip'lerde kontrolsüz üst üste pencere oluşmaz; tek etkin açıklama veya açık geçiş tercih edilir. Savaşta fareyle nişan/hareketi engelleyen tooltip yok; güvenli menü/duraklatma bağlamı kullanılır.
- Seçim, ana işlem düğmesi ve ilgili maliyet görünür ve sabit; yalnızca ürün/perk/ayrıntı listeleri bağımsız kayar. Mouse wheel duyarlılığı kontrol edilir. Uzun açıklamalar bölümlere ayrılır; metin küçültüp okunmaz hale getirmek yerine detayları katla.
- Renk tek durum göstergesi olmasın: ikon, kontur, işaret, metin birlikte. Klavye erişimi korunur; gamepad desteği mevcutsa uyarlanır, henüz yeni gamepad mekanikleri onaylanmış değildir.
- Türkçe ekran dili, gerçek konfigüre edilmiş tuşlar; örnek kısayollar sabit kabul edilmez.

## 3. Faz 1 — 12 ekranlık konsept planı

| Ekran | Durum | Referans/karar |
|---|---|---|
| Altı Mühür | Tasarımsal kabul | Son tekil 3×2 mühür kartı |
| Bireysel Perk Ağacı | Tasarımsal kabul, bileşik referans | İkinci tur kırık mühür + son tekil ikon/panel + yazılı bilgi hiyerarşisi |
| Normal savaş HUD | Tasarımsal kabul | Kullanıcının bağımsız ürettiği normal savaş görseli, boss HUD yerleşimiyle uyarlanacak |
| Boss savaş HUD | Tasarımsal kabul | Kullanıcının son Kırık Taç Muhafızı temsili görseli |
| Dükkân — malzeme | Tasarımsal kabul | Tekil malzeme ekranı (160712), sabit CTA ve ek satın alma bilgileri |
| Dükkân — silah | Tasarımsal kabul | Tekil silah ekranı (161301), işlevsel terazi ve karşılaştırma |
| Demirci — Döv | Tasarımsal kabul | Tekil Dövümhane ekranı (161958), gerçek veriyle uyarlama |
| Demirci — Uyandır | Tekil konsept bekliyor | Aynı atölye, nadirlik ve açılan katman |
| Demirci — Yemin | Tekil konsept bekliyor | Aynı aile, gerçek Yemin seçimi |
| Envanter — Silahlar | Tekil konsept bekliyor | İkinci tur 3. pafta |
| Envanter — Heybe | Tekil konsept bekliyor | İkonlu sekmeli görünüm |
| Envanter — İstatistikler | Tekil konsept bekliyor | Karakter/gerçek build bilgileri |

7/12 tasarımsal kabul, **uygulama/oynanış kabulü değildir**. Can göstergesinin üç varyantı ayrıca tasarımsal kabul gördü (12 ana ekran sayısına dahil değil). Sonraki adım: Demirci — Uyandır, sonra Yemin ve Envanter'in üç görünümü. HUD'da Can ve Tempo amblemlerinin ortak ölçek dengesi ileride tekrar ele alınacak (kullanıcı kararı).

### 3.1 Altı Mühür — genel seçim
- Mevcut 3×2 kart düzeni: Dash, Parry, Cadence, Overdrive, İnsan, İblis. Her birinin kendi kırılmış dairesel mührü ve simgesi, ağaç seviyesi, kullanılabilir perk puanı, uzmanlaşma ve kilit durumları. Yeni erişim işareti yalnızca gerçekten geçerliyse.
- İnsan/İblis açılmamışsa kilitli; kilit gerekçesi mevcut form ilerlemesine bağlı. Örnek ekran seviyeleri Dash 8, Parry 10, Cadence 13, Overdrive 12, İnsan/İblis 0; yalnızca referans verisi, gerçek değerler dinamik.
- Son tekil kabul edilen görselde renkli üç parça taş mühürler, seçili Parry altın çerçeve, koyu gotik arka plan. Diğer üretilen tek çember/Tempo kılıç amblemli genel görünümler geçerli değil.
- Tekil ağaçlara giriş ve geri dönüş korunur. Puanlar ağaç başına; sahte global harcanabilir kaynak oluşturulmaz.

### 3.2 Bireysel Perk Ağacı
- Genel seçimden ayrı ekran. Ortada büyük fiziksel üç parçalı obsidyen mühür, mevcut düğüm geometrisi ve bağlantıları; Parry örneğinde Düellocu/Ayna/Çelik dalları ve merkezî temel perkler. Mevcut düğümleri konvansiyonel lineer ağaca dönüştürme veya görsel örnekteki az sayıda düğümle değiştirme.
- Sol panel kısa: altı ağaç arası hızlı geçiş, seviye/XP/puan, uzmanlaşma, arama ve filtre (durum/tür), plan ve favori erişimi. Büyük dekoratif amblem ve uzun tekrar eden açıklama alanı küçültülür.
- Merkezde seçim, açık/erişilebilir/kilitli/satın alınmış, seçili/planlı/favori durumları ayrışır. Dallara özgü işaret ve kontrollü renk; zoom/pan ve sığdırma korunur. Dal karşılaştırması, plan, favori, sıfırlama/uzmanlaşma kaldırma ve geri işlevleri mevcut kurallarla sürer. Kısayol açıklamaları gerekirse katlanır.
- Sağ panel: perk adı, tür, dal; görsel/gerçek kısa animasyon önizlemesi varsa; kısa etki; puan maliyeti; gerçek önkoşullar ve sağlanma durumları; açılabilir teknik detay; sabit satın al/geliştir CTA; plan/favori ikincil eylemleri. Önizleme olmayan yerde uydurma animasyon gereksinimi yok.
- Gerçek örnek İrade (Parry, Büyük Perk, Ayna, 2 puan): sonraki saldırı girdisiyle saklanan mermi hedeflenen yöne salınır; yansıtma yönü dinamik animasyona uyarlanır. Önkoşulları gerçek veriden al (temel perk koşulları, Donmuş Mermi, Ayna). Görsellerdeki Mükemmel Karşılık ve yüzdelik bonuslar kanon değildir. Durum/puan çift tıkla satın alma K24'te zaten kabul edilmiş; undo veya satın alma öncesi zorunlu plan onayı eklenmez.
- Son tekil Perk Ağacı görselinden ikonlar, panel estetiği, illüstrasyon; ikinci turdan ayrı taş parçaları; yazılı prototipten bilgi hiyerarşisi alınır. Tooltip sabit açıklama kutusu değil, terim üzerine gelince açılan bağlamsal pencere.

### 3.3 Savaş HUD — ortak ve normal karşılaşma
**Kullanıcının kesin kararı:** çok önceden kendi tasarladığı Tempo panelinin mantığı, silueti ve form bazlı kimliği korunacak. HUD'un imza unsuru budur.
- Özgün çizim: solda büyük daire (kademe), dikey kılıç kabzası/sol kanat-boynuz motifleri, sağa uzanan yatay kılıç gövdesi, mavi Tempo içi, kademeleri ayıran organik damarlar, dışta kırmızı/mavi enerji damarları; sol bölüm forma göre değişir. Çizimdeki yeşil şerit eski can sunumunun parçası olarak yeni ayrık can tasarımıyla yeniden ele alınır; özgün Tempo kademeleri korunur. Gösterge fiziksel silah/menü logosu değildir.
- Kullanıcının bağımsız ürettiği normal HUD referansı (2026-12-09, ekran görüntüsü 154128): koyu metal, gümüş kanat/kızıl boynuz, yuvarlak T2 amblemi, mavi dolum, kademe damarları. Çizim yapıştırılmamış, profesyonel yeniden işlenmiş. Bu estetik kabul edildi. Boss varyantındaki sol üst yerleşim nihai ortak düzen.
- Sol üstte Can ve Tempo, ayrı iki gösterge; mavi Tempo ve kırmızı can dolumu. Kademe ve sayısal Tempo net (ör. T2, Tempo: 62; gerçek aralık/değer kaynak koddan). Can için current/max. Forma göre Tempo sol amblemi ayrı görsel varyant. Dekorasyon okunabilirliği boğmasın.
- Alt sol: iki Nabız halkası. İnsan mavi/gümüş, İblis kırmızı/koyu metal (ortak konsept). Gerçek jeton ikonları, dolu/boş/etkin/pasif/mühürlü, bekleme ve sıradaki yuva; kapasite dinamik (mevcut 3–8 yuva). Sayısal mana barına veya sıradan noktalara dönüştürme. Birincil/ikincil/mühürlü durumlar gerçek mekanikten.
- Alt orta: üç ayrı silaha özgü Ölçü kalıbı, yatay yan yana kompakt düzen (boss referansı kabul). Doğum Pençesi örneği Sokul: Atıl → Vuruş, Karşılık: Savuştur → Vuruş, Çelik Cevap: Çarpış → Vuruş. Tamamlanan, sıradaki ve gelecek eylemler net; pasif kalıplar sönük. Eylem ikonları + gerektiğinde gerçek tuş/etiket; V/A/S/Ç gibi harfler tek başına kullanılmaz, harfler sabit klavye ataması değildir. Es notası müzikal es simgesi; uyku/Zzz değil. Kalıplar tek uzun kombo haline getirilmez, otomatik tetik ve mevcut timing kuralları korunur.
- Alt sağ: yalnızca açılmış/mevcutsa aktif silah yeteneği, ikon, gerçek atanmış input (ör. varsayılan Q), uygun durumda cooldown. Çelik Cevap bir Ölçü örneğidir, kendiliğinden aktif yetenek sayılmaz. Gerçek kit verisi kullanılır.
- Yoldaş çağırma/etkileşim ayrı bağlamsal bölgede (alt sağ üstü veya uygun boşluk), yalnızca geçerli durumda. Gerçek yoldaş durumu/portresi varsa kullan. Ödül/öğretici/uyarılar ayrı üst/yan bölgelere; görünürlük ve öncelik sırası, taşma/çakışma yok. Donan Saniye kendi özel akışıyla, sürekli HUD paneli değil.
- Normal savaşta boss barı yok. Minimap, mana/XP barı, tüketilebilir eşya hotbarı, ek aktif yetenek slotları yok. Kamera ve gerçek arena/karakter ölçeği değişmez. Az güçlü düşman ve açık savaş alanı. Çerçeveler ince, arka plan kontrastı yalnızca gerektiği kadar. Mevcut kullanıcıya ait müzik ve Parry SFX korunur.

### 3.4 Boss HUD
- Kullanıcının bağımsız ürettiği boss referansı (2026-12-09, ekran görüntüsü 154737, temsili Kırık Taç Muhafızı): aynı Tempo/Can sol üst, Nabız alt sol, üç ayrı yatay Ölçü kalıbı alt orta, yetenek alt sağ, yoldaş çağırma onun üstünde. Üst merkez boss barı ve iki faz elması, sağ üst kısa faz bildirimi. Bu ortak yerleşim kabul edildi; normal HUD da buna uyarlanır.
- Boss adı, özgün küçük amblem, uzun zarif kırmızı can barı ve gerçek kalan can bilgisi. İki form için iki kırık elmas. Faz I/II veya Faz II/II; mevcut faz parlak, gelecek sönük, tamamlanan ilk faz soluk/işaretli. Referansta ikinci fazda ilk elmasın parlaması hatalıdır; düzeltilecek.
- Faz geçişi sırasında kısa “Faz II — Yeni Biçim” bildirimi. Öneri: bar çerçevesi kısa süre çatlayıp yeniden birleşir. Yeni faz/ek mekanik veya üçüncü faz yok. Boss kimliği, gerçek HP ve model mevcut oyundan.
- HUD konseptlerindeki savaş alanı, karakterler, tuşlar temsili; gerçek izometrik kamera korunur. Okunabilirlik oyun içinde test edilecek.

### 3.5 Can göstergesi — üç varyant tasarımsal kabul (M16)
- Form seçimi öncesinde iki kalp, **bir siyah bir kırmızı**, yin-yang benzeri tek bir sembolde birleşir. Can göstergesi Tempo UI'siyle aynı işçilik ailesinde, siyah-kırmızı çerçeve/organik damar motifleriyle.
- Form seçimi sonrasında seçilen forma göre tek kalp görünür; çerçeve rengi ve motifler seçilen forma uyarlanır. Mühürlenen kalp görünümden çekilir. İki ayrı HP havuzu izlenimi yaratılmaz; mevcut tek can değeri ve kırmızı dolum/current-max gösterimi korunur.
- Önerilen eşleme (kullanıcının renk/form eşlemesi ayrıca açıkça doğrulanmadı): İnsan = siyah kalp, koyu metal, ince gümüş kontur (karanlıkta okunabilir), zarif keskin motif; İblis = kırmızı kalp, damar/boynuz/sivri organik motif; karma = siyah ve kırmızı kenetli kalpler. Mevcut kanondaki eşleme kaynakla doğrulanır, farklıysa ona uyulur.
- Önerilen form seçim animasyonu: kalpler birbirini takip ederek atar; seçilen güçlenir, diğeri kararır ve mühürlenir; yin-yang tek kalbe dönüşür, çerçeve yeniden şekillenir. Sadece seçim anında, sürekli dikkat dağıtmaz. Mekanik değişiklik değil, görsel anlatım.
- Kullanıcının gönderdiği 160036 referansında üç yatay gösterge, anatomik kalpler, kırmızı tek dolum, koyu metal ve forma özgü süslemeler bulunuyor. Üçü tasarımsal olarak kabul edildi ve kullanıcı Can–Tempo boyut dengesini daha sonra yeniden ele almayı istedi. İnsan siyah, İblis kırmızı eşlemesi kabul edilen görselde uygulanmıştır; mevcut oyun kanonuyla çelişirse doğrula. Karma'da yin-yang bütünlüğü biraz daha belirgin olabilir. Siyah kalbin ince gümüş konturu gerçek HUD boyutunda test edilecek. Can ve Tempo ayrı işlev/simge/dolum rengiyle ayırt edilecek. Animasyonlar bölüm 10'da.

### 3.6 Dükkân — malzeme/silah (iki görünüm tasarımsal kabul)
- Eski sorun: terazi büyük alanı kaplıyor; düşük wheel duyarlılığı; ürün seçtikten sonra satın almak için yukarı kaydırma; ikon yok; malzeme seçiliyken ilgisiz silah radarı. Kökten yerleşim değişikliği.
- Sol küçük tüccar kimliği/portresi (gerçek karakter, uydurma Ayna/Arven değil) ve terazi metaforu; ortada kategori/ikonlu ürün listesi, fiyat, kalan stok/sınırsız işareti, uygunluk; sağda seçili ürün illüstrasyonu, kısa açıklama, mevcut cüzdan ve sabit satın al CTA. Liste bağımsız scroll, duyarlılık düzelt. Terazi arka plan veya küçük satın alma animasyonu, ekranın büyük çoğunluğu değil.
- Malzeme örneği Uyanış Özü 600, Ham Demir 40 (sınırsız), Kızıl Cevher 120 (1), Okuma Plağı 650 (1), örnek cüzdan 3319. Gerçek stok/fiyat/işlev verisi kullanılacak; sahte ürünler, satış/takas/çoklu alım gibi mevcut olmayan eylemler eklenmez.
- Silah seçilirse sağ panel gerçek silah görseli, nitelikler ve kuşanılan silahla radar/karşılaştırma; malzeme seçilirse radar yok. Kategori ve filtreler gerçek stokla uyumlu.
- Son referanslar 160712 (malzeme) ve 161301 (silah): aynı tüccar, masa, terazi, obsidyen panel ve altın seçim çerçevesi; bağımsız ürün listesi ve sağda sabit satın alma alanı. İki görünüm kabul edildi. İlk/üçüncü turda yanlış Tempo çizimini silah olarak kullanan örnekler reddedildi.
- Kullanıcı malzeme paneli eklemelerini kabul etti: heybedeki mevcut miktar, kalan stok, fiyat, mevcut altın ve satın alma sonrası hesaplanan bakiye. Malzeme satırları yaklaşık %15–20 daha kompakt olabilir; gerçek okunabilirlik test edilir. Her malzeme tanınabilir özgün siluete sahip olmalı (Uyanış Özü örneği altın çerçeveli astral küre). Kategoriler gerçek çeşitliliğe göre, az ürüne gereksiz sekme açma. Silah/malzeme aynı dükkân sistemi.
- Kullanıcı terazinin daha etkin işlevini açıkça istedi: bir kefede seçilen eşya minyatürü, diğerinde gereken altın, işlem/bakiye/stock durumuna tepki. Başarılı satın almada dengelenir; animasyon ödemeyi geciktirmez. Ayrıntılı durum ve animasyon bölüm 10.
- Silah ekranı: kompakt satırlar, gerçek silah silueti, nadirlik, stok, fiyat, sahip olunan işareti. Sağda seçili silahın kısa açıklaması; kuşanılan camgöbeği, seçili kesik mor radar (Hız, Erişim, Clash, Gard Baskısı, Alan Kontrolü, Akıcılık; gerçek normalize veri), sayısal fark tablosu ve sabit CTA. Öneri: Karşılaştırma / Silah Kimliği sekmeleri; ikincide özgün kit davranışı, aktif yetenek ve açılma koşulları, Ölçü kalıpları; gerçek K20 katalog verisine dayanır. Radar/karşılaştırma bileşeni Envanter ile ortak. Konseptin nadirlik, fiyat, silah modeli ve sayıları bağlayıcı değildir.

### 3.7 Demirci — Döv / Uyandır / Yemin
- Sanat yönü için birinci tur Demirci (havada asılı silah, kırık taş halka, mor enerji ve atölye) çok beğenildi. İkinci tur 2. pafta daha temiz ve mekaniklere yakın. Gerçek seçili silahın modeli/illüstrasyonu; Doğum Pençesi pençe olmalı, genel kılıç veya Tempo çizimi değil.
- Sol/uygun bölgede kaydırılabilir gerçek silah listesi ve işlem geçişi; merkezde silah ve halka; sağda işlem ayrıntıları. Sabit CTA, başarı oranı, gerekli kaynaklar/sahip olunan miktar, eksik kaynak işaretleri. İşlem öncesi/sonrası değerler yalnızca gerçek kit/ekonomi verisi.
- Döv: +seviye, mevcut/sonraki nitelikler ve sınır; Uyandır: nadirlik artışı, açılan gelişim katmanı, yeni sınır; Yemin: mevcut ve seçilebilir silaha özgü Yeminler, koşulları, etkileri, tek seçim kuralları. Akort nadirlikle açılan gelişim katmanı; öneri bağımsız sahte işlem sekmesine dönüştürmemek, mevcut kaynak kodun gerçek akışını korumak.
- Tavlama Taşı ekleme/çıkarma, gerçek taban + bonus → toplam başarı. Örnek mevcut ekran Doğum Pençesi +2 Normal Çelik → Nadir (sınır +5, Akort açılır), %90 taban, 1 taş +%10 → %100, Altın 150/3319, Ham Demir 3/32, Örs Parçası var ve harcanmaz, Tavlama Taşı 0/7. Örnek yalnızca görsel bağlam; mevcut mekanik/ekonomi doğrulanır. Başarısızlık bedeli açık, olmayan nadirlik düşmesi veya başka cezalar icat edilmez.
- Son 161958 Döv referansı tasarımsal kabul: sol kaydırılabilir silah listesi, üst Döv/Uyandır/Yemin sekmeleri, merkezde Doğum Pençesi pençe modeli ve parçalanmış obsidyen halka, sağda +2 → +3, karşılaştırma, taban + taş bonusu = nihai başarı, malzemeler ve sabit ödeme/CTA. Görseldeki Gölge Dilimi, Ağıt Orakları vb. isimler, kritik oranı, +6 sınırı, maliyet ve nadirlikler gerçek veri değildir. Dövümhane başlığı öneridir; NPC unvanı Demirci kalır.
- Öneri: yeterli kaynak ve geçerli işlem net; sınırda gerçek Uyandırma koşuluna yönlendir; CTA devre dışıysa gerekçe; sadece değişen gerçek nitelikler vurgulanır, sahip/gereken miktar etiketleri tutarlı; Örs Parçası harcanmıyorsa gereksinim olarak ayrı belirtilir. Tavlama Taşı sahip olunan ve seçilen miktar görünür, %100'e ulaşıldığında fazladan taş artırımı devre dışı (mevcut kuralla doğrula). Başarısızlık bedeli gerçek veriden. Başarı/başarısızlıkta taş halkası durumuna bağlı animasyon bölüm 10.
- Uyandır ve Yemin tam ekran konseptleri hâlâ bekliyor; sıradaki Uyandır. Aynı atölye ve yerleşim korunacak, işlem türüne göre merkez görsel tepkisi ve sağ içerik değişecek.

### 3.8 Envanter / İstatistikler
- Mevcut I panelindeki çöp adam ve çok uzun kaydırmalı Heybe değişecek. Edge'in gerçek model/portresi, gerçek kuşanılan silahı ve formu; sahte ekipman slotları yok. Tek silah kuşanılır. Zırh, bot, yüzük, ekipman seti, çoklu loadout, envanter kapasitesi uydurulmaz.
- Üç sekme: Silahlar (kuşanılan ve sahip olunan liste, seçili aday, sabit kuşan/karşılaştır CTA, gerçek radar ve nitelik farkları); Heybe (ikonlu malzeme ızgarası/listesi, miktarlar, kategori/filtre, seçili malzeme kısa açıklama; envanter sınırsız kuralı korunur); İstatistikler (Can, Tempo uygun bağlamda, altın, hasar, menzil, saldırı aralığı, çarpanlar, gerçek build özeti).
- Radar gerçek karşılaştırma verisine bağlı, kuşanılan camgöbeği ve seçili kesik mor gibi tutarlı renk/legend; artış/azalış anlamı niteliğe göre (saldırı aralığında düşük değer avantaj olabilir). Örnek Doğum Pençesi +2, Çöken Yıldız, hasar 22, menzil 0,87, aralık 0,48 sn, hasar çarpanı 1,00; örnek ekran değerleri.
- İkinci tur 3. pafta yerleşimi tercih edildi. Üç tekil ekran çizilecek; üretimde gelen üçlü şerit pafta sadece fikir, nihai değil. Gerçek malzeme adları/ikonları; uydurma kaynaklar yok.

## 4. Faz 2 — diğer oyun içi ekranlar (ön kararlar, nihai konsept yok)

- **Mühürdar armağanları / kapı seçimi:** dünya içi üç kapı ve çatlak bağlantı çizgileri korunur, tam ekran sahte seçim menüsü yok. Yakındaki kapıya kısa bilgi kartı; uzak bilgi oda sonu Tempo kademesine göre (T0 tip, T1 Mühürdar, T2 armağan, T3 nadirlik/elit; gerçek kodla doğrula). Örnek Kütle–Dipsiz Kuyu, Kıvılcım–Kızıl Örs, Son Söz–Yankı Korosu. Armağan sonraki oda temizlenince verilir. Kazanım bildirimi kısa, ikonu/etkisi/nadirliği okunur, yoldaş/Ölçü ile çakışmaz. Duraklatılmış görünümde sahip olunan armağanlar ve Olgunluk kırpılmadan, kart/ikon düzeninde gösterilir. Armağan verisini mağaza stokları veya yetenek ağacıyla karıştırma.
- **Kalıp Defteri (K):** gerçek silahın tüm Ölçü kalıpları, eylem ikonları + gerçek tuş, etkiler/hasar/denge/menzil/Tempo, Es notası. Örnek Doğum Pençesi Sokul (Atıl,Vuruş; hasar×1,4, menzil+0,4 saplama), Karşılık (Savuştur,Vuruş; hasar×1,6, denge×2), Çelik Cevap (Çarpış,Vuruş; hasar×1,5, denge×1,5, menzil+0,6, Tempo+3 dönerek savuruş). Bu değerler eski ekran örneği; K20 sonrasında gerçek kit katalog verisi kullanılmalı.
- **Ebe'nin Defteri / TempoPedia (M20):** isim görünür biçimde TempoPedia içersin, Ebe teması korunsun. Mevcut kategori–girdi–içerik düzenini sadeleştir, arama, yeni/okunmamış, keşif/ilerleme ve kilitli durumları koru. Terim tooltip'leri ilgili girdiye yönlenir; keşfedilmemiş içerik/spoiler açılmaz. Gerektiğinde illüstrasyon, kısa özet, detay.
- **Donan Saniye:** yeni tehditte mevcut özel freeze akışı, mor örtü ve odak ışığı, mürekkep halka/duran saat, tehdidi/oyuncuyu kapatmayan bağlantı ve kısa Ebe notu, kademeli dönüş. Hub/trial eğitimdeki DENE · DONAN SANİYE · SİLUETE DÖN ekranı gerçek savaş freeze'i değildir; ayrı tasarlanır. Eğitim örneğinde Suikastçı yankısının 2 atılmasını Parry'le, 0/2, yankı hasar vermez, Esc. K59 varsayılan manuel ilerleme (ilk basış metni bitir, sonraki kapat, otomatik isteğe bağlı); K60 öğrenildi/gösterildi ayrı. Eski otomatik 2,8 sn/öldürme eşiği varsayımlarını yeniden getirme.
- **Savaşın Yankıları / ölüm:** “DÜŞTÜN” kimliği, üstte kısa sonuç, odalar/altın/ganimet, XP barları ve yeni puanlar; geniş detay katlanır veya ayrı scroll. Mevcut tüm ağaç raporlarını tek devasa scroll'da boğma. Kullanıcının beğendiği oda başına XP bildirimi korunur. Hub/ana menü CTA sabit. M21 metin azaltma, M23 gerçek run uzunluğu ölçümü.
- **Nabız Odası:** önceki faz listesinde yanlışlıkla atlanmıştı, kapsamda tutulacak. Hub'da Şeytan Boynuzu (ItemIds.SeytanBoynuzu) erişim koşulu mevcut kaynakla korunur. Gerçek jeton/halka düzenleme, kapasite, tek jeton sınırlaması, etkinlik/bekleme ve mühür durumları; HUD ile ortak ikonografi. Henüz SS ve nihai konsept yok.
- **Form seçimi ve diğer bağlamsal ekranlar:** iki kalp ve mühürlenme, açılan/seçilen formun gerçek sonuçları; seçim ekranı ve animasyon ayrı tasarlanabilir. Yeni form/kalp mekaniği icat edilmez.

## 5. Faz 3 — diyalog, ana menü, duraklatma, ayarlar (ön kararlar)

- Diyalog: alt panel, gerçek NPC portresi ve bağlama uygun ifade önerisi, okunaklı konuşma metni. Mevcut olay/ilişki mantığı ve gizlilik/spoiler kuralları korunur; görünen ilişki bilgisi mevcut tasarıma uygun, gizli değerleri keyfî açma. Örnek Ebe, Tanıdık 24/30, Ozan dizesi.
- Ana menü: epik Edge illüstrasyonu, siyah/astral kırık/glitch kimliği, TempoBlade başlığı. Gerçek TempoBlade Edge tasarımına sadakat; Zamanın Yarası karakteriyle otomatik karıştırma. Mevcut Oyuna başla, Nasıl oynanır, Ayarlar, Çıkış. M14. Glitch ölçülü ve okunur.
- Duraklatma: “NEFES AL.” ifadesi, mevcut oda/form/Tempo/Can özeti, Devam et/Ayarlar/Kontroller/Ana menü. Armağanlar ve Olgunluk düzgün kart/listede, taşma yok. Mola sırasında tooltip/terim bilgisi erişilebilir.
- Ayarlar: Görüntü/Ses/Oynanış/Kontroller sekmeleri ve mevcut ayarlar (çözünürlük, tam ekran, VSync, FPS, kalite vb.), kaydırma ve okunabilirlik, varsayılana dön/geri. Mevcut yeniden atama ve K59 seçenekleri korunur. M13. Yeni özellikleri tasarım görselinden çıkarma.

## 6. Uygulama kabul kontrolü (ileride; şimdi görev değil)

- Mevcut M listesiyle bağla: M01 öğretici, M06 boss HP, M08 ses, M10 can/Tempo, M11 glitch, M13 ayarlar, M14 ana menü, M15 Ölçü, M16 kalpler/form, M18 silah kimlikleri, M19 yoldaş, M20 TempoPedia, M21 metin yoğunluğu, M22 çift tık (K24 zaten yapıldı), M23 run ölçümü. M02/03/04/05/07/09/12/17 vb. diğer M maddeleri kaybolmaz; UI tasarımı onları kapatmış sayılmaz.
- İlgili kaynaklar: Docs/design/manuel-oynanis-bulgulari-2026-12-07.md, Docs/design/kaynak-kod-inceleme-kalan-k-plani-2026-12-09.md, Docs/design/donan-saniye.md; mevcut SkillTreePanel, OlcuNabizHUD, SealBoonView, SavasinYankilariPanel, TempoKeybinds, HubInteractable ve ilgili UI/kit kaynakları. K20 sonrası gerçek katalog/kimlik verileri temel alınır.
- UI, assetleri ve veri bağlantıları ayrı katmanlanır; oyun mantığı yeniden yazılmaz. Maliyet ve açıklamalar tek doğruluk kaynağından gelir. Sabit CTA, liste scroll, uzun metin, 1080p ve diğer desteklenen çözünürlükler, farklı form/seviye/kilit/jeton kapasitesi, tuş değişimi, boss fazları, boş/eksik stok, tooltip/klavye odağı, çakışma/taşma, gerçek gameplay FPS ve okunabilirlik doğrulanır.
- Yeni assetler özgün veya doğrulanmış ticari lisanslı; eski prototip sprite'ları yanlışlıkla geri gelmemeli.

## 7. Görsel üretim için kalıcı kısa brief

Her ekran için bağımsız bir görsel sohbeti kullanılabilir. İlgili mevcut oyun SS'sini yükle. “Single full-screen 16:9 high-fidelity TempoBlade UI concept, preserve the actual game mechanics and camera where applicable; Obsidian Astral Dark Fantasy, readable Turkish UI, restrained decoration, no invented mechanics or extra slots.” Sonra yalnızca yukarıdaki ilgili ekranın maddelerini ekle. Sayıları placeholder olarak ele al. Savaş HUD'unda ikinci referans olarak kullanıcının el çizimini ve başarılı normal/boss HUD'u kullan; başka ekranlara bu çizimi yükleme.

Can paftası için: “Three horizontal health gauge variants in one focused UI asset concept sheet, same scale, no gameplay background or skill tree: pre-choice two interlocking black and crimson hearts in a yin-yang-like medallion; Human and Demon each one chosen heart with corresponding frame motif. Premium forged obsidian metal, organic blood veins, black-red framing, distinct red health fill and current/max number; companion style to the existing sword-shaped Tempo gauge but NOT the Tempo gauge. Preserve one health pool; no second HP bar. Thin light contour around black heart for readability.” Renk–form eşlemesini gerçek kanonla doğrula; kabul edilen 160036 paftasında İnsan siyah/İblis kırmızı. 

## 8. Paralel K çalışmasının son bilinen bağlamı (sohbet aktarımı, doğrulama değil)

Claude raporuna göre yerel feature/combat-v3 son commit 8dba9761, push yok, merge yok. Omurga 2579/0, Overhaul 7056/0, 12 yeni kit dahil; Unity kit 471/473, iki Fay Hattı denetimi düzeltildi fakat tekrar bekliyor. K22 göç ve menü 44/44 ve 133/133; K35 Elyra ilişki 219/219; Örs duvar düzeltmesi doğrulandı. K23 tekrar ilk zaman aşımı düzeltildi, yeniden test bekliyor. K12/K13/K14/K16 ve kt3 sonuçları bekliyor; K30/K33 simülasyon raporu hazır, insan oynanışı ölçülmedi. K48/K50 eski build ön ölçümü, K49/K52 ve tam regresyon/build/smoke/Gemini incelemesi, .meta, durum tablosu/push/hafıza bekliyor. Bunlar raporlanan değerler; bu UI belge commit'i test sonucu veya K kabulü değildir.
- Yeni bulgular: Altın kapısı +0 yazısı; Dikilitaş maliyet olası hatası ve 16 silahın upgradeCosts verisi; sahne değişimi ile ödül kaybı/çift ödeme; uygulama kimliği şablonu ve kayıt erişimi. Önceki devam promptunda bunlar ele alındı.
- Modern tiles_Free eski 2D prototip paketi: LICENSE.txt ticari kullanımı yasaklıyor. GitHub 36b61c5 tabanında Door.prefab > LockIcon > Interiors_free_48x48_240 GUID eşleşmesi doğrulandı. Kullanıcı paketin tamamen kaldırılmasını, diğer eski kullanılmayan 2D assetlerin taranmasını onayladı. Aktif referansları önce özgün alternatifle değiştir; gerekli aktif UI ikon/efektleri sırf 2D diye silme; .meta ve eksik referans denetimi, silinen dosya/alan raporu. Claude'un K53 işine eklendi. Bu belge hiçbir temizlik veya kod işlemi yapmaz.
- K görevi bitmeden M/UI uygulaması yok. Bu belge uzaktaki dalda ayrı docs commit'idir; Claude'un push edilmemiş yerel dalı ile normal fetch/rebase veya uygun entegrasyonla korunmalı, force-push ile ezilmemeli.

## 9. Sohbet devri

Yeni sohbette bu belgeyi oku. Can varyantları, Dükkân'ın iki görünümü ve Demirci Döv tasarımsal kabul edildi. Kullanıcı Can–Tempo ölçeğini ileride tekrar ele almak, teraziyi etkin işlevli yapmak ve son kararlarla animasyonları GitHub'a kaydetmek istedi. İlk yapılacak iş Demirci — Uyandır konsepti, sonra Yemin ve Envanter'in Silahlar/Heybe/İstatistikler görünümleri. Kullanıcıyla her ekranı tek tek değerlendir. K görevi tamamlandıktan sonra kalan M'leri ve UI kararlarını tek uygulama paketine bağla; şu anda kod değiştirme. Kullanıcı onayı olmadan yeni mekanik, final konsept kabulü, merge veya tasarım değişikliği ilan etme.


## 10. UI hareket ve animasyon tasarım şartnamesi — 2026-12-09

**Statü:** Kullanıcı animasyonların nerede ve nasıl olması gerektiğinin belgelenmesini istedi. Aşağıdaki hareket dili, daha önce kabul edilen görsel kararları tamamlar. Terazinin işlevsel olması kullanıcı kararıdır; Can/Tempo ölçeği daha sonra tekrar ele alınacak. Daha önce konuşulan kalp, faz geçişi ve dövme animasyonları tasarım önerileridir. Yeni eklenen süreler, easing, diğer ekran tepkileri ve teknik hareket bütçesi ilk uygulama hedefleridir; kesin mekanik veya kullanıcı tarafından tek tek onaylanmış değerler değildir. Nihai süreleri gerçek Unity oynanışıyla ayarla. **Bu bölüm kodlama emri değil, gelecekteki M/UI görevinin tasarım girdisidir.**

### 10.1 Ortak hareket dili ve güvenlik

Hareketin anlamı olmalı: seçim = odak/ince ışık; erişim = mühürde damar aydınlanması; başarı = birleşme/dengelenme; kayıp = sönme/ayrılma; tehlike = sınırlı kırmızı tepki. Sürekli hareket yalnızca atmosfer, kalp atımı ve gerçekten akan kaynaklarda; diğerleri olay tetikli. Menü açılış/kapanış önerisi 160–240 ms, sekme/filtre geçişi 100–180 ms, hover/focus 80–140 ms, kısa durum tepkisi 120–300 ms, anlamlı işlem sonucu 350–700 ms, büyük form/faz geçişi 500–900 ms (oyun olayının mevcut süre sınırları içinde, oynanış kilidi eklenmez). Tooltip gösterimi 250–350 ms fare bekleme önerisi; klavye erişimi de var. Bu süreler bağlayıcı değil. Ease-out giriş/geri bildirim; sade ease-in-out dönüşüm; ağır taşta yumuşak ağırlık hissi, no aşırı bounce.

- Gerçek oyun olayından tetikle; animasyon asla ödül, eşya, XP, hasar, cooldown, satın alma ya da RNG işleminin kaynağı olmasın. Sonuç önce mevcut sistem tarafından kesinleştirilir, UI aynı sonucu gösterir. %100 garantide sahte gerilim/başarısızlık yok. Tek işlem tek sonuç; hızlı tıklama, iptal, sahne değişimi, yeniden açılış veya atlanan animasyon çift işlem üretmez.
- Etkileşim ve kritik değerler gecikmeden güncellenir; görsel animasyon işlem bitişi için bekleme şartı değildir. Yeni seçimde önceki görsel animasyonu iptal/yeniden hedefle; stale callback eski silah/ürünü değiştirmesin. Kapalı panelde animasyon/partikül durur, yeniden açıldığında güncel durumdan başlar.
- Savaşta merkezi alan ve telegraph okunabilirliği korunur. Kamera sallama, tam ekran flaş, gereksiz hitstop/slowmo, parlak kırmızı kalıcı vignette ve sürekli yoğun glitch ekleme. Mevcut combat hitstop/time scale mekaniklerini değiştirme.
- Menü, pause ve Donan Saniye için UI zaman alanını açıkça seç (gereken yerde unscaled); gerçek cooldown ve savaş zamanı mevcut oyun saatinden okunur. UI tween ile oyun saatini değiştirme; pause'da gerçek ilerlemeye sahte animasyonla devam etme.
- Erişilebilirlik önerisi: azaltılmış hareket/efekt modu (mevcut ayarlar içinde uygunsa), sallantı/parlama/parçacık yoğunluğunu azalt, statik eşdeğer durum/ikon/metin sun. Renk tek işaret olmasın. No hızlı strobe. Klavye focus korunur. Ses varsa mevcut ses politikasına uygun, kullanıcı müziği ve Parry SFX korunur.
- Performans: ortak atlas/asset/material, uygun pooling, UI mask/fill ve basit tween; görünmeyen öğeleri güncelleme, sürekli allocation/Instantiate, tüm canvas/listenin her kare yeniden düzenlenmesi ve gereksiz full-screen efektlerden kaçın. Gerçek animasyon teknolojisi uygulama planında seçilecek (yeni paket/bağımlılık zorunlu değil). Önce okunabilirlik/işlev, sonra dekor.

### 10.2 Faz 1 — ekran bazlı animasyon matrisi

| Bileşen / olay | Görsel davranış | Kural / öncelik |
|---|---|---|
| Altı Mühür — açılış ve seçim | Kartlar kısa fade; seçili kartın konturu belirginleşir, o mührün çatlaklarında kendi rengi yayılır. Kilitli mühür sakin, düşük doygunluk. | Öneri; tüm kartlar hemen seçilebilir, seçim animasyonu beklenmez. |
| Altı Mühür — seviye/puan/yeni erişim | Gerçek güncellemede sayı değişir, kısa simge parıltısı; yeni erişim varsa küçük işaret, bir kez. | Öneri; XP otomatik tekrar oynatılmaz, uydurma global puan yok. |
| Perk Ağacı — zoom/pan/fit ve node seçimi | Kontrollü yakınlaştırma/kaydırma; seçili düğüm konturu ve mevcut bağlantı yolu; sağ panel hızlı içerik değişimi. | Öneri; geometri ve pointer hedefi sabit/öngörülebilir, her hover'da ağaç yeniden akmaz. |
| Perk Ağacı — gerçek perk açılışı/uzmanlaşma | Merkezden ilgili gerçek bağlantılar boyunca kısa enerji akışı, açılan node mühür ışığıyla belirginleşir; ilgili dal motifleri güçlenir. | Öneri; puan ve kilit durumu anlık, çift tık K24 korunur. Plan/favori ayrı ikon vurgusu, satın alma gibi görünmez. |
| Perk Ağacı — sıfırlama/kaldırma/karşılaştırma | Yalnızca gerçekten kaldırılan düğümlerde ışık geri çekilir; onay/sonuç mevcut mekanikten. Karşılaştırmada ilgili dal konturları yumuşak ayrışır. | Öneri; geri alma mekanizması veya ücretsiz sıfırlama icat etme. |
| Tooltip ve teknik ayrıntı | Terim alt çizgisi/odak, kısa fade; içerik ağırlığına uygun boyut, detay açılırken kontrollü genişleme. | Öneri; üst üste zincir yok, pointer/klavye erişimi, önemli CTA yerinden sıçramaz. |
| Tempo — mavi dolum | Kılıç içindeki mavi enerji gerçek sayıya göre maskelenir; kademe damar sınırları sabit, dolum kısa interpolasyonla akışkan. Sayısal değer gerçek ve güncel. | Özgün çizim kesin korunur. Dolum, kademe ve değer birbirinden kopmaz; düşüş/ani sıfırlama da doğru. |
| Tempo — kademe geçişi | Aşılan gerçek damar bir kez aydınlanır; dairesel T etiketi değişir, kısa enerji dalgası; kademe düşüşünde damar sakinleşir. | Öneri; hızlı eşik geçişleri birleştirilebilir, her kare flaş yok. |
| Tempo — form değişimi | Yalnız sol form amblemi, kanat/boynuz/motif ve ilgili çerçeve uyarlanır; sağ kılıç gövdesi ve mavi eşikler aynı kalır. | Kullanıcının form bazlı tasarım kararı; animasyon ayrıntısı öneri, can dönüşümüyle eşgüdümlü. |
| Can — normal/hasar/iyileşme | Anatomik kalp hafif ritmik atar; hasarda lokal kısa sarsıntı ve kırmızı damar vurgusu, kırmızı dolum gerçek HP'ye iner; iyileşmede kalpten bara kısa enerji. | Önceden önerildi; bir HP havuzu, okunaklı sayı; gereksiz ekran sarsıntısı yok. |
| Can — kritik can ve ölüm | Mevcut kritik durum eşiği varsa kalp ritmi ve damar vurgusu artar; ölümde ritim durur ve enerji söner. | Öneri; yeni mekanik eşik/ceza yok. Azaltılmış hareket modunda statik ikon/renk, hızlı flaş yok. |
| Can — form seçimi | Karma'nın siyah ve kırmızı kalpleri sıra ile atar; seçilen kalp belirginleşir, diğeri mühürlenip karararak çekilir; çerçeve tek kalbe dönüşür. | Önceden önerildi; yalnız seçim olayı, mevcut form kanonuna göre; Can/Tempo boyut dengesi daha sonra. |
| Nabız — yuva/jeton/etkinleşme | Dolu jetonda kendi ikonunun kısa nabzı, sıradaki yuvada kontur/işaret, cooldown varsa maskeli/dairesel ilerleme; mühürlü durumda sabit kilit/sönük motif. | Öneri; 3–8 kapasiteye ve gerçek birincil/ikincil duruma uyarlanır, halkalar sahte kaynak üretmez. |
| Ölçü — eylem ilerlemesi | Tamamlanan ikona onay/ışık, sıradaki ikona belirgin çerçeve; geçerli kalıbın hattında kısa akış. Tamamlanmada kısa vurguyla normal duruma dön. Es için müzikal işaret. | Öneri; üç bağımsız yatay kalıp, gerçek reset/başarısızlık davranışı; ikonlar yer değiştirmez, uydurma combo yok. |
| Aktif silah yeteneği | Kullanımda kısa ikon vurgusu, gerçek cooldown dolumu ve sayı; hazır olunca tek sakin parıltı, kilitli/uygun değilse doğru görünürlük. | Öneri; sürekli flaş yok, gerçek kit ve atanan tuş. |
| Yoldaş / bağlamsal bildirim | Geçerli çağırma durumu fade/slide ile gelir; çağırma veya kayıp sonucunda gerçek duruma geçer. Ödül/uyarı/öğretici ayrı sıralı alanlar, kısa giriş-çıkış. | Öneri; kritik bildirimler öncelikli, aynı olay tekrar spam yapmaz; portre gerçek yoldaş. |
| Boss — HP/faz | HP dolumu gerçek hasarı izler, boss barı yalnız karşılaşmada kısa fade; birinci elmas tamamlandı/soluk, ikinci etkin. Faz olayında çerçeve kısa çatlar ve yeniden birleşir, “Faz II — Yeni Biçim” kısa bildirimi. | Önceden önerildi; iki faz, gerçek geçiş ve mevcut zamanlama, ekstra boss fazı/freeze yok. |
| Dükkân — ürün seçimi | Seçim çerçevesi kısa vurgu, sağdaki görsel/metin ve varsa radar yeni ürüne geçer; kategori değişiminde kısa crossfade. | Öneri; seçili ürün, fiyat, stok ve CTA anında doğru, liste scroll bağımsız. |
| Dükkân — terazi | Seçim yok: boş kefeler; seçim: minyatür eşya ve gereken altın. Yetersiz bakiye: altın kefesi daha yukarıda, metinsel gerekçe; stok yoksa ürün kefesi boş/erişilemez. Başarılı ödeme: kefeler kısa dengelenir, hafif altın/parçacık geri bildirimi, ürün/altın/stock gerçek yeni duruma döner. | İşlevsel terazi kullanıcı kararı. Minyatür 2D/3D sunum önerisi; ağırlık gerçek fiziksel eşya ağırlığı veya yeni ekonomi mekaniği değil. Yeterli bakiye/stok yoksa satın alma oynatılmaz. |
| Dükkân — satın alma sayıları | Altın, kalan stok, heybedeki miktar ve sonraki bakiye gerçek veriden anlık değişir; kısa renk/sayı vurgusu. | Öneri; negatif stock, çift ödeme veya animasyon bitişi zorunluluğu yok. |
| Silah radar — Dükkân/Envanter | Kuşanılan profil sabit, aday çizgisi yeni değere kısa tween; çizgi türü ve legend sabit. Karşılaştırma/Kimlik sekmesi sade içerik geçişi. | Öneri; ortak bileşen, değer/etiket anlık doğru, normalizasyon gerçek veri. |
| Dövümhane — silah seçimi | Gerçek seçili silah halkanın merkezinde kısa fade/enerji ile görünür; taşlar yavaş atmosferik hareket eder. | Önceden önerildi; gerçek model/siluet, tek seçili önizleme; sürekli dönen ağır asset yükü yok. |
| Döv — önizleme/taş ayarı | Geçerli yükseltme önizlemesinde parçalar hafif yakınlaşır; Tavlama Taşı artırıldığında çatlak damarları ve nihai olasılık kısa aydınlanır. Yetersiz kaynakta sönük. | Önceden önerildi; gerçek taban + bonus, %100 üstü gereksiz taş engeli mevcut kuralla doğrulanır. |
| Döv — başarı | Gerçek başarılı sonuçtan sonra halka kısa birleşir, enerji silaha geçer, +n ve değişen nitelikler vurgulanır; sonra halka sıradaki işlem durumuna döner. | Önceden önerildi; her +1'de model/rarity değişimi yok, işlem animasyon beklemez. |
| Döv — başarısızlık | Yaklaşan parçalar geri ayrılır, lokal kısa sarsıntı ve sönme, gerçek harcama/sonuç açıklaması. | Önceden önerildi; silah kırılmaz, olmayan seviye/nadirlik cezası gösterilmez. |
| Uyandır — önizleme/sonuç | Önerilen ayrı görsel dil: halka boyunca nadirliğe uygun ışık ve katman/işaret belirir; başarılı uyanışta daha derin enerji dalgası, açılan Akort/gerçek limit görünür. Başarısızlık varsa gerçek sonuca uygun sönme. | **Henüz konsept onayı yok**; Döv'den daha törensel ama sonuç/oyun süresi değişmez; model değişimi yalnız mevcut asset/mekanik varsa. |
| Yemin — aday/seçim | Öneri: aday Yemin'in özgün simgesi/bağlantısı seçili silahın çevresinde belirir; gerçek onayda bir mühür sabitlenir, diğer adayların durumu güncellenir. | **Henüz konsept onayı yok**; önizleme taahhüt değildir, gerçek tek seçim/koşul korunur. |
| Envanter — sekme/silah seçimi | Öneri: karakter/model sabit, sağ içerik hızlı geçiş; seçili silah/aday değişiminde kısa ikon ve radar güncellemesi; gerçek kuşanma anında yeni görünüm. | **Henüz konsept onayı yok**; tek silah, sahte ekipman yuvası yok. |
| Envanter — Heybe/İstatistik | Öneri: yeni malzeme kısa ikon vurgusu, filtre/liste scroll sabit; stat değişiminde kısa fark vurgusu. | **Henüz konsept onayı yok**; gerçek miktar, yeni nesne kopyası/ödül üretilmez. |

### 10.3 Faz 2/3 — ön animasyon önerileri

| Ekran / tetik | Hareket | Sınır |
|---|---|---|
| Mühürdar kapısı | Yaklaşılan gerçek kapıda simge/bağlantı ve bilgi kartı yumuşak belirir; uzaklaşınca kaybolur. Seçim/ödül gerçek olayda kısa ışık. | Mevcut Tempo bilgi eşikleri ve oda sonu verme kuralları, HUD çakışması yok. |
| Armağan ve Olgunluk | Gerçek kazanımda ikon/nadirlik ve kısa parıltı; olgunluk değişiminde bar/işaret güncellenir. | Pause liste yeniden açıldığında ödül animasyonu tekrar tetiklenmez. |
| Kalıp Defteri | Kalıp örneğinde sırayla ikon vurguları, gerekirse isteğe bağlı kısa önizleme. | Otomatik oynatma oyuncu odağını çalmaz; gerçek Ölçü ve tuşlar. |
| TempoPedia | Yeni keşif rozeti bir kez, seçilen girdi kısa sayfa fade; kilitli öğede sakin işaret. | Spoiler/gizli içerik animasyonla açılmaz. |
| Donan Saniye | Mevcut freeze olayında mor örtü, odak ışığı, saat ibresi duruşu, mürekkep halka/tehdit bağlantısı ve metin; mevcut manuel ilerleme/isteğe bağlı otomatik kurala göre geri dönüş. | K59/K60 ve gerçek zamanlama korunur; Hub DENE ile ayrı, yeni gameplay freeze/hitstop icat etme. |
| Savaşın Yankıları | Ölümde kalp söner; rapor kısa fade, gerçek oda/XP/ganimet özetleri ve XP çubuğu kısa artış animasyonu; detay isteğe bağlı. | CTA beklemez, hızlı geçilebilir, gerçek ödül tekrar verilmez, oda başı XP korunur. |
| Nabız Odası | Jeton seçimi/yerleştirme önizlemesinde yuva konturu, geçerli işlemde kısa halka akışı, mühürlü yuva sabit kilit. | Gerçek uyumluluk/kapasite/tek jeton kuralları, drag/drop sadece mevcut kontrol tasarımına uygunsa. |
| Form seçimi | İki kalbin seçim ve mühürlenme görseli; HUD dönüşümü olayla eşgüdümlü. | Gerçek form seçimi, mevcut kontrol ve geçiş; yeni mekanik sonuç yok. |
| NPC diyalog | Portre kısa fade, ifade değişimi yumuşak; metin akışı varsa mevcut erişilebilirlik/ilerletme kuralı. | İlişki/olay koşulları ve spoiler, metni tek hamlede okuma mümkün. |
| Ana menü | Epik Edge illüstrasyonunda çok hafif atmosfer/parallax, başlıkta ölçülü seyrek glitch, seçimde kontur. | M14 kimliği, okunaklı düğmeler, kullanıcı müziği korunur. |
| Duraklatma / Ayarlar | Sade fade ve mevcut değerler; sekmeler hızlı, slider/toggle kısa görsel tepki. | Pause anında uygulanır; animasyon oyun zamanını değiştirmez, ayarlar anında doğru. |

### 10.4 İlerideki animasyon kabul senaryoları

- Her form, T0–T4 sınır geçişi, hızlı artış/azalış, HP hasar/iyileşme/ölüm, kritik durum, gerçek iki boss fazı, farklı halka kapasitesi/mühür/jeton, eşzamanlı Ölçü/uyarı/yoldaş olayı; 1080p ve desteklenen diğer çözünürlükler. UI hiçbir temel savaş alanını veya giriş hedefini örtmez.
- Stok 0/sınırsız, yetersiz altın, başarılı satın alma, hızlı ürün değiştirme, liste scroll, kapanıp açılma; terazi ve sayısal değerler gerçek işlemle uyumlu. Animasyon kapalı/atlandığında aynı sonuç.
- Döv %100 ve başarısızlık olasılığı olan gerçek durumlar, yetersiz malzeme, harcanmayan gereksinim, limit, hızlı seçim/işlem, pause/sahne çıkışı; gerçek harcama ve seviye bir kere işlenir. Uyandır/Yemin sonraki tasarım onaylarıyla genişletilir.
- Tooltip hızlı giriş-çıkış, klavye odağı, plan/favori ve çift tıklama, çok uzun metin, düşük efekt/hareket; statik eşdeğer. Ölçümde p50/p95 kare süresi, allocation ve bellek karşılaştırılır; belirli performans bütçesi gerçek K ölçüm tabanından sonra kararlaştırılacak.
- Üretilecek varlıklar ve animasyon state listesi: kalp/Tempo amblemleri, çerçeve, maskeli dolum, eşik damarları, gerçek token/eylem ikonları, boss iki faz elması, terazi kefeleri ve seçili eşya minyatürü, dövme halkası parçaları/merkez ışığı, ayrı işlem durumları, genel seçim/tooltip/notification görsel bileşenleri. Katmanlı ve yeniden kullanılabilir olmalı; konsept ekranının tek düz görselini işlevsel UI yerine kullanma. Mevcut kaynak ve lisans kuralları geçerli.

## 11. Son eklenen görsel referansların kaydı

Görseller bu doküman güncellemesine ikili dosya olarak eklenmedi. Kullanıcının yüklediği sohbet dosyalarının adları ve tarihleri yalnızca tanımlayıcıdır, GitHub varlık bağlantısı değildir.

| Görsel | Tarih / sohbet dosyası | Tasarım durumu |
|---|---|---|
| Üç kalp barı | 2026-12-09, image(20261209-160036).webp | Anatomik siyah/kırmızı Karma, İnsan, İblis kabul; ölçek sonradan |
| Dükkân malzeme | 2026-12-09, image(20261209-160712).webp | Kabul; heybe miktarı, bakiye ve daha sıkı liste |
| Dükkân silah | 2026-12-09, image(20261209-161301).webp | Kabul; işlevsel terazi, radar; Silah Kimliği sekmesi öneri |
| Demirci Döv | 2026-12-09, image(20261209-161958).webp | Kabul; doğru oyun verisi ve taş kontrolü, animasyon şartnamesi |

**Güncel devam noktası:** Uyandır ekranı için aynı 161958 Döv referansını düzenleme promptuyla kullan. Gerçek nadirlik geçişi, açılan katman, yeni limit, mevcut/sonraki etkiler, malzeme/olasılık ve sabit CTA; merkezde aynı gerçek seçili silah ve halka. Görseldeki temsili sayılara mekanik anlam yükleme. Yemin ve üç Envanter ekranı ardından gelir. Yeni animasyon önerileri kullanıcıyla gerektiğinde netleştirilir.
