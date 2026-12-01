"""TempoBlade Character Factory - giysi/zirh/kumas parcalari (tarifteki 'parts' turleri).

Her parca turu  fn(ctx, mod, p)  imzasindadir ve PARTS sozlugune kayitlidir.
Yeni parca turu eklemek = fonksiyon yazip @part("ad") ile kaydetmek.
Genel alanlar: chart ('arm*', 'leg*', 'foot*' iki yana acilir), mirror (govde haritasinda
th isaretini cevirip ikinci kopya uretir), weights, look.
"""
import math

import numpy as np

import char_core as cc
from char_core import strip, shell, solid, hull_solid, unit, smoothstep, interp_rows

PARTS = {}


def part(name):
    def deco(fn):
        PARTS[name] = fn
        return fn
    return deco


class Ctx:
    def __init__(self, body, charts, spec):
        self.body, self.ch, self.spec = body, charts, spec
        self.rng = np.random.default_rng(spec.get("seed", 1))
        self.panels, self.groups, self.src = {}, {}, {}
        self.off_scale = spec.get("offScale", {})        # {'arm': 0.8, 'leg': 0.7, 'torso': 0.9, 'robe': 1}

    def off(self, chart):
        return self.off_scale.get(chart.rstrip("LR*") if chart[:3] in ("arm", "leg") else chart, 1.0)

    def source(self, key):
        """Agirlik kaynagi: parcanin yakinindaki yanlis uzuvdan agirlik bulasmasin."""
        if key not in self.src:
            b = self.body
            tab = {
                "torso": dict(exclude=["*ForeArm", "*Hand", "Head", "*Foot", "*Toe"]),
                "trunk": dict(include=["Hips", "Spine", "Spine1", "Spine2", "Neck"]),
                "neck": dict(include=["Neck", "Spine2", "Head", "LeftShoulder", "RightShoulder"]),
                "armL": dict(include=["LeftArm", "LeftForeArm", "LeftShoulder", "LeftHand", "Spine2"]),
                "armR": dict(include=["RightArm", "RightForeArm", "RightShoulder", "RightHand", "Spine2"]),
                "legL": dict(include=["LeftUpLeg", "LeftLeg", "LeftFoot", "Hips"]),
                "legR": dict(include=["RightUpLeg", "RightLeg", "RightFoot", "Hips"]),
                "footL": dict(include=["LeftLeg", "LeftFoot", "LeftToeBase"]),
                "footR": dict(include=["RightLeg", "RightFoot", "RightToeBase"]),
                "all": dict(),
            }
            if key not in tab and key.startswith("arm"):     # kopya kol: armBL -> _B
                S, x = ("Left" if key.endswith("L") else "Right"), "_" + key[3:-1]
                tab[key] = dict(include=[S + n + x for n in ("Arm", "ForeArm", "Shoulder", "Hand")] + ["Spine2", "Spine1"])
            self.src[key] = b.skin_source(**tab.get(key, {}))
        return self.src[key]

    def body_weights(self, P, chart="torso"):
        key = {"robe": "torso", "head": "neck"}.get(chart, chart)
        P = np.asarray(P).reshape(-1, 3)
        W = self.source(key).sample(P)
        return self.sharpen_arm(P, W) if key == "torso" else W

    def sharpen_arm(self, P, W, lo=0.22, hi=0.85):
        """Koltuk alti: govde yanindaki zayif kol etkisini keser (kol kalkinca yarasa kanadi olusmasin).
        Omuz ustunde (z > 1.50) agirlik oldugu gibi kalir."""
        k = 1 - smoothstep(1.46, 1.52, P[:, 2])
        for S in ("Left", "Right"):
            c = self.body.bw(S + "Arm")
            a = W[:, c]
            n = a * (1 - k) + smoothstep(lo, hi, a) * k
            rest = np.maximum(1 - a, 1e-6)
            f = (1 - n) / rest
            full = a > 0.999                           # tamamen kol: dokunma
            other = W * np.where(full, 1.0, f)[:, None]
            other[:, c] = np.where(full, a, n)
            W = other
        return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


# ------------------------------------------------------------ kumas zincir gruplari

def define_groups(ctx):
    for h in ctx.spec.get("helperBones", []):
        cc.add_helper_bone(ctx.body, **h)
    for g in ctx.spec.get("clothGroups", []):
        rec = dict(g)
        meta = dict(stiffness=g.get("stiffness", 0.35), damping=g.get("damping", 0.25),
                    gravity=g.get("gravity", 0.35), radius=g.get("radius", 0.04), group=g["name"], maxAngle=g.get("maxAngle", 55))
        rec["chains"] = []
        if "points" in g:
            pts = np.array(g["points"], float)
            bone_pts = cc.scale_head(pts, ctx.spec.get("headScale", 1.0)) if g.get("parent") == "Head" else pts
            ids = ctx.body.add_cloth_chain(g["name"], bone_pts, g.get("parent", "Hips"), **meta)
            rec["chains"].append((None, pts, ids))
        else:
            c = ctx.ch[g["chart"]]
            ts = np.array(g["t"], float)
            off = np.array(g.get("off", [0.03] * len(ts)), float)
            for k, th in enumerate(g["thetas"]):
                pts = c.pos(np.full(len(ts), float(th)), ts, off)
                nm = g["name"] + ("_" + "ABCDEFGHIJKLMNOP"[k] if len(g["thetas"]) > 1 else "")
                ids = ctx.body.add_cloth_chain(nm, pts, g.get("parent", "Hips"), **meta)
                rec["chains"].append((float(th), pts, ids))
        ctx.groups[g["name"]] = rec


def chain_long(x, n):
    """x: 0 kok eklem .. n uc. Dondurur: (attach, agirliklar[..., n])."""
    x = np.asarray(x, float)
    attach = 1 - smoothstep(-0.05, 0.45, x)
    w = np.zeros(x.shape + (n,))
    f = np.clip(x - 0.5, 0, n - 1)
    i = np.minimum(f.astype(int), max(n - 2, 0))
    fr = smoothstep(0.15, 0.85, f - i)
    if n == 1:
        w[..., 0] = 1
    else:
        np.put_along_axis(w, i[..., None], (1 - fr)[..., None], -1)
        np.put_along_axis(w, (i + 1)[..., None], fr[..., None], -1)
    return attach, w * (1 - attach)[..., None]


def cloth_weights(ctx, group, P, TH, T, Wtop):
    """P[...,3], TH/T harita konumlari (serbest zincirde None), Wtop: ust kenarin beden agirligi."""
    g = ctx.groups[group]
    sh = P.shape[:-1]
    W = np.zeros(sh + (cc.MAX_BONES,))
    attach_all = np.zeros(sh)
    chains = g["chains"]
    if "points" in g:
        _, pts, ids = chains[0]
        best = np.full(sh, 1e9)
        x = np.zeros(sh)
        for k in range(len(pts) - 1):
            a, b = pts[k], pts[k + 1]
            d = b - a
            t = ((P - a) @ d) / (d @ d)
            tc = np.clip(t, 0 if k else -1, 1 if k < len(pts) - 2 else 2)
            q = a + tc[..., None] * d
            ds = np.linalg.norm(P - q, axis=-1)
            m = ds < best
            best = np.where(m, ds, best)
            x = np.where(m, k + tc, x)
        att, w = chain_long(x, len(ids))
        attach_all = att
        for k, b in enumerate(ids):
            W[..., b] += w[..., k]
    else:
        ths = np.array([c[0] for c in chains])
        ts = np.array(g["t"], float)
        x = np.interp(-T, -ts, np.arange(len(ts))) if ts[0] > ts[-1] else np.interp(T, ts, np.arange(len(ts)))
        att, w = chain_long(x, len(ts) - 1)
        attach_all = att
        rel = TH
        if len(ths) == 1:
            lat = [np.ones(sh)]
        else:
            c0 = ths.mean()
            rel = (TH - c0 + 180) % 360 - 180
            o = np.argsort(ths - c0)
            s = (ths - c0)[o]
            lat = [None] * len(ths)
            if g.get("wrap"):                         # bedeni ceviren grup: son ve ilk zincir arkada da birlesir
                m = len(s)
                ext = np.concatenate([[s[-1] - 360], s, [s[0] + 360]])
                pos = np.interp(rel, ext, np.arange(-1, m + 1))
                for r, ci in enumerate(o):
                    d = np.abs(pos - r)
                    lat[ci] = np.clip(1 - np.minimum(d, m - d), 0, 1)
            else:
                pos = np.interp(rel, s, np.arange(len(s)))
                for r, ci in enumerate(o):
                    lat[ci] = np.clip(1 - np.abs(pos - r), 0, 1)
        for (th, pts, ids), la in zip(chains, lat):
            for k, b in enumerate(ids):
                W[..., b] += w[..., k] * la
    W += Wtop * attach_all[..., None]
    leg = g.get("leg")                                # [on, yan, arka] uyluk takibi
    if leg and TH is not None:
        a = np.abs((TH + 180) % 360 - 180)
        k = np.interp(a, [0, 25, 90, 180], [0, leg[0], leg[1], leg[2]])
        lo, hi = g.get("legRamp", [0.86, 1.10])
        k = k * (1 - smoothstep(lo, hi, P[..., 2]))
        side = smoothstep(-0.07, 0.07, P[..., 0])
        bl, br = ctx.body.bw("LeftUpLeg"), ctx.body.bw("RightUpLeg")
        W *= (1 - k)[..., None]
        W[..., bl] += k * side
        W[..., br] += k * (1 - side)
    return W


def part_weights(ctx, p, P, TH, T, chart):
    w = p.get("weights", "body")
    sh = P.shape[:-1]
    if isinstance(w, dict):
        ww = {k.replace("*", "Left" if chart.endswith("L") else "Right"): v for k, v in w.items()}
        return np.broadcast_to(ctx.body.wrow(ww), sh + (cc.MAX_BONES,)).copy()
    if w == "plate":
        W = ctx.body_weights(P.reshape(-1, 3), chart).mean(0)
        return np.broadcast_to(W, sh + (cc.MAX_BONES,)).copy()
    if w == "body":
        src = p.get("source", chart)
        src = chart if src.endswith("*") else src
        return ctx.body_weights(P, src).reshape(sh + (cc.MAX_BONES,))
    # kumas grubu
    if len(sh) == 2:
        if ctx.groups[w].get("drapeBody"):            # zincirin ustunde kalan kumas bedenin kendi yuzeyini izler (pelerin sirtta yatar)
            Wtop = ctx.body_weights(P, p.get("source", "trunk")).reshape(sh + (cc.MAX_BONES,))
        else:
            top = ctx.body_weights(P[0], p.get("source", chart))
            Wtop = np.broadcast_to(top[None], sh + (cc.MAX_BONES,))
    else:
        Wtop = ctx.body_weights(P, p.get("source", chart)).reshape(sh + (cc.MAX_BONES,))
    return cloth_weights(ctx, w, P, TH, T, Wtop)


class PanelRef:
    """Kurulmus panelin (u,v) degerlendiricisi: dikis, nakis, isik damari bunun ustune oturur."""

    def __init__(self, us, vs, P, N, W):
        self.us, self.vs, self.P, self.N, self.W = us, vs, P, N, W

    def eval(self, u, v):
        u, v = np.asarray(u, float), np.asarray(v, float)
        x = np.interp(u, self.us, np.arange(len(self.us)))
        y = np.interp(v, self.vs, np.arange(len(self.vs)))
        j = np.clip(x.astype(int), 0, len(self.us) - 2)
        i = np.clip(y.astype(int), 0, len(self.vs) - 2)
        fx, fy = (x - j)[..., None], (y - i)[..., None]

        def s(A):
            return ((A[i, j] * (1 - fx) + A[i, j + 1] * fx) * (1 - fy) + (A[i + 1, j] * (1 - fx) + A[i + 1, j + 1] * fx) * fy)
        return s(self.P), unit(s(self.N)), s(self.W)


def expand(p, chart):
    """'arm*' -> armL, armR;  'mirror' -> iki kopya."""
    if chart.endswith("*"):
        return [(chart[:-1] + "L", 1), (chart[:-1] + "R", 1)]
    if p.get("mirror"):
        return [(chart, 1), (chart, -1)]
    return [(chart, 1)]


def tri_wave(x):
    return 2 * np.abs(2 * (x - np.floor(x + 0.5))) - 1


# ------------------------------------------------------------ panel: her seyin temeli

def panel_grid(ctx, p, c, sgn, k_off=1.0):
    """rows: [[thL, tL, thR, tR], ...] ustten alta. Izgara + harita koordinatlari."""
    rows = np.array(p["rows"], float)
    sub = p.get("sub", 2)
    k = len(rows)
    vs = np.unique(np.concatenate([np.linspace(i / (k - 1), (i + 1) / (k - 1), sub + 1) for i in range(k - 1)]).round(6))
    R = interp_rows(rows, ts=vs, smooth=p.get("smooth", False))
    if p.get("arcv", True):                          # v, yay uzunluguna gore
        mid = (R[:, [0, 1]] + R[:, [2, 3]]) / 2
        seg = np.hypot(np.radians(np.diff(mid[:, 0])) * 0.2, np.diff(mid[:, 1]))
        vv = np.concatenate([[0], np.cumsum(seg)])
        vv = vv / max(vv[-1], 1e-9)
    else:
        vv = vs
    nu = p.get("cols", 4)
    us = np.linspace(0, 1, nu + 1) if not isinstance(nu, list) else np.array(nu, float)
    extra = []
    if p.get("hem"):
        extra += [h[0] for h in p["hem"]]
    if p.get("pleat"):
        n = p["pleat"][0]
        ph = p["pleat"][2] if len(p["pleat"]) > 2 else 0.0
        extra += [x for x in ((m / 2 - ph) / n for m in range(-2, int(2 * n) + 4)) if 0 < x < 1]
    us = np.unique(np.concatenate([us, extra]).round(4)) if extra else us
    keep = [0]
    for i in range(1, len(us)):                       # cok dar sutunlari birlestir
        if us[i] - us[keep[-1]] > 0.018 or i == len(us) - 1:
            keep.append(i)
    us = us[keep]
    us[-1] = 1.0
    TH = R[:, 0:1] + (R[:, 2:3] - R[:, 0:1]) * us
    T = R[:, 1:2] + (R[:, 3:4] - R[:, 1:2]) * us
    if p.get("hem"):
        h = np.array(p["hem"], float)
        dz = np.interp(us, h[:, 0], h[:, 1])
        T = T + dz[None] * (vv[:, None] ** p.get("hemPow", 3))
    if p.get("hemTop"):
        h = np.array(p["hemTop"], float)
        T = T + np.interp(us, h[:, 0], h[:, 1])[None] * ((1 - vv[:, None]) ** p.get("hemTopPow", 2))
    off = interp_rows([[o] for o in (p["off"] if isinstance(p.get("off"), list) else [p.get("off", 0.01)])], ts=vv if p.get("offArc", True) else vs, smooth=True)[:, 0]
    OFF = np.repeat(off[:, None], len(us), 1)
    if p.get("offgrid") is not None:
        G = np.array(p["offgrid"], float)
        gv, gu = np.linspace(0, 1, G.shape[0]), np.array(p.get("offu", np.linspace(0, 1, G.shape[1])))
        tmp = np.array([np.interp(us, gu, G[r]) for r in range(G.shape[0])])
        OFF = OFF + np.array([np.interp(vs, gv, tmp[:, j]) for j in range(len(us))]).T
    if p.get("pleat"):
        n, amp, ph, pw = (list(p["pleat"]) + [0.0, 1.0][len(p["pleat"]) - 2:])[:4]
        OFF = OFF + tri_wave(us[None] * n + ph) * amp * (vv[:, None] ** pw)
    if p.get("bow"):                                  # enine kabarma (+) / cokme (-)
        OFF = OFF + p["bow"] * (1 - (2 * us[None] - 1) ** 2) * np.sin(np.pi * np.clip(vv, 0, 1))[:, None] ** 0.5
    if p.get("crumple"):
        rng = np.random.default_rng(p.get("seed", 7))
        a = p["crumple"]
        r = rng.normal(0, 1, OFF.shape)
        wid = np.abs(TH[:, -1] - TH[:, 0])
        a = a * np.clip(wid / max(wid.max() * 0.45, 1e-6), 0, 1)[:, None]
        OFF = OFF + r * a * np.sqrt(vv)[:, None]
        TH = TH + rng.normal(0, 1, TH.shape) * a * 60 * np.sqrt(vv)[:, None] * ((us > 0) & (us < 1))
    if c is None:
        return vs, vv, us, TH, T, OFF, None
    TH = TH * sgn
    OFF = OFF * k_off
    return vs, vv, us, TH, T, OFF, c.pos(TH, T, OFF)


@part("panel")
def make_panel(ctx, mod, p):
    for chart, sgn in expand(p, p.get("chart", "torso")):
        c = ctx.ch[chart]
        vs, vv, us, TH, T, OFF, P = panel_grid(ctx, p, c, sgn, ctx.off(chart))
        if p.get("drift"):
            d = np.array(p["drift"], float) * np.array([sgn, 1, 1])
            P = P + d * (vv[:, None, None] ** 2)
        if p.get("floor") is not None:
            P[..., 2] = np.maximum(P[..., 2], p["floor"])
        _, hint = c.dirs(TH, T)
        W = part_weights(ctx, p, P, TH, T, chart)
        finish_panel(ctx, mod, p, us, vv, P, W, hint, sgn)


def finish_panel(ctx, mod, p, us, vv, P, W, hint, sgn=1):
    thick = p.get("thick", 0.005)
    outer, n = shell(mod, P, W, p["look"], p.get("inner"), p.get("rim"), thick, hint, p.get("bevel", 0.0),
                     p.get("uvs", 1.0), p.get("closed", True), p.get("innerUv", 0.45))
    n, _ = cc.grid_normals(P, np.broadcast_to(hint, P.shape))
    ref = PanelRef(us, vv, P, n, W)
    if p.get("name"):
        ctx.panels[p["name"] + ("" if sgn > 0 or not p.get("mirror") else "_R")] = ref
    edge_trims(mod, p, P, n, W, thick)
    for ln in p.get("lines", []):
        panel_line(mod, ref, ln)


def edge_trims(mod, p, P, n, W, thick):
    for tr in p.get("trim", []):
        w, h, lk = tr.get("w", 0.012), tr.get("h", 0.0035), tr.get("look", "gold")
        ins = tr.get("inset", 0.0)
        loops = []
        for e in tr["edges"]:
            g = {"top": (P[0], n[0], W[0], P[1] - P[0]), "bottom": (P[-1], n[-1], W[-1], P[-2] - P[-1]),
                 "left": (P[:, 0], n[:, 0], W[:, 0], P[:, 1] - P[:, 0]),
                 "right": (P[:, -1], n[:, -1], W[:, -1], P[:, -2] - P[:, -1])}[e]
            loops.append((e, g))
        order = {"top": 0, "right": 1, "bottom": 2, "left": 3}
        if tr.get("join", True) and len(loops) > 1:
            # komsu kenarlari tek egri yap: saat yonunde sirala
            loops.sort(key=lambda x: order[x[0]])
            if "left" in tr["edges"] and "bottom" not in tr["edges"] and "top" in tr["edges"]:
                loops = [l for l in loops if l[0] == "left"] + [l for l in loops if l[0] != "left"]
            pp, nn, ww, ii = [], [], [], []
            for e, (a, b, c_, d) in loops:
                if e in ("bottom", "left"):
                    a, b, c_, d = a[::-1], b[::-1], c_[::-1], d[::-1]
                pp.append(a), nn.append(b), ww.append(c_), ii.append(d)
            cont = all(np.abs(pp[i][-1] - pp[i + 1][0]).max() < 1e-6 for i in range(len(pp) - 1))
            if cont:
                sets = [(np.concatenate(pp), np.concatenate(nn), np.concatenate(ww), np.concatenate(ii))]
            else:
                sets = list(zip(pp, nn, ww, ii))
        else:
            sets = [g for _, g in loops]
        for a, b, c_, d in sets:
            keep = [0] + [i for i in range(1, len(a)) if np.linalg.norm(a[i] - a[i - 1]) > 1e-4]
            a, b, c_, d = a[keep], b[keep], c_[keep], d[keep]
            if len(a) < 2:
                continue
            closed = np.linalg.norm(a[0] - a[-1]) < 1e-5 and len(a) > 3
            if closed:
                a, b, c_, d = a[:-1], b[:-1], c_[:-1], d[:-1]
            T = unit(np.roll(a, -1, 0) - np.roll(a, 1, 0)) if closed else unit(np.gradient(a, axis=0))
            inn = np.cross(b, T)
            s = np.sign((inn * d).sum())
            inn = unit(inn) * (s if s else 1)
            q = a + inn * (w / 2 - 0.0015 + ins) - b * 0.0005
            strip(mod, q, b, c_, w, h, lk, closed=closed, profile=tr.get("profile", "bar"), uvs=tr.get("uvs", 0.7))


def panel_line(mod, ref, ln):
    pts = np.array(ln["pts"], float)
    if ln.get("closed"):
        pts = np.vstack([pts, pts[:1]])
    out = [pts[0]]
    for a, b in zip(pts[:-1], pts[1:]):
        n = max(1, int(ln.get("sub", 2)))
        for k in range(1, n + 1):
            out.append(a + (b - a) * k / n)
    out = np.array(out)
    if ln.get("closed"):
        out = out[:-1]
    P, N, W = ref.eval(out[:, 0], out[:, 1])
    strip(mod, P + N * ln.get("lift", 0.0004), N, W, ln.get("w", 0.004), ln.get("h", 0.0015), ln.get("look", "gold"),
          closed=bool(ln.get("closed")), profile=ln.get("profile", "ridge"), uvs=ln.get("uvs", 0.7), taper=ln.get("taper", False))


@part("lines")
def make_lines(ctx, mod, p):
    """Kayitli panel(ler) uzerine egriler (isik dikisi, nakis)."""
    for ln in p["lines"]:
        panel_line(mod, ctx.panels[ln.get("on", p.get("on"))], {**{k: v for k, v in p.items() if k in ("look", "w", "h", "profile", "taper", "lift")}, **ln})


@part("chartline")
def make_chartline(ctx, mod, p):
    """Harita uzerinde egri: kayis, isik dikisi, piping. pts: [[th, t, off?], ...]"""
    for chart, sgn in expand(p, p.get("chart", "torso")):
        c = ctx.ch[chart]
        pts = np.array([list(q) + [p.get("off", 0.012)] * (3 - len(q)) for q in p["pts"]], float)
        n = p.get("n", (len(pts) - 1) * p.get("sub", 3) + 1)
        q = interp_rows(pts, n, smooth=p.get("smooth", False))
        th, t, off = q[:, 0] * sgn, q[:, 1], q[:, 2] * ctx.off(chart)
        P = c.pos(th, t, off)
        N = c.normal(th, t)
        W = part_weights(ctx, p, P, th, t, chart)
        strip(mod, P, N, W, p.get("w", 0.03), p.get("h", 0.005), p["look"], profile=p.get("profile", "bar"),
              closed=p.get("closed", False), uvs=p.get("uvs", 1.0), taper=p.get("taper", False))
        if p.get("name"):
            ctx.panels[p["name"]] = (P, N, W)


@part("tube")
def make_tube(ctx, mod, p):
    """Harita cevresinde kapali kabuk: kol, pantolon, cizme konci, manset, kemer, yaka."""
    for chart, sgn in expand(p, p["chart"]):
        c = ctx.ch[chart]
        t = p["t"]
        nt, nth = p.get("nt", 12), p.get("nth", 20)
        ts = interp_rows([[x] for x in t], nt + 1)[:, 0] if len(t) > 2 and not p.get("exact") else np.linspace(t[0], t[-1], nt + 1)
        if p.get("exact"):
            ts = np.array(t, float)
        th = np.linspace(0, 360, nth + 1) + p.get("phase", 0.0)
        TH, T = np.meshgrid(th, ts)
        f = np.linspace(0, 1, len(ts))
        off = p.get("off", 0.01)
        if isinstance(off, list):
            o = interp_rows([[x] for x in off], ts=f, smooth=not p.get("exact"))[:, 0] if not p.get("exact") or len(off) != len(ts) else np.array(off, float)
        else:
            o = np.full(len(ts), off)
        OFF = np.repeat(o[:, None], nth + 1, 1)
        for e, k in (("hemTop", 0), ("hemBottom", -1)):
            if p.get(e):
                h = np.array(p[e], float)
                a = (TH[0] + 180) % 360 - 180
                dz = np.interp(a, h[:, 0], h[:, 1], period=360)
                wt = np.clip(1 - np.abs(np.arange(len(ts)) - (0 if k == 0 else len(ts) - 1)) / max(1, p.get("hemRows", 2)), 0, 1)
                T = T + wt[:, None] * dz[None]
        for fo in p.get("folds", []):
            # keskin kirisiklar: eklem cevresinde baklava desenli ucgen dalga
            g = np.exp(-((T - fo["t"]) / fo["spread"]) ** 2)
            a = np.radians(TH - fo.get("th", 0.0))
            mask = (0.5 + 0.5 * np.cos(a)) ** fo.get("focus", 1.0)
            ph = (T - fo["t"]) / fo["pitch"] + fo.get("skew", 0.6) * np.abs(np.sin(a)) + fo.get("ph", 0)
            OFF = OFF + fo["amp"] * g * mask * tri_wave(ph)
        if p.get("facet"):                            # cokgenlesme: sutun basina rastgele ofset
            rng = np.random.default_rng(p.get("seed", 3))
            r = rng.normal(0, p["facet"], OFF.shape)
            r[:, -1] = r[:, 0]
            OFF = OFF + r
        for rg in p.get("ridge", []):                 # boyuna sirt: [th, yukseklik, genislik]
            a = np.abs((TH - rg[0] + 180) % 360 - 180)
            OFF = OFF + rg[1] * np.clip(1 - a / rg[2], 0, 1)
        THs = TH * sgn
        OFF = OFF * ctx.off(chart)
        P = c.pos(THs, T, OFF)
        P[:, -1] = P[:, 0]
        if p.get("floor") is not None:
            P[..., 2] = np.maximum(P[..., 2], p["floor"])
        _, hint = c.dirs(THs, T)
        W = np.array(part_weights(ctx, p, P, THs, T, chart))
        W[:, -1] = W[:, 0]
        thick = p.get("thick", 0.004)
        shell(mod, P, W, p["look"], p.get("inner_look"), p.get("rim"), thick, hint, 0.0, p.get("uvs", 1.0),
              inner=p.get("inner", False), closed_u=True)
        n, _ = cc.grid_normals(P, hint)
        for tr in p.get("trim", []):
            row = {"top": 0, "bottom": -1}[tr["edge"]] if "edge" in tr else tr["row"]
            q, nn, ww = P[row][:-1], n[row][:-1], W[row][:-1]
            inn = (P[1] - P[0])[:-1] if row == 0 else (P[-2] - P[-1])[:-1]
            q = q + unit(inn) * tr.get("inset", 0.004)
            strip(mod, q, nn, ww, tr.get("w", 0.012), tr.get("h", 0.004), tr.get("look", "gold"), closed=True, uvs=0.7,
                  profile=tr.get("profile", "bar"))


@part("bodypart")
def make_bodypart(ctx, mod, p):
    """Bedenin kendi yuzeyinden kabuk (alt giysi, eller, boyun). cuts: [[nokta, normal], ...]."""
    body = ctx.body
    ids = body.face_filter(p.get("include"), p.get("exclude"))
    if p.get("dropArm") is not None:                 # ust kolun asagisini at (kol kabugunun altinda kalir)
        def arm_t(i):
            S = "Left" if body.V[i][0] > 0 else "Right"
            a, b = body.head[S + "Arm"], body.tail[S + "Arm"]
            return (body.V[i] - a) @ (b - a) / ((b - a) @ (b - a)) if "Arm" in body.dom_name[i] else -1
        ids = [f for f in ids if min(arm_t(i) for i in body.faces[f]) < p["dropArm"]]
    if p.get("wrist") is not None:                   # eli on kolun son parcasiyla birlikte al (manset altinda bosluk kalmasin)
        def fore_t(i):
            S = "Left" if body.V[i][0] > 0 else "Right"
            a, b = body.head[S + "ForeArm"], body.head[S + "Hand"]
            return (body.V[i] - a) @ (b - a) / ((b - a) @ (b - a))
        have = set(ids)
        ids += [f for f in body.face_filter(include=["*Hand", "*ForeArm"]) if f not in have and min(fore_t(i) for i in body.faces[f]) > p["wrist"]]
    cuts = []
    for ct in p.get("cuts", []):
        co, no = np.array(ct[0], float), np.array(ct[1], float)
        cuts.append((co, no))
        if ct[-1] == "mirror":
            cuts.append((co * [-1, 1, 1], no * [-1, 1, 1]))
    if p.get("cutCharts"):                           # [chart, t, yon]: harita eksenine dik kesim
        for name, t, s in p["cutCharts"]:
            for ch, _ in expand({}, name):
                c = ctx.ch[ch]
                a, _, _ = c.frame(np.array(t - 0.02))
                b, _, _ = c.frame(np.array(t + 0.02))
                m, _, _ = c.frame(np.array(t))
                cuts.append((m, unit(b - a) * s))
    V, F, uv, W = cc.body_region(mod, body, ids, p.get("off", 0.004), p["look"], cuts, p.get("smooth", 0), uvs=p.get("uvs", 1.0),
                                  decimate=p.get("decimate"))
    if p.get("dropArm") is not None:
        W = ctx.sharpen_arm(V, W)
        W = cc.smooth_weights(W, F, len(V), p.get("weightSmooth", 5))
    aux = None
    if p.get("aux") == "fingers":
        aux = finger_param(ctx, V)
    mod.add(V, W, F, p["look"], uv, aux=aux)


def finger_param(ctx, V):
    """Parmak boyunca 0..1 (parmaksiz eldivenin temiz siniri shader'da bu alanla kesilir)."""
    b = ctx.body
    best = np.full(len(V), 1e9)
    out = np.zeros(len(V))
    for S in ("Left", "Right"):
        for fg in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            pts = [b.head[S + "Hand" + fg + "1"], b.head[S + "Hand" + fg + "2"], b.head[S + "Hand" + fg + "3"], b.tail[S + "Hand" + fg + "3"]]
            for k in range(3):
                d = pts[k + 1] - pts[k]
                t = (V - pts[k]) @ d / (d @ d)
                tc = np.clip(t, -0.5 if k == 0 else 0, 1.5 if k == 2 else 1)
                ds = np.linalg.norm(V - (pts[k] + tc[:, None] * d), axis=1)
                m = ds < best
                best = np.where(m, ds, best)
                out = np.where(m, (k + tc) / 3, out)
    return np.clip(out, 0, 1)


@part("boot")
def make_boot(ctx, mod, p):
    """Ayak haritasindan bot govdesi + taban + topuk. Olcu bedenden, bicim yumusatilmis."""
    for side, sx in (("L", 1), ("R", -1)):
        c = ctx.ch["foot" + side]
        nt, nth = p.get("nt", 13), 16
        slim = p.get("slim", ctx.spec.get("footSlim", 1.0))
        ts = np.linspace(0.02, 0.99, nt)
        th = np.linspace(0, 360, nth + 1)
        TH, T = np.meshgrid(th, ts)
        grow = np.interp(ts, [0, 0.12, 0.5, 0.85, 1.0], p.get("off", [0.004, 0.010, 0.010, 0.012, 0.008]))
        P = c.pos(TH, T, grow[:, None])
        cen, _, _ = c.frame(ts)
        # kesiti sadelestir: parmak araligi yok, burun sivrilir
        top = P[..., 2].max(1)
        half = (P[..., 0].max(1) - P[..., 0].min(1)) / 2
        mid = (P[..., 0].max(1) + P[..., 0].min(1)) / 2
        half = cc.gauss_smooth(half, 1.2, 0, False)
        top = cc.gauss_smooth(top, 1.0, 0, False)
        mid = cc.gauss_smooth(mid, 1.5, 0, False)
        toe = np.interp(ts, [0, 0.08, 0.3, 0.7, 0.88, 1.0], [0.74, 0.95, 1, 1.0, 0.92, 0.62])
        top = np.interp(ts, ts, np.minimum(top, p.get("topMax", 0.145)))
        top = np.maximum(top, np.interp(ts, [0.0, 0.40, 0.60, 0.80, 0.92, 1.0], [0.112, 0.116, 0.088, 0.064, 0.056, 0.042]) * slim)
        top = np.minimum(top, np.interp(ts, [0.0, 0.40, 0.60, 0.80, 0.92, 1.0], [0.125, 0.125, 0.094, 0.070, 0.061, 0.046]) * slim)
        half = np.maximum(half, 0.030) * toe * slim * p.get("width", 0.90)
        ank = ctx.body.head[("Left" if sx > 0 else "Right") + "Foot"][1]
        kt, kh = p.get("length", [0.74, 0.80])          # bilekten buruna / topuga dogru kisaltma

        def fy(y):
            y = np.asarray(y, float)
            return ank + (y - ank) * np.where(y < ank, kt, kh)
        z0 = p.get("sole", 0.026)
        a = np.radians(th)
        ca, sa = np.cos(a), np.sin(a)
        e = 0.72                                      # super elips
        xs = np.sign(sa) * np.abs(sa) ** e
        zs = np.where(ca > 0, np.abs(ca) ** 0.95, 0)
        ridge = np.clip(1 - np.abs((th + 180) % 360 - 180) / 40, 0, 1) * p.get("ridge", 0.004)
        Q = np.empty_like(P)
        Q[..., 0] = mid[:, None] + half[:, None] * xs * sx
        Q[..., 1] = fy(cen[:, 1:2])
        Q[..., 2] = z0 + (top - z0)[:, None] * zs + ridge * np.interp(ts, [0, .3, 1], [0, 1, 0.5])[:, None]
        # uclari kapat
        for end, dy in ((0, 0.006), (-1, -0.012)):
            m = Q[end].mean(0)
            for k_, d_ in ((0.55, 0.8), (0.0, 1.0)):
                cap = m + (Q[0 if end == 0 else -1] - m) * k_
                cap[:, 1] = m[1] + dy * d_
                cap[:, 2] = np.maximum(cap[:, 2], z0)
                Q = np.concatenate([cap[None], Q]) if end == 0 else np.concatenate([Q, cap[None]])
        # tabana degen halka
        hint = Q - np.repeat(Q.mean(1, keepdims=True), Q.shape[1], 1) * 1.0
        W = ctx.body_weights(Q, "foot" + side).reshape(Q.shape[:2] + (-1,))
        shell(mod, Q, W, p.get("look", "leather"), None, None, 0.003, hint, 0.0, 1.0, inner=False, closed_u=True)
        n, _ = cc.grid_normals(Q, hint)
        ctx.panels["boot" + side] = PanelRef(th / 360.0, np.linspace(0, 1, len(Q)), Q, n, W)
        # taban: burun bolumu + topuk bolumu (altin kenar)
        lk = p.get("soleLook", "gold")
        for t0, t1, zt in ((0.0, 0.30, z0 + 0.004), (0.36, 1.0, z0 + 0.002)):
            yy = np.linspace(t0, t1, 8)
            hw = np.interp(yy, ts, half) + 0.004
            mm = np.interp(yy, ts, mid)
            py = np.interp(yy, [0, 1], [fy(cen[0, 1]) + 0.008, fy(cen[-1, 1]) - 0.013])
            xr = np.linspace(1, -1, 5)
            if t1 == 1.0:
                hw[-1] *= 0.55
            else:
                hw[0] *= 0.62
            G = np.empty((len(yy), 2, 3))
            ring = [(mm[i] + hw[i] * sx, py[i]) for i in range(len(yy))] + [(mm[i] - hw[i] * sx, py[i]) for i in reversed(range(len(yy)))]
            ring = np.array(ring)
            m = len(ring)
            zb = 0.0 if (t0 == 0.0 or not p.get("arch", True)) else 0.0
            Vb = np.array([[x, y, zb] for x, y in ring] + [[x, y, zt] for x, y in ring])
            F = [[i, (i + 1) % m, (i + 1) % m + m, i + m] for i in range(m)]
            cum = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(np.vstack([ring, ring[:1]]), axis=0), axis=1))])
            uv = [[(cum[i], 0), (cum[i + 1], 0), (cum[i + 1], zt), (cum[i], zt)] for i in range(m)]
            ctr = ring.mean(0)
            q = F[0]
            nn = np.cross(Vb[q[1]] - Vb[q[0]], Vb[q[2]] - Vb[q[0]])
            if nn[:2] @ (Vb[q[0]][:2] - ctr) < 0:
                F, uv = [f[::-1] for f in F], [u[::-1] for u in uv]
            WW = ctx.body_weights(Vb, "foot" + side)
            mod.add(Vb, WW, F, lk, uv)
            h = len(yy)
            F2 = [[i, i + 1, m - 2 - i, m - 1 - i] for i in range(h - 1)]
            Vt = Vb[m:]
            uv2 = [[(Vt[k][0] * 0.5, Vt[k][1] * 0.5) for k in f] for f in F2]
            q = F2[0]
            if np.cross(Vt[q[1]] - Vt[q[0]], Vt[q[2]] - Vt[q[0]])[2] < 0:
                F2, uv2 = [f[::-1] for f in F2], [u[::-1] for u in uv2]
            mod.add(Vt, WW[m:], F2, lk, uv2)
            mod.add(Vb[:m], WW[:m], [f[::-1] for f in F2], "leather", [u[::-1] for u in uv2])


@part("bootplate")
def make_bootplate(ctx, mod, p):
    """Bot ustunde V plakalar: [v0, v1] ve acisal acilim (bot haritasi uzerinde)."""
    for side in ("L", "R"):
        ref = ctx.panels["boot" + side]
        for v0, v1, span, tip in p["plates"]:
            us = np.linspace(-span / 720, span / 720, p.get("cols", 4) + 1)
            G, NN, WW = [], [], []
            for k, v in enumerate(np.linspace(0, 1, 4)):
                vv = v0 + (v1 - v0) * v + tip * (1 - np.abs(us) / us.max()) * (0.4 + 0.6 * v)
                P, N, W = ref.eval(us % 1.0, np.clip(vv, 0, 1))
                lift = p.get("off", 0.004) + p.get("flare", 0.004) * v + p.get("ridge", 0.004) * (1 - np.abs(us) / us.max())
                G.append(P + N * lift[:, None]), NN.append(N), WW.append(W)
            G, NN, WW = np.array(G), np.array(NN), np.array(WW)
            if p.get("weights") == "plate":
                WW = np.broadcast_to(WW.mean((0, 1)), WW.shape).copy()
            finish_panel(ctx, mod, {**p, "name": None}, np.linspace(0, 1, len(us)), np.linspace(0, 1, 4), G, WW, NN)


@part("free")
def make_free(ctx, mod, p):
    """Serbest kumas: rows = [[xL,yL,zL, xR,yR,zR], ...] dunya uzayinda; normal ipucu 'hint'."""
    reps = [1, -1] if p.get("mirror") else [1]
    for sgn in reps:
        rows = np.array(p["rows"], float)
        flip = np.array([sgn, 1, 1])
        R = interp_rows(rows, (len(rows) - 1) * p.get("sub", 2) + 1, smooth=p.get("smooth", False))
        us = np.linspace(0, 1, p.get("cols", 3) + 1)
        P = (R[:, None, :3] * (1 - us[None, :, None]) + R[:, None, 3:] * us[None, :, None]) * flip
        hint = np.array(p.get("hint", [0, -1, 0]), float) * flip
        n, _ = cc.grid_normals(P, np.broadcast_to(hint, P.shape))
        vv = np.linspace(0, 1, len(P))
        d = np.zeros(P.shape[:2])
        if p.get("pleat"):
            pl = p["pleat"]
            d = tri_wave(us[None] * pl[0] + (pl[2] if len(pl) > 2 else 0)) * pl[1] * np.ones((len(P), 1))
        if p.get("crumple"):
            rng = np.random.default_rng(p.get("seed", 5))
            d = d + rng.normal(0, p["crumple"], d.shape) * np.sqrt(vv)[:, None]
        P = P + n * d[..., None]
        W = part_weights(ctx, p, P, None, None, p.get("source", "torso"))
        finish_panel(ctx, mod, p, us, vv, P, W, hint, sgn)


@part("scarf")
def make_scarf(ctx, mod, p):
    """Omuza oturan kat kat atki/kukuleta. keys: [th, icYaricap, ustZ, genislik, dusus]; arkada kukuleta torbasi.
    Alt kenar bedenin omuz yuzeyinin ustunde kalir (torso haritasindan olculur)."""
    keys = np.array(p.get("keys", [
        [0, 0.085, 1.555, 0.055, 0.095], [35, 0.084, 1.578, 0.075, 0.085], [75, 0.080, 1.598, 0.100, 0.060],
        [120, 0.086, 1.606, 0.100, 0.066], [155, 0.094, 1.612, 0.105, 0.090], [180, 0.096, 1.612, 0.118, 0.115]]), float)
    n = max(6, int(abs(p["to"] - p["from"]) / p.get("step", 11)))
    th = np.linspace(p["from"], p["to"], n + 1)
    a = np.abs((th + 180) % 360 - 180)
    ri, zt, wd, dr = (np.interp(a, keys[:, 0], keys[:, k]) for k in range(1, 5))
    rng = np.random.default_rng(p.get("seed", 5))
    prof = np.array(p.get("profile", [[-0.10, -0.55], [0.0, -0.10], [0.12, 0.10], [0.28, 0.06], [0.36, -0.16], [0.52, -0.08], [0.66, -0.14], [0.74, -0.42], [0.88, -0.40], [1.0, -0.62], [1.0, -0.88], [0.90, -1.0]]), float)
    G = []
    cy = -0.030
    wob = rng.normal(0, 1, (len(prof), len(th))) * p.get("crumple", 0.0022)
    for k, (fr, fz) in enumerate(prof):
        r = ri + wd * fr + wob[k] + p.get("lift", 0.0)
        z = zt + np.where(fz > 0, fz * 0.16, fz * dr) + wob[k][::-1] * 0.8
        z = z + 0.010 * np.sin(np.radians(th) * 3 + k * 1.1) * (0.3 + fr)
        G.append(np.stack([np.sin(np.radians(th)) * r, cy - np.cos(np.radians(th)) * r, z], 1))
    G = np.array(G)
    hint = np.stack([np.sin(np.radians(th)), -np.cos(np.radians(th)), np.full_like(th, 0.9)], 1)[None] * np.ones((len(prof), 1, 1))
    W = ctx.source("neck").sample(G).reshape(G.shape[:2] + (-1,))
    sp2 = ctx.body.wrow({"Spine2": 1})
    head = W[..., ctx.body.bw("Head")] + W[..., ctx.body.bw("Neck")] * 0.6
    W = W * (1 - 0.8 * head)[..., None] + sp2 * (0.8 * head)[..., None]   # bas donerken atki omuzda kalsin
    W /= W.sum(-1, keepdims=True)
    if "HoodB" in ctx.groups:
        back = smoothstep(125, 170, a)[None] * smoothstep(0.45, 0.8, prof[:, 0])[:, None]
        Wc = cloth_weights(ctx, "HoodB", G, None, None, W)
        W = W * (1 - back[..., None]) + Wc * back[..., None]
    finish_panel(ctx, mod, {"thick": 0.006, "inner": p.get("inner"), **{k: v for k, v in p.items() if k in ("look", "name", "trim", "lines")}},
                 np.linspace(0, 1, len(th)), np.linspace(0, 1, len(prof)), G, W, hint)


@part("buckle")
def make_buckle(ctx, mod, p):
    """Cokgen toka halkasi + dil: harita ustunde [th, t], olcu (w,h), donme acisi."""
    for chart, sgn in expand(p, p.get("chart", "torso")):
        c = ctx.ch[chart]
        th, t = p["at"][0] * sgn, p["at"][1]
        o = c.pos(np.array(th), np.array(t), p.get("off", 0.02))
        n = c.normal(np.array(th), np.array(t))
        up = np.array([0, 0, 1.0])
        x = unit(np.cross(up, n))
        y = np.cross(n, x)
        a = math.radians(p.get("rot", 0.0))
        ex, ey = x * math.cos(a) + y * math.sin(a), -x * math.sin(a) + y * math.cos(a)
        w, h = p["size"]
        shp = p.get("shape", "hex")
        if shp == "hex":
            poly = [(-.5, .28), (-.28, .5), (.28, .5), (.5, .28), (.5, -.28), (.28, -.5), (-.28, -.5), (-.5, -.28)]
        elif shp == "ring":
            poly = [(0.5 * math.cos(k * math.pi / 5), 0.5 * math.sin(k * math.pi / 5)) for k in range(10)]
        else:
            poly = [(-.5, .5), (.5, .5), (.5, -.5), (-.5, -.5)]
        pts = np.array([o + ex * (q[0] * w) + ey * (q[1] * h) for q in poly])
        W = part_weights(ctx, {**p, "weights": p.get("weights", "plate")}, pts, None, None, chart)
        W = np.broadcast_to(W.reshape(-1, W.shape[-1]).mean(0), (len(pts), W.shape[-1]))
        bw = p.get("bar", 0.009)
        strip(mod, pts, np.repeat(n[None], len(pts), 0), W, bw, p.get("h", 0.008), p.get("look", "gold"), closed=True, profile="bar", uvs=0.7)
        if p.get("tongue", True):
            q = np.array([o - ex * w * 0.5, o + ex * w * 0.52]) + n * 0.004
            strip(mod, q, np.repeat(n[None], 2, 0), W[:2], bw * 0.6, 0.006, p.get("look", "gold"), profile="bar", uvs=0.7)


def star_pts(n, r0, r1, r2, sx=1.0, sy=1.0):
    """n uclu yildiz: ana uclar r0, ara uclar r1, vadiler r2."""
    out = []
    for k in range(n * 2):
        a = math.pi * k / n
        r = r2 if k % 2 else (r0 if (k // 2) % 2 == 0 else r1)
        out.append((math.sin(a) * r * sx, math.cos(a) * r * sy))
    return out


@part("star")
def make_star(ctx, mod, p):
    """Yuzeye oturan kabartma yildiz arma (her kolunda sirt)."""
    for chart, sgn in expand(p, p.get("chart", "torso")):
        c = ctx.ch[chart]
        th0, t0 = p["at"][0] * sgn, p["at"][1]
        R = float(c.radius(np.array(th0), np.array(t0))) + p.get("off", 0.02)
        poly = star_pts(p.get("n", 8), *p["r"], p.get("sx", 1.0), p.get("sy", 1.0))

        def at(x, z, lift):
            return c.pos(np.array(th0 + math.degrees(x / R)), np.array(t0 + z), p.get("off", 0.02) + lift)
        lk = p.get("look", "gold")
        m = len(poly)
        ring = np.array([at(x, z, 0.0) for x, z in poly])
        top = at(0, 0, p.get("h", 0.010))
        inner_r = p.get("hole", 0.0)
        W = ctx.body_weights(ring, chart).mean(0) if isinstance(p.get("weights", "plate"), str) else ctx.body.wrow(p["weights"])
        if inner_r:
            hole = np.array([at(x * inner_r, z * inner_r, p.get("h", 0.010)) for x, z in [(unit(np.array(q)) * 1.0) for q in poly]])
            deep = at(0, 0, 0.002)
            for k in range(m):
                k2 = (k + 1) % m
                solid_face(mod, [ring[k], ring[k2], hole[k2], hole[k]], W, lk, top - deep)
                solid_face(mod, [hole[k], hole[k2], deep], W, p.get("holeLook", "cloth_dark"), top - deep)
        else:
            for k in range(m):
                solid_face(mod, [ring[k], ring[(k + 1) % m], top], W, lk, top - ring.mean(0))


def solid_face(mod, pts, W, look, hint, uvs=0.8):
    pts = np.array(pts)
    n = np.cross(pts[1] - pts[0], pts[2] - pts[0])
    if n @ hint < 0:
        pts = pts[::-1]
        n = -n
    n = unit(n)
    a = unit(pts[1] - pts[0])
    b = np.cross(n, a)
    q = np.stack([(pts - pts[0]) @ a, (pts - pts[0]) @ b], 1) * uvs
    mod.add(pts, np.repeat(np.asarray(W)[None], len(pts), 0), [list(range(len(pts)))], look, [[tuple(x) for x in q]])


@part("horn")
def make_horn(ctx, mod, p):
    """Faset kesitli kivrik boynuz: pts egri, r yaricaplar; rings bogumlar."""
    for sgn in ([1, -1] if p.get("mirror", True) else [p.get("sign", 1)]):
        pts = np.array(p["pts"], float) * [sgn, 1, 1]
        n = p.get("n", 12)
        C = interp_rows(pts, n, smooth=True)
        r = interp_rows([[x] for x in p["r"]], n, smooth=True)[:, 0]
        T = unit(np.gradient(C, axis=0))
        ref = np.array([0, -1.0, 0])
        m = p.get("sides", 6)
        rows = []
        for k in range(n):
            ref = unit(ref - T[k] * (ref @ T[k]))
            s = np.cross(T[k], ref)
            rr = r[k] * (1 + (p.get("rings", 0.12) if k % 2 == 0 and k < n - 3 else 0))
            rows.append([C[k] + (ref * math.cos(a) * 1.18 + s * math.sin(a)) * rr for a in np.linspace(0, 2 * math.pi, m + 1)])
        G = np.array(rows)
        G[:, -1] = G[:, 0]
        if not p.get("cap", False):
            G[-1] = C[-1]
        hint = G - C[:, None]
        hint[-1] = hint[-2]
        W = np.broadcast_to(ctx.body.wrow(p.get("weights", {"Head": 1})), G.shape[:2] + (cc.MAX_BONES,))
        lk = p.get("look", "horn")
        if p.get("tipLook"):
            cut = p.get("tipFrom", 0.7)
            k = max(1, min(n - 2, int(round(cut * (n - 1)))))
            shell(mod, G[:k + 1], W[:k + 1], lk, hint=hint[:k + 1], inner=False, closed_u=True, uvs=p.get("uvs", 1.0))
            shell(mod, G[k:], W[k:], p["tipLook"], hint=hint[k:], inner=False, closed_u=True, uvs=p.get("uvs", 1.0))
        else:
            shell(mod, G, W, lk, hint=hint, inner=False, closed_u=True, uvs=p.get("uvs", 1.0))
        if p.get("cap"):
            nrm = T[-1]
            ctr = G[-1][:-1].mean(0) + nrm * p.get("jag", 0.006)
            for k in range(m):
                j = p.get("jag", 0.006) * (0.5 if k % 2 else -0.6)
                solid_face(mod, [G[-1][k], G[-1][k + 1], ctr + nrm * j], W[0, 0], p.get("capLook", "bone_hard"), nrm)
        if p.get("wrap"):                             # sargi: capraz seritler
            for a0, a1, phs in p["wrap"]:
                kk = np.linspace(a0, a1, 15)
                q, nn = [], []
                for i, v in enumerate(kk):
                    x = v * (n - 1)
                    i0 = min(int(x), n - 2)
                    f = x - i0
                    cp = C[i0] * (1 - f) + C[i0 + 1] * f
                    rad = r[i0] * (1 - f) + r[i0 + 1] * f
                    t = T[i0]
                    e = unit(np.array([0, -1.0, 0]) - t * (np.array([0, -1.0, 0]) @ t))
                    s = np.cross(t, e)
                    ang = phs + i * 2 * math.pi / 9
                    d = e * math.cos(ang) * 1.18 + s * math.sin(ang)
                    q.append(cp + d * rad * 1.12)
                    nn.append(unit(d))
                strip(mod, np.array(q), np.array(nn), np.repeat(W[0, :1], len(q), 0), 0.013, 0.003, "cloth_bone")


@part("crystal")
def make_crystal(ctx, mod, p):
    """Uzun elmas kristal/kumas kiymigi. items: [[x,y,z, boy, en, kalinlik, rotX, rotY, rotZ, look?], ...]"""
    from mathutils import Euler
    for it in p["items"]:
        x, y, z, L, w, d, rx, ry, rz = it[:9]
        lk = it[9] if len(it) > 9 else p.get("look", "plate")
        k = p.get("waist", 0.15)
        loc = np.array([[0, 0, L / 2], [0, 0, -L / 2], [w / 2, 0, L * k], [-w / 2, 0, L * k * 0.6],
                        [0, d / 2, L * k], [0, -d / 2, L * k * 0.7]])
        M = np.array(Euler((math.radians(rx), math.radians(ry), math.radians(rz))).to_matrix())
        V = loc @ M.T + np.array([x, y, z])
        if isinstance(p.get("weights"), str) and p["weights"] in ctx.groups:
            ctr = V.mean(0)
            c = ctx.ch["robe"]
            th = math.degrees(math.atan2(ctr[0], -(ctr[1] + 0.03)))
            Wt = ctx.body.wrow({"Hips": 1})
            W = cloth_weights(ctx, p["weights"], ctr[None], np.array([th]), np.array([ctr[2]]), Wt[None])[0]
        else:
            W = ctx.body.wrow(p.get("weights", {"Hips": 1}))
        hull_solid(mod, V, W, lk)


@part("halo")
def make_halo(ctx, mod, p):
    """Kirik/tam hale: yay parcalari. arcs: [[a0, a1, dr, dz], ...] derece."""
    from mathutils import Euler
    C = np.array(p["center"], float)
    M = np.array(Euler([math.radians(a) for a in p.get("rot", [0, 0, 0])]).to_matrix())
    W0 = ctx.body.wrow(p.get("weights", {"Head": 1}))
    for arc in p["arcs"]:
        a0, a1 = arc[0], arc[1]
        dr, dz = (arc[2], arc[3]) if len(arc) > 3 else (0, 0)
        n = max(3, int(abs(a1 - a0) / p.get("step", 14)) + 1)
        full = abs(a1 - a0) >= 359
        a = np.radians(np.linspace(a0, a1, n))
        w, h = p.get("w", 0.03), p.get("h", 0.018)
        R = p["r"] + dr
        tp = np.ones(n)
        if not full and p.get("taper", True):
            tp[0], tp[-1] = 0.25, 0.25
        sec = [(-w / 2, -h / 4), (0, -h / 2), (w / 2, -h / 4), (w / 2, h / 4), (0, h / 2), (-w / 2, h / 4)]
        rows = [[(M @ np.array([math.sin(x) * (R + s * k), -math.cos(x) * (R + s * k), u * k + dz])) + C for s, u in sec + sec[:1]]
                for x, k in zip(a, tp)]
        G = np.array(rows)
        hint = G - G[:, :-1].mean(1, keepdims=True)
        W = np.broadcast_to(W0, G.shape[:2] + (cc.MAX_BONES,))
        shell(mod, G, W, p.get("look", "plate"), hint=hint, inner=False, closed_u=True)
        if p.get("glow"):
            P = np.array([(M @ np.array([math.sin(x) * (R - w / 2 * k), -math.cos(x) * (R - w / 2 * k), dz])) + C for x, k in zip(a, tp)])
            N = C - P
            strip(mod, P, N, W[:, 0], h * 0.5, 0.004, p["glow"], profile="ridge", taper=True)


@part("orbit")
def make_orbit(ctx, mod, p):
    """Kirik kiymik yorungesi: egik bir elips ustunde duzensiz aralikli, teget yonlu kiymiklar; bir yay bos kalir."""
    rng = np.random.default_rng(p.get("seed", 1))
    C = np.array(p["center"], float)
    tx, ty = (math.radians(a) for a in p.get("tilt", [0, 0]))
    Rx = np.array([[1, 0, 0], [0, math.cos(tx), -math.sin(tx)], [0, math.sin(tx), math.cos(tx)]])
    Ry = np.array([[math.cos(ty), 0, math.sin(ty)], [0, 1, 0], [-math.sin(ty), 0, math.cos(ty)]])
    M = Ry @ Rx
    gap0, gap1 = p.get("gap", [150, 210])            # derece; 0 on, 180 arka
    W = ctx.body.wrow(p["weights"])
    n = p["n"]
    span = 360 - (gap1 - gap0)
    for k in range(n):
        a = math.radians(gap1 + span * (k + 0.5 + rng.uniform(-0.32, 0.32)) / n)
        rx, ry = p["r"]
        j = 1 + rng.uniform(-0.09, 0.09)
        pos = np.array([math.sin(a) * rx * j, -math.cos(a) * ry * j, rng.uniform(-1, 1) * p.get("spread", 0.05)])
        tan = unit(np.array([math.cos(a) * rx, math.sin(a) * ry, rng.uniform(-0.45, 0.45)]))
        rad = unit(pos * [1, 1, 0])
        nrm = unit(np.cross(tan, rad) + rad * rng.uniform(-0.5, 0.5))
        bi = np.cross(nrm, tan)
        L = p["size"][0] + (p["size"][1] - p["size"][0]) * rng.random() ** 1.6
        w, d = L * rng.uniform(0.20, 0.34), L * rng.uniform(0.06, 0.11)
        # kirik uclu, simetrik olmayan kiymik (elmas/tuy degil)
        loc = [(0.5, 0.0, 0), (0.12, 0.5, 0), (-0.30, 0.30, 0), (-0.5, 0.04, 0), (-0.40, -0.26, 0), (0.05, -0.46, 0), (0.1, 0.05, 1), (-0.15, -0.02, -1)]
        pts = [C + M @ (pos + tan * (u * L) + bi * (v * w) + nrm * (t * d)) for u, v, t in loc]
        hull_solid(mod, pts, W, p.get("edgeLook", "plate_dark") if p.get("rimEvery") and k % p["rimEvery"] == 0 else p.get("look", "void"))


@part("gem")
def make_gem(ctx, mod, p):
    for chart, sgn in expand(p, p.get("chart", "torso")):
        c = ctx.ch[chart]
        th, t = np.array(p["at"][0] * sgn), np.array(p["at"][1])
        o = c.pos(th, t, p.get("off", 0.02))
        n = c.normal(th, t)
        x = unit(np.cross([0, 0, 1.0], n))
        y = np.cross(n, x)
        w, h, d = p["size"]
        V = [o + y * h / 2, o - y * h / 2, o + x * w / 2, o - x * w / 2, o + n * d, o - n * d * 0.4]
        W = part_weights(ctx, {**p, "weights": p.get("weights", "plate")}, np.array(V), None, None, chart)
        hull_solid(mod, V, W.reshape(len(V), -1).mean(0), p.get("look", "glow_violet"))
