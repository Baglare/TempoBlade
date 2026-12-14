# TempoBlade — M/K son teknik kapanış (S23–S33)

**Tarih:** 2026-12-14 · **Dal:** `feature/combat-v3` (başlangıç `05e21338`, önceki teknik teslim `c2571b00`) · **Merge:** yok
**Kararlar:** `m-k-son-tasarim-kararlari-2026-12-14.md` (S23–S33 hepsi A). Önceki K/M kayıtları `m-k-teknik-teslim-raporu-2026-12-14.md` içinde aynen geçerlidir; bu rapor onları silmez, yalnız S23–S33 kapanışını ekler.

Otomatik doğrulama manuel kabul değildir. Play Mode ve build bu turda çalıştırılmadı (süre sınırı: hedef 5, üst sınır 10 dakika; kullanılan ~4,5 dakika).

## 1. S23–S33 son durum

| Karar | Konu | Durum | Kanıt / not |
|---|---|---|---|
| S23 | Örs sersemletme çarpanları (0,4 / T3 0,54) | Korundu, kod değişmedi | Manuel his kabulü bekler (bölüm 5) |
| S24 | Şövalye faz 2 atış hattı | **Uygulandı**, saf kural testi geçti, Play ölçümü yapılmadı | Bölüm 2.1 |
| S25 | Mesafeye bağlı angajman | Korundu, kod değişmedi | — |
| S26 | Lilith birlikte bitiriş: tek İnfaz, tek tam ödül | Korundu (`c2571b00`'da uygulanmıştı) | MKYoldas 45/45 (önceki tur) |
| S27 | İkiz Geçiş telemetrisi Dash'ten ayrı | **Uygulandı**, harness testi geçti | Bölüm 2.2 |
| S28 | Çift hançer / çift kılıç ayrışması | Silah üretim aşamasına devredildi | Bölüm 7 |
| S29 | Mızrak mekaniği değişmez | Model/animasyon aşamasına devredildi | Bölüm 7 |
| S30 | Üç silah ana oyuna | **Kısmen.** Veri tabanına eklendi; edinme yolu karar bekliyor | Bölüm 3 |
| S31 | Test verisi yayın build'inden çıkarılsın | **Uygulandı**, statik/derleme denetimi geçti, gerçek build doğrulaması sonraki aşamada | Bölüm 2.4 |
| S32 | Bekçi faz 2 geri çekilmesi | Manuel kabul listesine alındı | Bölüm 5 |
| S33 | LeapSlam engelde kısa düşme | **Koşul sağlanmıyordu, düzeltildi**; saf kural testi geçti, Play ölçümü yapılmadı | Bölüm 2.3 |

## 2. Değişiklikler ve kök nedenler

### 2.1 S24 — Şövalye faz 2

**Kök neden (geometri).** Saray avlusunda çember merkezi boss doğuşudur (0,5; 2). Donmuş çeşmenin engeli 2,1 birim yarıçaplıdır; oyun düzleminde (0; −0,57) merkezli, 2,1 × 1,2 boyutlu bir elipstir. Yelpaze mermisinin yarıçapı 0,5'tir. Faz 2'de çember 2,4'e daralır; gövde payıyla Şövalyenin durabildiği disk 1,95 yarıçaplıdır. Bu diskin hiçbir noktasından girişteki oyuncuya (0; −6,5) açık düz hat yoktur. Faz 1'in 3,15'lik diskinde kenardan hat vardır. Önceki tur "hat yoksa yelpazeyi atla" kuralı faz 2'de her atışı atlıyordu; girişte durmak güvenli bir köşeye dönüşüyordu.

**Düzeltme.** Faz 2 çemberi artık **ilk çemberin içinde kalarak** daralır.
- Aynı merkezli küçük çemberden oyuncuya hat varsa davranış eskisiyle aynıdır.
- Hat yoksa çember, hat veren tarafa kayar ve ilk çembere içten teğet kalır. Aday yönler oyuncu yönüne en yakından başlar.
- Merkez, yarıçapla birlikte yumuşakça kayar. Daralma başında merkez yerindedir.
- Şövalye ilk çemberin (kapının izi) dışına hiçbir zaman çıkmaz. Oyuncu çekilmez.
- Boss canı, hasarı ve saldırı sırası değişmedi.

Dosyalar:
- `RouteBossRules.cs` (`KnightCircleRules.CenterAt`, `PickShrinkDir`, saf)
- `KnightScript.cs` (`Origin`, `ShrinkDir`, `OnPhaseEntered`, `LateUpdate`)
- Önceki çeşme, engel ve çember sınırı düzeltmeleri korunur: atış noktası seçimi (`TryFiringSpot`), hat yoksa yelpazeyi atlama ve `Keep` aynıdır.

**Risk:** çember merkezden kaymış görünür ve Şövalye faz 2'de oyuncuya yaklaşır. "Daha az kıpırdar" hissini ve zorluğu değiştirebilir; manuel kabulde bakılmalı. Seçim, faz 2'nin başladığı anda oyuncunun konumuna göre bir kez yapılır. Oyuncu sonra hat olmayan bir noktaya geçerse yelpaze eskisi gibi atlanır.

### 2.2 S27 — İkiz Geçiş telemetrisi

**Kök neden.** `ThreatBridge.TryDodge`, yer değiştirmedeki dokunulmazlığı Dash'ten ayırt etmeden `Dodge` olgusu yayımlıyordu. Telemetri ve rapor ikisini aynı sayıyordu.

**Düzeltme.** `CombatFact.relocationDodge` bayrağı eklendi.
- `TryDodge`, yalnız gerçek bir Dash penceresi yokken ve kit yer değiştirmesi sürerken bayrağı koyar.
- Bu durumda sonuç her zaman `Dodged`'dır. Önceki sonuç da buydu, çünkü Dash penceresi dışındaki temas zaten `Dodged` sayılıyordu. Yani ödül farkı yoktur.
- Olgu türü, Savunma Bütçesi, XP ve Tempo aynıdır. İkinci sayaç ya da ikinci ödül yoktur.

Ayrı görünen yerler:
- `SkillXpLedger` birincil yer değiştirme kaçınmalarını `SkillRunReport.relocationDodges` içinde sayar.
- Savaşın Yankıları "Temel eylemler" bölümünde "Kaçınma" ile "İkiz Geçiş ile kaçınma" iki ayrı satırdır; toplam aynıdır.
- Developer Mode savaş günlüğünde olgunun yanına "(İkiz Geçiş)" yazılır.
- `IkizKiymikKit` S19 kuralını artık bayraktan da okur: yetenek kendi Kıymık hakkını beslemez.

Dokunulmazlık yalnız gerçek yer değiştirme süresince kalır (`IsRelocating`, değişmedi).

### 2.3 S33 — LeapSlam iniş alanı

**Kök neden (kod okuması; Play'de ölçülmedi).** Koşul iki yolda da sağlanmıyordu.
- **Zemberek `leap_slam`:** iniş noktası uyarı anında oyuncu konumuna (en çok 3,5) sabitleniyordu. Atılma (`DashFixed`) sabit engelin 0,3 önünde durur. Darbe gövdenin durduğu yerden çıkar, ama yer işareti ve tehdit dairesi engelin ötesindeki hedefte kalıyordu.
- **Boss `leap`:** gövde `MovePosition` ile taşınırken engelde kalıyor, darbe ise işaretli noktaya iniyordu (`StrikeArea(leapTarget)`). Darbe gövdeden kopuk iniyordu.

**Düzeltme.** İniş noktası, gövdenin o hareket kuralıyla engeli aşmadan ulaşabildiği en uzak yere kısaltılır (`LeapReachRules.Reach`, saf).
- Zemberek: `EnemyLocomotion.DashReach`, `DashFixed`'in aynı ileri yoklamasıyla.
- Boss: gövde yarıçaplı sabit engel yoklaması. İzleme penceresi boyunca her karede yeniden hesaplanır.

Sonuçta yer işareti, tehdit dairesi, gövdenin indiği yer ve darbe aynı noktadır. Engel aşma ve alternatif iniş eklenmedi.

Dosyalar: `EnemyRouteRules.cs`, `EnemyLocomotion.cs`, `EnemyBerserker.cs`, `EnemyBoss.Moves.cs`.

### 2.4 S31 — Yayın yalıtımı

**Kök neden.**
- `Resources/TestBuildAssets.asset` (eğitim kuklası `Enemy_Dummy` ve üç silahın listesi) Resources içinde olduğu için her build'e giriyordu.
- `TestBuildAssetRegistrySO` sınıfı `#if` dışındaydı ve yayın DLL'inde bulunuyordu.

**Düzeltme.**
- Kayıt `Assets/_Project/ScriptableObjects/TestBuildAssets.asset` yoluna taşındı. `git mv` kullanıldı; GUID ve referanslar aynıdır.
- Sınıf `UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE` ile korunur. Okuma tek yerden yapılır (`TestBuildAssetRegistrySO.Load()`): test build'inde Resources'tan, editörde kalıcı yerinden.
- Test build'i (`AstralPlayerBuild` + `-tbTestBuild`), derleme süresince kaydı Resources'a taşır ve `finally` ile geri koyar (`TestBuildAssetStaging`).
- Yayın yolu kaydın Resources dışında olduğunu garanti eder. Yarım kalmış bir test build'inden kalan kaydı geri taşır. Kayıt iki yerde birden varsa build durur.
- `TempoBuild` ön kontrolüne "Test kaydı Resources içinde" hatası eklendi.
- `Enemy_Dummy` yalnız bu kayıttan referanslanıyor; yayından çıkar.
- Üç silah artık `WeaponDatabase` üzerinden her iki build'de de bulunur (ortak varlık, çıkarılmadı).

`AstralPerfBuild` (dilim performans build'i) kaydı almaz; kuklayı kullanmıyor.

## 3. Üç silahın entegrasyon durumu (S30)

Ayrıntılı inceleme kanıtları (dosya:satır) bu turdaki okuma raporundan alındı. Hiçbir ekonomi değeri değiştirilmedi.

| Konu | İkiz Kıymık | Fay Hattı | Kırık Akor |
|---|---|---|---|
| Kalıcı kimlik | `w_ikiz_kiymik` | `w_fay_hatti` | `w_kirik_akor` |
| Kimlik çakışması | yok (16 silah, hepsi benzersiz, `WeaponIds.All` ile eşleşir) | yok | yok |
| Eski ad → kimlik | `WeaponKeyResolver` içinde var | var | var |
| Tür | DualBlades (İğne ile aynı) | Sword (Yetim Çelik ile aynı) | Sword |
| Kit + 3 Yemin + katmanlar | var | var | var |
| `WeaponDatabase` | **Eklendi (bu tur)** | **Eklendi** | **Eklendi** |
| Dükkân (`ShopStock`) | yok (karar) | yok (karar; fiyat 0 = satılamaz) | yok (karar; fiyat 0) |
| Kayıt uyumu | kimlik dizgesiyle tutulur; göç gerekmez | aynı | aynı |
| Demirci / Kalıp Defteri / Envanter | tür varsayılanları; silah başına veri gerekmez | aynı | aynı |
| Developer Mode | test kaydı + veri tabanı (çift giriş elenir) | aynı | aynı |
| İkon | yok (16 silahın hiçbirinde yok) | yok | yok |

**Bu turun etkisi:**
- Kuşanılan silah sahne yüklenince artık kaybolmaz (`PlayerWeaponRuntime` veri tabanından çözer).
- Sahip olunduğunda Demirci, raf ve StatsPanel'de görünür.
- TempoPedia sayfası açılış bayrağıyla gelir.
- **Normal koşuda hâlâ edinilemezler:** dükkânda değiller, boss veya ilerleme ödülü de değiller.

**Karar bekleyen çakışmalar (sessizce çözülmedi):**
1. **Edinme yolu ve fiyat.**
   - Dükkân fiyatları tutarsız: V2 silahları 1, İğne 10, Dikilitaş 250.
   - İkiz Kıymık'ın 10'u İğne'den kopya; Fay Hattı ve Kırık Akor'un fiyatı 0 (satılamaz).
   - Dükkân mı (hangi fiyat), boss/ebeveyn ödülü mü, ilerleme kilidi mi?
2. **Görsel kimlik çakışması.** `WeaponVisualCatalog`'da İkiz Kıymık DualBlades'in, Fay Hattı Sword'un tür varsayılanı (`typeDefault`).
   - İğne bugün İkiz Kıymık modeliyle, Yetim Çelik Fay Hattı modeliyle çiziliyor.
   - Seçenekler: İğne ve Yetim Çelik'e kendi girdisi, ya da tür varsayılanını kaldırmak.
3. **Mekanik örtüşme.**
   - İkiz Kıymık'ın açıklaması ("Hançer. İlk kombolu silah.") ve 4 adımlı kombosu İğne'den kopya.
   - Fay Hattı ve Kırık Akor'un kombo adımları boş (tür varsayılanı), açıklamaları "Başlangıç silahı."
   - Kitler dışında İğne ve Yetim Çelik'ten farkları yok. Ölçü kalıpları ve yükseltme malzemesi tür üzerinden ortak.
4. **İkiz Kıymık "çift hançer" ama türü DualBlades.** Yükseltme malzemesi İğne ile ortak (`golge_lifi`). Kalsın mı? (S28 ile bağlantılı.)
5. **Test kaydındaki silah listesi.** Silahlar veri tabanında olduğu için gereksiz ama zararsız; MKDev senaryosu en az 3 bekliyor. Liste boşaltılsın mı?
6. **İlgisiz bulgu.** Ebeveyn boss silahları (Annenin Kılıcı, Babanın Boynuzu) da `WeaponDatabase`'te değil, bu yüzden sahne yüklenince kuşanılı kalmıyor olabilir. Doğrulanmadı.

## 4. Test sonuçları (gerçek)

| Kontrol | Sonuç | Süre |
|---|---|---|
| `Tools/compile-check.sh` (Assembly-CSharp + Editor), son hal | 0 / 0 hata | ~1 dk (3 koşu: ara + son) |
| `Tools/release-compile-check.sh` | 0 hata; Developer Mode tipleri yok; `TestBuildAssetRegistrySO` yayın DLL'inde **0 eşleşme** (önce vardı) | 49 sn |
| S24 harness testi (`BosslarTests.KnightShrinkTowardLine`, yalnız bu yöntem) | 6/6 | saniyeler |
| S27 harness testi (`RunReportTests.RrRelocationDodge`, yalnız bu yöntem) | 5/5 | saniyeler |
| Ek saf kural denemesi (S24 + S33 `LeapReachRules`, geçici, silindi) | 11/11 | saniyeler |
| Statik: `Resources/` içinde test kaydı yok; `Enemy_Dummy` yalnız test kaydından referanslı | doğrulandı | — |

Harness yöntemleri, paketler derlenip yalnız yeni yöntem yansıma ile çağrılarak koşuldu. Omurga ve Overhaul paketlerinin tamamı bu turda **çalıştırılmadı** (son tam koşu `c2571b00`: 2657/0, 7195/0).

**Çalıştırılmayanlar (başarılı sayılmaz):**
- Şövalye faz 2 Play ölçümü (kayan çemberden yelpaze isabeti).
- LeapSlam Play ölçümü (engelde işaret = iniş).
- İkiz Geçiş gerçek oyunda olgu sayımı.
- Test ve yayın build'i: S31'in gerçek build doğrulaması, test build'inde kuklanın ve silahların varlığı, `-tbDev` erişimi.
- MKDev / MKDusman senaryoları.
- Ekonomi koşusu, performans ve dayanıklılık testleri.
- Not: izole kopyada (`D:/TempoBladeStudio/unity`) eski `Resources/TestBuildAssets` dosyası duruyor. Bir sonraki izole build'den önce senkronla silinmeli; iki kopya varsa build bilerek durur.

## 5. Manuel kabul gerekenler

1. **Şövalye faz 2 (S24):** girişte durun, faz 2'ye geçirin. Çember hat veren tarafa kayıyor mu, yelpaze geliyor mu? Çemberin kayması ve zorluk kabul edilir mi?
2. **LeapSlam (S33):** Zemberek ve boss sıçramasını bir engelin arkasından çekin. İşaret, gövdenin indiği yer ve darbe aynı mı?
3. **İkiz Geçiş (S27):** İkiz Geçiş ile kaçının. Savaşın Yankıları'nda ayrı satırın görünmesi, Dash kaçınmasının artmaması, F12 günlüğündeki "(İkiz Geçiş)" etiketi.
4. **Bekçi faz 2 geri çekilmesi (S32):** otomasyonla doğrulanmadı; elle bakılmalı.
5. **Örs Dönüşü (S23):** 0,4 sn hissi, T3'te 0,54 sn.
6. **Üç silah (S30):** Developer Mode'dan kuşanıp Hub ↔ Gameplay geçişinde silahın korunması, Demirci ve TempoPedia'da görünmesi.
7. **Test/yayın build'i (S31):** test build'inde F12, kukla ve üç silah; yayın build'inde `-tbDev` erişiminin ve kuklanın olmaması.
8. `m-k-teknik-teslim-raporu-2026-12-14.md` bölüm 6'daki önceki manuel kabuller aynen açık.

## 6. Kullanıcı kararı bekleyenler

- **S30:**
  - edinme yolu ve fiyat
  - görsel katalog tür varsayılanı (İğne ve Yetim Çelik başka silahın modeliyle çiziliyor)
  - kopya açıklamalar ve kombo örtüşmesi
  - İkiz Kıymık türü ve malzemesi
  - test kaydındaki silah listesi
  - ebeveyn silahlarının veri tabanında olmaması

  Ayrıntı bölüm 3'te.
- **S24:** kayan çember yaklaşımı tasarımca kabul mü? Risk bölüm 2.1'de.
- K11 askıya alma özelliği ertelenmeye devam ediyor.

## 7. Sonraki UI aşaması için teknik bağımlılıklar

- **Savaşın Yankıları:** `SkillRunReport.relocationDodges` ve "İkiz Geçiş ile kaçınma" satırı hazır. Nihai panel bu alanı okumalı, `Dodge` toplamından yeniden türetmemeli.
- **Olgu:** `CombatFact.relocationDodge`. HUD veya VFX İkiz Geçiş kaçınma geri bildirimi bu bayrağa bağlanır; oynanış koduna UI bağımlılığı eklenmez.
- **Şövalye çemberi:** `KnightScript.Center` faz 2'de hareket eder (`Origin`, `ShrinkDir`). Çember görseli veya HUD göstergesi `Center`/`Radius`'u her kare okumalı.
- **TempoPedia ve silah UI:** üç silah veri tabanında. Kopya açıklamaları ("Başlangıç silahı.", "Hançer. İlk kombolu silah.") yeni metin ister. İkon kütüphanesi 19 silah (hepsi eksik).
- **Developer Mode nihai arayüzü (S06):** test kaydını yalnız `TestBuildAssetRegistrySO.Load()` ile okumalı. Yayında bu tip yoktur; UI yayın koduna bu tipe bağımlılık eklememeli.

## 8. Üretim aşamalarına devredilenler

| Aşama | İş |
|---|---|
| Silah (S28) | Çift hançer (İğne, İkiz Kıymık; DualBlades) ve çift kılıç (Birbirini Arayan; DualSwords) arketip tabloları aynı. Ayrışma stat, kit, saldırı biçimi ve animasyonla yapılacak. Fay Hattı ve Kırık Akor'un kendi kombo adımları ve açıklamaları; silah başına ikonlar (19). |
| Model | Silah başına model (Yetim Çelik ve İğne kendi modelini almalı; şimdi Fay Hattı / İkiz Kıymık modelini paylaşıyorlar). Babanın Boynuzu modeli. Önceki rapor 10.2 aynen. |
| Animasyon (S29) | Mızrak mekaniği değişmez (erişim 2,56, yay 35°); "kısa/yavaş" algısı itme (thrust) klipleriyle çözülecek. İğne/İkiz 3. adım klibinin darbe anı ≥ 293 ms. Önceki rapor 10.1 tablosu aynen. |
| Karakter | Yoldaş nihai modelleri ve ilk mini boss gövdesi (önceki rapor 10.2). |
| Çevre | Saray avlusu çeşmesi oynanışta faz 2 hat sorununun kaynağıydı. Çevre değişirse S24 harness ölçüsü (çeşme engeli 2,1, giriş 0; −6,5) yeniden ölçülmeli. |
| VFX | İkiz Geçiş yer değiştirme izi; Şövalye çemberinin kayarak daralma görseli (şimdi yalnız LineRenderer); LeapSlam iniş işareti mevcut `BossGroundMarker` ile. |
| SFX | İkiz Geçiş sesi; Sarsıntı (isteğe bağlı). Lisans envanteri (K53) açık. |

Yeni model, ikon, animasyon, VFX veya SFX üretilmedi.
