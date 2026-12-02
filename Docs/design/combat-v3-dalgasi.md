# Combat V3 dalgası: ne yapıldı, ne varsayıldı, ne oynanacak

Tarih: 29–30 Kasım 2026. Dal: `feature/combat-v3` (`feature/combat-overhaul-2` 5e34905 üstünde). **Hiçbir şey commit'lenmedi**; bütün değişiklikler çalışma ağacında duruyor.

Kaynaklar: tasarım `combat-v3-tasarim.md`, teknik plan `combat-v3-teknik-plan.md`, dalga öncesi kod haritası `combat-v3-kod-haritasi.md`, Gemini Neon hamle taslağı `combat-v3-hamle-taslagi-gemini.md`.

## Durum

- Dokuz paket (P1–P9) Opus alt ajanlarıyla sırayla kodlandı. Her üç paketten sonra iki Opus incelemecisi (kural merceği, kablolama merceği) çalıştı ve bulguları ayrı bir Opus ajanı düzeltti: 12 + 12 + 10 bulgu, hepsi kapandı.
- Asistanın dalga sonunda kendi koştuğu doğrulama: `Tools/compile-check.sh` iki derlemede 0 hata, OverhaulHarness 4858/4858, OmurgaHarness 474/474 (dalga başı 3188 ve 432).
- **Unity'de hiçbir şey oynanmadı.** Kanıt yalnız derleme ve saf mantık denemeleridir; his, okunabilirlik, sayılar ve MonoBehaviour bağlantıları ancak Play Mode'da doğrulanır. Gerçek kabul tasarım belgesi §13.3'e göre kullanıcının oynamasıdır.
- Codex incelemesi çalışmadı (çalışma alanının kredisi bitmişti). Gemini Neon yalnız hamle taslağında kullanıldı; inceleme çağrısı izin katmanında reddedildi.
- Dokunulmayanlar: `Player.prefab`, sahneler, TMP yedek font asset'i ve izlenmeyen Enemy_Berserker / Enemy_Colossus dosyaları (dosya tarihleri dalga öncesi). Yeni `.cs` dosyalarının `.meta` dosyaları yok; Unity ilk odaklandığında kendisi üretecek.
- 174 perk korunuyor; D28, P29, H11 pasif.

## Kapsam dışı kalanlar

Modüler karakter modeli ve gömülü kılıcın ayrılması, bireysel silah klipleri, diğer yedi silahın özgün hamle setleri (yalnız hareket profilleri veri olarak var), klip üretim hattı ve IK, kamera/ses kalite işi, Ayna Boss kalıcı hafızası, yoldaş ve gizli tuzak. Yeni mekaniklerin hiçbirinin özel klibi ya da sesi yok: mevcut klipler, prosedürel pozlar, halka ve kısa yazılarla gösteriliyor.

## En riskli noktalar (önce bunlara bakılmalı)

1. **Saldırı Baskısı: Yük + Okuma** (P10, kullanıcı düzeltmesi): düşman savunması iki bağımsız kanaldan doğuyor; ritimden bağımsız *yük* ("ne kadar dövülüyorum") savunmanın gelip gelmeyeceğini, saldırı ritminin düzenliliğinden doğan *okuma* ise kalitesini belirliyor (Perfect Parry yalnız okumayla), bu yüzden düzensiz spam blok/Parry/sıyrılma/zırhlı karşılık yer ama Perfect yemez. Oyunda "düşman hasar süngeri gibi siniyor" ya da vur-kaç cezalanıyor gibi hissedilebilir; eşikler (Melee 0,80, Warden 0,55, Duelist okuma 0,55 / yük 0,85, Assassin 0,60, Berserker 0,70) ve yük sayıları (+0,22 / −0,35 / 0,6 sn sonra 0,35/sn; yeni hamle ve yeni açı ×0,75'er) tahmindir. İnceleme sonrası: düşmanın açıklığına (kırık, sendeleme, kendi saldırısı, boss faz arası) gelen vuruş yük yazmıyor, normal Parry yükü sıfırlamıyor yarıya indiriyor, Duelist'in pasif gardı 'GARD' ile görünür kalkıyor ve kaldıran vuruşu gardlamıyor. Çeşitli oynayan oyuncu daha seyrek ama yine savunma yiyor; bu denge oynanarak sınanmalı.
2. **Clash sıklığı**: Clash artık yalnız iki bıçağın gerçek temasında. Belirgin biçimde seyrekleşmesi bekleniyor; yay, bıçak yarıçapı ve etkin süreler ayar isteyebilir.
3. **Saldırı taahhüdü**: saldırırken serbest hareket alt evreye göre kısılıyor ve silahın kendi adımı oyuncuyu ileri taşıyor. Kite kapanmalı, ama kontrol "ağır" hissedilebilir.
4. **Yoğunluk**: odalar artık 3–4 düşmana küçültülmüyor (Karma 6–10, Kalabalık 10–18). Adalet benzetiminde çizelge kaynaklı sıkışma 0, ama gerçek oyunda kalabalık odalar ayrıca gözlenmeli.
5. **Sayılar**: plan §3 tablosundaki ve paketlerin eklediği bütün sayılar asistan varsayımıdır.

## Play Mode test listesi (124 madde)

Paketlerin bildirdiği, oyuncunun görebileceği davranış değişiklikleri. Tasarım §13.3 kabul tablosuyla birlikte kullanılmalı.

### P1 — Eylem çekirdeği

- [ ] Tampona alinan Parry artik basildigi andaki fare yonune acilir (eskiden eylemin basladigi andaki yon). Saldiri toparlanmasinda erken basip fareyi cevirmeyi dene.
- [ ] Girdi tamponu oncelikli: saldiri toparlanmasinda once Parry sonra sol tik basilirsa Parry ezilmez, pencere acilinca Parry cikar. Dash basilinca, ondan once basilmis saldiri girdisi atilir (beklenmedik Dash+saldiri cikmaz). Parry'den sonra basilan saldiri ise beklemede kalir ve yasal olunca cikar.
- [ ] Bunun disinda gozle gorulur degisiklik beklenmez: zorunlu kilit, Gard ve sonuca bagli bekleme cekirdekte calisiyor ama henuz onlari tetikleyen oyun kodu yok (P2-P5). Parry, Dash, saldiri, Kanli Kabul ve beklemeler V2 gibi davranmali; regresyon kontrolu olarak normal bir oda oyna.
- [ ] Oyun sonu raporunda yeni hata turleri icin etiket ve oneri var; bunlar henuz uretilmedigi icin raporda cikmamali.

### P2 — Oyuncu savunması

- [ ] Parry penceresi 0.18 sn (Insan x1.2), hazirlik 0.03 sn, ilk 0.08 sn Perfect; koni artik ±55 derece (Insan), ±45 (Iblis), silaha gore degisir. Eskiden prefab yuzunden ±14 derecelik dar koni vardi: Parry belirgin bicimde daha kolay tutmali.
- [ ] Kilic koruma yayi gercek sektor kadar ciziliyor; arkadaki/yandaki tehdide Parry tutmaz (yanlis yon): sesli basarisizlik, Stagger pozu, kisa sarsinti, -6 Tempo, 0.60 sn bekleme.
- [ ] Bosa Parry 0.75 sn bekler; normal 0.18, Perfect 0.04 sn. Perfect'ten sonra fareyi baska yone cevirip hemen yeniden Parry basilabilir (pencere acikken bile).
- [ ] Sag tiki basili tutunca pencere kapaninca yonlu Gard (Insan) / Kanli Durus (Iblis) baslar: yavas yurume (x0.40), yon fareyi yavasca izler, gorunen yay tutulan yonu gosterir. Gard hasari tamamen keser, gard kapasitesi tukenir (agir darbeler hizli kirar, kirilinca ~1.2 sn Parry/Gard yok). Gard isabeti Tempo/Karsilik/XP vermez, tok kisa bir duraklama ve geri sekme pozu verir; agir isabette geri itilirsin.
- [ ] Bosa ya da yanlis yon Parry'den sonra tusu basili tutmak bekleme bitene kadar Gard baslatmaz.
- [ ] Kanli Kabul artik fare yonune ve ±45 derece: arkadan gelen darbe tam hasar verir. Perfect zamanlamada (ilk 0.08 sn) hasar sifir ('KUSURSUZ KABUL'); normalde hasarin yarisi. Yer vurusu/patlama gibi alan saldirilari kabul edilmez ve gardlanmaz.
- [ ] Kanli Durus hasarin %55'ini keser, hafif/normal darbede sendelemezsin, agir darbede itilir ve kesilirsin.
- [ ] Parry sonrasi otomatik Riposte hasari/sersemletmesi ve T2/T3 Perfect sok dalgasi yok. Parry'den sonra 1 sn icinde ayni dusmana kendi saldirinla vurursan 'RİPOSTE' (XP) gelir.
- [ ] Mermiler saldiranin o anki konumuna degil geldikleri yonun tersine sekiyor; savurusla parry'lenemez mermi artik geri gonderilmiyor; mermi parry'si EdgeLine bandi olmadan tum koni+menzilde calisiyor.
- [ ] Perfect Parry gardli dusmanda gard kirsa da sersemletir (eskiden sersemletmeyebiliyordu); Perfect sersemlemesi biraz daha uzun.

### P3 — Hareket ve taahhüt

- [ ] S basılıyken düşmana doğru sol tık spamı: oyuncu artık geri kaçamıyor. Hazırlıkta yavaşlıyor (geri girdide çok daha fazla), taahhüt ve darbede duruyor, saldırının kendi adımı onu düşmana doğru 0,45/0,45/0,75 birim (kılıç) taşıyor.
- [ ] Saldırı dışında serbest koşu eskisi kadar hızlı olmalı. Toparlanmada hız kademeli geri geliyor; ağır silahlarda (Büyük Kılıç, Çekiç) toparlanma boyunca belirgin yavaşlık var.
- [ ] Iskada da adım atılıyor. Adım duvarda ve düşman gövdesinde duruyor; uzun mesafeden çekilme olmamalı. Nişan yardımı adımı en çok +0,35 birim uzatıyor.
- [ ] Hazırlıkta fare yönü sınırlı hızla düzeltilebiliyor; taahhütten sonra yön kilitli, arkaya anında dönülmüyor.
- [ ] Hançer üçüncü vuruşta küçük bir geri adım atıyor. Tırpan sağa ve sola kavis çiziyor. Mızrak saplama hamlesi yapıyor. Katana çapraz ilerliyor.
- [ ] Hareket girdisi yokken Dash fare yönüne gidiyor.
- [ ] Dash'in ilk 0,02 sn'sinde dokunulmazlık yok; dokunulmazlık 0,16 sn sürüyor. 'SON AN' (Perfect Dash) yalnız saldırının gerçek teması dokunulmazlık penceresi içindeyken çıkıyor. Saldırı alanından kaçmak normal kaçınma sayılıyor ve 'SON AN!' yazısı çıkmıyor.
- [ ] Dash sırasında saldırı: Dash hareketi kesilip silahın hücum adımına (yaklaşık 1,1–1,6 birim ileri) dönüşüyor.
- [ ] Hançerin atılma vuruşu (DashStrike) artık hareket boyunca dokunulmaz değil.
- [ ] Hazırlıkta Dash veya Parry ile vazgeçilen saldırı Karşılık Gücü tüketmiyor ve AttackStarted'a bağlı perk tetiklemeleri çalışmıyor; bunlar artık taahhüt anında tetikleniyor.
- [ ] İnsan formunda Dash dokunulmazlığı hareket sonunda bitiyor (eskiden ilk kareden başlıyordu). D12 'Son Anda' perk'i pencereyi en fazla hareket sonuna kadar uzatıyor.

### A grubu inceleme düzeltmeleri

- [ ] İnsan Gard: sağ tık sürekli basılıyken gard kırılırsa, kıran isabetin karşılanmayan kısmı can kaybettirir ve düşman vuruşunun sendelemesi uygulanır. Gard kapasite yaklaşık 20'ye dolmadan (kırılmadan yaklaşık 1,8 sn sonra) yeniden açılmaz. Düşük kapasiteyle açılan gard ağır darbede kırılır ve hasarın çoğu geçer.
- [ ] Kanlı Duruş kırılırken de hasar geçer. Kısmi hasarlı Duruş isabetinin sendeleme direnci artık yalnız o darbeye işler: arkadan gelen ikinci düşmanın darbesi seni normal sendeletir.
- [ ] Dash'i dibindeki düşmana ya da duvara at: Dash takıldığı anda dokunulmazlık biter. Bu kısa Dash'te gelen darbe Perfect Dash vermez, hasar verir. Dash+saldırı devrinde pencere aynı kalır.
- [ ] Parry beklemeleri bağlamla değişir. Saldırı toparlanmasından boşa Parry yaklaşık 0,90 sn, Dash içinde boşa Parry yaklaşık 1,20 sn, bekleyişten odaklanmış Parry biraz daha kısa bekler. Hareketli başarılı Parry 0,27 sn (Perfect 0,06 sn) bekler.
- [ ] Önce sağ tık, hemen ardından Shift (Parry sonra Dash): pencere hareketli ölçüye kısalır, bedel Dash-önce sırasıyla aynıdır. Aynısı İblis Kanlı Kabul için de geçerli.
- [ ] Sağ tık basılıyken Parry penceresinde sol tıkladıysan, pencere kapanınca saldırı gerçekten çıkar (Gard'ın altında kaybolmaz) ve Gard'ı keser.
- [ ] İblis Kanlı Kabul: büyük darbeyi kabul etmek küçük darbeden daha çok Tempo ve Karşılık Gücü verir; Perfect Kabul engellenenin tamamını dönüştürür (tavan 16 Tempo).
- [ ] İblis: Kanlı Kabul penceresinde tuzak zehri, patlama ya da kimliksiz parça hasarı artık yarıya inmez ve ödül (Tempo, Karşılık Gücü, XP) vermez.
- [ ] Clash'te güç oranı 0,58 ile 0,85 arası artık sıradan yenilgi; ezici yenilgi 0,58 altı (bu alanı okuyan P5 geldiğinde etkili olur).
- [ ] Parry tepki bağlamının temas yönü artık oyuncudan düşmana doğru (P4 geri itmesi doğru yöne itecek; şu an bu alanı okuyan kod yok).

### P4 — Düşman aktif savunması ve tepkiler

- [ ] (P10 ile güncellendi) Sol tık spamı (aynı hamle ve yön, aralar 0,6 sn'den kısa): Melee 4. saldırıda 'OKUDU' duruşu gösterir, 5. saldırıyı bloklar. Duelist 3. saldırıda 'GARD' gösterir (4. saldırı gardla azalır), 4. saldırıda 'OKUDU' duruşu gösterir, 5. saldırıyı Parry'ler; tempo metronom gibi düzenliyse Perfect Parry de gelir. Warden okunan spamı kalkanla geri teper ve kalkan darbesiyle cezalandırır.
- [ ] (P10 ile güncellendi) Ritmi bozan oyuncu (1,3 sn bekleme, ağır darbe, Vurgu, Dash+saldırı, yön değişimi, araya Parry/Dash/Gard) okunmaz, yani Perfect Parry yemez. Ama savunma kapanmaz: yük birikmeye devam eder ve blok, Parry, sıyrılma ya da zırhlı karşılık yine gelir. Kontrol: düzensiz spam hiç Perfect Parry yemiyor ama sınırsız da geçmiyor.
- [ ] Düşman Parry'sinde oyuncunun saldırısı kesilir: saldırı 0,70 sn, Parry/Gard 0,30 sn, Dash 0,15 sn kilitli ve kombo sıfırlanır. Perfect'te: saldırı 1,0 sn, Parry/Gard 0,55 sn, Dash 0,45 sn, hareket ×0,3. Blokta kılıç geri teper, saldırı 0,35 sn kilitlenir. Kontrol edilecekler: bu sürelerde Dash'in önce açılması, cezalandırma hamlelerinin (riposte, slow_punish, shield_bash, execution_cut, crushing_punish) yalnız bu kilitte gelmesi.
- [ ] Oyuncunun normal Parry'si Berserker'in chain1/chain2 ve Duelist'in double zincirini kesmez: gard baskısı, 'ZİNCİR SÜRÜYOR' yazısı, sonraki adım zayıf iner. Perfect Parry keser. Diğer saldırılarda Parry sonrası düşman hamleye özgü süre kadar sarsılır ve hemen yeniden saldırmaz (karar gecikmesi); Melee geri çekilir, Warden'ın kalkanı bir süre iner.
- [ ] Hafif vuruşlar taahhüt etmiş düşmanı artık irkiltmez; ilk irkilmeden sonra 0,9 sn yeni hafif irkilme yok. Düşmanlar spam altında karşılık verebilmeli.
- [ ] Gardın emdiği (kırılmayan) darbe isabet Tempo'su vermez.
- [ ] Assassin okunan spamda yana sıyrılır (görünür atılma izi). Berserker zırhlı karşılık hamlesine geçer: hazırlıkta zırhlı, uyarılı ağır kesik.
- [ ] Düşmanlar daha yakından saldırır (kesik menzili erişimin %92'si) ve daha yavaş döner: Melee 220°/sn, Duelist 280°/sn, Assassin 340°/sn, Berserker 170°/sn, toparlanmada daha yavaş. Warden kalkanı 110°/sn döner, arkaya geçen oyuncuya 0,35 sn gecikmeyle döner. Yan ve arkadan saldırı savunulmaz.
- [ ] (P10 ile güncellendi) Duelist'in pasif gardı artık her zaman kalkık değil, yalnız baskıyı fark edince kalkar: düzenli ritimde okumayla, düzensiz spamda üçüncü vuruş civarında yükle. Kalkışı 'GARD' yazısı ve halkayla görünür; ilk iki vuruş ve gardı kaldıran vuruş gardsız iner. Elit Duelist Gard Borcu daha yavaş dolabilir.

### P5 — Clash V3

- [ ] Dusman uyarisinin son aninda govdesine vurmak artik Clash degil, normal vurustur (rakip bloklayabilir, Parry'leyebilir). Clash yalniz iki kilic gercekten carpisinca olur.
- [ ] Clash yasanirken gelen baska dusman vurusu ya da mermi artik hasar verir (0.2 sn genel dokunulmazlik kalkti); yalniz carpisilan rakibin vurusu kisa sure hasar vermez.
- [ ] Ezici zafer rakibin zincirini zirhli olsa da keser (kisa karar gecikmesiyle). Zaferde oyuncu sendelemeden savurusunu surdurur.
- [ ] Dengeli Clash'te saldiri kesilir; Parry/Gard/Dash hemen basilabilir, yeni saldiri yaklasik 0.12 sn sonra.
- [ ] Yenilgide oyuncu geri teper; saldiri 0.60, Parry/Gard 0.25, Dash 0.20 sn kilitli kalir, kombo sifirlanir ve rakibin bicagi devam edip degebilir. Ezici yenilgide ('EZİLDİN!') saldiri 1.0, Parry/Gard/Dash 0.6 sn kilitli kalir ve darbe hemen iner.
- [ ] Ayni dusmanla art arda kazanilan Clash'ler momentumu artirir (sonraki carpisma daha guclu, popup'ta 'x2' gibi zincir sayaci). Zincir yalniz yeni bir saldiriyla ilerler. Dusman da momentum kazanir: kaybettikce o dusmana karsi Clash zorlasir ve ceza uzar. Momentum 2.5 sn temassizliktan sonra soner; o dusmana basarili Parry dusmanin momentumunu azaltir; dusman olunce sifirlanir.
- [ ] Karsilik Gucu: Parry ile birikmis karsilik vurusu gard baskisini, Clash ile birikmis olan denge hasarini, Kanli Kabul ile birikmis olan can hasarini artirir. Cogunlukla Dash ile birikmis karsilik vurusu ilk hedefin blok/Parry'sini delip gecer. Ayni dusmana karsi tekrarlanan savunmalar havuzu giderek daha az doldurur.
- [ ] Darbe hissi: kaybedilen Clash'te kamera oyuncuya dogru tepip hafif kalir, ezici yenilgi agir hissedilir, zafer Perfect Parry'den belirgin olur. Yenilgilerde de kahraman ve dusman animasyon tepkisi oynar (kazanan darbeyi surdurur).

### P6 — Arketip repertuvarı, Assassin, elitler

- [ ] Assassin konumlanırken neredeyse görünmez (soluk gölge ve gözler). Saldırı hazırlığında önce yarı saydam bir siluet ve bir hışırtı sesi, hazırlığın ortasından sonra tam görünür; ardından atılıp bıçağı gövde varınca savuruyor. Toparlanmada ve kısa bir süre sonrasında açık kalıyor, sonra geri çekilip yeniden gizleniyor.
- [ ] Assassin'i Parry'leyince bir süre görünür kalıyor (Perfect'te 'GİZLİLİK BOZULDU' ve daha uzun süre), Perfect atılmayı kesiyor. Odada yalnız Assassin'ler ya da en çok 3 düşman kalınca gölgesi belirgin görünüyor.
- [ ] Assassin atılması halkadan gelip yakına vardıktan sonra vuruyor: ıskalayan ya da uzaktan anında vuran saplama olmamalı, yönlü Parry ve Clash atılmanın kendisinde çalışmalı.
- [ ] Melee zaman zaman dikey kesik, kısa blok duruşu (bu duruşta önden hafif vurular bloklanıyor, ağır darbe deliyor) ve geri adım kullanıyor.
- [ ] Duelist çift kesikten sonra üçüncü bir kesik indiriyor; ilk iki darbe normal Parry'de zinciri kesmiyor, Perfect ya da son darbenin Parry'si kesiyor.
- [ ] Warden ağır kesik, geniş süpürme ve uzaktan kalkan hücumu yapıyor (hücum parry'lenmez, gardlanmaz; kaçınılmalı). Kalkan duvarı duruşu var. Önden gelen ezme artık yalnız oyuncu bloklanıp geri tepince geliyor.
- [ ] Berserker zinciri daha yavaş hazırlanıyor ama ağır; geniş süpürme ve uzaktan sıçrayıp ezme yapıyor (yerdeki iniş dairesinden çıkmak gerekiyor). Ağır ama parry'lenebilen saldırılar artık kızıl uyarı göstermiyor; kızıl yalnız savuşturulamaz ya da alan saldırısında.
- [ ] Elit Melee daha uzun disiplinli blok tutuyor, bloklayınca karşılık saplaması ve ağır bitiriş indiriyor; ikili kombosu üçlü.
- [ ] Elit Duelist Parry duruşuna giriyor; bu duruşa saldırınca Parry'lenip hızlı bir karşılık ikilisi yeniyor.
- [ ] Elit Assassin sahte atılmayla başlayıp çift atılma zinciri yapıyor. Elit Warden kalkan darbesinden ağır yarmaya geçiyor.
- [ ] Elit Berserker isabet aldıkça, zinciri Parry'ye dayandıkça ya da Clash kazandıkça 'ÖFKE' alıyor ve üçlü öfke zinciri indiriyor; Perfect Parry ya da kırılma öfkeyi söndürüyor.
- [ ] ForceElite ya da ChanceBased girdilerde profil yoksa düşman yine elit doğuyor. Düello odası artık profilsiz adaylarla da çıkabiliyor (2. odadan sonra %8).

### B grubu inceleme düzeltmeleri

- [ ] Bloklanan ya da kalkanla karşılanan saldırı (Melee basic_guard, Warden ön kalkanı, okumaya dayalı blok) artık şunları vermiyor: Savunma Bütçesi ilerlemesi, İblis kalp adımı, Riposte/açıklık XP'si, Vurgu/kalıp ödülü ve isabet darbe hissi. Yalnız blok cezası ve hafif blok geri bildirimi geliyor. Bloklanan Vurgu kalıbı tamamlamıyor.
- [ ] Düşman Parry ya da Perfect Parry yapınca savunmanın hitstop ve sarsıntısı (özellikle Perfect'in ağır hissi) artık görünüyor. Run raporunda 'Boşa saldırı' yazılmıyor, Virtuoso, zincir ve Rift gibi ıska perk'leri tetiklenmiyor.
- [ ] Duruş savunmaları (basic_guard, disciplined_guard, shield_wall, parry_stance) duruş görünmeden önce ya da göründükten sonraki 0,2 sn içinde taahhüt edilen saldırıyı karşılamıyor. Duruşu görüp yine saldırırsan karşılanıyorsun.
- [ ] Elit Berserker'ın rage_cleave_1'i Perfect Parry'lenince zincir sürüyor ama öfke sönüyor (eskiden +1 birikiyordu).
- [ ] Dash'le kaçınmaktan gelen Karşılık Gücü açıklığı yalnız kaçınılan rakibe karşı işliyor. Başka bir rakibin (örneğin parry_stance'teki Duelist) duruşu normal çalışıyor.
- [ ] Duelist mor Parry duruşunu gösterdikten sonra okuma yükselirse kırmızı Perfect duruşunu yeniden gösteriyor. Hiç gösterilmemiş bir Perfect Parry yok.
- [ ] Hızlı hafif seri ya da MultiHit, düşük poise'lu düşmanı sürekli sersem tutamıyor: sendeleme 0,9 sn bağışıklık içinde hafif vuruşla uzamıyor. Ağır vuruş her zaman uzatıyor.
- [ ] Koruduğu müttefik ölüp gözü dönen Warden, arkaya geçen oyuncuya gecikmesiz dönüyor ve toparlanmada daha hızlı dönüyor.
- [ ] Sadece NormalOnly girdisi olan odalarda arketip varsayılan elit düellosu artık oluşmuyor.
- [ ] Kare takılmasında Assassin execution_cut, dash_chain ve leap_slam gibi atılma öncülü saldırılar savuruşu kaybetmiyor.

### P7 — Direktör, adalet, yoğunluk

- [ ] Odalar daha kalabalık: normal oda dalga başına 6–10 düşman (Kolay ilk dalga 6, Zor sonraki dalga 10), en çok 2 dalga. Elit oda ve boss öncesi dalga 3–5. Nadir kalabalık dalga 10–18 düşman ve bunlar zayıf (can x0.8, hasar x0.9). Normal düşmanlardaki x1.3 can telafisi kalktı.
- [ ] Aynı anda daha çok düşman saldırabilir (normal odada 3 basit saldırgan). Ağır ya da alan saldırısı başka yönden gelen tehditle örtüşürse daha pahalı; iki ağır/alan saldırısı aynı anda neredeyse hiç başlamamalı.
- [ ] Parry sonrası düşmanlar V2'deki gibi uzun beklemiyor: başarılı Parry'den yaklaşık 0,2–0,3 sn sonra yeni saldırı gelebilir. Farklı yönlerden yakın zamanlı saldırılar okunur biçimde mümkün.
- [ ] Düşman Perfect Parry'si / Clash yenilgisi / kırılan gard kilidi sırasında ikinci bir düşman cevapsız darbe başlatmamalı. Yalnız cezalandırma hamlesi (riposte, shield_bash, punish, execution_cut vb.) kilit içinde vurabilir; aynı anda iki cezalandırıcı olmamalı.
- [ ] Caster, Deadeye, Dasher ve boss artık sınırsız saldırmıyor: kapasite doluyken bekleyebilirler. Yakın mesafeden kısa uçuşlu mermiler yakın dövüş darbeleriyle çakışacak şekilde zamanlanmamalı.
- [ ] Düşmanlar rol alıyor: en yakın yakın dövüşçü önden bastırıyor; diğerleri yandan (yaklaşık 100°) açı alıyor; fazlası ve Assassin/Dasher orta mesafede açıklık (toparlanma, kilit) bekleyip giriyor; Resonator/WardenLinker destekliyor. Bunlar kaçış yolunu kapatmamalı.
- [ ] Kalabalık odada düşman başına altın azalır (oda toplamı aynı); küçültülen dalgada T2+ öldürme Overdrive XP'si artar (oda toplamı korunur).

### P8 — Boss V3

- [ ] Bossa aynı ritimle (eşit aralık, aynı hamle, aynı yön) vurunca boss okuyor: önce 'OKUDU' duruşu görünüyor, sonraki vuruşlar kimliğine göre bloklanıyor ya da Parry'leniyor. Heroine ve DemonKing blok + Parry + Perfect, İnsan gölgesi Parry + Perfect + sıyrılma, BüyükŞeytan ve Yankı yalnız blok, İblis gölgesi geç Parry yapıyor. (P10 ile güncellendi) Ritmi bozan (bekleme, ağır vuruş, Vurgu, yön değişimi) okunmuyor, Perfect Parry gelmiyor. Ama yük dolunca kimliğine göre blok ya da Parry yine geliyor (teknik/disiplinli yükte 0,85'te, İblis gölgesi 0,90'da Parry). Faz geçişi arasında vurmak yükü doldurmuyor.
- [ ] Boss saldırısı ya da zinciri bittikten hemen sonra kısa bir açık pencere var (ıskalayınca daha uzun ve 'AÇIK' yazısı çıkıyor). Bu pencerede ve kendi zincirinin adımları arasında boss savunmuyor.
- [ ] Boss bloklayınca ya da Parry'leyince, oyuncu görünür ceza kilidindeyken 'KARŞILIK!' uyarılı boss_riposte gelebiliyor.
- [ ] Normal Parry boss kombosunu ve hafif zincirini artık kesmiyor ('ZİNCİR SÜRÜYOR'): gard baskısı uygulanıyor, kalan adımlar zayıflıyor. Perfect Parry kesiyor. Heroine'in ağır zincirinde ilk vuruş Perfect'te bile sürüyor, ikinci vuruşu Parry'lemek zinciri kesiyor.
- [ ] Zincirler oyuncunun cevabına göre dallanıyor: Gard tutana ağır kızıl bitiriş, ritimle Parry'leyene gecikmeli adım, Dash'le uzaklaşana atılma adımı, Clash'i kaybeden boss zinciri bırakıyor.
- [ ] İnsan gölgesinin Adım'ı artık dokunulmaz değil ve saldırı başlar başlamaz rastgele tetiklenmiyor: okununca görünür yan sıyrılma yapıyor, vurulabiliyor.
- [ ] Boss gard duruşu, duruş göründükten sonra taahhüt edilen hafif/normal vuruşu bloklayıp oyuncuyu geri tepiyor; ağır vuruş duruşu deliyor. Gard kırılması bossu artık 0,8 sn sersemletmiyor, yalnız savunmasını açıyor.
- [ ] Gard kırıkken denge kırılırsa (ya da tersi) 'ÇİFTE KIRILMA!': boss yaklaşık 2,4 sn açık kalıyor ve bu sürede fazla hasar alıyor. Ard arda Parry/Clash kesmeleri giderek kısalıyor.
- [ ] Eski iki fazlı bosslar 2. faza can %50'nin yanı sıra 1. fazda gardı 3 kez kırılınca da geçebiliyor. Faz geçişinde aşama yazısı numaralı.
- [ ] Boss arkasına geçen oyuncuya anında dönmüyor (0,1–0,25 sn gecikme). Uzun atılma (dash) yalnız gerçek erişim mesafesinden başlıyor. Gard karşılığı ve hızlı zincir adımları daha kısa atılıyor.
- [ ] Boss çağırması oda dolu (6 canlı düşman) ise yapılmıyor ya da daha az destekçi çağrılıyor; doğma noktası oda içinde olmalı.

### P9 — Ekonomi, Ölçü, Nabız, XP, perk uyarlaması

- [ ] Aynı düşmanın aynı hamlesini art arda Parry'lemek giderek daha az Tempo verir (12 → 7,2 → 3,6 → 1,2); 4 sn ara verilince ödül bir basamak geri gelir. Farklı düşman, farklı hamle ya da farklı savunma türü (Dash, Clash) tam ödül verir.
- [ ] Savunma Tempo havuzu odadaki düşman sayısıyla büyür (30 + 4 × düşman, boss +30). Kalabalık odada ve boss'ta savunma Tempo'su daha geç tükenir; yeni dalga havuzu tazeler.
- [ ] Parry gard baskısıyla kırılan gard bütçeyi eskisi gibi tam yenilemez (azaltılmış, düşman başına en çok 2 kez).
- [ ] Düşman saldırını Parry'lerse -4, Perfect Parry'lerse -8 Tempo; ezici Clash yenilgisi -6, kırılan gard -4. Blok Tempo götürmez. Ceza kilidi süresince Tempo etkisiz bekleme hızında düşmez.
- [ ] Hazırlıkta Dash/Parry ile vazgeçilen saldırının V notası Ölçü'den silinir; vurgu tetiklenmişse kalıp geri gelir. Kontrol: notalar HUD'da geri dönüyor mu?
- [ ] Ceza kilidi, Dash/Parry toparlanması gibi zorunlu beklemeler artık Es sayılmaz: kilit bitip saldırı yasal olunca Es penceresi açılır.
- [ ] Düşmanın Perfect Parry'si, ezici Clash yenilgisi, kırılan gard ve savunulmamış ağır darbe Ölçü kalıbını siler ve 'Bozulan ölçü kalıbı' raporlanır. Normal düşman Parry'si ve blok silmez.
- [ ] İnsan Kalbi Kanlı Kabul ve dengeli Clash'ten ilerlemez. Arka arkaya farklı eylemler (örn. Parry hemen ardından Dash) artık ikisi de adım atar; tek Parry penceresinin iki tehdidi tek adımdır.
- [ ] XP: aynı düşmanın aynı hamlesine karşı Parry XP'si 3. olaydan itibaren azalır (boss'ta da). Manuel Riposte Parry ağacına +8 verir. Düşmana Parry'lenmek Cadence -2, Perfect Parry'lenmek -3.
- [ ] Boşa ya da yanlış yöne Parry ve Kanlı Kabul'ün uzun beklemesi perk ve özlerle (I16 Parry iadesi dahil) kısalmaz. P03/P13 yalnız başarılı savunmanın toparlanmasını kısaltır.
- [ ] Azim (H23, H26), Çelik P24, P02, Kemik Kabuk I23 ve Siper özü I15 ceza kilitlerini en çok %40 kısaltır; kilit hiç silinmez. Kontrol: H23 ile Perfect Parry'lendikten sonra saldırı kilidi yaklaşık 0,6 sn olmalı.
- [ ] P05 artık Parry'de düşmanın gardına ek baskı uygular (gard yüzdesi daha hızlı düşmeli); Clash dengesi eskisi gibi.
- [ ] P14 Ayna Kırığı Kanlı Kabul yolunda yalnız Perfect Kabul'de oluşur.
- [ ] İnsan formunda Parry penceresi 0,216 sn'den tablodaki 0,18 sn'ye indi; Dash dokunulmazlığı 0,2'den 0,16 sn'ye indi. Kontrol: İnsan Parry'si zor mu geliyor?
- [ ] T3'te Parry penceresi artık daralmıyor (eskiden 0,12 sn ve Perfect 0,053 sn idi); her kademede 0,18 / 0,08 sn.
- [ ] Run raporunda 'Manuel karşılık (Riposte)' ve 'Gardla karşılama' sayıları görünür; Bozulan ölçü kalıbı önerisi yeni nedenleri anlatır.

### C grubu inceleme düzeltmeleri

- [ ] Boss dallanan zinciri erken bitince ya da dal adımı yeniden sorulunca, hemen ardından gelen savuşturulamaz darbeler (Deadeye oku, Berserker ağırı) oyuncunun Dash'i bekleme süresindeyse ertelenir.
- [ ] Zincirin 2. ve sonraki adımları bütçede zincir (orta) maliyetini korur. Bir düşman zincir atarken başka bir yönden ikinci zincir ya da özel tehdit daha geç girer; kalabalıkta eşzamanlı tehdit biraz azalabilir.
- [ ] Menzilliler (Caster/Deadeye) art arda ateş ederken, uzun bekleyen yakın dövüşçü en geç aç bekleme süresi (StarvationSeconds) dolunca saldırır.
- [ ] Çatlak Ayna ile form değişince düşmanların adalet modeli (Parry ya da Kanlı Kabul) aynı karede güncellenir.
- [ ] Ölçü: zorla verilen vurgu (SwordRhythmKit) sırada iken saldırıyı hazırlıkta Dash/Parry ile iptal etmek vurguyu kaybettirmez; sonraki gerçek saldırı vurgu olur.
- [ ] Gard tutup zayıf bir düşmanın darbesini karşılamak artık Duelist gibi öteki okuyucuların ritim okumasını ve duruşunu silmez; yalnız gardlanan düşmanınki sıfırlanır.
- [ ] Plandan geç başlayan zincir adımı (bütçe reddi, kare kayması), kaymış hali savunulamaz oluyorsa yeniden sorulur ve gerekirse kısa bekler. Zincir içi duraksama biraz artabilir (benzetimde en çok 0.9 sn); karşılığında hatasız oyuncunun cevapsız kalması bitti.
- [ ] Karma düşmanın (Dasher) menzilli atışı, yakın dövüş saldırgan yerleri doluyken yedek hamle olarak süzülmez; ağır olmayan zincir hamleleri de ağır aralığı yüzünden elenmez.
- [ ] İnsan Gölgesi bossunun sıyrılma eşiği yeni v3SlipThreshold alanından okunur (varsayılan 0.59, davranış aynı). Inspector'da ayarlanabilir.

### P10 — Saldırı Baskısı: Yük + Okuma (inceleme düzeltmeleriyle)

- [ ] Savunmadan sonra nefes: düşman bir vuruşu karşılayınca sonraki vuruş temiz iner. Duruş yeniden görünebilir ama o vuruşu karşılamaz; Duelist'in gardı da iner ve 'GARD' ile yeniden kalkar.
- [ ] Düşmanın yanından ya da arkasından gelen vuruşlar yük yazmaz: yan/arka açıdan sürekli vuran oyuncuya duruş gelmez.
- [ ] Bekleme yükü söndürür: 1,5 sn bekleme bir vuruştan fazlasını siler; 3 sn beklemeli üçlü seri (vur-kaç) Melee'ye ve Duelist'e karşılanmaz.
- [ ] Çeşit: her vuruşta farklı hamle (son üçte olmayan) ya da belirgin farklı açı (40°'den fazla) yükü daha yavaş doldurur. Aynı hızda çeşitli oynayan oyuncu daha seyrek, ama yine savunma yer. Üçlü kombo döngüsü (A-B-C-A-B-C) aynı hamle sayılır.
- [ ] Açıklık gerçek: gard ya da denge kırıkken, sendelemede, düşmanın kendi saldırısı ve toparlanması sırasında ve boss faz arasında vurulan vuruşlar yükü doldurmaz. Açıklıktan çıkan düşman ilk vuruşa sıyrılma ya da zırhlı karşılık başlatmaz.
- [ ] Oyuncunun normal Parry'sinden sonra düşmanın yükü yarıya iner, sıfırlanmaz: Melee yaklaşık iki vuruş sonra yeniden duruş gösterir. Perfect Parry ile gard ya da denge kırılması yükü sıfırlar.
- [ ] Kalabalık odada Berserker zırhlı karşılığı başlatamazsa (saldırı bütçesi dolu) 'ZIRHLANDI' yazısıyla zırhlı duruşa geçer: hasarı azaltır, kısa sendelemeye dayanır, vurmaz.

## Yapılmayanlar ve sınırlar

### P1 — Eylem çekirdeği

- Gard/Kanli Durus icin sag tik basili tutma ve birakma girdisi (PlayerInputActions ve PlayerController.OnParry) ile Gard isabetinin hasar yoluna baglanmasi (ThreatBridge.ApplyHit -> Defend(Guarded) + AbsorbGuardHit) yapilmadi; plan bunlari P2'ye veriyor. Cekirdek API ve surucu yurutucusu (Request(Guard), ReleaseGuard, AbsorbGuardHit) hazir, oyunda henuz Guard isteyen kod yok.
- SetOutcomeCooldown, AllowRepeat ve ApplyPunish'i oyunda cagiran uretici yok: Parry sonuc sinifi P2, dusman blok/Parry cezasi P4, Clash cezasi P5. ParrySystem hala V2 baglam bekleme yolunda. Resolver bu kurallari her istekte uyguluyor ve hareket kilidi PlayerController'a bagli, ama hicbir sey kilit yazmadikca oyunda gorunmez.
- Saldiri ve Kanli Kabul yurutuculeri komut anindaki nisani henuz kullanmiyor (yalniz Parry kullaniyor); PlayerActionDriver.CommandAim P2/P3 icin hazir. AttackCancelled olgusunun ureticisi ve AttackStarted'in taahhude tasinmasi P3.
- Yeni animasyon/asset gerekmedi; Gard'in gorsel durusu yok (P2).

### P2 — Oyuncu savunması

- Gard / Kanli Durus icin ozel tutma klibi yok: Gard basinda Controller'in mevcut Parry pozu tetikleniyor, isabet/yanlis yon/kirilma/bosa icin CombatAnimationPlayer prosedurel pozlari kullaniliyor. Yeni klip asset gerektirir.
- ParryReactionContext'in hamleye ozgu uygulamasi (normal Parry'nin gard baskisini EnemyDefenseController'a uygulamak, akiskan zincirin surmesi, IParryReactive arketip tepkileri) plan geregi P4'te; burada yalniz veri tasiniyor ve varsayilan tepki calisiyor.
- StrikeFairness/CombatDirector savunma modeli hala V2 hazirlik (parryStartup 0.10) ve baglam carpanli bekleme varsayiyor; sonuca bagli beklemelerin adalet modeline islenmesi P7 kapsami.
- Kanli Kabul olgu buyuklugu (donusen hasar) Tempo/Karsilik Gucu miktarina henuz donusmuyor (sabit kazanc); P5/P9.

### P3 — Hareket ve taahhüt

- Yeni klip veya animasyon üretilmedi. Saldırı yürümesi, yanal kavis, geri adım ve hücum adımı mevcut kliplerle ve prosedürel yer değiştirmeyle çalışıyor; silah türüne özgü yürüme ve hücum animasyonları ayrı asset işi.
- StrikeFairness (dashCover=0,12) yeni Dash evrelerine göre yeniden ayarlanmadı. Plan bunu P7'ye bırakıyor; mevcut model temkinli tarafta.

### P4 — Düşman aktif savunması ve tepkiler

- Yeni klip ya da animasyon yok: savunma duruşu, blok, Parry, geri sekme ve sarsılma mevcut prosedürel tepki pozlarıyla (Bind, RecoilBack, FollowThrough, BladeUp, Stagger), EnemyStateFeedback halkası ve kısa yazıyla gösteriliyor. Ayrı blok/Parry klibi asset gerektirir.
- Assassin'de Perfect Parry'nin gizliliği geçici bozması ve atılma/gizlilik katmanları P6 kapsamında bırakıldı; P4'te yalnız sendelemede tam görünürlük (mevcut) ve atılmanın kesilmesi var.
- Kontrol direnci istisnalarının (Azim, Çelik vb.) düşman ceza kilidine resist01 olarak bağlanması ve düşman Parry'sinin Ölçü, XP ve Tempo etkileri P9'a bırakıldı (olgular yayımlanıyor).
- Gerçek erişimin animasyondan türetilmesi yapılmadı (veri yok); hamlenin başlama mesafesi mevcut reach verisine göre kısıtlandı.

### P5 — Clash V3

- Bant basina ayri Clash sesi (zafer/yenilgi/ezici) yeni ses varligi gerektiriyor; tum bantlar eski PlayerParry sesini kullaniyor. Gorsel ayrim yalniz mevcut klipler, prosedurel pozlar (ClashChoreography bant esleme) ve kivilcim/popup ile yapildi; Clash'e ozgu yeni klip yok.
- Gercek bicak teması, takas ertelemesi, dokunulmazligin kalkmasi ve sonuc etkileri (MonoBehaviour yolu) yalniz Play Mode'da dogrulanabilir; harness yalniz saf kurallari sinar. Kod haritasinin uyardigi gibi Clash sikligi belirgin dusecek; yay, bicak yaricapi ve etkin sureler oynanarak ayarlanmali (bu pakette dokunulmadi).
- Mesafeye bagli 'Dash ile ayrilma' hizli sonmesi eklenmedi; yalniz plandaki 2.5 sn temassizlik ve 0.5/sn sonme var.

### P6 — Arketip repertuvarı, Assassin, elitler

- Yeni hamleler için klip ya da animasyon üretilmedi: mevcut hareket şekilleri (yatay, dikey, saplama, ezme, kalkan) ve prosedürel duruşlar kullanılıyor. leap_slam'de gerçek bir havada yay ya da sıçrama klibi yok; gövde atılma klibi ve iziyle yerde kayıyor, iniş dairesi uyarısı gerçek.
- Assassin silueti mevcut gölge malzemesinin opaklık artışıyla yapıldı; ayrı bir siluet shader'ı ya da özgün ses yok (yeni sanat ve ses üretimi bu dalganın kapsamı dışında).
- Duelist üçlüsü, Berserker ve öfke zincirleri için StrikeFairness'ın Parry'de süren zinciri ayrı modellemesi yapılmadı (P7).

### P7 — Direktör, adalet, yoğunluk

- Savunulabilirlik tam garanti değil. OD-3 benzetiminde (geri dönemeyen hatasız oyuncu, 40 tohum) kuralla hâlâ çok nadir sıkışma var: inen darbelerin en çok ~%0,26'sı (örnek: formsuz karma oda 9/2662, boss+destek 6/3515; Iblis'te 2–3). Kural bunu 50–700 kat azaltıyor. Kalanın nedeni: çözücü ayrık zaman adayları arıyor ve bayraklı benzetim oyuncusunun bazı seçimleri bu adaylarla çakışıyor. Daha geniş aday denemeleri (en erken Dash, en erken Parry) gerçek ActionResolver replay'ini bozduğu için geri alındı. Play Mode'da kalabalık ve karma odalarda gözlenmeli.
- P8 kapsamındaki boss davranışı (açık / savunmaya hazır / taahhütlü durumlar, dallanan zincirler) yapılmadı. Boss yalnız bütçede Priority kiraya geçti.
- Mermi uçuş süresi atış anındaki mesafeyle tahmin ediliyor. Oyuncu hareketi ve yelpaze/halka biçimi modellenmiyor (yelpaze tek darbe sayılıyor). Boss mermi hızı için varsayılan 9 kullanılıyor (BossProjectile hızı okunmuyor; temkinli taraf).
- Yeni animasyon/asset gerekmedi. Roller mevcut hareket ve konumlanmayla çalışıyor.

### P8 — Boss V3

- Yeni klip ya da animasyon üretilmedi (plan bölüm 0). Durum geri bildirimi mevcut popup'lar ('OKUDU', 'AÇIK', 'ÇİFTE KIRILMA!', 'ZİNCİR SÜRÜYOR') ve P4/P6 prosedürel duruş pozlarıyla veriliyor. Dal adımları (_lunge, _delay), boss_riposte ve boss_backstep mevcut hareket şekillerini (Lunge, Overhead, Thrust, açılı atılma) kullanıyor.
- Çifte kırılmanın 'özel bitiriş potansiyeli' yalnız mekanik olarak var: uzun açıklık ve ×1,25 hasar. Ayrı bir bitiriş/infaz animasyonu ya da girdisi yok, asset ve ayrı karar gerektirir.
- Ayna Boss kalıcı hafızası kapsam dışı (plan bölüm 0). Ayna bossun mevcut yankı kombosu doğrusal dizisini koruyor; dallanan tablo yalnız kombo ve zincir ailelerinde.

### P9 — Ekonomi, Ölçü, Nabız, XP, perk uyarlaması

- Plan §5'teki dalga sonu oynanış test listesinin combat-v3-dalgasi.md'ye yazılması P9 maddesi değil; yazılmadı. Oynanışta değişenler gameplayChanges alanında.
- Hiçbir şey Unity Play Mode'da sınanmadı. Kanıt yalnız derleme ve saf mantık testleri. Calisma katmani baglantilari (TempoManager, ComboPatternTracker, PulseRingController, PlayerCombat/PlayerActionDriver ceza yollari) oyunda dogrulanmadi.

## İnceleme bulguları ve düzeltmeler

### A grubu incelemesi (12 bulgu)

İnceleme bulguları P1-P3'e karşı doğrulanıp düzeltildi. Son durum: compile-check iki derlemede 0 hata, OverhaulHarness PASS=3699 FAIL=0, OmurgaHarness PASS=432 FAIL=0.
#1 düzeltildi. Gardı kıran isabet artık karşılanmayan kısmı hasar olarak geçiriyor. Oran tüketimi aşan kısım bölü tüketim: boş gardla tam hasar, 40 kapasiteye 50'lik darbede %20. Kanlı Duruş'ta karşılanan kısmın ancak %55'i engelleniyor. Kıran isabet sendeleme direnci vermiyor. Bunlar için PlayerGuardRules.ApplyBreak ve ThreatRecord.guardBroke/guardBreakDamage01 eklendi; PlayerCombat oranı ham hasara uyguluyor. Ayrıca yeni guardMinStartCapacity (20) alanı geldi: gard kırıldıktan sonra basılı tutulan tuş, gerçek dolum olmadan Gard'ı yeniden açamıyor (PlayerGuardRules.CanStart).
#2 düzeltildi. Erken biten Dash'in (duvar, gövde, çözücünün kesmesi, dış kilit) dokunulmazlığı artık hareketle bitiyor (AttackMotionMath.TruncateDashInvulnerability). Pencere yalnız ConvertDashToCharge'da korunuyor.
#3 düzeltildi. SetOutcomeCooldown bağlam çarpanını (Odaklanmış 0,8, Geçiş 1,2, Birleşik 1,6; sonradan katılan Dash dahil) artık silmiyor, ayrı saklanan değerle çarpıyor. Hareketli başarıda tablodaki ×1,5, Birleşik çarpanının yerine geçiyor (aynı bedel iki kez alınmıyor).
#4 düzeltildi. Kanlı Duruş sendeleme direnci artık yalnız karşılanan tehdidin aynı karedeki sendelemesine işliyor (tehdit kimliği, kare ve ThreatBridge.LastAppliedThreatId). Yalnız kısmi hasarlı Duruş isabetinde kuruluyor; İnsan tam bloğunda kurulmuyor.
#5 düzeltildi. ParryReactionContext.contactDirection'a artık işaret çevrilmeden oyuncudan düşmana yönü gidiyor.
#6 düzeltildi. crushedBelowV3 0,58 oldu (plan tablosu); harness doğrulaması güncellendi.
#7 düzeltildi. Hareketli Parry ve Kanlı Kabul bedeli artık girdi sırasına bağlı değil. Bedel ActionResolver.CombinedWith ile okunuyor. Pencere açıkken Dash katılırsa açık pencere ×0,85'e kısalıyor: ParrySystem'de zamanlayıcıdan, HeroFormController'da yeni ShortenActive ile. Birleşik bedel #3 düzeltmesiyle korunuyor.
#8 düzeltildi. Sağ tık basılıyken kendiliğinden başlayan Gard artık yeni ActionResolver.RequestHoldChain yolundan geçiyor. Bu yol, basıştan sonra tampona alınmış saldırı/Dash girdisini silmiyor; tampondaki saldırı yasal olunca Gard'ı kesiyor.
#9 düzeltildi. Kanlı Kabul Tempo'su ve Karşılık Gücü artık olgunun büyüklüğünden (dönüşen hasar) geliyor. Tavanlı yeni alanlar kullanılıyor: bloodAcceptTempoPerConvertedV3/CapV3, bloodAcceptCounterPerConvertedV3/CapV3. Abone yolları DefenseBudget.BaseGain(fact) ve CounterPower.AddDefense(fact). bloodAcceptConvert01 artık oyunda etkili.
#10 düzeltildi. Tehdit kimliği olmayan hasar Kanlı Kabul penceresinde artık kabul edilmiyor: tam hasar, BloodAccept olgusu yok. Kullanılmayan unidentifiedRewarded kaldırıldı; PlayerCombat'taki zincir kontrolünün eski yolu temizlendi.
#11 düzeltildi (#1 ile aynı kök neden; aynı değişiklik çözüyor).
#12 düzeltildi (#6 ile aynı bulgu).
Yeni harness grubu "V3-P2-10 Inceleme" ve V3-2'ye eklenen vakalar şunları sınıyor: kırılmada hasar geçişi, sürekli sağ tık senaryosu ve CanStart, tutma zincirinin tamponu koruması, Kanlı Kabul dönüşümüyle ölçekleme, Dash penceresinin kesilmesi, geçişte ve birleşikte boşa beklemesi, ters girdi sırası, ShortenActive ve LateMovingWindowDelta. V2 davranışını kodlayan 9 bekleme testi V3 kuralına göre yeniden yazıldı.

Düzeltme sırasındaki varsayımlar:

- #1/#11: Kıran isabette geçen hasar oranı, tüketimi aşan kısım bölü tüketim (overflow/cost). Kapasite tüketimi tam karşılıyorsa (önce == tüketim) gard kırılır ama hasar geçmez. Kanlı Duruş'ta karşılanan kısmın ancak %55'i engellenir. Bu oran ham hasara doğrudan uygulanır, %75 azaltma tavanına girmez; çünkü bir azaltma değil, gardın örtmediği pay.
- #1/#11: Gard başlatma alt sınırı guardMinStartCapacity = 20 (yeni alan, kod varsayılanı; asistan varsayımı). Kırılmadan sonra 1,2 sn gecikme ve 35/sn dolumla tuş basılı tutulursa Gard yaklaşık 1,77 sn sonra yeniden açılıyor.
- #3/#7: Bağlam çarpanı her sonuç beklemesinde korunuyor. Odaklanmış savunmada bu, beklemeyi tablonun altına indiriyor (örnek: boşa 0,75 × 0,8 = 0,60). Hareketli başarıda tablodaki ×1,5, Birleşik ×1,6'nın yerine geçiyor ve çarpım uygulanmıyor (0,18 × 1,5 = 0,27, iki girdi sırasında da aynı). Hareketli başarısızlık Birleşik ×1,6 ödüyor (boşa 1,20). Birleşik çarpanın kaldırıldığı durumda (hareketli başarı) Geçiş bağlamı da uygulanmıyor; bu küçük sapma kabul edildi.
- #7: Pencere açıkken katılan Dash pencereyi açılış süresi × (0,85 − 1) kadar kısaltıyor (DefenseOutcomeRules.LateMovingWindowDelta). Pencere şimdiki andan geriye inmiyor. Dash, Kanlı Kabul toparlanmasında katılırsa pencere zaten kapalı olduğu için yalnız Birleşik çarpan yazılıyor.
- #9: Kanlı Kabul'de dönüşen her hasar puanı 1 Tempo veriyor (tavan 16) ve 0,0125 Karşılık Gücü veriyor (tavan 0,4; 20 dönüşen hasar eski düz 0,25'e eşit). Bunlar TempoEconomyRules'ta yeni alanlar, kod varsayılanı, asistan varsayımı. Savunma Bütçesi ayrıca sınırlıyor. Düz BaseGain(kind) / AddDefense(kind) eski çağıranlar ve testler için korundu.
- #4: Sendeleme direnci tehdit kimliğine ve aynı kareye bağlandı. Düşmanın sonuç geri çağrısı aynı çağrı zincirinde ve aynı karede geldiği için bu çalışıyor. Kimliği olmayan sendeleme kaynakları (çarpışma itmesi gibi) direnç almıyor.
- #8: Tutma Gard'ı yeni bir komut sayılmadı, aynı basışın devamı sayıldı. Kabul edilince yalnız kendi tampon girdisini siliyor. Basıştan önce basılmış alt öncelikli girdiler zaten Parry kabulünde düşmüştü.
- #10: Tehdit kimliği olmayan darbede yön ve tür bilinmediği için Kanlı Kabul hiç uygulanmıyor. Tuzak ve patlama gibi tehlikelere tehdit kimliği verilmedi (en küçük tutarlı çözüm). **Sonra (2026-12-02, yol haritası aşama 3):** kararsız çekirdek, patlayan mermi ve tuzak bağı artık `ThreatInfo.Hazard` tehdidi açıyor; kural `yol-haritasi.md` aşama 3'te.

### B grubu incelemesi (12 bulgu)

Bulgu durumu (12 bulgu: 11'i düzeltildi, 1'i #1'in kopyası):
#1 düzeltildi. Gardın emdiği darbe artık ödül olgusu yayımlamıyor. Bu hem aktif blok hem kalkık gard için geçerli. PlayerCombat.PublishHitFacts HitLanded, RhythmHit/RhythmMissed, AccentLanded, PatternCompleted ve HardPatternCompleted'ı yalnız StrikeRewardRules.PaysHitReward doğruysa yayımlıyor. Kırılma ve Kill olguları yine yayımlanıyor. Bu darbede zincir sürdürme (ChainSustained) ve Vurgu Tempo'su da yok. Bu yüzden DefenseBudget ilerlemesi, kalp adımı, Riposte/açıklık XP'si, CombatDirector isabet serisi ve HitLanded perk'leri artık beslenmiyor.
#2 düzeltildi. SwingRecord.defendedByEnemy eklendi; düşman Parry/Perfect Parry/blok yapınca bu bayrak yazılıyor. TryRaiseSwingFinished artık StrikeRewardRules.IsWhiff ile AttackWhiffed yayımlamıyor, ImpactDirector de savunma darbe planını iptal etmiyor.
#3 düzeltildi. Duruş savunması (basic_guard, disciplined_guard, shield_wall, parry_stance) artık yalnız duruş göründükten (hazırlık başı) en az stanceTellLeadSeconds (0,2 sn) sonra taahhüt edilen saldırıyı karşılıyor. Bunun için şunlar eklendi: EnemyStanceRules.ShownBeforeCommit ve yeni Resolve aşırı yüklemesi, EnemyStateMachine.MoveStart, AttackRun.committedAt ve PlayerStrikeInfo.committedAt.
#4 düzeltildi. MomentumRage.OnParried eklendi: Perfect Parry (zincir sürse de) ve kırılma öfkeyi söndürüyor; yalnız normal Parry'ye dayanan zincir öfke biriktiriyor. EnemyBerserker bunu kullanıyor.
#5 düzeltildi. CounterPower artık Dash payını üreten rakip kimliklerini tutuyor (CounterSpend.dashEnemyIds ve DashFrom). Açıklık CounterComposition.OpeningAgainst ile yalnız Dash'le kaçınılan rakibe karşı geçerli.
#6 düzeltildi. Vuruş anındaki savunma artık gösterilen duruştan güçlü olamıyor (EnemyDefenseChoice.CapToShown, EffectiveShown, Strength). Okuma güçlenince ShowDefenseReady yeniden çağrılıyor ve güçlenen tür minReactionSeconds sonra geçerli oluyor.
#7 düzeltildi. EnemyFlinchRules artık sendelemede de bağışıklık uyguluyor: ağır vuruş ya da aynı isabetin ikinci sersemletmesi (aynı an) geçiyor, hafif vuruş sendelemeyi yalnız bağışıklık dolunca uzatıyor.
#8 düzeltildi. EncounterDensityLayer.TryDuel arketip varsayılanını yalnız ForceElite/ChanceBased ve profilsiz girdiye veriyor (DuelDefaultProfile, EliteArchetypeDefaults.WantsDefault). NormalOnly girdi profilsiz kalıyor.
#9 düzeltildi (#1'in kopyası, aynı düzeltme). Ek olarak aktif blokta OnAttackHit yayımlanmıyor (öldürme hariç), kalkık gardda isAccent=false gidiyor. Böylece bloklanan Vurgu tam isabet planı yerine DefenseFeedbackPlan alıyor.
#10 düzeltildi (#7'nin kopyası, aynı düzeltme).
#11 düzeltildi. TurnAim artık sanal BehindTurnDelay'i okuyor. EnemyWarden gözü dönmüş kipte RecoverTurnDegreesPerSecond'ı da eziyor (360 x 0,35).
#12 düzeltildi. Commit'ten Recover'a geçişte o hamlenin atılma öncüsü bıçağı hâlâ bekliyorsa (kesilmemişse) önce StrikeNow çalışıyor (LeadLungeRules.StrikeBeforeRecover).
Yeni test grubu V3-R1..R8 (CombatV3ReviewP456Tests.cs) SkillTreeTests.RunExtraGroups içine eklendi. Doğrulama: compile-check iki derleme biriminde 0 hata, OverhaulHarness PASS=4313 FAIL=0, OmurgaHarness PASS=432 FAIL=0.

Düzeltme sırasındaki varsayımlar:

- #1/#9: Pasif kalkık gardın emdiği darbe de (yalnız aktif blok değil) ödül bandı dışında sayıldı, çünkü kod isabet Tempo'sunu zaten AbsorbedByGuard ile kesiyordu. Kill ve kırılma olguları korunuyor.
- #1/#9: Aktif blokta OnAttackHit hiç yayımlanmıyor; bu yüzden can çalma, kit tetikleri ve HitMelody notası çalışmıyor. Geri bildirimi AttackBlocked ve DefenseFeedbackPlan veriyor. Bloktan sızan hasar öldürürse OnAttackHit yine gidiyor. Kalkık gard isabetinde OnAttackHit sürüyor ama isAccent=false; Vurgu Tempo'su tüketilmiyor, aynı saldırının ilk gerçek isabetine kalıyor.
- #2: OnSwingFinished.anyHit karşılanan saldırıda false kalıyor (isabet değil). Yalnız AttackWhiffed olgusu kesildi.
- #3: Yeni alan EnemyDefenseRules.stanceTellLeadSeconds = 0,2 sn (yeni ad, kod varsayılanı; asistan varsayımı). Duruşun görünme anı hamle başıdır (Begin). Taahhüt anı bilinmeyen eski yolda vuruş anı (Time.time) kullanılır. Eski 10 parametreli EnemyStanceRules.Resolve testler için korundu; oyun kodu zamanlı aşırı yüklemeyi kullanıyor.
- #5: Dash olgusu enemyId taşımıyorsa (0) açıklık verilmiyor. Havuz harcanınca, sönünce ya da Reset'te kaynak listesi temizleniyor.
- #6: Güç sırası Blok < Parry < Perfect Parry. Gösterilen Blok iken seçim Parry ise savunma Blok'a iniyor. Güçlenen tür yeniden gösteriliyor ve minReactionSeconds dolana dek önceki gösterilen tür sınır kalıyor.
- #7/#10: Broken durumunda irkilme kabulü değişmedi; durum makinesi kısa sendelemeyle Broken'ı zaten uzatmıyor. Aynı karedeki ikinci sersemletme (varsayılan sersemleme + silahın isabet sendelemesi) 'now <= lastFlinchAt' ile ayırt ediliyor.
- #11: Gözü dönmüş Warden'ın toparlanma dönüşü IdleTurnDegreesPerSecond (360) x 0,35 seçildi; bu, taban sınıftaki profilsiz formülle aynı.
- #12: Kesilmiş geçişte (interrupted) bıçak savrulmuyor; yalnız normal Commit'ten Recover'a geçişte.
- #8 ve #11 Unity bileşen kodudur, saf test edilemez. Kuralları (WantsDefault, EnemyTurnRules) mevcut testlerde zaten var; Unity'de çalışan bu kod yolları için ayrıca test eklenmedi.

### C grubu incelemesi (10 bulgu)

#1 düzeltildi: StrikeSchedule.Cancel(owner, now, cutByDefense) eklendi. CombatDirector.CancelStrikesFor(e, cutByDefense = true) oldu. Boss dal yeniden sorusu (ResolveChainNext/WorseThan) ve zincir sonu (OnMoveFinished) artık false geçiyor. Böylece inmiş son darbe Parry'lenmiş (handOnly) sayılmıyor ve Dash/Gard dalları da sınanıyor.
#2 düzeltildi (#7 ile aynı kök): planlı devam adımı artık strikeCount=1 ile değil, kalan planlı darbe sayısıyla sınıflanıyor (StrikeSchedule.ProjectedCount, director.ProjectedStrikeCount). Böylece TryExtend zincir şeklini ve maliyetini koruyor; son adım tek darbe olduğu için basit kalıyor.
#3 düzeltildi: ThreatBudget.PriorityFits, aç ve sıralı (Queued) bekleyen için kapasite payının yanında bir saldırgan yeri de ayırıyor (Waiter.queued). Aç bekleyen de öncelikliyse yer ayrılmıyor.
#4 düzeltildi: CombatDirector.EnsureConfigured kahraman formu değişince savunma profilini aynı karede yeniliyor (profiledForm karşılaştırması). Bulgunun senaryosu yanlış, ayrıntısı varsayımlarda.
#5 düzeltildi: saf AccentMemory yapısı eklendi (ComboPatternMatcher.cs). ComboPatternTracker, zorla verilen vurguyu ve LastAccent* alanlarını PendingAttack'ta saklıyor ve AttackCancelled gelince tampondan bağımsız geri yüklüyor.
#6 düzeltildi: saf PlayerDefenseReading.Reach eklendi. Başarılı savunma bütün okumaları sıfırlamaya devam ediyor; Guarded yalnız gardlanan saldırının sahibinin okumasını sıfırlıyor (yeni EnemyBrain.NotifyPlayerDefended(enemyId)).
#7 düzeltildi (#2 ile aynı düzeltme).
#8 düzeltildi (kök neden): planlı zincir adımı plandan kayınca (tek karelik kayma dahil) Confirm kalan darbeleri sorgusuz kaydırıyordu ve çizelge çözümsüz kalıyordu. Bunu benzetimde izleyerek doğruladım. Yeni StrikeSchedule.CanConfirm kaymış planı sınıyor; bozuksa plan düşüyor (Cancel, cutByDefense=false) ve adım kalan dizisiyle yeniden soruluyor. Bu oyunda director.ConfirmStillFair üzerinden EnemyBrain.TryReserveFor'da, benzetimde PaPlay'de uygulandı. Sonuçta çizelge kaynaklı sıkışma 9 senaryonun hepsinde 0'a indi. Test yeniden sıfır toleranslı (real == 0). Deneme oyuncusunun yeniden kurulamayan geçmişi ayrı adlı bir "[bilinen deneme siniri]" kontrolüne taşındı (binde 2 altı; gözlenen en çok 3). Artık "deneme sınırı" sayılması için çizelgenin kendi bakışının da Ok demesi gerekiyor.
#9 düzeltildi: GrantableBudget ve V2 Legacy/threatCost yoklaması kalktı. Yedek hamle süzgeci BrainContext.budgetAllows ile her aday için TryReserveFor'un isteyeceği V3 isteğini soruyor (RequestFor, karmaşıklık maliyeti, BudgetExemptFor modu); yanıt yeni yan etkisiz CombatDirector.CanReserve(e, ThreatRequest) ile geliyor.
#10 düzeltildi: BossProfileSO'ya yeni v3SlipThreshold alanı eklendi (-1 = kimlik varsayılanı). BossRules'ta mirrorSlipMax/PerChance yerine mirrorSlipThreshold = 0.59 var (eski 0.35 verisinin karşılığı; asset'te yok, kod varsayılanı geçerli). EnemyBoss artık mirrorSidestepChance okumuyor; tooltip V2 olarak işaretlendi.
Testler: yeni CombatV3ReviewP789Tests.cs (V3-R9..R14) ve Omurga grubu 19 (AccentMemory). CombatV3BossTests'te V2 esik testi V3 kuralına göre yeniden yazıldı. PrePlayAuditTests'teki gevşetilmiş adalet doğrulaması geri sıkılaştırıldı.

Düzeltme sırasındaki varsayımlar:

- #4: Bulgunun senaryosu yanlış. Form (HeroFormState) Tempo kademesiyle değişmiyor; kayıt başına seçilen bir tercih ve yalnız Çatlak Ayna (HeroFormSwap), kayıt yükleme ya da editör menüsüyle değişiyor. Yine de 30 karelik gecikme gerçek ve düzeltmesi ucuz olduğu için düzelttim. Director içinde olduğundan saf test yok.
- #1: Kapsam bulgudaki iki boss yoluyla sınırlı. EnemyBrain'in öteki Cancel çağrıları (CleanupMove ile Parry tepkisi, sersemleme, ölüm; Clash kesmesi; çifte kırılma) eski varsayılanı (cutByDefense=true) koruyor. Bunlarda zinciri oyuncunun eylemi kesiyor.
- #2/#7: 'Daha büyük şekli tut' yerine 'kalan planlı darbe sayısıyla sınıfla' seçildi. Zincirin son adımında tek darbe kaldığı için kira basite iner; bunu doğru kabul ettim, kalan tehdit gerçekten tek darbe.
- #3: Aç bekleyenin saldırgan yeri yalnız sıralı (Queued) bekleyene ayrılıyor. Öncelikli bekleyen (boss) için yalnız kapasite payı ayrılıyor, çünkü öncelikli kira yer kuralına tabi değil.
- #6: Plan kararı 1 ('araya savunma okumayı sıfırlar') Parry/Perfect/Dash/Clash/Kanlı Kabul için tüm düşmanlarda geçerli kaldı. Yalnız Gard (düşük ödüllü güvenlik, tasarım §5) sahibine daraltıldı. Öteki düşmanlar gard süresince saldırı arasını kendi bekleme kuralıyla (RhythmBreak.Wait) zaten görüyor.
- #8: CanConfirm başarısız olunca kaymış plan Cancel(cutByDefense=false) ile düşüyor. Plan bırakılsaydı adım beklerken eski darbe zamanları geçip çizelgede 'inmiş hayalet darbe' olarak kalıyordu; benzetimde bu sıkışmayı 6'dan 40'a çıkardı. Benzetimde devam adımının yeniden sorusu, oyundaki CollectStrikeSteps gibi kalan bütün adımlarla yapılıyor.
- #8: 'Bilinen deneme sınırı' kontrolü ürün kuralı değil. Geri dönemeyen deneme oyuncusunun ardışık kararlarının planları, ayrık arama zamanlarında birbirini tutmayabiliyor. Bu kontrol yalnız çizelgenin kendi bakışı o an Ok iken sayılıyor; çizelge Fail/Dead diyorsa sıkışma çizelge kaynaklı sayılıyor ve sıfır toleranslı kontrole giriyor.
- #9: Zincir devamında kira tutuluyorsa (FollowUp && leaseHeld) yoklama izin veriyor. Kararı kirayı uzatan TryReserveFor veriyor, yoklama bundan sıkı değil.
- #10: Varsayılan eşik 0.59 seçildi; eski formülde 0.8 - 0.6 x 0.35 karşılığı, böylece Boss_GolgeInsan'ın oyundaki davranışı değişmiyor. Editor/BossProfileSetup.cs eski alanı yazmaya devam ediyor (V2 alanı asset uyumluluğu için duruyor, okunmuyor).
- Dosya düzenlemelerinde yardımcı Python betikleri yalnız kaynak metin değiştirmek için kullanıldı. Hata ayıklama için geçici olarak eklenen Tools/OverhaulHarness/ZzDebug.cs ve PaPlay içindeki DBG satırları silindi.

## Paket özetleri (alt ajan raporları)

### P1 — Eylem çekirdeği

P1 Eylem cekirdegi tamamlandi (saf cekirdek + oyun kablolamasi):
- Zorunlu kilit: ActionResolver'a ActionKind basina ayri ForcedLock tablosu (until, ActionLockClass Punish/GuardBreak/Scripted, kaynak koku). Kilitliyken Evaluate Buffered doner (dis kilit gibi Rejected degil), EarliestLegal kilidi sayar (Olcu Es olcumu dahil). CooldownLedger.Reduce/Refresh, ShortenRecovery ve ShiftWindows kilide erisemez (ayri depo). Kilit yalniz uzar. PunishProfile [Serializable] (attack/parry/guard/dash/move/moveScale). ApplyPunish(profile, now, resist01, source, class): saldiri+yetenek attack, Parry+Kanli Kabul parry, Gard guard, Dash dash; hareket kilidi MoveScaleAt. resist01 maxPunishResist01 (0.4) ile sinirli. Interrupt(now, profile, ...) kesip kilit yazar; AnyLocked, LockOf, LockRemaining, ClearLocks.
- Sonuca bagli bekleme: SetOutcomeCooldown(kind, seconds, multiplier) serit bitmeden taban ve carpani degistirir, PendingCooldown okur. Ledger alt siniri ve iade limiti aynen gecerli. ActionRules.ParryOutcomeCooldown(DefenseOutcomeClass) 0.90/0.90/0.28/0.05 verir.
- Alt evreler: ActionSubPhase (Prep/Commit/Impact/FollowThrough/Recovery). ActionSpec'e prepCancel01 ve followThroughEnd01 eklendi; ActionTimeline'a SubPhaseAt, SubPhase01, CommitTime ve FollowThroughEndTime, resolver'a SubPhaseOf. Hazirliktan vazgecis artik hamleye ozgu iptal sinirini kullaniyor. Uc degerli ActionPhase ve olaylari degismedi. ActionRules.AttackMoveScale tasarim 5 hareket carpanlarini veriyor.
- ActionKind.Guard (=7, El seridi): ActionSpec.Hold ile sinirsiz etkin evre, ReleaseHold ile biter. Tutma sirasinda baska ture gecis yasal ve bedelsiz, Gard->Gard yasak. Parry/Kanli Kabul -> Gard gecisi pencere kapaninca hemen yasal (taban beklenmez), ceza kilidini asamaz. Gard -> Parry birak-bas ile Focused baglamda. Perfect sonrasi AllowRepeat(kind): ayni tur etkin evrede ve toparlanmada hemen yeniden yasal, gecis bedeli yok.
- Girdi tamponu: oncelik sinifi basina tek giris (Savunma > Dash > Saldiri, BufferPriority). Dusuk oncelik yuksegi ezmez; ayni sinifta yeni basis eskinin yerini alir. Kabul edilen komut kendinden once basilmis dusuk oncelikli girisleri atar. Tamponun 0.18 sn suresi sinif basina isler. Istek ve karar komut anindaki nisani (hasAim/aimX/aimY/commandTime) tasir. BufferedKind en yuksek oncelikliyi doner; BufferedKindOf ve IsBuffered eklendi.
- Olgular: AttackCancelled=22 (notr). Hata bandina ParryWhiffed=60, ParryWrongDirection=61, AttackBlocked=62, AttackParriedByEnemy=63, AttackPerfectParriedByEnemy=64, ClashCrushed=65, PlayerGuardBroken=66. Guarded=90 yeni notr savunma bandinda (IsNeutralDefense). Yardimcilar IsDefenseFailure ve IsAttackPunished. ThreatOutcome.Guarded=9. ThreatInfo'ya bloodAcceptable, guardable ve force (ThreatForce Light/Normal/Heavy) eklendi; DefaultForce ve DefaultGuardable var. Allows(BloodAccepted) bloodAcceptable'a, Allows(Guarded) guardable'a bakiyor. ThreatRecord.partialDamage ve TakesDamageThroughDefense ile Kanli Durus bir kez hasar alabiliyor. Butun ureticiler (IssueMelee, IssueProjectile, ApplyDefinition, AttackDefinition.ToThreat, Melee, VolleyInfo) bayraklari V2 davranisini koruyarak yaziyor.
- Abone siniflandirmasi (bilincli):
  - Odul yok: TempoManager, TempoEconomy (BaseGain/GainOf), PlayerCombat Karsilik Gucu, PulseRingController ve Overdrive/EdgePerks IsDefenseSuccess ile Guarded'i ve hatalari disarida birakiyor; ComboPatternTracker, PerkRules.FamilyOf, FlowMeter, OpeningTracker ve GuardMath.IsDefenseAnswer acik switch'lerle odulsuz.
  - Bozar/ceza: VariedChainTracker.Breaks ve Virtuoso akisi V3 hatalarini bozucu sayiyor. SkillXp'de ParryWhiffed ve ParryWrongDirection -5, ClashCrushed -4 ceza aliyor; Guarded XP'siz ve cezasiz.
  - Darbe girdisi: ImpactFacts ClashCrushed'i yenilgi bandinda isliyor, Guarded darbe girdisi degil.
  - Diger: CombatDirector/EncounterObserver Guarded'i yeni GuardRate'e yaziyor (ParryRate degil). ThreatBridge.FactOf(Guarded)=Guarded. EnemyPlayerHitUtility Guarded'i ayirt ediyor (yeni result.guarded alani). RunReport butun yeni turlere etiket veriyor, V3 hatalari oneriyle hata listesinde.
- PlayerGuard (yeni saf sinif): kapasite 100; tutmak bedelsiz; isabet hafif/normal/agir 18/28/50 (x carpan, Kanli Durus 1.3) tuketiyor; birakma ya da isabetten 1.2 sn sonra 35/sn doluyor, tutarken dolmuyor. Sifirda kirilma, tasma, agir isabette geri itme bayragi ve kirilma sayaci var.
- CombatCoreRules: bolum 3'un bu sistemlere ait butun sayilari yeni adli alanlarda (Parry, sektor acilari, sonuc beklemeleri, hareketli Parry, Gard, Kanli Kabul/Durus, saldiri hareket/donus, Dash baslangici, 6 ceza profili, maxPunishResist01, ClashRules.crushedBelowV3).
- Oyun kablolamasi:
  - PlayerActionDriver: nisani komut aninda okuyup kararla tasiyor; Parry tampondan ciksa da basildigi andaki yonle aciliyor; CommandAim/HasCommandAim yayinliyor.
  - Gard yurutucusu: Guard surucude (BeginGuardAction, ReleaseGuard, IsGuarding, Gate). PlayerGuard'i barindiriyor; Gard seridi hangi yoldan biterse bitsin EndHold cagriliyor.
  - AbsorbGuardHit: kirilmada Gard'i kesiyor, punishGuardBreak kilidini yaziyor ve PlayerGuardBroken yayimliyor. ApplyPunish ise kesmeli ya da kesmesiz ceza API'si.
  - Diger: PlayerController hareketi MoveScaleAt ile carpiyor; ParrySystem.StartParry nisani tasiyor.
- Testler: yeni Tools/OverhaulHarness/CombatV3CoreTests.cs (9 grup, 184 kontrol). Program.cs'deki V2 'Kanli Kabul her saldiriya' testi V3 bloodAcceptable kuralina gore yeniden yazildi; GuardPerkTests'e Guarded'in savunma cevabi sayilmadigi eklendi. PlayerGuard.cs run.sh SRC listesinde.

### P2 — Oyuncu savunması

P2 (Oyuncu savunmasi) uygulandi ve oyun koduna baglandi:
- Yon: Parry/Kanli Kabul/Gard yonu komut anindaki nisan (P1 CommandAim; Kanli Kabul artik nisan aliyor). Sektor karari yeni saf DefenseSector (Combat/Core/PlayerDefense.cs) ile veriliyor: aci CombatCoreRules (Insan 55, Iblis 45) x silah (WeaponArchetypeDefaults.GetParryArcMultiplier) x perk (yeni PerkStat.DefenseArcMult). Yakin dovuste temas noktasi + bicak kaynagi birlesimi (BladeSweep temas noktasi EnemyBladeSwing -> EnemyPlayerHitUtility.ApplyMeleeHitAt -> TryBlockMelee(contact, approach) overload'u, eski imza sarmalayici). Mermi yonu -hiz; Projectile/BossProjectile'daki atanin anlik konumuna nisan alan yedek yol kaldirildi; savurusla mermi sektirme yalniz savunma kabul edilince ve temas normaliyle. Prefab'daki parryWindow/parryArcHalfAngle/projectileParryMode (EdgeLine) artik okunmuyor; ParryBladeGuard'in cizip taradigi yay gercek sektor (CurrentHalfAngle x2), temas noktasindan karar veriyor; WeaponArcVisual da ayni aciyi ciziyor.
- Sonuc sinifi: DefenseWindow (bosa / yanlis yon / normal / Perfect) ParrySystem ve HeroFormController'da; pencere kapanirken SetOutcomeCooldown ile 0.75/0.60/0.18/0.04 (Kanli Kabul Perfect 0.05), hareketli Parry pencere x0.85, basari beklemesi x1.5. Bosa/yanlis yon Gard'i ayni sure kilitler (yeni ActionLockClass.DefenseMiss). Perfect: AllowRepeat + toparlanma kesilir, acik pencere icinde bile yeni yonle yeniden Parry. Yanlis yon pencere basina bir ParryWrongDirection (Kanli Kabul'de BloodAcceptFailed); gercek tehdit karsisinda bosa pencere ParryWhiffed. Tempo cezasi -6 x P04 PlayerController'dan TempoManager olgu abonesine tasindi.
- Sag tik tutma: PlayerController Parry eyleminin IsPressed durumunu yokluyor; pencere kapaninca (tamponda savunma yoksa) PlayerActionDriver.TryBeginGuard -> Gard (Insan) / Kanli Durus (Iblis); tampona alinmaz, ceza ve DefenseMiss kilidini asamaz; birakinca biter (bekleyen Gard tamponu ClearBuffered ile atilir), bas-birak yeniden Parry. Gard yonu fareye 360 derece/sn ile doner, isabette 0.25 sn donmez; hareket x0.40; agir isabet geri iter. ThreatBridge.ApplyHit yeni approach overload'unda Gard isabeti Defend(Guarded): Insan tam engel, Kanli Durus %55 azaltma (PlayerCombat azaltma birlesimine, tavanli), tuketim x1.3, hafif/normalde sendeleme direnci; PlayerGuard kapasitesi tuketilir, kirilinca punishGuardBreak. Guarded olgusu odul bandi disinda (Tempo/Karsilik/nota/XP/kalp yok).
- Kanli Kabul: yonlu ve uc kademeli (HeroFormController.TryAcceptThreat): bloodAcceptable olmayan (alan saldirisi; ApplyAreaHit artik gardlanmaz/kabul edilmez) kabul edilemez; normal %50 hasar, engellenenin %60'i BloodAccept olgusunun buyuklugu; Perfect 0 hasar (ThreatRecord.fullyAbsorbed), tam donusum; yanlis yon tam hasar.
- Otomatik Riposte (HeroFormController) ve T2/T3 otomatik sok dalgasi (PlayerController) kaldirildi. Manuel karsilik: SkillFactProducers basarili yakin dovus Parry'sinde dusman icin riposteWindowSeconds penceresi acar, oyuncunun kendi saldirisinin o dusmana ilk isabeti Riposte olgusu (tehdit basina bir).
- ParryReactionContext: outcome, guardDamage (normal 20 / Perfect 45), reaction (Recoil/Interrupt/ContinueWithGuardDamage), contactDirection, threatId tasiyor; varsayilan tepki calisiyor ve Perfect artik normalden zayif degil (gard kirilsa da sersemletir, Perfect sersemlemesi x1.25).
- His: ImpactInput'a guarded/defenseMiss/defenseWhiff, ImpactMath.DefenseFeedbackPlan (Gard tok yerel duraklama, yanlis yon duraklamasiz sarsinti, bosa en hafif); HeroAnimatorDriver Gard'da Parry pozu, Gard isabeti/yanlis yon/gard kirilmasi/bosa icin prosedurel pozlar.
- Testler: yeni CombatV3DefenseTests.cs (10 grup), P1 sayi testleri ve PrePlayAudit 0.96/1.44/1.92 V3 sonuc beklemelerine yeniden yazildi; PlayerDefense.cs run.sh SRC listesinde.

### P3 — Hareket ve taahhüt

P3 "Hareket ve taahhüt" paketi P1 ve P2'nin çalışma ağacındaki değişikliklerinin üzerine kuruldu. Hiçbir git işlemi yapılmadı.

(1) Üç hareket durumu: yeni saf dosya Combat/Core/PlayerMotion.cs içinde PlayerMoveState (serbest / kontrollü / taahhütlü) ve PlayerMotionRules.MoveState var. Durum, El ve Hareket şeritlerinin alt evresinden türetiliyor; çarpanlar P1'in ActionRules.AttackMoveScale tablosundan geliyor (hazırlık 0,45, saldırı yönünün tersine girdide ayrıca ×0,4; taahhüt ve darbe 0; takip 0,15; toparlanma 0,35'ten 1'e rampa). Gard için ×0,40 kullanılıyor, Dash taahhütlü sayılıyor. PlayerController.HandleMovement artık hızı bu çarpanla ölçekliyor. Saldırının eski ikili "N saniye yürüme kilidi" (ApplyActionMovementLock) kaldırıldı. Saldırı dışında serbest koşu hızı aynen korunuyor.

(2) Silah türü başına hareket profilleri: AttackStepProfile alanları mesafe, süre, başlangıç oranı ve yanal açı. WeaponMotionProfile her kombo adımı için bir yürüme, bir Dash+saldırı hücum adımı ve hazırlıkta dönüş çarpanı tutuyor. Sekiz silah türünün ve İblis Eli'nin verisi WeaponMotionArchetypes içinde. WeaponArchetypeDefaults.GetMotionProfile, GetAttackStep ve GetPrepTurnDegreesPerSecond silah türünü bu profillere eşliyor. Kılıç değerleri plan tablosundan: adım 1/2/3 için 0,45 / 0,45 / 0,75 birim ileri. Diğer türler tasarım §9'daki hareket sütununa göre seçildi:
- Hançer: çevik yan adımlar ve özel geri adım.
- Katana: çapraz ilerleme ve uzun kın çekişi hücumu.
- Büyük Kılıç ve Çekiç: ağır ileri adım, yavaş dönüş.
- Tırpan: ±40° yanal kavis.
- Mızrak: saplama hamlesi.
- Çift Kılıç: çok yönlü geçişler.

Bireysel silah için kanca: WeaponSO.motionProfileV3 (overrideDefaultProfile ile açılır). Kombo adımı için kanca: ComboStepData.overrideMotionV3, motionV3 ve prepTurnDegreesPerSecondV3. Bu alanlar açılmadıkça kod varsayılanı silah türünün profilidir.

(3) Yürüme taahhüt anında uygulanıyor (PlayerController.BeginAttackDisplacement). Iskada da tamamlanıyor, duvar ve gövdede duruyor (MoveStep). Ilerleme El şeridinin saatinden ölçülüyor (DisplacementTrack), bu yüzden toplam mesafe FPS'ten ve hitstop'tan bağımsız. Nişan mıknatısı yalnız sınır içinde düzeltiyor: en çok +0,35 birim, en az tabanın %40'ı; hedef 0,5 birimden daha ötedeyse düzeltme yok. Hazırlıkta saldırı yönü fareye en çok 540°/sn × silah çarpanı hızla dönüyor (SteerPrepAim), taahhütte takibin sonuna kadar kilitleniyor.

(4) Dash evreleri: Hareket şeridinin hazırlığı 0,02 sn başlangıç (dokunulmazlık yok), ardından 0,16 sn dokunulmazlık (yeni alan dashInvulnerabilitySecondsV3), kalan süre çıkış. Dash hareketi ve dokunulmazlık penceresi de şerit saatinden hesaplanıyor. Form ve perk pencereleri artık Dash'in kendi penceresini uzatıyor (GrantDashInvulnerability). Bunlar İnsan formunun formDodgeInvulnerability değeri ve D12 perk'i; uzatma hareket sonunu aşmıyor. Yönsüz Dash komut anındaki fare yönüne gidiyor. Perfect Dash yalnız gerçek temas dokunulmazlık penceresi içindeyse sayılıyor (ThreatLedger.DashContactOutcome, ThreatBridge.TryDodge). "Alandan çıkma" (near-miss) yolu artık normal Dodge. Boş Dash ödülsüz kalıyor.

(5) Dash+saldırı: saldırı taahhüt edince Dash'in kalan hareketi silah türünün hücum adımına devrediyor (ConvertDashToCharge). DashStrike adımı yürüme sistemine taşındı; tüm hareket boyunca süren dokunulmazlığı kaldırıldı. Hareketli Parry bedeli (pencere ×0,85, başarı beklemesi ×1,5) P2'de zaten uygulanmıştı; doğrulandı, değiştirilmedi.

(6) AttackStarted olgusu taahhüt anında yayımlanıyor (CommitAttack) ve Karşılık Gücü de o anda tüketiliyor. Taahhütten önce biten saldırı AttackCancelled yayımlıyor; bu durumda tüketim, ödül veya Es oluşmuyor.

Testler: yeni Tools/OverhaulHarness/CombatV3MotionTests.cs dosyasında 8 grup var (hareket durumları, kabul ölçütü olan kite simülasyonu, şerit saati ve hitstop, profiller, mıknatıs sınırı, Dash evreleri, taahhüt ve dönüş). PlayerMotion.cs run.sh içindeki SRC listesine eklendi. V2 davranışını kodlayan testler yeniden yazıldı: F2 testindeki DodgeOutcome (eski 0,25 sn kuralı) ve V3-0'daki Dash sayıları. Kabul simülasyonu (kılıç, S tuşu basılı, 3 sn sol tık spamı): V2 modelinde oyuncu x=-8,70 birim kaçıyor, V3'te x=+1,23 birim (oyuncu düşmana doğru ilerliyor).

Son doğrulama: compile-check iki derleme biriminde 0 hata. OverhaulHarness PASS=3649 FAIL=0. OmurgaHarness PASS=432 FAIL=0.

### P4 — Düşman aktif savunması ve tepkiler

P4 "Düşman aktif savunması ve tepkiler" uygulandı ve oyun koduna bağlandı.

1) Ritim okuma (plan kararı 1): yeni saf dosya Enemy/Brain/AttackPressure.cs, harness SRC listesine eklendi. AttackPressure her düşman için okunabilirlik değeri (0..1) çıkarıyor. Bileşenler: periyot 1..3 aralık düzenliliği (metronom ya da tekrarlanan kombo döngüsü), hareket şekli kalıbı, aynı yönden geliş, isabet serisi. Bu değer gözlem sayısına bağlı güvenle çarpılıyor. Okumayı sıfırlayanlar: bekleme, kurulmuş tempodan sapma, ağır darbe, Vurgu, Dash+saldırı, yön değişimi, kalıbı bozan hamle ve araya giren oyuncu savunması (Parry, Dash, Clash, Gard, Kanlı Kabul olguları). Düşman savununca okuma kısmen sıfırlanıyor (son 2 gözlem kalıyor). Girdi, tampon ya da bekleme okunmuyor. Gözlem PlayerCombat.CommitAttack içinde yalnız taahhüt edilmiş saldırıdan geliyor: EnemyBrain.ObservePlayerAttack, erişim + yay konisindeki düşmanlara iletiyor. Değer BrainContext.attackPressure olarak karara giriyor ve yüksek baskı AntiAggression hamlelerinin puanını artırıyor.

2) Savunma seçimi arketip verisinden geliyor (CombatCoreRules.enemy, yeni alan): Melee 0,80 blok, Warden 0,55 blok-geri tepme, Duelist 0,55 Parry / 0,82 Perfect (elit 0,48 / 0,75), Assassin 0,60 sıyrılma, Berserker 0,70 zırhlı karşılık. Savunma yalnız Gözlem/Konumlanma'da ya da guardDuringWindup ile açıkça işaretli hamlede, yalnız ön yaydan gelen saldırıya yapılıyor. Görünür duruş zorunlu: halka, "OKUDU" yazısı ve prosedürel poz. Duruşu ilk gösteren saldırı karşılanmıyor; aynı ritimdeki sonraki saldırı karşılanıyor.

3) Sonuç bayrakları ve ceza: EnemyDamagePayload.enemyDefense ve guardPressureMultiplier eklendi; ağırlığa göre gard baskısı, hafif saldırı 0,6. EnemyDamageResult'a blockedByEnemy, parriedByEnemy ve perfectParriedByEnemy eklendi. EnemyDefenseController aktif bloğu gardla karşılıyor, Parry'de hasar işlemiyor. PlayerCombat bu bayraklardan şunları uyguluyor: AttackBlocked / AttackParriedByEnemy / AttackPerfectParriedByEnemy olgusu, ActionRules.punishEnemyBlock/Parry/PerfectParry kilidi (ApplyPunish; Parry ve Perfect iki şeridi kesiyor), geri tepme itmesi, blokta kalan darbelerin düşmesi, Parry'de kombo sıfırlanması. Gardın emdiği darbe artık isabet Tempo'su vermiyor. Darbe hissi ImpactFacts/ImpactMath'e ayrı girdi olarak eklendi (Perfect > Parry > blok; yavaş çekim ve zoom yok). Kahraman ve düşman animasyon sürücülerine poz bağlandı.

4) Hamleye özgü Parry tepkisi: AttackDefinition'a parriedRecovery, perfectParriedRecovery, chainSurvivesParry, chainSurvivesPerfect, parryGuardDamage, perfectParryGuardDamage eklendi; ayrıca armorDuringWindup, defenseKind, Punish ve Reactive etiketleri. Validate'e Perfect'in zayıf olamayacağı kuralları eklendi. EnemyParryReactionRules saf plan veriyor. EnemyBrain.ApplyParryReaction, P2'nin ParryReactionContext'ini (kademe, threatId üzerinden hamle) uyguluyor. Normal Parry gard baskısı yapıyor (gardsız hedefte dengeye geçiyor, EnemyDefenseController.ApplyParryPressure). Akışkan ya da ağır zincir (Berserker chain1/2, Duelist double) normal Parry'de sürüyor ama zayıflıyor; Perfect kesiyor. Gard ya da denge kırılırsa zincir her zaman kesiliyor. Tepkiden sonra profile bağlı karar gecikmesi var. Arketip kimliği: Melee geri çekiliyor, Warden duruşunu kaybediyor, Duelist hızlı toparlanıyor. ParryReaction.Apply karar motorundaki düşmanları bu yola yönlendiriyor; Duelist, Warden ve Caster de aynı yolu kullanıyor. Ayrıca kütüphane hamlelerine hamle başına veri girildi.

5) Vuruşla kesilme: EnemyFlinchRules, EnemyBrain.ApplyResolvedDamage ve silah sendelemesi için AcceptHitStagger. Taahhütten sonra hafif vuruş irkiltmiyor, hafif irkilmeden sonra 0,9 sn bağışıklık var, zırhlı hazırlık kısa sendelemeye dayanıyor.

6) Yaklaşma ile darbe ayrıldı: EnemyReachRules.ClampToReach, RebuildMoves içinde kopyalara uygulanıyor; yakın dövüş saldırısının maxRange'i erişimin 0,92'si + atılma mesafesi. Dönüş hızları arketip profilinden geliyor, toparlanmada yavaş dönüş var. EnemyTurnRules ile Warden kalkanı arkaya 0,35 sn gecikmeyle ve 110°/sn ile dönüyor. Warden kalkanı artık kendi saldırı hazırlığında sebepsiz kalkmıyor. Duelist pasif gardı yalnız okuma 0,30'u geçince kalkıyor.

7) Cezalandırma hamleleri: AttackTag.Punish yalnız BrainContext.playerPunishLocked iken (oyuncunun Punish ya da GuardBreak sınıfı görünür kilidi) geçerli. Eklenen hamleler: slow_punish, riposte, shield_bash, execution_cut, crushing_punish. Tepkisel hamleler (smoke_sidestep, armored_counter) puanlamayla seçilmiyor; okuma eşiğinde başlıyor ve kendi hazırlığı, bütçesi ve uyarısıyla geliyor.

Testler: Tools/OverhaulHarness/CombatV3EnemyDefenseTests.cs, 10 grup (V3-E0..E9), 150 kontrol: sayılar, okuma ve bozumlar, seçim koşulları, tepki planı, kesilme, dönüş/erişim, ceza ve tepkisel hamleler, spam okunur / çeşit okunmaz kabul modeli, ceza profilleri ve his. V2 davranışını kodlayan ve kırılan test olmadı.

Son doğrulama: compile-check Assembly-CSharp 0 hata, Assembly-CSharp-Editor 0 hata. OverhaulHarness PASS=3874 FAIL=0, OmurgaHarness PASS=432 FAIL=0.

### P5 — Clash V3

P5 Clash V3 uygulandi ve oyun koduna baglandi.
(1) Fiziksel tetik: BladeClash bastan yazildi. Clash'in tek yolu iki gercek bicagin temasi (BladeSweep.TryBladeContact -> BladeClash.Resolve). Oyuncu bicagi canli ve taahhut edilmis bir saldiriya ait olmali (yeni PlayerCombat.HasLiveStrike), rakip bicagi etkin savurusta olmali. TryEarlyClash, TryChainClash ve TryTradeClash kaldirildi; cagiranlari da kaldirildi (PlayerCombat.HandleHit ve EnemyPlayerHitUtility). Ayni karede iki bicagin sirasi, ThreatBridge'in mevcut takas ertelemesiyle cozuluyor: darbe tradeGrace kadar bekliyor, bu arada gercek temas olursa Clash kazaniyor.
(2) Bes bant: ClashBand.Crushed = -1 eklendi. ClashMath.Resolve/BandOfRatio artik crushedBelowV3 = 0.58 ile bes bant veriyor; FactOf(Crushed) = ClashCrushed, ayrica IsLoss eklendi. Yeni ClashMath.ResolveV3 (ClashInput/ClashResolution) ham guc oranini uc girdiyle kaydiriyor: temas acisi ustunlugu (AngleAdvantage, karsi bicaga dik vuran taraf ustun), rakip dengesi (EnemyDefenseController denge orani) ve momentum (puan basina %8). Toplam kaydirma 0.7..1.35 ile sinirli, yani garanti ezici sonuc yok.
(3) Sonuclar: Ezici zaferde gard kiriliyor ve EnemyBrain.ApplyClashChainCut zincirini kesiyor (zirh reddedemiyor). Zaferde rakip savruluyor ve sersemliyor, oyuncunun savurusu suruyor. Dengelide (PlayerCombat.RecoilFromEvenClash) saldiri seridi kesiliyor, yalniz kilic 0.12 sn kilitli (punishClashEvenV3), Parry/Gard/Dash hemen yasal. Yenilgide (ApplyClashLossPunish) ActionResolver.ApplyPunish ile punishClashLost uygulaniyor, iki serit kesiliyor, kombo sifirlaniyor, rakibin bicagi suruyor (karsi darbe riski) ve ClashLost yayimlaniyor. Ezici yenilgide punishClashCrushed (Parry ve Dash 0.6 sn kapali) uygulaniyor, darbe hemen iniyor ve tek olgu olarak ClashCrushed yayimlaniyor. Genel 0.2 sn dokunulmazlik (IsPlayerImmune) ve IsProtectedFrom(null) genel korumasi kaldirildi; yalniz carpisilan rakibin vurusu kisa sure korunuyor.
(4) Momentum: yeni saf ClashMomentumLedger (Combat/Core/ClashMomentum.cs, harness SRC'de). Isaretli -3..+3; ezici +-2, zafer/yenilgi +-1, dengeli zayif tarafa 0.25; kartopu freni |m|/3; 2.5 sn temassizliktan sonra 0.5/sn sonme; oyuncunun Parry'si rakip lehine momentumu 1 azaltiyor. Kayit EnemyBase.Die'da, Kill/Execution olgusunda ve CombatCore.ResetEncounter'da siliniyor. Zincir ayni rakiple oyuncunun yeni saldiri kokuyle 1.2 sn icinde sayiliyor; ChainSustained buradan yayimlaniyor. Momentum kazananin denge hasarini, itmesini ve sersemletmesini buyutuyor; rakip lehine momentum oyuncunun ceza kilidini uzatiyor ama hic kisaltmiyor. BrainContext.clashMomentum (dusman bakisindan) dolduruluyor; UtilityBrain.MomentumFactor ustun dusmanda carpisilabilir guclu saldirilari, geride kalanda teknik/savunma hamlelerini one cikariyor.
(5) Karsilik Gucu kaynak bilesimi: CounterPower tek havuzda pay tutuyor (Parry/Clash/Dash/Kanli Kabul/genel). ConsumeSpend ve CounterComposition eklendi: Parry gard baskisini, Clash denge hasarini, Dash acikligi (rakibin aktif savunmasi o vurusu karsilayamiyor), Kanli Kabul fiziksel can hasarini artiriyor; isParryCounter yalniz Parry payi baskinsa. Rakip basina tekrar azalmasi x0.7 (aile tekrariyla en gucluyu); Consume() eski davranisini koruyor. PlayerCombat taahhutte harcamayi saklayip isabette uyguluyor.
(6) ImpactDirector girdileri: ImpactMath siralamasi Perfect Parry < zafer (0.34); ezici zafer 0.48 en ustte, ezici yenilgi 0.46 ayri bant, yenilgi 0.10 dengeliden hafif. ImpactInput.clashMomentum01 ile momentum darbe hissinde okunuyor. Kaybedilen Clash'te kamera oyuncuya dogru tek tarafli tepiyor. ClashChoreography.Resolve(player, enemy, band) eklendi; Hero/EnemyAnimatorDriver OnClashResolved'a gecti, yani yenilgiler de animasyonlu ve kazanan darbeyi surduruyor.
(7) Perk/rapor uyumu: GuardMath.IsClashKind/BandOf Crushed'i taniyor; Celik farkli-dusman eki ve halka '>= Even', HiddenSynergy IsLoss kullaniyor; run raporu kaybedilen sayisina ezici yenilgiyi ekliyor.
Testler: V2 bandini kodlayan iki test V3'e yeniden yazildi (Program.cs Clash, F2CoreTests). Yeni Tools/OverhaulHarness/CombatV3ClashTests.cs dosyasinda 9 grup var.

### P6 — Arketip repertuvarı, Assassin, elitler

P6 bitti; derleme 0 hata, OverhaulHarness 4252/0, OmurgaHarness 432/0.

(1) Assassin regresyonu: eski kod (git 4b994bc) ile karşılaştırıldı. Gizlilik artık saf ve test edilen bir durum kuralı (ArchetypeIdentity.cs: AssassinStealth.Tier/Alpha/RevealSeconds/CueOnEnter, sayılar CombatCoreRules.enemy.stealth). Katmanlar: konumlanmada neredeyse görünmez, hazırlığın ilk yarısında siluet ve bir kez ses ipucu, taahhüt noktasından sonra ve atılmada belirgin. Toparlanmada ve 0,4 sn kuyrukta açık; sersemleme ve kırılmada da açık. Yalnız Assassin'ler ya da en çok 3 düşman kalınca kısmi görünür. Kısmi alfa artık gerçekten görünüyor: EnemyAnimatorDriver gölge opaklığını alfayla artırıyor. Regresyonun nedeni şuydu: hazırlık tamamen görünürdü, toparlanmada yeniden gizleniyordu, 0,3 alfa 0 gibi çiziliyordu ve bıçak atılmayla aynı anda savrulup gövde varmadan bitiyordu. Atılma artık gerçek temas: yeni alan AttackDefinition.lungeLeadSeconds ile önce gövde taşınıyor, bıçak gövde varınca savruluyor. Durum makinesi taahhüdü lead+active sürdürüyor; uyarı, StrikeFairness darbe anı ve direktör kirası bu anı kullanıyor. Atılma mesafesi taahhütte bir kez ölçülüyor (LeadLungeRules), yön sabit. Yönlü Parry ve Clash bu savuruşla çözülüyor. Parry gizliliği bozuyor (normal 0,9 sn, Perfect 2,2 sn), Perfect atılmayı keserek uzun tepki veriyor; ezici Clash da gizliliği bozuyor. Halka biraz yaklaştı ve eski yan dolaşma (orbitDistance/orbitRefreshInterval) geri geldi.

(2) Repertuvar (EnemyMoveLibrary), Gemini taslağı satır satır V3 kurallarıyla süzülerek:
- Melee: dikey kesik, basit blok duruşu, geri adım.
- Duelist: üçlü zincir double→double2(0,32)→double3; ilk iki adım normal Parry'de sürüyor. feint_cut 0,32 oldu.
- Warden: ağır kesik, süpürme, kalkan hücumu (Parry ve Gard yok, Kanlı Kabul yok), kalkan duvarı; 'punish' ezmesi artık Punish etiketli (yalnız görünür kilitte).
- Assassin: ikili kesik zinciri; stab, flank ve execution atılma öncülü.
- Berserker: chain1/2 ağır ama parry'lenir ve normal Parry'de sürüyor (0,5 hazırlık), chain3 0,58, geniş süpürme, sıçrayıp ezme (iniş dairesi uyarıda kilitli, alan darbesi yalnız kaçınılır). Hepsi zırhlı.
Yeni veri alanları: lungeAngleDegrees, stanceDefense, notGuardable, notBloodAcceptable, requiresRage. Açıkça işaretli duruş savunması (EnemyStanceRules) EnemyBrain.ResolvePlayerStrike'a bağlandı; Parry duruşu Parry'den sonra erken bitip karşılık kararına geçiyor. ValidateRepertoire uzun atılmada okunur hazırlık istiyor ve atılmasız uzun erişimi engelliyor. Menzilliler ve destekler mevcut hamleleriyle Validate'ten ve Perfect alt sınırından geçiyor.

(3) Elitler: EnemyMoveLibrary.ApplyElite profil mekaniğinden bağımsız olarak arketip kimliğini ekliyor ve RebuildMoves'a bağlı.
- Melee: disiplinli blok + bloktan karşılık (Punish) + ağır bitiriş.
- Duelist: Parry duruşu + Parry zinciri (karşılık ikilisi).
- Warden: kalkan darbesi + ağır yarma.
- Assassin: aldatmaca + atılma zinciri.
- Berserker: momentum öfkesi. MomentumRage birikimi isabetten, Parry'ye dayanan zincirden, zırhla alınan darbeden ve düşman lehine Clash momentumundan geliyor; Perfect Parry, kırılma ve ezici Clash söndürüyor; 'ÖFKE' görünür; BrainContext.rageActive.
Profilsiz elit doğuş: ForceElite/ChanceBased girdisine ve düello yedeğine çalışma anında arketip varsayılanı veriliyor (EliteDefaultProfiles; mekanik Elite_*_Default ile aynı, asset yazılmadı).

### P7 — Direktör, adalet, yoğunluk

P7 (Direktör, adalet, yoğunluk) uygulandı; her madde çalışan oyun koduna bağlı.

1) StrikeFairness V3: DefenseProfile artık V3 oyuncusunu modelliyor. Parry hazırlığı 0.03 sn, pencere 0.18 sn. Hatasız oyuncu Perfect'e güvenmediği için başarı beklemesi normal Parry'nin 0.18 sn'si. Hareketli Parry'de pencere x0.85, başarı beklemesi x1.5. Dash başlangıcı 0.02 sn (dokunulmazlık yok), ardından 0.16 sn dokunulmazlık. V2'nin bağlama çarpılan 1.2 sn'lik Parry beklemesi kalktı.
- Yönlü savunma: tek pencere ya da Gard yalnız kendi sektöründeki darbeyi karşılar (sektör yarı açısı - 10° pay). Yön bilinmiyorsa eski "aynı saldıran" kuralı geçerli.
- Gard cevabı: başarılı pencereden sonra tuş tutulur. Kapasite, dolum ve 0'a inince kırılma gerçek PlayerGuard ile aynı. Gard, Dash ya da yeni Parry ile bırakılır.
- chainSurvivesParry zincirleri normal Parry'de kesilmiyor (Duelist üçlüsü, Berserker zincirleri).
- Oyuncunun görünür zorunlu kilitleri (Punish/GuardBreak/Scripted sınıfı Parry, Dash, Gard ve hareket kilidi) çözücünün başlangıç durumu. Kilitli oyuncuya cevapsız ikinci tehdit verilmiyor. Yalnız açık Punish hamlesi kilit içinde cevapsız kalabiliyor, aynı anda tek zincir.
- Mermiler artık çizelgede: tahmini uçuş süresi = mesafe / prefab hızı. Uzun uçan mermiden hareket kilidi yokken konumla kaçınılır. Ateşlenmiş mermi, atıcı kesilse de çizelgede kalır.
- Atılma öncülü darbe anı P6'dan korundu. Kare kayması için 0.02 sn kenar payı eklendi.
- Çözücüdeki ayrık zaman seçiminden doğan açıklar kapatıldı: Dash bitişine kaydırma, başlamamış Gard'ın Dash'le geri alınması, inmiş darbede "Dash içindeyken Parry de basmış olabilir" dalı.

2) Tehdit karmaşıklığı (yeni saf ThreatComplexity):
- Sınıflar ve maliyetler: basit 1, zincir 2, ağır 2, alan 3, özel 3.
- Farklı yönden ağır tehdit +1, örtüşen özel tehdit +1.
- ThreatBudget kirası sınıf ve yön taşıyor. Maliyet kapasiteyle kırpılıyor, böylece boş bütçeye her tehdit sığar ve sıfır saldırgan durumu oluşmaz.
- Kira kipleri: Queued, Priority (boss ve menzilliler sıra beklemez ama kapasiteye ve aç bekleyenin payına uymak zorunda), Mandatory (yalnız Kamikaze fitili).
- Yeni bütçe varsayılanları: kapasite Normal/Elit/MiniBoss/Boss için 4/5/5/6, Zor odada +1. Yumuşak saldırgan tavanı 3/3/3/4. Kalabalık 5/4.
- CombatDirector maliyeti hamleden ve oyuncuya göre yönden hesaplıyor; EnemyBrain.TryReserveFor bunu kullanıyor.

3) Roller: yeni saf RoleAssigner baskıcı, kuşatıcı, cezalandırıcı, alan ve destekçi rollerini dağıtıyor. Direktör her 0.5 sn'de yeniden dağıtıyor. Rol BrainContext.role üzerinden UtilityBrain puanına çarpan olarak giriyor (yalnız tercih, geçerlilik değişmez). Temel konumlanmada kuşatıcı baskıcının yanına açı değiştiriyor, cezalandırıcı geniş halkada bekliyor, destekçi korunan yoldaşın önüne geçiyor. Kaçış yolu kuralı korunuyor.

4) Yoğunluk türleri: Düello 1, Teknik 3-5, Karma 6-10, Kalabalık 10-18 (dalga başına).
- Normal oda Karma; elit oda ve boss öncesi dalga Teknik. RoomSO.densityKind ile seçilebiliyor (varsayılan Auto).
- V2'nin bütün odaları 3-4 düşmana küçültme kuralı ve normal düşmana x1.3 can telafisi kalktı. Kalabalıktaki normal düşman zayıf (can x0.8, hasar x0.9).
- Dalga sınırı yeni değerlerle (normal oda 2).
- Altın zaten korunuyordu. Ölüm XP'si için oda payı korunarak düşman başı çarpan eklendi (EnemyBase.DensityRewardScale → SkillXpLedger.KillXpScale, üst sınır 3).
- RoomManager dalganın yoğunluk türünü direktöre bildiriyor. Editör yoğunluk menüsü de V3 kurallarına çekildi.

Testler: V2 davranışını kodlayan testler V3 kuralına yeniden yazıldı (BrainDensity, ReviewFix2, OD-1 replay, OD-2, OD-3, OD-4). Yeni test dosyası CombatV3DirectorTests.cs 8 grup içeriyor.

### P8 — Boss V3

P8 Boss V3 tamamlandı. Kurallar saf sınıflarda, oyuna bağlantıları EnemyBoss / EnemyBrain / EnemyDefenseController üzerinden yapıldı.

1) Açık / savunmaya hazır / taahhütlü durumlar: Yeni saf dosya Enemy/Brain/BossCombat.cs içinde BossStateRules.Derive var. Durum, durum makinesinden, gard ve denge kırıklığından, saldırı sonrası açık pencereden ve zincir adımları arasında olup olmamaktan türetiliyor. EnemyBrain'e virtual ActiveDefenseLocked kancası eklendi. Boss yalnız GuardReady durumunda aktif savunma yapıyor. Toparlanmada, saldırı/zincir bittikten sonraki 0,45 sn'lik açık pencerede (ıskada 0,85 sn, faz çarpanıyla), kırık gardla, kırık dengeyle ve zincir adımları arasında savunmuyor. Savunma P4'ün aynı hattından geçiyor (AttackPressure okuması, EnemyDefenseChoice, gösterilmeden kullanılmaz kuralı, "OKUDU" duruşu). EnemyBrain.DefenseProfile virtual oldu; boss, kimliğinin profilini veriyor (CombatCoreRules.boss: teknik / disiplinli / fiziksel / vahşi). Kimlik BossProfileSO.v3Identity'den, Auto ise profil içeriğinden türetiliyor. Blok ya da Parry'den sonra gelen karşılık, ortak V3 hamlesi boss_riposte. Punish etiketli olduğu için yalnız oyuncu görünür kilitteyken seçilebiliyor. Gard duruşu P6 duruş kuralına geçti (stanceDefense=Block, görünmeden önce taahhüt edilen vuruşu bloklamaz). Rastgele dokunulmazlık kaldırıldı: İnsan gölgesinin Adım'ı artık PlayerCombat.OnAttackStarted'ı dinlemiyor ve i-frame vermiyor; ritim okumasıyla tetiklenen, görünür tepkisel bir sıyrılma (Slip). Parry tepkisi artık her seferinde Stun değil; hamle verisiyle EnemyBrain.ApplyParryReaction'dan geçiyor: akışkan boss zincirleri normal Parry'de sürüyor, Perfect Parry kesiyor. Ağır işaretli özel zincirde baş hamle Perfect'e de dayanıyor, ara adımlar her Parry'de kesilen zayıf halka. Taahhütlü hamlede süper zırh ve hamle verisi fiziksel direnç olarak duruyor. Ortak boss_backstep konumlanma hamlesi de eklendi.

2) Dallanan zincir: BossChainRules tablosu dalı önceki adımın gözlenen sonucuna (tehdit defteri), mesafeye, Clash momentumuna ve görünür kilide göre seçiyor. Varsayılan tablo şöyle:
- Gard'a sinene ağır bitiriş
- Ritmiyle Parry'leyene ritmi kıran gecikmeli adım (_delay)
- Dash'le uzaklaşana ya da uzaktan ıskalanana mesafe kapatan atılma (_lunge)
- Clash kazanınca ağır baskı, kaybedince çekilme
- Perfect'e dayanınca ya da momentumda gerideyken kısa bitiriş

Her adım kendi uyarısını ve tehdit kimliğini alıyor. Karar yalnız önceki adım bittiğinde veriliyor, taahhüt edilen adım değişmiyor. Zincir en çok profil adım sayısı kadar sürüyor; son yasal konumda devam jetonu bitirişe dönüyor. Çizelgeye olağan yol yazılıyor; ondan daha zor bir dal (BossChainRules.WorseThan) çizelgeye yeniden soruluyor, zincir erken biterse planlı darbeler düşüyor. BossMoveEntry.v3Branches ile tablo profil verisinden değiştirilebiliyor.

3) Çifte kırılma: EnemyDefenseController, gard ve dengenin birlikte kırılmasını yakalıyor (aynı darbe ya da biri kırıkken diğeri). Denge kırıklığı sınıf açıklık süresine uzuyor (boss 2,4 sn) ve EnemyBase.HandleDoubleBreak çağrılıyor. EnemyBrain burada Broken durumunu uzatıyor, zinciri ve çizelgeyi düşürüyor; açıklıkta alınan can hasarı ×1,25. Yeni CombatFactKind.DoubleBreak olgusu ikincil (derinlik 1) yayımlanıyor, yani birincil ödül üretmiyor; ImpactFacts onu iki kırılma olarak okuyor, RunReport etiketi var. Tekrar kontrol sınırı iki katmanlı: çifte açıklık arası sınıf süresi (boss 12 sn) ve ControlFatigue (boss'ta ard arda gelen Parry/Clash kesmeleri kısalıyor, taban ×0,45; can hasarına dokunmuyor).

4) Fazlar: BossProfileSO.v3Phases listesi isteğe bağlı. Tetikler: can eşiği, gard kırılma sayısı, çifte kırılma, yenilen destekçi, süre, oyuncu okunabilirliği. Tek faz da geçerli. Liste boşsa eski phase1/phase2 yolu BossPhaseRules.Legacy'ye dönüşüyor: 2. faz can eşiğinde ya da 1. fazda 3 gard kırılmasında başlıyor. Can dışı tetikler yalnız boss serbestken uygulanıyor.

5) Çağırma: BossSummonRules boss başına sınırı (girdi ×2) ve oda kapasitesini (canlı düşman ≤ 6) uyguluyor. Doğma noktası RoomManager.ContainsGameplayPoint ile oda geometrisinin içinde olmalı.

6) Ortak bossa erişim kuralı: boss baş hamleleri de EnemyReachRules.ClampToReach'ten geçiyor. Hızlı (<0,3 sn) boss adımları uzun atılmıyor, sahte gecikmeli uyarının erişimi gerçek kılıç erişimine çekildi.

Testler: Yeni CombatV3BossTests.cs, P8a–P8j olmak üzere 10 grup içeriyor ve altı boss asset'ini de V3 ile doğruluyor. BossCombat.cs, run.sh SRC listesine eklendi.

### P9 — Ekonomi, Ölçü, Nabız, XP, perk uyarlaması

P9 paketi uygulandı; derleme 0 hata, OverhaulHarness 4804/0, OmurgaHarness 470/0 (başlangıç 4696/0 ve 432/0).

(1) Üç katmanlı Savunma Bütçesi (TempoEconomy.DefenseBudget yeniden yazıldı, oyunda TempoManager üzerinden bağlı):
- Katman 1: tehdit kimliği tek ödül alır; aynı threatId ikinci kez gelirse duplicate döner.
- Katman 2: (rakip, hamle, savunma ailesi) anahtarı başına tekrar çarpanı 1/0,6/0,3/0,1. Anahtar 4 sn kullanılmazsa bir basamak geri gelir. Hamle adı tehdit defterindeki ThreatInfo.attackKey'den gelir.
- Katman 3: karşılaşma havuzu 30 + canlı düşman başına 4, boss varsa +30. TempoManager havuzu çeyrek saniyede bir ve her ödülde yeniler; yeni dalga havuzu hemen büyütür.
- Alacak'a yalnız havuz eksiği yazılır; tekrar çarpanının kestiği kısım yazılmaz.
- Parry baskısından doğan kırılma (yeni CombatFact.pressureBreak bayrağı; EnemyDefenseController.ApplyParryPressure ve ForceGuardBreak(true) işaretler) normal kırılmanın %40'ı kadar ilerleme sayılır, rakip başına en çok 2 kez. ParryReaction.ApplyDefault'taki eski "Perfect Parry → bütçeyi tam yenileyen kırılma" döngüsü kapandı.
- Kimliksiz eski yol GrantDefense(float) (I21 perk'i) yalnız havuzdan geçer.

(2) Ölçü, Nabız, XP ve Tempo sonuçları:
- Ölçü (ComboPatternMatcher + ComboPatternTracker):
  - V notası geçici. Saldırı başında tampon kopyalanır; aynı kökteki AttackCancelled gelince tampon geri yüklenir, vurgu tamponu sildiyse kalıp geri gelir. Arada başka nota girdiyse yalnız o V çıkarılır.
  - Zorunlu bekleme hiçbir notada Es sayılmaz: Es ölçümü sonraki saldırı yasal olunca başlar (ExtendAnchor, NextAttackReadyTime ile).
  - Düşman Perfect Parry'si, ClashCrushed, PlayerGuardBroken ve savunulmamış ağır isabet kalıbı bozar; aynı kökte PatternBroken yayımlanır (bu olgunun ilk üreticisi).
  - Guarded, başarısız savunma ve kaybedilen Clash nota vermez.
- Nabız (yeni saf HumanHeartGate, PulseRingController'a bağlı):
  - İnsan Kalbi şunlarla ilerler: kaçınma, Perfect Dash, kazanılan ve ezici Clash, Perfect Parry, normal Parry.
  - Kanlı Kabul, dengeli Clash ve Gard ilerletmez.
  - Eski 0,15 sn genel bekleme kalktı; yerine eylem başına bir adım geldi (aynı Parry penceresi ya da aynı Dash tek adım).
- XP (SkillXpLedger):
  - (rakip, hamle) tekrar anahtarı: 2 olay tam, sonra her olayda -0,2, taban 0,3. Boss düşman başı azalmadan muaf ama hamle tekrarına tabi. SkillTreeManager hamle adını tehdit defterinden verir.
  - Manuel Riposte Parry ağacına +8.
  - Düşmanın Parry'si Cadence -2, Perfect Parry'si -3. Aynı kökteki PatternBroken cezası üst üste binmez.
  - Blok cezasız; Gard XP vermez.
- Tempo (TempoManager, olgu abonesi): düşman Parry'si -4, Perfect Parry'si -8, ClashCrushed -6, kırılan gard -4, blok 0. Neden Other, yani Hazne karşılamaz. Ceza kilidi süresince Tempo, etkisiz bekleme hızında değil toparlanma hızında düşer.

(3) Perk uyarlaması:
- Kontrol direnci: yeni PerkHooks.PunishResist01 ve PerkBehaviour.PunishResist01. Katkılar toplanmaz, en büyüğü alınır; tavan maxPunishResist01 (0,4). Şu çağrılara bağlandı: düşmanın blok/Parry/Perfect Parry cezası, Clash yenilgisi ve ezici yenilgisi (crushed bayrağı BladeClash'ten geçer), gard kırılması. Dengeli Clash direnç almaz. Kaynaklar:
  - P02: başarılı savunmadan sonra yeni PunishResistAdd istatistiği, 0,2.
  - H23 Kararlılık: ağır cezada İrade harcar, 0,4.
  - H26 Ölümlünün Zaferi: kararlılık halinde 0,3.
  - P24 Direnen Kılıç: Clash yenilgisinde Çelik enerjisi harcar, 0,3.
  - I23 Kemik Kabuk ve I15 Siper özü: ağır cezada kendi kontrol çarpanları kadar.
- Başarıya bağlı bekleme (ParrySystem ve HeroFormController/Kanlı Kabul):
  - ParryCooldownMult ve dış çarpanlar yalnız başarı beklemesini kısaltır.
  - Boşa ve yanlış yön beklemesi artık ceza beklemesidir; CooldownLedger'de iade/indirim işlemez, I16 RefundParry de kısaltamaz.
  - P03/P13 toparlanma kısaltması yalnız başarıda, pencere kapanınca uygulanır. P13 katkısının ömrü 0,15 sn'den 0,4 sn'ye uzatıldı.
- P05: yeni ParryGuardPressureAdd (0,3) ParryReactionContext.guardPressureMult üzerinden Parry gard baskısını artırır; Clash dengesi DefenseBalanceDamageAdd'de kaldı. Eski SteelVoicePerk işareti kaldırıldı.
- P14 Kanlı Kabul yolu yalnız Perfect Kabul'de kırık üretir. H06 Sığınak'ın Gard'dan doğmadığı belgelendi.
- D28, P29, H11 pasif; 171 kayıtlı perk korunuyor. P01, P02, P03, P04, P05, P13, P24, H23, H26, I15, I16, I23 için Türkçe V3 metni eklendi.

(4) Sayı uzlaşması — düzeltilen uyumsuzluklar:
- Savunma Bütçesi: kodda 24 havuz ve genel +12/+8/+4/+0 basamağı vardı, plan tablosu 30+4/düşman+30 ve 1/0,6/0,3/0,1 (4 sn) diyor. V3 alanları eklendi, eskiler okunmuyor.
- İnsan Parry penceresi: HeroFormTuning.asset'teki eski parryWindowMultiplier=1,2 V3 penceresini 0,216 sn yapıyordu (tablo 0,18). Yeni parryWindowMultiplierV3 alanı (varsayılan 1) ParrySystem ve CombatDirector'da okunuyor.
- İnsan Dash: asset'teki eski formDodgeInvulnerability=0,2, tablodaki 0,16 sn dokunulmazlığı uzatıyordu. Yeni formDodgeInvulnerabilityV3 (varsayılan 0) okunuyor.
- Tempo hızı bölücüsü: Parry penceresi, Perfect penceresi, uzatma ve üst sınır T3'te 1,5'e bölünüyordu (pencere 0,12 / Perfect 0,053 sn). Kaldırıldı; ParryBladeGuard süpürmesi ve CombatDirector adalet modeli de aynı şekilde güncellendi.
- Tablonun geri kalanı kod varsayılanlarıyla uyumlu çıktı ve testle sabitlendi; CombatCoreRules asset'i Resources'ta yok.

(5) RunReport: Riposte etiketi "Manuel karşılık (Riposte)" oldu, PatternBroken önerisi V3 nedenlerine göre yazıldı. Hata sayılmayan V3 olguları (blok, Gard, vazgeçilen saldırı, çifte kırılma, Riposte) için yeni NoteFor açıklamaları eklendi; Temel eylemler bölümüne Riposte ve Gard sayıları geldi.

Testler: Program.cs grup 6 (V2'nin 24 / 12-8-4-0 kuralı) V3'e yeniden yazıldı; revizyon sayısı testi 88'den 95'e çıktı. Yeni dosyalar: OverhaulHarness/CombatV3EconomyTests.cs (8 grup) ve OmurgaHarness/CombatV3OlcuTests.cs (2 grup, run.sh'a eklendi).

## Varsayımlar (plan ve tasarımın sustuğu yerler)

### P1 — Eylem çekirdeği

- Plandaki 'GuardBroken(oyuncu)' olgusu PlayerGuardBroken=66 adiyla eklendi: GuardBroken=14 zaten dusman gardi kirildi anlaminda; Overdrive XP'si ve Tempo ilerlemesi veriyor, karistirilamaz.
- Guarded=90 yeni bir 'notr savunma' bandina (90-99, CombatFact.IsNeutralDefense) kondu: 30-49 odul bandi ve 50-69 hata bandi disinda. AttackCancelled=22 saldiri bandinda ve notr (hata degil, odul degil).
- Takip/Toparlanma siniri plan tarafindan sayi olarak verilmedigi icin followThroughEnd01=0.45 secildi (Dash'in toparlanmadan acildigi oranla ayni). Hazirlik iptal siniri mevcut windupCancelUntil01=0.35 (V3 degeriyle ayni; CombatCoreRules asset'i yok, tuzak yok).
- Dusman Perfect Parry'si cezasindaki 'hareket x0.3'un suresi belirtilmemisti: Parry/Gard kilidiyle ayni 0.55 sn kabul edildi.
- Kontrol direnci tavani maxPunishResist01=0.4 (zorunlu kilit en az %60 kalir) asistan varsayimi; plan yalniz 'alt sinirla' diyor.
- Ceza profilinde attack degeri Ability'yi, parry degeri Parry ve Kanli Kabul'u kilitler; Interact kilitlenmez.
- SetOutcomeCooldown verilen degeri mutlak bekleme sayar (baglam carpani yerine); hareketli Parry x1.5 ikinci parametreyle verilir. 'Alt sinirlar korunur' CooldownLedger'in minCooldown01 ve iade limitinin aynen gecerli olmasi olarak yorumlandi.
- Gard ile tutma sirasinda baska her ture (Parry, Kanli Kabul, Dash, saldiri) gecis yasal ve baglam bedeli odemez; Perfect sonrasi yeniden Parry de gecis bedeli odemez. Parry/Kanli Kabul -> Gard gecisi toparlanma tabanini beklemez (ayni tus basili, tasarimin acik gecisi).
- Tampon: kabul edilen komut kendinden ONCE basilmis dusuk oncelikli girisleri eskitir (orn. Dash'ten once basilan saldiri sonradan Dash+saldiri olarak cikmaz); kendinden SONRA basilan dusuk oncelikli giris (Parry'den sonra saldiri) korunur. Savunma henuz yasal degilse yasal dusuk oncelikli giris cikabilir (savunma onceligi yalniz yasal pencerede). Interrupt butun siniflari siler (V2 gibi).
- ThreatInfo varsayilanlari: bloodAcceptable butun mevcut ureticilerde true (V2 davranisi korunur, ayrim P2/hamle verisi); alan (Area) saldirisi gardlanamaz, digerleri gardlanir; force: mermi hafif, Light yakin dovus normal, Heavy/Area agir. Struct varsayilani bloodAcceptable=false (kimligi bilinmeyen tehdit kabul edilemez).
- Gardi kiran isabet yine karsilanmis sayilir (absorbed=true, overflow ayrica bildirilir); acikligi kirilma kilidi uretir.
- Gard hasar politikasi: tam Gard'da hasar yok; Kanli Durus icin savunan ThreatRecord.partialDamage yazar, o zaman Kanli Kabul gibi bir kez hasar uygulanir.
- SkillXp cezasi: ParryWhiffed ve ParryWrongDirection eski ParryFailed cezasini (-5), ClashCrushed ClashLost cezasini (-4) alir (ayni kokte en buyuk ceza, toplanmaz). AttackBlocked, rakibin karsiladigi saldirilar ve PlayerGuardBroken XP cezasiz (bedelleri kilit). Kesin XP ayari P9.
- ImpactFacts: ClashCrushed ayri bant P5'te gelene kadar Lost bandinda darbe girdisi; Guarded, AttackBlocked/ParriedByEnemy ve PlayerGuardBroken bilincli olarak darbe girdisi degil (hissi P2/P4).
- Gard'i oyuncu gozlemi icin EncounterObserver'a ayri GuardRate olarak eklendi; Gard Parry orani sayilmaz.
- PlayerGuard oyuncu basina PlayerActionDriver'da yasar (oyuncu her odada prefab'dan dogar); CombatCore karsilasma durumuna eklenmedi.

### P2 — Oyuncu savunması

- Plan bolum 3 tablosu P1 kod varsayilanlariyla celisiyordu (tablo kazanir): Parry 0.03/0.18/0.08, beklemeler 0.75/0.60/0.18/0.04, hareketli pencere x0.85, gard kirilmasi Parry/Gard 1.2 sn + saldiri 0.45 olarak duzeltildi ve P1 testleri buna gore yeniden yazildi. Dash (0.02/0.16) ve Clash alt bandi (0.58) tablodan farkli kaldi: P3/P5 kapsami, dokunmadim.
- Salt temas noktasi yakin dovuste karsidaki dusmana yapilan Parry'yi cogu zaman yanlis yon sayiyordu (savrulan bicak govdeye yandan deger). Yaklasma yonu = temas noktasi yonu (agirlik 0.35, yeni meleeContactWeight01) + bicak kaynagi (saldirgan) birlesimi. Bicak-bicak temasi (ParryBladeGuard) dogrudan temas noktasini kullanir.
- Bosluga Parry notr (tasarim B.4.3): ParryWhiffed yalniz pencere kapanirken gercek bir tehdit aciksa yayimlanir ve P1'in ParryWhiffed XP cezasi (-5) kaldirildi; bosa Parry + hasar yine ParryFailed (-5). Yanlis yon -5 XP ve -6 Tempo (x P04) alir.
- Basarisiz savunmadan sonra Gard'a gecmek ceza kilidini asamaz (tasarim 3.1) kuralini, bosa/yanlis yonda Gard'i toparlanma + sonuc beklemesi kadar kilitleyerek (ActionLockClass.DefenseMiss) uyguladim.
- Kanli Kabul icin ayri pencere sayisi plan/tasarimda yok: Parry ile ayni olcu (0.03 hazirlik, 0.18 pencere, ilk 0.08 Perfect) yeni alanlarda (bloodAcceptWindowSecondsV3...), eski HeroFormTuning bloodAcceptWindow/bloodAcceptDamageTaken V3'te okunmuyor. Iblis sektoru Kanli Durus icin de gecerli (45).
- Kabul edilemez saldiri varsayilani: alan agirlikli saldiri ve bicaksiz alan/govde vuruslari (ApplyAreaHit) Kanli Kabul ile kabul edilmez ve gardlanmaz; yakin dovus (agir dahil) ve mermi kabul edilir.
- Kanli Kabul donusumu: olgu buyuklugu = engellenenin %60'i (Perfect %100, yeni bloodAcceptPerfectConvert01). Tempo/Karsilik Gucu miktari hala sabit gainBloodAccept/counterBloodAccept; buyuklugun ekonomiye islenmesi P5/P9 kapsami.
- Gard hasari degerleri (normal 20, Perfect 45), Perfect sersemleme x1.25, Gard geri itme 5 birim/sn 0.12 sn, Riposte penceresi 1.0 sn, silah aci carpanlari (hancer/ikiz 0.9, mizrak 0.85, agir 1.15, tirpan 1.1) asistan varsayimidir; hepsi CombatCoreRules/WeaponArchetypeDefaults'ta veri.
- Insan Gard'i hasari tamamen engeller (dusuk odullu guvenlik), yalniz kapasite tuketir; Kanli Durus kismi azaltmadir. Yonu bilinmeyen (eski, kimliksiz) temas sektor icinde sayilir: veri eksikligi oyuncuyu cezalandirmaz.
- Manuel Riposte yalniz parry'lenen dusmana karsi oyuncunun kendi saldirisinin ilk isabetinde sayilir (mevcut CounterWindowTracker kurali); mermi saptirma Riposte penceresi acmaz.
- Varsayilan dusman Parry tepkisi gard kirilsa da sersemletir: taban EnemyBase.HandleGuardBroken bos oldugu icin eskiden Perfect, normal Parry'den zayif kalabiliyordu.
- CombatDirector adalet modeli artik V3 taban pencereyi okuyor (prefab parryWindow degil); sonuca bagli beklemenin StrikeFairness'e islenmesi P7'de.

### P3 — Hareket ve taahhüt

- Profil sayıları test edilebilsin diye saf WeaponMotionArchetypes sınıfında duruyor. WeaponArchetypeDefaults bu profilleri WeaponType sözlüğüyle eşliyor; veriye erişim WeaponArchetypeDefaults.GetMotionProfile/GetAttackStep üzerinden. Kılıç dışındaki bütün mesafe, süre ve açı değerleri ve dönüş çarpanları asistan varsayımı.
- Dönüş hızı silah başına mutlak değer olarak değil, ActionRules.attackTurnPrepDegreesPerSecond (540) × silah çarpanı olarak tutuluyor; böylece sayılar CombatCoreRules'ta kalıyor. Örnek çarpanlar: Kılıç 1, Büyük Kılıç 0,55, Çekiç 0,5, Hançer 1,15.
- Başlangıç oranı (startAt01) hazırlığın oranı olarak tanımlandı. Yürüme taahhütten önce başlamıyor, yani yönü taahhüt anında kilitleniyor.
- Plan tablosu kod varsayılanını geçersiz kıldığı için dashStartupSeconds (P1'in yeni alanı, asset'te yok) 0,03'ten 0,02'ye çekildi. Asset tuzağı nedeniyle Dash dokunulmazlığı yeni dashInvulnerabilitySecondsV3=0,16 alanında. Eski dashInvulnerabilitySeconds=0,12 artık yalnız StrikeFairness modelinde okunuyor; bu model P7'nin işi ve 0,12 ile temkinli tarafta kalıyor.
- Dokunulmazlık hareket sonunu aşamaz; cikis payı (dashExitMinSeconds) varsayılanı 0. İnsan formunun kısa Dash'inde (0,176 sn) form penceresi 0,02–0,176 aralığına kırpılıyor; eskiden ilk kareden başlayan 0,2 sn'lik pencere hareketin tamamını kaplıyordu.
- 'AttackStarted taahhütte kesinleşir' ifadesi, olgunun taahhüt anında yayımlanması olarak yorumlandı. Karşılık Gücü de o anda tüketiliyor; erken iptalde zaten tüketim olmadığı için geri verilecek bir şey kalmıyor. AttackCancelled hem oyuncunun vazgeçmesinde (magnitude 1) hem taahhütten önceki sendeleme/infaz kesilmesinde (magnitude 0) yayımlanıyor. Görsel C# olayı OnAttackStarted ve Ölçü'nün V kaydı saldırı başında kalıyor; V'nin geri alınması P9'un işi.
- Dash+saldırı: saldırı taahhüt edince Dash hareketi duruyor (Dash şeridinin etkin evresi kapanıyor, birleşik bekleme ×1,6 aynen işliyor) ve silahın hücum adımı başlıyor. Daha önce verilmiş sınırlı dokunulmazlık penceresi korunuyor. Dash kısa toparlanmasında (0,06 sn) basılan saldırı da P1'in birleşim tablosuna göre birleşik sayıldığı için hücum adımını kullanıyor.
- Near-miss yolu (Dash başında saldırı alanının içindeyken darbenin ıskalaması) artık LastMomentDodge yerine normal Dodge veriyor. HeroFormController.TryNearMiss'in yalnız his amaçlı yavaş çekimine dokunulmadı.
- DashStrike adımının dokunulmazlığı kaldırıldı; hareketi artık bir saldırı yürümesi (mesafe = dashSpeed × dashDuration). Eski StartExternalDash ve StartAttackStep girişleri derlemeyi bozmamak için korunuyor ve aynı yürüme yolundan geçiyor.
- Plan dosya listesindeki IsoFacingController değiştirilmedi. Hazırlıkta yönün sınırlı hızla dönmesi ve taahhütte kilitlenmesi mevcut SetActionFacingOverride API'si üzerinden yapılıyor; serbest koşudaki yüz dönüş hızına sınır eklenmedi.
- Prefab'daki lockMovementDuringAttack, attackActionLockDuration ve attackStepSeconds alanları silinmedi, ama artık saldırı hareketini belirlemiyor. attackActionLockDuration yalnız görsel süre hesabında kullanılıyor. Parry'nin düz 0,12 sn yürüme kilidi (P2) olduğu gibi kaldı.

### P4 — Düşman aktif savunması ve tepkiler

- Plan tablosunda elit eşiği yalnız Duelist için var. Diğer elit eşikleri (Melee 0,65, Warden 0,50, Assassin 0,52, Berserker 0,62), arketip dönüş hızları (normal/toparlanma) ve Parry sonrası karar gecikmeleri Gemini taslağı §2'den başlangıç verisi olarak alındı.
- Duelist'in readability'den bağımsız blok eşiği yok (plan yalnız Parry/Perfect diyor). Pasif gardı okuma 0,30'u (elit 0,25) geçince kalkıyor; gard duruşu hamlesi açık savunma olarak duruyor.
- Warden'ın fiziksel kalkanı Gözlem/Konumlanma/kısa sendelemede pasif olarak kalkık kalıyor ve darbeyi düşük baskıyla emiyor. Blok-geri tepme cezası yalnız okuma 0,55'i geçince geliyor. Eski 'her ön blokta 0,2 sn sendeleme + doğrudan -8 Tempo' kaldırıldı (olgu yolu kuralı). Alanlar serileştirme için 'Kullanılmıyor' notuyla duruyor.
- Okuma eşiği geçildiğinde önce görünür duruş ('OKUDU', halka, poz) çıkıyor. Duruşu ilk gösteren saldırı karşılanmıyor; 1,2 sn içinde aynı ritimde gelen sonraki saldırı karşılanıyor (tasarım 'görünür duruşla önceden belli olur'). Ayrıca en az 0,1 sn tepki payı var.
- Sıyrılma ve zırhlı karşılık eşik geçildiği anda başlıyor (kendi hazırlığı ve uyarısıyla). Sıyrılma 0,08 sn hazırlıklı görünür bir atılma; zarla hasar yok sayma yok.
- 'Araya savunma' için oyuncunun her birincil savunma başarısı ve Gard olgusu bütün düşmanların okumasını sıfırlıyor; olgu kimin tehdidine karşı olursa olsun (oyuncunun savunması gözlenebilir bir eylem).
- Görünür kilit = oyuncunun Saldırı ya da Parry şeridinde Punish veya GuardBreak sınıfı zorunlu kilit. Bunlar yalnız düşman bloğu/Parry'si ya da kırılan gard sonrası, görünür geri tepme/sarsılma pozuyla oluşuyor. Normal toparlanma ve bekleme okunmuyor.
- Düşman bloğu kombo penceresini bozmuyor (yalnız saldırı kilidi 0,35 sn ve kalan darbelerin düşmesi); düşman Parry'si ve Perfect Parry'si komboyu sıfırlıyor. Blokta gardın geçirdiği küçük can hasarı ve olguları korunuyor, isabet Tempo'su verilmiyor.
- Ceza kilitlerinde kontrol direnci (Azim, Çelik vb.) şimdilik 0 geçiliyor; perk uyarlaması P9.
- Gardsız hedefte Parry gard baskısı 0,5 oranında dengeye geçiyor (Assassin, Berserker için tepki anlamlı kalsın diye). Parry'den doğan kırılma olguları savunma ürünü (defenseOutcome) olarak yayımlanıyor ve Savunma Bütçesini yenilemiyor.
- 'Darbe menzili = gerçek erişim' kuralı, hamlenin başlayabileceği en uzak mesafe olarak uygulandı: erişim × 0,92 + atılma. Zincir devamı, mermi, alan saldırısı ve boss (P8) hariç. Hamlelerin reach değeri değiştirilmedi, çünkü animasyondan ölçülmüş erişim verisi yok.
- Zincir adımı (FollowUp) menzil kısıtından muaf tutuldu, çünkü önceki hamlenin yerinden devam ediyor.
- StrikeFairness V2'nin 'her Parry zinciri keser' varsayımı P7'ye bırakıldı. Normal Parry'ye dayanan zincir adımlarının her birinin kendi adil hazırlığı (≥0,3 sn) ve normal Parry beklemesi (0,18 sn) olduğu için hatasız oyuncu yine savunabiliyor.
- Hamle başına Parry verisi (gard hasarı N/P, tepki süresi N/P) Gemini taslağı §1'den mevcut kütüphane hamlelerine girildi. Yeni cezalandırma ve tepkisel hamleler P4 mekaniğinin oynanabilmesi için en küçük set olarak eklendi; tam repertuvar P6.

### P5 — Clash V3

- ClashBand'e Lost'un altina Crushed = -1 eklendi; mevcut '>= Even' karsilastirmalari gecerli kaldi. ClashMath.Resolve dogrudan bes banda gecti (oyun kodu bunu kullaniyor); imza korundu.
- Dengeli Clash'te 'zayif taraf', o carpismada momentum dahil kaydirilmis oranda dusuk kalan taraf sayildi (oran < 1 ise oyuncu +0.25, > 1 ise rakip). Tam esitlikte momentum sifira cekiliyor.
- Temas acisi simetrik bir kalite degil, ustunluk olarak tanimlandi: her bicak ucunun hareketinin karsi bicaga dikligi (sin) karsilastiriliyor. Kare vuran +, kayan -; oran 1 + 0.12 x ustunluk. Rakip dengesi rakip gucunu en cok %20 dusuruyor. Toplam kaydirma 0.7..1.35 (asistan varsayimi).
- Dengeli Clash'te 'yasal yeni hamle firsati' su sekilde uygulandi: saldiri seridi toparlanmasiz kesiliyor ve yalniz Attack 0.12 sn zorunlu kilitli (punishClashEvenV3); Parry/Gard/Dash hemen yasal. V2'deki 0.14 sn kesen sendeleme kalkti.
- Yenilgide (Lost) rakibin darbesi artik aninda inmiyor; rakibin bicagi suruyor ve oyuncuya degerse normal yoldan iniyor ('karsi darbe riski'). Ezici yenilgide V2'deki aninda darbe korundu. Iki yenilgi turunde de tehdit basina tek olgu var (ClashLost ya da ClashCrushed); cift XP cezasi yok.
- Zafer ve ezici zaferde oyuncunun 0.1 sn sendelemesi kaldirildi; yalniz kucuk geri itme kaldi ('oyuncu ustunluk kazanir'). Momentum etki carpani puan basina 0.08 (denge hasari, itme, sersemletme, ceza uzamasi). Oyuncunun ceza kilidi momentumla kisalmiyor (plan karari 3).
- Ezici zaferin zincir kesmesi Parry tepkisi yoluyla (RunParryReaction) zirhi asiyor. Hamle bazli 'Clash'e dayanikli' istisna verisi eklenmedi; boss olmayan siniflarda (EnemyBrain disi) duz Stun kullaniliyor.
- Momentum defteri Clash sonucunu dogrudan BladeClash'ten yaziyor (zincir icin oyuncu saldirisinin koku gerekiyor). Parry ve oldurme olgu aboneligiyle isleniyor. Sonme tembel hesaplaniyor (kare basi tick yok). 'Dash ile ayrilma' yalniz 2.5 sn temassizlik sonmesiyle karsilaniyor; mesafeye bagli hizli sonme eklenmedi.
- Karsilik Gucu bilesimi: can bonusu Parry/Clash/Dash payinda B x 0.6, Kanli Kabul payinda B x 1.4, kaynaksiz eski dis bonusta B x 1. Clash payi denge hasarini x(1 + 1.5B), Parry payi gard baskisini x(1 + 2B) artiriyor. Dash payi >= %50 ve B >= 0.1 ise saldirinin ilk isabet alan rakibi aktif savunma (blok/Parry) yapamiyor. isParryCounter yalniz Parry payi >= %50 ise. Rakip basina tekrar azalmasi x0.7; aile tekrariyla en guclusu geciyor ve havuz harcaninca sifirlaniyor. Hepsi yeni alan.
- AI momentum puani genel tutuldu (UtilityBrain.MomentumFactor, en cok x1.6): ustun dusman carpisilabilir ve clashPower >= 1 saldiriyi, geride kalan saldiri olmayan ya da AntiAggression hamleyi one cikariyor. Berserker/Duelist'e ozgu ayar P6'ya birakildi.
- CombatCoreRules asset'i yok, kod varsayilanlari gecerli. Yine de butun V3 degerleri yeni adli alanlara yazildi (ClashRules.angleSwingV3/balanceSwingV3/minBiasV3/maxBiasV3, CombatCoreRules.clashMomentum, ActionRules.punishClashEvenV3, TempoEconomyRules.counter*V3). DevCodeParams'in okudugu emekli statikler (ChainBaseWindow vb., ClashImmunitySeconds) kayit uyumu icin alan olarak korundu.

### P6 — Arketip repertuvarı, Assassin, elitler

- Gemini taslağındaki 'normal' ağırlık kodda ayrı bir ThreatWeight değil: Light ağırlık olarak işlendi (varsayılan kuvvet Normal).
- Taslakta savuşturulamaz ağır hamlelere yazılan 'Gard Hayır' uygulanmadı. Plan §3 ağır darbede gard tüketimini (50) ve geri itmeyi tanımlıyor. Gardlanamaz yalnız gövde hücumu (shield_charge) ve alan darbesi (leap_slam).
- Kızıl uyarı artık yalnız savuşturulamaz ya da alan saldırısında görünüyor (tasarım 6.3 uyarı dili). Ağır ama parry'lenen hamleler (Berserker zinciri, Warden ağır kesik/süpürme) kızıl işaret taşımıyor; adil taban yine ağır hamle tabanı (0,35).
- Uzun atılma okunur hazırlık kuralı (≥2 birim → ≥0,3 sn) ve atılmasız erişim sınırı (2,6) genel Validate'e değil ayrı bir ValidateRepertoire'a kondu. Boss profil zincirleri (0,25 sn hazırlık, 2,4 birim atılma) bu kuralı çiğniyor ve boss P8'in kapsamında.
- StrikeFairness'a yalnız atılma öncülünün darbe anı eklendi. Normal Parry'de süren zincirlerin (Duelist üçlüsü, Berserker zinciri, öfke zinciri) çözücüde 'Parry zinciri keser' varsayımıyla modellenmesi P7'ye (StrikeFairness V3) bırakıldı.
- rage_cleave_1 taslaktaki gibi Perfect Parry'de bile gard hasarını alıp sürüyor; gard ya da denge kırılırsa kesiliyor. Bu tek hamle tasarımın 'Perfect çoğu saldırıyı keser' kuralına bilinçli bir elit istisnası; Perfect yine normalden zayıf değil.
- Profilsiz elit varsayılanı yalnız elit olması istenen girdilere uygulanıyor (ForceElite, ChanceBased, düello). Odalardaki 75 NormalOnly girdisi tooltip sözleşmesi gereği normal kalıyor.
- Düello adayı artık profil ya da yedek olmadan da elit olabiliyor; düello olasılığı (%8, en az 2 oda temizlendikten sonra) eskisi gibi kural verisinden geliyor.
- Elit Warden'ın aegis_intercept (müttefik önüne kayma) hamlesi eklenmedi; müttefik koruması mevcut Yaşayan Duvar elit mekaniğinde.
- Warden'ın 'punish' ezmesi taslaktaki gibi Punish etiketi aldı. Warden'ın kendiliğinden saldırıları artık shove, ağır kesik, süpürme ve hücum; ezme yalnız blok geri tepmesi ya da gard kırılması sonrası.
- Assassin'in eski T3 çift yer değiştirme aldatmacası geri getirilmedi: hazırlık sırasında yan kayma uyarı ve nişan adaletini bozabilir. Aldatmaca elit phantom_feint üzerinden, taahhütten önce yapılıyor.
- Siluet ses ipucu için katalogda EnemyAttack klibi yoksa prosedürel PlayerWhiff (bıçak hışırtısı) yer tutucu olarak çalıyor.

### P7 — Direktör, adalet, yoğunluk

- Tasarım §6.2 kazandı: menzilliler ve boss artık bütçe içinde (Priority kira). 2026-11-27 kullanıcı kararındaki 'uzaktan saldıranlar sıra beklemez' kısmı korundu (sıra beklemezler) ama kapasiteye sığmak zorundalar. Yalnız Kamikaze zincir fitili Mandatory (her zaman kabul, tüketir).
- Sayılar asistan varsayımı, oynanarak ayarlanacak (yeni alanlar, kod varsayılanı geçerli). Kapasite 4/5/5/6 (+1 Zor), yumuşak tavan 3/3/3/4, kalabalık 5/4. Maliyetler basit 1, zincir 2, ağır 2, alan 3, özel 3; farklı yön eşiği 70°.
- Adalet modelinin kendi payları: sektör payı 10°, mermiden konumla kaçınma eşiği 0.45 sn uçuş, varsayılan mermi hızı 9, kare kayması kenar payı 0.02 sn. StrikeFairnessRules adıyla CombatCoreRules.fairness içinde.
- Hatasız oyuncu modeli Perfect'e güvenmez: başarı beklemesi normal Parry'ninki (0.18). Gard ancak başarılı bir pencereden sonra tutulmuş sayılır; tüketim temkinli (hafif darbe normal sayılır). Kapasiteyi 0'a indiren darbe kırılma sayılır, cevap sayılmaz.
- Model bazı birleşimleri seçmez (temkinli taraf): Dash açık Parry penceresine katılmaz, Dash içinde başlayan savunmadan sonra Gard yok.
- Görünür kilit olarak Punish, GuardBreak ve Scripted sınıfları okunur. Oyuncunun kendi boşa savunmasının kilidi (DefenseMiss) ve normal bekleme okunmaz; boşa Parry düşmanı bekletmesin diye.
- Yoğunluk sayıları dalga başına eşzamanlı karşılaşma için yorumlandı. Normal oda 2 dalga Karma: ilk dalga 6 + zorluk, sonrakiler 6/8/10. Elit oda ve boss öncesi dalga Teknik 3/4/5. Boss dalgası boss + 1. Kalabalık zarı %15, son dalgada ve planda en az 10 düşman varsa.
- Ölüm XP'si: asset'teki planlı düşman sayısı kalan dalgalara paylaştırılıyor. Düşman başı çarpan en az 1, en çok 3 (düello tek düşman), yalnız Kill olgusuna uygulanıyor. Ganimet tablosu ölüm başı olarak bırakıldı.
- Roller yalnız puan ve konum tercihi; bütçe, geçerlilik ve adil uyarı değişmiyor. Warden'ın kendi koruma konumlanması zaten müttefik korumasını karşıladığı için dokunulmadı; rolü yalnız puanlamada etkili.
- OD-3 benzetim ölçütü yeniden yazıldı: V2'nin 'hiç sıkışmaz' iddiası V3 modelinde taşınamadı. Yeni ölçüt: kural sıkışmayı en az 20 kat azaltır ve toplam sıkışma inen darbelerin binde 2,5'ini geçmez. Gerekçe ve kalan risk notDone'da.

### P8 — Boss V3

- Görev metni tasarım belgesinde §6.6'yı gösteriyordu; belgede Boss V3 bölümü §6.4 olduğu için o uygulandı.
- Boss okunabilirlik eşikleri (plan bölüm 3: 'boss profil verisi') CombatCoreRules.boss içinde dört kimlik olarak tutuluyor. Teknik: Parry 0,55 / Perfect 0,80, blok yok. Disiplinli: blok 0,45 / Parry 0,62 / Perfect 0,88. Fiziksel: yalnız blok 0,50. Vahşi: Parry 0,70, Perfect yok. Auto kimlik eşlemesi: İnsan gölgesi teknik; İblis gölgesi ya da Kanlı Kabul duruşu olan vahşi; gard duruşu olan disiplinli (DemonKing, Heroine); diğerleri fiziksel (BüyükŞeytan, Yankı). Hepsi asistan varsayımı.
- İnsan gölgesinin eski mirrorSidestepChance (olasılık) verisi silinmedi, sıyrılma okuma eşiğine çevrildi: eşik = 0,8 − 0,6 × şans. Zar kalktı, asset alanı korunuyor.
- Saldırı sonrası açık pencere (0,45 sn, ıskada 0,85 sn) ve zincir adımları arasının 'taahhütlü' sayılması asistanın tasarım §6.4'ü ('açık durumda hasar ve baskı alır, taahhütlü durumda keyfî savunmaya geçmez') yorumudur.
- Gard kırılması bossu artık 0,8 sn kesmiyor (tasarım §3.4: 'rakip otomatik olarak hareketsiz kalmaz'). Gard kırıkken boss açık durumda; büyük açıklık yalnız çifte kırılmada. Taban sınıfın gard duruşunu 0,2 sn kesmesi korundu.
- Özel (ağır işaretli) zincirde baş hamle Perfect Parry'ye de dayanıyor; ara adımlar 'belirli kesilebilir adımlar' olarak her Parry'de kesiliyor. Oyuncu zayıf halkanın ikinci vuruş olduğunu öğreniyor. Akışkan (hafif) zincir ve kombo adımları normal Parry'de sürüyor.
- Saptırılan boss mermisi eski kısa kesintiyi koruyor (kontrol sınırıyla) ve gard baskısı yazmıyor. Böylece mermi halkasının her mermisi gardı eritmiyor.
- Çifte kırılma olgusu (DoubleBreak) birincil ödül üretmesin diye ikincil olgu (derinlik 1) olarak yayımlanıyor. XP ve Tempo değerlendirmesi P9'a bırakıldı. Kural bütün düşmanlara uygulanıyor (tasarım §3.4), sınıf tablosu Normal/Elit/MiniBoss/Boss. EnemyWarden.ShapeIncomingDamage'a base çağrısı eklendi, açıklık hasar çarpanı Warden'da da çalışıyor.
- Eski iki fazlı profillerde 2. faz artık can eşiğinin yanı sıra 1. fazda 3 gard kırılmasıyla da başlıyor (BossRules.legacyPhaseGuardBreaks; 0 verilirse yalnız can eşiği). Altı asset'in kendi verisi değişmedi.
- Boss baş hamleleri de gerçek erişim kuralına (ClampToReach) girdi: profildeki 99 üst menzil atılma erişimine iniyor. Hazırlığı 0,3 sn'nin altındaki boss adımlarında atılma 1,9 birimle sınırlandı. Sahte gecikmeli uyarının erişimi 2,6'ya çekildi (ValidateRepertoire uyumu).
- Çağırmada oda içi denetimi, oda prefab'ındaki tetik olmayan çarpışma kutularının birleşim sınırıyla yapılıyor. Geometri bilinmiyorsa eski görüş/engel kontrolüne güveniliyor.
- PrePlayAudit OD-3 benzetimi yeniden yazıldı. Binde 2,5 sınırı artık çizelge kaynaklı sıkışmaya uygulanıyor; toplam (deneme oyuncusunun geçmişi yeniden kurulamayan durumlar dahil) binde 4'ü geçmemeli. Gerekçe: boss zinciri Parry'de sürdüğü için 'formsuz, boss + destek' odasında toplam 13/3609 oldu; çizelge kaynaklı kısım 8, binde 2,5'in altında. P7'nin kendi yorumu bu farkı denemenin gösterim sınırı olarak tanımlıyordu. 20 kat azaltma şartı korundu.

### P9 — Ekonomi, Ölçü, Nabız, XP, perk uyarlaması

- §8.3 açık sorusu (plan varsayımı): normal başarılı Parry İnsan Kalbi'ni ilerletir. Dengeli Clash 'kazanılan Clash' sayılmadığı için ilerletmez; Kanlı Kabul varsayılan olarak adım üretmez.
- İnsan Kalbi 'eylem başına bir adım' kuralı oyuncu eyleminin şerit seri numarasıyla uygulanır: kaçınmada Hareket şeridi, Parry ve Clash'te El şeridi. Aynı Parry penceresi iki tehdidi karşılarsa tek adım üretir. Eski 0,15 sn genel bekleme kaldırıldı.
- Savunma Bütçesi havuzu anlık canlı düşman sayısını izler: büyüyünce fark hemen kullanılabilir olur (yeni dalga yeni tehdit getirir), küçülünce kalan tavana kısılır. Alacak'a yalnız havuz eksiği yazılır; tekrar çarpanının kestiği pay yazılmaz, böylece aynı hamleyi farm'lamak alacak biriktirmez. İlerleme artık tekrar basamağını geri almaz; basamak yalnız 4 sn'de bir zamanla geri gelir.
- Parry baskısı kırılması: normal kırılma ilerlemesinin %40'ı (pressureBreakProgressMultV3), rakip başına en çok 2 kez. Sayılar asistan varsayımı.
- Ceza Tempo kayıpları asistan varsayımı ve hepsi yeni alan: düşman bloğu 0 (olağan baskı), Parry 4, Perfect Parry 8, ClashCrushed 6, kırılan gard 4. TempoChangeCause.Other ile uygulanır; Hazne karşılamaz ve TierDown XP cezası zincirlenmez.
- XP: AttackParriedByEnemy Cadence -2, AttackPerfectParriedByEnemy Cadence -3 (okunur ritim cezası). Blok cezasız. PatternBroken aynı kökte yayımlandığı için kök ve ağaç başına 'en büyük ceza' kuralıyla üst üste binmez. (rakip, hamle) tekrar kuralı: 2 olay serbest, olay başına -0,2, taban 0,3. Riposte Parry ağacına +8.
- Kalıbı bozan 'ağır sendeleme' olarak savunulmamış HeavyDamageTaken, PlayerGuardBroken ve ClashCrushed kullanıldı. Normal düşman Parry'si ve blok kalıbı bozmaz. Kanlı Kabul ya da Gard ile kısmen alınan ağır isabet de bozmaz.
- Zorunlu bekleme Es ölçümü için 'sonraki yasal eylem' olarak saldırının en erken yasal anı (NextAttackReadyTime = ActionResolver.EarliestLegal(Attack)) alındı; V notasının savuruş sonu kuralıyla tutarlı.
- Kontrol direnci katkıları toplanmaz, en büyüğü alınır; tavan maxPunishResist01 = 0,4. P02 0,2, H23 0,4 (ağır cezada İrade harcar), H26 0,3 (kararlılık halinde), P24 0,3 (Clash yenilgisinde enerji harcar). I23 ve I15 kendi kontrol çarpanları kadar direnç verir. O03 Dirençli Zirve bilerek ceza kilidine bağlanmadı: tasarım 8.1 'T3/T4 düşman Parry'si veya ezici kaybın cezasını silemez' diyor; O03 yalnız sendeleme direnci olarak kaldı.
- Başarısız (boşa ya da yanlış yön) Parry ve Kanlı Kabul beklemesi 'ceza beklemesi' sayıldı: perk ve dış indirim çarpanı 1'in altına inemez, CooldownLedger iadesi işlemez (Ek A P03 'yanlış yön başarı olmaz', D01 'zorunlu bedel korunur'). Uzatan çarpan yine işler.
- Sayı uzlaşmasında plan tablosu esas alındı. Human formunun asset'teki eski parryWindowMultiplier=1,2 ve formDodgeInvulnerability=0,2 değerleri artık V3 sayılarını değiştirmiyor. İnsan formunun V3 farkı sektör açısında (55° / 45°) kalıyor; bu, İnsan'ın V2'deki geniş Parry penceresi ve uzun Dash dokunulmazlığı avantajını kaldırıyor. Design §7 'güvenilir i-frame / daha güvenilir Parry penceresi' rakamsız; tablo sayısı uygulandı. Oynanışta zayıf gelirse yeni V3 alanlarıyla geri verilebilir.
- Parry penceresinin Tempo hızına bölünmesi (T3'te pencere 0,12 sn) V2 kuralı ve plan tablosuyla çelişen bir uyumsuzluk sayıldı ve kaldırıldı. CombatDirector'daki adalet modeli de aynı kurala çekildi.
- P05'in eski 'Parry'den sonraki ilk isabete denge' işareti (SteelVoicePerk) kaldırıldı; V3'te Parry gard baskısı ParryReactionContext.guardPressureMult üzerinden doğrudan uygulanıyor. BehaviourSteelVoice sabiti emekli olarak kaldı.
- P13'ün geçici istatistik ömrü 0,15 sn'den 0,4 sn'ye uzatıldı; kısaltma artık pencere başarıyla kapanınca uygulandığı için katkı pencere boyunca yaşamalı.

### P10 — Saldırı Baskısı (inceleme düzeltmeleri)

- Vahşi boss kimliği (İblis gölgesi) yük Parry'si 0,90 ile kaldı; plan P10 profil listesine eklendi. Bu kimliğin blok, sıyrılma ya da zırhlı karşılığı yok; yük Parry'si olmasa düzensiz spam onu hiç savunmasız bırakırdı (kullanıcı kuralı). Eşik teknik kimliğin 0,85'inden geç. Perfect yine yalnız okumayla (bu kimlikte Perfect yok).
- Yük artışına yenilik indirimi eklendi (tasarım §3.3 "farklı hamleler, açı ... ile baskıyı yönetir"). Hamle şekli yüke yazan son 3 saldırıda yoksa ×0,75, geliş yönü önceki saldırıdan 40°'den fazla saptıysa ×0,75 uygulanıyor. Zamanlama (ritim) yükü hiç azaltmıyor; taban 0,5625 > 0 olduğu için 0,6 sn'den sık spam her eşiğe ulaşıyor. Sayılar asistan varsayımı.
- Yük sönmesi 0,18/sn'den 0,35/sn'ye çıktı (gecikme 0,6 sn aynı). Bu P10 alanı hiçbir asset'te serileştirilmediği için yeni ad gerekmedi.
- Duelist'in pasif gardı plan P10'daki "baskı (max)" kuralından ayrıldı. Okuma eşiği aynı (0,30 / elit 0,25), yük için kendi eşiği var (yeni alan guardUpLoadThreshold: 0,50 / elit 0,45). Kalkış görünür ('GARD'); kaldıran vuruş gardlanmıyor ve düşman savununca, kırılınca ya da saldırıya geçince gard iniyor. Gerekçe: "gösterilmeden kullanılmaz" ve "savunmadan sonra nefes" kuralları.
- Düşman savunamıyorken (CanActivelyDefend false: kırık, sendeleme, kendi hamlesi/toparlanması, boss açık ya da taahhütlü; ayrıca boss senaryolu arası) gözlenen saldırı yük ve nefes sayacına yazmıyor, okuma kanalı gözlemeye devam ediyor. Kırılma (ClearLoad) nefes sayacını da başlatıyor.
- Normal Parry geri tepmesi "oyuncunun başarılı savunması" sayıldı (yük yarıya, olgu yolu). Yükü sıfırlayan yalnız gerçek sendeleme: gard ya da denge kırılması, Perfect kesmesi, ezici Clash kesmesi, çifte kırılma.
- Kalabalık oda yedeği: Berserker'e saldırı olmayan, tepkisel zırhlı duruş (armored_brace: 0,10 / 0,55 / 0,25 sn, bekleme 2,5 sn) eklendi. Zırhlı karşılık direktör/adalet kirasını alamazsa bu duruş deneniyor. Assassin'in sıyrılması zaten saldırı değil, kira istemiyor.
