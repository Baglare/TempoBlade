"""Tempo Kanallari hiza kaniti: disa aktarilan Inlay FBX'i haritadan BAGIMSIZ okunur ve ustten cizilip karsilastirilir.

  py -3 -B env_channel_check.py <layout.json> [cikti.jpg]

Olculenler: FBX UV katmani sayisi; UV1 = arena konumu; EnvInlay ucgenlerinin harita ortusuyle kesisim/birlesimi (IoU);
kose mesafesi (UV2.x) ile haritanin R degeri; EnvInlay disindaki yuvalarda UV2 = 0; komsu koselerde sicrama.
FBX okuyucu Blender ile gelen io_scene_fbx/parse_fbx.py dosyasidir (bpy istemez). Unity calistirilmaz.
"""
import glob
import importlib
import os
import sys
import types

import numpy as np
from PIL import Image, ImageDraw

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import env_common as ec  # noqa: E402

BLENDER = os.environ.get("TB_BLENDER", "D:/SteamLibrary/steamapps/common/Blender/blender.exe")


def parser():
    hit = glob.glob(os.path.dirname(BLENDER) + "/*/scripts/addons_core/io_scene_fbx/parse_fbx.py")
    if not hit:
        raise SystemExit("parse_fbx.py bulunamadi; TB_BLENDER yolunu verin")
    pk = types.ModuleType("tb_fbx")
    pk.__path__ = [os.path.dirname(hit[0])]
    sys.modules["tb_fbx"] = pk
    return importlib.import_module("tb_fbx.parse_fbx")


def read_mesh(path):
    root, _ = parser().parse(path)

    def walk(e):
        yield e
        for c in e.elems:
            yield from walk(c)
    geo = next(e for e in walk(root) if e.id == b"Geometry")
    get = {e.id: e for e in geo.elems if e.id in (b"Vertices", b"PolygonVertexIndex")}
    v = np.array(get[b"Vertices"].props[0]).reshape(-1, 3)
    pos = np.stack([-v[:, 0], v[:, 1], v[:, 2]], 1)              # Unity ice aktarmasi x'i aynalar
    idx = np.array(get[b"PolygonVertexIndex"].props[0])
    layers = []
    for e in geo.elems:
        if e.id == b"LayerElementUV":
            d = {c.id: c for c in e.elems}
            uv = np.array(d[b"UV"].props[0]).reshape(-1, 2)
            if b"UVIndex" in d:
                uv = uv[np.array(d[b"UVIndex"].props[0])]
            layers.append((d[b"Name"].props[0].decode(), uv))
    mat = next(np.array(c.props[0]) for e in geo.elems if e.id == b"LayerElementMaterial" for c in e.elems if c.id == b"Materials")
    names = [e.props[1].split(b"\x00")[0].decode() for e in walk(root) if e.id == b"Material" and len(e.props) > 1]
    tris, corner, tmat, start, poly = [], [], [], 0, 0
    for k, i in enumerate(idx):
        if i < 0:
            face = [q if q >= 0 else -q - 1 for q in idx[start:k + 1]]
            m = mat[poly] if len(mat) > 1 else mat[0]
            for t in range(1, len(face) - 1):
                tris.append((face[0], face[t], face[t + 1]))
                corner.append((start, start + t, start + t + 1))
                tmat.append(m)
            start, poly = k + 1, poly + 1
    return pos, np.array(tris), np.array(corner), np.array(tmat), layers, names


def across(L, pos, tris, ax, arm, report):
    """Her serit merkez cizgisi UV3.x = 0 vermeli: cizgi noktalari (kavsaklar dahil) kendi ucgenlerinde okunur."""
    import env_channels as ch
    P = pos[tris][..., [0, 2]]
    a, b, c = P[:, 0], P[:, 1], P[:, 2]
    den = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
    flat = np.abs(den) > 1e-9
    lo, hi = P.min(1) - 1e-6, P.max(1) + 1e-6
    graph = ch.build(L)
    use, owners = {}, {}
    for ln in graph["lines"]:
        for n in set(ln["nodes"]):
            use[n] = use.get(n, 0) + 1
            owners.setdefault(n, set()).add(ln["id"])
    foreign = {}
    worst = {"cizgi": 0.0, "kavsak": 0.0}
    count = {"cizgi": 0, "kavsak": 0}
    for ln in graph["lines"]:
        pts, nodes = ln["pts"], ln["nodes"]
        for k in range(1, len(pts) - 1):
            q = np.array(pts[k])
            hit = np.where(flat & (lo <= q).all(1) & (q <= hi).all(1))[0]
            if not len(hit):
                continue
            l0 = ((b[hit, 1] - c[hit, 1]) * (q[0] - c[hit, 0]) + (c[hit, 0] - b[hit, 0]) * (q[1] - c[hit, 1])) / den[hit]
            l1 = ((c[hit, 1] - a[hit, 1]) * (q[0] - c[hit, 0]) + (a[hit, 0] - c[hit, 0]) * (q[1] - c[hit, 1])) / den[hit]
            l2 = 1 - l0 - l1
            ok = (l0 > -1e-4) & (l1 > -1e-4) & (l2 > -1e-4)
            if not ok.any():
                continue
            v = np.abs(l0 * ax[hit, 0] + l1 * ax[hit, 1] + l2 * ax[hit, 2])[ok]
            kind = "kavsak" if use[nodes[k]] > 1 else "cizgi"
            own = np.isin(np.round(arm[hit][ok], 4), np.round(list(owners[nodes[k]]), 4))     # dugumun kendi seritleri
            if kind == "kavsak" and (~own).any():
                foreign[tuple(np.round(q, 2).tolist())] = float(v[~own].max())
            v = v[own]
            if not len(v):
                continue
            # kavsakta dugume bagli butun seritler, cizgide kendi seridi (en yakin merkez) olculur
            worst[kind] = max(worst[kind], float(v.max() if kind == "kavsak" else v.min()))
            count[kind] += 1
    report("merkez cizgisinde en buyuk |UV3.x| (%d nokta)" % count["cizgi"], "%.4f" % worst["cizgi"], count["cizgi"] > 100 and worst["cizgi"] < .02)
    report("kavsak merkezinde en buyuk |UV3.x| (%d nokta)" % count["kavsak"], "%.4f" % worst["kavsak"], count["kavsak"] > 5 and worst["kavsak"] < .1)
    for q, val in sorted(foreign.items()):      # hata degil: dugume bagli olmayan komsu serit ustunden geciyor
        print("  bilgi: kavsak %s ustunden bagli olmayan komsu serit geciyor, onun |UV3.x| degeri %.2f" % (q, val))


def heat(t):
    t = np.clip(t, 0, 1)[..., None]
    stops = [np.array(c, float) for c in ((40, 220, 255), (120, 90, 255), (255, 80, 190), (255, 215, 90))]
    s = t * 3
    out = np.zeros(t.shape[:-1] + (3,))
    for k in range(3):
        m = (s >= k) & (s <= k + 1)
        out = np.where(m, stops[k] + (stops[k + 1] - stops[k]) * (s - k), out)
    return out


def main():
    path = sys.argv[1]
    L = ec.read_json(path)
    base = os.path.dirname(os.path.abspath(path))
    c = L["floor"]["channels"]
    pos, tris, corner, tmat, layers, names = read_mesh("%s/Models/Inlay_%s.fbx" % (base, L["scene"]))
    ok = True

    def report(name, value, good):
        nonlocal ok
        ok &= bool(good)
        print("  %-46s %s  %s" % (name, value, "tamam" if good else "HATA"))
    report("UV katmanlari (sira = UV0..UV3)", [n for n, _ in layers], [n for n, _ in layers] == ["UVMap", "UVArena", "UVChannel", "UVAcross"])
    inlay = np.array([names[m] == "EnvInlay" for m in tmat])
    report("malzeme yuvalari", names, "EnvInlay" in names)
    x0, z0, x1, z1 = L["floor"]["uvRect"]
    uv1, uv2 = layers[1][1], layers[2][1]
    vi, ci = tris.reshape(-1), corner.reshape(-1)
    want = np.stack([(pos[vi, 0] - x0) / (x1 - x0), (pos[vi, 2] - z0) / (z1 - z0)], 1)
    err = np.abs(uv1[ci] - want).max() * max(x1 - x0, z1 - z0)
    report("UV1 ile arena konumu en buyuk fark (m)", "%.5f" % err, err < 1e-3)
    other = np.abs(uv2[corner[~inlay]]).max() if (~inlay).any() else 0
    report("EnvInlay disinda UV2 en buyuk", "%.4f" % other, other < 1e-6)
    d = uv2[corner[inlay]][..., 0]
    report("EnvInlay UV2.x araligi", "%.4f .. %.4f" % (d.min(), d.max()), d.min() < .002 and .99 < d.max() < 1.0001)
    uv3 = layers[3][1]
    rest = np.abs(uv3[corner[~inlay]]).max() if (~inlay).any() else 0
    report("EnvInlay disinda UV3 (x ve y)", "%.4f" % rest, rest == 0)
    flag = uv3[corner[inlay]][..., 1]
    report("EnvInlay UV3.y (kanal verisi gecerli)", "%.6f .. %.6f" % (flag.min(), flag.max()), flag.min() == 1 and flag.max() == 1)
    ax = uv3[corner[inlay]][..., 0]
    report("EnvInlay UV3.x araligi", "%.4f .. %.4f" % (ax.min(), ax.max()), abs(ax.min() + 1) < 1e-4 and abs(ax.max() - 1) < 1e-4)
    across(L, pos, tris[inlay], ax, uv2[corner[inlay]][:, 0, 1], report)
    man = ec.read_json("%s/%s.env.json" % (base, ec.KIT))
    tc = next(m for m in man["materials"] if m["slot"] == "EnvInlay")["params"].get("tempoChannel")
    report("manifest EnvInlay tempoChannel", tc, tc == 2)
    # bir ucgen boyunca mesafe, ucgenin boyundan hizli degisemez
    P = pos[tris[inlay]][..., [0, 2]]
    jump = max(float(((np.abs(d[:, a] - d[:, b]) * c["maxMeters"]) - np.linalg.norm(P[:, a] - P[:, b], axis=1)).max())
               for a, b in ((0, 1), (1, 2), (2, 0)))
    report("ucgen icinde fazla degisim (m)", "%.4f" % jump, jump < .30)

    n = 2048
    tex = np.asarray(Image.open(base + "/" + c["texture"]).convert("RGBA"), float) / 255
    ss = 2
    im = Image.new("L", (n * ss, n * ss), 0)
    dr = ImageDraw.Draw(im)
    val = np.zeros((n, n), np.float32)
    vim = Image.new("F", (n, n), -1.0)
    vd = ImageDraw.Draw(vim)
    uvp = uv1[corner[inlay]]
    for t in range(len(uvp)):
        q = [(float(a) * n * ss, float(1 - b) * n * ss) for a, b in uvp[t]]
        dr.polygon(q, fill=255)
        vd.polygon([(a / ss, b / ss) for a, b in q], fill=float(d[t].mean()))
    mesh = np.asarray(im.resize((n, n), Image.BOX), float) / 255
    val = np.asarray(vim)
    a, b = mesh > .5, tex[..., 1] > .5
    iou = (a & b).sum() / max(1, (a | b).sum())
    report("ag ile harita G (esik 0.5) IoU", "%.4f" % iou, iou > .9)
    from scipy import ndimage as ndi
    near_b, near_a = ndi.distance_transform_edt(~b), ndi.distance_transform_edt(~a)
    px = (x1 - x0) / n
    far = max(near_b[a].max(), near_a[b].max())
    report("iki maskenin en uzak ayrilmasi (px / cm)", "%.1f / %.1f" % (far, far * px * 100), far <= 3)
    both = a & b & (val >= 0)
    diff = np.abs(val[both] - tex[..., 0][both]) * c["maxMeters"]
    report("R ile UV2.x farki (m): ortalama / %99.5", "%.3f / %.3f" % (diff.mean(), np.percentile(diff, 99.5)), diff.mean() < .25)

    if len(sys.argv) > 2:
        s = 1000
        bg = np.full((n, n, 3), 16.0)
        left = np.where(a[..., None], heat(val), bg)
        mid = np.where(b[..., None], heat(tex[..., 0]), bg)
        right = bg.copy()
        right[a & b] = (235, 235, 240)
        right[a & ~b] = (255, 60, 60)
        right[b & ~a] = (60, 200, 255)
        out = Image.new("RGB", (s * 3 + 20, s + 70), (8, 8, 12))
        for k, arr in enumerate((left, mid, right)):
            out.paste(Image.fromarray(arr.astype(np.uint8)).resize((s, s), Image.LANCZOS), (k * (s + 10), 36))
        dr = ImageDraw.Draw(out)
        for k, text in enumerate(("FBX agi (EnvInlay ucgenleri), renk = UV2.x", "Harita %s: G ortu, renk = R" % os.path.basename(c["texture"]),
                                  "Ust uste: beyaz = ikisi de, kirmizi = yalniz ag, mavi = yalniz harita")):
            dr.text((k * (s + 10) + 8, 12), text, fill=(235, 235, 240))
        dr.text((8, s + 46), "Ust gorunum (x sag, z yukari). FBX ve harita dosyalarindan hesaplandi; Unity ya da Blender render'i degildir. "
                "0 camgobegi, 1 sari. maxMeters %.2f, spireRingEnd %.3f, armsEnd %.3f, IoU %.3f" %
                (c["maxMeters"], c["spireRingEnd"], c["armsEnd"], iou), fill=(200, 200, 210))
        os.makedirs(os.path.dirname(os.path.abspath(sys.argv[2])), exist_ok=True)
        out.save(sys.argv[2], quality=92)
        print("  " + sys.argv[2])
    print("kanal denetimi: " + ("temiz" if ok else "BASARISIZ"))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
