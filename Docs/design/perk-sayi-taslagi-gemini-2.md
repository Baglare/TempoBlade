# Perk sayı taslağı 2 (Gemini Neon, 29 Kasım 2026)

Kalan 12 uzmanlaşmanın 60 Büyük ve Ustalık perk'i için **ilk sayı taslağıdır** (Hayalet, Yarık, Düellocu, Ayna, Bestekâr, Rezonans, Taşkın, Tahakküm, Muhafız, Arındırıcı, Yutucu, Başkalaşım). Gemini Neon (`gemini-4-neon-high`) tasarım belgesinin 3. ve 11. bölümlerinden üretti; kodu görmedi. Onaylı karar değildir, oynanmadı. Fiilen uygulanan sayılar `PerkRegistry*.cs` içindedir. Metin İngilizcedir çünkü kod yazan ajanlara girdi olarak üretildi.

### D06 Sahte Suret
- Mechanic: Evading a real enemy attack via Dash spawns a decoy at the Dash origin; uncommitted enemy utility brain decisions within range can target the decoy instead of the player.
- Numbers: Max 1 decoy (3 with D10), lifetime 3.5 s, taunt radius 5.5 m, decoy HP 1 hit, +60 utility targeting weight.
- Limiter: Max 1 decoy per enemy attack ID (one defensive reward rule); 1.5 s internal spawn cooldown; never redirects committed attacks.
- Resource: Decoy Pool, capacity 1 (3 with D10); fills on real-attack Dash evade, empties on hit, swap, or expiry.
- Boss or single-target rule: Bosses only redirect uncommitted non-signature attacks at 35% utility weight and ignore decoys during phase transitions.
- Risk: High taunt weight can make melee packs clump passively on decoys and reduce active combat pressure.

### D07 Sessiz Geçiş
- Mechanic: When a D06 decoy expires, shatters, or is swapped, it emits a positional lure pulse that biases uncommitted nearby enemies to face and step toward the decoy's last position.
- Numbers: Lure radius 5.0 m, attention bias duration 1.2 s, re-acquisition delay 0.45 s if player stands outside a 90 degree frontal cone.
- Limiter: Max 1 distraction per enemy every 5.0 s; never interrupts or redirects committed attacks.
- Resource: None (triggered by D06 decoy removal).
- Boss or single-target rule: Bosses do not turn away; instead, their next uncommitted gap-closer loses 25% tracking turn rate for 0.6 s.
- Risk: Repeated turn-locks can feel like broken AI stalling if enemies pause instead of animating a clear search step.

### D08 Hayalet Takası
- Mechanic: Pressing Dash again within the swap window after spawning a decoy teleports the player back to the active decoy's position and consumes it without starting fresh Dash i-frames.
- Numbers: Swap window 1.2 s, max range 10.0 m, arrival recovery 0.14 s, 0.0 s new i-frames (preserves any remaining i-frames), adds 0.20 s to next Dash cooldown.
- Limiter: 1 swap per Dash cast; 2.0 s cooldown between swaps; arrival cannot trigger defensive Dash rewards.
- Resource: Consumes 1 active decoy from the D06 Decoy Pool.
- Boss or single-target rule: If the decoy sits inside a boss collider, snaps the player 1.5 m outside the boss perimeter toward the decoy's facing.
- Risk: Accidental double-tap Dash inputs can teleport the player back into lingering AoEs without fresh invulnerability.

### D09 Kırık Suret
- Mechanic: When an enemy attack strikes a D06 decoy, it shatters in a shockwave dealing Balance damage; light enemies play a brief visual flinch, while true mechanical stagger occurs only on Balance Break.
- Numbers: Shockwave radius 3.2 m, 22 Balance damage, 6 health damage (secondary effect), 0.25 s visual flinch on light enemies without cancelling committed attacks.
- Limiter: 1 shatter per decoy; each enemy can take D09 Balance damage once every 2.5 s; secondary hit yields 0 Tempo or Heart steps.
- Resource: Consumes the struck D06 decoy.
- Boss or single-target rule: Bosses ignore the visual flinch and take 12 Balance damage, obeying an 8.0 s post-break Balance immunity window.
- Risk: Players may misread the visual flinch as an attack interrupt and trade hits with a committed enemy swing.

### D10 Hayaletlerin Dansı
- Mechanic: Raises active decoy capacity to 3; contextual swap (D08) teleports to the newest decoy in range, and consuming a decoy while 3 exist triggers a Balance echo at the remaining decoys.
- Numbers: Decoy cap 3, lifetime 4.5 s, max 2 swap charges per 6.0 s, echo radius 2.5 m, 12 Balance damage, 0 health damage.
- Limiter: Hard cap of 2 swaps per 6.0 s rolling window; 1.0 s minimum between swaps; echoes are secondary effects yielding 0 Tempo or Heart steps.
- Resource: Decoy Pool (capacity 3, FIFO overwrite) and Swap Charge Pool (capacity 2, regenerates 1 charge every 3.0 s).
- Boss or single-target rule: Multiple decoys never exceed 35% combined boss taunt weight; echoes hit the boss at most once per swap for 10 Balance damage.
- Risk: Three persistent silhouettes plus echo rings can clutter tight arenas and obscure fast enemy telegraphs.

### D22 Mekânsal İz
- Mechanic: Every completed Dash leaves a straight spatial rift trail segment between Dash origin and destination, serving as persistent geometry for Yarık perks.
- Numbers: Segment width 1.1 m, length equal to Dash travel (4.5 m base), duration 4.5 s, max 4 active segments (oldest removed on 5th).
- Limiter: 1 segment per Dash; Dash cooldown never below 30% base (0.135 s); trail itself deals 0 damage and grants 0 Tempo.
- Resource: Rift Segment Pool, capacity 4; fills 1 per Dash, empties on 4.5 s expiry or consumption by D25/D26.
- Boss or single-target rule: Segments spawn identically around bosses as pure geometric anchors with no passive push or lock.
- Risk: Four glowing ground trails can visually mask enemy hazard telegraphs unless drawn with low-profile edge shaders.

### D23 Ağır Boşluk
- Mechanic: Enemies moving across a D22 rift segment suffer a movement speed slow while inside and briefly after exiting; active attack windups and swing speeds remain unaffected.
- Numbers: 35% movement speed slow on light/medium enemies, 20% on elites (Warden, Berserker, Colossus), linger duration 0.9 s after exit, non-stacking across overlapping trails.
- Limiter: 1.5 s per-enemy re-application cooldown after linger ends; affects walk velocity only, never attack animations.
- Resource: None (reads active D22 Rift Segments).
- Boss or single-target rule: Boss movement slow is capped at 12% for 0.6 s with a 4.0 s internal cooldown and never affects boss lunges or dashes.
- Risk: Slowing walk speed feels underwhelming against lunge-heavy enemies like Dasher or Assassin if players expect attack slowdowns.

### D24 Çekim Noktası
- Mechanic: When a new D22 rift segment crosses an existing segment, a gravity node spawns at the intersection and gently draws light and medium enemies toward its center.
- Numbers: Node radius 3.0 m, duration 2.2 s, pull speed 2.8 m/s on light/medium foes, 0.8 m/s on heavy foes (Warden, Berserker), max 2 active nodes.
- Limiter: Minimum 1.2 m spacing between nodes; max 1 node per Dash; each enemy pulled at most 2.0 m total per node.
- Resource: Pull Node Pool, capacity 2; fills on segment intersection, empties on 2.2 s expiry or D25 consumption.
- Boss or single-target rule: Bosses and Colossus are immune to pull displacement and instead take 10 Balance damage on node creation (once per 3.0 s).
- Risk: Deliberately crossing trails mid-fight can burn Dash cooldowns defensively and leave the player exposed without i-frames.

### D25 Kırılma
- Mechanic: Landing a heavy attack (or combo finisher) intersecting a D24 pull node or D22 segment consumes it to detonate a Balance shockwave.
- Numbers: Detonation radius 3.6 m, 34 Balance damage and 14 secondary health damage when consuming 1 node (18 Balance damage and 8 health damage if consuming a lone segment).
- Limiter: 1 detonation per heavy attack; 2.5 s per-enemy cooldown for D25 Balance damage; secondary hit yields 0 Tempo, Heart steps, or lifesteal.
- Resource: Consumes 1 D24 Pull Node and its parent segments (or 1 D22 segment).
- Boss or single-target rule: Deals 24 Balance damage and 14 health damage to a boss, staggering only if the boss's Balance meter actually breaks.
- Risk: Accidentally detonating a trail with a finisher ruins triangles being set up for D26.

### D26 Uzayın Çöküşü
- Mechanic: When 3 active D22 segments form a closed triangle (within 0.8 m vertex snap tolerance), the enclosed region collapses after a brief delay, pulling enemies inward and crushing Balance.
- Numbers: Collapse delay 0.35 s, max circumradius 6.0 m, pulls light/medium foes 3.5 m and heavy foes 1.0 m toward center, deals 45 Balance damage and 22 secondary health damage.
- Limiter: 7.0 s internal cooldown after collapse; secondary damage grants 0 Tempo and cannot trigger D25.
- Resource: Consumes all 3 forming D22 Rift Segments.
- Boss or single-target rule: Bosses and Colossus are never dragged; if inside the triangle they take 38 Balance damage and suffer 40% slower Balance recovery for 3.5 s.
- Risk: Drawing three intersecting Dashes under pressure can feel fiddly if the 0.8 m vertex snap forgiveness is not visually previewed.

### P06 Çözülen Gard
- Mechanic: Landing a Human Perfect Parry, Demon timed Kanlı Kabul (0.08 s inner window), or Clash win opens a directional weak arc on the attacker's exposed flank.
- Numbers: Exposed arc 110 degrees opposite the parried swing, duration 2.2 s, first direct hit inside the arc deals +25% health damage (19 vs 15 base) and +18 Balance damage.
- Limiter: 1 opening per enemy attack ID (one defensive reward rule); opening ends immediately when hit; non-stacking per enemy.
- Resource: None (per-enemy directional debuff state).
- Boss or single-target rule: Works on bosses with a 1.8 s duration and +14 Balance damage bonus without interrupting boss follow-up strings.
- Risk: Fast enemy rotation tracking can spin the 110 degree arc away before the player can step into it.

### P07 İkinci Niyet
- Mechanic: Leaving a P06 opening unconsumed for 1.0 s while staying within 4.5 m converts it into a Read state that previews the enemy's next uncommitted attack earlier.
- Numbers: Hold threshold 1.0 s, Read duration 4.0 s, adds 0.14 s early audio-visual cue before windup commit (unchanged swing speed) and +0.02 s Perfect Parry or timed Kanlı Kabul window on that attack.
- Limiter: Max 1 Read state per enemy every 5.0 s; consumes on that enemy's next attack; never alters committed attacks.
- Resource: Consumes the active P06 directional opening.
- Boss or single-target rule: Grants a 0.10 s early cue and +0.015 s Perfect window on bosses, limited to once every 6.0 s.
- Risk: Delaying a guaranteed punish to fish for a Read can feel counterintuitive unless the follow-up parry cue is unmistakably clear.

### P08 Kılıç Bağı
- Mechanic: Striking an enemy through their P06 directional opening reads that attack name from the threat ledger and sets its utility brain selection weight to 0 briefly so it cannot immediately repeat.
- Numbers: Move lockout duration 5.0 s on that attack name, followed by 3.0 s immunity against re-locking the same attack.
- Limiter: Max 1 locked attack name per enemy at a time (new lock clears previous); never cancels an already committed attack.
- Resource: None (temporary filter entry on the enemy's utility brain).
- Boss or single-target rule: Lockout lasts 4.0 s on bosses and is automatically bypassed if the boss has only 1 legal move for its current range or phase.
- Risk: Locking 1 move on two-move enemies like Melee can make their remaining attack overly predictable if immunity is too short.

### P09 Hüküm
- Mechanic: Countering 3 distinct enemy attack names (tracked via threat ledger) with Perfect Parry, timed Kanlı Kabul, or Clash win primes Verdict; the next direct hit inflicts Exposed Weakness.
- Numbers: 3 distinct attack names required, Weakness lasts 4.5 s, enemy takes +25% direct health damage and +35% Guard damage; resets counter to 0 on trigger.
- Limiter: Max 1 stack per enemy attack ID; 8.0 s per-enemy cooldown between Verdict applications; secondary hits cannot trigger Verdict.
- Resource: Verdict Ledger, capacity 3 distinct attack names; fills on valid defensive counters, clears on trigger or room exit.
- Boss or single-target rule: Against a boss, 3 distinct boss attack names trigger 45 instant Balance damage plus 3.5 s of +20% direct damage taken.
- Risk: Rooms with homogeneous enemies having only two moves make P09 sluggish unless distinct attack names carry across enemy types in the room.

### P10 Kusursuz Düello
- Mechanic: Each manual Perfect Parry, timed Kanlı Kabul, or Clash win against a specific threat-ledger attack name grants 1 Mastery stack against that attack for the encounter, widening timing and empowering counters.
- Numbers: Per stack (max 2): +0.015 s Perfect Parry or timed Kanlı Kabul window (total Perfect window hard-capped at 0.11 s), +15% counter damage, +10 Balance damage, -10% Parry recovery (35% floor).
- Limiter: Max 1 stack gained per attack name every 4.0 s; capped at 2 stacks; strictly manual input (never auto-parries); resets on room clear.
- Resource: Encounter Repertoire Memory, capacity 2 stacks per attack name; fills on manual wins, clears on room exit.
- Boss or single-target rule: Stacks persist across boss phases for shared attack names, with timing expansion capped at +0.025 s total against bosses.
- Risk: Combining P10 with P01 can over-widen Perfect Parry unless the global 0.11 s hard cap is strictly enforced.

### P14 Donmuş Mermi
- Mechanic: Perfect Parrying (or Demon timed Kanlı Kabul) a projectile stores it orbiting the player instead of reflecting immediately; doing so against a melee attack conjures an orbiting mirror shard.
- Numbers: Base capacity 2 projectiles (5 with P18), orbit radius 1.4 m, orbit duration 10.0 s, conjured shard deals 12 health and 10 Balance damage; stored enemy projectiles keep 100% damage capped at 28.
- Limiter: 1 stored projectile per enemy attack ID (one defensive reward rule); melee shard conjuring has a 2.5 s internal cooldown.
- Resource: Mirror Orbit Pool, capacity 2 (5 with P18); fills on valid Perfect Parry or timed Kanlı Kabul, empties on firing, intercepting, or 10.0 s expiry.
- Boss or single-target rule: Captures parryable boss projectiles capped at 28 damage; melee boss counters conjure shards on the same 2.5 s cooldown.
- Risk: Bright orbiting sprites around the player hitbox can obscure incoming melee swings in crowded fights.

### P15 İrade
- Mechanic: Performing a sword attack launches the oldest orbiting P14 projectile along the player's live aim vector at the slash's active-frame release point, matching dynamic attack orientation.
- Numbers: Projectile speed 22.0 m/s, max range 14.0 m, +20% projectile damage bonus, 0 degree homing, adds 0.0 s to attack windup or recovery.
- Limiter: Fires max 1 stored projectile per sword swing; launched projectiles are secondary effects yielding 0 Tempo, Heart steps, or lifesteal.
- Resource: Consumes 1 projectile from the P14 Mirror Orbit Pool.
- Boss or single-target rule: Deals full aimed damage and 12 Balance damage to bosses without interrupting committed boss attacks unless causing Balance Break.
- Risk: Automatic release on every swing can accidentally dump projectiles meant to be saved for P16 fusion or P18 salvo.

### P16 Prizma
- Mechanic: When the P14 Mirror Orbit Pool holds projectiles from 2 distinct enemy source types (Deadeye, Caster, Trapper, Boss, or Melee Shard), the next P15 attack fuses the two oldest into one Prism bolt.
- Numbers: Deals 100% primary plus 60% secondary damage (capped at 40) and 24 Balance damage; Caster+Deadeye adds 2.2 m splash (10 damage), Melee Shard+any adds +12 Guard damage, Trapper+any applies 25% slow for 1.8 s.
- Limiter: Consumes 2 stored projectiles; 2.0 s internal fusion cooldown; secondary effect grants 0 primary rewards.
- Resource: Consumes 2 distinct-source projectiles from the P14 Mirror Orbit Pool.
- Boss or single-target rule: Fusing a boss projectile with a melee shard counts as 2 distinct sources; against pure-melee bosses, 2 shards fuse for +14 Guard damage.
- Risk: Multiple source-pair recipes are hard to parse mid-fight unless orbiting icons clearly preview the next fusion effect.

### P17 Ters Yörünge
- Mechanic: When an incoming parryable projectile would strike the player outside Dash or Parry i-frames while a P14 projectile orbits, 1 orbiting projectile automatically intercepts and destroys both projectiles.
- Numbers: Intercept radius 0.9 m around player center, negates 100% of intercepted projectile damage and stagger, emits a 1.8 m visual spark dealing 0 damage.
- Limiter: 1.5 s internal cooldown between automatic intercepts; consumes 1 stored projectile; grants 0 Tempo, 0 Defense Budget progress, and 0 Heart steps.
- Resource: Consumes 1 projectile from the P14 Mirror Orbit Pool.
- Boss or single-target rule: Intercepts standard boss projectiles; cannot block non-parryable beams or arena waves flagged in the threat ledger.
- Risk: Automatic interception can unexpectedly drain the 5th orbiting projectile right before a player triggers P18 salvo.

### P18 Ayna Tacı
- Mechanic: Raises P14 Mirror Orbit Pool capacity to 5; while holding 5 projectiles, the next Perfect Parry (or Demon timed Kanlı Kabul) unleashes all 5 in a focused salvo toward the attacker.
- Numbers: Capacity 5, cone angle 28 degrees, 5 bolts staggered over 0.20 s, each deals 100% stored damage (capped at 22 per bolt, 110 max) and 8 Balance damage (40 max).
- Limiter: Entire salvo counts as one secondary burst yielding 0 Tempo, 0 Pulse Ring steps, and 0 cooldown refunds; 6.0 s internal cooldown between salvos.
- Resource: Mirror Orbit Pool expanded to capacity 5; salvo empties all 5 slots.
- Boss or single-target rule: Bolts 2 through 5 hitting the same boss in one salvo deal 70% damage (84 max) and 50% Balance damage (24 max) to prevent burst skips.
- Risk: Avoiding attacks to hoard 5 orbiting projectiles can encourage passive turtling while waiting for the salvo trigger.

### C06 Bağlı Nota
- Mechanic: Completing any Note Pattern (V/A/S/C/Rest) that triggers an Accent preserves its final note as the first note of the next pattern buffer.
- Numbers: Carried note persists for 2.2 s (standard note memory), pre-fills 1 note slot, adds 0 bonus damage.
- Limiter: Max 1 carried note per completed Accent; a carried note cannot complete a 1-note pattern or double-trigger the finished Accent.
- Resource: Standard Pattern Note Buffer; pre-loads 1 slot on Accent completion, clears on mismatch or 2.2 s expiry.
- Boss or single-target rule: Identical behavior against single bosses, letting players chain dense duel patterns smoothly.
- Risk: Automatically carrying a defensive final note (S or A) can break an intended V-opening combo if the player forgets the carry-over.

### C07 Çift Yorum
- Mechanic: Without a Hub editor, picking this perk (and optionally switching between rooms) lets the player choose 1 of 3 curated 4-note alternate transcriptions for an existing Accent, preserving equal or higher input complexity.
- Numbers: 3 preset alternate transcriptions offered, minimum 4 notes (never shorter than base pattern), executing the alternate Accent deals 100% base damage and +10% Balance damage.
- Limiter: Only 1 alternate active per Accent family; switchable only between rooms; presets never mirror Normal or Signature combos for free activation.
- Resource: None (updates the active pattern recognizer table).
- Boss or single-target rule: Identical behavior; lets players swap Parry-heavy Accents to Dash or Clash sequences against low-parry bosses.
- Risk: Switching transcriptions mid-run can fight muscle memory unless the HUD explicitly displays the active alternate note strip.

### C08 Doğaçlama
- Mechanic: Once per pattern, 1 legally executed off-pattern note (must be a real hit, evade, parry, or clash, never a whiff) is ignored rather than breaking the buffer, finishing as a weakened Improvised Accent.
- Numbers: Max 1 forgiven note per pattern, Improvised Accent deals 70% base damage, 70% base Balance damage, and grants 65% base Tempo.
- Limiter: 4.0 s internal cooldown after forgiving a note; cannot forgive 2 notes in one pattern; never validates illegal transitions or whiffs.
- Resource: Improvisation Grace, capacity 1; recharges after 4.0 s, consumed on a single off-pattern legal note.
- Boss or single-target rule: Identical against bosses, allowing an emergency Dash (A) inside a boss combo without losing the pattern.
- Risk: Forgiving errors too cheaply can let players coast on 70% Accents instead of learning clean timing.

### C09 Motif
- Mechanic: Completing 3 distinct Accent types within an encounter activates Motif, shortening the post-attack recovery of the next completed Accent within legal transition windows.
- Numbers: 3 distinct Accents required, reduces the 4th Accent's recovery by 28% (strictly floored at 35% of base recovery), buff lasts 8.0 s until consumed.
- Limiter: Counts only distinct Accent IDs; C08 Improvised Accents do not count; resets to 0 on consumption with a 3.0 s rebuild lockout.
- Resource: Motif Counter, capacity 3 distinct Accents; fills +1 per unique Accent, empties on 4th Accent or 8.0 s timeout.
- Boss or single-target rule: Identical against bosses, rewarding varied attack, dash, and parry Accents across phases.
- Risk: Forcing an awkward third Accent solely to proc Motif can bait players into unsafe openings.

### C10 Büyük Beste
- Mechanic: Without a Hub editor, the player selects 1 of 3 curated 3-pattern Suites on pickup (switchable between rooms); completing all 3 Accents in order triggers a Grand Finale on the 3rd Accent.
- Numbers: 3 preset Suites (Skirmish, Duel, Assault), 10.0 s window between consecutive patterns, Finale adds +35 direct damage, +40 Balance damage, +12 Tempo, and a 4.0 m shockwave (16 secondary damage).
- Limiter: 14.0 s internal cooldown after Finale; any wrong order or broken pattern resets progress to 0; shockwave is secondary (0 Heart/Tempo loops).
- Resource: Suite Progress Tracker, capacity 3 steps; advances +1 per ordered Suite Accent, resets on Finale, timeout, or order break.
- Boss or single-target rule: Full Finale direct and Balance bonuses hit bosses; the 4.0 m shockwave cannot hit the primary boss a second time.
- Risk: Rigid 3-pattern ordering can feel punishing during chaotic boss phases unless C08 or a generous 10.0 s chain window bridges interruptions.

### C14 Saklı Vuruş
- Mechanic: Stepping onto a Rest (empty) slot on the Pulse Ring stores 1 Latent Charge that empowers the next active Token slot triggered on the ring.
- Numbers: +1 Latent Charge per Rest step (max 2 stacks); on the next Token trigger, each stack boosts that token's numeric output by +18% (+36% at 2 stacks).
- Limiter: Hard cap of 2 Latent Charges; extra Rest steps at cap grant nothing; boosted defensive Tempo tokens still obey the encounter Defense Budget (24).
- Resource: Latent Charge Pool, capacity 2; fills +1 on valid Rest step, empties fully on the next active Token trigger.
- Boss or single-target rule: Identical behavior in boss fights, rewarding steady ring rotation across Rest slots.
- Risk: Boosting healing tokens by +36% can over-sustain defensive builds if paired with high-frequency Human Heart triggers.

### C15 Ters Nabız
- Mechanic: Executing a Human Perfect Parry or Demon timed Kanlı Kabul / Clash win reverses the Pulse Ring's stepping direction so subsequent steps revisit preceding slots.
- Numbers: Immediately toggles clockwise/counter-clockwise rotation before the next step and grants +10% effectiveness to the first revisited Token.
- Limiter: Max 1 reversal per enemy attack ID (one defensive reward rule) and at most 1 reversal every 2.5 s; prevents oscillating back and forth on one high-value token.
- Resource: None (binary ring direction state).
- Boss or single-target rule: Multi-hit boss flurries cannot trigger multiple reversals within the 2.5 s cooldown.
- Risk: Unintentional direction flips on routine Perfect Parries can disorient players unless the ring arrow animates prominently.

### C16 Armoni
- Mechanic: Activating two compatible active Tokens sequentially on the Pulse Ring triggers a combined Harmony bonus on the second Token.
- Numbers: Attack+Attack adds a 2.4 m cleave for 14 Balance damage; Defense+Attack adds +12 direct sword damage on next hit; Defense+Defense grants 15% DR for 2.0 s (75% cap); Heal+any grants +6 Tempo (Defense Budget applies if defensive).
- Limiter: Max 1 Harmony per 2 active Token triggers (the second Token cannot start the next pair); 2.0 s internal cooldown; cleave is secondary (0 Heart steps).
- Resource: Last-Token Memory, capacity 1; stores prior active Token category, clears on Harmony trigger or after 6.0 s idle.
- Boss or single-target rule: All Harmony effects apply cleanly to a single boss without exceeding DR or stagger caps.
- Risk: Four pair rules are easy to forget mid-combat unless adjacent compatible ring slots show a linking chord visual.

### C17 Senkop
- Mechanic: Completing a Dash-finishing or Parry-finishing Accent primes Syncopation, causing the Pulse Ring to skip over the very next Rest slot and land directly on the following Token slot.
- Numbers: Skips exactly 1 Rest slot, prime lasts 5.0 s until used, skipped Rest slot grants 0 C14 Latent Charges.
- Limiter: Max 1 Rest skip per qualifying Accent and at most 1 skip per full Pulse Ring revolution; never skips Token slots.
- Resource: Syncopation Prime, capacity 1; fills on qualifying Accent, empties on skipping a Rest slot or after 5.0 s.
- Boss or single-target rule: Identical behavior against bosses, accelerating Token cadence during aggressive duel exchanges.
- Risk: Skipping Rest slots cancels C14 charge buildup, creating unintended anti-synergy if players draft both perks together.

### C18 Kalbin Senfonisi
- Mechanic: Completing one full 360 degree Pulse Ring revolution unleashes a Symphony burst determined by the majority category of genuinely activated Token slots during that lap.
- Numbers: Requires at least 4 distinct activated Tokens; Offense: 4.0 m shockwave for 24 health and 30 Balance damage; Defense: 25% DR for 3.0 s (75% cap) plus 25 Balance radial pulse; Sustain: heal 12 HP; Tie: +14 Tempo and -25% next recovery (35% floor).
- Limiter: 1 Symphony per full revolution with 8.0 s minimum cooldown; C15 oscillation cannot recount already-activated slots; shockwave is secondary (0 Tempo/Heart steps).
- Resource: Lap Composition Tracker; records unique activated Token slots per revolution, resets on Symphony release.
- Boss or single-target rule: Full Symphony effects apply in boss fights; Offense shockwave deals 24 health and 24 Balance damage without forcing automatic stagger.
- Risk: Frequent C15 direction reversals can stall a full 360 degree lap and starve players of C18 triggers.

### O06 Kırılan Sınır
- Mechanic: While at 100 Tempo, any valid offensive or budgeted defensive Tempo gain converts into the Overflow meter instead of capping out.
- Numbers: 100% excess conversion, Overflow capacity 50, decays at 5 per second after 2.5 s without Tempo gain, resets to 0 immediately if base Tempo falls below 90 (below T3).
- Limiter: Obeys encounter Defense Budget (24) and one-reward-per-attack rules; secondary effects generate 0 Overflow.
- Resource: Overflow Meter, capacity 50; fills from valid Tempo above 100, empties on decay, O09 Vent, O10 T4 burn, or leaving T3.
- Boss or single-target rule: Identical behavior; continuous boss duel pressure cleanly converts excess T3 Tempo into Overflow.
- Risk: Instant Overflow wipe upon slipping from 100 to 89 Tempo feels abrupt if brief boss disengagement causes decay.

### O07 Aşırı Isınma
- Mechanic: Holding O06 Overflow scales up direct sword and Guard damage while proportionally increasing all health damage the player takes.
- Numbers: Per 10 Overflow (up to 50): +6% direct sword damage (+30% max), +8% Guard damage (+40% max), and +7% incoming health damage taken (+35% max, applied after DR).
- Limiter: Active only while Overflow is at least 10; amplifies primary sword/Accent hits only, never secondary AoE procs.
- Resource: Reads current O06 Overflow Meter (0 to 50); does not spend it.
- Boss or single-target rule: Full scaling applies against bosses, turning max-Overflow phases into high-risk glass-cannon duels.
- Risk: Taking +35% damage on 100 base HP can cause sudden two-shot deaths if players forget to vent via O09.

### O08 Çatlayan Beden
- Mechanic: At high O06 Overflow, incoming healing is sharply reduced while direct sword attacks inflict amplified Balance damage.
- Numbers: Activates at 25 Overflow: reduces all healing (lifesteal, tokens, pickups) by 50% and boosts direct Balance damage by +35% (+50% at 45 Overflow).
- Limiter: Applies only to direct melee/Accent hits; secondary procs gain 0 bonus; never bypasses boss Balance Break immunity.
- Resource: Reads O06 Overflow Meter (thresholds at 25 and 45); does not spend it.
- Boss or single-target rule: Full Balance damage bonus accelerates boss breaks, obeying the 8.0 s post-break boss Balance immunity.
- Risk: Demon lifesteal builds taking O08 can accidentally cripple their sustain right when O07 amplifies incoming hits.

### O09 Kontrollü Tahliye
- Mechanic: Pressing the Vent input while holding at least 15 Overflow expends all Overflow to clear O07/O08 penalties, emit a protective Balance pulse, and grant brief damage reduction.
- Numbers: Requires 15 minimum Overflow, resets Overflow to 0, keeps base Tempo at 95 (stays in T3), grants 25% DR for 2.5 s (75% cap), deals 15 Balance damage in 2.8 m radius.
- Limiter: 6.0 s internal cooldown; Vent pulse deals 0 health damage and yields 0 Tempo or Heart steps; unusable during hitstun.
- Resource: Empties the O06 Overflow Meter (minimum 15).
- Boss or single-target rule: Deals 15 Balance damage to a nearby boss without cancelling committed boss attacks, acting as a safe defensive reset.
- Risk: Requiring a manual Vent input adds binding pressure and risks accidental activation during fast Dash-Parry exchanges.

### O10 Dördüncü Eşik
- Mechanic: Reaching 50 Overflow triggers (on activation or next direct hit) temporary Tier 4 (T4), granting peak offensive power and faster transitions while draining rapidly and punishing hits harshly.
- Numbers: Duration 7.0 s (drains 50 Overflow at 7.14/s), +40% direct damage, +45% Balance damage, -20% recovery (35% floor), -15% windup (60% floor); taking any unmitigated hit ends T4, drops Tempo to 50 (T1), and adds +25% bonus hit damage.
- Limiter: 25.0 s lockout after T4 ends before re-entry; cannot be extended by kills, Defense Budget, or I26; max 1 T4 per normal encounter.
- Resource: Consumes full 50 O06 Overflow Meter over 7.0 s.
- Boss or single-target rule: Full T4 bonuses apply to bosses; T4 VFX stay restrained so boss attack animations remain fully readable.
- Risk: Losing T4 and dropping to 50 Tempo from a stray chip hit feels punishing if minor hazards count as unmitigated hits.

### O22 Baskı Alanı
- Mechanic: Maintaining T1 or higher Tempo projects a Pressure Aura around the player whose radius grows with Tempo tier, tagging enemies inside as Pressured for Tahakküm perks.
- Numbers: Radius 3.5 m at T1 (40 Tempo), 5.0 m at T2 (70 Tempo), 6.5 m at T3 (90 Tempo); 0 m at T0; 0.5 s grace linger on tier drop.
- Limiter: Pure spatial state; deals 0 damage and produces 0 Tempo on its own; never stacks multiple auras.
- Resource: Reads base Tempo meter (tiers T1/T2/T3); does not spend Tempo.
- Boss or single-target rule: Tags bosses identically whenever the boss stands inside the active radius, enabling O23/O25/O26 interactions.
- Risk: A 6.5 m floor ring can visually clutter enemy telegraph indicators if drawn with heavy opacity.

### O23 Ağır İrade
- Mechanic: Pressured enemies inside the O22 aura regenerate Balance more slowly and wait longer before Balance recovery starts.
- Numbers: Balance regeneration reduced by 40% at T1, 55% at T2, and 70% at T3; adds +1.0 s delay before Balance recovery begins.
- Limiter: Active only while the enemy remains inside O22; never drains Balance passively without player hits.
- Resource: None (modifies Balance regeneration on O22-tagged enemies).
- Boss or single-target rule: Halved against bosses (20% at T1, 28% at T2, 35% at T3) with +0.5 s recovery delay to prevent perma-stagger loops.
- Risk: Strong Balance retention at T3 can make trash mobs stagger too effortlessly if paired with Balance-heavy weapons.

### O24 Tereddüt
- Mechanic: Light enemies (Melee, Dasher, Assassin, Deadeye, Kamikaze, Trapper) inside O22 at T2 or T3 suffer a delay before their uncommitted utility brain chooses an attack.
- Numbers: Decision delay 0.55 s at T2 and 0.80 s at T3; never cancels, slows, or alters an already committed attack.
- Limiter: 7.0 s per-enemy immunity cooldown after each Hesitation trigger; elites (Warden, Berserker, Colossus, Duelist) and bosses are immune.
- Resource: None (hooks into uncommitted utility brain decision timers inside O22).
- Boss or single-target rule: Bosses and elites never hesitate; at T3 their next uncommitted non-signature attack refills 15% less Guard during recovery (once per 8.0 s).
- Risk: Delayed enemies standing motionless can look bugged unless accompanied by a readable recoil or guard-check animation.

### O25 Yayılan Otorite
- Mechanic: Triggering a primary Guard Break on an enemy inside O22 emits a radial wave that damages nearby enemies' Guard and Balance meters.
- Numbers: Wave radius 4.5 m, deals 28 Guard damage and 22 Balance damage to nearby foes; ignores targets already Guard-broken.
- Limiter: Secondary wave breaks are flagged non-propagating and cannot trigger another O25 wave; 3.5 s internal cooldown.
- Resource: None (triggered by primary player Guard Breaks inside O22).
- Boss or single-target rule: Against a solo boss with no nearby adds, the wave focuses inward on the boss for +15 Balance damage and 1.5 s slowed Guard regen.
- Risk: High radial Guard damage in dense rooms can still cause simultaneous multi-staggers even without recursive chaining.

### O26 Hükümranlık
- Mechanic: Holding T3 continuously for 3.0 s activates Sovereignty, expanding O22 radius, curbing enemy Guard regeneration, and reducing the enemy AI coordinator's simultaneous attacker cap by 1.
- Numbers: Aura expands to 8.0 m, enemy Guard regeneration reduced by 60% (30% on elites), simultaneous coordinated attackers reduced by 1 (minimum 1 active attacker), ends immediately below 90 Tempo.
- Limiter: Requires 3.0 s continuous T3 ramp each time T3 is entered; never reduces active attackers below 1; never modifies committed attacks.
- Resource: Reads sustained T3 Tempo state (3.0 s ramp timer resets immediately below 90 Tempo).
- Boss or single-target rule: Boss core attack repertoire remains 100% intact; boss Guard regeneration drops by 20% and boss takes +12% Balance damage from direct hits.
- Risk: Fewer simultaneous attackers in mob rooms can starve defensive builds of incoming attacks needed to sustain Tempo.

### H06 Sığınak
- Mechanic: Successfully Parrying or winning a Clash against a real enemy attack anchors a temporary Sanctuary zone at the player's location, reducing incoming damage while inside (solo-adapted, no companions exist).
- Numbers: Radius 3.4 m, duration 5.5 s, grants 25% damage reduction inside (total stacked DR strictly capped at 75%), max 1 active Sanctuary (new spawn replaces old).
- Limiter: 1 Sanctuary spawn per enemy attack ID (one defensive reward rule); 4.0 s internal spawn cooldown; standing inside yields 0 passive Tempo.
- Resource: Sanctuary Slot, capacity 1; fills on valid Parry or Clash win, empties on 5.5 s expiry, replacement, or H10 sacrifice.
- Boss or single-target rule: Functions identically in boss rooms, forcing tactical choices between holding Sanctuary or dashing out of boss AoEs.
- Risk: A static ground circle can incentivize passive turtling unless enemy area attacks push the player to relocate.

### H07 Fedakârlık
- Mechanic: Solo adaptation (no companions exist): while standing inside an active H06 Sanctuary, the first heavy enemy attack (threat-ledger heavy tag) that hits the player is further mitigated and primes a retaliatory Guard-break hit.
- Numbers: Adds +20% bonus DR on that single heavy hit (45% combined with H06, 75% global cap) and grants +22 Guard damage on the player's next direct sword hit within 3.0 s.
- Limiter: Max 1 trigger per H06 Sanctuary instance; never triggers on traps or self-damage; bonus Guard hit yields 0 extra Tempo.
- Resource: Sanctuary Aegis Charge, capacity 1 per Sanctuary; created with H06, spent on first heavy hit taken inside.
- Boss or single-target rule: Applies fully to boss heavy attacks within the 75% DR cap; cannot reduce unblockable instant-kill mechanics.
- Risk: Players might intentionally facetank a heavy hit for the +22 Guard counter unless taking HP damage remains clearly worse than Parrying.

### H08 Son Kale
- Mechanic: The first heavy or knockback attack taken inside H06 Sanctuary cannot knock back, launch, or hitstun the player (HP damage still applies), after which the Sanctuary weakens.
- Numbers: 100% knockback and stagger immunity on 1 heavy hit inside Sanctuary; immediately weakens H06 from 25% DR to 12% DR and shrinks radius from 3.4 m to 2.4 m.
- Limiter: Max 1 knockback prevention per Sanctuary instance and once per 6.0 s; never negates health damage.
- Resource: Consumes the Sanctuary's Fortified state (capacity 1 per H06 Sanctuary).
- Boss or single-target rule: Holds ground against 1 boss knockback swing so the player can punish, while still taking mitigated HP damage.
- Risk: Ignoring knockback during a multi-hit boss combo can let players eat consecutive hits and die without noticing their HP drop.

### H09 Koruyucu Mühür
- Mechanic: Stepping outside an active H06 Sanctuary grants a brief Lingering Ward that carries a reduced share of Sanctuary damage reduction while repositioning.
- Numbers: Grants 15% damage reduction (10% if H06 was weakened by H08) for 2.2 s upon leaving the zone (capped at 75% total DR).
- Limiter: Refreshes at most once every 3.0 s per Sanctuary instance (blocks edge-dancing); ends immediately if the parent Sanctuary expires.
- Resource: None (personal timed buff derived from H06).
- Boss or single-target rule: Identical behavior; lets players Dash out of boss slams while retaining brief mitigation during recovery.
- Risk: Players stepping repeatedly across the Sanctuary rim could try to extend DR without the 3.0 s refresh gate.

### H10 İnsanlığın Son Kalesi
- Mechanic: Taking lethal damage while standing inside an active H06 Sanctuary sacrifices the Sanctuary, saving the player at low HP with brief protection and pushing back nearby attackers.
- Numbers: Survives at 15 HP, grants 65% DR for 2.5 s (75% global cap) and 0.6 s recovery i-frames, emits a 4.0 m non-damaging pulse dealing 30 Balance damage.
- Limiter: Strictly 1 trigger per run; destroys the active Sanctuary immediately and applies an 8.0 s Sanctuary spawn lockout.
- Resource: Run Bastion Charge, capacity 1; starts full at run start, permanently spent on trigger until next run.
- Boss or single-target rule: Saves the player from a lethal boss hit inside Sanctuary; the 4.0 m pulse does not displace bosses and deals 20 Balance damage without cancelling committed attacks.
- Risk: Dying just centimeters outside the Sanctuary rim while H09 Ward is active can feel frustratingly strict.

### H14 Arınma
- Mechanic: Every 2nd valid Human Heart (İnsan Kalbi) defensive step cleanses all active movement locks and slows on the player (the only cleansable player debuffs) and grants brief immunity.
- Numbers: Triggers every 2 valid Human Heart steps, removes 100% of active movement locks and slows, grants 1.5 s slow/lock immunity, and grants +4 Tempo (Defense Budget 24) only if a debuff was cleansed.
- Limiter: 4.0 s internal cleanse cooldown; cleansing the same enemy/hazard source within 8.0 s grants 0 Tempo (blocks trap farming).
- Resource: Purification Cadence Counter, capacity 2 Human Heart steps; fills +1 on valid defensive step, resets on trigger.
- Boss or single-target rule: Cleanses boss slows/locks normally; against bosses with no slows or locks, every 2nd Heart step instead adds +8 Guard damage to the next sword hit.
- Risk: Limited cleansable player debuff types make H14 feel situational in non-Trapper/Caster rooms without the fallback Guard damage.

### H15 Koparılan Bağ
- Mechanic: Triggering a Guard Break (or Balance Break on Guard-less foes) severs active Resonator rally and WardenLinker guardian link buffs on that enemy and deals severance shock.
- Numbers: Removes 100% of Resonator rally and WardenLinker guardian link on break, dealing 18 secondary health damage and 16 Balance damage if at least 1 buff was stripped.
- Limiter: Severance damage triggers only when an external buff is actually removed; 5.0 s per-enemy cooldown; secondary hit yields 0 Tempo or Heart steps.
- Resource: None (triggers on player Guard/Balance Break events).
- Boss or single-target rule: Severs add-provided buffs on bosses normally; against an unbuffed solo boss, Guard Break deals +10 bonus Balance damage instead.
- Risk: Because only Resonator and WardenLinker grant enemy buffs, H15 relies heavily on the unbuffed fallback in standard melee rooms.

### H16 Saf Çelik
- Mechanic: Any enemy whose external buff was severed by H15 is branded with Pure Steel, preventing buff re-application and impairing Guard regeneration.
- Numbers: Blocks Resonator rally and WardenLinker link re-application for 6.0 s, reduces Guard regeneration by 35% (never below 25% of base), and increases player direct sword damage taken by 12%.
- Limiter: Refreshes at most once every 6.0 s per enemy; duration never stacks.
- Resource: None (per-enemy debuff applied by H15).
- Boss or single-target rule: On a solo unbuffed boss, H15's Guard Break applies a 4.0 s Pure Steel brand for 25% slower Guard regeneration and +10% direct sword damage.
- Risk: Stacking H16 with Tahakküm Guard-regen penalties could lock enemy Guard unless the 25% base regeneration floor is enforced.

### H17 Temizlenen Toprak
- Mechanic: Triggering H14 Purification emits a cleansing ring that disables nearby cleansable enemy ground hazard zones (Trapper snares, Caster slow pools, Resonator field markers).
- Numbers: Ring radius 4.8 m, suppresses cleansable zones for 4.0 s (permanently removes non-boss Trapper snares), deals 12 Balance damage to enemies inside suppressed zones.
- Limiter: Fires only on valid H14 Purification (4.0 s minimum cooldown); affects only `cleansable_zone` tagged hazards, never core boss arena mechanics.
- Resource: None (triggered by H14 Purification).
- Boss or single-target rule: Core boss hazards stay intact; purifying within 4.8 m of an uncleansable boss zone instead grants 1.5 s of 30% slow resistance and +14 Balance damage on next hit.
- Risk: Players can misjudge which boss ground zones are cleansable unless cleansable hazards share a uniform visual border.

### H18 Beyaz Alev
- Mechanic: Cleansing debuffs (H14), severing buffs (H15), or suppressing zones (H17) fills White Flame; at full charge, the next Guard or Balance Break unleashes a chaining purification wave.
- Numbers: Capacity 100; fills +35 per severed buff, +25 per cleansed debuff/zone, +15 fallback on normal Guard Break; full wave has 5.5 m radius, strips all rallies/links, deals 28 health and 36 Balance damage, chains once within 5.5 m.
- Limiter: Max 1 chain hop; wave damage is secondary (0 Tempo/Heart steps); 8.0 s lockout after firing before White Flame refills.
- Resource: White Flame Meter, capacity 100; fills on cleanses/severs/fallback breaks, empties completely on wave release.
- Boss or single-target rule: On bosses without cleansable effects or buffing adds, real Guard/Balance Breaks grant +35 White Flame (once per 5.0 s); full wave deals 32 damage and 34 Balance damage without deleting boss mechanics.
- Risk: Slow meter buildup in rooms lacking Casters or Resonators makes the fallback Guard Break charge essential to keep H18 active.

### I14 Öz Yutumu
- Mechanic: Landing a direct Demon sword hit within 2.5 s after breaking an enemy's Guard (or Balance on Guard-less foes) extracts a temporary Essence matching that enemy's archetype (lethal break hits auto-extract).
- Numbers: Extraction window 2.5 s, Essence duration 16.0 s, base capacity 1 slot (2 distinct slots with I17).
- Limiter: Strictly 1 extraction per individual normal or elite enemy per encounter; 3.0 s internal extraction cooldown.
- Resource: Essence Slot Pool, capacity 1 (2 with I17); fills on post-break hit, empties on 16.0 s expiry, I16 Digestion, or I18 Feast.
- Boss or single-target rule: Bosses yield 1 curated Boss Essence per phase (max 3 per fight, 12.0 s minimum interval) on Guard or Balance Break counter hits.
- Risk: Killing fragile enemies on the break hit before landing the follow-up would starve players without lethal-break auto-extraction.

### I15 Yabancı Güç
- Mechanic: Holding an active I14 Essence grants a curated passive matched to the extracted enemy's archetype bucket rather than copying raw enemy skills.
- Numbers: Warden/Colossus: +18% DR (75% cap); Duelist/Melee: +24% Guard damage on counters; Assassin/Dasher: Gölge Atılması breaks uncommitted tracking 0.35 s early; Caster/Deadeye/Resonator: Accents fire an 8.0 m 14-damage wave; Trapper/WardenLinker: Accents drop a 2.4 m 30% slow pool (2.5 s); Berserker/Kamikaze: +16% direct damage.
- Limiter: Max 1 passive per held Essence bucket (2 with I17); secondary waves and pools yield 0 Tempo, lifesteal, or Demon Heart steps.
- Resource: Reads active I14 Essence slots; does not consume them.
- Boss or single-target rule: Curated Boss Essence grants +15% Guard damage and +12% direct damage for 16.0 s without copying boss invulnerabilities.
- Risk: Six archetype buckets require clear HUD color/icon coding so players immediately recognize their active bonus.

### I16 Sindirim
- Mechanic: Pressing the Digest input immediately consumes the oldest held I14 Essence for an instant archetype-specific burst.
- Numbers: Warden/Colossus: 30% DR for 3.0 s (75% cap); Duelist/Melee: +32 Guard damage on next hit; Assassin/Dasher: refunds 50% Dash cooldown (30% floor, 2-refund cap); Caster/Deadeye/Resonator: 4.5 m pulse for 18 damage and 24 Balance; Trapper/WardenLinker: cleanse slows/locks + 15% speed (3.0 s); Berserker/Kamikaze: heal 12 HP; Boss: heal 10 HP + 25 Balance on next hit.
- Limiter: 4.0 s internal Digestion cooldown; Digestion bursts are secondary effects yielding 0 Tempo, lifesteal, or Demon Heart steps.
- Resource: Consumes 1 held Essence from the I14 Essence Slot Pool.
- Boss or single-target rule: Identical behavior; lets players bank Boss Essence for emergency healing or Guard break bursts in late phases.
- Risk: Accidental Digestion strips a valuable I15 passive and blocks I18 fusion if bound too close to core combat inputs.

### I17 Meşru Olmayan Miras
- Mechanic: Expands I14 Essence capacity to 2 slots so two distinct archetype Essences grant their I15 passives simultaneously; extracting an already-held bucket refreshes its timer instead of stacking.
- Numbers: Capacity 2 distinct archetype buckets, refresh resets timer to 16.0 s, both I15 passives operate at 100% strength (respecting 75% DR cap and frame floors).
- Limiter: Identical archetype buckets cannot occupy both slots; timer refresh still obeys I14's 1-extraction-per-enemy limit.
- Resource: Expands I14 Essence Slot Pool to capacity 2 (distinct buckets only).
- Boss or single-target rule: Pairs a room-carried Essence with a Boss Essence, or pairs distinct Phase 1 and Phase 2 curated Boss Essence buckets.
- Risk: Managing two separate 16.0 s timers adds cognitive overhead unless both sockets show synchronized radial decay rings.

### I18 Tanrıların Sofrası
- Mechanic: Holding 2 distinct Essences (via I17) upgrades Digest (I16) to fuse both into a 10.0 s curated Hybrid Power determined by their combined archetype pair.
- Numbers: Duration 10.0 s; Guard+Offense (Warden/Duelist/Berserker): +25% direct damage, +20% DR (75% cap), +20 Balance on Accents; Mobility+Control (Assassin/Trapper): Gölge Atılması leaves a 2.6 m 30% slow wake and next hit deals +24 Guard damage; Arcane+Any (Caster/Resonator/Boss): Accents fire a 9.0 m crescent (20 damage, 20 Balance, 1.5 s ICD).
- Limiter: Consumes both Essences; 14.0 s cooldown after Hybrid Power ends; secondary crescents and wakes yield 0 Tempo, lifesteal, or Heart steps.
- Resource: Consumes both slots of the I17 Essence Slot Pool.
- Boss or single-target rule: Works in single-boss fights by fusing a prior-room Essence with Boss Essence, or Phase 1 and Phase 2 Boss Essences; never copies raw boss abilities.
- Risk: Players expecting unique recipes for every individual enemy pair may feel disappointed unless the 3 hybrid families feel mechanically distinct.

### I22 Uyanan Beden
- Mechanic: Meaningful Demon actions fill Metamorphosis energy and populate a rolling 3-branch behavior ledger (Carapace, Predator, Shadow) that activates the dominant mutation with hysteresis (placeholder visuals on shared rig).
- Numbers: Energy capacity 100; fills +8 per Accent, +4 per direct hit (0.4 s ICD), +10 per Kanlı Kabul or Clash win, +8 per real-attack Gölge Atılması; decays 4/s after 4.5 s idle; dominant form activates at 40 energy and requires a 15-point lead plus 4.0 s lock to switch.
- Limiter: 1 defensive gain per enemy attack ID; whiffs, self-damage, and secondary effects grant 0 energy.
- Resource: Metamorphosis Meter (capacity 100) plus 12.0 s rolling Behavior Ledger; fills on meaningful Demon actions, drains on idle decay or I26 expiry.
- Boss or single-target rule: Identical behavior; prolonged boss duels reliably sustain one dominant mutation without flickering.
- Risk: Without the 15-point lead and 4.0 s hysteresis lock, hybrid playstyles would flicker rapidly between mutations.

### I23 Kemik Kabuk
- Mechanic: While Carapace (Kanlı Kabul + Clash) is the dominant I22 branch at 40 energy, placeholder bone-plate attachments activate, granting control resistance and enhanced Kanlı Kabul mitigation.
- Numbers: At 40 energy: reduces slow and knockback duration by 45%, prevents light-hit interruption during Kanlı Kabul, adds +12% DR during Kanlı Kabul (75% global DR cap); at 75 energy: 65% slow/knockback reduction and +16% Kanlı Kabul DR (75% cap).
- Limiter: Requires Carapace dominance (4.0 s hysteresis); never grants full damage immunity or extra Tempo.
- Resource: Reads I22 Metamorphosis Meter (40 and 75 thresholds) and Carapace dominance; spends 0 energy.
- Boss or single-target rule: Cuts boss knockback distance by 50% without granting continuous super-armor against boss heavy slams.
- Risk: Kanlı Kabul's innate 50% mitigation plus Carapace DR nears the 75% cap quickly, requiring strict clamping against stacked DR perks.

### I24 Yırtıcı Uzuvlar
- Mechanic: While Predator (direct hits + Accents) is dominant at 40 energy, placeholder elongated claw-blade geometry scales the rig's arms/weapon and identically scales real melee attack hitboxes 1:1.
- Numbers: At 40 energy: +20% sword reach (2.4 m vs 2.0 m base) and +15% slash arc width; at 75 energy: +30% sword reach (2.6 m) and +12% Balance damage on tip hits.
- Limiter: Applies only to primary sword slashes and Accents; hitbox updates only at attack windup start, never mid-swing; obeys 60% windup and 35% recovery floors.
- Resource: Reads I22 Metamorphosis Meter (40 and 75 thresholds) and Predator dominance; spends 0 energy.
- Boss or single-target rule: Extended 2.6 m reach enables safer spacing during boss punish windows with exact visual-to-hitbox parity.
- Risk: Any mismatch between placeholder weapon scaling and the collision capsule causes phantom hits or frustrating tip whiffs.

### I25 Gölge Damarları
- Mechanic: While Shadow (Gölge Atılması + real evades) is dominant at 40 energy, placeholder shadow-vein tinting activates, accelerating movement speed and legal post-Dash transition windows.
- Numbers: At 40 energy: +12% move speed, -18% post-Dash recovery and Dash-to-attack transition delay (35% recovery and 60% windup floors); at 75 energy: +18% move speed, -25% transition delay, +0.6 m Gölge Atılması distance.
- Limiter: Never adds extra Dash i-frames (stays 0.12 s); never lowers Dash cooldown below 30% (0.135 s); strictly enforces 35% recovery and 60% windup floors.
- Resource: Reads I22 Metamorphosis Meter (40 and 75 thresholds) and Shadow dominance; spends 0 energy.
- Boss or single-target rule: Identical behavior; improves repositioning around wide boss cleaves without creating unpunishable i-frame spam.
- Risk: High speed plus faster transitions can feel twitchy and cause accidental overshoots into enemy hitboxes if acceleration is too snappy.

### I26 İlkel İblis
- Mechanic: Reaching 100 I22 Metamorphosis energy enables activating (or auto-triggering on next Accent) Prime Demon, elevating the dominant mutation to apex strength (placeholder enlarged silhouette) and adding 50% of the second-highest branch's 40-energy bonus.
- Numbers: Duration 9.0 s (drains 100 energy at 11.1/s); apex boosts dominant branch by +25% (Carapace: 70% control resist + 15% Clash Guard damage; Predator: 2.7 m reach + 18% direct damage; Shadow: +22% speed and -30% Dash transition delay within 35% floor) plus secondary branch at 50% of tier 1.
- Limiter: 18.0 s lockout after expiry capping energy at 50; explicitly grants 0 Overflow (O06) and never feeds or extends T4 (O10); obeys 75% DR cap and frame floors.
- Resource: Consumes full 100 I22 Metamorphosis Meter over 9.0 s.
- Boss or single-target rule: Full apex power applies to bosses while preserving boss telegraph readability and stagger immunities.
- Risk: Conveying two simultaneous mutations with placeholder rig geometry can look noisy unless restricted to one silhouette cue plus one color/weapon cue.
