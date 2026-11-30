# TempoBlade — Combat V3

**Nihai tasarım kararları ve Skill Tree uyumluluğu | 29 Kasım 2026 | V3.0**

## 0. Belgenin amacı, kapsamı ve önceliği

Bu belge, Combat Overhaul'un iki geliştirme dalgası sonrasında yapılan manuel oynanış değerlendirmesini ve ardından onaylanan 13 aşamalı V3 tasarım görüşmesini birleştirir. Fable için tasarım girdisidir; Claude veya başka kodlama ajanları için hazır uygulama yol haritası, sprint, issue listesi veya dosya değişikliği reçetesi değildir. Mevcut repo, yerel commit'ler, Unity sahneleri ve asset'ler üzerinden teknik planı Fable hazırlayacaktır.

**Karar hiyerarşisi:** Bu belgedeki V3 hükümleri eski Skill Tree & Combat Overhaul v1.1 savaş kurallarına üstün gelir. Değiştirilmeyen ilerleme, silah edinimi, hikâye, Hub, Nabız, Yemin ve İmza kararları korunur. Ek A'daki katalog önceki 174 perk'in özgün etkisini, v1.1 revizyonunu ve V3 uyarlamasını bir arada verir; güncel ortak V3 kuralları bütün satırlara uygulanır. Örnek değerler, hamle dizileri, içerik tabloları ve prototip sıralamaları sayısal veya teknik kabul şartı değildir. Son kullanıcı onayları ana mekanik kapsamını kesinleştirir; açık ayrıntılar açıkça işaretlenmiştir.

**Durum:** V3 tasarlandı, kodlanmadı ve oynanmadı. Önceki sürümün testleri V3'ün doğrulaması değildir. Aşağıdaki mevcut durum raporları kullanıcı ve kodlama ajanının bildirimlerine dayanır; bağımsız repo veya Play Mode incelemesi yapılmadı.

## 1. Önceki sürümden alınan dersler

### 1.1 Mevcut teslim ve test kapsamı

- İki dalga: `feature/combat-overhaul` ve onun üstünden `feature/combat-overhaul-2`. 171/174 perk raporlanmış; tüm 18 uzmanlaşma mevcut, üç Yan perk bağımlılık bekliyor. Son hata düzeltmeleri raporunda 3188/3188 OverhaulHarness, 432/432 OmurgaHarness ve iki C# derleme biriminde 0 hata bildirilmişti. Push yapılmadığı bildirildi; güncel yerel durum planlama sırasında doğrulanmalı.
- Merkezi ActionResolver, ThreatLedger, CooldownLedger, CombatFact, TempoEconomy, SkillXpLedger, ImpactDirector, EnemyBrain ve benzeri altyapılar mevcut raporlarda bulunuyor. Bunların V3'e uyarlanması tercih edilir; sırf mevcut oldukları için kusurlu davranışlar korunmaz.
- Görüş hattı, boss çağırma konumu, NeonScreen `_MainTex`, prosedürel Skill Tree CanvasRenderer, perk kalıntıları ve kayıt uyumu için önceki düzeltmeler raporlandı. Bunların regresyonları korunmalı. StrikeFairness önceki yüksek savunma cooldown'larına göre yazıldı; yeni kurallara göre yeniden değerlendirilir.
- Manuel test paketi 1: oyun açılışı, Console, kayıt göçü, Skill Tree ekranı, perk satın alma ve kayıt kalıcılığı PASS. Hub etkileşimleri tam doğrulanmadı; Eğitim Alanı bulunamadı. Nabız Odası'nın Şeytan Boynuzu beklemesi tasarımla uyumlu.
- Tempo ekonomisi ve XP/Skill Tree geçici kabul edildi; kapsamlı ilerleme, ileri uzmanlaşma ve sinerji testleri yapılmadı. Arayüz kalitesi kullanıcı tarafından sonraya bırakıldı. Efektler hissediliyor fakat yeterince etkileyici değil; sanat/efekt kalitesi önceliği temel savaş ve animasyonlardan sonra.

### 1.2 Manuel testte tespit edilen sorunlar ve V3 karşılığı

| Gözlem | V3 hedefi |
|---|---|
| Sol tık spamı çoğu düşmanı kolay öldürüyor; düşman karşılık vermiyor | Aktif savunma, saldırı baskısı, karşı saldırı, inisiyatif |
| Geri koşup ters yöne sürekli saldırarak güvenle Kite yapılabiliyor | Silaha ve hamleye özgü saldırı hareketi, dönüş ve geri hareket kısıtı |
| Assassin'in gizliliği kaybolmuş, atılma Parry/Clash güvenilir değil | Eski kimliği geri kazanma, gerçek tehdit ve temas doğrulaması |
| Parry sonrası düşman anında tekrar saldırıyor, etki hissedilmiyor | Sonuca ve saldırıya özgü gerçek toparlanma/tepki, Perfect Parry çoğu saldırıyı keser |
| Parry cooldown fazla uzun, ardışık savunma zor | Başarıya bağlı cooldown/recovery; hata cezalı, doğru hamle akıcı |
| Dash + Parry ve saldırı iptali güvenilir/hissedilir değil | Yasal geçişler, açık girdi kuralları, özel animasyon ve geri bildirim |
| Düşmanlar aşırı uzun mesafeden aniden vuruyor | Fiziksel erişim, yaklaşma ile darbe ayrımı, taahhüt |
| Hamle çeşitliliği ve uyarılar düşük, elitler ayırt edilemiyor | Arketipe özgü repertuvar, görsel ve işitsel savaş dili |
| Oda yoğunluğu düşük, denenen bir boss fazla kolay | Değişken yoğunluk, aktif savunmalı boss, davranış temelli zorluk |
| Üç aşamalı kılıç kombosu ve Dash dokunulmazlığı çalışıyor | İşleyen temeller korunarak hareket/temas kalitesi geliştirilir |

Tek bir boss karşılaşması tüm bossların kolay olduğunu kanıtlamaz. Assassin'in regresyonunun tam teknik nedeni, mevcut kodun eski sürümüyle karşılaştırılarak belirlenmelidir. Kurulum menüleri raporda isteğe bağlıydı; başka zorunlu adım olup olmadığı güncel repo üzerinden doğrulanır.

## 2. Temel savaş deneyimi ve inisiyatif (Aşama 1)

TempoBlade, Sekiro'nun teknik hamle alışverişi ve Phantom Blade Zero'nun hızlı koreografisinden ilham alan, kendine özgü izometrik aksiyon roguelite'tır. Referanslar tasarım yönüdür; birebir kopyalama hedefi yoktur. Müzik ritmine tuş basma zorunluluğu yoktur. Savaşın ritmini oyuncunun hamleleri oluşturur.

- Hızlı serbest hareket, ağırlıklı ve taahhütlü silah hareketleri. Ustalık arttıkça savaş daha hızlı, akıcı ve görkemli olur.
- Ana deneyim tekli düellolar değildir. Kalabalıkta yön değiştirerek farklı saldırıları Parry'lemek, mermilerden Dash ile kaçmak, düşman gardlarını kırmak, Clash ile fiziksel üstünlük kazanmak ve Tempo biriktirmek temel deneyimdir.
- Kalabalık yalnızca risk değil fırsattır: Ayna mermi toplar, Yarık alanı kontrol eder, Çelik farklı tehditleri fiziksel üstünlüğe dönüştürür, Virtüöz yasal geçişleri birleştirir.
- İnisiyatif, mücadelenin kontrolünün hangi tarafta olduğudur. Oyuncu baskı kurar, rakip aktif savunur, rakip Perfect Parry ile kontrolü devralabilir; oyuncu doğru savunma ve karşılıkla üstünlüğü geri kazanır. Görünür yeni bir bar veya zorunlu sıra tabanlı savaş değildir. Kalabalıkta bir rakibe karşı üstün olmak diğer tehditleri durdurmaz.
- Genel stamina barı eklenmez. Saldırı spamı rakip savunması ve fiziksel taahhütle, blok spamı gardla, Dash spamı cooldown ve eylem kilitleriyle kontrol edilir.
- Normal, teknik, karma, kalabalık, elit ve boss karşılaşmalarının hepsi geçerli. Her düşmanla uzun düello yapılması gerekmez.

## 3. Saldırı ve aktif savunma (Aşama 2)

### 3.1 Kontroller

| Girdi | Eylem |
|---|---|
| WASD | Serbest hareket |
| Sol tık | Fare yönüne saldırı |
| Sağ tıka basma | Fare yönüne Parry / Kanlı Kabul |
| Sağ tıkı tutma | Parry penceresinden sonra yönlü Gard / Kanlı Duruş |
| Shift | Dash; WASD yönü, hareket girdisi yoksa fare yönü |
| Uygun saldırıların fiziksel karşılaşması | Clash; ayrı tuş yok |

Sağ tıka basıldığında savunma hemen başlatılır, uzun/kısa basış ayrımı için geciktirilmez. Başarısız savunma sonrası Gard'a geçmek cezalandırma kilidini aşamaz. Gard sırasında bırakıp yeniden basarak yasal zamanda Parry yapılabilir. Mevcut ayarlanabilir yetenek kısayolları korunur; Hayalet Takası ve yeni bağlamsal eylemlerin giriş çakışmaları çözümlenmelidir.

### 3.2 Yönlü savunma (kullanıcı tercihi, kesin)

Parry yönü komut anındaki fare yönüdür. Belirli bir açı içindeki uygun saldırılar karşılanabilir; arkadaki tehlikeye otomatik dönme yoktur. Aynı alan ve geçerli pencere içindeki farklı tehditler karşılanabilir. Ardışık başarılı savunmalarda yeni bir yön seçilebilir. Oyuncu hangi tehdidi karşılayacağını, hangisinden Dash ile kaçacağını kendisi belirler. Animasyon yalnız seçilen geçerli sektör içindeki temasın yüksekliğine ve yönüne uyarlanır; hedefi oyuncunun elinden almaz. Açı ve pencere silaha, forma ve perklere göre değişebilir; 120° gibi önceki gösterimler kesin sayı değildir. Mermi yönü gerçek yaklaşım/temas yönüne göre hesaplanır; saldırganın anlık konumu ile karıştırılmaz (teknik netleştirme).

### 3.3 Düşman aktif savunması ve saldırı baskısı

Düşmanlar blok, Parry, sıyrılma, zırhlı karşılık ve cezalandırma saldırıları arasından kimliğine göre seçim yapar. Saldırı Baskısı, rakibin gözlemlediği tekrar, saldırı türü/ağırlığı, yön, isabet ve aralık gibi niteliklerden türetilen dahili karar girdisidir; görünür bar değildir. Yüksek baskı savunma/karşılık ihtiyacını artırır; her üçüncü saldırıda otomatik Parry veya komut okuma yoktur. Düşmanın hazırlık ve taahhüt kurallarına uyması zorunlu.

Oyuncunun saldırısı düşman tarafından savuşturulabilir. Blok gard tüketir; uygun fiziksel blok silahı geri tepebilir. Düşmanın başarılı Parry'si zinciri kesebilir, Perfect Parry daha ağır açıklık üretir. Düşman saldırı sırasında sebepsizce savunmaya geçemez. Oyuncu farklı hamleler, açı, bekleme, ağır darbe, Vurgu ve doğru savunmayla baskıyı yönetir.

### 3.4 Can, Gard ve Denge

- Can yaşamdır. Gard aktif savunmayı sürdürme kapasitesidir; Denge fiziksel tepki ve kontrol dayanıklılığıdır. Birbirine indirgenmez.
- Gard kırılması: aktif blok/Parry/koruma geçici kaybolur, fakat rakip otomatik olarak hareketsiz kalmaz. Denge kırılması: fiziksel sendeleme/savrulma ve eylem kesilmesi. İkisinin birlikte kırılması büyük açıklık.
- Oyuncuda gard kapasitesi vardır; genel stamina değildir. Gard tutmak bedelsiz, isabet karşılamak kapasite tüketir. Normal Gard Tempo, Karşılık Gücü, Ölçü notası veya XP farmı oluşturmaz. Gard bırakılınca zamanla yenilenir. Ağır gard kırılması gerçek açıklık verir; bazı saldırılar gardlanamaz.
- Gard sırasında kontrollü yavaş hareket, fareye göre dönüş, ağır darbede geri itme; darbe tepkisindeyken sınırsız anlık dönüş yok. İblis karşılığı §7'de.
- Warden/kalkan koruması yönlü ve fiziksel. Önden hafif spam düşük gard baskısı, geri tepme ve karşı saldırı riski; ağır saldırı, Perfect Parry, güçlü Clash, yan/arka konum ve özel silah hamleleri alternatif çözüm. Kalkan anında 180° dönemez; gard kırılması ile fiziksel kalkanın kalıcı imhası aynı şey olmak zorunda değil.

## 4. Parry, Clash, cezalandırma ve momentum (Aşama 3 ve 3.1)

### 4.1 Başarıya bağlı Parry

| Sonuç | Oyuncu | Rakip |
|---|---|---|
| Boşa/yanlış yönlü Parry | Uzun cooldown/toparlanma; yanlış yön korumaz | Saldırı devam eder |
| Normal Parry | Hasar engellenir, kısa toparlanma | Gard baskısı ve saldırıya uygun tepki |
| Perfect Parry | Çok kısa toparlanma, yeni yönlü savunma/karşılık imkânı | Yüksek gard hasarı, çoğu saldırıda zincirin kesilmesi ve açıklık |

Parry tepkisi arketipe ve hamleye özgüdür. Normal kesik ve çoğu sıradan saldırı Perfect Parry ile durdurulur. Akışkan zincirlerde normal Parry yalnız mevcut darbeyi engelleyebilir, Perfect Parry kesebilir. Ağır taahhüt ve özel boss zincirleri, uygun Perfect Parry'de yüksek gard hasarı alıp devam edebilir; belirli kesilebilir adımlar ve gard/denge kırılması anlamlı sonuç vermeli. Savuşturulamaz saldırı Perfect Parry ile de karşılanmaz. Her saldırıda aynı irkilme uygulanmaz. Güçlü düşmanların zincirini fiziksel olarak parçalamak Clash'in ayırt edici avantajıdır.

Melee geri çekilebilir; Duelist kılıcını toparlar; Warden duruşunu kaybeder; Assassin atılması kesilir ve görünür olur; Berserker zincirinin gücü azalabilir; Colossus ilgili uzuvla tepki verir. Savunma başarılı olduğu hâlde hiçbir etki yokmuş gibi saldırıya geçme kusuru giderilir. Başarıya bağlı reset/indirim, yanlış yön ve boşa kullanım cezaları, animasyon ve zincir süreleri birlikte dengelenir. V2'nin 0,96/1,44/1,92 sn değerleri V3 için sabit değildir.

### 4.2 Gerçek cezalandırma pencereleri

Düşman oyuncuyu Parry'lediğinde veya oyuncu ağır Clash kaybettiğinde bütün komutlar aynı anda geri açılmaz. Saldırı ve Clash kılıcın toparlanmasına bağlıdır; Parry, Gard, Dash ve normal hareket ayrı yasal açılma zamanlarına sahip olabilir. Örneğin saldırı henüz açılamazken Dash kullanılabilir; Dash cooldown'daysa veya o da kilitliyse hızlı Assassin gelip vurabilir. Bazı düşman Perfect Parry'leri hiçbir savunma imkânı bırakmayan kısa garantili cezalandırma penceresi yaratabilir. Bu, önceden okunabilir kötü hamlenin sonucu olmalı; kusursuz oynayan oyuncuya rastgele kaçınılmaz hasar üretilmemeli. Melee yavaş karşılık, Duelist teknik karşılık, Assassin hızlı cezalandırma, Warden kalkan itmesi, Berserker ağır zincir, boss özgün kombo kullanabilir.

Normal recovery ile rakibin zorladığı cezalandırma recovery'si farklı sınıflardır. Perk ve Tempo avantajları normal geçişleri geliştirir fakat bütün zorunlu kilitleri ortadan kaldırmaz. Sınırlı ve açıkça tanımlı kontrol direnci istisnaları (Azim, Çelik vb.) korunur.

### 4.3 Clash V3: fiziksel üstünlük

Clash için iki uygun saldırının gerçek fiziksel saldırı alanları ve etkin çarpışma pencereleri karşılaşmalıdır; yalnızca aynı anda saldırıyor olmak yeterli değil. Saldırının gücü, silahın kütlesi, temas açısı/zamanlaması, Tempo, Karşılık Gücü, Vurgu, perk, denge ve rakibe özgü momentum sonucu etkiler. Parry rakibin saldırısını saptırır; Clash rakibin gücüne doğrudan karşı koyar.

| Sonuç | Mekanik karakter |
|---|---|
| Ezici zafer | Büyük denge hasarı; rakibin uygun saldırı/zinciri fiziksel olarak kesilir |
| Zafer | Rakip geri savrulur, oyuncu üstünlük kazanır |
| Dengeli | İki tarafın silahı geri savrulur, yasal yeni hamle fırsatı |
| Yenilgi | Oyuncu sendeleyip inisiyatif kaybeder, karşı darbe riski |
| Ezici yenilgi | Ağır fiziksel tepki, ciddi cezalandırma/hasar riski |

Zincirleme Clash oyuncunun sonraki saldırıyı gerçekten yapmasıyla oluşur. QTE, tuşa basma yarışı, otomatik sekans yok. Oyuncu uygun pencerede Parry veya Dash'e geçebilir. Diğer düşmanlar sırf Clash yaşanıyor diye durmaz.

**Clash momentumu:** İki rakip arasındaki geçici ve işaretli fiziksel üstünlüktür. Başarılı çarpışmalar sonraki karşılaşmada güç, denge hasarı, geri savrulma ve toparlanma avantajı sağlayabilir. Düşman da aynı avantaja sahiptir. Bir rakibe karşı kazanılan momentum başka rakibe taşınmaz. Üst sınır, azalma, süre ve çarpanlar açık. Başarılı Parry rakibin momentumunu azaltabilir; Dash ile gerçek ayrılma zamanla mücadeleyi söndürür; dengeli/zayıf Clash'in getirisi sınırlıdır. Kaybedilen ezici çarpışmanın kilidindeyken bu kaçışlar kullanılamaz. Rakipler momentum üstünlüğünü gözlemlenebilir sonuçlardan değerlendirir; Berserker baskıyı artırabilir, Duelist teknik savunmaya geçebilir. Sistem tek taraflı, geri dönüşsüz kartopu etkisi veya garanti ezici sonuç üretmemeli.

### 4.4 Manuel karşılık

Temel Riposte/karşı saldırı otomatik gerçekleşmez. Savunma oyuncuya fırsat verir; saldırı girdisi ve yönü oyuncudan gelir. Rakip değiştirilebilir, tekrar savunma yapılabilir, saklanabilir veya Dash ile ayrılabilir. Özel perk ikincil etkileri bağımsız sınırlı istisnalardır. Parry'nin ana çıktısı gard ve teknik açıklık, Clash'in ana çıktısı denge ve momentum, Dash'in ana çıktısı konum, Gard'ın ana çıktısı düşük ödüllü güvenliktir. Her silah bunların temel versiyonlarına erişebilir; İblis'in form karşılığı korunur.

## 5. Hareket, saldırı taahhüdü ve birleşik eylemler (Aşama 4)

Üç hareket durumu: serbest (hızlı WASD), kontrollü (Gard/hazırlık/toparlanma), taahhütlü (silah hareketi, Dash, savrulma). Hem oyuncu hem düşman aynı fiziksel ilkeleri izler. Her saldırı beş evreye ayrılır:

| Evre | Özellik | Geçiş |
|---|---|---|
| Hazırlık | Yön düzeltilebilir, serbest hareket azalır | Erken evrede Dash/Parry ile vazgeçme; küçük bedel |
| Taahhüt | Saldırı yönü/yer değiştirme profili kilitlenir | Genel iptal yok |
| Darbe | Etkin saldırı geometrisi ve temas | Normalde iptal yok; açıkça tanımlı özel birleşik eylem istisnası |
| Takip | Silahın fiziksel hareketi tamamlanır | Hamleye özgü geçiş |
| Toparlanma | Hareket kademeli geri gelir | Erken Dash/koşullu Parry; geç evrede yeni saldırı |

Saldırı yürüyüşü ayrı hareket profilidir: Kılıç kısa ileri adım, Büyük Kılıç güçlü ileri hamle, Tırpan yanal kavis, Mızrak saplama, vb. Normal koşu hızında geri kaçarak sürekli öne vurma engellenir. Iskada da hareket ve toparlanma tamamlanır. Duvar ve gövde çarpışmaları korunur, otomatik uzun mesafe çekme/ışınlanma yok. Silaha özgü geri çekilme saldırıları kontrollü istisna olarak mümkün. Düşman yaklaşması ile gerçek darbe ayrı; menzil animasyonla uyumlu, taahhüt sonrası izleme yok, ıskaya toparlanma, arkasına geçen oyuncuya anında dönüş yok.

**Dash:** Kaçış, hücum, yanal ve geçiş kullanımları aynı Shift komutundan ve fiili olaydan doğar. Başlangıç, sınırlı dokunulmazlık ve çıkış evreleri var; bütün hareket boyunca i-frame yok. Gerçek saldırı alanından çıkmak normal kaçınma; saldırının gerçek temasını doğru zamanlamayla dokunulmazlık içinde karşılamak Perfect Dash. Boş Dash başarı ödülü vermez.

**Birleşik eylemler:** Dash+Parry hareketli yönlü savuşturma; Dash+saldırı silaha özgü hücum; Parry→saldırı manuel karşı vuruş; Clash→Dash uygun sonuçta ayrılma. Hareketli Parry normal odaklanmış savunmadan daha maliyetli olabilir; kesin pencereler/cooldown açık. Aynı tehditten iki ödül yok. Özgün hareket, ses ve görsel geri bildirimle gerçekten gerçekleştiği anlaşılmalı. Üçlü sınırsız birleştirme yok; eski iki şeritli mimari gerekirse silah istisnalarına uyarlanır. Ayrı eylem kilitleri ile cooldown birbirini ikame etmez.

**Input Buffer:** Geçerli süre içinde erken girilen komut ilk yasal pencerede gerçekleşir; eski veya artık geçersiz komutlar atılır. Saldırı spamı savunma niyetini ezmez. Savunma önceliği yalnız yasal pencereler içinde uygulanır. İptal edilen hazırlık gerçek başarı, Es veya ödül üretmez. Giriş, fizik ve animasyon arasında kararlı zamanlama gereklidir; süreler prototipte belirlenir.

## 6. Düşman AI, karşılaşmalar ve bosslar (Aşama 5–6)

### 6.1 Karar döngüsü ve savaş zekâsı

Gözlem → değerlendirme → karar → hazırlık → taahhüt → çözüm → tepki/toparlanma. Utility AI ve durum makinesi yaklaşımı korunabilir. Zekâ düzeyleri: içgüdüsel (basit saldırı/savunma), eğitimli (blok, konum, açıklık), tecrübeli (Parry, hamle çeşitliliği, karşılık), usta (alışkanlık, momentum, aldatmaca). Zorlukla aynı kavram değildir. Daha yüksek zekâ daha nitelikli karar demektir; daha kısa hileli uyarılar değil. Gerçek gözlemler, mesafe, gard/denge, konum, baskı, sonuçlar ve müttefikler kullanılır. Tuş girdisi veya gizli oyuncu cooldown'u okunmaz. Saldırı taahhüdünden sonra hedef/hamle keyfî değişmez; sonraki zincir adımı kendi hazırlığını ve tehdit kimliğini alır. Normal düşmanların öğrenmesi mevcut karşılaşmayla sınırlı; kalıcı öğrenme Ayna Boss'a özel.

| Arketip | Repertuvar ve aktif savunma | Kimlik / karşılık |
|---|---|---|
| Melee | Yatay, dikey kesik, saplama, ikili kombo, kısa yaklaşma; basit blok/geri adım | Kalabalığın temel askeri, kolay kesilebilir, düşük denge |
| Duelist | Kesik, saplama, üçlü zincir, gecikmeli darbe, sahte hamle, karşılık; blok/Parry/Perfect Parry | Baskıyı fark eder, inisiyatif alır, momentum kaybedince teknik savunma |
| Warden | Kalkan itmesi, ağır kesik, hücum, süpürme, karşılık; fiziksel yönlü kalkan | Müttefik koruma, yüksek gard; önden spamı cezalandırır |
| Assassin | Gizli atılma, arkadan kesik, ikili saldırı, sıyrılma, hızlı cezalandırma | Refleks sınavı, uzun toparlanmaları avlar, eski gizlilik geri gelir |
| Berserker | Ağır kesik, zincir, geniş süpürme, sıçrama; zırhlı karşılık | Fiziksel momentum uzmanı, saldırı zincirleri her normal Parry'de kesilmez |
| Colossus | Yer vuruşu, süpürme, ezme, tekme, uzuv saldırısı; bölgesel zırh | Anatomi, fiziksel erişim ve denge; küçük silahla her hamle durdurulamaz |
| Caster | Tekli, yelpaze ve gecikmeli büyü; mesafe/koruma | Mermi ve alan yönetimi |
| Deadeye | Nişanlı ve uyarılı atışlar, devam atışı | Görünür açıklıkları değerlendirir |
| Trapper | Tuzaklar ve alan saldırıları | Güvenli hareket yollarını kısıtlar |
| Resonator | Güçlendirme ve koruyucu alan | Destek; etkileri okunur ve uygun olanlar arındırılabilir |
| WardenLinker | Koruyucu bağ, sınırlı muhafız çağrısı | Müttefik koruma, çağırma sınırı korunur |
| Dasher | Görünür sıyrılma, giriş-çıkış | Zar ile hasar yok sayma yok |
| Kamikaze | Okunabilir fitil ve alan tehdidi | Oyuncuyu yer değiştirmeye zorlar, uygun kesinti tepki verir |

Hiçbir mevcut arketip kaldırılmaz. Repertuvarlar ürün yönüdür; nihai hamle/animasyon katalogları ayrıca oluşturulur. Berserker ve Colossus'un mevcut yer tutucuları bitmiş asset değildir.

**Assassin regresyonu:** Normal konumlanmada neredeyse görünmez, saldırı hazırlığında kısa silüet/ses ipucu, atılmada belirgin, toparlanmada açık. Sadece Assassin'ler kaldığında kısmi görünürlük artar. Atılmanın gerçek hitbox'ı, yönlü Parry ve uygun Clash etkileşimi doğrulanmalı; Perfect Parry atılmayı keser ve gizliliği geçici bozar. Önceki beğenilen davranışı kaynak karşılaştırmasıyla geri getir; görünmezlik kaçınılmaz hasar anlamına gelmez. Uzun erişim sadece açıkça tasarlanmış ve uyarılmış yaklaşma/atılma hamlesinde olur.

### 6.2 Savaş Direktörü ve kalabalık koordinasyonu

Baskıcı, kuşatıcı, cezalandırıcı, alan kontrolcü, destekçi rolleri dinamik değişir. Bekleyen düşmanlar konum alır, korur, yaklaşır, açı değiştirir. Sabit saldırgan sınırı yerine eşzamanlı tehdit karmaşıklığına göre yönetim: basit tek darbe/mermi düşük, zincir orta, farklı yönden ağır saldırı ve alan yüksek, örtüşen özel tehditler çok yüksek. Bu değerler kesin sayılar değildir.

- StrikeFairness V3, yönlü savunma, gerçek eylem kilitleri, başarılı savunma sonrası hızlı yeniden kullanım, hareket ve mermiler dahil tehdit örtüşmelerini dikkate almalı. V2'nin yüksek cooldown telafisi adına saldırıları aşırı bekleten politikası varsayılan olarak korunmaz. Zorluk için okunabilir çok yönlü saldırılar mümkündür.
- Fiziksel olarak doğru oynayarak savunulabilir bir karşılaşma tasarlanır; oyuncunun kendi hatasından doğan garantili cezalandırma engellenmez. Düşmanlar oyuncunun gerçek gizli cooldown'una göre saldırı seçmez; görünür kilit, toparlanma ve eylem sonuçları kullanılabilir. Menzilli tehditlerin gerçek davranışı da koordinasyon kapsamına girer; eski yalnız yakın dövüş modelinin sonuçları V3 için yeterli değildir.
- Ayrı tehditler aynı zaman aralığında gelebilir; hepsi aynı yönde olmak zorunda değildir. Okunabilirlik ve oyuncunun seçebileceği Parry, Dash, konumlanma ve diğer karşılıklar birlikte değerlendirilir. Sürekli sırada kalan düşman ve sıfır saldırgan durumu yok. Bosslar ve menzilliler koordinasyon dışında sınırsız tehdit üretmemeli.
- Görüş: önceki yakın dövüşte düşman gövdesi engelini kaldıran düzeltme korunur; sabit engeller hâlâ keser. Menzilli görüş davranışı ayrıca tasarlanır; boss çağırma konumları oda içinde geçerli ve kapasiteyle uyumlu olmalı.

### 6.3 Oda yoğunluğu, elitler, uyarılar

Örnek yoğunluklar: düello 1 yetenekli, teknik 3–5 güçlü, karma 6–10 farklı, kalabalık 10–18 zayıf/destek düşman. Bunlar prototip aralıkları; dalga sayısı, dağılım, zorluk ve oda geometrisi dengelenir. Karma oda yaygın hedef; V2'nin tüm odaları çalışma anında küçültme kuralı yeniden değerlendirilir. Düşman sayısı değişirken XP/ganimet/altın ekonomisi de kontrol edilir.

Elitler yalnız can/hasar artışı değil: Melee disiplinli blok, Duelist sahte hamle ve Parry zinciri, Warden müttefik koruması, Assassin aldatmaca ve atılma zinciri, Berserker momentum öfkesi, Caster mermi düzeni, Trapper birleşen tuzaklar. Görünüm, ses ve hamleler elit kimliğini ayırt ettirir. Mevcut elit doğma koşulları doğrulanmalıdır.

Uyarı dili: normal saldırı animasyon/ses, ağır saldırı belirgin hazırlık ve ses, savuşturulamaz saldırı ayırt edici işaret, alan saldırısı gerçek bölge/zaman. Renk tek bilgi kanalı değildir; normal saldırıya sürekli aynı kırmızı daire kullanmak ana çözüm değil. Oyuncu daha saldırı gelmeden mümkün karşılıkları öğrenebilir. Tempo, baskı ve Rally uyarıyı hileli kısaltmaz.

### 6.4 Boss V3

Boss kimlikleri: kılıç ustası (teknik), fiziksel hükümdar (Clash), çevik avcı (refleks/konum), savaş büyücüsü (mermi/alan), komutan (kalabalık), dev yaratık (anatomi), Ayna Boss (alışkanlıklar). Mevcut hikâye bosslarının bunlara atanması açık. Tek kimlik zorunlu değil.

Açık durumda hasar ve baskı alır; savunmaya hazır durumda blok/Parry/karşılık; taahhütlü durumda kendi saldırısını yürütür, keyfî savunmaya geçmez, uygun fiziksel direnç kullanabilir. Rastgele dokunulmazlık veya her saldırıya otomatik Parry yok. Boss repertuvarı örneği: 4–6 temel, 3–5 zincir, 2–4 karşılık, 2–4 savunma, 2–3 konumlanma, 2–4 özel, 1–2 imza; sayı ve benzersiz klip ihtiyacı açık. Dallanan zincirler gözlemlenen mesafe, önceki sonuç, momentum ve konuma göre seçilir, her adım taahhüt sonrası sabit.

Gard kırılması aktif savunmayı, denge kırılması fiziksel eylemi bozar; çifte kırılma büyük açıklık ve özel bitiriş potansiyeli. Tekrar kontrol sınırlanır; kırılma direnci normal can hasarına bağışıklık değildir. Farklı build'ler alternatif kazanma yollarına sahip: Düellocu gard/teknik, Çelik momentum, Akıncı açıklık, Hayalet konum, Yarık çekilemeyen bossta denge, Virtüöz geçiş, Azim direnç, Kan Ayini risk. Bossun suretle etkileşimi arketipe bağlıdır; hedef değişimi yoksa konumsal alternatif anlamlı olmalı, sırf build seçildi diye bossun taahhüdü bozulmaz.

Fazlar davranış ve mekanik değişimidir; can eşiği zorunlu tek tetikleyici değil. Örnek Disiplin → Hükümranlık → Son Direniş (daha riskli güçlü hamle, daha büyük karşılık fırsatı). Tek faz da geçerli. Saf düello, komutan/destekçiler, çift boss, ordu ve dalgalar farklı karşılaşma tipleridir. Destekçiler anlamlı koruma/güçlendirme/alan rolü üstlenir, rastgele eklenmez. Zorluk önceliği zekâ, repertuvar, zincir, aktif savunma, konumsal baskı, ardından sınırlı hasar/can. Boss kolaylığının nedeni incelenir; salt HP artırma çözüm değil.

Ayna Boss kalıcı oyuncu profilinden gözlemlenen spam, Parry, Clash, Dash, Vurgu, Tempo ve Gard alışkanlıklarına uyarlanır. Rakibin bir sonraki girdisini bilmez, build'i tümüyle geçersiz kılmaz. Önceden tasarlanan PlayerStyleAnalyzer/Savaş Okuyucu kullanılabilir. Boss koreografisi gerçek oynanış ağırlıklı; özel eşli animasyonlar sınırlı.

## 7. İnsan ve İblis formu (Aşama 7)

| Boyut | İnsan — Hâkimiyet | İblis — Açlık |
|---|---|---|
| Saldırı | Disiplinli ritmik, hassas karşılık | Hızlanan vahşi zincir, fiziksel baskı |
| Sağ tık | Yönlü Parry | Yönlü Kanlı Kabul |
| Sağ tık tutma | Gard | Kanlı Duruş |
| Clash | Zamanlama/açı ve teknik avantaj | Doğal güç, momentum ve denge baskısı |
| Dash | Adım, kontrollü mesafe, güvenilir i-frame | Gölge Atılması, saldırgan geçiş |
| Tempo | Daha istikrarlı kazanım ve koruma | Hızlı kazanım, büyük kayıp |
| İyileşme | Kontrollü | Can çalma, risk ve saldırı |
| Hata | Daha kontrollü | Daha ağır sonuç, özellikle düşük Tempo |

İnsan'ın daha güvenilir Parry penceresi, ardışık teknik savunma ve gard baskısı; İblis'in Clash gücü ve saldırganlığı öne çıkar. İki form da agresif/savunmacı build oynayabilir. T4 sadece Taşkın ustalığı; İblis formu tek başına T4 vermez. Önceki form-özel animasyon, İnsan ritim saldırıları, İblis hızlanan zincirleri korunur, V3 taahhüt ve aktif düşman savunmasını aşamaz.

**Kanlı Kabul:** Başarısız → normal hasar ve ceza. Normal → hasarın bir kısmı engellenir, bir bölümü Tempo/Karşılık Gücü'ne dönüşür, kalan can hasarı gerçek. Perfect → uygun saldırılarda can hasarı yok; güç emilir, yüksek karşılık fırsatı. İnsan Perfect Parry'si daha çok gard ve zincir kesme, İblis Perfect Kabul daha çok fiziksel güç ve Tempo. Kusursuz İblis oyuncusu zorunlu can kaybına mahkûm edilmez. Hangi saldırının kabul edilebildiği, açı, pencere, hasar dönüşümü ve başarılı recovery açık. Form uyarlamaları Parry ağacının perk'lerini işlevsiz bırakmamalı.

**Kanlı Duruş:** Yönlü kısmi hasar azaltma, gard tüketimi, sınırlı savrulma/sendeleme direnci; Tempo üretmez, ağır saldırıda kırılabilir. Normal Gard gibi eylem kilitlerine uyar.

**Gölge Atılması:** Uygun düşman gövdelerinden geçiş, düşük temas hasarı, agresif hareket profili ve hücum saldırısına geçiş; büyük/boss gövdesi ve duvarlar keyfî geçilmez. Temas hasarı kendini besleyen XP/Tempo/Nabız döngüsü oluşturmaz.

Çift Kalp, form hikâye erişimi ve mühürlenme korunur. İkinci kalp erişimi diğer form ağacını açmaz. Form XP/seviye/puan havuzu ortaktır, değişimde puan iadesi yapılır. Muhafız (koruma), Arındırıcı (güçlendirme temizleme), Azim (baskıya direnme), Kan Ayini (can ekonomisi), Yutucu (özler), Başkalaşım (fiziksel dönüşüm) kimlikleri korunur.

## 8. Tempo, Ölçü, Nabız ve Karşılık Gücü (Aşama 8)

### 8.1 Kaynak ayrımı ve Tempo

Tempo genel savaş üstünlüğü; Ölçü hamle dizisi; Nabız build etkilerinin döngüsü; Karşılık Gücü savunmadan sonraki saldırıya taşınan genel güç; Clash momentumu rakibe özgü fiziksel üstünlük; Çelik enerjisi perk kaynağıdır. Birinin otomatik diğerlerini üretmesi engellenir.

Gerçek risk/ustalık ödüllendirilir: hafif/ağır isabet, normal/Perfect Parry, gerçek kaçınma/Perfect Dash, kazanılan/ezici Clash, gard ve denge kırma, başarılı Vurgu. Düşük riskli spam farklı tehditleri ustaca karşılamaktan daha verimli olmamalı. Savunma Bütçesi üç katman: tekil tehdit kimliği, rakip ve tekrar duyarlı verim, karşılaşma ortak bütçesi. Farklı gerçek düşmanlar, saldırı tipleri ve savunma türleri daha verimli; aynı düşmanın aynı hamlesini tekrar farm'lamak azalan getirili. Gerçek hasar, anlamlı gard/denge kırılması, karşılık, yansıma ve öldürme gibi ilerlemeyle yenilenir. Savunmanın kendi ürettiği ikincil sonuç bütçeyi bedelsiz yenilemez; normal/Perfect Parry'nin gard baskısıyla gerçek gard kırması anlamlı ilerleme olarak kontrollü değerlendirilmeli. Uzun gerçek boss savaşları ve kalabalık savunma zincirleri haksız cezalandırılmaz; eski 24 bütçe ve 12/8/4/0 dizisi kesin değil. Alacak korunur, gerçek ilerlemeyle sınırlı tahsilat; küçük isabet tüm rezervi koşulsuz boşaltmamalı.

| Kademe | Hedef |
|---|---|
| T0 | Tam temel kabiliyet, hantal/güçsüz değil |
| T1 | Akış, yasal geçiş ve hareket rahatlığı |
| T2 | Güçlü karşılık, recovery ve fiziksel baskı |
| T3 | Formun belirgin zirve kimliği ve Fracture müziği |
| T4 | Yalnız Taşkın ustalığı; geçici riskli güç, taahhüt korunur |

Tempo'nun öncelikli avantajları geçiş/recovery, gard/denge, Clash, Vurgu ve form etkileri; sırf animasyonu hızlandırmak değil. T3/T4 yanlış yön, düşman Parry'si veya ezici kaybın cezasını silemez. Bağlamsal düşüş: gerçek tehdit beklerken yavaş, bilinçli Es ve zorunlu recovery'de sınırlı, etkisiz bekleme/kaçışta daha belirgin, hasarın şiddetine göre ceza. Eşik, hız, kazanım/kayıp ve form çarpanları açık. Hazne/Alacak/overflow kendi kendini beslemez.

### 8.2 Ölçü ve Vurgu

V = saldırı başlangıcı, A = gerçekleşen Dash başlangıcı, S = başarılı Parry/Kanlı Kabul, Ç = kaybedilmemiş Clash, Es (–) = bilinçli mola. Normal Gard nota vermez; başarısız savunma vermez. V başlangıçta geçici kaydedilir, erken iptalde geri alınır. Otomatik Vurgu seçimi en uzun yasal eşleşme, tek Es (art arda iki Es yok), silaha özgü kalıp uzunluğu ve zamanlaması, varsayılan Vurgu sonrası tampon temizliği; izinli Bestekâr/mitik istisnalar. Düşman Perfect Parry'si ve ağır sendeleme kalıbı bozar; Doğaçlama fiziksel olarak geçersiz hamleyi onaylamaz. Zorunlu bekleme Es değil; sonraki eylem yasal olduktan sonra ölçülür. Hitstop/slow motion kalıbı istemeden bozmaz. Birleşik eylemler gerçek olay sırasıyla kaydedilir; eşzamanlı olayların kararlı sırası tanımlanır. Erken iptal edilmiş Vurgu başarı/XP/Nabız üretmez; tetikleme ve sonuç ayrılmalı.

Örnek kalıplar (nihai katalog değil): V V – V gard kırıcı, S V S V teknik, Ç V Ç V fiziksel, A V A V hareketli, S A Ç V savunmadan hücuma. Vurgu normal saldırı gibi savunulabilir/Clash'e girebilir; özel açıkça tanımlanmış istisna olabilir. Yalnız hasar bonusu değil, farklı savaş problemine çözüm. Silaha özgü mekanik ve özgün animasyon gerekir.

### 8.3 Nabız ve Çift Kalp

3–8 yuvalı halka, açılmış kapasite içinde uzunluk seçimi; bir jeton aynı halkada bir kez; güçlü jeton adım/zaman cooldown'u; Hub'da düzenleme, oda geçişinde halka konumu korunur. Vurgu ve uygun dolu adım Çakışma, jetona özgü etki; boş adım normalde faydasız, Rezonans açık istisna. Normal saldırının tek gerçek başarılı doğrudan isabeti İblis Kalbini ilerletir; çok hedef/çok isabet otomatik çok adım değildir. İnsan Kalbi gerçek kaçınma, başarılı Clash ve teknik savunmadan beslenir. V3 aşama 8 tablosunda Perfect Parry açıkça ilerletir; normal başarılı Parry'nin eski kuralla aynı ilerlemeyi sağlayıp sağlamayacağı netleştirilmelidir (önceki kural başarılı Parry idi). Kanlı Kabul kalp adımı varsayılan olarak üretmez; İblis Kalbi saldırı kimliği korunur. İkincil efekt ve boş hamle adım üretmez. Her eylem başına uygun kalpte en fazla bir doğal adım; tek tehditten çift savunma ödülü yok. İki kalbin erişimi hikâye koşuluna bağlı, form ağacıyla karıştırılmaz.

Çapraz Nabız: iki kalp açıkken yakın zamanda gerçekleşen doğal ve uyumlu jeton tetiklemelerinin sınırlı ortak etkisi; Rezonans geliştirebilir ama zorunlu değil. V2 geçici 1,2 sn/6 sn ve uyum tablosu mevcut başlangıç noktası, kesin V3 değerleri değil. Kalpler birbirini otomatik tetiklemez. Gizli Sinerji ve Yemin tasarımının mevcut temel kapsamı korunur (Ek B).

### 8.4 Karşılık Gücü

Farklı başarılı savunmalarla genel havuz birikir, tekrar azalır, üst sınır ve zamanla/hasarla kayıp. Sonraki taahhütlü saldırıda tamamı kullanılır; ıska tüketir, erken iptal edilen hazırlık tüketmez. Kaynak bileşimine göre sınırlı nitelik: Parry gard, Clash denge/fiziksel, Dash açıklık, Kanlı Kabul fiziksel hasar/baskı. Dört ayrı bar değil. Aynı saldırının kazandırdığı kaynak kendisini güçlendirmez; kesin çözüm sırası teknik olarak tanımlanır. Manuel Riposte bu havuzla ilişkili olabilir, otomatik değildir. Clash momentumu başka rakibe aktarılmaz.

## 9. Silah türleri, özgün repertuvar ve modüler karakter (Aşama 9, 10.1)

Sekiz tür, bir anda tek taşınan silah (çift silah bir set). Her tür farklı tutuş, boşta duruş, koşu, normal kombo, Dash saldırısı, Parry karşılığı, Clash devamı, gard/denge kırılma saldırısı, Vurgu, aktif yetenek, İmza; ortak eylemler aynı girişlerle. Bağlam oyuncunun seçtiği hedefi değiştirmez ve istemediği uzun animasyonu zorla başlatmaz.

| Tür | Kimlik / normal zincir örneği | Hareket, savunma ve kalkan çözümü | Bedel |
|---|---|---|---|
| Kılıç | Denge; yatay, ters, ağır iniş | Kısa ileri adım, dengeli Parry/Clash, karşılık | Hiçbir alanda doğal zirve değil |
| Çift Hançer | Fırsat; sağ, sol, çift saplama, sıyrılan kesik | Çevik kısa/yan/özel geri adım, hızlı dar Parry, açı ve açıklık | Kısa erişim, doğal Clash gücü düşük |
| Katana | Hassasiyet; hızlı, çapraz, hassas bitiriş | Yönlü ilerleme, kın çekişi, teknik gard baskısı | Hatalı zamanlama ciddi açıklık |
| Büyük Kılıç | Hükümranlık; geniş, ağır çapraz | Ağır ileri adım, geniş Parry, güçlü Clash ve gard baskısı | Uzun taahhüt |
| Tırpan | Alan; yanal, kanca, daire | Kavisli/yan hareket, yönlendirme/kaldıraç, kalkan çevresinden kanca | Yakın/dar alan dezavantajı |
| Mızrak | Mesafe; saplama, saplama, süpürme | Uzun dar hitbox, uzaklaştırma, açık bölgeye saplama | Yakın mesafede verim azalır |
| Savaş Çekici | Yıkım; yatay, ezici iniş | Ağır darbe, çok yüksek gard/denge ve Clash | Uzun hazırlık/ıskada ceza |
| Çift Kılıç | Akış; sağ, sol, çapraz, çift savuruş | Çok yönlü geçiş ve ardışık savunma | Uzun zincirde yanlış hamle açık verir |

Her hamlenin kendi temas geometrisi ve hareket profili; tek ortak hitbox'a erişim ekleyerek geçiştirme yok. Ağır silahlar doğal Clash, hafifler teknik zamanlama avantajı; her silah tüm temel mekaniklere ulaşabilir. İki silahlı setlerde yalnız belirli tek elli saldırıların açık geçiş penceresinde diğer elle yönlü Parry mümkün; çift elin taahhütlü hamlesinde yok. Cezalandırma kilidini aşmaz. Tür/kombinasyon kısıtlaması ile build zorunlu kılınmaz.

**Modüler model (kullanıcı tarafından özellikle istendi):** Mevcut karakter modelindeki gömülü kılıç ayrılarak bağımsız varlığa dönüştürülür. Gerekirse Blender'da mesh/rig düzenlenir. Karakter beden, kıyafet ve iskelet; sağ/sol el Weapon Socket; Weapon Prefab mesh/efekt/fizik; Grip Profile el konumu/tutuş/IK; Weapon Animation Set; Combat Profile hamle zamanlaması ve gerçek hitbox. İki elli silah ikinci el IK, çift silah iki socket. Silah değiştirme karakter modelini komple değiştirmez. Eski rig ve gömülü model yapısı inceleme gerektirir.

**Bireysel silah farkı (son kullanıcı eklemesi):** Tür ortak animasyonları yeterli değildir. Her bireysel silah tür setini temel alır, kendine özgü duruş, normal/alternatif saldırı, savunma/karşılık veya özel hareketlerle belirli klipleri değiştirebilir ve repertuvara ekleyebilir. Örn. iki Katana kın çekişi ve geniş akıcı kesik odağıyla farklılaşabilir. Ortak karakter → tür seti → bireysel silah override/ek hareket → özel yetenek/Vurgu/Yemin/Mitik/İmza katmanı. Görsel varyant mekanik aynı ise süre ve geometri eşdeğer; mekanik olarak özgün hamle kendi Combat Profile'ına sahip. Her bireysel silahın tüm animasyonlarını sıfırdan üretme zorunluluğu yok, fakat özgün hareketleri olması ürün şartı.

Önceki +15, nadirlik, Uyandırma, Yemin, aktif yetenek, İmza ve edinim kararları korunur; ayrıntılı silah/Yemin katalogları bu belgenin konusu değildir. Dengeli Kılıç, ağır Büyük Kılıç ve hafif Çift Hançer prototipleri farklı hareket profillerini doğrulamak için önerilen örneklerdir; görev sırası değildir.

## 10. Animasyon mimarisi ve dinamik koreografi (Aşama 10)

Üç katman: temel klipler, bağlamsal varyasyonlar, prosedürel uyarlama. Silah türü ve bireysel silah, form, yön, rakip boyutu, önceki poz, savaş sonucu ve Tempo seçimi belirler. Aynı mekanik için görsel varyasyon farklı zamanlama veya avantaj yaratmaz. Her saldırı animasyonuna beş evre, hareket/dönüş profili, hitbox ve Clash penceresi, yasal geçiş, blok/Parry tepkisi ve şiddet eşlenir. Merkezi mekanik saat kaynak gerçeğidir; animasyon olayı fazladan hasar/ödül üretmez.

- Yönlü Parry: üst, alt, yanal, saplama, ağır, mermi ve ardışık savunma varyasyonları; normal, Perfect ve başarısız sonuç farklı fiziksel tepkiler. Manuel yön korunur. Düşman savunması ve parrylenmiş oyuncunun toparlanması okunur.
- Clash: dengeli, kazanılan, ezici, kaybedilen, ezici kayıp; temas ve geri savrulma sonuçla ve momentumla değişir. Zincir geçişleri oyuncu girdisini takip eder.
- Koreografi I bağımsız animasyonlar (varsayılan), II temas uyarlamalı animasyon (sınırlı IK/poz ayarı; Parry/Clash/kalkan/karşılık), III eşli animasyon (özel infaz, ezici Clash, büyük kırılma, belirli boss/İmza). Zorla hizalama/ışınlanma yok; uyumsuz temasta güvenli bağımsız fallback. Diğer tehditler donmaz; özel infaz koruması ayrı açık kural olabilir. Oyuncu kontrolünü sürekli kaybetmez.
- IK: el/silah tutuş, ayak zemini, omuz ve beden, farklı anatomi/yükseklik, Başkalaşım uzuvları; erişim yapay uzatılmaz. Fiziksel uzuv değişirse gerçek hitbox, socket ve temas profili eşleşir.
- İnsan ekonomik/zarif hareket, İblis vahşi ve bedensel. Tempo yükseldikçe yalnız oynatma hızı değil hareket/poz/geçiş kalitesi değişir. Temel saldırı ve düşman uyarıları okunabilir kalır.
- Öneri klip çeşitliliği: normal adım başına 2–3, yönlü Parry 6–10, gard tepki 4–6, Clash 5–8, Dash saldırısı 2–4, karşı vuruş 3–5, hasar tepki 6–10, kırılma 3–5, Vurgu kalıp başına en az bir özgün, infaz 2–4. Kesin adet değil. Önceki bitiş pozu ve sonraki hamleye uygun seçim; rastgele uyumsuz hareket yok.
- AI üretim hattı geliştirme zamanında: hareket/poz tasarımı → referans, AI/mocap/keyframe üretimi → Blender rig/retarget, ayak/temas temizliği → Unity geçiş, hareket ve hitbox profili → otomatik kalite denetimi → gerçek oynanış ve görsel kabul. Claude/Codex ve Blender MCP aday; araç kabiliyeti/lisans/kalite gerçek prototiple doğrulanmalı, çalışma anında AI animasyon üretimi şart değil.

## 11. Darbe hissi, kamera, ses ve geri bildirim (Aşama 11)

Bu üretim, temel savaş ve düşman/animasyonların ardından kalite kazanır. Hiyerarşi: hafif < normal < ağır < Perfect Parry < güçlü Clash < gard/denge kırılması < ezici Clash/İmza (örnek yoğunluk, hamleye göre değişebilir). ImpactDirector merkezi karar verir; hasar tek girdi değildir. Parry keskin, kısa, yönlü kıvılcım, silah saptırma; Clash derin, ağır, geniş kıvılcım, bedensel savrulma, yönsel kamera ve daha belirgin hitstop. Momentum animasyon ve sesle okunur. Normal blok, başarısız Parry, Clash kaybı ve Perfect Kabul ayrılmalı.

Yerel (isabet), karşılıklı (temas/Parry/Clash), küresel (nadir büyük an) hitstop. Yüksek hızlı saldırılar kesintisiz küresel duruş oluşturmaz; süreler üst üste sınırsız yığılmaz. Yerel hitstop kalabalıkta adil savunma seçeneğini bozmasın. Güçlü darbe öncesi kısa kademeli slow motion, temas sonra normal akış; tahmin edilen temas iptal/ıska olursa efekt güvenli sonlanır. Oyun saatleri, cooldown, input buffer, Es, Tempo, invulnerability ve müzik zamanlaması ayrı ve tutarlı; ayar değişimi oyuncuya mekanik avantaj vermez.

Dinamik izometrik kamera: kalabalıkta geniş görüş, düelloda kontrollü yakınlaşma; açık tehdit kadraj dışında kalmamalı. Yönsel itme/sarsıntı, nadir zoom; kamera nişan yönünü bozmaz. Menzilli/offscreen ve gizli tehditlerin okunabilirliği korunur. Katmanlı ses: silah savuruşu, temas malzemesi, hamle sonucu, şiddet, form/Tempo. Assassin ve tehlikeli boss uyarısı diğer seslerle bastırılmaz. Mevcut Calm (savaş dışı), Combat (savaş), Fracture (yüksek Tempo) parçaları ve adaptif müzik korunur; kırılma/T4/İmza kısa müzikal vurguları açık öneri. Müzik ritmine saldırı zorunluluğu yok.

Efekt önceliği: tehlikeli saldırı uyarısı > oyuncu savunma sonucu > gard/denge kırılması > güçlü hamle/Clash > normal isabet > ikincil efektler. Dash+Parry ve diğer birleşik hareketlere ayırt edilebilir fiziksel/işitsel/görsel çıktı. Ayarlanabilir kamera sarsıntısı, zoom, slow motion yoğunluğu, parlamalar, partiküller, uyarı belirginliği, hasar sayıları. Ayarlar mekanik zamanlamayı değiştirmez. Skill Tree ve savaş UI estetiği ayrı kalite işi; gerekli durum bilgisi test sırasında okunabilir olmalı.

## 12. Skill Tree V3 denetimi ve kalıcı ilerleme (Aşama 12)

**174/174 korunur, 18 uzmanlaşma korunur, 0 iptal.** Bu bir tasarım denetimidir; V3 kodu veya perk işlevsellik doğrulaması değildir. Ek A tüm ID'leri ve revizyonları içerir. Önceki uygulama 171 perk raporlamıştı; D28 gizli tuzak, P29 ve H11 yoldaş sistemi gerektirir. Bunlara sırf sayıyı tamamlamak için sahte etkiler eklenmez; bağımlılık tamamlanınca etkinleştirilir. Mevcut tekli alternatifler (D11, H12, H13, H19) geçici içeriktir; asıl sistemleri değiştirmez. Özellikle H13'ün yoldaşsız alternatif ödülü korunur.

- Dash: yasal geçiş, yönlü savunma ve gerçek kaçınma; Hayalet Takası zorunlu kilidi aşmaz ve normal Dash niyetini yutmamalı. Akıncı gerçek konumsal açıklıkları, Yarık taahhüt öncesi alan kontrolünü kullanır.
- Parry: en önemli revizyon. P05 Çeliğin Sesi Parry'ye gard, Clash'e denge etkisi verir. P03 başarıya bağlı recovery; yanlış yön başarı olmaz. Düellocu her rakibi ayrı öğrenir. Ayna yönlü Perfect Parry/uygun Perfect Kabul ve bağımsız sınırlı mermi engelleme; Çelik enerjisi rakibe özgü momentumdan ayrı havuzdur. P26 fiziksel üstünlüğü alan darbesine dönüştürür, başka rakibe momentum taşımaz.
- Cadence: gerçek nota/eylem, zorunlu bekleme Es değil. Virtüöz normal recovery'yi geliştirir, aktif darbeyi veya cezalandırma kilidini keyfî silemez. Rezonans tekil gerçek tehdit ve Nabız kimliklerine uyar; Bestekâr fiziksel geçersizliği onaylayamaz.
- Overdrive: T4/Tempo normal recovery, gard/denge ve Clash avantajı, fakat taahhüt kalır. Hazne yalnız geçerli fazla Tempo. Tahakküm tehdit karmaşıklığı ve koordinasyonu etkiler; tek rakibi saldırısız bırakmaz, boss temel repertuvarını silmez, taahhüt edilmiş hamleyi keyfî durdurmaz.
- İnsan: Sığınak normal Gard spamıyla sınırsız oluşmaz; zamanlanmış savunma/gerçek ağır tehdit. Gard korumasına sınırlı ek etki önerisi açık. Arındırıcı fiziksel kilit veya momentum kaybını normal debuff diye silmez. Azim'in tanımlı kontrol direnci korunur fakat bütün cezalandırma fırsatlarını kapatmaz.
- İblis: Normal Kabul'deki gerçek can kaybı ile Perfect Kabul'deki engellenen hasar ayrılır. Kan Adağı sahte hasar ödülü üretmez. Öz ve melez katalogları geçici; yeni düşman kimliklerine uyarlanır, garantili gard kırma sınırlandırılır. Başkalaşım gerçek uzuv/beden, hitbox, tutuş ve IK ile eşleşir; histerezis, minimum geçiş süresi, ortak rig yaklaşımı korunur. T4 ve İlkel İblis birbirini otomatik beslemez.

XP'nin temel sistemi korunur; Dash gerçek tehdit/açı oluşturma ve kullanma, Parry ardışık savunma/Clash/manuel karşılık, Cadence gerçek kalıp/çeşitli geçiş, Overdrive aktif baskıda yüksek Tempo/kırılma, İnsan teknik savunma/ritim/manuel Riposte, İblis Perfect Kabul/Clash/başarılı saldırı zinciri. Normal Gard farmı yok. Negatif XP sadece doğrulanabilir hataya, aynı olayın gereksiz zincirleme cezası yok, ölüm ek XP kaybı vermez. 25 seviyelik XP eğrisi ve ilerleme hızı henüz oynanarak doğrulanmadı. Kayıt göçü ve mevcut yatırımlar korunur.

## 13. Ortak sözleşmeler, açık ayrıntılar ve kabul koşulları (Aşama 13)

### 13.1 Mekanik sözleşmeler

- Eylem çözümü, eylem kilidi, cooldown, animasyon kuralları, tehdit kimliği, Tempo/Karşılık Gücü, hasar/gard/denge, ikincil tetikleme, Impact ve XP ortak sorumluluklardır. Eski merkezi altyapıdan yararlan; gerçek kodun uygunluğunu incele. İnisiyatif, saldırı baskısı ve rakibe özgü momentum bu altyapıyla tutarlı olmalıdır; sınıf/dosya isimleri dayatılmaz.
- Aynı tehdit tek birincil savunma ödülü. Farklı gerçek tehditler ayrı çözülebilir; tek gerçek eylem birden fazla uygun ağaca XP verebilir, aynı ağacın kapsayan ödülleri toplanmaz. Nabız çoklu isabetten otomatik çok adım üretmez. Mermi yelpazesi ve çok adımlı saldırıların kök/alt tehdit ilişkisi tanımlanmalı: fiziksel savunma ayrı mümkün olsa da tek eylemin ikincil ödülü çoğaltılmamalı.
- İkincil mermi, Nabız patlaması, Vurgu ek efekti, Gizli Sinerji, Çapraz Nabız ve perk proc'ları varsayılan olarak yeni birincil ödül/sonsuz tetikleme üretmez. Doğrudan oyuncu hamlesi ile türetilen efekt kökeni açık tutulur. Açık sınırlı istisnalar tanımlanabilir.
- Cooldown ve recovery alt sınırları, sınırsız iadeye karşı tekrar limitleri, dokunulmazlık ve hasar azaltma birleştirme sınırları. Kontrol direnci boss veya oyuncuyu sürekli kilitleme ya da sürekli bağışıklık üretmemeli. Momentum sınırlı; kontrol ve gard kırma sürekli zincirlenmez. Görsel irkilme fiziksel eylem kesilmesi değildir.
- Taahhüt, yanlış yön, düşman Parry'si, ağır sendeleme ve gerçek cezalandırma kilitleri önemini korur. Perk'lerin açık direnci sınırlı istisna; genel Tempo/animasyon hızı ile gizli bypass yok.
- Tekli ve kalabalık savaşlarda alternatif geçerli build; bir boss bir uzmanlaşmayı tümden geçersiz kılmaz. Ağaçlar arası kilit yok; aynı ağaç iki Büyük/Ustalık dalı aynı anda kullanılamaz. Respec/form değişimi ve kayıt yükleme eski etkileri temizler.
- Animasyon teması, hitbox, uyarı, hareket ve saldırı yönü tutarlı. Düşman girdiyi gizlice okumaz, taahhüt sonrası keyfî yön değiştirmez. Farklı FPS, time scale ve duraklatma sonucu değişmemeli.

### 13.2 Açık ayrıntılar (Fable'ın teknik planı / prototip)

Açı ve süreler, başarı/Perfect pencereleri, bağlamsal cooldown, bağımsız eylem kilitleri, silah hareket mesafeleri, ivme/dönüş, Dash dokunulmazlığı, birleşik girişler, gard/denge/hasar ve momentum formülleri, risk/ödül ve sınırlar; gerçek tehdit karmaşıklığı, oda yoğunluğu, AI repertuvarı, elit/boss profilleri ve saldırı uyumluluk tablosu; Tempo bütçesi/Alacak, kalp tetikleyicileri (normal Parry ayrıntısı §8.3), Karşılık Gücü tür bileşimi; XP hızı ve ekonomi; Yemin, Vurgu, İmza, Öz/melez ve jeton içerikleri; Hayalet Takası kontrolü ve diğer kısayollar; model/rig, klip üretimi, lisans ve kalite; gerçek saat, fizik, kayıt ve asset entegrasyonu. Önceki örnek sayıları zorunlu hale getirme. Önceki raporlardaki geçici kuralları açıkça ayır; gerçek repo ile belge uyuşmuyorsa karar farkını raporla.

### 13.3 Kabul koşulları (uygulama sırası değil)

Önceki deneyimin temel dersi: binlerce saf mantık testi, eğlenceli bir oynanışın kanıtı değildir. Tam kapsamlı üretimden önce gerçek Unity prototipinde savaşın kendisi kullanıcı tarafından oynanıp doğrulanmalı. Tek Duelist düellosu gerekli fakat yeterli değil: karma ve kalabalık oda, farklı yönler ve mermiler de temel kabul deneyimidir. Önerilen prototip Kılıç/İnsan, Duelist, Warden, Melee, Assassin ve menzilli tehdit; ağır ve hafif silah profilleri ve İblis de sonraki genişleme kararından önce uygun kapsamda gerçek oynanışla değerlendirilir. Nihai görev sırasını Fable seçer.

| Doğrulanacak deneyim | Kabul ölçütü |
|---|---|
| Aktif savunma | Sıradan sol tık spamı eğitimli düşmana karşı güvenli tek çözüm değil; blok ve Parry gerçekten saldırıya tepki verir. Melee sürüsü gereksiz uzun düello olmaz. |
| Yönlü Parry | Fare yönüne gelen tehdit karşılanır, ters yöndeki tehdit otomatik seçilmez. Farklı yönlerde doğru zamanlanan ardışık başarılar mümkün; boşa kullanım gerçek ceza. |
| Perfect Parry | Çoğu sıradan zinciri keser; ağır/boss hamlesi devam ederse yüksek gard hasarı ve görülebilir mekanik tepki vardır. |
| Cezalandırma | Düşman Perfect Parry'si sonrası saldırı/Clash kilidi hissedilir; Dash uygun ise kaçılabilir, değilse hızlı rakip isabet edebilir. Başarısız kararın bedeli vardır. |
| Clash | Gerçek temas gerekir; Parry'den ayırt edilen fiziksel sonuç; zincirde üstünlük artar, rakip de kazanır, momentum başka rakibe taşınmaz. |
| Hareket | Geri koşarken sol tık spamıyla güvenli Kite engellenir; serbest koşu hâlâ hızlı, saldırı adımı fiziksel ve okunur. |
| Warden | Aktif kalkan ön/yan/arka farkı üretir; önden spamın bedeli ve birden fazla geçerli çözüm var. |
| Assassin | Eski gizlilik hissi, görünür uyarı, isabet, doğru yönlü Parry ve uygun Clash, sona kalma görünürlüğü ve gerçek cezalandırma çalışır. |
| Kalabalık | Yakın dövüş ve mermi örtüşmeleri okunur; oyuncu farklı yönlerde Parry, Dash ve Clash ile kaynak kazanabilir; diğer rakipler yapay beklemez, kusursuz oyun cezalandırılmaz. |
| Birleşik hareketler | Dash+Parry, Dash+saldırı, manuel karşılık ve ayrılma girişleri gerçek sonuç ve ayırt edilebilir animasyon verir. |
| Boss ve elit | Elit farkı belli; boss aktif savunma ve dallanan saldırılarla zorlayıcı, yalnız HP süngeri değil. Çağırma duvar dışına çıkmaz. |
| Formlar | İnsan teknik, İblis fiziksel farklı deneyim; uygun Perfect Kabul hasarsız; her iki form kalabalık ve boss oynanabilir. |
| Ekonomi | Savunma çeşitliliği ödüllendirilir, tek rakip veya ikincil efekt farmı yok; yüksek Tempo cezalandırmayı ortadan kaldırmaz. |
| Modüler silah | Silah türü değişince mesh, tutuş, hitbox ve set birlikte değişir; bireysel silah override çalışır; görsel ve mekanik eşleşir. |
| Oynanış hissi | Kullanıcı gerçek klavye/fare ile karşılıklı hamlelerin hızlı, teknik ve tatmin edici olduğunu doğrular; sadece test harness geçişi kabul değil. |

Regresyonlar: gerçek Play Mode/Unity fiziği, kayıt gidiş-dönüş ve save yedeği, farklı FPS ve hitstop, eylem/tehdit sırası, respec/form değişimi, CanvasRenderer ve shader, oda/boss spawn, mevcut Hub ve kalp açılışları. Otomatik testler 486 uzmanlaşma dal kombinasyonunun mekanik kurallarını kapsayabilir; bu tüm build/ekonomi kombinasyonlarını veya eğlenceyi ispatlamaz. Riskli build'ler manuel sınanmalı: Demir Hükümdar (Akıncı/Çelik/Virtüöz/Taşkın/Azim), Kırılmaz Kale (Hayalet/Çelik/Virtüöz/Hazne/Muhafız), Ayna Fırtınası (Hayalet/Ayna/Rezonans/Tahakküm/Arındırıcı), Kan İmparatoru (Akıncı/Çelik/Rezonans/Taşkın/Kan Ayini), İlkel Felaket (Yarık/Çelik/Virtüöz/Taşkın/Başkalaşım), Mutlak Tahakküm ve Sınır Tanımaz. Fiziksel momentum, sürekli savunma, otomatik mermi, can/Tempo döngüsü, alan kilidi ve aşırı hız riskleri ayrı değerlendirilir.

---

## Ek A — 174 perk'in birleşik kataloğu

Aşağıdaki satırlar v1.1 belgesinden alınan özgün etki ve onaylı revizyon ile yeni V3 uyarlamasını birlikte gösterir. Sütunlar birbirinden bağımsız üç perk değildir; tek perk'in güncel davranışını tanımlar. Çelişki halinde V3 uyarlaması ve §2–13 ortak kuralları geçerlidir. Kesin sayılar eski belgede de açık olan dengeleme parametreleridir. Listede hiçbir ID çıkarılmaz.

### A.1 Dash — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| D01 | Temel | Hafif Adımlar | Dash cooldown'unu azaltır. | Cooldown indirimi birleşik eylem bedelini tamamen silemez. | İndirim/iade normal Dash cooldown’una uygulanır; zorunlu kilit, birleşik bedel ve alt sınır korunur. |
| D02 | Temel | Uzun Adım | Dash mesafesini artırır. | Korunur; ortak kurallar geçerli. | Yeni silah hareket profili ve yasal geçiş; taahhüt veya minimum hazırlık aşılmaz. |
| D03 | Temel | Akıcı Geçiş | Dash sonrası saldırıya geçişi hızlandırır. | Yasal animasyon geçiş pencerelerini hızlandırır. | Yeni silah hareket profili ve yasal geçiş; taahhüt veya minimum hazırlık aşılmaz. |
| D04 | Temel | Tehlikenin Kıyısı | Gerçek bir saldırıdan Dash ile kaçınmak ekstra Tempo kazandırır. | Tempo Savunma Bütçesi'ne tabi. | Gerçek kaçınma/anlamlı hücum; V3 üç katmanlı Savunma Bütçesi ve tekil olay. |
| D05 | Temel | İkinci Nefes | İki başarılı kaçınma sonrası Dash cooldown'unun bir kısmını geri verir. | Cooldown iadesi tekrar sınırına tabi. | İndirim/iade normal Dash cooldown’una uygulanır; zorunlu kilit, birleşik bedel ve alt sınır korunur. |
| D06 | Hayalet / Büyük | Sahte Suret | Gerçek saldırıdan başarılı kaçınma başlangıç noktasında suret bırakır; uygun düşman saldırıları sureti hedefleyebilir. | Korunur; ortak kurallar geçerli. | Suret/gizlilik etkisi yalnız uygun ve henüz taahhüt etmemiş düşman kararını etkiler; Hafif Suret hedef alınan gerçek suret değildir. |
| D07 | Hayalet / Büyük | Sessiz Geçiş | Suret kaybolduğunda düşmanın dikkatini konumsal olarak dağıtır. | Korunur; ortak kurallar geçerli. | Suret/gizlilik etkisi yalnız uygun ve henüz taahhüt etmemiş düşman kararını etkiler; Hafif Suret hedef alınan gerçek suret değildir. |
| D08 | Hayalet / Büyük | Hayalet Takası | Kısa süreli bağlamsal yeniden Dash girdisiyle suretin konumuna geri dönülür. | Yeni tam dokunulmazlık süresi başlatmaz. | Takas normal Dash niyetinden ayrılır; kilit aşılmaz, yeni i-frame yok, çoklu suret sınırlı. |
| D09 | Hayalet / Büyük | Kırık Suret | Surete isabet edildiğinde çevreye denge hasarı/tepki verir. | Görsel ve mekanik sendeleme ayrılır. | Denge tepkisi gerçek denge ve saldırı kesilebilirliğine bağlı. |
| D10 | Hayalet / Ustalık | Hayaletlerin Dansı | Üç surete kadar tutabilir; takas en son uygun surete yapılır. | Üç suret korunur, sınırsız takas yok. | Takas normal Dash niyetinden ayrılır; kilit aşılmaz, yeni i-frame yok, çoklu suret sınırlı. |
| D11 | Hayalet / Yan | Sessiz Adım | Henüz oyuncuyu algılamamış düşmanların Dash'i fark etmesini zorlaştırır. | Korunur; ortak kurallar geçerli. | Suret/gizlilik etkisi yalnız uygun ve henüz taahhüt etmemiş düşman kararını etkiler; Hafif Suret hedef alınan gerçek suret değildir. |
| D12 | Hayalet / Yan | Son Anda | Kritik canda oda başına ilk Dash daha uzun dokunulmazlık sağlar. | Dokunulmazlık süreleri üst üste eklenmez. | Kritik can ilk Dash i-frame avantajı, üst üste dokunulmazlık yok. |
| D13 | Hayalet / Yan | Hafif Suret | Kısa görsel art iz düşmanın takibini kesintiye uğratır. | Taahhüt edilmiş saldırıyı keyfî değiştirmez. | Suret/gizlilik etkisi yalnız uygun ve henüz taahhüt etmemiş düşman kararını etkiler; Hafif Suret hedef alınan gerçek suret değildir. |
| D14 | Akıncı / Büyük | Kör Nokta | Rakibin önünden arkasına yapılan Dash konumsal açıklık oluşturur. | Korunur; ortak kurallar geçerli. | Yönlü gard ve gerçek konumsal açıklık/hitbox; tek boss için gerçek farklı açıklık; sınırlı Dash iadesi ve erişim. |
| D15 | Akıncı / Büyük | Cerrahi Darbe | Açıklığı kullanan ilk isabet ilave denge hasarı verir. | Korunur; ortak kurallar geçerli. | Yönlü gard ve gerçek konumsal açıklık/hitbox; tek boss için gerçek farklı açıklık; sınırlı Dash iadesi ve erişim. |
| D16 | Akıncı / Büyük | Kesintisiz Takip | Açıklığı kullanarak düşman öldürmek Dash'i yeniler. | Zincirleme cooldown yenilemesi sınırlı. | İndirim/iade normal Dash cooldown’una uygulanır; zorunlu kilit, birleşik bedel ve alt sınır korunur. |
| D17 | Akıncı / Büyük | Yırtıcı Geçiş | Tek Dash birden fazla rakipte konumsal açıklık oluşturabilir. | Korunur; ortak kurallar geçerli. | Yönlü gard ve gerçek konumsal açıklık/hitbox; tek boss için gerçek farklı açıklık; sınırlı Dash iadesi ve erişim. |
| D18 | Akıncı / Ustalık | Ölüm Koreografisi | Farklı düşmanlardaki açıklıkları değerlendirerek sınırlı ücretsiz Dash zinciri oluşturur. | Tekli bosslarda farklı gerçek açıklıklara sınırlı alternatif tetikleme. | Yönlü gard ve gerçek konumsal açıklık/hitbox; tek boss için gerçek farklı açıklık; sınırlı Dash iadesi ve erişim. |
| D19 | Akıncı / Yan | Açılış Hamlesi | Odadaki ilk saldırgan Dash Tempo kazandırır. | Yalnız anlamlı saldırgan Dash Tempo verir. | Gerçek kaçınma/anlamlı hücum; V3 üç katmanlı Savunma Bütçesi ve tekil olay. |
| D20 | Akıncı / Yan | Zayıf Halka | Dash sonrası düşük canlı rakibe ilk saldırının erişimi artar. | Korunur; ortak kurallar geçerli. | Yönlü gard ve gerçek konumsal açıklık/hitbox; tek boss için gerçek farklı açıklık; sınırlı Dash iadesi ve erişim. |
| D21 | Akıncı / Yan | Yön Değişimi | Dash yönünün tersine yapılan saldırının hazırlığı hızlanır. | Silah minimum windup süresini aşamaz. | Yeni silah hareket profili ve yasal geçiş; taahhüt veya minimum hazırlık aşılmaz. |
| D22 | Yarık / Büyük | Mekânsal İz | Dash geçtiği yolda geçici mekânsal iz bırakır. | Korunur; ortak kurallar geçerli. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |
| D23 | Yarık / Büyük | Ağır Boşluk | İzden geçen düşman yavaşlar. | Boss hareket yavaşlatması sınırlı. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |
| D24 | Yarık / Büyük | Çekim Noktası | İzlerin kesişiminde çekim alanı oluşur. | Ağır/boss doğrudan çekilmez. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |
| D25 | Yarık / Büyük | Kırılma | Ağır saldırı alanı tüketerek denge/sendeleme etkisi oluşturur. | Korunur; ortak kurallar geçerli. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |
| D26 | Yarık / Ustalık | Uzayın Çöküşü | Üç izin çevrelediği bölge düşmanları içine çeker; ağır düşmanlar daha az etkilenir, boss yerinden sürüklenmez. | Çekilemeyen rakipte denge baskısı. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |
| D27 | Yarık / Yan | Dar Geçit | Duvarla erken kesilen Dash cooldown'unun bir kısmını iade eder. | Duvara Dash spam'iyle cooldown farmı yok. | İndirim/iade normal Dash cooldown’una uygulanır; zorunlu kilit, birleşik bedel ve alt sınır korunur. |
| D28 | Yarık / Yan | Tuzak Okuyucu | Dash yakın gizli tuzakları kısa süreliğine ortaya çıkarır. | Korunur; ortak kurallar geçerli. | Gizli tuzak bağımlılığı tamamlanınca etkin; şimdilik pasif. |
| D29 | Yarık / Yan | Sürtünme | Düşmana çok yakın Dash kısa yavaşlatma uygular. | Aktif saldırıyı sürekli yavaşlatmaz. | Alan etkisi taahhütlü hamleyi keyfî durdurmaz; ağır/boss çekilemezse denge alternatifi, kontrol sınırları. |

### A.2 Parry — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| P01 | Temel | Keskin Sezgi | Parry penceresini genişletir. | Bağlamsal bedeller ve zamanlama ayrımı korunur. | Doğru yön şart; zamanlama penceresi, bağlamsal bedel korunur. |
| P02 | Temel | Sağlam Duruş | Başarılı savunma sonrası denge/sendeleme direnci verir. | Korunur; ortak kurallar geçerli. | Başarılı savunma sonrası sınırlı kontrol direnci. |
| P03 | Temel | Hazır Kılıç | Savunma sonrası toparlanmayı hızlandırır. | Minimum recovery korunur. | Başarıya bağlı normal toparlanma; cezalandırma kilidi korunur. |
| P04 | Temel | Soğukkanlılık | Başarısız Parry'nin Tempo kaybını azaltır. | Korunur; ortak kurallar geçerli. | Başarısızlık Tempo cezası azalır, fiziksel ceza kalır. |
| P05 | Temel | Çeliğin Sesi | Parry ve Clash ilave denge hasarı verir. | Korunur; ortak kurallar geçerli. | Parry ilave GARD, Clash ilave DENGE baskısı verir. |
| P06 | Düellocu / Büyük | Çözülen Gard | Perfect Parry rakipte yönsel bir açıklık oluşturur. | Korunur; ortak kurallar geçerli. | Yönlü Perfect Parry gerçek açıklık açar. |
| P07 | Düellocu / Büyük | İkinci Niyet | Açıklığı hemen kullanmak yerine beklenirse sonraki saldırının uyarısı daha erken/belirgin okunur. | Korunur; ortak kurallar geçerli. | Açıklık kullanılmazsa uyarı okunabilirliği; hileli zaman değişimi yok. |
| P08 | Düellocu / Büyük | Kılıç Bağı | Açıklıktan karşılık vermek rakibin aynı saldırıyı kısa süre tekrar etmesini engeller. | Aynı rakip hamlesini sürekli kilitlemez. | Açıklıktan isabet geçici aynı saldırı kısıtı; sürekli kilit yok. |
| P09 | Düellocu / Büyük | Hüküm | Üç farklı saldırıya başarılı karşılık sonrası zayıflık; bosslarda belirgin denge hasarı. | Korunur; ortak kurallar geçerli. | Üç farklı gerçek saldırıya karşılık, boss denge alternatifi. |
| P10 | Düellocu / Ustalık | Kusursuz Düello | Karşılaşma içinde rakibin repertuvarı öğrenilir; öğrenilen saldırılara karşı daha geniş zamanlama ve güçlü karşılık. | Öğrenme Parry'yi otomatikleştirmez. | Her rakibin repertuvarı ayrı öğrenilir; otomatik Parry yok. |
| P11 | Düellocu / Yan | İlk İzlenim | Yeni düşman türünün ilk saldırı uyarısını belirginleştirir. | Korunur; ortak kurallar geçerli. | İlk gerçek saldırı uyarısı okunur. |
| P12 | Düellocu / Yan | Son Savunma | Kritik canda oda başına ilk başarılı Parry küçük iyileşme sağlar. | Yalnız gerçek tehditten iyileşme. | Kritik can, gerçek tehdit, sınırlı iyileşme. |
| P13 | Düellocu / Yan | Sabırlı Çelik | Saldırı yapmadan hazır bekleme sonrası Parry'nin recovery süresi kısalır. | Odaklanmış Parry ile sınırsız hız birikmez. | Hazır bekleme sonrası normal recovery, alt sınır. |
| P14 | Ayna / Büyük | Donmuş Mermi | Perfect Parry ile mermi saklanır ve oyuncunun çevresinde döner; yakın dövüşte sınırlı enerji mermisi üretilebilir. | Korunur; ortak kurallar geçerli. | Doğru yönlü Perfect Parry veya uygun Perfect Kabul; mermi/yakın enerji. |
| P15 | Ayna / Büyük | İrade | Sonraki saldırı girdisiyle saklanan mermi hedeflenen yöne salınır. | Yansıtma yönü dinamik animasyona uyarlanır. | Manuel saldırının seçilen yönüne salvo; hedef değişmez. |
| P16 | Ayna / Büyük | Prizma | Farklı kaynaklardan saklanan mermilerin türleri birleşik etkiler üretir. | Korunur; ortak kurallar geçerli. | Farklı meşru kaynaklar, geçici katalog yeniden dengelenir. |
| P17 | Ayna / Büyük | Ters Yörünge | Saklanan mermi başka bir gelen mermiyi engellemek için harcanabilir. | Otomatik mermi engelleme sınırlı kaynağı tüketir. | Bağımsız sınırlı mermi engelleme; yanlış yönlü Parry başarılı sayılmaz. |
| P18 | Ayna / Ustalık | Ayna Tacı | Beş mermi kapasitesi; tam doluyken sonraki Perfect Parry toplu salvo oluşturur. | Salvo sınırsız Tempo/Nabız üretmez. | Tam kapasite + geçerli Perfect savunma, ikincil salvo ödül üretmez. |
| P19 | Ayna / Yan | İz Sürücü | Yansıtılmış merminin kaynak düşmanı belirginleşir. | Korunur; ortak kurallar geçerli. | Gerçek kaynak düşman bilgisi. |
| P20 | Ayna / Yan | Cam Kırığı | Yansıtılan mermi duvara çarptığında küçük alan denge hasarı oluşturur. | Korunur; ortak kurallar geçerli. | İkincil alan denge etkisi, döngü yok. |
| P21 | Ayna / Yan | Son Işık | Yansıtılmış mermiyle öldürme yakındaki düşman mermilerini kısa süre yavaşlatır. | Mermi yavaşlatmaları üst üste birikmez. | Mermi yavaşlatma sınırlı; gerçek tehdit adaleti korunur. |
| P22 | Çelik / Büyük | Darbe Birikimi | Clash enerji biriktirir. | Clash sonucu ve çarpışma gücüne göre enerji. | Sonuca ve fiziksel güce göre ayrı Çelik enerjisi; kayıp farmı yok. |
| P23 | Çelik / Büyük | Kırılan Çember | Sonraki Clash'te biriken enerji alan denge/sendeleme etkisi oluşturur. | Korunur; ortak kurallar geçerli. | Enerji tüketen Clash alan denge baskısı; ikincil ödül yok. |
| P24 | Çelik / Büyük | Direnen Kılıç | Darbe alınırken enerji tüketerek sendelemeyi önleyebilir; can hasarı engellenmez. | Kontrol kaybını önler, can hasarını değil. | Uygun sendelemeye sınırlı direnç, can hasarı ve bütün kilitler silinmez. |
| P25 | Çelik / Büyük | Zincir Kopuşu | Farklı düşmanlarla Clash ek enerji üretir. | Aynı bossun farklı anlamlı saldırıları da katkı verir. | Farklı gerçek rakipler veya bossun farklı hamleleri; momentum taşınmaz. |
| P26 | Çelik / Ustalık | Çeliğin İsyanı | Tam enerjiyle sonraki Clash düşman saldırısının gücüne bağlı şok dalgası oluşturur. | Gerçek Clash üstünlüğü; boss sürekli kilitlenmez. | Tam enerji ve güçlü gerçek Clash: momentum üstünlüğünü yıkıcı alan dalgasına çevirir; boss alternatifi, döngü yok. |
| P27 | Çelik / Yan | Kıvılcım İzi | Clash kıvılcımları küçük düşmanları kısa tereddüde düşürür. | Korunur; ortak kurallar geçerli. | Küçük düşman tereddüdü taahhüt öncesi ve sınırlı. |
| P28 | Çelik / Yan | Sağlam Zemin | Clash geri savrulmasını azaltır. | Korunur; ortak kurallar geçerli. | Fiziksel geri savrulma azaltma; ezici kayıp cezası tümden kalkmaz. |
| P29 | Çelik / Yan | Meydan Okuma | Düşmanın ilgisini savaş yoldaşından oyuncuya çeker. | Korunur; ortak kurallar geçerli. | Yoldaş bağımlılığı tamamlanınca etkin; şimdilik pasif. |

### A.3 Cadence — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| C01 | Temel | Sabit Ritim | Tempo'nun doğal azalma hızını düşürür. | Bağlamsal Tempo kaybına uygulanır. | Bağlamsal Tempo/Es/Akış; zorunlu bekleme Es değil, pasif farm yok. |
| C02 | Temel | Nota Hafızası | Ölçü tamponunun hafıza süresini geliştirir. | Silaha özgü animasyon sürelerini hesaba katar. | Nota hafızası ve ipuçları beş evreli zamanlamaya, gerçek iptal/kesilme kurallarına uyarlanır. |
| C03 | Temel | Temiz Geçiş | Farklı eylem türleri arasındaki toparlanma süresini azaltır. | Yasal geçiş pencereleri dışında çalışmaz. | Yasal normal recovery/geçiş veya hazırlık geliştirilir; minimum süre ve cezalandırma kilidi korunur. |
| C04 | Temel | Ölçülü Sessizlik | Bilinçli Es sırasında Tempo kaybını azaltır. | Korunur; ortak kurallar geçerli. | Bağlamsal Tempo/Es/Akış; zorunlu bekleme Es değil, pasif farm yok. |
| C05 | Temel | Toparlanma | Kesilmiş kalıp sonrası ilk başarılı saldırı küçük Tempo kazandırır. | Boşluğa sahte kombo Tempo üretmez. | Gerçek ilk başarılı saldırı, boşluğa kombo ödülü yok. |
| C06 | Bestekâr / Büyük | Bağlı Nota | Vurgu'nun son notasını yeni kalıbın başlangıcı olarak korur. | Korunur; ortak kurallar geçerli. | Nota hafızası ve ipuçları beş evreli zamanlamaya, gerçek iptal/kesilme kurallarına uyarlanır. |
| C07 | Bestekâr / Büyük | Çift Yorum | Hub'da aynı Vurgu'ya alternatif nota dizisi oluşturulur. Normal/İmza kalıplarını kopyalayarak bedelsiz kolaylaştırma olmamalı. | Korunur; ortak kurallar geçerli. | Alternatif kalıp, tek yanlış nota ve Büyük Beste; yasal gerçek hareketler, fiziksel geçersizliği onaylamaz. |
| C08 | Bestekâr / Büyük | Doğaçlama | Sınırlı olarak tek yanlış notayı görmezden gelir; ortaya çıkan Vurgu daha zayıftır. | Yanlış notayı telafi eder; geçersiz eylemi onaylamaz. | Alternatif kalıp, tek yanlış nota ve Büyük Beste; yasal gerçek hareketler, fiziksel geçersizliği onaylamaz. |
| C09 | Bestekâr / Büyük | Motif | Üç farklı Vurgu sonrasında sonraki Vurgu'nun recovery'si azalır. | Recovery avantajı sınırlı. | Yasal normal recovery/geçiş veya hazırlık geliştirilir; minimum süre ve cezalandırma kilidi korunur. |
| C10 | Bestekâr / Ustalık | Büyük Beste | Oyuncu Hub'da üç mevcut kalıbı sıraya dizer; sırayla icra edilirse son Vurgu özgün güçlü etki kazanır. | Korunur; ortak kurallar geçerli. | Alternatif kalıp, tek yanlış nota ve Büyük Beste; yasal gerçek hareketler, fiziksel geçersizliği onaylamaz. |
| C11 | Bestekâr / Yan | Son Nota | Vurgu ile öldürme nota hafızasını uzatır. | Korunur; ortak kurallar geçerli. | Nota hafızası ve ipuçları beş evreli zamanlamaya, gerçek iptal/kesilme kurallarına uyarlanır. |
| C12 | Bestekâr / Yan | Ön Sezi | Kalıbın bitmesine bir nota kala sesli ipucu verir. | Korunur; ortak kurallar geçerli. | Nota hafızası ve ipuçları beş evreli zamanlamaya, gerçek iptal/kesilme kurallarına uyarlanır. |
| C13 | Bestekâr / Yan | Kusurlu Beste | Başarısız kalıp sonraki Es toleransını geliştirir. | Korunur; ortak kurallar geçerli. | Nota hafızası ve ipuçları beş evreli zamanlamaya, gerçek iptal/kesilme kurallarına uyarlanır. |
| C14 | Rezonans / Büyük | Saklı Vuruş | Es/boş halka adımı küçük bir gücü sonraki dolu adıma taşır; sınırlı birikim. | Es üzerinden birikim sınırlı. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C15 | Rezonans / Büyük | Ters Nabız | Başarılı kusursuz savunma ile halka yönünü sınırlı olarak tersine çevirir. | Tehdit başına bir yön değişimi. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C16 | Rezonans / Büyük | Armoni | Uyumlu art arda jetonlar ikinci jetonda özgün bir birleşik etki oluşturur. | Korunur; ortak kurallar geçerli. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C17 | Rezonans / Büyük | Senkop | Belirli Vurgu sonraki Es adımını atlar. | Korunur; ortak kurallar geçerli. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C18 | Rezonans / Ustalık | Kalbin Senfonisi | Tam turda gerçekten etkinleşen jetonların bileşimine göre rezonans: saldırı dalgası, savunma dengesi, iyileşme, karma Tempo/recovery gibi sonuçlar. | Yalnızca gerçekten etkinleşmiş jetonlar sayılır. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C19 | Rezonans / Yan | Kalp Hafızası | Yeni odadaki ilk geçerli jeton tetiklemesi Tempo kazandırır. | Oda geçişinden sınırsız Tempo yok. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C20 | Rezonans / Yan | Sessiz Atım | Es adımı tehditleri belirginleştirir. | Korunur; ortak kurallar geçerli. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C21 | Rezonans / Yan | Son Atım | Son düşmanı öldürmeye denk gelen iyileştirme jetonu daha etkili olur. | Korunur; ortak kurallar geçerli. | Yeni kalp/tehdit kimlikleri, gerçek jeton tetiklenmesi ve sınırlı ödül; ikincil döngü yok. |
| C22 | Virtüöz / Büyük | Legato | Farklı başarılı eylemler Akış biriktirir; geçişler hızlanır. | Farklı başarılı eylemler geçiş akıcılığı kazandırır. | Akış farklı başarılı eylemler; yalnız yasal normal takip/recovery iptali, aktif darbe ve rakip cezalandırması korunur. |
| C23 | Virtüöz / Büyük | Staccato | Hasar aşaması tamamlandığında doğru zamanda Dash/Parry ile recovery'nin bir kısmını iptal eder. | Aktif hasar aşaması tamamlanmadan iptal yok. | Akış farklı başarılı eylemler; yalnız yasal normal takip/recovery iptali, aktif darbe ve rakip cezalandırması korunur. |
| C24 | Virtüöz / Büyük | Crescendo | Yeni ve farklı başarılı eylem Akış süresini uzatır. | Anlamlı farklı eylemlerle Akış uzar. | Akış farklı başarılı eylemler; yalnız yasal normal takip/recovery iptali, aktif darbe ve rakip cezalandırması korunur. |
| C25 | Virtüöz / Büyük | Fermata | Bilinçli Es sırasında sınırlı süre Akış/Tempo kaybını durdurur. | Korunur; ortak kurallar geçerli. | Bağlamsal Tempo/Es/Akış; zorunlu bekleme Es değil, pasif farm yok. |
| C26 | Virtüöz / Ustalık | Kesintisiz İcra | Maksimum Akışta kısa süre daha güçlü recovery iptali; farklı başarılı hareketlerle sürdürülür, tekrar spam'iyle değil. | Minimum recovery/cooldown korunur. | Akış farklı başarılı eylemler; yalnız yasal normal takip/recovery iptali, aktif darbe ve rakip cezalandırması korunur. |
| C27 | Virtüöz / Yan | Temiz Kapanış | Normal zincirin son adımıyla öldürme recovery'yi azaltır. | Recovery alt sınırı korunur. | Yasal normal recovery/geçiş veya hazırlık geliştirilir; minimum süre ve cezalandırma kilidi korunur. |
| C28 | Virtüöz / Yan | Karşı Ritim | Başarılı Parry sonrası daha erken Dash geçişi sağlar. | Geçiş hızlanır, cooldown yok edilmez. | Yasal normal recovery/geçiş veya hazırlık geliştirilir; minimum süre ve cezalandırma kilidi korunur. |
| C29 | Virtüöz / Yan | Sessiz Başlangıç | Savaş dışından ilk saldırının hazırlığı daha kısadır. | Korunur; ortak kurallar geçerli. | Yasal normal recovery/geçiş veya hazırlık geliştirilir; minimum süre ve cezalandırma kilidi korunur. |

### A.4 Overdrive — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| O01 | Temel | Hararet | Art arda başarılı saldırılarda Tempo kazanımı artar. | Anlamlı doğrudan saldırılar Tempo getirir. | Gerçek saldırı/Tempo/tehdit olguları ve sınırlı kademe bonusu; spam ve ikincil üretim yok. |
| O02 | Temel | Eşik İvmesi | Tempo kademe artışı kısa hareket hızı verir. | Korunur; ortak kurallar geçerli. | Gerçek saldırı/Tempo/tehdit olguları ve sınırlı kademe bonusu; spam ve ikincil üretim yok. |
| O03 | Temel | Dirençli Zirve | Yüksek Tempoda sendeleme direnci verir. | Korunur; ortak kurallar geçerli. | Gerçek saldırı/Tempo/tehdit olguları ve sınırlı kademe bonusu; spam ve ikincil üretim yok. |
| O04 | Temel | Kalan Ateş | Yüksek Tempoda öldürme ekstra Tempo kazandırır. | Öldürme bonusu ikincil efektle çoğaltılmaz. | Gerçek saldırı/Tempo/tehdit olguları ve sınırlı kademe bonusu; spam ve ikincil üretim yok. |
| O05 | Temel | Yükseliş | Düşük kademeden hızla yükselmek ekstra Tempo verir. | Aynı eşikleri tekrar geçerek farm yok. | Gerçek saldırı/Tempo/tehdit olguları ve sınırlı kademe bonusu; spam ve ikincil üretim yok. |
| O06 | Taşkın / Büyük | Kırılan Sınır | Maksimum Tempo üzerindeki geçerli kazanımı taşkın enerjisine çevirir. | Korunur; ortak kurallar geçerli. | Taşkın, overflow ve T4 korunur; fiziksel üstünlük ve recovery, risk/taahhüt ve cezalandırma korunur. |
| O07 | Taşkın / Büyük | Aşırı Isınma | Taşkınla birlikte güç ve alınan hasar artar. | Korunur; ortak kurallar geçerli. | Taşkın, overflow ve T4 korunur; fiziksel üstünlük ve recovery, risk/taahhüt ve cezalandırma korunur. |
| O08 | Taşkın / Büyük | Çatlayan Beden | Yüksek taşkında iyileşme/yenilenme azalır, denge hasarı artar. | Korunur; ortak kurallar geçerli. | Taşkın, overflow ve T4 korunur; fiziksel üstünlük ve recovery, risk/taahhüt ve cezalandırma korunur. |
| O09 | Taşkın / Büyük | Kontrollü Tahliye | Oyuncu taşkın enerjisini isteğe bağlı boşaltarak kırılganlığını azaltır. | Korunur; ortak kurallar geçerli. | Taşkın, overflow ve T4 korunur; fiziksel üstünlük ve recovery, risk/taahhüt ve cezalandırma korunur. |
| O10 | Taşkın / Ustalık | Dördüncü Eşik | Tam taşkında geçici T4; çok güçlü, hızlı azalan, ağır hata bedelli durum. Sonrasında tekrar kullanım sınırı. | T4 animasyon okunabilirliğini yok etmez. | Taşkın, overflow ve T4 korunur; fiziksel üstünlük ve recovery, risk/taahhüt ve cezalandırma korunur. |
| O11 | Taşkın / Yan | Kızıl Uyarı | Yüksek Tempoda ölümcül saldırıların uyarıları belirginleşir. | Korunur; ortak kurallar geçerli. | Uyarı ve normal recovery avantajı; minimum süre ve gerçek hata cezası. |
| O12 | Taşkın / Yan | Son Köz | Yüksek kademeden düşüş sonrası ilk küçük darbenin Tempo cezası azalır. | Korunur; ortak kurallar geçerli. | Uyarı ve normal recovery avantajı; minimum süre ve gerçek hata cezası. |
| O13 | Taşkın / Yan | Sınır Refleksi | Maksimum Tempo'ya erişim kalan recovery'yi kısaltır. | Recovery iadesi sınırlı. | Uyarı ve normal recovery avantajı; minimum süre ve gerçek hata cezası. |
| O14 | Hazne / Büyük | Gizli Hazne | Fazla Tempo'yu rezervde depolar. | Yalnız meşru fazla Tempo depolanır. | Hazne yalnız meşru fazla Tempo, ortak tüketim; kendi kendini beslemez, run sınırı korunur. |
| O15 | Hazne / Büyük | Saklı Güç | Sınırlı kapasiteli, kendiliğinden azalmayan rezerv oluşturur. | Korunur; ortak kurallar geçerli. | Hazne yalnız meşru fazla Tempo, ortak tüketim; kendi kendini beslemez, run sınırı korunur. |
| O16 | Hazne / Büyük | Geri Besleme | Rezerv, kritik Tempo durumunda manuel veya otomatik aktarılır. | Manuel ve otomatik kullanım ortak tüketim kuralları. | Hazne yalnız meşru fazla Tempo, ortak tüketim; kendi kendini beslemez, run sınırı korunur. |
| O17 | Hazne / Büyük | Bedelin Karşılığı | Ağır darbenin Tempo kaybının bir kısmını rezervden karşılar. | Korunur; ortak kurallar geçerli. | Hazne yalnız meşru fazla Tempo, ortak tüketim; kendi kendini beslemez, run sınırı korunur. |
| O18 | Hazne / Ustalık | İkinci Zirve | Tam rezervle geçici olarak normal Tempo tüketimi rezervden karşılanır; rezerv bitene kadar ana Tempo korunur. | Rezerv tüketilirken kendini bedelsiz beslemez. | Hazne yalnız meşru fazla Tempo, ortak tüketim; kendi kendini beslemez, run sınırı korunur. |
| O19 | Hazne / Yan | Savaş Öncesi | Dinlenme odasından sonra küçük Tempo miktarı korunur. | Korunur; ortak kurallar geçerli. | Dinlenme/ilk meşru fazla Tempo ve bekleyiş avantajı; farm ve sınırsız denge yok. |
| O20 | Hazne / Yan | Kayıp Kıvılcım | İlk fazla Tempo sonraki saldırıya küçük denge hasarı ekler. | Denge bonusu sınırlı. | Dinlenme/ilk meşru fazla Tempo ve bekleyiş avantajı; farm ve sınırsız denge yok. |
| O21 | Hazne / Yan | Derin Nefes | Saldırmadan ve darbe almadan kısa bekleme sınırlı Tempo koruması sağlar. | Bilinçli bekleme, pasif farm değil. | Dinlenme/ilk meşru fazla Tempo ve bekleyiş avantajı; farm ve sınırsız denge yok. |
| O22 | Tahakküm / Büyük | Baskı Alanı | Yüksek Tempo'da alan oluşur; kapsam kademeyle artar. | Korunur; ortak kurallar geçerli. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O23 | Tahakküm / Büyük | Ağır İrade | Alandaki düşmanın denge yenilenmesi yavaşlar. | Korunur; ortak kurallar geçerli. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O24 | Tahakküm / Büyük | Tereddüt | Küçük düşmanlar saldırı kararından önce gecikebilir; hedef başına cooldown. | Taahhüt edilmiş saldırıyı iptal etmez, sonraki kararı etkiler. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O25 | Tahakküm / Büyük | Yayılan Otorite | Gard kırma baskıyı yakındaki rakiplere yayar. | Sonsuz gard kırma zinciri yok. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O26 | Tahakküm / Ustalık | Hükümranlık | T3 sürdürüldüğünde geniş alan, zor gard yenilenmesi ve düşman koordinasyon baskısı; elit/boss sınırlı etkilenir. | Boss temel saldırı repertuvarını devre dışı bırakmaz. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O27 | Tahakküm / Yan | Heybet | Odada ilk T3 erişiminde uygun küçük düşmanlarda kısa tereddüt. | Korunur; ortak kurallar geçerli. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O28 | Tahakküm / Yan | Kırılgan Cesaret | Yakın elit düşmanın gard kırma fırsatı belirginleşir. | Korunur; ortak kurallar geçerli. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |
| O29 | Tahakküm / Yan | Son Direniş | Son düşmanın yüksek Tempo altında denge yenilenmesi azalır. | Korunur; ortak kurallar geçerli. | Tahakküm yeni tehdit karmaşıklığı ve gard/denge; taahhüt öncesi sınırlı baskı, tek rakip/boss susmaz, sonsuz kontrol yok. |

### A.5 İnsan — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| H01 | Temel | Özgür İrade | Olumsuz etkilerin süresini azaltır. | Korunur; ortak kurallar geçerli. | İnsan teknik savunma ve istikrar; minimum recovery, yalnız gerçek kalp tetiklenmesi. |
| H02 | Temel | Sarsılmaz Adım | İnsan Adım hareketinin yön/hareket kontrolünü geliştirir. | Korunur; ortak kurallar geçerli. | İnsan teknik savunma ve istikrar; minimum recovery, yalnız gerçek kalp tetiklenmesi. |
| H03 | Temel | Berrak Zihin | Sendeleme sonrası kontrol daha hızlı kazanılır. | Minimum recovery korunur. | İnsan teknik savunma ve istikrar; minimum recovery, yalnız gerçek kalp tetiklenmesi. |
| H04 | Temel | İnsanlığın Ateşi | Düşük can seviyesinde alınan iyileştirme güçlenir. | Korunur; ortak kurallar geçerli. | İnsan teknik savunma ve istikrar; minimum recovery, yalnız gerçek kalp tetiklenmesi. |
| H05 | Temel | Kırık Boynuz | İnsan Kalbi doğal tetiklenme verimliliği artar. | Sadece geçerli İnsan Kalbi tetiklemeleri. | İnsan teknik savunma ve istikrar; minimum recovery, yalnız gerçek kalp tetiklenmesi. |
| H06 | Muhafız / Büyük | Sığınak | Gerçek düşman saldırısını başarıyla engellemek konumda geçici hasar azaltıcı alan yaratır; oyuncu ve müttefikler yararlanır. | Koruma alanları sınırsız üst üste birikmez. | Sığınak gerçek zamanlanmış/ağır savunma; normal Gard spamı değil, koruma yığılmaz; solo alternatif ve run sınırı korunur. |
| H07 | Muhafız / Büyük | Fedakârlık | Yoldaşa yöneltilen hasarın bir kısmını azaltarak üstlenir. Yalnız oynarken Sığınak içindeki ilk ağır darbeye ilave koruma. | Korunur; ortak kurallar geçerli. | Sığınak gerçek zamanlanmış/ağır savunma; normal Gard spamı değil, koruma yığılmaz; solo alternatif ve run sınırı korunur. |
| H08 | Muhafız / Büyük | Son Kale | Sığınaktaki ilk ağır darbe oyuncuyu savuramaz; alan ardından zayıflar. | Savrulmayı önler, hasarı tamamen yok etmez. | Sığınak gerçek zamanlanmış/ağır savunma; normal Gard spamı değil, koruma yığılmaz; solo alternatif ve run sınırı korunur. |
| H09 | Muhafız / Büyük | Koruyucu Mühür | Alan dışına çıkınca korumanın küçük bölümü kısa süre taşınır. | Korunur; ortak kurallar geçerli. | Sığınak gerçek zamanlanmış/ağır savunma; normal Gard spamı değil, koruma yığılmaz; solo alternatif ve run sınırı korunur. |
| H10 | Muhafız / Ustalık | İnsanlığın Son Kalesi | Sığınak içindeki ölümcül darbede alan kendini feda eder, oyuncu hayatta kalır ve kısa koruma kazanır. Run başına bir kez. | Korunur; ortak kurallar geçerli. | Sığınak gerçek zamanlanmış/ağır savunma; normal Gard spamı değil, koruma yığılmaz; solo alternatif ve run sınırı korunur. |
| H11 | Muhafız / Yan | Güven Veren Varlık | Yakındaki savaş yoldaşları sendelemeden daha hızlı toparlanır. | Korunur; ortak kurallar geçerli. | Yoldaş sistemi bekleniyor; pasif. |
| H12 | Muhafız / Yan | Güvenli Adım | Tuzak odasındaki ilk tuzak hasarı azalır. | Korunur; ortak kurallar geçerli. | Tuzak hasarına karşı özgün koruma, tuzak içeriğiyle doğrulanır. |
| H13 | Muhafız / Yan | Merhamet | Kritik canlı yoldaşı gerçek tehlikeden korumak sınırlı küçük iyileşme sağlar. | Yoldaşsız savaşlarda da sınırlı koruma ödülü; kesin tetikleyici açık. | Gerçek yoldaş koruma veya sınırlı solo alternatif; iyileşme bütçesi. |
| H14 | Arındırıcı / Büyük | Arınma | Belirli aralıklarla başarılı İnsan Kalbi tetiklemesi temizlenebilir olumsuz etkiyi kaldırır. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H15 | Arındırıcı / Büyük | Koparılan Bağ | Gard kırma düşmanın dış kaynaklardan aldığı geçici güçlendirmeleri keser. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H16 | Arındırıcı / Büyük | Saf Çelik | Bağı koparılan düşman güçlendirmeyi kısa süre yeniden kazanamaz. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H17 | Arındırıcı / Büyük | Temizlenen Toprak | Arınma çevredeki temizlenebilir düşman enerji alanlarını geçici etkisizleştirir. | Yalnız temizlenebilir alanlar; boss temel mekanikleri silinmez. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H18 | Arındırıcı / Ustalık | Beyaz Alev | Temizlenen etkiler/koparılan bağlar enerji üretir; doluyken sonraki gard kırma zincirleme arındırma dalgası verir. Boss temel mekanikleri silinmez; uygun durumlarda denge hasarı. | Arındırılabilir etkisi olmayan bosslarda gerçek gard/denge kırmalarından sınırlı alternatif enerji. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H19 | Arındırıcı / Yan | Temiz Nefes | Oda geçişinde önceki odadan taşınan temizlenebilir olumsuz etkiler kalkar. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H20 | Arındırıcı / Yan | Hakikatin Gözü | Başka düşmanları güçlendiren rakipler belirginleşir. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H21 | Arındırıcı / Yan | Saf Kan | Aynı olumsuz etki kısa sürede tekrarlanırsa etkisi hafifler. | Korunur; ortak kurallar geçerli. | Yalnız temizlenebilir etkiler; fiziksel cezalandırma ve momentum silinmez; boss alternatifleri korunur. |
| H22 | Azim / Büyük | Sınav | Gerçek ağır saldırıdan başarıyla kurtulmak İrade kazandırır; aynı saldırıyla sınırsız birikim ve bilerek hasar alma yok. | Gerçek ağır saldırıdan başarılı kurtulma; sahte tehdit yok. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H23 | Azim / Büyük | Kararlılık | İrade tüketerek sonraki ağır sendelemeyi engeller; can hasarını engellemez. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H24 | Azim / Büyük | Sonuna Kadar | Düşük canda başarılı savunma ve doğrudan saldırılar İrade'nin korunmasını sağlar. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H25 | Azim / Büyük | Boyun Eğmez | Ağır saldırıya karşılık sonrası aynı kontrol etkisine geçici direnç. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H26 | Azim / Ustalık | Ölümlünün Zaferi | Tam İrade'de geçici kararlılık; ağır kontrol etkilerine direnç, başarılı karşılıklarda yüksek denge hasarı. Ölümsüzlük vermez. | Sürekli süper zırh oluşturmaz. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H27 | Azim / Yan | Ayağa Kalk | Oda başına ilk ağır savrulma sonrası daha hızlı ayağa kalkar. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H28 | Azim / Yan | Son Umut | Kritik canla elit öldürme küçük iyileşme sağlar. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |
| H29 | Azim / Yan | Yıkılmayan | Kontrol etkisinden kurtulduktan sonraki ilk başarılı saldırı ilave denge hasarı verir. | Korunur; ortak kurallar geçerli. | İrade ve gerçek ağır tehdit/direnç; tanımlı kontrol istisnası var, tüm kilit/hasar silinmez, sürekli süper zırh yok. |

### A.6 İblis — 29 perk

| ID | Tür / dal | Perk | Özgün etki | v1.1 ek kuralı | V3 uyarlaması |
|---|---|---|---|---|---|
| I01 | Temel | İblis Kanı | Can çalma verimliliği artar. | Can çalma gerçek doğrudan hasara göre. | Perfect Kabul, gerçek zincir ve Gölge Atılması; gerçek doğrudan hasar/kalp, bütçe ve hız sınırı. |
| I02 | Temel | Vahşi İçgüdü | Gölge Atılması sırasında düşmanla temas kontrolü gelişir. | Korunur; ortak kurallar geçerli. | Perfect Kabul, gerçek zincir ve Gölge Atılması; gerçek doğrudan hasar/kalp, bütçe ve hız sınırı. |
| I03 | Temel | Derin Açlık | Kanlı Kabul'ün hasarı güce dönüştürme verimliliği artar. | Kanlı Kabul'ün ürettiği Tempo Savunma Bütçesi'ne tabi. | Perfect Kabul, gerçek zincir ve Gölge Atılması; gerçek doğrudan hasar/kalp, bütçe ve hız sınırı. |
| I04 | Temel | Kızıl Damar | Zincir kombo kesilince hız birikiminin küçük kısmı korunur. | Hız birikimi okunabilirlik sınırını aşamaz. | Perfect Kabul, gerçek zincir ve Gölge Atılması; gerçek doğrudan hasar/kalp, bütçe ve hız sınırı. |
| I05 | Temel | Kadim Nabız | İblis Kalbi doğal tetiklenme verimliliği artar. | Yalnız geçerli İblis Kalbi tetiklemeleri. | Perfect Kabul, gerçek zincir ve Gölge Atılması; gerçek doğrudan hasar/kalp, bütçe ve hız sınırı. |
| I06 | Kan Ayini / Büyük | Kan Adağı | İsteğe bağlı mevcut canın küçük kısmını feda ederek Kan Mührü oluşturur. Tek başına XP/Tempo üretmez. | Kendi canını feda etmek XP/Tempo/hasar alma ödülü vermez. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I07 | Kan Ayini / Büyük | Kızıl Zırh | Kan Mührü tüketerek sonraki ağır saldırıya geçici hasar azaltma. | Korunur; ortak kurallar geçerli. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I08 | Kan Ayini / Büyük | Kan Borcu | Düşmanı mühürle işaretler; ona başarılı karşı saldırılar feda edilen canın bir kısmını geri kazandırır. | Geri kazanılan can ödenen bedelle sınırlı. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I09 | Kan Ayini / Büyük | Kurban Çemberi | Kan Borcu tamamlanınca rakibin konumunda kısa kan alanı; alandaki başarılı doğrudan saldırılar iyileştirir. | Alanın toplam iyileştirme bütçesi sınırlı. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I10 | Kan Ayini / Ustalık | Kızıl Ahit | Düşmanla anlaşma boyunca can kapasitesinin bir kısmı mühürlü ve iyileştirilemez; koşullu zaferle kapasite açılır ve kayıp canın kısmı geri gelir. Başarısızlıkta iyileşme ödülü yok. Bosslarda öldürme yerine savaş hedefi kullanılabilir. | Bosslarda gerçekleştirilebilir savaş hedefleri. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I11 | Kan Ayini / Yan | Acının Hatırası | Ağır darbe sonrası ilk başarılı saldırının can çalması artar. | Kendi canını feda etmek tetiklemez. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I12 | Kan Ayini / Yan | Son Damla | Fazla iyileştirmenin küçük bölümü sonraki iyileştirmeye geçici bonus olur. | Fazla iyileşme sınırsız birikim oluşturmaz. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I13 | Kan Ayini / Yan | Kan Kokusu | Kritik canlı düşmanın görüş engeli arkasındaki konumu kısa süre görünür. | Korunur; ortak kurallar geçerli. | Kan ekonomisi: gerçek kısmi can kaybı ile engellenen hasar ayrılır, öz fedakârlığı sahte ödül değil; can bütçesi ve boss hedefi korunur. |
| I14 | Yutucu / Büyük | Öz Yutumu | Uygun düşmanın gardını kırıp başarılı karşı saldırı yapınca geçici öz alınır. | Aynı rakipten sınırsız tekrar öz alınmaz. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I15 | Yutucu / Büyük | Yabancı Güç | Özün düşman türüne özgü geçici savaş özelliği kazanılır. | Korunur; ortak kurallar geçerli. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I16 | Yutucu / Büyük | Sindirim | Öz manuel tüketilerek türüne göre anlık fayda alınır. | Korunur; ortak kurallar geçerli. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I17 | Yutucu / Büyük | Meşru Olmayan Miras | Aynı anda iki farklı tür öz taşınabilir; aynı tür birikmez. | Korunur; ortak kurallar geçerli. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I18 | Yutucu / Ustalık | Tanrıların Sofrası | İki farklı öz birleşerek geçici melez güç oluşturur. Elit ve boss özleri önceden tasarlanmış oyuncu uyarlamalarıdır, tüm düşman yetenekleri kopyalanmaz. | Tekli bosslarda farklı aşamalardan veya önceki özlerden melez güç mümkün. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I19 | Yutucu / Yan | Artık Öz | Elit ölünce kalan özü toplamak küçük iyileşme sağlar. | Korunur; ortak kurallar geçerli. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I20 | Yutucu / Yan | Avın Hafızası | Aynı türden ikinci düşmanın ilk saldırı uyarısı belirginleşir. | Korunur; ortak kurallar geçerli. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I21 | Yutucu / Yan | Zehirli Lokma | Temizlenebilir olumsuz etki doğal olarak bittiğinde küçük Tempo kazanımı. | Kasten tekrarlanan olumsuz etkiden Tempo farmı yok. | Öz ve melezler yeni arketip davranışlarına uyarlanır; garanti gard kırma sınırlanır, tekli boss alternatifi ve tüketim/tekrar sınırı. |
| I22 | Başkalaşım / Büyük | Uyanan Beden | Başarılı anlamlı İblis eylemleri dönüşüm enerjisi üretir. | Yalnız anlamlı İblis eylemleri dönüşüm enerjisi. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I23 | Başkalaşım / Büyük | Kemik Kabuk | Kanlı Kabul ve Clash ağırlığı kemiksi zırh geliştirir; ağır kontrol etkilerine direnç. | Korunur; ortak kurallar geçerli. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I24 | Başkalaşım / Büyük | Yırtıcı Uzuvlar | Doğrudan saldırı ve Vurgu ağırlığı kolları dönüştürür; belirli silah hareketlerinin fiziksel erişimi artar. | Görsel erişim ve gerçek saldırı alanı eşleşir. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I25 | Başkalaşım / Büyük | Gölge Damarları | Gölge Atılması/kaçınma ağırlığı bedeni kısmen gölgeye dönüştürür; hareket geçişleri gelişir. | Minimum recovery korunur. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I26 | Başkalaşım / Ustalık | İlkel İblis | Tam enerjiyle geçici ileri dönüşüm; baskın başkalaşım güçlenir ve ikinci başkalaşımın sınırlı özelliği eklenir. Bittiğinde yeniden enerji gerekir. | T4'ü otomatik beslemez. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I27 | Başkalaşım / Yan | Boynuzların Sezgisi | Görüş dışından başlayan ağır saldırıların sesli uyarısı belirginleşir. | Korunur; ortak kurallar geçerli. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I28 | Başkalaşım / Yan | Kemik Yenilenmesi | Ağır kontrol etkisinden sonra benzerine kısa direnç sağlar. | Korunur; ortak kurallar geçerli. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |
| I29 | Başkalaşım / Yan | Gölgenin Hatırası | Gölge Atılması ile geçilen düşmanın sonraki takipli saldırısının takibi biraz erken biter. | Sadece henüz taahhüt edilmemiş saldırının takip kararını etkiler. | Gerçek eylem enerjisi ve fiziksel beden; tutuş/IK/hitbox eşleşir, histerezis, normal geçiş sınırı, T4 bağımsız, uyarı ve taahhüt korunur. |

### A.7 Ek form uyarlamaları

Düellocu ve ortak Parry perk’leri İblis formunda uygun zamanlanmış Kanlı Kabul ve Clash ile; Ayna uygun Perfect Kabul ile enerji saklar; Çelik Clash temelli çalışır. İnsan’ın Perfect Parry avantajı ve İblis’in fiziksel üstünlüğü ayrı kalır. Başkalaşım gerçek model parçaları ve uzuvlar, ortak rig, histerezis ve minimum geçiş süresi ile uygulanır. Öz ve melez tabloları önceki uygulamadaki geçici değerlerdir, nihai içerik değildir.

## Ek B — Korunan ilerleme, sistemler arası bağlar ve UI

Bu ek v1.1 kararlarını tek dosyada taşır. Sayısal örnekler ve açık kararlar V3 kabul şartı değildir. V3 §7–8 ve §12–13 yeni savaş ve tetikleyici kurallarında önceliklidir.

### B.2 Skill Tree mimarisi (onaylı)

| Ağaç | Uzmanlaşmalar |
|---|---|
| Dash | Hayalet / Akıncı / Yarık |
| Parry | Düellocu / Ayna / Çelik |
| Cadence | Bestekâr / Rezonans / Virtüöz |
| Overdrive | Taşkın / Hazne / Tahakküm |
| İnsan | Muhafız / Arındırıcı / Azim |
| İblis | Kan Ayini / Yutucu / Başkalaşım |

Her ağaçta 5 Temel, 9 Yan (dal başına 3), 12 Büyük (dal başına 4), 3 Ustalık (dal başına 1) olmak üzere 29 perk vardır. Toplam 174 perk ve 18 uzmanlaşma. Her ağaçta tek uzmanlaşma aktif olabilir. Diğer iki dalın Büyük ve Ustalık perk'leri kilitli, Yan Perk'leri alınabilir. Ağaçlar arasında karşılıklı kilitleme/zayıflatma yoktur: Dash–Parry ve Cadence–Overdrive eski karşıtlıkları kaldırılır. Güçlü sinerjiler mümkün; bireysel risk ve bedeller korunur.

| Erişilebilir perk | Adet | Puan maliyeti | Toplam |
|---|---:|---:|---:|
| Temel | 5 | 1 | 5 |
| Yan (tüm dallar) | 9 | 1 | 9 |
| Büyük (seçili dal) | 4 | 2 | 8 |
| Ustalık (seçili dal) | 1 | 3 | 3 |
| Toplam | 19 | | 25 |

Maksimum seviye **25**, ağaç başına **25 puan**. Önceki 20 seviye/puan sınırı geçersizdir. Maksimum seviyede seçili dal ve bütün Yan/Temel perk'ler alınabilir; diğer dalın Büyük/Ustalık perk'leri hâlâ kilitli. Uzmanlaşmaya en az 3 Temel perk, ustalığa ilgili 4 Büyük perk ön koşulu önerilmiştir; Büyük perk zincirinin ayrıntılı kilit grafiği açık kalır. Temel dövüş mekanikleri perk yatırımı olmadan kullanılabilir. Dört temel ağacın XP ve puanları bağımsızdır; İnsan ve İblis ağaçları ise bu dört ağaçtan ayrı **ortak form XP/seviye/puan havuzunu** paylaşır. Yalnızca seçili formun ağacı aktif; diğer kalbin yeniden açılması diğer ağacı açmaz. Çatlak Ayna ile form değişiminde harcanmış form puanları iade edilir, ortak form seviyesi korunur. Hub'da ücretli respec; kesin bedel açık. Her yerde inceleme, yalnızca Hub'da düzenleme.

Dört temel ağacın dal kombinasyonu 3^4 = 81; iki form ve üç form dalı da dahil edilince 486 uzmanlaşma kombinasyonu. Silah, Yemin, jeton ve kısmi seviye dağılımları bunun dışında ek çeşitlilik oluşturur.

### B.4 XP, kalıcı ilerleme ve performans raporu (onaylı)

#### B.4.1 Kazanım ilkeleri

- XP başarılı, anlamlı eyleme ve gerçekten karşılaşılan tehdidin kalitesine göre kazanılır. Boşluğa eylem yapmak veya eğitim kuklası kullanmak kalıcı XP vermez.
- Aynı eylem birden fazla ağaca XP verebilir (örn. İnsan Adım ile son anda kaçınma: Dash ve form XP). Aynı ağacın birbirini kapsayan ödülleri (normal/Perfect Parry) iki kez verilmez; en yüksek uygun ödül kullanılır.
- Bir ağacı kullanmamak diğerini geliştirmeyi engellemez. Farklı eylemler teşvik edilir, uzmanlaşmış oyuncu çeşitlilik göstermedi diye cezalandırılmaz.
- Düşman başına tekrarlanan, yapay biçimde uzatılmış savaşların getirisi azalır. Gerçek uzun boss savaşları cezalandırılmaz. İkincil perk/Nabız hasarı kendi kendine yeni XP zinciri yaratamaz.
- Form XP sadece aktif formun uygun davranışlarından ortak form havuzuna yazılır. İkincil kalbe erişim ikinci bir form ağacı açmaz.
- Ağaç başına 25 seviye/puan; giderek zorlaşan XP eğrisi. İlk seviyelerde erişim hızlı, ileri seviyelerde ustalık gerektirir. Seviye 0'dan 25'e ilerleme ve seviye başına bir puan. Seviye savaşta artabilir; puan sadece Hub'da harcanır. Önceki 20 seviyelik örnek XP eğrisi geçersizdir, yeni 25 seviyelik eğri henüz belirlenmedi.
- Kazanılmış XP ölümle kaybedilmez; savaş sırasında uygulanmış doğrulanabilir hata cezaları geri verilmez. Seviye ve açılmış perk kaybı yoktur.

#### B.4.2 XP kaynakları — örnek taban değerleri (dengeye açık)

| Ağaç | Eylem | Örnek XP |
|---|---|---:|
| Dash | Gerçek saldırıdan kaçınma | 10 |
| Dash | Son anda kaçınma | 18 |
| Dash | Tehlikeli alan saldırısından kaçınma | 15 |
| Dash | Kaçış sonrası başarılı karşı saldırı | 6 |
| Dash | Dash ile saldırı açısı oluşturup kullanma | 8 |
| Parry | Başarılı Parry | 10 |
| Parry | Perfect Parry | 18 |
| Parry | Yansıtılan mermiyle isabet | 8 |
| Parry | Başarılı Clash | 14 |
| Parry | Kanlı Kabul sonrası başarılı karşılık | 14 |
| Cadence | Ölçü kalıbı tamamlama | 12 |
| Cadence | Zorlu Ölçü kalıbı | 22 |
| Cadence | Başarılı Çakışma | 16 |
| Cadence | Nabız halkasının tam turu | 10 |
| Cadence | Farklı başarılı eylemler zinciri | 8 |
| Cadence | İmza kombosu tamamlama | 25 |
| Overdrive | Yeni Tempo kademesi | 10 |
| Overdrive | T3'ü aktif savaşta koruma (sınırlı aralık) | 15 |
| Overdrive | Yüksek Tempoda gard kırma | 8 |
| Overdrive | Yüksek Tempoda öldürme | 10 |
| Overdrive | İnfaz | 18 |
| İnsan | Başarılı ritim vuruşu | 6 |
| İnsan | Son anda Adım ile kaçınma | 12 |
| İnsan | Riposte | 12 |
| İnsan | İnsan Kalbi başarılı tetiklenmesi | 5 |
| İnsan | Savaş yoldaşını gerçek tehlikeden koruma | 15 |
| İblis | Başarılı Kanlı Kabul | 12 |
| İblis | Gölge Atılması ile isabet | 8 |
| İblis | Zincir komboyu başarıyla sürdürme | 10 |
| İblis | İblis Kalbi başarılı tetiklenmesi | 5 |
| İblis | Kan patlamalı infaz | 18 |

Örnek tehdit çarpanları: gerçek tehdit yok ×0, normal ×1, güçlü ×1.2, elit ×1.5, mini boss ×1.75, boss ×2. Çarpan gerçek eylemle ilişkili düşmana göre; sadece boss odasında bulunmak yetmez. Birincil tehdit ödülü ile ağaca özgü ek başarı ve ikincil efektlerin ayrımı açık olmalıdır. İblis uzmanlaşmalarına özel yeni XP kaynaklarının gerekip gerekmediği ayrıca değerlendirilecek; sadece perk satın alanın XP üretebildiği kısır döngü oluşturulmaz.

#### B.4.3 Negatif XP (onaylı)

Doğrudan XP cezası, yalnızca doğrulanabilir savaş hatalarına uygulanır. Önerilen büyüklük karşılık gelen başarı ödülünün yaklaşık %20–35'i; kesin olay/çarpan değerleri dengelenir. Bir hata ilgili mekanik üzerinden cezalandırılır, tüm ağaçlarda zincirleme ceza yaratmaz. Seviye içi ilerleme sıfırın altına düşmez; XP borcu, seviye düşüşü ve perk kaybı yok. Ölüm ayrıca XP cezası vermez. Maksimum seviyede kalıcı seviye kaybı olmaz; performans hataları rapora yine kaydedilebilir.

| Ağaç | Doğrulanabilir hata örneği | Örnek ceza |
|---|---|---:|
| Dash | Gerçek tehditten kaçarken hasar almak | −4 |
| Dash | Hatalı Dash ile tuzağa yakalanmak | −3 |
| Parry | Gerçek saldırıya Parry zamanlamasını kaçırıp hasar almak | −5 |
| Parry | Başarısız Clash | −4 |
| Cadence | Açıkça tespit edilebilen hatalı Ölçü kalıbı | −2 |
| Cadence | Başarısız İmza kombosu | −5 |
| Overdrive | Hasarla Tempo kademesi kaybı | −4 |
| Overdrive | T3'ten T0'a doğrudan düşüş (aynı olayda kademeli ceza üst üste binmez) | −8 |
| İnsan | Ritim vuruşu zamanlamasını kaçırma | −2 |
| İnsan | Başarısız Riposte girişimi | −4 |
| İblis | Hatalı Kanlı Kabul zamanlaması | −5 |
| İblis | Düşman müdahalesiyle zincir kombo kaybı | −3 |

Boşluğa Dash/Parry, eylemi kullanmamak ve bilinçli kombo değişimi nötrdür; eşleşmeyen her nota hata değildir. Oyuncu niyetinin bilinmediği durumda Cadence cezası uygulanmaz. Karma tehditlerin çözümü ve gerçek hata tespiti teknik tasarım gerektirir.

#### B.4.4 Run sonu — Savaşın Yankıları

Detaylı rapor: ağaç bazında brüt pozitif XP, gerçek kaybedilen XP, net XP, yeni seviye/puan, başarı/başarısızlık adedi, başarı oranı, savaş tarzı özeti, temel eylem istatistikleri (Perfect Parry, Clash, Vurgu vb.). XP koruması nedeniyle nominal ceza ile fiilî kayıp farklı olabilir. Oyuncu hangi hareketlerden XP aldığını ve hangi hataları geliştirebileceğini görmeli. Mevcut Savaş Okuyucu / PlayerStyleAnalyzer'dan yararlanılması önerilir; kod uyumluluğu doğrulanacak.

### B.5 Sistemler arası etkileşimler (onaylı)

Silah saldırı biçimini, Ölçü hareket bileşimini, Nabız ek etkileri, Skill Tree mekanik davranışı, form gücün doğasını, Yemin silah-uzmanlaşma bağını ve İmza kişisel tekniği belirler. Sistemler birbirinin görevini gereksizce kopyalamaz.

#### B.5.1 Doğal ve Gizli Sinerjiler

Doğal sinerjiler ek perk satın almadan çalışır. Örnekler: Hayalet + Düellocu (yönsel açıklığı Hayalet Takası ile kullanma), Yarık + Tahakküm (rakipleri baskı alanında tutma), Rezonans + Muhafız (İnsan Kalbi ve Sığınak), Taşkın + Kan Ayini (can ve Tempo'yu birlikte riske atma).

Gizli Sinerjiler özel küçük etkileşimlerdir; keşfedildiğinde Hub Arşivi'ne yazılır. Zorunlu meta veya doğrudan sınırsız güç kaynağı olmamalıdır. Aşağıdaki örnekler nihai katalog değildir:

| Dal çifti | Sinerji | Etki |
|---|---|---|
| Hayalet + Ayna | Kırık Yansıma | Hayalet Takası ile saklanan mermilerin atış yönü yeni konuma uyarlanır. |
| Yarık + Çelik | Mekânsal Çarpışma | Çekim alanındaki Clash merkezde küçük denge dalgası oluşturur. |
| Ayna + Arındırıcı | Saf Yansıma | Yansıtılan uygun zehirli mermi arındırıcı özellik kazanır. |
| Yutucu + Rezonans | Yabancı Ritim | Taşınan öz ve uyumlu Nabız jetonu özel küçük etkileşim oluşturur. |
| Hazne + Azim | Saklı İrade | İrade harcandığında küçük rezerv tüketimi Tempo kaybını hafifletebilir. |

Aynı ağacın iki uzmanlaşması (Bestekâr + Rezonans gibi) birlikte aktif olamaz. Gizli Sinerji kataloğu, keşif koşulları ve görünürlük ayrıntıları açık.

#### B.5.2 Yemin

Her silah için 3–5 özgün Yemin seçeneği; yalnızca biri aktif. Yemin gerekli uzmanlaşma değişince silinmez, koşullar sağlanana kadar pasifleşir. Hub'da bedelli değiştirme önceki tasarımla uyumludur. Örnekler (nihai Yemin listesi değildir):

- Çift Hançer: Hayalet Yemini (takas sonrası özel saldırı), Akıncı Yemini (açıklıkların aktif yeteneği beslemesi), Bestekâr Yemini (alternatif Vurgu).
- Büyük Kılıç: Çelik Yemini (Clash enerjisinin ağır saldırı davranışı), Taşkın Yemini (yüksek Tempo'nun ağır hareketlere etkisi), Azim Yemini (İrade sonrası ağır saldırıda denge kırma).
- Mızrak: Yarık Yemini (iz kesişimlerine saplama), Düellocu Yemini (açıklığa özel saplama), Muhafız Yemini (Sığınak sınırında ilave kontrol).

#### B.5.3 Çapraz Nabız

Her iki kalp erişilebilir olduğunda doğal eylemlerle kısa aralıkta tetiklenen uyumlu jetonlar küçük ortak etki üretebilir. Örn. gerçek Parry ile İnsan Kalbi ilerler, takip eden başarılı saldırıyla İblis Kalbi tetiklenir. Rezonans gerekli değildir, ancak etkileşimi geliştirebilir. İkinci kalp diğer form ağacını açmaz. Aynı tehdit veya ikincil etki üzerinden otomatik sonsuz kalp zinciri yoktur. Uyumluluk tablosu, zaman penceresi ve ödül bütçesi açık.

#### B.5.4 Manuel ve bağlamsal yetenekler

Doğal girdilerle uygulanabilen yetenekler bağlamsal, diğerleri ortak Yetenek Kısayolları üzerinden kullanılabilir. Her perk için ayrı tuş yok. Örnekler: Hayalet Takası, saklanan mermiyi salma, Taşkın tahliyesi, Hazne manuel/otomatik kullanımı, Kan Adağı, Öz tüketimi, silah aktif yeteneği. Kesin tuşlar, slot sayısı, çakışan bağlamlarda seçim önceliği, kontrolcü desteği ve UI açık.

### B.6 Skill Tree arayüzü ve görsel kimliği (onaylı)

- Ana konsept **Kırık Mühür + Yaşayan Damarlar**: geometrik mühürler, organik ritmik enerji akışı, uzmanlaşma ve seviye arttıkça değişen görünüm. Klasik takımyıldız/tekdüze kare ızgara kullanılmaz.
- Altı ağacın her biri bağımsız tam ekran mühür; ana seçici ağaç seviyesi, puan, form kilidi ve uzmanlaşmayı gösterir. İnsan gümüş/fildişi ve düzenli onarım; İblis kızıl/obsidyen ve gücü açığa çıkaran çatlaklar. Dört temel ağacın farklı sembol ve renkleri (Dash camgöbeği, Parry altın, Cadence mor, Overdrive kırmızı örnek palettir).
- 174 özgün perk illüstrasyonu. Temel: küçük sade çerçeve; Yan: küçük elmas biçimli; Büyük: belirgin özgün illüstrasyon; Ustalık: benzersiz hareketli mühür. Renk tek durum göstergesi değildir.
- 90 animasyonlu oynanış ön izlemesi: altı ağaç × (12 Büyük + 3 Ustalık). Temel ve Yan perk'lerde özgün ikon/okunabilir açıklama yeterli. Ön izlemeler mümkünse gerçek oyun hareketini temsil eder; animasyon altyapısına bağlı.
- Durumlar: alınmış, alınabilir, ön koşullu, kilitli dal, pasif, yeni erişim. Seçilmeyen uzmanlaşma görülebilir ve incelenebilir; Büyük/Ustalık satın alınamaz. İkinci form ağacı mühürlü olsa da inceleme sunulabilir (kesin hikâye spoiler politikası açık).
- Bilgi kartı: ad, görsel, tür, maliyet, açıklama, ön koşullar, uzmanlaşma, tetikleme türü, uyumlu sistemler; uygulanabilir satın alma/ön izleme.
- Zoom, pan, arama (isim/etki/mekanik), filtre (durum/tür), ön koşul yolunu aydınlatma, dal karşılaştırma, puan harcamadan build planlama, favoriler, keşfedilmiş sinerji göstergesi, respec ön izlemesi. Klavye/fare kullanılabilirliği ve okunabilirlik önceliklidir.
- Seviye ilerledikçe mühür görsel olarak gelişir. Açılan düğümler ve seçilmiş dalın gerçek durumu ayrı yansıtılır; seviye 25 olmak bütün dalların açık olduğu anlamına gelmez. Önceki 20 seviyelik görsel eşikler yerine 25 seviyelik örnek aşamalar: 0–5 karanlık, 6–12 damarlar canlanır, 13–19 enerji belirgin, 20–24 ustalığa yaklaşma, 25 tamamlanmış mühür/özgün animasyon.
- Her yerde inceleme, yalnız Hub'da düzenleme. UI'nun savaş sırasında açılmasının duraklatma ve güvenlik kuralları ayrıca belirlenir.


**V3 notları:** Mevcut v2 kayıt ve XP eğrisi kodu kullanılabilir başlangıçtır, gerçek denge kesin değil. Manuel Riposte başarısı ve hatası yeni eyleme göre tanımlanır. Eski 174 illüstrasyon ve 90 animasyonlu ön izleme hedefleri korunur, görsel kalite üretimi temel savaş doğrulamasından sonra.

## Kaynak ve kapsam notu

- Önceki onaylı `TempoBlade_Skill_Tree_ve_Combat_Overhaul_v1.1.md` (28 Kasım 2026): Ek A ve B için doğrudan temel.
- `combat-overhaul-dalgasi.md`, `combat-overhaul-dalgasi-2.md` (29 Kasım 2026): mevcut teslim kapsamı ve bilinen eksikler; sonraki Claude raporları ve kullanıcı manuel testleri konuşmada bildirildi.
- Combat V3 Aşama 1–12 kararları ve son modüler/bireysel silah animasyonu eklemesi: bu belgenin ana hükümleri.

Uygulama planı yoktur. Açık denge/teknik ayrıntılarda kararları ve varsayımları Fable ayrı işaretlemelidir.
