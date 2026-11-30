"""Astral Fracture referans gorsel planini uretir (plan.json).

Prompt'lar Ingilizce (gorsel modeli icin), aciklamalar Turkce. Bu betik ucretli cagri YAPMAZ;
yalniz Docs/ArtBible/AstralFracture/referanslar/plan.json dosyasini yazar.
Kullanim: py -3 Tools/AssetStudio/imagegen/build_plan.py
"""
import io
import json
import os
from collections import Counter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Docs", "ArtBible", "AstralFracture", "referanslar", "plan.json")
AB = "../"   # refs, plan dosyasinin klasorune (referanslar/) gore cozulur; konseptler bir ust klasorde

STYLE = (
    "Art direction 'Astral Fracture' for the action game TempoBlade: dark, noble, cosmic gothic. "
    "Stylized semi-realistic, anime-inspired 3D game art. "
    "Materials: faceted black obsidian (volcanic glass with chiseled flat planes and hard edges), dark forged steel, "
    "pale brushed gold trim that does NOT glow, bone-white cloth, deep wine-red cloth that does NOT glow. "
    "'Shell and Core' rule: every important object is a dark obsidian shell wrapped around a core of violet light (#8B5CF6); "
    "the light is only visible through clean fault lines, cracks and inside crystals, never painted on the surface. "
    "Sparse cyan (#22D3EE) accents. Clean, elegant, strongly readable silhouettes. "
    "No random neon strips, no dirt or grunge, no skulls, no dragons, no flames, no generic fantasy RPG ornaments. "
)
SHEET = (
    "Production reference sheet for 3D modeling. Orthographic views with no perspective distortion, flat even studio lighting "
    "with a thin violet rim light, seamless neutral dark grey background (#1b1b20). "
    "Absolutely no text, no letters, no numbers, no labels, no arrows, no watermark, no UI. "
)
REFNOTE = "Use the reference image only for style, palette and material language; do not copy its composition. "
SAMECHAR = "The reference image shows this exact character; keep the same face, hair, costume and proportions. "
HERO = (
    "The hero: a young half-human half-demon swordsman, about 7.2 heads tall, long legs, lean build, short dark hair with a pale streak, "
    "two small dark horns. Asymmetric costume: one side 'sealed' (dark steel pauldron, gold-buckled strap, closed high collar), "
    "the other side 'fractured' (torn coat tail made of flat angular cloth shards, a thin seam of violet light). "
    "Long dark obsidian-violet coat, bone-white inner tabard and scarf, pale gold buckles, dark boots. "
)
SHELL = (
    "The blade is a black obsidian shell split by clean fault lines; through the gaps a blade-shaped core of violet light is visible; "
    "the shell shards sit slightly offset from each other. A thin glowing vein runs along the lower blade. "
)
TURN = (
    "Weapon turnaround sheet for 3D modeling: the same single weapon shown in four orthographic views at the same scale, arranged in a row: "
    "flat side view, edge-on view, opposite flat side view, and a three-quarter view. The blade points up. "
)

C02 = AB + "02_concept_astral_architecture.png"
C03 = AB + "03_concept_fractured_reality.png"
C04 = AB + "04_hub.png"
C05 = AB + "05_normal_combat.png"
C07 = AB + "07_boss_encounter.png"
HEROSHEET = "@kr-01-kahraman-model-sheet"

items = []


def add(id, category, purpose, standard, prompt, refs=None, size=None):
    item = {"id": id, "category": category, "purpose": purpose, "standard": standard, "prompt": prompt, "refs": refs or []}
    if size:
        item["size"] = size
    items.append(item)


# --- KARAKTER ----------------------------------------------------------------
add("kr-01-kahraman-model-sheet", "karakter", "Kahramanin on/yan/arka model sayfasi (Karma form, T0)", "Art Bible 3.1-3.2",
    STYLE + SHEET + REFNOTE + HERO +
    "Character model sheet with exactly three full-body views side by side at the same scale and height: front view, left side view, back view. "
    "Relaxed A-pose, arms slightly away from the body, empty hands, no weapon. Neutral calm state: horns dim, no glowing except one hair-thin "
    "violet seam on the fractured side.", [C03])
add("kr-02-kahraman-insan-formu", "karakter", "Insan formu 'Kirik Boynuz' on/arka", "Art Bible 3.2",
    STYLE + SHEET + SAMECHAR + HERO +
    "Variant 'Human form, Broken Horn': the horns are broken off, the stumps wrapped in bone-white bandage; added kingdom steel armor pieces and "
    "a round gold seal clasp on the chest; coat intact and closed; cloth mostly bone-white; no glow anywhere on the body. "
    "Two full-body views at the same scale: front view and back view, relaxed A-pose, empty hands.", [HEROSHEET])
add("kr-03-kahraman-iblis-formu", "karakter", "Iblis formu 'Kana Teslim' on/arka", "Art Bible 3.2",
    STYLE + SHEET + SAMECHAR + HERO +
    "Variant 'Demon form, Surrender to Blood': full-size swept-back horns; the coat tails are split into separate flat angular shards of cloth "
    "floating with gaps between them; seams of violet light open on the chest and on one forearm; cloth darker, the bone-white tabard torn. "
    "Tragic, not monstrous. Two full-body views at the same scale: front view and back view, relaxed A-pose, empty hands.", [HEROSHEET])
add("kr-04-tempo-kademeleri", "karakter", "Tempo T0-T3 gorsel tirmanisi (ayni kahraman, dort durum)", "Art Bible 3.2 Tempo tablosu",
    STYLE + SHEET + SAMECHAR + HERO +
    "Four full-body front views of the same character in a row, same pose and scale, showing an escalation from left to right: "
    "1) fully sealed, calm, almost no light; 2) horn tips and eyes faintly lit, a hairline crack of light on the coat; "
    "3) coat tail shards begin to separate, violet light in the seams; 4) seams wide open with white-violet light and a slight cyan/violet "
    "chromatic split on the edges, coat shards floating apart. The last state must not use red.", [HEROSHEET])
add("kr-05-baskalasim-aileleri", "karakter", "Baskalasim uc ailesi: Kemik Kabuk, Yirtici Uzuvlar, Golge Damarlari", "Art Bible 3.3",
    STYLE + SHEET + SAMECHAR + HERO +
    "Three full-body front views of the same character side by side showing three body mutations: left 'Bone Shell': pale bone plates grown over "
    "chest and shoulders like armor, heavier silhouette, no glow; middle 'Predator Limbs': the right forearm's obsidian shell broken away revealing "
    "an elongated arm and claw made of violet light, longer reach; right 'Shadow Veins': parts of the torso and one leg are missing and replaced by "
    "a flat dark void filled with tiny stars (an astral starfield seen through the body), thinner silhouette.", [HEROSHEET])

# --- SILAH -------------------------------------------------------------------
add("sl-01-kilic", "silah", "Kilic turnaround (tek el, dengeli)", "Art Bible 4.1 Kilic",
    STYLE + SHEET + TURN + SHELL +
    "One-handed longsword, total length about 1.15 m, straight double-edged blade with three diagonal fault lines in the upper half, guard shaped as "
    "a broken halo (two incomplete arcs of pale gold around the blade base), dark wrapped grip, small crystal shard pommel.")
add("sl-02-cift-hancer", "silah", "Cift Hancer (asimetrik cift)", "Art Bible 4.1 Cift Hancer",
    STYLE + SHEET +
    "Weapon sheet: a pair of asymmetric daggers about 0.5 m each, shown side by side in flat side view and edge-on view. They look like two splinters "
    "broken from the same crystal: one longer with one diagonal fault line, one shorter with two. Black obsidian shell, violet light core visible in "
    "the gaps, short dark steel guards, wrapped grips, tiny crystal pommels.")
add("sl-03-buyuk-kilic", "silah", "Buyuk Kilic turnaround (iki el, levha)", "Art Bible 4.1 Buyuk Kilic",
    STYLE + SHEET + TURN + SHELL +
    "Two-handed greatsword, total length about 1.85 m, a massive obsidian slab like a broken cathedral column; the tip third is shattered into several "
    "large shards that float slightly apart, with three small free crystals hovering beside the blade; guard of two curved dark steel claws; long "
    "wrapped two-handed grip with a crystal shard pommel.")
add("sl-04-mizrak", "silah", "Mizrak turnaround", "Art Bible 4.1 Mizrak",
    STYLE + SHEET + TURN +
    "Spear, total length about 2.2 m: a long intact dark steel shaft with pale gold rings, and a short leaf-shaped obsidian head split by a single fault "
    "line revealing a violet light core. The shaft itself is not fractured. Small crystal counterweight at the butt.", size="1024x1536")
add("sl-05-katana", "silah", "Katana turnaround", "Art Bible 4.1 Katana",
    STYLE + SHEET + TURN +
    "Katana-like single-edged blade, total length about 1.1 m, slender with a gentle curve, black obsidian with one single very thin diagonal fault line "
    "showing a hairline of cyan light (#22D3EE); small round guard of pale gold shaped like an incomplete ring; long wrapped grip. "
    "Also show its plain dark scabbard beside it.")
add("sl-06-tirpan", "silah", "Tirpan turnaround", "Art Bible 4.1 Tirpan",
    STYLE + SHEET + TURN +
    "War scythe, total length about 2.0 m: long dark steel shaft, a large crescent obsidian blade stepped into three offset slabs like a digital glitch, "
    "with violet light in the gaps between the slabs; pale gold collar where blade meets shaft.", size="1024x1536")
add("sl-07-savas-cekici", "silah", "Savas Cekici turnaround", "Art Bible 4.1 Savas Cekici",
    STYLE + SHEET + TURN +
    "Two-handed war hammer, total length about 1.5 m: the head is a cracked obsidian block with a core of violet light visible deep inside the cracks, "
    "bound by two pale gold bands; one face flat, the other a blunt wedge; dark steel shaft, wrapped grip.")
add("sl-08-cift-kilic", "silah", "Cift Kilic (ayna cift)", "Art Bible 4.1 Cift Kilic",
    STYLE + SHEET +
    "Weapon sheet: a pair of slim mirrored one-handed swords about 0.9 m each, shown side by side in flat side view and edge-on view. Each has two "
    "diagonal fault lines mirrored against the other sword, obsidian shell, one with violet and one with cyan light core, small four-pointed-star "
    "dark steel guards, wrapped grips.")
add("sl-09-nadirlik-merdiveni", "silah", "Bes nadirlik seviyesinin gorsel hiyerarsisi (ayni kilic)", "Art Bible 4.3",
    STYLE + SHEET +
    "Five versions of the same longsword in a row, blade up, flat side view, same scale, showing increasing fracture from left to right: "
    "1) intact matte obsidian blade, no cracks, only a hair-thin glowing vein, plain dark steel fittings; "
    "2) one fault line, vein clearly visible, one pale gold ring; "
    "3) three fault lines with the light core visible in the gaps, broken halo guard; "
    "4) four fault lines plus a lengthwise split, the tip shards floating apart, two small free crystals, gold filigree; "
    "5) almost no shell left: the blade is pure light split into violet and cyan, with the obsidian shards orbiting around it, no gold.")
add("sl-10-tutuslar", "silah", "Silah tutuslari: tek el, iki el, cift, aralikli sap", "Art Bible 4.1 tutus standardi",
    STYLE + SHEET +
    "Grip reference sheet: four close-up studies of gloved hands holding weapons, each isolated: a one-handed sword hammer grip; a two-handed "
    "greatsword grip with hands apart on a long handle; a dagger in each hand; a wide two-handed grip on a spear shaft. Clear view of palm placement, "
    "thumb and finger wrap, wrist angle. Dark leather gloves, obsidian and dark steel weapons.")

# --- DUSMAN ------------------------------------------------------------------
add("ds-01-insan-fraksiyonu", "dusman", "Insan Kralligi dusman siluetleri ve isik imzalari", "Art Bible 6.1-6.2",
    STYLE + SHEET +
    "Enemy lineup, faction 'Human Kingdom, Sealed Order': seven full-body front views in a row at relative scale, each a distinct silhouette: "
    "a footman with round shield and axe; a slim duelist with a single sword; a marksman with a wide heavy crossbow; a hunched trapper with chains "
    "and a net; a large paladin with a tower shield; a robed inquisitor carrying a hanging censer lantern; a broad bare-armed berserker with a great axe. "
    "Symmetric, upright, closed shapes; dark steel, bone-white cloth, wine-red tabards, pale gold seals; light only inside containers (a lantern, a seal). "
    "Each has exactly one small glowing mark.")
add("ds-02-iblis-fraksiyonu", "dusman", "Iblis Diyari dusman siluetleri ve isik imzalari", "Art Bible 6.1-6.2",
    STYLE + SHEET +
    "Enemy lineup, faction 'Demon Realm, Open Wound': six full-body front views in a row at relative scale, each a distinct silhouette: a robed warlock "
    "with a floating orb; a small bloated imp with a pulsing core; a thin shade assassin that is partly a starry void with only two glowing eyes; "
    "a horned skirmisher leaning forward; a chanter with open arms and a high collar; a huge colossus whose limbs are bigger than its torso with glowing "
    "cracks at the joints. Asymmetric, leaning, open shapes; obsidian, bone, exposed violet light leaking from cracks; incomplete rings, horns, shards. No gold.")
add("ds-03-elit-kirik-hale", "dusman", "Elit isareti: kirik hale; normal ve elit karsilastirmasi", "Art Bible 6.3",
    STYLE + SHEET +
    "Comparison sheet: the same armored duelist knight shown twice at the same scale, full body front view. Left: normal version. Right: elite version, "
    "10 percent larger, with a rotating incomplete ring (a broken halo of light) floating above the head, and its single glowing mark doubled in size. "
    "The broken halo is the only new element; do not use orange.")
add("ds-04-boss-heroine-demonking", "dusman", "Boss motifleri: Heroine (butun muhur) ve Demon King (boynuz taci)", "Art Bible 6.4",
    STYLE + SHEET + REFNOTE +
    "Two boss character designs side by side, full body front view, much taller than a normal human (show a small human silhouette for scale between them). "
    "Left 'the Heroine': the most sealed being in the world, battered silver and bone-white armor, complete gold seals, a holy sword, protective stance, "
    "dignified and wounded. Right 'the Demon King': tall noble ruler, his horns form a complete ring like a crown, his cape is a flat dark void filled "
    "with stars, obsidian armor with restrained violet light.", [C07])
add("ds-05-dev-anatomi", "dusman", "Dev (Colossus) anatomi ve bolgesel zirh referansi", "Art Bible 6.2 Colossus",
    STYLE + SHEET +
    "Creature anatomy sheet for a 3.5 m tall demon colossus: front view, side view and back view at the same scale. Limbs larger than the torso, small "
    "head between massive shoulders, obsidian plates as regional armor on forearms, shoulders and shins, with glowing violet cracks at the joints where "
    "the plates do not cover (weak points). Bone spikes along the spine.")

# --- MATERYAL ----------------------------------------------------------------
add("mt-01-yuzey-panosu", "materyal", "Alti yuzey standardi: obsidyen, koyu metal, oz, kristal, altin, sargi", "Art Bible 5",
    STYLE +
    "Material board: six material sample spheres in a row on a dark grey studio background, evenly lit with a thin rim light, each sphere on a small "
    "faceted chip of the same material: 1) black obsidian volcanic glass with chiseled flat facets and sharp glossy highlights; 2) dark forged steel; "
    "3) pure violet light core (emissive); 4) semi-translucent violet crystal with inner glow; 5) pale brushed gold, not glowing; 6) dark matte leather wrap. "
    "No text, no labels.")
add("mt-02-kumas-panosu", "materyal", "Kumas standardi: koyu, kemik, sarap; duzlemsel yirtik kenar", "Art Bible 3.1, 5",
    STYLE +
    "Cloth material board on a dark grey studio background: three hanging cloth swatches side by side: dark obsidian-violet heavy coat fabric; bone-white "
    "tabard fabric with a thin pale gold border; deep wine-red banner fabric with a pale four-pointed star emblem. The lower edges are torn into flat "
    "angular shards like broken glass rather than soft frays. Matte, no glow. No text.")

# --- MIMARI ------------------------------------------------------------------
add("mm-01-kit-muhurlu", "mimari", "Moduler kit, muhurlu (Insan) hali", "Art Bible 7.3",
    STYLE + SHEET + REFNOTE +
    "Modular environment kit sheet, 'sealed' intact version, isometric three-quarter view of separate pieces arranged on a grid, not assembled: a floor "
    "tile with a gold inlay line; a plain wall segment; a wall segment with a pointed gothic arch; a column base, shaft and capital; a low balustrade "
    "segment and corner; a closed lantern brazier with light contained inside; a hanging wine-red banner with a gold four-pointed star; a short stair. "
    "Dark stone and obsidian, pale gold inlay, complete rings and symmetric shapes.", [C02])
add("mm-02-kit-kirik", "mimari", "Ayni kitin kirik (Iblis) hali", "Art Bible 7.3",
    STYLE + SHEET +
    "The reference image shows an intact modular kit; redraw the same pieces in the same layout as their 'fractured' versions: a cracked floor tile with "
    "a missing corner; a wall segment whose top is broken into shards floating above it; a broken arch with a gap; a column split in the middle with the "
    "upper part hovering; a broken balustrade; an open crystal brazier with exposed violet light and no container; a floating cluster of stone shards; "
    "an incomplete ring fragment. Obsidian, no gold, light exposed through breaks.", ["@mm-01-kit-muhurlu"])
add("mm-03-zemin-desenleri", "mimari", "Zemin karolari ve altin kakma desenleri (ustten)", "Art Bible 7.2",
    STYLE +
    "Top-down orthographic sheet of floor tiles on a dark background, arranged as a 3 by 3 grid of square tiles: plain dark stone tile; tile with a "
    "straight pale gold inlay line; tile with a quarter-circle gold inlay arc; tile with a four-pointed star inlay; cracked tile (cracks dark, not glowing); "
    "wet glossy tile with a soft highlight streak; edge tile with a raised border; corner tile; tile with a concentric ring segment. Mid-dark value, "
    "readable, not pure black. No text.")
add("mm-04-hub-plan", "mimari", "Hub yerlesim plani (yedi yapi, dairesel avlu)", "Art Bible 7.4",
    STYLE + REFNOTE +
    "High-angle isometric layout view of a circular courtyard hub: in the center a giant violet crystal with a broken ring slowly orbiting it (the "
    "expedition gate) on a round stepped dais; around the courtyard seven distinct small structures evenly spaced: a blacksmith forge, a pulse chamber "
    "shrine with concentric gold floor rings, an armory rack building, a training ground with a dummy, an archive with tall shelves, a merchant stall with "
    "a wine-red awning, and the gate itself. Wine-red leafed trees at the edges, low balustrades, gold inlay circles on the floor. Clear walkable space in "
    "the middle. No text.", [C04])
add("mm-05-isik-kaplari", "mimari", "Isik kaplari: fener, mangal, kristal kaide (muhurlu ve kirik)", "Art Bible 6.1, 7.3",
    STYLE + SHEET +
    "Prop sheet of light containers shown as pairs, sealed version next to fractured version: a closed gold-framed lantern with light inside, and the same "
    "lantern broken open with light spilling; a covered brazier, and an open crystal brazier; a crystal on a ringed pedestal with a complete ring, and one "
    "with a broken incomplete ring. Front orthographic views at the same scale.")

# --- ANIMASYON KEY POSE ------------------------------------------------------
add("an-01-kilic-rtl", "animasyon", "Kilic sagdan sola kesis: bekleme, kurulum, darbe, tasma, toparlanma", "Art Bible 9.1-9.3",
    STYLE + SHEET + SAMECHAR + HERO +
    "Animation key pose sheet: five full-body poses of the same character in a row, three-quarter front view, performing one horizontal right-to-left "
    "sword slash with a one-handed longsword: 1) guard stance, side-on, blade forward at mid height; 2) wind-up, blade drawn back outside the body "
    "silhouette, torso coiled; 3) impact frame, arm extended, blade horizontal in front, weight on the front foot; 4) follow-through, blade past the "
    "body on the left; 5) recovery back toward guard. Feet planted, clear line of action, cloth lagging behind.", [HEROSHEET])
add("an-02-buyuk-kilic-overhead", "animasyon", "Buyuk Kilic yukaridan vurus key pose'lari (iki el)", "Art Bible 9.2",
    STYLE + SHEET + SAMECHAR + HERO +
    "Animation key pose sheet: five full-body poses in a row, three-quarter front view, performing a two-handed overhead strike with a massive obsidian "
    "greatsword: 1) blade resting on the shoulder, weight on the back foot; 2) hips and shoulders lift the blade overhead, the blade lagging behind; "
    "3) the blade falling, body dropping; 4) impact, blade tip at the ground in front, knees bent, both hands on the long grip; 5) heavy recovery, "
    "pulling the blade back. Mass leads, blade arrives late.", [HEROSHEET])
add("an-03-cift-hancer-makas", "animasyon", "Cift Hancer 'makas' key pose'lari", "Art Bible 9.2",
    STYLE + SHEET + SAMECHAR + HERO +
    "Animation key pose sheet: five full-body poses in a row, three-quarter front view, dual dagger 'scissor' attack: low forward-loaded stance with arms "
    "open; right dagger cuts right-to-left while the left dagger opens the opposite way; arms crossed at impact; arms open again; return to the low "
    "stance. The two blades always move in opposite directions.", [HEROSHEET])
add("an-04-savunma-pozlari", "animasyon", "Parry, Clash, Dash, Kanli Kabul duruslari", "Art Bible 9.4",
    STYLE + SHEET + SAMECHAR + HERO +
    "Pose sheet with four separate full-body action poses of the same character, three-quarter front view: 1) parry: blade raised perpendicular to an "
    "incoming strike, body pressing forward not leaning back; 2) blade clash: two swords locked, body braced and pushing, an opponent's blade entering "
    "from the edge of the frame; 3) dash: body displaced forward in one frame, coat and scarf left behind as frozen trailing shapes; 4) 'blood "
    "acceptance': not blocking, the body leaning into the hit with one arm opened wide, accepting it.", [HEROSHEET])

# --- VFX ---------------------------------------------------------------------
add("vf-01-savunma-vfx", "vfx", "Parry muhur halkasi, Clash kirik cizgisi, Dash kare izi, Kanli Kabul", "Art Bible 10",
    STYLE +
    "VFX reference board on a dark background, four separate effect studies in a 2 by 2 grid, each centered: 1) parry: a thin cyan ring closing inward "
    "around a contact point with a few pale gold sparks, like a seal snapping shut; 2) clash: a vertical jagged fracture line where violet and a second "
    "color collide, with violet/cyan chromatic split on both sides; 3) dash: two or three frozen cyan ghost copies of a running figure left behind as "
    "rectangular frame echoes; 4) blood acceptance: a dark wine-colored ring collapsing inward then a burst of violet light outward, no gold. "
    "Flat graphic shapes, readable, no smoke clouds, no fire. No text.")
add("vf-02-glitch-olcekleri", "vfx", "Glitch uc boyu: mikro, orta, buyuk", "Art Bible 10 glitch kurali",
    STYLE + REFNOTE +
    "Three panels side by side showing the same combat moment (a swordsman striking an armored enemy on a dark stone floor, high-angle game camera) with "
    "three scales of digital glitch: left 'micro': distortion only on the weapon and the target, a few displaced horizontal slices; middle 'medium': "
    "a local region around the contact point is offset in horizontal bands with violet/cyan chromatic aberration; right 'large': the whole frame is "
    "sliced into displaced bands with strong chromatic split and small rectangular fragments, but the characters remain readable. No text.", [C05])
add("vf-03-arena-tempo", "vfx", "Arena T0'dan T3'e: muhurluden kiriga", "Art Bible 3.2 Tempo tablosu, 7.2",
    STYLE + REFNOTE +
    "Two panels side by side, the same combat arena seen from the same high-angle game camera. Left 'calm': intact dark stone floor with faint pale gold "
    "inlay circles, balustrades whole, sky quiet. Right 'peak tempo': the same arena with the gold inlay circles lit violet, edge stones lifted and "
    "floating, the outer rim of the floor broken away into hovering shards, and a dark tear in the sky filled with stars. The center of the floor stays "
    "clear and readable in both. No characters, no text.", [C05])

plan = {
    "ceilingUsd": 7.5,
    "defaults": {"model": "gpt-image-2.6-sunburst", "quality": "high", "size": "1536x1024",
                 "outputFormat": "png", "background": "auto", "moderation": "auto"},
    "items": items,
}
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with io.open(OUT, "w", encoding="utf-8") as fh:
    fh.write(json.dumps(plan, ensure_ascii=False, indent=2))
print(len(items), "oge;", sum(len(i["refs"]) for i in items), "referans girdisi;", dict(Counter(i["category"] for i in items)))
print(OUT)
