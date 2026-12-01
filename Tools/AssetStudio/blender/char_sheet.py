#!/usr/bin/env python3
"""TempoBlade Character Factory - karsilastirma tabakasi (sistem Python'u + Pillow).

  py -3 char_sheet.py --views <onizleme klasoru> --out <png klasoru> --id <id> [--ref <png> --crops x0,y0,x1,y1;...]

Uretir: <id>_tabaka.png (durumlar, yuz, oyun kamerasi) ve referans verilirse <id>_karsilastirma.png.
Referans goruntu her zaman "REFERANS (konsept)" etiketiyle basilir.
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

BG = (12, 11, 18)


def font(sz):
    try:
        return ImageFont.truetype("arial.ttf", sz)
    except OSError:
        return ImageFont.load_default()


def row(images, h, pad=8, label=None):
    ims = [im.resize((max(1, round(im.width * h / im.height)), h), Image.LANCZOS) for im in images]
    w = sum(i.width for i in ims) + pad * (len(ims) + 1)
    if label:                                         # etiket (ozellikle REFERANS) asla kesilmez
        w = max(w, int(font(17).getlength(label)) + pad * 2)   # textlength
    top = 30 if label else pad
    out = Image.new("RGB", (w, h + top + pad), BG)
    x = pad
    for im in ims:
        out.paste(im.convert("RGB"), (x, top))
        x += im.width + pad
    if label:
        ImageDraw.Draw(out).text((pad, 6), label, fill=(214, 206, 228), font=font(17))
    return out


def stack(rows, path):
    w = max(r.width for r in rows)
    out = Image.new("RGB", (w, sum(r.height for r in rows)), BG)
    y = 0
    for r in rows:
        out.paste(r, (0, y))
        y += r.height
    os.makedirs(os.path.dirname(path), exist_ok=True)
    out.save(path)
    print(path, out.size)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--views", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--id", required=True)
    ap.add_argument("--ref")
    ap.add_argument("--crops", default="")
    ap.add_argument("--height", type=int, default=760)
    a = ap.parse_args()
    states = sorted(d for d in os.listdir(a.views) if os.path.isdir(os.path.join(a.views, d)))

    def load(st, names):
        ps = [os.path.join(a.views, st, n + ".png") for n in names]
        return [Image.open(p) for p in ps if os.path.exists(p)]
    main_state = next((s for s in states if load(s, ["yuz_on"])), states[0])
    states.remove(main_state)
    rows = [row(load(main_state, ["tam_000", "tam_090", "tam_180"]), a.height, label="%s  %s  (Blender, bake'li dokular)" % (a.id, main_state))]
    for k in range(0, len(states), 2):
        pair = states[k:k + 2]
        ims = [im for s in pair for im in load(s, ["tam_000", "tam_090", "tam_180"])]
        rows.append(row(ims, int(a.height * 0.62), label="   |   ".join(pair)))
    face = load(main_state, ["yuz_on", "yuz_3c", "yuz_yan"])
    if face:
        rows.append(row(face, 420, label="yakin"))
    idle = load(main_state, ["bekleme_-30", "bekleme_35", "bekleme_150"])
    if idle:
        rows.append(row(idle, 620, label="savas beklemesi (oyunun bekleme/gard klibi, Blender)"))
    game = load(main_state, ["oyun_30", "oyun_35", "oyun_40", "oyun_45"])
    if game:
        rows.append(row(game, game[0].height, label="oyun kamerasi 30/35/40/45, FOV 24, ~150 px (1:1)"))
        rows.append(row(game, game[0].height * 2, label="ayni kareler x2"))
    stack(rows, os.path.join(a.out, a.id + "_tabaka.png"))
    if a.ref:
        ref = Image.open(a.ref).convert("RGB")
        crops = [tuple(int(v) for v in c.split(",")) for c in a.crops.split(";") if c]
        top = row([ref.crop(c) for c in crops] or [ref], a.height, label="REFERANS (konsept gorseli, motor ciktisi degil)")
        bot = row(load(main_state, ["tam_000", "tam_090", "tam_180"]), a.height, label="URETILEN (Blender, bake'li dokular)  %s %s" % (a.id, main_state))
        stack([top, bot], os.path.join(a.out, a.id + "_karsilastirma.png"))


if __name__ == "__main__":
    main()
