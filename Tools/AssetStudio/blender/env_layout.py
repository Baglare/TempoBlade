"""Environment Factory yerlesim ureteci (saf Python, bpy yok).

  py -3 -B env_layout.py <niyet.json>     # tb.env.intent/1 -> tb.layout/1

Niyet kisa kalir (kenar stilleri, anit noktalari, ruh hali); ayrintiyi kurallar ve tohum uretir.
Cikti: publish true ise kit klasoru, degilse D:/TempoBladeStudio/work/environment/rooms/<sahne>/ (yalniz onizleme).
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import env_channels as ch  # noqa: E402
import env_common as ec  # noqa: E402

VIOLET, CYAN, AMBER = "#A982FF", "#35D6F0", "#FFB765"


class Layout:
    def __init__(self, spec):
        self.s = spec
        self.rg = random.Random(spec["seed"])
        a = spec["arena"]
        self.w, self.h = a["width"], a["height"]
        self.d = a["height"] / math.sin(ec.ELEVATION)
        self.inst, self.lights, self.fog, self.parts = [], [], [], []
        self.blockers, self.contacts, self.puddles, self.leaf_spots, self.warn = [], [], [], [], []
        self.no_inlay, self.uprights, self.holes = [], [], []
        self.doors, self.interactables = [], []
        self.fracture = spec.get("fracture", .3)

    # ---------------------------------------------------------------- yardimcilar
    def put(self, module, x, z, y=0.0, yaw=0.0, scale=1.0, group="props", tags=(), rx=0.0, rz=0.0):
        sc = scale if isinstance(scale, (list, tuple)) else [scale] * 3
        self.inst.append({"module": module, "pos": [round(x, 3), round(y, 3), round(z, 3)],
                          "rot": [round(rx, 2), round(yaw % 360, 2), round(rz, 2)],
                          "scale": [round(v, 3) for v in sc], "group": group, "tags": list(tags)})

    def claim(self, x, z, gap=1.05):
        """Kose: iki kenar ayni noktaya direk koymasin. Yer bossa tutar ve True dondurur."""
        if any(math.dist((x, z), q) < gap for q in self.uprights):
            return False
        self.uprights.append((x, z))
        return True

    def light(self, kind, pos, color, intensity, rng, tag, **kw):
        self.lights.append(dict(type=kind, pos=[round(v, 2) for v in pos], color=color, intensity=intensity, range=rng,
                                tag=tag, **kw))

    def local_light(self, prio, *a, **kw):
        self.cands.append((prio, len(self.cands), a, kw))

    def boundary(self):
        """Oynanabilir cokgen, saat yonu tersi (x, z); kose kesikleri islenmis."""
        hw, hd = self.w / 2, self.d / 2
        cuts = {c["corner"]: c for c in self.s.get("cornerCuts", [])}
        pts, names = [], []
        # sirayla: sw, se, ne, nw; her kenarin adi basladigi noktaya yazilir
        for corner, sx, sz, nxt in (("sw", -1, -1, "front"), ("se", 1, -1, "right"), ("ne", 1, 1, "back"), ("nw", -1, 1, "left")):
            c = cuts.get(corner)
            if not c:
                pts.append((sx * hw, sz * hd))
                names.append(nxt)
                continue
            px, pz = (sx * hw, sz * (hd - c["z"])), (sx * (hw - c["x"]), sz * hd)
            first, second = (px, pz) if corner in ("sw", "ne") else (pz, px)
            if corner in ("sw", "ne"):
                order = [px, pz]
            else:
                order = [pz, px]
            pts += order
            names += [corner, nxt]
            self.blockers.append({"shape": "polygon", "reason": "cornerCut:" + corner,
                                  "points": [list(map(lambda v: round(v, 3), p)) for p in (order[0], order[1], (sx * hw, sz * hd))]})
        return pts, names

    @staticmethod
    def offset(pts, d):
        out = []
        n = len(pts)
        for i in range(n):
            a, p, b = pts[i - 1], pts[i], pts[(i + 1) % n]

            def nrm(u, v):
                dx, dz = v[0] - u[0], v[1] - u[1]
                ln = math.hypot(dx, dz)
                return dz / ln, -dx / ln            # saat yonu tersi cokgende disa
            n1, n2 = nrm(a, p), nrm(p, b)
            mx, mz = n1[0] + n2[0], n1[1] + n2[1]
            ln = math.hypot(mx, mz)
            mx, mz = mx / ln, mz / ln
            k = d / (mx * n1[0] + mz * n1[1])
            out.append((p[0] + mx * k, p[1] + mz * k))
        return out

    # ---------------------------------------------------------------- kenar stilleri
    def run_modules(self, a, b, unit, pick, group, yaw, tags=()):
        """a-b arasini birim modulle doldurur; kalan pay +-%12 uzatma ile kapanir."""
        L = math.dist(a, b)
        n = max(1, round(L / unit))
        sx = L / n / unit
        if not .85 <= sx <= 1.16:
            self.warn.append("%s: modul uzatmasi %.2f" % (group, sx))
        for k in range(n):
            t = (k + .5) / n
            m = pick(k, n)
            self.put(m, a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, 0, yaw, [sx, 1, 1], group, tags)
        return [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + 1)]

    def edge(self, name, a, b, out, runs):
        """a -> b kenari; out: dis normal. runs: [{style, part, ...}] toplam part = 1."""
        yaw = math.degrees(math.atan2(out[0], out[1]))
        rg = self.rng_for(name)
        t0 = 0.0
        total = sum(r.get("part", 1) for r in runs)
        for ri, r in enumerate(runs):
            t1 = t0 + r.get("part", 1) / total
            p = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            q = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            getattr(self, "style_" + r["style"])(name, p, q, out, yaw, rg, r, ri == 0)
            t0 = t1

    def rng_for(self, name):
        return random.Random("%s/%s" % (self.s["seed"], name))

    def style_arcade(self, name, a, b, out, yaw, rg, r, first):
        off = .55
        a2, b2 = [(p[0] + out[0] * off, p[1] + out[1] * off) for p in (a, b)]
        seq = r.get("bays", ["ArchBay_A", "ArchBay_B"])
        joints = self.run_modules(a2, b2, 4.0, lambda k, n: seq[k % len(seq)], "wall_" + name, yaw)
        piers = r.get("piers", ["Pier_Violet", "Pier_Cyan"])
        for k, (x, z) in enumerate(joints):
            m = piers[k % len(piers)]
            if not self.claim(x, z):
                continue
            tag = ["wall"]
            self.put(m, x, z, 0, yaw, 1, "wall_" + name, tag)
            self.contacts.append({"pos": [x, z], "radius": 1.5})
            if r.get("buttress", True) and m != "Pier_Broken":
                self.put("Buttress_Flying", x + out[0] * .9, z + out[1] * .9, 0, yaw, 1, "wall_" + name)
            if m != "Pier_Broken" and (k in r["banners"] if "banners" in r else k % 2 == 1):
                self.put("Banner", x - out[0] * 1.18, z - out[1] * 1.18, 6.35, yaw, r.get("bannerScale", 1.18), "banners", ["wind"])
        doors = r.get("doors", [])
        for k in range(len(joints) - 1):
            (x0, z0), (x1, z1) = joints[k], joints[k + 1]
            # kemer acikliginda alcak korkuluk: bosluk gorunur, sinir okunur. Kapi gozunde korkuluk yok: muhur orada durur.
            mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
            if k in doors:
                self.doors.append({"pos": [round(mx, 3), round(mz, 3)], "inward": [round(-out[0], 4), round(-out[1], 4)],
                                   "edge": [round(mx - out[0] * 1.3, 3), round(mz - out[1] * 1.3, 3)], "wall": name})
                continue
            self.put("Parapet", mx, mz, 0, yaw, [.62, .9, .8], "wall_" + name)
            if rg.random() < .7:
                self.leaf_spots.append((mx - out[0] * 1.0, mz - out[1] * 1.0, yaw, "Leaves_Drift" if rg.random() < .5 else "Leaves_A"))
        for k in r.get("lanterns", []):
            if k >= len(joints):
                self.warn.append("%s: %d. ayak yok, fener atlandi" % (name, k))
                continue
            x, z = joints[k]
            tx, tz = out[1], -out[0]
            px, pz = x - out[0] * 1.35 + tx * 1.0, z - out[1] * 1.35 + tz * 1.0
            self.put("Lantern_Post", px, pz, 0, yaw, 1, "lights", ["lantern"])
            self.local_light(2, "point", (px - out[0] * .5, 2.2, pz - out[1] * .5), AMBER, 5.0, 6.5, "lantern")

    def posts(self, joints, out, yaw, pattern, group, name):
        for k, (x, z) in enumerate(joints):
            m = pattern[k % len(pattern)]
            if m and z < -self.d / 2 + 1.5:      # on kose: 1.1 m siniri
                m = "Post_Low"
            if not m or not self.claim(x, z):
                continue
            if m == "Statue_Winged":
                self.lm_statue({"pos": [x, z], "yaw": yaw, "scale": .62})
                self.contacts.append({"pos": [x, z], "radius": 1.3})
                continue
            self.put(m, x, z, 0, yaw, 1, group, ["edge"])
            self.contacts.append({"pos": [x, z], "radius": 1.0})
            if m == "Brazier":
                self.brazier_light(x, z, out, name)
            if m == "Post_Crystal":
                self.contacts[-1]["radius"] = .9

    def brazier_light(self, x, z, out, name):
        self.local_light(1, "point", (x - out[0] * .9, 2.9, z - out[1] * .9), VIOLET, 11.0, 11.0, "brazier")
        self.parts.append({"kind": "ember", "pos": [round(x, 2), 1.9, round(z, 2)], "size": [.8, 1.6, .8], "rate": 9,
                           "color": "#B58CFF"})
        self.parts.append({"kind": "flame", "pos": [round(x, 2), 1.75, round(z, 2)], "size": [.5, 1.0, .5], "rate": 14,
                           "color": "#A070FF"})
        self.puddles.append({"pos": [x - out[0] * 2.6, z - out[1] * 2.6], "size": [1.9, 1.5], "amount": 1.7})
        self.leaf_spots.append((x - out[0] * 1.3 + out[1] * 1.2, z - out[1] * 1.3 - out[0] * 1.2, 0, "Leaves_B"))

    def style_balustrade(self, name, a, b, out, yaw, rg, r, first):
        br = r.get("fracture", self.fracture)
        joints = self.run_modules(a, b, 4.0, lambda k, n: "Balustrade_Broken" if rg.random() < br else "Balustrade",
                                  "edge_" + name, yaw, ["edge"])
        self.posts(joints if first else joints[1:], out, yaw, r.get("posts", ["Post_Tall"]), "edge_" + name, name)
        self.edge_dressing(name, joints, out, yaw, rg, r)

    def style_parapet(self, name, a, b, out, yaw, rg, r, first):
        br = r.get("fracture", self.fracture)
        joints = self.run_modules(a, b, 4.0, lambda k, n: "Parapet_Broken" if rg.random() < br else "Parapet",
                                  "edge_" + name, yaw, ["edge"])
        self.posts(joints if first else joints[1:], out, yaw, r.get("posts", ["Post_Block"]), "edge_" + name, name)
        self.edge_dressing(name, joints, out, yaw, rg, r)

    def edge_dressing(self, name, joints, out, yaw, rg, r):
        """Kenar taslari (T2), yaprak yiginlari, kristaller, moloz."""
        low = name in ("front", "se", "sw")
        for k in range(len(joints) - 1):
            (x0, z0), (x1, z1) = joints[k], joints[k + 1]
            for j in range(1 if low else 2):
                t = (j + rg.uniform(.25, .75)) / (1 if low else 2)
                x, z = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
                self.put(rg.choice(("EdgeSlab_A", "EdgeSlab_B")), x + out[0] * rg.uniform(.75, 1.15),
                         z + out[1] * rg.uniform(.75, 1.15), rg.uniform(-.06, .03), yaw + rg.uniform(-8, 8) * (4 if low else 1), rg.uniform(.6, .9),
                         "edgeStones", ["tier2Shift"])
            t = rg.uniform(.2, .8)
            x, z = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
            roll = rg.random()
            if roll < r.get("leaves", .6):
                self.leaf_spots.append((x - out[0] * .95, z - out[1] * .95, yaw, "Leaves_Drift" if not low or roll < .3 else "Leaves_A"))
            if rg.random() < r.get("crystals", .3):
                self.put("Crystal_B", x + out[0] * (.95 if low else -.0) - out[0] * (0 if low else .8) + out[1] * .9,
                         z + out[1] * (.95 if low else 0) - out[1] * (0 if low else .8) - out[0] * .9, -.35 if low else 0,
                         rg.uniform(0, 360), rg.uniform(.42, .62) if low else rg.uniform(.5, .8), "crystals", ["crystal"])
            if rg.random() < r.get("rubble", .25):
                t = rg.uniform(.1, .9)
                self.put("Rubble", x0 + (x1 - x0) * t - out[0] * .55, z0 + (z1 - z0) * t - out[1] * .55, 0, rg.uniform(0, 360),
                         rg.uniform(.35, .6), "props")

    def style_low(self, name, a, b, out, yaw, rg, r, first):
        """Kameraya bakan kenar: 1.1 m alti."""
        br = r.get("fracture", self.fracture)

        def pick(k, n):
            if rg.random() < br:
                return rg.choice(tuple(r.get("broken", ("Balustrade_Broken", "Parapet_Broken"))))
            return "Parapet" if (k // 2) % 2 else "Balustrade"
        joints = self.run_modules(a, b, 4.0, pick, "edge_" + name, yaw, ["edge", "low"])
        self.posts(joints, out, yaw, ["Post_Low"], "edge_" + name, name)
        self.edge_dressing(name, joints, out, yaw, rg, r)

    # ---------------------------------------------------------------- anitlar
    def lm_spire(self, m):
        x, z = m["pos"]
        self.put("StepRing", x, z, 0, 0, 1, "landmark", ["landmark"])
        self.put("CrystalSpire", x, z, .54, m.get("yaw", 0), 1, "landmark", ["landmark", "crystalPulse"])
        self.put("BrokenHalo", x, z, 4.7, 24, .52, "landmark", ["slowSpin", "tier3Rise"], rx=76, rz=0)
        yaw = math.radians(m.get("yaw", 0) + 180)
        self.local_light(0, "point", (x + math.sin(yaw) * 2.7, 3.6, z + math.cos(yaw) * 2.7), VIOLET, 17.0, 17.0, "spire")
        self.local_light(0, "point", (x - 1.5, 7.5, z - 2.9), "#8F6AF0", 16.0, 15.0, "spireHigh")
        self.contacts.append({"pos": [x, z], "radius": 4.6})
        self.no_inlay.append({"pos": [x, z], "radius": 4.1})
        self.puddles.append({"pos": [x - 3.6, z - 5.0], "size": [2.0, 1.3], "amount": 1.2})
        self.fog.append({"kind": "shaft", "pos": [x, 6.5, z - .6], "size": [5.0, 13], "rot": [0, 0, 0], "color": "#8A5CFF",
                         "alpha": .30})
        for k in range(3):
            a = self.rg.uniform(0, 6.28)
            self.parts.append({"kind": "ember", "pos": [round(x + math.cos(a) * 2, 2), 2 + k * 2, round(z + math.sin(a) * 2, 2)],
                               "size": [3, 3, 3], "rate": 6, "color": "#B58CFF"})
        hw, hd = self.w / 2, self.d / 2
        n, r = 10, 4.05
        corner = (math.copysign(hw, x), math.copysign(hd, z))
        ang = math.atan2(-corner[1] + z, -corner[0] + x)
        arc = [(x + math.cos(ang + t) * r, z + math.sin(ang + t) * r) for t in
               [math.radians(-100 + 200 * k / n) for k in range(n + 1)]]
        arc = [(min(hw, max(-hw, p[0])), min(hd, max(-hd, p[1]))) for p in arc]
        self.blockers.append({"shape": "circle", "reason": "spire", "pos": [x, z], "radius": r})
        self.blockers.append({"shape": "polygon", "reason": "spireCorner",
                              "points": [[round(v, 3) for v in p] for p in
                                         ((x, z), (corner[0], z - math.copysign(.5, z)), corner, (x - math.copysign(.5, x), corner[1]))]})

    def lm_tree(self, m):
        x, z = m["pos"]
        s = m.get("scale", 1.0)
        if m.get("bastion", True):
            self.put("StepRing", x, z, -.54 * .62 - .02, 0, [.62, .62, .62], "bastion")
            self.put("FloatStone_B", x, z, -1.5, self.rg.uniform(0, 360), [1.7, 1.5, 1.7], "bastion")
            self.put("Planter", x, z, -.03, 0, 1.0, "bastion")
        self.put(m.get("module", "Tree_A"), x, z, .55 if m.get("bastion", True) else m.get("y", 0), m.get("yaw", 0), s, "trees", ["wind"])
        ix, iz = -math.copysign(1, x), 0
        self.leaf_spots += [(x + ix * 3.0, z + self.rg.uniform(-1.4, .6), 0, "Leaves_A"),
                            (x + ix * 4.4, z + self.rg.uniform(-2, 1), 40, "Leaves_B")]
        self.parts.append({"kind": "leaf", "pos": [round(x + ix * 2, 2), 3.5, round(z, 2)], "size": [6, 2, 5], "rate": 2.5,
                           "color": "#7A1A34"})

    def lm_statue(self, m):
        x, z = m["pos"]
        self.put("Statue_Winged", x, z, 0, m.get("yaw", 0), m.get("scale", 1.0), "landmark", ["landmark"])
        self.local_light(1, "spot", (x + 1.5, .7, z - 2.6), m.get("lightColor", "#B9A4F0"), m.get("lightIntensity", 13.0), 7.0, "statue", rot=[-32, -28, 0], angle=75)

    def lm_crystals(self, m):
        x, z = m["pos"]
        y = m.get("y", 0.0)
        self.put(m.get("module", "Crystal_A"), x, z, y, self.rg.uniform(0, 360), m.get("scale", 1.0), "crystals", ["crystalPulse"],
                 rx=m.get("lean", 0))
        if m.get("light"):
            self.local_light(1, "point", (x, max(1.3, y + 2.2), z), VIOLET, m["light"], m.get("range", 10.0), "crystal")
        self.puddles.append({"pos": [x * .86, z * .86], "size": [1.8, 1.4], "amount": 1.4})

    def lm_column(self, m):
        x, z = m["pos"]
        self.put(m.get("module", "Column_Broken"), x, z, m.get("y", 0), m.get("yaw", 0), m.get("scale", 1), "landmark", ["wall"])
        self.contacts.append({"pos": [x, z], "radius": 1.4})
        self.block(m, x, z)

    def lm_prop(self, m):
        x, z = m["pos"]
        self.put(m["module"], x, z, m.get("y", 0), m.get("yaw", 0), m.get("scale", 1), m.get("group", "props"), m.get("tags", []),
                 m.get("rx", 0), m.get("rz", 0))
        self.block(m, x, z)

    def block(self, m, x, z):
        """Dekorun oynanis engeli: {"circle": r} ya da {"box": [en, derinlik]} (modulun yaw'iyla doner)."""
        b = m.get("blocker")
        if not b:
            return
        if "circle" in b:
            self.blockers.append({"shape": "circle", "reason": m.get("module", "prop"), "pos": [x, z], "radius": b["circle"]})
        else:
            w, d = b["box"]
            a = math.radians(m.get("yaw", 0))
            ca, sa = math.cos(a), math.sin(a)
            pts = []
            for u, v in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)):
                pts.append([round(x + u * ca + v * sa, 3), round(z - u * sa + v * ca, 3)])
            self.blockers.append({"shape": "polygon", "reason": m.get("module", "prop"), "points": pts})
        self.contacts.append({"pos": [x, z], "radius": m.get("contact", 1.6)})
        self.no_inlay.append({"pos": [x, z], "radius": m.get("noInlay", 1.4)})

    def interactable(self, m):
        """Oynanista vurulan nesneler. hangSlab: zemindeki civi vurulunca havada donmus levha duser, dustugu yer siper olur.
        crystalCover: kristal obegi siperdir; kilicla kirilir, parcalari cevredeki dusmanlara savrulur."""
        x, z = m["pos"]
        rg = random.Random("%s/int/%d" % (self.s["seed"], len(self.interactables)))
        rec = {"kind": m["kind"], "pos": [x, z]}
        if m["kind"] == "hangSlab":
            hgt = m.get("height", 4.6)
            rec.update(height=hgt, radius=m.get("radius", 2.2), landed=m.get("landed", 1.3))
            rec["nail"] = len(self.inst)
            self.put("Anchor_Nail", x, z, 0, rg.uniform(0, 360), 1, "interactable", ["interactable"])
            rec["slab"] = len(self.inst)
            self.put(m.get("module", "FrozenSlab_C"), x, z, hgt, rg.uniform(0, 360), m.get("scale", 1.0), "interactable",
                     ["interactable", "slowBob"], rg.uniform(-12, 12), rg.uniform(-12, 12))
            self.no_inlay.append({"pos": [x, z], "radius": 1.0})   # civinin isigi emisyondan: yerel isik butcesini yemez
        elif m["kind"] == "crystalCover":
            r = m.get("radius", 1.05)
            rec.update(radius=r, hits=m.get("hits", 3), burst=m.get("burst", 2.8))
            rec["crystal"] = len(self.inst)
            self.put(m.get("module", "Crystal_A"), x, z, m.get("y", -.25), rg.uniform(0, 360), m.get("scale", 1.0), "interactable",
                     ["interactable", "crystalPulse"])
            rec["blocker"] = len(self.blockers)
            self.blockers.append({"shape": "circle", "reason": "crystalCover", "pos": [x, z], "radius": r})
            self.contacts.append({"pos": [x, z], "radius": 1.6})
            self.no_inlay.append({"pos": [x, z], "radius": 1.4})
        else:
            raise SystemExit("bilinmeyen etkilesim: " + m["kind"])
        self.interactables.append(rec)

    def lm_light(self, m):
        x, z = m["pos"]
        col = {"violet": VIOLET, "cyan": CYAN, "amber": AMBER}[m["color"]]
        self.local_light(m.get("priority", 1), "point", (x, m.get("y", 2.5), z), col, m["intensity"], m["range"], m.get("tag", "accent"))

    def lm_rift(self, m):
        """Yarik: zeminde bosluga acilan delik. Levhalar kopar, kenar kaya govdeyle biter; dipte mor isik, icinde asili taslar.
        Oynanista daire engeldir (oyun duzleminde elips)."""
        x, z = m["pos"]
        R = m["radius"]
        rg = random.Random("%s/rift/%s" % (self.s["seed"], m.get("seed", 0)))
        self.holes.append({"pos": [x, z], "radius": R, "jag": m.get("jag", .18), "seed": m.get("seed", 0)})
        self.blockers.append({"shape": "circle", "reason": "rift", "pos": [x, z], "radius": round(R * (1 - m.get("jag", .18) * .3) - .2, 3)})
        self.no_inlay.append({"pos": [x, z], "radius": R * 1.25 + .5})
        # ic duvar: kameraya bakan (guneydeki) kenarin karsisi, kuzey yarisi gorunur
        for k in range(m.get("walls", 5)):
            a = math.radians(30 + 120 * k / max(1, m.get("walls", 5) - 1))
            px, pz = x + math.cos(a) * (R - .2), z + math.sin(a) * (R - .2)
            yaw = math.degrees(math.atan2(-(px - x), -(pz - z))) + 180
            self.put("Cliff", px, pz, -.05, yaw, [.42, .55, .42], "rift", ["rift"])
        for k in range(m.get("crystals", 4)):
            a = rg.uniform(.3, 2.8)
            self.put(rg.choice(("CliffCrystals", "Crystal_B")), x + math.cos(a) * (R - .9), z + math.sin(a) * (R - .9),
                     rg.uniform(-2.6, -1.2), rg.uniform(0, 360), rg.uniform(.6, .9), "rift", ["rift", "crystalPulse"], rx=rg.uniform(-25, 25))
        for k in range(m.get("stones", 7)):
            a, d = rg.uniform(0, 6.28), rg.uniform(.15, .75) * R
            self.put(rg.choice(("FloatStone_A", "FloatStone_B", "FrozenSlab_A", "FrozenSlab_C", "FrozenShard")), x + math.cos(a) * d,
                     z + math.sin(a) * d, rg.uniform(-5.5, -1.0), rg.uniform(0, 360), rg.uniform(.4, .8), "rift", ["slowBob", "tier3Rise"],
                     rg.uniform(-20, 20), rg.uniform(-20, 20))
        self.local_light(0, "point", (x, -3.0, z), VIOLET, m.get("light", 40.0), R * 3.2, "riftGlow")
        self.fog.append({"kind": "shaft", "pos": [x, 2.5, z], "size": [R * 1.4, 8], "rot": [0, 0, 0], "color": "#8A5CFF", "alpha": .16})
        for k in range(3):
            self.parts.append({"kind": "ember", "pos": [round(x + rg.uniform(-1, 1), 2), -1.0, round(z + rg.uniform(-1, 1), 2)],
                               "size": [R, 2, R], "rate": 5, "color": "#B58CFF"})

    # ---------------------------------------------------------------- Hub: Duran Saniye
    def style_gap(self, name, a, b, out, yaw, rg, r, first):
        """Kenarda bilincli aciklik (Hub cikisi): korkuluk yok, yalniz uclara alcak direk."""
        for x, z in (a, b):
            if self.claim(x, z):
                self.put("Post_Low", x, z, 0, yaw, 1, "edge_" + name, ["edge"])

    def lm_burst(self, m):
        """Donmus patlama: merkezden savrulan levhalar ve kiriklar havada asili kalir; zeminde isinsal catlaklar."""
        x0, z0 = m["pos"]
        R, H = m.get("radius", 8.0), m.get("height", 4.5)
        rg = random.Random("%s/burst/%s" % (self.s["seed"], m.get("seed", 0)))
        clear = m.get("clear", [])
        self.put("Hub_Epicenter", x0, z0, 0, m.get("yaw", 0), 1, "landmark", ["landmark", "station"])
        self.blockers.append({"shape": "circle", "reason": "epicenter", "pos": [x0, z0], "radius": 2.3})
        self.contacts.append({"pos": [x0, z0], "radius": 3.8})
        self.no_inlay.append({"pos": [x0, z0], "radius": 3.7})
        self.local_light(0, "point", (x0, 3.2, z0 - 1.4), VIOLET, m.get("light", 20.0), 15.0, "epicenter")
        self.local_light(0, "point", (x0, 6.5, z0 + .5), "#8F6AF0", 12.0, 13.0, "epicenterHigh")
        self.fog.append({"kind": "shaft", "pos": [x0, 6.0, z0 - .2], "size": [3.2, 12], "rot": [0, 0, 0], "color": "#8A5CFF", "alpha": .26})
        for k in range(4):
            a = rg.uniform(0, 6.28)
            self.parts.append({"kind": "ember", "pos": [round(x0 + math.cos(a) * 1.4, 2), 1.5 + k * 1.2, round(z0 + math.sin(a) * 1.4, 2)],
                               "size": [2.5, 2.5, 2.5], "rate": 5, "color": "#B58CFF"})
        placed = 0
        tries = 0
        n = m.get("count", 18)
        while placed < n and tries < n * 40:
            tries += 1
            a = rg.uniform(0, 2 * math.pi)
            r = R * math.sqrt(rg.uniform(.12, 1.0))
            if math.sin(a) < m.get("frontLimit", -.35) and (math.sin(a) < -.8 or r < R * .45):   # kameraya dogru: yalniz yanlarda ve yuksekte
                continue
            front = math.sin(a) < 0
            x, z = x0 + math.cos(a) * r, z0 + math.sin(a) * r
            if any(math.dist((x, z), c[:2]) < c[2] for c in clear):
                continue
            k = 1 - r / R
            inside = abs(x) < self.w / 2 + .5 and abs(z) < self.d / 2 + .5
            y = (2.1 if inside else .4) + H * k ** 1.1 + rg.uniform(-.35, .35)   # yurunebilir alanin ustunde bas hizasinin uzeri
            if front:
                y = max(y, 3.2)
            mod = rg.choice(("FrozenSlab_A", "FrozenSlab_B", "FrozenSlab_B", "FrozenSlab_C" if r > R * .5 else "FrozenSlab_B"))
            sc = rg.uniform(.85, 1.25) * (.85 + .45 * (r / R))
            self.put(mod, x, z, y, math.degrees(-a) + 90 + rg.uniform(-20, 20), sc, "frozen", ["frozen", "slowBob"],
                     rg.uniform(8, 34) * (1 if rg.random() < .7 else -1), rg.uniform(-14, 14))
            placed += 1
        heave = m.get("heave", {})                    # merkezi saran halka: zeminden kopup yukari savrulmus levhalar
        for j in range(heave.get("count", 0)):
            a = 2 * math.pi * (j + rg.uniform(-.3, .3)) / heave["count"]
            if math.sin(a) < heave.get("frontLimit", -.7):
                continue
            r = rg.uniform(*heave.get("r", (2.6, 4.8)))
            k = 1 - (r - heave.get("r", (2.6, 4.8))[0]) / 2.4
            y = .25 + heave.get("height", 2.6) * max(0, k) ** 1.3 + rg.uniform(0, .5)
            self.put(rg.choice(("FrozenSlab_A", "FrozenSlab_B", "FrozenSlab_B")), x0 + math.cos(a) * r, z0 + math.sin(a) * r, y,
                     math.degrees(-a) + 90 + rg.uniform(-15, 15), rg.uniform(.8, 1.15), "frozen", ["frozen"],
                     rg.uniform(22, 48) * (1 if rg.random() < .75 else -1), rg.uniform(-16, 16))
        if heave:
            self.blockers[-1]["radius"] = heave.get("blocker", 3.6)
        for j in range(m.get("shards", 10)):
            a = rg.uniform(0, 2 * math.pi)
            if math.sin(a) < -.5:
                continue
            r = rg.uniform(2.2, R * .8)
            self.put("FrozenShard", x0 + math.cos(a) * r, z0 + math.sin(a) * r, rg.uniform(1.6, H + 1.2), rg.uniform(0, 360),
                     rg.uniform(.7, 1.2), "frozen", ["frozen"], rg.uniform(-30, 30), rg.uniform(-30, 30))
        cracks = self.s["floor"].setdefault("cracks", [])
        for j in range(m.get("cracks", 9)):
            a = 360 * j / m.get("cracks", 9) + rg.uniform(-14, 14)
            cracks.append({"pos": [round(x0 + math.cos(math.radians(a)) * 2.6, 2), round(z0 + math.sin(math.radians(a)) * 2.6, 2)],
                           "dir": round(a, 1), "length": round(rg.uniform(.45, 1.0) * R, 2), "width": round(rg.uniform(.035, .055), 3)})

    def lm_station(self, m):
        """Hub istasyonu: modul + yerel isik + parcacik + engel."""
        x, z = m["pos"]
        self.put(m["module"], x, z, m.get("y", 0), m.get("yaw", 0), m.get("scale", 1), "station", ["station"] + m.get("tags", []))
        if m.get("blocker"):
            self.blockers.append({"shape": "circle", "reason": m["module"], "pos": [x, z], "radius": m["blocker"]})
        self.contacts.append({"pos": [x, z], "radius": m.get("contact", 2.4)})
        self.no_inlay.append({"pos": [x, z], "radius": m.get("noInlay", 2.0)})
        for lt in m.get("lights", []):
            col = {"violet": VIOLET, "cyan": CYAN, "amber": AMBER}.get(lt["color"], lt["color"])
            ox, oy, oz = lt.get("offset", [0, 2.5, -1.0])
            self.local_light(lt.get("priority", 1), "point", (x + ox, oy, z + oz), col, lt["intensity"], lt["range"],
                             m["module"].lower())
        for pt in m.get("particles", []):
            ox, oy, oz = pt.get("offset", [0, 1.5, 0])
            self.parts.append({"kind": pt["kind"], "pos": [round(x + ox, 2), oy, round(z + oz, 2)], "size": pt.get("size", [1, 1, 1]),
                               "rate": pt.get("rate", 6), "color": pt.get("color", "#FFB765")})

    def lm_unravel(self, m):
        """Donmus anin kenarda sokuldugu yer: levhalar disa ve asagi dogru kopar (ana menu cikisi)."""
        x0, z0 = m["pos"]
        rg = random.Random("%s/unravel" % self.s["seed"])
        for i in range(m.get("count", 9)):
            t = i / max(1, m.get("count", 9) - 1)
            x = x0 + rg.uniform(-1.8, 1.8) * (1 + t)
            z = z0 - .6 - t * m.get("reach", 7.0) + rg.uniform(-.4, .4)
            y = -.15 - t * m.get("drop", 6.0) + rg.uniform(-.3, .2)
            self.put(rg.choice(("FrozenSlab_B", "FrozenSlab_A")), x, z, y, rg.uniform(0, 360), rg.uniform(.7, 1.0) * (1 - .3 * t), "frozen",
                     ["frozen", "slowBob"], rg.uniform(-10, 10) - 25 * t, rg.uniform(-18, 18))
        self.put("StepRing", x0, z0 + 1.6, -.54 * .42 - .02, 0, [.42, .42, .42], "station", ["station"])
        self.local_light(2, "point", (x0, 1.6, z0 + .8), CYAN, 6.0, 7.0, "exit")

    # ---------------------------------------------------------------- bosluk
    def void(self, v):
        rg = self.rng_for("void")
        hw, hd = self.w / 2, self.d / 2
        mist_color = v.get("mist", {}).get("color", "#8F82BC")
        for k in range(v.get("floatStones", 12)):
            side = rg.choice(("back", "back", "left", "right"))
            m = rg.choice(("FloatStone_A", "FloatStone_A", "FloatStone_B", "FloatStone_C"))
            if side == "back":
                x, z = rg.uniform(-hw + 4, hw + 2), hd + rg.uniform(4, 15)
            else:
                x, z = (hw + rg.uniform(4, 9)) * (1 if side == "right" else -1), rg.uniform(-hd * .4, hd + 4)
            self.put(m, x, z, rg.uniform(-7.5, -.6), rg.uniform(0, 360), rg.uniform(.6, 1.15), "float",
                     ["tier3Rise", "slowBob"], rg.uniform(-14, 14), rg.uniform(-14, 14))
        for f in v.get("far", []):
            self.put(f["module"], f["pos"][0], f["pos"][2], f["pos"][1], f.get("yaw", 0), f.get("scale", 1), "far", ["far"],
                     f.get("rx", 0), f.get("rz", 0))
            if f["module"].startswith("FarTower"):      # taban bulut denizine keskin kesikle girmesin
                fx, fy, fz = f["pos"]
                for dy, w, al in ((2.0, 26, .85), (5.5, 22, .55)):
                    self.fog.append({"kind": "mist", "pos": [fx, round(fy + dy, 2), round(fz - 7, 2)], "size": [w, round(w * .42, 2)],
                                     "rot": [35, 0, 0], "color": mist_color, "alpha": al})
        # kameraya bakan butun zemin kenarlarinin (on ve on capraz) altina ucurum
        n_out, idx = len(self.floor_outline), 0
        for e in range(n_out):
            a, b = self.floor_outline[e], self.floor_outline[(e + 1) % n_out]
            full = math.dist(a, b)
            ux, uz = (b[0] - a[0]) / full, (b[1] - a[1]) / full
            nx, nz = uz, -ux
            if nz > -.3:
                continue
            yaw = math.degrees(math.atan2(-nx, -nz))      # modulun on yuzu (-z) disa bakar
            n = max(1, round(full / 8))
            for k in range(n):
                t = (k + .5) / n
                x, z = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
                self.put("Cliff", x, z, 0, yaw, [full / n / 8, 1, 1], "cliff")
                if idx % 3 != 2:
                    o = rg.uniform(-.25, .25) * full / n
                    self.put("CliffCrystals", x + ux * o - nx * .1, z + uz * o - nz * .1, rg.uniform(-.5, .15),
                             yaw + rg.uniform(-14, 14), rg.uniform(.7, 1.1), "cliff", ["crystalPulse"])
                for _ in range(2):                        # alt silueti bozan asili kayalar
                    d = rg.uniform(.2, 2.6)
                    self.put(rg.choice(("FloatStone_A", "FloatStone_A", "FloatStone_B")), x - nx * d + rg.uniform(-3, 3),
                             z - nz * d, rg.uniform(-12.5, -8.5), rg.uniform(0, 360), rg.uniform(.6, 1.1), "cliff",
                             ["tier3Rise", "slowBob"], rg.uniform(-14, 14), rg.uniform(-14, 14))
                idx += 1
        mist = v.get("mist", {})
        for k in range(mist.get("count", 26)):
            t = rg.random()
            side = rg.choice(("back", "back", "back", "left", "right", "front"))
            if side == "back":
                x, z, y = rg.uniform(-34, 34), hd + 6 + t * 36, -5 - t * 13 + rg.uniform(-1, 1)
            elif side == "front":
                x, z, y = rg.uniform(-22, 22), -hd - rg.uniform(3.5, 8), rg.uniform(-9, -5)
            else:
                x, z, y = (hw + 4 + t * 16) * (1 if side == "right" else -1), rg.uniform(-hd, hd + 10), -4.5 - t * 8
            s = rg.uniform(12, 24)
            self.fog.append({"kind": "mist", "pos": [round(x, 2), round(y, 2), round(z, 2)], "size": [round(s, 2), round(s * .42, 2)],
                             "rot": [35, 0, round(rg.uniform(-8, 8), 1)], "color": mist.get("color", "#8F82BC"),
                             "alpha": round(rg.uniform(.25, .55), 2)})
        for s in v.get("veils", []):                 # arka katmanlarin arasindaki genis sis perdeleri
            self.fog.append({"kind": "mist", "pos": list(s["pos"]), "size": s["size"], "rot": [35, 0, 0],
                             "color": s.get("color", mist.get("color", "#8F82BC")), "alpha": s["alpha"]})
        for s in v.get("shafts", []):
            self.fog.append({"kind": "shaft", "pos": s["pos"], "size": s["size"], "rot": s.get("rot", [0, 0, 18]),
                             "color": s.get("color", "#A99BE0"), "alpha": s.get("alpha", .12)})
        self.parts.append({"kind": "dust", "pos": [0, 2.2, 0], "size": [self.w, 4.4, round(self.d, 2)], "rate": 26, "color": "#B9A9E8"})
        self.parts.append({"kind": "dust", "pos": [0, -4, round(hd + 8, 2)], "size": [self.w * 1.4, 6, 14], "rate": 16, "color": "#9C86E0"})

    # ---------------------------------------------------------------- tamami
    def build(self):
        s = self.s
        self.cands = []
        play, names = self.boundary()
        barrier = self.offset(play, .75)
        self.floor_outline = self.offset(play, s.get("apron", 1.75))
        n = len(play)
        segs = []
        for i in range(n):
            a, b = barrier[i], barrier[(i + 1) % n]
            L = math.dist(a, b)
            out = ((b[1] - a[1]) / L, -(b[0] - a[0]) / L)
            runs = s["edges"].get(names[i])
            segs.append([list(a), list(b)])
            if runs:
                self.edge(names[i], a, b, out, runs)
        for m in s.get("landmarks", []):
            getattr(self, "lm_" + m["kind"])(m)
        for m in s.get("interactables", []):
            self.interactable(m)
        self.void(s.get("void", {}))
        sea = s["mood"]["atmosphere"]["sky"]["y"]
        for f in self.fog:                       # kart bulut denizini keserse duz cizgi gorunur
            if f["kind"] == "mist":
                low = f["size"][1] / 2 * abs(math.cos(math.radians(f["rot"][0])))
                f["pos"][1] = round(max(f["pos"][1], sea + low + 1.6), 2)
        for x, z, yaw, mod in self.leaf_spots:
            if mod != "Leaves_Drift" and self.rg.random() < .08:
                continue
            self.put(mod, x, z, .004, yaw if mod == "Leaves_Drift" else self.rg.uniform(0, 360), self.rg.uniform(.75, 1.15), "leaves", ["leaves"])
        # isik butcesi: en cok 10 nokta/spot; oncelik sirasi
        self.cands.sort(key=lambda c: (c[0], c[1]))
        limit = s.get("maxLights", 10)
        for prio, _, a, kw in self.cands[:limit]:
            self.light(*a, **kw)
        dropped = len(self.cands) - limit
        if dropped > 0:
            self.warn.append("%d yerel isik butce disi kaldi (emisyon ve parcacik duruyor)" % dropped)
        mood = s["mood"]
        moon = mood["moon"]
        self.light("directional", (0, 20, 0), moon["color"], moon["intensity"], 0, "moon", rot=moon["rot"], shadows=True)
        for key in ("fill", "back"):
            if key in mood:
                self.light("directional", (0, 20, 0), mood[key]["color"], mood[key]["intensity"], 0, key,
                           rot=mood[key]["rot"], shadows=False)
        fl = s["floor"]
        for p in fl.get("puddles", []):
            self.puddles.append(p)
        ox = [p[0] for p in self.floor_outline]
        oz = [p[1] for p in self.floor_outline]
        rect = [round(min(ox), 3), round(min(oz), 3), round(max(ox), 3), round(max(oz), 3)]
        scene = s["scene"]
        kinds = [("Floor", ["floor"]), ("Inlay", ["inlay", "tier1Glow"]), ("Cracks", ["tier3Crack"])]
        if fl.get("detailSpec"):
            kinds.append(("Details", ["floorDetail"]))
        for kind, tags in kinds:
            self.inst.insert(0, {"module": "%s_%s" % (kind, scene), "pos": [0, 0, 0], "rot": [0, 0, 0], "scale": [1, 1, 1],
                                 "group": "floor", "tags": tags})
        for rec in self.interactables:            # zemin parcalari basa eklendi: ornek sirasi kaydi
            for key in ("nail", "slab", "crystal"):
                if key in rec:
                    rec[key] += len(kinds)

        def rr(p):
            return [round(v, 3) for v in p]
        result = {
            "schema": "tb.layout/1", "scene": scene, "kit": s["kit"], "seed": s["seed"], "intent": s.get("intent", ""),
            "space": "sahne uzayi: koken arena merkezi, x sag, y yukari, z kameradan uzaga, metre; rot Unity euler (derece)",
            "arena": {"width": self.w, "height": self.h, "depth": round(self.d, 3), "walkable": [rr(p) for p in play],
                      "blockers": self.blockers, "doors": self.doors, "interactables": self.interactables,
                      "start": s.get("start", [0, round(-self.d / 2 + 4.0, 3)]), "spawns": s.get("spawns", [])},
            "floor": {"outline": [rr(p) for p in self.floor_outline], "uvRect": rect, "slabSize": fl["slabSize"],
                      "joint": fl["joint"], "jointAxes": fl.get("jointAxes", [8, 63, 128]), "edges": [[rr(p) for p in sg] for sg in segs],
                      "puddles": [dict(p, pos=rr(p["pos"])) for p in self.puddles],
                      "contacts": [dict(c, pos=rr(c["pos"])) for c in self.contacts],
                      "noInlay": self.no_inlay, "inlay": fl["inlay"], "cracks": fl["cracks"],
                      "macro": "Textures/T_%s_FloorMacro.png" % scene},
            "atmosphere": mood["atmosphere"],
            "instances": self.inst, "lights": self.lights, "fogCards": self.fog, "particles": self.parts,
            "tierReactions": s.get("tierReactions", TIERS), "warnings": self.warn,
        }
        if "views" in s:
            result["views"] = s["views"]
        if self.holes:
            result["floor"]["holes"] = self.holes
        for key in ("channelSource", "arenaRing", "calm", "detailSpec", "chips"):
            if key in fl:
                result["floor"][key] = fl[key]
        g = ch.build(result)
        first = [v for ln in g["lines"] if ln["item"] == g["sourceItem"] for v in ln["values"]]
        ring = [v for ln in g["lines"] if ln["item"] == fl.get("arenaRing") for v in ln["values"]]
        if fl.get("channelSource"):
            result["floor"]["channels"] = {
                "texture": "Textures/T_%s_Channels.png" % scene, "textureSmall": "Textures/T_%s_Channels_1024.png" % scene,
                "maxMeters": round(g["maxMeters"], 3), "spireRingEnd": round(max(first), 4) if first else 0,
                "armsEnd": round(min(ring), 4) if ring else 1, "source": [round(v, 3) for v in g["source"]],
                "meshUv": {"UV1": "arena 0..1 (uvRect)", "UV2": "x mesafe, y kol kimligi; yalniz EnvInlay"}}
        if g["dropped"]:
            print("  bilgi: kanala baglanmayan %d kakma parcasi kaldirildi (oge %s)" % (len(g["dropped"]), g["dropped"]))
        return result


TIERS = [
    {"tag": "tier1Glow", "tier": 1, "effect": "emission", "material": "EnvInlay", "values": [0.0, 0.1, 0.2, 0.32], "fade": 0.6},
    {"tag": "crystalPulse", "tier": 1, "effect": "emissionPulse", "amount": 0.25, "period": 2.4},
    {"tag": "tier2Shift", "tier": 2, "effect": "displace", "offsetMin": [-0.12, 0.03, -0.12], "offsetMax": [0.12, 0.22, 0.12],
     "rotMax": 7, "fade": 0.9},
    {"tag": "tier3Crack", "tier": 3, "effect": "emission", "material": "EnvCrack", "values": [0.0, 0.0, 0.3, 2.5], "fade": 0.5},
    {"tag": "tier3Rise", "tier": 3, "effect": "rise", "height": [0.6, 1.8], "rotMax": 12, "fade": 1.6},
    {"tag": "slowSpin", "tier": 0, "effect": "spin", "axis": [0, 0, 1], "degPerSec": 1.5, "tierScale": [1, 1.5, 2.5, 4]},
    {"tag": "slowBob", "tier": 0, "effect": "bob", "height": 0.18, "period": 7},
]


def out_dir(spec):
    return ec.KIT_DIR if spec.get("publish") else "%s/rooms/%s" % (ec.WORK, spec["scene"])


def main():
    for path in sys.argv[1:]:
        spec = ec.read_json(path)
        if spec.get("schema") != "tb.env.intent/1":
            raise SystemExit("beklenen sema tb.env.intent/1: " + path)
        layout = Layout(spec).build()
        out = "%s/%s.layout.json" % (out_dir(spec), spec["scene"])
        ec.write_json(out, layout)
        local = [x for x in layout["lights"] if x["type"] != "directional"]
        print("%s: %d ornek, %d yerel isik, %d sis karti -> %s" % (spec["scene"], len(layout["instances"]), len(local),
                                                                  len(layout["fogCards"]), out))
        for w in layout["warnings"]:
            print("  uyari: " + w)


if __name__ == "__main__":
    main()
