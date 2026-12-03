"""Environment Factory tek giris noktasi (sistem Python'u). Blender adimlari slot.py uzerinden gecer.

  py -3 -B env_factory.py textures [ad ...]            ortak dokular
  py -3 -B env_factory.py kit [Modul,Modul]            moduller + manifest; liste verilirse yalniz onlarin FBX'i yazilir
  py -3 -B env_factory.py room <niyet.json> [Inlay]    (parca verilirse yalniz onun FBX'i yazilir) yerlesim + makro + zemin/kakma/catlak
  py -3 -B env_factory.py preview <niyet.json> [gorus,gorus|all] [genislik]
  py -3 -B env_factory.py gallery
  py -3 -B env_factory.py compare <niyet.json>         05 ile yan yana (tam kaynak satiriyla etiketli)
  py -3 -B env_factory.py check <niyet.json>           sozlesme denetimi
  py -3 -B env_factory.py all <niyet.json>
  py -3 -B env_factory.py release                      hazirlik kopyasindan (TB_ENV_KIT_DIR) canli kite tek seferde tasir
"""
import math
import os
import subprocess
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import env_common as ec  # noqa: E402
import env_layout  # noqa: E402
import env_slabs as es  # noqa: E402

OUT = ec.WORK + "/prev"
BLENDER = os.environ.get("TB_BLENDER", "D:/SteamLibrary/steamapps/common/Blender/blender.exe")


def blender(script, *args):
    env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1")
    cmd = [sys.executable, "-B", ec.STUDIO + "/slot.py", "blender", "--", BLENDER, "-b", "--factory-startup",
           "--python-exit-code", "3", "--python", ec.HERE.replace("\\", "/") + "/" + script, "--", *map(str, args)]
    p = subprocess.run(cmd, env=env, capture_output=True, text=True, encoding="utf-8", errors="replace")
    res = [ln for ln in p.stdout.splitlines() if ln.startswith("TB_RESULT")]
    if p.returncode or not res:
        print("\n".join((p.stdout + p.stderr).splitlines()[-25:]))
        raise SystemExit("Blender adimi basarisiz: %s %s (kod %d)" % (script, args[0], p.returncode))
    print(res[-1])


def py(script, *args):
    subprocess.run([sys.executable, "-B", ec.HERE + "/" + script, *args], check=True)


def layout_path(spec_path):
    spec = ec.read_json(spec_path)
    return "%s/%s.layout.json" % (env_layout.out_dir(spec), spec["scene"])


def room(spec, *parts):
    py("env_layout.py", spec)
    lp = layout_path(spec)
    py("env_textures.py", "--macro", lp)
    blender("env_kit.py", "room", lp, *parts)


def publish(prefix):
    """Calisma klasorundeki PNG'leri belge klasorune JPEG olarak yazar (depo sismesin)."""
    from PIL import Image
    os.makedirs(ec.PREVIEW_DIR, exist_ok=True)
    for f in sorted(os.listdir(OUT)):
        if f.startswith(prefix) and f.endswith(".png"):
            Image.open(OUT + "/" + f).convert("RGB").save("%s/%sjpg" % (ec.PREVIEW_DIR, f[:-3]), quality=90)


def compare(spec):
    from PIL import Image, ImageDraw
    scene = ec.read_json(spec)["scene"]
    ref = Image.open(ec.REPO + "/Docs/ArtBible/AstralFracture/05_normal_combat.png").convert("RGB")
    h = 720
    ref = ref.resize((round(ref.width * h / ref.height), h), Image.LANCZOS)
    for v in ("revak_40", "revak_35"):
        p = "%s/blender_%s_%s.png" % (OUT, scene, v)
        if not os.path.exists(p):
            continue
        im = Image.open(p).convert("RGB")
        im = im.resize((round(im.width * h / im.height), h), Image.LANCZOS)
        out = Image.new("RGB", (ref.width + im.width + 8, h + 30), (12, 12, 16))
        out.paste(ref, (0, 30))
        out.paste(im, (ref.width + 8, 30))
        d = ImageDraw.Draw(out)
        d.text((8, 8), "REFERANS: 05_normal_combat.png (yapay gorsel konsept, motor ciktisi degil)", fill=(230, 230, 240))
        d.text((ref.width + 16, 8), "BLENDER EEVEE onizleme: %s %s (Unity ciktisi degil)" % (scene, v), fill=(230, 230, 240))
        q = "%s/blender_karsilastirma_05_%s.jpg" % (ec.PREVIEW_DIR, v)
        out.save(q, quality=90)
        print(q)


def release():
    """Hazirlik kopyasinda degisen dosyalari canli kite tasir. JSON'lar en son ve atomik yazilir."""
    import filecmp
    import shutil
    src, dst = ec.KIT_DIR, ec.LIVE_DIR
    if os.path.normpath(src) == os.path.normpath(dst):
        raise SystemExit("TB_ENV_KIT_DIR hazirlik kopyasini gostermeli")
    files = [os.path.relpath(os.path.join(d, f), src).replace("\\", "/") for d, _, fs in os.walk(src) for f in fs]
    files = [f for f in files if not f.endswith((".meta", ".tmp"))]
    changed = [f for f in files if not os.path.exists(dst + "/" + f) or not filecmp.cmp(src + "/" + f, dst + "/" + f, False)]
    for f in sorted(changed, key=lambda f: (f.endswith(".layout.json"), f.endswith(".json"), f)):
        os.makedirs(os.path.dirname(dst + "/" + f), exist_ok=True)
        shutil.copyfile(src + "/" + f, dst + "/" + f + ".tmp")
        os.replace(dst + "/" + f + ".tmp", dst + "/" + f)
        print("  " + f)
    print("tasinan dosya: %d" % len(changed))


def occlusion(L, mods):
    """On taraftaki oge en alcak acida (30 derece) yurunebilir alani ortmemeli (sinir kutusu yaklasimi)."""
    walk, hd, bad = L["arena"]["walkable"], L["arena"]["depth"] / 2, []

    def in_walk(px, pz):
        return all((q[0] - p[0]) * (pz - p[1]) - (q[1] - p[1]) * (px - p[0]) > 0 for p, q in zip(walk, walk[1:] + walk[:1]))
    for it in L["instances"]:
        m, (x, y, z), s = mods.get(it["module"]), it["pos"], it["scale"]
        if not m or z > -hd / 2 or it["group"] not in ("crystals", "frame", "cliff", "edge_se", "edge_sw"):
            continue
        top = y + m["boundsMax"][1] * s[1]
        if it["group"].startswith("edge_"):
            if top > 1.1:
                bad.append("on capraz kenar 1.1 m ustu: %s %.2f m" % (it["module"], top))
            continue
        if top <= 1.1:                        # alcak korkulukla ayni sinir
            continue
        c, sn = math.cos(math.radians(it["rot"][1])), math.sin(math.radians(it["rot"][1]))
        hit = False
        for fx in (0, .25, .5, .75, 1):
            for fz in (0, .5, 1):             # yukseklik merkezde tam, kenarda yarim sayilir
                lx = (m["boundsMin"][0] * (1 - fx) + m["boundsMax"][0] * fx) * s[0]
                lz = (m["boundsMin"][2] * (1 - fz) + m["boundsMax"][2] * fz) * s[2]
                h = top * (1 - max(abs(fx - .5), abs(fz - .5)))
                hit |= in_walk(x + c * lx + sn * lz, z - sn * lx + c * lz + h / math.tan(math.radians(30)))
        if hit:
            bad.append("yurunebilir alani ortuyor: %s @ %s" % (it["module"], it["pos"]))
    return bad


def check(spec):
    lp = layout_path(spec)
    L = ec.read_json(lp)
    base = os.path.dirname(lp)
    man = ec.read_json("%s/%s.env.json" % (ec.KIT_DIR, ec.KIT))
    mods = {m["name"]: m for m in man["modules"]}
    bad = []
    room_mods = {"%s_%s" % (k, L["scene"]) for k in ("Floor", "Inlay", "Cracks", "Details")}
    slots = {m["slot"] for m in man["materials"]}
    for m in man["modules"]:
        if not os.path.exists(ec.KIT_DIR + "/" + m["fbx"]):
            bad.append("FBX yok: " + m["fbx"])
        bad += ["tanimsiz malzeme %s (%s)" % (s, m["name"]) for s in m["materials"] if s not in slots]
        if not any(t.startswith("room:") for t in m["tags"]) and m["tris"] > 6000:
            bad.append("ucgen butcesi: %s %d" % (m["name"], m["tris"]))
    for m in man["materials"]:
        bad += ["doku yok: " + t for t in m["textures"].values() if not os.path.exists(ec.KIT_DIR + "/" + t)]
    if not os.path.exists(base + "/" + L["floor"]["macro"]):
        bad.append("makro yok")
    tris = draws = 0
    batches = set()
    hd = L["arena"]["depth"] / 2
    front = 0.0
    for it in L["instances"]:
        m = mods.get(it["module"])
        if not m:
            if it["module"] not in room_mods:
                bad.append("modul yok: " + it["module"])
            continue
        tris += m["tris"]
        draws += len(m["materials"])
        batches |= {(it["module"], s) for s in m["materials"]}
        x, y, z = it["pos"]
        if z < -hd + 1 and it["group"] not in ("frame", "trees", "far", "float", "bastion") and it["module"][:7] != "Crystal":
            top = y + m["boundsMax"][1] * it["scale"][1]
            front = max(front, top)
            if top > 1.1:
                bad.append("on kenar 1.1 m ustu: %s %.2f m @ %s" % (it["module"], top, it["pos"]))
    bad += occlusion(L, mods)
    sea = L["atmosphere"]["sky"]["y"]
    for f in L["fogCards"]:
        low = f["pos"][1] - f["size"][1] / 2 * abs(math.cos(math.radians(f["rot"][0])))
        if f["kind"] == "mist" and low < sea + 1.5:
            bad.append("sis karti bulut denizini kesiyor: %s" % f["pos"])
    bad += ["yerlesim uyarisi: " + w for w in L["warnings"]]
    local = [k for k in L["lights"] if k["type"] != "directional"]
    if len(local) > 10:
        bad.append("yerel isik > 10")
    cap = ec.read_json(spec).get("maxTris", 500000)
    if tris > cap:
        bad.append("ucgen butcesi asildi: %d > %d" % (tris, cap))
    if L["floor"].get("channels"):
        c = L["floor"]["channels"]
        bad += ["kanal haritasi yok: " + c[k] for k in ("texture", "textureSmall") if not os.path.exists(base + "/" + c[k])]
        # arenaRing yoksa (Hub) kol halkasi yoktur: armsEnd 1 kalir, yalniz kaynak halka siniri denetlenir.
        arms_ok = c["spireRingEnd"] < c["armsEnd"] < 1 if L["floor"].get("arenaRing") is not None else c["armsEnd"] == 1
        if not (0 < c["spireRingEnd"] < 1 and arms_ok):
            bad.append("kanal sirasi bozuk: %s" % c)
    det = mods.get("Details_" + L["scene"])
    if det and det["boundsMax"][1] > es.DETAIL_TOP + 1e-4:
        bad.append("zemin ayrintisi cok yuksek: %.4f m" % det["boundsMax"][1])
    half_h = ec.FIT_DISTANCE * math.tan(math.radians(12))
    for m in man["modules"]:
        if "foreground" not in m["tags"]:
            continue
        lo, hi = m["boundsMin"], m["boundsMax"]
        inner, outer = (hi[0], -lo[0]) if m["corner"] == "left" else (-lo[0], hi[0])
        if inner > 1.0 or hi[1] > .75 or hi[2] - lo[2] > .4 or max(outer, -lo[1]) > .151:
            bad.append("on plan olcusu: %s %s..%s" % (m["name"], lo, hi))
        if m["silhouetteArea"] > .4:
            bad.append("on plan alani > 0.4 m2: %s %.3f" % (m["name"], m["silhouetteArea"]))
        if any(it["module"] == m["name"] for it in L["instances"]):
            bad.append("on plan parcasi sahneye konmus: " + m["name"])
    worst = {s: max([m["silhouetteArea"] for m in man["modules"] if m.get("corner") == s] or [0]) for s in ("left", "right")}
    frame = (2 * half_h) ** 2 * 1.6                    # 16:10, dar kadraj
    if sum(worst.values()) > .08 * frame:
        bad.append("on plan kadrajin %.1f%%'ini kapliyor" % (100 * sum(worst.values()) / frame))
    print("on plan en genis sol+sag: kadrajin %.1f%%'i (16:10)" % (100 * sum(worst.values()) / frame))
    print("%s: ornek %d, ucgen %d, alt-ag %d, benzersiz modul-malzeme %d, yerel isik %d, on kenar en yuksek %.2f m" %
          (L["scene"], len(L["instances"]), tris, draws, len(batches), len(local), front))
    total = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(ec.KIT_DIR) for f in fs)
    print("kit diski %.1f MB, modul %d" % (total / 1e6, len(mods)))
    for b in bad:
        print("  HATA: " + b)
    print("denetim: " + ("BASARISIZ (%d)" % len(bad) if bad else "temiz"))
    return not bad


def main():
    a = sys.argv[1:]
    if not a:
        print(__doc__)
        return 64
    cmd, rest = a[0], a[1:]
    if cmd == "textures":
        py("env_textures.py", *rest)
    elif cmd == "kit":
        blender("env_kit.py", "kit", *rest[:1])
    elif cmd == "release":
        release()
    elif cmd == "room":
        room(os.path.abspath(rest[0]), *rest[1:2])
    elif cmd == "preview":
        blender("env_preview.py", "scene", layout_path(rest[0]), OUT,
                rest[1] if len(rest) > 1 else "all", rest[2] if len(rest) > 2 else 1920)
        publish("blender_%s_" % ec.read_json(rest[0])["scene"])
    elif cmd == "gallery":
        blender("env_preview.py", "gallery", OUT)
        publish("blender_modul")
    elif cmd == "compare":
        compare(rest[0])
    elif cmd == "check":
        return 0 if check(rest[0]) else 1
    elif cmd == "all":
        spec = os.path.abspath(rest[0])
        py("env_textures.py")
        blender("env_kit.py", "kit")
        room(spec)
        blender("env_preview.py", "scene", layout_path(spec), OUT, "all", 1920)
        publish("blender_%s_" % ec.read_json(spec)["scene"])
        compare(spec)
        return 0 if check(spec) else 1
    else:
        print(__doc__)
        return 64
    return 0


if __name__ == "__main__":
    sys.exit(main())
