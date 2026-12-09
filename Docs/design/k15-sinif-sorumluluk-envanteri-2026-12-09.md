# K15 ve K11: Sınıf sorumluluk envanteri (2026-12-09)

Durum: salt okunur envanter. Bu bir refactoring planı ya da hata düzeltmesi değildir; geniş refactoring önerilmez. Kod değiştirilmedi, Unity ve harness çalıştırılmadı.

Dayanak: depo HEAD `d72a6a62`. Satır sayıları `wc -l` (git'te izlenen `Assets/_Project/Scripts/**/*.cs`). "Public üye" = satır başı `public` ile başlayan satır sayısı (grep, yaklaşık; iç içe tür, alan ve özellikler dahil, yorumlar hariç değil). "Kullanan dosya" = `git grep -lw <ad>` (tür adı, kendi dosyaları hariç; ad sözcüğü geçen her dosya, yorum dahil: üst sınır). "Saf test" = `Tools/OverhaulHarness/run.sh` ya da `Tools/OmurgaHarness/run.sh` `SRC` listesinde dosya adı var mı.

Etiket: KANIT = dosya:satır. "şüphe (doğrulanmadı)" = hata iddiası değil, bakılması gereken yer.

Not: önce bütün dosya adları dosya adından sınıfa eşlendi. Birden çok tür taşıyan dosyalar (EnemyBrainCore, AttackPressure, StrikeFairness, CombatCoreRules, GuardRules.Specs, EdgeRules) için tür adı listesi verildi; "kullanan dosya" sütunu onlar için `-` bırakıldı (tek bir sınıf adı yok).

## 1. Runtime (Editor hariç) en büyük 20 dosya

| # | Dosya | Satır | Public | Kullanan dosya | Saf test (harness SRC) |
|---|---|---|---|---|---|
| 1 | `Player/PlayerCombat.cs` | 2391 | 189 | 143 | Hayır |
| 2 | `Enemy/Brain/EnemyBrain.cs` | 1955 | 49 | 53 | Hayır (SRC'de `EnemyBrainCore.cs` var, `EnemyBrain.cs` yok) |
| 3 | `AstralSlice/SlicePerfProbe.cs` | 1897 | 4 | 1 | Hayır |
| 4 | `UI/SkillTree/SkillTreePanel.cs` | 1867 | 13 | 4 | Hayır (`SealLayout`, `SkillTreeUiText` ayrı saf) |
| 5 | `Enemy/Brain/EnemyBrainCore.cs` | 1286 | 178 | - (18 tür) | Evet (Overhaul) |
| 6 | `Enemy/EnemyBoss.Moves.cs` | 1213 | 7 | 24 | Hayır |
| 7 | `Enemy/EnemyBase.cs` | 1183 | 67 | 162 | Hayır |
| 8 | `Enemy/Brain/EnemyMoveLibrary.cs` | 1164 | 44 | 28 | Evet (Overhaul) |
| 9 | `Progression/SkillTree/Runtime/Perks/GuardRules.Specs.cs` | 1116 | 212 | - (24 tür) | Evet (Overhaul) |
| 10 | `Combat/Core/CombatCoreRules.cs` | 1002 | 355 | 14 | Evet (Overhaul) |
| 11 | `Enemy/Brain/AttackPressure.cs` | 980 | 101 | 4 (AttackPressure) | Evet (Overhaul) |
| 12 | `Progression/SkillTree/Runtime/Perks/EdgeRules.cs` | 969 | 222 | - (24 tür) | Evet (Overhaul) |
| 13 | `Player/PlayerController.cs` | 946 | 56 | 52 | Hayır |
| 14 | `Progression/SkillTree/Runtime/PerkHooks.cs` | 897 | 70 | 52 (PerkHooks) | Hayır (`PerkRules`, `PerkTriggers` ayrı saf) |
| 15 | `VFX/Astral/AstralVfxDirector.cs` | 890 | 46 | 10 | Hayır |
| 16 | `Enemy/Brain/StrikeFairness.cs` | 877 | 100 | 3 (StrikeFairness yok; `StrikeSchedule` vb.) | Evet (Overhaul) |
| 17 | `Combat/ThreatBridge.cs` | 804 | 49 | 70 | Hayır (`ThreatLedger.cs` saf) |
| 18 | `VFX/Visual3D/ProjectileVisual3D.cs` | 799 | 22 | 2 | Hayır |
| 19 | `Combat/ParrySystem.cs` | 788 | 41 | 42 | Hayır |
| 20 | `UI/TempoPedia/TempoPediaPanel.cs` | 787 | 18 | 3 | Hayır (`TempoPediaRules`, `Catalog` ayrı saf) |

Partial parçalar: `EnemyBoss` = `EnemyBoss.cs` (365) + `EnemyBoss.Moves.cs` (1213) + `EnemyBoss.Script.cs` (191) + `Ors/EnemyBoss.Anvil.cs` (207) = 1976 satır. `SlicePerfProbe` partial; ikinci parça `AstralSlice/SlicePerfFixed.cs` (770). `GuardRules` = `GuardRules.cs` + `GuardRules.Specs.cs`. `EdgeRules` = `EdgeRules.cs` + `.Cadence2.cs` + `.Demon2.cs` + `.Overdrive2.cs`. Diğer 15 dosya tek parça.

## 2. Sorumluluk ve bağımlılık (her dosya)

Sorumluluk maddeleri yöntem adlarından ve dosya içi bölümlerden çıkarıldı (tam okuma yapılmadı: SINIR). "Başlıca bağımlılık" `PlayerCombat.cs` için `X.` önek sayımıyla ölçüldü; diğerleri dosyada geçen yönetici adlarından.

### 2.1 PlayerCombat (2391 satır)
- Sorumluluklar: kombo adımı ve saldırı çalıştırma (`UpdateAttackRun`, `PerformRunHit`, `GetComboSteps`); vuruş çözümleme ve hasar hesabı (`GetEffectiveDamage`, `GetFormBaseHitDamage`); gelen hasar, sağlık, ölüm (`TakeDamage`, `Stun`, `DeathCleanupRoutine`, `AddIncomingDamageModifier`); bıçak süpürmesi ve kılıç çarpışma cezası (`EnsureBladeSweep`, `ApplyClashLossPunish`, `NotifyBladeClash`); olgu aboneliği (`CombatCore.AddFactListener(HandleFact)`); sağlık arayüzü (`UpdateHealthUI`); Finisher/infaz (`finisherController`, `SetFinisherDamageImmune`).
- Bağımlılık (önek sayısı): `CombatCore` 76, `PerkHooks` 18, `TempoManager` 17, `ThreatBridge` 16, `GameManager` 6, `AudioManager` 6, `RunManager` 3, `SaveManager` 2, `DamagePopupManager` 2, `SkillTreeManager` 1.
- Arayüzler: `IDamageable`, `ICombatTarget`.

### 2.2 EnemyBrain (1955)
- Sorumluluklar: ortak durum makinesi ve hamle seçimi (`ForcedNextMove`, `FindMove`, `RequestImmediateDecision`); hazırlık/toparlanma kancaları (`OnMovePrepare`, `OnMoveRecover`, `OnSwingResult`); savunma okuma ve tepki (`NotifyPlayerDefended`, `OnPlayerAttackObserved`, `ShowDefenseReady`, `NotifyStrikeDefended`); çarpışma zinciri (`OnClashChainCut`, `ApplyClashChainCut`); gard kırılma (`OnGuardBrokenReaction`, `LowerMoveGuard`); konumlanma (`HoldForCorner`, `WaitingPosition`, `FollowRally`); tehdit bütçesi (`BudgetAllowsNow`); ölüm animasyonu başlangıcı.
- Bağımlılık: `EnemyBase` (taban sınıf), `CombatDirector`, `EnemyDefenseController`, `UtilityBrain`/`ThreatBudget` (EnemyBrainCore'da), `StrikeFairness`, `AttackPressure`, `ThreatBridge`.

### 2.3 SlicePerfProbe (1897) ve SlicePerfFixed (770)
- Sorumluluklar: performans ve görüntü ölçüm sondası (kamera yerleşimi `CameraSettle`, `Silhouette`, `Opacity`, tekrar uyarıları `WarnRepeats`, sonuçlandırma ve çıkış `Application.Quit`: `SlicePerfProbe.cs:96,131,190`). Oyun mantığı değil; ölçüm aracı.
- Bağımlılık: Astral sahne kökü, kamera, oyuncu. Public üye 4.

### 2.4 SkillTreePanel (1867)
- Sorumluluklar: çalışma anında UI kurma (`BuildCard`, `BuildSelector`, `MakeButton`, `PlaceTop`); mühür açma ve düğüm gezinme (`OpenSeal`, `NavigateNode`); favoriler (`ToggleFavourite`, `LoadFavourites`); plan çubuğu ve yeniden dağıtım (`RefreshPlanBar`, `OpenRespec`); durum açıklaması ve renk (`StateExplanation`, `StateColor`); sürükleme (`OnViewportDrag`); Esc yönlendirme (`HandleEscape`); sahne değişimi (`HandleSceneChanged`).
- Bağımlılık: `SkillTreeManager`, `EscapeRouter`, `ModalUIManager`, `SealLayout`, `PerkGlyphSeed`, `SkillTreeUiText`.

### 2.5 EnemyBrainCore (1286): tek dosyada 18 saf tür
- Türler: `EncounterObserver`, `SummonPlacement`, `BrainContext`, `UtilityBrain`, `EnemyBrainState`, `BrainTransition`, `EnemyStateMachine`, `ThreatBudget`, `GuardMeter`, `BreakLimiter`, `EscapeLanes`, `EnemyMoveSpeedRules`, `EnemyReactionRules`, `AimTurnBudget`, `SweepContact`, `ForcedSequenceClock`, `EchoLineRules`, `SummonCapRules`.
- Sorumluluk: düşman karar çekirdeği (durum makinesi, puanlama, bütçe, gard ölçeri). Unity'siz: Overhaul harness SRC'sinde.

### 2.6 EnemyBoss (partial, toplam 1976)
- Parçalar: `EnemyBoss.cs` çekirdek (profil, faz); `EnemyBoss.Moves.cs` hamle kurulumu (`BuildBossMoves`, `FireFan`, `StrikeArea`, `BeginShadowPass`, `CollectStrikeSteps`, `TryProfileIntercept`, `SummonsAllowed`); `EnemyBoss.Script.cs` (senaryo/sahne akışı); `Ors/EnemyBoss.Anvil.cs` (Örs boss).
- Bağımlılık: `EnemyBrain`, `CombatCore.Rules.boss` (`EnemyBoss.cs:86`), boss kuralları (`BossCombat`, `BossSetPieceRules`).
- Saf kısım: `Enemy/Brain/BossCombat.cs` ve `Enemy/Bosses/*Rules.cs` Omurga/Overhaul SRC'de; `EnemyBoss` sınıfının kendisi değil.

### 2.7 EnemyBase (1183)
- Sorumluluklar: hasar çözümleme (`ResolveIncomingDamage`, `OnHitResolved`); sersemleme ve gard kırılma (`OnStunApplied`, `CancelStunTimer`, `HandleDefenseBrokenEnded`); ölüm ve ödül (`Die`, `SetSuppressDeathRewards`); elit profili (`ApplyEliteProfile`, `PlayEliteCue`, `GetEliteMoveSpeedMultiplier`); saldırı duyurusu (`TelegraphAttack`, `TelegraphCore`); tempo kademesi tepkisi (`HandleTempoTierChanged`); bakış ve ölçek (`UpdateScaleFacing`); statik düşman kaydı ve genel olaylar (`EnemyBase.cs:7-18`: 4 statik olay + `activeEnemies`).
- Bağımlılık: `TempoManager`, `CombatCore`, `ThreatBridge`, `EnemyDefenseController`, `PerkHooks`.
- Kullanıcı sayısı yüksek (162 dosya): çoğu `EnemyBase` tür kontrolü.

### 2.8 EnemyMoveLibrary (1164)
- Sorumluluk: statik hamle tanım kataloğu (düşman tipine göre hamle verisi). Unity'siz (Overhaul SRC). Public 44.

### 2.9 GuardRules (+Specs) (1116) ve EdgeRules (969): perk kural türleri
- `GuardRules.Specs.cs` türleri: `DecoyBook`, `SwapGate`, `DecoyRules`, `PullClass`, `TrailGeometry`, `TrailField`, `DuelGeometry`, `DirectionalOpeningBook`, `ReadBook`, `MoveSeal`, `VerdictLedger`, `Repertoire`, `MirrorSource`, `PrismEffect`, `MirrorCharge`, `MirrorPool`, `PrismTable`, `SanctuaryZone`, `BastionRules`, `CleanseCadence`, `FlameSource`, `WhiteFlame`, `MirrorBoltRules`, `DecoyStrikeRules`.
- `EdgeRules.cs` türleri: `FlowAction`, `FlowPush`, `FlowMeter`, `StaccatoRule`, `FermataRule`, `HazneRunState`, `TempoReserve`, `SecondPeak`, `BloodSeals`, `BloodDebt`, `BloodField`, `PactState`, `CrimsonPact`, `PlayerHealthRules`, `PactLimiter`, `OverhealReservoir`, `ThresholdReflex`, `QuietStart`, `TierDropShield`, `DeepBreath`, `ClosingBeat`, `RisingEdge`, `PatternBreakWatch`, `KeyedLimiter`.
- Sorumluluk: perk başına saf kural durumları. İkisi de harness SRC'de (`GuardRules*.cs`, `EdgeRules*.cs`). Veri tablosu niteliğinde, düşük bağımlılık (EdgeRules 2 kullanan dosya).

### 2.10 CombatCoreRules (1002)
- Türler: `DefenseOutcomeClass`, `PunishProfile`, `PunishSource`, `PunishResistMath`, `ActionRules`, `TempoEconomyRules`, `ClashRules`, `ClashMomentumRules`, `ImpactRules`, `EnemyDefenseProfile`, `StealthRules`, `RageRules`, `EnemyDefenseRules`, `DoubleBreakTuning`, `BossRules`, `StrikeFairnessRules`, `CombatCoreRules`.
- Sorumluluk: dövüş sayılarının tek veri kapısı (`Resources/CombatCoreRules`). Public 355 (çoğu veri alanı). Kullanan 14 dosya. Saf (Overhaul SRC).

### 2.11 AttackPressure (980) ve StrikeFairness (877)
- `AttackPressure.cs` türleri: `EnemyDefenseKind`, `RhythmBreak`, `PlayerAttackSample`, `AttackPressure`, `PlayerDefenseReach`, `PlayerDefenseReading`, `EnemyDefenseProfiles`, `EnemyDefenseChoice`, `EnemyReadyStance`, `EnemyPassiveGuardTell`, `StrikeObservation`, `EnemyParryReactionPlan`, `EnemyParryReactionRules`, `EnemyFlinchRules`, `EnemyTurnRules`, `EnemyReachRules`: oyuncunun baskısını ölçme ve düşman savunma seçimi.
- `StrikeFairness.cs` türleri: `DefenseProfile`, `DefenseStart`, `Strike`, `DefenseStep`, `DefenseSolver`, `StrikeStep`, `StrikeSchedule`: adalet çizelgesi (hatasız oyuncunun savunabileceği dizi). İkisi de saf, Overhaul SRC'de.

### 2.12 PlayerController (946)
- Sorumluluklar: hareket girişi (`RefreshMoveInputFromDevice`); Dash eylemi (`BeginDashAction`, `UpdateDodge`, `ResetDodgeCooldown`, `dashBlockCastBuffer` `PlayerController.cs:126`); saldırı adımı/yer değiştirme (`UpdateAttackDisplacement`); hareket kilidi (`ApplyMovementLock`, `StopMovementVelocity`); form dokunulmazlığı (`GrantFormInvulnerability`); Parry girişi (`OnParry`); `CanProcessCombatInput`.
- Bağımlılık: `CooldownLedger`/`ActionKind` (`PlayerController.cs:32`), `PlayerCombat`, `CombatCore`, `Rigidbody2D`.

### 2.13 PerkHooks (897; içinde `PerkStats`)
- Dosya türleri: 3 (`PerkStats` 888 satırlık statik sınıf, +2 küçük). Sorumluluk: perk davranışlarını oyuncuya bağlama (`EnsureListening`, `DetachBehaviours`, `BindPlayer`/`UnbindPlayer`) ve oynanış kancaları (`RoomStarted`, `ClashResolved`, `ReflectedProjectileBlocked`, `AddSecondaryTempo`, `DefenseTempoBonus`, `ModifyHeal`, `EnemyTrackingCut`, `EnemyGuardRegenMult`, `TryRelocateDash`, `QueueRefund`). Statik alan sayısı 19. Kullanan 52 dosya.
- Bağımlılık: `SkillTreeManager`, `PerkRegistry*`, `CombatCore`, `TempoManager`.

### 2.14 AstralVfxDirector (890)
- Sorumluluklar: saldırı/Dash/Parry/form olaylarına abonelik ve görsel (`HandleAttackStarted`, `HandleAttackHit`, `HandleDodgeEnded`, `HandleFact`, `HandleClash`, `HandleForm`, `HandleTier`); parça üretimi (`EmitArc`, `Shards`, `RiftShards`, `AddMotes`, `Seal`); mekanik görsellerin geri yüklenmesi (`RestoreMechanicalVisuals`); iz çizimi (`SetTrailsDrawn`).
- Bağımlılık: `BladeClash`, `HeroFormController`, `TempoManager`, `PlayerCombat`, `PlayerController`, `ParrySystem`, `Iso3DSettings`, `AstralTempoDriver`.

### 2.15 ThreatBridge (804)
- Sorumluluklar: tehdit kimliği verme (`IssueMelee`, `IssueVolleyProjectile`); varış tahmini (`EstimateEta`); alan tehdidi (`SetAreaCircle`, `MarkAreaDashStarts`); isabet uygulama (`ApplyHit`, `TickDeferred`, `deferred` kuyruğu); olgu üretimi (`FactOf`, `RootOf`); yakın kaçırma adayları (`nearMiss`); popup (`Popup`).
- Bağımlılık: `ThreatLedger`, `CombatCore`, `ParrySystem`, `DamagePopupManager`. Statik: 4 koleksiyon, `ResetStatics` var (`ThreatBridge.cs:60`).
- Saf test: `ThreatLedger.cs` harness'te; `ThreatBridge` değil (Unity bağlı).

### 2.16 ProjectileVisual3D (799)
- Sorumluluk: mermi 3B görseli çalışma anında kurma (`BuildMeshes`, `BuildCrescent`, `Octahedron`, `RingXZ`, `ApplyColors`, `EnsureSharedResources`). 16 statik alan, `ResetStatics` var.

### 2.17 ParrySystem (788)
- Sorumluluklar: yakın saldırı bloku (`TryBlockMelee`); mermi yaklaşım, tarama ve sektirme (`ProjectileApproach`, `CanDeflectProjectileAt`, `PerformActiveProjectileScan`, `GetDeflectRange`); hareketli Parry (`RefreshMovingParry`); pencere zamanlayıcıları ve karşı saldırı (`counterTimer`); bekleme süresi `CooldownLedger`'a (`ParrySystem.cs:256`).
- Bağımlılık: `CombatCore`, `ThreatBridge`, `PlayerCombat`, `CooldownLedger`, `IDeflectable`.

### 2.18 TempoPediaPanel (787)
- Sorumluluklar: çalışma anında UI kurma (`NewButton`, `Block`, `PlaceTL`, `DrawCategories`); kategori gösterimi (`ShowCategory`, `SelectCategory`); silah sayfaları (`WeaponPages`); mühür armağanları (`DrawBoons`); sahne izlemesi (`HandleScene`). Saf mantık ayrı: `TempoPediaRules`, `TempoPediaCatalog` (Omurga SRC).

## 3. Somut risk bulguları (yalnız kodda gösterilebilenler)

| # | Dosya:satır | Gözlem | Durum |
|---|---|---|---|
| R1 | `Player/PlayerCombat.cs:9` (`public float currentHealth;`); `Managers/RunManager.cs:97,166,239` | Sağlık iki yerde tutuluyor: oyuncuda canlı alan, RunManager'da `savedCurrentHealth` anlık kopyası; yazan/okuyan `SavePlayerState` (`RunManager.cs:160-173`) ve `player.currentHealth = savedCurrentHealth` (`RunManager.cs:239`). `currentHealth` public ve dışarıdan yazılabilir. | Gösterildi (iki durum sahibi); senkron bozulması şüphe (doğrulanmadı) |
| R2 | `Managers/RunManager.cs:99,171,246`; `Managers/TempoManager.cs` (`tempo`) | Tempo de iki yerde: `savedTempo` ve `TempoManager.tempo`; oda geçişinde elle kopyalanıyor. | Gösterildi (aynı model); hata iddiası yok |
| R3 | `Enemy/EnemyBase.cs:7-18` (4 statik olay + `activeEnemies` listesi) | Statik durum için `RuntimeInitializeOnLoadMethod` sıfırlaması dosyada yok (`ThreatBridge.cs:60`, `PerkHooks.cs:105` varken). Kayıt/çıkarış `EnemyBase.cs:222` ve `:229` (OnEnable/OnDisable benzeri) yapıyor; sahne geçişinde nesneler yok edilince liste temizleniyor görünüyor. Domain reload kapalı Play Mode kullanılırsa statik olay abonelikleri ve liste Play'ler arasında kalabilir. | şüphe (doğrulanmadı): `EditorSettings.asset` enterPlayModeOptions bakılmadı |
| R4 | `Enemy/EnemyBase.cs` olay aboneleri (`AstralRoom.cs:326/328`, `SliceRoot.cs:131/133`, `CompanionField.cs:61-69`, `LootBehaviourTracker.cs:58-69`, `GameFeelDirector.cs:63/71`, `EnemyResonator.cs:103/108`, `TempoPediaBook.cs:111/119` vb.) | `EnemyBase.On*` aboneliklerinin tamamında karşılık gelen `-=` bulundu (OnEnable/OnDisable çiftleri). `TempoPediaTrials.cs:124-125`, `TrainingArea.cs:231-232`, `IliskiService.cs:64-65`, `DeathSlice.cs:56-57` önce `-=` sonra `+=` yazıyor (çift abonelik korumalı). | Bulgu YOK (olumlu kayıt): abonelik sızıntısı bulunamadı |
| R5 | `VFX/Astral/AstralVfxDirector.cs:220-231, 244-289` | Abonelikler (`BladeClash`, `HeroFormController`, `TempoManager`, `PlayerCombat`, `PlayerController`, `ParrySystem`, `socket`) `Unsubscribe` içinde tek tek geri alınıyor; `tempo` aboneliği koşullu (`:234,:244`). | Bulgu YOK; yalnız koşullu `tempo` çifti dikkat ister, şüphe (doğrulanmadı) |
| R6 | `Player/PlayerCombat.cs:322-329` | `PerkHooks.BindPlayer(gameObject)` kurulumda, `UnbindPlayer` `OnDestroy`'da; `OnEnable/OnDisable` yalnız `CombatCore` olgu dinleyicisini bağlıyor (`:1610-1620`). Bağlama ve çözme çifti farklı yaşam döngüsü kancalarında. | şüphe (doğrulanmadı): devre dışı bırakılıp tekrar etkinleştirilen oyuncuda perk bağı için bakılmadı |
| R7 | `Player/PlayerCombat.cs` boyutu 2391, public 189; 143 dosya adı geçiyor | Tek sınıf birçok sorumluluğu (bkz. 2.1) ve en çok bağımlılığı taşıyor; saf test edilebilen kısım harness'te yok (SRC'de `PlayerCombat` yok). | Ölçüm (risk iddiası değil) |
| R8 | `Managers/RunManager.cs:130,133` | `EncounterSeedPin` statik, `ResetEncounterSeedPin` ile sıfırlanıyor (`RuntimeInitializeOnLoadMethod`). | Bulgu YOK |

Bu envanterde "hata" iddiası yoktur; R1 ve R2 tasarımsal olarak bilinçli anlık kopyalar olabilir (oda geçişinde taşıma amacıyla; `RunManager.cs:160` yorumu "Sahne arasında oyuncuları kaydetmek için çağrılır").

## 4. Editor altındaki en büyük 5 dosya

| # | Dosya | Satır | Public | Kullanan dosya | Not |
|---|---|---|---|---|---|
| 1 | `Editor/AssetStudio/AstralSlicePlaytest.cs` | 6781 | 56 | 0 | Test sürücüsü (Unity oynatma betiği), tek `static class` |
| 2 | `Editor/AssetStudio/AstralGameplayPlaytest.cs` + 26 partial parça | 4102 (ana dosya) | 3 | 2 | `partial` sınıf; parçalar `*.Kit*.cs`, `.Bosslar.cs`, `.Kosu.cs`, `.Oldurme.cs`, `.OrsMuhur.cs`, `.Parry2D.cs`, `.VahsiDev.cs`, `.Iliski.cs`, `.K35.cs` vb. |
| 3 | `Editor/AssetStudio/AssetStudioBridge.cs` | 1796 | 69 | 21 | Unity köprüsü: Asset Studio çıktısını içe aktarma |
| 4 | `Editor/AssetStudio/VfxSlicePlay.cs` | 1453 | 2 | 0 | VFX oynatma sürücüsü |
| 5 | `Editor/AssetStudio/AssetStudioShowcase.cs` | 1200 | 19 | 14 | Vitrin sahnesi kurma |

Editor dosyalarının hiçbiri harness SRC'sinde yok (Unity Editor bağımlı).

## 5. K11: koşuyu askıya alıp devam ettirme (BİLİNÇLİ ERTELEME; uygulama önerilmez)

### 5.1 Mevcut davranış (kodla)

| Soru | Cevap | Kanıt |
|---|---|---|
| Koşu durumu kalıcı kayda yazılıyor mu? | HAYIR. `SaveData` alanları yalnız kalıcı ilerleme (altın, silahlar, envanter, skill tree, ilişki vb.). Koşu alanı (oda dizisi, can, tempo, ödül) yok. | `Managers/SaveManager.cs:329-` `SaveData` sınıfı (`totalGold`, `unlockedWeapons`, `inventory`, `skillTrees` ...); `bestRoomReached` ve `totalRunsPlayed` istatistiktir |
| Koşu durumu nerede yaşıyor? | `RunManager` bellek alanlarında (`DontDestroyOnLoad`, sahneler arası). Seri hale getirilmiyor. | `RunManager.cs:89` (`DontDestroyOnLoad`); `:95-99` `isNewRun`, `savedMaxHealth`, `savedCurrentHealth`, `savedDamageMultiplier`, `savedTempo`; `:103` `runInventory` `[NonSerialized]`; `:104-118` run-yerel alanlar `[NonSerialized]`, yorumlar "kalıcı kayda yazılmaz" der (`:52,:108,:114,:117`) |
| Oyundan çıkınca (uygulama kapanışı) koşuya ne oluyor? | Koşu durumu yazılmaz, kaybolur. `RunManager`'da `OnApplicationQuit`/`OnApplicationPause` yok; projede bu kancalar yalnız `PlayerStyleAnalyzer.cs:106`, `SkillTreeManager.cs:118-119` (bekleyen skill tree kaydı), `AstralRenderScope.cs:112` içinde. Koşu ganimeti yatırılmaz (EndRun çağrılmaz). | `grep OnApplicationQuit|OnApplicationPause` sonuçları |
| Ana menüden çıkış / "Ana menü" düğmesi | Koşu TERK EDİLİR: ganimet yatırılır, kayıt yazılır, gün ilerlemez, istatistiğe sayılmaz; sonra `ResetRunData`. | `Managers/PauseManager.cs:73-90` (`EndRun(completed, !completed)` ardından `ResetRunData()`); `EconomyManager.cs:64-99` |
| Yeni oyun başlatma | `ResetRunData` ile koşu durumu temizlenir. | `Managers/MainMenuManager.cs:32`; `RunManager.cs:179-200` |
| Ölüm / zafer | `EndRun(completed, false)` + `ResetRunData`. | `Managers/GameOverManager.cs:59,78` |
| Sahneler arası taşıma | Odadan odaya `SavePlayerState` ile bellekte taşınır, kalıcı kayda yazılmaz. | `RunManager.cs:160-173` |
| `MainMenuManager.Application.Quit` | Doğrudan çıkış; run varsa `EndRun` çağrılmıyor (menüde run yok varsayımı). Oynanış içinden çıkış yolu `QuitToMainMenu`. | `MainMenuManager.cs:109` |

Sonuç: bugün koşuyu askıya alma yok; uygulama kapanışında aktif koşu belleğin içinde kaybolur, "Ana menü" ise koşuyu terk sayar.

### 5.2 Böyle bir özelliğin dokunacağı durum sahipleri (yalnız liste)

| Sahip | Dosya:satır | Tuttuğu koşu durumu |
|---|---|---|
| `RunManager` | `Managers/RunManager.cs:10-134` | `roomsCleared`, `pendingReward`, `pendingRewardContext`, `lastDoorDirection`, `roomSequence`, `routeStarted`, `routeSecondChoice`, `parentRecord`, `routeExtension`, `detourIndex/detourRoom`, `savedMax/CurrentHealth`, `savedDamageMultiplier`, `savedTempo`, `isNewRun`, `runInventory`, `runResourceBank`, `runHumanHeart*`, `runReserve` (`HazneRunState`), `runEdge`, `runLastBastionSpent`, `CurrentRunModifierContext`, encounter seed (`encounterSeedReady`), statik `EncounterSeedPin` |
| `SealBoonRun` | `RunManager.cs:181` çağrısı (`SealBoonRun.ResetRun`) | Muhurdar armağanları (yalnız koşu içi) |
| `PulseHeartCommit` | `RunManager.cs:182` (`ClearMemory`) | Nabız halka hafızası (konum, yön) |
| `SkillTreeManager` | `Progression/SkillTree/Runtime/SkillTreeManager.cs:54,402-431` | `runActive`, koşu başı/sonu (`BeginRun`/`EndRun`), koşu içi XP/perk durumu |
| `EconomyManager` | `Managers/EconomyManager.cs:64-112` | `EndRun` koruması (`ResetRunEndGuard`), ganimet yatırma, istatistik |
| `TempoManager` | `RunManager.cs:171,246` | Tempo değeri (`tempo`) |
| `PlayerCombat` | `Player/PlayerCombat.cs:9` | Can (`currentHealth`), `maxHealth`, `damageMultiplier` |
| `RoomManager` | `Core/RoomManager.cs:396` (EndRun çağrısı) | Aktif oda, dalgalar, açık kapılar |
| `TempoPediaBook`, `IliskiService`, `CompanionField` vb. | `TempoPediaBook.cs`, `IliskiService.cs` | Koşu sonu kayıtları (olay aboneleri) |
| `SaveManager` / `SaveData` | `SaveManager.cs:329-`; `SaveMigrations.CurrentVersion` | Kayıt biçimi ve göç (`save-legacy-compatibility` kuralı) |
| Kaynak katmanı | `ProgressionResourceModels.cs:108` (`RunResourceBankState`) | Koşu kaynak bankası |

Not: AGENTS.md kuralları `run-persistent-state-separation` ve `save-legacy-compatibility` böyle bir değişikliğin koşu ve kalıcı durumu ayrı tutmasını ve mevcut kayıt alanlarını korumasını şart koşar. Bu bölüm yalnız mevcut durumu kaydeder.

## 6. Sınırlar (neye bakılamadı)

- Dosyalar tam okunmadı; sorumluluk listeleri yöntem adları, tür adları ve seçilmiş satırlardan çıkarıldı. Eksik/yanlış sınıflama olabilir.
- Public üye sayısı grep tabanlı yaklaşık değerdir (iç içe tür üyeleri ve alanlar dahil, `internal` hariç).
- "Kullanan dosya" sayıları kelime eşleşmesine dayanır; `EnemyBase`/`PlayerCombat` gibi adlar yorumlarda da geçer.
- Harness'leri çalıştırmadım; "saf test" yalnız `run.sh` içindeki `SRC` listesine dayanır.
- Statik durumun sahne geçişinde sıfırlanması için Unity ayarı (`Enter Play Mode Options`) ve `Domain Reload` durumu bakılmadı.
- `EconomyManager`, `RoomManager`, `SkillTreeManager` içi yalnız ilgili satırlarda okundu.
- Çalışma anı davranışı (Play Mode) doğrulanmadı; hiçbir bulgu hata olarak iddia edilmiyor.
