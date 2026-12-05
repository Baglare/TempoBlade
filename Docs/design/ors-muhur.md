# Hat 3A: Örs Parçası ve Mühürlü elit

Tasarım: `yazi-masasi-2.md` §3.1 (Örs Parçası) ve §3.2 A (Mühürlü elit), kullanıcı onayı 2026-12-05. Bu belge üretilen hâli, kodun yerini, testleri ve açık kararları anlatır.

## 1. Örs Parçası (mini boss, Ortak A sonu)

Yer tutucu "Kırık Kalıp" kalktı. Veri kalıcı yerinde, GUID'ler korunarak taşındı:
- `ScriptableObjects/Enemies/MiniBoss/Enemy_OrsParcasi.asset`: sınıf MiniBoss, can 700, hasar 17.
- `ScriptableObjects/Bosses/Boss_OrsParcasi.asset`: iki fazda Örs zinciri (ağırlık 20, menzil 0–3), yer vuruşu ve atılma. Faz 2 %50'de, bekleme ×0,85.

### Kural (saf çekirdek: `Enemy/Ors/AnvilTally.cs`)
- **Sayaç:** Örs'e inen her saldırı sayılır; çok vuruşlu saldırının yalnız ilk vuruşu. En çok 6 isabet sayılır, faz 2'de plan 7'ye çıkar.
- **Kapanış:** Kombo biterse (kombo sayacı sıfırlanınca) ya da 1 sn vuruş gelmezse sayaç kapanır ve darbe planı olur.
- **Plan:** Her darbenin uyarısı, oyuncunun o vuruşu öncekinden ne kadar sonra yaptığına göre kurulur.
  - İlk darbe: hafifse 0,55 sn, ağırsa 0,9 sn.
  - Sonrakiler: iki isabet arası süre − 0,24 sn (adım kuyruğu). Böylece darbeler oyuncunun ritmiyle gelir.
  - Ağır isabet en az 0,75 sn uyarılı, yavaş ve ağır bir darbe olur (hasar ×1,5).
  - Uyarı en çok 1,2 sn sürer. `CombatRules` adil uyarı tabanının altına hiç inmez.
- **Sendeleme:** Zincirdeki bütün Parry'lenebilir darbeler Kusursuz Parry'lenirse ve kızıl darbe inmezse Örs 1,6 sn sendeler. Sonraki kombonun ilk iki isabeti sayılmaz.
- **Faz 2:** Plana sonda bir kızıl darbe eklenir. Parry'lenemez, 0,6 sn uyarılı, hasar ×1,3. Kaçmak gerekir.
- **Yoldaş (3C için hazır):** `EnemyBoss.AnvilNoteHit(kaynak, ağır)` ile bildirilen isabet de sayılır. Planın hedefi son vuranın varlık kimliğidir (`AnvilTarget`).
  - Şimdilik bu yalnız veri: darbeler oyuncuya yönelir. Yoldaşa yöneltmeyi 3C bağlar.

### Bağlama
- `Enemy/Ors/EnemyBoss.Anvil.cs` (partial) boss hamle sistemine bağlanır: `AnvilVolley` hamle türü, `anvil` baş duruşu, `anvil_next`, `anvil_heavy` ve `anvil_crimson` adımları.
  - Darbeler `ForcedNextMove` sırasıyla planın uyarısını alır. Sonuç tehdit defterinden (`stepThreat`) okunur.
- Örs aktif savunma yapmaz (vurulmayı sayar): `ActiveDefenseLocked`.
- **Okunurluk (`AnvilHeart`):**
  - Gövdedeki kalp, sayaç dolarken oyuncunun vuruş ritmini döngüde çalar (`AnvilTally.BeatPattern`). Oyuncu geri gelecek zinciri önceden duyar ve görür.
  - Üstte sayaç kadar ışık yanar. Faz 2'de yedinci ışık kızıldır.
  - Sendelemede kalp griye döner.
  - Çalışma anında kurulan URP Unlit ilkellerle çizilir.
- Ölçüm olayları olay anında yayınlanır: `OnAnvilHit`, `OnAnvilPlanned`, `OnAnvilBlow`, `OnAnvilVolleyEnd`.

### Gövde (Asset Studio, `enemy_anvil`)
- Üst gövde dikilmiş bir örstür: geniş üst yüz omuzların üzerinde, bir yanda ileri uzanan boynuz, öbür yanda kare topuk. Bel daralır, kalçada örs ayağına genişler.
- Üst yüzde çekiç çatlakları Fay ışığıyla yanar; izometrik kameradan yukarıdan görünürler.
- Baş, gövdeye gömülü kare bir çekiç kafasıdır ve tek yatay yarıkla bakar.
- Sağ elinde kısa saplı demirci balyozu var: ona inen çekiç. Ön kollar kalın çekiç başı eldivenler.
- Tarif: `Tools/AssetStudio/specs/characters/enemy_anvil.json`. Fabrikaya `sledge` silah türü eklendi (`char_head.py`).
- Tam üretim ikinci denemede denetimden geçti: 9,6 bin üçgen, 0 hata, 0 uyarı. İlk deneme yalnız "düşmanda silah nesnesi yok" denetimine takıldı; bu yüzden balyoz eklendi.
- Önizleme: `D:/TempoBladeStudio/work/character/enemy_anvil/taslak.png`.
- Gövde `CharacterVisualCatalog`'a `OrsParcasi` türüyle girer. Animasyon, `Enemy_Boss` prefab'ının canlı iskeletinden aktarılır.
- Bu işten önce Örs, `Enemy_Boss` setini değil, varsayılan seti (`EnemySet_Default`) kullanıyordu. Kütüphanede `Enemy_OrsParcasi` bağı yoktu. Önceki sürümdeki "Boss setiyle oynar" yazısı yanlıştı.

### Klipler (Asset Studio V2, 2026-12-05)
Örs'ün kendi seti `AstralEnemySet_OrsParcasi`'dır. Yedeği Boss setidir (`setFallback: "Boss"`). Bekleme, yürüyüş, koşu ve darbe tepkisi Boss'un V2 kliplerinden gelir; aşağıdaki üç klip Örs'ündür.
- **Çekiç kalkışı** (`Enemy_OrsParcasi_Overhead`, Overhead, 0,75 / 0,14 / 0,45 sn). Kalkış iki aşamalıdır:
  - Önce balyoz kulak hizasına kalkar (hazırlığın %30'u).
  - Sonra kol tam uzar, gövde geriye kemerlenir ve sol eldiven oyuncuyu gösterir. Balyoz tepede asılı bekler.
  - Hangi darbe nereden başlar:
    - `anvil_heavy` ve `anvil_crimson` klibi baştan oynar.
    - `anvil_next` aynı klibin omuz aşamasından başlar (`variants`, `fromWindup: 0.3`). Kısa kalkış, hafif darbe demektir.
  - Sürücü, kalan hazırlığı her darbenin planlı uyarı süresine sığdırır.
- **Sendeleme** (`Enemy_OrsParcasi_Stagger`, 1,6 sn = `AnvilStaggerSeconds`). Vurulmuş örs gibi çınlar:
  - Önce geriye sarsılır, gövde sönen kısa titremelerle sallanır.
  - Sonra dize çöker. Üst yüz ve Fay çatlakları kameraya döner: açık olduğu buradan okunur.
  - Balyoz yere sarkar, sol eldiven dize dayanır, son çeyrekte kalkar.
- **Faz geçişi** (`Enemy_OrsParcasi_PhaseShift`, 2 sn, yeni `StanceKind.PhaseShift`). Kızıl darbeyi önceden çalar:
  - Yere iki hızlı vuruş (tak, tak), tam kalkış ve askıda bekleyiş.
  - Ardından geç gelen üçüncü, ağır vuruş: kızıl darbenin uyumsuz kapanışı.
  - Sonra balyozun üstüne eğilip titrer ve doğrulur.
  - `EnemyBoss.OnPhaseBegan` olayıyla oynar. Sürücü klibin hızını senaryolu aranın süresine eşitler.
- Tarifler: `Tools/AssetStudio/specs/moves/enemies/Enemy_OrsParcasi_Overhead.json` ve `specs/stances/enemies/Enemy_OrsParcasi_{Stagger,PhaseShift}.json`. Üçü de fabrika kabulünden geçti.
- Önizleme: `Docs/AssetStudio/onizleme/hamleler/Enemy_OrsParcasi_*/` (depoya girmez).
- Altyapı eklentileri:
  - `CombatAnimationSetSO.fallback`: set zinciri, en çok 4 adım.
  - `AttackAnimationEntry.startNormalized`.
  - Saldırı kimliğindeki `#n` eki eşleşmede yok sayılır.
  - Köprü klibi, köprüyü kuran karakterin gövdesiyle çözülür (`anim_v2.py`).
  - Alanların anlamı: `Docs/AssetStudio/ANIMASYON_FABRIKASI.md`, "Tarif alanları".

## 2. Mühürlü elit (§3.2 A)

En son alınan Mühürdar armağanının sahibi (`SealBoonRun.LastKeeper`) elite mühür olarak takılır ve etkisini oyuncuya karşı kullanır. Saf kurallar `Enemy/EliteSealRules.cs` içinde; ayarlar `Resources/EliteSealConfig.asset` (`EliteSealConfigSO`) dosyasında.

| Mühürdar | Mühür | Kod |
|---|---|---|
| Çatlak Saat | Hazırlık 0,2 sn kısalır; adil uyarı tabanının altına inmez. | `EnemyBrain.FairWindupFor` → `EliteSeal.WindupFor` |
| Kızıl Örs | Gard baskısı ×1,4 ve sarsıntı ×1,4 (ek sarsıntı darbesi). | `PlayerActionDriver` maliyet çarpanı; olgu dinleyicisi |
| Yankı Korosu | Her üçüncü saldırı 0,5 sn sonra bir yankıyla tekrar eder (hasar ×0,75). | `StrikeEcho` |
| Dipsiz Kuyu | Elit hazırlanırken oyuncuyu kendine çeker: 0,9 m/sn, 1,1–7 m arasında, çarpışmaya bakarak. | `EliteSeal.FixedUpdate` |

- **Oranlar:**
  - Elit odası: 0,5 (odadaki ilk elit her zaman mühürlü).
  - Savaş odasındaki elit: 0,25.
  - Mini boss ve boss: 0.
  - Armağan yoksa mühür yok.
- **Görünüş:** elitin üstünde Mühürdar'ın işareti (`MuhurIsareti` sprite'ı) durur.
- **TempoPedia:** "Mühürlü elit" sayfası (`dusman.muhurlu`). Mühür görülünce açılır; görülen dört mühür ve öldürme sayısı satırlarıyla.
- **Yankı yardımcısı `StrikeEcho`:** başka hatlar da kullanabilsin diye ortak yazıldı.
  - `StrikeEcho.Schedule(sahip, EchoStrike, gecikme)` bir saldırıyı gecikmeli tekrarlar.
  - Saf zamanlama `StrikeEchoCadence` içinde (her n'inci, adil gecikme, sektör).
  - Sahnedeki iz `StrikeEchoMarker` ile görünür.
  - Olaylar: `OnEchoScheduled`, `OnEchoResolved`.

## 3. Eski mini boss sistemi kaldırıldı

`kosu-yapisi.md` açık karar 3 kapandı. `MiniBossRoomController`, `MiniBossPhaseController`, `MiniBossRewardResolver` ve `MiniBossEncounterSO` hiçbir veride kullanılmıyordu: GUID'leri hiçbir prefab, sahne ya da varlıkta yoktu ve `MiniBossEncounterSO` varlığı hiç yoktu. Bunlar ve bağlantıları silindi:
- RoomManager'daki hata ayıklama alanları, denetçi, tamamlama işleyicileri.
- `RoomSO.miniBossEncounter`.
- RunManager'daki temizlenen karşılaşma kayıtları.
- `EnemyBase.SetEncounterCombatModifiers` ve hep 1 kalan dört karşılaşma çarpanı.
- `AstralSliceBuilder`'daki atama.

Mini boss odası dalgalarla oynanır (2A'daki gibi). Oda varlıklarında kalan `miniBossEncounter: {fileID: 0}` satırları zararsızdır; Unity yeniden kaydedince düşer. Başka hatlarla çakışmasın diye elle temizlenmedi.

## 4. Test

Bütün Unity koşuları izole kopyada, kilitle ve sırayla yapıldı; ürün adı `TempoBlade_AstralTest`.

**Sonuçlar (son hâl, 2026-12-05):** derleme 0 hata. OmurgaHarness 949/949 (Örs ve Mühür testleri `Tools/OmurgaHarness/OrsMuhurTests.cs`). OverhaulHarness 5356/5356. İzole Unity: `orsmuhur` 43/43 art arda iki koşuda (`h3a-orsmuhur-7`, `-8`); `oyun` 71/71 ve `odalar` 219/219 (`h3a-oyun-2`, `h3a-odalar-2`). Örnek ölçüm (`h3a-orsmuhur-7`): darbe aralıkları plandan en çok 0,005 sn sapar; kalp ışıkları 151/151 karede sayacı gösterir; iki darbe Kusursuz Parry'lenir ve Örs sendeler, sonraki iki isabet sayılmaz; faz 2 planı `H0,55 · H0,36 · K0,60` (son darbe kızıl).

**Klip işinden sonra (2026-12-05):**
- Derleme 0 hata. OmurgaHarness 1457/1457, OverhaulHarness 5356/5356.
- İzole Unity, katalog yeniden kurularak:
  - `orsmuhur` 52/52, art arda iki koşuda (`orsklip-orsmuhur`, `orsklip2-orsmuhur`).
  - `bosslar` 132/132.
- Ölçümler (`orsklip2`):
  - Hafif darbelerin 9/9'unda çekiç klibi 0,17'den başlar. Ağır ve kızıl darbelerin 4/4'ü baştan başlar.
  - Sendelemenin iki ölçüm anında da `Enemy_OrsParcasi_Stagger` oynar.
  - Faz arasının 310/341 karesinde (%91) faz geçişi klibi oynar. Geri kalanı giriş geçişi ve klibin %92'de bırakılmasıdır.

**`orsmuhur` neyi ölçer** (`AstralGameplayPlaytest.OrsMuhur.cs`, `-tbOrsMuhur`). Koşu Hub'dan başlar; ilk oda temizlenir.
- **Örs (Room_MiniBoss):**
  - Ritim: oyuncu 0/0,55/1,1 sn'de vurur.
    - Kayıttan kurulan plan saf kurala birebir uyar; hedef oyuncudur.
    - Darbe sayısı, uyarılar ve darbe aralıkları plana uyar (≤0,16 sn). Hafif adımda aralık, isabet aralığının kendisidir.
    - Kalp ışıkları karelerin en az %90'ında sayacı gösterir.
  - Perfect Parry: bütün darbeler Kusursuz Parry'lenince Örs sendeler; sonraki iki isabet sayılmaz.
  - Ağır tek isabet tek yavaş ağır darbe verir. Yoldaş isabeti planın hedefini değiştirir.
  - Faz 2: plan +1 kızıl darbe, son sırada ve Parry'lenemez.
  - Klipler:
    - Set denetimi: Örs'ün kendi seti var, yedeği Boss seti; bekleme V2'den geliyor.
    - Uyarı anında `anvil_next` çekiç klibini %10'un ötesinden başlatır; ağır ve kızıl darbe baştan başlatır.
    - Sendelemenin başında ve 0,55 sn sonra sendeleme klibi oynar.
    - Faz arasının en az %75'inde faz geçişi klibi oynar.
    - Ekran görüntüleri: `h3a_ors_klip_agirKalkis`, `h3a_ors_sendeledi`, `h3a_ors_klip_fazGecisi`.
- **Mühür (Melee elitler):**
  - Armağan yokken mühür yok. Armağan verilince doğru Mühürdar mühürlenir; son armağan değişince mühür de değişir.
  - TempoPedia bayrağı.
  - Saat: hazırlık kısalır, taban üstünde kalır.
  - Örs: gard baskısı 1,4 / 1; sarsıntı yalnız mühürlüden gelir.
  - Koro: yankı sayısı saldırı/3, gecikme ≥0,5 sn, yankılar çözülür.
  - Kuyu: yalnız hazırlıkta çeker.
- Ekran görüntüleri: `D:/TempoBladeStudio/work/hat3a/h3a_*.png`.

## 5. Denenmeyen ve bilinen sınırlar
- **Yankı yönetmen bütçesinin dışındadır.** Koro mührünün yankısı `CombatDirector` saldırı sırasına girmez; kalabalıkta ek baskı yaratabilir.
- **Saat mührü "hiçbir şey uyarıyı kısaltmaz" ilkesine yaslanır.** Kısaltma adil uyarı tabanında durur ama kuralın ruhuna dokunur.
- **Sarsıntı ×1,4 ek bir sarsıntı darbesi olarak yapıldı** (sarsıntı sistemi çarpan almıyor).
- **Sendeleme uzun sersemleme boşluğuna takılabilir.** Boss sersemleme kuralları (3 sn) sendelemeyi geri çevirebilir.
- **Zincirin her adımı yönetmenden ayrı ayrı yer ister.** Baş hamlesi bir duruştur; kalabalık bir odada adımlar arası bekleme uzayabilir.
- **Gerçek Gard yolu oyunda denenmedi.** Örs mührünün gard baskısı yalnız maliyet çarpanıyla ölçüldü.
- **Kuyu çekişinin Dash muafiyeti denenmedi.**
- **Yoldaş hedeflemesi yalnız veri.** Darbeler hâlâ oyuncuya gider; 3C bağlar.
- **Örs klipleri: bilinen sınırlar ve riskler.**
  - **Çekiç darbesi gövdeyi fazla öne eğer.** Eğiklik büyük ölçüde donör klipten (Slash1) gelir. İkinci denemede azaldı ama hâlâ belirgin. Üçüncü deneme kullanılmadı.
  - **Tepedeki bekleyişte el balyozu 12–14 cm ıskalar.** Ölçüm Blender'da yapıldı.
  - **Kızıl darbe, ağır darbeyle aynı kalkışı kullanır.** Farkı kırmızı uyarı ve kalp sesi taşır. Ayrı bir kızıl duruş yok.
  - **Sendeleme klibi Örs'ün her sersemlemesinde oynar.** Yalnız kusursuz zincir sonunda değil; sürücü sersemlemeyi ayırt etmez.
  - **Baş duruşun (`anvil`) kendi klibi yok.** Bu duruşta Boss beklemesi oynar.
  - **Çınlama titremesi küçüktür.** İzometrik kameradan seçilmeyebilir.
  - **Faz geçişindeki üç vuruş sesle eşlenmedi.** Klibin ritmi `AnvilHeartSound`'a bağlı değildir.
  - **Klipler elle oynanarak izlenmedi.** Test yalnız hangi klibin hangi durumda oynadığını ölçer.
- **Okunurluk elle oynanarak denenmedi.** Kalp ritmi ölçüldü; oyuncunun gerçekten "kendi ritmini duyup duymadığı" bilinmiyor. Tasarımın ilk riski bu: saldırgan oyuncuyu cezalandırıyor gibi gelebilir.
- **Performans ölçülmedi; build alınmadı.**

## 6. Kararlar (kullanıcı, 2026-12-05)
1. **Oranlar kalır:** elit odası 0,5 (ilk elit hep), savaş odası 0,25. Oynanışta yine denetlenir (3E).
2. **Ritim sesle de verilir:** `AnvilHeartSound`. Kalp döngüsündeki her atış duyulur: alçak bir gümleme ve üstünde ince bir örs çınlaması. Her biriken isabet atışı bir yarım ton yükseltir; dolu sayaç kulağa ısınmış gelir. Faz 2'de kızıl darbe bekliyorsa döngü son atıştan 0,3 sn sonra uyumsuz, boğuk bir vuruşla kapanır. Zincir ve sendeleme sırasında kalp susar. Ses kodla üretilir. *Risk:* sürekli çalan kalp, uzun dövüşte kulağı yorabilir; oyunda dinlenmedi.
3. **Örs klipleri ayrı iş:** çekiç kalkışı, sendeleme ve faz geçişi klipleri üretildi ve oyuna bağlandı (2026-12-05, §1 Klipler).
4. **Kızıl darbe hasarı ×1,3 kalır.** Oynanışta yine denetlenir (3E).
