"""Environment Factory doku ureteci (numpy + scipy + Pillow; Blender gerekmez, deterministik).

  py -3 -B env_textures.py            # ortak kit dokulari
  py -3 -B env_textures.py floor trim # yalniz secilenler
  py -3 -B env_textures.py --macro <layout.json> # odanin zemin makro haritasi (yerlesimden)

Kanallar: BaseColor sRGB; Normal OpenGL +Y; MRA = R metalik, G AO, B yukseklik/detay, A puruzsuzluk.
Doseyen dokularin butun alanlari FFT gurultusu ve sarilmis Voronoi ile kurulur; dikis yoktur.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import env_channels as ch  # noqa: E402
import env_common as ec  # noqa: E402
import env_slabs as es  # noqa: E402

F = np.float32


# ---------------------------------------------------------------- temel alanlar
def noise(n, seed, beta=1.6, lo=1.0, hi=1e9, stretch=(1.0, 1.0)):
    """Dikissiz spektral gurultu, std 1. lo/hi: karo basina cevrim sayisi. stretch > 1 o eksende uzun lekeler verir."""
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(n, 1.0 / n)[:, None] * stretch[1]
    fx = np.fft.rfftfreq(n, 1.0 / n)[None, :] * stretch[0]
    k = np.sqrt(fx * fx + fy * fy)
    k[0, 0] = 1
    amp = k ** (-beta) / (1 + (lo / k) ** 6) / (1 + (k / hi) ** 6)
    amp[0, 0] = 0
    f = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((n, n))) * amp, s=(n, n))
    return (f / (f.std() + 1e-9)).astype(F)


def blur(a, s):
    return ndi.gaussian_filter(a, s, mode="wrap").astype(F)


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def grid(n):
    c = ((np.arange(n) + 0.5) / n).astype(F)
    return np.meshgrid(c, c[::-1])          # u, v (v yukari)


def query(n, pts, k, warp=None):
    u, v = grid(n)
    if warp is not None:
        u, v = u + warp[0], v + warp[1]
    q = np.stack([np.mod(u, 1.0).ravel(), np.mod(v, 1.0).ravel()], 1).astype(np.float64)
    q = np.clip(q, 0, 0.9999999)
    d, i = cKDTree(pts, boxsize=1.0).query(q, k=k, workers=8)
    return q, d.astype(F), i


def jitter_points(count, seed):
    """Esit dagilmis sarilmis noktalar (en uzak aday)."""
    rng = np.random.default_rng(seed)
    pts = [rng.random(2)]
    for _ in range(count - 1):
        cand = rng.random((24, 2))
        dd = np.abs(cand[:, None] - np.array(pts)[None])
        dd = np.minimum(dd, 1 - dd)
        pts.append(cand[np.argmax((dd ** 2).sum(2).min(1))])
    return np.array(pts)


def chisel(n, count, seed, tilt=1.0, bow=0.35, warp=None, near=8):
    """Keskiyle yontulmus duzlemler: dusuk egrili yuzeylerin ust zarfi (surekli, duz kirikli), std 1."""
    rng = np.random.default_rng(seed)
    pts = jitter_points(count, seed + 1)
    cell = 1.0 / math.sqrt(count)
    g = rng.normal(0, tilt, (count, 2))
    c = rng.normal(0, 0.25 * cell, count)
    k = min(near, count)
    q, d, i = query(n, pts, k, warp)
    best = np.full(q.shape[0], -1e9)
    for j in range(k):
        dv = q - pts[i[:, j]]
        dv -= np.round(dv)
        h = c[i[:, j]] + (dv * g[i[:, j]]).sum(1) * 0.5 - bow / cell * (dv ** 2).sum(1)
        best = np.maximum(best, h)
    best = best.reshape(n, n)
    return ((best - best.mean()) / best.std()).astype(F)


def cracks(n, count, seed, warp_amp=0.02, keep=0.5):
    """Voronoi kenarlarindan catlak mesafesi (karo birimi) ve parcali maske."""
    w = (noise(n, seed + 5, 1.8, 3, 60) * warp_amp * 0.35, noise(n, seed + 6, 1.8, 3, 60) * warp_amp * 0.35)
    pts = jitter_points(count, seed)
    q, d, i = query(n, pts, 2, w)
    da, db = q - pts[i[:, 0]], q - pts[i[:, 1]]
    da -= np.round(da)
    db -= np.round(db)
    ab = da - db
    dist = ((db ** 2).sum(1) - (da ** 2).sum(1)) / (2 * np.sqrt((ab ** 2).sum(1)) + 1e-9)
    key = (np.minimum(i[:, 0], i[:, 1]) * 7919 + np.maximum(i[:, 0], i[:, 1]) * 104729) % 1000 / 1000.0
    mask = (key < keep).reshape(n, n)
    fade = ss(-0.9, 0.5, noise(n, seed + 7, 2.0, 1, 12))
    return dist.reshape(n, n).astype(F), (mask * fade).astype(F)


def cavity(h_m, n, tile, radii=(2, 6, 18, 50)):
    """Cok olcekli egrilik: + cukur, - sirt (metre yukseklikten)."""
    px = tile / n
    out = np.zeros_like(h_m)
    for r in radii:
        out += (blur(h_m, r) - h_m) / (r * px)
    return out / len(radii)


def normal_map(h_m, tile_x, tile_y=None, wrap=True, strength=1.0):
    n_y, n_x = h_m.shape
    tile_y = tile_y or tile_x
    if wrap:
        dx = (np.roll(h_m, -1, 1) - np.roll(h_m, 1, 1)) * n_x / (2 * tile_x)
        dr = (np.roll(h_m, -1, 0) - np.roll(h_m, 1, 0)) * n_y / (2 * tile_y)
    else:
        dr, dx = np.gradient(h_m)
        dx, dr = dx * n_x / tile_x, dr * n_y / tile_y
    nx, ny = -dx * strength, dr * strength
    inv = 1 / np.sqrt(nx * nx + ny * ny + 1)
    return np.stack([nx * inv, ny * inv, inv], -1) * 0.5 + 0.5


def rgb(hexcode):
    return np.array(ec.hex_rgb(hexcode), F)


def flat(hexcode, shape):
    return np.broadcast_to(rgb(hexcode), (*shape, 3))


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def save(name, kind, arr, alpha=None):
    if alpha is not None:
        arr = np.concatenate([arr, alpha[..., None]], -1)
    img = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8))
    os.makedirs(ec.TEX_DIR, exist_ok=True)
    path = "%s/T_%s_%s.png" % (ec.TEX_DIR, name, kind)
    img.save(path, compress_level=9)
    print("  %s %dx%d %.1f MB" % (os.path.basename(path), img.width, img.height, os.path.getsize(path) / 1e6), flush=True)


def save_set(name, base, h_m, tile, metal, ao, detail, smooth, tile_y=None, wrap=True, alpha=None, emission=None):
    save(name, "BaseColor", base, alpha)
    save(name, "Normal", normal_map(h_m, tile, tile_y, wrap))
    shape = h_m.shape
    save(name, "MRA", np.stack([np.broadcast_to(c, shape) for c in (metal, ao, detail, smooth)], -1))
    if emission is not None:
        save(name, "Emission", emission)


def norm01(a, lo=2, hi=98):
    p, q = np.percentile(a, [lo, hi])
    return np.clip((a - p) / (q - p), 0, 1).astype(F)


# ---------------------------------------------------------------- yuzeyler
def tex_floor():
    """Islak koyu tas, 4 m. Derzler gercek geometri; burada tas ici yontma, kilcal catlak, leke ve su filmi var."""
    n, tile = 2048, 4.0
    w = (noise(n, 11, 2, 2, 40) * 0.006, noise(n, 12, 2, 2, 40) * 0.006)
    fac = chisel(n, 26, 21, 0.55, 0.22, w)
    fac2 = chisel(n, 240, 31, 0.8, 0.3, w)
    broad = noise(n, 41, 2.4, 1, 8)
    ripple = noise(n, 42, 1.5, 10, 70)
    micro = noise(n, 43, 0.9, 120, 700)
    pit = np.clip(noise(n, 44, 1.0, 60, 260) - 1.5, 0, 2)
    cd, cm = cracks(n, 22, 51, 0.03, 0.42)
    crack = cm * ss(0.0016, 0.0002, cd)
    chip = cm * ss(0.010, 0.0, cd) * ss(0.1, 1.2, noise(n, 52, 1.4, 10, 120))
    fine_d, fine_m = cracks(n, 90, 61, 0.02, 0.22)
    fine = fine_m * ss(0.0007, 0.0001, fine_d)
    h = fac * 0.0017 + fac2 * 0.0005 + broad * 0.0030 + ripple * 0.0002 + micro * 0.00007 - pit * 0.0005
    h = h - crack * 0.006 - chip * 0.0022 - fine * 0.0015
    cav = cavity(h, n, tile)
    edge = np.clip(-cav * 24, 0, 1)
    deep = np.clip(cav * 16, 0, 1)
    tone = norm01(noise(n, 71, 2.5, 1, 14))
    stain = ss(0.4, 1.8, noise(n, 72, 2.4, 2, 24))
    vein = np.exp(-np.abs(noise(n, 73, 1.9, 2, 30)) * 16) * ss(0.2, 1.4, noise(n, 74, 2, 1, 8))
    base = mix(flat("#4A474B", (n, n)), rgb("#666269"), tone)
    base = mix(base, rgb("#3A373B"), 0.5 * stain)
    base = mix(base, rgb("#88848C"), 0.28 * vein)
    base = base * (1 + 0.05 * micro + 0.06 * ripple)[..., None] * (1 + 0.10 * np.tanh(fac2))[..., None]
    base = mix(base, rgb("#8D8798"), 0.30 * edge)
    base = base * (1 - 0.62 * deep - 0.25 * np.clip(pit, 0, 1))[..., None]
    base = mix(base, rgb("#0B090E"), np.clip(crack + 0.8 * fine, 0, 1))
    hn = norm01(blur(h, 6))
    film = ss(0.62, 0.28, norm01(broad * 0.8 + fac * 0.6)) * ss(-0.8, 1.0, noise(n, 75, 2.5, 1, 14))
    smooth = 0.44 + 0.08 * tone + 0.34 * film + 0.012 * ripple - 0.03 * np.abs(micro) - 0.25 * deep - 0.5 * crack \
        - 0.1 * stain
    ao = 1 - np.clip(deep * 0.8 + crack * 0.8, 0, 0.9)
    save_set("EnvFloor", base, h * (1 - 0.45 * film), tile, 0.0, ao, hn, np.clip(smooth, 0.12, 0.93))


def tex_masonry():
    """Yontulmus koyu tas duvar: 4 m'de sekiz sira duzensiz kesme blok."""
    n, tile = 2048, 4.0
    u, v = grid(n)
    u = np.mod(u + noise(n, 101, 2, 4, 60) * 0.0007, 1)
    vv = np.mod(v + noise(n, 102, 2, 4, 60) * 0.0007, 1)
    rng = np.random.default_rng(103)
    edges = np.array([0, .115, .25, .36, .50, .625, .74, .885, 1.0])
    row = np.clip(np.searchsorted(edges, vv, side="right") - 1, 0, 7)
    dv = np.minimum(vv - edges[row], edges[row + 1] - vv) * tile
    du = np.full((n, n), 9.0, F)
    bid = np.zeros((n, n), np.int32)
    for r in range(8):
        k = 4 + int(rng.integers(0, 2))
        cuts = np.sort(np.mod((np.arange(k) + rng.uniform(-.24, .24, k)) / k + rng.random(), 1))
        m = row == r
        x = u[m]
        j = np.searchsorted(cuts, x)
        left = np.where(j > 0, x - cuts[j - 1], x - cuts[-1] + 1)
        right = np.where(j < k, cuts[np.minimum(j, k - 1)] - x, cuts[0] + 1 - x)
        du[m] = np.minimum(left, right) * tile
        bid[m] = r * 16 + j % k
    wear = noise(n, 104, 1.6, 8, 160)
    k = 0.02                                    # yuvarlatilmis kose mesafesi
    e = np.minimum(dv, du) - k * np.log1p(np.exp(-np.abs(dv - du) / k)) + wear * 0.004 + 0.01
    tilt = rng.normal(0, 1, (200, 3))
    tu, tv = tilt[bid, 0], tilt[bid, 1]
    fac = chisel(n, 150, 111, 0.9, 0.25)
    fac2 = chisel(n, 900, 112, 0.9, 0.3)
    joint = ss(0.016, 0.004, e)
    pillow = ss(0.0, 0.055, e)
    h = pillow * 0.012 + fac * 0.0030 + fac2 * 0.0010 + tilt[bid, 2] * 0.0030
    h += noise(n, 113, 1.0, 100, 700) * 0.00016
    h += (np.sin(v * 2 * np.pi * 8) * tv + np.sin(u * 2 * np.pi * 6) * tu) * 0.0006
    cd, cm = cracks(n, 34, 121, 0.03, 0.22)
    crack = cm * ss(0.0016, 0.0002, cd)
    h -= joint * 0.012 + crack * 0.006
    cav = cavity(h, n, tile)
    edge, deep = np.clip(-cav * 10, 0, 1), np.clip(cav * 8, 0, 1)
    tone = norm01(noise(n, 122, 1.9, 1, 40) + tilt[bid, 2] * 0.9)
    streak = ss(0.2, 1.8, noise(n, 123, 1.5, 1, 200, (1.0, 8.0)))
    base = mix(flat("#2B2731", (n, n)), rgb("#4C4655"), tone)
    base = base * (1 - 0.35 * streak)[..., None] * (1 + 0.09 * np.tanh(fac2))[..., None]
    base = mix(base, rgb("#878096"), 0.5 * edge)
    base = base * (1 - 0.65 * deep)[..., None]
    base = mix(base, rgb("#09070C"), np.clip(joint * 0.8 + crack, 0, 1))
    smooth = 0.40 + 0.14 * tone + 0.22 * streak + 0.1 * edge - 0.25 * deep - 0.2 * joint
    save_set("EnvMasonry", base, h, tile, 0.0, 1 - np.clip(deep * 0.8 + joint * 0.6, 0, .9), norm01(h),
             np.clip(smooth, .1, .85))


def tex_stone():
    """Derzsiz yontulmus koyu tas, 2 m: kaide, kapak tasi, sutun, silme, heykel."""
    n, tile = 1024, 2.0
    w = (noise(n, 151, 2, 2, 40) * 0.006, noise(n, 152, 2, 2, 40) * 0.006)
    fac = chisel(n, 34, 161, 0.6, 0.3, w, 16)
    fac2 = chisel(n, 420, 162, 0.9, 0.35, None, 12)
    tool = noise(n, 163, 0.9, 20, 260, (1.0, 2.6))
    pit = np.clip(noise(n, 164, 1.0, 60, 240) - 1.6, 0, 2)
    cd, cm = cracks(n, 12, 171, 0.03, 0.3)
    crack = cm * ss(0.0022, 0.0003, cd)
    h = fac * 0.0022 + fac2 * 0.0009 + tool * 0.00012 - pit * 0.0007 - crack * 0.004
    cav = cavity(h, n, tile, (1, 3, 9, 25))
    edge, deep = np.clip(-cav * 16, 0, 1), np.clip(cav * 12, 0, 1)
    tone = norm01(noise(n, 172, 1.8, 1, 50))
    streak = ss(0.3, 1.8, noise(n, 173, 1.5, 1, 160, (1.0, 5.0)))
    base = mix(flat("#302C37", (n, n)), rgb("#4B4555"), tone)
    base = base * (1 - 0.22 * streak)[..., None] * (1 + 0.07 * np.tanh(fac2) + 0.03 * tool)[..., None]
    base = mix(base, rgb("#8A839A"), 0.45 * edge) * (1 - 0.6 * deep)[..., None]
    base = mix(base, rgb("#09070C"), crack)
    save_set("EnvStone", base, h, tile, 0.0, 1 - np.clip(deep * .8 + crack * .6, 0, .9), norm01(h),
             np.clip(0.44 + 0.14 * tone + 0.18 * streak + 0.1 * edge - 0.25 * deep, .1, .85))


def tex_rock():
    """Kirik kaya: buyuk keskin duzlemler; emission = yarik damarlari."""
    n, tile = 1024, 4.0
    w = (noise(n, 201, 2, 2, 30) * 0.01, noise(n, 202, 2, 2, 30) * 0.01)
    a = chisel(n, 20, 211, 0.9, 0.2, w)
    b = chisel(n, 160, 212, 1.0, 0.3, w)
    c = chisel(n, 900, 213, 1.0, 0.3)
    h = a * 0.028 + b * 0.009 + c * 0.0028 + noise(n, 214, 1.1, 40, 400) * 0.0006
    cd, cm = cracks(n, 16, 221, 0.05, 0.4)
    crack = cm * ss(0.0042, 0.0006, cd)
    h -= crack * 0.02
    cav = cavity(h, n, tile, (1, 3, 9, 25))
    edge, deep = np.clip(-cav * 5, 0, 1), np.clip(cav * 4, 0, 1)
    tone = norm01(noise(n, 222, 1.8, 1, 60) + 0.5 * a)
    base = mix(flat("#25212B", (n, n)), rgb("#474151"), tone)
    base = mix(base, rgb("#8A8399"), 0.55 * edge) * (1 - 0.6 * deep)[..., None]
    base = mix(base, rgb("#08060B"), crack)
    glow = cm * (ss(0.0034, 0.0004, cd) + 0.25 * np.exp(-cd / 0.006)) * ss(0.4, 1.5, noise(n, 223, 2, 1, 8))
    save_set("EnvRock", base, h, tile, 0.0, 1 - 0.8 * deep, norm01(h),
             np.clip(0.36 + 0.2 * tone + 0.2 * edge - 0.2 * deep, .1, .8), emission=np.repeat(glow[..., None], 3, 2))


# ---- trim sheet
def lancet(x, y, w, spring):
    """Sivri kemer SDF'i (icerisi negatif). Merkez x=0, taban y=0, yarim genislik w, kavis baslangici spring."""
    r = 2 * w
    ax = np.abs(x)
    d_arc = np.sqrt((ax + (r - w)) ** 2 + (y - spring) ** 2) - r
    d_side = np.maximum(ax - w, -y)
    return np.where(y > spring, d_arc, d_side)


def bead(d, width, height):
    """d=0 cizgisi boyunca yarim yuvarlak cita."""
    return np.sqrt(np.clip(1 - (d / width) ** 2, 0, 1)) * height


def star4(x, y, a, b, p=0.5):
    """Dort koseli yildiz alan fonksiyonu (<1 icerisi)."""
    return (np.abs(x) / a) ** p + (np.abs(y) / b) ** p


def tex_trim():
    n, tile = 2048, ec.TRIM_SIZE
    u, v = grid(n)
    x, yv = u * tile, v * tile
    h, gold, dark, gem = (np.zeros((n, n), F) for _ in range(4))

    def rows(name):
        a, b = ec.TRIM_ROWS[name]
        i0, i1 = int(round((tile - b) / tile * n)), int(round((tile - a) / tile * n))
        return slice(i0, i1), yv[i0:i1] - a, x[i0:i1], b - a

    def rep(val, period, offset=0.0):
        return np.mod(val + offset, period) - period * 0.5

    def lip(y, H, w=0.018, amt=0.012):
        return (ss(w, w * 0.4, y) + ss(w, w * 0.4, H - y)) * amt

    s, y, xx, H = rows("roll")
    h[s] = bead(y - H * .5, 0.085, 0.07) + bead(y - 0.02, 0.018, 0.016) + bead(y - H + 0.02, 0.018, 0.016)

    s, y, xx, H = rows("cove")
    h[s] = 0.06 * (y / H) ** 2.2 + ss(.17, .18, y) * 0.02
    h[s] += bead(y - 0.205, 0.013, 0.01)
    gold[s] = ss(0.013, 0.010, np.abs(y - 0.205))

    s, y, xx, H = rows("goldbar")
    h[s] = ss(0.02, 0.05, y) * ss(0.02, 0.05, H - y) * 0.03 + bead(y - H / 2, 0.02, 0.012)
    rx = rep(xx, 0.25)
    for yy in (0.072, H - 0.072):
        h[s] += bead(np.sqrt(rx ** 2 + (y - yy) ** 2), 0.017, 0.014)
    gold[s] = ss(0.025, 0.04, y) * ss(0.025, 0.04, H - y)

    s, y, xx, H = rows("dentil")
    dx = np.abs(rep(xx, 0.125))
    tooth = ss(0.044, 0.036, dx) * ss(0.05, 0.06, y) * ss(0.02, 0.03, H - y - 0.02)
    h[s] = tooth * 0.05 + lip(y, H, 0.03, 0.06)
    dark[s] = (1 - tooth) * ss(0.04, 0.06, y) * ss(0.03, 0.05, H - y) * 0.7

    s, y, xx, H = rows("quatre")
    cx, cy = rep(xx, 0.5), y - H / 2
    ring = np.sqrt(cx ** 2 + cy ** 2) - 0.195
    lobes = np.min([np.sqrt((cx - 0.082 * a) ** 2 + (cy - 0.082 * b) ** 2) - 0.070
                    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))], 0)
    h[s] = 0.03 - 0.035 * ss(0.006, -0.010, lobes) + bead(ring, 0.016, 0.018) + bead(lobes - 0.006, 0.012, 0.012)
    dia = np.abs(rep(xx, 0.5, 0.25)) + np.abs(cy) * 0.55
    h[s] += np.clip(0.06 - dia, 0, 0.06) * 0.5 + lip(y, H, 0.025, 0.03)
    gold[s] = ss(0.05, 0.045, dia)
    dark[s] = ss(0.0, -0.02, lobes) * 0.8

    s, y, xx, H = rows("star")
    cx, cy = rep(xx, 1.0), y - H / 2
    st = star4(cx, cy, 0.42, 0.21, 0.55)
    circ = np.abs(np.sqrt(cx ** 2 + cy ** 2) - 0.135)
    h[s] = lip(y, H, 0.03, 0.035) + np.clip(1 - st, 0, 1) * 0.05 + bead(circ, 0.012, 0.012)
    gold[s] = np.maximum(ss(1.02, 0.97, st), ss(0.012, 0.008, circ))
    dia = np.abs(rep(xx, 1.0, 0.5)) / 0.055 + np.abs(cy) / 0.16
    frame = np.abs(dia - 1.35)
    h[s] += bead(frame, 0.22, 0.016) + np.clip(1 - dia, 0, 1) * 0.03
    gold[s] = np.maximum(gold[s], ss(0.2, 0.14, frame))
    gem[s] = ss(1.0, 0.8, dia)

    s, y, xx, H = rows("tracery")
    cx = rep(xx, 0.5)
    outer = lancet(cx, y - 0.10, 0.215, 0.48)
    h[s] = 0.05 + lip(y, H, 0.04, 0.04) - 0.045 * ss(0.004, -0.02, outer) + bead(outer - 0.004, 0.016, 0.02)
    sub = np.minimum(lancet(cx - 0.1, y - 0.13, 0.078, 0.42), lancet(cx + 0.1, y - 0.13, 0.078, 0.42))
    eye = np.sqrt(cx ** 2 + (y - 0.725) ** 2) - 0.062
    tl = np.min([np.sqrt((cx - 0.03 * math.cos(t)) ** 2 + (y - 0.725 - 0.03 * math.sin(t)) ** 2) - 0.026
                 for t in (math.pi / 2, math.pi * 7 / 6, math.pi * 11 / 6)], 0)
    inside = ss(0.0, -0.02, outer)
    h[s] += inside * (bead(sub - 0.004, 0.014, 0.026) - 0.03 * ss(0.004, -0.012, sub))
    h[s] += inside * (bead(eye, 0.013, 0.024) - 0.02 * ss(0.002, -0.008, tl))
    dark[s] = np.maximum(ss(0, -0.02, sub), ss(0, -0.01, tl)) * 0.75
    fin = star4(rep(xx, 0.5, 0.25), y - 0.82, 0.07, 0.11, 0.6)
    h[s] += np.clip(1 - fin, 0, 1) * 0.04
    gold[s] = np.maximum(ss(1.0, 0.92, fin), ss(0.010, 0.006, np.abs(y - 0.055)))

    s, y, xx, H = rows("panel")
    yc = np.abs(y - 0.5)
    h[s] = 0.05 + bead(yc - 0.46, 0.035, 0.03)
    stop = ss(0.0, 0.06, np.abs(rep(xx, 2.0)) - 0.12)
    for c, r in ((0.31, 0.085), (0.13, 0.062)):
        t = np.clip(1 - ((yc - c) / r) ** 2, 0, 1)
        h[s] -= np.sqrt(t) * 0.05 * stop
        dark[s] = np.maximum(dark[s], t * stop * 0.4)
    h[s] += bead(yc, 0.03, 0.022) + bead(yc - 0.215, 0.012, 0.012)
    nd = np.abs(rep(xx, 2.0)) / 0.17 + yc / 0.24
    h[s] += np.clip(1 - nd, 0, 1) * 0.05
    gold[s] = np.maximum(ss(0.009, 0.006, yc), ss(0.16, 0.10, np.abs(nd - 0.88)))

    wear = noise(n, 301, 1.5, 8, 200)
    fac = chisel(n, 500, 302, 0.9, 0.3)
    micro = noise(n, 303, 0.9, 120, 700)
    h = blur(h, 1.2) + (1 - gold) * (fac * 0.0012 + wear * 0.0006) + micro * 0.0001
    cd, cm = cracks(n, 40, 311, 0.03, 0.2)
    crack = cm * ss(0.0014, 0.0002, cd) * (1 - gold)
    h -= crack * 0.005
    cav = cavity(h, n, tile)
    edge, deep = np.clip(-cav * 5, 0, 1), np.clip(cav * 4, 0, 1)
    tone = norm01(noise(n, 312, 1.8, 1, 60))
    base = mix(flat("#2C2833", (n, n)), rgb("#474151"), tone)
    base = base * (1 + 0.07 * np.tanh(fac))[..., None]
    base = mix(base, rgb("#918A9F"), 0.55 * edge)
    base = base * (1 - 0.65 * deep)[..., None] * (1 - 0.6 * dark)[..., None]
    tarnish = ss(-0.2, 1.4, wear + 0.4 * micro)
    g_col = mix(flat("#B39362", (n, n)), rgb("#5F4A2C"), tarnish)
    g_col = mix(g_col, rgb("#E3CB9C"), 0.5 * edge)
    gold = gold * ss(2.4, 1.6, wear)
    base = mix(base, g_col, gold)
    base = mix(base, rgb("#08060B"), crack)
    base = mix(base, rgb("#0E5560"), gem)
    smooth = 0.42 + 0.12 * tone + 0.12 * edge - 0.25 * deep
    smooth = smooth * (1 - gold) + gold * (0.66 - 0.28 * tarnish)
    save_set("EnvTrim", base, h, tile, gold * 0.95, 1 - np.clip(deep * .8 + dark * .6, 0, .9), norm01(h),
             np.clip(smooth, .1, .9), emission=gem[..., None] * rgb(ec.CYAN))


def tex_metal():
    n, tile = 1024, 2.0
    br = noise(n, 401, 0.8, 4, 500, (12.0, 1.0))
    ham = chisel(n, 420, 402, 0.8, 0.5)
    wear = noise(n, 403, 1.6, 2, 160)
    h = ham * 0.0011 + br * 0.00005 + wear * 0.0003
    cav = cavity(h, n, tile, (1, 3, 9))
    edge, deep = np.clip(-cav * 22, 0, 1), np.clip(cav * 16, 0, 1)
    rust = ss(0.5, 1.8, wear)
    base = mix(flat("#4B4955", (n, n)), rgb("#2A2730"), rust) * (1 + 0.06 * br)[..., None]
    base = mix(base, rgb("#A09CAE"), 0.5 * edge) * (1 - 0.5 * deep)[..., None]
    save_set("EnvMetal", base, h, tile, np.clip(0.95 - 0.5 * rust, 0, 1), 1 - 0.6 * deep, norm01(h),
             np.clip(0.58 - 0.28 * rust + 0.05 * br, .1, .9))


def tex_gold():
    n, tile = 1024, 2.0
    br = noise(n, 451, 0.8, 4, 500, (12.0, 1.0))
    wear = noise(n, 452, 1.5, 2, 200)
    dent = np.clip(noise(n, 453, 1.4, 10, 120) - 1.2, 0, 2)
    h = br * 0.00004 + wear * 0.0002 - dent * 0.0006
    tar = ss(0.1, 1.7, wear)
    base = mix(flat("#BFA67A", (n, n)), rgb("#83704C"), 0.8 * tar) * (1 + 0.07 * br)[..., None]
    base = base * (1 - 0.3 * np.clip(dent, 0, 1))[..., None]
    save_set("EnvGold", base, h, tile, np.clip(0.97 - 0.25 * tar, 0, 1), 1 - 0.3 * np.clip(dent, 0, 1), norm01(h),
             np.clip(0.68 - 0.30 * tar + 0.04 * br, .1, .9))


def tex_bark():
    n, tile = 1024, 2.0
    w = noise(n, 501, 1.9, 2, 40)
    ridg = 1 - np.abs(np.tanh(noise(n, 502, 1.3, 3, 120, (1.0, 5.0)) * 1.1 + w * 0.25))
    ridg = ridg ** 2
    knots = chisel(n, 90, 503, 0.9, 0.5)
    h = -ridg * 0.022 + knots * 0.004 + noise(n, 504, 1.0, 40, 400) * 0.0007
    cav = cavity(h, n, tile, (1, 3, 9, 20))
    edge, deep = np.clip(-cav * 3.5, 0, 1), np.clip(cav * 3, 0, 1)
    base = mix(flat("#2A2126", (n, n)), rgb("#51434A"), norm01(w + knots * .4))
    base = mix(base, rgb("#86757C"), 0.5 * edge) * (1 - 0.7 * deep)[..., None]
    save_set("EnvBark", base, h, tile, 0.0, 1 - 0.85 * deep, norm01(h), np.clip(0.34 + 0.2 * edge - 0.1 * deep, .1, .7))


def tex_crystal():
    """u = yuzler, v = dip (parlak) -> uc. Ic kiriklar ve ince parlak damarlar."""
    n = 1024
    u, v = grid(n)
    a = chisel(n, 40, 601, 1.0, 0.5, None, 24)
    b = chisel(n, 150, 602, 1.0, 0.5, (noise(n, 603, 2, 2, 20) * .004, noise(n, 604, 2, 2, 20) * .008), 24)
    cloud = norm01(noise(n, 605, 1.8, 1, 40, (1.0, 0.45)))
    cd, cm = cracks(n, 60, 611, 0.04, 0.5)
    vein = cm * np.exp(-cd / 0.0025)
    inner = norm01(a * 0.7 + b * 0.5)
    base = mix(flat("#6B3FD6", (n, n)), rgb("#2A1259"), ss(0.0, 1.0, v))
    base = mix(base, rgb("#B99BFF"), 0.55 * ss(0.55, 1.0, inner))
    base = base * (0.55 + 0.6 * cloud)[..., None]
    base = mix(base, rgb("#E6D8FF"), 0.5 * vein)
    core = np.exp(-v * 3.4)
    tipg = 0.10 * ss(0.72, 1.0, v)
    e = (0.17 + 0.83 * core + tipg) * (0.45 + 0.8 * inner) * (0.6 + 0.6 * cloud) + vein * (0.10 + 0.45 * core)
    hot = np.clip(core * 1.15 * (0.6 + 0.6 * inner) - 0.35, 0, 1)
    emis = mix(flat("#8E45FF", (n, n)), rgb("#F6DCFF"), hot) * np.clip(e, 0, 1)[..., None]
    h = a * 0.004 + b * 0.0015
    save_set("EnvCrystal", base, h, 1.0, 0.0, 1.0, inner, np.clip(0.86 + 0.08 * inner - 0.2 * vein, .4, .97),
             emission=emis)


def tex_banner():
    """Sancak 1.5 x 4 m. Sarap kumas, soluk leylak arma ve bordur. Alt kenar kirlangic kuyruk (agla kesilir)."""
    nx, ny = 768, 2048
    W, H = 1.5, 4.0
    x = ((np.arange(nx) + .5) / nx - .5) * W
    y = H - (np.arange(ny) + .5) / ny * H
    x, y = np.meshgrid(x.astype(F), y.astype(F))
    big = noise(2048, 701, 1.8, 2, 60)[:ny, :nx]
    thread = noise(2048, 702, 0.7, 60, 900)[:ny, :nx]
    herring = np.sin((np.abs(np.mod(x, 0.06) - 0.03) * 2 + y) * 2 * np.pi * 45)
    base = mix(flat("#450E21", (ny, nx)), rgb("#681831"), norm01(big))
    base = base * (1 + 0.05 * herring + 0.05 * thread)[..., None]
    emb = np.zeros_like(x)
    ax = np.abs(x)

    def line(d, w):
        return ss(w, w * 0.6, np.abs(d))

    by = y - 0.75 * (1 - ax / (W / 2))
    for off, w in ((0.07, 0.012), (0.115, 0.005)):
        side = line(ax - (W / 2 - off), w) * (by > off)
        low = line(by - off * 1.5, w * 1.3) * (ax < W / 2 - off)
        top = line((H - y) - off, w) * (ax < W / 2 - off)
        emb = np.maximum.reduce([emb, side, low, top])
    cy = y - 2.35
    st = star4(x, cy, 0.46, 0.98, 0.50)
    hollow = star4(x, cy, 0.30, 0.64, 0.55)
    ring = np.sqrt(x ** 2 + (cy * 0.92) ** 2)
    ang = np.arctan2(cy, x)
    diag = star4((x + cy) * .707, (x - cy) * .707, 0.25, 0.25, 0.42)
    emb = np.maximum.reduce([emb, ss(1.03, 0.97, st) * (1 - ss(1.0, 0.94, hollow)),
                             ss(1.02, 0.94, star4(x, cy, 0.13, 0.28, 0.6)),
                             line(ring - 0.30, 0.008) * (np.abs(np.sin(2 * ang)) > 0.42),
                             line(ring - 0.335, 0.004) * (np.abs(np.sin(2 * ang)) > 0.75),
                             ss(1.0, 0.9, diag) * 0.9])
    for sy in (3.62, 1.12):
        emb = np.maximum(emb, ss(1.02, 0.92, star4(x, y - sy, 0.16, 0.12, 0.6)))
    emb = emb * (1 - 0.55 * ss(0.8, 1.8, thread * 0.6 + big * 0.9))
    stitch = 0.85 + 0.15 * np.sin((x + y) * 2 * np.pi * 120)
    base = mix(base, rgb("#9C8DB0"), emb * 0.92) * (1 - (1 - stitch) * emb)[..., None]
    dirt = ss(1.6, 0.0, by) * ss(-0.4, 1.2, big)
    base = base * (1 - 0.45 * dirt)[..., None]
    h = herring * 0.00025 + thread * 0.00015 + emb * 0.0016 + big * 0.0008
    save_set("EnvBanner", base, h, W, 0.0, 1 - 0.2 * dirt, norm01(h), np.clip(0.2 + 0.28 * emb, 0, 1), H, False)


# ---- yapraklar
def maple(cx, cy, r, rot, rng):
    """Bes loblu sivri yaprak cokgeni ve damarlari."""
    lobes = [(-125, .50), (-62, .80), (0, 1.0), (62, .80), (125, .50)]
    out = []
    for k, (a, ln) in enumerate(lobes):
        ln *= rng.uniform(.9, 1.08)
        for da, f in ((-19, .52), (-11, .60), (-9, .74), (0, 1.0), (9, .74), (11, .60), (19, .52)):
            out.append((a + da, ln * f))
        if k < 4:
            out.append((a + 31, .30))
    pts = [(0.0, -0.10)] + [(math.sin(math.radians(a)) * ln, math.cos(math.radians(a)) * ln) for a, ln in out]
    c, s = math.cos(rot), math.sin(rot)
    sq = rng.uniform(.72, 1.0)

    def f(p):
        return (cx + r * (p[0] * sq * c - p[1] * s), cy + r * (p[0] * sq * s + p[1] * c))
    veins = [(f((0, 0)), f((math.sin(math.radians(a)) * ln * .85, math.cos(math.radians(a)) * ln * .85)))
             for a, ln in lobes]
    return [f(p) for p in pts], veins


def tex_foliage():
    n, sc = 1024, 2
    N = n * sc
    col = Image.new("RGB", (N, N), (70, 12, 28))
    al = Image.new("L", (N, N), 0)
    hi = Image.new("L", (N, N), 0)
    dc, da, dh = ImageDraw.Draw(col), ImageDraw.Draw(al), ImageDraw.Draw(hi)
    rng = np.random.default_rng(801)
    dark, mid, lite = np.array([30, 6, 14]), np.array([64, 12, 25]), np.array([92, 21, 36])

    def leaf(cx, cy, r, depth):
        poly, veins = maple(cx, cy, r, rng.uniform(0, 2 * math.pi), rng)
        t = np.clip(depth + rng.normal(0, .14), 0, 1)
        c = dark + (mid - dark) * min(1, t * 2) if t < .5 else mid + (lite - mid) * (t * 2 - 1)
        da.polygon(poly, fill=255)
        dc.polygon(poly, fill=tuple(int(k) for k in c), outline=tuple(int(k * .7) for k in c))
        dh.polygon(poly, fill=int(40 + 170 * depth))
        for a, b in veins:
            dc.line([a, b], fill=tuple(int(min(255, k * 1.35 + 8)) for k in c), width=max(1, int(r * .035)))

    def cell(name):
        u0, v0, u1, v1 = ec.LEAF_CELLS[name]
        return u0 * N, (1 - v1) * N, (u1 - u0) * N
    for name in ("sprayA", "sprayB"):
        x0, y0, s = cell(name)
        for _ in range(5):
            a, ln = rng.uniform(0, 6.28), s * rng.uniform(.22, .36)
            seg = [(x0 + s / 2, y0 + s / 2), (x0 + s / 2 + math.cos(a) * ln, y0 + s / 2 + math.sin(a) * ln)]
            da.line(seg, fill=255, width=int(s * .012))
            dc.line(seg, fill=(38, 24, 30), width=int(s * .012))
        for k in range(120):
            rr, a = s * .37 * math.sqrt(rng.random()), rng.uniform(0, 6.28)
            leaf(x0 + s / 2 + rr * math.cos(a), y0 + s / 2 + rr * math.sin(a), s * rng.uniform(.085, .135),
                 .08 + .85 * k / 120)
    x0, y0, s = cell("carpet")
    for k in range(170):
        rr, a = s * .40 * rng.random() ** .75, rng.uniform(0, 6.28)
        leaf(x0 + s / 2 + rr * math.cos(a), y0 + s / 2 + rr * math.sin(a), s * rng.uniform(.05, .085),
             (.1 + .8 * k / 170) * rng.uniform(.6, 1))
    for k in range(4):
        x0, y0, s = cell("leaf%d" % k)
        leaf(x0 + s / 2, y0 + s / 2, s * .42, .35 + .15 * k)
    size = (n, n)
    a_img = np.asarray(al.resize(size, Image.LANCZOS), F) / 255
    # kenar tasmasi: renk saydam alana yayilir
    idx = ndi.distance_transform_edt(np.asarray(al) < 128, return_distances=False, return_indices=True)
    c_arr = np.asarray(col)[idx[0], idx[1]]
    c_img = np.asarray(Image.fromarray(c_arr).resize(size, Image.LANCZOS), F) / 255
    hgt = ndi.gaussian_filter(np.asarray(hi.resize(size, Image.LANCZOS), F) / 255, 1.2)
    ao = np.clip(0.45 + 0.55 * ss(0.0, 0.7, hgt), 0, 1)
    c_img = c_img * (1 + .10 * noise(n, 811, 1.5, 4, 200))[..., None] * (0.6 + 0.4 * ao)[..., None]
    save_set("EnvFoliage", c_img, hgt * 0.02, 1.0, 0.0, ao, hgt, np.full((n, n), .38, F), wrap=False, alpha=a_img)


# ---- kartlar
def tex_cards():
    n = 512
    u, v = grid(n)
    r = np.sqrt((u * 2 - 1) ** 2 + (v * 2 - 1) ** 2)
    f = norm01(noise(n, 901, 1.9, 1.5, 60)) * .65 + norm01(noise(n, 902, 1.9, 2, 100)) * .35
    save("EnvMist", "BaseColor", np.ones((n, n, 3), F), ss(1.0, 0.15, r) * ss(0.18, 0.85, f))
    a = np.exp(-((u * 2 - 1) / .36) ** 2) * ss(0, .22, v) * ss(1, .35, v)
    a = a * (0.65 + 0.35 * norm01(noise(n, 903, 1.6, 1, 60, (1, 20))))
    save("EnvShaft", "BaseColor", np.ones((n, n, 3), F), a * ss(0, .08, u) * ss(1, .92, u))
    ny = 1024                                   # alev: dort dil
    x = np.linspace(-1, 1, n, dtype=F)[None, :].repeat(ny, 0)
    y = np.linspace(1, 0, ny, dtype=F)[:, None].repeat(n, 1)
    wob = noise(1024, 904, 1.9, 1.5, 24)[:, :n] * .10 * y
    fl = np.zeros_like(x)
    for cx, w, hh, lean in ((0, .36, .98, .06), (-.34, .22, .62, -.16), (.36, .20, .70, .14), (.12, .2, .84, .22)):
        t = np.clip(y / hh, 0, 1)
        prof = w * (np.clip(np.sin(np.pi * np.clip(t * .86 + .14, 0, 1)), 0, 1) ** .8) * (1 - t ** 3)
        d = np.abs(x + wob - cx * (1 - .4 * t) - lean * t ** 2)
        fl = np.maximum(fl, np.clip(1 - d / (prof + 1e-3), 0, 1) * (t < 1))
    fl *= ss(0, .05, y)
    c = mix(flat("#5A22C8", (ny, n)), rgb("#B07CFF"), ss(.05, .55, fl))
    save("EnvFlame", "BaseColor", mix(c, rgb("#FFF0FF"), ss(.30, .95, fl) * (1 - .75 * y)), ss(0.0, .55, fl))
    n = 1024                                    # bulut denizi (uzak, isiksiz)
    f = norm01(noise(n, 911, 2.4, 2, 60) + 0.35 * np.abs(noise(n, 912, 2.0, 4, 80)))
    lit = norm01(f - np.roll(blur(f, 6), (10, 10), (0, 1))) * .5 + f * .5
    c = mix(flat("#5F5385", (n, n)), rgb("#9487BC"), ss(0.0, 1.0, lit))
    save("EnvCloudSea", "BaseColor", mix(c, rgb("#BDB0DC"), .4 * ss(.7, 1, lit)))


def tex_macro(layout_path):
    """Oda zemin makrosu (2048; levha basina ton derzde keskin kalsin): R islaklik, G kir/genis AO (1 temiz), B ton. UV1 = floor.uvRect alani."""
    layout = ec.read_json(layout_path)
    scene = layout["scene"]
    fl = layout["floor"]
    x0, z0, x1, z1 = fl["uvRect"]
    n = 2048
    u, v = grid(n)
    x, z = x0 + u * (x1 - x0), z0 + v * (z1 - z0)
    seed = int(layout["seed"]) * 13
    a = noise(n, seed + 1, 2.1, 2, 60)
    b = noise(n, seed + 2, 1.7, 5, 120)
    wet = 0.55 * a + 0.25 * b
    for p in fl.get("puddles", []):
        d = np.sqrt(((x - p["pos"][0]) / p["size"][0]) ** 2 + ((z - p["pos"][1]) / p["size"][1]) ** 2)
        wet += p.get("amount", 1.6) * np.exp(-d * d * 1.6)
    wet = ss(0.25, 1.5, wet)
    border = np.full((n, n), 99.0, F)
    for (ax, az), (bx, bz) in fl["edges"]:
        ux, uz = bx - ax, bz - az
        t = np.clip(((x - ax) * ux + (z - az) * uz) / (ux * ux + uz * uz), 0, 1)
        border = np.minimum(border, np.sqrt((x - ax - t * ux) ** 2 + (z - az - t * uz) ** 2))
    grime = ss(0.0, 2.2, border + 0.35 * b)
    for o in fl.get("contacts", []):
        d = np.sqrt((x - o["pos"][0]) ** 2 + (z - o["pos"][1]) ** 2) / o["radius"]
        grime *= 1 - 0.75 * np.exp(-np.maximum(d - 0.75, 0) ** 2 * 6)
    tone = norm01(noise(n, seed + 3, 2.0, 1, 24))
    wet *= ss(0.0, 0.9, border)
    path = "%s/%s" % (os.path.dirname(os.path.abspath(layout_path)), layout["floor"]["macro"])
    os.makedirs(os.path.dirname(path), exist_ok=True)
    slab = Image.new("F", (n, n), 0.0)
    ds = ImageDraw.Draw(slab)
    for c in es.cells(layout):
        ds.polygon([((p[0] - x0) / (x1 - x0) * n, (1 - (p[1] - z0) / (z1 - z0)) * n) for p in c["poly"]], fill=c["tone"])
    slab_tone = ndi.gaussian_filter(np.asarray(slab, F), 0.6) * (0.26 if fl.get("calm") else 0.12)
    tone_b = np.clip(0.2 + 0.6 * tone + slab_tone, 0.04, 0.86)
    arr = np.stack([wet, 0.12 + 0.88 * grime, tone_b], -1)
    Image.fromarray((np.clip(arr, 0, 1) * 255 + .5).astype(np.uint8)).save(path, compress_level=9)
    print("  " + os.path.basename(path))


def tex_channels(layout_path):
    """Tempo Kanallari haritasi: R mesafe (cizgi disina yayilir), G kakma ortusu, B yakinlik (0.6 m), A kol kimligi."""
    layout = ec.read_json(layout_path)
    fl = layout["floor"]
    info = fl.get("channels")
    if not info:
        return
    x0, z0, x1, z1 = fl["uvRect"]
    strokes = ch.strokes(ch.build(layout))
    pts, val, half, cid = [], [], [], []
    for st in strokes:
        P = st["pts"]
        for k in range(len(P) - 1):
            L = math.dist(P[k], P[k + 1])
            m = max(1, int(L / 0.01))
            t = (np.arange(m + (k == len(P) - 2)) / m)[:, None]
            pts.append(np.array(P[k]) * (1 - t) + np.array(P[k + 1]) * t)
            val.append((st["values"][k] * (1 - t) + st["values"][k + 1] * t)[:, 0])
            half.append((st["half"][k] * (1 - t) + st["half"][k + 1] * t)[:, 0])
            cid.append(np.full(len(t), st["id"]))
    pts, val, half, cid = np.concatenate(pts), np.concatenate(val), np.concatenate(half), np.concatenate(cid)
    tree = cKDTree(pts)
    n = 2048
    u, v = grid(n)
    q = np.stack([(x0 + u * (x1 - x0)).ravel(), (z0 + v * (z1 - z0)).ravel()], 1).astype(np.float64)
    d, i = tree.query(q, k=24, workers=8)
    px = max((x1 - x0), (z1 - z0)) / n
    cover = np.clip((half[i] - d) / px + 0.5, 0, 1).max(1)
    near = i[:, 0]
    out = np.stack([val[near], cover, np.clip(1 - np.maximum(d[:, 0] - half[near], 0) / 0.6, 0, 1), cid[near]], 1)
    arr = (np.clip(out.reshape(n, n, 4), 0, 1) * 255 + .5).astype(np.uint8)
    base = os.path.dirname(os.path.abspath(layout_path))
    big = Image.fromarray(arr)
    big.save(base + "/" + info["texture"], compress_level=9)
    # kucultme: R ve A en yakin, G ve B alan ortalamasi (dort kanal ayri; on carpma yok)
    a = arr.astype(F).reshape(n // 2, 2, n // 2, 2, 4)
    small = a.mean((1, 3))
    near_px = a[:, 0, :, 0]
    small[..., 0], small[..., 3] = near_px[..., 0], near_px[..., 3]
    Image.fromarray((small + .5).astype(np.uint8)).save(base + "/" + info["textureSmall"], compress_level=9)
    print("  " + os.path.basename(info["texture"]) + " + 1024")


def tex_floordecal():
    """Yassi zemin cikartmalari: iki asinmis arma, iki catlak agi. Koyu tonlar; parlak ya da kirmizi yok."""
    n, sc = 1024, 2
    N = n * sc
    rng = np.random.default_rng(1201)
    crack = Image.new("L", (N, N), 0)
    dc = ImageDraw.Draw(crack)

    def branch(p, ang, length, w, cell, depth=0):
        x0, y0, s = cell
        base = ang
        run = 0.0
        while run < length and w > 1.2:
            st = s * rng.uniform(.018, .05)
            ang = base + (ang - base) * .4 + rng.normal(0, .55)
            q = (p[0] + math.cos(ang) * st, p[1] + math.sin(ang) * st)
            if not (x0 + s * .04 < q[0] < x0 + s * .96 and y0 + s * .04 < q[1] < y0 + s * .96):
                break
            dc.line([p, q], fill=255, width=max(1, int(w)))
            run += st
            w *= .955
            p = q
            if depth < 3 and rng.random() < .24:
                branch(p, ang + rng.choice((-1, 1)) * rng.uniform(.5, 1.2), (length - run) * .6, w * .75, cell, depth + 1)
    for name in ("crack0", "crack1"):
        u0, v0, u1, v1 = ec.DECAL_CELLS[name]
        cell = (u0 * N, (1 - v1) * N, (u1 - u0) * N)
        c = (cell[0] + cell[2] * .5, cell[1] + cell[2] * .5)
        for k in range(4 if name == "crack0" else 3):
            branch(c, k * 6.28 / (4 if name == "crack0" else 3) + rng.uniform(-.4, .4), cell[2] * .62, sc * 4.2, cell)
    cr = np.asarray(crack.resize((n, n), Image.LANCZOS), F) / 255
    u, v = grid(n)
    alpha, bronze = cr.copy(), np.zeros((n, n), F)
    wear, fine = noise(n, 1211, 1.8, 3, 60), noise(n, 1212, 1.3, 20, 200)
    for name, keep in (("crest0", 1.0), ("crest1", .35)):
        u0, v0, u1, v1 = ec.DECAL_CELLS[name]
        x, y = ((u - u0) / (u1 - u0) - .5) * 2, ((v - v0) / (v1 - v0) - .5) * 2
        inside = (np.abs(x) < 1) & (np.abs(y) < 1)
        r, a = np.sqrt(x * x + y * y), np.arctan2(y, x)
        shape = np.maximum.reduce([
            ss(.022, .014, np.abs(r - .86)), ss(.011, .006, np.abs(r - .78)),
            ss(1.02, .97, star4(x, y, .70, .70, .50)) * (1 - ss(1.0, .95, star4(x, y, .42, .42, .52))),
            ss(1.02, .94, star4((x + y) * .707, (x - y) * .707, .40, .40, .45)),
            ss(.020, .012, np.abs(r - .50)) * (np.abs(np.sin(2 * a)) > .35),
            ss(.03, .02, np.abs(np.mod(a, math.pi / 8) - math.pi / 16) * r) * (r > .79) * (r < .85)])
        lost = wear * .75 + fine * .45 + (0 if keep == 1.0 else (x * .9 - y * .5) * 1.5)
        shape = shape * ss(.95, .55, lost) * inside
        alpha = np.maximum(alpha, shape)
        bronze = np.maximum(bronze, shape)
    tone = norm01(noise(n, 1213, 2.0, 2, 60))
    base = mix(flat("#0F0D12", (n, n)), rgb("#17141A"), tone)
    metal = mix(flat("#3F382C", (n, n)), rgb("#5C5039"), norm01(fine + wear))
    base = mix(base, metal, (bronze > .02).astype(F))
    h = bronze * 0.0016 - cr * 0.004 + fine * 0.0001
    save_set("EnvFloorDecal", base, h, 1.8, bronze * .55, 1 - .4 * cr, norm01(h),
             np.clip(.30 + .16 * bronze, 0, 1), wrap=False, alpha=np.clip(alpha, 0, 1))


def tex_foreground():
    """On plan atlasi (tek malzeme): koyu sarap yaprak, koyu tas, koyu kristal. Isima yalniz kristal yuz kenarinda."""
    n = 1024
    fol = np.asarray(Image.open("%s/T_EnvFoliage_BaseColor.png" % ec.TEX_DIR).convert("RGBA"), F) / 255
    out = np.zeros((n, n, 4), F)
    out[..., 3] = 1
    emis = np.zeros((n, n, 3), F)
    top = fol[:n // 2].copy()                       # sol: dort tek yaprak, sag: demet
    top[:, :n // 2] = fol[n // 2:, n // 2:]
    top[..., :3] *= np.array([.64, .22, .86], F)    # daha koyu sarap; yesil kisilir ki kahverengiye kaymasin
    out[:n // 2] = top
    st = np.asarray(Image.open("%s/T_EnvStone_BaseColor.png" % ec.TEX_DIR).convert("RGB").resize((n // 2, n // 2), Image.LANCZOS), F) / 255
    out[n // 2:, :n // 2, :3] = st * .42
    m = n // 2
    uu = np.linspace(0, 1, m, dtype=F)[None].repeat(m, 0)
    vv = np.linspace(1, 0, m, dtype=F)[:, None].repeat(m, 1)
    facet = norm01(chisel(m, 24, 1301, 1.0, .4, None, 16))
    out[n // 2:, n // 2:, :3] = mix(flat("#140C28", (m, m)), rgb("#2C1B52"), facet * (.35 + .65 * (1 - vv)))
    edge = np.exp(-np.minimum(uu, 1 - uu) / .035) * (.35 + .65 * (1 - vv))
    emis[n // 2:, n // 2:] = edge[..., None] * rgb("#7A45E0")
    save("EnvForeground", "BaseColor", out)
    save("EnvForeground", "Emission", emis)


ALL = {"floor": tex_floor, "masonry": tex_masonry, "stone": tex_stone, "rock": tex_rock, "trim": tex_trim, "metal": tex_metal,
       "gold": tex_gold, "bark": tex_bark, "crystal": tex_crystal, "banner": tex_banner, "foliage": tex_foliage,
       "cards": tex_cards, "floordecal": tex_floordecal, "foreground": tex_foreground}


def main():
    args = sys.argv[1:]
    if args[:1] == ["--macro"]:
        for s in args[1:]:
            tex_macro(s)
            tex_channels(s)
        return
    for name in (args or ALL):
        print(name, flush=True)
        ALL[name]()


if __name__ == "__main__":
    main()
