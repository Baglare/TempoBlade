"""Kılıç tempo sayacının sprite katmanlarını üretir (Claude Design 'Meter' bileşeniyle aynı koordinatlar).

Kullanım (proje kökünden):
    py -3 Docs/art/tools/gen_tempo_meter_sprites.py Assets/_Project/Resources/UI/TempoMeter

Koordinatlar 680x220 tasarım alanındadır; çıktı SCALE katı çözünürlükte üretilir.
Tam tuval katmanları sayacın köküne gerilir; küçük katmanlar (fill/health/runes) kendi kutularına oturur.
Beyaz katmanlar Unity'de renklendirilir (tint); renkli katmanlar olduğu gibi kullanılır.
Gereksinim: Pillow.
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
S = 2
W, H = 680 * S, 220 * S

BLACK = (10, 10, 10, 255)
GREY3A = (58, 58, 58, 255)
GREY4A = (74, 74, 74, 255)
FRAME = (20, 20, 20, 255)
TRACK = (26, 26, 26, 255)
WHITE = (255, 255, 255, 255)
CRIMSON = (239, 68, 68, 255)
CRIMSON_DARK = (127, 29, 29, 255)
CYAN = (34, 211, 238, 255)
PURPLE = (139, 92, 246, 255)


def p(points):
    return [(x * S, y * S) for x, y in points]


def canvas():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))


def glow(img, radius, strength=1.0):
    """Katmanın bulanık kopyasını altına ekleyerek parıltı üretir."""
    blur = img.filter(ImageFilter.GaussianBlur(radius * S))
    if strength != 1.0:
        a = blur.getchannel("A").point(lambda v: min(255, int(v * strength)))
        blur.putalpha(a)
    out = Image.alpha_composite(canvas() if blur.size == (W, H) else Image.new("RGBA", blur.size), blur)
    return Image.alpha_composite(out, img)


def save(img, name):
    img.save(os.path.join(OUT, name + ".png"))
    print(name, img.size)


def quad_curve(p0, c, p1, steps=24):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        x = (1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t ** 2 * p1[0]
        y = (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t ** 2 * p1[1]
        pts.append((x, y))
    return pts


# --- base: kabza, topuz, sivri uç, bıçak çerçevesi, can izi -------------------------
img = canvas()
d = ImageDraw.Draw(img)
d.rectangle(p([(144, 14), (156, 54)]), fill=GREY3A)
d.ellipse(p([(141, 5), (159, 23)]), fill=GREY4A, outline=BLACK, width=2 * S)
d.polygon(p([(140, 168), (160, 168), (150, 214)]), fill=GREY4A, outline=BLACK)
d.polygon(p([(205, 80), (625, 80), (660, 107), (625, 134), (205, 134)]), fill=FRAME, outline=GREY3A)
d.line(p([(205, 80), (625, 80), (660, 107), (625, 134), (205, 134), (205, 80)]), fill=GREY3A, width=2 * S)
d.rounded_rectangle(p([(212, 140), (622, 148)]), radius=2 * S, fill=TRACK)
save(img, "base")

# --- madalyon: dolgu, halka, halka parıltısı (beyaz, renklendirilir) ---------------
img = canvas()
ImageDraw.Draw(img).ellipse(p([(88, 46), (212, 170)]), fill=WHITE)
save(img, "medal_fill")
img = canvas()
ImageDraw.Draw(img).ellipse(p([(88, 46), (212, 170)]), outline=WHITE, width=4 * S)
save(img, "medal_ring")
img = canvas()
ImageDraw.Draw(img).ellipse(p([(88, 46), (212, 170)]), outline=WHITE, width=10 * S)
save(img.filter(ImageFilter.GaussianBlur(10 * S)), "medal_glow")

# --- koruma süsü (beyaz, renklendirilir) -------------------------------------------
img = canvas()
pts = (quad_curve((108, 168), (128, 150), (150, 166)) + quad_curve((150, 166), (172, 150), (192, 168))
       + quad_curve((192, 168), (172, 180), (150, 172)) + quad_curve((150, 172), (128, 180), (108, 168)))
ImageDraw.Draw(img).polygon(p(pts), fill=WHITE)
save(img, "guard")

# --- boynuz (renkli, cyan sarmal) ------------------------------------------------
img = canvas()
d = ImageDraw.Draw(img)
horn = quad_curve((114, 72), (78, 42), (98, 0)) + quad_curve((98, 0), (102, 32), (132, 60))
d.polygon(p(horn), fill=CRIMSON_DARK)
d.line(p(horn + [horn[0]]), fill=CRIMSON, width=3 * S)
wrap = canvas()
ImageDraw.Draw(wrap).line(p(quad_curve((100, 8), (116, 20), (104, 30)) + quad_curve((104, 30), (122, 40), (112, 52))),
                          fill=CYAN, width=3 * S)
save(Image.alpha_composite(img, glow(wrap, 3)), "horn")

# --- kırık boynuz kökü + sargı (İnsan rotası) ---------------------------------------
img = canvas()
d = ImageDraw.Draw(img)
d.polygon(p([(112, 70), (104, 52), (110, 48), (114, 40), (120, 46), (126, 60)]), fill=GREY3A, outline=(201, 206, 214, 255))
d.line(p([(112, 70), (104, 52), (110, 48), (114, 40), (120, 46), (126, 60), (112, 70)]), fill=(201, 206, 214, 255), width=2 * S)
d.line(p([(106, 58), (124, 52)]), fill=(217, 210, 192, 255), width=4 * S)
save(img, "stump")

# --- kanat (renkli, kızıl parıltı) --------------------------------------------------
img = canvas()
d = ImageDraw.Draw(img)
wing = [(96, 96), (8, 70), (40, 96), (16, 104), (52, 112), (28, 126), (70, 122), (92, 130)]
d.polygon(p(wing), fill=CRIMSON_DARK)
d.line(p(wing + [wing[0]]), fill=CRIMSON, width=3 * S)
save(glow(img, 4, 0.8), "wing")

# --- şimşek (beyaz, renklendirilir; parıltı içinde) ---------------------------------
img = canvas()
d = ImageDraw.Draw(img)
d.line(p([(104, 62), (132, 76), (120, 86), (162, 70), (192, 94), (232, 84), (262, 102), (300, 86), (340, 106),
          (380, 88), (420, 104), (470, 86), (520, 102), (570, 88), (630, 100)]), fill=WHITE, width=4 * S, joint="curve")
d.line(p([(250, 124), (280, 110), (310, 126), (350, 112)]), fill=WHITE, width=3 * S, joint="curve")
save(glow(img, 4), "bolt")

# --- kızıl damarlar (renkli) --------------------------------------------------------
img = canvas()
d = ImageDraw.Draw(img)
v1 = (quad_curve((190, 132), (230, 144), (270, 128)) + quad_curve((270, 128), (310, 112), (350, 134))
      + quad_curve((350, 134), (390, 150), (430, 124)) + quad_curve((430, 124), (470, 104), (510, 136))
      + quad_curve((510, 136), (560, 150), (610, 124)))
v2 = (quad_curve((200, 82), (260, 70), (320, 86)) + quad_curve((320, 86), (380, 98), (440, 78))
      + quad_curve((440, 78), (520, 62), (610, 90)))
v3 = quad_curve((140, 120), (120, 150), (146, 196))
for v, w in ((v1, 3), (v2, 2.5), (v3, 2.5)):
    d.line(p(v), fill=CRIMSON, width=int(w * S), joint="curve")
save(glow(img, 3), "veins")

# --- küçük katmanlar: dolgu, parıltı, can, rünler -----------------------------------
FW, FH = 410 * S, 42 * S
fill = Image.new("RGBA", (FW, FH), WHITE)
save(fill, "fill_white")


def gradient(stops):
    img = Image.new("RGBA", (FW, FH))
    px = img.load()
    for x in range(FW):
        t = x / (FW - 1)
        for i in range(len(stops) - 1):
            (t0, c0), (t1, c1) = stops[i], stops[i + 1]
            if t0 <= t <= t1:
                k = (t - t0) / (t1 - t0) if t1 > t0 else 0
                col = tuple(int(c0[j] + (c1[j] - c0[j]) * k) for j in range(4))
                break
        for y in range(FH):
            px[x, y] = col
    return img


save(gradient([(0, PURPLE), (1, CYAN)]), "fill_demon_t2")
save(gradient([(0, PURPLE), (0.7, CYAN), (1, CRIMSON)]), "fill_demon_t3")
save(gradient([(0, CYAN), (1, (224, 251, 255, 255))]), "fill_human_t3")

pad = 24 * S
g = Image.new("RGBA", (FW + pad * 2, FH + pad * 2), (0, 0, 0, 0))
ImageDraw.Draw(g).rectangle([pad, pad, pad + FW, pad + FH], fill=WHITE)
save(g.filter(ImageFilter.GaussianBlur(10 * S)), "fill_glow")

save(Image.new("RGBA", (410 * S, 8 * S), WHITE), "health_white")

runes = Image.new("RGBA", (FW, FH), (0, 0, 0, 0))
d = ImageDraw.Draw(runes)
for i in range(10):
    cx = (14 + 12 + i * 40) * S
    cy = FH // 2
    r = 9 * S
    off = ((i % 3) - 1) * 3 * S
    d.line([(cx - r, cy - r + off), (cx + r, cy + r - off)], fill=WHITE, width=4 * S)
    d.line([(cx + r, cy - r - off), (cx - r, cy + r + off)], fill=WHITE, width=4 * S)
save(runes, "runes_white")
