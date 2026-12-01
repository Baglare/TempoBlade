#!/usr/bin/env python3
"""TempoBlade Asset Studio - referans gorselden siluet cikarma (Blender DISINDA calisir; numpy + Pillow).

Girdi:  specs/weapons/silhouettes/<ad>.ref.json  (tb.silhouette.ref/1)
Cikti:  specs/weapons/silhouettes/<ad>.json      (tb.silhouette/1; depoda durur, uretim bunu okur)

Yontem: zemin rengi kenar piksellerinin medyanidir; farki esigi asan pikseller maske olur, kapama (closing) ve
delik doldurma ile silahin ic karanligi maskeye katilir (referansta siluet cizgisi kapali oldugu icin calisir).
Altin pikseller (halka, filigran) bicak profilinden dislanir. Her satirda eksene en yakin dolu aralik bicagin sol ve
sag kenaridir; "envelope" fay bosluklarinda daralan satirlari atar. Profil Ramer-Douglas-Peucker ile sadelesir.
Birim: bicak boyu = 1, x = 0 silah ekseni, z = 0 bicak dibi, z = 1 uc; +x sag (goruntunun sagi; "flipX" ters cevirir).

Kullanim:
  py -3 weapon_silhouette.py <ad.ref.json> [...] [--debug KLASOR]
"""
import glob
import hashlib
import json
import os
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))


def rdp(points, eps):
    """Ramer-Douglas-Peucker (yinelemesiz)."""
    pts = np.asarray(points, dtype=float)
    if len(pts) < 3:
        return pts
    keep = np.zeros(len(pts), dtype=bool)
    keep[0] = keep[-1] = True
    stack = [(0, len(pts) - 1)]
    while stack:
        a, b = stack.pop()
        if b - a < 2:
            continue
        d = pts[b] - pts[a]
        n = np.hypot(*d)
        seg = pts[a + 1:b] - pts[a]
        dist = np.abs(seg[:, 0] * d[1] - seg[:, 1] * d[0]) / n if n > 1e-12 else np.hypot(seg[:, 0], seg[:, 1])
        i = int(np.argmax(dist))
        if dist[i] > eps:
            m = a + 1 + i
            keep[m] = True
            stack += [(a, m), (m, b)]
    return pts[keep]


def build_mask(img, threshold, close):
    a = np.asarray(img).astype(np.int16)
    edge = np.concatenate([a[:6].reshape(-1, 3), a[-6:].reshape(-1, 3), a[:, :6].reshape(-1, 3), a[:, -6:].reshape(-1, 3)])
    bg = np.median(edge, axis=0)
    m = Image.fromarray(((np.abs(a - bg).max(axis=2) > threshold) * 255).astype(np.uint8))
    if close:
        m = m.filter(ImageFilter.MaxFilter(2 * close + 1)).filter(ImageFilter.MinFilter(2 * close + 1))
    # delik doldurma: disaridan sel doldur, kalan her sey siluettir
    pad = Image.new("L", (m.width + 2, m.height + 2), 0)
    pad.paste(m, (1, 1))
    flood = pad.copy()
    ImageDraw.floodfill(flood, (0, 0), 128)
    filled = flood.point(lambda v: 0 if v == 128 else 255).crop((1, 1, m.width + 1, m.height + 1))
    return np.asarray(ImageChops.lighter(m, filled)) > 127, bg


def row_run(row, axis, max_gap):
    """Satirda eksene en yakin dolu aralik [x0, x1); eksenden max_gap pikselden uzaksa None."""
    idx = np.flatnonzero(row)
    if not len(idx):
        return None
    splits = np.flatnonzero(np.diff(idx) > 1)
    starts = np.r_[idx[0], idx[splits + 1]]
    ends = np.r_[idx[splits], idx[-1]] + 1
    dist = np.maximum(0, np.maximum(starts - axis, axis - ends))
    k = int(np.argmin(dist))
    return (int(starts[k]), int(ends[k])) if dist[k] <= max_gap else None


def extract(ref, debug_dir=None, name="silhouette"):
    path = ref["image"] if os.path.isabs(ref["image"]) else os.path.join(REPO, ref["image"])
    with open(path, "rb") as fh:
        sha = hashlib.sha256(fh.read()).hexdigest()
    x0, y0, x1, y1 = ref["crop"]
    img = Image.open(path).convert("RGB").crop((x0, y0, x1, y1))
    mask, bg = build_mask(img, ref.get("threshold", 14), ref.get("close", 2))
    a = np.asarray(img).astype(np.int16)
    gold = (a[..., 0] - a[..., 2] > 18) & (a[..., 0] > 70)      # pirinc/altin: kirmizi > mavi
    blade = mask & ~gold if ref.get("excludeGold", True) else mask
    axis = ref["axisX"] - x0
    tip_row, base_row = ref["tipY"] - y0, ref["baseY"] - y0
    length = float(base_row - tip_row)
    rows, left, right = [], [], []
    for y in range(max(0, tip_row), base_row + 1):
        run = row_run(blade[y], axis, ref.get("maxGap", 40))
        if run is None:
            continue
        rows.append((base_row - y) / length)
        left.append((run[0] - axis) / length)
        right.append((run[1] - axis) / length)
    rows, left, right = np.array(rows[::-1]), np.array(left[::-1]), np.array(right[::-1])
    if len(rows) < 20:
        raise SystemExit("siluet bulunamadi: crop/axisX/tipY/baseY/threshold degerlerini denetle")
    if ref.get("envelope"):
        # fay boslugunda bicak daralir: yerel en genis degere gore daralan satirlar atilir
        win = int(ref.get("envelopeWindow", 0.09) * length)
        width = right - left
        tip_zone = rows > 1.0 - ref.get("tipZone", 0.16)
        drop = np.zeros(len(rows), dtype=bool)
        for i in range(len(rows)):
            lo, hi = max(0, i - win), min(len(rows), i + win)
            drop[i] = not tip_zone[i] and width[i] < ref["envelope"] * width[lo:hi].max()
        rows, left, right = rows[~drop], left[~drop], right[~drop]
    if ref.get("flipX"):
        left, right = -right, -left
    eps = ref.get("simplify", 0.0022)
    R = rdp(np.column_stack([rows, right]), eps)
    L = rdp(np.column_stack([rows, left]), eps)
    out = {
        "schema": "tb.silhouette/1", "name": name,
        "source": {"image": ref["image"], "sha256": sha, "crop": ref["crop"], "axisX": ref["axisX"],
                   "tipY": ref["tipY"], "baseY": ref["baseY"]},
        "background": [int(v) for v in bg],
        "tipX": round(float((left[-1] + right[-1]) / 2), 5),
        "maxWidth": round(float((right - left).max()), 5),
        "right": [[round(float(t), 5), round(float(x), 5)] for t, x in R],
        "left": [[round(float(t), 5), round(float(x), 5)] for t, x in L],
    }
    if debug_dir:
        os.makedirs(debug_dir, exist_ok=True)
        vis = Image.blend(img, Image.merge("RGB", [Image.fromarray((mask * 255).astype(np.uint8))] * 3), 0.25)
        d = ImageDraw.Draw(vis)
        s = -1 if ref.get("flipX") else 1
        for keys, col in ((out["right"], (80, 255, 160)), (out["left"], (255, 200, 60))):
            pl = [(axis + s * x * length, base_row - t * length) for t, x in keys]
            d.line(pl, fill=col, width=1)
            for p in pl:
                d.ellipse([p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2], outline=col)
        vis.save(os.path.join(debug_dir, name + "_siluet_cikarim.png"))
    return out


def run_file(path, debug_dir=None):
    with open(path, encoding="utf-8") as fh:
        ref = json.load(fh)
    name = os.path.basename(path).replace(".ref.json", "")
    out = extract(ref, debug_dir, name)
    dst = os.path.join(os.path.dirname(os.path.abspath(path)), name + ".json")
    with open(dst, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(out, fh, ensure_ascii=False)
        fh.write("\n")
    return dst, out


def main():
    args = sys.argv[1:]
    debug = None
    if "--debug" in args:
        i = args.index("--debug")
        debug = args[i + 1]
        del args[i:i + 2]
    for pattern in args:
        for p in sorted(glob.glob(pattern)) or [pattern]:
            dst, out = run_file(p, debug)
            print("%s  sag %d, sol %d nokta, en genis %.4f" % (dst, len(out["right"]), len(out["left"]), out["maxWidth"]))


if __name__ == "__main__":
    main()
