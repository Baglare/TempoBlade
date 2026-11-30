# Combat V3 kod haritasi (alt ajan okumasi, 2026-11-29)

Salt okunur inceleme ciktisi; satir numaralari feature/combat-v3 dalinin baslangicina (5e34905) gore. Ajan iddiasidir, degistirmeden once kaynagi dogrula.

## player-defense

### Summary
PLAYER DEFENSE TODAY (verified in source).

Input -> gate: PlayerController.OnParry (PlayerController.cs:312-322) reacts to press only (the Parry action is a plain Button with no interactions, PlayerInputActions.inputactions:28-34; release is never handled). It requests ActionKind.BloodAccept when HeroFormTuning.Active.parryReplacedByBloodAccept (Demon profile, HeroFormTuning.asset:143), otherwise ActionKind.Parry, through PlayerActionDriver.Request -> ActionResolver.Evaluate (ActionResolver.cs:111-166). Parry and BloodAccept are always priced by context: Focused x0.8 start/cd, Transition x1.4 start / x1.2 cd, Combined (with Dash) x1.6 cd. PlayerActionDriver.Execute (PlayerActionDriver.cs:96) reads the aim with controller.ReadAimDirection() (mouse projected via IsoView, PlayerController.cs:325-331) when the action STARTS, not when the key was pressed, so a buffered press (inputBufferSeconds 0.18) uses a later mouse direction.

Parry (ParrySystem.BeginParryAction, ParrySystem.cs:185-218): startup ActionRules.parryStartup 0.10. The Active phase is window+0.05. The window = parryWindow (prefab 0.15, Player.prefab:1117) x form (Human 1.2) x perk P01 x one-shot multiplier / Tempo speed. Each first block extends it by +0.05, with total time open capped at maxParryWindow 0.5 (ParryWindowMath, CombatMath.cs:366-382). Recovery is ActionRules.parryRecovery 0.08; the prefab field parryRecovery 0.5 is never read. Cooldown = 1.2 x perk x context, so 0.96 / 1.44 / 1.92. It starts in ActionResolver.OnLaneEnded (ActionResolver.cs:269-278) and is identical for success, whiff and wrong direction. Base code has no success refund; only a perk calls TryCloseWindowAfterSuccess (EdgePerks.cs:360).

Perfect vs normal (RegisterBlock, ParrySystem.cs:535): perfect when parryElapsed (time since the window opened) <= 0.06/tempoSpeed + PerkHooks.PerfectParryWindowBonus.

Directionality (IsDirectionParryable, ParrySystem.cs:647-669): the angle between the parry direction and the vector player -> ATTACKER CENTER (TryBlockMelee, :346-348), or player -> projectile position (:439-456). The serialized parryArcHalfAngle is 14 (Player.prefab:1121), so the real cone is ±14° (28°). ParryBladeGuard draws a 120° guard arc (ParryBladeGuard.cs:15) but still calls TryBlockMelee with attacker.transform.position (:58) and throws away the contact point. Callers pass the enemy position (EnemyBladeSwing.cs:70) or the strike centre (EnemyAssassin.cs:254). projectileParryMode is EdgeLine (=1, prefab:1141): only projectiles in the outer 0.35 band of the deflect range count.

Single outcome per threat: ThreatLedger.Defend (ThreatLedger.cs:186-221) produces one reward. ThreatBridge.Publish emits Parry/PerfectParry facts, which feed TempoEconomy and Counter. There is no Guarded outcome or fact.

Enemy reaction (ParrySystem.cs:604-605 -> ParryReaction.Apply, IParryReactive.cs:31-77): the duration is the same for normal and perfect (CombatRules.ParriedStun: 0.45, boss 0.25; CombatRules.asset:40-41). Perfect additionally calls ForceGuardBreak when the target has a guard (ParryReactionRules.BreaksGuard, CombatMath.cs:416). A normal parry does NO guard damage. Every reaction ends in Stun, which for brain enemies is Machine.Interrupt -> CleanupMove (EnemyBrain.cs:836-858), so ANY parry cuts ANY chain. The IParryReactive implementers only change that stun: Warden (longer during berserk charge, EnemyWarden.cs:402-416), Duelist (T3 multiplier, EnemyDuelist.cs:254-262), Caster (EnemyCaster.cs:163-167), Boss (EnemyBoss.cs:212-217). The Assassin also stuns itself with heavyParryStun (EnemyAssassin.cs:259) on top of the default reaction.

Riposte: automatic in Human form (riposteOnMeleeParry=1). HeroFormController.HandleParryResolved (HeroFormController.cs:242-267) deals 0.8x base damage (x1.5 on perfect) and a 0.6 s stun. PlayerController.HandleParryResolved (PlayerController.cs:735-773) adds an automatic AoE shockwave on a T2/T3 perfect (5 dmg, 0.5 s stun, 3 u radius). The counter multiplier itself is manual (CombatCore.Counter.Consume at the next attack, PlayerCombat.cs:565).

Projectile deflect direction: Projectile.ResolveDeflectDirection (Projectile.cs:368-391) reflects the incoming velocity about the radial normal player->projectile. If that is unavailable it falls back to the shooter's CURRENT position (:384-385), which is the path V3 forbids. Attack-swing deflects (PlayerCombat.cs:1022-1031) use DeflectContext.Default, so they always take the sourceOwner fallback, and they deflect even when Defend refused.

Demon right-click (HeroFormController.BeginBloodAcceptAction, :124-143): no aim. Startup 0.08, window 0.35, recovery 0.08, cooldown 0.55 x form x context. ThreatLedger.Allows lets BloodAccepted answer every threat, including heavy/unparryable attacks and projectiles (ThreatLedger.cs:177). Damage taken is always 50% (bloodAcceptDamageTaken) with the Tempo penalty skipped (ModifyIncomingDamage :195-222). The reward is a BloodAccept fact. There are no normal/perfect tiers.

Player damage: EnemyPlayerHitUtility.ApplyMeleeHit order is defended check -> chain clash -> trade clash -> TryBlockMelee -> TryDodge -> ThreatBridge.ApplyHit (EnemyPlayerHitUtility.cs:22-87). ApplyHit runs Blood Accept Defend -> RegisterHit -> trade deferral -> PlayerCombat.TakeThreatDamage -> TakeDamage (PlayerCombat.cs:1581-1663: i-frames, 0.2 s nextDamageTime, modifiers, single reduction combine, Tempo penalty). Hit stagger (ApplyExternalStagger, PlayerController.cs:533-559) interrupts both lanes, and ExternalGate then rejects EVERY action (PlayerActionDriver.cs:140). There are no per-action punish locks. There is no hold-to-guard state or player guard resource anywhere.

### Seams
- PlayerController.OnParry (PlayerController.cs:312-322): add release handling (PressAndRelease interaction on the Parry action, or poll IsPressed) to drive the hold-to-Guard / Kanli Durus state; it already branches by form
- PlayerActionDriver.Request/Execute (PlayerActionDriver.cs:53-65, 96): capture ReadAimDirection at Request time and carry it with the buffered decision, so the parry direction is the command-time mouse direction
- ActionResolver.OnLaneEnded (ActionResolver.cs:269-278) + Begin baseCooldown (:190-211): add ActionResolver.SetOutcomeCooldown(kind, baseSeconds) (or an outcome-class multiplier) that the executor sets before the lane ends, so Parry/BloodAccept cooldown depends on Whiff/WrongDir/Normal/Perfect
- ActionResolver.Evaluate (ActionResolver.cs:111-166) + ExternalGate: add a per-ActionKind forced-lock table (punish recovery class) separate from CooldownLedger, so perk Reduce/Refresh cannot shorten enemy-imposed locks (V3 §4.2)
- ActionTimeline.CanTransitionTo / ActionResolver.ShortenRecovery (ActionResolver.cs:332-336): after a Perfect, shorten recovery and allow a legal Parry->Parry re-press with a new aim
- ParrySystem.RegisterBlock (ParrySystem.cs:532-607): central place to classify Normal/Perfect, publish facts, choose the cooldown class and build the ParryReactionContext (add guard damage and reaction class here)
- ParrySystem.TryBlockMelee / CanDeflectProjectileAt / IsDirectionParryable (ParrySystem.cs:338-354, 433-457, 647-669): switch the angle source from the attacker centre to contact point / approach vector; flag wrong-direction attempts (parry active, Allows true, angle fails)
- ParrySystem.CloseParryWindow (ParrySystem.cs:500-525): distinguish empty whiff vs wrong-direction, set the long cooldown, and replace the direct AddTempo in PlayerController.HandleParryFail with a ParryFailed fact
- ParryBladeGuard.HandleBladeContact (ParryBladeGuard.cs:49-60): pass the contact point (and BladeSweep approach direction) instead of attacker.transform.position
- ParryReaction.Apply / ParryReactionContext (IParryReactive.cs:12-77): add guardDamage, reactionClass and an attack-definition reference; route the normal-parry guard pressure through EnemyDefenseController instead of ForceGuardBreak; IParryReactive implementers in EnemyWarden.cs:402, EnemyDuelist.cs:254, EnemyCaster.cs:163, EnemyBoss.cs:212
- EnemyBrain.RunParryReaction (EnemyBrain.cs:852-858) + OnStunApplied (:836-846): choose interrupt vs continue-with-guard-damage per AttackDefinition (fluid chain / heavy commitment / boss chain)
- ThreatLedger.Allows + ThreatOutcome (ThreatLedger.cs:11-24, 168-180): add a Guarded outcome and a per-threat bloodAcceptable/guardable flag; BloodAccepted is currently allowed for everything
- ThreatBridge.ApplyHit (ThreatBridge.cs:560-597): the hook point where an active Guard / Kanli Durus would Defend(Guarded), consume guard capacity and reduce damage before RegisterHit
- CombatFactKind + CombatFact.IsDefenseSuccess (CombatFact.cs:128): put a new Guarded fact OUTSIDE the 30-49 success range so TempoEconomy/Counter/XP/Olcu give nothing
- Projectile.ResolveDeflectDirection / BuildDeflectContext (Projectile.cs:354-391) and ParrySystem.PerformActiveProjectileScan (ParrySystem.cs:636-643): compute the outgoing direction from the true approach velocity and contact normal; drop the sourceOwner-position fallback
- HeroFormController.BeginBloodAcceptAction / ModifyIncomingDamage (HeroFormController.cs:124-222): take an aim direction, add a directional check and Normal/Perfect tiers (perfect = 0 health damage), and convert part of the damage to the BloodAccept fact magnitude
- HeroFormController.HandleParryResolved (HeroFormController.cs:242-267) and PlayerController.HandleParryResolved (PlayerController.cs:730-774): remove the automatic riposte damage and the shockwave, or turn them into opening/counter grants
- CombatDirector.RefreshDefenseProfile (CombatDirector.cs:125-142) + StrikeFairness.DefenseProfile (StrikeFairness.cs:14-56): feed outcome-based cooldowns and handStopsChain semantics (normal vs perfect) into the fairness model
- ActionRules (CombatCoreRules.cs:9-85): new data for parry angle, outcome-class cooldowns/recoveries, guard capacity/regen and the Blood Accept tiers, so that the pure harness can test them

### Gaps
1. **[S] §3.2 parry direction = mouse direction at command time**
   - Today: Aim is read when the action starts (PlayerActionDriver.cs:96 -> PlayerController.ReadAimDirection :325); a buffered press (0.18 s, ActionResolver.cs:174-175) uses the mouse direction at release time. pendingAim exists only for the legacy StartParry (ParrySystem.cs:174-191)
   - Change: Store the aim in PlayerActionDriver when Request() buffers or accepts Parry/BloodAccept; pass the stored aim to BeginParryAction / BeginBloodAcceptAction
   - Risk: Buffered presses during attack recovery will now face the old direction; this is intended by V3 but feels different
2. **[M] §3.2 sector check uses the real contact/approach direction, not the attacker's position**
   - Today: Melee angle uses the player->attacker centre (ParrySystem.cs:346-348); ParryBladeGuard discards the contact point (ParryBladeGuard.cs:58); EnemyBladeSwing passes the enemy position (EnemyBladeSwing.cs:70); the Assassin passes the strike centre near the player (EnemyAssassin.cs:254), which gives an unstable direction
   - Change: Add TryBlockMelee(contactPoint, approachDir, ...) overload; BladeSweep contact supplies the point; the body/area-strike callers pass the point on the player's hull. Keep the old signature as a wrapper for the shared contract
   - Risk: Shared combat contract (Combat/**) is used by enemies, Kamikaze (EnemyKamikaze.cs:180) and the boss; all callers must be updated consistently
3. **[S] §3.2 angle is data (weapon/form/perk), not a fixed 120°**
   - Today: Serialized parryArcHalfAngle=14 (Player.prefab:1121), so the real cone is 28°, while the BladeGuard visual and sweep use 120° (ParryBladeGuard.cs:15); there is no weapon/form/perk hook on the angle. This likely explains part of the 'parry unreliable' complaint
   - Change: Move the base half-angle into ActionRules (or a weapon/form multiplier) and derive the BladeGuard arc from the same value; add a PerkStat for angle
   - Risk: Widening the cone changes StrikeFairness assumptions only slightly (it is time-based)
4. **[M] §4.1 success-based cooldown/recovery: whiff/wrong direction long, normal short, perfect very short + new directional defense**
   - Today: Cooldown 1.2 x context (0.96/1.44/1.92) is the same for every outcome (ParrySystem.cs:205, ActionResolver.cs:269-273); recovery is always 0.08; there is no wrong-direction class (an out-of-cone hit simply lands and the window later closes as an empty whiff, ParrySystem.cs:516-524); a perfect gives no re-parry
   - Change: Add ActionRules fields for outcome cooldowns/recoveries. ParrySystem tracks the outcome (Whiff, WrongDirection when the angle fails while active, Normal, Perfect) and calls a new ActionResolver.SetPendingCooldown(kind, seconds) before CutActive. On Perfect, ShortenRecovery and allow a Parry->Parry transition. Keep CooldownLedger floors
   - Risk: Changes many harness expectations and StrikeFairness pacing; perk P03 and C03 recovery shifts must still compose
5. **[L] §3.1/§3.4 hold right-click = directional Guard after the parry window; player guard capacity (not stamina); holding is free, blocking hits costs capacity, regenerates, heavy guard break = real opening, some attacks unguardable; slow movement, turn to mouse**
   - Today: No hold state and no capacity exist; input is press-only (PlayerInputActions Parry has no interactions; PlayerController.OnParry ignores release); ThreatOutcome has no Guarded value
   - Change: New pure PlayerGuard (capacity, regen delay/rate, break) in Combat/Core and added to the harness SRC list. ParrySystem enters a GuardHold sub-state when the key is still held as the window closes (cannot start while punish-locked). ThreatBridge.ApplyHit checks guard+direction -> Defend(Guarded), chip/zero damage, consumes capacity, knockback. Add ThreatInfo.guardable and a Guarded fact outside the defense-success range. Release + re-press inside a legal time = Parry
   - Risk: Touches the input asset, the movement code and the damage path; Guard must not produce Tempo, Counter, Olcu or XP (fact range check); interaction with Dash+Parry combine
6. **[L] §4.1 enemy response: normal = guard pressure + attack-appropriate reaction (fluid chains continue); perfect = high guard damage, cuts most chains; heavy/boss chains may continue with guard damage**
   - Today: Normal and perfect both apply the same Stun (0.45 / boss 0.25; IParryReactive.cs:55-77, CombatRulesSO.cs:181-186), which always interrupts the brain move (EnemyBrain.cs:836-846); perfect only adds ForceGuardBreak; normal does no guard damage; every reactor only tweaks the stun duration
   - Change: Extend ParryReactionContext with guardDamage and reaction (Recoil, Interrupt, ContinueWithGuardDamage). Decide from AttackDefinition flags (e.g. interruptibleByParry, interruptibleByPerfect) in a pure ParryReactionRules. Apply guard damage via EnemyDefenseController. Archetype reactions (Duelist recover, Warden stance loss, Assassin interrupted + visible) go into IParryReactive implementers
   - Risk: Overlaps with the enemy-defense area; StrikeFairness handStopsChain must split into normal vs perfect; risk of the 'enemy instantly attacks again' bug if the recoil duration is too short
7. **[M] §4.2 per-command punish windows (attack/clash locked, dash maybe open, etc.); forced recovery is a separate class that perks do not erase**
   - Today: Hit/clash stagger -> ApplyExternalStagger -> InterruptAll and IsExternallyStaggered blocks all actions via ExternalGate (PlayerActionDriver.cs:140); the only per-kind lock is attackLockedUntil for finishers (PlayerCombat.cs:1947)
   - Change: Add a per-ActionKind ForcedLock table in ActionResolver (start(kind, until), queried in Evaluate and EarliestLegal), not subject to CooldownLedger.Reduce; enemy parry / heavy clash loss writes it per kind; PerkHooks.ModifyControl applies only to the explicit resistance exceptions
   - Risk: Olcu 'Es' measurement relies on EarliestLegal and must include the new locks
8. **[S] §4.4 riposte is never automatic**
   - Today: Human form auto-damages and stuns on every melee parry (HeroFormController.cs:242-267, riposteOnMeleeParry=1 HeroFormTuning.asset:82); a T2/T3 perfect auto-shockwave deals 5 dmg and a 0.5 s stun in a 3 u radius (PlayerController.cs:735-773, also bypasses the fact system)
   - Change: Remove the auto damage; the Human form instead grants a larger opening (Counter power / parry opening flag on the enemy); turn the shockwave into a bounded perk secondary effect via CombatFactBus.Child or delete it
   - Risk: The Riposte fact and XP sources (SkillXp) lose their producer; the perk catalogue rows referencing Riposte need a V3 adaptation
9. **[S] §3.2 projectile deflect direction follows the real approach/contact, never the attacker's current position**
   - Today: The reflect about the radial normal works for scan and contact deflects, but the fallback aims at the shooter's current position (Projectile.cs:384-385); attack-swing deflect passes DeflectContext.Default (PlayerCombat.cs:1028), so it ALWAYS uses that fallback; the swing path also deflects when Defend refused (unparryable threat)
   - Change: Always set the surface normal (from the contact point or parry aim) and use -incomingVelocity as the fallback; remove the sourceOwner branch; gate swing deflect on res.defended. Optionally bias the outgoing direction toward the parry aim within the sector
   - Risk: Reflected projectiles will hit the shooter less often (intended); BossProjectile has its own copy that must be checked
10. **[S] §3.2 different threats in the same sector/window can be answered**
   - Today: Works for multiple threat ids (RegisterBlock blockCount, ParrySystem.cs:543-568), but EdgeLine projectile mode (prefab projectileParryMode=1) rejects projectiles closer than range-0.35 (ParrySystem.cs:447-453), including the contact deflect in Projectile.OnTriggerEnter2D (Projectile.cs:243-246) and BladeGuard hits within outerRadius 1.4 when the deflect range exceeds ~1.75
   - Change: Use Cone mode (or sector + min distance 0) by default; make the guard sweep radius consistent with GetDeflectRange
   - Risk: More forgiving projectile parries; rebalance Ayna perks if needed
11. **[M] §7 Kanli Kabul: directional; failed = full damage + penalty; normal = partial block, part converts to Tempo/Counter; perfect = no health damage on eligible attacks; acceptability, angle and window are data**
   - Today: No aim, accepts any threat including unparryable and projectiles (ThreatLedger.cs:177); always 50% damage, Tempo penalty skipped (HeroFormController.cs:195-222); no perfect tier; success-independent cooldown 0.55 x context (HeroFormController.cs:133-140)
   - Change: Pass the aim into BeginBloodAcceptAction; share ParrySystem's sector and perfect timing helpers (move them to a pure DefenseSector/DefenseTiming in Combat/Core); add ThreatInfo.bloodAcceptable; tiered damage-taken and conversion fractions in HeroFormProfile; outcome-based cooldown via the same resolver seam
   - Risk: Demon perks (I03 etc.) and StrikeFairness handAnswersUnparryable=true assume universal acceptance; tests Program.cs:319-322 and ReviewFixTests.cs:24-29 must change
12. **[M] §7 Kanli Durus (Demon hold): directional partial reduction, consumes guard, limited stagger resistance, no Tempo, breakable by heavy hits, obeys action locks**
   - Today: Does not exist
   - Change: Implement as a Demon profile of the same Guard state (PlayerGuard + Guarded outcome) with different reduction and stagger-resistance numbers from HeroFormProfile
   - Risk: Depends on the Guard work (L); must not double-reduce with the PerkHooks.ModifyIncomingDamage cap
13. **[S] Fact-bus rule: no direct AddTempo from gameplay**
   - Today: PlayerController.HandleParryFail subtracts 6 Tempo directly (PlayerController.cs:776-782)
   - Change: Move the whiff penalty to the ParryFailed/whiff outcome (TempoManager subscriber) together with the success-based cooldown class
   - Risk: Perk P04 ParryFailTempoLossMult must be rewired
14. **[M] §4.1 StrikeFairness re-evaluated under the new cooldowns**
   - Today: DefenseProfile.Parry uses a single handCooldown=parryCooldown and handStopsChain=true for all parries (StrikeFairness.cs:38-46); Blood Accept handAnswersUnparryable=true (:48-55); CombatDirector builds it from prefab values (CombatDirector.cs:125-142)
   - Change: Model the successful-answer cooldown (normal), and set handStopsChain only where a perfect parry interrupts; remove handAnswersUnparryable unless the threat is bloodAcceptable
   - Risk: Fairness gating becomes permissive or strict depending on the chosen numbers; PrePlayAudit tests depend on it

### Constants
- ActionRules.parryStartup=0.10 (CombatCoreRules.cs:23)
- ActionRules.parryCooldown=1.2 (CombatCoreRules.cs:24)
- ActionRules.parryRecovery=0.08 (CombatCoreRules.cs:33)
- ActionRules.bloodAcceptStartup=0.08, bloodAcceptCooldown=0.55, bloodAcceptRecovery=0.08 (CombatCoreRules.cs:26-27,35)
- ActionRules.focusedCooldownMultiplier=0.8, transitionCooldownMultiplier=1.2, combinedCooldownMultiplier=1.6; focusedStart=0.75, transitionStart=1.4, combinedStart=1.0; focusSettleSeconds=0.45 (CombatCoreRules.cs:13-20)
- ActionRules.inputBufferSeconds=0.18, recoveryToDefenseFrom01=0.55, windupCancelUntil01=0.35 (CombatCoreRules.cs:42-50)
- ActionRules.minRecovery01=0.35, minCooldown01=0.3, maxRefundsPerCooldown=2 (CombatCoreRules.cs:56-62)
- No CombatCoreRules .asset found under Assets: code defaults are live
- ParrySystem prefab: parryWindow=0.15, windowExtensionPerBlock=0.05, maxParryWindow=0.5, parryArcHalfAngle=14, counterWindowDuration=1, perfectWindowDuration=0.06, deflectEdgeThickness=0.35, projectileParryMode=EdgeLine(1), parryMovementLockDuration=0.12, parryRecovery=0.5 (unused) (Player.prefab:1117-1143)
- ParrySystem code defaults (overridden by prefab): parryWindow=0.18, parryArcHalfAngle=90, maxParryWindow=0.60, windowExtensionPerBlock=0.12 (ParrySystem.cs:9-21)
- ParrySystem.baseDeflectSpeedMultiplier=1.5 (ParrySystem.cs:39)
- Active phase = window + 0.05 (ParrySystem.cs:201)
- ParryBladeGuard: guardArc=120, innerRadius=0.2, outerRadius=1.4, guardDuration=0.18 (ParryBladeGuard.cs:15-21)
- CombatRules.parriedStunSeconds=0.45, parriedBossInterruptSeconds=0.25 (CombatRules.asset:40-41)
- ThreatBridge.MistakeWindow=0.45 (ThreatBridge.cs:21)
- ThreatLedger.tradeGraceSeconds=0.2, expireAfterHitSeconds=1.5 (ThreatLedger.cs:127-131)
- HeroFormTuning: human parryWindowMultiplier=1.2, riposteOnMeleeParry=1, riposteDamageMultiplier=0.8, ripostePerfectMultiplier=1.5, riposteStunSeconds=0.6, parryDeflectsProjectiles=1; demon parryReplacedByBloodAccept=1, bloodAcceptWindow=0.35, bloodAcceptCooldown=0.55, bloodAcceptDamageTaken=0.5 (HeroFormTuning.asset:81-90,137-146)
- TempoEconomyRules gains: parry=6, perfectParry=12, bloodAccept=8; counter: parry=0.10, perfect=0.20, bloodAccept=0.25 (CombatCoreRules.cs:117-131)
- PlayerController.HandleParryFail Tempo -6 x P04 (PlayerController.cs:781)
- Perfect-parry shockwave: 3u radius, 5 dmg, 0.5 s stun at T2/T3 (PlayerController.cs:741-761)
- PlayerCombat damage throttle nextDamageTime +0.2 s (PlayerCombat.cs:1632)

### Tests encoding V2
- Tools/OverhaulHarness/PrePlayAuditTests.cs:227-232: Parry context and cooldown values 0.96/1.44/1.92 (focused/transition/combined); V3 replaces these with outcome-based cooldowns
- Tools/OverhaulHarness/Program.cs:151-270: ParrySpec + focused/transition/combined cooldown multipliers, combined Dash+Parry extends the Parry cooldown, Parry spam limit (<=10 in 10 s) - all assume a success-independent parryCooldown
- Tools/OverhaulHarness/F2CoreTests.cs:14-24: Parry cooldown starts at the end of recovery = parryCooldown x focusedCooldownMultiplier
- Tools/OverhaulHarness/ReviewFix2Tests.cs:197-203: ParryReactionRules.ShouldDispatch and BreaksGuard (normal parry never affects guard; perfect breaks guard) - V3 adds normal-parry guard pressure and graded perfect guard damage
- Tools/OverhaulHarness/Program.cs:318-322: Blood Accept applies to HEAVY attacks and damage is still taken - V3 perfect Kabul takes no health damage and acceptability becomes per-attack
- Tools/OverhaulHarness/ReviewFixTests.cs:22-29: BloodAccepted outcome persists and damage is still registered
- Tools/OverhaulHarness/ReviewFixTests.cs:150-165: ParryWindowMath.ExtendedRemaining block-extension cap (kept unless the window model changes)
- Tools/OverhaulHarness/PrePlayAuditTests.cs:144-190, 331, 372: StrikeFairness DefenseProfile.Parry/BloodAccept with handStopsChain=true (any parry cuts the chain) and handAnswersUnparryable=true for the Demon form - V3 changes both semantics
- Tools/OverhaulHarness/PerkRuntimeTests.cs:184-186, 237-249: P01 ParryWindowMult 1.2, P03 DefenseRecoveryMult 0.75, P04 ParryFailTempoLossMult 0.5 (tied to the direct AddTempo in HandleParryFail), C03 Parry transition threshold 0.55->0.45
- Tools/OverhaulHarness/PerkRuntimeTests.cs:214-221: BloodAccept Tempo/Counter gains (I03) - V3 conversion of absorbed damage to Tempo/Counter may change the magnitude source
- Tools/OverhaulHarness/GuardPerkTests.cs:245: GuardMath.IsDefenseAnswer includes BloodAccept - a new Guarded fact must deliberately NOT count as a defense answer

## action-movement

### Summary
TODAY (verified in source; code defaults apply because Resources/CombatCoreRules.asset does not exist, so CombatCore.Rules falls back to new CombatCoreRules(), CombatCore.cs:22-23).

Action gate: input callbacks (PlayerController.OnAttack/OnDodge/OnParry, PlayerController.cs:297-322) call PlayerActionDriver.Request(kind) (PlayerActionDriver.cs:53). That runs ActionResolver.Request -> Evaluate (ActionResolver.cs:111-166) and, if accepted, Execute dispatches to PlayerCombat.BeginAttackAction / PlayerController.BeginDashAction / ParrySystem.BeginParryAction / HeroFormController.BeginBloodAcceptAction. The resolver has two ActionTimeline lanes: Hand (Attack, Parry, BloodAccept, Interact, Ability) and Move (Dash only) (ActionResolver.cs:52-53,78). Each timeline has exactly 3 phases, Windup/Active/Recovery (ActionTimeline.cs:15-24). Transitions: nothing during Active. Windup can be left only from an uncommitted Attack, only into Dash/Parry/BloodAccept, and only up to 35% of windup. Recovery opens Dash at 45%, Parry at 55% and Attack at 60%, with an absolute floor at RecoveryStart + baseRecovery*0.35. Same-kind non-attack waits for the end (ActionTimeline.cs:297-365). Cooldowns live in CooldownLedger keyed by ActionKind string. They start when a lane ends, scaled by a context multiplier, and only Parry/BloodAccept/Combined pay those multipliers (ActionResolver.cs:162-164,269-278). The Attack base cooldown is 0 (PlayerCombat.cs:557). ExternalGate (PlayerActionDriver.cs:132-156) returns Rejected, not Buffered, while the player is dead, executing a finisher, in a modal, externally staggered or (for Dash) externally movement-locked.

Attack: BeginAttackAction (PlayerCombat.cs:464-616) builds the phases:
- windup = step.windupTime*weapon windupMult + impactLead
- active = sweepDuration 0.14 (MultiHit: (n-1)*between + 0.14)
- recovery = RecoveryForCadence(max(cooldownAfter, attackRate)*recoveryMult), chosen so the next attack becomes legal at the old cadence (ActionTimeline.cs:116-121)
- committedFromStart = step.committed || step.isUninterruptible
Starter Sword (weaponType Sword, attackRate 0.5, steps from WeaponComboDefaults.cs:101-106), with a 0.5 s cadence for every step:

| Step | Windup | Active | Recovery | Total | Move lock |
|---|---|---|---|---|---|
| 1 | 0.11 | 0.14 | 0.417 | 0.667 | 0.22 |
| 2 | 0.11 | 0.14 | 0.417 | 0.667 | 0.22 |
| 3 | 0.19 | 0.14 | 0.283 | 0.613 | 0.30 |

Greatsword (Weapon_Test: attackRate 1.1, windupMult 1.18, recoveryMult 1.08*1.18, impactLead 0.18), step 1: windup 0.274, active 0.14, recovery 1.646.

Movement: PlayerController.FixedUpdate/HandleMovement (PlayerController.cs:180-273) is binary. Velocity is either moveInput*6*tempoSpeed(1.0/1.1/1.25/1.5)*perk, or zero while actionLockTimer > 0. There is no acceleration, no controlled/slow state and no turn rate. The attack sets that lock in BeginActionFacing (PlayerCombat.cs:1486-1491) for CalculateComboStepActionDuration = windupTime*mult + 0.18 (PlayerCombat.cs:1547-1567), and impactLead is left out of it. So the lock always ends at ActiveStart + (0.18 - impactLead):
- Sword: 0.11 s into the 0.14 s Active.
- DualBlades: exactly at RecoveryStart.
- Greatsword/WarHammer: exactly at ActiveStart.
No attack locks movement during Recovery.

Why kiting works: the attack direction is the mouse at press time (any angle, BeginActionFacing:1465), facing snaps instantly (IsoFacingController.cs:84-128), and the lock lasts only 0.22 s of each 0.5 s sword cycle. The player therefore runs backwards at full speed for most of every cycle, and through the whole swing and its 1.6 s recovery with heavy weapons. A Combined Dash+attack applies no lock at all (allowMovementLock false, line 599). The "step" is StartAttackStep (PlayerController.cs:628-636): a 0.06 s move of up to 0.9 units toward an aim-assist target that sits just outside reach. It happens only if a target is found and TempoSettings.AimAssist is on (PlayerCombat.cs:1377-1437); a whiff into air gets no displacement.

Dash: BeginDashAction (PlayerController.cs:337-368). Direction is moveInput, or else lastNonZeroMove (line 340), not the mouse. The Move-lane spec is windup 0, active = dodgeDuration 0.22 (x form multiplier), recovery 0.06. The cooldown is the prefab's 0.65 s (Player.prefab:1060), x1.6 when Combined. I-frames start at frame 0 for 0.12 s (StartDodge:426). The Human form adds 0.2 s against a 0.176 s dash, so its i-frames cover the whole dash (HeroFormController.cs:275-276, HeroFormTuning.asset:98-105). Perfect Dash (LastMomentDodge) comes from two paths:
1. TryDodge: the player is invulnerable and hitAt - dashStart is in [-0.05, 0.25] (ThreatBridge.cs:419-438, ThreatLedger.cs:259-263).
2. Near-miss: a Dash starts inside the attack area within 0.25 s of impact and the strike then misses spatially. This awards it with no i-frame contact (ThreatBridge.cs:446-497, also HeroFormController.TryNearMiss).
The DashStrike combo step uses StartExternalDash, which sets IsInvulnerable for its whole duration, has no Move lane and no cooldown (PlayerController.cs:482-506).

Combined actions: CanCombine (ActionResolver.cs:83-91) allows Parry/BloodAccept/Attack/Interact during a Dash, and Dash during Parry/BloodAccept. The Attack becomes the normal combo step with recovery x1.35. Both cooldowns get x1.6. Parry->Attack is a normal Hand transition and is buffered while the parry is Active. The Human form also auto-ripostes (HeroFormController.cs:240-262).

Input buffer: one slot of 0.18 s. Every Buffered request overwrites it (ActionResolver.cs:172-176), and Interrupt clears it. It is released once per frame in PlayerActionDriver.Update.

Punish lock: there is no distinct class. Clash loss, enemy hits and Even clashes call ApplyExternalStagger, which interrupts both lanes and makes the Gate reject every action for the stagger time (0.1-0.3 s). Then everything unlocks at once. Even a won clash applies a 0.1 s stagger that blocks Dash (BladeClash.cs:324,337,349,401). No code path makes an enemy parry or block the player's attack (PlayerCombat has no such reaction).

### Seams
- ActionResolver.Evaluate (Combat/Core/ActionResolver.cs:111-166): the single legality point. Add a per-ActionKind lock check after ExternalGate (lock => Buffered, not Rejected), and pick Hazırlık-vs-Taahhüt cancel cost from context here
- ActionResolver.EarliestLegal (ActionResolver.cs:307-315): must include per-action locks so Ölçü 'Es' still excludes forced recovery (PlayerCombat.NextAttackReadyTime:225 reads it)
- ActionResolver.Request / TryReleaseBuffer (ActionResolver.cs:169-182, 240-249): replace the single overwrite slot with a priority buffer (defense intent not overwritten by Attack; drop requests that became invalid)
- ActionResolver.Interrupt (ActionResolver.cs:370-376): becomes 'Interrupt(now, PunishProfile)' that writes independent unlock times instead of only stopping lanes
- CooldownLedger (Combat/Core/CooldownLedger.cs): template for a sibling LockLedger. Locks must not be reducible by Reduce/Refresh (perk refunds), so keep separate storage or a non-refundable class flag
- ActionTimeline.CanTransitionTo / RecoveryThreshold (Combat/Core/ActionTimeline.cs:297-365): 5-phase semantics can be derived here (prep = windup<=cancel01, commit = rest of windup, impact = Active, follow-through = recovery before first threshold, recovery = after) without changing the 3-value ActionPhase enum and its events
- ActionSpec (ActionTimeline.cs:43-122): add per-attack fields (prepCancel01, followThrough01, per-phase moveScale, turnRateDegPerSec, displacement profile id) so the resolver and movement read one spec
- PlayerCombat.BeginAttackAction (Player/PlayerCombat.cs:464-616): where phase durations, committedFromStart and combined-with-Dash variants are built; hook a weapon-specific Dash-attack spec here instead of reusing the combo step
- PlayerCombat.BeginActionFacing (PlayerCombat.cs:1457-1493) + CalculateComboStepActionDuration (1547-1567): replace the 'lock N seconds' call with a phase-driven movement profile; allow aim correction during prep instead of locking aim at press (lockedAttackAim 1473-1474)
- PlayerCombat.ApplyAimAssist step branch (PlayerCombat.cs:1426-1434) and PlayerController.StartAttackStep (PlayerController.cs:628-636): generalise into an always-applied, weapon-specific attack displacement (Sword short step, Greatsword lunge, Scythe lateral arc, Spear thrust), wall-blocked via PerformDashStep
- PlayerController.HandleMovement (PlayerController.cs:244-273): apply moveScale/turn limit from the current Hand phase (CombatCore.Actions.Hand.PhaseAt/Phase01), and a back-movement factor relative to the locked attack aim
- PlayerController.BeginDashAction / StartDodge (PlayerController.cs:337-432): dash direction fallback to ReadAimDirection(); explicit start/invuln/exit sub-windows; the single place to stop form i-frames from covering the whole dash
- PlayerController.ApplyExternalStagger (PlayerController.cs:533-559) and BladeClash.ApplyLost/Even/Won (Combat/BladeClash.cs:312-401): convert to PunishProfile writes (attack/clash unlock tied to blade recovery, separate Parry/Guard/Dash/Move unlocks; won clash must not block Dash)
- PlayerActionDriver.Gate (Player/PlayerActionDriver.cs:132-156): stagger/lock currently returns false (input dropped). Move to resolver locks so early input is buffered
- ThreatBridge.TryDodge / NotifyDashStarted / Tick near-miss (Combat/ThreatBridge.cs:419-497) and HeroFormController.TryNearMiss: where Perfect Dash (contact inside i-frames) vs normal avoidance (left the area) is decided
- PlayerController.StartExternalDash (PlayerController.cs:482-506): DashStrike step path that bypasses the Move lane, cooldown and limited i-frames
- ParrySystem.BeginParryAction (Combat/ParrySystem.cs:185-218): combined-with-Dash parry cost and the hook for hold-to-Guard after the window

### Gaps
1. **[M] §5 five attack phases (Hazırlık/Taahhüt/Darbe/Takip/Toparlanma)**
   - Today: Only Windup/Active/Recovery (ActionTimeline.cs:15-24). Prep vs commit is implicit through windupCancelUntil01=0.35 (ActionTimeline.cs:304-311, CombatCoreRules.cs:46). Follow-through is not modelled separately from recovery.
   - Change: Keep the 3-value enum and events (tests and dispatch depend on them). Add sub-phase boundaries to ActionSpec (prepCancel01, followThroughEnd01) plus ActionTimeline.SubPhaseAt(now), read by transitions and the movement profile. Per-step values go into ComboStepData/WeaponComboDefaults.
   - Risk: If the enum is changed instead, ActionEvent consumers (PlayerCombat/ParrySystem/HeroForm OnActionEvent) and Timeline tests break.
2. **[M] §5 movement during attack: reduced in prep, committed displacement, gradual return in recovery; no full-speed back-pedal while attacking**
   - Today: Binary lock: actionLockTimer = windupTime*mult + 0.18, ending at ActiveStart+(0.18-impactLead) (PlayerCombat.cs:1486-1491, 1547-1567). Full speed (6 x tempo up to 1.5) otherwise (PlayerController.cs:252-254). Recovery is never locked. Greatsword is free from ActiveStart; Combined attacks are never locked (line 599).
   - Change: Replace ApplyActionMovementLock(duration) for attacks with a phase-driven speed scale (prep ~0.3-0.5, commit/impact 0 or displacement-only, follow-through low, recovery ramp to 1), plus an extra penalty for input opposite to the locked attack aim. Compute it in HandleMovement from CombatCore.Actions.Hand.
   - Risk: Feel regressions (sluggishness); Dash's actionLockTimer=0 reset (PlayerController.cs:342) must remain the legal escape.
3. **[S] §5 / §2.5 turn limits; no instant 180° while attacking**
   - Today: Attack aim is read from the mouse at press, magnetised up to 20°, then frozen (PlayerCombat.cs:1464-1474). Facing snaps instantly (IsoFacingController.cs:84-128). No turn rate anywhere.
   - Change: Allow aim correction only during prep with a per-weapon max turn (deg/s), freeze at commit. Add turnRate to IsoFacingController for non-action facing.
   - Risk: Aim-assist interplay; HeroAnimatorDriver reads CurrentAimDirection.
4. **[M] §5 'Saldırı yürüyüşü' weapon-specific displacement profile; whiff also completes movement**
   - Today: Only StartAttackStep: up to 0.9 units in 0.06 s toward an aim-assist target, only if a target is in the cone and AimAssist is enabled (PlayerCombat.cs:1426-1434, 1382). No displacement on whiff; Scythe/Spear/Greatsword identical.
   - Change: Add a displacement profile to ComboStepData (distance, duration, startAt01, lateral angle). Run it every attack through PerformDashStep (wall-safe), independent of aim assist; aim assist only shortens/extends within limits.
   - Risk: Must not become long-range pull (V3 forbids auto long pull/teleport); keep the 0.9 cap concept.
5. **[M] §4.2 independent per-action unlock times; forced punish recovery distinct from normal recovery; perks cannot erase forced locks**
   - Today: No lock class. ApplyExternalStagger interrupts both lanes and Gate rejects ALL actions while IsExternallyStaggered (PlayerActionDriver.cs:140-141, PlayerController.cs:533-559). Clash loss = 0.3 s, Even = 0.14 s, even a win = 0.1 s blocking Dash (BladeClash.cs:324,337,349,401). Inputs during it are dropped, not buffered.
   - Change: Add a LockLedger in ActionResolver: Lock(kind, until, LockClass{Normal,Forced}, sourceRoot). Evaluate returns Buffered while locked; Forced is immune to CooldownLedger.Reduce/ShortenRecovery/ShiftWindows. Add a PunishProfile struct {attack, clash, parry, guard, dash, move} written by BladeClash/enemy-parry reactions. Keep Interrupt for real stagger only. Movement unlock read by PlayerController.
   - Risk: Exceptions (Azim, Çelik) must go through one explicit API; StrikeFairness assumptions need re-evaluation.
6. **[M] §4.2 source: enemy parries/blocks the player's attack**
   - Today: No code path reacts to the player being parried or blocked (PlayerCombat.PerformHit/HandleHit, PlayerCombat.cs:838-1116; EnemyDefenseController only resolves damage on the enemy side).
   - Change: Enemy-side outcome publishes a CombatFact and calls a PlayerCombat.ReceiveDeflect(profile) that writes the PunishProfile above (attack locked until blade recovery, Dash possibly earlier).
   - Risk: Belongs jointly to the enemy-defense area; keep one fact per threat/attack root.
7. **[S] §5 Hazırlık cancel 'küçük bedel'; §5 Input Buffer 'İptal edilen hazırlık gerçek başarı, Es veya ödül üretmez'**
   - Today: A windup cancel into Dash costs nothing (Dash never pays context multipliers, ActionResolver.cs:162); into Parry it costs transition x1.4/x1.2. AttackStarted fact, CounterPower.Consume and Ölçü accent all fire at Begin (PlayerCombat.cs:561,565,607), so a cancelled prep can feed perks and CombatDirector.Observer.
   - Change: Publish AttackStarted (and consume Counter) at commit (first Active or commit boundary), or publish an AttackCancelled fact that subscribers use to void it. Give the cancel a small explicit cost (e.g. Dash cooldown or start multiplier) in Evaluate when d.cancels==Attack during Windup.
   - Risk: PerkBehaviours (EdgePerks.Blood/Overdrive, GuardPerks.Mirror/Parry) key on AttackStarted timing.
8. **[S] §5 Input buffer: early input executes at first legal window; stale dropped; attack spam must not override defense intent; defense priority only within legal windows**
   - Today: Single slot, 0.18 s; every Buffered request overwrites it, so an Attack press replaces a buffered Parry/Dash (ActionResolver.cs:172-176). Gate-rejected inputs (stagger, lock) are not buffered. Interrupt clears the buffer.
   - Change: Keep the 0.18 s expiry but hold one entry per priority class (Defense > Dash > Attack). A lower-priority press never overwrites a higher one; release the highest legal one. Locks become Buffered instead of Rejected.
   - Risk: Tests 'tampon' in Program.Resolver assume single-slot semantics.
9. **[S] §3.1 Shift Dash: WASD direction, otherwise mouse direction**
   - Today: dodgeDir = HasMoveInput ? moveInput : lastNonZeroMove (PlayerController.cs:340).
   - Change: Use ReadAimDirection() when there is no move input.
   - Risk: None significant.
10. **[S] §5 Dash: start, limited invulnerability and exit phases; no i-frames over the whole movement**
   - Today: I-frames start at frame 0 for 0.12 s of a 0.22 s dash (PlayerController.cs:426, CombatCoreRules.cs:29). The Human form grants 0.2 s against a 0.176 s dash, so i-frames cover the whole dash (HeroFormController.cs:275-276, HeroFormTuning.asset:98-105). DashStrike sets IsInvulnerable for its full duration (PlayerController.cs:489).
   - Change: Model Dash as windup(start, short) / active(invuln window) / exit inside the Move lane. Clamp form/perk invulnerability to a fraction of dash duration, or make the start delay explicit. Remove the blanket IsInvulnerable from StartExternalDash.
   - Risk: StrikeFairness uses dashCover=dashInvulnerabilitySeconds (StrikeFairness.cs:30); enemy sequences may become unfair and must be re-checked.
11. **[S] §5 Perfect Dash = meeting the real contact inside i-frames; leaving the real attack area = normal avoidance; empty Dash gives no success reward**
   - Today: The near-miss path awards LastMomentDodge when a Dash starts inside the area within 0.25 s of impact and the strike then misses spatially, with no i-frame contact required (ThreatBridge.cs:446-497; HeroFormController.TryNearMiss). The TryDodge window is 0.25 s although base i-frames are 0.12 s.
   - Change: Near-miss resolves to ThreatOutcome.Dodged (normal). LastMomentDodged only from TryDodge with contact while invulnerable and within the invuln sub-window.
   - Risk: Lowers Dash Tempo/XP income; Dash perk tree and DefenseBudget tuning shift.
12. **[M] §5 Combined actions: Dash+Parry moving parry (may cost more), Dash+attack weapon-specific charge, Parry->attack manual, Clash->Dash on suitable result; unique feedback; no triple**
   - Today: Dash+Parry and Parry-inside-Dash exist (CanCombine, ActionResolver.cs:83-91) at x1.0 start and x1.6 cooldown for both. Dash+attack just plays the next combo step during the dash with recovery x1.35 and no movement lock (PlayerCombat.cs:514,529-530,599). DashStrike is a separate step type with full i-frames. Clash->Dash is blocked by the 0.1 s post-clash stagger. Human form auto-ripostes (HeroFormController.cs:240-262).
   - Change: Add a per-weapon DashAttack ComboStepData (WeaponComboDefaults) selected when decision.combinedWith==Dash, routing DashStrike through the Move lane. Make the Clash Won/Overwhelm result write only an attack-unlock delay (no Dash block). Remove the auto riposte in favour of a manual attack in the counter window.
   - Risk: Animation set needs combined clips; ClashChoreography keys on step.motion.
13. **[M] §5 three movement states: free / controlled (Guard, prep, recovery) / committed; §3.1 hold right click = directional Guard after the parry window**
   - Today: No controlled state and no player Guard. OnParry reacts only to isPressed (PlayerController.cs:312-322); the Parry movement lock is a flat 0.12 s (ParrySystem.cs:212-216).
   - Change: Introduce a movement-state value derived from Hand phase/Guard (free 1.0, controlled ~0.4 with turn limit, committed 0/profile) in PlayerController.HandleMovement. Guard itself belongs to the defense area.
   - Risk: Guard needs its own ActionKind or a hold flag on Parry; buffer priority must include it.
14. **[S] §5 stable timing between input, physics and animation**
   - Today: Resolver ticks in PlayerActionDriver.Update (scaled Time.time). Movement and steps run in FixedUpdate with their own timers (dodgeTimer, attackStepTimer). The Dash Active end is closed by EndDodge->CutActive from FixedUpdate.
   - Change: Drive dash/step displacement timing from the lane (StartTime/Phase01) instead of separate decrementing timers.
   - Risk: Low; mostly refactor.

### Constants
- focusSettleSeconds=0.45 (Combat/Core/CombatCoreRules.cs:13)
- focusedStartMultiplier=0.75, focusedCooldownMultiplier=0.8 (CombatCoreRules.cs:15-16)
- transitionStartMultiplier=1.4, transitionCooldownMultiplier=1.2 (CombatCoreRules.cs:17-18)
- combinedStartMultiplier=1.0, combinedCooldownMultiplier=1.6 (CombatCoreRules.cs:19-20)
- parryStartup=0.10, parryCooldown=1.2, parryRecovery=0.08 (CombatCoreRules.cs:23-24,33)
- dashCooldown(rules)=0.45 unused by player; Player.prefab dodgeCooldown=0.65 (Prefabs/Player.prefab:1060; PlayerController.cs:28,132)
- dashInvulnerabilitySeconds=0.12, dashRecovery=0.06 (CombatCoreRules.cs:29,31)
- combinedAttackRecoveryMultiplier=1.35, minAttackRecovery=0.12 (CombatCoreRules.cs:37,39)
- inputBufferSeconds=0.18 (CombatCoreRules.cs:42)
- windupCancelUntil01=0.35, recoveryToDashFrom01=0.45, recoveryToDefenseFrom01=0.55, recoveryToAttackFrom01=0.6 (CombatCoreRules.cs:46-52)
- minRecovery01=0.35, minWindup01=0.6, minCooldown01=0.3, maxRefundsPerCooldown=2 (CombatCoreRules.cs:56-62)
- No Resources/CombatCoreRules.asset exists: the code defaults above are live (CombatCoreRulesSO.ResourcePath='CombatCoreRules')
- moveSpeed=6, dodgeSpeed=16, dodgeDuration=0.22 (Player.prefab:1054-1059)
- Tempo speed multiplier T0..T3 = 1.0/1.1/1.25/1.5 (Managers/TempoManager.cs:442-450)
- sweepDuration=0.14, attackActionLockDuration=0.18, lockMovementDuringAttack=1 (Player.prefab:1087,1100-1101)
- aimAssistDegrees=20, aimAssistExtraCone=20, attackStepMaxDistance=0.9, attackStepSeconds=0.06 (Player.prefab:1093-1096; PlayerCombat.cs:46-51)
- parryWindow=0.15, perfectWindowDuration=0.06, parryArcHalfAngle=14, parryMovementLockDuration=0.12 (Player.prefab:1117,1121,1130,1143)
- Weapon impactLead: Sword 0.07, DualBlades/DualSwords 0.04, Greatsword/WarHammer 0.18, Spear 0.08, Katana 0.06, Scythe 0.14, DemonHand 0.12 (ScriptableObjects_Data/WeaponCombatDefinitions.cs:288-293)
- Weapon arcDegrees: Sword 100, Dual 70, Greatsword/WarHammer 140, Spear 35, Katana 110, Scythe 160, DemonHand 90 (WeaponCombatDefinitions.cs:281-286)
- Weapon windupMultiplier / cooldownMultiplier / recoveryMultiplier, e.g. Sword 1/1/1, Greatsword 1.18/1.08/1.18 (WeaponCombatDefinitions.cs:189-252; combined in Player/WeaponUpgradeResolver.cs:31-33)
- Sword default steps windup/cooldownAfter/comboWindow: (0.04,0.3,0.75),(0.04,0.32,0.75),(0.12,0.5,0) (ScriptableObjects_Data/WeaponComboDefaults.cs:101-106); Weapon_Starter attackRate=0.5 with comboSteps empty
- Greatsword steps (0.08,0.6,0.8),(0.16,0.8,0,committed) (WeaponComboDefaults.cs:56-60); Weapon_Test (Greatsword) attackRate=1.1
- Weapon_Dagger asset steps incl. MultiHit windup 0.4 isUninterruptible and DashStrike dashSpeed 16 / dashDuration 0.22 (ScriptableObjects/Weapons/Weapon_Dagger.asset)
- LastMomentWindow = human.nearMissThreshold 0.25 (Combat/ThreatBridge.cs:96-104); DodgeOutcome lead in [-0.05, window] (Combat/Core/ThreatLedger.cs:259-263); AreaSlack=0.45 (ThreatBridge.cs:28)
- Human form: dodgeDurationMultiplier 0.8, dodgeSpeedMultiplier 0.85, formDodgeInvulnerability 0.2 (Resources/HeroFormTuning.asset:98-105); Demon dodgeCooldownByTier 1/0.85/0.7/0.55, dashPassesThroughEnemies (HeroFormTuningSO.cs:151-155)
- Clash player stagger: Overwhelm/Won 0.1 s non-interrupting, Even 0.14 s interrupting, Lost 0.3 s interrupting (Combat/BladeClash.cs:324,337,349,401)
- forgiveFirstWhiff=1, comboWindow per step x weapon comboWindowMultiplier (PlayerCombat.cs:53, 736)

### Tests encoding V2
- Tools/OverhaulHarness/Program.cs Timeline() lines 75-77: windup cancel into Dash only up to 35% and no Attack from windup (changes if prep/commit get per-step boundaries or a cancel cost)
- Program.cs Timeline() line 91: phase events exactly 'Windup,Active,Recovery' (breaks if the ActionPhase enum gains 5 phases; preserved if sub-phases are derived)
- Program.cs Timeline() lines 80-84, 114: recovery thresholds 0.45/0.55/0.6 and Dash-after-Dash only at the end
- Program.cs Resolver() lines 162-189: Focused/Transition context multipliers (0.75/0.8, 1.4/1.2) on Parry start/cooldown; V3 success-based parry cooldown replaces these
- Program.cs Resolver() lines 176-205: single-slot 0.18 s buffer, buffered Parry during Attack Active, 'etkin evrede tampon cikmaz' (changes with a priority buffer)
- Program.cs Resolver() lines 208-233: Dash+Parry combined with x1.6 cooldown on both lanes, and the CanCombine table (Attack inside Dash combines; Dash cannot combine into Attack; Parry+Attack never)
- Program.cs Resolver() lines 246-259: Interrupt clears the buffer; ExternalGate returns Rejected (not Buffered) (changes when locks become buffered per-action unlocks)
- Program.cs Resolver() line 271: Parry spam <= 10 per 10 s under parryCooldown 1.2 (changes with success-based parry cooldown)
- Tools/OverhaulHarness/F2CoreTests.cs lines 28-44: EarliestLegal at the combo threshold, Dash+attack immediately legal, RecoveryForCadence equal to the old 0.5 s cadence ('eski bekleme ile ayni kombo ani')
- F2CoreTests.cs lines 73-75: DodgeOutcome LastMoment window semantics (0.25 s lead) (changes if Perfect Dash requires contact inside i-frames)
- Tools/OverhaulHarness/ReviewFixTests.cs lines 108-109: a legal transition cancel is reported as cancelled, not interrupted
- Tools/OverhaulHarness/ReviewFix3Tests.cs lines 56-150 and ReviewFix4Tests.cs lines 69-91: absolute recovery floor and ScriptedTakeoverLegalAt (likely kept, but any new lock class must respect or extend them)
- Tools/OverhaulHarness/PrePlayAuditTests.cs lines 144-146 (StrikeFairness DefenseProfile with dashActive 0.22, dashCooldown 0.65, Human 0.22*0.8 and window x1.2): encodes current dash i-frame cover, cooldowns and parry windows; V3 explicitly requires re-evaluation

## clash-impact

### Summary
Clash today is a static helper, BladeClash (Assets/_Project/Scripts/Combat/BladeClash.cs). Four entry points all feed one private Apply (243-371):
(a) Real blade-vs-blade geometry. The player's attack BladeSweep gets bladeContactHandler = BladeClash.Resolve (PlayerCombat.cs:1178-1183). BladeSweep.ResolveContactsFirst/CheckBladeContacts (BladeSweep.cs:208-248) runs before the body sweep and calls TryBladeContact (254-265). That test is a segment-to-segment distance between the current blades and the last-frame tip paths, checked against the sum of the two blade radii. Enemy blades come from EnemyBladeSwing.Swing (EnemyBladeSwing.cs:47-82), a procedural arc that carries threatId and unparryable.
(b) Early clash, timing only. TryEarlyClash (73-84) fires when the player's blade hits the enemy BODY during the last EarlyWindow seconds of the enemy telegraph (0.16/0.13/0.10/0.07 by tier, 52-58). No enemy blade is involved.
(c) Trade clash, timing plus a cone. TryTradeClash (162-183) fires when the enemy blade touches the player's body while PlayerCombat.TryGetCommittedStrike (PlayerCombat.cs:1867-1892) reports a strike: either the sweep is active, or windup/active is pending within the window and the target is inside reach+0.5 and the arc/2+15 degree cone.
(d) Chain auto-clash. TryChainClash (144-155): while a 'chain stance' is open (0.35s base, +0.2s per clash, 1.4s max; AdvanceChain 191-206), ANY clashable melee hit on the player becomes a clash at timing 0.5, even with no live player attack.
In EnemyPlayerHitUtility.ApplyMeleeHit (36-67) the order is: chain/trade clash first, then ParrySystem.TryBlockMelee (71), then dodge (79).

Resolution (Apply): ThreatLedger.Defend(Clashed) enforces one result per threat, with trade grace for an already registered hit (255-285). playerPower comes from PlayerCombat.ComputeClashPower (754-767) via ClashMath.PlayerPower (CombatMath.cs:24-36): weaponWeight (ClashChoreography.WeaponWeight 155-166) x heavy 1.3 / light 0.85 x tempoTierPower[0..4] x accent 1.25 x timing (1±0.2) x run.counterMult x sqrt(form clashStabilityMultiplier). enemyPower is the static ThreatInfo.clashPower (ThreatBridge.cs:130-132, 153-156, 173-175; x1.4 for bosses). ClashMath.Resolve (56-63) turns the ratio into bands: >=1.5 Overwhelm, >1.15 Won, >=0.85 Even, else Lost.

Outcomes:
- Overwhelm: breaksGuard payload (guardless target takes 0.6 of max stability; EnemyDefenseController 282-319), enemy Stun 0.5, push 0.9, light non-interrupting player recoil 0.1s (314-328).
- Won: stability fraction 0.35 x form x P05, Stun 0.3, smaller push (329-341).
- Even: enemy Stun 0.15, the player's strike is aborted and the player gets a 0.14s INTERRUPTING stagger (342-353).
- Lost: player strike aborted, 0.3s interrupting stagger, and on blade contact the enemy damage lands immediately (ApplyLost 391-418).
- All non-Lost bands also cancel every EnemyBladeSwing on the enemy, give 0.6s per-enemy hit protection and 0.2s GLOBAL immunity to all damage (95-112, 293-296).
- EnemyBase.Stun (EnemyBase.cs:462-482) can be refused by AcceptStun (super armor). It expires the enemy's threats only when duration >= 0.25.
- Player stagger blocks every action kind uniformly (PlayerActionDriver.Gate 140-141).
- Rewards go only through facts: ThreatBridge.Publish(ClashOverwhelm/Won/Even, magnitude = power ratio) plus ChainSustained, or ClashLost through TryConsume (357-358, 403-404). The enemyId on the fact is ThreatInfo.ownerId (ThreatBridge.cs:334-360). Feel effects come from ImpactDirector.OnFact (229-248), which reads ImpactFacts.Merge (ImpactCameraMath.cs:59-62). ImpactMath.Intensity (CombatMath.cs:135-140) gives Overwhelm +0.45, Won +0.30, and Even and Lost the same +0.18. Play (ImpactDirector.cs:368-374) applies a two-sided kick for every clash.
- ClashChoreography (VFX/Visual3D/ClashChoreography.cs:27-151) chooses reactions from weapon, motion and library rules only, ignoring the band. HeroAnimatorDriver and EnemyAnimatorDriver listen to OnClash, which fires only for non-Lost bands.
- No per-opponent momentum exists anywhere (searching 'momentum' finds zero matches). The only per-enemy clash memory is the perk pool SteelEnergy with DistinctRecent (GuardRules.cs:280-370), which V3 says must stay separate. CombatDirector.HandleFact (319-342) folds clash bands into a global EncounterObserver that has no clash rate; ClashLost is ignored there.

Karsilik Gucu is CounterPower (TempoEconomy.cs:199-313), created in CombatCore (33, 85-95) and reset per encounter (121):
- One scalar pool, capped at 1.5. Gains: Parry .10, PerfectParry .20, Dodge .15, LastMomentDodge .30, Clash Won/Overwhelm .40, Even .20, BloodAccept .25.
- Repeat falloff x0.5 applies only when the same family repeats back to back (236-260). Decay starts after 4s at 0.1/s; hits cost 0.1 (light) or 0.3 (heavy).
- It is fed by PlayerCombat.HandleFact (327-340) from primary defense facts, times PerkHooks.CounterGainMult. AddExternal is a max-not-sum path (266-277).
- It is spent in full by Consume() at BeginAttackAction (PlayerCombat.cs:565), so whiffs and windup cancels both spend it. The spent multiplier scales health damage (859-870), clash power (764) and impact intensity.
- Any counter above 0 flags the payload as ParryCounter, whatever its source (1129-1136). There is no source composition; counterSource is only a UI label.
- Human form has an AUTOMATIC riposte on melee parry: HeroFormController.HandleParryResolved (242-267) deals damage, stuns, and publishes a Riposte fact.

### Seams
- BladeClash.Apply (Combat/BladeClash.cs:243-371): single resolution point; read per-enemy momentum before ClashMath.Resolve (263-265), scale band effects (314-353, ApplyLost 391-418) by momentum, publish the new band fact (357)
- BladeClash.Resolve (BladeClash.cs:214-228) + BladeSweep.TryBladeContact (BladeSweep.cs:254-265): keep as the only geometric clash trigger; contact angle can be derived here from prevA/prevB vs lastA/lastB of both sweeps
- BladeClash.TryTradeClash / TryEarlyClash / TryChainClash (BladeClash.cs:73-84, 144-183) and their callers EnemyPlayerHitUtility.ApplyMeleeHit (EnemyPlayerHitUtility.cs:47-67) and PlayerCombat.PerformHit (PlayerCombat.cs:897-899): where non-geometric clash paths must be removed or gated on dual-sweep overlap
- ClashMath.PlayerPower / Resolve / FactOf (Combat/Core/CombatMath.cs:24-74): add momentum/angle/balance bias and a Crushed band (keep the existing signatures for tests)
- ClashRules (Combat/Core/CombatCoreRules.cs:150-162): home for crushed threshold and momentum caps/decay/multipliers (or a new ClashMomentumRules in CombatCoreRules:215-221)
- CombatCore.Rebuild / ResetEncounter (Combat/Core/CombatCore.cs:85-124): construct and reset a new pure ClashMomentumLedger next to Counter
- CombatCore.AddFactListener: momentum ledger subscribes to ClashOverwhelm/Won/Even/Lost(+Crushed), Parry/PerfectParry (enemyId from ThreatBridge.Publish, ThreatBridge.cs:334-360), Kill (drop entry), DamageTaken from that enemy (optional)
- PlayerActionDriver.Update (Player/PlayerActionDriver.cs:79): tick momentum decay beside CombatCore.Counter.Tick, with player-enemy distance for Dash-separation extinguish
- PlayerActionDriver.Gate (PlayerActionDriver.cs:132-156) + PlayerCombat.AttackLockedUntil + PlayerController.ApplyExternalStagger (PlayerController.cs:533-559): per-kind lock windows for clash recoil (Lost vs Crushed)
- CounterPower.Consume / AddDefense (Combat/Core/TempoEconomy.cs:245-287): add per-source share tracking and a Restore for early windup cancel; PlayerCombat.BeginAttackAction (PlayerCombat.cs:565, AttackRun.counterMult 119/582) stores the spend struct
- PlayerCombat.BuildEnemyDamagePayload (PlayerCombat.cs:1118-1160): apply counter composition (guard from Parry share, balance from Clash share, etc.) instead of the blanket isParryCounter flag
- PlayerCombat.ComputeClashPower (PlayerCombat.cs:754-767): extra multiplier input point for momentum/counter composition
- ImpactFacts.Merge (Combat/Core/ImpactCameraMath.cs:45-65), ImpactInput/ImpactMath.Intensity (CombatMath.cs:87-143) and ImpactDirector.Play (VFX/ImpactDirector.cs:327-377): distinguish Lost/Crushed, add momentum intensity, one-sided kick for losses
- ClashChoreography.Resolve (VFX/Visual3D/ClashChoreography.cs:27-56) + HeroAnimatorDriver.HandleClash (105) / EnemyAnimatorDriver.HandleClash (233): pass band + momentum so winner/loser reactions differ; subscribe to OnClashResolved to cover Lost
- BrainContext (Enemy/Brain/EnemyBrainCore.cs:132-155) filled at EnemyBrain.cs:524 + UtilityBrain.Score (EnemyBrainCore.cs:191): expose signed per-enemy momentum for Berserker press / Duelist technical defense
- CombatDirector.HandleFact (Enemy/Brain/CombatDirector.cs:319-342): currently drops ClashLost; extend if a global observer of clash outcomes is wanted
- HeroFormController.HandleParryResolved (Player/HeroFormController.cs:242-267): automatic riposte to remove or convert to manual counter window
- Tools/OverhaulHarness/run.sh SRC list (lines ~19-46): add the new pure momentum file; tests in Program.cs groups 7/8/9

### Gaps
1. **[M] §4.3: a clash needs the real physical attack areas and active collision windows of both attacks to meet; attacking at the same time is not enough**
   - Today: Only path (a) BladeClash.Resolve (BladeClash.cs:214-228, via BladeSweep.TryBladeContact 254-265) is geometric. TryEarlyClash (73-84) is the player's blade on the enemy body during the telegraph's last 0.07-0.16s, with no enemy blade. TryTradeClash (162-183) is the enemy blade on the player body plus a pending or active player strike inside reach+0.5 and a cone of arc/2+15 degrees (PlayerCombat.cs:1867-1892). TryChainClash (144-155) needs no geometry at all.
   - Change: Make blade-blade contact the only trigger. Remove TryEarlyClash (a body hit during the telegraph becomes a normal hit or interrupt). Restrict TryTradeClash to cases where both sweeps are active and their segments were within reach+margin in the last 1-2 frames (a dual-sweep overlap grace in BladeSweep), so the same-frame ordering fix is kept. Non-overlapping simultaneous strikes resolve as ordinary trades through ThreatLedger tradeGrace.
   - Risk: Clash frequency will drop sharply. Enemy arcs exist only during EnemyBladeSwing's active phase and blade radii are small (0.12/0.14). Arcs, radii and active durations will need retuning in a real Unity playtest. Bodies hit through the old early path will now take damage.
2. **[S] §4.3: a clash chain forms only when the player actually makes the next attack; no QTE and no automatic sequence**
   - Today: The chain stance (BladeClash.cs:126-155, AdvanceChain 191-206; 0.35s base, +0.2s per clash, 1.4s max) auto-clashes ANY incoming clashable melee hit at timing 0.5. With no live run, ComputeClashPower falls back to a neutral step (PlayerCombat.cs:754-767). It also publishes ChainSustained (BladeClash.cs:358).
   - Change: Delete TryChainClash and its call in EnemyPlayerHitUtility.cs:50-56. Derive chain count from consecutive real clashes against the same enemy, held in the momentum ledger (for example within N seconds), and publish ChainSustained from there.
   - Risk: Removes a safety net that currently turns crowd hits into free clashes. Crowd difficulty goes up, which is what V3 intends.
3. **[M] §4.3: five outcomes (crushing victory, victory, even, defeat, crushing defeat) with distinct mechanics**
   - Today: ClashBand has 4 values: Lost=0, Even=1, Won=2, Overwhelm=3 (CombatMath.cs:4-12), with thresholds in ClashRules (CombatCoreRules.cs:153-155). There is no crushing defeat. ApplyLost (BladeClash.cs:391-418) is a single 0.3s stagger plus the hit landing.
   - Change: Add ClashBand.Crushed = -1 (below Lost, so the existing ordinal >= checks hold) and ClashRules.crushedBelow (e.g. 0.65). Add CombatFactKind.ClashCrushed in the mistake range (50-69, e.g. 60). Extend ClashMath.Resolve/FactOf, ImpactFacts.Merge, GuardRules.BandGain (default currently maps to lost), the XP ledger, RunReport and ThreatBridge.FactOf. Crushed = a long forced punish lock with Dash and Parry also locked, and the enemy gains momentum and an opening.
   - Risk: Switch defaults in other subscribers (GuardMath, OpeningTracker, VariedChainTracker, SkillXpLedger) silently treat unknown kinds as Lost or None, so each one needs auditing.
4. **[L] §4.3 and §4.2: Even = both weapons recoil with a legal new-move chance. Defeat = stagger and lost initiative. Crushing defeat locks out Parry/Dash escapes. Punish locks have separate legal unlock times per command.**
   - Today: Even calls AbortStrikeFromClash plus ApplyExternalStagger(0.14, interrupt=true) (BladeClash.cs:342-353). Lost uses a 0.3s interrupting stagger (401). Any external stagger blocks ALL action kinds (PlayerActionDriver.Gate 140-141). Only Attack has its own lock (AttackLockedUntil, 146). Overwhelm's 'chain is physically cut' depends on EnemyBase.Stun, which super armor can refuse (EnemyBase.cs:476-482).
   - Change: Express clash recoil as forced recovery with per-kind unlock times: attack/clash unlock when the blade recovers, while Dash/Parry unlock earlier on Lost and later on Crushed. Add a small per-kind lock map (in ActionResolver, or next to AttackLockedUntil in Gate) instead of the blanket stagger. For Overwhelm, add an explicit chain-cut that ends the current EnemyBrain sequence and expires its threats regardless of AcceptStun, unless AttackDefinition marks the move as non-interruptible by clash.
   - Risk: Touches the central action gate that every action passes through. Needs careful interaction with ActionResolver buffering and perk control resistance (PerkHooks.ModifyControl).
5. **[M] §4.3: result depends on attack power, weapon mass, contact angle/timing, Tempo, Karsilik Gucu, Vurgu, perks, balance and per-opponent momentum**
   - Today: PlayerPower = weight x heavy/light x tempoTier x accent x timing(1±0.2) x counterMult x sqrt(form) (CombatMath.cs:24-36; PlayerCombat.cs:754-767). Enemy power is a static clashPower per threat (ThreatBridge.cs:130-175). There is no angle, no balance state on either side, no momentum and no perk power hook. The P05 perk only scales balance damage after resolution (BladeClash.cs:92).
   - Change: Add ClashMath.PlayerPower/EnemyPower overloads (or a ClashInput struct) carrying angleQuality01 (from the two sweeps' tip velocities at contact), balance01 of the enemy (EnemyDefenseController current/max stability) and a capped signed momentum ratio bias. Keep the current signatures so the existing tests still compile.
   - Risk: More inputs make outcomes harder to read. Each factor needs an explicit cap so that a guaranteed crushing result cannot occur (V3 forbids that).
6. **[M] §4.3 and §8.1: clash momentum is a temporary, signed physical advantage between two opponents. It does not carry over to another opponent, has an explicit cap, decay, duration and multipliers, the enemy can gain it too, Parry reduces it, Dash separation extinguishes it, and there is no one-sided snowball**
   - Today: None. There is no momentum code anywhere. The nearest thing, SteelEnergy (GuardRules.cs:280-370), is a perk pool with a DistinctRecent per-enemy bonus and must stay separate (§12 P-tree note). Clash state is otherwise global statics (chainCount, LastBand).
   - Change: New pure class ClashMomentumLedger (Combat/Core/ClashMomentum.cs, added to the OverhaulHarness SRC list), owned by CombatCore and reset in ResetEncounter. State: a Dictionary<int enemyId, (float m in [-cap,+cap], lastAt)>. Gains: Overwhelm +a, Won +b, Even +small toward 0, Lost -b, Crushed -a, scaled by (1 - |m|/cap) so it cannot snowball. Decay starts after a delay. Faster decay when distance exceeds a threshold (Tick called from PlayerActionDriver.Update with enemy distances). Parry/PerfectParry on that enemy's threat pull a negative m toward 0. Kill or death removes the entry. Update the ledger from facts (enemyId = ThreatInfo.ownerId) and read it in BladeClash.Apply before Resolve, so a clash uses the previous momentum (the same order as CounterPower). Outputs: power bias, balance-fraction multiplier, push multiplier, recovery multiplier.
   - Risk: Needs a stable enemy key. EntityId uses GetEntityId().GetHashCode(), which is stable for the session. Ledger entries must be cleared for destroyed enemies.
7. **[S] §4.3: opponents judge momentum from observable results (Berserker increases pressure, Duelist switches to technical defense)**
   - Today: CombatDirector.HandleFact (CombatDirector.cs:319-342) maps the clash bands to a generic Clashed outcome in a global EncounterObserver (EnemyBrainCore.cs:9-60) that has no clash rate and ignores ClashLost. BrainContext (132-155) has no momentum field.
   - Change: Add BrainContext.clashMomentum (signed, this enemy's ledger value, enemy-perspective sign), filled at EnemyBrain.cs:524. UtilityBrain.Score weights moves with press or technical/defensive tags by archetype profile.
   - Risk: The AI only reads resolved results (no input reading), so the fairness contract holds. Risk is tuning only.
8. **[S] §4.3: other enemies do not stop just because a clash is happening**
   - Today: Every non-Lost clash grants ClashImmunitySeconds = 0.2s of GLOBAL immunity to all damage (BladeClash.cs:97, 112, 294; read at PlayerCombat.cs:821/1595). IsProtectedFrom(null) also uses a global guard (107).
   - Change: Drop the global immunity, or limit it to same-frame hits from the clashed enemy. Keep only the per-enemy guardedUntil.
   - Risk: Crowd fights get harsher. The same-frame double hit from the same enemy must still be handled by ThreatLedger.
9. **[S] §4.4: the basic Riposte/counter-attack is never automatic; the attack input and its direction come from the player**
   - Today: Human form auto-ripostes on a melee parry: HeroFormController.HandleParryResolved (HeroFormController.cs:242-267) applies damage, Stun, a Riposte fact and a popup.
   - Change: Disable the automatic path (profile.riposteOnMeleeParry false, or remove the code). Publish Riposte from PlayerCombat when a player-initiated attack inside the counter window spends a counter spend whose Parry share is above 0 (the ParrySystem counter window already exists, 368-382).
   - Risk: Human form loses free damage, so Human XP (SkillXpLedger Riposte source) and DPS balance shift.
10. **[M] §8.4: one pool, not four bars, with a limited qualitative effect by source mix (Parry = guard, Clash = balance/physical, Dash = opening, Kanli Kabul = physical damage/pressure)**
   - Today: CounterPower is a single scalar with no composition (TempoEconomy.cs:199-313). The spent multiplier boosts health damage uniformly (PlayerCombat.cs:859-870) and clash power (764). Any counter above 0 tags the payload isParryCounter / EnemyDamageSource.ParryCounter whatever its source (PlayerCombat.cs:1129-1136). counterSource (330-339) is just a last-source UI label.
   - Change: Track per-family contributions inside CounterPower (the same total and cap). Add ConsumeSpend() returning {multiplier, parry, clash, dash, blood shares} and keep Consume() returning the float. Store the spend in AttackRun. In BuildEnemyDamagePayload, scale guard damage by the parry share, stability by the clash share, an opening flag by the dash share, and health/pressure by the blood share, each with a limited multiplier. Set the ParryCounter source only when the parry share dominates.
   - Risk: Changes the damage numbers of every countered hit and the perk hooks that read isParryCounter.
11. **[S] §8.4: an early-cancelled windup does not spend the pool (a whiff does)**
   - Today: Consume() runs at BeginAttackAction (PlayerCombat.cs:565) before any windup cancel (ActionRules.windupCancelUntil01 = 0.35), with no refund path.
   - Change: Add CounterPower.Restore(spend). Call it from PlayerCombat.OnActionEvent when the Hand lane reports a cancel during windup before the commit point. Restore the exact spent amount, with no decay reset and no repeat-state change.
   - Risk: Exploit loop: start, cancel, start. A restore that refreshes lastGainTime would extend the decay delay, so it must not.
12. **[S] §8.4 and §8.1: repetition is reduced across threat, opponent and encounter, not only for back-to-back same type**
   - Today: The repeat falloff only compares the immediately previous family (TempoEconomy.cs:236-253). Alternating Parry and Clash on the same enemy never falls off.
   - Change: Add per-enemy repeat memory to CounterPower.AddDefense (enemyId from the fact) using a small RepeatLimiter or decaying counts. Alternatively scale the gain by the DefenseBudget step already applied in TempoManager.
   - Risk: Ordering tests in Program.cs Counter() and PerkRuntimeTests expect specific gain values.
13. **[M] §11: ImpactDirector decides centrally. Parry = sharp, short, directional; Clash = deep, heavy, wide with directional camera; momentum is readable in animation and sound; normal block, failed Parry, Clash loss and Perfect Kabul are distinguishable. Hierarchy: Perfect Parry < strong Clash < guard/balance break < crushing Clash**
   - Today: ImpactMath.Intensity gives Lost the same +0.18 as Even, and Won +0.30 equals PerfectParry +0.30 (CombatMath.cs:133-140). Every clash gets the same two-sided kick (ImpactDirector.cs:368-374). Choreography ignores the band and momentum (ClashChoreography.cs:27-56). Animator drivers subscribe only to OnClash, which skips Lost (HeroAnimatorDriver.cs:80, EnemyAnimatorDriver.cs:95). Clash audio reuses AudioEventId.PlayerParry (BladeClash.cs:361, 414).
   - Change: Add ImpactInput.clashLostSide and momentum01. Distinguish Lost/Crushed: player-centred local freeze, kick toward the player, lower or higher intensity. Raise Won above PerfectParry and keep Overwhelm/Crushed at the top. Pass band and momentum into ClashChoreography (winner FollowThrough, loser Stagger/BladeUp) and drive the animator from OnClashResolved. Add separate clash audio events by band.
   - Risk: Hitstop stacking limits (ImpactLimiter maxHitstopsPerAttack = 2, 400ms cap) must still hold with chained clashes.

### Constants
- ClashRules.overwhelmAt=1.5, winAbove=1.15, evenFrom=0.85, timingSwing=0.2, tempoTierPower={1,1.05,1.12,1.2,1.3}, accentPower=1.25, heavyAttackPower=1.3, lightAttackPower=0.85 (Combat/Core/CombatCoreRules.cs:150-162; no Resources/CombatCoreRules asset exists, so code defaults are live)
- ClashMath.EnemyPower: light 1, heavy 1.5, boss x1.4 (CombatMath.cs:50-54); AttackDefinition.clashPower default 1 (AttackDefinition.cs:68); EnemyMoveLibrary overrides 1.2-2.0 (EnemyMoveLibrary.cs:140-620)
- Weapon weight: Greatsword/WarHammer 1.35, Scythe 1.25, DemonHand 1.2, Spear 1.05, Katana 0.95, Dual 0.85, default 1 (ClashChoreography.cs:157-166)
- BladeClash.EarlyWindow T0..T3 = 0.16/0.13/0.10/0.07 s; Resolve window max(EarlyWindow, 0.25) (BladeClash.cs:52-58, 225)
- BladeClash.EnemyStagger=0.5 (Won x0.6, Even 0.15), EnemyPush=0.9, PlayerPush=4 x PerkStat.ClashPushbackMult, ClashGuardSeconds=0.6, ClashImmunitySeconds=0.2, ChainBaseWindow=0.35, ChainExtend=0.2, ChainMaxDuration=1.4 (BladeClash.cs:35-128)
- Player recoil: Overwhelm 0.1s non-interrupt, Won 0.1s x0.8 push non-interrupt, Even 0.14s interrupt, Lost 0.3s interrupt (BladeClash.cs:324, 337, 349, 401)
- BladeClash.WonStabilityFraction=0.35 (unused), CombatRulesSO.clashWonFraction=0.35 (used), CombatRulesSO.guardlessBreakFraction=0.6 (CombatRulesSO.cs:77-79); retired TempoGain=15, StabilityDamage=1000, RiposteBonus=0.75
- Blade radii: player BladeSweep.bladeRadius=0.12, EnemyBladeSwing.bladeRadius=0.14, ParryBladeGuard 0.15 (BladeSweep.cs:25, EnemyBladeSwing.cs:16, ParryBladeGuard.cs:36)
- TempoEconomyRules counter: counterCap=1.5, counterParry=0.10, counterPerfectParry=0.20, counterDodge=0.15, counterLastMomentDodge=0.30, counterClash=0.40 (Even x0.5), counterBloodAccept=0.25, counterRepeatFalloff=0.5, counterDecayDelay=4, counterDecayPerSecond=0.1, counterLossOnLightHit=0.1, counterLossOnHeavyHit=0.3 (CombatCoreRules.cs:124-137)
- Defense Tempo: gainClash=10 (Even x0.5), defenseBudget=24, defenseStepFactors={1,.6667,.3333,0} (CombatCoreRules.cs:91-122; TempoEconomy.cs:86-88)
- ImpactMath clash intensity: Overwhelm +0.45, Won +0.30, Even/Lost +0.18; perfectParry +0.30, parry +0.28, guardBreak +0.22, balanceBreak +0.15, counter +0.4 x (mult-1) (CombatMath.cs:122-143)
- ImpactRules: normalFrom=0.2, heavyFrom=0.5, specialFrom=0.78, maxHitstopsPerAttack=2, maxOrdinaryRealMs=400, slowMotionMinInterval=1.2, impulsePeak=0.3 (clash min power 0.45) (CombatCoreRules.cs:165-211; ImpactDirector.cs:371)
- ThreatLedger.tradeGraceSeconds (trade refund window used by BladeClash.cs:259)
- SteelEnergy (perk Celik): lostGain 5, evenGain 15, wonGain 25, overwhelmGain 35, distinctBonus 12, power scale 1..1.6 (GuardRules.cs:280-326; values per GuardPerkTests)

### Tests encoding V2
- Tools/OverhaulHarness/Program.cs Clash() 505-524: band thresholds (1.5 Overwhelm, 1.2 Won, 1.15/0.85 Even, 0.84 Lost), dagger bad timing loses to 1.5, dagger good+Tempo+accent+1.2 counter >= Even, greatsword average timing crushes a normal hit, FactOf(Lost)=ClashLost. Adding a Crushed band below Lost changes what 0.84 maps to if crushedBelow > 0.84, and momentum or angle inputs change the PlayerPower expectations.
- Tools/OverhaulHarness/Program.cs Counter() 451-502: PerfectParry -> 1.20, varied defenses stack to 1.50 cap, Consume returns everything, the second same-family repeat gives half (474), a clash's gain carries to the next attack (482), heavy hit loss and decay. Breaks if the repeat model becomes per-enemy, if composition changes the cap math, or if Consume semantics change.
- Tools/OverhaulHarness/F2CoreTests.cs 46-61: AddExternal is max-not-sum, Consume returns the cap, and 'ayni saldiri kendi carpismasiyla beslenmez' (1+counterParry spent, then 1+counterClash pending). 101-111: Timing01 values, EnemyPower(boss heavy)=2.1, a sword at 0.5 timing is Even vs light, Lost vs boss heavy, and a strong build Overwhelms a boss. Momentum bias in Resolve would alter these if applied by default.
- Tools/OverhaulHarness/ImpactTests.cs 26-43: Parry is Normal class, PerfectParry is Heavy class, Overwhelm is more intense than Even. Raising Won above PerfectParry or splitting Lost from Even needs new assertions; an existing PerfectParry class check may shift if the intensity weights are retuned.
- Tools/OverhaulHarness/Program.cs Impact() 527+: ImpactMath.Plan classes for dagger/sword/hammer/accent+counter 1.5/execution. Affected if the counter or clash intensity weights change.
- Tools/OverhaulHarness/PerkRuntimeTests.cs 216-222: I03 Karsilik Gucu x1.25 for BloodAccept and the cap held across alternating BloodAccept/ClashWon (relies on the back-to-back family falloff). 358: VariedChainTracker maps ClashEven to the Clash family. 368: OpeningTracker opens on ClashOverwhelm but not ClashEven. All need updating for a new Crushed fact or band.
- Tools/OverhaulHarness/GuardPerkTests.cs 147-200: SteelEnergy.OnClash band gains and distinct-enemy bonus, TryDischargeWave only on Won/Overwhelm, GuardMath.IsClashKind/BandOf. A new ClashBand.Crushed must be added to BandGain and BandOf; these encode that the Celik pool is per-band and separate from momentum.
- Tools/OverhaulHarness/SkillTreeTests.cs 679-680: ClashLost gives -4 Parry XP. A new ClashCrushed fact needs an XP decision so that one event is not double-penalised (§12 negative XP rule).
- Tools/OverhaulHarness/RunReportTests.cs 115-167: run report counts ClashLost/Won/Overwhelm/Even and lists ClashLost among mistakes. A new kind must be categorised.
- No harness test covers BladeClash itself (MonoBehaviour/static with Unity types). The removal of the chain/early/trade paths and the five-outcome behaviour can only be verified in Play Mode.

## enemy-brain

### Summary
TODAY (verified in source, branch feature/combat-v3): Every converted enemy derives from EnemyBrain (Enemy/Brain/EnemyBrain.cs:19), driven by the pure EnemyStateMachine (EnemyBrainCore.cs:341): Observe/Position -> Prepare -> Commit -> Recover, plus Staggered and Broken. Decisions happen only in Observe/Position, every 0.12 s (EnemyBrain.cs:101, 360-364). UtilityBrain.IsValid/Score (EnemyBrainCore.cs:168/191) filter and weight AttackDefinition data from EnemyMoveLibrary (EnemyMoveLibrary.cs:96). The CombatDirector ThreatBudget and StrikeFairness gate every attack (EnemyBrain.cs:495-518). The only player-behaviour inputs are one room-global EncounterObserver (EnemyBrainCore.cs:9, fed in CombatDirector.HandleFact :319) and two global bools, PlayerAttacking (true within 3.5 u, EnemyBrain.cs:535) and PlayerRecovering. Nothing models pressure per enemy.

Enemy active defense today: (1) a passive guard meter in EnemyDefenseController.ResolveDamage (:274-313). Duelist raises it whenever it is idle and in range (EnemyDuelist.cs:103). Warden raises it in every state except Commit and Recover (EnemyWarden.cs:143), so it also guards during its own windup. guardDuringWindup moves (the Duelist counter and guard stance) raise it too. (2) The Dasher 'evade' stance, which can be chosen only while the player's attack is in windup (EnemyDasher.cs:144). Enemies cannot parry or perfect-parry the player in any form. When an enemy blocks, the player's swing is not affected at all: PlayerCombat.HandleHit (:931) ignores result.guardApplied, the hit still pays hit-Tempo (:940), and the combo goes on. The one exception is the Warden's front block, which staggers the player 0.2 s with knockback 7 and calls TempoManager.AddTempo(-8) directly (EnemyWarden.cs:509-521). Enemies with no guard and Low poise (Melee, Duelist off-guard, Assassin) are interrupted for 0.2 s by every player hit (ShouldInterrupt, EnemyDefenseController.cs:510-522). This is the mechanism behind the 'LMB spam wins' report.

Range: a move can start anywhere up to maxRange. Prepare calls Motor.Stop (EnemyBrain.cs:613), so there is no approach step. Melee slash has maxRange = reach = attackRange + 0.1 = 2.2 (EnemyMelee.cs:74-75), and the procedural BladeSweep arc reaches 2.2 + 0.14 blade radius from the body centre, plus the player's collider. The slash therefore lands from about 2.5 u, well beyond the 3D sword. Lunge moves start from 4.2 (Melee), 3.5 (Assassin) and 6 (Berserker charge).

Tracking: aim follows the player only for trackSeconds (default windup x 0.5), which ends before commitAt01 (0.35-0.5). Lunge direction and speed are fixed at commit (EnemyBrain.cs:674-681, DashFixed), so nothing tracks after commitment. The idle turn rate is 540 deg/s (:147) and the Warden shield turns at 40 x 14 = 560 deg/s.

Parry reaction: ParrySystem (:604) calls ParryReaction.Apply (IParryReactive.cs:31). Normal and Perfect Parry give the same 0.45 s stun (CombatRules.asset parriedStunSeconds). Perfect only adds a guard break on targets that have a guard. Duelist, Warden and Caster scale the stun by tempo tier but react the same way otherwise. The stun goes through Machine.Interrupt (EnemyBrainCore.cs:509): it puts a cooldown only on the parried move, clears the follow-up (so every chain is cut, including the Berserker's) and returns to Observe. The enemy can then pick any other move that is off cooldown about 0.45 s + 0.12 s later. Nothing sets a 'parried' recovery or a decision delay. That is the 'attacks again instantly' report. A bug: Enemy_Melee.asset has hasGuard=1 (guard capacity 50, never raised). On a Perfect Parry, ApplyDefault breaks that guard and then skips the stun (IParryReactive.cs:57-59), so a Melee loses less to a Perfect Parry than to a normal one.

Assassin regression (git show 4b994bc vs current file): before the conversion it closed in invisibly to the player's position, or to a 0.8-1.45 u side offset at T1+. It showed itself for about 0.15 s, then made a homing lunge (MoveTowards the player, 22 u/s, 0.12 s), and only then swung, aimed at the player's current position. After the conversion it holds a ring 2.5-3.2 u out (3.6+ while waiting on the budget). It is fully visible for the whole fair windup, its aim freezes after 0.15 s, the lunge direction is fixed, and the 0.1 s blade sweep runs at the same time as the 2.2 u lunge instead of after it. The stab often misses from ring distance, and the attack is announced from far away. It turns invisible again during Recover. The 0.3 'semi-visible' alpha draws the same as 0, because the visuals hide everything below 0.5. The T3 double-reposition feint and the orbit refresh were dropped.

### Seams
- EnemyBrain.BuildContext (Enemy/Brain/EnemyBrain.cs:520-545): add per-enemy AttackPressure (repeat, weight, direction, hits on me, spacing) to BrainContext (EnemyBrainCore.cs:132-155).
- EncounterObserver (EnemyBrainCore.cs:9-60): template for a pure per-opponent AttackPressure class. Feed it from CombatDirector.HandleFact (CombatDirector.cs:319-342) using CombatFact.enemyId on HitLanded/AttackStarted, or from an EnemyBrain fact listener.
- UtilityBrain.IsValid/Score (EnemyBrainCore.cs:168-228): score defensive NonAttack moves (block, parry, evade, step-back, armored counter) by pressure. Today only AntiAggression tags exist, multiplied by the global AttackRate (:217).
- Per-archetype defense-choice step: a new virtual on EnemyBrain, e.g. ChooseDefense(PlayerSwingInfo), called from PlayerCombat.HandleHit before damage (Player/PlayerCombat.cs:897, where the BladeClash.TryEarlyClash pre-damage precedent already sits) and/or at the player's AttackStarted fact (as Dasher already gates evade, EnemyDasher.cs:144-156). It must respect Machine.CanDecide and committed state (EnemyBrainCore.cs:387, 417).
- EnemyDefenseController.ResolveDamage guard branch (EnemyDefenseController.cs:274-313) plus IsHitInsideGuardArc (:541): add blocked/parried/perfectParried outcome flags to EnemyDamageResult (EnemyDefenseTypes.cs:149) so the player side can rebound or cut the chain.
- PlayerCombat.HandleHit after enemy.TakeDamage (PlayerCombat.cs:931-933): read the block/parry result to stop the swing, publish a new CombatFact (e.g. AttackBlocked/AttackParriedByEnemy), skip hit-Tempo (:940) and apply lane-specific punish locks through ActionResolver instead of PlayerController.ApplyExternalStagger -> PlayerActionDriver.InterruptAll (PlayerController.cs:533-559).
- ParryReaction.Apply/ApplyDefault/MeleeContext (Combat/IParryReactive.cs:31-77): make the reaction per move and per archetype (normal vs perfect duration, chain survives a normal parry). Fix the guard-break-skips-stun path (:57-59).
- EnemyStateMachine.Interrupt (EnemyBrainCore.cs:509-530): add a distinct Parried/PerfectParried reaction state or recovery, keep PendingFollowUpId for chains that survive a normal parry, and set a post-reaction decision delay (EnemyBrain.DelayNextDecision :239).
- EnemyBrain.AcceptStun/OnStunApplied/RunParryReaction (EnemyBrain.cs:819-858) and archetype OnParryReaction (EnemyDuelist.cs:254, EnemyWarden.cs:402, EnemyCaster.cs:163): per-archetype parry identity (Duelist recovers its blade, Warden loses stance, Assassin revealed and lunge cut, Berserker chain weakened, Colossus limb reaction).
- AttackDefinition (Enemy/Brain/AttackDefinition.cs:54-118): new data fields such as approachDistance/strikeReach, sweepDelay (sweep starts when the lunge reaches range), parriedRecovery, perfectParryRecovery, chainSurvivesParry and a defense tag.
- EnemyBrain.TickPrepare/TelegraphAttackMove/ExecuteCommit (EnemyBrain.cs:609-629, 177-180, 192-197): separate approach from strike, delay the sweep relative to the lunge, and size the telegraph from real geometry.
- EnemyBrain.IdleTurnDegreesPerSecond and the Recover turn (EnemyBrain.cs:147, 330-333), plus EnemyWarden.IdleTurnDegreesPerSecond (EnemyWarden.cs:119): limit instant turning toward a player who got behind, and the shield's 180-degree turn.
- EnemyAssassin.RefreshVisibility/TickPositioning/OnMovesBuilt/OnMoveRecover (EnemyAssassin.cs:311-331, 163-189, 75-99, 147-152) plus EnemyAnimatorDriver.hideBelowAlpha (VFX/Visual3D/EnemyAnimatorDriver.cs:38) and TempoNeonCharacters.HandleAlpha (:237): stealth tiers.
- StrikeFairness DefenseProfile.Parry and CombatDirector.RefreshDefenseProfile (Enemy/Brain/StrikeFairness.cs:38-46, CombatDirector.cs:124-142): V3 success-based parry cooldown and handStopsChain semantics.
- EnemyMoveLibrary per-archetype lists (EnemyMoveLibrary.cs:118-405) and the OnMovesBuilt overrides: the place for V3 repertoires, including the defensive moves.

### Gaps
1. **[L] §3.3: enemies choose between block, parry, slip, armored response and punish according to identity; Attack Pressure is an internal input**
   - Today: No enemy parry or perfect parry exists. Defense = passive guard meter (Duelist when idle and in range, EnemyDuelist.cs:103; Warden always except Commit/Recover, EnemyWarden.cs:143), the guardDuringWindup moves (Duelist counter/guard, EnemyMoveLibrary.cs:171-182) and the Dasher evade (EnemyDasher.cs:144). Pressure = one room-global EncounterObserver (EnemyBrainCore.cs:9) plus the PlayerAttacking bool within 3.5 u (EnemyBrain.cs:535).
   - Change: Add a pure per-opponent AttackPressure class (next to EncounterObserver, in the harness SRC). Feed it from CombatFacts that carry enemyId (AttackStarted direction and weight, HitLanded on me, blocked/parried outcomes). Add it to BrainContext. Add an EnemyBrain.ChooseDefense virtual, evaluated at the player's AttackStarted and at the pre-damage point PlayerCombat.cs:897, that may only fire in Observe/Position or the Recover tail. Defensive options are NonAttack AttackDefinitions with their own windup, so readiness rules still apply.
   - Risk: Reading the AttackStarted fact during the player's windup is close to reading input. It must use a visible windup and a minimum reaction latency, or it turns into auto-parry. StrikeFairness and the budget do not model enemy defensive moves.
2. **[M] §3.3: a block consumes guard, a suitable physical block can rebound the weapon, an enemy Parry cuts the chain, a Perfect Parry opens a heavier gap**
   - Today: PlayerCombat.HandleHit (Player/PlayerCombat.cs:931-933) never reads result.guardApplied. The swing and combo continue, and hit-Tempo is still granted (:940). Only the Warden front block reacts: player stagger 0.2 s, knockback 7, and direct TempoManager.AddTempo(-8) (EnemyWarden.cs:509-521), which bypasses the CombatFact bus.
   - Change: Extend EnemyDamageResult with blocked/parried/perfect flags (EnemyDefenseTypes.cs:149). PlayerCombat cancels the run, publishes new fact kinds (blocked/rebound/enemy-parried) and routes Tempo loss through TempoEconomy subscribers. Apply rebound as an ActionResolver lane lock, not as InterruptAll.
   - Risk: Touches the Combat/** contracts (combat-contracts rule) and the Tempo/XP subscribers. OverhaulHarness fact-count tests may change.
3. **[M] §1.2/§3.3: LMB spam should not trivially kill; the enemy fights back**
   - Today: Low poise with interruptResistance < 0.85 means every player hit interrupts for 0.2 s (EnemyDefenseController.cs:510-538). EnemyBrain.OnStunApplied -> Machine.Interrupt cancels any windup that is not committed and super-armored (EnemyBrain.cs:836-846). Melee, Duelist (off guard), Assassin, Caster and others are all poiseLevel 0 in their assets.
   - Change: Make hit-interrupt per move and phase (e.g. no flinch after commitAt01 for light attacks, or a flinch budget per pressure window), and let high pressure raise defensive choice rather than stun-locking.
   - Risk: Changes the feel of every normal fight. Interacts with perk hooks that rely on interrupts.
4. **[M] §4.1: the reaction depends on the result and the attack; a Perfect Parry stops most attacks and opens a gap; reactions are per archetype**
   - Today: One stun for both results: 0.45 s (CombatRulesSO.cs:54, asset :40). isPerfect only changes breakGuard (CombatMath.cs:416). The stun goes through Machine.Interrupt: cooldown only on the parried move, follow-up cleared, back to Observe (EnemyBrainCore.cs:509-530). The next decision comes about 0.12 s later with any other move that is off cooldown, so the enemy re-attacks about 0.6 s + windup after a parry.
   - Change: Add parriedRecovery/perfectParriedRecovery to AttackDefinition and a reaction state (or a Staggered variant) in EnemyStateMachine, plus a DelayNextDecision after the reaction. Per-archetype OnParryReaction: Melee steps back, Duelist recovers its blade, Warden loses stance (guard and turn penalty), Assassin is revealed and its lunge cut, Berserker chain power reduced, Colossus limb recoil.
   - Risk: Longer recoveries overlap with StrikeFairness (which assumes parry cuts the chain) and with director budget leases.
5. **[S] §4.1: Perfect Parry must not be weaker than a normal parry**
   - Today: Enemy_Melee.asset hasGuard=1, so the GuardMeter has capacity 50 but the guard is never raised. On a Perfect Parry, ParryReaction.ApplyDefault breaks the guard and then skips Stun (Combat/IParryReactive.cs:57-59). EnemyBrain.HandleGuardBroken does not interrupt an attack without guardDuringWindup (EnemyBrain.cs:868-879). A Melee hit with a Perfect Parry therefore keeps its Commit->Recover with no stun.
   - Change: ApplyDefault always applies the (longer) perfect-parry stun and breaks the guard in addition, or Melee gets no guard meter.
   - Risk: ReviewFix2Tests lines 197-203 encode the current BreaksGuard semantics.
6. **[M] §4.1/§6.1: a normal Parry blocks only the current hit of fluid or heavy chains; a Perfect Parry can cut; the Berserker chain is not cut by every normal parry**
   - Today: InParryReaction bypasses all armor (EnemyBrain.cs:821; EnemyBerserker.cs:46; EnemyColossus.cs:42), and Interrupt clears PendingFollowUpId (EnemyBrainCore.cs:526). Every parry cuts every chain. DefenseProfile.handStopsChain=true assumes the same (StrikeFairness.cs:44).
   - Change: Add AttackDefinition.chainSurvivesParry (normal) and resolve the chain in RunParryReaction: guard damage plus a short recoil while keeping the follow-up for armored chains. Update StrikeFairness so handStopsChain becomes per strike.
   - Risk: The StrikeFairness solver and the PrePlayAudit replay assume chain cutting. A surviving chain can create an indefensible sequence that the schedule must then model.
7. **[M] §5/§1.2: approach is separate from the real strike; range matches the animation; no instant long-range hits**
   - Today: A move is valid at distance <= maxRange (EnemyBrainCore.cs:175), and Prepare stops motion (EnemyBrain.cs:613). For slashes maxRange == reach (Melee 2.2, EnemyMelee.cs:74-75). The BladeSweep outer radius = reach plus 0.14 blade radius, measured from the body centre (EnemyBladeSwing.cs:16, BladeSweep.cs:314-316), so contact happens at about 2.5 u. Lunges start from 4.2 (Melee), 3.5 (Assassin) and 6 (Berserker charge, 15 u/s) (EnemyMoveLibrary.cs:125, 206, 262).
   - Change: Split each attack into an approach step (closes to strikeReach in Position or an early-Prepare walk) and a strike whose maxRange = strikeReach minus the player's radius. Derive reach from the weapon/animation data (CombatAnimationSetSO) instead of attackRange. Keep explicit lunge moves only with their own warnings.
   - Risk: Every move list and the harness Validate/Library checks change. Enemies will feel slower to engage, which may need director tuning.
8. **[S] §5/§6.1: no tracking after commitment; the miss is recovered from; no instant turn toward a player behind**
   - Today: No tracking after commit (good): CanTrack ends at trackSeconds, which defaults to windup*0.5 and so ends before commitAt01, and the lunge is DashFixed (EnemyBrain.cs:637-641). But the idle turn is 540 deg/s (EnemyBrain.cs:147), Recover still turns at 189 deg/s (:332), and the Warden shield turns at 560 deg/s scaled by tempo (EnemyWarden.cs:119).
   - Change: Add per-archetype turn rates, slow the turn during and right after Recover, and give the Warden shield a turn cap plus a turn-commit delay. Optionally track until commitAt01 to remove the dead zone between trackSeconds and commit.
   - Risk: Back attacks become very strong against the Colossus/Warden. Tune together with BalanceDamageMultiplierFor.
9. **[S] §3.3: an enemy cannot switch to defense without reason during its attack**
   - Today: The Warden shield is up during its own punish windup (IsDefenseGuardActive excludes only Commit/Recover, EnemyWarden.cs:143-144). Duelist counter and guard raise the guard during windup (guardDuringWindup), which is designed.
   - Change: Restrict passive guard to Observe/Position (plus explicitly tagged guarded windups), and make guarded windups an explicit move flag that is visible in the telegraph.
   - Risk: The Warden becomes easier to open from the front; the V3 Warden counter-risk has to come from shield-bash responses instead.
10. **[M] §3.4: Warden shield is directional and physical; front light spam gives low guard pressure, recoil and counter risk; heavy attacks, Perfect Parry, strong Clash, flank/back and special moves are alternatives**
   - Today: Shield = GuardMeter capacity 90, arc 120 deg, 90% health reduction, regen 30/s after 1 s (EnemyWarden.cs:132-140). Sides take x0.5-0.78 health, the back takes x1.5 balance (:237-252). Each front block hard-staggers the player 0.2 s (:509-521). 'punish' is unparryable (EnemyMoveLibrary.cs:191), so a Perfect Parry can only beat 'shove'. There is no shield-bash counter decision and no heavy-vs-light guard-damage distinction beyond raw damage.
   - Change: Weight guard damage by player attack weight (light spam is low). Replace the automatic per-hit stagger with a pressure-driven shield-bash response move (parryable, so Perfect Parry breaks the stance). Expose the shield as a separate physical state from GuardMeter.Broken.
   - Risk: Warden fights change a lot; the elite Living Wall interplay needs a re-check.
11. **[L] §6.1 repertoire table**
   - Today: Melee: slash, slash_back, lunge (+elite rend x3). Duelist: h_slash, overhead, thrust, delayed, feint, feint_cut, double, double2, counter, guard (+elite debt_bash/cleave). Warden: punish, shove (+berserk_charge). Assassin: stab, flank_stab (+elite shadow_echo). Berserker: chain1-3, charge. Colossus: ground_slam, sweep. Caster: bolt, overcharge. Deadeye: aim_shot, reposition, control_shot, echo_refire. Trapper: trap. Resonator: sound_burst, rally, tempo_static. WardenLinker: guardian_link, warden_call. Dasher: shot, side_dash(2), evade (+elite false_exit chain). Kamikaze: fuse, chain_fuse. (EnemyMoveLibrary.cs:118-405)
   - Change: Add defensive and identity moves as AttackDefinition data: Melee vertical/thrust/double plus simple block and step-back; Duelist parry/perfect parry; Warden shield bash, heavy cut, charge, sweep, counter; Assassin rear cut, double strike, slip, fast punish; Berserker wide sweep, leap, armored counter; Colossus crush, kick, limb attacks, regional armor; Caster fan/delayed.
   - Risk: Needs animation clips (the CombatAnimationLibrary motion set is only 11 motions). Placeholder Berserker/Colossus assets are unfinished.
12. **[L] §4.2: real punish windows; a lost Clash or an enemy Parry opens commands at different times; Assassin fast punish**
   - Today: There is no enemy parry. A lost Clash gives player stagger 0.3 s (BladeClash.cs:401), and ApplyExternalStagger -> PlayerActionDriver.InterruptAll locks every lane for the same time (PlayerController.cs:533-559). The Assassin 'punish window' is the reverse: the enemy itself is slowed and visible at T3 (EnemyAssassin.cs:150-158, 340).
   - Change: Add a forced-punish lock class in ActionResolver/CooldownLedger with per-lane release times (attack tied to blade recovery; Dash/Parry/move earlier). Enemy punish moves get a 'punish' tag that is valid only while PlayerPunishLocked is observed, never when a hidden cooldown is read.
   - Risk: Crosses into the player/core area. StrikeFairness must allow self-inflicted guaranteed punishes and still forbid them for flawless play.
13. **[M] §6.1 Assassin regression: almost invisible while positioning, a short silhouette/sound cue in windup, clear during the lunge, open in recovery; real lunge hitbox; Perfect Parry cuts the lunge and breaks stealth**
   - Today: Pre-brain version (git 4b994bc:Assets/_Project/Scripts/Enemy/EnemyAssassin.cs:93-187): it approached the player directly or at a 0.8-1.45 u orbit offset while invisible, showed itself about 0.12-0.15 s, made a homing MoveTowards lunge (22 u/s, 0.12 s), then swung aimed at the player's current position. Current (EnemyAssassin.cs:163-189, 311-319, 75-84): holds a ring 2.5-3.2 u (3.6+ when refused), alpha 1 for the whole windup and commit, aim frozen after 0.15 s, lunge 2.2 u DashFixed, and the 0.1 s BladeSweep starts together with the lunge (EnemyBrain.cs:674-697), so the arc mostly passes before the body arrives. Invisible again during Recover. Partial reveal alpha 0.3 renders the same as 0 (hideBelowAlpha 0.5, EnemyAnimatorDriver.cs:38; TempoNeonCharacters.cs:237). T3 double reposition and orbitRefreshInterval are unused. Not IParryReactive, so it gets the generic 0.45 s stun.
   - Change: Stealth tiers: invisible while positioning, silhouette at a pre-commit point (with a sound cue), full during commit, open during recover (alpha 1 plus slowed movement). Close the ring to about attackRange + 0.5 while invisible, then lunge. Move the sweep start to the end of the lunge, or sweep from the lunge endpoint (sweepDelay = lunge time). Track until commitAt01 (about 0.7), then freeze. Implement IParryReactive: a Perfect Parry halts the lunge and reveals it for N seconds. Raise semi-visible alpha above 0.5 when only Assassins remain.
   - Risk: A closer invisible approach can make hits unavoidable. It must keep the fair windup with a visible cue and go through StrikeFairness.
14. **[M] §6.2: StrikeFairness V3 must consider directional defense, real action locks and fast re-use after a successful defense**
   - Today: DefenseProfile.Parry uses the fixed ActionRules parryCooldown 1.2 and parryRecovery 0.08 with handStopsChain=true (StrikeFairness.cs:38-46, CombatCoreRules.cs:23-33). Director defaults: Capacity 3, MaxAttackers 2 (EnemyBrainCore.cs:582-584).
   - Change: Make the profile success-based (a short re-use after a successful parry) and per strike for chain cutting. Add direction (angular separation of simultaneous strikes) as an input.
   - Risk: The solver's search space grows (MaxNodes 4000). PrePlayAudit replays must be rewritten.

### Constants
- parriedStunSeconds=0.45, parriedBossInterruptSeconds=0.25 (Resources/CombatRules.asset:40-41; CombatRulesSO.cs:54)
- minWindup=0.22, minHeavyWindup=0.35 (CombatRules.asset:38-39)
- guardBrokenSecondsByClass={1.3,1.1,0.8,0.6}, guardRebreakLockByClass={0,2.5,4,6}, balanceBreakGapByClass={0,2,5,8}, guardlessBreakFraction=0.6 (CombatRulesSO.cs:77-87, defaults, not serialized in the asset)
- ActionRules parryStartup=0.10, parryCooldown=1.2, parryRecovery=0.08, dashCooldown=0.45, dashInvulnerabilitySeconds=0.12, dashRecovery=0.06 (Combat/Core/CombatCoreRules.cs:23-33)
- EnemyBrain DecisionInterval=0.12, IdleTurnDegreesPerSecond=540, Recover turn=540*0.35, playerAttacking radius=3.5, engaged timeout=2.5 (EnemyBrain.cs:101,147,332,349,535)
- UtilityBrain VarietyBand=0.55, RepeatPenalty=0.4, StreakPenalty=0.15, AdaptStrength Trained 0.5/Veteran 1.2/Master 1.8 (EnemyBrainCore.cs:164-166,230-239)
- ThreatBudget Capacity=3, MaxAttackers=2, HeavyGapSeconds=0.6, StarvationSeconds=2.5 (EnemyBrainCore.cs:582-611)
- GuardMeter defaults RegenDelay=1.5, RegenPerSecond=20, BrokenSeconds=1.3 (EnemyBrainCore.cs:790-792)
- Hit interrupt: base 0.2 s (crit 0.28) x poise {Low 1, Medium 0.65, High 0.35, SuperArmor 0} (EnemyDefenseController.cs:529-538); ExpireOwnThreats when stun >= 0.25 (EnemyBase.cs:482)
- AttackDefinition defaults: windup 0.5, active 0.14, recovery 0.6, commitAt01 0.35, trackSeconds 0.25 (library A(): windup*0.5), trackDeg 220, maxRange 2.2, reach 2.1, arc 90 (AttackDefinition.cs:71-91; EnemyMoveLibrary.cs:81)
- Melee slash reach=maxRange=attackRange(2.1)+0.1, arc 80; lunge 2.2-4.2, lungeDistance 1.6 (EnemyMelee.cs:74-76; EnemyMoveLibrary.cs:120-128)
- Assassin attackRange 1.4, stab windup 0.32, commit 0.5, track 0.15 s @300 deg/s, range 0.6-3.5, lunge 2.2, active 0.1, arc 140; flank 1.5-3.8, lunge 2.6; ring = attackRange*1.8 (refused 2.6) + orbitDistance*0.5; retreatDuration 1.6; semiVisibleAlpha 0.3 (EnemyAssassin.cs:31-41,184; EnemyMoveLibrary.cs:206-215)
- Assassin pre-brain: preAttackVisibleTime 0.15 x {1,0.9,0.78,0.78}, lunge MoveTowards 22 u/s for 0.12 s, attack trigger dist <= attackRange*2.5, orbitDistance {0,0.8,1.25,1.45} (git 4b994bc EnemyAssassin.cs:101,136-160)
- EnemyAnimatorDriver.hideBelowAlpha=0.5 (VFX/Visual3D/EnemyAnimatorDriver.cs:38); TempoNeonCharacters alphaHidden < 0.5 (:237)
- Duelist guard capacity = blocksToBreakGuard(3)*17.5, arc 140+tier bonus, healthReduction 0.85, regen 22/s after 1.2 s; passive guard radius attackRange+1.15; idle turn 320 (EnemyDuelist.cs:36-46,89-100)
- Warden guard capacity 90, arc 120, healthReduction 0.9, regen 30/s after 1 s; shield turn 40*14 deg/s x tier {1,0.88,0.72,0.58}; front-block player stagger 0.2 s, knockback 7, tempo steal 8, punish cooldown 0.2 (EnemyWarden.cs:52-56,119,132-140)
- Berserker chainArmorThreshold 0.9, openingBalanceMultiplier 1.6; Colossus staggerImmunityBelow 0.5, balance front 0.6/flank 1.5/back 2.2, turn 110 (EnemyBerserker.cs:13-15; EnemyColossus.cs:14-20)
- EnemyBladeSwing bladeRadius 0.14, innerRadius 0.25 (EnemyBladeSwing.cs:16-18)
- Enemy data attackRange: Melee 2.1, Berserker 2.2, Colossus 2.6, others 1.5 (ScriptableObjects/Enemies/Normal/*.asset)

### Tests encoding V2
- Tools/OverhaulHarness/EnemyBrainTests.cs:114-171 BrainMachine: Interrupt semantics. Only the interrupted move goes on cooldown, follow-up is cleared, Staggered -> Observe directly, super armor blocks short stagger only after commit, a shorter stagger does not extend. Changes if V3 adds a parried-reaction state or a chain that survives a parry.
- Tools/OverhaulHarness/EnemyBrainTests.cs:52-110 BrainChoice: UtilityBrain validity and score, including 'surekli saldiri -> gard artar' (:103) and the follow-up rules. Changes if pressure-driven defense scoring replaces the global observer.
- Tools/OverhaulHarness/EnemyBrainTests.cs:260-272 BrainObserver: EncounterObserver API and global rates. Affected if pressure moves per enemy.
- Tools/OverhaulHarness/EnemyBrainTests.cs:175-226 BrainBudget: Capacity 3 / MaxAttackers 2 / heavy gap. Affected by the §6.2 threat-complexity director.
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:26-98 BrainLibrary: every library list passes Validate (fair windup, commit, track <= windup). Also the fixed Duelist repertoire id list (:51), 'Vahsi zinciri super zirhli' TrueForAll superArmor and chain3 recovery >= 1.2 (:60-61), and the Colossus area move. These change when repertoires, reach fields or chain-survives-parry flags are added.
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:100-135 BrainCounterFeint: the counter is valid only when playerAttacking (the global 3.5 u bool); feint timing.
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:163-210 BrainGuardLock / BrainBreakLimiter: GuardMeter rebreak lock and break-gap semantics (V3 §3.4 guard vs balance split may change them).
- Tools/OverhaulHarness/EnemyBrain2Tests.cs:308-331 B2ReactionRules: EnemyReactionRules.EvadeAllowed (only during the player's attack windup) and BossAcceptsStun (parry reaction always stuns the boss).
- Tools/OverhaulHarness/EnemyBrain2Tests.cs:42-120 B2ConvertedMoves / B2Intelligence: Dasher side/evade data and default intelligence per archetype.
- Tools/OverhaulHarness/ReviewFix2Tests.cs:197-203: ParryReactionRules.ShouldDispatch and BreaksGuard. Perfect breaks guard only on guarded targets and normal never does. This encodes the Melee perfect-parry-skips-stun path indirectly.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:144-190, 331: DefenseProfile.Parry(…0.15 window, 0.5 max) and handStopsChain chain-cut replay. V3 success-based cooldown and per-strike chain cutting change these.
- StrikeFairness solver tests in Tools/OverhaulHarness/ReviewFix4Tests.cs / ReviewFix5Tests.cs (grep DefenseProfile/StrikeSchedule): built on the V2 fixed parry cooldown.

## director-encounter

### Summary
CombatDirector (Enemy/Brain/CombatDirector.cs) is a per-scene singleton that RoomManager resets each room (RoomManager.cs:140-142) and that SetCrowdWave reconfigures (CombatDirector.cs:95-99). It holds three pure parts. (1) ThreatBudget (EnemyBrainCore.cs:569-760) keeps leases. Cost comes from AttackDefinition.threatCost: Light 1, Heavy 2, Area 3 (AttackDefinition.cs:120-128). Non-attacks cost 0. Lease length is windup + active + 0.35s (EnemyBrain.cs:508). Capacity and MaxAttackers come from DirectorBudgetRules (EncounterDensity.cs:105-140). The default is 3/2 for Normal, 4/3 for Elite, MiniBoss and Boss, 4/3 for a crowd wave, plus 1 capacity on Hard. CombatRules.ExtraMeleeSlots adds 1 to both when RoomPressure >= 0.85 (CombatRulesSO.cs:173, CombatDirector.cs:108-115). Perk O26 can cut MaxAttackers by 1. There is a 0.6s gap between heavy grants, a fair FIFO queue with 2.5s starvation reservation, and 1s waiter staleness. Boss, Caster and Deadeye are always exempt, and so are Dasher ranged moves and Kamikaze chain_fuse. Exempt enemies consume capacity but are never refused (EnemyBrain.cs:105-109). (2) StrikeSchedule plus DefenseSolver (StrikeFairness.cs) runs a bounded DFS (4000 nodes). It checks that every melee strike in the room timeline can be answered by a perfect, perkless player using Dash or Parry/Blood Accept. Ranged motions and feints add no strikes (StrikeFairness.cs:310-326). The whole followUp chain is projected at its lead step (EnemyBrain.cs:114-123, boss override EnemyBoss.Moves.cs:331-369). A new sequence is only delayed, never changed. (3) EncounterObserver gets defense facts and player attack starts from the fact bus (CombatDirector.cs:319-342) plus a spacing sample every 0.5s, and feeds UtilityBrain anti-tags (EnemyBrainCore.cs:211-220). EnemyBrain.Decide picks the ideal move with the budget ignored (budgetAvailable=99). It then calls TryReserveFor (StrikesAllow, then Reserve or ReserveContinuation, then RegisterStrikes). If refused, it falls back to a cheaper attack or a non-attack (EnemyBrain.cs:372-415, 495-518). Refused enemies wait at about 1.6x their range, using EscapeLanes so they keep a 70-degree escape gap within 4.5 units (EnemyBrain.cs:738-770). There are no roles. EncounterDensityLayer (Core/EncounterDensityLayer.cs) changes the spawn plan at runtime after elite conversion and route substitution (RoomManager.cs:216-235). Wave caps are Normal 3 and Elite 2. Per-wave targets are about 3 in the first wave and 4 later. Elites and bosses are always kept, and variety picks one of each type first. Normal rooms have a 15% seeded crowd on the last wave if 12 or more were planned (6-8, so 7 on Normal difficulty). A seeded 8% duel can happen after 2 rooms. The room's gold is preserved, but XP and loot per kill drop. Class tuning gives normals x1.3 HP and x1.15 damage. CombatRules.asset does not serialize director, density, classTuning or duel, so the code defaults are live. Route rooms plan 6/9/12/15 enemies per wave (Route_*_01..03) and run as 3+4=7, 3+4+4=11 and 3+4+4=11 enemies over 2-3 waves (51 planned become 11 in _03). Boss rooms run a 3-enemy prelude and then the boss alone. The next wave spawns only after the current one is dead (RoomManager.cs:284-310). Elites: EliteSpawnLayer needs EnemySpawn.eliteProfile (EliteSpawnLayer.cs:284-313). Only Room_TestFlow_2 sets one, and duelFallbackEliteProfile is null. So no elites or duels spawn in route rooms today. An elite gets profile stats (x1.25 HP, x1.12 damage, x0.9 cooldown), class tuning x1.15/x1.05, +0.15 pressure, a higher intelligence tier (EnemyMoveLibrary.cs:43-56), an Elite class (guard x1.25, stability x1.15, stability damage taken x0.78, broken time x0.7), a cue color, VFX and audio, and one EliteMechanicType move per archetype. Berserker and Colossus have no elite profile. Bosses: EnemyBoss builds its moves from BossProfileSO phase1/phase2 lists (up to 7 entries over 13 BossMoveTypes). It picks with UtilityBrain using VarietyBand 0, so the choice is a weighted roll. Mirror bosses get extra weight from CounterBoost, and the move sequence is fixed at the lead step. The boss is budget-exempt, but its melee still goes through StrikesAllow. A boss has no open, guard-ready or committed defense state. Guarding exists only during the GuardStance move. A parry reaction always interrupts the boss (EnemyBoss.cs:212-217). Phase change is a single HP threshold (0.5) with a 2s invulnerable scripted pause.

### Seams
- CombatDirector.Configure (Enemy/Brain/CombatDirector.cs:101-118): budget capacity and attacker numbers per encounter; the place to swap in a threat-complexity model
- CombatDirector.RefreshDefenseProfile (CombatDirector.cs:124-142): builds the DefenseProfile that StrikeFairness assumes; plug V3 success-reuse, directional and block timings in here
- CombatDirector.Reserve / CanReserve / ReserveContinuation (CombatDirector.cs:157-180): the one place a lease cost is decided; inject a context-dependent complexity cost (direction, overlap, area, special)
- CombatDirector.StrikesAllow / RegisterStrikes / ConfirmStrike / CancelStrikesFor (CombatDirector.cs:185-207)
- ThreatBudget.TryReserve / TurnAllows / SlotLimit (Enemy/Brain/EnemyBrainCore.cs:613-704): lease data (add angle and kind) and queue/starvation rules
- DefenseProfile.Parry / BloodAccept factories (Enemy/Brain/StrikeFairness.cs:38-56) and DefenseSolver.Search/TryHand/TryDash (StrikeFairness.cs:161-265): hand-window owner rule at line 172 is where directional sharing would go
- StrikeSchedule.Project (StrikeFairness.cs:310-326): ranged motions are skipped at line 322; add projectile arrival-time strikes here
- EnemyBrain.TryReserveFor (Enemy/Brain/EnemyBrain.cs:495-518) plus the virtual hooks BudgetExemptFor (107), SkipsStrikeGate (109), CollectStrikeSteps (114-123)
- EnemyBrain.Decide fallback path (EnemyBrain.cs:372-415) and GrantableBudget (488-493)
- EnemyBrain.BuildContext (EnemyBrain.cs:520-545): add a director role or threat state to BrainContext; UtilityBrain.Score (EnemyBrainCore.cs:191-228) consumes it
- EnemyBrain.TickPositioning refused branch and WaitingPosition (EnemyBrain.cs:735-770): where waiting enemies take positions; hook role-driven positioning (flank, guard ally, zone)
- CombatDirector.HandleFact (CombatDirector.cs:319-342): the observer input from the CombatFact bus
- EncounterDensity.TargetCount / Select / SelectWaves / IsCrowd / IsDuel (Enemy/Brain/EncounterDensity.cs:160-384): pure density math
- EncounterDensityLayer.BuildRoomPlan / ApplyToWave / ApplyTuning (Core/EncounterDensityLayer.cs:88-223): runtime shrink, class tuning, gold preservation
- RoomManager.SpawnWaveRoutine (Core/RoomManager.cs:175-269): order is elite conversion, then route substitution, then density, then SetCrowdWave, then spawn
- EliteSpawnLayer.TryBuildCandidate / IsEliteEligible (Core/EliteSpawnLayer.cs:277-313): elite profile source (only EnemySpawn.eliteProfile today)
- EnemyBrain.RebuildMoves / OnMovesBuilt (EnemyBrain.cs:100, 270-288) and EnemyMoveLibrary.DefaultIntelligence (Enemy/Brain/EnemyMoveLibrary.cs:43-56): elite repertoire and intelligence injection
- EnemyBoss.OnParryReaction (Enemy/EnemyBoss.cs:212-217), AcceptStun (200-210), OnGuardBrokenReaction (219-223): boss reaction policy, the hook point for open / guard-ready / committed
- EnemyBoss.TakeDamage phase check (EnemyBoss.cs:162-168) and BeginPhaseTransition (178-194): phase triggers
- EnemyBoss.BuildBossMoves (Enemy/EnemyBoss.Moves.cs:107-145), BuildSequenceFor (283-325), ModifyContext (202-216), ForcedNextMove (252-266): repertoire, branching chains, selection
- EnemyBoss.IsDefenseGuardActive / DefaultGuardProfile (EnemyBoss.Moves.cs:741-746) and OnHitResolved (723-738): guard state the defense controller already queries
- EnemyBoss.CanUseMove summon cap (EnemyBoss.Moves.cs:218-229), SpawnSummons (823-839), IsSummonSpotOpen (857-862); SummonPlacement (EnemyBrainCore.cs:67-117)
- EnemyDefenseController.RefreshFromOwnerData / RefreshGuard (Enemy/EnemyDefenseController.cs:108-145) and class multipliers (460-508): where break durations, rebreak locks and a double-break rule would live
- BossProfileSO (ScriptableObjects_Data/BossProfileSO.cs:12-39): phase data; BossMoveEntry -> EnemyMoveLibrary.BossMoveSpec

### Gaps
1. **[M] §6.2 Manage the director by the complexity of simultaneous threats, not by a fixed attacker cap (simple low, chain medium, heavy from another direction or area high, overlapping specials very high)**
   - Today: Fixed per-encounter Capacity and MaxAttackers (EncounterDensity.cs:108-133). Cost depends only on ThreatWeight 1/2/3 (AttackDefinition.cs:120-128). A chain keeps one lease via TryExtend (EnemyBrainCore.cs:733-751). Direction and overlap are ignored, and leases store only owner, cost, expiry and exempt (EnemyBrainCore.cs:571-577).
   - Change: Keep ThreatBudget but compute cost in CombatDirector.Reserve with a pure ThreatComplexity.Cost(move, chainLength, angleToPlayer vs. active leases' angles, area/unparryable/special flags). Store angle and kind on Lease. Treat MaxAttackers as a soft safety ceiling, or drop it, and raise Capacity so 2-3 simple attackers or 1 complex one fit.
   - Risk: Rebalancing changes every room's pacing. PaDirector and BrainBudget tests assert the old numbers. Angle at reservation time is only an estimate.
2. **[M] §6.2 Ranged threats and bosses are part of coordination; they must not create unlimited threats outside it**
   - Today: Caster, Deadeye and Boss have BudgetExempt=true; Dasher ranged moves and Kamikaze chain_fuse are exempt per move (EnemyBrain.cs:105-109, EnemyCaster.cs:55, EnemyDeadeye.cs:74, EnemyBoss.cs:55). Exempt leases are always granted (EnemyBrainCore.cs:695-699). StrikeSchedule skips ranged motions entirely (StrikeFairness.cs:322), so boss bullet rings and fans and all casters bypass fairness.
   - Change: Give exempt enemies their own budget instead of none (for example a ranged sub-capacity, or a complexity cost that still blocks above a hard ceiling). In StrikeSchedule.Project, add projectile strikes at estimated arrival time (distance / projectile speed at commit, plus a tolerance band) marked deflectable or dodgeable. Keep the boss consuming budget, but cap its concurrent overlap with supporter strikes.
   - Risk: Projectile arrival is uncertain (player moves). Over-conservative estimates could delay ranged enemies a lot. The user decision of 2026-11-27 ('ranged attackers do not wait in line', EnemyBrain.cs:103) needs to be explicitly revised.
3. **[M] §6.2 StrikeFairness V3: account for directional defense, real action locks, fast reuse after successful defense, movement and projectiles; drop V2's over-waiting cooldown compensation**
   - Today: DefenseProfile assumes the base Parry cooldown (ActionRules.parryCooldown 1.2 x context multiplier 0.8/1.2/1.6) after every hand answer, success or not (StrikeFairness.cs:43, 257). Dash cooldown is the prefab's 0.65 with perk and tier cuts ignored (CombatDirector.cs:131). One parry window only covers strikes from the same owner (StrikeFairness.cs:172), which stands in for direction. The model has no Clash, block, movement or positioning answer.
   - Change: Because the solver only plans successful answers, set handCooldown/dashCooldown in DefenseProfile to the V3 post-success reuse time (whiff penalties don't matter for an error-free player). Add an optional block answer, and let a hand window share strikes whose attacker angles fall inside the V3 directional arc instead of the same-owner rule. Keep the 'no perks' baseline. Make the policy data-driven (CombatCoreRules) so V3 can loosen it.
   - Risk: Depends on the V3 defense numbers (§3, §4, owned by another area). Loosening too far reintroduces unavoidable hits. PrePlayAudit OD-1..OD-4 encode the current timings and must be re-derived.
4. **[L] §6.2 Dynamic roles (pressure, flank, punish, area control, support); waiting enemies take position, protect, approach and change angle; no enemy stuck in the queue forever and no zero-attacker state**
   - Today: No role concept. A refused enemy only strafes on a hold ring at about 1.6x range with an escape-lane rule (EnemyBrain.cs:738-770). Starvation 2.5s prevents permanent waiting (EnemyBrainCore.cs:611, StrikeFairness.cs:297). Non-attack moves get +35% weight per attacking ally (EnemyBrainCore.cs:223).
   - Change: Add a pure RoleAssigner in CombatDirector, run on the 0.5s spacing tick. It assigns roles from archetype, distance, angle and recovery state into a per-enemy table. BuildContext carries the role, UtilityBrain.Score applies role multipliers, and TickPositioning/WaitingPosition picks a role target (flank angle, ally-guard point, zone point).
   - Risk: Touches every archetype's positioning and can fight subclass overrides (Assassin has its own hold logic, EnemyAssassin.cs:182).
5. **[M] §6.3 Densities: duel 1, technical 3-5, mixed 6-10 (the common target), crowd 10-18; re-evaluate V2's runtime shrinking of all rooms; check the XP/loot/gold economy**
   - Today: EncounterDensityRules (EncounterDensity.cs:19-47): normal first wave {2,3,3}, later {3,4,5}, elite plus {0,1,2} supporters, boss plus 1, boss prelude 3, crowd 6-8 at 15% on the last wave if 12+ planned, wave cap Normal 3 / Elite 2. Route rooms run as 7-11 enemies total and at most 4 alive at once. Gold is preserved (EncounterDensityLayer.cs:112-128), but XP and loot per kill drop (comment line 13). Normals get x1.3 HP and x1.15 damage to make up for the shrink (EncounterDensity.cs:89-90).
   - Change: Add a density kind (Duel/Technical/Mixed/Crowd) to RoomSO, or derive it, and drive TargetCount from per-kind ranges. Default Mixed to the planned count clamped to 6-10 instead of shrinking to 3-4, and let Crowd reach 10-18. Lower class tuning back toward 1.0 for normals. Extend gold preservation to XP (Wave2XpRules) or leave XP per kill as is and re-check totals. Scale the director budget with the bigger counts.
   - Risk: Larger alive counts stress the StrikeSchedule DFS (4000-node cap fails safe by refusing, so it adds waiting, not damage) and performance. BrainDensity tests pin the current numbers.
6. **[S] §6.3 Verify existing elite spawn conditions**
   - Today: A candidate needs entry.sourceSpawn.eliteProfile (EliteSpawnLayer.cs:294-299). Every route RoomSO EnemySpawn has eliteProfile {fileID:0}; only Room_TestFlow_2 uses ForceElite with profiles. CombatRulesSO.duelFallbackEliteProfile is unset. Net result: no elites and no duels ever spawn in the real route (Route_*, boss preludes).
   - Change: Add a per-archetype default elite profile fallback: an EnemySO.defaultEliteProfile field or a CombatRulesSO map to the existing Elite_*_Default assets, used in TryBuildCandidate when the spawn has none. Assign duelFallbackEliteProfile. Re-check the elite budget (base 0.85 + 1.75 x pressure) so mixed rooms get roughly 1 elite.
   - Risk: Turns on a system that was effectively dormant, with untested elite mechanics in real rooms. It changes data contracts (data-driven-content rule: keep asset identities).
7. **[L] §6.3 Elites differ by behavior, not just HP and damage: Melee disciplined block, Duelist feint plus Parry chain, Warden ally protection, Assassin deception and dash chain, Berserker momentum rage, Caster projectile pattern, Trapper merged traps; distinct look and sound**
   - Today: Elite = profile stats x1.25 HP / x1.12 damage / x0.9 cooldown (all 11 assets identical), class tuning x1.15/x1.05, +0.15 pressure, higher intelligence (EnemyMoveLibrary.cs:43-56), and one EliteMechanicType: Melee RendCombo (a 3-hit combo, not a block), Duelist GuardDebt (bash and cleave; the feint comes only from Master intelligence), Warden LivingDefenceWall (ally protection, matches), Assassin ShadowEcho, Caster BurstOrb, Trapper TetherTrap. Berserker and Colossus have no elite profile or mechanic. The cue is only a color marker, optional VFX and audio (EnemyBase.cs:899-940).
   - Change: Keep EliteMechanicType and OnMovesBuilt as the seam. Add a Melee 'disciplined block' (guard stance plus block reaction) and a Berserker 'momentum rage' mechanic and profile. Give Duelist elites a Parry-chain reaction. Make elite visual and audio identity mandatory per profile.
   - Risk: New moves need animation and clips (§10). Each new mechanic must also be expressed in CollectStrikeSteps so fairness stays correct.
8. **[L] §6.4 Boss states: open (takes damage and pressure), guard-ready (block/Parry/counter), committed (runs its own attack, no arbitrary switch to defense, may use physical resistance); no random invulnerability or auto-Parry**
   - Today: No explicit state. Guard exists only while the GuardStance move runs (guardActive, EnemyBoss.Moves.cs:488-492, 746), and only DemonKing, Heroine and GolgeInsan profiles include it. Any player Parry interrupts the boss move (OnParryReaction then Stun, EnemyBoss.cs:212-217), including mid-chain. superArmor only stops short hit stagger (<0.9s ignored, EnemyBrainCore.cs:1014-1023). The human mirror sidestep makes the boss fully untouchable during its active phase (EnemyBoss.Moves.cs:599, 953).
   - Change: Add a BossDefenseState derived from EnemyBrainState plus a per-profile guard-ready rule: Observe/Position with an intelligence-gated guard-ready window, then IsDefenseGuardActive true and a reactive guard_counter. In OnParryReaction, when committed, apply a physical result (balance damage or chain step cut only for parry-breakable steps, per a move flag) instead of always calling Stun. Open = Recover/Observe after a whiff, with no guard.
   - Risk: Changes the boss feel a lot. StrikeFairness currently assumes a successful Parry stops the chain (handStopsChain=true, StrikeFairness.cs:44). If committed boss chains continue after Parry, the solver must model the remaining strikes, so the two changes go together.
9. **[L] §6.4 Repertoire roughly 4-6 basic, 3-5 chain, 2-4 counter, 2-4 defense, 2-3 positioning, 2-4 special, 1-2 signature; branching chains chosen by observed distance, previous outcome, momentum and position, each step fixed after commit**
   - Today: A profile has at most 7 entries per phase (Boss_DemonKing P1: guard, combo, slam, summon x2, delayed, dash). There are 13 BossMoveTypes (EnemyMoveLibrary.cs:689-704). The only counter is guard_counter and the only positioning move is the mirror sidestep; there is no signature move. Sequences are linear lists built at the lead step (EnemyBoss.Moves.cs:283-325) with no branching. Selection is UtilityBrain with VarietyBand 0 (a weighted roll by profile weight, EnemyBoss.cs:56).
   - Change: Add a branch table to BossMoveEntry (condition: distance band / last outcome from the observer / balance and guard fill -> next step id). BuildSequenceFor enqueues only the next step, and ForcedNextMove resolves the branch at that step's decision time (after commit the step stays fixed). CollectStrikeSteps must project the worst branch. Add role categories (counter, positioning, signature) as new BossMoveTypes.
   - Risk: Projecting the worst branch can make the fairness gate delay bosses a lot. New types need animation.
10. **[M] §6.4 Guard break disrupts active defense; balance break disrupts physical action; a double break gives a big opening and a special finisher; repeat control limited; break resistance is not immunity to normal HP damage**
   - Today: Boss guard broken lasts 0.6s (CombatRulesSO.cs:83) plus InterruptMove(0.8) (EnemyBoss.cs:222), with a 6s rebreak lock (CombatRulesSO.cs:85). Balance break gap is 8s (CombatRulesSO.cs:87). Boss stability is 2.25x HP, stability damage taken x0.25, broken duration x0.22 (EnemyDefenseController.cs:470, 494, 505). Long external stun is accepted once per 3s. No double-break rule exists anywhere (no code path combines guardBroke and balanceBroke).
   - Change: In EnemyDefenseController, when a break lands while the other is active (or within a short window), publish the second break fact with a 'double' quality flag or child fact through CombatCore. Give the boss a longer open window plus a finisher flag (AllowParryExecute / IParryReactive). Reuse BreakLimiter for repeat-control limits.
   - Risk: Adding a CombatFactKind ripples to all subscribers (Tempo, XP, perks, impact). Prefer a flag on the existing facts.
11. **[M] §6.4 Phases are behavior/mechanic changes; HP threshold is not the only trigger; 1..N phases (for example Discipline, Dominion, Last Stand); support enemies must have meaningful roles**
   - Today: Exactly two phases, triggered only by HP <= phase2HealthThreshold (0.5 in every profile; EnemyBoss.cs:162-168). HP is clamped at the threshold, there is a 2s scripted invulnerable pause (EnemyBoss.cs:39, 127, 186), the move list is swapped and rest is x0.8 (or 0.7 for Yanki). MiniBossPhaseController (HP thresholds only) is unused: no MiniBossEncounterSO assets exist and no room references one. Supporters come only from the Summon move (count x2 live cap) and the 3-enemy prelude.
   - Change: Add an optional BossProfileSO.phases list (trigger: health / guard-break count / summons dead / elapsed / observed player pattern; payload: move list, rest multiplier, defense-state rules, line). Keep phase1Moves/phase2Moves as the legacy two-phase path (data-driven-content compatibility). Allow a single phase.
   - Risk: Must keep the existing six boss assets valid. EnemyBrain2Tests reads the real boss profile folder (EnemyBrain2Tests.cs:272-300).
12. **[S] §6.2 Boss summon positions must be valid inside the room and fit the capacity**
   - Today: SummonPlacement uses a 2-3.2 ring around the boss with fixed-obstacle clearance and a solid line of sight from the boss (EnemyBoss.Moves.cs:857-862, EnemyBrainCore.cs:67-117). The cap is per boss (live summons < count x2, EnemyBoss.Moves.cs:225), independent of director capacity, density or RoomLayout bounds. Summons are not in RoomManager.activeEnemies and their rewards are suppressed.
   - Change: In CanUseMove, also check a room-level alive cap (EnemyBase.ActiveEnemies vs. a density-kind ceiling) and RoomLayout bounds. Give summons a supporter role via the director.
   - Risk: Low. It may make the summon move pick less often.
13. **[S] §6.2 Enemies must not pick attacks from the player's real hidden cooldown; visible lock, recovery and outcomes may be used**
   - Today: This is met. The director reads only ActionResolver phase (Windup/Active/Recovery; CombatDirector.cs:247-265) and facts. The solver uses base timings, not live cooldowns. UtilityBrain boosts fast moves during visible player recovery (EnemyBrainCore.cs:208).
   - Change: Keep it. If V3 adds visible defense locks (for example a Parry recovery pose), expose them through CombatCore.Actions.PhaseOf(ActionKind.Parry/Dash) in the same pattern.
   - Risk: None. Listed so later changes don't regress it.

### Constants
- DirectorBudgetRules.capacity = {3,4,4,4} (Normal, Elite, MiniBoss, Boss) (Enemy/Brain/EncounterDensity.cs:108)
- DirectorBudgetRules.maxAttackers = {2,3,3,3} (EncounterDensity.cs:109)
- DirectorBudgetRules.hardCapacityBonus = 1 (EncounterDensity.cs:110)
- DirectorBudgetRules.crowdCapacity = 4, crowdMaxAttackers = 3 (EncounterDensity.cs:112-113)
- DirectorBudgetRules.heavyGapSeconds = 0.6 (EncounterDensity.cs:115)
- DirectorBudgetRules.minEscapeGapDegrees = 70, escapeRadius = 4.5 (EncounterDensity.cs:117-119)
- CombatRulesSO.extraMeleeSlotAbovePressure = 0.85 (+1 capacity and +1 attacker) (ScriptableObjects_Data/CombatRulesSO.cs:35, 173)
- Pressure sources: byTier {0,0.15,0.35,0.6}, byDifficulty {-0.15,0,0.2}, byEncounter {0,0.1,0.15,0.2}, elitePressureBonus 0.15, max 1.2 (CombatRulesSO.cs:20-27; same in Resources/CombatRules.asset)
- CombatRulesSO.cooldownAtFullPressure = 0.8, moveSpeedAtFullPressure = 1.1 (CombatRulesSO.cs:31-33)
- CombatRulesSO.minWindup = 0.22, minHeavyWindup = 0.35 (CombatRulesSO.cs:48-50)
- CombatRulesSO.parriedStunSeconds = 0.45, parriedBossInterruptSeconds = 0.25 (CombatRulesSO.cs:54-56)
- AttackDefinition.DefaultCost: Light 1, Heavy 2, Area 3 (Enemy/Brain/AttackDefinition.cs:120-128)
- Lease duration = windup + active + 0.35 s (Enemy/Brain/EnemyBrain.cs:508)
- ThreatBudget.StarvationSeconds = 2.5, WaiterStaleSeconds = 1 (Enemy/Brain/EnemyBrainCore.cs:609-611)
- StrikeSchedule.StarvationSeconds = 2.5, WaiterStaleSeconds = 1, TimingSlack = 0.05 (Enemy/Brain/StrikeFairness.cs:297-298, 333)
- DefenseSolver.MaxNodes = 4000 (search over budget = no solution) (StrikeFairness.cs:116)
- StrikeFairness defense model inputs: dashInvulnerabilitySeconds 0.12, dashRecovery 0.06, parryStartup 0.10, parryRecovery 0.08, parryCooldown 1.2, bloodAcceptStartup 0.08, bloodAcceptRecovery 0.08, bloodAcceptCooldown 0.55, focusSettleSeconds 0.45 (Combat/Core/CombatCoreRules.cs:13-35; no CombatCoreRules asset in Resources, so code defaults apply)
- Context multipliers: focused start 0.75 / cd 0.8, transition start 1.4 / cd 1.2, combined start 1.0 / cd 1.6 (CombatCoreRules.cs:15-20)
- Player.prefab: dodgeDuration 0.22, dodgeCooldown 0.65 (= BaseDodgeCooldown), parryWindow 0.15, windowExtensionPerBlock 0.05, maxParryWindow 0.5 (Prefabs/Player.prefab:1059-1060, 1117-1120)
- CombatDirector fallback DefenseProfile.Parry(null, 0.22, 0.65, 0.15, 0.05, 0.5) (Enemy/Brain/CombatDirector.cs:27); profile refresh every 30 frames (CombatDirector.cs:150)
- Observer spacing sample every 0.5 s within 12 units, retreat if average distance +0.35 (CombatDirector.cs:296-315)
- EncounterDensityRules: normalFirstWave {2,3,3}, normalLaterWave {3,4,5}, eliteSupporters {0,1,2}, bossSupporters 1, bossPreludeWave 3, crowdChance 0.15, crowdMin 6, crowdMax 8, crowdMinPlanned 12, maxWaves {3,2,0,0} (EncounterDensity.cs:22-40)
- DuelEncounterRules: chance 0.08, minRoomsCleared 2, healthMultiplier 1.25, damageMultiplier 1.0 (EncounterDensity.cs:58-68)
- EnemyClassTuning: health {1.3,1.15,1,1}, damage {1.15,1.05,1,1} (EncounterDensity.cs:89-90)
- EliteSpawnConfig: basePressure 0.18, waveIndexPressureStep 0.12, runProgressPressureStep 0.24, baseEliteBudget 0.85, budgetPerPressure 1.75, conversionChanceBase 0.12, perPressure 0.26, max 0.9 (Core/EliteSpawnLayer.cs:22-41)
- EliteProfileSO assets (all 11): health 1.25, damage 1.12, cooldown 0.9, moveSpeed 1.0 (ScriptableObjects/Enemies/Elite/*.asset)
- Defense class multipliers (Normal/Elite/MiniBoss/Boss): stability x{0.85,1.15,1.65,2.25} of HP, guard x{1,1.25,1.5,1.8}, stability damage taken x{1,0.78,0.45,0.25}, broken duration x{1,0.7,0.38,0.22} (Enemy/EnemyDefenseController.cs:466-507)
- guardBrokenSecondsByClass {1.3,1.1,0.8,0.6}, guardRebreakLockByClass {0,2.5,4,6}, balanceBreakGapByClass {0,2,5,8} (CombatRulesSO.cs:83-87)
- EnemyReactionRules.BossHitStunThreshold = 0.9, BossLongStunGap = 3 (Enemy/Brain/EnemyBrainCore.cs:1014-1016)
- Boss: IntroSeconds 1.5, PhaseTransitionSeconds 2, phase2HealthThreshold 0.5 (all 6 profiles), guard-break InterruptMove 0.8 s (Enemy/EnemyBoss.cs:18, 38-39, 222)
- Boss guard profile: capacity 110, arc 170, healthReduction 0.85, guardDamageMultiplier 1.2, regenDelay 1.2, regen 40/s (Enemy/EnemyBoss.Moves.cs:741-744)
- Boss: DelayedStrikePause 0.28, sequenceClock.maxWait 3, LeapTrackSpeed 4, summon cap live < count*2 (EnemyBoss.Moves.cs:47, 60, 225, 381)
- BossProfileSO.phase2CooldownMultiplier 0.8 (Yanki 0.7) (Bosses/*.asset)
- SummonPlacement MinRadius 2, MaxRadius 3.2, 16 angles x 3 radii (Enemy/Brain/EnemyBrainCore.cs:69-72)
- UtilityBrain.VarietyBand 0.55 (boss 0), RepeatPenalty 0.4, StreakPenalty 0.15 (EnemyBrainCore.cs:164-166)

### Tests encoding V2
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:307-316: DirectorBudgetRules exact values (normal capacity 3, hard 4, normal 2 attackers, elite 3, crowd 4/3) and EnemyClassTuning (normal HP > 1, boss 1). These change if a complexity budget replaces the fixed caps or the shrink compensation is removed.
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:250-305 (BrainDensity): TargetCount values (normal first wave 3, crowd 7, boss + 1 supporter = 2, elite + 1, easy elite alone), SelectWaves wave caps (5 waves cap 3 -> 0,2,4), crowd ~15% on the last wave only. All encode the V2 runtime shrink.
- Tools/OverhaulHarness/EnemyBrainTests.cs:175-210 (E3 ThreatBudget): Capacity 3 / MaxAttackers 2 behavior, boss always accepted and supporters wait while the boss attacks (201-202); EnemyBrainTests.cs:73 'butce 1 iken agir saldiri yok' (with budget 1, no heavy attack).
- Tools/OverhaulHarness/PrePlayAuditTests.cs:144-147: PaProfiles fixes the defense model (Parry: dash 0.22/0.65, window 0.15, +0.05, max 0.5 with ActionRules parryCooldown 1.2; Human; Demon Blood Accept 0.35). It must be re-derived for V3 success reuse and directional defense.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:453-480 (OD-3 PaScheduleSimulation): zero undefendable strikes for an error-free perkless player in mixed / boss+support / solo boss rooms, every enemy attacks at least twice, and the 'without the rule the problem is real' check (478). Its melee-only room model ignores ranged threats.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:482-537 (OD-4 PaScheduleRules): a second heavy is deferred, a chain cut by Parry counts as handOnly and defers a new chain by < 1.3 s, feints and projectiles produce no strikes (531: 'mermi cizelgeye girmez', projectiles not scheduled), Demon form schedules only the defendable head of a chain.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:285-286: Heroine chain (0.24 s x 6) defendable by Parry alone, not by Demon form. This changes if a committed boss chain no longer stops on Parry.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:539-595 (OD-5 PaDirector): one enemy can always reserve cost 3 in every encounter and with every perk cut, exempt (ranged/boss) leases consume but are never refused, and the O26 reduction rules.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:47-102 (OD-9 PaSummonPlacement): ring radius 2-3.2, no spot means no cast. Room-capacity checks would add cases here.
- Tools/OverhaulHarness/ReviewFix2Tests.cs:45-100: ThreatBudget starvation reservation and exempt-lease behavior; ReviewFix2Tests.cs:134-160: SelectWaves with a must-keep wave, WaveGoldTargets and ResolveWaveGold gold carry (gold economy of the shrink).
- Tools/OverhaulHarness/ReviewFix5Tests.cs:221-224: DuelDropsMustKeep; ReviewFix5Tests.cs:315-319: SummonCapRules (WardenLinker live-summon cap).
- Tools/OverhaulHarness/EnemyBrain2Tests.cs:316-321: EnemyReactionRules.BossAcceptsStun (parry reaction always interrupts the boss, hit stagger ignored, long stun gated). Encodes 'parry always interrupts', which V3's committed boss state changes.
- Tools/OverhaulHarness/EnemyBrain2Tests.cs:125-208, 272-300: BossMoves/BossSequence shapes (combo/chain linear sequences, heavy finisher unparryable, every boss attack superArmor, two-phase LegacyBossSpecs at 174-180). Lines 272-300 validate the real BossProfile assets folder, so new phase or branch data must keep them valid.
- Tools/OverhaulHarness/EnemyBrain2Tests.cs:334-373: duel rules (8% seeded, first wave of Normal rooms only, not in a crowd, opt-in rooms, duelist carries all wave gold).
- Tools/OverhaulHarness/EnemyBrainF3Tests.cs:78-83: boss slam is Area (no parry/clash), boss dash parryable and clashable, chain_last_heavy unparryable.
- Tools/OverhaulHarness/run.sh SRC (lines 18-60) contains EnemyBrainCore.cs, StrikeFairness.cs, EnemyMoveLibrary.cs, EncounterDensity.cs. Any new pure class (ThreatComplexity, RoleAssigner, boss branch resolver) must be added there. Tools/OmurgaHarness has no director/density coverage.

## economy-perks

### Summary
TODAY (verified in source). Everything resolved goes through CombatFactBus (Combat/Core/CombatFact.cs:141-232). Kinds 30-49 count as defense successes (IsDefenseSuccess, :128). Only depth-0 facts pay primary rewards. TryConsume(root, tag) limits rewards to one per root.

TEMPO. TempoManager.HandleFact (Managers/TempoManager.cs:135-257) listens to facts:
- Every defense success gets a base gain from DefenseBudget.BaseGain (Parry 6, PerfectParry 12, Dodge 5, LastMoment 9, Clash Won/Overwhelm 10, Even 5, BloodAccept 8). Form/parry multipliers and PerkHooks.DefenseTempoBonus are added, then everything goes through AddDefenseTempo -> Budget.GrantDefense (:197-217).
- HitLanded/ShadowLungeHit refill progress = damage/maxHP. GuardBroken/BalanceBroken refill only if CountsAsBudgetProgress (no defenseOutcome flag). Kill = 0.3. Reflect hits are capped per root.
- Offensive Tempo does not go through facts. PlayerCombat.HandleHit gives stats.tempoGainOnHit for every target contact, even when appliedHealthDamage is 0 (PlayerCombat.cs:940-956), plus accent Tempo (:1007-1018).
- Penalties: whiff (:1072-1079), ApplyDamagePenalty (TempoManager.cs:388), and -6 on every empty Parry window (PlayerController.cs:776-782, scaled by P04).
- Decay is contextual through TempoActivity.Classify (TempoEconomy.cs:316-341). Any Hand/Move Recovery phase counts as RecoveryOrRest, so forced lock and normal recovery decay the same.
- Tiers are 40/70/90. T4 is an overlay (TempoManager.cs:74-95).

DEFENSE BUDGET (TempoEconomy.cs:48-192) is a single encounter-wide pool:
- Size 24. Step factors {1, .667, .333, 0} use one GLOBAL step counter, so the 12/8/4/0 falloff is independent of which enemy or attack was answered.
- Refill = progress x 24, capped at 10 per event. Every 8 refilled brings back one step.
- Alacak takes 50% of the denied amount, capped at 12, and is paid 1:1 per refill point.
- Break progress falls off per enemy: 1/(1+n).
- Per-threat identity exists only upstream (ThreatLedger.Defend gives one outcome per threat; ThreatBridge.Publish marks later projectiles of a shared root as secondary, ThreatBridge.cs:334-360).
- Loop: a Perfect Parry guard break (ParryReaction.ApplyDefault -> EnemyDefenseController.ForceGuardBreak, :193-206) is published with defenseOutcome=false on a NEW root, so it refills the budget. A Riposte break is flagged and does not.

COUNTER POWER (TempoEconomy.cs:199-313) is consumed at attack begin (PlayerCombat.cs:565), so a windup cancel also consumes it.

PARRY:
- Cone is +/-90 degrees, i.e. 180, not 120 (ParrySystem.cs:21, IsDirectionParryable :647).
- Melee direction comes from the attacker's position (:346). Projectile direction comes from the projectile's current position (:455), not its approach vector.
- Cooldown = 1.2 x context (0.8 / 1.2 / 1.6, which gives 0.96 / 1.44 / 1.92) x perks. It does not depend on success (:205); only perks reduce it.
- Success opens a 0.5s counter window and extends the window per block.
- The Human form auto-Ripostes every melee parry (HeroFormController.cs:242-267) and publishes Riposte (12 Human XP).
- Default enemy reaction is a fixed CombatRules.ParriedStun; a Perfect Parry always guard-breaks a guarded enemy (IParryReactive.cs:55-77, CombatMath.cs:416).
- There is no guard-hold: ActionKind has no Guard (ActionTimeline.cs:4-13).
- Failed parry: -6 Tempo immediately. ParryFailed (-5 Parry XP, Virtuoso flow whiff) is published only if damage lands within 0.45s and a threat was open when the window closed (ThreatBridge.cs:663-670). A wrong-direction parry falls into this path.

ÖLÇÜ (Combat/Olcu/ComboPatternTracker.cs, ComboPatternMatcher.cs):
- V is pushed permanently when the attack is accepted (ConsumeAccentForAttack :375). There is no rollback on windup cancel.
- A comes from PlayerController.StartDodge -> OnDodgeStarted, i.e. the real dash start (:430).
- S comes from primary Parry/PerfectParry/BloodAccept. Ç comes from Won/Overwhelm/Even. Ties resolve in the order A<S<Ç<V.
- The Es anchor is max(swing end, NextAttackReadyTime) ONLY after V (Matcher :99-105). After A or S the anchor is the note time, so forced Dash/Parry recovery can count as Es.
- The longest match wins and two consecutive Es are impossible. An accent clears the buffer at attack start.
- PatternCompleted/AccentLanded are published only when the accent's hit does health damage (PlayerCombat.cs:1215-1223).
- Nothing clears the buffer on enemy Perfect Parry or heavy stagger, and no producer publishes PatternBroken.

NABIZ (PulseRingController.cs:121-136):
- Demon heart: first HitLanded of the player's attack root with damage > 0.
- Human heart: ANY primary defense success (incl. BloodAccept and ClashEven), one per root, with a 0.15s global throttle (:341) that can drop distinct threats. It also counts toward awakening (threshold 10).
- Ring 3-8 slots, unlocked capacity 5. Cross-pulse window 1.2s, cooldown 6s.

XP (SkillXpLedger.cs):
- Sources and penalties are in a fixed table (:85-149).
- The highest reward per root and tree wins.
- Diminishing returns count events per ENEMY only, not per attack key: 5 free, then -0.08 each, floor 0.3. Bosses/minibosses are exempt.
- There is no XP for a manual counter after a parry. SkillFactProducers has DodgeCounterHit and BloodCounterHit but no parry equivalent (SkillFactProducers.cs:150-160).

PERKS:
- PerkRegistry.cs:71-131 holds the base perks; branch perks are in PerkRegistry.Guard/Edge.cs.
- Parry-related stats are injected in ParrySystem.BeginParryAction (:196-205).
- One-shot hit bonuses are consumed in PerkHooks.ModifyHit (PlayerCombat.cs:906), BEFORE enemy.TakeDamage decides the outcome.

### Seams
- DefenseBudget.GrantDefense(float) TempoEconomy.cs:97 -> change signature to GrantDefense(CombatFact f, float baseGain): layer1 via f.threatId/rootId, layer2 keyed (f.enemyId, ThreatRecord.info.attackKey, defense family), layer3 = existing remaining pool
- TempoManager.HandlePrimaryFact TempoManager.cs:195-219 (single call site for defense Tempo; pass the fact instead of the float)
- TempoManager.AddDefenseTempo TempoManager.cs:125 (legacy float callers: EdgePerks.Blood.cs:481 I21) - keep as a layer-3-only path
- DefenseBudget.NotifyProgress / BreakProgress TempoEconomy.cs:131-191 (refill policy; add a 'defense-pressure break' progress class with its own cap)
- CombatFact.CountsAsBudgetProgress CombatFact.cs:111 and EnemyDefenseController.PublishBreakFact EnemyDefenseController.cs:397-406 (ForceGuardBreak path :206 needs defenseOutcome/'pressureBreak' marking + parry root)
- ParryReaction.MeleeContext / ParryReactionRules.BreaksGuard IParryReactive.cs:66, CombatMath.cs:416 (replace guaranteed PP guard break with guard damage)
- ParrySystem.BeginParryAction ParrySystem.cs:185-218 (cooldown begins on Begin; move to outcome-based cooldown via CooldownLedger after window close in OnActionEvent :221-244 / CloseParryWindow :500)
- ParrySystem.IsDirectionParryable :647 and CanDeflectProjectileAt :433-457 (sector angle from weapon/form/perk; projectile approach vector)
- ParrySystem.CloseParryWindow :516-524 (empty window -> classify whiff vs wrong-direction; only then fire OnParryFail)
- PlayerController.HandleParryFail PlayerController.cs:776 (direct AddTempo; should become a fact subscriber per CLAUDE.md rule)
- HeroFormController.HandleParryResolved HeroFormController.cs:242-267 (auto Riposte to remove; move Riposte fact to manual counter hit)
- SkillFactProducers.HandleFact SkillFactProducers.cs:98-162 (add parryCounter CounterWindowTracker alongside dodgeCounter/bloodCounter to publish a ParryCounterHit/Riposte from a manual HitLanded)
- ComboPatternTracker.ConsumeAccentForAttack ComboPatternTracker.cs:309-379 (V push) + new hook on attack windup-cancel (PlayerCombat.OnActionEvent cancelled) to call matcher rollback
- ComboPatternMatcher.Push / NotifySwingFinished ComboPatternMatcher.cs:99-140 (generalize anchor = max(note time, next-legal-action time) for A/S/Ç)
- ComboPatternTracker.HandleFact ComboPatternTracker.cs:205-226 (exclude Guarded; add break on enemy-PerfectParry/heavy stagger facts -> matcher.Clear + PatternBroken publish)
- PulseRingController.HandleFact / OnDefensiveSuccess PulseRingController.cs:121-136, 338-347 (Human heart predicate: exclude BloodAccept, Guarded, ClashEven?; per-threat not global throttle)
- SkillXpRules.DefaultSources / SkillXpLedger.OrdinalFor SkillXpLedger.cs:85-149, 416-436 (key diminish by enemy+attackKey; boss repeat sensitivity)
- PlayerCombat.HandleHit PlayerCombat.cs:940-956 (hit Tempo should require appliedHealthDamage>0 / not blocked, or move to HitLanded fact subscriber)
- PlayerCombat begin attack CombatCore.Counter.Consume PlayerCombat.cs:565 (defer consume to Active phase so windup-cancel keeps Counter Power)
- PerkHooks.ModifyHit call PlayerCombat.cs:906 -> add PerkHooks.HitResolved(result) so one-shot perk bonuses consume only on landed/unblocked hits
- TempoActivity.Classify TempoEconomy.cs:318 (separate forced punish lock from normal recovery once ActionResolver exposes it)
- CombatFactKind enum CombatFact.cs:5-72 (add Guarded / GuardBroken-by-player-guard kinds OUTSIDE 30-49 so IsDefenseSuccess, heart, Ölçü, Flow, Varied, XP never see normal Gard)

### Gaps
1. **[M] §8.1 Savunma Bütçesi layer 2: per-opponent, repeat-sensitive yield (different enemies/attack types/defense types more efficient)**
   - Today: Single global step counter in DefenseBudget (TempoEconomy.cs:52,99-109); falloff 12/8/4/0 regardless of enemy or attack; step only decrements via progress (:177-182)
   - Change: Replace global step with a per-(enemyId, attackKey, defenseFamily) repeat counter (decaying over time) and a small global crowd factor; feed from fact.threatId -> ThreatRecord.info.attackKey/ownerId
   - Risk: Rebalances all defense Tempo; breaks Program.cs Budget group asserts; D04/I03 bonus path (PerkHooks.DefenseTempoBonus) must keep passing through same call
2. **[S] §8.1 layer 1 tekil tehdit kimliği + 'aynı tehdit tek birincil savunma ödülü' (§13.1)**
   - Today: Exists upstream: ThreatLedger.Defend first-resolution + ThreatBridge shared-root secondary marking (ThreatBridge.cs:345-358); DefenseBudget itself is identity-blind
   - Change: Pass the fact into GrantDefense so the budget can assert/record identity; no new system
3. **[S] §8.1 layer 3 encounter budget: long boss fights/crowd chains not unfairly punished; 24 and 12/8/4/0 not fixed; Alacak preserved with limited collection**
   - Today: defenseBudget=24, factors {1,.667,.333,0}, refillPerProgress 24, maxRefillPerEvent 10, Alacak 50%/cap12/payout 1:1 (CombatCoreRules.cs:91-114); no CombatCoreRules asset exists, code defaults are live
   - Change: Keep pool + Alacak, retune via TempoEconomyRules; make layer-3 size scale with encounter (boss/crowd) from CombatDirector encounter info
4. **[S] §8.1 'Savunmanın kendi ürettiği ikincil sonuç bütçeyi bedelsiz yenilemez; Parry gard baskısıyla gerçek gard kırma kontrollü ilerleme'**
   - Today: Perfect Parry -> ForceGuardBreak publishes GuardBroken with defenseOutcome=false and a fresh root (EnemyDefenseController.cs:193-206,397-406) -> full BreakProgress refill (TempoManager.cs:238-244). Uncontrolled loop PP->refill->PP
   - Change: Publish pressure breaks on the parry's root with a 'pressureBreak' flag; give them a separate reduced, per-enemy-capped progress value
   - Risk: ReviewFix2 Q11 test encodes defenseOutcome semantics
5. **[L] §3.4/§8.2/§12 Gard tutma: bedelsiz tutma, isabet karşılama kapasite tüketir; normal Gard Tempo/Karşılık Gücü/nota/XP/kalp üretmez**
   - Today: No player guard-hold at all (ActionKind enum ActionTimeline.cs:4-13; no guard capacity on player)
   - Change: Add ActionKind.Guard via ActionResolver + ThreatOutcome.Guarded; publish a CombatFactKind.Guarded outside the 30-49 band so every subscriber (TempoManager, PulseRingController, ComboPatternTracker, FlowMeter, VariedChainTracker, XP table, H06 IsBlock) ignores it by default
   - Risk: Any new kind placed in 30-49 silently becomes Tempo+heart+S note+Flow+Varied
6. **[M] §4.1 başarıya bağlı Parry: boşa/yanlış yön uzun cooldown; normal kısa; Perfect çok kısa**
   - Today: Cooldown fixed at Begin: parryCooldown 1.2 x context (0.96/1.44/1.92) x perks (ParrySystem.cs:205); success only extends window/opens counter; perks are the only reducers
   - Change: Start cooldown on window close with outcome tier (whiff / wrong-dir / normal / perfect) through CooldownLedger; keep min floors
   - Risk: PrePlayAuditTests OD-1/OD-4 and StrikeFairness assume 0.96/1.44/1.92; F2CoreTests 'bekleme toparlanma sonunda baslar'
7. **[M] §3.2 yönlü Parry; 120° not fixed; projectile direction = real approach vector**
   - Today: parryArcHalfAngle=90 (180° cone) ParrySystem.cs:21; melee uses attacker position :346; projectiles use current position :455
   - Change: Sector half-angle from weapon/form/perk stat; projectile incoming dir = -velocity (IDeflectable needs velocity)
8. **[M] §4.4 manuel karşılık, otomatik Riposte yok**
   - Today: Human form auto-Riposte on every melee parry (HeroFormController.cs:242-267) publishes Riposte (+12 Human XP, SkillXpLedger.cs:122); ParrySystem counter window 0.5s; no ParryCounterHit fact
   - Change: Remove auto damage; add parry CounterWindowTracker in SkillFactProducers (copy of dodgeCounter :23,154) publishing Riposte on the player's manual HitLanded within window; keep defenseOutcome breaks flag on that hit
   - Risk: HeroFormT3 nodes RiposteDamage/RiposteStun (Editor/HeroFormT3Setup.cs:47-49) become meaningless
9. **[S] §8.1/§12 başarısız savunma bir şey üretmemeli (ceza: fiziksel + Tempo, nota/XP yok), Soğukkanlılık fiziksel cezayı silmez**
   - Today: Every empty window costs -6 Tempo even with no threat (PlayerController.cs:776-782); ParryFailed XP only if hit within 0.45s (ThreatBridge.cs:663-670)
   - Change: Route fail through a ParryWhiffed/ParryFailed fact with classification; TempoManager applies loss as subscriber
10. **[S] §3.3 düşman bloğu: blok gard tüketir; düşük riskli spam ödüllenmez**
   - Today: Base hit Tempo granted on every contact per target incl. 0-damage/ignored hits (PlayerCombat.cs:940-956)
   - Change: Grant hit Tempo only when appliedHealthDamage>0 or guard actually damaged; better: move to TempoManager HitLanded subscriber
11. **[M] §8.2 V başlangıçta geçici, erken iptalde geri alınır; erken iptal edilmiş Vurgu sonuç üretmez**
   - Today: V pushed permanently at attack accept (ComboPatternTracker.cs:375); accent clears buffer at start (:358) with no restore on cancel; outcome-only facts OK (PlayerCombat.cs:1215)
   - Change: Matcher: Push returns a token; add Revert(token) restoring buffer/anchor; call from attack cancelled-before-Active event; same for accent consumption
12. **[S] §8.2 zorunlu bekleme Es değil (all notes)**
   - Today: Anchor = max(swing end, NextAttackReadyTime) only after V (ComboPatternMatcher.cs:99-105); after A/S anchor = note time, so forced dash/parry recovery counts toward Es
   - Change: Notify matcher of next-legal-action time after every note (Dash/Parry recovery end from ActionResolver)
   - Risk: OmurgaHarness Program.cs:516 test 'A + Es penceresinde V' encodes current behaviour
13. **[S] §8.2 düşman Perfect Parry'si ve ağır sendeleme kalıbı bozar; Normal Gard nota vermez**
   - Today: No clearing on enemy parry/stagger; PatternBroken has no producer (only consumers PerkBehaviours.cs:96, XP -2)
   - Change: On enemy-parried-player / heavy-stagger fact: matcher.Clear() + publish PatternBroken
14. **[S] §8.3 İnsan Kalbi: gerçek kaçınma, başarılı Clash, teknik savunma; Perfect Parry ilerletir; Kanlı Kabul varsayılan adım üretmez; tek tehditten çift ödül yok**
   - Today: Any IsDefenseSuccess (incl. BloodAccept, ClashEven, normal Parry) steps Human heart and awakening counter (PulseRingController.cs:124-128,338-347); 0.15s global throttle
   - Change: Explicit predicate table (Dodge/LastMoment/ClashWon/Overwhelm/PerfectParry; Parry = open flag); replace global throttle with per-root/threat consumption only
15. **[S] §8.4 erken iptal edilen hazırlık Karşılık Gücü tüketmez**
   - Today: CombatCore.Counter.Consume() at attack begin (PlayerCombat.cs:565)
   - Change: Peek at begin, Consume on Active entry or whiff
16. **[S] §12/B.4 XP: tekrar azalan (aynı düşmanın aynı hamlesi), manuel Riposte, normal Gard farmı yok**
   - Today: Diminish per enemy only; bosses exempt (SkillXpLedger.cs:74,416-436); Riposte XP from auto riposte
   - Change: Ordinal key (enemyId, attackKey) for defense kinds; boss uses attack-key repeat instead of full exemption
17. **[S] §12 P05 Çeliğin Sesi: Parry ilave GARD, Clash ilave DENGE**
   - Today: Both add balance (DefenseBalanceDamageAdd PerkRegistry.cs:92; SteelVoicePerk.ModifyHit uses stabilityMult PerkBehaviours.cs:125-130)
   - Change: Split stat: ParryGuardPressureAdd applied in parry reaction guard damage; keep Clash balance
18. **[M] §13.1 perk bonusları gerçek sonuca bağlı**
   - Today: One-shot bonuses consumed in ModifyHit before TakeDamage (PlayerCombat.cs:906) — wasted when an enemy blocks
   - Change: Add PerkHooks.HitResolved(enemy, rootId, result) and move consumption there

### Constants
- defenseBudget=24 (CombatCoreRules.cs:91)
- defenseStepFactors={1,0.6667,0.3333,0} (CombatCoreRules.cs:93)
- refillPerProgress=24, maxRefillPerEvent=10, refillPerStepBack=8 (CombatCoreRules.cs:95-99)
- progressGuardBreak=0.35, progressBalanceBreak=0.25, progressKill=0.3, repeatBreakFalloff=1 (CombatCoreRules.cs:102-106)
- alacakEnabled=true, alacakRate=0.5, alacakCap=12, alacakPayoutPerRefill=1 (CombatCoreRules.cs:109-114)
- gainParry=6, gainPerfectParry=12, gainDodge=5, gainLastMomentDodge=9, gainClash=10 (Even x0.5), gainBloodAccept=8 (CombatCoreRules.cs:117-122)
- counterCap=1.5, counterParry=0.10, counterPerfectParry=0.20, counterDodge=0.15, counterLastMomentDodge=0.30, counterClash=0.40, counterBloodAccept=0.25, counterRepeatFalloff=0.5, counterDecayDelay=4, counterDecayPerSecond=0.1, loss light/heavy 0.1/0.3 (CombatCoreRules.cs:125-137)
- decay mults active/reading/recovery/passive/fleeing = 0/0.35/0.1/1/1.5, activeSuccessHold=1.5, passiveAfterSeconds=3 (CombatCoreRules.cs:140-146)
- parryCooldown=1.2, focused/transition/combined cooldown x0.8/1.2/1.6 (=0.96/1.44/1.92), parryStartup=0.10, parryRecovery=0.08, minCooldown01=0.3, minRecovery01=0.35, maxRefundsPerCooldown=2 (CombatCoreRules.cs:16-62)
- ParrySystem: parryWindow=0.18, perfectWindowDuration=0.06, windowExtensionPerBlock=0.12, maxParryWindow=0.60, parryArcHalfAngle=90 (180° cone), counterWindowDuration=0.5 (ParrySystem.cs:9-41)
- Parry fail Tempo = -6 x ParryFailTempoLossMult (PlayerController.cs:781); ThreatBridge.MistakeWindow=0.45 (ThreatBridge.cs:21)
- TempoManager tiers 40/70/90, decayPerSecond=6, decay delay T0..T3 = 4.0/2.8/1.9/1.1, damage penalty T0/T1/T2 = 5/10/15, T3 drops to 89 (TempoManager.cs:31-40,388-416,453-462)
- Ölçü defaults maxGap=1.1, restOpen=0.15, restWindow=0.6, capacity 8 (ComboPatternMatcher.cs:15-21)
- Nabız: HumanAwakenThreshold=10, MinHumanStepInterval=0.15, HumanConflictWindow=1.0, MaxUnlockedSlots=5, ring Min/Max 3/8 (PulseRingRules.cs:10-21, PulseRing.cs:25-26)
- CrossPulse window=1.2, cooldown=6, resonanceWindowBonus=0.4, resonancePower=1.25 (CrossPulseRules.cs:110-113)
- XP: quality mults 1/1.2/1.5/1.75/2; diminishFreeEvents=5, diminishStep=0.08, floor 0.3; Parry 10, PerfectParry 18, Clash 14/14/7, Riposte(H) 12, BloodAccept(M) 12, ParryFailed -5, PatternBroken -2 (SkillXpLedger.cs:43-149)
- SkillFactProducers dodge/blood counter window 1.2 (SkillFactProducers.cs:23-24)
- Perk: P01ParryWindow=1.2, P03DefenseRecovery=0.75, P04FailTempoLoss=0.5, P05BalanceAdd=0.3, P05MarkSeconds=2.5, P13Recovery=0.75 (PerkRegistry.cs:35-41, PerkRegistry.Guard.cs:158-160)

### Tests encoding V2
- Tools/OverhaulHarness/Program.cs:388-446 group '6 DefenseBudget': asserts 12/8/4/0 for four consecutive Perfect Parries with a global step, refill/step-back, alacak cap 12, and per-enemy BreakProgress falloff. These break once a per-opponent layer 2 exists.
- Tools/OverhaulHarness/Program.cs:454+ group '7 CounterPower' and F2CoreTests.cs:48: CounterPower gains and family repeat falloff (V3 §8.4 composition and consume timing).
- Tools/OverhaulHarness/Program.cs:166-267 (ActionResolver) and F2CoreTests.cs:14-24: Parry cooldown = parryCooldown x context, starting at recovery end and independent of the outcome.
- Tools/OverhaulHarness/PrePlayAuditTests.cs:230-232: exact 0.96/1.44/1.92 Parry cooldowns. The OD-1..OD-4 StrikeFairness solver/simulation is built on those values (V3 §1.1 says StrikeFairness will be re-evaluated).
- Tools/OverhaulHarness/ReviewFix2Tests.cs:195-204 QpParryRules: 'kusursuz parry gardli hedefte gard kirar' (a Perfect Parry always guard-breaks). V3 replaces this with high guard damage. Also ReviewFix2Tests.cs:179-182 Q11 defenseOutcome budget semantics.
- Tools/OverhaulHarness/ReviewFixTests.cs:57-84: per-root refill cap and root-0 unlimited path of NotifyProgress.
- Tools/OverhaulHarness/PerkRuntimeTests.cs:206-220: D04/I03 defense Tempo through GrantDefense with a global step, and I03 CounterGainMult.
- Tools/OverhaulHarness/SkillTreeTests.cs group '17 SkillXpLedger' and Wave2SystemsTests W1/W2: per-enemy diminishing with boss exemption, Riposte/ParryFailed table values, dodge/blood counter windows (a parry counter window would be added).
- Tools/OverhaulHarness/HudTests.cs:8-20: Alacak span UI math (survives if Alacak is kept).
- Tools/OmurgaHarness/Program.cs:516 'A + Es penceresinde V: A V eslesmez' plus the anchor tests :533-614: Es after A is measured from the note time. V3's forced-wait rule changes this for A/S/Ç; tests for V-anchor = max(end, ready) stay valid.
- Tools/OmurgaHarness/Program.cs group '11 PulseRing' (:854+) and Wave2SystemsTests W4 CrossPulse: ring stepping and 1.2s/6s cross-pulse values (non-final in V3).
- PERK IMPACT (26 IDs) — A: parry timing/recovery/cooldown must be re-based on success-based, directional parry and must not touch forced punish locks (11): P01 (ParryWindowMult on window + max extension), P03 (DefenseRecoveryMult regardless of outcome), P04 (loss on every empty window), P13 (timed DefenseRecoveryMult; OnParryResolved also fires on ranged), C03 and C22 (window-shift stats injected into the Parry spec, ParrySystem.cs:203-204), C18 and O13 (ShortenRecovery(Parry)), C28 (TryCloseWindowAfterSuccess + multi-block window extension, EdgePerks.cs:343-362), I15 (essence ParryWindowMult, Devourer.cs:188), I16 (RefundParry burst, Devourer.cs:454).
- PERK IMPACT — B: triggered by any Parry/Clash/BloodAccept success; must exclude normal Gard and tighten to timed/heavy defense or Perfect Kabul (7): H06, H07, H08, H09, H10 (Sığınak IsBlock = any Parry/Clash, GuardPerks.Warden.cs:70-87), P12 (any BloodAccept), P14 (Store on any BloodAccept, GuardPerks.Mirror.cs:110).
- PERK IMPACT — C: explicit V3 semantic change (1): P05 (balance on both paths; V3 wants guard on Parry, balance on Clash).
- PERK IMPACT — D: one-shot hit bonus consumed in ModifyHit before block resolution, so it is wasted when an enemy blocks (6): P06 (Openings.TryConsume, GuardPerks.Duelist.cs:201), P10 (counters.Remove :190), D14 (opening book consume, GuardPerks.Dash.cs:148; D15/D17 stats ride on it), O20, O28, H29. P05 has the same issue.
- PERK IMPACT — E: guaranteed guard break that V3 says must be limited once Vurgu and enemies can defend (1 new): C10 (Finale breaksGuard=true, EdgePerks.Composer.cs:208). I15's GuardBreakOnCounter essence (Devourer.cs:303-311) is already counted in A.
- Survive with only predicate review (not counted): P02, P06-P10 openings driven by PerfectParry facts, H25/H26 (already need the player's manual real hit), C04/C25/C13 (read IsRestWindowOpen / own watcher), C15 (PerfectParry). Not perks but meaningless after manual riposte: HeroFormT3 nodes steel_guard/flawless_answer (Editor/HeroFormT3Setup.cs:47-49).
