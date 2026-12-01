"""TempoBlade Asset Studio - V2 karakterin kendi silahi ve kalkaniyla olcum (tb.char.manifest/1).

Silah nesnesi (weaponObjects) sag el kemigine bagli agdir; soket cercevesinde olculur ve cozucuye
"main" parcasi olarak verilir. Kalkan sol on kol kemigine baglidir. Kendini kesme, kapsulle degil,
karede deforme edilmis GERCEK aglarla olculur (dogrusal deri baglama + ucgen kesisimi + derinlik).
Yumusak parcalar (pelerin, etek, pacavra, kolluk) disaridadir: calisma aninda kumas surer.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import tb_common as tb
import tb_rig as tr
from tb_rig import bn

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
CHARS = os.path.join(REPO, "Assets", "_Project", "Art", "Generated", "Characters")
# oyundaki dusman prefab'larinin kullandigi eski modeller
LIVE = {"enemy_footman": "Footman", "enemy_warden": "Paladin", "enemy_duelist": "Duelist", "enemy_shade": "Shade"}
SOFT = ("Tabard", "Cape", "Mantle", "Rags", "Sleeves", "Skirt", "Sash", "Scarf", "Drape", "Flaps")


class Skin:
    """Agin dinlenme koseleri ve kemik agirliklari (dunya uzayi, dogrusal deri baglama)."""

    def __init__(self, obj, arm):
        me = obj.data
        mw = obj.matrix_world
        self.name = obj.name.split(".")[0]
        self.v = np.array([list(mw @ v.co) + [1.0] for v in me.vertices])
        me.calc_loop_triangles()
        self.tri = [tuple(t.vertices) for t in me.loop_triangles]
        names = [g.name for g in obj.vertex_groups]
        used = sorted({names[g.group] for v in me.vertices for g in v.groups if g.weight > 1e-4 and names[g.group] in arm.data.bones})
        self.bones = used
        idx = {b: i for i, b in enumerate(used)}
        self.w = np.zeros((len(me.vertices), len(used)))
        for v in me.vertices:
            for g in v.groups:
                i = idx.get(names[g.group])
                if i is not None:
                    self.w[v.index, i] = g.weight
        self.w /= np.maximum(self.w.sum(axis=1, keepdims=True), 1e-9)
        self.main = [used[i] for i in self.w.argmax(axis=1)] if used else []
        self.inv = [np.array((arm.matrix_world @ arm.data.bones[b].matrix_local).inverted()) for b in used]
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in arm.data.bones}

    def pose(self, world):
        """world: 52 kemigin dunya matrisleri. Ek kumas kemikleri en yakin ortak ustlerini izler."""
        out = np.zeros((len(self.v), 3))
        for i, b in enumerate(self.bones):
            p = b
            while p is not None and p not in world:
                p = self.parent.get(p)
            if p is None:
                continue
            m = np.array(world[p]) @ (self.inv[i] if p == b else self._inv_of(p))
            out += self.w[:, i:i + 1] * (self.v @ m.T)[:, :3]
        return out

    def _inv_of(self, bone):
        return self._extra[bone]

    def bind_extra(self, arm):
        self._extra = {b.name: np.array((arm.matrix_world @ b.matrix_local).inverted()) for b in arm.data.bones}


class Character:
    def __init__(self, stage, cid):
        folder = os.path.join(CHARS, cid)
        self.id = cid
        self._live = None
        self.fbx = os.path.join(folder, cid + ".fbx")
        self.man = tb.load_json(os.path.join(folder, cid + ".char.json"))
        self.scale = float(self.man.get("unityScale", 1.0))
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=self.fbx, use_anim=False, automatic_bone_orientation=False, ignore_leaf_bones=False)
        objs = [o for o in bpy.data.objects if o not in before]
        arm = next(o for o in objs if o.type == 'ARMATURE')
        self.check = tr.compare_rest(stage.rig, arm)
        rig = stage.rig
        wnames = list(self.man.get("weaponObjects", []))
        self.skins, self.weapon, self.shield = [], None, None
        for o in objs:
            if o.type != 'MESH':
                continue
            name = o.name.split(".")[0]
            sk = Skin(o, arm)
            sk.bind_extra(arm)
            if name in wnames:
                if sk.main and sk.main[0] == bn("RightHand"):
                    self.weapon = sk
                else:
                    self.shield = sk
            elif not any(s in name for s in SOFT):
                self.skins.append(sk)
        for o in objs:
            bpy.data.objects.remove(o)
        # silah: soket cercevesinde noktalar (z bicak, x kenar)
        inv = np.array((rig.rest[bn("RightHand")] @ stage.sockets["R"]).inverted())
        P = (self.weapon.v @ inv.T)[:, :3]
        self.weapon_local = P
        top = P[P[:, 2] > P[:, 2].max() - 0.015]
        tip = Vector((float(top[:, 0].mean()), float(top[:, 1].mean()), float(P[:, 2].max())))
        near = sorted(math.hypot(x, y) for x, y, z in P if abs(z) < 0.05)
        head = [Vector(p) for p in P if p[2] > 0.10]
        sectors = {}
        for c in head:
            rad = math.hypot(c.x, c.y)
            key = (int((math.atan2(c.y, c.x) + math.pi) / (2 * math.pi) * 12) % 12, int(c.z / 0.15))
            if rad > 0.035 and (key not in sectors or rad > math.hypot(sectors[key].x, sectors[key].y)):
                sectors[key] = c.copy()
        pts = list(sectors.values())
        self.part = {
            "obj": None, "embedded": True, "points": {}, "frame": Matrix.Identity(4), "frame_inv": Matrix.Identity(4),
            "base": Vector((0, 0, 0.10)), "tip": tip, "gripOff": None, "length": tip.length,
            "gripRadius": tr.clamp(near[len(near) // 2], 0.009, 0.024) if near else tr.GRIP_HANDLE_RADIUS,
            "pommelZ": float(P[:, 2].min()), "guardPts": pts,
            "guardReach": max((math.hypot(c.x, c.y) for c in pts), default=0.0),
        }
        self.shield_frame = next((f for f in self.man.get("shieldFrames", []) if f.get("bone") == bn("LeftForeArm")), None)

    def shield_dirs(self, world, rig):
        """Kalkanin yuzu ve ustu (dunya): manifestteki dinlenme yonleri on kol kemigiyle tasinir."""
        if not self.shield_frame:
            return None
        r = tr.rot3(world[bn("LeftForeArm")]) @ rig.rest_rot[bn("LeftForeArm")].transposed()
        return r @ Vector(self.shield_frame["out"]), r @ Vector(self.shield_frame["up"])

    def shield_angles(self, real, rig):
        """Her karede kalkanin dikligi (ust kenar - dunya yukarisi) ve yuzunun karakterin onune gore yatay acisi."""
        if not self.shield_frame:
            return None
        out = {"tiltMax": 0.0, "tiltFrame": 0, "frontMax": 0.0, "frontFrame": 0}
        fwd = rig.space.direction(0, 0)
        for f, world in enumerate(real):
            o, u = self.shield_dirs(world, rig)
            tilt = math.degrees(math.acos(max(-1.0, min(1.0, u.normalized().z))))
            flat = Vector((o.x, o.y, 0.0))
            front = math.degrees(flat.angle(fwd)) if flat.length > 0.05 else 180.0
            if tilt > out["tiltMax"]:
                out["tiltMax"], out["tiltFrame"] = round(tilt, 1), f
            if front > out["frontMax"]:
                out["frontMax"], out["frontFrame"] = round(front, 1), f
        return out

    def _live_rest(self):
        """Oyundaki dusman prefab'inin eski modelinin dinlenme matrisleri (salt okunur)."""
        if self._live is None:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=os.path.join(REPO, "Assets", "_Project", "Art", "Models", "Enemies", LIVE[self.id] + ".fbx"),
                                     use_anim=False, automatic_bone_orientation=False, ignore_leaf_bones=False)
            objs = [o for o in bpy.data.objects if o not in before]
            arm = next(o for o in objs if o.type == 'ARMATURE')
            mw = arm.matrix_world.copy()
            self._live = {b.name: mw @ b.matrix_local for b in arm.data.bones}
            for o in objs:
                bpy.data.objects.remove(o)
        return self._live

    def retarget(self, real, rig):
        """Oyundaki zincir: klip -> eski iskelet (Humanoid) -> FollowLive ile V2 iskeleti.

        Humanoid BENZETIMDIR ve Unity olcumunun yerini tutmaz: (a) uzuv yonu korunur (zincir cebirsel olarak birimdir,
        fark ~0 cikar) ve (b) dinlenmeye gore donus aynen kopyalanir; KOTUSU raporlanir. Kas sinirlari ve
        humanScale modellenmez. Kalca dinlenme yuksekligi oraniyla olceklenir. Ikinci adim AstralCharBridge / FollowLive formulunun aynisidir. Sonra ayni eklem zinciri
        V2 iskeletinin kemik boylariyla kurulur; kalkan yonu ve ayak yuksekligi klibinkiyle karsilastirilir."""
        if self.id not in LIVE:
            return None
        live = self._live_rest()
        names = [b for b in rig.order if b in live]
        own_head = {b: rig.rest[b].translation for b in names}
        fix = {}
        worst = 0.0
        for s in ("Left", "Right"):
            for a, c in (("Arm", "ForeArm"), ("ForeArm", "Hand"), ("UpLeg", "Leg"), ("Leg", "Foot")):
                a, c = bn(s + a), bn(s + c)
                own = own_head[c] - own_head[a]
                other = live[c].translation - live[a].translation
                worst = max(worst, math.degrees(own.angle(other)))
                fix[a] = own.rotation_difference(other).to_matrix()
        hips = bn("Hips")
        ratio = rig.rest[hips].translation.z / live[hips].translation.z
        eye = Matrix.Identity(3)
        res = {"live": LIVE[self.id], "hipsRatio": round(ratio, 5), "limbRestDeg": round(worst, 3), "missing": len(rig.rest) - len(names),
               "liveHipsHeight": round(live[hips].translation.z, 4), "shieldDelta": 0.0, "footDelta": 0.0, "footFrame": 0,
               "liveFootMin": 9.0, "ownFootMin": 9.0}
        parents = {b: rig.parent[b] for b in names}
        feet = [bn("LeftFoot"), bn("RightFoot"), bn("LeftToeBase"), bn("RightToeBase")]
        for f, world, keep in [(f_, w_, k_) for k_ in (True, False) for f_, w_ in enumerate(real)]:
            lrot, orot = {}, {}
            for b in names:
                d = tr.rot3(world[b]) @ rig.rest_rot[b].transposed()
                F = fix.get(b, eye)
                live_rest = tr.rot3(live[b])
                lrot[b] = (d @ F.transposed() if keep else d) @ live_rest              # keep: uzuv yonu korunur; degilse donus aynen kopyalanir
                orot[b] = lrot[b] @ (live_rest.transposed() @ F @ rig.rest_rot[b])    # FollowLive: live * offset
            lp, op = {}, {}
            for b in names:                                                           # ust kemik once
                p = parents[b]
                if p is None or p not in lp:
                    h = world[b].translation.copy()
                    lp[b] = h / ratio
                    op[b] = lp[b] * ratio
                    continue
                lp[b] = lp[p] + lrot[p] @ (tr.rot3(live[p]).transposed() @ (live[b].translation - live[p].translation))
                op[b] = op[p] + orot[p] @ (rig.rest_rot[p].transposed() @ (own_head[b] - own_head[p]))
            for b in feet:
                dz = abs(op[b].z - world[b].translation.z)
                if dz > res["footDelta"]:
                    res["footDelta"], res["footFrame"] = round(dz, 5), f
            res["liveFootMin"] = min(res["liveFootMin"], round(min(lp[feet[0]].z, lp[feet[1]].z), 4))
            res["ownFootMin"] = min(res["ownFootMin"], round(min(op[feet[0]].z, op[feet[1]].z) * self.scale, 4))
            if self.shield_frame:
                o0, u0 = self.shield_dirs(world, rig)
                fa = bn("LeftForeArm")
                r = orot[fa] @ rig.rest_rot[fa].transposed()
                for v, ref in (("out", o0), ("up", u0)):
                    res["shieldDelta"] = max(res["shieldDelta"], round(math.degrees((r @ Vector(self.shield_frame[v])).angle(ref)), 3))
        return res

    def self_hits(self, real, step=2):
        """Kare basina gercek ag kesisimi. Donus: {cift: {frames, depth, worstFrame}}.

        Tutan elin ve parmaklarin ucgenleri (silahta), kalkani tasiyan kolun ucgenleri (kalkanda) sayilmaz."""
        out = {}
        jobs = [("silah-govde", self.weapon, lambda b: "RightHand" in b, lambda i: self.weapon_local[i][2] > 0.10)]
        if self.shield is not None:
            jobs.append(("kalkan-govde", self.shield, lambda b: b.startswith(bn("LeftForeArm")) or b.startswith(bn("LeftHand")) or b == bn("LeftArm"), None))
        for f in range(0, len(real), step):
            world = real[f]
            solid = [(sk, sk.pose(world)) for sk in self.skins]
            posed = {}
            for label, obj, skip, keep in jobs:
                V = posed.setdefault(obj.name, obj.pose(world))
                idx = [i for i in range(len(V)) if keep is None or keep(i)]
                ks = set(idx)
                tri = [t for t in obj.tri if all(i in ks for i in t)]
                if not tri:
                    continue
                a = BVHTree.FromPolygons([tuple(p) for p in V], tri, epsilon=0.0)
                for sk, B in solid:
                    btri = [t for t in sk.tri if not any(skip(sk.main[i]) for i in t)]
                    self._test(out, label, f, a, V, tri, B, btri, sk)
            if self.shield is not None:
                V, B = posed[self.weapon.name], posed[self.shield.name]
                ks = {i for i in range(len(V)) if self.weapon_local[i][2] > 0.10}
                tri = [t for t in self.weapon.tri if all(i in ks for i in t)]
                a = BVHTree.FromPolygons([tuple(p) for p in V], tri, epsilon=0.0)
                self._test(out, "silah-kalkan", f, a, V, tri, B, self.shield.tri, None)
        return out

    @staticmethod
    def _test(out, label, f, tree_a, V, tri, B, btri, skin):
        if not btri:
            return
        tree_b = BVHTree.FromPolygons([tuple(p) for p in B], btri, epsilon=0.0)
        pairs = tree_a.overlap(tree_b)
        if not pairs:
            return
        # derinlik: kesisen ucgenlerin koselerinden, karsi yuzeyin arkasinda kalanin en uzagi
        depth, where = 0.0, {}
        for ta, tb_ in pairs:
            for i in tri[ta]:
                co, nrm, _idx, _d = tree_b.find_nearest(Vector(V[i]))
                if co is not None:
                    d = -(Vector(V[i]) - co).dot(nrm)
                    if 0.0 < d < 0.12:
                        depth = max(depth, d)
            if skin is not None:
                b = skin.main[btri[tb_][0]].split(":")[-1]
                where[b] = where.get(b, 0) + 1
        rec = out.setdefault(label, {"frames": [], "depth": 0.0, "worstFrame": f, "bones": {}})
        if f not in rec["frames"]:
            rec["frames"].append(f)
        if depth > rec["depth"]:
            rec["depth"], rec["worstFrame"] = round(depth, 4), f
        for b, c in where.items():
            rec["bones"][b] = rec["bones"].get(b, 0) + c


_cache = {}


def load(stage, cid):
    if cid not in _cache:
        _cache[cid] = Character(stage, cid)
    return _cache[cid]
