"""Adim karisiminda basan ayagin dunya kaymasini olcer (disa yazilmis FBX + manifest).

  blender -b --factory-startup --python anim_blend.py -- --dir <klip klasoru> --set "Idle,Walk,Run,..." [--set ...]
      [--linear] [--floor 0.015]

Calisma anindaki gibi: GaitSync (gait_sync.py) agirlik ve klip zamanlarini verir; kemiklerin YEREL donusleri karisir,
bacak zinciri yeniden kurulur. Unity'nin humanoid kas uzayi degildir. Kayma iki ayri tanimla verilir:
  height: karisimdaki ayagin topu yerden --floor (m) yuksekligin altinda (karisim algoritmasindan bagimsiz)
  window: GaitSync'in basma bolumu
Iki ayaktan biri icin yeterli ornek yoksa deger null'dir ve sonuc basarisizdir. --linear: eski tek dogrusal evre.
"""
import json
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gait_sync import SWITCH, GaitSync

PRE = "mixamorig:"
CHAIN = ["Hips"] + [s + b for s in ("Left", "Right") for b in ("UpLeg", "Leg", "Foot", "ToeBase")]
PARENT = {"LeftUpLeg": "Hips", "RightUpLeg": "Hips"}
for _s in ("Left", "Right"):
    PARENT.update({_s + "Leg": _s + "UpLeg", _s + "Foot": _s + "Leg", _s + "ToeBase": _s + "Foot"})
WEIGHTS = (0.0, 0.125, 0.25, 0.375, 0.5, 0.75, 1.0)
DT = 1.0 / 233.0           # kare hizinin kati degil: yari karelere denk gelen ortusme olcumu bozar
LIMIT_MEDIAN, LIMIT_P95 = 0.10, 0.35
MIN_SAMPLES = 12            # ayak basina (uc dongu)


class Clip:
    def __init__(self, folder, name):
        self.name = name
        man = json.load(open(os.path.join(folder, name + ".move.json"), encoding="utf-8"))
        sc = bpy.context.scene
        self.n = int(man["frameCount"])
        fps = float(man.get("fps") or man.get("spec", {}).get("timing", {}).get("fps") or 60)
        sc.render.fps, sc.render.fps_base = int(round(fps)), 1.0
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"), anim_offset=0.0,
                                 automatic_bone_orientation=False, ignore_leaf_bones=False)
        new = [o for o in bpy.data.objects if o not in before]
        arm = next(o for o in new if o.type == 'ARMATURE')
        self.scale = float(man.get("characterScale") or 1.0)
        self.stride = float(man.get("strideSpeedScaled") or 0.0)
        self.length = self.n / fps
        self.mark = None
        c = man.get("contacts") or {}
        if self.stride and c.get("L") and c.get("R"):
            self.mark = [c["L"][0][0] / self.n, c["L"][0][1] / self.n, c["R"][0][0] / self.n, c["R"][0][1] / self.n]
        last = int(round(arm.animation_data.action.frame_range[1]))
        mw = arm.matrix_world.copy()
        rest = {b: mw @ arm.data.bones[PRE + b].matrix_local for b in CHAIN}
        self.rest = rest
        self.rel = {b: rest[PARENT[b]].inverted() @ rest[b] for b in CHAIN if b in PARENT}
        self.frames = []
        for f in range(self.n + 1):
            sc.frame_set(f + last - self.n)
            w = {b: mw @ arm.pose.bones[PRE + b].matrix for b in CHAIN}
            rot = {"Hips": w["Hips"].to_quaternion()}
            for b, p in PARENT.items():
                rot[b] = (w[p].inverted() @ w[b]).to_quaternion()
            self.frames.append((w["Hips"].translation.copy(), rot))
        for o in new:
            bpy.data.objects.remove(o)

    def at(self, t01):
        x = (t01 % 1.0) * self.n
        i = min(int(x), self.n - 1)
        u = x - i
        (p0, r0), (p1, r1) = self.frames[i], self.frames[i + 1]
        return p0.lerp(p1, u), {b: r0[b].slerp(r1[b], u) for b in r0}


def blend(parts):
    """[(agirlik, klip, zaman)] -> karisik poz: kalca konumu + yerel donusler (isaret duzeltmeli normalize toplam)."""
    pos = Vector((0, 0, 0))
    acc, ref = {}, {}
    for w, clip, t in parts:
        if w <= 1e-6:
            continue
        p, rot = clip.at(t)
        pos += p * w
        for b, q in rot.items():
            if b not in acc:
                ref[b], acc[b] = q, Vector((0, 0, 0, 0))
            k = w if q.dot(ref[b]) >= 0 else -w
            acc[b] += Vector((q.w, q.x, q.y, q.z)) * k
    return pos, {b: Quaternion(v).normalized() for b, v in acc.items()}


def balls(clip, pose):
    pos, rot = pose
    unit = clip.rest["Hips"].to_scale().x
    w = {"Hips": Matrix.LocRotScale(pos, rot["Hips"], Vector((unit,) * 3))}
    out = {}
    for s in ("Left", "Right"):
        for b in ("UpLeg", "Leg", "Foot", "ToeBase"):
            n = s + b
            w[n] = w[PARENT[n]] @ Matrix.LocRotScale(clip.rel[n].translation, rot[n], Vector((1, 1, 1)))
        out[s[0]] = w[s + "ToeBase"].translation.copy()
    return out


def pct(v, p):
    v = sorted(v)
    return v[min(len(v) - 1, int(p * len(v)))]


def stats(by_foot):
    if min(len(v) for v in by_foot.values()) < MIN_SAMPLES:
        return {"median": None, "p95": None, "max": None, "samples": {s: len(v) for s, v in by_foot.items()},
                "ok": False, "error": "BASAN AYAK BULUNAMADI: olcum yok"}
    v = by_foot["L"] + by_foot["R"]
    m, p = pct(v, 0.5), pct(v, 0.95)
    return {"median": round(m, 3), "p95": round(p, 3), "max": round(max(v), 3), "samples": {s: len(x) for s, x in by_foot.items()},
            "ok": m <= LIMIT_MEDIAN and p <= LIMIT_P95}


def sync_of(gaits, linear=False):
    return GaitSync([[c.length, c.stride] + (c.mark or [0, 0, 0, 0]) for c in gaits], not linear)


class Probe:
    """Calisan bir GaitSync'in kurdugu pozda iki ayagin kaymasini toplar."""

    def __init__(self, idle, gaits, g, floor, linear=False):
        self.idle, self.gaits, self.g, self.linear = idle, gaits, g, linear
        self.sc = gaits[0].scale
        self.floor = floor / self.sc
        self.rest = {s: gaits[0].rest[n + "ToeBase"].translation.z for s, n in (("L", "Left"), ("R", "Right"))}
        self.res = {"height": {"L": [], "R": []}, "window": {"L": [], "R": []}}
        self.mark()

    def feet(self):
        g = self.g
        parts = [(g.loco * w, c, t) for w, c, t in zip(g.w, self.gaits, g.t)]
        if self.idle is not None and g.loco < 1:
            parts.append((1 - g.loco, self.idle, 0.0))
        return balls(self.gaits[0], blend(parts))

    def mark(self):
        self.prev, self.seg = self.feet(), self.g.seg

    def take(self, speed):
        cur, seg = self.feet(), self.g.seg
        for s in "LR":
            d = (cur[s] - self.prev[s]) * (self.sc / DT)
            slip = (d.x * d.x + (-d.y + speed) ** 2) ** 0.5      # karakter -Y'ye bakar: ileri = -y
            if max(cur[s].z, self.prev[s].z) - self.rest[s] < self.floor:
                self.res["height"][s].append(slip)
            if not self.linear and seg == self.seg == (0 if s == "L" else 2):
                self.res["window"][s].append(slip)
        self.prev, self.seg = cur, seg

    def report(self):
        out = {"height": stats(self.res["height"])}
        if not self.linear:
            out["window"] = stats(self.res["window"])
        return out


def measure(idle, gaits, pos, loco, speed, linear, floor):
    """Sabit karisim agirliginda uc dongu."""
    g = sync_of(gaits, linear)
    for _ in range(40):
        g.force(pos, loco, speed, DT)
    pr, cad = Probe(idle, gaits, g, floor, linear), []
    for _ in range(int(3.0 / max(g.rate, 0.2) / DT)):
        g.force(pos, loco, speed, DT)
        pr.take(speed)
        cad.append(g.rate)
    out = {"speed": round(speed, 3), "loco": round(loco, 3), "synced": g.synced}
    out.update(pr.report())
    return out


def steady(idle, gaits, speed, floor):
    """Surucunun bu hizda kendi sectigi kararli durum."""
    g = sync_of(gaits)
    for _ in range(360):
        g.step(speed, DT)
    k = int(round(g.pos))
    out = {"speed": round(speed, 3), "gait": gaits[k].name, "loco": round(g.loco, 3), "rate": round(g.rate * gaits[k].length, 3)}
    if g.loco <= 0.0:
        out["gait"] = idle.name
        return out
    pr = Probe(idle, gaits, g, floor)
    for _ in range(int(3.0 / max(g.rate, 0.2) / DT)):
        g.step(speed, DT)
        pr.take(speed)
    out.update(pr.report())
    return out


def switch(idle, gaits, i, floor):
    """Adim degisiminin kendisi (GaitSync SWITCH suresi): 12 evreden, hizlanirken ve yavaslarken."""
    mid = (gaits[i].stride * gaits[i + 1].stride) ** 0.5
    out = {"pair": [gaits[i].name, gaits[i + 1].name], "at": round(mid, 3)}
    for name, v0, v1, goal in (("up", mid * 0.9, mid * 1.06, i + 1), ("down", mid * 1.1, mid * 0.94, i)):
        pr = None
        for start in range(12):
            g = sync_of(gaits)
            for _ in range(360):
                g.step(v0, DT)
            for _ in range(int(start / 12.0 / max(g.rate, 0.2) / DT)):
                g.step(v0, DT)
            q = Probe(idle, gaits, g, floor)
            if pr is not None:
                q.res = pr.res
            pr = q
            for _ in range(int((SWITCH + 0.01) / DT)):
                g.step(v1, DT)
                pr.take(v1)
            assert abs(g.pos - goal) < 1e-6, (g.pos, goal)
        out[name] = pr.report()
    return out


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    opt = {"set": [], "floor": 0.015, "linear": False, "dir": ""}
    i = 0
    while i < len(a):
        k = a[i][2:]
        if k == "linear":
            opt["linear"] = True
            i += 1
            continue
        if k == "set":
            opt["set"].append(a[i + 1])
        else:
            opt[k] = float(a[i + 1]) if k == "floor" else a[i + 1]
        i += 2
    results = []
    for names in opt["set"]:
        names = names.split(",")
        idle = Clip(opt["dir"], names[0])
        gaits = sorted((Clip(opt["dir"], n) for n in names[1:]), key=lambda c: c.stride)
        rows = []
        for j in range(len(gaits) - 1):
            for w in WEIGHTS:
                v = gaits[j].stride * (1 - w) + gaits[j + 1].stride * w
                r = measure(idle, gaits, j + w, 1.0, v, opt["linear"], opt["floor"])
                r.update(pair=[gaits[j].name, gaits[j + 1].name], weight=w)
                rows.append(r)
        rec = {"idle": idle.name, "gaits": [[c.name, round(c.stride, 4), round(c.length, 4), c.mark] for c in gaits], "blend": rows}
        if not opt["linear"]:
            lo, hi = gaits[0].stride * 0.1, gaits[-1].stride * 1.3
            rec["steady"] = [steady(idle, gaits, lo * (hi / lo) ** (k / 23.0), opt["floor"]) for k in range(24)]
            rec["switch"] = [switch(idle, gaits, k, opt["floor"]) for k in range(len(gaits) - 1)]
        rec["ok"] = all(r["height"]["ok"] for r in rows)
        results.append(rec)
    print("TB_RESULT " + json.dumps({"ok": all(r["ok"] for r in results), "floor": opt["floor"], "linear": opt["linear"],
                                     "limits": [LIMIT_MEDIAN, LIMIT_P95], "sets": results}))


main()
