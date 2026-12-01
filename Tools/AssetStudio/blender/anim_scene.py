"""TempoBlade Asset Studio - gecis ve carpisma incelemesi (V2).

tb.sequence/1: durus + eylem kliplerini oyundaki CombatAnimationPlayer gibi karistirir (durus tabani,
  ustune eylem; giris, cikis noktasi ve cikis sonmesi ayni formul) ve tek filmde gosterir. Boylece
  durus -> saldiri -> durus ve kosu -> saldiri gecisleri gorulur. Karisim yerel kuaterniyonladir
  (Unity kas uzayinda karistirir; fark kucuktur).
tb.clash/1: iki karakteri karsi karsiya koyar, ayni zaman cizelgesinde oynatir ve kilit penceresinde
  iki bicagin en yakin mesafesini olcer.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

import anim_body as ab
import anim_character
import anim_v2 as v2
import anim_view as av
import tb_common as tb
import tb_rig as tr
from tb_rig import bn

HERE = os.path.dirname(os.path.abspath(__file__))
SPECS = os.path.normpath(os.path.join(HERE, "..", "specs"))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))


from gait_sync import GaitSync

find_spec = v2.find_spec


class Solved:
    def __init__(self, stage, clip, weapon=None):
        self.spec = find_spec(clip)
        self.ph, self.parts, self.motion, self.wid = v2.solve(stage, self.spec, weapon)
        self.frames = self.motion.cached_frames()
        self.n, self.fps = self.ph.n, self.ph.fps
        self.length = self.n / self.fps

    def sample(self, seconds):
        t = seconds * self.fps
        t = t % self.n if self.ph.loop else tr.clamp(t, 0.0, float(self.n))
        i = min(int(t), self.n - 1)
        u = t - i
        a, b = self.frames[i], self.frames[i + 1]
        return {k: (ab._sl(a[k].to_quaternion(), b[k].to_quaternion(), u), a[k].translation.lerp(b[k].translation, u)) for k in a}


def mix(a, b, w):
    if w <= 0:
        return a
    if w >= 1:
        return b
    return {k: (ab._sl(a[k][0], b[k][0], w), a[k][1].lerp(b[k][1], w)) for k in a}


def to_basis(pose):
    out = {}
    for k, (q, t) in pose.items():
        m = q.to_matrix().to_4x4()
        m.translation = t
        out[k] = m
    return out


def run_gaits(stage, spec, args):
    """Adim gecisleri, calisma anindaki kuralla (gait_sync): {"idle", "gaits": [...], "speeds": [[sn, m/sn], ...], "character" | "weaponId"}"""
    fps = 60
    solved = []
    for c in [spec["idle"]] + spec["gaits"]:
        keep = list(stage.objs)          # her cozum kendi silahini yukler: hepsi stage.clear() ile silinsin
        solved.append(Solved(stage, c, spec.get("weaponId")))
        stage.objs += [o for o in keep if o not in stage.objs]
    idle, gaits = solved[0], solved[1:]
    char = anim_character.load(stage, spec["character"]) if spec.get("character") else None
    scale = char.scale if char else 1.0
    sync = GaitSync([[g.length, g.motion.stride * scale] + [x / float(g.n) for s in "LR" for x in contact_window(g, s)] for g in gaits])
    keys = spec["speeds"]
    n = int(round(keys[-1][0] * fps))
    frames, labels = [], []
    for f in range(n + 1):
        t = f / fps
        k = next((i for i in range(len(keys) - 1) if t <= keys[i + 1][0]), len(keys) - 2)
        (t0, v0), (t1, v1) = keys[k], keys[k + 1]
        sync.step(v0 + (v1 - v0) * tr.clamp((t - t0) / max(t1 - t0, 1e-6), 0.0, 1.0), 1.0 / fps)
        pose, total = None, 0.0
        for w, g, u in zip(sync.w, gaits, sync.t):
            if w > 1e-5:
                total += w
                p = g.sample(u * g.length)
                pose = p if pose is None else mix(pose, p, w / total)
        frames.append(to_basis(mix(idle.sample(t), pose, sync.loco)))
        labels.append("blend" if abs(sync.pos - round(sync.pos)) > 1e-6 or 0 < sync.loco < 1 else "loop")
    stage.clear()
    tr.bake_action(stage.rig, frames, spec["tag"])
    if char:
        stage.show_character(char.id)
    stage.mirror_action()
    if not char:
        v2.attach(stage, gaits[0].motion, stage.weapon(spec["weaponId"]))
    out_dir = args.preview_dir or os.path.join(REPO, "Docs", "AssetStudio", "onizleme", "hamleler", "gecisler")
    os.makedirs(out_dir, exist_ok=True)
    prev = av.render_motion(stage.scene, stage.rig.space, spec["tag"], out_dir, os.path.join(v2.STUDIO_WORK, "work", "animation", "tiles"),
                            list(range(n + 1)), lambda f: labels[f], None, None, views=tuple(args.views.split(",")),
                            tile=(args.tile, args.tile), fps=fps, video=not args.no_video, max_tiles=args.tiles, columns=10,
                            extent=float(spec.get("viewExtent", 2.9)))
    return {"ok": sync.synced, "synced": sync.synced, "tag": spec["tag"], "frames": n, "preview": prev, "previewDir": out_dir}


def contact_window(solved, s):
    m = solved.motion
    flags = m.contact[s] if m.feet_from_donor else m.feet[s]["planted"]
    r = ab._runs([f for f in range(solved.n) if flags[f]], solved.n)[0]
    return r[0], r[-1]


def run_sequence(stage, spec, args):
    """items: [{"stance": klip, "for": sn}] tabani; actions: [{"clip", "at", "speed", "fadeIn", "fadeOut", "exit"}]"""
    fps = 60
    cache = {}

    def get(c):
        if c not in cache:
            keep = list(stage.objs)
            cache[c] = Solved(stage, c, spec.get("weaponId"))
            for o in stage.objs:
                o.hide_render = True
            stage.objs += keep
        return cache[c]
    total = sum(i["for"] for i in spec["stances"])
    n = int(round(total * fps))
    base = []
    phase = {}
    t = 0.0
    fade = 0.12
    items = spec["stances"]
    for f in range(n + 1):
        t = f / fps
        acc, idx = 0.0, 0
        for i, it in enumerate(items):
            if t >= acc:
                idx, start = i, acc
            acc += it["for"]
        cur = get(items[idx]["stance"]).sample(t)
        if idx > 0 and t - start < fade:
            cur = mix(get(items[idx - 1]["stance"]).sample(t), cur, (t - start) / fade)
        base.append(cur)
    frames, labels = [], []
    active, out_w = None, 0.0
    prev_pose = None
    slot_w = 1.0
    acts = sorted(spec["actions"], key=lambda a: a["at"])
    for f in range(n + 1):
        t = f / fps
        while acts and t >= acts[0]["at"] - 1e-6:
            a = acts.pop(0)
            prev_pose = last_action if (active and out_w > 0) else None
            slot_w = 0.0 if prev_pose else 1.0
            active = dict(a, t0=t, playing=True)
        pose = base[f]
        lab = ""
        if active:
            s = get(active["clip"])
            sp_ = float(active.get("speed", 1.0))
            el = (t - active["t0"]) * sp_
            fi = float(active.get("fadeIn", 0.05))
            if active["playing"]:
                out_w = min(1.0, out_w + (1.0 / fps) / max(fi, 1e-4))
                slot_w = min(1.0, slot_w + (1.0 / fps) / max(fi, 1e-4))
                if el >= s.length * float(active.get("exit", 0.86)):
                    active["playing"] = False
            else:
                out_w = max(0.0, out_w - (1.0 / fps) / max(float(active.get("fadeOut", 0.2)), 1e-4))
            act = s.sample(min(el, s.length))
            if prev_pose and slot_w < 1.0:
                act = mix(prev_pose, act, slot_w)
            last_action = act
            pose = mix(pose, act, out_w)
            lab = "blend" if 0 < out_w < 1 else (s.ph.phase(min(int(el * s.fps), s.n)) if out_w > 0 else "loop")
            if out_w <= 0 and not active["playing"]:
                active = None
        frames.append(to_basis(pose))
        labels.append(lab or "loop")
    # cozumde kullanilan silahlari kaldir, gosterileni tak
    stage.clear()
    parts = stage.weapon(spec["weaponId"])
    ref = next(iter(cache.values()))
    tr.bake_action(stage.rig, frames, spec["tag"])
    stage.mirror_action()
    v2.attach(stage, ref.motion, parts)
    real = tr.sample_world(stage.rig, stage.scene, range(n + 1))
    jumps = {}
    worst = 0.0
    for b in ("Hips", "Spine2", "RightArm", "RightForeArm", "RightHand", "LeftArm", "LeftHand", "LeftUpLeg", "RightUpLeg"):
        d2 = []
        for f in range(1, n):
            v0 = tr.rot_diff_deg(real[f - 1][bn(b)], real[f][bn(b)])
            v1 = tr.rot_diff_deg(real[f][bn(b)], real[f + 1][bn(b)])
            d2.append(abs(v1 - v0))
        jumps[b] = round(max(d2), 1)
        worst = max(worst, jumps[b])
    out_dir = args.preview_dir or os.path.join(REPO, "Docs", "AssetStudio", "onizleme", "hamleler", "gecisler")
    os.makedirs(out_dir, exist_ok=True)
    prev = av.render_motion(stage.scene, stage.rig.space, spec["tag"], out_dir, os.path.join(v2.STUDIO_WORK, "work", "animation", "tiles"),
                            list(range(n + 1)), lambda f: labels[f], None, None, views=tuple(args.views.split(",")),
                            tile=(args.tile, args.tile), fps=fps, video=not args.no_video, max_tiles=args.tiles, columns=10,
                            extent=float(spec.get("viewExtent", 3.0)))
    return {"ok": True, "tag": spec["tag"], "frames": n, "velocityJumpDeg": jumps, "preview": prev, "previewDir": out_dir}


# =====================================================================================
# carpisma
# =====================================================================================

class Second:
    """Ikinci karakter: ayni iskeletli ikinci armatur (dusman modeli ya da Hero.fbx)."""

    def __init__(self, stage, model, distance, scale=1.0, own_weapon=False):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=model, use_anim=False, automatic_bone_orientation=False, ignore_leaf_bones=False)
        self.objs = [o for o in bpy.data.objects if o not in before]
        v2.Stage.dress(self.objs, model, "base")
        self.arm = next(o for o in self.objs if o.type == 'ARMATURE')
        self.check = tr.compare_rest(stage.rig, self.arm)
        self.arm.animation_data_clear()
        self.rest_rig = tr.Rig(self.arm)
        for o in self.objs:
            if o.type == 'MESH' and "Sword" in o.name and not own_weapon:   # V2 dusmanin kendi kilici gorunur
                o.hide_render = True
        sp = stage.rig.space
        turn = Matrix.Translation(sp.point((0, distance, 0))) @ Matrix.Rotation(math.pi, 4, 'Z') @ \
            Matrix.Scale(scale, 4) @ Matrix.Translation(-sp.point((0, 0, 0)))
        self.turn = turn
        self.arm.matrix_world = turn @ self.arm.matrix_world
        bpy.context.view_layer.update()


def blade_seg(world, sock, part):
    w = world @ sock
    return w @ part["base"], w @ part["tip"]


def seg_closest(p1, q1, p2, q2):
    best = None
    for i in range(41):
        a = p1.lerp(q1, i / 40.0)
        d = q2 - p2
        u = tr.clamp((a - p2).dot(d) / max(d.dot(d), 1e-9), 0.0, 1.0)
        b = p2 + d * u
        if best is None or (a - b).length < best[0]:
            best = ((a - b).length, a, b)
    return best


def run_clash(stage, spec, args):
    results = []
    out_dir = args.preview_dir or os.path.join(REPO, "Docs", "AssetStudio", "onizleme", "hamleler", "carpisma")
    os.makedirs(out_dir, exist_ok=True)
    cid = spec.get("enemyCharacter")
    char = anim_character.load(stage, cid) if cid else None
    model = char.fbx if char else os.path.join(REPO, spec.get("enemyModel", "Assets/_Project/Art/Models/Enemies/Duelist.fbx"))
    second = Second(stage, model, float(spec["distance"]), char.scale if char else 1.0, bool(char))
    for pair in spec["pairs"]:
        stage.clear()
        second.arm.animation_data_clear()
        a = Solved(stage, pair["hero"], spec.get("heroWeapon"))
        objs = list(stage.objs)
        b = Solved(stage, pair["enemy"], spec.get("enemyWeapon"))
        stage.objs += objs
        n = min(a.n, b.n)
        tr.bake_action(stage.rig, a.frames, pair["hero"])
        stage.mirror_action()
        # V2 modelin kumas kemikleri klipte yoktur: ust kemiklerine gore dinlenmede kalir
        rest_local = {name: Matrix.Identity(4) for name in second.rest_rig.order}
        tr.bake_action(second.rest_rig, [dict(rest_local, **fr) for fr in b.frames], pair["enemy"])
        tr.attach_weapon(stage.rig, a.parts["main"], "R", stage.sockets["R"])
        sock2 = tr.calibrate_sockets(stage.rig)["R"]
        if not b.parts["main"].get("embedded"):
            tr.attach_weapon(second.rest_rig, b.parts["main"], "R", sock2)
        for sv in (a, b):
            if "off" in sv.parts and sv.parts["off"]["obj"]:
                sv.parts["off"]["obj"].hide_render = True
        scene = stage.scene
        lock0, lock1 = (int(round(x * n)) for x in pair["lock"])
        dist, pts = [], []
        for f in range(n + 1):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            wa = stage.arm.matrix_world @ stage.arm.pose.bones[bn("RightHand")].matrix
            wb = second.arm.matrix_world @ second.arm.pose.bones[bn("RightHand")].matrix
            sa = blade_seg(wa, stage.sockets["R"], a.parts["main"])
            sb = blade_seg(wb, sock2, b.parts["main"])
            d, p, q = seg_closest(*sa, *sb)
            dist.append(d)
            pts.append((p + q) * 0.5)
        window = dist[lock0:lock1 + 1]
        path = [stage.rig.space.to_char(p) for p in pts[lock0:lock1 + 1]]
        res = {"pair": [pair["hero"], pair["enemy"]], "lockFrames": [lock0, lock1], "gapMax": round(max(window), 4), "gapMean": round(sum(window) / len(window), 4),
               "gapBefore": round(dist[max(lock0 - 6, 0)], 3), "gapAtEnd": round(dist[n], 3),
               "contactPush": [round(min(p.y for p in path), 3), round(max(p.y for p in path), 3)],
               "ok": max(window) <= v2.LIMITS["clashGap"]}
        tag = pair.get("tag", pair["hero"])
        cy = float(spec["distance"]) * 0.5
        res["preview"] = av.render_motion(scene, stage.rig.space, tag, out_dir, os.path.join(v2.STUDIO_WORK, "work", "animation", "tiles"),
                                          list(range(n + 1)), lambda f: "active" if lock0 <= f <= lock1 else "", None,
                                          lambda f: [(1.0 - min(1.0, dist[f] / 0.3), (0.3, 1.0, 0.6))],
                                          views=("yan", "oyun"), tile=(args.tile, args.tile), fps=a.fps, video=not args.no_video,
                                          max_tiles=args.tiles, center=(0.0, cy, 1.0), extent=3.6)
        results.append(res)
    man = {"schema": "tb.clash.manifest/1", "spec": spec, "enemyRestCheck": {k: second.check[k] for k in ("restPosMax", "restRotMaxDeg", "hierarchyMatch", "missing")},
           "enemyScale": char.scale if char else 1.0, "results": results, "ok": all(r["ok"] for r in results)}
    tb.save_json(os.path.join(out_dir, spec["id"] + ".clash.json"), man)
    return {"ok": man["ok"], "results": results, "enemyRestCheck": man["enemyRestCheck"], "previewDir": out_dir}


def run(args):
    stage = v2.Stage(args.weapons_dir, args.model)
    if args.sequence:
        import glob
        specs = [tb.load_json(p) for p in sorted(glob.glob(args.sequence))]
        # kahraman once: dusman dizisi onizleme modelini degistirir
        specs.sort(key=lambda s: "character" in s)
        out = [(run_gaits if "gaits" in s else run_sequence)(stage, s, args) for s in specs]
        return out[0] if len(out) == 1 else {"ok": all(o["ok"] for o in out), "sequences": out}
    return run_clash(stage, tb.load_json(args.clash), args)
