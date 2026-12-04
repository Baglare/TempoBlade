# Vahşi ve Dev; yarık zekâsı (Dalga 3, hat 3D)

Durum: **uygulandı (2026-12-04); kullanıcı kararları işlendi (2026-12-05, §11). Play denemesi bekleniyor.** Oyundaki adlar artık **Zemberek** ve **Kıyıcı**; belgede eski adlar (Vahşi, Dev) iç ad olarak geçebilir. Dal `hat-3d/vahsi-dev`. Bu belge iki düşmanın kimliğini, davranışını, dengesini, oda yerleşimini, bütün düşmanlar için yarık zekâsını, üretim sonucunu ve doğrulama durumunu tutar. Kararlar asistanındır; kullanıcı onayı bekleyenler sondaki "Açık kararlar"dadır.

## 1. Özet

| | Vahşi (`EnemyBerserker`) | Dev (`EnemyColossus`) |
|---|---|---|
| Kimlik (oyundaki ad, kullanıcı kararı) | **Zemberek** (`enemy_mainspring`) | **Kıyıcı** (`enemy_shoveler`) |
| Bir cümle | Kurulmuş bir yay: boşalana kadar durmaz, kenarı görmez. | Kıyı ile kıyıcının arasında: oyuncuyu yarığa kürer; arkasına geçen onu yarığa gönderir. |
| Yarık kuralı | Kenardan çekinmez; ağır darbeyle **hemen** düşer. | Kenardan çekinir; ağır darbede **tutunur**, ikinci vuruş düşürür. |
| Denge | Taban 16 → **18**, 8/8 hamle bantta (açık kapandı). | Değişmedi (14, 2/2 bantta). |
| Odada | Room_07 (ortak), Route_Human_03, Route_Demon_01, Route_Demon_03. | Route_Human_01, Route_Human_03, Route_Demon_03. |

Yeni mekanik sayısı bilerek düşük tutuldu: oyuncunun öğreneceği yeni kural yok; mevcut iki kural (yarığa düşme, elit tutunması) iki düşmanın kimliğine bağlandı. Yarık zekâsı tek ortak katmandır. İçindeki tek yeni davranış "vurmadan önce yer değiştir"dir (bölüm 5); kenardaki oyuncunun hissini değiştirir.

## 2. Kimlik

### Zemberek (Vahşi)
- **Görünüş:** göğüs zırhının yerinde açık bir zemberek. Altın sarımın içinde mor ışıklı ikinci sarım var, merkezinde ışık çekirdeği. Sırtta dönen kurma anahtarı (yardımcı kemik `Spring_KeySpin`, 120°/sn). Yüz, tek akrepli kadran miğfer. Silahı uzun saplı, geniş ve kare uçlu satırdır; sırtında altın mandal dişleri, ağzı boyunca ince ışık var. Fabrikaya yeni silah türü olarak eklendi (`cleaver`). Bel altında altın kenarlı deri şerit etek.
- **Fikir:** Vahşi'nin oyundaki davranışı zaten "kurulmuş yay": üç adımlı zincir sarsılmaz, son darbeden sonra büyük açıklık. Görünüş bu davranışın kendisi. Oyuncu göğsü ve anahtarı görünce "bu kurulmuş, boşalacak" diye okur.
- **Neden zemberek:** insan tarafının dili "Mühürlü Düzen" (altın, kabin içi ışık). Zemberek düzenin aleti, ama burada taşan bir güç. Başka oyunlardan alınmış bir kalıp değildir; iblis kıymığı ya da kas yığını gibi beklenen "vahşi" görünüşünü bilerek kullanmadım.

### Kıyıcı (Dev)
- **Görünüş:** önü tek parça, faset yüzlü obsidyen taş göğüs. Kenarları koyu bordürlü; ön kollarda, omuzlarda ve dizlerde taş plakalar var. Arka koyu plaka, üzerinde dikey yarık çatlakları ve sırttan çıkan ışıklı kıymıklar taşır; yanlardan iblis boşluğu (yıldızlı nebula) görünür. Başı küçüktür, omuzların arasına gömülüdür; öne eğik iki boynuzu var. Elinde kısa saplı, geniş taş kürek var; kürek yüzünde boydan boya tek ışık çatlağı uzanır. Kürek de yeni silah türüdür (`shovel`).
- **Fikir:** adı Türkçe bir sözcük oyunu. "Kıyı" yarığın kenarıdır, "kıyıcı" acımadan kesen. Düşmanın görevi oyuncuyu kıyıya kürümek. Kodda zaten olan bölgesel zayıflık (arkadan ×2,2 denge hasarı) görünüşe çevrildi: ön sağlam taş, arka çatlak ve ışık sızıyor. Arkaya geçen oyuncu zayıf noktayı görür.
- **Ters çevirme anı:** Kıyıcı oyuncuyu kenara sıkıştırır. Oyuncu atılmayla arkasına geçerse yarığa dönük kalan Kıyıcı'dır. Tek ağır sırt darbesi onu kenarda tutundurur (`IRiftTeeter`, elitle aynı 1,1 sn), ikinci vuruş yarığa düşürür. Yeni kural yok; elitlerin tutunma kuralı bu sınıfa da açıldı.

Oyundaki adlar **Zemberek** ve **Kıyıcı** (kullanıcı kararı 2026-12-05): `EnemySO.enemyName`, TempoPedia sayfaları ve kurulum aracı (`CombatOverhaulSetup`). Kod sınıfları (`EnemyBerserker`, `EnemyColossus`) ve varlık adları değişmedi.

## 3. Davranış
Zemberek'in zincir, hücum, geniş süpürme, sıçrayıp ezme ve elit öfke kuralları, Kıyıcı'nın yer vuruşu, süpürme, süper zırh ve bölgesel zayıflığı değişmedi (Combat V3 / Overhaul kodu). Bu hatta değişen yalnızca şunlar:

- **Zemberek kenarı görmez** (`HeedsRiftEdge = false`). Yarık zekâsının kenar dikkati onda kapalıdır: kenarda yavaşlamaz, atılması kenarda kısalmaz. Yine de yarığa kendiliğinden düşmez, çünkü yarığın kolideri katı engeldir. Bunun sonucu bir fırsattır: zincirin sonunda kenarda soluklanan Zemberek tek ağır darbeyle yarığa gönderilebilir.
- **Kıyıcı tutunur** (`EnemyColossus : IRiftTeeter`). İlk ağır darbede kenarda 1,1 sn tutunur, ikinci vuruşla düşer. Vurulmazsa toparlanır ve geri itilir. Boss ve mini boss hiç düşmez; Kıyıcı normal sınıftadır.
- Oyuncuyu kenara sıkıştırma ve yarığı dolaşma, aşağıdaki ortak katmandan gelir (bütün düşmanlar).

## 4. Denge: Vahşi açığı kapandı
`denge-1-tur.md`'de Vahşi bilinen açıktı: zincir ×1/×1/×1,6 ve hücum ×0,9 tek tabanla ağır banda (18–25) sığmıyordu (5/8 hamle bantta). Çarpanlar zincirin yükselişini koruyarak sıkıştırıldı, taban 16'dan 18'e çıktı (`Enemy_Berserker.asset`). Zamanlamalar değişmedi.

| Hamle | Eski çarpan | Yeni | Hasar (taban 18) |
|---|---|---|---|
| chain1 / chain2 / chain3 | 1 / 1 / 1,6 | 1 / 1,1 / 1,3 | 18 / 19,8 / 23,4 |
| charge | 0,9 | 1 | 18 |
| wide_sweep | 1,3 | 1,2 | 21,6 |
| leap_slam | 1,5 | 1,3 | 23,4 |
| crushing_punish | 1,5 | 1,3 | 23,4 |
| armored_counter | 1,3 | 1,1 | 19,8 |
| rage_cleave_1 / 2 / rage_finisher (elit) | 1,2 / 1,25 / 1,7 | 1,05 / 1,15 / 1,4 | elit çarpanıyla |

`py -3 Tools/Balance/denge_hesap.py --denetle`: Vahşi 8/8 hamle bantta (18–23,4), `BILINEN_ACIK` boş. Kalan tek hedef dışı satır Doğum Pençesi'nin saniyelik hasar oranıdır (0,72); hat 2D'nindir, bu hatta dokunulmadı.

Zincirin son darbesi artık "üç kat" değil "yükselen üçüncü"dür. Kimlikteki büyük açıklık hasardan değil zamandan gelir (chain3 toparlanma 1,4 sn); bu korunur.

## 5. Yarık zekâsı (bütün düşmanlar)
Kullanıcı isteği: düşmanlar yarığı tanısın, kendiliğinden düşmesin, kenarda dikkatli olsun, oyuncuyu kenara sıkıştırmaya çalışsın. Genel olsun ki ileride Kralın Komutanı'nın "emir noktası" aynı yapıyı kullanabilsin (o boss bu hatta yapılmadı).

**Zaten doğru olan:** düşman hiçbir zaman kendiliğinden düşmüyordu. Yarığın kolideri katıdır, düşüş yalnız ağır darbeyle olur (`AstralArenaProps`). Bu hat bunu bozmadı; test ayrıca kanıtlar.

**Yapı:** `EnemyFieldPoints` (yeni, saf mantık, `Enemy/Brain/EnemyFieldPoints.cs`), hareketin okuduğu tek alan noktası kaydıdır. Her nokta: sahip, tür (`Hazard` boşluk, `Rally` toplanma), sahne merkezi, yarıçap, süre. `AstralArenaProps` oda açılınca yarıklarını `Hazard` olarak yazar, kapanınca siler. Yeni bir tehlike ya da emir noktası yalnızca kayıt eklemekle hareket koduna girer.

**Kurallar** (`RiftAwareness`, aynı dosya):

| Kural | Değer | Kim |
|---|---|---|
| Dolaşma: hareket yönünün boşluğa giren bileşeni atılır, hedefin olduğu yandan teğet seçilir | — | bütün düşmanlar (`EnemyLocomotion.Steered`) |
| Kenar bandı: bantta boşluğa yürümez, yavaşlar | 1,6 m, hız en az ×0,55 | çekinenler |
| Çekinmeyenlerin payı | 0,35 m | Zemberek, boss, mini boss |
| Atılma kısalır: taahhüt edilen atılmanın bitişi kenara 1,1 m'den yakın olmaz | 1,1 m | çekinenler |
| Sıkıştırma: oyuncu kenara 3,5 m'den yakınsa yaklaşan ve bekleyen düşman oyuncunun açık tarafına dizilir (kişi başı sabit ±55° yayılım) | 3,5 m | `CornersAtRift` (varsayılan hepsi) |
| Sıkıştırma, saldırı kararı: kendi açısından 35°'den uzak düşman vurmadan önce en çok **0,6 sn** yer değiştirir (menzil içindeyse aynı uzaklıkta yan adım), sonra 2 sn serbest saldırır (kullanıcı kararı 2026-12-05: baskı artsın; önce 1,2 sn) | 0,6 / 2 sn | taban konumlanmayı kullananlar: Piyade, Düellocu, Vahşi, Dev (konumlanmasını kendisi yazan türler beklemez: boss, suikastçı, kamikaze, muhafızlar, menzilliler) |
| Toplanma: kayıtlı `Rally` noktası varken saldırı kararı gelene kadar oraya yönelir | — | bütün `EnemyBrain` |

- **Kim çekinir:** `EnemyBrain.HeedsRiftEdge`, varsayılan olarak Normal ve Elit sınıflardır, yani yarığa düşebilenler. Boss ve mini boss düşmez, yalnız dolaşır. Zemberek bilerek çekinmez.
- **Sıkıştırma kaçış kuralını ezmez:** `EscapeLanes.WouldSeal` önce gelir. Yaklaşma açısı oyuncunun son kaçış boşluğunu kapatacaksa sıkıştırma adımı atılmaz. Oyuncu kenarda kıstırılır ama hapsedilmez.
- **Açık taraftan dolaşma:** sıkıştırma adımı açıyı her zaman açık taraftan döndürür, boşluk yönünü (±180°) asla geçmez (`RiftAwareness.StepAroundOpenSide`). En kısa açı yolu boşluğun içinden geçiyordu. Kenar itişi düşmanı geri yolladığı için düşman oyuncu ile boşluk arasında takılıyordu. Menzil içindeki yan adım "fazla yakınsa geri çekil" adımından önce gelir; boşluk tarafındaki düşman için geri çekilmek boşluğa yürümek demekti. Adımın hedefi en az 0,35 m ileride durur (`RiftAwareness.MinStepArc`); kare başına birkaç santimlik hedef hareketin durma payının içinde kalıyor, orta mesafede bekleyen düşmanı yerinde tutuyordu.
- **Neden "vurmadan önce yer değiştir":** İlk sürüm yalnız yaklaşma ve bekleme halkasında yön değiştiriyordu. Kontrollü ölçüm (bölüm 8) bunun etkisiz olduğunu gösterdi. Dört düşmanlık kalabalıkta bütçe kimseyi reddetmiyor, düşmanlar zamanlarının çoğunu saldırı döngüsünde geçiriyor ve her saldırı durdukları açıdan geliyor. Kendi çözümüm: kenardaki oyuncuya açık taraftan gelmeyen düşman önce yer değiştirir. Bekleme yalnız bu yan adımı kullanan türlere uygulanır; konumlanmasını kendisi yazan türe (boss gibi) beklemek hiçbir şey kazandırmadan saldırı süresi yedirirdi. Bedeli kenarda saldırı temposunun biraz düşmesi (son kodla iki ölçüde vuruş anları %3–4 az; adım alt sınırından önceki ara sürümlerde %10–18 azdı, çünkü düşman yerinde sayarken de bekliyordu). Tehlikeli konum aynı zamanda kısa bir nefes verir; oyuncu bunu kaçış için kullanabilir. Açık karar 7.
- **Emir noktası (ileride):** Kralın Komutanı bir `Rally` noktası yazar (`EnemyFieldPoints.AddRally`, süreli). Düşmanlar saldırı kararı gelene kadar oraya toplanır. Bugün yalnız altyapı ve test vardır; oyunda bu noktayı yazan bir şey yok.

## 6. Oda yerleşimi
Kural: her yerleşim aynı dalgadan yaklaşık aynı toplam canı çıkarır. Koşu süresi oda sayısından gelir, düşman sayısından değil (`RunLayout`), bu yüzden süre şişmez. Hepsi yarıklı arenalarda (fay ve meydan): yarık zekâsı ve Kıyıcı'nın ters çevrilmesi ancak orada olur.

| Oda | Arena | Dalga | Değişiklik (can dengesi) |
|---|---|---|---|
| Room_07 (ortak) | fay (kırık) | 2 | Piyade 2 + **Vahşi** (kosu_yapisi_uygula.py'de) |
| Route_Human_01 | fay (kırık) | 2 | Kamikaze çıktı, Kâhin 3→2, **+ Dev** (−305 / +320) |
| Route_Human_03 | meydan (kırık) | 1 | Suikastçı 4→2, **+ Vahşi** (−120 / +150) |
| Route_Human_03 | meydan (kırık) | 3 | Kamikaze 4→1, Dasher 4→3, **+ Dev** (−280 / +320) |
| Route_Demon_01 | fay (bütün) | 2 | Düellocu 3→2, **+ Vahşi** (−145 / +150) |
| Route_Demon_03 | meydan (bütün) | 1 | Piyade 4→2, **+ Vahşi** (−200 / +150) |
| Route_Demon_03 | meydan (bütün) | 4 | Dikişçi 5→2, **+ Dev** (−300 / +320) |

Betik `Tools/Balance/vahsi_dev_uygula.py` (tekrar çalıştırılabilir, `--kontrol` yalnız denetler). Ortak bölümdeki Room_07, `kosu_yapisi_uygula.py`'nin sahibidir ve orada yazılır. Hiçbiri elit doğmaz (`eliteSpawnMode 0`). Usta zorlukta ilk karşılaşma Room_07'dir.

## 7. Üretim (model ve klipler)
Hepsi Asset Studio V2 ile, ücretli API kullanılmadan Blender'da üretildi.

**Gövdeler**

| Gövde | Spec | Üçgen | Kemik | Doku (ana / astral) | `char inspect` |
|---|---|---|---|---|---|
| Zemberek | `specs/characters/enemy_mainspring.json` | 16 135 | 62 (8 kumaş) | 2048 (714 px/m) / 256 | 0 hata, 0 uyarı |
| Kıyıcı | `specs/characters/enemy_shoveler.json` | 10 065 | 53 | 2048 (777 px/m) / 1024 (968 px/m) | 0 hata, 0 uyarı |

- Fabrikaya (`blender/char_head.py`) iki yeni silah türü eklendi:
  - `cleaver`: uzun saplı satır; sırtında altın cırcır dişleri, ağzında ışık şeridi.
  - `shovel`: kalın saplı, geniş ve yassı kürek; yüzeyinde dalgalı ışık çatlağı.
- Zemberek'in sırtındaki kurma anahtarı ayrı bir yardımcı kemikte (`Spring_KeySpin`) döner.
- Kadran yüzün iç tarafına düşüyordu (`headScale` başı içe çekiyor). Kadranı ve Kıyıcı'nın gözlerini iki denemede öne aldım.
- Çıktılar `Assets/_Project/Art/Generated/Characters/<id>/` altında. Taslak sayfaları ve yüz görünüşleri `D:/TempoBladeStudio/work/character/<id>/taslak*.png` içinde.

**Klipler (17, hepsi kabul eşiğinden geçti)**

| Tür | Duruşlar | Saldırılar |
|---|---|---|
| Vahşi | Idle, Walk, Run, Hit, Stagger | RTL, LTR, Overhead, Thrust, Slam |
| Dev | Idle, Walk, Run, Hit, Stagger | Slam, RTL |

- Duruşlar Piyade ve Boss duruşlarından türetildi. Zemberek nefeste göğsünü şişirir; Kıyıcı ağır ve geniş durur.
- Saldırıların zamanlaması `EnemyMoveLibrary` ile aynı. Dört klip ikinci denemede geçti:
  - **Vahşi RTL:** zincirin ilk adımında oyundaki toparlanma 0,12 sn. Bu kadar kısa bir toparlanmada dirsek sıçrıyordu (42,8°, sınır 30°), uç hızının tepesi de darbeden sonraya kayıyordu. Klibin toparlanmasını 0,45 sn yaptım. Oyunda sonraki zincir adımı toparlanmayı zaten keser; sürücü klibi hamlenin gerçek süresine göre hızlandırır. Not spec'in `mechanics.source` alanında.
  - **Vahşi LTR (180°) ve Dev RTL (200°):** etkin evredeki süpürme, yayın %70'inden azdı (95° ve 105°). Darbeden sonraki savuruşu genişlettim: 137° ve 152°.
  - **Dev Slam:** uç hızının tepesi darbeden 5 kare önceydi. Bekleme anahtarını hazırlığın %86'sından %92'sine taşıdım; iniş kısa ve sert oldu, tepe darbeye 3 kare kala.
- Önizleme videoları ve yoğun kare sayfaları `Docs/AssetStudio/onizleme/hamleler/<klip>/` altında. Bu klasör izlenmez, commit'e girmez.
- Üretim günlükleri `D:/TempoBladeStudio/work/hat3d/<klip>.json` içinde.

## 8. Test
Bütün koşular izole kopyada (`D:/TempoBladeStudio/unity/TempoBlade`), sırayla ve kilitle yapıldı; ürün adı `TempoBlade_AstralTest`. Her koşudan sonra kullanıcı kayıtları (TempoBlade, TempoBlade_Izole), ayarlar ve kopyanın ayar, sahne, prefab ve veri dosyaları aynı kaldı.

| Test | Sonuç |
|---|---|
| `bash Tools/compile-check.sh` | Assembly-CSharp 0 hata, Editor 0 hata |
| `bash Tools/OmurgaHarness/run.sh` | 888/888 (grup 39 yarık zekâsı, grup 40 Vahşi denge bandı ve oda yerleşimi; ikisi de sonda) |
| `bash Tools/OverhaulHarness/run.sh` | 5353/5353 |
| Unity `vahsidev` (`-tbVahsiDev`, yeni) | 36/36, iki kez (son kod) |
| Unity `odalar` regresyonu | 219/219 (yeni `toparlananElitKenaraDonmez` dahil) |
| Unity `oyun` regresyonu | 71/71 |
| `studio slice build` (izole kopya) | başarılı (48 sn) |
| 17 klip `anim/stance build` kabulü | 17/17 (4 klip ikinci denemede) |
| `char inspect` | 2/2, 0 hata 0 uyarı |

**`vahsidev` neyi ölçer** (`AstralGameplayPlaytest.VahsiDev.cs`; Hub'dan koşu başlar, Room_07 yarıklı oda):
1. Kenara itilen Piyade ve Vahşi kendiliğinden düşmez.
2. Yarığın karşı yakasındaki Piyade yarığı dolaşıp oyuncuya ulaşır (4,3 → 1,6 m), kenara 1,1 m'den fazla sokulmaz.
3. **Sıkıştırma, kontrollü:** oyuncu kenara 0,9 m'de sabit. Aynı dört doğuşla önce sıkıştırma kapalı (kontrol), sonra açık koşulur; son 2,5 sn'de düşmanların oyuncunun açık tarafına göre ortalama yönü ölçülür. Geçme koşulu: açık − kapalı ≥ 0,2, açık taraf payı artar ve ≥ 0,6.
4. Vahşi kenardan çekinmez ve ağır darbeyle hemen düşer; Dev tutunur, ikinci vuruşla düşer.
5. Emir noktası (`Rally`): kayıtlıyken Piyade oraya yönelir (4,2 → 1,5 m).
6. Görünüm: iki türde yeni gövde, 5/5 duruş, 8/8 ve 2/2 saldırı klibi V2 setinden; ekran görüntüleri.
7. Yarıksız odada boşluk kaydı kalkar; Dev, Route_Human_01'de doğar.

**Sıkıştırma ölçüsünün geçmişi (dürüst kayıt):** İlk sürüm mutlak eşikle ölçüyordu ve 0,25–0,35 arasında gidip geldi. Kontrollü ölçü ilk denemede gerçeği gösterdi: kapalı 0,13, açık 0,09, yani sıkıştırmanın etkisi yoktu; önceki değerler kalabalığın doğal dağılmasından geliyordu. İz kaydı (düşman başına açı, uzaklık, durum) üç nedeni gösterdi ve üçü de düzeltildi: (1) saldırı döngüsü konumlanmaya zaman bırakmıyordu, bu yüzden "vurmadan önce yer değiştir" eklendi; (2) en kısa açı yolu boşluktan geçiyordu, bu yüzden açık taraftan dolaşma eklendi; (3) "geri çekil" adımı boşluk tarafındaki düşmanı kilitliyordu, bu yüzden yan adım önce geldi. (4) Bekleme halkasının kare başı adımı (birkaç cm) hareketin durma payının içinde kalıyordu ve orta mesafedeki düşman hiç kımıldamıyordu; adıma 0,35 m alt sınır kondu. Ara sonuçlar: (1–3)'ten sonra 0,30–0,46; (4)'ten sonra 0,66. Son durum, son kodla iki koşu: kapalı 0,12 → açık 0,66 ve kapalı 0,09 → açık 0,61; açık taraf payı ikisinde de 0,75 → 1,00.

**`elitTutunma` (odalar) sağlamlaştırıldı:** Bu hattın bir `odalar` koşusunda "geri itildi" ölçüsü bir kez düştü. Ölçü tutunma bittikten 0,5 sn sonra tek noktadan alınıyordu; o arada elitin kendi yürüyüşü sonucu değiştirebiliyordu. Ana oturumun önerisiyle ölçüm itmenin hemen arkasına alındı: tutunma bitene kadar her kare beklenir, sonraki 0,25 sn'deki (itme 0,16 sn) en büyük yarık uzaklığı ölçülür; eşik aynı (+0,3 m). Yeni denetim `toparlananElitKenaraDonmez`: toparlanan elit sonraki 1 sn içinde tutunduğu kenardan daha yakına dönmez. İki ölçüde 0,50 m'de tutundu, sonraki 1 sn'de en yakın 2,02 ve 1,95 m'de kaldı. Bu ölçüde oyuncu kenardan 10,6 m uzaktaydı; oyuncu kenardayken (sıkıştırma devredeyken) toparlanan elit ayrıca ölçülmedi.

## 9. Denenmeyen ve bilinen sınırlar
- **Saldırı başladıktan sonra açı değişmez.** Sıkıştırma kararı vurmadan önce verilir. Başlamış bir hamle (hazırlık, darbe, toparlanma) durduğu açıdan biter; zincirin sonraki adımı da beklemeden gelir. Bu yüzden bir düşman açık tarafa geçmeden bir zincir bitirebilir.
- **Kurma anahtarı durumu okutur (2026-12-05, açık karar 5):** `IVisualSpinRate` kancası (`AstralCharacterVisual`). Zemberek'te boşta ×1, zincir ve hücumda ×1,6, elit öfkesinde ×2,6; zincir sonu açıklığında durur ("boşaldı, şimdi senin"). Hız ~0,15 sn'de geçer. Yalnız görünüm; `vahsidev` senaryosu `anahtarAciklikDurur` ile ölçer. Oyunda gözle okunurluğu denenmedi.
- **Kumaş kemikleri ve temas testleri koşmadı.** Zemberek'in eteğindeki 8 kumaş kemiği yalnız `char build` ölçüsünden geçti; oyunda sallanma ve çarpışma gözle denenmedi. `char_deform` (deformasyon denetimi) de çalıştırılmadı.
- **Performans ölçülmedi.** Zemberek 16 bin üçgen; kalabalık bir odada (Dev + Vahşi + 4 düşman) kare süresi ölçülmedi.
- **Vahşi RTL klibinin toparlanması oyundakinden uzun** (0,45 sn ve 0,12 sn). Oyunda zincirin sonraki adımı keser. Zincir dışında tek başına oynarsa (sürücü yakın hamle ararsa) klip hızlandırılır.
- **Room_03 temizlenmeden geçiliyor.** Unity senaryosunda Room_03 temizlenince ödül ekranı (`timeScale 0`) açılıyor ve sonraki oda yüklenemiyordu. Senaryo Room_03'ü yalnız "boşluk yok" ölçüsü için açar, temizlemez.
- **Kopyada `Enemy_Deadeye.prefab` yeniden yazılıyor.** Unity bunu yalnız izole kopyada yapıyor (hat-2a notu); dala alınmadı.
- **Elle oynanmadı.** Kullanıcı bilgisayar başında değildi; bütün sonuçlar batch testinden.

## 10. Riskler
- **Sıkıştırma sinir bozucu olabilir.** Oyuncu kenara yaklaştığında düşmanlar açık tarafı kapatır. Kaçış kuralı son boşluğu açık tutar, ama yarıklı odalarda "hep köşeye sıkışıyorum" hissi doğabilir. Ayar noktası `RiftAwareness.CornerReach` (3,5 m) ve `CornerSpread` (±55°).
- **Zemberek kenarı görmediği için kolay av olabilir.** Yarıklı odalarda oyuncu onu sürekli yarığa gönderebilir; bu bir fırsat olarak tasarlandı, ama Vahşi'nin tehdidini düşürebilir. Ölçü: Play'de Zemberek'in kaçta kaçı yarıktan ölüyor.
- **Kıyıcı'nın kürek silueti** ağır silah okumasına güvenir. Yere vuruş ve süpürme aynı silahla yapılır; oyuncu iki saldırıyı yalnızca hazırlık pozundan ayırır.
- **Genel hareket katmanı herkesi etkiler.** Dolaşma bütün düşmanlarda açıktır. `odalar` ve `oyun` regresyonu geçti, ama dar arenalarda kenar bandının (1,6 m) düşmanları yavaşlatması dövüş temposunu düşürebilir.
- **Kenarda saldırı temposu düşer.** Son kodla iki ölçüde vuruş anları %3–4 azaldı, konumlanma süresi %6–9 arttı (ara sürümlerde %10–18 ve %50 idi). Kenar hem tehlikeli hem kısa bir nefes oluyor; bu, "oyuncu kenarda baskı hisseder" amacına ters düşebilir. Ayar noktaları `RiftAwareness.CornerHold` (0,6 sn, 2026-12-05'e kadar 1,2) ve `CornerFree` (2 sn). Kısaltma nefes payını yarıya indirir; sıkıştırmanın ölçülen etkisi de azalabilir.
- **Yan doğuş geometriye bağlı.** Room_07'de yarık arka duvara yaslı; oyuncunun bir yanı duvar. Sıkıştırma testi o yandaki düşmanları öbür yandan, biraz daha uzaktan doğurur. Ölçü yine "yandan yaklaşan düşman açık tarafa kayıyor mu" sorusunu sorar, ama iki yandan gelen kalabalığı denemez.
- **Kıyıcı'nın yatay savuruşu 200°.** Klip arkaya kadar savrulur. Oyunda isabet yayı geniş olduğu için okunur, ama küreğin sırttan dönmesi kamera açısında gövdeyle örtüşebilir.

## 11. Kararlar (kullanıcı, 2026-12-05)
| # | Soru | Karar |
|---|---|---|
| 1 | Adlar | **Zemberek ve Kıyıcı.** Oyunda uygulandı. |
| 2 | Zemberek'in kenarı görmemesi | **Fırsat olarak kalır** (hiç görmez). |
| 3 | Kıyıcı'nın tutunması | **Elitlerle aynı, 1,1 sn.** |
| 4 | Sıkıştırma gücü (3,5 m, ±55°) | **Şimdilik aynı.** Kullanıcı Play'de denemedi; sert gelirse düşürülür. |
| 5 | Kurma anahtarı kancası | **Yapıldı:** zincirde ve öfkede hızlanır, açıklıkta durur (bölüm 9). |
| 6 | Yerleşim | **Room_07 kalır.** |
| 7 | Vurmadan önce yer değiştirme | **Baskı artsın:** 1,2 sn → 0,6 sn (`CornerHold`). |
