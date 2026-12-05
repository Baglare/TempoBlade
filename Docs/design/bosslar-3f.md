# Hat 3F: boss'lar ve epik ebeveynler (uygulama notu)

Tasarım: `yazi-masasi-2.md` §4 (kullanıcı onaylı). Bu not ne yapıldığını, nerede durduğunu ve neyin denenmediğini söyler. Sayılar asistan önerisidir; oynanışta elle denenmedi.

## Ortak altyapı (Aşama 1)

- **Senaryo katmanı:** `BossScript` (Enemy/Bosses). Profilin `v3Script` alanı boşsa boss eski yoldan birebir çalışır. Kancalar: beyin karesi, zorunlu hamle, hazırlık ölçeği (yalnız uzatır; adil taban kalır), can hasarı kapısı, faz girişi, ölüm, Parry ve gard kırılması. `EnemyBoss` yalnız bu kancaları çağırır (`EnemyBoss.Script.cs`).
- **Arena değişimi:** `BossArena.Shift` aynı oda nesnesinde arena verisini değiştirir: yeni çarpışma, kapılar, aktörler yeni noktalarda. Faz verisinde `arena` alanı.
- **Saniye anı:** `SecondMoment` (zaman durur, tek cümle; ya da alan kipi, zaman akar). Ebeveynlerde cümle `SecondMomentRules.Compose` ile kahramanın adını ilk kez söyler. Ad, kullanıcı kararıyla **Edge**'dir (2026-12-05); `Dalga3Kopru` `BossHeroName.Provider`'a bağlar, ilk söylenişte Ebe'nin görevi ilerler (`HikayeOlaylari.AdSoylendi`).
- **Pencere:** `ParentWindowState` (3,5 sn; yalnız ağır darbe can düşürür). Sonuç `RouteFlow.ApplyParentWindow` ile ikinci seçimle aynı yere yazılır (`RunManager.routeSecondChoice`, `parentRecord`). İlk ebeveyn açıklıkta öldürülürse dal menüsüz "öldür" olur.
- **Ses:** 60 saat tiki, 61 saat tak, 62 yarık açılır (`ses-kaynaklari.md`).

## Saniye Bekçisi (Aşama 2)

`SecondKeeperScript`, kurallar `SecondKeeperRules.cs` (`ClockRhythm`, `FrozenFieldRules`). Faz 1 metronom (0,8 sn): baş hamlelerin darbesi tike oturur (hazırlık yalnız uzar). Faz 2 (%60) çatlak saat: atlanan ve çift vuruşlar; gecikmeli vuruş atlanan vuruşa iner. Faz geçişinde donan alan: Bekçi saatin ortasına geçer, oyuncunun içinde kalan, dört boşluklu mermi halkası kurar. Mermiler 1,2 sn havada durur, alan yarım tur döner, zaman akar. Boşluk oyuncuya en çok bir saat uzaktadır. Yoldaşları hedef almaz. Yerde saat kadranı çizilir.

## Ebeveynler (Aşama 3)

Ortak iskelet `ParentScript`: faz 1 kendi salonu; faz 2 "o gece" (arena değişir); faz 3 girişinde saniye anı; faz 3 zinciri (can kilitli); Pencere. Faz 3'te kamera bütün çapaları ya da odayı ekrana alır (`IsoStage.BossFrame`). Öbür ebeveyn (öldür dalı) faz 1'i atlar; ilk cümlesi önceki Pencere'yi bilir ("Sözünü bile bitirtmedin.").

**Heroine** (`HeroineScript`):
- Faz 2: Taht Salonu'nun revakında donmuş saniyeden iki duvar dar bir koridor kurar. Heroine geri çekilerek dövüşür.
- Bohça: Heroine kaçarken gelen vuruş seker. Yalnız o dönüp vururken can düşer.
- Faz 3 Dokuz Ay: beş çapa, sekiz form; vurulursan o ay daha kırık bir cümleyle tekrarlanır.
- Dokuzuncu ay Pencere'dir (beşik).
- **Form zinciri verisi:** `Resources/Bosses/HeroineFormChain.asset` (`HeroineFormChainSO`; kod karşılığı `HeroineFormChain.Default()`; Kılıç Ustası Ayaz 3C'de aynı tabloyu okur).

**Demon King** (`DemonKingScript`):
- Faz 2: Saray Avlusu'nda donmuş halk. Altı heykel durur.
- Oyuncu bir heykelin arkasındaysa DK vurmaz, yana dolanır.
- Her saklanış sayılır (`parentRecord.hidBehindPeople`). Saniye anındaki cümle buna göre değişir ("Onlara dokunmadın." / "Onları kalkan yaptın.").
- Faz 3 Beş Yük: her yük adını söyler. Kızıl çizgiyle uyarılan şerit yarığa açılır, oda küçülür.
- Şeritte kalan oyuncu zemine itilir. Zeminin dışı boşluktur; oyuncu her karede kalan zeminde tutulur. Son zeminde diz çöker: Pencere.
- Açıklıkta öldürülürse yarığa düşer. Bu, boss'ların yarığa düşmediği kuralın tek sahnelenmiş istisnasıdır; sınıf kuralı değişmedi.

**Silahlar** (`Resources/Bosses/ParentWeapons.asset`, `ParentWeaponSetSO`): her ebeveynin iki sürümü var, Verilen ve Alınan. Güçleri aynı; açıklamaları farklı. `SaveData.unlockedWeapons`'a ve bildirime yazılır.
- **Annenin Kılıcı:** kılıç, Fay Hattı istatistikleriyle.
- **Babanın Boynuzu:** savaş çekici (`WarHammer`), ağır; Çöken Yıldız istatistikleriyle (hasar 44, hız 1,24). Kullanıcı onayı 2026-12-05.

## Rota boss'ları (Aşama 4)

**Kralın Komutanı** (`CommanderScript`; kurallar `RouteBossRules.cs` → `CommanderOrders`):
- Faz 1: doğduğu yerden önce arenanın gerisine yürür; emir ve çağırma ancak oraya varınca başlar. Arka nokta bir engelin içindeyse takıldığı yer arka nokta olur. Dibine gelinirse kısa savunma kombosu yapar; asker azalınca çağırır.
- Emir: bayrağını dibine vurur (1,1 sn uyarı); yere emir işareti koyar.
  - "Kuşat!": oyuncunun çevresinde üç nokta.
  - "Kes!": oyuncunun gittiği yolun önü.
  - "Geri!": Komutan'ın önünde kalkan.
- Uyarı biterse askerler noktalara yönelir (Hat 3D `Rally`). Emir noktası artık her düşman türünün kendi konumlanmasından önce gelir (`EnemyBrain.FollowRally`). Önceden suikastçı ve büyücü gibi konumlanmasını ezen türler emri duymuyordu; Komutan'ın çağırdığı iki asker de bu türlerdendi.
- Uyarıda ya da vuruşta Parry ya da gard kırılması emri iptal eder; askerler 1,5 sn şaşırır.
- "Yanındakini al!" yalnız yoldaş varken verilir. Yoldaşın yeri `CommanderScript.CompanionProvider`'dan okunur; 3C bağlar.
- Faz 2 (%50) kısa: askerler muhafız olur. Komutan yakın dövüşe iner: hazırlık ×1,6, aldığı hasar ×1,5.
- Ölünce mühürlü emir kâğıdını düşürür: sahnede eşya ve `OrderPaperDropped` olayı. Lilith'in görevi 3C'de.

**Heroine'in Şövalyesi** (`KnightScript`; `KnightCircleRules`):
- Çemberin (r 3,6) içinde durur, gövdesi dışarı taşmaz.
- Oyuncu dışarıdaysa mesafeli saldırır: mermi yelpazesi, yer dalgası, kalkan fırlatma. İçerideyse hızlı ve ölümcül: kısa zincir, kombo, gard.
- Faz 2 (%50): çember 2,4'e daralır. Gardı kırılınca çemberden bir adım dışarı tökezler; 1,8 sn açık kalır, sonra kapıya döner.
- Ölüm sözü: "Kapıyı... hâlâ tutuyor mu?" `KnightFell` olayı Silahtar'ın görevi içindir (3C).

## Modeller

Asset Studio karakter hattıyla (`Tools/AssetStudio/specs/characters/`), elle düzeltme yok. Üçü de `char inspect`'ten 0 hata, 0 uyarıyla geçti. Görünüm kataloğuna izole kopyadaki dilim build'i yazdı; yalnız bu üç gövdenin dosyaları ve katalog çekildi.
- **Saniye Bekçisi** (`boss_keeper`): başı yok, baş yerinde dikey bir kadran var: 12 tik, iki donuk ibre, ortada mor pim. Çok ince ve uzun obsidyen gövde. Sağ kolunun ucunda uzun altın saniye ibresi, sol elinde kısa akrep. Bacaklarının arasında hiç sallanmayan bir sarkaç. Pelerini yıldızlı boşluk.
- **Kralın Komutanı** (`boss_commander`): kapalı obsidyen zırh, dar mor vizör yarığı. Sırtına dikili emir sancağında kızıl bayrak ve mühür halkası. Belinde mühürlü kâğıt tomarları, elinde kısa kılıç.
- **Heroine'in Şövalyesi** (`boss_knight`): Heroine'in gümüş zırhı. Sırtında bir kapı kasası taşır: iki direk ve başının üstünden geçen altın kemer, kemerin tepesinde kırık bir kilit. Sol kolunda kule kalkanı, sağ elinde düz kılıç.

Deneme sayısı (en çok 3): her biri iki tam üretim. İlk tam üretim denetimde kaldı: elit modülü kapatılmıştı (boss'ta da gerekli), Komutan'da da boş bir kumaş grubu kalmıştı. Şövalye'nin kapı direkleri taslakta bir kez düzeltildi.

## Veri

`Tools/Balance/bosslar_uygula.py` tekrar çalıştırılabilir (CRLF ve GUID'ler korunur).
- **Profiller:** Bekçi, iki ebeveyn (üç faz ve arena), Komutan ve Şövalye (iki faz).
- **Adlar:** "(yer tutucu)" ekleri kalktı.
- **Silahlar:** dört silah kopyası, deterministik GUID'lerle.
- **Varlıklar:** form zinciri ve silah seti.

## Süre (kosu-yapisi.md'ye göre)

Boss 1,5–2,5 dk sayılıyor (40–60 vuruş + fazlar). Üç fazlı ebeveynde can %36'da kilitlenir; kalan can yalnız Pencere'de 2–3 ağır darbeyle gider. Bu yüzden vuruşla geçen süre fazların ilk %64'üdür.

Eklenenler:
- Dokuz Ay zinciri: ölçüm 38,9 sn, bir tekrarla; temiz geçiş ~32 sn.
- Saniye anı: 3,2 sn.
- İki arena geçişi: 2 × 1,2 sn.
- Pencere: ≤3,5 sn.
- Heroine faz 2'de bohça kuralı: vurulabilir an azalır.

Tahmini fark, aynı boss'un tek fazlı hâline göre **+0,5 ile +1,0 dk**. Bu, "en çok yaklaşık 1–1,5 dk uzun" sınırının içinde. Demon King'in Beş Yük'ü zincirden kısa (beş vuruş, ~20 sn). Ölçüm izole senaryodadır; gerçek oyuncu süresi değildir.

## Testler

- **Saf kurallar:** harness grupları 3F-1…3F-6 (`Tools/OmurgaHarness/BosslarTests.cs`).
- **İzole Unity:** `-tbBosslar` (`AstralGameplayPlaytest.Bosslar.cs`, kip `bosslar`).
- **Görüntüler:** `work/hat3f/goruntu/`.

## Denenmeyenler ve açık işler

- Elle oynanmadı. Parry testte doğrudan tepki çağrısıyla, gard kırma ağır darbe verisiyle yapıldı.
- Yoldaş sistemi bu dalda yok. `TargetsCompanions`, "Yanındakini al!" ve Şövalye'nin "yoldaşa ancak çembere girerse saldırır" kuralı yalnız kanca olarak duruyor (3C).
- Silahlar açılıyor ve kayda yazılıyor, ama kuşanma ve görünüm yapılmadı: dükkân stoğu tek arama yolu. "Verilen" sürümün kabzasındaki ışık şeridi de yok.
- Heroine faz 3 için yeni klipler üretilmedi; formlar mevcut hamlelerle oynanıyor.
- Yeni gövdelerin hamle klipleri yok: üçü de ortak boss kliplerini kullanır. Unity'de hareketli görünümü yalnız izole senaryonun görüntüleri gösterir; `char_deform` hareket testi çalıştırılmadı.
- Demon King'in 2. ve 4. yükü (Halk, Boynuz) mevcut hamlelerle vuruyor; çarpışma (clash) kuralına özel bir şey eklenmedi.
