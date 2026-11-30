# Combat V3 — teknik plan (dalga 3)

29 Kasım 2026. Tasarım kaynağı: `combat-v3-tasarim.md`. Kod haritası: `combat-v3-kod-haritasi.md` (alt ajan okuması; değiştirmeden önce kaynağı doğrula). Dal: `feature/combat-v3` (`feature/combat-overhaul-2` 5e34905 üstünden).

Bu belge asistanın (Fable) teknik planıdır. **Buradaki bütün sayılar asistan varsayımıdır**, tasarım belgesinde açık bırakılmış ayrıntıların başlangıç değeridir; oynanarak ayarlanır. Hepsi `CombatCoreRules` içinde veri olarak durur.

## 0. Kapsam

Bu dalgada: §2–§8 ve §12–§13'ün kodla karşılanabilen bütün mekanik kuralları (9 paket, aşağıda). Yeni model, klip ve ses üretimi yok.

Bu dalgada **yok** (asset ya da ayrı karar gerekir): §9 modüler karakter modeli ve gömülü kılıcın Blender'da ayrılması, bireysel silah klipleri, diğer yedi silahın özgün hamle setleri (yalnız hareket/taahhüt profilleri veri olarak gelir), §10 klip üretim hattı ve IK, §11 kamera/ses kalite işi (yalnız mekanik sonuçları ayırt eden ImpactDirector girdileri), Ayna Boss kalıcı hafızası, yoldaş ve gizli tuzak (D28, P29, H11 pasif kalır).

## 1. Ortak kurallar (bütün paketler)

- `CLAUDE.md` mimarisi geçerli: eylemler `ActionResolver`'dan, bekleme `CooldownLedger`'dan, ödül ve his `CombatFact` abonelerinden. Oynanış koduna doğrudan `AddTempo`, hitstop ya da zamanlayıcı yazılmaz.
- **Asset tuzağı:** `Resources/CombatCoreRules.asset`, `CombatRules.asset`, `HeroFormTuning.asset` ve `Player.prefab` eski alan değerlerini serileştirilmiş tutar; kodda varsayılanı değiştirmek oyunda etkisizdir. V3 değeri için **yeni adlı alan** ekle (asset'te yok, kod varsayılanı geçerli olur) ve eski alanı okumayı bırak. `Player.prefab`, sahneler ve TMP fallback font kullanıcının kaydedilmemiş değişikliklerini taşıyor: **bunlara dokunma, commit'e katma.**
- Unity açık. Unity'yi, build'i ya da menü komutlarını çalıştırma. Yeni `.cs` için `.meta` yazma (Unity üretir).
- Saf mantık `Combat/Core` (ya da ilgili saf klasör) içinde, UnityEngine'siz yazılır ve harness `SRC` listesine eklenir. V2 davranışını kodlayan testler V3 kuralına göre **yeniden yazılır**, silinip geçilmez; her yeni kural için test eklenir.
- Her paket sonunda: `bash Tools/compile-check.sh` 0 hata, `bash Tools/OverhaulHarness/run.sh` ve `bash Tools/OmurgaHarness/run.sh` FAIL=0. **Commit, `git add`, stash, dal değiştirme yok**: değişiklikler çalışma ağacında kalır, commit kararı kullanıcınındır.
- Kod yorumları mevcut üslupta (ASCII Türkçe). Perk kodu "perk X var mı" diye sormaz; `PerkStats`/`PerkHooks` kullanılır.
- Belge ile kod çelişirse V3 belgesi kazanır; belge açık bırakmışsa bu plan; plan da susuyorsa en küçük tutarlı çözümü seç ve paket raporunda "varsayım" diye yaz.

## 2. Asistanın özgün tasarım kararları (risk taşıyanlar)

1. **Ritim okuma (Saldırı Baskısı, §3.3).** Düşman savunması zar değildir. Her düşman, oyuncunun kendisine yönelen son saldırılarını gözler ve bir *okunabilirlik* değeri (0..1) çıkarır: saldırı aralıklarının düzenliliği (metronom gibi eşit aralık = okunur), aynı hareket şeklinin tekrarı, aynı yönden geliş ve isabet serisi. Okunabilirlik arketipin eşiğini geçince ve düşman savunabilecek durumdaysa (taahhütte değil, sendelemiyor) bir sonraki saldırıyı karşılar; karşılayınca okuması kısmen sıfırlanır. Oyuncu ritmi bozarak (bekleme, farklı hamle, ağır darbe, yön değişimi, Vurgu, araya savunma) okunmayı sıfırlar. Yani oyunun adı gibi: **tempoyu oyuncu kurar, tekdüze tempo okunur.** Risk: düzenli tıklayan oyuncuya "her N. vuruş bloklanıyor" gibi gelebilir; bu yüzden eşik sayıya değil düzenliliğe bağlı ve savunma görünür bir duruşla önceden belli olur.
2. **Rakibe özgü Clash momentumu** tek işaretli sayı (−3..+3, oyuncu lehine pozitif) olarak `ClashMomentumLedger`'da; güç oranını puan başına %8 kaydırır. Ezici sonuçlar ±2, zafer/yenilgi ±1, dengeli zayıf tarafa +0,25. 2,5 sn temassızlıktan sonra sıfıra doğru 0,5/sn söner; oyuncunun o rakibe başarılı Parry'si rakip lehine momentumu 1 azaltır. Kartopu freni: lehine momentumu olan tarafın sonraki kazancı (|m|/3) oranında küçülür.
3. **Cezalandırma kilidi** bekleme süresi değildir: `ActionResolver` içinde eylem türü başına ayrı bir *zorunlu kilit* tablosu. Perk, Tempo ve iade bunu kısaltamaz (yalnız açıkça tanımlı kontrol direnci çarpanı, alt sınırla). Kilit profilleri veri: hangi komut ne zaman açılır.
4. **Gard kapasitesi** oyuncuda 100; tutmak bedelsiz, karşılanan isabet ağırlığına göre tüketir; bırakınca 1,2 sn sonra 35/sn dolar. Kırılınca Parry/Gard 1,2 sn, saldırı 0,45 sn zorunlu kilit.

## 3. Başlangıç sayıları (hepsi yeni alan, `CombatCoreRules`)

| Konu | Değer |
|---|---|
| Parry hazırlık / pencere / Perfect penceresi | 0,03 / 0,18 / ilk 0,08 sn |
| Parry sektörü yarı açısı | İnsan 55°, İblis (Kanlı Kabul) 45°; silah ve perk çarpanı |
| Parry sonrası bekleme: boşa / yanlış yön / normal / Perfect | 0,75 / 0,60 / 0,18 / 0,04 sn; Perfect ayrıca toparlanmayı keser, yeni yönle anında yeniden Parry yasal |
| Hareketli (Dash içinde) Parry | pencere ×0,85, başarı beklemesi ×1,5 |
| Gard: hareket hızı / dönüş | ×0,40 / 360°/sn; darbe tepkisinde 0,25 sn dönüş yok |
| Gard tüketimi hafif / normal / ağır | 18 / 28 / 50; ağır darbede geri itme |
| Kanlı Kabul normal / Perfect | hasarın %50'si alınır, engellenen kısmın %60'ı Tempo/Karşılık Gücü'ne; Perfect: hasar 0 (kabul edilebilir saldırıda), bekleme 0,05 |
| Kanlı Duruş | %55 hasar azaltma, gard tüketimi ×1,3, sendeleme direnci yalnız hafif/normal |
| Saldırı evreleri (oran) | hazırlığın ilk %35'i iptal edilebilir; darbeden sonra takip, toparlanmanın %60'ından sonra yeni saldırı |
| Saldırıda hareket çarpanı | hazırlık 0,45 (saldırı yönünün tersine girdi ×0,4 daha), taahhüt/darbe 0 + yer değiştirme profili, takip 0,15, toparlanma 0,35→1 rampa |
| Saldırıda dönüş | hazırlıkta en çok 540°/sn, taahhütte kilit |
| Kılıç yer değiştirme (adım 1/2/3) | 0,45 / 0,45 / 0,75 birim ileri; diğer türler `WeaponArchetypeDefaults`'ta tablo |
| Dash | başlangıç 0,02 sn (dokunulmazlık yok), dokunulmazlık 0,16 sn, kalan süre çıkış; yönsüzse fare yönü |
| Ceza: düşman bloğu (geri tepme) | saldırı 0,35 |
| Ceza: düşman Parry'si | saldırı 0,70, Parry/Gard 0,30, Dash 0,15 |
| Ceza: düşman Perfect Parry'si | saldırı 1,00, Parry/Gard 0,55, Dash 0,45, hareket ×0,3 |
| Ceza: Clash yenilgi / ezici yenilgi | saldırı 0,60 / 1,00; Parry 0,25 / 0,60; Dash 0,20 / 0,60 |
| Clash bantları (güç oranı) | ezici ≥1,5; zafer >1,15; dengeli ≥0,85; yenilgi ≥0,58; altı ezici yenilgi |
| Okunabilirlik eşikleri | Melee 0,80 (yalnız blok), Warden 0,55, Duelist 0,55 (Parry; 0,82 üstü Perfect; elit 0,48/0,75), Assassin 0,60 (sıyrılma), Berserker 0,70 (zırhlı karşılık), boss profil verisi |
| Savunma Bütçesi | tehdit kimliği tek ödül; (rakip, hamle, savunma ailesi) tekrar çarpanı 1 / 0,6 / 0,3 / 0,1, 4 sn'de bir basamak geri; karşılaşma havuzu 30 + canlı düşman başına 4, boss +30 |

Not (29 Kasım, Gemini Neon denge okuması sonrası): Parry süreleri, Dash dokunulmazlığı, Clash alt bandı, Duelist eşiği, bütçe sönümü ve gard kırılma kilidi yumuşatıldı; gerekçeler `combat-v3-hamle-taslagi-gemini.md` §3. Düşman ceza kilitleri ve gard tüketimi asistanın değerinde bırakıldı (cezanın hissedilmesi kabul ölçütü). **Bu tablo ile `CombatCoreRules` kod varsayılanı çelişirse tablo geçerlidir; gören paket düzeltir.** Düşman hamle ve savunma profili verisi için başlangıç: `combat-v3-hamle-taslagi-gemini.md` §1–2 (öneri; V3 kurallarıyla çelişen satır uygulanmaz).

## 4. Paketler (sırayla; her biri önceki commit'in üstüne)

(Paketler commit'lenmez; her paket bir öncekinin çalışma ağacındaki değişikliklerinin üstüne yazar.)

### P1 — Eylem çekirdeği
`ActionResolver`/`ActionTimeline`/`CooldownLedger`/`CombatCoreRules`/`CombatFact`/`ThreatLedger` (saf) + testler.
- Zorunlu kilit tablosu (`ForcedLock`): tür başına `until`, sınıf (Normal recovery'den ayrı), kaynak; `Evaluate` kilitliyken `Buffered` döner, `EarliestLegal` hesaba katar; `Reduce/ShortenRecovery/ShiftWindows` etkilemez. `PunishProfile` veri yapısı ve `ApplyPunish(profile, now, resist01)`.
- Sonuca bağlı bekleme: yürütücü şerit bitmeden `SetOutcomeCooldown(kind, seconds)` yazar; alt sınırlar korunur.
- Alt evreler: `ActionSpec`'e iptal sınırı ve takip sonu oranları, `ActionTimeline.SubPhaseAt` (Hazırlık/Taahhüt/Darbe/Takip/Toparlanma). Üç değerli `ActionPhase` ve olayları kalır.
- `ActionKind.Guard` (El şeridi, süresiz tutma; bırakınca biter), Parry→Gard ve Gard→Parry yasal geçişleri; Perfect sonrası Parry→Parry.
- Girdi tamponu: öncelik sınıfı başına tek giriş (Savunma > Dash > Saldırı); düşük öncelik yükseği ezmez; tamponlanan girişle birlikte **komut anındaki nişan yönü** saklanır.
- Yeni olgu türleri: `Guarded` (ödül bandı dışında), `ParryWhiffed`, `ParryWrongDirection`, `AttackBlocked`, `AttackParriedByEnemy`, `AttackPerfectParriedByEnemy`, `AttackCancelled`, `ClashCrushed`, `GuardBroken`(oyuncu). `ThreatOutcome.Guarded`. `ThreatInfo`'ya `bloodAcceptable`, `guardable`, ağırlık.
- `PlayerGuard` (kapasite, tüketim, gecikmeli dolum, kırılma) saf sınıf.

### P2 — Oyuncu savunması
`ParrySystem`, `ParryBladeGuard`, `ThreatBridge`, `Projectile`, `HeroFormController`, `PlayerController`, `PlayerActionDriver`, `EnemyPlayerHitUtility`.
- Yön: komut anı fare yönü; sektör testi saldırganın merkezine değil **temas noktası / yaklaşma vektörüne**; açı veriden. Mermi yönü `-hız`; saldırganın anlık konumuna düşen yol kaldırılır; savuruşla mermi sektirme yalnız savunma kabul edilince.
- Sonuç sınıfı (boşa / yanlış yön / normal / Perfect) ve §3 beklemeleri; boşa ve yanlış yön cezası olgu abonesiyle.
- Sağ tık basılı: pencere kapanınca Gard / Kanlı Duruş; ceza kilidini aşamaz; bırak-bas ile yeniden Parry. Gard isabeti `Guarded` olgusu: Tempo, Karşılık Gücü, nota, XP, kalp adımı **yok**.
- Kanlı Kabul yönlü ve üç kademeli; `bloodAcceptable` olmayan saldırı kabul edilemez.
- Otomatik Riposte ve otomatik şok dalgası kalkar. Manuel karşılık: savunmadan sonraki pencere içinde oyuncunun kendi saldırısı isabet ederse `Riposte` olgusu.
- Düşmana Parry tepkisi artık `ParryReactionContext` ile gard hasarı + tepki sınıfı taşır (uygulaması P4).

### P3 — Hareket ve taahhüt
`PlayerController`, `PlayerCombat`, `PlayerActionDriver`, `WeaponArchetypeDefaults`, `ComboStepData`, `IsoFacingController`.
- Üç hareket durumu (serbest / kontrollü / taahhütlü) El şeridinin alt evresinden türetilir; §3 çarpanları. Geri koşarak öne vurma biter.
- Silah türü başına yer değiştirme profili (mesafe, süre, başlangıç oranı, yanal açı), her saldırıda duvar güvenli uygulanır; ıskada da tamamlanır. Nişan mıknatısı yalnız sınır içinde düzeltir.
- Dash evreleri, yönsüz Dash fare yönüne; Perfect Dash yalnız dokunulmazlık içinde gerçek temasla; boş Dash ödülsüz.
- Dash+saldırı: silah türü başına hücum adımı verisi. Hareketli Parry bedeli.
- `AttackStarted` taahhüt anında kesinleşir; erken iptal `AttackCancelled` yayımlar; Karşılık Gücü taahhütte tüketilir (erken iptalde geri verilir).

### P4 — Düşman aktif savunması ve tepkiler
`Enemy/Brain/*`, `EnemyBase`, `EnemyDefenseController`, `EnemyDamagePayload`, `IParryReactive`, arketip sınıfları, `PlayerCombat` (savuşturulma).
- Saf `AttackPressure` (karar 1), `BrainContext`'e girer. Savunma seçimi arketip verisi: blok, Parry, Perfect Parry, sıyrılma, zırhlı karşılık. Savunma yalnız Gözlem/Konumlanma'da ya da açıkça işaretli hamlede; görünür duruşla.
- `EnemyDamageResult` blok/Parry/Perfect bayrakları → oyuncuya `PunishProfile` ve olgu. Blok gard tüketir; hafif saldırı düşük gard baskısı.
- Parry tepkisi hamleye özgü: `AttackDefinition`'a `parriedRecovery`, `perfectParriedRecovery`, `chainSurvivesParry`, `chainSurvivesPerfect`, gard hasarı. Normal Parry gard baskısı uygular; Perfect asla normalden zayıf olmaz. Tepkiden sonra karar gecikmesi (anında yeniden saldırı biter).
- Vuruşla kesilme hamle ve evreye bağlı (taahhütten sonra hafif vuruş irkiltmez; sürekli sersemletme yok).
- Yaklaşma ile darbe ayrımı: darbe menzili = gerçek erişim; uzun erişim yalnız uyarılı atılma hamlesinde. Arketip başına dönüş hızı; toparlanmada yavaş dönüş; Warden kalkanı 180° anında dönemez.
- Cezalandırma hamleleri: yalnız oyuncunun **görünür** kilidinde seçilebilir etiket.

### P5 — Clash V3
`BladeClash`, `EnemyPlayerHitUtility`, `CombatMath`, `ClashMomentumLedger` (yeni saf), `ImpactDirector` girdileri.
- Tetik yalnız iki etkin süpürmenin gerçek teması; `TryEarlyClash` ve `TryChainClash` kalkar; zincir oyuncunun gerçekten yaptığı ardışık saldırılardan sayılır.
- Beş bant, `ClashCrushed`; güç girdisine temas açısı kalitesi, rakip dengesi ve momentum. Sonuçlar §3 ceza profilleriyle; Clash sırasında genel dokunulmazlık yok.
- Momentum defteri (karar 2), karşılaşma sıfırlamasında temizlenir; `BrainContext.clashMomentum`.
- Karşılık Gücü kaynak bileşimi (Parry→gard, Clash→denge, Dash→açıklık, Kanlı Kabul→hasar), tek havuz; rakip başına tekrar azalması.

### P6 — Arketip repertuvarı, Assassin, elitler
`EnemyMoveLibrary`, arketip sınıfları, elit profilleri.
- Assassin: eski gizlilik katmanları `git show` ile karşılaştırılıp geri getirilir (konumlanmada neredeyse görünmez, hazırlıkta silüet + ses, atılmada belirgin, toparlanmada açık; yalnız Assassin'ler kalınca kısmi görünürlük). Atılma gerçek hitbox, yönlü Parry ve Clash; Perfect Parry atılmayı keser ve gizliliği bozar.
- Melee, Duelist, Warden, Assassin, Berserker için §6.1 tablosundaki hamleler `AttackDefinition` verisi olarak (mevcut klip/hareket şekilleriyle); menzilliler ve destekler mevcut hamleleriyle V3 kurallarına uyar.
- Elit: profili olmayan doğuşa arketip varsayılanı; Melee "disiplinli blok", Berserker "momentum öfkesi", Duelist Parry zinciri.

### P7 — Direktör, adalet, yoğunluk
`CombatDirector`, `StrikeFairness`, `EncounterDensity`, `RoomManager`.
- Tehdit bütçesi maliyeti karmaşıklıktan (`ThreatComplexity`): tek darbe/mermi düşük, zincir orta, farklı yönden ağır/alan yüksek. Menzilliler ve boss bütçe içinde. Sıfır saldırgan ve sonsuza dek bekleyen düşman yok.
- `StrikeFairness` V3: başarı sonrası kısa yeniden kullanım, yönlü savunma (eşzamanlı darbelerin açısal ayrımı), Gard cevabı, mermiler; V2'nin uzun bekleme telafisi kalkar.
- Roller (baskıcı, kuşatıcı, cezalandırıcı, alan, destek) saf `RoleAssigner`; bekleyenler konum alır.
- Yoğunluk türü (Düello 1 / Teknik 3–5 / Karma 6–10 / Kalabalık 10–18); tüm odaları küçülten kural kalkar; düşman başı XP/altın yoğunluğa göre ölçeklenir (toplam oda ödülü korunur).

### P8 — Boss V3
Boss sınıfları, `BossProfileSO` (yeni alanlar isteğe bağlı, altı asset değişmeden çalışır).
- Açık / savunmaya hazır / taahhütlü durumları; okunabilirliğe bağlı blok-Parry-karşılık; rastgele dokunulmazlık yok.
- Dallanan zincir tablosu (mesafe, son sonuç, momentum); her adım kendi hazırlığı ve tehdit kimliğiyle.
- Çifte kırılma (gard + denge) büyük açıklık olgusu; tekrar kontrol sınırı. İsteğe bağlı faz listesi (can eşiği tek tetik değil). Çağırma oda içi ve kapasiteye uygun.

### P9 — Ekonomi, Ölçü, Nabız, XP, perk uyarlaması
`TempoEconomy`, `Combat/Olcu`, `Progression/Nabiz`, `SkillTree/Runtime`.
- Üç katmanlı Savunma Bütçesi (§3); savunmanın kendi gard baskısından doğan kırılma azaltılmış, rakip başı sınırlı ilerleme.
- Ölçü: V geçici, erken iptalde geri alınır; zorunlu bekleme Es değil (her nota için); düşman Perfect Parry'si ve ağır sendeleme kalıbı bozar.
- Kalp adımı yüklem tablosu: İnsan = kaçınma, Perfect Dash, kazanılan Clash, Perfect Parry, **normal Parry de** (önceki kural korunur; §8.3'teki açık soru için asistan varsayımı); Kanlı Kabul adım üretmez.
- XP: (rakip, hamle) tekrar anahtarı; manuel Riposte; Gard farmı yok.
- Perk denetimi: kod haritasının `economy-perks` listesindeki etkilenen perk'ler Ek A "V3 uyarlaması" sütununa göre düzeltilir (P03, P05 başta). 171 çalışan perk çalışır kalır; D28/P29/H11 pasif.

### P10 — Saldırı Baskısı: Yük + Okuma (kullanıcı düzeltmesi, 2026-11-30)
`Enemy/Brain/AttackPressure.cs`, `CombatCoreRules` (EnemyDefenseRules, EnemyDefenseProfile), `EnemyBrain`, `BossCombat`/`EnemyBoss`, P4/P8 testleri.

**Kullanıcı kararı:** düşmanın aktif savunması yalnız oyuncunun saldırı ritmine bağlı olamaz; düzensiz saldırı spamı savunmayı etkisizleştirememeli.

**P4'teki kusur (kodda doğrulandı):** okunabilirlik yalnız düzenlilik, tekrar, yön ve isabet serisinden doğuyor ve gözlem sayısına bağlı güvenle çarpılıyor; tempo değişimi, kalıp bozumu, ağır darbe, Vurgu, Dash+saldırı ve yön değişimi gözlem tamponunu sıfırlıyor ya da 1'e indiriyor. Aralıklarını rastgele oynatan ya da hafif/ağır karıştıran oyuncuda güven hiç 0'ın üstüne çıkmıyor: düşman hiç savunmuyor.

**Yeni model, iki bağımsız kanal (bu karar §2 madde 1'in yerine geçer):**
- **Yük (0..1): "ne kadar dövülüyorum".** Bu düşmana yönelen her taahhüt edilmiş oyuncu saldırısı yükü artırır (hafif/normal +0,22, ağır ya da Vurgu +0,30, Dash+saldırı +0,26). Ritimden, hamleden ve yönden bağımsızdır: hiçbir `RhythmBreak` türü yükü sıfırlamaz. Son saldırıdan 0,6 sn sonra 0,35/sn söner (inceleme: 0,18 kısa beklemeyi ödüllendirmiyordu). Yenilik indirimi (inceleme, tasarım §3.3): hamle şekli yüke yazan son 3 saldırıda yoksa artış ×0,75, geliş yönü öncekinden 40°'den fazla saptıysa ×0,75; zamanlama yükü azaltmaz ve taban sıfırdan büyüktür (düzensiz spam yine her eşiğe ulaşır). Düşman savunamıyorken (kırık, sendeleme, kendi hamlesi/toparlanması, boss açık/senaryolu arası) gelen saldırı yük ve nefes sayacına yazmaz. Yükü düşürenler oyuncunun gerçekten baskıyı kesmesidir: beklemek (sönme), bu düşmanın savunması (−0,35: her vuruşu karşılamasın, savunduktan sonra oyuncuya bir iki vuruşluk nefes kalsın), gardının ya da dengesinin kırılması ve sendelemesi (0'a iner; açıklık gerçektir; nefes sayacı da başlar), oyuncunun bu düşmanın saldırısını başarıyla savunması (yarıya iner; okuma kanalı eskisi gibi sıfırlanır). Normal Parry geri tepmesi bu ikinci gruptadır; yalnız Perfect kesmesi, gard/denge kırılması, ezici Clash kesmesi ve çifte kırılma 0'a indirir. Iska da yük sayılır (taahhüt görünür), ama düşmanın ön yayı dışından gelen saldırı yük ve okuma yazmaz (arkadan vurmak hâlâ cevaptır).
- **Okuma (0..1): "ne yapacağını biliyorum".** Mevcut ritim okuması aynen kalır. Artık savunmanın *olup olmayacağını* değil *kalitesini* belirler.
- **Seçim:** baskı = max(okuma, yük). Blok, sıyrılma ve zırhlı karşılık `baskı ≥ eşik` ile açılır (eşikler aynı). Parry `okuma ≥ parryThreshold` **ya da** `yük ≥ parryLoadThreshold` ile açılır (yeni profil alanı; Parry kimlikli arketiplerde var: Duelist 0,85, elit Duelist 0,75, teknik/disiplinli boss kimlikleri 0,85, vahşi boss kimliği 0,90; diğerlerinde 2 = yok). Vahşi kimlik inceleme sonrası eklendi: blok/sıyrılma/zırhlı karşılığı olmadığı için yük Parry'si olmadan düzensiz spam onu savunmasız bırakırdı. Perfect Parry yalnız okumayla açılır (`okuma ≥ perfectThreshold`): tahmin edilemeyen oyuncu en ağır cezayı yemez, ama bedava da vuramaz.
- Gösterilmeden kullanılmaz kuralı, ön yay şartı, yalnız Gözlem/Konumlanma'da savunma, boss'un GuardReady şartı ve duruş kuralları aynen geçerli; yük de yalnız gözlenebilir veriden (taahhüt edilmiş saldırı) doğar, girdi/tampon/bekleme okunmaz.
- `BrainContext.attackPressure` (AntiAggression puanı) baskıyı (max) kullanır. Duelist pasif gardı (inceleme): okuma `guardUpThreshold` ya da yük `guardUpLoadThreshold` (0,50 / elit 0,45); kalkışı görünürdür ('GARD'), kaldıran saldırı gardlanmaz, düşman savununca/kırılınca/saldırıya geçince iner.
- Kalabalık oda (inceleme): saldırı olan tepkisel hamle direktör/adalet kirasını alamazsa aynı türün saldırı olmayan yedeği denenir (Berserker zırhlı duruşu `armored_brace`).
- Yük karşılaşma sıfırlamasında, düşman ölümünde ve `AttackPressure.Reset`'te sıfırlanır.

**Beklenen oynanış:** düzenli spam → okunur → Parry/Perfect Parry yer (eskisi gibi). Düzensiz spam → yük dolar → blok/sıyrılma/zırhlı karşılık gelir, Duelist yüksek yükte Parry atar; Perfect Parry gelmez. Savunmayı açmanın yolları: ağır darbe ve Vurgu ile gardı kırmak, yan/arka açı, kısa bekleme, başka hedefe dönmek, düşmanın saldırısını cezalandırmak.

**Risk (asistan):** düşmanlar "hasar süngeri gibi siniyor" hissi verebilir; +0,22 / −0,35 / 0,18/sn sayıları ve Melee'nin 0,80 eşiği (aralıksız dördüncü vuruştan sonra blok) tahmindir. Yük sönmesi çok yavaşsa vur-kaç oyunu cezalanır, çok hızlıysa spam yine geçer.

**Testler:** saf sınıfta: rastgele aralıklı, hafif/ağır karışık, yön değiştiren spam her arketipte savunmayı tetikler; aynı spam Perfect Parry tetiklemez; bekleme yükü söndürür; savunma sonrası nefes penceresi; kırılma yükü sıfırlar; düzenli spam eskisi gibi Parry/Perfect verir; ön yay dışı saldırı yük yazmaz. P4/P8'in "ritmi bozan oyuncu okunmaz" diyen testleri yeni kurala göre yeniden yazılır (okuma düşer, yük kalır).

## 5. Doğrulama sınırı

Derleme ve saf mantık testleri kuralların tutarlılığını gösterir, oynanışı göstermez (§13.3). Bu dalga bittiğinde hiçbir şey oynanmamış olacak; kabul, kullanıcının Play Mode'da §13.3 tablosunu sınamasıdır. Oynanış test listesi dalga sonunda `combat-v3-dalgasi.md` içine yazılır.
