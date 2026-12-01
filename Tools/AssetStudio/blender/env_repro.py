"""Tekrarlanabilirlik ve zemin temasi denetimi (salt okunur; FBX'leri bpy olmadan okur, kite yazmaz).

  py -3 -B env_repro.py digest <a.fbx> [b.fbx ...]      kose, yuz, UV ve malzeme ozetleri; hepsi esitse cikis kodu 0
  py -3 -B env_repro.py contact <kit> <sahne> [eski_kit] Inlay ve Details ile zemin arasindaki pay (eski kitle kiyas)
  blender -b --factory-startup --python env_repro.py -- modules   butun ortak modullerin ag ozeti (FBX yazmaz)

FBX dosyalari zaman damgasi ve rastgele kimlik tasir; bu yuzden bayt degil icerik karsilastirilir.
"""
import hashlib
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def md5(*arrays):
    import numpy as np
    h = hashlib.md5()
    for a in arrays:
        a = np.ascontiguousarray(a)
        h.update(str((a.dtype.str, a.shape)).encode())
        h.update(a.tobytes())
    return h.hexdigest()[:16]


def fbx_digest(path):
    import env_channel_check as cc
    pos, tris, corner, tmat, layers, names = cc.read_mesh(path)
    out = {"kose": md5(pos), "yuz": md5(tris, corner), "malzeme": md5(tmat) + "/" + ",".join(names)}
    for name, uv in layers:
        out["uv:" + name] = md5(uv)
    return out, len(tris), len(pos)


def digest(paths):
    first, same = None, True
    for p in paths:
        d, t, v = fbx_digest(p)
        print("%s\n  ucgen %d, kose %d" % (p, t, v))
        for k, x in d.items():
            flag = "" if first is None else ("  esit" if first.get(k) == x else "  FARKLI")
            print("  %-12s %s%s" % (k, x, flag))
        if first is None:
            first = d
        same &= d == first
    if len(paths) > 1:
        print("ozetler: " + ("hepsi esit" if same else "FARKLI"))
    return 0 if same else 1


# ---------------------------------------------------------------- temas
def load(kit, name):
    import numpy as np
    import env_channel_check as cc
    pos, tris, corner, tmat, layers, names = cc.read_mesh("%s/Models/%s.fbx" % (kit, name))
    return pos[tris], np.array([names[m] for m in tmat])


class Surface:
    """Zeminin ust yuzeyi: (x, z) -> en yuksek y. Levha arasi derzde None (altta tas yatak var)."""

    def __init__(self, kit, scene, cell=0.5):
        import numpy as np
        T, mat = load(kit, "Floor_" + scene)
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        up = (mat == "EnvFloor") & (np.abs(n[:, 1]) > 1e-12) & (np.abs(n[:, 1]) > .3 * np.linalg.norm(n, axis=1))
        self.T, self.cell, self.grid = T[up], cell, {}
        self.top = float(T[mat == "EnvFloor"][..., 1].max())
        lo = np.floor(self.T[..., [0, 2]].min(1) / cell).astype(int)
        hi = np.floor(self.T[..., [0, 2]].max(1) / cell).astype(int)
        for k in range(len(self.T)):
            for i in range(lo[k, 0], hi[k, 0] + 1):
                for j in range(lo[k, 1], hi[k, 1] + 1):
                    self.grid.setdefault((i, j), []).append(k)
        self.np = np

    def height(self, x, z):
        np = self.np
        ids = self.grid.get((int(np.floor(x / self.cell)), int(np.floor(z / self.cell))))
        if not ids:
            return None
        a, b, c = self.T[ids, 0], self.T[ids, 1], self.T[ids, 2]
        den = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
        with np.errstate(divide="ignore", invalid="ignore"):
            l0 = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / den
            l1 = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / den
        l2 = 1 - l0 - l1
        ok = (np.abs(den) > 1e-12) & (l0 >= -1e-6) & (l1 >= -1e-6) & (l2 >= -1e-6)
        if not ok.any():
            return None
        return float((l0 * a[:, 1] + l1 * b[:, 1] + l2 * c[:, 1])[ok].max())


def margins(kit, scene):
    """Ust yuzlerin kose, kenar ortasi ve agirlik merkezi orneklerinde zeminden yukseklik (m)."""
    import numpy as np
    surf = Surface(kit, scene)
    out = {"_zeminUst": surf.top, "_enYuksek": {}}
    W = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (1 / 3, 1 / 3, 1 / 3)])
    for part in ("Inlay", "Details"):
        if not os.path.exists("%s/Models/%s_%s.fbx" % (kit, part, scene)):
            continue
        T, mat = load(kit, "%s_%s" % (part, scene))
        out["_enYuksek"][part] = float(T[..., 1].max())
        for m in sorted(set(mat)):
            P = T[mat == m]
            n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
            ln = np.linalg.norm(n, axis=1)
            P = P[(np.abs(n[:, 1]) > .95 * ln) & (ln > 1e-12) & (P[..., 1].min(1) > 0)]
            vals = []
            for tri in P:
                for x, y, z in W @ tri:
                    h = surf.height(x, z)
                    if h is not None:
                        vals.append(y - h)
            out["%s/%s" % (part, m)] = np.array(vals)
    return out


# En az pay = ogenin en alcak ust yuzu - es.FLOOR_TOP (4 mm): cerceve 5, altin serit 10, cikartma 11.5, yaprak 14, kiymik 15 mm
NEED = {"Inlay/EnvMetal": .001, "Inlay/EnvInlay": .006, "Details/EnvFloorDecal": .0075, "Details/EnvFoliage": .010,
        "Details/EnvStone": .011}


def contact(kit, scene, old=None):
    import env_slabs as es
    new, ref = margins(kit, scene), margins(old, scene) if old else None
    ok = True
    print("zemin ust noktasi: %.4f m%s" % (new["_zeminUst"], "  (eski %.4f)" % ref["_zeminUst"] if ref else ""))
    top = max(new["_enYuksek"].values())
    print("en yuksek kakma/ayrinti: %s  (dilim payi 0.0250)" % {k: round(v, 4) for k, v in new["_enYuksek"].items()})
    ok &= new["_zeminUst"] <= es.FLOOR_TOP + 1e-4 and top < .025 and new["_enYuksek"].get("Details", 0) <= es.DETAIL_TOP + 1e-4
    for k, v in new.items():
        if k[0] == "_":
            continue
        buried = float((v <= 0).mean() * 100)
        line = "  %-24s ornek %6d  pay en az %+.4f  medyan %+.4f m  gomulu %%%.2f" % (k, len(v), v.min(), _med(v), buried)
        need = NEED[k]
        good = len(v) > 0 and v.min() >= need - 1e-5
        line += "  gerekli %+.4f" % need
        if ref is not None:
            line += "   | eski: en az %+.4f  gomulu %%%.2f" % (ref[k].min(), float((ref[k] <= 0).mean() * 100))
        ok &= good
        print(line + ("" if good else "  HATA"))
    print("temas denetimi: " + ("temiz" if ok else "BASARISIZ"))
    return 0 if ok else 1


def _med(v):
    import numpy as np
    return float(np.median(v))


# ---------------------------------------------------------------- Blender: butun moduller
def module_digests():
    import env_kit as k
    from env_geo import MB
    out = {}
    for name, m in k.MODULES.items():
        mb = MB(m["seed"])
        m["fn"](mb, **m["kw"])
        raw = json.dumps([[[round(q, 7) for q in v] for v in mb.v], mb.f, [[[round(c, 7) for c in u] for u in f] for f in mb.uv],
                          mb.mat, mb.mats])
        out[name] = hashlib.md5(raw.encode()).hexdigest()[:12]
    print("TB_RESULT " + json.dumps(out))


if __name__ == "__main__":
    if "--" in sys.argv:
        module_digests()
    elif sys.argv[1:2] == ["digest"]:
        sys.exit(digest(sys.argv[2:]))
    elif sys.argv[1:2] == ["contact"]:
        sys.exit(contact(*sys.argv[2:]))
    else:
        print(__doc__)
        sys.exit(64)
