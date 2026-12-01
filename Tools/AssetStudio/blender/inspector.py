"""TempoBlade Asset Studio - Quality Inspector (Blender icinde calisir).

Uretilmis bir silahin .blend dosyasini ve <id>.weapon.json manifestini okur,
tb.inspect/1 denetim raporu yazar. Hicbir dosyayi degistirmez; .blend'i KAYDETMEZ.

Kullanim:
  blender -b --factory-startup SILAH.blend --python inspector.py -- \
      --kind weapon --manifest M.weapon.json --blend SILAH.blend --out rapor.json \
      [--compare DIGER.blend ...] [--compare-manifest DIGER.weapon.json ...] [--mask-dir DIR]

  --blend verilir ama Blender'a dosya olarak acilmamissa betik onu kendisi yukler.
  --compare birden cok kez verilebilir; her biri icin silueti IoU ile karsilastirir.

Denetim seviyeleri: "error" (gecmezse rapor ok=false), "warn" (raporda gorunur, isi durdurmaz),
"info" (yalniz olcum). Rapor ok = tum error seviyeli denetimler gecti.

V2 ekleri: oyun olceginde renksiz siluet ayirt edilebilirligi, iki pozda piksel genisligi, doku varligi / texel
yogunlugu / yuva-doku tutarliligi, koyu zeminde kontrast tahmini, ters yuz ve ters ada, gorsel-mekanik erisim farki.

Esikler SOZLESMELER.md bolum 2 ve AssetStudio gorev tanimindan gelir; asagidaki LIMITS tablosu tek yerdir.
"""
import json
import math
import os
import sys
import time

import bpy
import bmesh
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tb_common as tb  # noqa: E402

LIMITS = {
    "trisPerPart": 8000,           # V2 hedefi: silah <= 6-8 bin ucgen (v1: 1500)
    "trisPerWeapon": 8000,
    "materialSlots": 6,
    "frameTolerance": 0.005,       # m: manifest ile .blend cercevesi farki
    "reachTolerance": 0.01,        # m: BladeTip-Grip uzunlugu ile manifest reach farki
    "driftMin": 0.02,
    "driftMax": 0.35,
    "gripRadiusMin": 0.011,
    "gripRadiusMax": 0.02,
    "gripLengthOneHand": 0.11,
    "gripLengthTwoHand": 0.30,
    "handSpacingMin": 0.08,        # iki elli tutusta Grip ile GripOff arasi en az (avuc genisligi)
    "nonManifoldRatioWarn": 0.05,
    "degenerateArea": 1e-9,
    "silhouetteRes": 256,
    "silhouetteIoUDistinct": 0.72, # ayni turden iki silah icin IoU bunun ALTINDA olmali
    "pxPerUnit1080p": 79.4,        # arastirma 03 bolum 1.2: IsoStage, ekran merkezinde
    "minReadablePx": 3.0,
    "gamePitch": 35,               # derece; V2 sozlesmesi bolum 2'nin ana kamera profili
    "gameIoUDistinct": 0.62,       # oyun olceginde, Grip'e hizali, boya gore normalize edilmemis
    "mainOffIoU": 0.75,            # cift silahin iki bicagi (ayni kabza ve balcak ortak kutledir)
    "minBladePxFlat": 4.0,         # yatay savurusta (yuz yukari, egik) bicagin medyan piksel genisligi
    "normalBackfacingPerMille": 0.5,
    "texelMin": 450,               # px/m, alan agirlikli medyan
    "assumedIrradiance": 0.8,
    "darkFloorAlbedo": 0.012,      # dogrusal; koyu islak tas zemin
    "contrastWeapon": 3.0,
    "contrastShell": 1.5,
    "gripForward": [0.25, 1.0],    # m: darbe aninda Grip'in kalcadan one uzakligi (kol + adim)
}

REQUIRED_FRAMES = ["Grip", "BladeBase", "BladeTip", "EdgeRef"]


# ----------------------------------------------------------------------------
# Yardimcilar
# ----------------------------------------------------------------------------
class Report:
    def __init__(self, asset_id, kind):
        self.data = {"schema": "tb.inspect/1", "id": asset_id, "kind": kind, "checks": [], "ok": True,
                     "tool": "inspector.py", "blender": bpy.app.version_string,
                     "generatedAt": time.strftime("%Y-%m-%dT%H:%M:%S"), "limits": LIMITS}

    def check(self, name, ok, value=None, limit=None, note="", level="error", hint=None):
        c = {"name": name, "ok": bool(ok), "value": value, "limit": limit, "note": note, "level": level}
        if hint and not ok:
            c["hint"] = hint
        self.data["checks"].append(c)
        if level == "error" and not ok:
            self.data["ok"] = False
        return ok


def base_name(name):
    """'Grip.001' -> 'Grip' (ikinci parca ya da karsilastirma yuklemesi ad cakismasi)."""
    head, sep, tail = name.rpartition(".")
    return head if sep and tail.isdigit() else name


def r(v, n=4):
    return round(float(v), n)


def frames_of(mesh_obj):
    out = {}
    inv = mesh_obj.matrix_world.inverted()
    for o in bpy.data.objects:
        if o.parent == mesh_obj and o.type == 'EMPTY':
            out[base_name(o.name)] = inv @ o.matrix_world.translation
    return out


def mesh_by_name(name):
    obj = bpy.data.objects.get(name)
    if obj is not None and obj.type == 'MESH':
        return obj
    for o in bpy.data.objects:
        if o.type == 'MESH' and base_name(o.name) == name:
            return o
    return None


def load_blend_objects(path):
    """Baska bir .blend'deki nesneleri (kaydetmeden) bu oturuma ekler; eklenen mesh nesnelerini dondurur."""
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = list(src.objects)
    return [o for o in dst.objects if o is not None and o.type == 'MESH']


def triangles(obj):
    """Yerel uzayda ucgen listesi ve ucgen basina malzeme adi."""
    me = obj.data
    me.calc_loop_triangles()
    verts = [v.co.copy() for v in me.vertices]
    mats = [m.name if m else "" for m in me.materials]
    tris, tmat = [], []
    for lt in me.loop_triangles:
        tris.append(tuple(verts[i] for i in lt.vertices))
        tmat.append(base_name(mats[lt.material_index]) if lt.material_index < len(mats) else "")
    return tris, tmat


def tri_area(a, b, c):
    return (b - a).cross(c - a).length * 0.5


# ----------------------------------------------------------------------------
# Siluet: yuz gorunumu (X-Z duzlemi, +Y yuz normali) alfa maskesi
# ----------------------------------------------------------------------------
def silhouette_mask(tris, res):
    """Uzunluga gore normalize maske: z kapsami res-8 piksele oturur, x ekseni kabza ekseninde ortalanir."""
    import numpy as np
    zs = [p.z for t in tris for p in t]
    xs = [p.x for t in tris for p in t]
    zmin, zmax = min(zs), max(zs)
    xext = max(abs(min(xs)), abs(max(xs))) * 2
    span = max(zmax - zmin, xext, 1e-6)
    s = (res - 8) / span
    mask = np.zeros((res, res), dtype=bool)
    cx = res / 2.0
    for a, b, c in tris:
        P = [(cx + p.x * s, 4 + (p.z - zmin) * s) for p in (a, b, c)]
        x0 = max(0, int(math.floor(min(q[0] for q in P))))
        x1 = min(res - 1, int(math.ceil(max(q[0] for q in P))))
        y0 = max(0, int(math.floor(min(q[1] for q in P))))
        y1 = min(res - 1, int(math.ceil(max(q[1] for q in P))))
        if x1 < x0 or y1 < y0:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay), (bx, by), (qx, qy) = P
        d = (by - qy) * (ax - qx) + (qx - bx) * (ay - qy)
        if abs(d) < 1e-12:
            continue
        l1 = ((by - qy) * (gx - qx) + (qx - bx) * (gy - qy)) / d
        l2 = ((qy - ay) * (gx - qx) + (ax - qx) * (gy - qy)) / d
        l3 = 1 - l1 - l2
        inside = (l1 >= -1e-6) & (l2 >= -1e-6) & (l3 >= -1e-6)
        mask[y0:y1 + 1, x0:x1 + 1] |= inside
    return mask, {"scalePxPerM": r(s, 2), "zmin": r(zmin), "zmax": r(zmax)}


def save_mask(mask, path):
    import numpy as np
    h, w = mask.shape
    px = np.zeros((h, w, 4), dtype=np.float32)
    px[..., 0] = px[..., 1] = px[..., 2] = mask.astype(np.float32)
    px[..., 3] = 1.0
    img = bpy.data.images.new("tb_mask", width=w, height=h, alpha=True)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = path
    img.file_format = 'PNG'
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    img.save()
    bpy.data.images.remove(img)
    return path


def iou(m1, m2):
    inter = int((m1 & m2).sum())
    union = int((m1 | m2).sum())
    return inter / union if union else 0.0


def best_iou(m1, m2):
    """Ayna goruntusu de denenir (kenar yonu silahin kimligi degil, siluet karsilastirmasi icin)."""
    return max(iou(m1, m2), iou(m1, m2[:, ::-1]))


# ----------------------------------------------------------------------------
# Parca denetimi
# ----------------------------------------------------------------------------
def inspect_part(rep, obj, part, hands, mask_dir, asset_id):
    role = part.get("role", "main")
    p = role + "."
    me = obj.data
    metrics = {"object": obj.name}

    # 1) Ucgen butcesi
    tris_n = tb.tri_count(obj)
    metrics["tris"] = tris_n
    rep.check(p + "ucgen", tris_n <= LIMITS["trisPerPart"], tris_n, LIMITS["trisPerPart"],
              f"manifest: {part.get('tris')}",
              hint="Zincir/kafes/puskul adedini, grip.turns'u ya da facet.count'u azalt; blade.maxSeg'i buyut.")
    rep.check(p + "ucgen.manifestUyumu", part.get("tris") == tris_n, tris_n, part.get("tris"),
              "manifestteki tris ile .blend ayni olmali", level="warn")

    # 2) Malzeme yuvalari
    slots = [base_name(m.name) if m else "" for m in me.materials]
    used_idx = sorted({poly.material_index for poly in me.polygons})
    used = [slots[i] for i in used_idx if i < len(slots)]
    bad = [s for s in slots if s not in tb.ALL_SLOTS]
    rep.check(p + "malzemeYuvasi.sayi", len(slots) <= LIMITS["materialSlots"], len(slots), LIMITS["materialSlots"],
              f"kullanilan: {used}")
    rep.check(p + "malzemeYuvasi.adlar", not bad, bad or slots, tb.ALL_SLOTS,
              "yuva adlari sozlesmedeki kumeden olmali (Unity koprusu adla esler)")
    rep.check(p + "malzemeYuvasi.manifestUyumu", sorted(used) == sorted(part.get("materials", [])), used,
              part.get("materials"), "manifest.materials kullanilan yuvalarla ayni olmali", level="warn")

    # 3) Cerceveler
    fr = frames_of(obj)
    need = REQUIRED_FRAMES + (["GripOff"] if hands >= 2 else [])
    missing = [n for n in need if n not in fr]
    rep.check(p + "cerceve.var", not missing, sorted(fr.keys()), need, "eksik: " + ", ".join(missing) if missing else "")
    mf = part.get("frames", {})
    if "Grip" in fr:
        rep.check(p + "cerceve.gripKokende", fr["Grip"].length <= 1e-4, r(fr["Grip"].length, 6), 1e-4,
                  "agin kokeni Grip noktasi olmali (sokete birim donusumle takilir)")
    if "Grip" in fr and "BladeTip" in fr:
        reach = (fr["BladeTip"] - fr["Grip"]).length
        metrics["reach"] = r(reach)
        mreach = part.get("reach")
        rep.check(p + "cerceve.reach", mreach is not None and abs(reach - mreach) <= LIMITS["reachTolerance"],
                  r(reach), mreach, f"BladeTip-Grip uzunlugu manifest reach ile +-{LIMITS['reachTolerance']} m")
    if "BladeBase" in fr and "BladeTip" in fr and "EdgeRef" in fr:
        z = (fr["BladeTip"] - fr["BladeBase"])
        x = (fr["EdgeRef"] - fr["BladeBase"])
        zn = z.normalized() if z.length > 1e-6 else Vector((0, 0, 1))
        xperp = x - zn * x.dot(zn)
        rep.check(p + "cerceve.kenarDik", xperp.length > 0.02, r(xperp.length), "> 0.02",
                  "EdgeRef, bicak eksenine dik bilesen tasimali (x = kenar yonu)")
    for name, loc in mf.items():
        if name in fr:
            d = (Vector(loc) - fr[name]).length
            if d > LIMITS["frameTolerance"]:
                rep.check(p + f"cerceve.{name}.manifestUyumu", False, r(d), LIMITS["frameTolerance"],
                          ".blend cercevesi manifestten farkli")

    # Kabza olcumleri (AF_Wrap yuzleri = ana kabza tupu)
    tris, tmat = triangles(obj)
    wrap_pts = [q for t, m in zip(tris, tmat) if m == "AF_Wrap" for q in t]
    if wrap_pts:
        gz0, gz1 = min(q.z for q in wrap_pts), max(q.z for q in wrap_pts)
        grad = max(math.hypot(q.x, q.y) for q in wrap_pts)
        glen = gz1 - gz0
        metrics["grip"] = {"zTop": r(gz1), "zBottom": r(gz0), "length": r(glen), "radius": r(grad)}
        rep.check(p + "kabza.yaricap", LIMITS["gripRadiusMin"] <= grad <= LIMITS["gripRadiusMax"], r(grad),
                  [LIMITS["gripRadiusMin"], LIMITS["gripRadiusMax"]], "ele siginan kabza yaricapi (m)",
                  hint="grip.radius'u 0.011-0.02 araligina cek")
        need_len = LIMITS["gripLengthTwoHand"] if hands >= 2 else LIMITS["gripLengthOneHand"]
        rep.check(p + "kabza.uzunluk", glen >= need_len - 1e-4, r(glen), f">= {need_len}",
                  "iki el" if hands >= 2 else "tek el", hint=f"grip.length'i en az {need_len} yap")
        if "Grip" in fr:
            rep.check(p + "kabza.gripUzerinde", gz0 - 1e-3 <= fr["Grip"].z <= gz1 + 1e-3, r(fr["Grip"].z),
                      [r(gz0), r(gz1)], "Grip noktasi kabza tupunun uzerinde olmali")
        if hands >= 2 and "GripOff" in fr and "Grip" in fr:
            go = fr["GripOff"]
            on_grip = gz0 + 0.02 <= go.z <= gz1 and math.hypot(go.x, go.y) < 0.005
            spacing = (fr["Grip"] - go).length
            rep.check(p + "cerceve.gripOffKabzada", on_grip, r(go.z), [r(gz0 + 0.02), r(gz1)],
                      "iki elli tutusta GripOff kabza tupunun uzerinde ve ucundan en az 2 cm icerde olmali",
                      hint="grip.offHand degerini grip.length-0.02'den kucuk tut")
            rep.check(p + "cerceve.elAraligi", spacing >= LIMITS["handSpacingMin"], r(spacing),
                      f">= {LIMITS['handSpacingMin']}", "iki avuc ust uste binmemeli",
                      hint="grip.offHand - grip.anchor farkini en az 0.08 yap")
            if go.z > fr["Grip"].z:
                rep.check(p + "cerceve.gripOffAltta", False, r(go.z), f"< {r(fr['Grip'].z)}",
                          "GripOff (sol el) Grip'in altinda (topuza yakin) olmali")
    else:
        rep.check(p + "kabza.var", False, 0, "> 0", "AF_Wrap yuzu bulunamadi; kabza olculemedi")

    # 4) Ag kalitesi
    bm = bmesh.new()
    bm.from_mesh(me)
    nm = sum(1 for e in bm.edges if not e.is_manifold)
    loose = sum(1 for v in bm.verts if not v.link_faces)
    degen = sum(1 for f in bm.faces if f.calc_area() < LIMITS["degenerateArea"])
    n_edges = max(1, len(bm.edges))
    bm.free()
    metrics["mesh"] = {"verts": len(me.vertices), "edges": n_edges, "nonManifoldEdges": nm,
                       "looseVerts": loose, "degenerateFaces": degen}
    rep.check(p + "ag.kopukKose", loose == 0, loose, 0, "yuzu olmayan kose")
    rep.check(p + "ag.dejenereYuz", degen == 0, degen, 0, f"alan < {LIMITS['degenerateArea']} m2", level="warn")
    rep.check(p + "ag.manifoldOlmayanKenar", nm / n_edges <= LIMITS["nonManifoldRatioWarn"], nm,
              f"<= %{int(LIMITS['nonManifoldRatioWarn'] * 100)} kenar ({int(n_edges * LIMITS['nonManifoldRatioWarn'])})",
              "acik kenar ya da ikiden cok yuzlu kenar (halka topuz gibi bilerek acik parcalar olabilir)", level="warn")

    metrics["orientation"] = inspect_orientation(rep, obj, p)

    # 5) Shader veri katmanlari
    uvs = [u.name for u in me.uv_layers]
    cols = [c.name for c in me.color_attributes]
    rep.check(p + "katman.Drift1", "Drift1" in uvs, uvs, "Drift1")
    rep.check(p + "katman.Drift2", "Drift2" in uvs, uvs, "Drift2")
    rep.check(p + "katman.Col", "Col" in cols, cols, "Col")

    # 6) Suruklenme (maxDrift) - gercek UV verisinden
    real_drift = 0.0
    if "Drift1" in uvs and "Drift2" in uvs:
        d1 = me.uv_layers["Drift1"].data
        d2 = me.uv_layers["Drift2"].data
        for li in range(len(me.loops)):
            a, b = d1[li].uv
            c = d2[li].uv[0]
            real_drift = max(real_drift, math.sqrt(a * a + b * b + c * c))
    metrics["maxDrift"] = r(real_drift)
    fractured = bool(part.get("faultLines")) or int(part.get("shardCount", 0) or 0) > 1
    if fractured:
        okd = LIMITS["driftMin"] <= real_drift <= LIMITS["driftMax"]
        rep.check(p + "kirilma.maxDrift", okd, r(real_drift), [LIMITS["driftMin"], LIMITS["driftMax"]],
                  f"manifest: {part.get('maxDrift')}", hint="fracture.drift/spread degerlerini ayarla (drift ~0.05-0.12)")
    else:
        rep.check(p + "kirilma.maxDrift", real_drift <= LIMITS["driftMax"], r(real_drift), "0 serbest",
                  "kirilmasiz silah")
    if part.get("maxDrift") is not None:
        rep.check(p + "kirilma.manifestUyumu", abs(real_drift - part["maxDrift"]) <= 0.002, r(real_drift),
                  part["maxDrift"], "UV'deki suruklenme manifest maxDrift ile ayni olmali", level="warn")

    # 7) Agirlik merkezi (yuzey alani agirlikli) ve kutle dagilimi
    total_a, acc = 0.0, Vector((0, 0, 0))
    for t in tris:
        a = tri_area(*t)
        total_a += a
        acc += (t[0] + t[1] + t[2]) / 3 * a
    com = acc / total_a if total_a else Vector()
    reach = metrics.get("reach") or part.get("reach") or 1.0
    metrics["centerOfMass"] = {"local": [r(c) for c in com], "alongBlade01": r(com.z / reach, 3)}
    rep.check(p + "denge.agirlikMerkezi", True, r(com.z), None,
              f"Grip'ten bicak yonunde {com.z:.3f} m (erisimin %{com.z / reach * 100:.0f}'i); yuzey alani agirlikli yaklasim",
              level="info")

    # 8) Oyun kamerasi okunabilirligi (79.4 px/birim, yuz gorunumu yaklasimi)
    ppu = LIMITS["pxPerUnit1080p"]
    zs = [q.z for t in tris for q in t]
    length_m = max(zs) - min(zs)
    blade_pts = [q for t, m in zip(tris, tmat) if m in ("AF_Obsidian", "AF_Core") for q in t]
    widths = []
    if blade_pts and "BladeBase" in fr and "BladeTip" in fr:
        z0, z1 = fr["BladeBase"].z, fr["BladeTip"].z
        bins = 24
        buckets = [[] for _ in range(bins)]
        for q in blade_pts:
            u = (q.z - z0) / max(1e-6, z1 - z0)
            if 0.0 <= u < 1.0:
                buckets[int(u * bins)].append(q.x)
        for i, b in enumerate(buckets):
            tmid = (i + 0.5) / bins
            if b and 0.1 <= tmid <= 0.8:
                widths.append(max(b) - min(b))
    med_w = sorted(widths)[len(widths) // 2] if widths else 0.0
    max_w = max(widths) if widths else 0.0
    metrics["gameCamera"] = {"pxPerUnit": ppu, "lengthPx": r(length_m * ppu, 1), "bladeWidthPxMedian": r(med_w * ppu, 2),
                             "bladeWidthPxMax": r(max_w * ppu, 2), "fractureSeparationPx": r(real_drift * ppu, 2)}
    rep.check(p + "kamera.boyPiksel", True, r(length_m * ppu, 1), None,
              "1080p oyun kamerasinda yaklasik boy (ekran merkezi, silah ekrana paralel)", level="info")
    rep.check(p + "kamera.bicakGenisligi", med_w * ppu >= LIMITS["minReadablePx"], r(med_w * ppu, 2),
              f">= {LIMITS['minReadablePx']} px", "bicak genisligi (t 0.1-0.8 medyan) oyun kamerasinda; altinda bicak tek cizgiye doner",
              level="warn", hint="blade.width anahtarlarini buyut")
    if fractured:
        rep.check(p + "kamera.kirilmaAyrismasi", real_drift * ppu >= LIMITS["minReadablePx"], r(real_drift * ppu, 2),
                  f">= {LIMITS['minReadablePx']} px", "_Fracture=1 iken parcalarin ekrandaki en buyuk ayrilmasi; "
                  "dinlenmede fay bosluklari (gap) bu kamerada genelde okunmaz", level="warn")

    # 9) Siluet maskesi
    mask, minfo = silhouette_mask(tris, LIMITS["silhouetteRes"])
    fill = float(mask.sum()) / mask.size
    metrics["silhouette"] = dict(minfo, res=LIMITS["silhouetteRes"], fill=r(fill, 4))
    game = {pose: game_mask(tris, pose) for pose in ("dik", "yatay")}
    if "BladeBase" in fr and "BladeTip" in fr:
        y0 = 44 + fr["BladeBase"].z * ppu + (fr["BladeTip"].z - fr["BladeBase"].z) * ppu * 0.15
        y1 = 44 + fr["BladeBase"].z * ppu + (fr["BladeTip"].z - fr["BladeBase"].z) * ppu * 0.8
        rows = sorted(int(v) for v in game["yatay"][int(y0):int(y1)].sum(axis=1))
        flat = rows[len(rows) // 2] if rows else 0
        metrics["gameCamera"]["bladeWidthPxFlatSwing"] = flat
        rep.check(p + "kamera.yatayGenislik", flat >= LIMITS["minBladePxFlat"], flat, f">= {LIMITS['minBladePxFlat']} px",
                  "yatay savurusta 35 derece bakista, maskeden sayilan medyan dolu piksel", level="warn", hint="widthScale'i buyut")
    metrics["_game"] = game
    if mask_dir:
        for pose, gm in game.items():
            save_mask(gm, os.path.join(mask_dir, f"{asset_id}_{role}_oyun_{pose}.png"))
        metrics["silhouette"]["maskPng"] = save_mask(mask, os.path.join(mask_dir, f"{asset_id}_{role}_maske.png")).replace("\\", "/")
    return metrics, mask


# ----------------------------------------------------------------------------
# V2: oyun olcegi siluet, doku, ag yonu, erisim
# ----------------------------------------------------------------------------
def game_mask(tris, pose):
    """80 px/m, 35 derece bakis, Grip'e hizali ve boya gore NORMALIZE EDILMEMIS maske (4x4 ust ornekleme, kapsama >= %40).
    pose: "dik" (silah ayakta, yuzu kameraya) ya da "yatay" (yatay savurus, yuzu yukari bakar ve egik gorunur)."""
    import numpy as np
    a = math.radians(LIMITS["gamePitch"])
    sx, sz = (1.0, math.cos(a)) if pose == "dik" else (math.sin(a), 1.0)
    ss = 4
    s = LIMITS["pxPerUnit1080p"] * ss
    W, H = 64 * ss, 176 * ss
    ox, oz = W / 2.0, 44 * ss
    mask = np.zeros((H, W), dtype=bool)
    for tri in tris:
        P = [(ox + p.x * sx * s, oz + p.z * sz * s) for p in tri]
        x0, x1 = max(0, int(min(q[0] for q in P))), min(W - 1, int(max(q[0] for q in P)) + 1)
        y0, y1 = max(0, int(min(q[1] for q in P))), min(H - 1, int(max(q[1] for q in P)) + 1)
        if x1 < x0 or y1 < y0:
            continue
        (ax, ay), (bx, by), (cx, cy) = P
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-12:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        l1 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / d
        l2 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / d
        mask[y0:y1 + 1, x0:x1 + 1] |= (l1 >= 0) & (l2 >= 0) & (l1 + l2 <= 1)
    cov = mask.reshape(H // ss, ss, W // ss, ss).mean(axis=(1, 3))
    return cov >= 0.4


def load_image(path):
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = 'Non-Color'
    img.alpha_mode = 'CHANNEL_PACKED'
    w, h = img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    return buf.reshape(h, w, 4)


def inspect_textures(rep, manifest, folder, objs):
    """Doku varligi, boyut, texel yogunlugu, yuva-doku tutarliligi ve koyu zeminde kontrast tahmini."""
    import numpy as np
    tex = manifest.get("textures")
    if not tex:
        rep.check("doku.var", manifest.get("schema") == "tb.weapon.manifest/1", None, "manifest.textures", "v1 silah dokusuzdur")
        return {}
    keys = ["baseColor", "normal", "mra", "emission"]
    missing = [k for k in keys if not tex.get(k) or not os.path.isfile(os.path.join(folder, tex[k]))]
    if not rep.check("doku.var", not missing, missing or [tex[k] for k in keys], keys, "dosyalar manifestin yaninda olmali"):
        return {}
    px = {k: load_image(os.path.join(folder, tex[k])) for k in keys}
    sizes = {k: list(v.shape[1::-1]) for k, v in px.items()}
    rep.check("doku.boyut", all(v == [tex["size"], tex["size"]] for v in sizes.values()), sizes, tex["size"])
    size = tex["size"]
    back = tex.get("normalBackfacingPerMille")
    rep.check("doku.normalYonu", back is not None and back <= LIMITS["normalBackfacingPerMille"], back,
              f"<= {LIMITS['normalBackfacingPerMille']} (binde)",
              "kirpmadan ONCEKI ham pisirmede Z < 0 texel orani; dosyada bu texeller kirpilidir, PNG'den olculemez", level="warn",
              hint="ince geometrili yuzeyde (sargi, kumas) bevelRadius'u 0 yap")
    tangent_bad = 0
    for obj in objs:
        me = obj.data
        if any(q.loop_total > 4 for q in me.polygons):
            tangent_bad = -1
            break
        me.calc_tangents(uvmap="UVMap")
        uvd = me.uv_layers["UVMap"].data
        for q in me.polygons:
            us = [uvd[li].uv for li in q.loop_indices]
            a2 = sum(a.x * b.y - b.x * a.y for a, b in zip(us, us[1:] + us[:1]))
            if abs(a2) > 1e-9 and (me.loops[q.loop_indices[0]].bitangent_sign > 0) != (a2 > 0):
                tangent_bad += 1
        me.free_tangents()
    rep.check("doku.tanjantYonu", tangent_bad == 0, tangent_bad, 0,
              "MikkTSpace bitangent isareti UV yonuyle uyusmayan yuz (aynali adalar dahil); -1 = cokgen yuz, tanjant hesaplanamaz")
    non_tri = sum(1 for obj in objs for q in obj.data.polygons if q.loop_total != 3)
    rep.check("ag.ucgenlenmis", non_tri == 0, non_tri, 0,
              "pisirme ile Unity ayni ucgenlemeyi kullansin diye butun yuzler uretimde ucgen olmali")
    # yuz basina ornekleme
    lin = lambda a: np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    stats, dens, areas = {}, [], []
    for obj in objs:
        me = obj.data
        uv = me.uv_layers["UVMap"].data
        for poly in me.polygons:
            q = [uv[li].uv for li in poly.loop_indices]
            ua = abs(sum(a.x * b.y - b.x * a.y for a, b in zip(q, q[1:] + q[:1]))) * 0.5 * size * size
            area = poly.area
            if area > 1e-7:
                dens.append(math.sqrt(ua / area))
                areas.append(area)
            u = sum(a.x for a in q) / len(q) % 1.0
            v = sum(a.y for a in q) / len(q) % 1.0
            xi, yi = min(size - 1, int(u * size)), min(size - 1, int(v * size))
            m = me.materials[poly.material_index]
            st = stats.setdefault(base_name(m.name), [0.0, np.zeros(3), np.zeros(3)])
            st[0] += area
            st[1] += lin(px["baseColor"][yi, xi, :3]) * area
            st[2] += lin(px["emission"][yi, xi, :3]) * area
    dens, areas = np.array(dens), np.array(areas)
    order = np.argsort(dens)
    cum = np.cumsum(areas[order])
    med = float(dens[order][np.searchsorted(cum, cum[-1] * 0.5)])
    low = float(dens[order][np.searchsorted(cum, cum[-1] * 0.05)])
    rep.check("doku.texelYogunlugu", med >= LIMITS["texelMin"], r(med, 1), f">= {LIMITS['texelMin']} px/m",
              f"alan agirlikli medyan; en dusuk %5: {low:.0f} px/m; manifest (en iyi ada): {tex.get('texelDensityPxPerM')}",
              level="warn", hint="textureSize'i buyut ya da gizli parcalarin texel carpanini dusur")
    lum = np.array([0.2126, 0.7152, 0.0722])
    slots = {k: {"areaShare": r(v[0] / areas.sum(), 3), "albedoLum": r((v[1] / v[0]) @ lum, 4),
                 "emissionMax": r((v[2] / v[0]).max(), 4)} for k, v in stats.items()}
    # Yuvanin dokusu yuvanin isine uymali: pisirmede malzeme indeksi kayarsa kabza ozun dokusunu alir.
    dark = [k for k in ("AF_Wrap", "AF_DarkMetal", "AF_Trim") if slots.get(k, {}).get("emissionMax", 0) > 0.12]
    dim = [k for k in ("AF_Core", "AF_Crystal") if k in slots and slots[k]["emissionMax"] < 0.08]
    rep.check("doku.yuvaTutarliligi", not dark and not dim, {"isiyanMatYuva": dark, "sonukIsikYuvasi": dim}, "bos",
              "sargi/metal/trim isimamali, oz/kristal isimali", hint="pisirme yuzey-yuva eslemesini denetle")
    strength = float(manifest.get("core", {}).get("strength", 1.0))
    total = sum(v[0] for v in stats.values())
    key = LIMITS["assumedIrradiance"]
    L_weapon = sum(float((v[1] * key + np.minimum(v[2] * strength, 1.0 * v[0])) @ lum) for v in stats.values()) / total
    sh = stats.get("AF_Obsidian")
    L_shell = float(((sh[1] * key + np.minimum(sh[2] * strength, 1.0 * sh[0])) / sh[0]) @ lum) if sh else 0.0
    L_floor = LIMITS["darkFloorAlbedo"] * key
    cw, cs = (L_weapon + 0.01) / (L_floor + 0.01), (L_shell + 0.01) / (L_floor + 0.01)
    rep.check("kontrast.silahZemin", cw >= LIMITS["contrastWeapon"], r(cw, 2), f">= {LIMITS['contrastWeapon']}",
              "dokudan tahmin: (silah+0.01)/(koyu zemin+0.01) parlaklik orani; kaplama ve Bloom yok, Unity olcumu degildir", level="warn")
    rep.check("kontrast.kabukZemin", cs >= LIMITS["contrastShell"], r(cs, 2), f">= {LIMITS['contrastShell']}",
              "yalniz kabuk (AF_Obsidian): altinda kabuk koyu zeminde kaybolur", level="warn",
              hint="ailede obsidian colorB/edgeBand/bandGlow degerlerini yukselt")
    return {"slots": slots, "texelMedian": r(med, 1), "texelLow5": r(low, 1), "contrastWeapon": r(cw, 2), "contrastShell": r(cs, 2)}


def inspect_orientation(rep, obj, p):
    """Kenar basina yuz yonu uyumu ve kapali adalarin isaretli hacmi (ters donmus kabuk yakalar)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    flipped_edges = sum(1 for e in bm.edges if len(e.link_faces) == 2 and not e.is_contiguous)
    multi = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    open_e = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    seen, inverted, islands = set(), [], 0
    for f0 in bm.faces:
        if f0 in seen:
            continue
        seen.add(f0)
        comp, stack = [], [f0]
        while stack:
            f = stack.pop()
            comp.append(f)
            for e in f.edges:
                for o in e.link_faces:
                    if o not in seen:
                        seen.add(o)
                        stack.append(o)
        islands += 1
        c = sum((f.calc_center_median() for f in comp), Vector()) / len(comp)
        vol = 0.0
        for f in comp:
            vs = [v.co - c for v in f.verts]
            for a, b in zip(vs[1:], vs[2:]):
                vol += vs[0].dot(a.cross(b)) / 6.0
        if vol < -1e-11:
            inverted.append(len(comp))
    bm.free()
    rep.check(p + "ag.yuzYonu", flipped_edges == 0, flipped_edges, 0, "komsu yuzleri ters yone bakan kenar", level="warn")
    rep.check(p + "ag.acikKenar", open_e == 0, open_e, 0, "tek yuzlu kenar: agda delik (Cull Back ile arkasi gorunur)", level="warn")
    rep.check(p + "ag.tersAda", not inverted, inverted, "bos", "isaretli hacmi negatif (ici disina donmus) ada; Cull Back ile gorunmez olur")
    return {"islands": islands, "openEdges": open_e, "multiFaceEdges": multi, "flippedEdges": flipped_edges, "invertedIslands": len(inverted)}


def inspect_reach(rep, manifest):
    """Gorsel erisim (Grip -> BladeTip) ile mekanik erisim (attackOffset + range). Mekanik yetkilidir; burada degismez."""
    mr = manifest.get("mechanicalReach")
    if not mr:
        rep.check("erisim.mekanikVeri", False, None, "specs combat blogu", "combat blogu yok; erisim karsilastirilamadi", level="warn")
        return {}
    reach = max(q.get("reach", 0.0) for q in manifest.get("parts", []))
    need = mr["total"] - reach
    lo, hi = LIMITS["gripForward"]
    rep.check("erisim.gorselMekanik", lo <= need <= hi, r(need, 3), [lo, hi],
              f"mekanik {mr['total']:.2f} m - gorsel {reach:.2f} m = darbe aninda Grip'in kalcadan one olmasi gereken uzaklik. "
              "Araligin altinda silah menzilini gecer, ustunde uca yetmez (adim ya da iz kapatir)", level="warn")
    out = {"mechanical": mr["total"], "visualGripToTip": r(reach), "gripForwardNeeded": r(need)}
    src = str(mr.get("source", "")).split(" ")[0]
    if src.endswith(".asset"):
        root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Project", "ScriptableObjects", "Weapons")
        hit = next((os.path.join(d, src) for d, _, fs in os.walk(root) if src in fs), None)
        vals = {}
        if hit:
            with open(hit, encoding="utf-8") as fh:
                for line in fh:
                    k, _, v = line.strip().partition(": ")
                    if k in ("range", "attackOffset") and k not in vals:
                        vals[k] = float(v)
        same = bool(vals) and all(abs(vals.get(k, 1e9) - mr[k]) < 1e-4 for k in ("range", "attackOffset"))
        rep.check("erisim.kaynakUyumu", same, vals or None, {k: mr[k] for k in ("attackOffset", "range")},
                  f"tarifteki combat blogu {src} ile ayni olmali (WeaponSO yetkili)", level="warn")
    return out


# ----------------------------------------------------------------------------
# Giris noktasi
# ----------------------------------------------------------------------------
def arg_list(args, flag):
    out = []
    for i, a in enumerate(args):
        if a == flag and i + 1 < len(args):
            out.append(args[i + 1])
    return out


def arg_one(args, flag, default=None):
    v = arg_list(args, flag)
    return v[0] if v else default


def norm(p):
    return os.path.normcase(os.path.abspath(p)) if p else ""


def main():
    args = tb.script_args()
    kind = arg_one(args, "--kind", "weapon")
    out = arg_one(args, "--out")
    if kind != "weapon" or not out:
        print("TB_RESULT " + json.dumps({"ok": False, "error": "kullanim: --kind weapon --manifest M --blend B --out R"}))
        sys.exit(2)
    manifest = tb.load_json(arg_one(args, "--manifest"))
    blend = arg_one(args, "--blend")
    mask_dir = arg_one(args, "--mask-dir")
    if blend and norm(bpy.data.filepath) != norm(blend):
        bpy.ops.wm.open_mainfile(filepath=blend)   # yalniz okuma; kaydetmeyiz
    rep = Report(manifest["id"], "weapon")
    rep.data["manifest"] = arg_one(args, "--manifest").replace("\\", "/")
    rep.data["blend"] = (blend or bpy.data.filepath).replace("\\", "/")
    hands = int(manifest.get("hands", 1))
    parts_out, masks, games, objs_in = {}, {}, {}, []
    for part in manifest.get("parts", []):
        obj = mesh_by_name(part.get("object") or f"{manifest['id']}_{part.get('role', 'main')}")
        if obj is None:
            rep.check(part.get("role", "?") + ".nesne", False, None, part.get("object"), ".blend icinde parca nesnesi yok")
            continue
        metrics, mask = inspect_part(rep, obj, part, hands, mask_dir, manifest["id"])
        games[part.get("role", "main")] = metrics.pop("_game")
        objs_in.append(obj)
        parts_out[part.get("role", "main")] = metrics
        masks[part.get("role", "main")] = mask
    rep.data["parts"] = parts_out
    total = sum(m["tris"] for m in parts_out.values())
    rep.check("silah.ucgen", total <= LIMITS["trisPerWeapon"], total, LIMITS["trisPerWeapon"], "butun roller toplami", level="warn")
    folder = os.path.dirname(os.path.abspath(arg_one(args, "--manifest")))
    rep.data["textures"] = inspect_textures(rep, manifest, folder, objs_in)
    rep.data["reach"] = inspect_reach(rep, manifest)

    if "main" in games and "off" in games:
        gi = {pose: r(iou(games["main"][pose], games["off"][pose]), 4) for pose in games["main"]}
        rep.data["mainVsOff"] = dict(gi, normalized=r(iou(masks["main"], masks["off"]), 4))
        rep.check("siluet.ikiEl", max(gi.values()) < LIMITS["mainOffIoU"], rep.data["mainVsOff"], f"< {LIMITS['mainOffIoU']}",
                  "ciftte sag ve sol silah oyun olceginde (80 px/m, Grip'e hizali, aynasiz) ayrismali", level="warn",
                  hint="uzunluk, uc bicimi ya da sirt profilini ayristir")

    # Karsilastirma
    compares = arg_list(args, "--compare")
    cmans = arg_list(args, "--compare-manifest")
    rep.data["compare"] = []
    for ci, cpath in enumerate(compares):
        cman = tb.load_json(cmans[ci]) if ci < len(cmans) else None
        try:
            objs = load_blend_objects(cpath)
        except Exception as exc:  # noqa: BLE001
            rep.check(f"siluet.karsilastirma[{ci}]", False, None, None, f"yuklenemedi: {exc}", level="warn")
            continue
        for role, mask in masks.items():
            other = None
            for o in objs:
                if base_name(o.name).endswith("_" + role):
                    other = o
            other = other or (objs[0] if objs else None)
            if other is None:
                continue
            otris, _ = triangles(other)
            omask, _ = silhouette_mask(otris, LIMITS["silhouetteRes"])
            v = best_iou(mask, omask)
            other_id = cman["id"] if cman else base_name(other.name).rsplit("_", 1)[0]
            same_type = bool(cman) and cman.get("weaponType") == manifest.get("weaponType")
            entry = {"against": other_id, "role": role, "iou": r(v, 4), "sameType": same_type,
                     "threshold": LIMITS["silhouetteIoUDistinct"], "distinct": v < LIMITS["silhouetteIoUDistinct"]}
            gi = {pose: best_iou(gm, game_mask(otris, pose)) for pose, gm in games[role].items()}
            entry["gameScaleIoU"] = {k: r(x, 4) for k, x in gi.items()}
            entry["gameScaleDistinct"] = max(gi.values()) < LIMITS["gameIoUDistinct"]
            rep.check(f"{role}.siluet.oyunOlcegi[{other_id}]", entry["gameScaleDistinct"] or not same_type, entry["gameScaleIoU"],
                      f"< {LIMITS['gameIoUDistinct']}", "80 px/m, 35 derece, renksiz maske; iki pozun en yuksegi esik altinda olmali"
                      + ("" if same_type else " (farkli tur: yalniz bilgi)"), level="warn" if same_type else "info",
                      hint="Bicak genislik profili, pencere ya da balcak bicimini degistir; bu olcekte yalniz kaba kutle okunur.")
            rep.data["compare"].append(entry)
            note = (f"{other_id} ile yuz silueti IoU (uzunluga gore normalize, ayna dahil en yuksek); "
                    f"ayni tur icin < {LIMITS['silhouetteIoUDistinct']} = ayirt edilebilir")
            rep.check(f"{role}.siluet.ayirtEdilebilir[{other_id}]", entry["distinct"] or not same_type, r(v, 4),
                      f"< {LIMITS['silhouetteIoUDistinct']}", note if same_type else note + " (farkli tur: yalniz bilgi)",
                      level="warn" if same_type else "info",
                      hint="Siluet farki icin guard.type, blade.width profili, tipBias ya da notches degistir; "
                           "bu bir sanat yonu kararidir, emin degilsen insana sor.")
    tb.save_json(out, rep.data)
    failed = [c["name"] for c in rep.data["checks"] if not c["ok"] and c["level"] == "error"]
    warned = [c["name"] for c in rep.data["checks"] if not c["ok"] and c["level"] == "warn"]
    print("TB_RESULT " + json.dumps({"ok": rep.data["ok"], "id": manifest["id"], "out": out.replace("\\", "/"),
                                     "failed": failed, "warnings": warned}))


if __name__ == "__main__":
    main()
