# TempoBlade — UI yeniden tasarım günlüğü ve devam noktası
**Tarih:** 2026-12-09  
**Durum:** Tasarım çalışması sürüyor; uygulama emri değildir.  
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
| Dükkân — malzeme | Yerleşim kabul, tekil nihai konsept bekliyor | İkinci tur 4. pafta |
| Dükkân — silah | Tekil konsept bekliyor | Aynı düzen, gerçek silah radar karşılaştırması |
| Demirci — Döv | Tekil konsept bekliyor | İkinci tur 2. pafta ve ilk tur dövme estetiği |
| Demirci — Uyandır | Tekil konsept bekliyor | Aynı atölye, nadirlik ve açılan katman |
| Demirci — Yemin | Tekil konsept bekliyor | Aynı aile, gerçek Yemin seçimi |
| Envanter — Silahlar | Tekil konsept bekliyor | İkinci tur 3. pafta |
| Envanter — Heybe | Tekil konsept bekliyor | İkonlu sekmeli görünüm |
| Envanter — İstatistikler | Tekil konsept bekliyor | Karakter/gerçek build bilgileri |

4/12 tasarımsal kabul, **uygulama/oynanış kabulü değildir**. Yeni can göstergesi kararı bu dört ekranın savaş HUD tasarımına ektir; üç form varyantı ayrıca çizilecek. Sonraki adım: can göstergesinin üç varyantı tek bir odaklı konsept paftasında; ardından Dükkân malzeme ekranı.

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

### 3.5 Can göstergesi — kullanıcının son kararı, çizim bekliyor (M16)
- Form seçimi öncesinde iki kalp, **bir siyah bir kırmızı**, yin-yang benzeri tek bir sembolde birleşir. Can göstergesi Tempo UI'siyle aynı işçilik ailesinde, siyah-kırmızı çerçeve/organik damar motifleriyle.
- Form seçimi sonrasında seçilen forma göre tek kalp görünür; çerçeve rengi ve motifler seçilen forma uyarlanır. Mühürlenen kalp görünümden çekilir. İki ayrı HP havuzu izlenimi yaratılmaz; mevcut tek can değeri ve kırmızı dolum/current-max gösterimi korunur.
- Önerilen eşleme (kullanıcının renk/form eşlemesi ayrıca açıkça doğrulanmadı): İnsan = siyah kalp, koyu metal, ince gümüş kontur (karanlıkta okunabilir), zarif keskin motif; İblis = kırmızı kalp, damar/boynuz/sivri organik motif; karma = siyah ve kırmızı kenetli kalpler. Mevcut kanondaki eşleme kaynakla doğrulanır, farklıysa ona uyulur.
- Önerilen form seçim animasyonu: kalpler birbirini takip ederek atar; seçilen güçlenir, diğeri kararır ve mühürlenir; yin-yang tek kalbe dönüşür, çerçeve yeniden şekillenir. Sadece seçim anında, sürekli dikkat dağıtmaz. Mekanik değişiklik değil, görsel anlatım.
- Bir sonraki konseptte üç varyant aynı ölçekte tek odaklı paftada gösterilecek. Kullanıcı henüz bu paftayı görmedi. Can ve Tempo ayrı işlev/simge/dolum rengiyle ayırt edilecek.

### 3.6 Dükkân — malzeme/silah (sonraki faz 1 grubu)
- Eski sorun: terazi büyük alanı kaplıyor; düşük wheel duyarlılığı; ürün seçtikten sonra satın almak için yukarı kaydırma; ikon yok; malzeme seçiliyken ilgisiz silah radarı. Kökten yerleşim değişikliği.
- Sol küçük tüccar kimliği/portresi (gerçek karakter, uydurma Ayna/Arven değil) ve terazi metaforu; ortada kategori/ikonlu ürün listesi, fiyat, kalan stok/sınırsız işareti, uygunluk; sağda seçili ürün illüstrasyonu, kısa açıklama, mevcut cüzdan ve sabit satın al CTA. Liste bağımsız scroll, duyarlılık düzelt. Terazi arka plan veya küçük satın alma animasyonu, ekranın büyük çoğunluğu değil.
- Malzeme örneği Uyanış Özü 600, Ham Demir 40 (sınırsız), Kızıl Cevher 120 (1), Okuma Plağı 650 (1), örnek cüzdan 3319. Gerçek stok/fiyat/işlev verisi kullanılacak; sahte ürünler, satış/takas/çoklu alım gibi mevcut olmayan eylemler eklenmez.
- Silah seçilirse sağ panel gerçek silah görseli, nitelikler ve kuşanılan silahla radar/karşılaştırma; malzeme seçilirse radar yok. Kategori ve filtreler gerçek stokla uyumlu.
- İkinci tur 4. pafta yerleşimi tercih edildi. İki ayrı tam ekran konsept üretilecek. İlk/üçüncü turda yanlış Tempo çizimini silah olarak kullanan örnekler reddedildi.

### 3.7 Demirci — Döv / Uyandır / Yemin
- Sanat yönü için birinci tur Demirci (havada asılı silah, kırık taş halka, mor enerji ve atölye) çok beğenildi. İkinci tur 2. pafta daha temiz ve mekaniklere yakın. Gerçek seçili silahın modeli/illüstrasyonu; Doğum Pençesi pençe olmalı, genel kılıç veya Tempo çizimi değil.
- Sol/uygun bölgede kaydırılabilir gerçek silah listesi ve işlem geçişi; merkezde silah ve halka; sağda işlem ayrıntıları. Sabit CTA, başarı oranı, gerekli kaynaklar/sahip olunan miktar, eksik kaynak işaretleri. İşlem öncesi/sonrası değerler yalnızca gerçek kit/ekonomi verisi.
- Döv: +seviye, mevcut/sonraki nitelikler ve sınır; Uyandır: nadirlik artışı, açılan gelişim katmanı, yeni sınır; Yemin: mevcut ve seçilebilir silaha özgü Yeminler, koşulları, etkileri, tek seçim kuralları. Akort nadirlikle açılan gelişim katmanı; öneri bağımsız sahte işlem sekmesine dönüştürmemek, mevcut kaynak kodun gerçek akışını korumak.
- Tavlama Taşı ekleme/çıkarma, gerçek taban + bonus → toplam başarı. Örnek mevcut ekran Doğum Pençesi +2 Normal Çelik → Nadir (sınır +5, Akort açılır), %90 taban, 1 taş +%10 → %100, Altın 150/3319, Ham Demir 3/32, Örs Parçası var ve harcanmaz, Tavlama Taşı 0/7. Örnek yalnızca görsel bağlam; mevcut mekanik/ekonomi doğrulanır. Başarısızlık bedeli açık, olmayan nadirlik düşmesi veya başka cezalar icat edilmez.
- Öneri: başarılı işlemde kırık halka birleşir, başarısızlıkta kısa süre yeniden çatlar; ödül/risk okunabilir. Üç tam ekran konsept henüz eksik, tekrar üretilecek.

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

Can paftası için: “Three horizontal health gauge variants in one focused UI asset concept sheet, same scale, no gameplay background or skill tree: pre-choice two interlocking black and crimson hearts in a yin-yang-like medallion; Human and Demon each one chosen heart with corresponding frame motif. Premium forged obsidian metal, organic blood veins, black-red framing, distinct red health fill and current/max number; companion style to the existing sword-shaped Tempo gauge but NOT the Tempo gauge. Preserve one health pool; no second HP bar. Thin light contour around black heart for readability.” Renk–form eşlemesini doğrula; son örnekteki İnsan siyah/İblis kırmızı öneridir. 

## 8. Paralel K çalışmasının son bilinen bağlamı (sohbet aktarımı, doğrulama değil)

Claude raporuna göre yerel feature/combat-v3 son commit 8dba9761, push yok, merge yok. Omurga 2579/0, Overhaul 7056/0, 12 yeni kit dahil; Unity kit 471/473, iki Fay Hattı denetimi düzeltildi fakat tekrar bekliyor. K22 göç ve menü 44/44 ve 133/133; K35 Elyra ilişki 219/219; Örs duvar düzeltmesi doğrulandı. K23 tekrar ilk zaman aşımı düzeltildi, yeniden test bekliyor. K12/K13/K14/K16 ve kt3 sonuçları bekliyor; K30/K33 simülasyon raporu hazır, insan oynanışı ölçülmedi. K48/K50 eski build ön ölçümü, K49/K52 ve tam regresyon/build/smoke/Gemini incelemesi, .meta, durum tablosu/push/hafıza bekliyor. Bunlar raporlanan değerler; bu UI belge commit'i test sonucu veya K kabulü değildir.
- Yeni bulgular: Altın kapısı +0 yazısı; Dikilitaş maliyet olası hatası ve 16 silahın upgradeCosts verisi; sahne değişimi ile ödül kaybı/çift ödeme; uygulama kimliği şablonu ve kayıt erişimi. Önceki devam promptunda bunlar ele alındı.
- Modern tiles_Free eski 2D prototip paketi: LICENSE.txt ticari kullanımı yasaklıyor. GitHub 36b61c5 tabanında Door.prefab > LockIcon > Interiors_free_48x48_240 GUID eşleşmesi doğrulandı. Kullanıcı paketin tamamen kaldırılmasını, diğer eski kullanılmayan 2D assetlerin taranmasını onayladı. Aktif referansları önce özgün alternatifle değiştir; gerekli aktif UI ikon/efektleri sırf 2D diye silme; .meta ve eksik referans denetimi, silinen dosya/alan raporu. Claude'un K53 işine eklendi. Bu belge hiçbir temizlik veya kod işlemi yapmaz.
- K görevi bitmeden M/UI uygulaması yok. Bu belge uzaktaki dalda ayrı docs commit'idir; Claude'un push edilmemiş yerel dalı ile normal fetch/rebase veya uygun entegrasyonla korunmalı, force-push ile ezilmemeli.

## 9. Sohbet devri

Yeni sohbette bu belgeyi oku. Kullanıcının son kararı iki kalpli forma duyarlı can göstergesi; ilk yapılacak iş üç can varyantı konsepti, sonra Dükkân malzeme ve silah, Demirci üç görünüm, Envanter üç görünüm. Kullanıcıyla her ekranı tek tek değerlendir. K görevi tamamlandıktan sonra kalan M'leri ve UI kararlarını tek uygulama paketine bağla; şu anda kod değiştirme. Kullanıcı onayı olmadan yeni mekanik, final konsept kabulü, merge veya tasarım değişikliği ilan etme.
