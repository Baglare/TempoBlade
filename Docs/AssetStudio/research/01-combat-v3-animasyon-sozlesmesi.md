# 01 — Combat V3 ve dövüş animasyonu: yeni silah + saldırı animasyonunun veri sözleşmesi

Tarih: 2026-11-30 · Dal: `feature/combat-v3` · Yöntem: salt okunur kod/asset/belge incelemesi. Unity, build, harness çalıştırılmadı.
Etiketler: **DOĞRULANDI** = dosyada satırıyla görüldü. **VARSAYIM** = çıkarım/öneri, oyunda denenmedi.
Yollar `Assets/_Project/` köküne görelidir (aksi belirtilmedikçe).

---

## 0. Tek paragraf özet

Hasar ve zamanlama yetkisi **mekanik saattedir** (`ActionTimeline`), animasyon değildir. Bir saldırının evre süreleri `ComboStepData` + silah türü profillerinden (`WeaponArchetypeDefaults`) `PlayerCombat` içinde hesaplanır; hasar prosedürel yaydan (`BladeSweep.BeginArc`, erişim `attackOffset + range`, açı `arcDegrees`) gelir. Klip yalnız görseldir ve **yalnızca darbe anına** hizalanır: `HeroAnimatorDriver` klip hızını `clip.length × impactNormalized / impactTime` ile ayarlar (0.75–8 sınırı). Klipler `Resources/CombatAnimationLibrary` → silah **türü** → `CombatAnimationSetSO` → `(AttackMotion, comboStep)` ile seçilir. **Bireysel silah düzeyinde klip seti bugün yok**; ama `AttackAnimationEntry.attackId` filtresi kahraman için kullanılmıyor (sürücü `null` geçiyor) ve tek satırlık değişiklikle bireysel silah anahtarına dönüştürülebilir. Nadirlik 5 seviye (`WeaponRarity`: Normal, Nadir, Destansi, Efsanevi, Mitik) ve **silah asset'inde değil, kayıtta** tutulur.

---

## 1. Silah türleri ve tür varsayılanları

### 1.1 Enum — DOĞRULANDI
`Scripts/ScriptableObjects_Data/WeaponCombatDefinitions.cs:6-18`

| int (YAML) | `WeaponType` | Tasarım adı (combat-v3-tasarim.md §9, satır 260-269) |
|---|---|---|
| 0 | `Unknown` | — (ad tahmini; çoğu yerde Kılıç'a düşer) |
| 1 | `Sword` | Kılıç |
| 2 | `DualBlades` | Çift Hançer |
| 3 | `Greatsword` | Büyük Kılıç |
| 4 | `Spear` | Mızrak |
| 5 | `Katana` | Katana |
| 6 | `Scythe` | Tırpan |
| 7 | `DemonHand` | İblis Eli — **form silahı**, "sekiz tür"ün dışında (`PlayerMotion.cs:91,169`; `LootPopup.cs:79`) |
| 8 | `WarHammer` | Savaş Çekici |
| 9 | `DualSwords` | Çift Kılıç |

"Sekiz tür" = Sword, DualBlades, Greatsword, Spear, Katana, Scythe, WarHammer, DualSwords. Enum sırası serileştirilmiş int'tir; **yeni değer yalnız sona eklenmeli** (VARSAYIM, WeaponRarity.cs:2 aynı ilkeyi açıkça yazıyor).

### 1.2 Hasar geometrisi ve darbe gecikmesi — DOĞRULANDI
`WeaponCombatDefinitions.cs:281-293` (yay, impactLead), `:304-309` (Parry yay çarpanı), `:202-213` (menzil profili), `ClashChoreography.cs:198-203` (çarpışma ağırlığı)

| Tür | arcDegrees | impactLead (sn) | rangeMultiplier | attackOffsetBonus | ParryArc× | Clash ağırlığı |
|---|---|---|---|---|---|---|
| Sword | 100 | 0.07 | 1.00 | 0 | 1.00 | 1 (varsayılan) |
| DualBlades | 70 | 0.04 | 0.96 | -0.05 | 0.90 | 0.85 |
| Greatsword | 140 | 0.18 | 1.08 | +0.08 | 1.15 | 1.35 |
| Spear | 35 | 0.08 | 1.18 | +0.14 | 0.85 | 1.05 |
| Katana | 110 | 0.06 | 1.04 | +0.04 | 1.00 | 0.95 |
| Scythe | 160 | 0.14 | 1.10 | +0.10 | 1.10 | 1.25 |
| DemonHand | 90 | 0.12 | 0.92 | -0.04 | 1.00 | 1.2 |
| WarHammer | 140 | 0.18 | 1.08 | +0.08 | 1.15 | 1.35 |
| DualSwords | 70 | 0.04 | 0.96 | -0.05 | 0.90 | 0.85 |

Ritim (`AttackRhythmProfiles`, `:189-200`: cooldown×/windup×/comboWindow×): Sword 1/1/1.05 · DualBlades 0.92/0.85/1.15 · Greatsword 1.08/1.18/0.85 · Spear 1/1.05/1 · Katana 0.96/0.92/1.08 · Scythe 1.04/1.10/0.95 · DemonHand 1.12/1.16/0.82 · WarHammer = Greatsword · DualSwords = DualBlades.
Toparlanma çarpanı (`RecoveryProfiles`, `:241-252`): Sword 1 · DualBlades 0.92 · Greatsword 1.18 · Spear 1.02 · Katana 0.96 · Scythe 1.08 · DemonHand 1.16 · WarHammer 1.18 · DualSwords 0.92.
Ağır vuruş eşiği `heavyHitThreshold` (`StaggerProfiles`, `:215-226`): Sword 1.4, DualBlades 1.6, Greatsword 1.2, Spear 1.45, Katana 1.45, Scythe 1.35, DemonHand 1.25.

**Ezme kuralları (DOĞRULANDI):**
- `arcDegrees`: bireysel silah `rangeProfile.arcDegrees > 0` ise ezer, 10–360 kıstırılır (`:295-300`). `overrideDefaultProfile` gerekmez.
- Diğer profiller: yalnız `xxxProfile.overrideDefaultProfile = true` iken silahın değeri (`:395-470`).
- **`impactLead`'in bireysel silah ezmesi YOK** (`GetImpactLead`, `:318-321` yalnız türe bakar). Yeni silah darbe gecikmesini değiştiremez; animasyon tür değerine uymak zorunda.
- `ResolveWeaponType` (`:376-393`): `weaponType == Unknown` ise ad tahmini ("dagger"→DualBlades, "test"→Greatsword, "starter"→Sword). Yeni silahta `weaponType` **mutlaka** dolu olmalı (aşağıda 3.4'teki tuzak).

### 1.3 Hareket profili (saldırı yürümesi) — DOĞRULANDI
`Scripts/Combat/Core/PlayerMotion.cs:95-177` (`WeaponMotionArchetypes`). `AttackStepProfile.Of(distance, duration, startAt01, lateralDegrees)`; mesafe birim, süre sn, `startAt01` hazırlığın oranı, yanal açı derece (+ saat yönü tersi).

| Tür | profileName | prepTurn× | Dash+saldırı | Adımlar (dist/dur/start/lat) |
|---|---|---|---|---|
| Sword | Kisa Ileri Adim | 1.0 | 1.10/0.14/0 | 0.45/0.10/0.35 · 0.45/0.10/0.35 · 0.75/0.14/0.40 |
| DualBlades | Cevik Yan Adim | 1.15 | 1.30/0.12/0 | 0.30/.08/.35/+25 · 0.30/.08/.35/-25 · **-0.35**/.10/.35 · 0.50/.10/.35 |
| Katana | Yonlu Ilerleme | 0.9 | 1.60/0.14/0 | 0.50/.10/.35/-12 · 0.50/.10/.35/+12 · 0.90/.13/.40 |
| Greatsword | Agir Ileri Adim | 0.55 | 1.00/0.18/0 | 0.60/.16/.50 · 0.95/.20/.55 |
| Scythe | Yanal Kavis | 0.8 | 1.10/0.16/0/+30 | 0.45/.14/.40/+40 · 0.45/.14/.40/-40 · 0.30/.16/.45 |
| Spear | Saplama Hamlesi | 0.65 | 1.50/0.14/0 | 0.55/.09/.40 · 0.55/.09/.40 · 0.85/.12/.45 |
| WarHammer | Agir Darbe Adimi | 0.5 | 0.80/0.18/0 | 0.40/.16/.55 · 0.70/.20/.60 |
| DualSwords | Cok Yonlu Gecis | 1.1 | 1.25/0.12/0 | 0.35/.08/.35/+20 · 0.35/.08/.35/-20 · 0.40/.09/.35 · 0.50/.10/.35 |
| DemonHand | Ham Baski Adimi | 0.9 | 1.10/0.14/0 | 0.45/.10/.40 · 0.45/.10/.40 · 0.70/.14/.45 |

Öncelik (`WeaponCombatDefinitions.cs:343-371`): `ComboStepData.overrideMotionV3` (Dash+saldırı değilse) > `WeaponSO.motionProfileV3` (`overrideDefaultProfile` ve en az bir adım) > tür profili. Adım sayısı profilden fazlaysa son eleman tekrar eder (`PlayerMotion.cs:69-74`). Hazırlık dönüş hızı = `ActionRules.attackTurnPrepDegreesPerSecond` (540) × `prepTurnMultiplier`; adımda `prepTurnDegreesPerSecondV3 > 0` ezer.
Kaynak notu: Kılıç değerleri teknik plan tablosundan, diğerleri "asistan varsayımı" (`PlayerMotion.cs:91-93`; combat-v3-dalgasi.md:383).

### 1.4 Tür başına kod varsayılanı kombo — DOĞRULANDI
`Scripts/ScriptableObjects_Data/WeaponComboDefaults.cs:47-107`; `WeaponSO.comboSteps` boşsa kullanılır (`PlayerCombat.cs:481-484`). Format: (hasar×, motion, windupTime, cooldownAfter, comboWindow[, stability, rangeBonus, committed]).

- Sword/Unknown: (1.0 RTL .04 .30 .75) (1.05 LTR .04 .32 .75) (1.5 Overhead .12 .50 0, stab 1.4)
- Greatsword / WarHammer: (1.25 RTL .08 .6 .8, stab 1.15) (1.8 Overhead|**Slam** .16 .8 0, stab 1.5, range +0.1, **committed**)
- DualBlades / DualSwords: (0.8 RTL .02 .26 .6) (0.8 LTR) (0.85 RTL .03 .28) (MultiHit 1.6, 3 vuruş, 0.07 aralık, Thrust .06 .45)
- Katana: (1.0 RTL .03 .32 .7) (1.1 LTR .03 .34 .7) (1.45 Thrust .09 .5 0, stab 1.2, +0.15)
- Spear: Thrust ×3 (1.0/1.05/1.45; son adım .1 .55, stab 1.3, +0.3)
- Scythe: RTL, LTR, (1.5 **Spin** .12 .6, stab 1.3)
- DemonHand: RTL, LTR, (1.5 **Slam** .12 .6, stab 1.4)

Bu tablo, Asset Studio'nun "her tür için en az hangi `AttackMotion` klipleri lazım" listesidir (VARSAYIM yorumu): Sword RTL/LTR/Overhead; Greatsword RTL/Overhead; WarHammer RTL/Slam; Dual* RTL/LTR/Thrust; Katana RTL/LTR/Thrust; Spear Thrust; Scythe RTL/LTR/Spin; DemonHand RTL/LTR/Slam. Bugün yalnız RTL/LTR/Overhead klibi var (bkz. 3.5).

---

## 2. Bir saldırının evreleri ve alanları

### 2.1 Saat modeli — DOĞRULANDI
`Scripts/Combat/Core/ActionTimeline.cs`
- Üç mekanik evre `ActionPhase` { Windup=1, Active=2, Recovery=3 } (`:40-49`). **Etkin evreye giriş = darbe anı** (`:180`).
- Beş V3 alt evre `ActionSubPhase` { Prep=1, Commit=2, Impact=3, FollowThrough=4, Recovery=5 } (`:25-38`), oranlarla türetilir (`SubPhaseAt`, `:374-386`):
  - Prep → Commit sınırı: `windup × PrepCancel01` (spec `prepCancel01`, yoksa `ActionRules.windupCancelUntil01 = 0.35`); `committedFromStart` ise hazırlığın tamamı Commit (`:352-358`).
  - FollowThrough → Recovery: `recovery × FollowThroughEnd01` (spec `followThroughEnd01`, yoksa `ActionRules.followThroughEnd01 = 0.45`).
- `ActionSpec` alanları (`:68-107`): `kind`, `windup`, `active`, `recovery` (float sn), `baseWindup`, `baseRecovery`, `committedFromStart` (bool), `recoveryWindowShift01`, `crossKindWindowShift01`, `prepCancel01`, `followThroughEnd01`, `hold`, `repeatOpen`.
- Alt sınırlar (`WithFloors`, `:120-131`): hazırlık taban × `minWindup01` (0.6), toparlanma taban × `minRecovery01` (0.35) altına inmez.

### 2.2 İptal ve geçiş pencereleri — DOĞRULANDI
`ActionTimeline.CanTransitionTo` `:449-472`, `RecoveryLegalAt` `:496-507`; sayılar `Scripts/Combat/Core/CombatCoreRules.cs:135-151, 215` (`ActionRules`). `Resources/CombatCoreRules.asset` **yok** (Resources listesinde görülmedi) → kod varsayılanları geçerli.

| Kural | Alan | Değer |
|---|---|---|
| Hazırlıkta vazgeçme (yalnız Dash/Parry/BloodAccept'e) | `windupCancelUntil01` | 0.35 |
| Etkin evrede geçiş | — | yok (Gard tutma hariç) |
| Toparlanma → Dash | `recoveryToDashFrom01` | 0.45 |
| Toparlanma → Parry/Kanlı Kabul/Gard | `recoveryToDefenseFrom01` | 0.55 |
| Toparlanma → sonraki saldırı (kombo) | `recoveryToAttackFrom01` | 0.60 |
| Takip sonu | `followThroughEnd01` | 0.45 |
| Girdi tamponu | `inputBufferSeconds` | 0.18 sn (`ActionResolver.Request`, `ActionResolver.cs:280-296`; süre dolunca `Tick` siler, `:408-413`) |
| Birleşik (Dash içi) saldırı toparlanma çarpanı | `combinedAttackRecoveryMultiplier` | 1.35 |
| Türetilmiş toparlanma alt değeri | `minAttackRecovery` | 0.12 sn |
| Hareket çarpanları | `attackMovePrep` 0.45, `attackMovePrepAgainstAim` 0.4, `attackMoveCommitted` 0, `attackMoveFollowThrough` 0.15, `attackMoveRecoveryFrom` 0.35 | `CombatCoreRules.cs:217-223` |
| Nişan mıknatısı adımı | `attackStepAssistExtend` 0.35, `attackStepAssistMinScale01` 0.4, `attackStepAssistSearchSlack` 0.5, `attackStepAssistInset` 0.2 | `:239-245` |

### 2.3 Combo adımı verisi — DOĞRULANDI
`Scripts/ScriptableObjects_Data/ComboStepData.cs` (`[Serializable] class`, `WeaponSO.comboSteps` dizisinde gömülü — ayrı asset değil)

| Alan | Tip | Anlam |
|---|---|---|
| `type` | `ComboStepType` {Normal=0, MultiHit=1, DashStrike=2} | |
| `damageMultiplier` | float | silah hasarına çarpan |
| `stabilityDamageMultiplier` | float | denge baskısı çarpanı |
| `rangeBonus` | float | erişime ek |
| `motion` | `AttackMotion` | klip ve yay yönü seçimi (Auto=0 → sırayla RTL/LTR; DashStrike'ta Thrust) |
| `windupTime` | float sn | hazırlık tabanı (silah `windupMultiplier` ile çarpılır) |
| `cooldownAfter` | float sn | eski ritim formülüne girdi |
| `comboWindow` | float sn | sonraki adım penceresi (× `comboWindowMultiplier`; son adımda 0) |
| `activeTime` | float sn | 0 = türet (`(hitCount-1)×timeBetweenHits + sweepDuration`) |
| `recoveryTime` | float sn | 0 = türet (`RecoveryForCadence`) |
| `committed` | bool | hazırlıkta iptal yok |
| `overrideMotionV3` | bool | adım yürümesini ezer |
| `motionV3` | `AttackStepProfile` {distance, duration, startAt01, lateralDegrees} | |
| `prepTurnDegreesPerSecondV3` | float | 0 = silah profili |
| `isUninterruptible` | bool | committedFromStart'a da gider |
| `hitCount`, `timeBetweenHits` | int, float | yalnız MultiHit |
| `dashSpeed`, `dashDuration` | float | yalnız DashStrike |

### 2.4 Evre süreleri nasıl hesaplanıyor — DOĞRULANDI
`Scripts/Player/PlayerCombat.cs:547-577`

```
windupPart = windupTime × stats.windupMultiplier + (DashStrike ? 0 : stats.impactLead)
windup     = windupPart + (DashStrike ? dashDuration : 0)
active     = activeTime > 0 ? activeTime : (hits-1)×timeBetweenHits + max(0.02, sweepDuration)   // sweepDuration = 0.14 (PlayerCombat.cs:30)
cadence    = max(cooldownAfter, stats.attackRate) × stats.recoveryMultiplier
recovery   = recoveryTime > 0 ? recoveryTime : (cadence - windup - active) / 0.6, en az 0.12
spec = ActionSpec.Make(Attack, windup, active, recovery).Scaled(perk windup×, form/perk recovery×, rules)
spec.committedFromStart = isUninterruptible || committed
```
- `stats.recoveryMultiplier = max(0.15, rhythm.cooldownMultiplier × recovery.recoveryMultiplier)` (`Player/WeaponUpgradeResolver.cs:33`).
- Ağır adım: `damageMultiplier >= heavyHitThreshold || isUninterruptible || committed` (`PlayerCombat.cs:570`).
- Örnek (Kılıç adım 1, Starter attackRate 0.5): windup = 0.04 + 0.07 = 0.11; active = 0.14; recovery = (0.5 − 0.25)/0.6 ≈ 0.417; toplam ≈ 0.667 sn; kombo girdisi en erken 0.11 + 0.14 + 0.25 = 0.50 sn (VARSAYIM: perk/form çarpanı yok sayıldı).

### 2.5 Hitbox / yay — DOĞRULANDI
- Erişim (dış yarıçap) = `stats.attackOffset + stats.range + step.rangeBonus (+ perkReachAdd, Vurgu rangeBonus)`; iç yarıçap `sweepInnerRadius = 0.25`; açı `GetAttackArcDegrees()` (= `stats.arcDegrees`, en az 10; `sweepArcOverride` ezer); süre `sweepDuration = 0.14`; yön `AttackMotionUtility.ClockwiseFor(motion)` (`PlayerCombat.cs:1414-1434`, `:1690-1696`, `AttackMotion.cs:50-55`).
- `stats.range = range(+seviye) × rangeMultiplier`, `stats.attackOffset = attackOffset + attackOffsetBonus` (`WeaponUpgradeResolver.cs:28-48`).
- Animasyondaki 3D kılıç yalnız `trackedBladeIsAuthority = true` iken hasar verir (varsayılan **false**, `PlayerCombat.cs:40`); kılıç noktaları `Hero_Sword` nesnesine bağlı (`Editor/HeroBladeSetup.cs:12-13`, `BaseFraction 0.19`). Yani **yeni silah modelinin uzunluğu hasarı değiştirmez**; görsel ile `attackOffset + range` uyumu elle sağlanmalı.

---

## 3. Klibin oyuna bağlanması

### 3.1 Zincir — DOĞRULANDI
1. `PlayerCombat.BeginActionFacing` (`PlayerCombat.cs:1814-1835`) `OnAttackStarted(PlayerAttackFeedbackData)` yayımlar. Alanlar (`PlayerCombat.cs:2371-2394`): `motion` (Auto çözülmüş), `comboStep` (0 tabanlı), `comboLength`, `weaponType` (**ham** `currentWeapon.weaponType`, `ResolveWeaponType` değil — `:1868`), `impactTime`, `duration`, `range`, `arcAngle`, `isDashAttack`, `stepType`, `isAccent`, `attackId` (int sayaç, klip kimliği DEĞİL).
2. `HeroAnimatorDriver.HandleAttack` (`VFX/Visual3D/HeroAnimatorDriver.cs:271-301`): `CombatAnimationLibrarySO.Instance.HeroSet(weaponType)` → `set.FindAttack(data.motion, **null**, data.comboStep, attackCount)`.
3. Bulunamazsa Controller tetikleri: `AttackIndex` (0 RTL/diğer, 1 LTR/Rising/Spin, 2 Overhead/Slam), `AttackSpeed`, `Attack` (`:295-317`).
4. Klip `CombatAnimationPlayer.Play(clip, speed, 0.04 fadeIn, 0.14 fadeOut, 0.82 exit)` ile Playables üzerinden Controller'ın üstüne karışır (`CombatAnimationPlayer.cs:82-117`).

### 3.2 Kütüphane ve set alanları — DOĞRULANDI
`CombatAnimationLibrarySO` (`ScriptableObjects_Data/CombatAnimationLibrarySO.cs:110-202`, Resources yolu `CombatAnimationLibrary`):
- `defaultHeroSet: CombatAnimationSetSO`, `heroSets: List<WeaponAnimationBinding{weaponType, set}>`
- `defaultEnemySet`, `enemySets: List<EnemyAnimationBinding{enemyKey, set}>`
- `clashRules: List<ClashRule>` (note, weaponType, playerMotion, enemyKey, enemyMotion, enemyAttackId, playerReaction, enemyReaction, playerClip, enemyClip, intensity 0.25–2.5) — özgüllük puanı weapon +4, playerMotion +3, enemyKey +5, enemyMotion +3, enemyAttackId +6 (`:57-74`).
- `reactionPoses: List<ReactionPose>` (spine/chest/head/weaponArm/weaponForearm/offArm/rootOffset: Vector3 derece; attack/hold/release sn).

`CombatAnimationSetSO` (`ScriptableObjects_Data/CombatAnimationSetSO.cs:60-166`):
- `label: string`
- `attacks: List<AttackAnimationEntry>` → `motion: AttackMotion`, `attackId: string` (boş = hepsi), `comboStep: int` (-1 = hepsi), `clip: AnimationClip`, `speed: float` (ek çarpan), `impactNormalized: float [0.05, 0.95]` (klipte darbe anı, varsayılan 0.45)
- `reactions: List<ReactionAnimationEntry>` → `reaction: ClashReaction`, `clip`, `speed`, `proceduralBlend [0,1]` (0.35)
- Seçim puanı (`Score`, `:101-125`): aynı motion 100 / yakın motion `Nearness` (`:128-157`); `attackId` doluysa eşleşmeli (+50) yoksa elenir; `comboStep >= 0` ise eşleşmeli (+20). Eşit puanlarda `variant` ile sırayla.

Mevcut durum: `heroSets: []`, yalnız `defaultHeroSet` → `HeroSet_Default.asset` (3 klip: motion 1/2/3, impact 0.41/0.49/0.55) (`Resources/CombatAnimationLibrary.asset:15-18`, `ScriptableObjects/Animations/Combat/HeroSet_Default.asset:16-35`). Yani bugün **her silah türü aynı üç klibi** oynatıyor.

### 3.3 Klip ad kuralı ve kurulum menüsü — DOĞRULANDI
`Scripts/Editor/CombatAnimationSetup.cs` (menü `TempoBlade/Animasyon/Dovus Animasyon Kutuphanesini Kur`, `:65`); belge `Docs/design/animasyon-altyapisi.md:35-52`.
- Klasör: `Art/Animations/Hero/` (kahraman), `Art/Animations/Enemies/` (`:29-30`). Setler `ScriptableObjects/Animations/Combat/HeroSet_<Tür>.asset` (`:31, :109`).
- Ad: `Hero_[Tür_]Hareket[N][_ek]` ve `Hero_[Tür_]Clash_Tepki`. `Tür` = `WeaponType` enum adı (Enum.TryParse, büyük/küçük harf duyarsız; `WarHammer`, `DualSwords` da geçerli ama belge listesinde yok). Hareket jetonları: `RTL|RightToLeft, LTR|LeftToRight, Overhead, Rising, Thrust, Spin, Slam, Bash, Lunge, Cast, Shot` (`:34-41`); sondaki rakam atılır. Hareketten sonraki parçalar `attackId` olur (`:218`).
- Eski adlar `Hero_Slash1/2/3` = RTL 0.41 / LTR 0.49 / Overhead 0.55 (`:44-50`).
- Tür seti = türe özgü klipler + varsayılan (türsüz) klipler (`:106-113`).
- **Tuzak 1:** Menü her çalıştığında set `attacks/reactions` listesini **klasörden yeniden kurar** (`BuildSet`, `:224-269`). Klasörde olmayan, elle/araçla eklenmiş giriş silinir; yalnız aynı klip için `speed`, `impactNormalized`, `comboStep` korunur. Yeni klibin `impactNormalized`'i ad kuralından gelmez → **0.45 varsayılan** (legacy adlar hariç). Bir dış araç darbe anını menüden sonra yazmalı ya da menüye ölçülen değeri verecek bir yol eklenmeli.
- **Tuzak 2:** `heroSets` bağlaması yalnız türe özgü klip varsa oluşur; kural ihlali olan dosya sessizce atlanır (log'a yazılır, `:153-155`).
- Menü onay ister, Undo kaydeder, `AssetDatabase.SaveAssets()` çağırır, sahneye dokunmaz (`:83-88, :98-100, :151-152`).

### 3.4 Tür düzeyi ↔ bireysel silah düzeyi — DOĞRULANDI + öneri
- **Bugün bireysel silah klip ayrımı YOK.** Seçim anahtarı yalnız `WeaponType` + `motion` + `comboStep` (`HeroAnimatorDriver.cs:278-279`). `WeaponSO`'da klip/set/prefab/socket alanı yok (`WeaponSO.cs:11-81`); kod tabanında `WeaponSocket/weaponPrefab/GripProfile` geçmiyor (grep). Tasarım bunu ürün şartı sayıyor: "Ortak karakter → tür seti → bireysel silah override/ek hareket → özel yetenek/Vurgu/Yemin/Mitik/İmza" (`combat-v3-tasarim.md:275`) ve modüler socket/Grip Profile (`:273`).
- **Hazır ama kullanılmayan kanca:** `AttackAnimationEntry.attackId` +50 puanlı özgül filtre. Kahraman sürücüsü `attackId = null` geçtiği için `attackId`'li kahraman girişi **hiç seçilmez** (`CombatAnimationSetSO.cs:112-116`). Kurulum menüsü `Hero_Katana_RTL_<ek>` dosyasından zaten `attackId = "<ek>"` üretiyor (`CombatAnimationSetup.cs:218`).

**En az müdahale önerisi (VARSAYIM, derlenmedi):**
1. `WeaponSO`'ya sona yeni alan: `public string animationKey;` (boş = yalnız tür seti). Ad `weaponName`'den ayrı, çünkü `weaponName` kayıt anahtarı ve boşluk içeriyor ("Starting Weapon", `Weapon_Starter.asset:15`).
2. `HeroAnimatorDriver.HandleAttack` (`:279`): `null` yerine `combat.currentWeapon?.animationKey` geç. `Score` mantığı gereği anahtarlı giriş +50 ile kazanır, anahtarsız girişler yedek kalır; başka bir değişiklik gerekmez.
3. Dosya adı: `Hero_<Tür>_<Hareket>[N]_<animationKey>.fbx` → mevcut menü değiştirilmeden doğru sete, doğru `attackId` ile girer.
4. İsteğe bağlı ikinci kademe: `WeaponSO.animationSetOverride: CombatAnimationSetSO` (tamamen ayrı set; sürücü önce bunu, bulamazsa tür setini arar). Tepki klipleri (`FindReaction`, `HeroAnimatorDriver.cs:179-183`) ve `ClashRule` de bugün yalnız tür bazlı; bireysel tepki gerekirse aynı anahtar `ClashRule`'a eklenmeli.
- Ayrıca `PlayerAttackFeedbackData.weaponType` ham alan olduğundan `weaponType = Unknown` bir silah `defaultHeroSet`'e düşer; yeni silahta tür alanı zorunlu.

### 3.5 Mevcut klip envanteri — DOĞRULANDI
`Art/Animations/Hero/`: `Hero_Slash1/2/3`, `Hero_Idle1-3`, `Hero_Run`, `Hero_Dodge`, `Hero_Parry`, `Hero_Hit`, `Hero_Death`, `Hero.controller`. Thrust/Spin/Slam/Rising/Cast/Shot klibi yok; `Art/Animations/Enemies/` klasörü görülmedi (menü isteğe bağlı sayıyor). Controller parametreleri: `Speed, AttackIndex, AttackSpeed, Attack, Parry, Dodge, Hit, IdleVariant, IdleVariantIndex, Dead` (`HeroAnimatorDriver.cs:12-13, 38-47`). Klipler Humanoid; avatar kopyalama Mixamo kök adı yüzünden çalışmıyor, her klip kendi avatarını oluşturur (TempoBlade/CLAUDE.md "Kahraman hattı").

---

## 4. Animasyon hızı ↔ mekanik süre — DOĞRULANDI

**Yetkili olan mekanik süredir.** Klip yalnız darbe anına hizalanır, toplam uzunluğu değil.
- `impactTime` = `(lane.ActiveStart − now) + sweepDuration × 0.5` = hazırlık + 0.07 (`PlayerCombat.cs:641, 1826-1827`). Yani klibin darbe karesi etkin evrenin **ortasına** denk getirilir.
- Klip hızı: `speed = clamp(clip.length × impactNormalized / clamp(impactTime, 0.04, 0.40) × entry.speed, 0.75, 8)` (`HeroAnimatorDriver.cs:283-289`). Kıstırma devreye girerse hizalama bozulur: hazırlığı 0.40 sn'den uzun adımlarda (ör. Büyük Kılıç taahhütlü adım ~0.37+0.07) ve klip doğal darbe anı çok kısaysa (0.75 alt sınırı) darbe karesi kayar.
- Klip `exit = 0.82` normalize noktasında Controller'a geri karışır; sonraki saldırı geldiğinde çapraz geçiş yapılır (`CombatAnimationPlayer.cs:97-117`). Takip/toparlanma süresi klibin kalanına **uydurulmaz**; klip toparlanmadan önce biterse idle/koşuya döner, sonra biterse sonraki saldırı keser.
- Controller yedeği: `AttackSpeed = clamp(attackClipSeconds(0.9) × 0.45 / impactTime, 0.75, 4)` (`:295-298`).
- `data.duration` (`CalculateComboStepActionDuration`, `PlayerCombat.cs:1900-1920`) eski kilit süresidir (windup + 0.18), gerçek `ActionSpec.Total` değildir; yalnız `impactTime` yoksa yedek tahmin.
- Tasarım ilkesi: "Merkezi mekanik saat kaynak gerçeğidir; animasyon olayı fazladan hasar/ödül üretmez" (`combat-v3-tasarim.md:281`). Animation Event kullanan bir kod yolu görülmedi.

**Asset Studio sonucu (VARSAYIM):** Üretilen her saldırı klibi için ölçülmesi gereken iki sayı: `impactNormalized` (darbe karesi / klip uzunluğu) ve doğal darbe süresi. Hedef: `clip.length × impactNormalized` ≈ tür `impactLead + windupTime×windupMultiplier + 0.07` × (0.75…2 bandı), ki hız kıstırmaya girmesin. Klibin darbe sonrası kısmı ≈ `active + recovery×followThroughEnd01` görsel takibini taşımalı.

---

## 5. Nadirlik — DOĞRULANDI
- `Scripts/Progression/WeaponRarity.cs:5-12`: `WeaponRarity { Normal=0, Nadir=1, Destansi=2, Efsanevi=3, Mitik=4 }`; görünen adlar Normal/Nadir/Destansı/Efsanevi/Mitik (`:83-93`).
- Seviye tavanı 2/5/8/11/15, taban 0/2/5/8/11 (`:21-44`); katman adı Çelik/Akort/Ses/Yemin/Açlık (`:96-106`).
- **Saklama yeri:** silah asset'inde değil, kayıtta `WeaponProgressionEntry.rarity` (string anahtar) (`Progression/WeaponProgressionService.cs:53, 190`); okuma `WeaponProgressionService.GetWeaponRarity(weapon.weaponName)` (`Player/WeaponUpgradeResolver.cs:133`). Anahtar `weaponName` → yeni silahın `weaponName`'i değişmez kimliktir.
- Nadirliğe bağlı içerik: `WeaponKitSO` (Akort/Ses/Yetenek/Mitik metinleri, `parameters`, `oaths`; `ScriptableObjects_Data/WeaponKitSO.cs:27-67`), `ComboPattern.requiredRarity` (`Combat/Olcu/ComboPattern.cs:21-22`).
- Ayrı ama aynı adlı: `ItemRarity` (`ScriptableObjects_Data/Items/ItemSO.cs:14-21`). Farklı: `RunRewardRarity { Common, Uncommon, Rare, Epic }` (`Progression/RunRewardSkeleton.cs:13-19`).
- Görsel kanca: nadirliğe göre görünüm değiştiren kod yolu görülmedi (VARSAYIM: kontrol edilen dosyalarda yok; tam tarama yapılmadı).

---

## 6. Dış aracın (JSON manifest → Editor script) üretmesi gerekenler

### 6.1 Asset listesi
| # | Asset | Konum (mevcut düzen) | Not |
|---|---|---|---|
| 1 | `WeaponSO` | `ScriptableObjects/Weapons/Weapon_<Ad>.asset` | combo adımları içine gömülü |
| 2 | `WeaponDatabase.weapons[]`'a ekleme | `WeaponDatabase.asset:15-18` | dükkân/demirci/istatistik listesi buradan (`WeaponDatabase.cs`) |
| 3 | (ops.) `WeaponKitSO` | `WeaponSO.kit` | nadirlik katmanları |
| 4 | (ops.) `FinisherSO` | `WeaponSO.finisher` | boşsa `GetFallbackFinisher` (`WeaponCombatDefinitions.cs:483-558`) |
| 5 | FBX klipler | `Art/Animations/Hero/Hero_<Tür>_<Hareket>[N][_<animationKey>].fbx` | Humanoid; `HeroAnimationImporter` klasörü otomatik alır |
| 6 | `CombatAnimationSetSO` + kütüphane bağlaması | menü üretir (`HeroSet_<Tür>.asset`) | araç menüyü değil aynı mantığı çağırmalı; sonra `impactNormalized` yazmalı |
| 7 | (ops.) `ClashRule` | `CombatAnimationLibrary.asset` `clashRules` | menü korur, dokunmaz |
| 8 | (gelecek) silah prefab/socket | — | bugün sözleşme yok; kılıç `Hero_Sword` olarak modele gömülü |

### 6.2 `WeaponSO` YAML alanları (gerçek dosyadan) — DOĞRULANDI
Script GUID `8013466e3b90954469c6dbeb41db26a3` (`ScriptableObjects/Weapons/Weapon_Starter.asset:12`). Örnek, `Weapon_Dagger.asset:15-60` sadeleştirilmiş:
```yaml
  m_Name: Weapon_Dagger
  m_EditorClassIdentifier: Assembly-CSharp::WeaponSO
  weaponName: Combo Dagger          # kayıt anahtarı, değiştirilmez
  displayNameTr: ...
  description: ...
  icon: {fileID: ..., guid: ..., type: 3}
  weaponType: 2                     # DualBlades
  damage: 35
  attackRate: 0.2
  range: 0.55
  attackOffset: 1
  comboSteps:
  - type: 0                         # Normal
    damageMultiplier: 1
    stabilityDamageMultiplier: 1
    rangeBonus: 0
    motion: 0                       # Auto
    windupTime: 0
    cooldownAfter: 0.15
    comboWindow: 0.6
    isUninterruptible: 0
    hitCount: 0
    timeBetweenHits: 0
    dashSpeed: 0
    dashDuration: 0
  - type: 1                         # MultiHit
    damageMultiplier: 2.2
    windupTime: 0.4
    isUninterruptible: 1
    hitCount: 5
    timeBetweenHits: 0.07
  - type: 2                         # DashStrike
    dashSpeed: 16
    dashDuration: 0.22
  tempoIdentity: 1
  attackRhythmProfile: {overrideDefaultProfile: 0, profileName: Balanced, cooldownMultiplier: 1, windupMultiplier: 1, comboWindowMultiplier: 1}
  rangeProfile: {overrideDefaultProfile: 0, profileName: Standard, rangeMultiplier: 1, attackOffsetBonus: 0, arcDegrees: 0}
  staggerProfile / stabilityProfile / recoveryProfile / tempoGainStyle / riskProfile: ...
  price: ...
  damagePerLevel / speedPerLevel / rangePerLevel / upgradeCosts / successRates: ...
  upgradeScalingData / milestoneUpgradeData / upgradeProgression: ...
  finisher: {fileID: 0}
  patterns: []
  olcuTiming: {overrideDefault: 0, maxGap: 0.9, restOpen: 0.12, restWindow: 0.45}
  kit: {fileID: 11400000, guid: 5126719e5ee5501488a5f3b177dc91ad, type: 2}
```
**Dikkat (DOĞRULANDI):** Üç mevcut silah asset'inin hiçbirinde V3 alanları (`motionProfileV3`, `activeTime`, `recoveryTime`, `committed`, `overrideMotionV3`, `motionV3`, `prepTurnDegreesPerSecondV3`) serileştirilmemiş (grep sayısı 0). Unity yüklerken kod varsayılanını verir; elle YAML yazan bir araç bu alanları eksik bıraksa da çalışır ama **adları doğru yazmalı**. Öneri (VARSAYIM): YAML'ı elle yazma; Editor script `ScriptableObject.CreateInstance<WeaponSO>()` + `AssetDatabase.CreateAsset` + Undo ile kursun (proje kuralı `unity-editor-safe-setup`).

Enum int'leri: `AttackMotion` Auto0 RTL1 LTR2 Overhead3 Rising4 Thrust5 Spin6 Slam7 Bash8 Lunge9 Cast10 Shot11 (`Combat/AttackMotion.cs:9-35`); `ClashReaction` None0 RecoilBack1 RecoilLeft2 RecoilRight3 BladeDown4 BladeUp5 Bind6 FollowThrough7 Stagger8 (`CombatAnimationSetSO.cs:6-25`); `TempoIdentity` Balanced0 Rusher1 Heavy2 (`WeaponSO.cs:198-203`).

### 6.3 `CombatAnimationSetSO` YAML — DOĞRULANDI
Script GUID `1d6b7fc5fd644154aaa3f7f04fe998c3` (`HeroSet_Default.asset:12`):
```yaml
  label: 'Kahraman: varsayilan (tek elli kilic klipleri)'
  attacks:
  - motion: 1
    attackId:
    comboStep: -1
    clip: {fileID: -203655887218126122, guid: 752d149b451fde74db70db176a62f43e, type: 3}
    speed: 1
    impactNormalized: 0.41
  reactions: []
```
Kütüphane script GUID `fc0e4d34060f6214c9209b66458d425f`; `heroSets` elemanı `{weaponType: <int>, set: {fileID: 11400000, guid: <set guid>, type: 2}}`. `WeaponDatabase` script GUID `6a490d8c6ef17f343b3a1abf12d9fcb2`.

### 6.4 Önerilen manifest çekirdeği (VARSAYIM)
```json
{
  "weaponName": "Astral_Katana_01", "displayNameTr": "...", "weaponType": "Katana",
  "animationKey": "astralkatana01",
  "damage": 18, "attackRate": 0.45, "range": 1.0, "attackOffset": 1.0,
  "rangeProfile": {"arcDegrees": 0},
  "comboSteps": [
    {"type": "Normal", "motion": "SlashRightToLeft", "damageMultiplier": 1.0,
     "windupTime": 0.03, "cooldownAfter": 0.32, "comboWindow": 0.7,
     "activeTime": 0, "recoveryTime": 0, "committed": false,
     "clip": {"file": "Hero_Katana_RTL_astralkatana01.fbx", "impactNormalized": 0.43, "speed": 1.0}}
  ],
  "rarityKit": null, "finisher": null
}
```
Doğrulama kuralları (araç tarafında): `weaponType != Unknown`; her `motion` için hedef sette klip var ya da `Nearness` > 0 yedek; `impactNormalized ∈ [0.05, 0.95]`; hesaplanan `impactTime ∈ [0.04, 0.40]`; hız `∈ [0.75, 8]`; son adım `comboWindow = 0`; MultiHit'te `hitCount ≥ 1`.

---

## 7. Kavramlar ve görsel kancalar

Genel ilke (DOĞRULANDI, TempoBlade/CLAUDE.md "Yöneticiler ve olaylar"): görsel davranış oynanış olaylarına/olgularına bağlanır; görsel kod oynanışı değiştirmez. Olgu yayını `CombatCore.Facts` / `CombatCore.AddFactListener` (`HeroAnimatorDriver.cs:85`). `CombatFactKind` listesi `Combat/Core/CombatFact.cs:5-...`.

| Kavram | Tanım (kaynak) | Mekanik sayılar | Görsel kanca (olay/olgu) |
|---|---|---|---|
| **Parry** | Sağ tık, fare yönlü sektör, başarıya bağlı bekleme (`combat-v3-tasarim.md:66-68, 86-96`; `ActionKind.Parry=3`) | hazırlık 0.03, pencere 0.18, Perfect 0.08, yarı açı İnsan 55° × silah ParryArc× (`CombatCoreRules.cs:163-170`); bekleme whiff .75 / yanlış yön .60 / normal .18 / Perfect .04 | `ParrySystem.OnParryStarted(Vector2)`, `OnParrySuccess(bool)`, `OnParryResolved(ParryEventData)`, `OnWindowNormalized` (`ParrySystem.cs:141-146`); `OnParryFail` (sürücü `BladeDown` pozu, `HeroAnimatorDriver.cs:115-119`); olgular `Parry=30`, `PerfectParry=31`, `ParryWhiffed=60`, `ParryWrongDirection=61`; düşman tarafı `AttackBlocked=62` (RecoilBack), `AttackParriedByEnemy=63` (BladeUp), `AttackPerfectParriedByEnemy=64` (Stagger) (`HeroAnimatorDriver.cs:144-155`). Parry klibi tek: Controller `Parry` tetiği (yönlü varyasyon yok). |
| **Clash** | İki saldırının fiziksel temas penceresi çakışması, 5 bant (`tasarim:104-118`) | `ClashBand { Crushed=-1, Lost=0, Even=1, Won=2, Overwhelm=3 }` (`Combat/Core/CombatMath.cs:4-16`); ağırlık tablosu 1.2'de | `BladeClash.OnClash`, `OnClashResolved(GameObject, EnemyBase, Vector2 point, ClashBand)` (`Combat/BladeClash.cs:102-104`); `ClashChoreography.Resolve` → `ClashOutcome{playerReaction, enemyReaction, playerClip, enemyClip, intensity}` (`ClashChoreography.cs:4-75`); olgular `ClashWon=34, ClashOverwhelm=35, ClashEven=36, ClashLost=52, ClashCrushed=65` |
| **Dash** | Shift; başlangıç / sınırlı dokunulmazlık / çıkış (`tasarim:138`; `ActionKind.Dash=2`) | `dashStartupSeconds` 0.02, `dashInvulnerabilitySecondsV3` 0.16, `dashCooldown` 0.45, `dashRecovery` 0.06 (`CombatCoreRules.cs:115, 124, 231-235`); Dash+saldırı = profilin `dashAttack` adımı | `PlayerController.OnDodgeStarted(Vector2)`, `OnDodgeEnded` (`PlayerController.cs:107-109`); sürücü Controller `Dodge` tetiği + hız ≥ 9'da camgöbeği→mor `TrailRenderer` (`HeroAnimatorDriver.cs:33-36, 226-264`); olgular `Dodge=32`, `LastMomentDodge=33` (Perfect Dash), `AreaDodge=84`, `DodgeCounterHit=20` |
| **Kanlı Kabul** | İblis'in sağ tık karşılığı; normal = kısmi engel + dönüşüm, Perfect = can hasarı yok (`tasarim:214`; `ActionKind.BloodAccept=4`) | yarı açı 45°, hazırlık 0.08, normal alınan hasar 0.5, dönüşüm 0.6, Perfect 0, Perfect bekleme 0.05 (`CombatCoreRules.cs:116-117, 170, 203-207`) | `HeroFormController.OnFormAction(HeroFormAction)` → `BloodAcceptStarted, BloodAbsorbed, Riposte, NearMiss, BloodBurst` (`Player/HeroFormController.cs:12-25`); olgular `BloodAccept=37`, `BloodAcceptFailed=53` (sürücü Stagger pozu), `BloodCounterHit=21`. Özel klip yok. |
| **Kanlı Duruş / Gard** | Sağ tık tutma (`ActionKind.Guard=7`, `hold`) | kapasite 100, maliyet 18/28/50, hareket ×0.40; Duruş hasar azaltma 0.55 (`CombatCoreRules.cs:182-211`) | `PlayerActionDriver.OnGuardChanged(bool)` (sürücü `Parry` pozu), olgular `Guarded`, `PlayerGuardBroken=66` (`HeroAnimatorDriver.cs:105-142`) |
| **Vurgu** | Ölçü kalıbının son notası = özel saldırı (`tasarim:240-244`) | `ComboPattern {id, displayName, notes, requiredWeaponLevel, requiredRarity, accent}`, `ComboAccent {damageMultiplier 1.5, stabilityMultiplier, rangeBonus, motion, breaksGuard, tempoGain}` (`Combat/Olcu/ComboPattern.cs:3-24`); `WeaponSO.patterns`, boşsa `OlcuDefaults` | `ComboAccent.motion` adımın `motion`'ını ezer (`PlayerCombat.cs:1685-1688`) → klip seçimi değişir; `PlayerAttackFeedbackData.isAccent`; olgular `AccentLanded=13`, `PatternCompleted=70`, `HardPatternCompleted=71`, `PatternBroken=56`. **Sürücü `isAccent`'i klip seçiminde kullanmıyor** → özgün Vurgu animasyonu (tasarım şartı, `tasarim:244, 288`) için kanca eksik. |
| **Nabız** | 3–8 yuvalı jeton halkası, İnsan/İblis Kalbi (`tasarim:246-250`) | `PulseTokenLibrarySO` (Resources/PulseTokenLibrary) | olgular `PulseOverlap=72`, `PulseFullTurn=73`, `HeartTriggered=74` (`CombatFact.cs:74-76`). Animasyona bağlı kod görülmedi. |
| **Tempo** | 0–100; T0–T3 eşikleri 40/70/90 (TempoBlade/CLAUDE.md); T4 yalnız Taşkın (`tasarim:230-238`) | `TempoManager.TempoTier { T0, T1, T2, T3 }` (`Managers/TempoManager.cs:9`) | `TempoManager.OnTempoChanged(float)`, `OnTierChanged(TempoTier)` (`:56-57`), `OnOverflowStateChanged` (`:84`); `TempoEmissionDriver` parlayan yuvaları (`Hero_Horn/Blade/Trim/Eye`) kademeye bağlar (`VFX/Visual3D/TempoEmissionDriver.cs:46, 91-95`); olgular `TierUp=75, TierDown=76, TierCrash=77, PeakHeld=78`. Tasarım: Tempo arttıkça yalnız hız değil poz/geçiş kalitesi değişmeli (`tasarim:287`) — kodda klip seçimine Tempo girmiyor. |
| **İnsan / İblis formu** | `TempoBladeForm { None, Human, Demon }` (`Core/HeroForm.cs:8-13`), kalıcı kayıtta (`SaveData.heroForm`) | form ayarları `HeroFormTuningSO` (`HeroFormTuning.Active`); İblis `endlessCombo` (`PlayerCombat.cs:924-930`) | `HeroFormState.OnFormChanged(eski, yeni)` (`Core/HeroForm.cs:24`); `HeroFormController.OnFormAction`. Klip setine form girdisi **yok** (tasarım: "İnsan ekonomik/zarif, İblis vahşi ve bedensel", `tasarim:287`). İblis Eli (`DemonHand`) form silahıdır. |
| **Başkalaşım** | İblis form kimliği, fiziksel dönüşüm (`tasarim:220, 286`; perk I22-I26) | `HeroMutationPlaceholder.Show(int dominant, int stage, int secondary, float reachAdd, bool prime)`; aile 1 Kemik Kabuk, 2 Yırtıcı Uzuvlar, 3 Gölge Damarları; stage 0–3 (`VFX/Visual3D/HeroMutationPlaceholder.cs:3-40`) | Yer tutucu ilkel parçalar kemiklere bağlanır; Yırtıcı pençe boyu gerçek erişim ekiyle (`reachAdd`) ölçeklenir, hasar yetkisi yine prosedürel yaydadır. Gerçek model "sonraki sanat dalgasının işi". |

---

## 8. Riskler ve açık uçlar (özet)
1. `impactLead` tür sabiti; bireysel silah ezemez → farklı ağırlık hissi isteyen bireysel silah için `WeaponSO`'ya alan eklemek gerekir (DOĞRULANDI eksiklik).
2. Kurulum menüsü set listelerini klasörden yeniden kurar; araç doğrudan set'e yazarsa sonraki menü çalışması siler (DOĞRULANDI).
3. Hız kıstırmaları (impactTime 0.04–0.40, hız 0.75–8) ağır/uzun hazırlıklı adımlarda darbe karesini kaydırır (DOĞRULANDI formül; oyunda gözlenmedi).
4. Klip uzunluğu toparlanmaya uydurulmaz; `exit 0.82` sabit (DOĞRULANDI).
5. Silah görseli modele gömülü (`Hero_Sword`); socket/Grip Profile/silah prefab sözleşmesi yok (DOĞRULANDI) → Asset Studio'nun "yeni silah modeli" çıktısının bağlanacağı yer henüz tasarlanmalı.
6. `Unknown` türlü silah hem animasyonda (`defaultHeroSet`) hem kombo/profillerde Kılıç'a düşer (DOĞRULANDI).
7. Vurgu, form, Tempo kademesi klip seçimini etkilemiyor; tasarım bunu istiyor (DOĞRULANDI boşluk).
8. `animasyon-altyapisi.md:46` silah listesi `WarHammer`, `DualSwords`'ü saymıyor; kod kabul ediyor (DOĞRULANDI belge eskiliği).
9. Altyapının kendisi "Unity'de oynanarak denenmedi" (`animasyon-altyapisi.md:84-86`).

Çalıştırılmayanlar: Unity Editor, Play Mode, `Tools/compile-check.sh`, harness'lar. Önerilen kod değişiklikleri derlenmedi.
