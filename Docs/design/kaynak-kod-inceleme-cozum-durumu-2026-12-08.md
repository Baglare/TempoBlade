# Kaynak kod incelemesi: çözüm durumu (2026-12-08)

7 Aralık 2026 incelemesindeki K01–K63 bulgularının güncel durumunu kaydeder. Bulguların kendisi
`kaynak-kod-inceleme-2026-12-07.md` ve `-2-` … `-6-` belgelerindedir; kullanıcının beş turda verdiği kararlar
`kaynak-kod-inceleme-acik-kararlar-2026-12-08.md` belgesindedir. Burada yalnız durum vardır.

> **Güncel durum (2026-12-09, bütünleşik K turu):** K20, K22, K35 uygulandı; kalan ölçüm, performans, yayın ve varlık
> maddeleri tamamlandı. Her K numarasının son hâli `kaynak-kod-inceleme-nihai-durum-2026-12-09.md` belgesindedir.
> Aşağıdaki "Uygulanmadı", "ertelendi" ve "dokunulmadı" ifadeleri önceki turların kaydıdır.

Üç tur ve bir ek karar yapıldı:

1. **Düzeltme turu** (`8c7ed331` ve öncesi): kullanıcı kararı gerektirmeyen bulgular kodda düzeltildi.
2. **Karar turu** (`8c7ed331` sonrası, bu belgenin güncellendiği tur): beş turda onaylanan kararlar uygulandı,
   önceki turun açık bıraktığı Unity doğrulaması yapıldı.
3. **K05 ek kararı** (2026-12-09, `3540ce10` sonrası): karar turunun açık bıraktığı "okuma ödülleri" sorusuna
   kullanıcı A dedi; Önsezi okuma kuralları ayardan bağımsız oldu, ayar yalnız hayalet çizimini gizliyor.
4. **Son kararlar turu** (2026-12-09, `e5d9f9a7` sonrası): K08.1, K08.2 ve K34 kararları uygulandı, K60 Mühürlü
   eşiği doğrulandı, K43.2 diyalog sırası düzeltildi. Ayrıntı hemen aşağıdaki "Son kararlar turu" bölümünde;
   eski bölümlerdeki K08, K34, K43.2 ve K60 satırları o turun durumunu gösterir.

Sınırlar bütün turlarda aynı: yeni mekanik yok, geniş refactoring yok, sayısal denge değişikliği yok, dar ve
davranışı koruyan düzeltmeler. Kararın açık bıraktığı noktalar kodlanmadı; "Yeni karar ya da onay bekleyenler"
bölümünde durur.

## Durum sütunları

- **Kod**: değişiklik depoda.
- **Harness**: Unity'siz saf mantık testi (`Tools/OmurgaHarness`, `Tools/OverhaulHarness`).
- **Unity**: izole Unity kopyasında, batchmode Play Mode senaryosunda (`AstralGameplayPlaytest`) otomatik denetim.
- **Manuel kabul**: insan gözüyle oynayarak onay. **Hiçbir turda, hiçbir madde için yapılmadı**; aşağıdaki
  "Manuel kabulde bakılacaklar" listesi kullanıcıdadır.

## Son kararlar turu (2026-12-09)

Kaynak: `kaynak-kod-inceleme-son-kararlar-2026-12-09.md` (`e5d9f9a7`). Kapsam: K08.1, K08.2, K34, K60 doğrulaması,
K43.2 diyalog sırası. K35, K20, K22 ve Developer Mode'un geri kalanı açılmadı. Yeni mekanik, geniş refactoring ve
onaysız denge değişikliği yok; tek yeni sayı K08.1'in sersemletme süresidir ve **öneridir**.

| Bulgu | Karar | Ne yapıldı | Kod | Harness | Unity | Manuel kabul |
|---|---|---|---|---|---|---|
| K08.1 | Duvar ikincil hasar kalır, kısa ve açık tanımlı sersemletme eklenir | Duvar hasarı ikincil yolda (`TakeSecondaryDamage`) kaldı. Ardından `EnemyBase.Stun(0,4 sn)` (`EffectDamagePolicy.OrsWallStunSeconds`). Yalnız duvara çarpıp sağ kalan ve itilebilen düşmana: Boss ve MiniBoss itilmediği için sersemlemez. Yeni saldırı, kırılma olgusu ya da ödül yok. Katalog metnine "ve kısa süre sersemler" eklendi. | Tamam | Var | `-tbMuhur`: `kOrs:*` geçti | Bekliyor (süre ve his) |
| K08.2 | Oyuncuya ait dolaylı öldürme mevcut öldürme XP'sini ve Tempo ödülünü verir; tetikler ayrı | Yeni birincil olgu `IndirectKill`. Yalnız iki abone katılır: `TempoManager` (öldürmeyle aynı Savunma Bütçesi ilerlemesi) ve `SkillXpLedger` (öldürmenin XP satırları, aynı tutar, aynı T2 koşulu, aynı yoğunluk ölçeği). `Kill` dinleyen perk ve armağanlar (Son Söz, Ufuk, O04 ve ötekiler) bu olguyu görmez. Her ölüm bir kez çözülür (`IndirectKillLedger`). Altın ve ganimet yolu aynı. | Tamam | Var | `-tbMuhur`: `kOldurme:*` geçti | Bekliyor |
| K34 | Oyuncu, çevre ve yoldaş sahipliği | Sahiplik tek yerden okunur (`KillOwnership.OwnerOf`); ödül (`KillCreditRules.PendsKillReward`) ve tetik yetkisi (`AuthorizesKillTriggers`) ayrı kurallardır. Tablo aşağıda. | Tamam | Var | `-tbOdalar`, `-tbIliski`, `-tbKosu`: `k34:*` geçti | Bekliyor |
| K60 | Eşikler başlangıç değeri; Mühürlü 0 ayrıca doğrulanır | Kod değişmedi. Mühürlü 0 "bilgi anı"dır: boş kayıtta, gerçek olgulardan sonra ve sayaç elle doldurulmuş kayıtta bile "öğrenildi" olmaz, an sessizce kapanmaz; durum satırı öğrenme taşımaz. Öteki bütün eşikler pozitiftir. Pedia "Dene" öğrenilmiş saymaz (önceki turdan). | Değişmedi | Var (`KararSonMuhurluEsik`) | `-tbDonanSaniye`: `ds:k60:*` geçti | Bekliyor |
| K43.2 | İlk geçerli son kalır; beşinci dize sonradan gelirse metin görev sırasına uyar | `IliskiDirector.VerseScene`: görev sonu yazılmışken gelen beşinci dize `gumus:dize-5` yerine `gumus:dize-5-son` sahnesini sıraya koyar (Ozan artık yapılmış işi yeniden istemez). İlk sonun kilidi, `finaleReady` ve öteki dizeler aynı. | Tamam | Var (`KararSonDizeSirasi`, K43.2 B) | `-tbIliski`: `k43_2:*` geçti | Bekliyor (metin) |

### K08.1: süre önerisinin dayanağı

Mevcut tepki süreleri: isabet sendelemesi 0,2 sn (kritikte 0,28 sn); 0,25 sn ve üstü sersemletme düşmanın açık
tehdidini düşürür; öteki armağan sersemletmeleri 0,5 ve 0,8 sn; levha 1,4 sn; taahhütlü süper zırhlı hamle 0,9 sn
altını reddeder. **Öneri 0,4 sn:** eski birincil yolun sendelemesinden (0,2–0,28) uzun, yani eskisinden zayıf değil;
en kısa armağan sersemletmesinden (0,5) kısa, yani savunmadan gelen bir ödül saldırı armağanını geçmiyor; 0,9 sn
eşiğinin altında, yani taahhütlü ağır hamle bölünmüyor. Destek büyüsünün kısaltması ve süren daha uzun
sersemletmeyi kısaltmama kuralı `EnemyBase.Stun` içinde aynen geçerli.

Ölçüm (`-tbMuhur`): duvara itilen düşman can 100 → 78, ikincil vuruş 1, birincil 0, kırılma olgusu yok, tek
sersemletme 0,40 sn; açık alanda (2,5 m itilen) sersemletme yok. Süper zırh reddi yalnız kural düzeyinde
denetlendi (Play Mode'da taahhütlü hamle anına denk getirilmedi).

Bilinen eski davranış (dokunulmadı): Boss ve MiniBoss itilmediği için "duvar" dalına her zaman girer ve duvar
hasarını alır. Sersemletme onlara bilerek verilmedi; hasarın kendisi ayrı karar ister.

### K08.2 ve K34: sahiplik, ödül, tetik

| Ölümün kaynağı | Sahip | Öldürme XP'si ve Bütçe ilerlemesi | Öldürme tetikleri (Son Söz, Ufuk, O04…) | Ganimet "dokunuldu" |
|---|---|---|---|---|
| Oyuncunun silah darbesi, bitirici | Oyuncu | `Kill` olgusu (değişmedi) | Evet (değişmedi) | Evet |
| Oyuncunun `Kill` olgusu yayımlamayan birincil darbesi (yansıtılan mermi, form darbesi, ana darbenin eki) | Oyuncu | `IndirectKill` (yeni) | Hayır | Evet |
| Armağan, Önsezi dalgası, Nabız, silah kiti, perk ikincil hasarı | Oyuncu | `IndirectKill` (yeni) | Hayır | Evet |
| Levha, kristal (oyuncunun saldırısı tetikler) | Oyuncunun çevre hasarı; hasar kaynağı nesne | `IndirectKill` (yeni) | Hayır | Evet (yeni) |
| Yarık: düşüşü başlatan darbe oyuncunun | Oyuncunun çevre hasarı | `IndirectKill` (yeni) | Hayır | Evet (yeni) |
| Yarık: düşüşü başlatan darbe yoldaşın | Yoldaş destekli | `IndirectKill` (yeni) | Hayır | Evet (yeni) |
| Yarık: düşüşü başlatan darbe başka düşmanın ya da kaynaksız | Yok | Yok | Hayır | Hayır |
| Çağrılmış yoldaşın öldürmesi | Yoldaş destekli | `IndirectKill` (yeni) | Hayır | Evet (yeni) |
| Düşmanın kendi patlaması, bağ kopması, düşmandan düşmana hasar, kaynaksız hasar | Yok | Yok | Hayır | Hayır |

Akış: öldürücü hasar çözülünce (`EnemyBase.OnAnyDamageResolved`) sahibi olan ölüm deftere "bekliyor" yazılır.
Aynı düşman için silahın `Kill` olgusu gelirse bekleyen kayıt silinir (ödülü o olgu verir). Kalanlar kare sonunda
(`IndirectKillCredit.LateUpdate`, öteki `LateUpdate`'lerden sonra) birer `IndirectKill` olgusu olur. Oyuncu ölüyse
ödül yazılmaz. Dolaylı hasar saldırı, isabet, kombo, savunma başarısı ya da kırılma olgusu üretmez (ölçüldü).

Olay kökü (XP defteri aynı kökte aynı ağaca en yüksek ödülü bir kez verir): ölüm bir olgu işlenirken geldiyse o
olgunun kökü; yoksa aynı kaynağın o karedeki ortak kökü. Sonuç: tek alan etkisi üç düşmanı öldürürse öldürme XP'si
bir kez gelir (çoklu öldüren savuruşla aynı kural); aynı karede ayrı kaynaklar (yoldaş ve levha) birbirinin
ödülünü ezmez. Bütçe ilerlemesi her ölüm için ayrıdır (çoklu öldüren savuruşta da öyle).

Koşunun son düşmanı: koşu bitişi ve ilk kayıt ölüm çağrısının içinde olur; öldürme ödülü ondan sonra gelir
(silahın `Kill` olgusu da öyleydi). XP koşu sonu ekranının kaydıyla diske girer (bellek = disk ölçüldü). Rapor
bitişte kurulduğu için bu XP kayda giriyor ama ekranda görünmüyordu; rapor ekranı açılırken XP bölümünü yeniler
(`RunReportCollector.RefreshXp`). Bu düzeltme silah öldürmesindeki aynı eksikliği de kapatır.

Yoldaş: ödül, öldürme XP'si ve Bütçe ilerlemesiyle sınırlı. Oyuncunun yapmadığı Parry, Ölçü ya da silah saldırısı
için olgu ve XP çıkmaz. `CompanionField` içindeki ortak / çalınan öldürme ayrımına dokunulmadı.

Ganimet (`LootBehaviourTracker`): "dokunuldu" bayrağı aynı sahiplik cevabından okunur; atılış, vurgu, karşılık ve
infaz bayrakları yalnız oyuncunun kendi birincil darbesinden gelir.

### Belirsiz kalan sahiplik ve XP kuralları (uygulayanın yorumu, onay ister)

1. **`Kill` olgusu olmayan birincil oyuncu darbeleri.** Yansıtılan mermi, form darbesi ve ana darbenin ekiyle gelen
   ölüm eskiden öldürme ödülü vermiyordu; karar "oyuncuya ait dolaylı hasar" dediği için bunlar da ödüllendirildi.
   Tetik yetkisi verilmedi.
2. **Yoldaşın payı.** Karar oran vermediği için keyfi oran konmadı: yoldaşın öldürmesi tam öldürme XP'si (T2 ve
   üstünde) ve tam Bütçe ilerlemesi verir. Azaltılmış pay istenirse yeni değer gerekir.
3. **Tek olay, tek XP.** Bir armağan patlamasının aynı karede öldürdüğü düşmanlar öldürme XP'sini bir kez verir.
   Ölüm başına XP istenirse kural değişmeli.
4. **Tetiklenmeyenler.** Dolaylı öldürme şunları çalıştırmaz: Son Söz, Ufuk, O04 öldürme Tempo'su, kenar ve gard
   perk'lerinin öldürme kancaları, öldürme darbe hissi, Clash momentumunun öldürmede silinmesi. Son Söz'ün 3. damar
   zinciri kendi derinlik sınırıyla sürer (ölçüldü: üç ölüm, patlama üç kez, yeniden tetikleme yok).
5. **Geçmiş temas.** Yarıkta yalnız düşüşü başlatan darbenin sahibi sayılır. Ganimetteki "bir kez dokunulan düşman
   dokunulmuş kalır" kuralı eskisi gibidir: oyuncunun vurup başka düşmanın öldürdüğü düşman ganimet verir, XP vermez.
6. **Sahne değişimi.** Ölümden sonra kare bitmeden sahne değişirse bekleyen ödül düşer. Oyunda bu yol yok (kapıdan
   geçiş ayrı karededir); denetlenmedi.
7. **Hub.** Eğitim alanındaki ölümler eskisi gibi kalıcı XP vermez.

### Bu turda oyuncuya görünen yeni metinler (onay ister)

- Mühür kataloğu, Örs Dönüşü 2. damar: "İtilen düşman duvara çarparsa temel vuruşunun 1,5 katı hasar alır ve kısa
  süre sersemler."
- Ozan, `gumus:dize-5-son`: "Beşinci. "Sekiz ayın sayısı, dokuzuncunun sesi yok." Ayaz." / "Geriye bir dize
  kalmıştı. Son. Onu ben bulamazdım; beni son boss'a götürdüğün gün sen buldun. Gel, söyleyeyim."
- Koşu sonu raporu: "Dolaylı öldürme" satırı (yalnız sayı sıfırdan büyükse) ve XP kaynağı adı.

Eski kayıt notu: `ozanReachedFinal` hakkı olup yeni anahtarı olmayan kayıtta beşinci dize eski metinle gelir.

### Doğrulama (son kararlar turu)

- `bash Tools/compile-check.sh`: Assembly-CSharp 0 hata, Assembly-CSharp-Editor 0 hata.
- `bash Tools/OmurgaHarness/run.sh`: PASS=2399 FAIL=0 (önceki tur 2366). Yeni: `KararSonMuhurluEsik`, `KararSonDizeSirasi`.
- `bash Tools/OverhaulHarness/run.sh`: PASS=5590 FAIL=0 (önceki tur 5501). Yeni: `KararOldurmeTests.cs` (sahiplik, ödül
  ve tetik ayrımı, tek çözüm defteri, XP tutarı ve T2 koşulu, aynı kökte katlanmama, `Kill` + `IndirectKill` aynı
  kökte tek ödül, yoğunluk ölçeği, rapor sayaçları, olay kökü, Örs sersemletme kuralı).
- Unity 6000.6.5f1, izole kopya, batchmode Play Mode, kayıt klasörü `TempoBlade_AstralTest`. **Hepsi bu turun son
  koduyla, boş makinede yeniden koşuldu** (taşınan kanıt yok):

  | Senaryo | Denetim | Sonuç |
  |---|---|---|
  | `-tbMuhur` (dolaylı ölüm, tek çözüm, sahipsiz ölüm, Son Söz zinciri, Örs duvarı) | 81 | hepsi geçti |
  | `-tbOdalar` (levha, kristal, yarık: çevre sahipliği) | 223 | hepsi geçti |
  | `-tbIliski` (yoldaş vuruşu ve öldürmesi, K43.2) | 164 | hepsi geçti (aşağıdaki nota bak) |
  | `-tbKosu` (son düşmanın ödül, kayıt ve rapor sırası) | 173 | hepsi geçti |
  | `-tbOnsezi` | 54 | hepsi geçti |
  | `-tbDonanSaniye` (K60) | 74 | hepsi geçti |
  | Geniş gerileme: oyun 71, Örs mühür 52, boss'lar 133, menüler 133, hub 72, pedia 66 | 527 | hepsi geçti |

  Yeni denetimler: `kOldurme:*` (13), `kOrs:*` (3), `k34:levhaOyuncununCevreHasari`, `k34:yarikOyuncuItinceCevreOdulu`,
  `k34:yarikSahipsizItmeOdulVermez`, `k34:cevreOlumuTekOdul`, `k34:yoldasVurusuSahiplikVerir`,
  `k34:yoldasOldurmesiOyuncuOdulu`, `k34:sonDusmanOdulBitistenSonraTekKez`, `k34:sonDusmanXpBitistenSonraGeldi`,
  `k34:sonDusmanXpKayitta`, `k34:sonDusmanOduluRaporEkraninda`.

  Ölçülen örnekler: dolaylı ölüm `Kill` 0, `IndirectKill` 1, Overdrive +10 XP (silah öldürmesiyle aynı), Bütçe
  0,00 → 7,20; silah darbesiyle ölen düşman yalnız `Kill` alır (bekleyen kayıt iptal 1); sahipsiz ölüm 0 olgu;
  Son Söz zinciri üç ölüm, patlama 3, komşular birer `IndirectKill`, toplam +20 XP; yoldaşın öldürdüğü düşman
  `IndirectKill` 1 (yoldaş destekli), `Kill` 0; koşunun son düşmanları ödülü bitişten sonra birer kez aldı, XP
  bellek 38 = disk 38, rapor ekranında "Dolaylı öldürme" satırı var.

  Koşu notları: (1) İlk yazımda iki denetim kaldı, nedeni oyun değil denetimdi: zincir testinde komşular tek vuruşla
  1 cana inmiyordu (düşmanın hasar şekillendirmesi), yoldaş testinde bitirme vuruşu hedefi öldürmüyordu. İkisi de
  hedefi sahipsiz hasarla 2 canın altına indirecek biçimde düzeltildi. (2) Tam turda `-tbIliski` içindeki eski
  `elyraBicak` denetimi bir kez kaldı (atış animasyonun bırakma anına bağlı, denetimin kendi notuna göre yüke
  duyarlı; bu turun koduyla ilgisi yok); hemen ardından tek başına yeniden koşuda 164/164 geçti. Tablodaki sayı
  o koşudandır. (3) Boss senaryosu ara koşuda 140, son koşuda 133 denetim üretti (koşullu denetimler); ikisinde
  de kalan yok.
- Gerçek oyuncu kaydı: on üç koşunun her birinden önce ve sonra `Belgelerim/TempoBlade`, `Belgelerim/TempoBlade_Izole`
  ve ayarlar karşılaştırıldı: hepsinde 8/8 "aynı", "değişti" yok.
- Build ve smoke (izole kopya, ürün ve kayıt adı `TempoBlade_Studio`, ayrı Windows masaüstü): test build'i
  (`-tbTestBuild`) bu turun koduyla yeniden derlendi, build sonucu `"smoke":true`; `-tbSmoke` 0 koduyla çıktı,
  `ok=True`, `kayitYalitimi=True`, `gercekKayit=degismedi`, `hata=0`; öncesi ve sonrası gerçek kayıt klasörlerinin
  içerik özeti aynı. **Taşınan kanıt:** yayın build'inde yoklamanın çalışmaması (K51) `3540ce10` kodundandır; bu
  tur K51 koduna dokunmadı, yayın build'i yeniden alınmadı.
- Yapılmayanlar: manuel (insan gözüyle) kabul; süper zırhlı taahhütlü hamle anında duvar sersemletmesinin Play Mode
  ölçümü; ölümle aynı karede sahne değişimi.

### Bağımsız ikinci inceleme (Gemini Neon, salt okunur)

Çalışma zamanı kodunun yaması (16 dosya, kişisel veri yok) plan kipinde ve sandbox'ta incelendi. Altı bulgu geldi;
her biri koda karşı denetlendi.

| Bulgu | Sonuç |
|---|---|
| Son düşmanın ödülü koşu bitişinden sonra geliyor; kayıt ve rapor kaçırır (kritik) | **Kısmen doğrulandı.** Kayıt kaçmıyor (bellek = disk ölçüldü). Rapor ekranı kaçırıyordu: düzeltildi (`RefreshXp`), denetim eklendi (`k34:sonDusmanOduluRaporEkraninda`). Yürütme sırası eklendi. |
| Yoldaşın yarığa düşürdüğü düşman sahipsiz kalıyor (orta) | **Doğrulandı, düzeltildi** (`RiftOwner`). |
| Aynı karede ayrı kaynakların ölümleri tek kökte birleşip XP'yi eziyor (orta) | **Doğrulandı, düzeltildi** (`KillCreditRules.FrameEventKey`: kaynak + tür). |
| Olgu veri yolu yokken boşaltma `null` hatası verir (düşük) | **Doğrulandı, düzeltildi** (erken dönüş). |
| `ozan.txt` içindeki `#` satırı oyuncuya gösterilebilir (şüphe) | **Çürütüldü.** `DialogueBook` `#` satırlarını atlar; öteki diyalog dosyalarında da var. |
| XP sıra ve yoğunluk yardımcıları `Kill` varsayabilir (şüphe) | **Çürütüldü.** Yardımcılar türe bakmıyor; yoğunluk ölçeği düşmandan okunuyor. |

## Doğrulama (karar turu sonu)

- `bash Tools/compile-check.sh`: Assembly-CSharp 0 hata, Assembly-CSharp-Editor 0 hata.
- `bash Tools/OmurgaHarness/run.sh`: PASS=2366 FAIL=0 (düzeltme turu sonu 1980).
- `bash Tools/OverhaulHarness/run.sh`: PASS=5501 FAIL=0 (düzeltme turu sonu 5423).
- Unity 6000.6.5f1, izole kopya (`D:/TempoBladeStudio/unity`), batchmode Play Mode, kayıt klasörü `TempoBlade_AstralTest`:

  | Senaryo | Denetim | Sonuç |
  |---|---|---|
  | `-tbMuhur` (Mühürdar; K05, K07, K26, K28, K08, K04 ve açık grup 1) | 65 | hepsi geçti |
  | `-tbOnsezi` (Önsezi; K05, K08 ve açık grup 2) | 54 | hepsi geçti |
  | `-tbKosu` (koşu yapısı; K18, K25, K10, K31 ve açık grup 3, 4, 6, 7) | 169 | hepsi geçti |
  | `-tbIliski` (ilişki; K42, K43, K43.2, K40 ve açık grup 5) | 162 | hepsi geçti |
  | `-tbMenus` (menüler; K24) | 133 | hepsi geçti |
  | `-tbDonanSaniye` (K59, K60 ve açık grup 8) | 74 | hepsi geçti |
  | Geniş gerileme: oyun 71, odalar 219, hub 72, pedia 66, Örs mühür 52, boss'lar 133 | 613 | hepsi geçti |

  Karar turundan önceki kodla aynı altı senaryo da koşuldu (taban ölçümü): hepsi geçti. Bir ara koşuda yeni
  `k31KosuSonDusmanlaBitti` denetimi kaldı; neden oyun değil denetimdi (düşmanlar dalga doğumu bitmeden
  öldürülünce oda vuruşun dışında kapanıyor), denetim düzeltildi.

  K05 ek kararından sonra derleme ve iki harness ile `-tbOnsezi` (54), `-tbMuhur` (65), `-tbMenus` (133) ve
  oyun (71) yeniden koşuldu: hepsi geçti, gerçek kayıt "aynı". Önsezi'ye dört denetim eklendi
  (`t3HayaletCiziliyor`, `K05:ayarKapaliykenHayaletKurulurCizilmez`, `K05:ayarKapaliykenOkumaOdulVerir`,
  `K05:ayarAcilincaCizimDoner`). Tablonun öbür satırları ve build/smoke `3540ce10` kodundandır; ek karar o
  senaryoların ölçtüğü koda dokunmadı.

- Build ve smoke (K51), izole kopyadan, ürün ve kayıt adı `TempoBlade_Studio`, ayrı Windows masaüstünde:
  - Test build'i (`-tbTestBuild`): build sonucu `"smoke":true`; `-tbSmoke` ile kendiliğinden 0 koduyla çıktı;
    `ok=True`, `kayitYalitimi=True`, `gercekKayit=degismedi`, günlükte `[Smoke] Yoklama acik (test build'i)`.
  - Yayın build'i (bayraksız): build sonucu `"smoke":false`; aynı `-tbSmoke` komutuyla yoklama çalışmadı (200 sn
    sonra süreç dışarıdan kapatıldı, `smoke.txt` ve ekran görüntüsü yok, günlükte `[Smoke]` yok).
  - Statik: `Assembly-CSharp.dll` içinde `-tbSmoke`, `[Smoke]` ve `PlayerBuildSmoke` tipi yalnız test build'inde var.
- Gerçek oyuncu kaydı: her Unity koşusundan önce ve sonra `Belgelerim/TempoBlade`, `Belgelerim/TempoBlade_Izole`
  klasörleri ile oyun ve editör ayarları (registry) karşılaştırıldı; bütün koşularda "aynı". Smoke denemelerinden
  önce ve sonra iki klasörün içerik özeti de aynı.
- Yük notu: kare sayan Play Mode denetimleri makine yüküne duyarlı. Altı ajan aynı anda derlerken Önsezi
  senaryosunda iki denetim kaldı; aynı kod boş makinede temiz geçti. Tablodaki sonuçlar boş makinedendir.

## Bağımsız ikinci inceleme

**Düzeltme turu.** Diff Gemini Neon'a salt okunur olarak incelettirildi (altı hat + birleştirme, iki kez; Önsezi, bir kez).
On üç ayrı bulgudan altısı kodla doğrulanıp düzeltildi, yedisi kodla çelişti ya da kapsam dışı kaldı.

Düzeltilenler:
- K40: birlikte öldürme kararı son odanın son ölümünde koşu bitişinin tek kaydından sonra veriliyordu; bu durumda XP ayrıca kaydedilir (`CompanionField.ResolveKill`).
- K17: `HumanConflictClaim.OnStepQuiet` pencereyi 0 yerine -1'e çeker.
- Önsezi: iptal edilen görülen atış işaretlenir, kimliği bağlanamayan başka mermi o atışa sayılmaz.
- Önsezi: havadaki eski merminin savunması yeni atışın ödül kaydını ezmez.
- Önsezi: hazırlık ile taahhüt arasında çıkmış mermi, atıcı o arada ölse de geri döner.
- K45: smoke testinde gerçek kayıt klasörünün parmak izi okunamazsa sonuç "ölçülemedi" olur (eskiden başarı sayılabiliyordu); klasör değiştiyse çıkış kodu 4 (izolasyon yok).

Reddedilenler (gerekçe):
- "Kapanan tehditte yedek eşleşme her şeyi kabul eder": `ThreatLedger.IsLive` yalnız `Expired` kayıtta false döner; isabet ya da savunmayla kapanan tehdit 6 sn canlı sayılır. Yedek yol yalnız sersemleme/iptal durumunda çalışır (bilinçli).
- "Ödül kümesi erken budanır": defter çözülmüş kaydı 6 sn tutar, okuma penceresi 0,25 sn.
- "`EndRoom` eşzamanlı çağrılıyorsa": `EndRoom` yalnız `Update` içinden yoklanır.
- "Bağlam yokken ek bağlanır": `PerkHooks.Context` her zaman vardır, eski yol da korumasız bağlıyordu.
- "Süit izleyicisi `lastAt` değerini geri yüklemiyor": `OnAccentStarted` `lastAt`'e yazmaz, yalnız `OnAccentLanded` yazar.
- "`aday` seçeneği erken kademede gizlenir": `aday` yalnız Yakınlık altın sahnesinde (Güven kademesinde oynar) geçer; kademe şartı eski `ChooseRomance` ile aynı.
- Pedia/Eğitim Alanı'nda ölü yabancı yankının uçan mermisi: iki alıştırmanın aynı anda açık olmasını gerektirir; önceki davranıştan (her olguyu sayma) daha dar. Dokunulmadı.

**Karar turu.** Karar turunun oyun kodu diff'i (`8c7ed331..`, editör ve test dosyaları hariç) Gemini Neon'a salt okunur
olarak bir kez incelettirildi. Beş bulgudan biri kodla doğrulanıp düzeltildi, dördü reddedildi.

Düzeltilen:
- K59: duraklatma menüsü Donan Saniye'nin üstüne açıkken anın saati işliyordu (otomatik ilerlemede an menünün
  arkasında kapanabiliyordu) ve menüyü klavyeyle kapatan basış aynı karede anı da ilerletebiliyordu. Menü açıkken
  saat durur; menünün kapandığı karedeki basış sayılmaz (`DonanSaniye.Tick`).

Reddedilenler (gerekçe):
- "K25: `IsSandboxed` açıkken rastgele tohum üretilir": `SaveManager.IsSandboxed` yalnız `SaveSandbox.Active`'ten kurulur; ikisi ayrışmaz.
- "K09: `DeleteSave` `.old`/`.tmp` dosyasını silmez, kayıt geri dirilir": `.old` yalnız `File.Replace` başarısız olursa, yazmanın içinde geçici olarak oluşur; olağan durumda diskte kalmaz. `DeleteSave`'in çağıranı yok. Aşağıda açık nokta olarak durur.
- "K18: `ReverseDirection` yönü hafızaya yazmıyor olabilir": yazıyor (`SaveMemory`); Unity denetimi `k18OdaGecisindeYonKorundu` geçti.
- "K26: `CardHeight` stil kurulmadan çağrılabilir": `OnGUI` her çağrıda önce `EnsureStyles` çalıştırır.

## Karar turu: beş turun kararları

| Bulgu | Karar | Ne yapıldı | Kod | Harness | Unity | Manuel kabul |
|---|---|---|---|---|---|---|
| K05 | B: görsel tercih ile oyun kuralı ayrı; ek karar (2026-12-09) A: okuma kuralları da kurala bağlı | `OnseziSystem.Enabled` yalnız görüntü tercihi, `RulesActive` oyun kuralı (oyunda hep açık). Pasif can yenilemesi, Mühürdar havuzu **ve bütün okuma kuralları** (hayaletin "görülmesi", arkaya geçen Dash, saldırı kesme, ek hasar, pencere eki, Gedik, Merkez, Yutma, önceden saptırma, Kehanet, Mühür adayı) `RulesActive`'e bakar. Ayar kapalıyken hayaletler kurulur ama çizilmez: bütün hayalet görselleri tek kök nesnenin (`OnseziGorseller`) altındadır, kök ayarla açılıp kapanır; mor vuruş izi ve Önsezi'den gelen menzil çizimi de ayara bakar (`OnseziSystem.Draws`). Ayar oyun içinde değişince bir sonraki güncellemede geçerli olur. Ayar satırının adı "Önsezi hayaletlerini göster" oldu. | Tamam | Var (kural ayrımı; çizim Unity'de) | `-tbOnsezi`, `-tbMuhur`: `K05:*` geçti | Bekliyor |
| K07 | A: tekrar verme yükseltmez | `SealBoonRun.Grant` sahip olunan armağanı yükseltmez (false döner, uyarı yazar); yükseltme yalnız `Deepen`. İkiz mühür derinleşmez. Sahip olunan armağan Mühür teklifinde çıkmaz. Çağıranlar denetlendi; test/kurulum yolları çalışıyor. | Tamam | Var | `-tbMuhur`: `K07:*` geçti | Bekliyor |
| K08 | C: etki bazında sınıflandırma | On yedi ek hasar etkisine kimlik verildi (`EffectDamagePolicy`). Yalnız ana darbenin aynı hedefteki büyütmesi birincil yolda kaldı; tetiklenen, yankılanan ve her kare işleyen etkiler ikincil yola geçti. Hasar miktarları aynı. Tablo aşağıda. | Tamam | Var | `-tbOnsezi`, `-tbMuhur`: `kHasar:*` geçti | Bekliyor (his) |
| K18 | B: yön oda geçişinde korunur | Halka hafızası yönü de taşır; yeni koşu ileri yönle başlar. Head, dinlenme, ziyaret maskesi, tur ve iki kalbin bağımsızlığı korunur. | Tamam | Var | `-tbKosu`: `k18*` geçti | Bekliyor |
| K24 | A: anında satın alma; çift tık bağlanır | Düğüme 0,35 sn içinde ikinci sol tık, Enter ve "Satın al" ile aynı `Buy` yolunu çağırır. Taslak, geri alma, toplu uygulama yok. Plan ve inceleme kipinde çift tık satın almaz. | Tamam | Var | `-tbMenus`: `k24:*` geçti | Bekliyor |
| K25 | B: koşuya özgü, yeniden üretilebilir tohum | `RunManager.EncounterSeed` koşunun ilk odasında üretilir, günlüğe yazılır, yalnız yoğunluk katmanının zarlarını besler. Oda sırası, boss ve rota etkilenmez. `EncounterSeedPin` ile aynı koşu yeniden kurulur. Otomasyon ve kayıt yalıtımında tohum sabit. Kayıt dosyasına yazılmaz. | Tamam | Var | `-tbKosu`: `k25*` geçti | Bekliyor |
| K26 | A: ödül oda temizlenince, Ön-Tempo girişte | Davranış zaten böyleydi; kapı kartına kazanım satırı eklendi. Erken ve çift verilmediği denetlendi. | Tamam | Var | `-tbMuhur`: `K26:*` geçti | Bekliyor (metin) |
| K28 | B: Mühür kapısının yeri rastgele | Teklifler eski zar sırasıyla kurulur, garantili Mühür sonunda tek zarla bir kapıya yerleşir. Tek kapı ve armağan bulunamaması yolları aynı. Olasılıklar değişmedi; tohumlu zar tekrarlanır. | Tamam | Var | `-tbMuhur`: `K28:*` geçti | Bekliyor |
| K35 | D: özel görev odası | **Uygulanmadı, açık.** Oda, mimari, erişim, karşılaşma ve rota entegrasyonu ayrı tasarım işi; mevcut odaya geçici bağlama yapılmadı. Görev hâlâ tetiklenmiyor. | Açık | — | — | — |
| K42 | B: romantik ayrılık sayacı ayrı | `romanceGrudgeCount` yalnız romantizm sürerken başlayan kırgınlıkta artar; ayrılık bu sayaçla. Önceki kırgınlıklar anı olarak durur. Eski kayıt (şema 1) bir kez, anı günlerinden kanıtlanabilen kadarıyla göçer; bitmiş romantizm geri açılmaz. | Tamam | Var | `-tbIliski`: `k42:*` geçti | Bekliyor |
| K43 | B: Ozan son boss odasında olmalı | Görev koşulu "koşuda bir kez çağrıldı" yerine "son boss odasında yoldaştı ve koşu geçerli sonla bitti". Bir odalık çağrı sistemi aynı. | Tamam | Var | `-tbIliski`: `k43:*` geçti | Bekliyor |
| K43.2 | B: ilk geçerli görev sonu kalıcı | `finalVerse` ilk geçerli görev sonunda bir kez yazılır; sonraki sonlar değiştirmez, son görülme kaydı sürer. Beşinci dize sonradan gelirse final hazırlanır (metin sırası: son kararlar turu). Eski `ozanReachedFinal` hakkı korunur. | Tamam | Var | `-tbIliski`: `k43_2:*` geçti | Bekliyor |
| K51 | C: smoke test altyapısında, yayından ayrı | `PlayerBuildSmoke` yalnız editör, development ve `TB_SMOKE` tanımlı build'de derlenir. Build aracı tanımı yalnız `-tbTestBuild` ile verir; kalıcı tanım listesinde `TB_SMOKE` varsa yayın build'i reddedilir. Sandbox, parmak izi ve çıkış kodu sözleşmesi aynı. Developer Mode'un geri kalanı geliştirilmedi. | Tamam | Var | Build + smoke: yukarıda | Gerekmez |
| K59 | C: elle ilerleme varsayılan, otomatik isteğe bağlı | İlk bilinçli basış yazıyı tamamlar, ayrı ikinci basış kapatır; an açılırken basılı tuş ve 0,35 sn içindeki taşan basışlar sayılmaz. Ayarlar'da "Donan saniye ilerlemesi: Elle / Otomatik". Otomatikte süre eski süredir. "Yeniden göster" duruyor. | Tamam | Var | `-tbDonanSaniye`: `ds:elle:*`, `ds:otomatik:*` geçti | Bekliyor (his) |
| K60 | C: karşılaşıldı / gösterildi / öğrenildi ayrı | Öğrenme, o anın tehdidine dövüşte verilen doğru karşılığın sayısına bağlı; öldürme sayısı kuralı kalktı. Pedia'da anın durumu satır olarak görünür. Eşikler başlangıç değeri olarak kabul edildi; Mühürlü 0 son kararlar turunda doğrulandı. | Tamam | Var | `-tbDonanSaniye`: `ds:k60:*` geçti | Bekliyor |
| K04 (teknik) | Hazırlıkta çalışan armağanlar | `SealBoonBehaviour` savuruş kaydını hazırlıkta alır, taahhütte (`AttackStarted`) işler, `AttackCancelled` gelince düşürür. İkinci Gölge iptal edilen hazırlıkta vurmaz; kombo adımı ve savuruş anı iptalde yazılmaz. | Tamam | Var | `-tbMuhur`: `kHasar:golge*` geçti | Bekliyor |
| K09 (teknik) | İleri sürüm kaydı silinmez | `DeleteSave` yazma ile aynı korumadan geçer, sonucu `bool` döner. | Tamam | Var | — (çağıranı yok) | Gerekmez |
| K10, K31, K40 (teknik) | Bitiş sırası doğrulaması | K10/K31: kod değişikliği gerekmedi; son düşmanın altını bitişle yatıyor, geç çözülen eşya ikinci `EndRun` ile tam bir kez giriyor. K40: son panelsiz koşu sonunda oda kapanışının bağ ve deneyimi de kaydedilir (kanıtlı eksik, düzeltildi). | Tamam | Var | `-tbKosu`: `k10*`, `k31*`; `-tbIliski`: `kararlar:*` geçti | Bekliyor |
| K34 | (K08 içinde) sahiplik | Armağan ve dalga hasarının kaynağı artık oyuncu: yalnız bu hasarla ölen düşman da oyuncunun dokunduğu düşman sayılır, ganimet düşürür. Çevre ve yoldaş sahipliği ile ödül: son kararlar turu. | Tamam | Var | `kHasar:*SahiplikVerir` geçti | Bekliyor |
| K32, K41, K55, K56 | Karar: değişiklik yok | K32 eski istatistiklere göç yok; K41 kanıtsız anı onarımı yok; K55 yerel çözünürlük; K56 çakışmada ret. | — | — | K55/K56: `acik7:*` | — |
| `.meta` | Üç eksik dosya | Unity'nin ürettiği `.meta` dosyaları izole kopyadan alınıp commit edildi; bu turda eklenen yeni dosyanın `.meta`'sı da. | Tamam | — | — | — |

### K08: etki bazında hasar tablosu

Kural: yalnız oyuncunun kendi ana darbesinin **aynı hedefteki** büyütmesi birincil yolda kalır. Tetiklenen, başka
hedefe sıçrayan, yankılanan ve zamanla işleyen etkiler ikincildir. İkincil yol (`EnemyBase.TakeSecondaryDamage`):
can ve denge düşer, öldürebilir; gard sayacına işlemez, dengeyi kıramaz, isabet sendelemesi ve düşman tepkisi
üretmez, kırılma olgusu yayımlamaz (kırılmadan gelen XP ve Savunma Bütçesi ilerlemesi yok). Denge baskısı birincil
yolun örtük payıyla aynıdır (can × 0,65; mevcut değer). İki yolda da kaynak oyuncudur.

| Etki | Amaç | Yol (eski → yeni) | Tetik | Gard / denge / tepki | Ödül ve zincir sınırı |
|---|---|---|---|---|---|
| Önsezi Merkez dalgası | Dash'le kratere binmenin ödülü, 2,4 m alan | birincil, kaynaksız → ikincil, oyuncu | Taahhüt edilen savuruş | Kırmaz, tepki yok | Kırılma olgusu ve XP üretmez |
| Önsezi okuma vuruşu (yakın ve menzilli) | Görülen saldırıyı kesme; aynı hedefe ek hasar | birincil (değişmedi) | Oyuncu isabeti | Birincil; açık sersemletme duruyor | Değişmedi |
| Kum Taşması, hedef | Bitiricinin ana darbesine ek | birincil; kaynak artık oyuncu | Bitirici olgusu | Birincil | Değişmedi |
| Kum Taşması, çevre (1. damar) | 2,5 m içine kumun yarısı | birincil → ikincil | Bitirici | Kırmaz | Çevreden kırılma olgusu yok |
| Örs Dönüşü, duvar (2. damar) | İtilen düşman duvara çarpınca 1,5× | birincil → ikincil | Perfect Parry'den 0,28 sn sonra | Kırmaz; isabet sendelemesi kalktı, yerine açık 0,4 sn sersemletme (K08.1, öneri) | Savunmadan kırılma zinciri kapandı |
| Kıvılcım | Kazanılan çarpışmada 2 m alan | birincil → ikincil | Clash kazanımı | Kırmaz, tepki yok | Savunma ürünü kendini beslemez |
| Sert Adım | Dash sonu sarsıntı | birincil → ikincil | Dash bitişi | Kırmaz; 2. damardaki açık sersemletme duruyor | Dash saldırı sayılmaz |
| Gecikmiş Ses (hedef ve çevre) | 0,5 sn sonra yankı | birincil → ikincil | Kombonun ilk isabeti (taahhütlü) | Kırmaz | Yankı yeni saldırı üretmez |
| İkinci Gölge | Saldırı gölgeden de vurur (%60) | birincil → ikincil; hazırlıkta değil taahhütte | Taahhüt (K04) | Kırmaz | İptal edilen hazırlık vurmaz |
| Koro Kalkanı (2. damar) | Halka kırılınca 2 m hasar | birincil → ikincil | Oyuncu hasar alınca | Kırmaz | Saldıranı kesme zinciri kapandı |
| Son Söz | Ölen düşman patlar | birincil → ikincil | Öldürme olgusu | Kırmaz | 3. damar zinciri armağanın kendi derinlik sınırıyla sürer |
| Ağırlaşma ezilme (1. damar) | Her kare merkez ve çekilenler | birincil → ikincil | Her kare | Kırmaz | Sendeleyenin yeni merkez olduğu zincir kapandı |
| Ağırlaşma yayılım (3. damar) | Merkeze vuruşun çekilenlere %40'ı | birincil → ikincil | Vuruş değiştirme kancası | Kırmaz | İç içe birincil hasar kalktı |
| Kuyu Ağzı (1. damar) | Kuyu kapanırken patlar | birincil → ikincil | Kanlı Kabul'den 2,5 sn sonra | Kırmaz | — |
| Kütle (3. damar) | Can tamken her kare alan | birincil → ikincil | Her kare | Kırmaz | Her kırılmada çıkan XP ve Bütçe olgusu kalktı |
| Ufuk (1. damar) | Nokta kapanırken patlar | birincil → ikincil | Bitirici ve öldürme | Kırmaz | 2. damar zinciri kendi sınırıyla |
| Dün (ikiz) | 1 sn önceki yerden yankı | birincil → ikincil | Kombonun ilk isabeti | Kırmaz | — |

Dokunulmayanlar: Nabız kanama/yankı/patlama politikası, gerçek silah saldırıları, Ölçü bitiricisinin ana darbesi,
hasar vermeyen armağan etkileri (Ağır Ağız'ın gard kırma bayrağı, açık sersemletmeler, saptırmalar).

## Yeni karar ya da onay bekleyenler

**Karar gerekenler**

1. **K08, Örs Dönüşü duvarı (karar verildi: K08.1, yukarıda).** Birincil yolda isabet sendelemesi veriyordu, ikincil yolda vermiyor; katalog metni
   yalnız "hasar alır" diyor. (a) ikincil kalsın (uygulanan); (b) birincile dönsün; (c) ikincil kalsın, açık kısa bir
   sersemletme eklensin (yeni değer ister).
2. **K08/K34, öldürme olgusu (karar verildi: K08.2, yukarıda).** Armağan ya da dalga hasarıyla ölen düşman için öldürme olgusu yok (yalnız
   `PlayerCombat` yayımlıyor): öldürme XP'si, öldürme Tempo'su ve Son Söz tetiği çıkmıyor. Eskiden de böyleydi,
   değiştirilmedi. Altın ve ganimet veriliyor.
3. **K34, arena nesneleri (karar verildi: K34, yukarıda).** `AstralArenaProps` hasarının kaynağı nesnenin kendisi; yalnız onunla ölen düşman ganimet
   vermez. Çevre ve yoldaş sahipliği politikası açık.
4. **K35.** Özel görev odasının tasarımı (yukarıda).

**Onay bekleyen değerler ve kurallar**

- K08.1: duvar sersemletmesi 0,4 sn (`EffectDamagePolicy.OrsWallStunSeconds`). Oynanış değerlendirmesinden önce
  kullanıcı kararı sayılmaz.
- K08.2 ve K34: "Belirsiz kalan sahiplik ve XP kuralları" listesindeki yedi madde (yukarıda).
- K60 öğrenme eşikleri (başlangıç değeri olarak kabul edildi; doğru karşılık sayısı): Er 3; Atılgan, Büyücü, Kor, Kızıl, Nişancı, Suikastçı, Örs 2;
  Muhafız 1; Mühürlü 0 (`DonanSaniyeOgrenmeEsik`). Pedia "Dene" alıştırmasını tamamlamak öğrenilmiş saymaz.
- K59: sessizlik ve iki basış arası 0,35 sn; Esc anı hemen kapatır; 0,35 sn'den sık aralıksız basış hiç sayılmaz.
- K24: çift tık penceresi 0,35 sn (`PerkDoubleClick.WindowSeconds`); plan kipinde çift tık satın almaz.
- K42 göçü: Yakınlık kademesinin anı günüyle **aynı gün** başlayan kırgınlık romantizm kırgınlığı sayılmaz
  (yalnız sonraki günler).
- K43.2: görev sonu beş dize toplanmadan da kilitlenir; bu durumda beşinci dize `gumus:dize-5-son` metniyle gelir
  (son kararlar turu). Yeni metin onay ister.
- K25: tohum kayıt dosyasına yazılmaz ve arayüzde görünmez; günlükte durur, `EncounterSeedPin` ile verilir.
- K05 (ek karar): ayar kapalıyken çizilmeyenler düşman hayaleti, mor vuruş izi, mermi hayaleti, krater, boşluk izi ve
  kendi hayaletindir. Açık kalanlar: hayalet belirince kısa yavaşlama, Önsezi sesleri, ödül yazıları ("ÖNSEZİ",
  "MERKEZ", "DALGA", "GEDİK", "YUTMA", "MÜHÜR") ve Mühür adayı işareti. Bu ayrım uygulayanın yorumudur.

**Oyuncuya görünen yeni metinler**

- Kapı kartı: "Kazanım: sonraki oda temizlenince", "Kazanım: sonraki odaya girince". Karttan "(sahipsin: güçlenir)" kalktı.
- Ayarlar: "Donan saniye ilerlemesi" satırı, "Elle" / "Otomatik".
- Pedia: anın durum satırı (karşılaşıldı / gösterildi / öğrenildi).
- Skill Tree ipucu: "· çift tık: satın al".
- Ayarlar: "Önsezi (Tempo, deneme)" satırı "Önsezi hayaletlerini göster" oldu.

**İsteğe bağlı sertleştirme (yapılmadı)**

- K10/K31: `FinishRoomCleared` içinde bir kare sonra ikinci `EndRun`; `OnRunEnded` dinleyicilerinin birbirinden yalıtılması.
- K09: `DeleteSave` yan dosyaları (`.old`, `.tmp`) silmez; çağıranı yok.

## Düzeltme turu: kodda düzeltilenler

| Bulgu | Ne yapıldı | Ana dosyalar |
|---|---|---|
| K01 | Önceden saptırma işareti düşmana değil işaretlenen atışa (atıcı + planlanan atış anı) bağlı. İptal edilen atışın işareti sonraki atışa taşınmaz, onu bloke etmez. | `AstralSlice/OnseziSystem.Ranged.cs`, `OnseziReadRules.cs` |
| K02 | Yakın dövüş okuması uyarıdaki tehdit kimliğiyle, mermi okuması namludan çıkarken bağlanan mermi kimliğiyle eşleşir. Kimliğin akmadığı yollarda eski sahip + zaman eşleşmesi durur (bilinçli kısmi). | `OnseziSystem.cs`, `OnseziSystem.Ranged.cs` |
| K03 | Önsezi geçmiş sözlükleri saniyede bir budanır, sahne yüklenince temizlenir. | `OnseziSystem*.cs` |
| K04 | Gedik kesişi, Merkez dalgası ve önceden saptırma hazırlıkta değil taahhütte (`AttackStarted` olgusu) uygulanır; `AttackCancelled` gelirse düşer. Gedik denemesi hazırlıkta harcanmaya devam eder. Armağanların hazırlıkta çalışan kısmı karar turunda düzeltildi. | `OnseziSystem*.cs` |
| K06 | Değişmeyen armağan davranışları yeniden yaratılmıyor; `PerkHooks.SetExtraBehaviours` yalnız çıkanı söker, yalnız yeni geleni takar, sırayı korur. | `Progression/SkillTree/Runtime/PerkHooks.cs`, `SealBoons/SealBoonRun.cs`, `SealBoonCatalog.cs` |
| K09 | Daha yeni sürümle yazılmış kayıt yüklenince dosyaya yazma kapatılır; Hub'da bildirim çıkar. Silme karar turunda eklendi. | `Managers/SaveManager.cs`, `SaveMigrations`, `SaveFileIO` |
| K10 | Koşu sonunda ara kayıt kalktı; `EndRun` tek kayıt yapar. | `RunResourceBankService`, `EconomyManager` |
| K17 | İnsan çakışması hazırlıkta ayrılır, taahhütte uygulanır, iptalde bırakılır. | `Progression/Nabiz/PulseRing.cs`, `PulseRingController.cs` |
| K19 | Bestekâr C08 Doğaçlama hakkı ve C10 Süit ilerlemesi iptal edilen vurguda geri alınır. | `EdgePerks.Composer.cs`, `EdgeRules.Cadence2.cs` |
| K21 | Analiz sıfırlama yeni profili kayda yazar; eski profil geri gelmez. | `PlayerStyleAnalyzer` |
| K27 | İkiz mühür nadirlik basamağında gösterilmiyor: teklifte, ödül bildiriminde ve sahiplik listesinde nadirlik adı yerine "İkiz mühür" etiketi çıkar. Güçler ve iç değerler değişmedi. Kullanıcı kararı (2026-12-08, seçenek A). | `SealBoons/SealBoonCatalog.cs`, `SealBoonView.cs` |
| K29 | Uyandırma taş sayısı ilişki bonusu dahil edilerek hesaplanır (%75+5 → 2 taş, %45+5 → 5). | `WeaponProgressionService` |
| K31 | `EnemyBase.Die` önce altın ve ganimet olayını, sonra `RoomManager.OnEnemyDied`'ı çağırır. | `Enemy/EnemyBase.cs` |
| K32 | Tamamlanan koşuda "ulaşılan oda" bir fazla yazılmıyor. | `RunEndRules`, `EconomyManager` |
| K36 | Bitmemiş diyalog sahnesi Esc ile kapanınca sahne görülmüş sayılır ve yeniden oynamaz; seçimin etkisi bir kez uygulanır, tekrar kazanılamaz. | `NpcConversation`, `NpcDialoguePanel` |
| K37 | Seçilemeyen romantik seçenek gösterilmez. | `NpcConversation`, `IliskiRules` |
| K38 | `EbeTired` penceresi 3 günden 10 güne çıktı, eşik aynı (6'dan çok ölüm): son 9 koşunun 7'sinde ölünce yorgunluk sahnesi tetiklenir. Kullanıcı kararı (2026-12-08, seçenek A). | `Iliski/IliskiRules.cs` |
| K39 | Ozan'ın `sarkimi-dinlemedin` kırgınlığı koruma anında affedilir. | `CompanionRules`, `CompanionField` |
| K40 | "Birlikte öldürme" kararı öldürücü darbenin olgusu geldikten sonra verilir. | `CompanionField`, `CompanionRules` |
| K41 | Kademe kapısı anılarının en yenisi 24'lük budamadan muaf. | `IliskiRules` |
| K44 | Smoke testi kayıt sandbox'ına girmeden çalışmaz; kayıt klasörünün parmak izi önce/sonra karşılaştırılır. | `AstralSlice/PlayerBuildSmoke.cs` |
| K45 | Smoke testinin başarı koşulu adım adım notlanır; çıkış kodları 0 başarı, 2 başarısız, 3 ölçülemedi, 4 izolasyon yok. | `PlayerBuildSmoke.cs`, `PlayerBuildSmokeRules.cs` |
| K46 | Uyarı halkaları tek paylaşılan malzeme kullanır. | `AstralArenaProps` |
| K47 | `AstralLook` yok olan nesne kayıtlarını 120 karede bir atar. | `AstralLook` |
| K51 | Smoke testi izolasyonsuz çalışmaz. Yayın ayrımı karar turunda yapıldı. | `PlayerBuildSmoke.cs` |
| K54 | "Sıfırla" yalnız açık sekmenin ayarlarını sıfırlar. | `TempoSettings`, `TempoSettingsPanel` |
| K55 | Sıfırlamada kalite, pencere kipi ve çözünürlük için açık varsayılanlar uygulanır (çözünürlük: ekranın yerel çözünürlüğü). | `TempoSettings` |
| K56 | Çakışan tuş ataması reddedilir, kırmızı uyarı çıkar; Esc ve TAB atanamaz. | `UI/Theme/TempoKeybindRules.cs`, `TempoSettingsPanel` |
| K57 | Ters Nabız'da doğru jeton parlar. | `UI/OlcuNabizHUD.cs`, `PulseRing.SteppedSlot` |
| K58 | Savaşın Yankıları ganimeti koşu sonu anlık görüntüsünden okur. | `EconomyManager`, `SavasinYankilariPanel` |
| K61 | `sealSeen` sahne ve koşu sınırında temizlenir. | `TempoPediaBook` |
| K62 | Son hasar bağlamı sahne ve koşu sınırında temizlenir. | `TempoPediaBook` |
| K63 | Alıştırma yalnız kendi yankısından gelen olguyu sayar; Eğitim Alanı'nda aynı düzeltme. | `TempoPediaTrials`, `PediaRules`, `Iliski/Runtime/TrainingArea.cs` |

Ayrıca manuel bulgu M01'in metni düzeltildi: "Yankı hasar vermez. XP ve ganimet vermez; alıştırma ilerlemesi kaydedilir."

## Düzeltme turunun açık Play Mode grupları

Önceki sürümde "Play Mode'da bakılacaklar" diye duran sekiz grup. Her biri için otomatik denetim yazıldı
(`Editor/AssetStudio/AstralGameplayPlaytest.AcikGruplar.cs`) ve ilgili senaryonun sonunda koşuluyor.

| # | Grup | Otomatik denetim | Unity | Elle bakılacak kalan |
|---|---|---|---|---|
| 1 | Mühürdar: armağan alınca öncekilerin durumu sürüyor mu (K06) | `acik1:*` (4): aynı örnek, bekleyen etki, seri korunur | Geçti | — |
| 2 | Önsezi: iptal edilen atış ve iptal edilen saldırı (K01, K04) | `acik2:*` (4): iptalde kapı kapanır ve dalga harcanmaz, taahhütte harcanır; işaret düşer, sonraki atış dönmez | Geçti | K04 olgu yoluyla ölçüldü; gerçek tuşla "saldır, Dash ile iptal et" denemesi |
| 3 | Nabız: çakışma hakkı ve Ters Nabız parlaması (K17, K57) | `acik3:*` (4) | Geçti | Parlamanın görsel olarak doğru yuvada görünmesi |
| 4 | Koşu sonu: son altın, ganimet, ulaşılan oda (K31, K32, K58) | `acik4:*` (5) ve `k31*`, `k10*` | Geçti | — |
| 5 | Diyalog: Esc ile çıkış, gizli romantik seçenek (K36, K37) | `acik5:*` (7) | Geçti | — |
| 6 | Yoldaş: birlikte öldürme ve çalınan öldürme (K40) | `acik6:*` (5) | Geçti | — |
| 7 | Ayarlar: sekmeye özel sıfırlama, çakışan tuş, varsayılanlar (K54–K56) | `acik7:*` (10) | Geçti | Gerçek pencere kipi ve çözünürlük değişimi (editörde uygulanmaz); Input System eylem atamaları |
| 8 | Pedia: alıştırma yalnız kendi yankısıyla ilerler (K63) | `acik8:*` (3) | Geçti | Olgu eşlemesi değil alıştırmanın süzgeci ölçüldü; Hub'da gerçek Parry ile bir deneme |

K36 notu: önceki sürüm "etkiler geri alınır" diyordu. Kodun yaptığı ve denetimin ölçtüğü şudur: seçim yapılmış
sahne Esc ile kapanınca tamamlanmış sayılır ve yeniden oynamaz; etki bir kez uygulanır, ikinci kez kazanılamaz.

## Manuel kabulde bakılacaklar

Otomatik denetimler davranışı ölçer; his, okunabilirlik ve gerçek giriş zamanlaması insan gözü ister.

- K08: Kıvılcım düşmanı artık sendeletmiyor; Ağırlaşma ve Kütle alanındaki düşmanlar titreyip kırılmıyor. Bu his
  kabul edilebilir mi?
- K08.1: Örs Dönüşü ile duvara çarpan düşmanın 0,4 sn sersemlemesi: süre az mı, çok mu; Perfect Parry'nin ödülü
  olarak okunuyor mu; elite ve boss karşısında (sersemletme yok ya da reddedilir) tutarsız görünüyor mu?
- K08.2: armağan, dalga ya da Nabız ile ölen düşmanın XP ve Bütçe vermesi fark ediliyor mu; koşu sonu raporundaki
  "Dolaylı öldürme" satırı anlaşılır mı; Son Söz zincirinin yeniden tetiklenmemesi doğru his mi?
- K34: levha, kristal ve yarıkla ölen düşmandan ganimet ve ödül; yoldaşın bitirdiği düşmanın tam öldürme ödülü
  vermesi fazla mı?
- K43.2: beş dizeden önce görev sonu alınmış bir kayıtta Ozan'ın beşinci dize konuşması.
- K04: saldırıya basıp hazırlıkta Dash ile iptal edince gölge vuruşu, Gedik, dalga ve önceden saptırma çıkmamalı
  (otomatik denetim olgu yoluyla ölçüyor, gerçek tuş zamanlamasıyla değil).
- K34 (önceki tur): yalnız Son Söz, Kıvılcım ya da dalga ile ölen düşmandan ganimet düşmeli.
- K59: elle ilerlemenin hissi; dövüş ortasında tuşa basılıyken açılan anın yanlışlıkla atlanmaması; otomatik kip.
- K60: Pedia'daki durum satırının okunabilirliği; eşikler.
- K24: çift tıkın hızı ve yanlışlıkla satın alma riski.
- K26, K28: kapı kartındaki kazanım satırı; Mühür kapısının yer değiştirmesi.
- K05: Önsezi hayaletleri kapalıyken oyunun hissi: hayalet ve mor iz yokken okumalar yine ödül veriyor (can, kesme,
  arkaya geçen Dash); görünmeyen bir şeyin ödüllendirilmesi ve nedeni görünmeyen kısa yavaşlama rahatsız ediyor mu?
- K18, K57: Ters Nabız'da yönün oda geçişinde sürmesi ve parlamanın doğru yuvada görünmesi.
- K42, K43, K43.2: ilişki ve Ozan görevi akışı, gerçek bir koşuda.
- K55: gerçek pencere kipi ve çözünürlük değişimi (editörde ölçülemez; yalnız kayıt değerleri ölçüldü).
- K56: Input System eylem atamaları (etkileşimli yeniden atama otomatik denenmedi).
- K25: iki ayrı koşuda aynı odanın farklı kurulması.

## Ölçüm, fırsat ve ertelenenler (dokunulmadı)

K11–K16, K23, K30, K33, K48–K50, K52, K53: ölçüm, izleme ya da fırsat maddeleri; kod düzeltmesi değil.
K20 (silah ritim kitleri): içerik işi. K22 (silah kimliğinin görünen adla eşleşmesi): geniş veri değişikliği,
"şimdi geniş refactoring yok" ilkesiyle ertelendi. K34'ün ölçüm kısmı açık; sahiplik kısmı K08 ile başladı, son
kararlar turunda çevre ve yoldaşla tamamlandı.

## Düzeltmelerde açık kalan küçük noktalar

- K31: eşya ganimeti öldürücü darbenin olayında, koşu bitişinden sonra çözülür ve ikinci `EndRun` ile yatar (ölçüldü, tam bir kez); oda dışı düşmanın geç altını yatmaz.
- K32: eski kayıtlardaki bir fazla değerler için göç yok (karar).
- K41: kapı anısı daha önce budanmış kayıt için onarım yok (karar).
- K55: sabit 1920x1080 yerine ekranın yerel çözünürlüğü (karar).
- K56: çakışmada takas yok, yalnız ret (karar); F8 ayrılmış tuşlar arasında değil.
- K17: "ÇAKIŞMA!" yazısı artık basışta değil taahhütte çıkar.
- Smoke testi `Room_01`'i denetler (`SaveSandbox.Active` altında ortak bölüm atlanıyor).

## İnceleme sırasında görülen, kapsam dışı bırakılanlar

- `BlacksmithUI.cs:370` alt yazısı +5 bonus dökümünü göstermiyor.
- `Hurt()` hasar sayısını iki kez gösteriyor olabilir (doğrulanmadı).
- `OnseziSystem.Area.cs` içinde doğrudan `AddTempo` çağrısı var (omurga kuralına aykırı).
- `demiri-dinlemiyorsun` ve `demonking-oldu` kırgınlıklarının af yolu yok; `yirmi-yil-alay` ve `lilith-sirri` hiç başlatılmıyor.
- Nesne başına `new Material` adayları: `EnemyKamikaze.cs:227`, `TrapArea.cs:65`, `CombatFeedbackDirector.cs:303`, `SecondKeeperScript.cs:275`.
- Boss ve MiniBoss itilmediği için Örs Dönüşü'nün "duvar" hasarını duvara çarpmadan alır (eski davranış; son
  kararlar turunda yalnız sersemletme onlara verilmedi).
- Koşu bitişinden sonra gelen öldürme olguları (silahın `Kill` olgusu dahil) rapor bitişte kurulduğu için ekranda
  eksikti; XP bölümü ekran açılırken yenilenerek kapatıldı, öteki bölümler (altın, savaş tarzı) bitişteki görüntüdür.
- Doğrulanmamış şüphe: Hub'da dövüş girdisi kapalıysa Pedia "Dene" alıştırması Eğitim halkası dışında tamamlanamayabilir.
