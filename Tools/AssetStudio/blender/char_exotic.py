"""TempoBlade Character Factory - standart disi anatomi (DENEYSEL, yalniz onizleme).

Tarifteki "rigOps" listesi bedeni ve iskeleti birlikte degistirir; sonra butun parca turleri
yeni bedenin ustunde aynen calisir:
  {"op": "stretch",   "bone": "Arm", "length": 1.3, "radial": 2.0}      iki yana uygulanir ('=Spine2' tek kemik)
  {"op": "duplicate", "root": "Shoulder", "suffix": "_B", "offset": [0, 0.04, -0.2], "scale": 0.8}

Cikan iskelet ortak 52 kemikli iskelet DEGILDIR: Humanoid klipler dogrudan oynamaz, kendi klibini
(ya da ek kollar icin ek katmani) ister. Bu yuzden tarife "experimental": true yazilir ve uretim hattina girmez.
"""
import bpy
import numpy as np
from mathutils import Vector

import char_core as cc

P = cc.PREFIX


def _sync(body):
    body.dom = np.argmax(body.W, 1)
    body.dom_name = [body.bones[i][len(P):] for i in body.dom]


def _stretch(body, order, parent, specs):
    """specs: kisa kemik adi -> (uzunluk, yaricap) carpani."""
    M = {}
    new_head, new_tail = {}, {}
    for n in order:
        h, t = body.head[n], body.tail[n]
        p = parent[n]
        nh = (M[p][0] @ (h - M[p][1]) + M[p][2]) if p else h
        d = t - h
        L = np.linalg.norm(d)
        d = d / max(L, 1e-9)
        f, g = specs.get(n, (1.0, 1.0))
        dd = np.outer(d, d)
        A = g * (np.eye(3) - dd) + f * dd
        M[n] = (A, h, nh)
        new_head[n] = nh
        new_tail[n] = A @ (t - h) + nh
    V = np.zeros_like(body.V)
    for n in order:
        w = body.W[:, body.bw(n)]
        if not (w > 0).any():
            continue
        A, h, nh = M[n]
        V += w[:, None] * ((body.V - h) @ A.T + nh)
    body.V = V
    # cocugun basi, ebeveynin yaricap olceginden etkilenmesin diye ayni eslemeden gelir (yukarida)
    body.head.update(new_head)
    body.tail.update(new_tail)


def _duplicate(body, parent, order, root, suffix, offset, scale):
    sub = [root]
    for n in order:
        if parent[n] in sub and n not in sub:
            sub.append(n)
    side = 1.0 if root.startswith("Left") else -1.0
    off = np.array(offset, float) * [side, 1, 1]
    piv = body.head[root]
    cols = {}
    for n in sub:
        nn = n + suffix
        cols[body.bw(n)] = body.next_bone
        body.bones.append(P + nn)
        body.bidx[P + nn] = body.next_bone
        body.next_bone += 1
        body.head[nn] = piv + (body.head[n] - piv) * scale + off
        body.tail[nn] = piv + (body.tail[n] - piv) * scale + off
        parent[nn] = (parent[n] + suffix) if parent[n] in sub else parent[n]
        order.append(nn)
    sub_cols = list(cols)
    inside = body.W[:, sub_cols].sum(1) > 0.5
    faces = [fi for fi, f in enumerate(body.faces) if all(inside[i] for i in f)]
    used = sorted({i for fi in faces for i in body.faces[fi]})
    mp = {o: len(body.V) + k for k, o in enumerate(used)}
    W = body.W[used].copy()
    for a, b in cols.items():
        W[:, b] = W[:, a]
        W[:, a] = 0
    body.V = np.vstack([body.V, piv + (body.V[used] - piv) * scale + off])
    body.W = np.vstack([body.W, W])
    for fi in faces:
        body.faces.append(tuple(mp[i] for i in body.faces[fi]))
        body.face_uv.append(body.face_uv[fi])


def apply(body, ops):
    rig = body.rig
    order, parent = [], {}

    def walk(b):
        n = b.name[len(P):]
        order.append(n)
        parent[n] = b.parent.name[len(P):] if b.parent else None
        for c in b.children:
            walk(c)
    for b in rig.data.bones:
        if b.parent is None:
            walk(b)
    for op in ops:
        if op["op"] == "stretch":
            names = [op["bone"][1:]] if op["bone"].startswith("=") else ["Left" + op["bone"], "Right" + op["bone"]]
            _stretch(body, order, parent, {n: (op.get("length", 1.0), op.get("radial", 1.0)) for n in names})
        elif op["op"] == "duplicate":
            for S in ("Left", "Right"):
                _duplicate(body, parent, order, S + op["root"], op["suffix"], op.get("offset", [0, 0, -0.2]), op.get("scale", 1.0))
            body.arm_sets = getattr(body, "arm_sets", [("arm", "")]) + [("arm" + op["suffix"].strip("_"), op["suffix"])]
        else:
            raise ValueError("bilinmeyen rigOp: " + op["op"])
        _sync(body)
    for o in bpy.data.objects:
        o.select_set(o == rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = rig.data.edit_bones
    for b in eb:
        b.use_connect = False
    for n in order:
        e = eb.get(P + n)
        if e is None:
            e = eb.new(P + n)
            e.parent = eb[P + parent[n]]
        e.head, e.tail = Vector(body.head[n]), Vector(body.tail[n])
    bpy.ops.object.mode_set(mode='OBJECT')
