# TempoBlade — Skill Tree & Combat Overhaul

**Tasarım kararları ve geliştirme kapsamı · 28 Kasım 2026 · v1.1 (revizyonlar onaylı)**

## 0. Belgenin amacı ve karar statüleri

Bu belge, TempoBlade için yürütülen Skill Tree tasarımı ve Combat Overhaul görüşmelerinin birleştirilmiş çıktısıdır. Uygulama planı, görev dağılımı, sprint sırası, dosya mimarisi veya kod değişikliği talimatı değildir. Mevcut Unity projesiyle karşılaştırma, teknik tasarım, bağımlılık analizi ve uygulama planı sonraki planlama ajanına bırakılmıştır.

- **Onaylı:** Kullanıcı tarafından kabul edilmiş mekanik ve ürün kararları.
- **Öneri:** Henüz kesinleştirilmemiş teknik yaklaşımlar, uygulama ayrıntıları ve prototip önerileri. §11'deki perk bazlı revizyonlar artık onaylıdır.
- **Açık:** Oynanış prototipi, içerik üretimi, teknik inceleme veya dengeleme gerektiren konular. Örnek sayılar kesin kabul kriteri değildir.

Altı ağacın, XP sisteminin, sistemler arası etkileşimlerin, arayüzün, temel savaş felsefesinin, eylem mimarisinin, Tempo ekonomisinin, darbe hissinin, gelişmiş animasyon mimarisinin ve düşman AI tasarımının ana kararları onaylandı. 174 perk'in yeni savaş düzenine göre son tasarım denetimi ve §11'deki revizyonlar kullanıcı tarafından topluca onaylandı. Tek düşman alternatifleri, merkezi denge kuralları ve Başkalaşım geçiş ilkeleri de bu onaya dahildir; sayısal değerler ve teknik gerçekleştirim ayrıntıları açık kalır. Bu belge mevcut kodun bu özelliklere sahip olduğunu veya oyun içi testlerin yapıldığını iddia etmez.

## 1. Ürün yönü ve korunan sistem bağlamı

TempoBlade hızlı hareket edilen, fakat saldırıların ağırlığı ve karşılıklı hamlelerin önem taşıdığı teknik bir aksiyon roguelite olmalıdır. Mevcut koş–blokla–birkaç saldırıda öldür–diğerine geç hissinden uzaklaşılır. Hızlı karar verme, hızlı konumlanma ve okunabilir kılıç koreografisi birlikte hedeflenir. Saldırgan ve savunmacı oynanış kendi başına geçerli olmalı; savunma, savaşta ilerleme kaydetmeden sınırsız kaynak üretmemelidir.

Bu tasarım, daha önce kararlaştırılan Silah, Ölçü, Nabız/Çift Kalp, Yemin, İmza, Hub ve form sistemleriyle birlikte çalışır; bunları gerekçesiz biçimde değiştirmez.

- Sekiz silah türü: Kılıç, Çift Hançer, Katana, Büyük Kılıç, Tırpan, Mızrak, Savaş Çekici, Çift Kılıç. Her silah kendi normal animasyonları, saldırı zinciri, silaha özgü Ölçü kalıpları ve aktif yeteneğine sahiptir. Tek taşınan silah; değişim Hub ve izin verilen sefer noktalarında.
- Ölçü: V = saldırı başlangıcı, A = Dash başlangıcı, S = başarılı Parry, Ç = Clash, Es (–) = bilinçli mola. Normal saldırı zinciri korunur. Özel Vurgu kalıpları otomatik tetiklenir; uygun olan en uzun eşleşme kazanır. Normalde Vurgu sonrasında tampon temizlenir; açıkça izin verilen perk/mitik istisnaları olabilir. Kalıp uzunluğu ve zamanlama silaha özgüdür; art arda iki Es temel kuralda yoktur. Bu bir müzik vuruşuna basma oyunu değildir.
- Silah ilerlemesi +15 üst sınır; Normal Çelik (+2), Nadir Akort (+5), Destansı Ses (+8), Efsanevi Yemin (+11), Mitik Açlık (+15) aşamaları. Rarity mekanik kazanım, level sayısal ilerleme; kesin ekonomi ve ara sınırlar ayrıca dengelenir.
- Nabız: 3–8 yuvalı ayarlanabilir halka (açılmış kapasite dahilinde); her geçerli başarılı eylem bir adım ilerletir, çoklu isabet kendiliğinden ekstra adım değildir. Aynı jeton bir halkada bir kez; güçlü jetonlara adım/zaman cooldown'u. Vurgu ile uygun dolu adımın Çakışması jetona özel etki verir. Es/boş yuva temel olarak fayda vermez; Cadence açık istisnalar yaratabilir. Halkalar Hub'da düzenlenir; konum oda geçişlerinde korunur.
- İnsan Kalbi başarılı savunma (gerçek tehlikeden kaçınma, Parry, Clash), İblis Kalbi başarılı saldırı temelli çalışır. İki kalbin kullanım hakkı hikâyede aşamalı açılır; form seçiminde reddedilen kalp geçici mühürlenir, ebeveyn boss sonrasında yeniden erişilir. Baskın form ile kalbe erişim aynı şey değildir.
- İnsan (Kırık Boynuz): ritmik saldırılar, Adım, son anda kaçınma, Parry/riposte, istikrarlı Tempo. İblis (Kana Teslim): hızlanan zincir kombo, can çalma, Gölge Atılması, Kanlı Kabul (kısmi hasar alıp güce dönüştürme), güçlü Clash, dalgalı Tempo. Eski sayısal form değerleri bu tasarımın sabit değerleri değildir.
- İmza: Hub'da oluşturulan silaha özgü adlandırılabilir hareket dizisi ve bitiriş etkisi; hazır animasyonlar ve kurallı seçenekler. Var olan normal kalıpların kopyası olmamalı. Ebeveyn boss sonrasında açılması ve final boss öncesi kullanılabilir olması hedefi korunur.
- Hub'da Skill Tree düzenleme/respec, silah ve Yemin seçimi, Nabız düzenleme, eğitim ve Arşiv işlevleri. Eski dükkândaki kalıcı doğrudan can/hasar/tempo satın alımları yeni sistemin alternatifi olmamalıdır.

Bu bağlam eski kararların özetidir; önceki kapsam belgelerinin bütünü değildir. Form değişimi, hikâye akışı ve İmza'nın açıldığı anda Hub'a erişim gibi eski tasarım uyuşmazlıkları mevcut proje üzerinden ayrıca incelenmelidir.

## 2. Skill Tree mimarisi (onaylı)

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

## 3. Perk kataloğu — onaylanan ana mekanikler

Aşağıdaki 174 satır bireysel perk'lerin tasarım niyetini kaydeder. Sayısal süre, mesafe, oran, cooldown, kapasite ve istisna ayrıntıları aksi belirtilmedikçe dengeleme parametresidir. §11, yeni savaş felsefesine göre onaylanan revizyonları ayrıca listeler. Çelişki halinde §11'deki güncel çalışma kuralı geçerlidir. Perk isimleri çalışma adları olarak kullanılabilir; aynı adlı perk'ler ağaç bağlamında ayrıştırılmalıdır.

### 3.1 Dash — hareket, konumlanma, kaçınma

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| D01 | Temel | Hafif Adımlar | Dash cooldown'unu azaltır. |
| D02 | Temel | Uzun Adım | Dash mesafesini artırır. |
| D03 | Temel | Akıcı Geçiş | Dash sonrası saldırıya geçişi hızlandırır. |
| D04 | Temel | Tehlikenin Kıyısı | Gerçek bir saldırıdan Dash ile kaçınmak ekstra Tempo kazandırır. |
| D05 | Temel | İkinci Nefes | İki başarılı kaçınma sonrası Dash cooldown'unun bir kısmını geri verir. |
| D06 | Hayalet / Büyük | Sahte Suret | Gerçek saldırıdan başarılı kaçınma başlangıç noktasında suret bırakır; uygun düşman saldırıları sureti hedefleyebilir. |
| D07 | Hayalet / Büyük | Sessiz Geçiş | Suret kaybolduğunda düşmanın dikkatini konumsal olarak dağıtır. |
| D08 | Hayalet / Büyük | Hayalet Takası | Kısa süreli bağlamsal yeniden Dash girdisiyle suretin konumuna geri dönülür. |
| D09 | Hayalet / Büyük | Kırık Suret | Surete isabet edildiğinde çevreye denge hasarı/tepki verir. |
| D10 | Hayalet / Ustalık | Hayaletlerin Dansı | Üç surete kadar tutabilir; takas en son uygun surete yapılır. |
| D11 | Hayalet / Yan | Sessiz Adım | Henüz oyuncuyu algılamamış düşmanların Dash'i fark etmesini zorlaştırır. |
| D12 | Hayalet / Yan | Son Anda | Kritik canda oda başına ilk Dash daha uzun dokunulmazlık sağlar. |
| D13 | Hayalet / Yan | Hafif Suret | Kısa görsel art iz düşmanın takibini kesintiye uğratır. |
| D14 | Akıncı / Büyük | Kör Nokta | Rakibin önünden arkasına yapılan Dash konumsal açıklık oluşturur. |
| D15 | Akıncı / Büyük | Cerrahi Darbe | Açıklığı kullanan ilk isabet ilave denge hasarı verir. |
| D16 | Akıncı / Büyük | Kesintisiz Takip | Açıklığı kullanarak düşman öldürmek Dash'i yeniler. |
| D17 | Akıncı / Büyük | Yırtıcı Geçiş | Tek Dash birden fazla rakipte konumsal açıklık oluşturabilir. |
| D18 | Akıncı / Ustalık | Ölüm Koreografisi | Farklı düşmanlardaki açıklıkları değerlendirerek sınırlı ücretsiz Dash zinciri oluşturur. |
| D19 | Akıncı / Yan | Açılış Hamlesi | Odadaki ilk saldırgan Dash Tempo kazandırır. |
| D20 | Akıncı / Yan | Zayıf Halka | Dash sonrası düşük canlı rakibe ilk saldırının erişimi artar. |
| D21 | Akıncı / Yan | Yön Değişimi | Dash yönünün tersine yapılan saldırının hazırlığı hızlanır. |
| D22 | Yarık / Büyük | Mekânsal İz | Dash geçtiği yolda geçici mekânsal iz bırakır. |
| D23 | Yarık / Büyük | Ağır Boşluk | İzden geçen düşman yavaşlar. |
| D24 | Yarık / Büyük | Çekim Noktası | İzlerin kesişiminde çekim alanı oluşur. |
| D25 | Yarık / Büyük | Kırılma | Ağır saldırı alanı tüketerek denge/sendeleme etkisi oluşturur. |
| D26 | Yarık / Ustalık | Uzayın Çöküşü | Üç izin çevrelediği bölge düşmanları içine çeker; ağır düşmanlar daha az etkilenir, boss yerinden sürüklenmez. |
| D27 | Yarık / Yan | Dar Geçit | Duvarla erken kesilen Dash cooldown'unun bir kısmını iade eder. |
| D28 | Yarık / Yan | Tuzak Okuyucu | Dash yakın gizli tuzakları kısa süreliğine ortaya çıkarır. |
| D29 | Yarık / Yan | Sürtünme | Düşmana çok yakın Dash kısa yavaşlatma uygular. |

### 3.2 Parry — savuşturma, karşılık, Clash

Parry ağacı Clash'i de kapsar; ayrı Clash ağacı yoktur. İnsan gerçek Parry kullanır; İblis'in karşılığı Kanlı Kabul ve uygun Clash davranışlarıdır. Ortak perk'ler forma göre uyarlanır; Kanlı Kabul tüm hasarı engelleyen Parry'ye dönüşmez. Ayna, yakın dövüş Perfect Parry'sinden de sınırlı enerji mermisi üretebilir; menzilli rakip olmayan savaşlarda tamamen işlevsiz kalmaz.

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| P01 | Temel | Keskin Sezgi | Parry penceresini genişletir. |
| P02 | Temel | Sağlam Duruş | Başarılı savunma sonrası denge/sendeleme direnci verir. |
| P03 | Temel | Hazır Kılıç | Savunma sonrası toparlanmayı hızlandırır. |
| P04 | Temel | Soğukkanlılık | Başarısız Parry'nin Tempo kaybını azaltır. |
| P05 | Temel | Çeliğin Sesi | Parry ve Clash ilave denge hasarı verir. |
| P06 | Düellocu / Büyük | Çözülen Gard | Perfect Parry rakipte yönsel bir açıklık oluşturur. |
| P07 | Düellocu / Büyük | İkinci Niyet | Açıklığı hemen kullanmak yerine beklenirse sonraki saldırının uyarısı daha erken/belirgin okunur. |
| P08 | Düellocu / Büyük | Kılıç Bağı | Açıklıktan karşılık vermek rakibin aynı saldırıyı kısa süre tekrar etmesini engeller. |
| P09 | Düellocu / Büyük | Hüküm | Üç farklı saldırıya başarılı karşılık sonrası zayıflık; bosslarda belirgin denge hasarı. |
| P10 | Düellocu / Ustalık | Kusursuz Düello | Karşılaşma içinde rakibin repertuvarı öğrenilir; öğrenilen saldırılara karşı daha geniş zamanlama ve güçlü karşılık. |
| P11 | Düellocu / Yan | İlk İzlenim | Yeni düşman türünün ilk saldırı uyarısını belirginleştirir. |
| P12 | Düellocu / Yan | Son Savunma | Kritik canda oda başına ilk başarılı Parry küçük iyileşme sağlar. |
| P13 | Düellocu / Yan | Sabırlı Çelik | Saldırı yapmadan hazır bekleme sonrası Parry'nin recovery süresi kısalır. |
| P14 | Ayna / Büyük | Donmuş Mermi | Perfect Parry ile mermi saklanır ve oyuncunun çevresinde döner; yakın dövüşte sınırlı enerji mermisi üretilebilir. |
| P15 | Ayna / Büyük | İrade | Sonraki saldırı girdisiyle saklanan mermi hedeflenen yöne salınır. |
| P16 | Ayna / Büyük | Prizma | Farklı kaynaklardan saklanan mermilerin türleri birleşik etkiler üretir. |
| P17 | Ayna / Büyük | Ters Yörünge | Saklanan mermi başka bir gelen mermiyi engellemek için harcanabilir. |
| P18 | Ayna / Ustalık | Ayna Tacı | Beş mermi kapasitesi; tam doluyken sonraki Perfect Parry toplu salvo oluşturur. |
| P19 | Ayna / Yan | İz Sürücü | Yansıtılmış merminin kaynak düşmanı belirginleşir. |
| P20 | Ayna / Yan | Cam Kırığı | Yansıtılan mermi duvara çarptığında küçük alan denge hasarı oluşturur. |
| P21 | Ayna / Yan | Son Işık | Yansıtılmış mermiyle öldürme yakındaki düşman mermilerini kısa süre yavaşlatır. |
| P22 | Çelik / Büyük | Darbe Birikimi | Clash enerji biriktirir. |
| P23 | Çelik / Büyük | Kırılan Çember | Sonraki Clash'te biriken enerji alan denge/sendeleme etkisi oluşturur. |
| P24 | Çelik / Büyük | Direnen Kılıç | Darbe alınırken enerji tüketerek sendelemeyi önleyebilir; can hasarı engellenmez. |
| P25 | Çelik / Büyük | Zincir Kopuşu | Farklı düşmanlarla Clash ek enerji üretir. |
| P26 | Çelik / Ustalık | Çeliğin İsyanı | Tam enerjiyle sonraki Clash düşman saldırısının gücüne bağlı şok dalgası oluşturur. |
| P27 | Çelik / Yan | Kıvılcım İzi | Clash kıvılcımları küçük düşmanları kısa tereddüde düşürür. |
| P28 | Çelik / Yan | Sağlam Zemin | Clash geri savrulmasını azaltır. |
| P29 | Çelik / Yan | Meydan Okuma | Düşmanın ilgisini savaş yoldaşından oyuncuya çeker. |

İblis adaptasyonu: Düellocu öğrenme/karşılıkları zamanlanmış Kanlı Kabul veya Clash ile, Ayna mermi enerjisini zamanlanmış Kanlı Kabul ile, Çelik Clash ağırlıklı çalıştırır. İnsan ve İblis için aynı perk kimliği, uygun farklı tetikleyici; kesin savunma pencereleri prototipte.

### 3.3 Cadence — Ölçü, Nabız, hareket akışı

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| C01 | Temel | Sabit Ritim | Tempo'nun doğal azalma hızını düşürür. |
| C02 | Temel | Nota Hafızası | Ölçü tamponunun hafıza süresini geliştirir. |
| C03 | Temel | Temiz Geçiş | Farklı eylem türleri arasındaki toparlanma süresini azaltır. |
| C04 | Temel | Ölçülü Sessizlik | Bilinçli Es sırasında Tempo kaybını azaltır. |
| C05 | Temel | Toparlanma | Kesilmiş kalıp sonrası ilk başarılı saldırı küçük Tempo kazandırır. |
| C06 | Bestekâr / Büyük | Bağlı Nota | Vurgu'nun son notasını yeni kalıbın başlangıcı olarak korur. |
| C07 | Bestekâr / Büyük | Çift Yorum | Hub'da aynı Vurgu'ya alternatif nota dizisi oluşturulur. Normal/İmza kalıplarını kopyalayarak bedelsiz kolaylaştırma olmamalı. |
| C08 | Bestekâr / Büyük | Doğaçlama | Sınırlı olarak tek yanlış notayı görmezden gelir; ortaya çıkan Vurgu daha zayıftır. |
| C09 | Bestekâr / Büyük | Motif | Üç farklı Vurgu sonrasında sonraki Vurgu'nun recovery'si azalır. |
| C10 | Bestekâr / Ustalık | Büyük Beste | Oyuncu Hub'da üç mevcut kalıbı sıraya dizer; sırayla icra edilirse son Vurgu özgün güçlü etki kazanır. |
| C11 | Bestekâr / Yan | Son Nota | Vurgu ile öldürme nota hafızasını uzatır. |
| C12 | Bestekâr / Yan | Ön Sezi | Kalıbın bitmesine bir nota kala sesli ipucu verir. |
| C13 | Bestekâr / Yan | Kusurlu Beste | Başarısız kalıp sonraki Es toleransını geliştirir. |
| C14 | Rezonans / Büyük | Saklı Vuruş | Es/boş halka adımı küçük bir gücü sonraki dolu adıma taşır; sınırlı birikim. |
| C15 | Rezonans / Büyük | Ters Nabız | Başarılı kusursuz savunma ile halka yönünü sınırlı olarak tersine çevirir. |
| C16 | Rezonans / Büyük | Armoni | Uyumlu art arda jetonlar ikinci jetonda özgün bir birleşik etki oluşturur. |
| C17 | Rezonans / Büyük | Senkop | Belirli Vurgu sonraki Es adımını atlar. |
| C18 | Rezonans / Ustalık | Kalbin Senfonisi | Tam turda gerçekten etkinleşen jetonların bileşimine göre rezonans: saldırı dalgası, savunma dengesi, iyileşme, karma Tempo/recovery gibi sonuçlar. |
| C19 | Rezonans / Yan | Kalp Hafızası | Yeni odadaki ilk geçerli jeton tetiklemesi Tempo kazandırır. |
| C20 | Rezonans / Yan | Sessiz Atım | Es adımı tehditleri belirginleştirir. |
| C21 | Rezonans / Yan | Son Atım | Son düşmanı öldürmeye denk gelen iyileştirme jetonu daha etkili olur. |
| C22 | Virtüöz / Büyük | Legato | Farklı başarılı eylemler Akış biriktirir; geçişler hızlanır. |
| C23 | Virtüöz / Büyük | Staccato | Hasar aşaması tamamlandığında doğru zamanda Dash/Parry ile recovery'nin bir kısmını iptal eder. |
| C24 | Virtüöz / Büyük | Crescendo | Yeni ve farklı başarılı eylem Akış süresini uzatır. |
| C25 | Virtüöz / Büyük | Fermata | Bilinçli Es sırasında sınırlı süre Akış/Tempo kaybını durdurur. |
| C26 | Virtüöz / Ustalık | Kesintisiz İcra | Maksimum Akışta kısa süre daha güçlü recovery iptali; farklı başarılı hareketlerle sürdürülür, tekrar spam'iyle değil. |
| C27 | Virtüöz / Yan | Temiz Kapanış | Normal zincirin son adımıyla öldürme recovery'yi azaltır. |
| C28 | Virtüöz / Yan | Karşı Ritim | Başarılı Parry sonrası daha erken Dash geçişi sağlar. |
| C29 | Virtüöz / Yan | Sessiz Başlangıç | Savaş dışından ilk saldırının hazırlığı daha kısadır. |

### 3.4 Overdrive — Tempo, risk, güç

T4 yalnızca Taşkın ustalığına özgüdür. Hazne manuel ve otomatik kullanılabilir. Otomatik koşulları Hub'da ayarlama önerisi vardır; kesin arayüz ve koşullar açık.

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| O01 | Temel | Hararet | Art arda başarılı saldırılarda Tempo kazanımı artar. |
| O02 | Temel | Eşik İvmesi | Tempo kademe artışı kısa hareket hızı verir. |
| O03 | Temel | Dirençli Zirve | Yüksek Tempoda sendeleme direnci verir. |
| O04 | Temel | Kalan Ateş | Yüksek Tempoda öldürme ekstra Tempo kazandırır. |
| O05 | Temel | Yükseliş | Düşük kademeden hızla yükselmek ekstra Tempo verir. |
| O06 | Taşkın / Büyük | Kırılan Sınır | Maksimum Tempo üzerindeki geçerli kazanımı taşkın enerjisine çevirir. |
| O07 | Taşkın / Büyük | Aşırı Isınma | Taşkınla birlikte güç ve alınan hasar artar. |
| O08 | Taşkın / Büyük | Çatlayan Beden | Yüksek taşkında iyileşme/yenilenme azalır, denge hasarı artar. |
| O09 | Taşkın / Büyük | Kontrollü Tahliye | Oyuncu taşkın enerjisini isteğe bağlı boşaltarak kırılganlığını azaltır. |
| O10 | Taşkın / Ustalık | Dördüncü Eşik | Tam taşkında geçici T4; çok güçlü, hızlı azalan, ağır hata bedelli durum. Sonrasında tekrar kullanım sınırı. |
| O11 | Taşkın / Yan | Kızıl Uyarı | Yüksek Tempoda ölümcül saldırıların uyarıları belirginleşir. |
| O12 | Taşkın / Yan | Son Köz | Yüksek kademeden düşüş sonrası ilk küçük darbenin Tempo cezası azalır. |
| O13 | Taşkın / Yan | Sınır Refleksi | Maksimum Tempo'ya erişim kalan recovery'yi kısaltır. |
| O14 | Hazne / Büyük | Gizli Hazne | Fazla Tempo'yu rezervde depolar. |
| O15 | Hazne / Büyük | Saklı Güç | Sınırlı kapasiteli, kendiliğinden azalmayan rezerv oluşturur. |
| O16 | Hazne / Büyük | Geri Besleme | Rezerv, kritik Tempo durumunda manuel veya otomatik aktarılır. |
| O17 | Hazne / Büyük | Bedelin Karşılığı | Ağır darbenin Tempo kaybının bir kısmını rezervden karşılar. |
| O18 | Hazne / Ustalık | İkinci Zirve | Tam rezervle geçici olarak normal Tempo tüketimi rezervden karşılanır; rezerv bitene kadar ana Tempo korunur. |
| O19 | Hazne / Yan | Savaş Öncesi | Dinlenme odasından sonra küçük Tempo miktarı korunur. |
| O20 | Hazne / Yan | Kayıp Kıvılcım | İlk fazla Tempo sonraki saldırıya küçük denge hasarı ekler. |
| O21 | Hazne / Yan | Derin Nefes | Saldırmadan ve darbe almadan kısa bekleme sınırlı Tempo koruması sağlar. |
| O22 | Tahakküm / Büyük | Baskı Alanı | Yüksek Tempo'da alan oluşur; kapsam kademeyle artar. |
| O23 | Tahakküm / Büyük | Ağır İrade | Alandaki düşmanın denge yenilenmesi yavaşlar. |
| O24 | Tahakküm / Büyük | Tereddüt | Küçük düşmanlar saldırı kararından önce gecikebilir; hedef başına cooldown. |
| O25 | Tahakküm / Büyük | Yayılan Otorite | Gard kırma baskıyı yakındaki rakiplere yayar. |
| O26 | Tahakküm / Ustalık | Hükümranlık | T3 sürdürüldüğünde geniş alan, zor gard yenilenmesi ve düşman koordinasyon baskısı; elit/boss sınırlı etkilenir. |
| O27 | Tahakküm / Yan | Heybet | Odada ilk T3 erişiminde uygun küçük düşmanlarda kısa tereddüt. |
| O28 | Tahakküm / Yan | Kırılgan Cesaret | Yakın elit düşmanın gard kırma fırsatı belirginleşir. |
| O29 | Tahakküm / Yan | Son Direniş | Son düşmanın yüksek Tempo altında denge yenilenmesi azalır. |

Hazne rezervi odalar arasında taşınabilir, run sonunda sıfırlanır. T4 ve Hazne aynı anda uzmanlaşma olarak seçilemez. T4 müzik/VFX kimliği ve kesin kapasitesi açık; T4, normal T3 erişimini gereksiz kılmaz.

### 3.5 İnsan — Kırık Boynuz

İnsan irade, disiplin ve kararlılıkla güçlenir. Muhafız tehlikeyi azaltır, Arındırıcı rakibin güç kaynaklarını yok eder, Azim ağır tehditlere karşı direnç ve karşılık sağlar. İnsan sadece savunmacı oynamaya mahkûm değildir.

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| H01 | Temel | Özgür İrade | Olumsuz etkilerin süresini azaltır. |
| H02 | Temel | Sarsılmaz Adım | İnsan Adım hareketinin yön/hareket kontrolünü geliştirir. |
| H03 | Temel | Berrak Zihin | Sendeleme sonrası kontrol daha hızlı kazanılır. |
| H04 | Temel | İnsanlığın Ateşi | Düşük can seviyesinde alınan iyileştirme güçlenir. |
| H05 | Temel | Kırık Boynuz | İnsan Kalbi doğal tetiklenme verimliliği artar. |
| H06 | Muhafız / Büyük | Sığınak | Gerçek düşman saldırısını başarıyla engellemek konumda geçici hasar azaltıcı alan yaratır; oyuncu ve müttefikler yararlanır. |
| H07 | Muhafız / Büyük | Fedakârlık | Yoldaşa yöneltilen hasarın bir kısmını azaltarak üstlenir. Yalnız oynarken Sığınak içindeki ilk ağır darbeye ilave koruma. |
| H08 | Muhafız / Büyük | Son Kale | Sığınaktaki ilk ağır darbe oyuncuyu savuramaz; alan ardından zayıflar. |
| H09 | Muhafız / Büyük | Koruyucu Mühür | Alan dışına çıkınca korumanın küçük bölümü kısa süre taşınır. |
| H10 | Muhafız / Ustalık | İnsanlığın Son Kalesi | Sığınak içindeki ölümcül darbede alan kendini feda eder, oyuncu hayatta kalır ve kısa koruma kazanır. Run başına bir kez. |
| H11 | Muhafız / Yan | Güven Veren Varlık | Yakındaki savaş yoldaşları sendelemeden daha hızlı toparlanır. |
| H12 | Muhafız / Yan | Güvenli Adım | Tuzak odasındaki ilk tuzak hasarı azalır. |
| H13 | Muhafız / Yan | Merhamet | Kritik canlı yoldaşı gerçek tehlikeden korumak sınırlı küçük iyileşme sağlar. |
| H14 | Arındırıcı / Büyük | Arınma | Belirli aralıklarla başarılı İnsan Kalbi tetiklemesi temizlenebilir olumsuz etkiyi kaldırır. |
| H15 | Arındırıcı / Büyük | Koparılan Bağ | Gard kırma düşmanın dış kaynaklardan aldığı geçici güçlendirmeleri keser. |
| H16 | Arındırıcı / Büyük | Saf Çelik | Bağı koparılan düşman güçlendirmeyi kısa süre yeniden kazanamaz. |
| H17 | Arındırıcı / Büyük | Temizlenen Toprak | Arınma çevredeki temizlenebilir düşman enerji alanlarını geçici etkisizleştirir. |
| H18 | Arındırıcı / Ustalık | Beyaz Alev | Temizlenen etkiler/koparılan bağlar enerji üretir; doluyken sonraki gard kırma zincirleme arındırma dalgası verir. Boss temel mekanikleri silinmez; uygun durumlarda denge hasarı. |
| H19 | Arındırıcı / Yan | Temiz Nefes | Oda geçişinde önceki odadan taşınan temizlenebilir olumsuz etkiler kalkar. |
| H20 | Arındırıcı / Yan | Hakikatin Gözü | Başka düşmanları güçlendiren rakipler belirginleşir. |
| H21 | Arındırıcı / Yan | Saf Kan | Aynı olumsuz etki kısa sürede tekrarlanırsa etkisi hafifler. |
| H22 | Azim / Büyük | Sınav | Gerçek ağır saldırıdan başarıyla kurtulmak İrade kazandırır; aynı saldırıyla sınırsız birikim ve bilerek hasar alma yok. |
| H23 | Azim / Büyük | Kararlılık | İrade tüketerek sonraki ağır sendelemeyi engeller; can hasarını engellemez. |
| H24 | Azim / Büyük | Sonuna Kadar | Düşük canda başarılı savunma ve doğrudan saldırılar İrade'nin korunmasını sağlar. |
| H25 | Azim / Büyük | Boyun Eğmez | Ağır saldırıya karşılık sonrası aynı kontrol etkisine geçici direnç. |
| H26 | Azim / Ustalık | Ölümlünün Zaferi | Tam İrade'de geçici kararlılık; ağır kontrol etkilerine direnç, başarılı karşılıklarda yüksek denge hasarı. Ölümsüzlük vermez. |
| H27 | Azim / Yan | Ayağa Kalk | Oda başına ilk ağır savrulma sonrası daha hızlı ayağa kalkar. |
| H28 | Azim / Yan | Son Umut | Kritik canla elit öldürme küçük iyileşme sağlar. |
| H29 | Azim / Yan | Yıkılmayan | Kontrol etkisinden kurtulduktan sonraki ilk başarılı saldırı ilave denge hasarı verir. |

### 3.6 İblis — Kana Teslim

İblis bedel ödeyerek sınırlarını aşar, rakibin gücünü ele geçirir ve bedenini dönüştürür. Kan Ayini canı kaynak olarak kullanır; Yutucu farklı düşman türlerinin özleri ve melez birleşimlerini kullanır; Başkalaşım savaş davranışlarına göre dinamik ve fiziksel olarak değişir.

| ID | Tür/dal | Perk | Etki |
|---|---|---|---|
| I01 | Temel | İblis Kanı | Can çalma verimliliği artar. |
| I02 | Temel | Vahşi İçgüdü | Gölge Atılması sırasında düşmanla temas kontrolü gelişir. |
| I03 | Temel | Derin Açlık | Kanlı Kabul'ün hasarı güce dönüştürme verimliliği artar. |
| I04 | Temel | Kızıl Damar | Zincir kombo kesilince hız birikiminin küçük kısmı korunur. |
| I05 | Temel | Kadim Nabız | İblis Kalbi doğal tetiklenme verimliliği artar. |
| I06 | Kan Ayini / Büyük | Kan Adağı | İsteğe bağlı mevcut canın küçük kısmını feda ederek Kan Mührü oluşturur. Tek başına XP/Tempo üretmez. |
| I07 | Kan Ayini / Büyük | Kızıl Zırh | Kan Mührü tüketerek sonraki ağır saldırıya geçici hasar azaltma. |
| I08 | Kan Ayini / Büyük | Kan Borcu | Düşmanı mühürle işaretler; ona başarılı karşı saldırılar feda edilen canın bir kısmını geri kazandırır. |
| I09 | Kan Ayini / Büyük | Kurban Çemberi | Kan Borcu tamamlanınca rakibin konumunda kısa kan alanı; alandaki başarılı doğrudan saldırılar iyileştirir. |
| I10 | Kan Ayini / Ustalık | Kızıl Ahit | Düşmanla anlaşma boyunca can kapasitesinin bir kısmı mühürlü ve iyileştirilemez; koşullu zaferle kapasite açılır ve kayıp canın kısmı geri gelir. Başarısızlıkta iyileşme ödülü yok. Bosslarda öldürme yerine savaş hedefi kullanılabilir. |
| I11 | Kan Ayini / Yan | Acının Hatırası | Ağır darbe sonrası ilk başarılı saldırının can çalması artar. |
| I12 | Kan Ayini / Yan | Son Damla | Fazla iyileştirmenin küçük bölümü sonraki iyileştirmeye geçici bonus olur. |
| I13 | Kan Ayini / Yan | Kan Kokusu | Kritik canlı düşmanın görüş engeli arkasındaki konumu kısa süre görünür. |
| I14 | Yutucu / Büyük | Öz Yutumu | Uygun düşmanın gardını kırıp başarılı karşı saldırı yapınca geçici öz alınır. |
| I15 | Yutucu / Büyük | Yabancı Güç | Özün düşman türüne özgü geçici savaş özelliği kazanılır. |
| I16 | Yutucu / Büyük | Sindirim | Öz manuel tüketilerek türüne göre anlık fayda alınır. |
| I17 | Yutucu / Büyük | Meşru Olmayan Miras | Aynı anda iki farklı tür öz taşınabilir; aynı tür birikmez. |
| I18 | Yutucu / Ustalık | Tanrıların Sofrası | İki farklı öz birleşerek geçici melez güç oluşturur. Elit ve boss özleri önceden tasarlanmış oyuncu uyarlamalarıdır, tüm düşman yetenekleri kopyalanmaz. |
| I19 | Yutucu / Yan | Artık Öz | Elit ölünce kalan özü toplamak küçük iyileşme sağlar. |
| I20 | Yutucu / Yan | Avın Hafızası | Aynı türden ikinci düşmanın ilk saldırı uyarısı belirginleşir. |
| I21 | Yutucu / Yan | Zehirli Lokma | Temizlenebilir olumsuz etki doğal olarak bittiğinde küçük Tempo kazanımı. |
| I22 | Başkalaşım / Büyük | Uyanan Beden | Başarılı anlamlı İblis eylemleri dönüşüm enerjisi üretir. |
| I23 | Başkalaşım / Büyük | Kemik Kabuk | Kanlı Kabul ve Clash ağırlığı kemiksi zırh geliştirir; ağır kontrol etkilerine direnç. |
| I24 | Başkalaşım / Büyük | Yırtıcı Uzuvlar | Doğrudan saldırı ve Vurgu ağırlığı kolları dönüştürür; belirli silah hareketlerinin fiziksel erişimi artar. |
| I25 | Başkalaşım / Büyük | Gölge Damarları | Gölge Atılması/kaçınma ağırlığı bedeni kısmen gölgeye dönüştürür; hareket geçişleri gelişir. |
| I26 | Başkalaşım / Ustalık | İlkel İblis | Tam enerjiyle geçici ileri dönüşüm; baskın başkalaşım güçlenir ve ikinci başkalaşımın sınırlı özelliği eklenir. Bittiğinde yeniden enerji gerekir. |
| I27 | Başkalaşım / Yan | Boynuzların Sezgisi | Görüş dışından başlayan ağır saldırıların sesli uyarısı belirginleşir. |
| I28 | Başkalaşım / Yan | Kemik Yenilenmesi | Ağır kontrol etkisinden sonra benzerine kısa direnç sağlar. |
| I29 | Başkalaşım / Yan | Gölgenin Hatırası | Gölge Atılması ile geçilen düşmanın sonraki takipli saldırısının takibi biraz erken biter. |

Örnek özler (nihai içerik kataloğu değil): Warden — ağır darbeye karşı denge koruması; Duelist — karşı saldırıda gard kırma; Trapper — Vurgu ile yavaşlatma alanı; Caster — sonraki Clash'te menzilli enerji dalgası; Assassin — son anda kaçınmada takip kesintisi. Gardı bulunmayan düşmanların özü için eşdeğer anlamlı açıklık/denge koşulu gereklidir; bu ayrıntı henüz kesinleşmemiştir. Özlerin süresi, boss aşamaları, melez kombinasyon tablosu ve mühür kaynaklarının kesin tüketim kuralları açık.

Başkalaşım yalnızca VFX veya renk değişimi değildir; karakter bedeni fiziksel olarak değişir. T4'ten bağımsız çalışabilir, otomatik birbirini beslemez. Dönüşüm eşikleri, baskın/ikincil davranış hesabı ve görsel model ayrıntıları açık; ortak iskelet ve geçiş histerezisi §11'de onaylanan tasarım yaklaşımıdır.

## 4. XP, kalıcı ilerleme ve performans raporu (onaylı)

### 4.1 Kazanım ilkeleri

- XP başarılı, anlamlı eyleme ve gerçekten karşılaşılan tehdidin kalitesine göre kazanılır. Boşluğa eylem yapmak veya eğitim kuklası kullanmak kalıcı XP vermez.
- Aynı eylem birden fazla ağaca XP verebilir (örn. İnsan Adım ile son anda kaçınma: Dash ve form XP). Aynı ağacın birbirini kapsayan ödülleri (normal/Perfect Parry) iki kez verilmez; en yüksek uygun ödül kullanılır.
- Bir ağacı kullanmamak diğerini geliştirmeyi engellemez. Farklı eylemler teşvik edilir, uzmanlaşmış oyuncu çeşitlilik göstermedi diye cezalandırılmaz.
- Düşman başına tekrarlanan, yapay biçimde uzatılmış savaşların getirisi azalır. Gerçek uzun boss savaşları cezalandırılmaz. İkincil perk/Nabız hasarı kendi kendine yeni XP zinciri yaratamaz.
- Form XP sadece aktif formun uygun davranışlarından ortak form havuzuna yazılır. İkincil kalbe erişim ikinci bir form ağacı açmaz.
- Ağaç başına 25 seviye/puan; giderek zorlaşan XP eğrisi. İlk seviyelerde erişim hızlı, ileri seviyelerde ustalık gerektirir. Seviye 0'dan 25'e ilerleme ve seviye başına bir puan. Seviye savaşta artabilir; puan sadece Hub'da harcanır. Önceki 20 seviyelik örnek XP eğrisi geçersizdir, yeni 25 seviyelik eğri henüz belirlenmedi.
- Kazanılmış XP ölümle kaybedilmez; savaş sırasında uygulanmış doğrulanabilir hata cezaları geri verilmez. Seviye ve açılmış perk kaybı yoktur.

### 4.2 XP kaynakları — örnek taban değerleri (dengeye açık)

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

### 4.3 Negatif XP (onaylı)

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

### 4.4 Run sonu — Savaşın Yankıları

Detaylı rapor: ağaç bazında brüt pozitif XP, gerçek kaybedilen XP, net XP, yeni seviye/puan, başarı/başarısızlık adedi, başarı oranı, savaş tarzı özeti, temel eylem istatistikleri (Perfect Parry, Clash, Vurgu vb.). XP koruması nedeniyle nominal ceza ile fiilî kayıp farklı olabilir. Oyuncu hangi hareketlerden XP aldığını ve hangi hataları geliştirebileceğini görmeli. Mevcut Savaş Okuyucu / PlayerStyleAnalyzer'dan yararlanılması önerilir; kod uyumluluğu doğrulanacak.

## 5. Sistemler arası etkileşimler (onaylı)

Silah saldırı biçimini, Ölçü hareket bileşimini, Nabız ek etkileri, Skill Tree mekanik davranışı, form gücün doğasını, Yemin silah-uzmanlaşma bağını ve İmza kişisel tekniği belirler. Sistemler birbirinin görevini gereksizce kopyalamaz.

### 5.1 Doğal ve Gizli Sinerjiler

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

### 5.2 Yemin

Her silah için 3–5 özgün Yemin seçeneği; yalnızca biri aktif. Yemin gerekli uzmanlaşma değişince silinmez, koşullar sağlanana kadar pasifleşir. Hub'da bedelli değiştirme önceki tasarımla uyumludur. Örnekler (nihai Yemin listesi değildir):

- Çift Hançer: Hayalet Yemini (takas sonrası özel saldırı), Akıncı Yemini (açıklıkların aktif yeteneği beslemesi), Bestekâr Yemini (alternatif Vurgu).
- Büyük Kılıç: Çelik Yemini (Clash enerjisinin ağır saldırı davranışı), Taşkın Yemini (yüksek Tempo'nun ağır hareketlere etkisi), Azim Yemini (İrade sonrası ağır saldırıda denge kırma).
- Mızrak: Yarık Yemini (iz kesişimlerine saplama), Düellocu Yemini (açıklığa özel saplama), Muhafız Yemini (Sığınak sınırında ilave kontrol).

### 5.3 Çapraz Nabız

Her iki kalp erişilebilir olduğunda doğal eylemlerle kısa aralıkta tetiklenen uyumlu jetonlar küçük ortak etki üretebilir. Örn. gerçek Parry ile İnsan Kalbi ilerler, takip eden başarılı saldırıyla İblis Kalbi tetiklenir. Rezonans gerekli değildir, ancak etkileşimi geliştirebilir. İkinci kalp diğer form ağacını açmaz. Aynı tehdit veya ikincil etki üzerinden otomatik sonsuz kalp zinciri yoktur. Uyumluluk tablosu, zaman penceresi ve ödül bütçesi açık.

### 5.4 Manuel ve bağlamsal yetenekler

Doğal girdilerle uygulanabilen yetenekler bağlamsal, diğerleri ortak Yetenek Kısayolları üzerinden kullanılabilir. Her perk için ayrı tuş yok. Örnekler: Hayalet Takası, saklanan mermiyi salma, Taşkın tahliyesi, Hazne manuel/otomatik kullanımı, Kan Adağı, Öz tüketimi, silah aktif yeteneği. Kesin tuşlar, slot sayısı, çakışan bağlamlarda seçim önceliği, kontrolcü desteği ve UI açık.

## 6. Skill Tree arayüzü ve görsel kimliği (onaylı)

- Ana konsept **Kırık Mühür + Yaşayan Damarlar**: geometrik mühürler, organik ritmik enerji akışı, uzmanlaşma ve seviye arttıkça değişen görünüm. Klasik takımyıldız/tekdüze kare ızgara kullanılmaz.
- Altı ağacın her biri bağımsız tam ekran mühür; ana seçici ağaç seviyesi, puan, form kilidi ve uzmanlaşmayı gösterir. İnsan gümüş/fildişi ve düzenli onarım; İblis kızıl/obsidyen ve gücü açığa çıkaran çatlaklar. Dört temel ağacın farklı sembol ve renkleri (Dash camgöbeği, Parry altın, Cadence mor, Overdrive kırmızı örnek palettir).
- 174 özgün perk illüstrasyonu. Temel: küçük sade çerçeve; Yan: küçük elmas biçimli; Büyük: belirgin özgün illüstrasyon; Ustalık: benzersiz hareketli mühür. Renk tek durum göstergesi değildir.
- 90 animasyonlu oynanış ön izlemesi: altı ağaç × (12 Büyük + 3 Ustalık). Temel ve Yan perk'lerde özgün ikon/okunabilir açıklama yeterli. Ön izlemeler mümkünse gerçek oyun hareketini temsil eder; animasyon altyapısına bağlı.
- Durumlar: alınmış, alınabilir, ön koşullu, kilitli dal, pasif, yeni erişim. Seçilmeyen uzmanlaşma görülebilir ve incelenebilir; Büyük/Ustalık satın alınamaz. İkinci form ağacı mühürlü olsa da inceleme sunulabilir (kesin hikâye spoiler politikası açık).
- Bilgi kartı: ad, görsel, tür, maliyet, açıklama, ön koşullar, uzmanlaşma, tetikleme türü, uyumlu sistemler; uygulanabilir satın alma/ön izleme.
- Zoom, pan, arama (isim/etki/mekanik), filtre (durum/tür), ön koşul yolunu aydınlatma, dal karşılaştırma, puan harcamadan build planlama, favoriler, keşfedilmiş sinerji göstergesi, respec ön izlemesi. Klavye/fare kullanılabilirliği ve okunabilirlik önceliklidir.
- Seviye ilerledikçe mühür görsel olarak gelişir. Açılan düğümler ve seçilmiş dalın gerçek durumu ayrı yansıtılır; seviye 25 olmak bütün dalların açık olduğu anlamına gelmez. Önceki 20 seviyelik görsel eşikler yerine 25 seviyelik örnek aşamalar: 0–5 karanlık, 6–12 damarlar canlanır, 13–19 enerji belirgin, 20–24 ustalığa yaklaşma, 25 tamamlanmış mühür/özgün animasyon.
- Her yerde inceleme, yalnız Hub'da düzenleme. UI'nun savaş sırasında açılmasının duraklatma ve güvenlik kuralları ayrıca belirlenir.

## 7. Combat Overhaul — temel savaş felsefesi ve eylem mimarisi (onaylı)

### 7.1 Hız, karşılaşma yoğunluğu ve dayanıklılık

Normal hareket ve Dash hızlı kalır. Saldırı hazırlığı/recovery silaha özgü, aktif silah hareketi hızlı ama okunabilir, temas ağırlıklı, düşman animasyonları tehditkâr ve anlaşılır. Normal düşman bile birkaç anlamlı hamle alışverişi gerektirmelidir; bunu yalnızca can şişirerek sağlamak hedef değildir. Oyuncunun saldırı hasarı/hızı ve düşman dayanıklılığı birlikte yeniden dengelenir.

Oda yoğunlukları öneri: düello 1 güçlü düşman; normal 2–4; zorlu 3–5; elit 1 elit + 0–2 destekçi; nadir kalabalık oda 6–10; boss 1 boss ve duruma bağlı destekçiler. Bunlar kesin spawn sayıları değildir. Düşman ölçeği arketipe uygun; bazıları oyuncudan belirgin büyük, fakat tüm düşmanlar dev olmak zorunda değil. Küçük ve büyük düşmanlar da okunabilir siluet/animasyonlara sahip olmalı.

Örnek doğal dövüş akışı: yaklaşma → rakibi okuma → savunma/karşı hamle → açıklık → güçlü saldırı → yeniden konumlanma. Bu zorunlu script veya savunma bekleme sırası değildir; saldırgan oyuncu önce hamle yaparak da açıklık yaratabilir.

### 7.2 Saldırı aşamaları

- Windup: hazırlık, okunabilir niyet; silaha özgü minimum süre.
- Active: geçerli hasar/çarpışma penceresi.
- Impact: temas olayı (tekil veya çoklu isabet; ayrı evrensel animasyon evresi olmak zorunda değil).
- Recovery: yeniden hazır duruş ve yasal geçiş pencereleri.

Input Buffer, erken girilen komutu uygun ilk yasal pencerede uygular; animasyon/hasar aşamasını bedelsiz iptal etmez. Geçiş pencereleri silah ve hareket türüne göre belirlenir; Tempo/Virtüöz gibi etkiler onları kurallar dahilinde geliştirir. Iskalanan saldırının da taahhüt ve recovery bedeli vardır.

### 7.3 Bağlamsal eylem sistemi

| Bağlam | Tanım | Etki |
|---|---|---|
| Odaklanmış (Focused) | Başka bağlayıcı eylem yok, karakter hazır | Daha hızlı hazırlık, kısa cooldown; özellikle Parry |
| Geçişli (Transition) | Saldırı veya diğer eylemden yasal pencereyle geçiş | Daha ağır başlangıç/toparlanma ve ilgili cooldown maliyeti |
| Birleşik (Combined) | Uyumlu iki eylemin birlikte kullanımı | Özgün imkân, her ilgili eyleme daha yüksek cooldown/recovery bedeli |

Normal yürüme/koşma savunma odaklanmasını bozmaz. Saldırı, Dash ve dengeyi etkileyen eylemler bozabilir. Odaklanma yalnızca hareketsiz beklemek değildir. Saldırı sonrası Parry daha yavaş gerçekleşebilir; yalnız sağ tık savunmaya hazır beklemek daha seri olabilir. Sağ tık basılı tutmanın otomatik Parry üretip üretmediği onaylanmadı; varsayılan olarak doğru zamanlamalı ayrı giriş gerekir.

Örnek Parry parametreleri (kesin değil): taban 100 ms başlangıç / 1.2 s cooldown; Odaklanmış ×0.75 başlangıç, ×0.8 cooldown; saldırı sonrası ×1.4 başlangıç, ×1.2 cooldown; Dash+Parry ×1 başlangıç, ×1.6 cooldown. Cooldown, windup, active ve recovery birbirinden ayrı parametrelerdir.

### 7.4 Birleşik eylemler

| Birleşim | Hedef davranış | Bedel/koşul |
|---|---|---|
| Dash + Parry | Hareket halinde savuşturma | İki cooldown uzar; aynı tehdide iki ödül yok |
| Dash + Saldırı | Silaha özgü hareketli saldırı | Yasal zamanlama ve daha uzun recovery |
| Saldırı + Clash | Saldırı aktif penceresinde düşman darbesine karşı çarpışma | Güç ve zamanlama sonucu; ayrı spam girdisi olarak varsayılmaz |
| Dash + Etkileşim | Uygun nesneyi hareket sırasında toplama/kullanma | Nesne/mesafe uygunluğu, Dash cooldown bedeli |
| Dash + Kanlı Kabul | İblis hareketli savunması | İki cooldown uzar, Kanlı Kabul'ün hasar bedeli korunur |

Uyumlu olmayan eylemler, aktif hasar aşamasında rastgele kesilme ve sınırsız üçlü/çoklu kombinasyonlar otomatik izinli değildir. Önceki taslak matris yalnızca örnektir; kesin eş zamanlı kullanım matrisi, giriş birleştirme penceresi, öncelik, iptal ve cooldown başlama anı açık. Birleşik eylem aynı saldırıyı hem kaçınmış hem Parry yapmış saymaz. Birleşik eylem iki farklı gerçek tehdidi ayrı başarıyla karşılamışsa her tehdit bağımsız çözülebilir (onaylanan denetim kuralı).

### 7.5 Clash

Parry saldırıyı savuşturur ve karşı saldırı açar; Dash uzaklaşır/konum değiştirir; Clash iki geçerli saldırının zamanlama ve çarpışma gücüyle karşılaşmasıdır. Clash değeri silah, saldırı türü, Tempo, Vurgu ve ilgili perk'lerden etkilenir; sadece ham can hasarı değildir. Düşman saldırısının da çarpışma gücü, uyumluluğu ve ağırlığı vardır. Hafif silah iyi zamanlamayla ağır saldırıya karşı koyabilmeli, ağır silahın fiziksel avantajı korunmalı.

Örnek oran (oyuncu gücü / düşman gücü; geçerli zamanlama varsayımı): ≥1.5 ezici üstünlük, >1.15 kazanma, 0.85–1.15 dengeli çarpışma, <0.85 kayıp. Başarıda rakip gard/denge hasarı veya açıklık; dengeli durumda iki tarafın saldırısı kesilir ve toparlanma; kayıpta oyuncu sendeleyebilir ve hasar alabilir. Eşikler, zamanlamanın güce etkisi ve istisnalar prototip parametresidir. Parry'nin Çelik dalı Clash'i geliştirir; diğer iki savunmanın tüm görevlerini üstlenmez.

## 8. Tempo ekonomisi ve Karşılık Gücü (onaylı)

### 8.1 Kaynakların ayrımı

- Tempo: genel savaş performansından oluşan kademe ve savaş gücü.
- Karşılık Gücü: başarılı savunmalarla biriken, sonraki saldırıya aktarılan geçici çarpan; Tempo'dan bağımsız.
- Nabız: kalbe özgü başarılı eylemlerden halka ilerlemesi ve jeton etkileri.

### 8.2 Savunma Bütçesi

Mevcut sorun: tek düşman karşısında durup sınırsız Parry ile T3'e ulaşmak. Çözüm: karşılaşma genelinde savunmadan kazanılabilecek Tempo bütçesi; ardışık savunmalar azalan getiri üretir ve bütçe tükenince Tempo vermez. Düşman değiştirerek bütçe atlanmaz. Bütçenin tükenmesi hasardan korunma, Karşılık Gücü veya geçerli Nabız etkilerini kaldırmaz; bunların dolaylı Tempo üretimi de aynı istismarı tekrar oluşturamaz.

Örnek: bütçe 24, art arda Perfect Parry +12/+8/+4/+0 Tempo. Kesin bütçe, azalan ödül fonksiyonu ve hesaplama yöntemi açık. Odaklanmış Parry'nin daha sık gerçekleşmesi tek başına T3 farmı sağlamamalı.

Yenileme anlamlı savaş ilerlemesiyle: gerçek doğrudan hasar miktarına göre normal saldırı, güçlü Vurgu, gard/denge kırma, gerçek karşı saldırı, yansıtılan mermi hasarı, öldürme. Tek hafif isabet tüm bütçeyi bedelsiz yenilemez; yenilenen gardı sonsuz kırmak azalan getiriye tabi. Boşluğa saldırmak, beklemek, düşman değiştirmek etkisiz. Sadece saldırgan oyuncu değil, yansıma ve Clash ile ilerleyen savunmacı oyuncu da bütçesini yenileyebilmeli. Gard kırmanın kendisi savunma ödülü üreten aynı olayla döngüye giremez. İlk bütçe ve maksimum yenilenme miktarları savaş temposuna göre sınanacak.

### 8.3 Kademeler ve kayıp

| Kademe | Kimlik | Etki yönü |
|---|---|---|
| T0 | Durgunluk | Temel işlevsel kapasite; oyuncu aciz değil |
| T1 | Akış | Eylemler arası daha akıcı geçiş |
| T2 | Yükseliş | Darbe gücü, hareket ve fırsat değerlendirme |
| T3 | Zirve | Form karakteristik gücü, belirgin savaş efektleri ve Fracture müzik geçişi |
| T4 | Taşkın | Yalnız Taşkın ustalığı; geçici, yüksek riskli ve güçlü durum |

Örnek 0–100 normal Tempo ölçeği ve 25/50/75 eşikleri kesin değerler değildir. Yüksek Tempo ağırlıklı olarak recovery ve geçiş verimliliğini, hareket ve güç özelliklerini geliştirir; sınırlı saldırı hızı artışı olabilir, okunabilir windup/active penceresi bozulmaz. T4 de aynı kurala tabi; daha yıkıcı his, sırf hızlı tuş spam'i değil.

Tempo kaybı bağlamsal: aktif başarılı savaşta korunur/yükselir; gerçek tehdit okuma ve hazırlanma sırasında yavaş azalır; doğal recovery veya geçerli Es sırasında korunur/çok yavaş azalır; etkisiz pasif bekleme ve kaçışta artan kayıp; hafif/ağır hasarda şiddete uygun anlık kayıp. Uzun boss hazırlığını beklemek oyuncuyu gereksiz yere cezalandırmamalı. İnsan istikrarlı, daha güvenli koruma; İblis hızlı yükseliş, hızlı kayıp ve dalgalanma. Her ikisi ortak bütçe ve anti-farm kurallarına tabi.

Hazne geçerli fazla Tempo depolar, manuel/otomatik aktarım; Taşkın geçerli fazla Tempo ile taşkın/T4 üretir. Aynı ağacın bu iki ustalığı birlikte seçilemez. Nabız, perk, yansıma ve ikincil etkiler merkezi ekonomi sınırına tabi.

### 8.4 Karşılık Gücü

Başlangıç 1.00×, önerilen normal üst sınır 1.50×. Farklı gerçek başarılı savunmalar verimli birikim, aynı savunma tekrarı azalan getiri (tamamen yasak değil). Örnek Perfect Parry → 1.20×, son anda kaçınma → 1.30×, başarılı Clash → 1.40×. Kanlı Kabul için uygun zamanlanmış gerçek tehdit karşılığı. Bir sonraki saldırı girişiminde birikimin tamamı tüketilir; ıskada da kayıp. Ağır/hafif hasar şiddetine göre düşebilir, kullanılmadan uzun süre kalırsa azalır. Perk ile üst sınır istisnası ancak açıkça tasarlanır. Çoklu isabet/kombo çarpan dağılımı ve hangi saldırıların tüketici sayıldığı açık. Clash oluşturan saldırının önceden birikmiş gücü ile aynı çarpışmadan kazanılan yeni gücün çözüm sırası belirlenmelidir; tek olayda kendini besleme yok.

## 9. Combat Feel & Impact ve gelişmiş animasyonlar (onaylı)

### 9.1 Darbe şiddeti

Hasar sayısı göstermeden de darbe ağırlığı anlaşılmalı. Hitstop, slow motion, kamera, animasyon, VFX, ses ve düşman tepkisi ortak bir Impact Intensity mantığıyla koordine edilir. Şiddet; silah ağırlığı, saldırı türü, Karşılık Gücü, Tempo, Vurgu/İmza, gard kırma/Clash üstünlüğü ve gerçek hedef sonucu üzerinden belirlenebilir. Formül ve sınıflar açık. Sıradan isabet ile özel darbe aynı efekt yoğunluğuna sahip olmaz.

Dinamik Hitstop öncelikle saldıran/etkilenen karakterlerde, bütün dünya her hafif darbede durmaz. Örnek süreler (ms, nihai değil): hafif hançer 15–30, normal kılıç 30–50, ağır silah 50–80, Perfect Parry 40–70, güçlü Clash 60–100, güçlü Vurgu 70–120, infaz 100–150. Çoklu isabet başına sınırsız duraklatma yok.

Dinamik Slow Motion özellikle güçlü karşı saldırılar (örn. 1.4×), Vurgu, İmza, güçlü silah darbesi ve uygun yüksek Tempo olaylarını vurgular. Akış: normal hazırlık → temas yaklaşırken kısa kademeli yavaşlama/zoom → temas anı Hitstop/ses/tepki → savrulmanın tamamlanması → hazır pozisyona dönerken normal zaman/kamera. Sıradan güçlü darbede gerçek zaman toplamı yaklaşık 150–400 ms örnek hedef; 1–2 saniyelik sık kesinti istenmiyor. İnfaz/boss gibi nadir olaylarda istisna olabilir. Iskalanan saldırıya isabet efekti verilmez; ön temas vurgusu güvenli sonlandırılabilir. Global/lokal zaman seçimi ve gerçek zaman ile simülasyon saatleri ayrımı teknik tasarımda doğrulanır.

### 9.2 Kamera, animasyon tepkisi ve efektler

Dinamik kısa zoom, darbe yönüne uygun impulse, düello kadrajı, Clash'e özgü kamera tepkisi. Temel 2.5D/izometrik perspektif ve çevredeki tehditlerin okunabilirliği korunur; kontrolsüz sarsıntı, sık büyük açı değişimi yok. Tehlike kadraj dışına itilmez.

| Saldırı sonucu | Görsel davranış |
|---|---|
| Iska | Doğal kesintisiz savrulma |
| Normal isabet | Temas, hafif direnç ve darbe vurgusu |
| Garda çarpma | Silah sekmesi/direnci |
| Parry | Saldırı yönünün bozulması |
| Clash | İki silahın karşılıklı geri tepmesi |
| Gard kırma | Rakibin savunma pozunun fiziksel açılması |
| İnfaz | Rakibe uygun özgün bitiriş |

Silah hissi: Kılıç dengeli/keskin, Çift Hançer seri/delici, Katana hassas/temiz kesiş, Büyük Kılıç momentum/ağırlık, Tırpan kavisli/akıcı, Mızrak mesafe/itiş/nüfuz, Savaş Çekici ezici/sarsıcı, Çift Kılıç ritmik takipli darbeler. VFX normalde sade, güçlü darbede belirgin; İnsan düzenli/keskin/temiz, İblis düzensiz/yırtıcı/parçalanan enerji. Düşman tepkileri flinch, recoil, stagger, guard break, knockback, knockdown, execution; görsel tepki mekanik kontrol kaybından bağımsız. Her hafif isabet düşmanı sersemletmez.

### 9.3 Ses ve müzik

Saldırı ses katmanları: windup, whoosh, hedef materyaline uygun contact, düşük frekanslı impact, özel resonance, recovery. Perfect Parry ve Clash işitsel olarak ayırt edilir. Adaptif müzik üç durum: Calm (Hub/keşif), Combat (savaş), Fracture (yüksek Tempo/zirve). Kısa slow motion müziği yavaşlatmaz; özel İmza/infaz anında kontrollü ses vurgusu olabilir. T4 için mevcut müzik yapısıyla uyumlu ekstra vurgu öneri, yeni parça zorunlu değil.

### 9.4 Sinematik sınırlar

Zaman yavaşlamaları üst üste çarpılmaz; tekrar sınırı; cooldown/Tempo/XP/Ölçü zamanlama istismarı yok. Input Buffer ve gerçek animasyon aşamaları uyumlu çalışır. Kamera sarsıntısı, zoom, flaş ve sinematik yoğunluk erişilebilirlik ayarlarıyla azaltılabilir; mekanik avantaj değişmez. Ayarlar zaman yavaşlamasının mekanik etkisini değiştirmemeli; görsel yoğunluk ile simülasyon davranışı ayrıştırılmalı. Kesin saat politikası prototip konusu: efektlerin gerçek zaman süresi ile oyun içi cooldown/recovery/tehdit zamanlaması ayrı ele alınır; yavaşlama oyuncuya bedelsiz cooldown yenilemesi sağlamaz.

### 9.5 Dinamik savaş koreografisi

Kullanıcı her düşmana aynı saldırı/Parry animasyonunu kullanmak yerine kapsamlı çeşitlilik istiyor. Onaylı mimari: temel klip + bağlamsal varyasyon + prosedürel animasyon + sinematik katman. Her düşman-silah-hareket eşleşmesi için ayrı klip üretmek zorunlu değil. Örneğin 8 silah × 15 düşman × 6 varyasyon = 720 ayrı klip olurdu (15 ve 6 yalnızca örnektir); form, Parry, Clash, perk'ler bunun dışında.

- Temel klipler silaha özgü hareket kimliğini korur. Düşmanlar kendi özgün saldırı repertuvarlarına sahip.
- Bağlamsal varyasyon düşman anatomisi, boyu, gardı, konumu, açıklığı, saldırı yüksekliği/yönü ve savaş durumuna uygun. Küçük düşmana aşağı yönlü, deve yukarı/uzuv hedefli, Warden'a ağırlıklı, Duelist'e hassas saldırı örnekleri.
- Prosedürel ayarlamalar iskelet, gövde, eller, silah ucu, temas noktası, IK/rigging, uygun yön/mesafe düzeltmeleri. Görsel silah erişimi gerçek saldırı alanıyla uyumlu; rakibe vurmak için kontrolsüz otomatik teleport veya bedelsiz menzil artışı yok.
- Adaptive Parry: gelen saldırının yönü, yüksekliği ve türüne göre uygun savuşturma otomatik seçilir; yön başına ayrı tuş gerektirmez. Soldan/sağdan yatay, yukarıdan, aşağıdan, saplama örnekleri. Saldırı metadata'sında yön, yükseklik, ağırlık, temas noktası ve savunma uyumluluğu bulunur. Görsel seçim aynı mekanik koşullarda rastgele Parry başarısı/başarısızlığı oluşturmaz.
- Paired Animations: özel Clash (kılıç kilitlenmesi vb.), gard kırma ve infazlarda iki karakter senkronize olabilir. Her normal saldırıya zorunlu eşleştirme veya sürekli oyuncu kontrolü kaybı yok. Mesafe/ölçek, engel, üçüncü düşman tehdidi ve kesilme durumlarına güvenli geri dönüş gereklidir. Bu ayrıntılar teknik tasarımda belirlenir.
- İnsan ve İblis hareket varyasyonları, birleşik eylem klipleri, düşmana uygun infaz, Clash varyasyonları ve perk tepkileri hedef kapsamda. Başkalaşım bedensel dönüşümünü ortak iskelet üzerinde sürdürebilecek yaklaşım önerilir (§11).

### 9.6 AI destekli animasyon üretim hattı

Üretim geliştirme aşamasında; oyun sırasında harici generatif AI veya internet/API bağımlılığı yok. Runtime hazır klip ve prosedürel uyarlama kullanır. AI destekli otomasyon ve kalite denetimi onaylandı; belirli sağlayıcı/ücretli ürün zorunlu değil.

İstenen yetenekler: koreografi/poz/zamanlama tasarımı; Blender/uygun araçla klip üretimi; fiziksel ağırlık, ayak kayması, silah tutuşu ve temas düzeltmeleri; Unity rig/retarget/klip/olay/pencere entegrasyonu; otomatik kemik, geçiş, temas, çakışma denetimleri; farklı açılardan render/ön izleme ile görsel değerlendirme ve insan onayı. Codex/Claude kodlama ve otomasyon; Blender MCP/Python, Unity Animation Rigging/Humanoid Retargeting ve Cascadeur, DeepMotion, Avatar SDK Move gibi aday araçlar önceki görüşmede örneklendi. Bunların mevcut sürümleri, lisansları, maliyetleri, model uyumluluğu ve gerçek animasyon kalitesi bu belgede doğrulanmış değildir; alternatifler seçilebilir. Kılıç + Duelist + Warden ile kalite/temas doğrulaması önerilmiştir; bu bir zorunlu uygulama sırası değildir.

## 10. Düşman AI, koordinasyon ve zorluk (onaylı)

### 10.1 Karar motoru ve adil davranış

Utility AI + State Machine: uygun hamleleri mesafe, gözlemlenebilir oyuncu davranışı, kendi durum/ kaynakları, müttefikler, savaş alanı ve son hamleler üzerinden puanla; geçersiz hamleleri önce ele; uygunlar arasından kontrollü çeşitlilikle seç. State Machine seçilen hareketin kurallarını yürütür. Gözlem → konumlanma → hazırlık → taahhüt → çözülme → toparlanma. Taahhüt sonrası keyfî saldırı değişimi, oyuncu girdisini okuma veya insanüstü yön takibi yok. Takipli saldırılarda önceden tanımlı takip açısı/süresi ve okunabilir uyarı. Sahte hamle yalnız kendi izinli taahhüt öncesi penceresinde. Rakibin hareketleri, bekleme ve açıklıkları okunabilir.

Zekâ seviyesine göre sınırlı karşılaşma içi uyum: İçgüdüsel (mesafe/tehdit), Eğitimli (gard/konum/karşılık), Veteran (son tekrarları okuma), Usta (aldatmaca/koordinasyon). **Ayna Boss** tek kalıcı davranış öğrenen rakip: karşılaşmalar/run'lar boyunca Savaş Okuyucu profili, genel alışkanlıklar ve sık kombolar; anlık input okuma yok. Profil ağırlıkları ve güncelleme ayrıntıları açık. Diğer düşmanların gözlemi mevcut karşılaşmayla sınırlı.

Tekrar tepkisi örnekleri: sürekli Parry → gecikmeli saldırı/sahte hamle; sürekli Dash → mesafe kapatma/sınırlı takip; sürekli saldırı → gard/karşılık; uzaklaşma → alan kontrolü; aynı kombo → konumsal savunma. Bunlar kesin/kaçınılmaz karşılık değil, Utility puanlarına etki eden makul seçenekler.

### 10.2 Sekiz arketip

Arketip bir savaş davranışı ailesidir; bölge ve düşman model varyasyonları olabilir. Her arketip kendi animasyon repertuvarına sahip; belirli bir uzmanlaşma zorunlu olmamalı.

| Arketip | Kimlik ve tehdit | Karşı oynanış |
|---|---|---|
| Duelist / Düellocu | Teknik kılıç, Parry, Clash, gard, karşılık, aldatmaca; erken ve düşüncesiz saldırıyı cezalandırır | Yönsel açıklık ve doğru zamanlama |
| Warden / Muhafız | Ağır zırh, yüksek gard/denge; hafif saldırı spam'ine direnç | Gard kırma, konumlanma, ağır darbe |
| Berserker / Vahşi | Güçlü ardışık saldırı, aktifken zor kesilir | Zincir sonu açıklığı, konumlanma |
| Assassin / Suikastçı | Yan açı, hızlı kısa saldırı, yeniden konumlanma | Hareketi okuma, kaçış yönünü kesme |
| Trapper / Tuzakçı | Tuzak ve tehlike alanları, sabit durmayı zorlar | Alan kontrolünü bozma, yaklaşma |
| Caster / Büyücü | Menzilli büyü, takipli mermi, okunabilir alan saldırısı | Büyü hazırlığını kesme, yansıtma, yaklaşma |
| Resonator / Rezonatör | Destek, güçlendirme ve savunma bağlantıları | Hedef önceliği, güç bağlantısını koparma |
| Colossus / Dev | Büyük anatomi, ağır darbe, bölgesel zayıf noktalar | Konumlanma, anatomik açıklıklar |

Duelist örnek repertuvarı: yatay kesik (Parry/Dash), ağır iniş (Parry/güçlü Clash), saplama (yan Dash/Parry), gecikmeli kesik (zamanlama), sahte hamle (okuma), çift darbe (ardışık savunma), karşılık (oyuncu saldırısını gözlemleme), gard (gard kırma/konum). Nihai saldırı katalogları açık. Normal, elit ve bossların ortak arketip kimliğini korurken özgün hamleleri olabilir.

### 10.3 Savaş Direktörü ve tehdit bütçesi

Birden çok düşmanın toplam eş zamanlı tehdidini yönetir. Örnek maliyetler: hafif yakın/menzilli saldırı 1, ağır saldırı 2, geniş alan 3, salt konumlanma 0; normal oda bütçesi örneğin 3. Bunlar sabit değer değil. Bütçe rezervasyonu, hazırlık/aktif saldırı ve tehlike alanının süresi, serbest bırakma, görünürlük ve karşılık pencereleriyle ilişkilendirilmeli. Sadece saldıran değil yaklaşan, destekleyen, gard alan, kaçış yönünü kapatan ve hazırlanan rakipler bulunur. Tek tek sıra bekleyip dayak yiyen düşmanlar veya bütün ekranı aynı anda kaçınılmaz saldırıyla kaplama yok. Kalabalık odalarda dahi karşılık verme fırsatı korunur. Konumlanma/destek sıfır maliyetli olsa bile kaçış imkânını bütünüyle yok etmemelidir.

### 10.4 Can, Gard, Denge

Can = hayatta kalma, Gard = aktif savunmanın dayanıklılığı, Denge = fiziksel sendeleme/ kontrol kaybı direnci. Gard kırma aktif savunmayı açar; denge kırma fiziksel kontrol kaybı yaratabilir. Aynı olay olmak zorunda değildir. Her düşman üç kaynağı da kullanmak zorunda değil (Caster gard kullanmayabilir). Yenilenme ve kırılma pencereleri, elit/boss kontrol dirençleri, UI gösterimi açık. Gerekli perk'ler için gardı olmayan hedefte uygun alternatif etki tartışılmalıdır.

### 10.5 Zorluk

Mekanik çeşitlilik ve zekâ öncelikli, ölçülü can/hasar artışı. Daha zorlu düşman yeni repertuvar, isabetli karar, karmaşık ama adil koordinasyon, daha etkili savunma ve daha kısa ama gerçek açıklıklar kullanabilir. Elit sadece istatistik şişirmesi değildir. Boss kontrol bağışıklıkları bütün uzmanlaşmaları işlevsiz bırakmamalı; fiziksel çekim/sersemletme mümkün değilse anlamlı sınırlı karşılık/denge katkısı değerlendirilmeli.

## 11. 174 perk uyumluluk denetimi — onaylanan revizyonlar

Ana perk kataloğu onaylıdır. Bu bölüm son denetim turunda kullanıcı tarafından topluca onaylanan revizyonları kaydeder. §3 ile çelişen çalışma kurallarında bu bölüm önceliklidir. Tüm 174 perk ele alındı, 18 uzmanlaşma korundu, iptal önerilmedi. Aşağıdaki tabloda R = çalışma kurallarına revizyon; listelenmeyen katalog ID'leri K = mevcut mekanik korunur (evrensel kurallara yine tabi). Denetim kod veya oynanış testi değil, tasarım incelemesidir.

### 11.1 Dash

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| D01 | Hafif Adımlar | Cooldown indirimi birleşik eylem bedelini tamamen silemez. |
| D03 | Akıcı Geçiş | Yasal animasyon geçiş pencerelerini hızlandırır. |
| D04 | Tehlikenin Kıyısı | Tempo Savunma Bütçesi'ne tabi. |
| D05 | İkinci Nefes | Cooldown iadesi tekrar sınırına tabi. |
| D08 | Hayalet Takası | Yeni tam dokunulmazlık süresi başlatmaz. |
| D09 | Kırık Suret | Görsel ve mekanik sendeleme ayrılır. |
| D10 | Hayaletlerin Dansı | Üç suret korunur, sınırsız takas yok. |
| D12 | Son Anda | Dokunulmazlık süreleri üst üste eklenmez. |
| D13 | Hafif Suret | Taahhüt edilmiş saldırıyı keyfî değiştirmez. |
| D16 | Kesintisiz Takip | Zincirleme cooldown yenilemesi sınırlı. |
| D18 | Ölüm Koreografisi | Tekli bosslarda farklı gerçek açıklıklara sınırlı alternatif tetikleme. |
| D19 | Açılış Hamlesi | Yalnız anlamlı saldırgan Dash Tempo verir. |
| D21 | Yön Değişimi | Silah minimum windup süresini aşamaz. |
| D23 | Ağır Boşluk | Boss hareket yavaşlatması sınırlı. |
| D24 | Çekim Noktası | Ağır/boss doğrudan çekilmez. |
| D26 | Uzayın Çöküşü | Çekilemeyen rakipte denge baskısı. |
| D27 | Dar Geçit | Duvara Dash spam'iyle cooldown farmı yok. |
| D29 | Sürtünme | Aktif saldırıyı sürekli yavaşlatmaz. |

K: D02, D06, D07, D11, D14, D15, D17, D20, D22, D25, D28.

### 11.2 Parry

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| P01 | Keskin Sezgi | Bağlamsal bedeller ve zamanlama ayrımı korunur. |
| P03 | Hazır Kılıç | Minimum recovery korunur. |
| P08 | Kılıç Bağı | Aynı rakip hamlesini sürekli kilitlemez. |
| P10 | Kusursuz Düello | Öğrenme Parry'yi otomatikleştirmez. |
| P12 | Son Savunma | Yalnız gerçek tehditten iyileşme. |
| P13 | Sabırlı Çelik | Odaklanmış Parry ile sınırsız hız birikmez. |
| P15 | İrade | Yansıtma yönü dinamik animasyona uyarlanır. |
| P17 | Ters Yörünge | Otomatik mermi engelleme sınırlı kaynağı tüketir. |
| P18 | Ayna Tacı | Salvo sınırsız Tempo/Nabız üretmez. |
| P21 | Son Işık | Mermi yavaşlatmaları üst üste birikmez. |
| P22 | Darbe Birikimi | Clash sonucu ve çarpışma gücüne göre enerji. |
| P24 | Direnen Kılıç | Kontrol kaybını önler, can hasarını değil. |
| P25 | Zincir Kopuşu | Aynı bossun farklı anlamlı saldırıları da katkı verir. |
| P26 | Çeliğin İsyanı | Gerçek Clash üstünlüğü; boss sürekli kilitlenmez. |

K: P02, P04, P05, P06, P07, P09, P11, P14, P16, P19, P20, P23, P27, P28, P29.

### 11.3 Cadence

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| C01 | Sabit Ritim | Bağlamsal Tempo kaybına uygulanır. |
| C02 | Nota Hafızası | Silaha özgü animasyon sürelerini hesaba katar. |
| C03 | Temiz Geçiş | Yasal geçiş pencereleri dışında çalışmaz. |
| C05 | Toparlanma | Boşluğa sahte kombo Tempo üretmez. |
| C08 | Doğaçlama | Yanlış notayı telafi eder; geçersiz eylemi onaylamaz. |
| C09 | Motif | Recovery avantajı sınırlı. |
| C14 | Saklı Vuruş | Es üzerinden birikim sınırlı. |
| C15 | Ters Nabız | Tehdit başına bir yön değişimi. |
| C18 | Kalbin Senfonisi | Yalnızca gerçekten etkinleşmiş jetonlar sayılır. |
| C19 | Kalp Hafızası | Oda geçişinden sınırsız Tempo yok. |
| C22 | Legato | Farklı başarılı eylemler geçiş akıcılığı kazandırır. |
| C23 | Staccato | Aktif hasar aşaması tamamlanmadan iptal yok. |
| C24 | Crescendo | Anlamlı farklı eylemlerle Akış uzar. |
| C26 | Kesintisiz İcra | Minimum recovery/cooldown korunur. |
| C27 | Temiz Kapanış | Recovery alt sınırı korunur. |
| C28 | Karşı Ritim | Geçiş hızlanır, cooldown yok edilmez. |

K: C04, C06, C07, C10, C11, C12, C13, C16, C17, C20, C21, C25, C29.

Ölçü zamanlaması: V saldırı başlarken yazılır; zorunlu animasyon hazırlık/recovery beklemesi otomatik Es değildir. Bilinçli mola, geçerli sonraki eylem fırsatı doğduktan sonra ölçülür. Hitstop/Slow Motion istemeden kalıbı bozmaz. Birleşik eylemlerde notalar fiilî gerçekleşme sırasıyla (Dash başlangıcı A, başarılı Parry S) kaydedilir. Aynı anda olay çözülüyorsa deterministik sıra tanımlanmalıdır; fiziksel zaman ile efekt süresi karıştırılmaz.

### 11.4 Overdrive

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| O01 | Hararet | Anlamlı doğrudan saldırılar Tempo getirir. |
| O04 | Kalan Ateş | Öldürme bonusu ikincil efektle çoğaltılmaz. |
| O05 | Yükseliş | Aynı eşikleri tekrar geçerek farm yok. |
| O10 | Dördüncü Eşik | T4 animasyon okunabilirliğini yok etmez. |
| O13 | Sınır Refleksi | Recovery iadesi sınırlı. |
| O14 | Gizli Hazne | Yalnız meşru fazla Tempo depolanır. |
| O16 | Geri Besleme | Manuel ve otomatik kullanım ortak tüketim kuralları. |
| O18 | İkinci Zirve | Rezerv tüketilirken kendini bedelsiz beslemez. |
| O20 | Kayıp Kıvılcım | Denge bonusu sınırlı. |
| O21 | Derin Nefes | Bilinçli bekleme, pasif farm değil. |
| O24 | Tereddüt | Taahhüt edilmiş saldırıyı iptal etmez, sonraki kararı etkiler. |
| O25 | Yayılan Otorite | Sonsuz gard kırma zinciri yok. |
| O26 | Hükümranlık | Boss temel saldırı repertuvarını devre dışı bırakmaz. |

K: O02, O03, O06, O07, O08, O09, O11, O12, O15, O17, O19, O22, O23, O27, O28, O29.

### 11.5 İnsan

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| H03 | Berrak Zihin | Minimum recovery korunur. |
| H05 | Kırık Boynuz | Sadece geçerli İnsan Kalbi tetiklemeleri. |
| H06 | Sığınak | Koruma alanları sınırsız üst üste birikmez. |
| H08 | Son Kale | Savrulmayı önler, hasarı tamamen yok etmez. |
| H13 | Merhamet | Yoldaşsız savaşlarda da sınırlı koruma ödülü; kesin tetikleyici açık. |
| H17 | Temizlenen Toprak | Yalnız temizlenebilir alanlar; boss temel mekanikleri silinmez. |
| H18 | Beyaz Alev | Arındırılabilir etkisi olmayan bosslarda gerçek gard/denge kırmalarından sınırlı alternatif enerji. |
| H22 | Sınav | Gerçek ağır saldırıdan başarılı kurtulma; sahte tehdit yok. |
| H26 | Ölümlünün Zaferi | Sürekli süper zırh oluşturmaz. |

K: H01, H02, H04, H07, H09, H10, H11, H12, H14, H15, H16, H19, H20, H21, H23, H24, H25, H27, H28, H29.

### 11.6 İblis

| ID | Perk | R — onaylanan revizyon |
|---|---|---|
| I01 | İblis Kanı | Can çalma gerçek doğrudan hasara göre. |
| I03 | Derin Açlık | Kanlı Kabul'ün ürettiği Tempo Savunma Bütçesi'ne tabi. |
| I04 | Kızıl Damar | Hız birikimi okunabilirlik sınırını aşamaz. |
| I05 | Kadim Nabız | Yalnız geçerli İblis Kalbi tetiklemeleri. |
| I06 | Kan Adağı | Kendi canını feda etmek XP/Tempo/hasar alma ödülü vermez. |
| I08 | Kan Borcu | Geri kazanılan can ödenen bedelle sınırlı. |
| I09 | Kurban Çemberi | Alanın toplam iyileştirme bütçesi sınırlı. |
| I10 | Kızıl Ahit | Bosslarda gerçekleştirilebilir savaş hedefleri. |
| I11 | Acının Hatırası | Kendi canını feda etmek tetiklemez. |
| I12 | Son Damla | Fazla iyileşme sınırsız birikim oluşturmaz. |
| I14 | Öz Yutumu | Aynı rakipten sınırsız tekrar öz alınmaz. |
| I18 | Tanrıların Sofrası | Tekli bosslarda farklı aşamalardan veya önceki özlerden melez güç mümkün. |
| I21 | Zehirli Lokma | Kasten tekrarlanan olumsuz etkiden Tempo farmı yok. |
| I22 | Uyanan Beden | Yalnız anlamlı İblis eylemleri dönüşüm enerjisi. |
| I24 | Yırtıcı Uzuvlar | Görsel erişim ve gerçek saldırı alanı eşleşir. |
| I25 | Gölge Damarları | Minimum recovery korunur. |
| I26 | İlkel İblis | T4'ü otomatik beslemez. |
| I29 | Gölgenin Hatırası | Sadece henüz taahhüt edilmemiş saldırının takip kararını etkiler. |

K: I02, I07, I13, I15, I16, I17, I19, I20, I23, I27, I28.

Başkalaşım için onaylanan tasarım yaklaşımı: mümkün olduğunca aynı temel iskelet, ek kemik zırh/model parçaları, uzuv varyasyonları ve materyaller; gerçek fiziksel erişim değişince hitbox/temas noktası eşleşmesi. Sık titreşen dönüşümler yerine davranış üstünlüğü eşiği ve minimum geçiş süresi (histerezis). Fiziksel dönüşüm kararı korunur, sadece VFX ile ikame edilmez. Gerçek modellerle kalite doğrulaması gerekir.

## 12. Ortak güvenlik ve denge sözleşmeleri

Aşağıdaki ana ilkeler önceki onaylı tasarımın parçasıdır: ağaçlar arası kilit yok, aynı tehditten çift birincil ödül yok, ikincil tetiklemeler kendini sonsuz besleyemez, sınırsız cooldown/recovery ve dokunulmazlık yok, boss temel mekaniği sürekli kilitlenmez, Tempo bütçesi dolaylı yoldan aşılamaz. Perk, Yemin, silah, form, jeton ve efektlerin bunları farklı biçimde tekrar uygulaması yerine ortak çözümler kullanılması onaylanan tasarım yaklaşımıdır.

### 12.1 Merkezi sorumluluklar (onaylı yaklaşım; sınıf/dosya isimleri zorunlu değil)

| Sorumluluk | İşlev |
|---|---|
| Action Resolver | Yasal eylem ve geçiş, odaklanma/bağlam, birleşik eylem çözümü |
| Cooldown Manager | İndirim, iade, alt sınır ve birleşik kullanım bedeli |
| Animation Rules | Windup/active/recovery, Input Buffer, minimum süre ve geçiş kuralları |
| Threat Resolver | Gerçek tehdit ve tekil savunma sonucu, çift ödülü engelleme |
| Tempo Economy | Tempo, Savunma Bütçesi, Karşılık Gücü, geçerli kaynaklar |
| Effect Resolver | Hasar/iyileşme/gard/denge/direnç, birikme ve kontrol önceliği |
| Proc Controller | İkincil tetiklemelerin kaynak takibi ve döngü önleme |
| Impact Director | Hitstop, slow motion, kamera ve efekt şiddeti |
| Skill XP Manager | Pozitif/negatif XP, tehdit kalitesi, seviye koruması ve rapor |

Bu isimler mimari öneri ve kavramsal sınırdır; mevcut repo incelenerek uygun sorumluluk paylaşımı seçilebilir. Ayrı bağımsız sayaçlarda aynı ödülü üretmek yerine tekil olay kökeni ve çözüm sırası korunmalıdır. Aynı tehditten birden fazla ağaçta XP kazanma izinli olduğundan, çift birincil savunma ödülü yasağı bununla karıştırılmaz.

### 12.2 Denetim hedefleri (onaylı tasarım sınırları)

- Birleşik Dash+Parry aynı saldırıyı iki kez ödüllendirmez; ayrı gerçek tehditler ayrı çözülebilir. Parry penceresi, cooldown, Input Buffer ve minimum recovery aşılmaz.
- Uzun savunma serisi gerçek ilerleme olmadan T3/T4 üretemez; gard yenilenmesi, Hazne, Nabız ve proc'lar üzerinden bütçe çoğaltılamaz.
- Karşılık Gücü ıskada tüketilir; aynı olayın sonucu kendisini güçlendirmez; slow motion kaynak saatlerini istismar ettirmez.
- Sürekli dokunulmazlık, üst üste hasar azaltmayla ölümsüzlük, kontrolsüz can çalma/kan fedakârlığı döngüsü, devamlı boss sersemletmesi veya gard kilidi oluşmaz. Hasar azaltma azalan getirilerle birleşebilir; kesin birleştirme modeli ve cap açık.
- Savunma ağırlıklı ve saldırı ağırlıklı build'ler gerçek savaşlarda ayrı ayrı uygulanabilir. Tek bir perk dalı veya silah bir düşmanı yenmenin zorunlu koşulu değil.
- Tekli boss, az düşmanlı ve nadir kalabalık odalarda farklı uzmanlaşmalar işlevsel. Ağır/boss kontrol bağışıklıkları için anlamlı alternatifler.
- Aynı mekanik sonucu veren animasyon varyasyonları aynı başarı kurallarına tabi. Silah temas noktası, hitbox, animasyon ve düşman uyarısı tutarlı. Paired animation başarısız hizalamada güvenli geri dönüş sağlar.
- Seviye sınırı 25, dal kilidi, tüm 19 erişilebilir perk, form puanı iadesi, negatif XP tabanı ve ölümde XP koruması çalışır. Form değişiminde eski form perk'lerinin pasifleşmesi; eski yatırımların iadesiyle diğer formun yeniden dağıtımı.
- UI ve görsel içerik tam kapsamı: 174 özgün illüstrasyon, 90 animasyonlu ön izleme; bütün durumlar ve bağımsız altı mühür. Görsel referans örnekleri nihai asset değildir.

### 12.3 Riskli maksimum seviye build örnekleri

| Örnek build | Dal kombinasyonu | Test edilmesi önerilen risk |
|---|---|---|
| Ölümsüz Kale | Hayalet + Çelik + Virtüöz + Hazne + Muhafız | Sürekli savunma, hasar azaltma, dokunulmazlık ve cooldown döngüsü |
| Kan İmparatoru | Akıncı + Çelik + Rezonans + Taşkın + Kan Ayini | Can çalma, fedakârlık, T4 ve Nabız'ın kendini beslemesi |
| Mutlak Tahakküm | Yarık + Çelik + Virtüöz + Tahakküm + Arındırıcı | Gard/denge/çekim ile sürekli kontrol |
| Sınır Tanımaz | Akıncı + Düellocu + Virtüöz + Taşkın + Başkalaşım | T4 ve İlkel İblis ile aşırı eylem/saldırı hızı |

486 uzmanlaşma kombinasyonunun otomatik mekanik kontrolleri ve riskli kombinasyonların gerçek oynanış testleri önerilmiştir. Bu sayı silah/jeton/Yemin/puan kombinasyonlarının tamamı değildir; kapsamlı denge iddiası için ek senaryolar gerekir. Bu belge testlerin çalıştırıldığını söylemez.

## 13. Açık kararlar ve teknik doğrulama sınırları

Ana ürün kararı ile prototip gerektiren ayar birbirinden ayrılmalıdır. Aşağıdaki maddeler çözülmüş kabul edilmemelidir:

- 25 seviyelik XP eğrisi, gerçek XP kazanım hızı, tehdit kalite çarpanları, negatif XP olay tespiti ve büyüklüğü; form XP'nin yeni mekaniklerle uyumu; perk ön koşul grafiği ve respec bedeli.
- Silah başına gerçek hasar, windup/active/recovery, hareket hızı, cooldown, birleştirme girdi penceresi ve yasal eylem matrisi; kontrolcü/klavye bağlamı; odaklanmış savunmanın giriş davranışı.
- Tempo eşikleri, kademe bonusları, Savunma Bütçesi miktarı ve yenilenme formülü, etkin/pasif savaş sınıflandırması, form çarpanları, Karşılık Gücü sınırı/azalma/tüketim sırası, Clash eşikleri ve zamanlamanın güce etkisi.
- Hasar/gard/denge formülleri, yenilenmeler, kontrol direnci, can çalma/iyileştirme limitleri, proc ve cooldown tekrar sınırları, minimum recovery/dokunulmazlık/hasar azaltma sınırları.
- Sekiz arketipin gerçek modelleri, saldırı repertuvarları, boyutları, tehdit bütçesi değerleri, oda sayıları, elit/boss davranışları ve saldırıların Parry/Clash/Dash uyumluluğu.
- Ölçü zamanlama uyarlaması, Es tespiti, çoklu eylem notalarının sıra kuralı; Nabız, Çapraz Nabız, jetonlar, Yemin ve Gizli Sinerji içerik katalogları. Yeni kurallar eski Ölçü/Nabız prototipiyle karşılaştırılmalı.
- İblis özleri/melezleri, Kızıl Ahit hedefleri, Başkalaşım eşikleri/bedensel varlıkları ve tekli boss alternatifleri; Muhafız/Arındırıcı alternatifleri.
- Hitstop/slow motion/zoom eğrisi, gerçek zaman–simülasyon zamanı politikası, efekt tekrarı, çoklu saldırı koordinasyonu, erişilebilirlik; müzik geçişi ve T4 vurgusu.
- Animasyon araçlarının gerçek rig ve modellerle uyumu, lisansları ve kalite ölçümü; üretilecek klip sayısı, eşleştirilmiş animasyonların hizalama/iptal/fallback davranışı; 174 illüstrasyon ve 90 ön izlemenin üretim yöntemi.
- Mevcut save ilerlemesiyle uyumluluk ve eski perk/form yatırımının geçiş politikası. Eski içerik yalnız mevcut diye zorunlu korunmaz; ancak kullanıcı verisi kaybı veya kayıt kırılması sessizce kabul edilmez.
- Çatlak Ayna form değişimi ile hikâye/kalp mühürlenme ilişkisi; form değişim koşulları, İmza açıldıktan sonra Hub erişimi ve final boss rotası. Yeni tasarım önceki hikâye kararlarıyla uzlaştırılmalı.

Bu doküman Fable veya başka planlama ajanı için tasarım girdisidir. Uygulama planını önceden dayatmaz; planlama ajanı mevcut branch, kod, asset'ler ve önceki tasarım belgeleri üzerinden bağımlılıkları, uygulama kapsamını, riskleri ve doğrulama yaklaşımını belirleyebilir. Onaylı ürün kararlarını değiştirecek bir teknik öneri açıkça işaretlenmelidir.
