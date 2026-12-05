# Hat 3F: boss verisini senaryolara baglar (yazi-masasi-2.md bolum 4). Tekrar calistirilabilir (ayni sonucu verir).
# Unity'yi acmadan YAML'i duzenler: ad, senaryo turu (v3Script), repikler (v3Lines), faz listesi (v3Phases) ve arena.
# Kullanim: py -3 Tools/Balance/bosslar_uygula.py   (depo kokunden)
import json, os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
P = os.path.join(ROOT, "Assets", "_Project", "ScriptableObjects")


def q(s):
    return json.dumps(s, ensure_ascii=True)


CRLF = {}


def read(p):
    with open(p, encoding="utf-8", newline="") as f:
        s = f.read()
    CRLF[p] = "\r\n" in s
    return s.replace("\r\n", "\n")


def write(p, s):
    if CRLF.get(p):
        s = s.replace("\n", "\r\n")
    with open(p, "w", encoding="utf-8", newline="") as f:
        f.write(s)


def set_scalar(s, key, value):
    pat = re.compile(r"(\n  " + re.escape(key) + r": )([^\n]*)")
    if not pat.search(s):
        raise SystemExit("alan yok: " + key)
    return pat.sub(lambda m: m.group(1) + value, s, count=1)


def strip_block(s, key):
    """Ust duzey 'key:' blogunu (alt satirlariyla) siler."""
    m = re.search(r"\n  " + re.escape(key) + r":[^\n]*(\n(  [ -][^\n]*))*", s)
    return s[: m.start()] + s[m.end():] if m else s


def set_block(s, key, body):
    s = strip_block(s, key)
    if not s.endswith("\n"):
        s += "\n"
    return s + "  " + key + ":" + body + "\n"


def lines_yaml(lines):
    if not lines:
        return " []"
    out = ""
    for k, t in lines:
        out += "\n  - key: " + k + "\n    text: " + q(t)
    return out


def profile(name, display, kind, lines):
    p = os.path.join(P, "Bosses", name + ".asset")
    s = read(p)
    s = set_scalar(s, "displayName", q(display))
    s = set_block(s, "v3Script", " " + str(kind))
    s = set_block(s, "v3Lines", lines_yaml(lines))
    write(p, s)
    print("profil:", name, "senaryo", kind)


def enemy(path, display):
    p = os.path.join(P, "Enemies", path + ".asset")
    s = read(p)
    s = set_scalar(s, "enemyName", q(display))
    write(p, s)
    print("dusman:", path)


KEEPER = [
    ("giris", "Daha do\u011fmad\u0131n. Geri d\u00f6n."),
    ("alan", "Bu saniye senin de\u011fil."),
    ("donma", "Dur."),
    ("olum", "Saniye... kapanm\u0131yor."),
]


def main():
    profile("Boss_YerTutucu_IlkBuyukBoss", "Saniye Bek\u00e7isi", 1, KEEPER)
    enemy("YerTutucu/Enemy_YerTutucu_IlkBuyukBoss", "Saniye Bek\u00e7isi")


# ── Asama 3: ebeveynler (uc faz, arena, satirlar), silahlar, form zinciri ──
import uuid

GUID_NS = uuid.UUID("5b2f7a1e-3f0c-4d7e-9a61-0b3f5f1a3f00")


def guid_for(name):
    return uuid.uuid5(GUID_NS, name).hex


def move(type_, weight=1.0, minR=0.0, maxR=99.0, recovery=0.6, cd=0.0, windup=0.6, count=3, radius=2.5, dmg=1.0, duration=1.2, heavy=0):
    return dict(type=type_, weight=weight, minRange=minR, maxRange=maxR, recovery=recovery, moveCooldown=cd, windup=windup,
                count=count, radius=radius, damageMultiplier=dmg, duration=duration, heavy=heavy)


def num(v):
    return ("%g" % v) if isinstance(v, float) else str(v)


def moves_yaml(moves, ind):
    out = ""
    for m in moves:
        first = True
        for k in ["type", "weight", "minRange", "maxRange", "recovery", "moveCooldown", "windup", "count", "radius",
                  "damageMultiplier", "duration", "summon", "heavy"]:
            v = m.get("summon", "{fileID: 0}") if k == "summon" else num(m[k])
            out += "\n" + ind + ("- " if first else "  ") + k + ": " + v
            first = False
    return out


def parse_moves(s, key):
    m = re.search(r"\n  " + key + r":\n((?:  [- ][^\n]*\n)*)", s)
    res = []
    if not m:
        return res
    cur = None
    for ln in m.group(1).splitlines():
        t = ln.strip()
        if t.startswith("- "):
            cur = {}
            res.append(cur)
            t = t[2:]
        k, _, v = t.partition(": ")
        if cur is None:
            continue
        if k == "summon":
            cur[k] = v  # cagirma referansi oldugu gibi tasinir
            continue
        cur[k] = float(v) if "." in v else int(v)
    for c in res:
        c.setdefault("heavy", 0)
    return res


def phases_yaml(phases):
    out = ""
    for ph in phases:
        out += "\n  - name: " + q(ph["name"])
        out += "\n    trigger: 0\n    value: 0\n    healthBelow: " + num(ph["below"])
        out += "\n    moves:" + moves_yaml(ph["moves"], "    ")
        out += "\n    cooldownMultiplier: " + num(ph.get("cd", 1.0))
        out += "\n    keepsDistance: 0\n    openWindowScale: 1"
        out += "\n    line: " + q(ph.get("line", ""))
        out += "\n    arena: " + ph.get("arena", "")
    return out


def parent(name, kind, lines, phase2, phase3, arenas, names):
    pth = os.path.join(P, "Bosses", name + ".asset")
    s = read(pth)
    s = strip_block(s, "v3Phases")
    p1 = parse_moves(s, "phase1Moves")
    phases = [
        dict(name=names[0], below=0.0, moves=p1, arena=""),
        dict(name=names[1], below=0.66, moves=phase2, arena=arenas[0], cd=0.85),
        dict(name=names[2], below=0.36, moves=phase3, arena=arenas[1]),
    ]
    s = set_block(s, "v3Script", " " + str(kind))
    s = set_block(s, "v3Lines", lines_yaml(lines))
    s = set_block(s, "v3Phases", phases_yaml(phases))
    write(pth, s)
    print("profil:", name, "senaryo", kind, "uc faz")


# Tur sayilari: BossMoveType (0 combo, 1 dash, 4 ground_slam, 5 leap, 8 delayed, 9 chain, 11 shadow_dash)
HEROINE_F2 = [move(0, 2.0, 0, 2.6, 0.55, 0, 0.55, 2, 2.5, 0.9), move(4, 1.2, 0, 3.0, 0.8, 3.5, 0.8, 1, 2.8, 1.0),
              move(8, 1.0, 0, 3.0, 0.7, 4.0, 0.7, 1, 2.5, 1.0), move(1, 0.6, 3.0, 12.0, 0.7, 5.0, 0.6, 1, 2.5, 1.0)]
HEROINE_F3 = [move(1, 1, 0, 99, 0.45, 0, 0.5, 1, 2.5, 1.0), move(5, 1, 0, 99, 0.45, 0, 0.55, 1, 1.8, 1.0),
              move(11, 1, 0, 99, 0.45, 0, 0.5, 1, 2.5, 1.0), move(9, 1, 0, 99, 0.5, 0, 0.45, 3, 2.5, 1.0),
              move(8, 1, 0, 99, 0.5, 0, 0.6, 1, 2.5, 1.0), move(4, 1, 0, 99, 0.6, 0, 0.8, 1, 6.5, 1.1, heavy=1)]
DK_F2 = [move(0, 2.0, 0, 2.8, 0.7, 0, 0.7, 3, 2.5, 1.0), move(4, 1.5, 0, 3.2, 0.9, 4.0, 0.9, 1, 3.0, 1.2, heavy=1),
         move(9, 1.5, 0, 2.8, 0.7, 3.0, 0.6, 3, 2.5, 1.0), move(5, 1.0, 3.0, 12.0, 0.9, 6.0, 0.9, 1, 2.6, 1.2, heavy=1)]
DK_F3 = [move(4, 1, 0, 99, 1.1, 0, 1.0, 1, 3.5, 1.4, heavy=1), move(0, 1, 0, 99, 0.9, 0, 0.8, 1, 2.5, 1.5, heavy=1),
         move(9, 1, 0, 99, 1.0, 0, 0.7, 2, 2.5, 1.3, heavy=1), move(5, 1, 0, 99, 1.1, 0, 1.0, 1, 3.2, 1.5, heavy=1)]

HEROINE_LINES = [("saniye", "Seni kimsenin silah\u0131 olma diye ka\u00e7\u0131rd\u0131m.")]
DK_LINES = [("saniye", "Halk\u0131m i\u00e7in. Senin i\u00e7in bile.")]


def weapon(src, name, weapon_name, display, desc):
    srcp = os.path.join(P, "Weapons", src + ".asset")
    dst_dir = os.path.join(P, "Weapons", "Ebeveyn")
    os.makedirs(dst_dir, exist_ok=True)
    folder_meta = dst_dir + ".meta"
    if not os.path.exists(folder_meta):
        with open(folder_meta, "w", encoding="utf-8", newline="\n") as f:
            f.write("fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid_for("Weapons/Ebeveyn"))
    s = read(srcp)
    s = set_scalar(s, "m_Name", name)
    s = set_scalar(s, "weaponName", q(weapon_name))
    s = set_scalar(s, "displayNameTr", q(display))
    s = set_scalar(s, "description", q(desc))
    dst = os.path.join(dst_dir, name + ".asset")
    CRLF[dst] = CRLF.get(srcp, False)
    write(dst, s)
    g = guid_for("weapon/" + name)
    with open(dst + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write("fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % g)
    print("silah:", name)
    return g


def script_guid(cs):
    with open(os.path.join(ROOT, "Assets", "_Project", "Scripts", "Enemy", "Bosses", cs + ".meta"), encoding="utf-8") as f:
        return re.search(r"guid: ([0-9a-f]{32})", f.read()).group(1)


def so_asset(path, script, name, body):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    folder = os.path.dirname(path)
    if not os.path.exists(folder + ".meta"):
        with open(folder + ".meta", "w", encoding="utf-8", newline="\n") as f:
            f.write("fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid_for("folder/" + os.path.relpath(folder, ROOT).replace("\\", "/")))
    head = ("%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n"
            "  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
            "  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n"
            "  m_Script: {fileID: 11500000, guid: %s, type: 3}\n  m_Name: %s\n  m_EditorClassIdentifier: Assembly-CSharp::%s\n") % (script_guid(script + ".cs"), name, script)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(head + body)
    if not os.path.exists(path + ".meta"):
        with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
            f.write("fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid_for("asset/" + name))
    print("varlik:", os.path.relpath(path, ROOT))


ANCHORS = {"Door": 0, "Window": 1, "Cradle": 2, "Bed": 3, "MidwifeHands": 4}
FORMS = [  # ay, hamle, capa, darbe, yanki capasi (yoksa None), cumle
    (1, "dash", "Bed", 1, None, "\u0130lk ay seni bilmiyordum. Yaln\u0131z yoruluyordum."),
    (2, "leap", "Window", 1, None, "\u0130kinci ay sabahlar\u0131 k\u0131l\u0131c\u0131m\u0131 tutamad\u0131m."),
    (3, "shadow_dash", "Door", 1, None, "\u00dc\u00e7\u00fcnc\u00fc ay kimseye s\u00f6ylemedim. Ona bile."),
    (4, "chain", "Cradle", 1, None, "D\u00f6rd\u00fcnc\u00fc ay k\u0131p\u0131rdad\u0131n. Sava\u015f masas\u0131nda g\u00fcld\u00fcm."),
    (5, "delayed", "MidwifeHands", 1, None, "Be\u015finci ay sana ad arad\u0131m... hepsi silah ad\u0131yd\u0131."),
    (6, "ground_slam", "Bed", 1, None, "Alt\u0131nc\u0131 ay z\u0131rh\u0131m kapanmad\u0131. Ben de \u00e7\u0131kard\u0131m."),
    (7, "dash", "Door", 1, "Window", "Yedinci ay \u00f6\u011frendim: ikisi de seni istiyordu."),
    (8, "leap", "Window", 4, None, "Sekizinci ay... ka\u00e7acak yer arad\u0131m. Senin i\u00e7in. Senin i\u00e7in!"),
]


def form_chain():
    body = "  forms:"
    for month, mv, anchor, strikes, echo, line in FORMS:
        body += "\n  - month: %d\n    move: %s\n    anchor: %d\n    strikes: %d\n    strikeGap: 0.45\n    hasEcho: %d\n    echoAnchor: %d\n    echoDelay: 0.3\n    line: %s" % (
            month, mv, ANCHORS[anchor], strikes, 1 if echo else 0, ANCHORS[echo or "Window"], q(line))
    so_asset(os.path.join(ROOT, "Assets", "_Project", "Resources", "Bosses", "HeroineFormChain.asset"), "HeroineFormChainSO", "HeroineFormChain", body + "\n")


def parent_weapons():
    ak_v = weapon("Generated/Weapon_Gen_sword_fay_hatti", "Weapon_Ebeveyn_AnneninKilici_Verilen", "Annenin Kilici (Verilen)",
                  "Annenin K\u0131l\u0131c\u0131", "Heroine'in k\u0131l\u0131c\u0131. Kabzas\u0131na boh\u00e7an\u0131n \u0131\u015f\u0131k \u015feridi sar\u0131l\u0131. \"Al. Art\u0131k senin.\"")
    ak_a = weapon("Generated/Weapon_Gen_sword_fay_hatti", "Weapon_Ebeveyn_AnneninKilici_Alinan", "Annenin Kilici (Alinan)",
                  "Annenin K\u0131l\u0131c\u0131", "Heroine'in k\u0131l\u0131c\u0131. Kabzas\u0131nda \u015ferit yok; c\u00fcmlesi yar\u0131m kald\u0131.")
    bb_v = weapon("GeneratedV2/Weapon_Gen_warhammer_coken_yildiz", "Weapon_Ebeveyn_BabaninBoynuzu_Verilen", "Babanin Boynuzu (Verilen)",
                  "Baban\u0131n Boynuzu", "Demon King'in kendi k\u0131rd\u0131\u011f\u0131 boynuz. Kendisi uzatt\u0131: \"Y\u00fck\u00fc b\u0131rakmay\u0131 bilmiyordum. Sen bil.\"")
    bb_a = weapon("GeneratedV2/Weapon_Gen_warhammer_coken_yildiz", "Weapon_Ebeveyn_BabaninBoynuzu_Alinan", "Babanin Boynuzu (Alinan)",
                  "Baban\u0131n Boynuzu", "Demon King'in kendi k\u0131rd\u0131\u011f\u0131 boynuz. Yar\u0131\u011f\u0131n k\u0131y\u0131s\u0131ndan sen ald\u0131n.")
    body = "  entries:"
    for id_, gv, ga in (("AnneninKilici", ak_v, ak_a), ("BabaninBoynuzu", bb_v, bb_a)):
        body += "\n  - id: %s\n    given: {fileID: 11400000, guid: %s, type: 2}\n    taken: {fileID: 11400000, guid: %s, type: 2}" % (id_, gv, ga)
    so_asset(os.path.join(ROOT, "Assets", "_Project", "Resources", "Bosses", "ParentWeapons.asset"), "ParentWeaponSetSO", "ParentWeapons", body + "\n")


def main3():
    parent("Boss_Heroine", 4, HEROINE_LINES, HEROINE_F2, HEROINE_F3, ("boss_taht_salonu", "boss_durmus_zaman"),
           ("Saray avlusu", "Ka\u00e7\u0131\u015f koridoru", "Dokuz Ay"))
    parent("Boss_DemonKing", 5, DK_LINES, DK_F2, DK_F3, ("boss_saray_avlusu", "boss_durmus_zaman"),
           ("Taht salonu", "Saniyede donmu\u015f halk", "Be\u015f Y\u00fck"))
    form_chain()
    parent_weapons()


# ── Asama 4: rota boss'lari (iki faz, kendi senaryolari) ──
# Komutan: faz 1 dovusmez (emir = kendi dibine bayrak vurusu, kisa savunma kombosu, cagirma, gard); faz 2 kisa yakin dovus.
# Sovalye: cember; disarida mesafeli (yelpaze, yer dalgasi, kalkan firlatma), iceride hizli ve olumcul (zincir, kombo, gard).
COMMANDER_F1 = [
    move(0, 1, 0, 99, 0.7, 0, 0.55, 2, 2.5, 0.9),                 # combo: kisa savunma kombosu
    move(4, 1, 0, 99, 0.6, 0, 1.1, 1, 2.2, 0.8),                  # ground_slam: emir (bayrak vurusu)
    move(7, 1, 0, 99, 0.4, 4.0, 0.6, 3, 2.5, 1.0),                # guard
]
COMMANDER_F2 = [
    move(0, 2, 0, 2.8, 0.9, 0, 0.75, 3, 2.5, 1.0, heavy=1),       # Demon King kombosu, disiplinli
    move(4, 1.2, 0, 3.2, 1.0, 4.0, 0.95, 1, 3.0, 1.1, heavy=1),   # kizil yer vurusu
    move(9, 1.5, 0, 3.0, 0.8, 3.0, 0.65, 3, 2.5, 1.0),            # zincir
    move(7, 1, 0, 99, 0.5, 5.0, 0.6, 3, 2.5, 1.0),                # gard
]
KNIGHT_F = [
    move(3, 1, 0, 99, 0.6, 0, 0.7, 3, 2.5, 1.0),                  # fan: mermi yelpazesi
    move(4, 1, 0, 99, 0.8, 0, 0.9, 1, 5.5, 1.0),                  # ground_slam: yer dalgasi (cemberin disina tasar)
    move(3, 1, 0, 99, 0.6, 0, 0.6, 1, 2.5, 1.3),                  # fan#2: kalkan firlatma (tek, agir)
    move(9, 1, 0, 99, 0.45, 0, 0.35, 2, 2.5, 1.4),                # chain: kisa ve olumcul
    move(0, 1, 0, 99, 0.5, 0, 0.4, 2, 2.5, 1.3),                  # combo
    move(7, 1, 0, 99, 0.4, 0, 0.5, 3, 2.5, 1.0),                  # guard ve karsilik
]


def route_boss(name, enemy_path, display, kind, intro, phase_line, death, phases):
    pth = os.path.join(P, "Bosses", name + ".asset")
    s = read(pth)
    s = set_scalar(s, "displayName", q(display))
    s = set_scalar(s, "introLine", q(intro))
    s = set_scalar(s, "deathLine", q(death))
    s = set_block(s, "v3Script", " " + str(kind))
    s = set_block(s, "v3Lines", lines_yaml([]))
    s = set_block(s, "v3Phases", phases_yaml(phases))
    write(pth, s)
    enemy(enemy_path, display)
    print("profil:", name, "senaryo", kind, len(phases), "faz")


def main4():
    pth = os.path.join(P, "Bosses", "Boss_YerTutucu_RotaKomutan.asset")
    summons = [m for m in parse_moves(read(pth), "phase1Moves") if m["type"] == 6]
    if len(summons) < 2:
        raise SystemExit("Komutan'in iki asker cagirmasi yok")
    for m in summons:
        m.update(minRange=0, maxRange=99)
    route_boss("Boss_YerTutucu_RotaKomutan", "YerTutucu/Enemy_YerTutucu_RotaKomutan", "Kral\u0131n Komutan\u0131", 2,
               "Saflar! Emir bende.", "Muhaf\u0131z! Bana!", "Emri ben yazmad\u0131m... yaln\u0131z okudum.",
               [dict(name="Emir zinciri", below=0.0, moves=COMMANDER_F1 + summons[:2], arena=""),
                dict(name="Muhaf\u0131z", below=0.5, moves=COMMANDER_F2, arena="", line="Muhaf\u0131z! Bana!")])
    route_boss("Boss_YerTutucu_RotaSovalye", "YerTutucu/Enemy_YerTutucu_RotaSovalye", "Heroine'in \u015e\u00f6valyesi", 3,
               "Bu kap\u0131dan kimse ge\u00e7medi.", "Kap\u0131 daral\u0131yor.", "Kap\u0131y\u0131... h\u00e2l\u00e2 tutuyor mu?",
               [dict(name="\u00c7ember", below=0.0, moves=KNIGHT_F, arena=""),
                dict(name="Kap\u0131", below=0.5, moves=KNIGHT_F, arena="", cd=0.85, line="Kap\u0131 daral\u0131yor.")])
    # Kendi govdeleri (gorunum katalogu: boss_commander, boss_knight) geldi: odunc govde bagi kalkar.
    for e in ("Enemy_YerTutucu_RotaKomutan", "Enemy_YerTutucu_RotaSovalye"):
        ep = os.path.join(P, "Enemies", "YerTutucu", e + ".asset")
        t = read(ep)
        t2 = re.sub(r"(?m)^  bodyStandIn: .*$", "  bodyStandIn: {fileID: 0}", t)
        if t2 != t:
            write(ep, t2)
            print("odunc govde kalkti:", e)


if __name__ == "__main__":
    main()
    main3()
    main4()
