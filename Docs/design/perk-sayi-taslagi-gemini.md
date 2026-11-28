# Perk sayı taslağı (Gemini Neon, 29 Kasım 2026)

Bu dosya 54 Yan perk ve altı uzmanlaşmanın 30 Büyük/Ustalık perk'i için **ilk sayı taslağıdır**. Gemini Neon (`gemini-4-neon-high`) tasarım belgesinin 3. ve 11. bölümlerinden üretti; araç kullanmadı, kodu görmedi. Onaylı karar değildir, oynanmadı. Uygulamada omurga kurallarına (tek tehdit tek ödül, Savunma Bütçesi, alt sınırlar) uymayan yerler düzeltilir; fiilen uygulanan sayılar `PerkRegistry` içindedir. Metin İngilizcedir çünkü kod yazan ajanlara girdi olarak üretildi.

### D11 Sessiz Adım
- Mechanic: Solo alternative (no stealth system exists). Dashing outside an enemy's frontal cone delays its turn-to-face tracking and next attack start.
- Numbers: 120° frontal cone exclusion; 0.25 s tracking and initiation delay; 4.5 m max trigger radius.
- Limiter: 4.0 s cooldown per enemy; does not interrupt committed attack windups or active swings.
- Resource: none.
- Boss or single-target rule: Delay halves to 0.12 s on bosses with an 8.0 s per-boss cooldown; never cancels multi-hit sequences.
- Risk: Subtle enemy hesitation can feel like AI lag without a clear phantom audio-visual tell.

### D12 Son Anda
- Mechanic: Your first Dash per room while at critical HP extends that Dash's invulnerability frames.
- Numbers: Triggers at 25% HP or below (25 HP); i-frames extend from 0.12 s to 0.22 s (+0.10 s); non-stacking with other i-frame sources.
- Limiter: Once per room; never stacks durations additively with wake-up or swap i-frames.
- Resource: none.
- Boss or single-target rule: Identical behavior (once per boss room); does not bypass unavoidable arena wipe mechanics.
- Risk: Players may burn the charge accidentally on a repositioning Dash right after dropping to 25% HP.

### D13 Hafif Suret
- Mechanic: Dashing leaves a brief afterimage at your origin that interrupts tracking of enemies not yet committed to an attack.
- Numbers: 0.45 s afterimage duration; 0.30 s tracking pause; 4.0 m influence radius.
- Limiter: 3.5 s internal cooldown; 5.0 s per-enemy cooldown; never alters already committed attack windups or active frames.
- Resource: none.
- Boss or single-target rule: Boss tracking pause halves to 0.15 s with an 8.0 s cooldown; committed boss swings track normally.
- Risk: If the boundary between uncommitted pursuit and committed windup is unclear, players expect free dodge-cancels mid-swing.

### D14 Kör Nokta
- Mechanic: Dashing from an enemy's front arc into its rear arc marks it with a Positional Opening; your next direct melee hit consumes it for bonus damage and Balance damage.
- Numbers: 120° front to 120° rear pass within 3.5 m; 2.5 s mark duration; +20% melee damage (+3 on 15 base) and +15 Balance damage.
- Limiter: 4.0 s Opening cooldown per enemy; consumed by 1 direct melee hit only; secondary effects cannot consume or proc it.
- Resource: none.
- Boss or single-target rule: Works fully against bosses; rear arc scales with boss hitbox radius and respects stagger immunity windows.
- Risk: Fast enemy turn speeds can make front-to-rear detection feel inconsistent if arc checks evaluate too late.

### D15 Cerrahi Darbe
- Mechanic: Consuming a Positional Opening with a direct melee hit deals extra Balance damage and strips active enemy Guard.
- Numbers: +25 bonus Balance damage (+40 total with D14); 20 Guard damage on the consuming hit.
- Limiter: Applies only to the single direct hit consuming an active Positional Opening; 4.0 s per-enemy Opening cooldown applies.
- Resource: none.
- Boss or single-target rule: Deals full +25 Balance and 20 Guard damage to bosses without overriding post-stagger immunity or causing guard-locks.
- Risk: Stacking too much single-hit Balance damage can trivialize normal enemies into instant stagger loops.

### D16 Kesintisiz Takip
- Mechanic: Killing an enemy with the direct hit that consumes a Positional Opening (or within a brief follow-up window) refunds part of Dash cooldown.
- Numbers: 70% Dash cooldown refund (0.315 s refunded; min cooldown clamped at 0.135 s); 0.6 s post-consumption kill window.
- Limiter: Max 2 refunds per Dash cooldown cycle; 2 triggers max per 4.0 s; secondary AoE kills do not trigger.
- Resource: none.
- Boss or single-target rule: Breaking a boss's Balance via a Positional Opening grants 1 Dash cooldown refund (8.0 s per-boss cooldown).
- Risk: Rapid multi-kill chains can push Dash cadence near the 30% cooldown floor and blur enemy counterplay.

### D17 Yırtıcı Geçiş
- Mechanic: A single Dash passing front-to-rear across multiple enemies applies Positional Opening to each valid target crossed.
- Numbers: Up to 3 enemies marked per Dash; 2.5 m lateral pass corridor; 2.5 s mark duration per target.
- Limiter: Hard cap of 3 targets per Dash; respects each enemy's individual 4.0 s Opening cooldown.
- Resource: none.
- Boss or single-target rule: Passing cleanly front-to-rear within 2.0 m of a single boss extends its Positional Opening duration by +0.5 s (to 3.0 s).
- Risk: Marking three enemies at once can clutter target visuals if marks lack clear directional facing cues.

### D18 Ölüm Koreografisi
- Mechanic: Consuming a Positional Opening grants a Free Dash charge that costs no cooldown; chaining onto different marked enemies sustains the dance.
- Numbers: 1 Free Dash charge per consumed Opening; 1.8 s use window; max 3 Free Dashes per chain; standard 0.12 s non-stacking i-frames.
- Limiter: Same enemy cannot grant two charges in one chain; 8.0 s lockout after chain ends or expires.
- Resource: Free Dash Chain (0 to 3 charges; fills on distinct Opening consumption, empties on spend, timeout, or chain cap).
- Boss or single-target rule: Against a single boss, consuming Openings earned after 2 distinct boss attack patterns grants 1 Free Dash (max 2 per 12.0 s, 8.0 s lockout).
- Risk: Free i-frame Dashes back-to-back can feel untouchable if input timing between attacks is too forgiving.

### D19 Açılış Hamlesi
- Mechanic: Your first aggressive Dash in a combat room that closes into melee range and lands a direct hit shortly after grants offensive Tempo.
- Numbers: Dash must end within 2.5 m of an enemy; direct hit within 0.8 s; +10 Tempo.
- Limiter: Once per combat room; empty Dashes or missed follow-ups yield 0 Tempo; secondary effects cannot trigger.
- Resource: Tempo (0 to 100 meter; offensive gain, not drawn from Defense Budget).
- Boss or single-target rule: Works identically once at the start of a boss encounter.
- Risk: Players may feel forced to open every room with Dash even when enemy spawns punish immediate gap-closing.

### D20 Zayıf Halka
- Mechanic: After Dashing, your first direct melee attack aimed at a low-HP enemy gains increased lunge reach.
- Numbers: Targets at 35% HP or below; +30% melee reach (+0.6 m on 2.0 m base); 1.2 s buff window after Dash.
- Limiter: Consumes on 1 attack per Dash; 2.5 s internal cooldown; does not alter windup or recovery speed.
- Resource: none.
- Boss or single-target rule: Triggers against bosses at 35% HP or below (or 35% of active phase HP).
- Risk: Sudden lunge distance spikes can pull the player into adjacent ground hazards or enemy cleaves.

### D21 Yön Değişimi
- Mechanic: Attacking sharply opposite your Dash direction immediately after Dashing accelerates that attack's windup.
- Numbers: Aim angle 135° or greater opposite Dash vector; 0.6 s window; 20% windup reduction, strictly clamped at 60% minimum base windup.
- Limiter: Applies to 1 attack per Dash; 2.0 s cooldown; never bypasses the 60% weapon windup floor.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; preserves full enemy readability and animation commitment.
- Risk: Combining with other speed buffs near the 60% windup floor can make heavy swings look snappy or truncated.

### D27 Dar Geçit
- Mechanic: When a Dash is cut short by wall collision during active combat, part of its cooldown is refunded.
- Numbers: Wall impact within first 50% of Dash distance; requires enemy within 4.5 m; refunds 40% Dash cooldown (0.18 s; min CD 0.135 s).
- Limiter: Max 1 refund per cooldown cycle; 5.0 s internal cooldown; inactive outside combat to stop wall-Dash farming.
- Resource: none.
- Boss or single-target rule: Works identically in boss arenas whenever the boss is within 4.5 m.
- Risk: Players cornered near walls could unintentionally rely on refund timing that goes on cooldown during tight escapes.

### D28 Tuzak Okuyucu
- Mechanic: Inactive until trap rooms with hidden traps exist. Planned spec: Dashing reveals hidden traps nearby for a brief window.
- Numbers: Inactive (planned: 5.5 m reveal radius; 3.0 s visibility duration; 0 damage or Tempo).
- Limiter: Inactive (planned: 4.0 s internal cooldown; visual reveal only).
- Resource: none.
- Boss or single-target rule: Inactive until trap rooms exist; no combat effect in boss rooms without hidden traps.
- Risk: Offering an unimplemented trap perk in live pools creates a dead draft pick; hide from roll tables until trap rooms ship.

### D29 Sürtünme
- Mechanic: Dashing closely past an enemy applies a brief movement-speed slow without altering active attack animations.
- Numbers: 1.4 m proximity radius; 25% movement speed slow; 1.2 s duration; 0% effect on attack windup or active frames.
- Limiter: 4.0 s cooldown per enemy; non-stacking; refreshes only after expiration.
- Resource: none.
- Boss or single-target rule: Boss movement slow caps at 12% for 0.8 s with an 8.0 s per-boss cooldown.
- Risk: Players may expect the slow to delay enemy swing timing and mistime Parries when attack speed stays unchanged.

### P11 İlk İzlenim
- Mechanic: The first attack performed by each distinct enemy archetype in a room displays an earlier visual and audio telegraph cue.
- Numbers: +0.15 s earlier telegraph cue; actual enemy attack windup and hitbox timing remain unchanged.
- Limiter: Once per enemy archetype per room; informational cue only with no stat bonus.
- Resource: none.
- Boss or single-target rule: Triggers once on the first signature attack of each distinct boss phase.
- Risk: Showing an earlier cue without changing impact timing can cause veterans to Parry prematurely on first encounters.

### P12 Son Savunma
- Mechanic: Your first successful Parry (or timed Demon Kanlı Kabul) per room against a genuine enemy attack at critical HP heals you.
- Numbers: Triggers at 25% HP or below (25 HP); restores 12 HP; requires incoming raw attack damage of 10 or more.
- Limiter: Once per room; 1 defensive reward per enemy attack; environmental and self-inflicted damage excluded.
- Resource: none.
- Boss or single-target rule: Works once per boss encounter; Demon Kanlı Kabul still takes its normal 50% hit damage before healing 12 HP.
- Risk: Demon form may survive lethal hits awkwardly if healing resolves before instead of after Kanlı Kabul damage.

### P13 Sabırlı Çelik
- Mechanic: Holding off from attacking for a deliberate beat before Parrying (or Demon Kanlı Kabul) shortens that defense's recovery.
- Numbers: 1.5 s without initiating an attack; 25% Parry/Kanlı Kabul recovery reduction, strictly clamped at 35% minimum base recovery.
- Limiter: 4.0 s cooldown after triggering; non-stacking with other speed buffs beyond the 35% floor; resets immediately on any attack.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; encourages patient reads without accelerating Parry cooldown (1.2 s base).
- Risk: Passive waiting for 1.5 s can feel sluggish in high-Tempo builds unless timed during enemy approach windows.

### P19 İz Sürücü
- Mechanic: Reflecting a projectile via Parry (or launching an Ayna energy bolt via Demon Kanlı Kabul) highlights its source enemy and boosts your melee damage against it.
- Numbers: 5.0 s highlight duration (visible through obstacles); +10% direct melee damage against marked target.
- Limiter: 1 marked target per reflection; refreshes duration without stacking damage; secondary AoEs do not benefit.
- Resource: none.
- Boss or single-target rule: Highlights boss cleanly for 3.5 s with +10% direct melee damage on an 8.0 s internal cooldown.
- Risk: In melee-only rooms without Ayna's melee energy bolt, this side perk has zero triggers.

### P20 Cam Kırığı
- Mechanic: A reflected projectile striking a wall or terrain shatters into a small shock burst that deals Balance damage.
- Numbers: 2.5 m shatter radius; 18 Balance damage; 0 HP damage.
- Limiter: 1 shatter per projectile; 2.0 s internal cooldown; secondary effect cannot trigger Tempo, lifesteal, or Heart procs.
- Resource: none.
- Boss or single-target rule: Deals 18 Balance damage if the boss stands within 2.5 m of wall impact; respects boss stagger immunity.
- Risk: Intentionally aiming reflections at walls instead of enemies feels counterintuitive unless rooms are tight.

### P21 Son Işık
- Mechanic: Killing an enemy with a reflected projectile briefly slows all nearby enemy projectiles in flight.
- Numbers: 7.0 m radius around player; 35% projectile speed reduction; 2.0 s duration; non-stacking.
- Limiter: 5.0 s internal cooldown; simultaneous kills refresh duration only without stacking slow strength.
- Resource: none.
- Boss or single-target rule: Triggers when a reflected projectile breaks boss Guard or kills a boss-summoned add (8.0 s cooldown).
- Risk: Sudden projectile deceleration can throw off a player's established Parry rhythm on already-incoming shots.

### P22 Darbe Birikimi
- Mechanic: Clashing generates Clash Energy scaled by the Clash outcome and whether the enemy attack is heavy.
- Numbers: Energy gained: Lost 10, Even 20, Won 30, Overwhelm 45; +10 bonus if enemy attack is Heavy (20+ raw damage).
- Limiter: 1 energy gain per enemy attack; 0.6 s internal cooldown; applies identically to Human and Demon forms.
- Resource: Clash Energy (0 to 100 capacity; fills via Clashes, decays at 5/s after 6.0 s without Clashing, clears on room end).
- Boss or single-target rule: Works fully against bosses; heavy boss blades yield high Clash Energy per clean exchange.
- Risk: Granting 10 Energy on Lost Clashes must stay small so players never face-tank bad Clashes to farm energy.

### P23 Kırılan Çember
- Mechanic: Your next Even, Won, or Overwhelm Clash spends stored Clash Energy to release a ring of Balance damage and brief flinch.
- Numbers: Spends 40 Clash Energy; 4.0 m radius; 30 Balance damage; 0.35 s flinch on normal enemies; 0 HP damage.
- Limiter: 3.0 s cooldown; 1 trigger per Clash; secondary effect cannot trigger Tempo, lifesteal, or Heart procs.
- Resource: Clash Energy (0 to 100 capacity; spends 40 on trigger).
- Boss or single-target rule: Deals 30 Balance damage to bosses without interrupting committed heavy windups or bypassing stagger immunity.
- Risk: Auto-spending 40 Energy on mid-fight Clashes can delay reaching 100 Energy for P26 unless players pace engagements.

### P24 Direnen Kılıç
- Mechanic: Taking a staggering or knockback hit while holding enough Clash Energy automatically spends Energy to negate control loss, not HP damage.
- Numbers: Spends 30 Clash Energy; prevents 100% of stagger and knockback; player still takes 100% of incoming HP damage (50% under Demon Kanlı Kabul).
- Limiter: 3.5 s internal cooldown; 1 trigger per enemy attack; does not block damage or grant invulnerability.
- Resource: Clash Energy (0 to 100 capacity; spends 30 on trigger).
- Boss or single-target rule: Prevents boss knockback and stagger normally; does not break scripted boss grabs.
- Risk: Players can accidentally trade large chunks of HP without noticing because lack of hitstun hides incoming damage.

### P25 Zincir Kopuşu
- Mechanic: Clashing a different enemy than your previous Clash target grants bonus Clash Energy.
- Numbers: +15 bonus Clash Energy per qualifying Clash; tracks last 2 Clashed enemy IDs.
- Limiter: 1 bonus per Clash; 1 defensive reward per enemy attack; repeating the same enemy within last 2 Clashes grants 0 bonus.
- Resource: Clash Energy (0 to 100 capacity; fills by +15, capped at 100).
- Boss or single-target rule: Against a single boss, Clashing a different boss attack ID than your last 2 Clashed attacks grants the same +15 bonus Energy.
- Risk: Bosses with small melee move pools can struggle to supply three distinct Clashable attack IDs consistently.

### P26 Çeliğin İsyanı
- Mechanic: At full Clash Energy, your next Won or Overwhelm Clash discharges all Energy into a power-scaled shockwave.
- Numbers: Spends 100 Energy; 5.5 m radius; deals 18 + 100% of enemy raw attack damage (cap 50 damage) and 55 Balance damage; breaks normal Guard.
- Limiter: 8.0 s lockout after discharge; cannot gain Clash Energy from the triggering Clash; secondary effect yields no primary rewards.
- Resource: Clash Energy (0 to 100 capacity; empties fully to 0 on trigger).
- Boss or single-target rule: Deals capped 50 HP damage, 55 Balance damage, and 35 Guard damage to bosses; never guard-locks or perma-staggers.
- Risk: Requiring Won/Overwhelm Clash on high-power boss swings can feel punishing if Demon or Human power ratios swing too tightly.

### P27 Kıvılcım İzi
- Mechanic: Any Even, Won, or Overwhelm Clash showers nearby uncommitted small enemies with sparks, delaying their next attack decision.
- Numbers: 3.0 m spark radius; 0.35 s attack initiation hesitation on small/normal enemies.
- Limiter: 4.0 s cooldown per enemy; never interrupts committed swings; secondary effect grants no Tempo or procs.
- Resource: none.
- Boss or single-target rule: Elites and bosses are immune to hesitation and instead take 8 Balance damage (6.0 s per-target cooldown).
- Risk: Spark VFX must stay compact so they do not obscure follow-up melee telegraphs from elites behind small enemies.

### P28 Sağlam Zemin
- Mechanic: Reduces player knockback distance and pushback recovery suffered during any Clash exchange.
- Numbers: 50% Clash knockback distance reduction; 15% Clash pushback recovery reduction, clamped at 35% minimum base recovery.
- Limiter: Passive per Clash; provides no damage reduction, Tempo, or extra i-frames.
- Resource: none.
- Boss or single-target rule: Applies full 50% knockback reduction against bosses, keeping the player in immediate counterattack range.
- Risk: Staying closer after a Lost Clash can leave the player inside a boss's immediate follow-up cleave.

### P29 Meydan Okuma
- Mechanic: Solo alternative (no companions exist). Winning or tying a Clash (or Perfect Parry) challenges the target, stopping retreat and clarifying its next Clash window.
- Numbers: 4.0 s challenge mark; prevents disengage/retreat AI; +0.12 s clearer Clash telegraph cue on its next melee swing.
- Limiter: 1 active challenge mark at a time; 6.0 s per-enemy cooldown.
- Resource: none.
- Boss or single-target rule: Does not override boss phase-transition leaps; still grants the +0.12 s Clash clarity cue on its next melee swing (8.0 s cooldown).
- Risk: Forcing skirmisher enemies not to retreat can slightly break intended enemy spacing patterns if duration runs too long.

### C11 Son Nota
- Mechanic: Killing an enemy with a Cadence Vurgu (pattern finisher) extends your Cadence note-buffer memory for the next pattern.
- Numbers: +1.2 s added to note-buffer memory duration for the next single pattern.
- Limiter: Non-stacking; 3.0 s internal cooldown; secondary effects cannot trigger.
- Resource: Cadence note buffer (extends active timeout by +1.2 s, resets once the next pattern finishes or expires).
- Boss or single-target rule: Breaking a boss's Balance with a Vurgu grants the same +1.2 s note-buffer extension (8.0 s cooldown).
- Risk: Changing buffer length mid-fight can subtly disrupt muscle memory if the UI does not clearly show the extended timer.

### C12 Ön Sezi
- Mechanic: When 1 note remains to complete an equipped Cadence pattern, plays an audio-visual cue and slightly widens the final note's valid timing window.
- Numbers: Triggered at N-1 notes; +0.06 s timing window tolerance on the final note; 0 damage or Tempo bonus.
- Limiter: 1 cue per pattern; passive; does not bypass minimum windup or recovery floors.
- Resource: Cadence note buffer (reads current pattern progress; neither fills nor empties it).
- Boss or single-target rule: Works identically in boss and single-target fights.
- Risk: Frequent chimes on short 2-note or 3-note patterns can cause audio fatigue if not mixed subtly.

### C13 Kusurlu Beste
- Mechanic: Breaking an active Cadence pattern in combat grants extra timing tolerance on your next deliberate Rest (Es).
- Numbers: Requires at least 2 valid notes entered in combat before the break; +0.25 s tolerance window on next Es.
- Limiter: Max 1 stored charge; 5.0 s cooldown; empty out-of-combat whiffs do not arm the charge.
- Resource: none.
- Boss or single-target rule: Works identically against bosses.
- Risk: Players rarely deliberately fail patterns for a small Es window, so the buff needs clear HUD feedback to be noticed.

### C19 Kalp Hafızası
- Mechanic: Your first valid Pulse (Nabız) token activation in each combat room grants bonus Tempo.
- Numbers: +8 Tempo on the first genuine token activation (hit, valid defense, or valid combat beat).
- Limiter: Once per combat room; inactive in safe/rest rooms; empty air swings do not trigger; defensive token activations obey the 24 Defense Budget.
- Resource: Tempo (0 to 100 meter; fills by +8 once per room).
- Boss or single-target rule: Triggers once at the start of a boss room on the first genuine token activation.
- Risk: If passive Es tokens count as valid without enemy presence, players could cheese free Tempo before engaging.

### C20 Sessiz Atım
- Mechanic: Landing a deliberate Rest (Es) step highlights nearby enemies currently winding up attacks with crisp directional cues.
- Numbers: 8.0 m scan radius; 1.0 s enemy outline and threat-direction indicator; 0 damage or Tempo gain.
- Limiter: 2.5 s internal cooldown; requires deliberate Es after a legal action window, never automatic animation waits.
- Resource: none.
- Boss or single-target rule: Highlights boss windups cleanly within 8.0 m for 1.0 s.
- Risk: Highlighting too many enemies simultaneously in dense rooms can reduce contrast on the single lethal threat.

### C21 Son Atım
- Mechanic: Triggering a healing Pulse (Nabız) token right as the final enemy in a room dies boosts that heal's strength.
- Numbers: 0.6 s window around the final kill; +50% heal effectiveness (capped at +10 bonus HP).
- Limiter: Once per room; excess healing cannot exceed max HP (unless paired with I12).
- Resource: none.
- Boss or single-target rule: Triggers when a healing token activates within 0.6 s of clearing a boss phase or defeating the boss.
- Risk: Syncing a rotating ring's healing beat to the exact killing blow can feel overly lucky without visual ring-timing mastery.

### C22 Legato
- Mechanic: Performing distinct successful combat actions back-to-back builds Flow stacks that accelerate legal action-to-action transitions.
- Numbers: +1 Flow stack per distinct successful action (Light, Heavy, Dash-evade, Parry/Kanlı Kabul, Clash, Vurgu); max 5 stacks; 3.5 s base duration; 6% faster legal transitions per stack (max 30%, recovery clamped at 35% base).
- Limiter: Repeating the previous action type grants 0 Flow; whiffs do not count; legal transition windows only.
- Resource: Flow (0 to 5 stacks; fills on distinct actions, empties completely on 3.5 s timeout or unmitigated HP hit).
- Boss or single-target rule: Works identically against bosses; Demon Kanlı Kabul counts as mitigated and preserves Flow.
- Risk: Tight 3.5 s Flow decay can feel punishing during boss disengage phases without C24 or C25.

### C23 Staccato
- Mechanic: Pressing Dash or Parry/Kanlı Kabul right after an attack's active damage phase finishes cancels part of its remaining recovery.
- Numbers: 0.14 s timing window starting immediately after active hitbox frames end; cuts 40% of remaining recovery, strictly clamped at 35% base recovery.
- Limiter: 1 cancel per attack; never cancels before active damage frames finish; never reduces Dash (0.45 s) or Parry (1.2 s) cooldowns.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; preserves full attack commitment during windup and active frames.
- Risk: Late active-frame hitstop can desync player timing if the 0.14 s cancel window does not pause during hitstop.

### C24 Crescendo
- Mechanic: Performing a meaningful action distinct from your last two recorded action types extends active Flow duration and grants offensive Tempo.
- Numbers: +1.2 s Flow duration (capped at 7.0 s remaining); +3 Tempo when the action is an offensive hit or Vurgu.
- Limiter: 0.5 s internal cooldown; repeating either of the last 2 action types grants 0 extension; defensive actions grant 0 Tempo here.
- Resource: Flow (0 to 5 stacks, max 7.0 s timer) and Tempo (0 to 100 meter).
- Boss or single-target rule: Works identically against bosses; encourages rotating Light, Heavy, Vurgu, Dash, and Parry/Clash.
- Risk: Tracking a 2-action history without a subtle HUD icon can confuse players about why an action failed to extend Flow.

### C25 Fermata
- Mechanic: Entering a deliberate Rest (Es) temporarily freezes both Flow and Tempo decay.
- Numbers: Up to 1.8 s decay freeze; ends immediately upon performing any action or taking a hit.
- Limiter: 6.0 s cooldown starting when the freeze ends; max 1 freeze per deliberate Es; mandatory animation recovery does not trigger Es.
- Resource: Flow and Tempo (pauses decay only; generates 0 new stacks or Tempo).
- Boss or single-target rule: Ideal during boss repositioning or untargetable windows; still subject to the 1.8 s hard cap.
- Risk: Players expecting instant freeze right after swinging may fail to trigger if they do not respect mandatory recovery before Es.

### C26 Kesintisiz İcra
- Mechanic: Reaching 5 Flow stacks enters Maestro state, unlocking deeper legal recovery cancels sustained only by distinct successful actions.
- Numbers: 4.0 s base duration; legal recovery cancels cut up to 60% remaining recovery (strictly clamped at 35% base); +0.05 s input buffer; +0.6 s per distinct successful action (max +3.0 s, 7.0 s total cap).
- Limiter: Repeating same action grants 0 extension; drains Flow to 0 and imposes 10.0 s lockout on end; cooldowns remain clamped at 30% minimum.
- Resource: Flow (requires 5/5 stacks to trigger; empties to 0 when Maestro ends).
- Boss or single-target rule: Works identically against bosses; preserves enemy attack readability and player commitment phases.
- Risk: Hitting the 35% recovery floor quickly can make Maestro feel indistinguishable from C22+C23 unless input fluidity feels markedly crisper.

### C27 Temiz Kapanış
- Mechanic: Killing an enemy with the final strike of a normal attack chain shortens that finisher's remaining recovery.
- Numbers: 35% remaining recovery reduction, strictly clamped at 35% minimum base recovery.
- Limiter: 1 trigger per chain finisher; secondary AoE or DoT kills do not qualify.
- Resource: none.
- Boss or single-target rule: Breaking a boss's Guard or Balance with the normal chain finisher grants the same 35% recovery reduction (6.0 s cooldown).
- Risk: Players already running C23 or C26 may hit the 35% recovery cap and see diminishing returns.

### C28 Karşı Ritim
- Mechanic: After a successful Parry (or timed Demon Kanlı Kabul), the legal transition window into Dash opens earlier without altering Dash cooldown.
- Numbers: Dash transition opens 0.08 s earlier; effective recovery strictly clamped at 35% base; Dash cooldown stays at 0.45 s base.
- Limiter: 1 early transition per successful Parry/Kanlı Kabul; 1 defensive reward per enemy attack; never refunds cooldown.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; enables crisp Parry-into-flank-Dash repositioning.
- Risk: Opening Dash too early can make players accidentally Dash out of their own Parry riposte window.

### C29 Sessiz Başlangıç
- Mechanic: Your first melee attack launched from outside active combat has accelerated windup.
- Numbers: Requires 2.5 s out of combat (or fresh room entry); 20% windup reduction, strictly clamped at 60% minimum base windup.
- Limiter: Consumed on 1 swing; 6.0 s out-of-combat reset timer; never triggers mid-brawl.
- Resource: none.
- Boss or single-target rule: Triggers once on your opening strike of a boss fight.
- Risk: Kiting for 2.5 s just to re-arm a 20% windup buff can slow pacing if combat-exit timers trigger too generously.

### O11 Kızıl Uyarı
- Mechanic: While at high Tempo, lethal or heavy enemy attacks display an earlier, amplified crimson warning cue.
- Numbers: Active at 70 Tempo or higher (T2+); triggers on attacks dealing 25+ raw damage or lethal at current HP; +0.15 s earlier cue (attack timing unchanged).
- Limiter: Informational visual-audio cue only; 1 cue per qualifying attack; no damage or defense stats granted.
- Resource: Tempo (reads current Tempo >= 70; does not fill or drain it).
- Boss or single-target rule: Highlights heavy and lethal boss swings identically whenever Tempo is 70 or above.
- Risk: High visual intensity at T2–T3 combined with crimson flashes can cause screen clutter during chaotic room fights.

### O12 Son Köz
- Mechanic: After dropping out of high Tempo, the first light enemy hit you suffer shortly afterward causes reduced Tempo loss.
- Numbers: Triggers on dropping below 70 Tempo from T2/T3; 5.0 s protection window; 50% less Tempo loss on first hit under 20 raw damage.
- Limiter: Once per tier-drop cycle; 8.0 s internal cooldown; heavy hits (20+ raw) and self-damage excluded.
- Resource: Tempo (protects against Tempo loss; generates 0 Tempo).
- Boss or single-target rule: Works identically against bosses; softens chip-damage spirals after losing T2.
- Risk: Because heavy hits are excluded, players may feel the safety net fails against the attacks they fear most.

### O13 Sınır Refleksi
- Mechanic: Reaching maximum Tempo immediately shaves a portion off your current action's remaining recovery.
- Numbers: Triggers at 100 Tempo; reduces remaining recovery by 30%, strictly clamped at 35% minimum base recovery.
- Limiter: 8.0 s cooldown; must drop below 85 Tempo before re-arming to prevent 99-to-100 flicker farming.
- Resource: Tempo (reads 100 Tempo threshold; does not spend it).
- Boss or single-target rule: Works identically against bosses.
- Risk: Reaching 100 Tempo mid-Dash or during idle frames wastes the recovery cut if the trigger does not require an active recovery phase.

### O14 Gizli Hazne
- Mechanic: Legitimate Tempo gained while already at 100 Tempo overflows into a persistent Tempo Reserve pool.
- Numbers: Stores 60% of overflow Tempo; base Reserve capacity 30; max 12 Reserve stored from any single action.
- Limiter: Only legitimate offensive or Defense-Budget-legal Tempo overflows; whiffs, self-damage, and secondary effects store 0; disabled during O18.
- Resource: Tempo Reserve (0 to 30 capacity, 50 with O15; fills from overflow at 100 Tempo, carries across rooms, resets on run end).
- Boss or single-target rule: Works identically against bosses; rewards sustaining 100 Tempo during boss pressure windows.
- Risk: Storing defensive overflow could bypass the 24 Defense Budget if budget caps are not checked before overflow conversion.

### O15 Saklı Güç
- Mechanic: Expands Tempo Reserve capacity, improves overflow conversion efficiency, and guarantees zero passive Reserve decay.
- Numbers: Raises Reserve capacity from 30 to 50; increases overflow conversion from 60% to 75%; 0/s passive decay across combat and rooms.
- Limiter: Hard capacity cap of 50; resets to 0 on run end; still obeys O14's 12 Reserve per-action storage cap.
- Resource: Tempo Reserve (0 to 50 capacity; fills at 75% overflow efficiency, empties only via Reserve spenders).
- Boss or single-target rule: Works identically in boss fights, letting players enter boss arenas with a full 50 Reserve bank.
- Risk: Entering a boss room with 50 banked Reserve can let players stay in T3 almost effortlessly unless O16/O18 cooldowns stay firm.

### O16 Geri Besleme
- Mechanic: Transfers stored Tempo Reserve into main Tempo either manually or automatically when Tempo falls below T1.
- Numbers: Transfers up to 30 Reserve at 1:1 into main Tempo (capped at 100); auto-trigger threshold below 40 Tempo in combat; manual usable below 90 Tempo.
- Limiter: 5.0 s shared cooldown between manual and auto modes; requires at least 15 Reserve; disabled while O18 is active.
- Resource: Tempo Reserve (spends up to 30) and Tempo (fills up to +30, max 100).
- Boss or single-target rule: Works identically against bosses; rescues Tempo after mandatory boss disengagement phases.
- Risk: Auto-triggering right as a room ends wastes banked Reserve on decaying post-combat Tempo unless gated to active enemies.

### O17 Bedelin Karşılığı
- Mechanic: When a heavy enemy hit would drain your Tempo, automatically spends Reserve to absorb most of the Tempo loss.
- Numbers: Triggers on hits of 20+ raw damage; spends Reserve at 1:1 to absorb 60% of Tempo loss, capped at 20 Tempo saved per hit.
- Limiter: 1 trigger per enemy attack; 2.5 s cooldown; self-inflicted costs do not trigger.
- Resource: Tempo Reserve (spends up to 20 per heavy hit to shield main Tempo).
- Boss or single-target rule: Works identically against bosses; helps preserve T2/T3 through unavoidable chip or Kanlı Kabul exchanges.
- Risk: Automatic drain on heavy hits can unexpectedly drop Reserve below 50 right before the player wants to activate O18.

### O18 İkinci Zirve
- Mechanic: At full Reserve, manually activate Second Peak so all Tempo decay and Tempo costs draw from Reserve while locking main Tempo against decay.
- Numbers: Requires full Reserve (50/50, or 30/30 without O15); lasts up to 6.0 s or until Reserve hits 0; minimum drain 6 Reserve/s while active.
- Limiter: 12.0 s cooldown after ending; O14 overflow storage is completely disabled while active so Reserve cannot self-feed.
- Resource: Tempo Reserve (drains continuously at >= 6/s until 0 or 6.0 s timeout, protecting main Tempo).
- Boss or single-target rule: Works identically in boss fights; sustains T3 pressure cleanly without overlapping Taşkın T4.
- Risk: Locking main Tempo against hit penalties too strongly would remove mistake stakes; enemy hits should still drain Reserve directly.

### O19 Savaş Öncesi
- Mechanic: Exiting a rest or hub room retains a starter chunk of Tempo instead of starting at zero.
- Numbers: Sets starting Tempo to 25 upon leaving a rest room; decay paused for 10.0 s into the next combat room.
- Limiter: Once per rest room exit; cannot be refreshed by walking back and forth between cleared rooms.
- Resource: Tempo (0 to 100 meter; sets floor to 25 once per rest transition).
- Boss or single-target rule: Applies cleanly if a rest room precedes a boss arena.
- Risk: If the player already holds more than 25 Tempo, this perk must not overwrite their higher Tempo downward.

### O20 Kayıp Kıvılcım
- Mechanic: Your first legitimate overflow Tempo earned at 100 Tempo charges your blade, adding bonus Balance damage to your next direct melee hit.
- Numbers: Triggers on any valid Tempo overflow at 100; 4.0 s charge duration; +15 Balance damage on next direct melee hit.
- Limiter: Max 1 charge held (non-stacking); 4.0 s cooldown after consumption; secondary effects cannot charge or consume it.
- Resource: Tempo (reads overflow at 100; spends 0 Tempo).
- Boss or single-target rule: Deals full +15 Balance damage to bosses; respects boss stagger immunity windows.
- Risk: Works even without the Hazne specialization, so the 4.0 s cooldown is vital to prevent constant +15 Balance spam at T3.

### O21 Derin Nefes
- Mechanic: Deliberately refraining from attacking while taking no hits during active combat temporarily pauses Tempo decay.
- Numbers: 1.6 s uninterrupted combat hold (no attacks, no hits taken); pauses Tempo decay for 2.5 s.
- Limiter: 8.0 s cooldown after pause ends; breaks immediately upon taking a hit; generates 0 new Tempo; inactive out of combat.
- Resource: Tempo (pauses decay only; does not fill meter).
- Boss or single-target rule: Useful during boss untargetable or bullet-hell phases without letting players farm Tempo passively.
- Risk: Players may accidentally cancel the 1.6 s charge by tapping a quick attack 0.1 s too early.

### O27 Heybet
- Mechanic: The first time you reach T3 Tempo in a room, nearby uncommitted small enemies hesitate briefly before their next attack.
- Numbers: Triggers at 90 Tempo; 6.5 m radius; 0.45 s hesitation on small/normal enemies not in an active swing.
- Limiter: Once per room; never interrupts committed attack windups or active frames.
- Resource: Tempo (reads >= 90 threshold; spends 0 Tempo).
- Boss or single-target rule: Elites and bosses are immune to hesitation and instead take 15 Balance damage (once per room).
- Risk: Triggering automatically upon crossing 90 Tempo can waste the stagger pause when no small enemies are nearby.

### O28 Kırılgan Cesaret
- Mechanic: When a nearby Elite enemy's Guard drops low, its Guard break opportunity highlights and your next direct hit deals bonus Guard damage.
- Numbers: 6.0 m range; triggers at 30% Guard or below; +12 Guard damage on next direct melee hit.
- Limiter: Once per Elite Guard cycle (8.0 s per-target cooldown); secondary effects do not consume or trigger.
- Resource: none.
- Boss or single-target rule: Against bosses, triggers at 25% Guard or below for +12 Guard damage (12.0 s cooldown); never guard-locks.
- Risk: Visual highlight must not cover enemy weapon telegraphs right when the player gets greedy to break Guard.

### O29 Son Direniş
- Mechanic: When only one enemy remains alive in the room and your Tempo is high, that enemy regenerates Balance more slowly.
- Numbers: Active with 1 living enemy and 70+ Tempo (T2+); 40% Balance regeneration reduction.
- Limiter: Deactivates immediately if Tempo drops below 70 or reinforcements spawn; does not stop Balance regen completely.
- Resource: Tempo (reads >= 70 threshold; spends 0 Tempo).
- Boss or single-target rule: Active against solo bosses (with no living adds) at 70+ Tempo, capped at 25% Balance regen reduction.
- Risk: Against a solo boss, this is active nearly all fight if the player holds T2, hence the stricter 25% boss cap.

### H11 Güven Veren Varlık
- Mechanic: Inactive until player companions/allies exist (solo stagger recovery already belongs to H03 Berrak Zihin). Planned spec: nearby allies recover from stagger faster.
- Numbers: Inactive (planned: 4.5 m aura radius; 30% faster ally stagger recovery, clamped at 35% minimum base recovery).
- Limiter: Inactive (planned: passive aura; non-stacking; does not affect player recovery).
- Resource: none.
- Boss or single-target rule: Inactive until companions exist; would apply identically during boss fights once allies ship.
- Risk: Including an ally-only perk in a solo build creates a dead slot; exclude from perk pools until companions are implemented.

### H12 Güvenli Adım
- Mechanic: Solo alternative (no trap rooms exist). Reduces damage taken from the first ground hazard, enemy energy zone, or environmental damage hit per room.
- Numbers: 40% damage reduction on that first hazard instance (stacks with other DR up to the 75% total DR cap).
- Limiter: Once per room; does not reduce direct melee or projectile attacks.
- Resource: none.
- Boss or single-target rule: Applies to the first boss ground-zone or arena hazard damage tick per encounter (40% DR).
- Risk: A tiny 3-damage ground DoT tick can consume the room's single protection charge before a major hazard lands.

### H13 Merhamet
- Mechanic: Solo alternative mandated by §11 (no companions exist). Parrying or blocking a genuine heavy or lethal attack while at critical HP or inside Sığınak heals you.
- Numbers: Triggers at 25% HP or below (or inside Sığınak) against 20+ raw damage or lethal hits; restores 8 HP.
- Limiter: Once per room; 1 defensive reward per enemy attack; self-damage and non-combat hazards excluded.
- Resource: none.
- Boss or single-target rule: Can trigger up to twice per boss fight on a 15.0 s internal cooldown.
- Risk: Stacking with P12 Son Savunma on the exact same Parry could burst-heal 20 HP unless one defensive reward per attack enforces picking the strongest heal.

### H19 Temiz Nefes
- Mechanic: Entering a new room automatically cleanses all cleanable negative status effects carried from the previous room and briefly blocks residual DoT ticks.
- Numbers: Cleanses all cleanable debuffs on room entry; 2.0 s immunity to residual DoT ticks.
- Limiter: Once per room transition; never removes permanent curses or self-inflicted pact seals.
- Resource: none.
- Boss or single-target rule: Triggers once upon entering a boss room, guaranteeing a clean start.
- Risk: Low combat uptime in rooms without persistent debuff enemies makes this a niche defensive pick.

### H20 Hakikatin Gözü
- Mechanic: Enemies actively buffing or tethering other enemies are clearly highlighted and take bonus Guard and Balance damage from your direct attacks.
- Numbers: 10.0 m detection radius; +15% Guard damage and +15% Balance damage on direct melee hits while the target maintains a buff.
- Limiter: Active only while the enemy is an active buff source; secondary AoEs do not gain the bonus.
- Resource: none.
- Boss or single-target rule: Highlights boss totems/buffing adds; against pure solo bosses, highlights active self-buff channels for +10% Balance damage during the channel.
- Risk: Provides zero combat benefit in rooms containing no buffer archetypes or boss self-buff channels.

### H21 Saf Kan
- Mechanic: Repeated applications of the same cleanable negative status effect within a short window suffer progressively reduced duration and potency.
- Numbers: 8.0 s rolling window per debuff type; 35% reduction on 2nd application; 50% reduction on 3rd and subsequent applications (hard cap 50%).
- Limiter: Tracked independently per debuff ID; does not reduce raw hit HP damage beyond the 75% total DR cap.
- Resource: none.
- Boss or single-target rule: Works identically against bosses that reapply poison, burn, or slow debuffs.
- Risk: Players may misread the debuff reduction as raw hit damage mitigation and over-commit into toxic attacks.

### H22 Sınav
- Mechanic: Successfully evading (Dash i-frames), Parrying, or winning a Clash against a genuine heavy enemy attack builds Willpower.
- Numbers: Requires enemy attack flagged Heavy or dealing 20+ raw damage; grants 25 Willpower per valid defense.
- Limiter: 1 defensive reward per enemy attack; same attack ID from the same enemy grants 0 Willpower if repeated within 3.0 s; taking HP damage grants 0.
- Resource: Willpower (0 to 100 meter; fills via heavy defenses, decays at 4/s after 5.0 s out of combat).
- Boss or single-target rule: Works fully against bosses; encourages reading heavy boss telegraphs cleanly instead of spacing them out.
- Risk: Misclassifying fast light attacks as heavy would flood Willpower; strict 20+ raw damage tagging is mandatory.

### H23 Kararlılık
- Mechanic: When hit by a heavy stagger or knockback attack while holding enough Willpower, automatically spends Willpower to prevent stagger without reducing HP damage.
- Numbers: Spends 35 Willpower; negates 100% of heavy stagger and knockback; player still takes 100% of incoming HP damage.
- Limiter: 3.0 s internal cooldown; 1 trigger per enemy attack; cannot trigger on self-inflicted effects.
- Resource: Willpower (0 to 100 meter; spends 35 automatically on qualifying hit).
- Boss or single-target rule: Negates boss knockback and heavy stagger normally; does not cancel scripted boss grabs.
- Risk: Spending 35 Willpower automatically on a sloppy hit can delay hitting 100 Willpower for H26 Ölümlünün Zaferi.

### H24 Sonuna Kadar
- Mechanic: At low HP, direct melee hits and successful defenses halt Willpower decay, and direct hits generate small amounts of Willpower.
- Numbers: Active at 35% HP or below (35 HP); halts Willpower decay for 4.0 s on hit or defense; +5 Willpower per direct melee hit.
- Limiter: 1.0 s internal cooldown on attack Willpower gain (max 15 Willpower per 4.0 s from hits); 1 defensive reward per enemy attack; secondary effects excluded.
- Resource: Willpower (0 to 100 meter; freezes decay and fills by +5 per direct hit ICD).
- Boss or single-target rule: Works identically against bosses, turning low-HP duels into aggressive comebacks.
- Risk: Players deliberately sitting at 34% HP could hover near full Willpower if the 1.0 s hit ICD is not enforced.

### H25 Boyun Eğmez
- Mechanic: Landing a direct counterattack shortly after evading or Parrying a heavy attack grants temporary immunity to that attack's crowd-control category.
- Numbers: 1.5 s counterattack window after heavy defense; 5.0 s immunity to that specific CC type (knockback, stun, root, or slow).
- Limiter: 10.0 s per-CC-type cooldown; grants zero HP damage immunity; secondary effects cannot trigger the counterattack.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; lets players punish repeat boss knockback combos safely for 5.0 s.
- Risk: Tracking which specific CC category is currently immune requires a crisp HUD icon or players will guess wrong.

### H26 Ölümlünün Zaferi
- Mechanic: At full Willpower, triggers Mortal Triumph on activation (or next heavy defense), heavily reducing CC duration and empowering counterattacks with high Balance damage.
- Numbers: Spends 100 Willpower; 6.0 s duration; 75% CC duration reduction (heavy knockback reduced to 0.15 s micro-flinch, never true super-armor or HP immunity); +30 Balance damage on post-defense counterattacks.
- Limiter: 14.0 s lockout after ending; Willpower gain disabled while active; 0% HP invulnerability.
- Resource: Willpower (0 to 100 meter; consumes all 100 on activation).
- Boss or single-target rule: Full +30 counterattack Balance damage applies to bosses; respects boss stagger immunity windows and grabs.
- Risk: If the 0.15 s micro-flinch is removed, Mortal Triumph becomes uninterruptible super-armor that encourages careless face-trading.

### H27 Ayağa Kalk
- Mechanic: Your first heavy knockdown or heavy stagger per room recovers faster and grants brief wake-up invulnerability.
- Numbers: 40% recovery duration reduction, strictly clamped at 35% minimum base recovery; 0.20 s wake-up i-frames (non-stacking with Dash i-frames).
- Limiter: Once per room; does not trigger on light flinches.
- Resource: none.
- Boss or single-target rule: Resets once per boss phase transition (max 2 triggers per boss fight).
- Risk: Pressing Dash during the 0.20 s wake-up window must overwrite rather than add i-frames, or players get an oversized 0.32 s invulnerable escape.

### H28 Son Umut
- Mechanic: Killing an Elite enemy while at critical HP restores a modest amount of health.
- Numbers: Triggers at 25% HP or below (25 HP); restores 15 HP on Elite kill.
- Limiter: Once per room; max 1 heal per room regardless of simultaneous Elite kills.
- Resource: none.
- Boss or single-target rule: Breaking a boss's Balance while at 25% HP or below restores 10 HP (once per boss encounter).
- Risk: Dead pick in rooms with no Elites, though the boss Balance-break fallback guarantees value in climactic fights.

### H29 Yıkılmayan
- Mechanic: Your first direct melee hit shortly after recovering from any enemy crowd-control effect deals heavy bonus Balance damage.
- Numbers: 2.5 s window after CC recovery; +25 bonus Balance damage on first direct melee hit.
- Limiter: 1 hit per CC recovery; 5.0 s internal cooldown; self-inflicted effects do not qualify; secondary hits cannot consume.
- Resource: none.
- Boss or single-target rule: Applies full +25 Balance damage to bosses; respects boss post-stagger immunity.
- Risk: Players may intentionally take minor slows to fish for +25 Balance hits if slows count equally with hard stuns—require hard CC or heavy slow.

### I06 Kan Adağı
- Mechanic: Manual input sacrifices a slice of current HP to forge a Blood Seal without generating any combat or progression rewards.
- Numbers: Costs 10% of current HP (minimum 6 HP; cannot reduce HP below 1); creates 1 Blood Seal lasting 15.0 s; max 3 active seals.
- Limiter: 2.0 s cooldown; hard cap 3 seals; explicitly yields 0 XP, 0 Tempo, 0 lifesteal, and triggers zero on-damage perks.
- Resource: Blood Seal (0 to 3 seals; fills via HP sacrifice, empties on spend, 15.0 s expiry, or room clear).
- Boss or single-target rule: Works identically in boss fights; players must budget HP carefully between Kanlı Kabul and sacrifices.
- Risk: Accidentally double-tapping the sacrifice button at low HP feels awful without the 2.0 s cooldown and 1 HP floor.

### I07 Kızıl Zırh
- Mechanic: Taking a genuine heavy enemy hit automatically consumes a Blood Seal to mitigate part of that hit's damage.
- Numbers: Triggers on incoming enemy attacks of 20+ raw damage; spends 1 Blood Seal; grants 35% damage reduction (capped at 75% total DR with Kanlı Kabul or other sources).
- Limiter: 1 seal spent per enemy attack; 3.0 s cooldown; self-sacrifice and ground DoT ticks do not trigger.
- Resource: Blood Seal (0 to 3 seals; spends 1 seal on trigger).
- Boss or single-target rule: Works identically against bosses; pairs with Kanlı Kabul (50% DR + 35% multiplicative = 67.5% DR, safely under 75% cap).
- Risk: Auto-spending seals on heavy hits can starve I08 Kan Borcu if players want seals exclusively for offense.

### I08 Kan Borcu
- Mechanic: Landing a direct melee hit while holding a Blood Seal consumes 1 seal to mark the enemy with Blood Debt; subsequent direct hits refund up to the sacrificed HP.
- Numbers: Consumes 1 seal; 8.0 s mark; debt ledger equals exact HP paid for that seal (cap 10 HP); each direct hit restores 3 HP until ledger empties.
- Limiter: 1 active Blood Debt per enemy; total healing strictly cannot exceed 100% of the sacrificed HP cost; secondary effects cannot heal.
- Resource: Blood Seal (0 to 3 seals; spends 1 seal to create a per-target HP ledger).
- Boss or single-target rule: Works cleanly on bosses; 4 direct hits fully repay a 10 HP ledger and trigger I09 without needing a kill.
- Risk: Losing a marked target to an obstacle or phase jump turns the HP sacrifice into a net loss, which is the intended risk.

### I09 Kurban Çemberi
- Mechanic: Completing a Blood Debt (repaying its full ledger or killing the marked target) spawns a brief Blood Circle where direct melee hits heal you.
- Numbers: 3.5 m radius; 5.0 s duration; direct hits landed while standing inside heal 4 HP per hit; shared pool capped at 16 HP total per circle.
- Limiter: Max 1 active circle at once; 6.0 s cooldown; strict 16 HP healing budget per circle; secondary AoEs do not trigger heals.
- Resource: Blood Circle Pool (16 HP capacity per circle; starts full on spawn, drains by 4 per direct hit until empty or 5.0 s expiry).
- Boss or single-target rule: Fully repaying the Blood Debt ledger via direct hits spawns the circle immediately at the boss's feet.
- Risk: Fast attack speeds can drain the 16 HP pool in under 2 seconds, leaving a visually active circle that no longer heals unless visuals dim when empty.

### I10 Kızıl Ahit
- Mechanic: Manual activation spends a Blood Seal to lock a target in a Crimson Pact, sealing max HP for boosted damage until you complete the pact objective.
- Numbers: 7.0 m target range; spends 1 seal; seals 25% max HP (25 HP, unhealable) for 12.0 s; +25% direct melee damage and +20% Balance damage vs target; success unseals HP and restores 20 HP; failure restores 0 HP.
- Limiter: Max 1 active Pact; once per normal room; 25.0 s cooldown on multi-phase bosses.
- Resource: Blood Seal (spends 1) and Sealed Max HP (25 HP locked until success, failure, or 12.0 s timeout).
- Boss or single-target rule: Normal/Elite objective is kill within 12.0 s; Boss objective is break boss Balance once or deal 150 direct damage within 12.0 s.
- Risk: Starting a Pact right before a boss invulnerability phase guarantees unfair failure if the 12.0 s timer does not pause during untargetable cutscenes.

### I11 Acının Hatırası
- Mechanic: After taking a genuine heavy enemy hit, your next direct melee hit gains boosted lifesteal.
- Numbers: Triggers on enemy hits of 20+ raw damage (10+ post-Kanlı Kabul); 3.0 s window; +40% lifesteal on next direct hit (capped at 10 HP healed).
- Limiter: 1 hit per heavy enemy attack; 4.0 s cooldown; self-sacrifice (I06) and environmental DoTs never trigger.
- Resource: none.
- Boss or single-target rule: Works identically against bosses; rewards aggressive retaliation right after Demon Kanlı Kabul.
- Risk: Capping at 10 HP prevents high-damage crits or Pact hits from turning a single retaliation strike into a full heal.

### I12 Son Damla
- Mechanic: Half of any overhealing beyond your max HP stores into a brief reservoir that empowers your next heal taken below max HP.
- Numbers: Stores 50% of overheal; hard cap 12 HP stored; 8.0 s expiry before draining to 0; adds up to +12 bonus HP to next sub-max heal.
- Limiter: Non-compounding (bonus HP drawn from reservoir cannot generate new overheal); 1 reservoir cap of 12 HP.
- Resource: Blood Reservoir (0 to 12 HP capacity; fills from overheal, empties on next heal below max HP or after 8.0 s).
- Boss or single-target rule: Works identically in boss fights, letting I09 or lifesteal spillover cushion the next Kanlı Kabul hit.
- Risk: Without the non-compounding flag, an overheal loop with I01 lifesteal could endlessly refresh the 8.0 s timer.

### I13 Kan Kokusu
- Mechanic: Critically injured enemies nearby are revealed through walls and grant bonus movement speed while you move toward them.
- Numbers: Enemies at 25% HP or below within 14.0 m; 4.0 s crimson silhouette reveal; +10% movement speed when moving within 60° toward a revealed target.
- Limiter: Non-stacking movement buff regardless of target count; refreshes duration while enemy stays at 25% HP or below.
- Resource: none.
- Boss or single-target rule: Reveals boss at 25% HP or below (or active phase) and grants +8% movement speed toward it.
- Risk: Movement speed toggling on and off as the player strafes past the 60° cone can feel jittery without a 0.2 s smoothing tail.

### I19 Artık Öz
- Mechanic: Slain Elite enemies drop a short-lived Residual Essence orb that heals you when picked up.
- Numbers: 1 orb per Elite kill; 6.0 s orb lifetime; 1.5 m pickup radius; restores 10 HP.
- Limiter: 1 orb per Elite; expires on room exit; secondary kills still drop the orb once.
- Resource: none.
- Boss or single-target rule: Boss phase transitions and Balance breaks drop 1 Residual Essence orb restoring 8 HP (max 2 orbs per boss fight).
- Risk: Orbs dropping inside lingering enemy hazard puddles can bait low-HP players into taking more than 10 damage to grab them.

### I20 Avın Hafızası
- Mechanic: After engaging or killing one enemy of an archetype in a room, the first attack of each subsequent enemy of that archetype telegraphs earlier and hits softer against your Guard/Balance.
- Numbers: +0.15 s earlier telegraph cue (attack timing unchanged); 15% Guard and Balance damage reduction on that first attack (within 75% DR cap).
- Limiter: Once per subsequent enemy of that archetype per room; no effect on the first individual of a type.
- Resource: none.
- Boss or single-target rule: After surviving a boss attack pattern twice, its third use displays the +0.15 s earlier telegraph cue (once per attack ID per phase).
- Risk: Tracking per-archetype familiarity silently can make the perk feel invisible unless a brief predator-mark icon flashes on the enemy.

### I21 Zehirli Lokma
- Mechanic: Allowing a cleanable negative status effect to expire naturally without cleansing grants a burst of Tempo.
- Numbers: +8 Tempo upon natural expiration of a cleanable debuff.
- Limiter: Once per debuff type per room; max 16 Tempo per room; counts toward the 24 encounter Defense Budget; self-inflicted effects excluded.
- Resource: Tempo (0 to 100 meter) and encounter Defense Budget (24 cap).
- Boss or single-target rule: Same per-debuff-type limit (max 16 Tempo per boss fight) prevents standing in poison pools to farm Tempo.
- Risk: Incentivizes players to avoid cleansing debuffs, which can conflict with Human Arındırıcı perks if ever cross-drafted.

### I27 Boynuzların Sezgisi
- Mechanic: Heavy enemy attacks starting outside your forward camera view trigger an earlier directional audio-visual warning.
- Numbers: Triggers on 20+ raw damage attacks initiated outside your 120° forward view or off-screen; +0.20 s earlier horn chime and screen-edge marker (attack timing unchanged).
- Limiter: 1.5 s cooldown per enemy; informational cue only with no stat bonus.
- Resource: none.
- Boss or single-target rule: Triggers cleanly when mobile bosses teleport or leap behind your view to wind up a heavy strike.
- Risk: Constant edge chimes in crowded ambush rooms can desensitize players if low-threat attacks accidentally qualify.

### I28 Kemik Yenilenmesi
- Mechanic: Suffering a heavy crowd-control effect grants temporary duration reduction against subsequent effects of the same category.
- Numbers: Triggers after knockdown, stun, root, or heavy stagger; 50% duration reduction against the same CC category for 6.0 s.
- Limiter: 10.0 s cooldown per CC category; grants 0% HP damage reduction; never grants full stun immunity.
- Resource: none.
- Boss or single-target rule: Applies full 50% CC duration reduction against boss heavy CC; does not shorten scripted boss grab animations.
- Risk: Overlapping with H21 Saf Kan or H25 Boyun Eğmez if cross-tree access exists must multiply rather than reach 100% CC immunity.

### I29 Gölgenin Hatırası
- Mechanic: Passing closely past an enemy with Gölge Atılması (Demon Dash) causes its next uncommitted tracking melee attack to lock its aim direction earlier.
- Numbers: 1.5 m pass radius; next uncommitted tracking swing locks aim direction 0.14 s earlier.
- Limiter: 1 attack per Dash; 4.0 s cooldown per enemy; never alters attacks already committed to windup or active frames.
- Resource: none.
- Boss or single-target rule: Boss aim-lock occurs 0.08 s earlier with a 6.0 s cooldown; never breaks committed multi-hit boss sequences.
- Risk: Early aim-lock must still leave normal enemy swing arcs legible so players do not think the enemy's hitbox glitched off-target.
