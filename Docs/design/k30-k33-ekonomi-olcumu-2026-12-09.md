# K30/K33 ekonomi ölçümü (2026-12-09)

> **Bu bir SİMÜLASYON ölçümüdür; insan oynanışı ölçülmedi.** Oyunun gerçek saf kural dosyaları Unity'siz derlenip sabit tohumlarla koşturuldu. Oyuncunun ne kadar iyi savunduğu, öldüğü, hangi kapıyı seçtiği gibi davranışlar **varsayımdır** (bölüm 3). Oran değiştirme önerisi yoktur; yalnız gözlem ve kullanıcıya sorular vardır. Oyun kodu, oranlar ve varlıklar değiştirilmedi.

Komut: `bash Tools/EkonomiOlcum/run.sh --tohum 200 --kosu 25` (varsayılan değerler 200 ve 30; bu raporun sayıları 25 koşuluk çalıştırmadan gelir).
Ham çıktı: `Docs/design/olcum-verileri/k30-k33/`. Konsol çıktısı `calistirma-ciktisi.txt`, özet `sonuc-ozet.json`. Bu raporda geçen her sayı o klasördeki CSV dosyalarından alındı.

| Dosya | İçerik |
|---|---|
| `ekonomi-veri.json` | `veri_cevir.py` çıktısı: düşman, oda, bölüm, silah, eşya, dükkân, ganimet tablosu ve veri anomalileri (salt okunur YAML çevirisi) |
| `oda-plani.csv` | Asset'teki planlı düşman sayısı, öldürme altını, kapı altını ve kapı sayısı (tohumsuz bilgi) |
| `oda-egrisi-kosu1.csv` | Kampanyanın 1. koşusu, oda oda kümülatif değerler: n, p10, p50, p90, ortalama |
| `kosu-egrisi.csv` | 1–25. koşular: koşu başı ve kalıcı değerler |
| `erisim-egrisi.csv` | Eşik erişimi: kaçıncı koşu, kaçıncı oda, kaç dakika |
| `kaynak-sayimlari.csv` | Toplam eşya, olgu, kapı ve demirci duruş sebepleri ile denetim sayaçları |
| `tekrarlanabilirlik.csv` | İki geçişin SHA-256 özetleri ve farklı tohum kümesinin denetimi |

---

## 1. Ekonomi kaynakları envanteri

### 1.1 Altın

| Kaynak | Kural | Dosya:satır | Veri |
|---|---|---|---|
| Düşman öldürme | `EnemyBase.Die` → `EconomyManager.AddRunGold(GoldOnDeath)`; yoğunluk katmanı dağıttığı altını `goldOverride` ile verir | `Enemy/EnemyBase.cs:82-99, 107, ~585-589` | `EnemySO.goldDrop` (`oda-plani.csv`, planlı öldürme altını sütunu) |
| Oda altınının korunması | Küçültülen dalgada odanın toplam altını kalan düşmanlara dağıtılır (`preserveRoomGold`, varsayılanı true; asset bu alanı yazmıyor) | `Core/EncounterDensityLayer.cs:110-171, 187-253`; `ScriptableObjects_Data/CombatRulesSO.cs:67`; `EncounterDensity.WaveGoldTargets/ResolveWaveGold/DistributeGold` | — |
| Altın kapısı | Seçilen kapının ödülü bir SONRAKİ oda temizlenince verilir: o odanın `goldReward` değeri, 0 ise `defaultGoldAmount` | `ScriptableObjects_Data/Rewards/GoldRewardSO.cs:10-25`; `Managers/RunManager.cs:259-278`; `Core/RoomManager.cs:394` | `RoomSO.goldReward` 50–500; `GoldReward.asset:19` `defaultGoldAmount: 0` |
| Kapı teklifi | Kapı 0 her zaman Mühür. Diğer kapılarda r<0,5 Mühür, <0,62 Derinleştir, <0,76 Altın, <0,9 Nefes, aksi Ön-Tempo; Mühür dışındakiler tekrar etmez | `Progression/SealBoons/SealBoonRun.cs:202-237, 241-248` | Kapı sayısı prefab `RoomLayout.rewardDoors`: savaş ve elit odalarında 3, boss odalarında 0 |
| Koşu sonu | Koşu altını ölümde de kalıcı cüzdana tamamen yatırılır | `Managers/EconomyManager.cs` (`EndRun`) | — |

### 1.2 Malzeme ve ganimet

| Kaynak | Kural | Dosya:satır |
|---|---|---|
| Ganimet tablosu seçimi | Düşmanın SO tablosu varsa o kullanılır (`LootTableAdapter.FromSO`), yoksa `LootDefaults.BuildFor(data, isElite)`. Düşmanın dokunulmuş olması ve `countsForProgression` gerekir. Yüksek Tempo = kademe ≥ T2 | `Progression/Loot/LootBehaviourTracker.cs:368-400` |
| Varsayılan tablolar | Normal 0,08 / 1 atış; Elit 0,40 + sahip değilse Örs Parçası; MiniBoss 0,75 / 2 atış + Örs; Boss 1,0 / 3 atış; BigBoss için Şeytan Boynuzu, ParentBoss için Ebeveyn Mührü garantili | `Progression/Loot/LootDefaults.cs:40-62` |
| Havuz eğilimi | Ham Demir; 8 tür malzemesi, her biri kendi silah türünde ×4; Tavlama Parry ve Clash'te ×2; Uyanış Özü Vurgu ve Bitirici'de ×3; plaklar yüksek Tempo'da ×2 | `Progression/Loot/LootDefaults.cs:23-27, 135` |
| Tür malzemesi eşlemesi | Kılıç Kıvılcım Çeliği … Çift Kılıç İkiz Öz; `DemonHand` ve `Unknown` için Ham Demir | `Progression/Inventory/ItemIds.cs:36-50` |
| SO tabloları | Yalnız bosslarda var (18 tablo). Boss ve BossEcho Büyük Şeytan Boynuzu, DemonKing ve Heroine Ebeveyn Mührü garanti eder; Shadow* garantisiz | `ekonomi-veri.json` → `lootTables` |

### 1.3 XP ve perk

| Kaynak | Kural | Dosya:satır |
|---|---|---|
| XP kaynakları | Dodge, LMD → Dash; Parry, PP, Clash → Parry; Pattern → Cadence; TierUp, PeakHeld, GuardBroken, Kill (kademe ≥2), Execution → Overdrive; LMD → İnsan; Execution, BloodAccept → İblis | `Progression/SkillTree/SkillXpLedger.cs:~100-147` |
| Kill XP | **Yalnız Overdrive'a gider ve yalnız kademe ≥ T2'de** (`new SkillXpSource(Kill, O, 10, 2)`) | `Progression/SkillTree/SkillXpLedger.cs:135` |
| Dolaylı öldürme | `IndirectKill`, XP için `Kill` sayılır | `Combat/Core/KillCredit.cs:110-113` |
| Yoğunluk XP ölçeği | Küçültülen dalgada öldürme XP'si `DensityRewardScale` (en çok 3) ile çarpılır | `Enemy/EnemyBase.cs:87-95`; `EncounterDensity.KillRewardScale` |
| Seviye eğrisi | n. seviye = 60+30n+5n², 25 seviye. Seviye 1 = 95 XP, ağaç başına toplam 38 875 | `Progression/SkillTree/SkillXpCurve.cs:5-28, 12` |
| İlk perk | Temel perk 1 puan. `CanUnlock` için `canEdit` gerekir: perk yalnız Hub'da açılır | `Progression/SkillTree/SkillTreeRules.cs:~200-222` |

### 1.4 Savunma Tempo'su (DefenseBudget)

| Kural | Değer | Dosya:satır |
|---|---|---|
| Havuz | 30 + 4 × canlı düşman, boss varsa +30 | `Combat/Core/CombatCoreRules.cs:379-381`; `Combat/Core/TempoEconomy.cs:124-129` |
| Tekrar çarpanı | 1 / 0,6 / 0,3 / 0,1; her 4 sn'de bir basamak geri | `CombatCoreRules.cs:375-377`; `TempoEconomy.cs:223-249` |
| Kazanımlar | Parry 6, PP 12, Dodge 5, LMD 9, Clash 10 | `CombatCoreRules.cs:417-421` |
| Yenileme ve alacak | İlerleme başına 24, olay başına en çok 10; öldürme ilerlemesi 0,3; alacak oranı 0,5, tavanı 12 | `CombatCoreRules.cs:397-412`; `TempoEconomy.cs:262-350` |

Bu sınıfın değerlerini ezen bir asset bulunamadı (`defensePoolBaseV3` ve `gain*` alanları hiçbir `.asset` dosyasında yok); kod varsayılanları geçerli.

### 1.5 Silah yükseltme, uyanış ve yemin

| Kural | Değer | Dosya:satır |
|---|---|---|
| Seviye maliyeti | Altın (`WeaponSO.GetUpgradeCost`) + Ham Demir (1 + hedef/3) + hedef ≥ 4 ise tür malzemesi max(1, hedef/4) | `Progression/WeaponUpgradeRules.cs:97, 138`; `ScriptableObjects_Data/WeaponSO.cs:132-174` |
| Seviye şansı | `WeaponSO.GetSuccessRate`; dizi bitince son değer − 0,02, en az 0,01 | `WeaponSO.cs:132-174` |
| Tavlama Taşı | Taş başına +%10 şans | `WeaponUpgradeRules.cs:91, 174-183` |
| Başarısızlık | Hedef ≥ 9 ise seviye düşer, nadirlik tabanının altına inmez | `WeaponUpgradeRules.cs:94, 195-236` |
| Nadirlik | Tavan 2/5/8/11/15, taban 0/2/5/8/11 | `Progression/WeaponRarity.cs` |
| Uyanış | Tür malzemesi {3,6,10,15}, Uyanış Özü {0,1,2,4}, altın {150,400,900,2000}, şans {0,9; 0,75; 0,6; 0,45}. Örs Parçası gerekir, harcanmaz | `WeaponUpgradeRules.cs:103-106, 123-158, 238` |
| Yemin | Efsanevi + kitte yemin seçeneği. İlk seçim ücretsiz, değiştirmek 400 altın | `Progression/WeaponProgressionService.cs:264-308`; `WeaponUpgradeRules.cs:100` |
| Silah dizileri | Bütün silahlarda maliyet 50, 75, 100, 150, 200, 300, 500, 750, 1000, 1000, 1500…3500; şans 1; 0,95; 0,85; 0,7; 0,55; 0,4; 0,25; 0,15; 0,05; 0,05; 0,03×5. **İstisna: Dikilitaş** (bölüm 6.1) | `ekonomi-veri.json` → `weapons` |

### 1.6 Dükkân

| Kural | Dosya:satır |
|---|---|
| Taban: Ham Demir (sınırsız, 40). Günlük havuzdan 3 yuva: 8 tür malzemesi (ağırlık 10, adet 1–3), Tavlama (6; 1–2), Uyanış Özü (1; 1), 7 plak (1,5). Özel: 3 günde bir Uyanış Özü ×2 (gün kaydırması 2) | `Progression/Shop/ShopStockDefaults.cs:6-28`; asset verisi `ekonomi-veri.json` → `shop` |
| Stok çözümü, fiyat ve satın alma kaydı (saf, tohumlu) | `Progression/Shop/ShopStockResolver.cs:41, 160-232` |
| En az 1 oda temizlenince stok günü ilerler | `Managers/Save/RunEndRules.cs` |

### 1.7 Karşılaşma yoğunluğu, elit ve rota

| Kural | Dosya:satır |
|---|---|
| Yoğunluk türüne göre hedef sayılar kindMin {1,3,6,10}, kindMax {1,5,10,18}; dalga tavanı {2,2,0,0}; kalabalık şansı 0,15 (planlı ≥10); öldürme ölçeği tavanı 3 | `Enemy/Brain/EncounterDensity.cs:46-56` |
| Düello: şans 0,08, en az 2 temizlenmiş oda, yalnız ilk dalga; `duelFallbackEliteProfile` null | `EncounterDensity.cs:86-88, 487-494`; `Core/EncounterDensityLayer.cs:296-354` |
| Oda tohumu: oda adı ⊕ temizlenen oda × 7919 ⊕ koşu tohumu | `EncounterDensity.cs:542-571`; `Managers/RunManager.cs:143-158` |
| Elit dönüşümü: baskı, uyarlamalı can, bütçe, aday tarama, tekrar sönümü. **UnityEngine.Random kullanır**, koşu tohumuna bağlı değildir | `Core/EliteSpawnLayer.cs:210-302, 304-309, 424-435` |
| Rota değişimi: form seçilince kendi taraftaki düşman %75 olasılıkla karşı tarafa döner | `Core/RouteEnemySubstitution.cs`; HeroFormTuning.asset 0,75 |
| Koşu düzeni: ortak 11 oda + rota 6 oda + ebeveyn boss (+ diğer ebeveyn "öldür" seçilirse) + son boss | `Core/RunLayout.cs:23-29`; `Core/RouteFlow.cs:173-257` |
| Süre tahmini: usta oyuncu oda türü başına [0,9–1,2], [1,2–1,6], [1,0–1,5], [1,5–2,5] dk; geçiş 0,15–0,25; Hub 1–2; yeni oyuncu ×2 | `Core/RunLayout.cs:80-108` |

---

## 2. Yöntem

**Derlenen gerçek kaynaklar (kopyalanmadı, yoluyla derlendi; `Tools/EkonomiOlcum/run.sh` SRC listesi):**
- `EncounterDensity`, `ThreatComplexity`, `EncounterRoles`, `AttackDefinition`, `EnemyMoveLibrary`, `BossCombat`, `EnemyBrainCore`, `ArchetypeIdentity`, `AttackPressure`
- `RunLayout`, `LootTableSO` (yalnız tipleri), `ItemIds`, `LootRoller`, `LootDefaults`
- `WeaponRarity`, `WeaponUpgradeRules`
- `ShopStockData`, `ShopPricing`, `ShopStockResolver`
- `CombatFact`, `KillCredit`, `CombatCoreRules`, `TempoEconomy`, `ActionTimeline`, `ThreatLedger`, `PlayerDefense`
- `SkillTreeIds`, `PerkCatalogData`, `PerkCatalog`, `SkillXpCurve`, `SkillTreeState`, `SkillTreeRules`, `SkillXpLedger`

`Stubs.cs` yalnız Unity'ye bağlı vekil tipleri içerir: `EnemySO`, `RoomSO`, `RouteChapterSO`, `RouteFlow.Chapter`, `BossProfileSO` ve enum'lar. Enum sıraları gerçek tanımlarla aynıdır.

**Ayna (Unity'ye bağlı yapıştırıcı; `Program.cs` içinde dosya:satır atfıyla yeniden yazıldı):** `EncounterDensityLayer.BuildRoomPlan/ApplyToWave/TryDuel`, `EliteSpawnLayer.ApplyConversion`, `RouteEnemySubstitution.Apply`, `SealBoonRun.RollOffer`, `GoldRewardSO.GrantReward`, `WeaponSO.GetUpgradeCost/GetSuccessRate`, `RouteFlow` oda sırası ve `EnemyBase.ResolveCombatClass`. Bu aynalarda kural sayısı ve karar mantığı gerçek fonksiyonlardan gelir. Akış ise elle aktarıldı; burada aktarım hatası olabilir.

**Rastgelelik:** Yoğunluk, kalabalık ve düello oyunun kendi tohumlu fonksiyonlarıyla (`RoomSeed`, `Roll01`) ve gerçek akışla çalışır. Koşu tohumu `EncounterDensity.NewRunSeed` ile kurulur. Oyunda tohumsuz olan rastgelelikler, yani elit dönüşümü (UnityEngine.Random), kapı teklifi, ganimet ve yükseltme zarı (System.Random), ölçümde koşu tohumundan türetilen ayrı `System.Random` akışlarından beslendi. Bu akışların dağılımı oyundakiyle aynıdır, sırası değildir.

**Senaryolar (21 adet):** Her biri 200 tohum × 25 koşu, kampanya boyunca kalıcı durumla.

| Boyut | Değerler |
|---|---|
| Yoğunluk | Kapalı (asset dalgaları aynen), Otomatik (veri; bütün odalar `densityKind=Auto`), Teknik, Karma, Kalabalık (`RoomDensityKind` bütün odalara zorlandı) |
| Davranış profili | savunma, saldırı, karma (bölüm 3) |
| Silah | Varsayılan `Weapon_Starter` (Yetim Çelik, Kılıç; `SaveManager` başlangıç silahı). Otomatik + karma ile ayrıca: Doğum Pençesi (DemonHand, tür malzemesi Ham Demir), Önden Giden (Mızrak), Dikilitaş (Büyük Kılıç, anormal maliyet) |
| Ölüm | S0 = ölümsüz (koşu her zaman biter). S1 = varsayımsal ölüm tablosu (yalnız Otomatik) |

**Tekrarlanabilirlik denetimi programın içindedir:** Bütün senaryolar iki kez koşturulur ve her tohumun imzasının SHA-256 özeti karşılaştırılır. Ayrıca farklı bir tohum kümesinin (100001…) farklı sonuç verdiği denetlenir. Program ikisinden biri tutmazsa 1 ile çıkar.

---

## 3. VARSAYIMLAR (oyunda dayanağı olmayan, sonuçları belirleyen girdiler)

| # | Varsayım | savunma | saldırı | karma | Etkilediği sonuç |
|---|---|---|---|---|---|
| V1 | Tehdit başına sonuç: PP / Parry / LMD / Dodge / Clash / hata / savunma gerekmedi | .20/.25/.10/.15/.05/.10/.15 | .05/.10/.05/.20/.15/.30/.15 | .12/.18/.08/.20/.10/.17/.15 | XP (Dash, Parry), savunma Tempo'su, ganimet bağlamı |
| V2 | Hata dağılımı: ParryFailed / DodgeFailed / ClashLost | .6/.4/0 | .2/.5/.3 | .2/.5/.3 | XP cezaları |
| V3 | Öldürme anında Tempo kademesi T0–T3 | .35/.35/.20/.10 | .10/.30/.35/.25 | .20/.35/.30/.15 | Overdrive Kill XP (≥T2), plak eğilimi |
| V4 | Düşman başına Pattern / Zor Pattern / Execution olasılığı | .10/.02/.05 | .25/.08/.15 | .35/.10/.10 | Cadence, Overdrive |
| V5 | Oda başına TierUp sayısı / PeakHeld olasılığı | 1 / .10 | 2 / .50 | 2 / .30 | Overdrive |
| V6 | Güçlü düşmanda GuardBroken olasılığı | .3 | 1 | .6 | Overdrive, alacak |
| V7 | Kapı politikası | Nefes varsa Nefes, yoksa Mühür | hep Mühür | Altın varsa Altın, yoksa Mühür | Kapı altını (yalnız karma alır) |
| V8 | Form ve diğer ebeveyn | İnsan, bağışla | İblis, öldür (+1 boss) | İnsan, bağışla | Oda sayısı 19 / 20 / 19 |
| V9 | Elit baskısı için can oranı | .9 | .55 | .75 | Elit dönüşüm olasılığı |
| V10 | Düşman başına tehdit: Normal 3 (kalabalık dalgada 2), Elit 6, MiniBoss 20, Boss 30. Öldürmek için isabet: 4/8/30/45 (Boss 45, `RunLayout.cs:79` yorumundaki "40-60 kılıç vuruşu"ndan) | hepsi | hepsi | hepsi | **XP ve savunma Tempo'sunun mutlak büyüklüğü** |
| V11 | Ölüm tehlikesi (yalnız S1), oda türü başına: Savaş .02, Elit .05, MiniBoss .06, Boss .10 × profil çarpanı (0,8 / 1,3 / 1,0). Her koşuda %6 öğrenme, taban %35. Ölünen odada öldürülen pay rastgele | | | | Ölüm, ganimet kaybı, bekleyen kapı ödülünün kaybı |
| V12 | Hub politikası: ilk uygun perk alınır. Silah için açgözlü sıra: eksik malzeme dükkândan alınır, %100'e gereken kadar Tavlama konur (eldekiyle sınırlı), demirci bonusu 0, satış yok | | | | Erişim eğrileri |
| V13 | Her öldürülen düşman "dokunulmuş" sayılır (ganimet hakkı) | | | | Ganimet |
| V14 | Mühür, Nefes, Derinleştir ve Ön-Tempo ödüllerinin ekonomik etkisi yok sayıldı; perk etkileri (altın veya ganimet çarpanı olanlar dahil) uygulanmadı | | | | Altın ve ganimet alt sınır olabilir |

**V10 en belirleyici varsayımdır.** XP ve savunma Tempo'su toplamları doğrudan tehdit sayısıyla ölçeklenir. Bu yüzden XP'nin mutlak değerleri oyuncu davranışından bağımsız bir gerçek değildir. Altın, kapı teklifi, ganimet tablosu seçimi, oda sırası ve süre tahmini V10'dan etkilenmez.

---

## 4. Sonuçlar

### 4.1 Tekrarlanabilirlik

| Denetim | Sonuç |
|---|---|
| 21 senaryo × 200 tohum × 25 koşu, iki geçiş | **21/21 AYNI** (`tekrarlanabilirlik.csv`; ör. `S0_Kapali_savunma` B3F17089141A1AF9 = B3F17089141A1AF9) |
| Farklı tohum kümesi (100001…) | **FARKLI (beklenen)**: FB899894245EFCBC ≠ 1ED452D8E45FC82D |
| Denetim sayaçları (negatif değer, int taşması) | Bütün senaryolarda 0 |
| Süre | 1. geçiş 74,4 sn, 2. geçiş 87,3 sn (`sonuc-ozet.json`) |

### 4.2 Erişim eğrileri

Kaynak: `erisim-egrisi.csv`. "Koşu" eşiğe ulaşılan koşudur. Silah eşikleri Hub'da ulaşılır, yani o koşunun sonundadır. "Oda" kampanya boyunca kümülatif oynanan oda sayısıdır. "dk" usta oyuncu için `RunLayout.Estimate` orta noktasıdır (Hub dahil). n = 200 tohum.

**İlk perk, Örs, +1 ve +2 bütün senaryolarda aynıdır:**

| Eşik | Ulaşan | Koşu p10/p50/p90 | Oda p50 | dk p50 | Not |
|---|---|---|---|---|---|
| İlk perk (XP eşiği) | 200/200 | 1/1/1 | 1 | 2,55 | XP ilk odada yetiyor (V10'a bağlı). Perk yalnız Hub'da alınır, yani 1. koşudan sonra |
| Örs Parçası | 200/200 | 1/1/1 | 4 (MiniBoss) | 6,5 | MiniBoss garantisi. S1'de p90 2. koşu |
| Silah +1 ve +2 | 200/200 | 1/1/1 | 19–20 | 30,7–32,9 | İlk Hub. S1'de ölüm erken Hub'a getirir: saldırı oda p50 14 |

**Nadir, Destansı, Efsanevi + Yemin ve Mitik (koşu p10/p50/p90; Mitik için ulaşan/200):**

| Senaryo | Nadir | Destansı | Efsanevi + Yemin | Mitik (25 koşuda) |
|---|---|---|---|---|
| Kapalı · savunma | 1/1/1 | 1/2/2 | 3/4/5 | 36/200 · 7,5/13,5/23 |
| Kapalı · saldırı | 1/1/1 | 1/2/2 | 2/3/5 | 68/200 · 7/12,5/22 |
| Kapalı · karma | 1/1/1 | 1/2/2 | 3/3/5 | 35/200 · 7/13/23 |
| Otomatik · savunma | 1/1/1 | 2/2/3 | 4/5/6 | 31/200 · 11/19/23 |
| Otomatik · saldırı | 1/1/1 | 2/2/3 | 4/5/6 | 51/200 · 11/16/21 |
| **Otomatik · karma** | 1/1/1 | 2/2/3 | 4/5/7 | 31/200 · 8/15/21 |
| Teknik · savunma | 1/1/1 | 2/2/3 | 5/5/8 | 31/200 · 11/16/23 |
| Teknik · saldırı | 1/1/1 | 2/2/3 | 4/5/7 | 39/200 · 9/18/24,2 |
| Teknik · karma | 1/1/1 | 2/2/3 | 4/6/8 | 44/200 · 10/16/21 |
| Karma · savunma | 1/1/1 | 2/2/3 | 4/5/6 | 34/200 · 10,3/15,5/22 |
| Karma · saldırı | 1/1/1 | 1/2/2 | 4/5/6 | 58/200 · 8,7/14/21 |
| Karma · karma | 1/1/1 | 2/2/3 | 4/5/6 | 28/200 · 9,7/16/22,3 |
| Kalabalık · savunma | 1/1/1 | 1/2/2 | 4/5/5 | 43/200 · 9,2/16/24 |
| Kalabalık · saldırı | 1/1/1 | 1/2/2 | 3/4/5 | 49/200 · 10/14/23 |
| Kalabalık · karma | 1/1/1 | 1/2/2 | 3/4/5 | 36/200 · 11,5/16/23,5 |
| S1 Otomatik · savunma (ölümlü) | 1/1/2 | 2/3/5 | 5/7/9 | 29/200 · 12,6/19/25 |
| S1 Otomatik · saldırı (ölümlü) | 1/1/2 | 2/3/5 | 5/7/9 | 35/200 · 14/19/24 |
| S1 Otomatik · karma (ölümlü) | 1/1/2 | 2/3/5 | 5/7/9 | 25/200 · 11/20/24 |
| Otomatik · karma · Doğum Pençesi | 1/1/1 | 1/1/2 | 2/3,5/5 | 42/200 · 8/16/21 |
| Otomatik · karma · Önden Giden | 1/1/1 | 2/2/3 | 4/5/6,1 | 36/200 · 9/14/21 |
| Otomatik · karma · Dikilitaş | 1/1/1 | 1/2/2 | 3/4/5 | **200/200 · 6/7/8** |

Mitik'in p değerleri yalnız ulaşan tohumlar üzerindendir. 25 koşuda ulaşmayan tohumlar dahil değildir.

**Efsanevi + Yemin, süre olarak (usta, dk p10/p50/p90):** Otomatik · karma 122,8 / 153,5 / 214,9; Kapalı · karma 92,1 / 92,1 / 153,5; S1 Otomatik · karma 122,51 / 160,13 / 212,66.

### 4.3 1. koşu, oda oda (Otomatik · karma · Weapon_Starter, n = 200)

Kaynak: `oda-egrisi-kosu1.csv`. Değerler kümülatiftir. Altın, düşman ve dk sütunları p50'dir, diğerleri p10/p50/p90.

| # | Oda | Altın | Kapı altını | Ham Demir | Kıvılcım Çeliği | Tavlama | XP Dash | XP Parry | XP Cadence | XP Overdrive | Form havuzu | Savunma Tempo'su | Düşman | Elit | dk usta | dk yeni |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Room_03 | 97 | 0/0/0 | 0/0/1 | 0/0/1 | 0/0/0 | 64/114/168 | 124/183/246 | 34/60/97 | 96/135/182 | 0 | 186 | 12 | 0 | 1,05 | 2,1 |
| 4 | Room_MiniBoss | 524 | 0/50/175 | 0/1/2 | 0/1/3 | 0/0/2 | 408/507/612 | 686/807/944 | 160/216/286 | 454/574/675 | 0 | 664 | 40 | 0 | 5 | 9,4 |
| 7 | Room_Elite_Ortak | 1330 | 0/125/275 | 0/1/3 | 0/2/4 | 0/1/2 | 780/897/1025 | 1282/1438/1602 | 348/433/520 | 927/1079/1217 | 0 | 1264 | 81 | 2 | 9,1 | 17 |
| 11 | Room_Boss | 1970 | 45/275/503 | 1/3/7 | 2/4/6 | 1/3/5 | 1402/1562/1778 | 2304/2536/2736 | 550/674/792 | 1385/1554/1706 | 0 | 2016 | 125 | 3 | 16 | 30 |
| 14 | Room_Boss_Komutan | 2458 | 100/325/675 | 1/4/9 | 3/5/8 | 2/4/6 | 1917/2116/2361 | 3122/3357/3610 | 701/830/966 | 1734/1918/2089 | 108/165/222 | 2548 | 153 | 4 | 20,7 | 38,8 |
| 17 | Route_Human_Elite | 3158 | 125/400/775 | 2/5/10 | 3/6/9 | 2/4/6 | 2491/2707/2962 | 3995/4303/4570 | 926/1073/1237 | 2209/2429/2619 | 261/338/442 | 3309 | 198 | 6 | 24,8 | 46,4 |
| 19 | Room_Final_ShadowDemon | 3693 | 150/500/928 | 3/7/13 | 4/7/10 | 3/6/8 | 2770/3036/3279 | 4465/4815/5103 | 971/1117/1277 | 2321/2535/2727 | 354/438/550 | 3499 | 204 | 6 | 29,2 | 54,8 |

Ara satırlar (19 odanın hepsi ve bütün metrikler) CSV dosyasındadır.

### 4.4 1. koşu sonu: yoğunluk × profil (Weapon_Starter, S0, n = 200, p50)

| Yoğunluk · profil | Düşman | Altın (öldürme + kapı) | Ham Demir | Kendi tür malz. | Diğer tür malz. | Tavlama | Uyanış Özü | XP Dash / Parry / Cadence / Overdrive / Form | Savunma Tempo'su istenen → verilen | Kalabalık dalga |
|---|---|---|---|---|---|---|---|---|---|---|
| Kapalı · savunma | 470 | 3193 + 0 | 11 | 13 | 23 | 7 | 1 | 5581 / 11424 / 676 / 2036 / 770 | 9948 → 8600 | 0 |
| Kapalı · karma | 470 | 3193 + 500 | 11 | 13 | 23 | 7 | 1 | 5581 / 8880 / 2519 / 3336 / 626 | 8618 → 7622 | 0 |
| Otomatik · savunma | 204 | 3193 + 0 | 7 | 7 | 13,5 | 5 | 0 | 2960 / 6162 / 306 / 1557 / 525 | 5022 → 3903 | 1 |
| Otomatik · saldırı | 205 | 3192 + 0 | 8 | 8 | 14 | 6 | 1 | 2360 / 3439 / 811 / 3246 / 234 | 3464 → 2919 | 1 |
| Otomatik · karma | 204 | 3193 + 500 | 7 | 7 | 13 | 6 | 1 | 3036 / 4815 / 1117 / 2535 / 438 | 4335 → 3499 | 1 |
| Teknik · karma | 136 | 3193 + 500 | 6 | 6 | 11 | 5 | 1 | 2425 / 3846 / 766 / 2159 / 377 | 3306 → 2506 | 1 |
| Karma · karma | 223 | 3193 + 500 | 7 | 7 | 13 | 6 | 1 | 3194 / 5126 / 1222 / 2559 / 457 | 4644 → 3797 | 1 |
| Kalabalık · karma | 304 | 3193 + 500 | 8 | 9 | 17 | 6 | 1 | 3089 / 4952 / 1631 / 2862 / 420 | 4482 → 3742 | 37 |

- **Öldürme altını yoğunluktan bağımsızdır:** p10 = p50 = p90 = 3193 (saldırı rotası 3192). Kapalı yoğunlukta 470 düşman, Teknik'te 136 düşman aynı altını verir. Oda altınını koruma kuralı ölçümde doğrulandı.
- Ganimet düşman sayısıyla ölçeklenir. Kapalı yoğunlukta Ham Demir p50 11, Teknik'te 6.
- 2. koşudan sonra altın 3102'ye düşer (Otomatik · savunma, `kosu-egrisi.csv`): Room_Boss yerine Room_BossEcho oynanır (planlı öldürme altını 129 → 38, kapı altını 250 → 125; `oda-plani.csv`).

### 4.5 Kampanya eğrisi (Otomatik · karma · Weapon_Starter; p10/p50/p90)

| Koşu | Kalıcı altın (Hub sonrası) | Silah seviyesi | Nadirlik (0 = Normal … 4 = Mitik) | Ağaç seviye toplamı | Kıvılcım Çeliği stoğu | Uyanış Özü stoğu | dk usta (kümülatif) |
|---|---|---|---|---|---|---|---|
| 1 | 2160,5 / 2733 / 3254,5 | 4/5/5 | 1/1/1 | 32/33/34 | 0/1/4 | 0/1/2 | 30,7 |
| 2 | 1824 / 4222,5 / 6102 | 5/6/7 | 1/2/2 | 47/47/48,1 | 0/0/3 | 0/1/3 | 61,4 |
| 5 | 3830 / 8511 / 11711,5 | 8/8/8 | 2/3/3 | 71/72/73 | 0/0/6 | 0/3/6 | 153,5 |
| 10 | 951 / 6351 / 12090,5 | 8/8/9 | 3/3/3 | 94/95/96 | 0/0/1 | 3/7/11 | 307 |
| 25 | 226 / 976 / 8556 | 8/8/11 | 3/3/4 | 115/116/117 | 0/4/23 | 16/21/29 | 767,5 |

Ağaç seviye toplamının tavanı 125'tir (4 temel ağaç + form havuzu, her biri 25 seviye; `SkillXpCurve.cs:12`).

### 4.6 Demircide neden durdu (25 koşu × 200 tohum toplamı, `kaynak-sayimlari.csv` → `demirci_durus`)

| Senaryo | Tür malzemesi dükkânda yok (seviye + uyanış) | Altın yetmez (dükkân alımı dahil) | Uyanış Özü yok | Azami seviye | Örs yok |
|---|---|---|---|---|---|
| Otomatik · karma · Starter | 3299 + 468 | 59 + 1104 (+1 uyanış) | 40 | 29 | 0 |
| Otomatik · savunma · Starter | 1735 + 442 | 244 + 2482 (+8 uyanış) | 61 | 28 | 0 |
| Otomatik · saldırı · Starter | 1358 + 447 | 425 + 2575 (+12 uyanış) | 40 | 143 | 0 |
| Kapalı · karma · Starter | 734 + 218 | 354 + 3559 (+14 uyanış) | 83 | 38 | 0 |
| Doğum Pençesi (Ham Demir) | 0 | 27 + 4527 (+67 uyanış) | 224 | 155 | 0 |
| Önden Giden (Delici Kristal) | 3215 + 475 | 64 + 1161 | 40 | 45 | 0 |
| Dikilitaş | 485 + 848 | 0 | 192 | 3475 | 0 |
| S1 Otomatik · saldırı | 1923 + 668 | 222 + 2062 (+9 uyanış) | 72 | 20 | 24 |

### 4.7 Kapı ve kaynak sayımları (Otomatik · karma · Starter, 200 tohum × 25 koşu = 95 000 oda)

| Ölçü | Değer |
|---|---|
| Kapılı oda (ödül seçimi yapılan) | 65 000 |
| Altın teklifli kapı odası | 17 474 (%26,9) |
| Bunlardan açıklaması "+0 Altın" olan | **17 474 (%100)** |
| Toplam öldürme altını / kapı altını | 15 528 200 / 2 492 475 |
| Örs Parçası / Büyük Şeytan Boynuzu / Ebeveyn Mührü | 200 / 200 / 200 (tohum başına bir kez; "sahip değilse" garantisi) |
| Kıvılcım Çeliği (kendi tür) / diğer 7 tür malzemesi (ayrı ayrı) | 35 749 / 8 860–9 203 |
| Ham Demir / Tavlama / Uyanış Özü | 36 348 / 27 754 / 5 107 |
| Düello (1. koşu, koşu başına ortalama) | 0,07 (yalnız Room_07'de görüldü; `oda-egrisi-kosu1.csv` 10. oda) |

---

## 5. İnsan oynanışıyla ilişki

**Hiçbir insan oynanışı ölçülmedi.** Bu raporda dakika olarak geçen her değer `RunLayout.Estimate` tahmininin orta noktasıdır, ölçülmüş süre değildir. Koşu başına usta oyuncu için 29,2–31,4 dk, yeni oyuncu için 54,8–59 dk çıkar. Bu, aynı dosyadaki hedeflerle (usta 20–30, yeni 40–70 dk) yalnız tahmin tablosu düzeyinde karşılaştırılabilir. XP ve savunma Tempo'su miktarları V1–V10 varsayımlarına bağlıdır.

---

## 6. Bulgular

### 6.1 (a) Kanıtlanmış tutarsızlıklar ve olası hatalar

| # | Bulgu | Kanıt (dosya:satır) | Ölçümdeki karşılığı |
|---|---|---|---|
| A1 | **Altın kapısının açıklaması "+0 Altın", ödediği 50–500.** `GetDescription` `defaultGoldAmount` değerini yazıyor; asset'te bu değer 0. Ödenen miktar ise kapı seçildiği anda değil, bir sonraki temizlenen odanın `goldReward` değeri. Görüş ≥1 olunca `SealBoonView` bu metni gösteriyor | `ScriptableObjects_Data/Rewards/GoldRewardSO.cs:8, 10-25, 27`; `ScriptableObjects/Rewards/GoldReward.asset:19`; `Progression/SealBoons/SealBoonView.cs:64`; `Managers/RunManager.cs:259-278` | 17 474 altın teklifinin %100'ü "+0" açıklamalı. Karma profil koşu başına p50 500 kapı altını alıyor |
| A2 | **Bütün silah asset'lerinde `upgradeCosts` onaltılık dizisi fazladan bir "i" ile bitiyor** (16/16 silah). Unity'nin bunu nasıl okuduğu ölçülemedi: yok sayıyorsa etkisiz, ayrıştırmayı bozuyorsa `WeaponSO` dizi dışı yedeğine (son değer + 500) düşer | ör. `ScriptableObjects/Weapons/Weapon_Starter.asset:117` (`…ac0d0000i`); liste `ekonomi-veri.json` → `anomalies` (16 kayıt) | Ölçümde "i" atılıp 15 değer okundu |
| A3 | **Dikilitaş'ın maliyet ve şans dizisi diğerlerinden çok farklı:** +1…+10 için 1 altın ve %100; sonra 501…2501 altın ve %98 | `ScriptableObjects/Weapons/Generated/Weapon_Gen_greatsword_dikilitas.asset` (`upgradeCosts`, `successRates`) | Mitik 200/200, koşu 6/7/8. Kılıçta 31/200 ve p50 15. koşu. 25. koşuda kalıcı altın p50 78 501 (biriken ve harcanamayan altın) |
| A4 | **Bütün Kill XP'si yalnız Overdrive'a gidiyor ve yalnız kademe ≥ T2'de.** Düşük Tempo'da öldürmek hiçbir ağaca XP vermiyor | `Progression/SkillTree/SkillXpLedger.cs:135` | Overdrive XP'si profilden en çok etkilenen ağaç: Otomatik'te savunma 1557, saldırı 3246 |
| A5 | **DemonHand'in tür malzemesi Ham Demir ve DemonHand için ganimet eğilimi yok.** Seviye maliyetinde Ham Demir iki kez isteniyor (taban + "tür"), ama Ham Demir dükkânda sınırsız | `Progression/Inventory/ItemIds.cs:36-50` (`default: HamDemir`); `Progression/Loot/LootDefaults.cs:23-27` (DemonHand listede yok); `WeaponUpgradeRules.cs:138` | Doğum Pençesi'nde "tür malzemesi yok" duruşu 0; Destansı p50 1. koşu (kılıçta 2). Dükkân harcaması 1. koşu p50 880 (kılıçta 120) |
| A6 | **Düello pratikte çok seyrek.** `duelFallbackEliteProfile` null ve NormalOnly girdileri profilsiz kalıyor, bu yüzden yalnız ForceElite/ChanceBased girdili ve düelloya uygun düşmanlı odalar aday. Asset'lerde 221 grubun 209'u NormalOnly ve profilsiz | `Core/EncounterDensityLayer.cs:296-354`; `ekonomi-veri.json` (`eliteSpawnMode` sayımı: 0 → 209, 2 → 6, 3 → 6) | 1. koşuda koşu başına 0,07 düello, yalnız Room_07'de. Kod şansı oda başına 0,08. Hata değil, veri sonucu olabilir: kullanıcı kararı |
| A7 | Elit dönüşümü, kapı teklifi, ganimet ve yükseltme zarı **koşu tohumuna bağlı değil** (UnityEngine.Random / tohumsuz System.Random). Aynı koşu tohumu yoğunluğu tekrarlar, ekonomiyi tekrarlamaz | `Core/EliteSpawnLayer.cs:210-302`; `SealBoonRun.cs:241-248`; `LootBehaviourTracker.cs:368-400` | Ölçüm bunları ayrı tohumlu akışlarla sabitledi. Oyunda tekrar oynatma ve hata ayıklama için aynı tohum aynı ekonomiyi vermez |

### 6.2 (b) Denge gözlemleri (varsayımlara bağlı, öneri değil)

1. **Silah seviyesi +8'de takılıyor.** Otomatik · karma'da silah seviyesi p50, 5. koşudan 25. koşuya kadar 8'de kalıyor. +9 hedefinin temel şansı 0,05 (dizinin 9. elemanı); hedef ≥ 9'da başarısızlık seviye düşürür ama Efsanevi tabanı 8'in altına inmez. Duruşların çoğu "Kıvılcım Çeliği dükkânda yok" (3299 + 468). Kalıcı altın 5. koşuda p50 8511 iken 25. koşuda 976. Altın bu basamakta harcanıp tükeniyor.
2. **Ana darboğaz tür malzemesi.** Kendi tür malzemesi ganimette ×4 eğilimle diğerlerinin yaklaşık 4 katı düşüyor (35 749'a karşı yaklaşık 9 000). Yine de demirci en çok onun yokluğunda duruyor. Ham Demir'i sınırsız alabilen Doğum Pençesi'nde bu duruş hiç yok.
3. **Altın erken bol, sonra harcanıyor.** 1. koşuda +1, +2 ve Nadir ilk Hub'da 200/200 tohumda geliyor. İlk Hub'da 6/6/8,1 yükseltme denemesi yapılıyor (Otomatik · savunma, p10/p50/p90).
4. **İlk perk eşiği (95 XP) ilk odada aşılıyor.** Bu V10'a bağlı, ama ölçeği verir: 95 XP, Parry ağacında yaklaşık 10 başarılı normal Parry, Dash ağacında yaklaşık 19 Dodge eder (`SkillXpLedger` 10/5, kalite çarpanı 1). Perk yalnız Hub'da alındığı için oyuncu 1. koşunun sonunda alabiliyor.
5. **Ağaç seviye toplamı tavana yaklaşıyor.** 10. koşuda 95/125, 25. koşuda 116/125 (Otomatik · karma). Tehdit varsayımı (V10) yarıya inse bile tavana yaklaşmak kabaca iki kat koşu ister; bu bir çıkarımdır, ayrıca koşturulmadı.
6. **Yoğunluk ekonomiyi üç yoldan etkiliyor.** Altını değiştirmiyor (6.1'deki doğrulama). Ganimeti ve XP'yi düşman sayısıyla azaltıyor: Teknik'te 136 düşman ve Ham Demir 6, Kapalı'da 470 düşman ve 11. Kalabalık'ta 37 kalabalık dalga oluyor; Otomatik'te p50 1.
7. **Savunma Tempo'su havuzu**, istenen Tempo'nun yaklaşık %76–86'sını veriyor (Teknik · karma 3306 → 2506; Otomatik · karma 4335 → 3499; Kapalı · savunma 9948 → 8600). Alacak tahsilatı koşu başına p50 96 (= 8 × alacak tavanı 12).
8. **Profiller kapı yüzünden altında ayrışıyor:** Mühür veya Nefes seçen 0, Altın seçen p50 500 (p90 927,5) ek altın alıyor. Toplamın yaklaşık %14'ü.
9. **Mitik 25 koşuda azınlığın erişimi.** Kılıçla 25–68/200 tohum. Ulaşanlarda p50 12,5–20. koşu, usta tahminiyle p50 yaklaşık 400–590 dk.

### 6.3 Ölçüm sırasında bulunan ve düzeltilen kendi hatam

Geliştirme çalıştırmalarında Yemin uygunluğu, asset'teki `kit` alanından okunuyordu. Bu alan yalnız `Weapon_Starter` ve `Weapon_Dagger`'da dolu. Oysa oyun yemini kitin eşlendiği `WeaponKitCatalog.KitIdForWeapon(weaponId)` üzerinden bulur (`Player/Kits/WeaponKitDefaults.cs:72-86`; `Player/Kits/WeaponKitCatalog.cs:122-137`). Bu yüzden Starter dışı silahlarda "Efsanevi + Yemin" yanlışlıkla 0/200 çıkıyordu.

`veri_cevir.py` artık katalogdaki eşlemeyi okuyor (`hasKit`); asset alanı ayrıca `hasKitAssetField` olarak kayıtta duruyor. Bu rapordaki tablolar düzeltilmiş son çalıştırmadandır. Asset'te `kit` alanı boş olan 14 silah oyun açısından hata değildir: `WeaponKitDefaults.DataOf` asset verisini yalnız ezme için kullanır.

### 6.4 (c) Ölçülemeyenler

| Konu | Neden |
|---|---|
| Gerçek oynanış süresi | Kodda yalnız `RunLayout.Estimate` tahmini var; insan ölçümü yapılmadı |
| Ölçü (notalar) ve Nabız ritim fırsatı | Oyuncu girdisinin zamanlamasına bağlı; saf ekonomi akışı yok. Cadence XP'si yalnız V4'ten geliyor: **ölçülemedi** |
| İblis formu XP'si (BloodAccept, ShadowLungeHit, ChainSustained) | Olgular simüle edilmedi; form havuzu yalnız LMD ve Execution'dan doluyor |
| Mühür, Nefes, Derinleştir, Ön-Tempo ödüllerinin etkisi; perk'lerin altın ve ganimet etkisi | Çalışma katmanı Unity'ye bağlı (V14) |
| AstralRoom oda değişimi ve kapı sayısı | `AstralRoom.Build` çalışma anında prefab kurar |
| Hasar, can ve ölüm | Dövüş simüle edilmedi; S1 ölümü yalnız varsayım tablosundan (V11) |
| Unity'nin "i" ile biten hex dizisini nasıl okuduğu | Unity çalıştırılmadı (A2) |
| Dükkânda silah satışı ve eşya satışı | Politika dışı bırakıldı (V12) |

---

## 7. Kullanıcıya sorular

- S1. Altın kapısı satın almadan önce gerçek miktarı mı göstermeli, yoksa bilinçli olarak belirsiz mi bırakıldı? Şu an "+0 Altın" yazıyor (A1).
- S2. Dikilitaş'ın 1 altın / %100 dizisi bir yer tutucu mu, yoksa tasarım mı (A3)?
- S3. Öldürme XP'sinin yalnız T2 ve üstünde ve yalnız Overdrive'a gitmesi istenen davranış mı (A4)?
- S4. DemonHand'in Ham Demir'i tür malzemesi olarak kullanması (sınırsız dükkân malı) bilinçli mi (A5)?
- S5. Düellonun koşu başına yaklaşık 0,07 sıklığı (yalnız Room_07) istenen düzey mi, yoksa `duelFallbackEliteProfile` atanmalı mı (A6)?
- S6. +9 basamağındaki %5 şans ve "seviye düşer, taban 8" kuralının oluşturduğu duvar (6.2.1) bilinçli bir uzun vadeli hedef mi?
- S7. Elit, kapı ve ganimet zarının koşu tohumuna bağlanması istenir mi (A7)?
