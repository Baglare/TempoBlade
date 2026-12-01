"""TempoBlade Asset Studio - Weapon Factory V2 parcalari (Blender icinde calisir).

Blade        bicak profili (anahtarlar ya da silhouetteRef), kabartma, kirilma, katman, pencere, oz, bicak haritasi
run_ops()    veriden motif kurma: aile dosyalarindaki balcak / topuz / sus islemleri (limb, plate, stack, arc, lathe ...)
build_grip() gercek sargi geometrili kabza

Yeni aile ya da yeni motif icin bu dosya degismez; isimler ve olculer specs/weapons/families/*.json icindedir.
"""
import math
import random

import numpy as np
from mathutils import Matrix, Vector

import weapon_geo as g
from weapon_geo import CORE, CRY, MAT, MET, OBS, TRIM, WRAP, Part, interp, interp_np

# Kesit: q = 0 kenar, 1 sirt. Deger, yerel yari kalinliga oranidir. "ridge": sirtta gercek kirik cizgi.
BLADE_SECTIONS = {
    "diamond": {"edge": [[0, 0], [1, 1]], "ridge": True},
    "hex": {"edge": [[0, 0], [0.42, 0.86], [0.55, 1], [1, 1]]},
    "hollow": {"edge": [[0, 0.02], [0.3, 0.17], [0.6, 0.46], [0.85, 0.86], [1, 1]], "ridge": True},
    "lens": {"edge": [[0, 0.05], [0.25, 0.55], [0.6, 0.9], [1, 1]]},
    "slab": {"edge": [[0, 0.1], [0.16, 0.8], [0.26, 1], [1, 1]]},
    "single": {"edge": [[0, 0], [0.62, 0.8], [1, 1]], "back": [[0, 0.72], [0.35, 1], [1, 1]]},
    "stepped": {"edge": [[0, 0], [0.22, 0.4], [0.28, 0.66], [0.55, 0.72], [0.6, 1], [1, 1]]},
}


def clamp(x, a, b):
    return max(a, min(b, x))


# ----------------------------------------------------------------------------
# Bicak
# ----------------------------------------------------------------------------
class Blade:
    def __init__(self, cfg, frac, seed, silhouettes, sections=None):
        self.cfg, self.frac = cfg, frac or {"pattern": "none"}
        self.L = float(cfg["length"])
        self.seed = seed
        self.rng = random.Random(seed)
        self.sections = dict(BLADE_SECTIONS, **(sections or {}))
        self.features = list(cfg.get("features", []))
        vein = cfg.get("vein")
        if vein:      # v1 kisayolu: duz isik damari
            self.features.append(dict({"kind": "groove", "mat": "core", "depth": 0.55, "u": vein.get("offset", 0.0) * 2}, **vein))
        self._profiles(silhouettes)
        self._contour()
        self._holes()
        self._cuts()

    # --- profil -------------------------------------------------------------
    def _profiles(self, silhouettes):
        c, L = self.cfg, self.L
        ref = c.get("silhouetteRef")
        ws = float(c.get("widthScale", 1.0))
        self.spine = c.get("spine") or [[0, 0], [1, 0]]
        if ref:
            sil = silhouettes(ref["file"])
            t0, t1 = ref.get("span", [0.0, 1.0])
            s = L * (t1 - t0) * float(ref.get("widthScale", 1.0))
            flip = -1.0 if ref.get("flipX") else 1.0
            R = [[t0 + (t1 - t0) * t, flip * x * s] for t, x in sil["right"]]
            Lf = [[t0 + (t1 - t0) * t, flip * x * s] for t, x in sil["left"]]
            if flip < 0:
                R, Lf = Lf, R
            if "leftUntil" in ref:      # ust kosesi kopmus levha: yan profil burada biter, cevre obur yana dogru capraz kapanir
                Lf = [k for k in Lf if k[0] <= t0 + (t1 - t0) * ref["leftUntil"]]
            if "rightUntil" in ref:
                R = [k for k in R if k[0] <= t0 + (t1 - t0) * ref["rightUntil"]]
            for k in (R, Lf):
                k[0][0] = min(k[0][0], t0 + 0.002) if t0 > 0 else 0.0
                if k[-1][0] > t1 - 0.02:
                    k[-1][0] = t1
            tip = 0.5 * (R[-1][1] + Lf[-1][1])
            if "tipX" in ref:
                sh = (float(ref["tipX"]) - tip) / max(1e-6, t1)
                R = [[t, x + sh * t] for t, x in R]
                Lf = [[t, x + sh * t] for t, x in Lf]
                tip = float(ref["tipX"])
            if t1 > 0.999 and abs(R[-1][1] - Lf[-1][1]) < 0.02:
                R[-1][1] = Lf[-1][1] = tip
            if not c.get("spine"):
                ts = np.linspace(0, t1, 9)
                mid = 0.5 * (interp_np(R, ts) + interp_np(Lf, ts))
                self.spine = [[float(a), float(b)] for a, b in zip(ts, mid)]
            self.t_end = t1
            self.right, self.left = R, Lf
        else:
            w = c["width"]
            wb = c.get("backWidth", w)
            if c.get("smoothProfile", True):
                w, wb, self.spine = g.smooth_keys(w), g.smooth_keys(wb), g.smooth_keys(self.spine)
            ts = sorted({round(k[0], 5) for ks in (w, wb, self.spine) for k in ks})
            self.right = [[t, interp(self.spine, t) + max(0.0, interp(w, t)) * ws] for t in ts]
            self.left = [[t, interp(self.spine, t) - max(0.0, interp(wb, t)) * ws] for t in ts]
            self.t_end = 1.0
        self.tip_x = interp(self.spine, self.t_end) if not ref else 0.5 * (self.right[-1][1] + self.left[-1][1])
        if not ref and interp(self.cfg["width"], 1.0) < 1e-4:
            self.tip_x = self.right[-1][1]
        tp = self.cfg.get("tip")          # gorsel uc govdenin ustundeki asili parcadaysa: [x, z] metre
        self.tip_override = (tp[0], 0.0, tp[1]) if tp else None
        # yukseklik icin yumusatilmis yanlar (basamak ve centikler kalinligi bozmasin)
        ts = np.linspace(0, self.t_end, 41)
        k = np.ones(5) / 5.0
        self._ts = ts
        pad = lambda a: np.convolve(np.r_[a[:1], a[:1], a, a[-1:], a[-1:]], k, "valid")
        self._sr = np.maximum(pad(interp_np(self.right, ts)), interp_np(self.right, ts) * 0.0 + interp_np(self.spine, ts) + 1e-4)
        self._sl = np.minimum(pad(interp_np(self.left, ts)), interp_np(self.spine, ts) - 1e-4)
        self.thickness = self.cfg.get("thickness", [[0, 0.011], [1, 0.004]])

    def xz(self, u, t):
        s = interp(self.spine, t)
        a = interp(self.right, t) - s
        b = s - interp(self.left, t)
        return (s + u * (a if u > 0 else b), self.L * t)

    def pt(self, p, cfg):
        """Tarif noktasi: varsayilan (u, t); cfg["space"] == "m" ise dogrudan (x, z) metre."""
        return (p[0], p[1]) if cfg.get("space") == "m" else self.xz(p[0], p[1])

    def half_width(self, t):
        return 0.5 * (interp(self.right, t) - interp(self.left, t))

    def _side_points(self, keys, sign):
        """Yan profil + disler ve centikler (noktalar cevre boyunca)."""
        L = self.L
        pts = [(x, t * L) for t, x in keys]
        mods = []
        side_name = "edge" if sign > 0 else "back"
        for n in self.cfg.get("notches") or []:
            if n.get("side", "edge") in (side_name, "both"):
                w = n.get("width", 0.05) * 0.5
                d = n.get("depth", 0.01)
                skew = n.get("skew", 0.0)
                if n.get("shape", "v") == "square":
                    mods.append((n["t"] - w, n["t"] + w, [(-d, n["t"] - w * 0.98), (-d, n["t"] + w * 0.98)]))
                else:
                    mods.append((n["t"] - w, n["t"] + w, [(-d, n["t"] + skew * w)]))
        for f in self.features:
            if f.get("kind") != "teeth" or f.get("side", "back") not in (side_name, "both"):
                continue
            cnt = int(f.get("n", 5))
            a, b = f.get("from", 0.1), f.get("to", 0.6)
            for i in range(cnt):
                u = (i + 0.5) / cnt
                t = a + (b - a) * u
                half = (b - a) / cnt * 0.5 * f.get("fill", 0.8)
                grow = interp(f.get("grow", [[0, 1], [1, 1]]), u)
                out = f.get("out", 0.015) * grow
                tip_t = t + f.get("sweep", 1.0) * half * 1.6
                if f.get("hook"):
                    mods.append((t - half, t + half, [(out * 0.42, t + half * 0.15), (out, tip_t), (out * 0.12, t + half * 0.72)]))
                else:
                    mods.append((t - half, t + half, [(out, tip_t)]))
        # Uctan dibe dogru islenir: bir disin yukari sarkan ucu, ustundeki disin yerlestirilmesiyle silinmesin.
        for t0, t1, ins in sorted(mods, reverse=True):
            if t0 < 0.005 or t1 > self.t_end - 0.005:
                continue
            p0, p1 = (interp(keys, t0), t0 * L), (interp(keys, t1), t1 * L)
            new = [(interp(keys, clamp(t, t0, t1)) + sign * d, t * L) for d, t in ins]
            # araliktaki eski noktalari cikar
            idx0 = next((i for i, q in enumerate(pts) if q[1] > p0[1] + 1e-6), len(pts))
            idx1 = next((i for i, q in enumerate(pts) if i >= idx0 and q[1] > p1[1] + 1e-6), len(pts))
            pts[idx0:idx1] = [p0] + new + [p1]
        bs = self.cfg.get("base")
        if bs:      # balcaga giren omuz: dipte dar, "shoulder" yukseklikte tam genislik
            z0, half, z1 = bs.get("z", 0.02), bs.get("half", 0.02), bs.get("shoulder", 0.06)
            cx = interp(self.spine, 0.0)
            top = [q for q in pts if q[1] > z1 + 1e-6]
            pts = [(cx + sign * half, z0), (cx + sign * bs.get("neck", half), z0 + (z1 - z0) * 0.45),
                   (interp(keys, z1 / L) + sign * bs.get("flare", 0.0), z1)] + top
        return pts

    def _contour(self):
        rs, ls = self._side_points(self.right, 1), self._side_points(self.left, -1)
        poly = rs + ls[::-1]
        out = []
        for q in poly:
            if not out or math.hypot(q[0] - out[-1][0], q[1] - out[-1][1]) > 8e-4:
                out.append(q)
        if math.hypot(out[0][0] - out[-1][0], out[0][1] - out[-1][1]) < 8e-4:
            out.pop()
        self.contour = g.ccw(out)
        self.segs = g.ring_segs(self.contour)

    def _holes(self):
        self.holes = []
        for f in self.features:
            if f.get("kind") != "window":
                continue
            if "outline" in f:
                self.holes.append([self.pt(q, f) for q in f["outline"]])
                continue
            a, b = f["from"], f["to"]
            cnt = int(f.get("n", 1))
            gap = f.get("gap", 0.02)
            for i in range(cnt):
                t0 = a + (b - a) * i / cnt + (gap * 0.5 if cnt > 1 else 0)
                t1 = a + (b - a) * (i + 1) / cnt - (gap * 0.5 if cnt > 1 else 0)
                tc = 0.5 * (t0 + t1)
                cx = self.xz(f.get("u", 0.0), tc)[0]
                rx = f.get("width", 0.02) * 0.5 * interp(f.get("grow", 1.0), (i + 0.5) / cnt, 1.0)
                rz = (t1 - t0) * self.L * 0.5
                shape = f.get("shape", "lens")
                if shape == "lens":
                    pts = [(rx * math.sin(math.pi * k / 8), -rz * math.cos(math.pi * k / 8)) for k in range(8)]
                    pts += [(-x, -z) for x, z in pts]
                elif shape == "slot":
                    c = min(rx, rz * 0.4)
                    pts = [(rx, -rz + c), (rx, rz - c), (0, rz), (-rx, rz - c), (-rx, -rz + c), (0, -rz)]
                else:
                    pts = g.named_outline(shape, rx, rz)
                tilt = math.tan(math.radians(f.get("tilt", 0.0)))
                self.holes.append([(cx + x, tc * self.L + z + x * tilt) for x, z in pts])
        self.hole_segs = np.concatenate([g.ring_segs(h) for h in self.holes]) if self.holes else None

    # --- kirilma ------------------------------------------------------------
    def _cuts(self):
        fr, rng, L = self.frac, random.Random(self.seed * 7 + 3), self.L
        pat = fr.get("pattern", "shear")
        self.cut_paths, self.cut_ts = [], []
        if pat == "none":
            self.bands = []
            return
        gap = fr.get("gap", 0.008)
        cuts = fr.get("cuts")
        if cuts is None and "paths" not in fr:
            n = int(fr.get("count", 3))
            z0, z1 = fr.get("zone", [0.45, 0.92])
            cuts = [z0 + (z1 - z0) * (i + 0.5) / n + rng.uniform(-0.2, 0.2) * (z1 - z0) / n for i in range(n)]
        jag = fr.get("jag", {"step": 0.0, "shear": 0.10, "shatter": 0.35}.get(pat, 0.1))
        for i, t in enumerate(sorted(cuts or [])):
            x0, x1 = interp(self.left, t), interp(self.right, t)
            w = x1 - x0
            tilt = 0.0 if pat == "step" else math.radians(fr.get("tilt", 30) + rng.uniform(-1, 1) * fr.get("tiltJitter", 5))
            if pat == "shatter" or fr.get("alternate"):
                tilt *= -1 if i % 2 else 1
            xm = 0.5 * (x0 + x1)
            us = [-1.5, -0.62, -0.08, 0.5, 1.5]
            pts = []
            for k, u in enumerate(us):
                x = xm + u * w * 0.5
                z = L * t - (x - xm) * math.tan(tilt)
                if 0 < k < 4:
                    z += rng.uniform(0.5, 1.0) * (1 if (k + i) % 2 else -1) * jag * w
                pts.append((x, z))
            self.cut_paths.append((pts, [gap * 0.5 * rng.uniform(0.8, 1.2) for _ in pts]))
            self.cut_ts.append(round(t, 3))
        for pd in fr.get("paths", []):
            pts = [self.pt(p, pd) for p in pd["path"]]
            gaps = [(p[2] if len(p) > 2 else pd.get("gap", gap)) * 0.5 for p in pd["path"]]
            self.cut_paths.append((pts, [max(1e-4, v) for v in gaps]))
            self.cut_ts.append(round(sum(q[1] for q in pts) / len(pts) / L, 3))
        self.bands = [g.path_band(p, h) for p, h in self.cut_paths]
        self.cut_ts.sort()

    # --- yukseklik ----------------------------------------------------------
    def grooves(self):
        out = []
        for f in self.features:
            if f.get("kind") != "groove":
                continue
            if "path" in f:
                key = [self.pt(p, f) for p in f["path"]]
                wk = [p[2] if len(p) > 2 else 1.0 for p in f["path"]]
            else:
                n = 10
                a, b = f.get("from", 0.06), f.get("to", 0.8)
                key = [self.xz(f.get("u", 0.0), a + (b - a) * i / n) for i in range(n + 1)]
                wk = [1.0] * (n + 1)
                if f.get("taper", True):
                    wk = [clamp(1.15 * math.sin(math.pi * clamp(0.04 + 0.96 * (i / n) ** 0.8, 0, 1)) ** 0.6, 0.12, 1) for i in range(n + 1)]
            half = f.get("width", 0.006)
            out.append((key, [half * w for w in wk], f))
        return out

    def body(self, P, section=None, scale=1.0):
        """Pah ve oluk olmadan govde yari kalinligi."""
        sec = self.sections[section or self.cfg.get("section", "diamond")]
        t = np.clip(P[:, 1] / self.L, 0, self.t_end)
        s = interp_np(self.spine, t)
        xr = s + (np.interp(t, self._ts, self._sr) - s) * scale
        xl = s + (np.interp(t, self._ts, self._sl) - s) * scale
        qe = np.clip((xr - P[:, 0]) / np.maximum(1e-5, xr - s), 0, 1)
        qb = np.clip((P[:, 0] - xl) / np.maximum(1e-5, s - xl), 0, 1)
        right = P[:, 0] >= s
        he = interp_np(sec["edge"], qe)
        hb = interp_np(sec.get("back", sec["edge"]), qb)
        return interp_np(self.thickness, t) * np.where(right, he, hb)

    def height(self, P, raw=False):
        c = self.cfg
        H = self.body(P)
        bw = c.get("edgeBevel", 0.008)
        t = np.clip(P[:, 1] / self.L, 0, self.t_end)
        s = interp_np(self.spine, t)
        th = interp_np(self.thickness, t)
        e = np.where(P[:, 0] >= s, c.get("edgeHeight", 0.0), c.get("backHeight", c.get("edgeHeight", 0.0)))
        d = g.dist_polylines(P, self.segs)
        H = np.minimum(H, th * (e + (1 - e) * np.clip(d / bw, 0, 1)))
        if self.hole_segs is not None:
            dh = g.dist_polylines(P, self.hole_segs)
            H = np.minimum(H, th * (0.5 + 0.5 * np.clip(dh / (bw * 0.6), 0, 1)))
            rim = c.get("windowRim", 0.0)
            if rim:
                H = H + th * rim * np.clip(1 - dh / (bw * 1.2), 0, 1) * (d > bw)
        if not raw:
            for path, hw, f in self._groove_cache():
                dist, w = g.dist_path(P, path, hw)
                inner = w * f.get("floor", 0.6)
                k = np.clip((w - dist) / np.maximum(1e-6, w - inner), 0, 1)
                H = H * (1 - f.get("depth", 0.4) * k)
        return np.maximum(H, 0.0)

    def _groove_cache(self):
        if not hasattr(self, "_gc"):
            self._gc = self.grooves()
        return self._gc

    def surface(self, x, z):
        return float(self.height(np.array([[x, z]]), raw=True)[0])

    # --- parcalar -----------------------------------------------------------
    def build(self):
        c, rng = self.cfg, self.rng
        L, bw = self.L, c.get("edgeBevel", 0.008)
        facet = c.get("facet", 0.0)
        facet = facet if isinstance(facet, dict) else {"amount": float(facet)}
        amt = float(facet.get("amount", 0.0))
        frng = random.Random(int(facet.get("seed", c.get("facetSeed", self.seed))))
        lines, points, offsets = [], [], {}
        jag = facet.get("ring", 0.55 if amt > 0 else 0.0)
        rj = [1.0 + jag * frng.uniform(-0.75, 1.0) for _ in range(400)]
        all_segs = self.segs if self.hole_segs is None else np.concatenate([self.segs, self.hole_segs])
        dens = g.densify(self.contour, c.get("maxSeg", 0.09))
        ring = g.inset_ring(dens, bw, all_segs, True, (lambda i, n: rj[i % 400]) if jag else None)
        lines.append((ring, True))
        for h in self.holes:
            lines.append((g.inset_ring(g.densify(h, 0.06), bw * 0.6, all_segs, False), True))
        sec = self.sections[c.get("section", "diamond")]
        ridge = c.get("ridge", sec.get("ridge", False))
        if ridge:
            n = int(c.get("ridgePoints", 10))
            top = 1.0 if self.half_width(self.t_end) < 2e-3 else self.t_end
            pl = [self.xz(0.0, top * i / n) for i in range(n + 1)]
            pl[-1] = (self.tip_x, L * top) if top >= 0.999 else pl[-1]
            lines.append((pl, False))
        for q in c.get("creases", []):
            for sgn in (1, -1):
                lines.append(([self.xz(sgn * (1 - q), 0.02 + (self.t_end - 0.1) * i / 8) for i in range(9)], False))
        for path, hw, f in self._groove_cache():
            hw = [max(w, 8e-4) for w in hw]
            lines.append((g.path_band(path, hw), True))
            lines.append((g.path_band(path, [w * f.get("floor", 0.6) for w in hw]), True))
        kite_off = []
        if amt > 0 and facet.get("mode") == "kite":
            # Kasitli yarilma duzlemleri: sirttan paha gidip gelen zincir, fay yonune egik uzun ucurtma fasetler verir.
            # Zincir kisit cizgisidir; ic noktalar yuksek, dis noktalar alcak oldugu icin her faset bir duzlem gibi okunur.
            skew = math.tan(math.radians(facet.get("tilt", -40)))
            ui, uo = facet.get("inner", 0.24), facet.get("outer", 0.66)
            for side in (1, -1):
                n = int(facet.get("count", 9))
                chain = []
                for i in range(n + 1):
                    t = 0.06 + (self.t_end - 0.16) * (i + (0.0 if side > 0 else 0.5) + frng.uniform(-0.16, 0.16)) / n
                    inner_pt = i % 2 == 0
                    x, z = self.xz(side * (ui if inner_pt else uo) * frng.uniform(0.9, 1.1), clamp(t, 0.03, self.t_end - 0.04))
                    z -= (x - interp(self.spine, clamp(t, 0, 1))) * skew * 0.5
                    chain.append(((x, z), (0.10 if inner_pt else -amt * frng.uniform(0.7, 1.0))))
                P = np.array([c[0] for c in chain])
                ok = g.point_in_poly(P, self.contour) & (g.dist_polylines(P, all_segs) > bw * 1.15)
                for h in self.holes:
                    ok &= ~g.point_in_poly(P, h)
                for path, hw, f in self._groove_cache():
                    dist, w = g.dist_path(P, path, hw)
                    ok &= dist > w + 0.003
                for path, hw in self.cut_paths:
                    dist, w = g.dist_path(P, path, hw)
                    ok &= dist > w + 0.004
                run = []
                for (pt, off), k in zip(chain, list(ok)):
                    if k:
                        run.append(pt)
                        points.append(pt)
                        kite_off.append(off)
                    if (not k or pt == chain[-1][0]) and len(run) > 1:
                        lines.append((run, False))
                    if not k:
                        run = []
        # yontma fasetleri: boya uzamis, seyrek ve rastgele yukseklikli noktalar
        elif amt > 0:
            count = int(facet.get("count", 26))
            stretch = facet.get("stretch", 2.6)
            chosen = []
            area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(self.contour, self.contour[1:] + self.contour[:1])) * 0.5
            rad = 0.95 * math.sqrt(abs(area) / max(1, count) / stretch)
            for _ in range(count * 60):
                t = frng.uniform(0.02, self.t_end - 0.03)
                q = self.xz(frng.uniform(-0.78, 0.78), t)
                if all(math.hypot(q[0] - p[0], (q[1] - p[1]) / stretch) > rad * 0.8 for p in chosen):
                    chosen.append(q)
                if len(chosen) >= count:
                    break
            if chosen:
                P = np.array(chosen)
                ok = (g.point_in_poly(P, self.contour)) & (g.dist_polylines(P, all_segs) > bw * 1.25)
                for h in self.holes:
                    ok &= ~g.point_in_poly(P, h)
                for path, hw, f in self._groove_cache():
                    dist, w = g.dist_path(P, path, hw)
                    ok &= dist > w + 0.003
                for path, hw in self.cut_paths:
                    dist, w = g.dist_path(P, path, hw)
                    ok &= dist > w + 0.004
                points = [tuple(p) for p, k in zip(chosen, ok) if k]
        fp = np.array(points) if points else None
        fo = np.array(kite_off if kite_off else [frng.uniform(-1.0, 0.55) * amt for _ in points]) if points else None

        def height_fn(P):
            H = self.height(P)
            if fp is not None:      # faset noktalari ve pah halkasi kendi yuksekliginde oynar
                D = ((P[:, None, :] - fp[None]) ** 2).sum(2)
                k = D.argmin(1)
                hit = D[np.arange(len(P)), k] < 1e-8
                H = np.where(hit, H * (1 + fo[k]), H)
            return H

        core_lines = [(p, hw, f) for p, hw, f in self._groove_cache() if f.get("mat")]

        def mat_fn(C):
            m = np.full(len(C), MAT[c.get("mat", "obsidian")])
            for path, hw, f in core_lines:
                dist, w = g.dist_path(C, path, hw)
                m[dist < w * (f.get("floor", 0.6) * 0.5 + 0.5)] = MAT[f["mat"]]
            return m

        def edge_fn(P):
            return np.clip(1 - g.dist_polylines(P, all_segs) / bw, 0, 1)

        wall = MAT[c.get("wallMat", c.get("mat", "obsidian"))]
        if c.get("backWallMat"):      # kopma yuzu: sirt duvari baska malzeme (ornegin oz)
            back, front = MAT[c["backWallMat"]], wall
            wall = lambda x, z: back if x < interp(self.spine, clamp(z / L, 0, 1)) - 0.004 else front

        shards = g.relief("shard", self.contour, height_fn, mat_fn, holes=self.holes, bands=self.bands, lines=lines,
                          points=points, wall_mat=wall,
                          cut_wall_mat=MAT[self.frac.get("wallMat", "core")], max_seg=c.get("maxSeg", 0.09), edge_fn=edge_fn)
        shards.sort(key=lambda p: min(v.z for v in p.v))
        drng = random.Random(self.seed * 13 + 5)
        count = len(shards)
        explicit = self.frac.get("rest") or []
        for k, p in enumerate(shards):
            p.name = "shard%d" % k
            p.blade_map = 1.0
            p.phase = drng.random()
            p.shard = (k + 1) / (count + 1)
            if k == 0 or self.frac.get("pattern", "shear") == "none":
                continue
            cx = p.center().x - interp(self.spine, clamp(p.center().z / L, 0, 1))
            side = (1 if cx > 0 else -1) if abs(cx) > 0.008 else drng.choice((-1, 1))
            amount, spread = self.frac.get("drift", 0.08), self.frac.get("spread", 0.1)
            x = clamp(k / max(1, count - 1), 0, 1)
            weight = 0.35 + 0.65 * x * x * (3 - 2 * x)
            p.drift = Vector((side * amount * drng.uniform(0.35, 1.0), amount * drng.uniform(-0.55, 0.55),
                              spread * weight * drng.uniform(0.6, 1.1))) * weight
            step = self.frac.get("restStep", 0.0)
            pat = self.frac.get("pattern", "shear")
            if k - 1 < len(explicit):
                dx, dz = explicit[k - 1][0], explicit[k - 1][1]
                rot = math.radians(explicit[k - 1][2]) if len(explicit[k - 1]) > 2 else 0.0
            elif pat == "step":
                dx, dz, rot = step * (1 if k % 2 else -1), 0.0, 0.0
            elif pat == "shatter":
                dx, dz, rot = drng.uniform(-1, 1) * step, drng.uniform(0, 1) * step, drng.uniform(-1, 1) * 0.03
            else:
                dx, dz, rot = step * (1 if k % 2 else -1) * (1 if k < count - 1 else 0), 0.0, 0.0
            cen = p.center()
            p.transform(Matrix.Translation(Vector((dx, 0, dz))) @ Matrix.Translation(cen)
                        @ Matrix.Rotation(rot, 4, 'Y') @ Matrix.Translation(-cen))
        self.shards = shards
        parts = list(shards)
        parts += self._layers(shards)
        parts += self._core()
        parts += self._loose(drng)
        parts += self._strings(drng)
        return parts

    def _sub_outline(self, a, b, se, sb, n=16, shape=None):
        """Bicagin a..b araliginda, yanlari se/sb oraninda daraltilmis cevre."""
        R, Lf = [], []
        for i in range(n + 1):
            v = i / n
            t = a + (b - a) * v
            k = interp(shape, v, 1.0) if shape else 1.0
            R.append(self.xz(max(1e-3, interp(se, v) * k), t))
            Lf.append(self.xz(-max(1e-3, interp(sb, v) * k), t))
        poly = []
        for q in R + Lf[::-1]:
            if not poly or math.hypot(q[0] - poly[-1][0], q[1] - poly[-1][1]) > 1e-3:
                poly.append(q)
        return poly

    def _layers(self, shards):
        """Katmanlar: govdenin ustunde yukselen ikinci/ucuncu plaka (sirt rayi, zirh plakasi)."""
        out = []
        for f in self.features:
            if f.get("kind") != "layer":
                continue
            a, b = f.get("from", 0.0), f.get("to", 0.5)
            poly = ([self.pt(q, f) for q in f["outline"]] if "outline" in f else
                    self._sub_outline(a, b, f.get("edge", f.get("scale", 0.5)), f.get("back", f.get("scale", 0.5)),
                                      shape=f.get("shape")))
            segs = g.ring_segs(poly)
            bev, lift = f.get("bevel", 0.004), f.get("lift", 0.003)
            holes = [h for h in self.holes if f.get("windows", False)]
            hs = np.concatenate([g.ring_segs(h) for h in holes]) if holes else None

            def hfn(P, segs=segs, hs=hs, bev=bev, lift=lift):
                d = g.dist_polylines(P, segs)
                if hs is not None:
                    d = np.minimum(d, g.dist_polylines(P, hs))
                base = self.height(P, raw=True)
                return base + lift * (0.15 + 0.85 * np.clip(d / bev, 0, 1))

            all_s = segs if hs is None else np.concatenate([segs, hs])
            lines = [(g.inset_ring(g.densify(poly, 0.06), bev, all_s), True)]
            if f.get("ridge"):
                lines.append(([self.xz(0, a + (b - a) * i / 8) for i in range(9)], False))
            for h in holes:
                lines.append((g.inset_ring(g.densify(h, 0.06), bev, all_s, False), True))
            mat = MAT[f.get("mat", "metal")]
            res = g.relief("layer", poly, hfn, lambda C, m=mat: np.full(len(C), m), holes=holes,
                           bands=self.bands if f.get("cut", True) else [], lines=lines, wall_mat=mat, cut_wall_mat=mat,
                           max_seg=0.07, edge_fn=lambda P, s=all_s, bv=bev: np.clip(1 - g.dist_polylines(P, s) / bv, 0, 1))
            for p in res:
                if f.get("surface"):
                    p.surf = {mat: f["surface"]}
                if len(shards) > 1:     # katman parcasi, altindaki kabuk parcasiyla birlikte kopar
                    cz = p.center()
                    best = min(shards, key=lambda s: min((Vector((b_[0], 0, b_[1])) - Vector((cz.x, 0, cz.z))).length
                                                         for b_ in s.bp))
                    p.drift, p.phase, p.shard = best.drift.copy(), best.phase, best.shard
                    off = sum(((v - Vector((b_[0], v.y, b_[1]))) for v, b_ in zip(best.v, best.bp)), Vector()) / len(best.v)
                    p.transform(Matrix.Translation(Vector((off.x, 0, off.z))))
                out.append(p)
        return out

    def _core(self):
        cc = self.cfg.get("coreBlade", {})
        if not cc.get("enabled", True):
            return []
        a, b = cc.get("from", 0.02), min(cc.get("until", 0.985), self.t_end)
        sc = cc.get("scale", 0.55)
        n = 14
        sw = [[0, sc], [0.9, sc], [1, 0.02]] if cc.get("pointed", True) else sc
        poly = self._sub_outline(a, b, sw, sw, n)
        if cc.get("outline"):
            poly = [self.xz(u, t) for u, t in cc["outline"]]
        segs = g.ring_segs(poly)
        th = cc.get("thickness", 0.6)
        rng = random.Random(self.seed * 3 + 1)
        pts, off = [], []
        for i in range(int(cc.get("facets", 18))):
            t = a + (b - a) * (i + rng.random()) / max(1, int(cc.get("facets", 18)))
            q = self.xz(rng.uniform(-0.55, 0.55) * sc, t)
            pts.append(q)
            off.append(rng.uniform(-0.45, 0.25))
        if pts:
            P = np.array(pts)
            ok = g.point_in_poly(P, poly) & (g.dist_polylines(P, segs) > 0.003)
            pts = [p for p, k in zip(pts, ok) if k]
            off = [o for o, k in zip(off, ok) if k]
        fp, fo = np.array(pts) if pts else None, np.array(off)
        fa = self.cfg.get("facet", 0.0)
        kite = isinstance(fa, dict) and fa.get("mode") == "kite"
        fa = float(fa.get("amount", 0.0)) if isinstance(fa, dict) else float(fa)
        # yonlu fasette iki alcak nokta arasinda uzun ucgen gerilir; oz onun da altinda kalmali
        lim = 0.72 * (1 - fa) if kite else 0.9 * (1 - 0.8 * fa)
        holes = []
        if self.holes:
            for h in self.holes:
                holes.append(g.inset_ring(h, 0.006, self.hole_segs, False))

        def hfn(P):
            t = np.clip(P[:, 1] / self.L, 0, self.t_end)
            d = g.dist_polylines(P, segs)
            base = interp_np(self.thickness, t) * th * (0.22 + 0.78 * np.clip(d / 0.012, 0, 1))
            if fp is not None:
                D = ((P[:, None, :] - fp[None]) ** 2).sum(2)
                k = D.argmin(1)
                base = np.where(D[np.arange(len(P)), k] < 1e-8, base * (1 + fo[k]), base)
            # oz kabugu delmesin: kabuk fasetleri asagi oynasa bile altinda kalir (yalniz yarikta gorunur)
            return np.maximum(np.minimum(base, self.height(P) * lim), 8e-4)

        parts = g.relief("core", poly, hfn, lambda C: np.full(len(C), CORE), holes=holes,
                         lines=[(g.inset_ring(g.densify(poly, 0.07), 0.009, segs, True), True)], points=pts,
                         wall_mat=CORE, max_seg=0.08)
        for i, p in enumerate(parts):
            p.name = "core%d" % i
            p.texel = 0.7
        return parts

    def _loose(self, rng):
        """Bicaktan kopmus, yerinde asili duran plakalar (cevre u,t ya da metre)."""
        out = []
        for i, f in enumerate(self.frac.get("loose", [])):
            poly = [self.pt(q, f) for q in f["outline"]]
            segs = g.ring_segs(poly)
            h, bev = f.get("thickness", 0.012), f.get("bevel", 0.016)
            mat = MAT[f.get("mat", "obsidian")]
            cx = sum(p[0] for p in poly) / len(poly)
            cz = sum(p[1] for p in poly) / len(poly)
            q = [(cx + rng.uniform(-0.2, 0.2) * 0.02, cz + rng.uniform(-0.5, 0.5) * 0.04)]
            parts = g.relief("shard_loose", poly,
                             lambda P, s=segs, hh=h, bb=bev: hh * np.clip(g.dist_polylines(P, s) / bb, 0.06, 1),
                             lambda C, m=mat: np.full(len(C), m),
                             lines=[(g.inset_ring(poly, bev, segs, True, lambda k, n: 0.6 + 0.4 * ((k * 7) % 5) / 4), True)],
                             points=q, wall_mat=mat, max_seg=0.2,
                             edge_fn=lambda P, s=segs, bb=bev: np.clip(1 - g.dist_polylines(P, s) / bb, 0, 1))
            for p in parts:
                d = f.get("drift") or [rng.uniform(-0.08, 0.08) + (0.06 if cx > 0 else -0.06), rng.uniform(-0.06, 0.06),
                                       rng.uniform(0.08, 0.2)]
                p.name = "shard_loose%d" % i
                p.drift, p.phase, p.shard = Vector(d), rng.random(), 0.9
                p.transform(Matrix.Translation(Vector((0, f.get("y", 0.0), 0))))
                out.append(p)
        return out

    def _strings(self, rng):
        """Pencere icinde gerili isik telleri; "broken" listesindekiler kopuktur."""
        out = []
        for f in self.features:
            if f.get("kind") != "strings":
                continue
            broken = set(f.get("broken", []))
            lines = f["lines"]        # [[[u,t],[u,t]], ...]
            r = f.get("radius", 0.0022)
            mat = MAT[f.get("mat", "core")]
            for i, (a, b) in enumerate(lines):
                A, B = Vector((self.xz(*a)[0], 0, self.xz(*a)[1])), Vector((self.xz(*b)[0], 0, self.xz(*b)[1]))
                d = B - A
                nrm = Vector((-d.z, 0, d.x)).normalized()
                if i in broken:
                    for s, (p0, p1, sg) in enumerate(((A, A + d * 0.36, 1), (B, B - d * 0.30, -1))):
                        e = p1 - p0
                        curl = [p0 + e * k + nrm * sg * (0.030 * k * k) + Vector((0, 0.012 * k * k * sg, 0)) for k in (0, 0.35, 0.7, 1.0)]
                        path = g.spline(curl, 7)
                        p = g.sweep("string%d%d" % (i, s), path, "round5", [r * (1 - 0.8 * k / 7) for k in range(8)],
                                    [r * (1 - 0.8 * k / 7) for k in range(8)], mat, texel=0.5)
                        p.drift, p.phase = Vector((0.02 * sg, 0.02, 0.01)), rng.random()
                        out.append(p)
                else:
                    path = [A.lerp(B, k / 4) for k in range(5)]
                    out.append(g.sweep("string%d" % i, path, "round5", r, r, mat, texel=0.5))
                for q in (A, B):      # tel mandali
                    peg = g.lathe("peg", [(0.0, -0.0105), (0.0042, -0.0085), (0.0046, 0), (0.0042, 0.0085), (0.0, 0.0105)], 6, TRIM,
                                  texel=0.5)
                    peg.transform(Matrix.Translation(q) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
                    out.append(peg)
        return out

    # --- bicak haritasi: R kazima, G isiyan kazima, B kirik yakinligi | R kenar cizgisi, G ic gradyan, B pencere kenari
    def maps(self, ppm=1100):
        xs = [p[0] for p in self.contour]
        zs = [p[1] for p in self.contour]
        pad = 0.01
        x0, z0 = min(xs) - pad, min(zs) - pad
        w, h = max(xs) - min(xs) + 2 * pad, max(zs) - min(zs) + 2 * pad
        ppm = min(ppm, 2000 / h)
        W, Hh = int(w * ppm), int(h * ppm)
        gx, gz = np.meshgrid(x0 + (np.arange(W) + 0.5) / W * w, z0 + (np.arange(Hh) + 0.5) / Hh * h)
        P = np.column_stack([gx.ravel(), gz.ravel()])
        a = np.zeros((len(P), 3), dtype=np.float32)
        b = np.zeros((len(P), 3), dtype=np.float32)
        d = g.dist_polylines(P, self.segs)
        b[:, 0] = np.exp(-(d / 0.0016) ** 2)
        bw = self.cfg.get("edgeBevel", 0.008)
        b[:, 1] = np.clip((0.56 * bw - d) / (0.10 * bw), 0, 1)      # parlatilmis pah bandi: oyun olceginde ~1 px kenar okumasi
        if self.hole_segs is not None:
            b[:, 2] = np.exp(-(g.dist_polylines(P, self.hole_segs) / 0.0028) ** 2)
        glow = [(p, hw) for p, hw in self.cut_paths] + [(p, hw) for p, hw, f in self._groove_cache() if f.get("mat") in ("core", "crystal")]
        for path, hw in glow:
            dist, wd = g.dist_path(P, path, hw)
            a[:, 2] = np.maximum(a[:, 2], np.exp(-np.maximum(0, dist - wd) / 0.009))
        for f in self.features:
            if f.get("kind") != "engrave":
                continue
            ch = 1 if f.get("glow") else 0
            for pl, width in engrave_lines(self, f):
                pl = np.asarray(pl, dtype=float)
                lo, hi = pl.min(0) - 0.006, pl.max(0) + 0.006
                sel = np.flatnonzero((P[:, 0] > lo[0]) & (P[:, 0] < hi[0]) & (P[:, 1] > lo[1]) & (P[:, 1] < hi[1]))
                if not len(sel):
                    continue
                dist = g.dist_polylines(P[sel], np.stack([pl[:-1], pl[1:]], axis=1))
                v = np.clip((width - dist) / (width * 0.6) + 0.35, 0, 1)
                a[sel, ch] = np.maximum(a[sel, ch], v)
        return {"a": a.reshape(Hh, W, 3), "b": b.reshape(Hh, W, 3), "origin": (x0, z0), "size": (w, h)}


# ----------------------------------------------------------------------------
# Kazima desenleri (bicak haritasina cizilir)
# ----------------------------------------------------------------------------
def engrave_lines(blade, f):
    rng = random.Random(int(f.get("seed", blade.seed)))
    a, b = f.get("from", 0.08), f.get("to", 0.8)
    u0 = f.get("u", 0.0)
    w = f.get("line", 0.0011)
    kind = f.get("pattern", "glyphs")
    span = f.get("span", 0.5)          # yerel yari genislige orani
    L = blade.L
    out = []

    def at(v, off):
        """v: 0-1 aralik; off: -1..1 yanal (span icinde)."""
        t = a + (b - a) * v
        c = blade.xz(u0, t)[0]
        return (c + off * span * blade.half_width(t), L * t)

    if kind == "border":
        for sgn in ((1, -1) if not f.get("oneSide") else (1,)):
            out.append(([at(i / 30, sgn) for i in range(31)], w))
    elif kind == "glyphs":
        n = int(f.get("n", 10))
        size = (b - a) * L / n * 0.36
        for i in range(n):
            cx, cz = at((i + 0.5) / n, 0)
            size_x = min(size, span * blade.half_width(a + (b - a) * (i + 0.5) / n))
            grid = [(x, z) for x in (-1, 0, 1) for z in (-1, 0, 1)]
            pts = rng.sample(grid, 5)
            poly = [(cx + x * size_x, cz + z * size) for x, z in pts]
            out.append((poly[:3], w))
            out.append((poly[2:], w))
            if rng.random() < 0.5:
                out.append(([(cx - size_x, cz - size * 1.25), (cx + size_x, cz - size * 1.25)], w))
    elif kind == "scroll":
        n = int(f.get("n", 7))
        stem = [at(i / 60, 0.35 * math.sin(math.pi * n * i / 60)) for i in range(61)]
        out.append((stem, w))
        for i in range(n):
            v = (i + 0.5) / n
            sgn = 1 if i % 2 == 0 else -1
            cx, cz = at(v, -0.28 * sgn)
            R = min((b - a) * L / n * 0.42, span * blade.half_width(a + (b - a) * v) * 0.62)
            pl = []
            for k in range(23):
                ph = k / 22
                ang = sgn * (ph * 4.4 - 1.2)
                r_ = R * (1 - 0.86 * ph)
                pl.append((cx + sgn * r_ * math.cos(ang), cz + r_ * math.sin(abs(ang)) * (1 if ang * sgn > 0 else -1)))
            out.append((pl, w))
            out.append(([at(v - 0.35 / n, 0.1 * sgn), at(v - 0.1 / n, 0.72 * sgn), at(v + 0.2 / n, 0.95 * sgn)], w * 0.8))
    elif kind == "chevron":
        n = int(f.get("n", 12))
        for i in range(n):
            v = (i + 0.5) / n
            dv = f.get("rise", 0.35) / n
            out.append(([at(v - dv, -1), at(v + dv, 0), at(v - dv, 1)], w))
    elif kind == "constellation":
        n = int(f.get("n", 9))
        pts = [at((i + rng.random() * 0.7) / n, rng.uniform(-0.9, 0.9)) for i in range(n)]
        out.append((pts, w * 0.6))
        for q in pts:
            s = rng.uniform(0.004, 0.009)
            out.append(([(q[0] - s, q[1]), (q[0] + s, q[1])], w * 0.8))
            out.append(([(q[0], q[1] - s * 1.8), (q[0], q[1] + s * 1.8)], w * 0.8))
    elif kind == "circuit":
        n = int(f.get("n", 6))
        for i in range(n):
            off = -0.9 + 1.8 * i / max(1, n - 1)
            pl, v = [at(0, off)], 0.0
            while v < 1:
                v2 = min(1.0, v + rng.uniform(0.06, 0.2))
                pl.append(at(v2, off))
                off = clamp(off + rng.choice((-0.35, 0, 0.35)), -1, 1)
                pl.append(at(min(1.0, v2 + 0.012), off))
                v = v2 + 0.012
            out.append((pl, w * 0.8))
    elif kind == "ribs":
        n = int(f.get("n", 16))
        for i in range(n):
            v = (i + 0.5) / n
            out.append(([at(v, -1), at(v + 0.3 / n, -0.3), at(v + 0.45 / n, 0.25)], w * (1.4 - v * 0.6)))
    elif kind == "ripples":
        n = int(f.get("n", 5))
        for k in range(n):
            off = -0.85 + 1.7 * k / max(1, n - 1)
            out.append(([at(i / 48, clamp(off + 0.16 * math.sin(i * 0.55 + k * 1.3), -1, 1)) for i in range(49)], w * 0.8))
    return out


# ----------------------------------------------------------------------------
# Motif islemleri
# ----------------------------------------------------------------------------
class Ctx:
    def __init__(self, blade, seed, rarity, scale=1.0, origin=(0, 0, 0)):
        self.blade, self.rarity, self.scale = blade, rarity, scale
        self.rng = random.Random(seed)
        self.origin = Vector(origin)
        self.base_half = 0.5 * (interp(blade.right, 0.0) - interp(blade.left, 0.0)) if blade else 0.04


def v3(p):
    return Vector((p[0], 0.0, p[1])) if len(p) == 2 else Vector(p)


def op_limb(o, ctx):
    n = int(o.get("n", 10))
    path = g.spline([v3(p) for p in o["path"]], n, o.get("curve", True))
    m = len(path) - 1
    w = [interp(o["w"], i / m) for i in range(m + 1)]
    d = [interp(o.get("d", 0.008), i / m) for i in range(m + 1)]
    return [g.sweep("limb", path, o.get("section", "hex"), w, d, MAT[o.get("mat", "metal")],
                    up=o.get("up", (0, 1, 0)), twist=math.radians(o.get("twist", 0)), smooth=o.get("smooth"))]


def outline_of(o, key="outline"):
    out = o[key]
    if isinstance(out, dict):
        return g.named_outline(out["kind"], out["rx"], out["rz"], out.get("rzDown"), out.get("waist", 0.2))
    pts = [tuple(p) for p in out]
    if o.get("symmetric"):
        pts = pts + [(-x, z) for x, z in reversed(pts) if abs(x) > 1e-6]
    return pts


def op_plate(o, ctx):
    poly = outline_of(o)
    holes = [[tuple(p) for p in h] for h in o.get("holes", [])]
    if o.get("symmetric"):
        holes += [[(-x, z) for x, z in h] for h in holes if min(x for x, _ in h) > 0]
    segs = np.concatenate([g.ring_segs(poly)] + [g.ring_segs(h) for h in holes])
    bev, h, rim = o.get("bevel", 0.005), o.get("h", 0.009), o.get("rim", 0.35)
    mat = MAT[o.get("mat", "metal")]
    lines = [(g.inset_ring(g.densify(poly, 0.08), bev, segs), True)]
    lines += [(g.inset_ring(g.densify(q, 0.08), bev, segs, False), True) for q in holes]
    ridge = o.get("ridges", [])
    if o.get("symmetric"):
        ridge = ridge + [[(-p[0],) + tuple(p[1:]) for p in pl] for pl in ridge if max(abs(p[0]) for p in pl) > 1e-6]
    RP = [(p[0], p[1], p[2]) for pl in ridge for p in pl]
    for pl in ridge:
        lines.append(([(p[0], p[1]) for p in pl], False))
    rp = np.array(RP) if RP else None

    def hfn(P):
        H = h * (rim + (1 - rim) * np.clip(g.dist_polylines(P, segs) / bev, 0, 1))
        if rp is not None:
            D = ((P[:, None, :] - rp[None, :, :2]) ** 2).sum(2)
            k = D.argmin(1)
            H = np.where(D[np.arange(len(P)), k] < 1e-7, rp[k, 2], H)
        return H

    parts = g.relief("plate", poly, hfn, lambda C: np.full(len(C), mat), holes=holes, lines=lines, wall_mat=mat,
                     max_seg=o.get("maxSeg", 0.08), smooth=o.get("smooth"),
                     edge_fn=lambda P: np.clip(1 - g.dist_polylines(P, segs) / bev, 0, 1))
    for p in parts:
        p.bp = [None] * len(p.bp)
    return parts


def op_stack(o, ctx):
    mat = MAT[o.get("mat", "metal")]
    return [g.stack("stack", outline_of(o), [tuple(l) for l in o["levels"]], mat, y=o.get("y", 0.0),
                    both=o.get("both", True), center=tuple(o.get("center", (0, 0))))]


def op_gem(o, ctx):
    """Yuvali kristal: pahli tas + (istege bagli) metal cerceve."""
    poly = outline_of(o)
    h = o.get("h", 0.012)
    out = [g.stack("gem", poly, [(1.0, h * 0.35), (0.94, h * 0.62), (0.52, h), (0.0, h * 1.12)] if o.get("point", True)
                   else [(1.0, h * 0.35), (0.9, h * 0.75), (0.55, h)], MAT[o.get("mat", "crystal")], edge_level=2)]
    bz = o.get("bezel")
    if bz:
        k = 1.0 + bz.get("grow", 0.12)
        path = [Vector((x * k, 0, z * k)) for x, z in g.ccw(poly)]
        for sgn in (-1, 1):
            out.append(g.sweep("bezel", [p + Vector((0, sgn * h * bz.get("lift", 0.45), 0)) for p in path], "diamond",
                               bz.get("w", 0.004), bz.get("d", 0.005), MAT[bz.get("mat", "trim")], closed=True))
    return out


def op_arc(o, ctx):
    """Halka / kirik hale yayi. ends: uc kesim bicimi; "breaks" araliklari ayri parcalar olarak birakir."""
    cx, cz = o.get("center", (0, 0))
    R, rz = o["radius"], o.get("radiusZ", o["radius"])
    a0, a1 = o.get("from", 0), o.get("to", 360)
    plane = o.get("plane", "xz")
    segs = [[a0, a1]]
    for ang, gap in o.get("breaks", []):
        nxt = []
        for s0, s1 in segs:
            if s0 < ang < s1:
                nxt += [[s0, ang - gap * 0.5], [ang + gap * 0.5, s1]]
            else:
                nxt.append([s0, s1])
        segs = nxt
    out = []
    closed = len(segs) == 1 and abs(a1 - a0) >= 359.9
    for si, (s0, s1) in enumerate(segs):
        n = max(3, int(math.ceil(abs(s1 - s0) / o.get("step", 13))))
        path, w, d = [], [], []
        for i in range(n if closed else n + 1):
            u = i / n
            a = math.radians(s0 + (s1 - s0) * u)
            q = (cx + R * math.cos(a), cz + rz * math.sin(a))
            path.append(Vector((q[0], 0, q[1])) if plane == "xz" else Vector((q[0], q[1], 0)))
            uu = ((s0 + (s1 - s0) * u) - a0) / max(1e-6, a1 - a0)
            w.append(interp(o.get("w", 0.006), uu))
            d.append(interp(o.get("d", 0.006), uu))
        up = (0, 1, 0) if plane == "xz" else (0, 0, 1)
        p = g.sweep("arc%d" % si, path, o.get("section", "bevelbox"), w, d, MAT[o.get("mat", "trim")], closed=closed, up=up,
                    smooth=o.get("smooth", 25))
        if len(segs) > 1 and o.get("breakDrift") and si > 0:
            c = p.center() - Vector((cx, 0, cz))
            p.drift = c.normalized() * o["breakDrift"] if c.length > 1e-6 else Vector()
            p.phase = ctx.rng.random()
        out.append(p)
    return out


def op_lathe(o, ctx):
    return [g.lathe("lathe", o["profile"], int(o.get("sides", 10)), MAT[o.get("mat", "metal")], squash=o.get("squash", 1.0),
                    phase=math.radians(o.get("phase", 0)), smooth=o.get("smooth", 30), lobes=o.get("lobes", 0), lobe=o.get("lobe", 0.0))]


def op_crystal(o, ctx):
    return [g.crystal("crystal", v3(o["from"]), v3(o["to"]), o["r"], ctx.rng, int(o.get("sides", 6)), MAT[o.get("mat", "crystal")],
                      o.get("jitter", 0.12), tuple(o.get("waist", (0.16, 0.62))), squash=o.get("squash", 1.0))]


def op_scroll(o, ctx):
    """Filigran: govde noktalari ve sonunda logaritmik sarmal. onBlade=true ise bicak yuzeyine oturur."""
    pts = [v3(p) for p in o.get("path", [])]
    if o.get("onBlade") == "uv":
        pts = [Vector((ctx.blade.xz(p[0], p[1])[0], 0, ctx.blade.xz(p[0], p[1])[1])) for p in o["path"]]
    sp = o.get("spiral")
    if sp:
        r0, turns, sgn = sp["r"], sp.get("turns", 1.2), sp.get("dir", 1)
        e = pts[-1]
        d = (pts[-1] - pts[-2]).normalized() if len(pts) > 1 else Vector((0, 0, 1))
        nrm = Vector((-d.z, 0, d.x)) * sgn
        c = e + nrm * r0
        start = math.atan2((e - c).z, (e - c).x)
        k = int(8 * turns) + 1
        for i in range(1, k + 1):
            u = i / k
            a = start + sgn * u * turns * 2 * math.pi
            rr = r0 * (1 - 0.8 * u)
            cc = c
            pts.append(cc + Vector((math.cos(a) * rr, 0, math.sin(a) * rr)))
    n = int(o.get("n", max(8, 3 * len(pts))))
    path = g.spline(pts, n)
    if o.get("onBlade"):
        for p in path:
            p.y = -(ctx.blade.surface(p.x, p.z) + o.get("lift", 0.001))
    else:
        for p in path:
            p.y += o.get("y", 0.0)
    m = len(path) - 1
    w = [interp(o.get("w", [[0, 0.0022], [1, 0.0012]]), i / m) for i in range(m + 1)]
    return [g.sweep("scroll", path, o.get("section", "diamond"), w, [x * o.get("flat", 1.0) for x in w],
                    MAT[o.get("mat", "trim")], texel=0.6)]


def op_chain(o, ctx):
    """Gercek halkali zincir: yol boyunca birbirine dik gecen baklalar."""
    pts = [v3(p) for p in o["path"]]
    r, wire, stretch = o.get("link", 0.006), o.get("wire", 0.0016), o.get("stretch", 1.5)
    pitch = 2 * r * stretch - 2.4 * wire
    dense = g.spline(pts, 40)
    total = sum((b - a).length for a, b in zip(dense, dense[1:]))
    n = max(2, int(total / pitch))
    nodes = g.spline(pts, n)
    out = None
    for i in range(n):
        a, b = nodes[i], nodes[i + 1]
        t = (b - a).normalized()
        ref = Vector((0, 1, 0)) if abs(t.y) < 0.9 else Vector((1, 0, 0))
        s1 = (ref - t * ref.dot(t)).normalized()
        s2 = t.cross(s1)
        side, up = (s1, s2) if i % 2 else (s2, s1)
        c = (a + b) * 0.5
        loop = [c + t * (r * stretch * math.cos(q)) + side * (r * math.sin(q)) for q in (2 * math.pi * k / 8 for k in range(8))]
        link = g.sweep("link", loop, "tri", wire, wire, MAT[o.get("mat", "trim")], closed=True, up=up, smooth=60, texel=0.35)
        out = link if out is None else out.join(link)
    out.texel = 0.35
    return [out]


def op_tassel(o, ctx):
    """Puskul: dugum + egri, sivrilen iplikler."""
    top = v3(o["at"])
    L, n, R = o.get("length", 0.08), int(o.get("strands", 7)), o.get("spread", 0.012)
    mat = MAT[o.get("mat", "metal")]
    knot = g.lathe("knot", [(0.0, 0.004), (R * 0.55, 0.002), (R * 0.62, -0.006), (R * 0.4, -0.012), (0.0, -0.013)], 7,
                   MAT[o.get("knotMat", "trim")], texel=0.6, center=top)
    out = [knot]
    tass = None
    for i in range(n):
        a = 2 * math.pi * i / n
        wob = ctx.rng.uniform(-0.3, 0.3)
        pts = [top + Vector((math.cos(a) * R * 0.3, math.sin(a) * R * 0.3, -0.008)),
               top + Vector((math.cos(a + wob) * R * 0.8, math.sin(a + wob) * R * 0.8, -L * 0.45)),
               top + Vector((math.cos(a + wob) * R * 1.1 + o.get("sway", 0.0), math.sin(a) * R, -L * ctx.rng.uniform(0.88, 1.08)))]
        p = g.sweep("strand", g.spline(pts, 5), "tri", [R * 0.22, R * 0.34, R * 0.36, R * 0.32, R * 0.2, 0.0],
                    [R * 0.16] * 5 + [0.0], mat, texel=0.45)
        tass = p if tass is None else tass.join(p)
    tass.surf = {mat: o.get("surface", "cloth")}
    return out + [tass]


def op_ribbon(o, ctx):
    """Kumas serit: dalgali, ucu sivri, iki yuzlu ince lamba."""
    n = int(o.get("n", 10))
    path = g.spline([v3(p) for p in o["path"]], n)
    for i, p in enumerate(path):
        p.y += o.get("wave", 0.008) * math.sin(i / n * math.pi * 2 * o.get("waves", 1.2))
    w = [interp(o.get("w", 0.012), i / n) for i in range(n + 1)]
    mat = MAT[o.get("mat", "metal")]
    p = g.sweep("ribbon", path, "diamond", w, [0.0012] * (n + 1), mat, texel=0.6, twist=math.radians(o.get("twist", 20)))
    p.surf = {mat: o.get("surface", "cloth")}
    return [p]


def op_cage(o, ctx):
    """Kafes: donel profil uzerinde burgulu cubuklar."""
    bars, tw = int(o.get("bars", 4)), math.radians(o.get("twist", 90))
    prof = g.smooth_keys([[z, r] for r, z in sorted(o["profile"], key=lambda q: q[1])], 10)
    out = None
    for b in range(bars):
        path = []
        for i, (z, r) in enumerate(prof):
            a = 2 * math.pi * b / bars + tw * i / (len(prof) - 1) + math.radians(o.get("phase", 0))
            path.append(Vector((r * math.cos(a), r * math.sin(a), z)))
        ups = [Vector((p.x, p.y, 0)) if math.hypot(p.x, p.y) > 1e-5 else Vector((1, 0, 0)) for p in path]
        p = g.sweep("bar", path, o.get("section", "diamond"), o.get("w", 0.0022), o.get("d", 0.0022), MAT[o.get("mat", "trim")],
                    ups=ups, texel=0.6)
        out = p if out is None else out.join(p)
    return [out]


OPS = {"limb": op_limb, "plate": op_plate, "stack": op_stack, "gem": op_gem, "arc": op_arc, "lathe": op_lathe,
       "crystal": op_crystal, "scroll": op_scroll, "chain": op_chain, "tassel": op_tassel, "ribbon": op_ribbon, "cage": op_cage}


def run_ops(ops, ctx, tag):
    """Islem listesini calistirir. Ortak alanlar: at, rot, scale, mirror, faces, repeat, drift, surface, minRarity, texel."""
    out = []
    for oi, o in enumerate(ops or []):
        if ctx.rarity < o.get("minRarity", 0) or ctx.rarity > o.get("maxRarity", 99):
            continue
        rep = o.get("repeat", {"n": 1})
        for k in range(int(rep.get("n", 1))):
            parts = OPS[o["op"]](o, ctx)
            at = Vector(v3(o.get("at", (0, 0)))) + Vector(v3(rep.get("step", (0, 0)))) * k
            if o["op"] == "tassel":
                at = Vector(v3(rep.get("step", (0, 0)))) * k
            rot = math.radians(o.get("rot", 0) + rep.get("rot", 0) * k)
            rotz = math.radians(o.get("rotZ", 0) + rep.get("rotZ", 0) * k)
            sc = o.get("scale", 1.0) * rep.get("scale", 1.0) ** k
            base_in_place = o.get("onBlade") and o["op"] == "scroll"
            m = (Matrix.Translation(at) @ Matrix.Rotation(rotz, 4, 'Z') @ Matrix.Rotation(-rot, 4, 'Y') @ Matrix.Scale(sc, 4))
            world = Matrix.Identity(4) if base_in_place else Matrix.Translation(ctx.origin) @ Matrix.Scale(ctx.scale, 4)
            for p in parts:
                p.name = "%s_%d_%s" % (tag, oi, p.name)
                if not base_in_place:
                    p.transform(world @ m)
                if o.get("surface") and o["op"] not in ("tassel", "ribbon"):
                    p.surf = {**p.surf, MAT[o.get("mat", "metal")]: o["surface"]}
                if "texel" in o:
                    p.texel = o["texel"]
                if o.get("drift"):
                    p.drift = Vector(o["drift"])
                    p.phase = ctx.rng.random()
                p.auto_charts()
                group = [p]
                for axis, flag in (("y", o.get("faces") == "both"), ("x", o.get("mirror") == "x")):
                    if not flag:
                        continue
                    new = []
                    for q in group:
                        if q.drift.length > 1e-9:
                            s = (-1, 1, 1) if axis == "x" else (1, -1, 1)
                            c = q.copy().transform(Matrix.Diagonal((*s, 1)))
                            c.surf = getattr(q, "surf", {})
                            c.drift = Vector((q.drift.x * s[0], q.drift.y * s[1], q.drift.z))
                            c.phase = (q.phase + 0.5) % 1.0
                            new += [q, c]
                        else:
                            sf = getattr(q, "surf", {})
                            q = q.with_mirror(axis)
                            q.surf = sf
                            new.append(q)
                    group = new
                out += group
    return out


# ----------------------------------------------------------------------------
# Kabza
# ----------------------------------------------------------------------------
def helix(radius, z0, z1, turns, seg, phase=0.0, direction=1):
    n = max(6, int(abs(turns) * seg))
    pts, ups = [], []
    for i in range(n + 1):
        u = i / n
        a = phase + direction * 2 * math.pi * turns * u
        r = radius(u) if callable(radius) else radius
        pts.append(Vector((r * math.cos(a), r * math.sin(a), z0 + (z1 - z0) * u)))
        ups.append(Vector((math.cos(a), math.sin(a), 0)))
    return pts, ups


def build_grip(grip, rings_mat=TRIM):
    """Kabza: govde + gercek sargi. AF_Wrap yuvasi yalniz kabzada kullanilir (denetim bunu olcer)."""
    L, r = grip.get("length", 0.18), grip.get("radius", 0.0145)
    style = grip.get("wrapStyle", "spiral")
    th = grip.get("wrapThickness", 0.0016)
    top, bot = grip.get("top", -0.002), -L
    swell = grip.get("swell", 0.0)
    inner = r - th * (1.0 if style != "plain" else 0.0)
    rad = lambda u: inner * (1.0 + swell * math.sin(math.pi * u) - 0.05 * u)
    out = []
    prof = [(rad(i / 8), top + (bot - top) * i / 8) for i in range(9)]
    out.append(g.lathe("grip", prof, 10, WRAP, smooth=60, texel=0.8))
    span = abs(bot - top)
    if style == "spiral":
        turns = grip.get("turns", max(4, round(span / 0.026)))
        pitch = span / turns
        hw = pitch * grip.get("cover", 0.60)
        pts, ups = helix(rad, top - hw * 0.5, bot + hw * 0.5, turns, 11)
        # ust uste binen deri serit: bir kenari kalkik
        sec = [(1, -0.2), (0.8, 0.45), (-0.55, 1.0), (-1, 0.9), (-1, -0.2)]
        out.append(g.sweep("wrap", pts, sec, hw, th, WRAP, ups=ups, smooth=35, texel=0.8))
    elif style == "cross":
        turns = grip.get("turns", max(2, round(span / 0.052)))
        hw = grip.get("ribbon", 0.0042)
        for k, (dr, ph) in enumerate(((1, 0.0), (-1, 0.0), (1, math.pi), (-1, math.pi))):
            base = (lambda u, kk=k: rad(u) + (0.0007 if kk % 2 else 0.0))
            pts, ups = helix(base, top - hw, bot + hw, turns, 8, ph, dr)
            p = g.sweep("wrap%d" % k, pts, "half", hw, th, WRAP, ups=ups, smooth=45, texel=0.6)
            p.surf = {WRAP: "wrapOver"}
            out.append(p)
    elif style == "cord":
        turns = grip.get("turns", max(8, round(span / 0.011)))
        hw = span / turns * 0.5
        pts, ups = helix(rad, top - hw, bot + hw, turns, 8)
        out.append(g.sweep("wrap", pts, "half", hw * 0.98, th, WRAP, ups=ups, smooth=50, texel=0.6))
    elif style == "scales":
        rows = int(grip.get("rows", max(6, round(span / 0.018))))
        for i in range(rows):
            z = top + (bot - top) * (i + 0.5) / rows
            h = span / rows
            u = (i + 0.5) / rows
            out.append(g.lathe("wrap%d" % i, [(rad(u) + th, z + h * 0.5), (rad(u) + th * 0.9, z + h * 0.1), (rad(u) + th * 0.05, z - h * 0.5)],
                               8, WRAP, phase=(math.pi / 8) * (i % 2), smooth=None, texel=0.6))
    for rz in grip.get("rings", []):
        z = top + (bot - top) * rz
        k = r * grip.get("ringScale", 1.14)
        out.append(g.lathe("ring", [(r * 0.9, z + 0.0075), (k * 0.96, z + 0.0070), (k, z + 0.0045), (k * 0.95, z + 0.0015),
                                    (k * 0.95, z - 0.0015), (k, z - 0.0045), (k * 0.96, z - 0.0070), (r * 0.9, z - 0.0075)],
                           12, rings_mat, smooth=25, texel=0.8))
    if grip.get("vineTurns"):
        pts, ups = helix(lambda u: r * 1.05, top - 0.004, bot + 0.004, grip["vineTurns"], 12)
        out.append(g.sweep("vine", pts, "diamond", 0.0016, 0.0014, rings_mat, ups=ups, texel=0.5))
    return out


def orbiters(count, blade, rng, mat=CRY):
    out = []
    for i in range(int(count)):
        t = 0.38 + 0.5 * (i + rng.random() * 0.6) / max(1, count)
        side = 1 if i % 2 == 0 else -1
        x = (interp(blade.right, min(t, blade.t_end)) if side > 0 else interp(blade.left, min(t, blade.t_end)))
        base = Vector((x + side * rng.uniform(0.022, 0.045), rng.uniform(-0.012, 0.012), blade.L * t))
        size = rng.uniform(0.022, 0.042)
        p = g.crystal("orbiter%d" % i, base, base + Vector((side * size * 0.25, 0, size * 2.1)), size * 0.36, rng, 4, mat, 0.05, (0.34, 0.46))
        p.drift = Vector((side * rng.uniform(0.04, 0.09), rng.uniform(-0.05, 0.05), rng.uniform(0.02, 0.08)))
        p.phase, p.shard = rng.random(), 0.95
        out.append(p)
    return out
