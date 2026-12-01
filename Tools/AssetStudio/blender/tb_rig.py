"""TempoBlade Asset Studio - kahraman iskeleti yardimcilari.

Bu dosya Blender'in icinde (bpy) calisir. anim_factory.py bunu kullanir.
Icerik: karakter uzayi, el soketi kalibrasyonu (SOZLESMELER bolum 3), silah
cercevesi (adlandirilmis noktalardan), yumruk pozu, kendi FK/IK cozucusu
(Blender kisiti kullanmaz), kare basina bake, FBX yazimi ve dogrulama.

Tum hesap DUNYA uzayinda yapilir; kemik "basis" matrisleri sondan turetilir.
hero_esik.blend ASLA kaydedilmez; burada hicbir kaydetme cagrisi yoktur.
"""
import math
import os

import bpy
from mathutils import Matrix, Quaternion, Vector

ARM_NAME = "Human.rig"
SWORD_NAME = "Hero_Sword"   # eski kilic: soket tanimina GIRMEZ, onizlemede yalniz gizlenir
PREFIX = "mixamorig:"

# --- Anatomik cekic tutusu (SOZLESMELER bolum 3) ---------------------------------
# Bu uc sayi sozlesmede ve Unity tarafinda (HeroWeaponSocket.cs: GripAlongPalm,
# GripPalmOffset, GripDiagonalDegrees) BIREBIR aynidir. Birini degistiren ucunu de degistirir.
GRIP_ALONG_PALM = 0.72       # koken: Hand + GRIP_ALONG_PALM * |v1| * e1  (bilekten parmak koklerine oran)
GRIP_PALM_OFFSET = 0.024     # koken: ... + GRIP_PALM_OFFSET (m) * n      (avuc icine dogru)
GRIP_DIAGONAL_DEG = 25.0     # z = cos(a) e2 + sin(a) e1                  (kabza avucu capraz gecer)

# Yumruk pozu (yalniz Blender tarafi; Unity'ye klipteki parmak anahtarlariyla gider)
GRIP_HANDLE_RADIUS = 0.015   # anma kabza yaricapi (m); silah tarifinden gelirse o kullanilir
FINGER_HALF_THICKNESS = 0.008
THUMB_HALF_THICKNESS = 0.009

FINGERS = ("Index", "Middle", "Ring", "Pinky")
SPINE = ("Spine", "Spine1", "Spine2")


def bn(name):
    return PREFIX + name


def side_name(side):
    return "Right" if side == "R" else "Left"


# --- kucuk matematik -----------------------------------------------------------

def clamp(v, lo, hi):
    return lo if v < lo else hi if v > hi else v


def smoothstep(a, b, x):
    if a == b:
        return 0.0 if x < a else 1.0
    t = clamp((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def soft_clamp(v, limit):
    """tanh ile yumusak sinir: kucuk degerlerde dogrusal, limitte doyar."""
    if limit <= 1e-9:
        return 0.0
    return limit * math.tanh(v / limit)


def perp(v, n):
    """v'nin n'ye dik bileseni."""
    return v - n * v.dot(n)


def any_perp(n):
    a = Vector((1, 0, 0)) if abs(n.x) < 0.8 else Vector((0, 1, 0))
    return perp(a, n).normalized()


def frame_matrix(x, y, z, origin):
    m = Matrix((
        (x.x, y.x, z.x, origin.x),
        (x.y, y.y, z.y, origin.y),
        (x.z, y.z, z.z, origin.z),
        (0.0, 0.0, 0.0, 1.0),
    ))
    return m


def frame_from_zx(z, x_hint, origin):
    """z ekseni kesin, x ipucu z'ye diklestirilir, y = cross(z, x)."""
    z = z.normalized()
    x = perp(x_hint, z)
    if x.length < 1e-6:
        x = any_perp(z)
    x.normalize()
    y = z.cross(x)
    return frame_matrix(x, y, z, origin)


def rot3(m):
    r = m.to_3x3()
    r.normalize()
    return r


def rot_axis(axis, angle):
    return Matrix.Rotation(angle, 3, axis)


def basis_yk(y, k):
    """Kemik yonu (y) ve mentese normali (k) -> 3x3 taban [y, k, y x k]."""
    y = y.normalized()
    k = perp(k, y)
    if k.length < 1e-6:
        k = any_perp(y)
    k.normalize()
    w = y.cross(k)
    return Matrix(((y.x, k.x, w.x), (y.y, k.y, w.y), (y.z, k.z, w.z)))


def angle_between(a, b):
    return math.acos(clamp(a.normalized().dot(b.normalized()), -1.0, 1.0))


def signed_angle(a, b, axis):
    """a'dan b'ye, axis etrafinda isaretli aci (ikisi de axis'e dik varsayilir)."""
    return math.atan2(a.cross(b).dot(axis), a.dot(b))


def twist_angle(rot, axis):
    """3x3 donusun 'axis' etrafindaki burulma bileseni (swing-twist ayristirmasi)."""
    q = rot.to_quaternion()
    proj = Vector((q.x, q.y, q.z)).dot(axis)
    return 2.0 * math.atan2(proj, q.w)


def unwrap(angle, previous):
    """angle'i previous'a en yakin 2*pi esdegerine tasir."""
    while angle - previous > math.pi:
        angle -= 2.0 * math.pi
    while angle - previous < -math.pi:
        angle += 2.0 * math.pi
    return angle


# --- karakter uzayi ---------------------------------------------------------------

class CharSpace:
    """Tarif uzayi: koken kalcanin yerdeki izdusumu, eksenler (sag, ileri, yukari).

    Blender'da kahraman -Y'ye bakar, sagi -X, yukarisi +Z. Donusum Z etrafinda
    180 derecedir (el yonu korunur).
    """

    def __init__(self, origin):
        self.origin = Vector(origin)
        self.C = Matrix(((-1, 0, 0), (0, -1, 0), (0, 0, 1)))

    def point(self, c):
        return self.origin + self.C @ Vector(c)

    def vec(self, c):
        return self.C @ Vector(c)

    def to_char(self, w):
        return self.C @ (Vector(w) - self.origin)

    def vec_to_char(self, w):
        return self.C @ Vector(w)

    def direction(self, az_deg, el_deg):
        """az: 0 = ileri, + = karakterin sagi. el: 0 = yatay, + = yukari."""
        az, el = math.radians(az_deg), math.radians(el_deg)
        return self.vec((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el))).normalized()

    def az_el(self, world_dir):
        c = self.vec_to_char(world_dir).normalized()
        return math.degrees(math.atan2(c.x, c.y)), math.degrees(math.asin(clamp(c.z, -1.0, 1.0)))

    def yaw(self, toward_right_rad):
        """Dikey eksende, karakterin sagina dogru pozitif donus (3x3, dunya)."""
        return Matrix.Rotation(-toward_right_rad, 3, 'Z')

    def tilt(self, right_rad, forward_rad):
        """Yukari ekseni (sag, ileri) yonune yatiran donus (3x3, dunya)."""
        w = self.vec((right_rad, forward_rad, 0.0))
        ang = w.length
        if ang < 1e-7:
            return Matrix.Identity(3)
        axis = Vector((0, 0, 1)).cross(w).normalized()
        return Matrix.Rotation(ang, 3, axis)


# --- iskelet --------------------------------------------------------------------------

class Rig:
    """Dinlenme pozu verisi. Bone 'rest' matrisleri DUNYA uzayindadir."""

    def __init__(self, arm):
        self.arm = arm
        self.aw = arm.matrix_world.copy()
        bones = arm.data.bones
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in bones}
        self.order = []
        pending = [b for b in bones if b.parent is None]
        while pending:
            b = pending.pop(0)
            self.order.append(b.name)
            pending = list(b.children) + pending
        self.rest = {b.name: self.aw @ b.matrix_local for b in bones}
        self.length = {b.name: b.length for b in bones}
        self.rel = {}
        for name in self.order:
            p = self.parent[name]
            self.rel[name] = (self.rest[p].inverted() @ self.rest[name]) if p else self.rest[name].copy()
        self.rest_rot = {n: rot3(m) for n, m in self.rest.items()}
        hips = self.head("Hips")
        self.space = CharSpace((hips.x, hips.y, 0.0))

    def has(self, short):
        return bn(short) in self.rest

    def head(self, short):
        return self.rest[bn(short)].translation.copy()

    def tail(self, short):
        m = self.rest[bn(short)]
        return m.translation + rot3(m) @ Vector((0, self.length[bn(short)], 0))

    def dir(self, short):
        return (rot3(self.rest[bn(short)]) @ Vector((0, 1, 0))).normalized()

    def chain_rest(self, upper, lower, end):
        """Iki kemikli zincirin dinlenme verisi: uzunluklar, yonler, mentese normali."""
        s, e, p = self.head(upper), self.head(lower), self.head(end)
        n = (p - s).normalized()
        u = perp(e - s, n)
        u = u.normalized() if u.length > 1e-6 else any_perp(n)
        k = n.cross(u).normalized()
        return {
            "l1": (e - s).length, "l2": (p - e).length,
            "y1": (e - s).normalized(), "y2": (p - e).normalized(), "k": k,
        }


class Pose:
    """Tek karenin pozu. world[b] = world[ebeveyn] @ rel[b] @ basis[b]."""

    def __init__(self, rig):
        self.rig = rig
        self.basis = {}
        self.world = {}

    def parent_frame(self, name):
        p = self.rig.parent[name]
        if p is None:
            return self.rig.rest[name].copy()
        return self.world[p] @ self.rig.rel[name]

    def set_basis(self, name, basis):
        self.basis[name] = basis
        self.world[name] = self.parent_frame(name) @ basis

    def keep_rest(self, short):
        self.set_basis(bn(short), Matrix.Identity(4))

    def set_rot(self, short, rot):
        """Dunya donusu ver; konum FK'den gelir (kemik uzamaz)."""
        name = bn(short)
        pf = self.parent_frame(name)
        m = rot.to_4x4()
        m.translation = pf.translation
        self.set_basis(name, pf.inverted() @ m)

    def set_delta(self, short, delta):
        """Dinlenme yonelimine dunya uzayinda 'delta' donusu uygula."""
        self.set_rot(short, delta @ self.rig.rest_rot[bn(short)])

    def set_world(self, short, matrix):
        name = bn(short)
        self.set_basis(name, self.parent_frame(name).inverted() @ matrix)

    def head(self, short):
        return self.world[bn(short)].translation.copy()

    def joint(self, short):
        """Kemik henuz cozulmeden bas noktasi (ebeveyn pozundan)."""
        return self.parent_frame(bn(short)).translation.copy()

    def rot(self, short):
        return rot3(self.world[bn(short)])

    def fill(self, static=None):
        """Cozulmemis kemikleri sabit basis ile (yoksa dinlenme) doldur."""
        static = static or {}
        for name in self.rig.order:
            if name not in self.basis:
                self.set_basis(name, static.get(name, Matrix.Identity(4)))


# --- iki kemikli IK -----------------------------------------------------------------------

def two_bone_ik(s, p, l1, l2, pole, soft_from=0.965):
    """Analitik iki kemikli IK.

    Donus: (dirsek/diz konumu, ulasilan uc konumu, mentese normali, ulasilamayan mesafe).
    Tam uzamaya yakin hedefte yumusak sinir uygulanir (dirsek 'patlamasin').
    """
    v = p - s
    d = v.length
    total = l1 + l2
    if d < 1e-8:
        v, d = Vector((0, 0, -1)), 1e-8
    n = v / d
    knee = soft_from * total
    if d > knee:
        span = total * 0.999 - knee
        dc = knee + span * (1.0 - math.exp(-(d - knee) / max(span, 1e-6)))
    else:
        dc = d
    dc = max(dc, abs(l1 - l2) + 1e-4)
    a = (l1 * l1 - l2 * l2 + dc * dc) / (2.0 * dc)
    h = math.sqrt(max(l1 * l1 - a * a, 0.0))
    u = perp(pole, n)
    u = u.normalized() if u.length > 1e-6 else any_perp(n)
    mid = s + n * a + u * h
    return mid, s + n * dc, n.cross(u).normalized(), d - dc


def apply_chain(pose, rig, upper, lower, s, mid, end, k, chain):
    """Ust ve alt kemigi cozulmus noktalara yonelt (uc kemik ayrica verilir)."""
    r1 = basis_yk(mid - s, k) @ basis_yk(chain["y1"], chain["k"]).transposed()
    pose.set_rot(upper, r1 @ rig.rest_rot[bn(upper)])
    r2 = basis_yk(end - mid, k) @ basis_yk(chain["y2"], chain["k"]).transposed()
    pose.set_rot(lower, r2 @ rig.rest_rot[bn(lower)])
    return r2


# --- soket kalibrasyonu (SOZLESMELER bolum 3) --------------------------------------------------

def palm_frame(rig, side="R"):
    """Elin fiziksel cercevesi (dinlenme, dunya): (hand, v1, n, e1, e2).

    v1 = Middle1 - Hand (parmak yonu), v2 = Index1 - Pinky1 (eklem hatti),
    n = avuc normali (v1 ve v2'ye dik; dot(n, Hips - Hand) > 0),
    e1 = v1'in avuc duzlemindeki birim yonu, e2 = cross(n, e1) (dot(e2, v2) > 0: isaret parmagi tarafi).
    Butun isaretler ic carpim kosuluyla sabitlenir; koordinat sisteminin elinden bagimsizdir.
    """
    sn = side_name(side)
    hand = rig.head(sn + "Hand")
    v1 = rig.head(sn + "HandMiddle1") - hand
    v2 = rig.head(sn + "HandIndex1") - rig.head(sn + "HandPinky1")
    n = v1.cross(v2)
    if n.length < 1e-9:
        raise RuntimeError("El cercevesi kurulamadi: parmak kokleri ayni dogru uzerinde (%s)" % sn)
    n.normalize()
    if n.dot(rig.head("Hips") - hand) < 0.0:
        n = -n
    e1 = perp(v1, n).normalized()
    e2 = n.cross(e1).normalized()
    if e2.dot(v2) < 0.0:
        e2 = -e2
    return hand, v1, n, e1, e2


def calibrate_sockets(rig, sword=None):
    """Sag ve sol el soketini ANATOMIK cekic tutusu tanimiyla hesaplar (yalniz iskelet noktalari).

    sword parametresi geriye uyumluluk icindir ve KULLANILMAZ (Hero_Sword tanima girmez).
    Donus: {"R": el kemigine gore 4x4, "L": ..., "worldR": dinlenme dunya cercevesi, "worldL": ...,
            "palm": sag elin (n, e1, e2) yonleri el kemigi yerelinde}
    """
    hand, v1, n, e1, e2 = palm_frame(rig, "R")
    a = math.radians(GRIP_DIAGONAL_DEG)
    z = (e2 * math.cos(a) + e1 * math.sin(a)).normalized()     # bicak: isaret parmagi tarafindan cikar
    x = perp(e1, z).normalized()                               # keskin kenar: yumrugun vurus yonu
    y = z.cross(x)
    origin = hand + e1 * (GRIP_ALONG_PALM * v1.length) + n * GRIP_PALM_OFFSET
    world_r = frame_matrix(x, y, z, origin)

    def mirror(v):                                             # karakterin orta duzlemi: x = 0
        return Vector((-v.x, v.y, v.z))

    zl, xl = mirror(z), mirror(x)
    world_l = frame_matrix(xl, zl.cross(xl), zl, mirror(origin))
    hr = rig.rest_rot[bn("RightHand")].transposed()
    return {
        "R": rig.rest[bn("RightHand")].inverted() @ world_r,
        "L": rig.rest[bn("LeftHand")].inverted() @ world_l,
        "worldR": world_r, "worldL": world_l,
        "palmWorld": {"R": (n.copy(), e1.copy(), e2.copy()),
                      "L": (mirror(n), mirror(e1), mirror(e2))},
        "palmLocalR": {"n": hr @ n, "e1": hr @ e1, "e2": hr @ e2},
        "constants": {"alongPalm": GRIP_ALONG_PALM, "palmOffset": GRIP_PALM_OFFSET, "diagonalDeg": GRIP_DIAGONAL_DEG},
        "handToMiddle1": v1.length,
    }


# --- silah -------------------------------------------------------------------------------------

def weapon_blend_path(weapons_dir, weapon_id):
    return os.path.join(weapons_dir, weapon_id, weapon_id + ".blend")


def append_weapon(blend_path, weapon_id):
    """Silah .blend'inden nesneleri ekler. Donus: rol -> {obj, points, frame, base, tip, ...}.

    Cerceve eksen adindan degil noktalardan kurulur:
    z = BladeTip - Grip, x = (EdgeRef - BladeBase) z'ye dik, y = cross(z, x), koken = Grip.
    """
    with bpy.data.libraries.load(blend_path, link=False) as (src, dst):
        dst.objects = list(src.objects)
    objs = [o for o in dst.objects if o is not None]
    coll = bpy.context.scene.collection
    for o in objs:
        if o.name not in coll.objects:
            coll.objects.link(o)
    bpy.context.view_layer.update()
    parts = {}
    for o in objs:
        if o.type != 'MESH' or not o.name.startswith(weapon_id + "_"):
            continue
        role = o.name[len(weapon_id) + 1:].split(".")[0]
        inv = o.matrix_world.inverted()
        pts = {}
        for e in objs:
            if e.type == 'EMPTY' and e.parent == o:
                pts[e.name.split(".")[0]] = inv @ e.matrix_world.translation
        missing = [k for k in ("Grip", "BladeBase", "BladeTip", "EdgeRef") if k not in pts]
        if missing:
            raise RuntimeError("Silah parcasinda eksik nokta: %s %s" % (o.name, missing))
        frame = frame_from_zx(pts["BladeTip"] - pts["Grip"], pts["EdgeRef"] - pts["BladeBase"], pts["Grip"])
        finv = frame.inverted()
        part = {
            "obj": o, "points": pts, "frame": frame, "frame_inv": finv,
            "empties": [e for e in objs if e.type == 'EMPTY' and e.parent == o],
            # silah cercevesinde (z bicak, x kenar) noktalar:
            "base": finv @ pts["BladeBase"], "tip": finv @ pts["BladeTip"],
            "gripOff": (finv @ pts["GripOff"]) if "GripOff" in pts else None,
        }
        part["length"] = part["tip"].length
        # kabza olculeri (silah cercevesinde): avuc hizasindaki yaricap ve topuzun ucu
        local = [finv @ v.co for v in o.data.vertices]
        near = sorted(math.hypot(c.x, c.y) for c in local if abs(c.z) < 0.03)
        part["gripRadius"] = clamp(near[len(near) // 2], 0.009, 0.024) if near else GRIP_HANDLE_RADIUS
        # balcak: kabza cevresindeki genis koseler, 12 yonde en distaki nokta (silah cercevesi; tek tarafli olabilir)
        sectors = {}
        for c in local:
            rad = math.hypot(c.x, c.y)
            if -0.02 < c.z < 0.28 and rad > 0.035:
                key = int(math.floor((math.atan2(c.y, c.x) + math.pi) / (2 * math.pi) * 12)) % 12
                if key not in sectors or rad > math.hypot(sectors[key].x, sectors[key].y):
                    sectors[key] = c.copy()
        part["guardPts"] = list(sectors.values())
        part["guardReach"] = max((math.hypot(c.x, c.y) for c in part["guardPts"]), default=0.0)
        part["pommelZ"] = min((c.z for c in local), default=-0.08)
        parts[role] = part
    if not parts:
        raise RuntimeError("Silah bulunamadi: %s icinde %s_*" % (blend_path, weapon_id))
    return parts


def attach_weapon(rig, part, side, socket_local):
    """Silahi el kemigine sokette, oyundaki gibi (birim donusum) baglar."""
    obj = part["obj"]
    bone = bn(side_name(side) + "Hand")
    obj.parent = rig.arm
    obj.parent_type = 'BONE'
    obj.parent_bone = bone
    obj.matrix_basis = Matrix.Identity(4)
    # Kemik ebeveynliginde koken kemigin UCUDUR; soket kemik basina gore tanimli.
    obj.matrix_parent_inverse = Matrix.Translation((0, -rig.length[bone], 0)) @ socket_local @ part["frame_inv"]


# --- parmaklar ----------------------------------------------------------------------------------

# Eklem basina en buyuk kivrilma (derece, dinlenme pozuna gore): kok, orta, uc
FINGER_LIMITS = (95.0, 110.0, 80.0)
THUMB_LIMITS = (58.0, 60.0, 80.0)      # ilk deger basparmak kokunun en buyuk savrulmasi
THUMB_FLATTEN = (35.0, 20.0)           # 2. ve 3. bogumun kabza eksenine dik duzleme en buyuk yatisi
THUMB_AXIAL_KEEP = 0.2                 # kokun kabza ekseni boyunca yoneliminden ne kadari korunur


def seg_line_distance(a, b, o, z, s0=0.0, s1=1.0):
    """[a, b] dogru parcasinin [s0, s1] bolumu ile (o, z) sonsuz dogrusu arasi en kisa uzaklik."""
    w0 = perp(a - o, z)
    dw = perp(b - a, z)
    den = dw.dot(dw)
    s = clamp(-w0.dot(dw) / den, s0, s1) if den > 1e-12 else s0
    return (w0 + dw * s).length


def _wrap_angle(pivot, tail, axis, origin, zdir, contact, limit, lo=-12.0, step=0.5):
    """Parcayi 'axis' etrafinda, uc yarisi kabza silindirine (yaricap contact) degene kadar kivirir."""
    a = lo
    while a <= limit:
        t = pivot + rot_axis(axis, math.radians(a)) @ (tail - pivot)
        if seg_line_distance(pivot, t, origin, zdir, 0.5, 1.0) <= contact:
            return a
        a += step
    return limit


def fist_pose(rig, side, socket_world, amount=1.0, radius=None, report=None):
    """Kabzayi SARAN yumruk. Donus: kemik adi -> basis (4x4). Her klipte sabittir.

    Kabza avucu capraz gecer (soket z ekseni). Dort parmak kabza ekseni etrafinda, her
    bogum kabza silindirine degene kadar kivrilir; basparmak karsi yonden dolanip
    parmaklarin ustune kapanir. Eksenler kemik 'roll' degerinden degil fiziksel
    yonlerden bulunur. socket_world: elin dinlenme pozundaki soket cercevesi (dunya).
    amount < 1 bos el icindir (gevsek yumruk).
    """
    sn = side_name(side)
    radius = GRIP_HANDLE_RADIUS if radius is None else float(radius)
    origin = socket_world.translation.copy()
    zdir = (rot3(socket_world) @ Vector((0, 0, 1))).normalized()
    _, _, palm, e1, _ = palm_frame(rig, side)
    out = {}
    info = {}

    def basis_for(short, d_parent, d_self):
        r = rig.rest_rot[bn(short)]
        return (r.transposed() @ d_parent.transposed() @ d_self @ r).to_4x4()

    ident = Matrix.Identity(3)
    finger_axis = None
    contact = radius + FINGER_HALF_THICKNESS
    for finger in FINGERS:
        names = ["%sHand%s%d" % (sn, finger, i) for i in (1, 2, 3)]
        pts = [rig.head(names[0]), rig.head(names[1]), rig.head(names[2]), rig.tail(names[2])]
        d = (pts[1] - pts[0]).normalized()
        axis = perp(zdir, d).normalized()
        # +aci parmak ucunu avuc icine (palm yonune) goturmeli
        if (rot_axis(axis, math.radians(10)) @ d - d).dot(palm) < 0:
            axis = -axis
        if finger_axis is None:
            finger_axis = axis
        total = 0.0
        d_parent = ident
        angles = []
        for i in range(3):
            a = _wrap_angle(pts[i], pts[i + 1], axis, origin, zdir, contact, FINGER_LIMITS[i]) * amount
            r = rot_axis(axis, math.radians(a))
            for j in range(i + 1, 4):
                pts[j] = pts[i] + r @ (pts[j] - pts[i])
            total += a
            d_self = rot_axis(axis, math.radians(total))
            out[bn(names[i])] = basis_for(names[i], d_parent, d_self)
            d_parent = d_self
            angles.append(round(a, 1))
        info[finger] = angles
    # basparmak: karsi yonden dolanir, parmaklarin ustune kapanir
    names = ["%sHandThumb%d" % (sn, i) for i in (1, 2, 3)]
    pts = [rig.head(names[0]), rig.head(names[1]), rig.head(names[2]), rig.tail(names[2])]
    sense = -1.0 if finger_axis.dot(zdir) > 0 else 1.0
    w = zdir * sense
    t_contact = radius + 2.0 * FINGER_HALF_THICKNESS + THUMB_HALF_THICKNESS
    r0 = perp(pts[0] - origin, zdir)
    dist = r0.length
    rhat = r0.normalized() if dist > 1e-6 else -palm
    if dist > t_contact * 1.02:
        want = rot_axis(w, -math.asin(clamp(t_contact / dist, -1.0, 1.0))) @ (-rhat)
    else:
        want = (w.cross(rhat) + rhat * 0.35).normalized()
    cur = (pts[1] - pts[0]).normalized()
    # basparmak kabza BOYUNCA uzanmaz, cevresinde doner: eksen bileseni kucuk tutulur
    want = (want + zdir * THUMB_AXIAL_KEEP * cur.dot(zdir)).normalized()
    ang = angle_between(cur, want)
    ax = cur.cross(want)
    swing = ident
    if ax.length > 1e-6 and ang > 1e-5:
        ang = min(ang, math.radians(THUMB_LIMITS[0])) * amount
        swing = rot_axis(ax.normalized(), ang)
    for j in range(1, 4):
        pts[j] = pts[0] + swing @ (pts[j] - pts[0])
    out[bn(names[0])] = basis_for(names[0], ident, swing)
    d_parent = swing
    angles = [round(math.degrees(ang), 1)]
    for i in (1, 2):
        # once kalan eksen bilesenini al (yana yatir), sonra kabzanin cevresinde kivir
        d = (pts[i + 1] - pts[i]).normalized()
        flat = perp(d, zdir)
        r_flat = ident
        if flat.length > 1e-6:
            fa = min(angle_between(d, flat), math.radians(THUMB_FLATTEN[i - 1])) * amount
            fx = d.cross(flat)
            if fx.length > 1e-6 and fa > 1e-5:
                r_flat = rot_axis(fx.normalized(), fa)
        tail = pts[i] + r_flat @ (pts[i + 1] - pts[i])
        a = _wrap_angle(pts[i], tail, w, origin, zdir, t_contact, THUMB_LIMITS[i], lo=0.0) * amount
        r = rot_axis(w, math.radians(a)) @ r_flat
        for j in range(i + 1, 4):
            pts[j] = pts[i] + r @ (pts[j] - pts[i])
        d_self = r @ d_parent
        out[bn(names[i])] = basis_for(names[i], d_parent, d_self)
        d_parent = d_self
        angles.append(round(a, 1))
    info["Thumb"] = angles
    if report is not None:
        report[side] = info
    return out


# --- bake -------------------------------------------------------------------------------------------

def _channelbag(action, slot):
    layer = action.layers[0] if len(action.layers) else action.layers.new("Katman")
    strip = layer.strips[0] if len(layer.strips) else layer.strips.new(type='KEYFRAME')
    try:
        return strip.channelbag(slot, ensure=True)
    except TypeError:
        bag = strip.channelbag(slot)
        return bag if bag is not None else strip.channelbags.new(slot)


def bake_action(rig, frames, name, rest_frame=-1):
    """Kare basina FK anahtar yazar (butun kemikler: donus; kok: konum).

    frames: [ {kemik adi: basis 4x4}, ... ] kare 0..N.
    rest_frame'e dinlenme pozu anahtari da yazilir: FBX yazilirken sahne o karede
    durur, boylece dosyadaki varsayilan poz Hero.fbx'in dinlenme pozuyla ayni olur.
    Animasyon araligi 0..N oldugu icin bu anahtar klibe girmez.
    """
    arm = rig.arm
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    action = bpy.data.actions.new(name)
    ad = arm.animation_data_create()
    ad.action = action
    layered = hasattr(action, "slots")
    if layered:
        slot = ad.action_slot or action.slots.new(id_type='OBJECT', name=arm.name)
        ad.action_slot = slot
        curves = _channelbag(action, slot).fcurves
    else:
        curves = action.fcurves
    times = [rest_frame] + list(range(len(frames)))
    roots = [n for n in rig.order if rig.parent[n] is None]
    for bone in rig.order:
        quats = []
        prev = None
        for fr in frames:
            q = fr[bone].to_quaternion()
            if prev is not None and q.dot(prev) < 0.0:
                q.negate()
            prev = q
            quats.append(q)
        path = 'pose.bones["%s"].rotation_quaternion' % bone
        ident = (1.0, 0.0, 0.0, 0.0)
        for i in range(4):
            _write_curve(curves, path, i, times, [ident[i]] + [q[i] for q in quats])
        if bone in roots:
            path = 'pose.bones["%s"].location' % bone
            for i in range(3):
                _write_curve(curves, path, i, times, [0.0] + [fr[bone].translation[i] for fr in frames])
    return action


def _write_curve(curves, path, index, times, values):
    fc = curves.new(path, index=index)
    fc.keyframe_points.add(len(times))
    flat = [0.0] * (2 * len(times))
    flat[0::2] = [float(t) for t in times]
    flat[1::2] = [float(v) for v in values]
    fc.keyframe_points.foreach_set("co", flat)
    for kp in fc.keyframe_points:
        kp.interpolation = 'LINEAR'
    fc.update()
    return fc


def sample_world(rig, scene, frame_numbers):
    """Bake SONRASI gercek poz: kare basina kemik dunya matrisleri (Blender degerlendirir)."""
    arm = rig.arm
    hidden = []
    for o in scene.objects:                      # ag deformasyonunu hesaplatma (hiz)
        if o.type == 'MESH' and not o.hide_viewport:
            o.hide_viewport = True
            hidden.append(o)
    out = []
    try:
        for f in frame_numbers:
            scene.frame_set(int(f))
            bpy.context.view_layer.update()
            mw = arm.matrix_world
            out.append({pb.name: mw @ pb.matrix for pb in arm.pose.bones})
    finally:
        for o in hidden:
            o.hide_viewport = False
    return out


# --- FBX ---------------------------------------------------------------------------------------------

def export_clip_fbx(path, rig, scene, frame_count, clip_name, fps=30, rest_frame=-1):
    """YALNIZ armaturu tek animasyonla yazar. Ayarlar Hero.fbx ile ayni iskeleti verir."""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    scene.name = clip_name                      # FBX 'take' adi sahne adindan gelir (dosya kaydedilmez)
    scene.render.fps = fps
    scene.render.fps_base = 1.0
    scene.frame_start = 0
    scene.frame_end = frame_count
    scene.frame_set(rest_frame)                 # varsayilan poz = dinlenme (bake_action'a bak)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    rig.arm.hide_viewport = False
    rig.arm.select_set(True)
    bpy.context.view_layer.objects.active = rig.arm
    kwargs = dict(
        filepath=path, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, use_armature_deform_only=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
        use_custom_props=False,
    )
    valid = {p.identifier for p in bpy.ops.export_scene.fbx.get_rna_type().properties}
    bpy.ops.export_scene.fbx(**{k: v for k, v in kwargs.items() if k in valid})
    return path


def import_fbx_armature(path):
    """FBX'i iceri alir, armatur nesnesini dondurur (dogrulama icin)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, anim_offset=0.0,
                             automatic_bone_orientation=False, ignore_leaf_bones=False)
    new = [o for o in bpy.data.objects if o not in before]
    arms = [o for o in new if o.type == 'ARMATURE']
    return (arms[0] if arms else None), new


def rot_diff_deg(a, b):
    """Iki 3x3 donus arasindaki aci (derece, 0..180)."""
    ang = rot3(a).to_quaternion().rotation_difference(rot3(b).to_quaternion()).angle
    return math.degrees(min(ang, 2.0 * math.pi - ang))


def compare_rest(rig, other_arm):
    """Iki armaturun dinlenme pozunu karsilastirir (dunya, metre / derece)."""
    names_a = set(rig.rest.keys())
    names_b = {b.name for b in other_arm.data.bones}
    worst_pos, worst_rot, parents_ok = 0.0, 0.0, True
    mw = other_arm.matrix_world
    for b in other_arm.data.bones:
        if b.name not in rig.rest:
            continue
        m = mw @ b.matrix_local
        a = rig.rest[b.name]
        worst_pos = max(worst_pos, (m.translation - a.translation).length)
        worst_rot = max(worst_rot, rot_diff_deg(a, m))
        if (b.parent.name if b.parent else None) != rig.parent[b.name]:
            parents_ok = False
    return {
        "boneCountA": len(names_a), "boneCountB": len(names_b),
        "missing": sorted(names_a - names_b), "extra": sorted(names_b - names_a),
        "restPosMax": worst_pos, "restRotMaxDeg": worst_rot, "hierarchyMatch": parents_ok,
        "objectName": other_arm.name,
    }


def compare_animation(reference_frames, other_arm, scene, first_frame=0):
    """Yeniden iceri alinan klibin kare basina kemik dunya matrislerini kaynakla karsilastirir."""
    worst_pos, worst_rot = 0.0, 0.0
    for i, ref in enumerate(reference_frames):
        scene.frame_set(first_frame + i)
        bpy.context.view_layer.update()
        mw = other_arm.matrix_world
        for pb in other_arm.pose.bones:
            if pb.name not in ref:
                continue
            m = mw @ pb.matrix
            a = ref[pb.name]
            worst_pos = max(worst_pos, (m.translation - a.translation).length)
            worst_rot = max(worst_rot, rot_diff_deg(a, m))
    return {"animPosMax": worst_pos, "animRotMaxDeg": worst_rot, "frames": len(reference_frames)}
