# TempoBlade · Claude Design promptları

> **Tarihsel kayıt (2026-11-30).** 3D varlıkların tek güncel sanat kaynağı `Docs/ArtBible/AstralFracture/ART_BIBLE.md` belgesidir. Aşağıdaki TEMEL BLOK eski yönü (dark fantasy × cyber-glitch) anlatır; yeni 3D varlık, konsept ya da VFX üretmek için kullanma. Bu promptlarla üretilmiş ve hâlâ kullanılan arayüz korunur (Claude Design UI/HUD, `08_existing_ui_overview.png`). Yeni arayüz istekleri Art Bible bölüm 11'e uyar.

**Nasıl kullanılır:** Her istekte önce **TEMEL BLOK**'un kod kutusunu, ardından istediğin bölümün kod kutusunu kopyalayıp Claude Design'a yapıştır.
TEMEL BLOK bütün asset'lerin ortak dilidir; stil, renk veya kural değişecekse yalnız orayı değiştir.
Kod kutularının içi İngilizcedir (modele giden kısım). Başlık ve açıklamalar senin için Türkçedir.
Bir bölüm üretilip onaylandığında `[ ]` kutusunu `[x]` yap.

> Not: Esin kaynağı Arcane'deki Jinx'in neon, kaotik ve tekinsiz görselliği. Promptlarda dizinin adını **bilerek yazmadık**; araçlar isim görünce taklit üretmeye kayıyor. Bunun yerine o görselliğin özelliklerini tarif ediyoruz.

---

# TEMEL BLOK · hikâye · stil · renkler · ölçüler · kurallar
Ne içeriyor: kısa hikâye özeti, görsel stil, 5 renkli palet, tempo dönüşümü (İnsan → İblis), iki taraf (insan krallığı / şeytan diyarı), ölçüler ve kurallar.

```text
PROJECT: TempoBlade — a 2.5D isometric action roguelite with rhythm-driven combat.
Every hit, parry and dodge builds TEMPO. The higher the tempo, the more the
protagonist's demon side breaks through.

STORY CONTEXT (for mood, not to illustrate literally)
- The protagonist is half-human, half-demon. Mother: the Heroine, a legendary hero
  who came to slay the Demon King, discovered her own hero party meant to exterminate
  the entire demon race (civilians, children, the surrendered), and turned against them.
  Father: the Demon King, not a mindless monster but a ruler protecting his people.
- The parents split: the father wanted to raise the child as his heir and weapon; the
  mother refused ("no child of mine becomes one side's weapon") and took the child back
  to the human kingdom, hiding the truth.
- Growing up among humans, the protagonist was cast out for their horns and hunted by
  the kingdom. They became a drifter who hunts both humans and demons.
- At the turning point the player chooses a FORM:
  HUMAN route — breaks off their own horns in public and slays a great demon alone; the
  kingdom accepts them only conditionally: some cheer, some fear, the crown wants to use them.
  DEMON route — the transformation panics the watching crowd, they attack, and the
  self-defense turns into a massacre: a bloody break, not pure sadism.
- Bosses: a great demon, the Heroine (mother), the Demon King (father), and finally the
  protagonist's own self / other form.
- Emotional core: belonging, betrayal, a person being pulled into being a weapon.

VISUAL STYLE
- Dark fantasy fused with cyber-glitch. Stylized, painterly 3D: hand-painted textures,
  sharp angular shapes, expressive faces, slightly exaggerated proportions.
- Neon, chaotic and psychologically unsettling: scribbled neon graffiti-like marks, glitch
  slices, chromatic aberration, energy cracks, VHS-like rhythmic distortion pulses.
- Very high contrast: near-black world, neon light sources do most of the lighting.
- Clean silhouettes first; the chaos lives in light and effects, not in cluttered shapes.

COLOR PALETTE (use exactly these)
- Black #0A0A0A — the world's base, deep shadows
- Dark grey #292929 — stone, metal, cloth, secondary surfaces
- Purple #8B5CF6 — demonic energy (primary)
- Cyan #22D3EE — demonic energy (secondary, cold, glitch edges)
- Crimson #EF4444 — danger, aggression, blood, enemy attack telegraphs
Human-kingdom materials stay inside black/grey with desaturated warm tints
(old steel, worn leather, faded banners). Neon belongs to demonic power.

TEMPO TRANSFORMATION (the game's core visual language, applied to the protagonist)
- Tempo 0 — HUMAN: suppressed, gloomy, colorless. Desaturated greys, horns hidden or
  dim, tired eyes, closed posture.
- Tempo 1: first cyan cracks in the skin and blade, faint glitch flickers.
- Tempo 2: purple energy flows, horns start glowing, eyes light up, posture opens.
- Tempo 3 — DEMON: horns fully lit, glowing eyes, sadistic grin, neon energy everywhere,
  controlled madness. Crimson appears only in the eyes and blade trail.
- Enemies at high tempo: neon, glitching X-shaped eyes.

SIZES & TECH
- Fixed isometric game camera: 45° yaw, ~35° pitch, orthographic.
- Scale: 1 Unity unit = 1 m. Protagonist 1.8 m. Small enemies 1.4–1.7 m, heavy 2.2–2.6 m,
  bosses 3–6 m. Floor tiles 1×1 m, room modules on a 2 m grid, walls 3 m
  (camera-facing walls low / cut away).
- Characters must read clearly at ~96 px tall on screen.
- Concept sheets: neutral dark grey (#292929) background, labeled views
  (front / 3/4 / side / back) when asked.

RULES
- Readability beats detail: every enemy must be recognizable by silhouette alone.
- Crimson = danger only (attacks, telegraphs, blood). Never decorative.
- Human faction = no neon. Demon faction = purple/cyan neon. This split must be obvious.
- No text, logos or watermarks inside images unless the section asks for UI text.
- Original designs only; do not imitate existing games, shows, studios or characters.
```

---

## 0. Stil panosu · [x]
Bütün dünyanın tek sayfalık özeti. **İlk bunu üret ve onayla**, sonra diğerlerine geç.

```text
Create the TempoBlade style board on one page, organized grid:
- The 5 palette swatches with hex codes and their meaning.
- Tempo strip: the protagonist's face and blade at Tempo 0, 1, 2, 3 (human to demon).
- Two faction mood tiles side by side: Human Kingdom (cold grey gothic city, rain,
  torches, no neon) vs Demon Realm (black obsidian, purple/cyan neon crystals).
- Effect samples: sharp blade trail, glitch slice, energy crack, chromatic aberration.
- Silhouette test in pure black: protagonist, human enemy, demon enemy, one boss.
```

## 1. Ana karakter — tempo dönüşümü · [ ]
Oyunun kalbi: aynı karakterin T0 (İnsan) → T3 (İblis) geçişi.

```text
Character sheet for the half-demon protagonist, a lean agile swordfighter in a worn,
hooded drifter coat over light armor, one long blade, small horns usually hidden under
the hood. Show the SAME character in 4 columns: Tempo 0, 1, 2, 3, following the tempo
transformation rules. Each column: full body 3/4 view plus a face close-up.
Below: 6 key poses at Tempo 2 — idle, run, attack swing, parry (blade flash),
dodge dash with afterimage, finisher.
```

## 2. Ana karakter — form seçimi sonrası · [ ]
İki rotanın kalıcı görünüm farkı.

```text
Two route versions of the protagonist, same pose, side by side:
HUMAN route — horns broken off (jagged stumps, bandaged), cleaner kingdom-issued armor
pieces over the drifter coat, a reluctant badge of the crown, demon glow suppressed
and contained in the blade only. Looks tolerated, not welcomed.
DEMON route — fully transformed: larger horns, demonic markings, torn coat, purple/cyan
energy leaking constantly, blood-spattered, haunted expression (tragedy, not glee).
Front and 3/4 views for each.
```

## 3. İnsan krallığı düşmanları · [ ]
Seni avlayan krallık. Neon yok; soğuk, düzenli ve fanatik.
Oyundaki mevcut düşman tipleri bu taraftan: Melee, Duelist, Deadeye, Trapper, Warden, Warden-Linker.

```text
Lineup of 6 Human Kingdom enemies who hunt the half-demon, same scale, one ground
line, numbered labels allowed:
1 Kingdom Footman (melee, short axe and round shield, conscript)
2 Duelist Knight (guard stance, buckler, counters attacks)
3 Bounty Marksman (heavy crossbow with a long aim line, cloak)
4 Monster Trapper (nets, chains, tether traps, trophy horns on the belt)
5 Shield Paladin (tower shield, heavy plate, holy sigils)
6 Chain Inquisitor (links allies with consecrated chains, censer)
No neon: steel, leather, faded banners, candle-like holy light. Under the lineup,
show each in pure black silhouette and once more at high tempo, where they gain
glitching neon X-shaped eyes.
```

## 4. Şeytan diyarı düşmanları · [ ]
Babanın halkı. Neon, kaotik, vahşi ama "canavar sürüsü" değil, bir ordu.
Oyundaki mevcut düşman tipleri bu taraftan: Caster, Kamikaze, Assassin, Dasher, Resonator.

```text
Lineup of 6 Demon Realm enemies, same scale, one ground line, numbered labels allowed:
1 Demon Warlock (casts purple orbs, robes with neon runes)
2 Volatile Imp (small, unstable glowing core, runs in and explodes)
3 Shade Assassin (half-invisible, glitching outline, lunges)
4 Horned Skirmisher (fast, kites and dashes, throws cyan shards)
5 Resonance Chanter (support, pulses rhythmic waves that buff allies)
6 Demon Soldier (disciplined melee, obsidian armor; proves demons are an army,
  not mindless beasts)
Purple/cyan neon, obsidian, horn and bone. Show silhouettes and high-tempo X-eyes row.
```

## 5. Elite düşmanlar · [ ]
Bir düşmanın "elite" olduğu ilk bakışta anlaşılmalı.

```text
Show normal vs ELITE for one human enemy (Shield Paladin) and one demon enemy
(Demon Warlock). Elite = permanent glitch aura: the body splits into purple/cyan
chromatic offsets, neon X-eyes always on, a cracked energy halo, silhouette +10% larger.
The human elite looks corrupted by demonic energy, as if the kingdom is using it.
```

## 6. Bosslar · [ ]
Dört ana yüzleşme. Her biri ayrı istek olarak da gönderilebilir.

```text
Boss concept sheet, 4 bosses, each with a 3/4 hero view and a phase-2 variant:
A) THE GREAT DEMON (the form-choice fight): 5 m brute demon, molten cracks, broken
   chains; phase 2 enraged, cracks flood with crimson.
B) THE HEROINE (mother): legendary hero in battered silver armor, holy sword, scarred,
   protective and heartbreaking rather than evil; phase 2 her hidden demonic-touched
   energy shows that she once stood with the Demon King.
C) THE DEMON KING (father): regal, tall, crown of horns, cloak like a night sky with
   purple/cyan neon; a ruler, not a beast; phase 2 unleashes full demonic form.
D) THE SELF (final): a mirror version of the protagonist; show two options —
   an exact copy with glitch-inverted colors, and the protagonist's OTHER form
   (the route not chosen). Time-stopped background: frozen shards in the air.
```

## 7. Ortamlar ve oda kiti · [ ]
Odalar iki dünyada geçiyor. Modüller 2 m grid'e oturmalı.

```text
Two modular isometric room kits on a 2 m grid, each with exploded pieces and one
assembled 12×12 m combat room from the game camera:
HUMAN KINGDOM: wet cobblestone, gothic stone walls, iron gates, torches, wanted posters
of the horned protagonist (no readable text), prison cells, cathedral columns.
DEMON REALM: obsidian floor with glowing purple/cyan veins, horn-shaped spires,
floating crystal shards, ruined demon homes (signs of the old massacre).
Pieces: floor variants, wall straight/corner/doorway, low camera-facing wall, pillar,
props, hazards (spike trap, energy rift).
```

## 8. Ödül kapıları · [ ]
Oda bitince açılan kapılar. Ödül türü yalnızca ikon ve ışıkla ayrılır.

```text
Reward door in three states: sealed (dark, glitch-locked), opening (energy cracks
spreading), active with a floating reward icon. One version per world (gothic human
archway / obsidian demon gate). Reward variants by icon and light only: heal,
max health, damage up, gold, tempo boost.
```

## 9. Hub — sığınak · [ ]
Ana karakterin "avare" hayatının sığınağı; iki dünyanın arasında.

```text
Isometric hub: a hidden hideout in the ruins between the kingdom and the demon realm,
the drifter's camp. Stations: Shop (a shady black-market trader who serves both sides),
Blacksmith (makeshift forge), Skill shrine (four pillars: Cadence, Dash, Overdrive,
Parry), Run gate (a torn rift-like passage). Calmer than combat: dim firelight with
small neon accents. Overview image plus a close-up of each station.
```

## 10. Silahlar · [ ]
Yan görünüş, aynı ölçek; her silahın T3'te parlayan enerji kanalı olsun.

```text
Weapon sheet, side view, same scale, labeled: Starter blade (plain drifter sword),
Dagger (twin short knives), plus 4 future concepts: Horn-forged blade (made from
demon horn), Royal executioner's greatsword (human), Rift scythe, Glitch chakram.
Show each normal and at Tempo 3 (neon energy channel along the edge).
```

## 11. Efektler (VFX) · [ ]
Keskin kılıç izleri, ritmik bozulmalar, enerji çatlakları, yüksek kontrast.

```text
VFX concept sheet from the game camera: sharp blade trails at Tempo 0..3, perfect parry
burst (white core, cyan glitch edge), deflected projectile, enemy projectiles and
telegraph decals in crimson, hit flash, dodge afterimage, tempo tier-up glitch pulse
(screen-wide chromatic shift), energy crack on the ground, human enemy death (collapse,
dust) vs demon enemy death (dissolves into purple/cyan glitch shards).
```

## 12. HUD ve arayüz · [x]
Ekranda yazı olabilir. Neon + glitch ama 1080p'de rahat okunmalı.
Durum (2026-11-26): kılıç sayaç, savaş HUD, ana menü, form seçimi, duraklatma, mağaza, demirci, skill ağacı ve run özeti Claude Design tuvalinde onaylı: https://claude.ai/artifact/DqsddBWeAu8mF33Dsmgjiu

```text
Game UI design, text allowed, 16:9, readable at 1080p: in-combat HUD whose tempo meter
is a horizontal SWORD: round medallion at the hilt showing the tier digit (0-3), the
blade itself is the fill bar (cyan fill with purple X-runes), lightning and crimson veins
wrap it at high tempo, a demon wing and horn sprout from the hilt at Tempo 3; a thin
health strip runs under the blade. After the form choice the sword changes: Human route =
broken bandaged horn, silver guard, contained cyan only, no wing, no crimson; Demon route =
horn and wing always out, crimson ring, blade bleeding into crimson at Tempo 3. Combo
counter, parry indicator, finisher ready icon, gold counter. Screens: main menu, pause,
shop, blacksmith, skill tree (4 axes), form choice screen (Human vs Demon, split
composition), run summary. Black backgrounds, scribbled neon accents, glitch transitions.
```

## 13. İkonlar · [x]
Durum (2026-11-26): 19 ikonluk ilk set (ödüller, kaynaklar, skill eksenleri, rotalar, eylemler) aynı tuvalde onaylı. Perk ikonları henüz yok.
Ödüller, kaynaklar, skill ağacı amblemleri.

```text
Icon set, 1:1, 128 px readable, consistent dark frame: rewards (heal, max health,
damage, gold, tempo), currencies/resources, skill axis emblems (Cadence, Dash,
Overdrive, Parry), Human route emblem (broken horn), Demon route emblem (lit horn),
plus a 12-slot grid of perk icon placeholders. Painted, neon accents, high contrast.
```
