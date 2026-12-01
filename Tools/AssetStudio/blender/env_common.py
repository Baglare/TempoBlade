"""Environment Factory ortak sabitleri: yollar, trim sheet satirlari, malzeme tablosu.

Hem sistem Python'u (doku, yerlesim) hem Blender (kit, onizleme) kullanir; bpy ve numpy gerektirmez.
Uzay: sahne uzayi (x sag, y yukari, z kameradan uzaga). Blender karsiligi (x, z, y).
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
STUDIO = os.path.dirname(HERE)
REPO = os.path.dirname(os.path.dirname(STUDIO)).replace("\\", "/")
WORK = os.environ.get("TB_ENV_WORK", "D:/TempoBladeStudio/work/environment")
KIT = "astral_gothic"
LIVE_DIR = REPO + "/Assets/_Project/Art/Generated/Environment/" + KIT
# Toplu surum: uretim once TB_ENV_KIT_DIR altindaki kopyada yapilir, sonra env_factory release ile tasinir.
KIT_DIR = os.environ.get("TB_ENV_KIT_DIR", LIVE_DIR).replace("\\", "/")
TEX_DIR = KIT_DIR + "/Textures"
FBX_DIR = KIT_DIR + "/Models"
SPEC_DIR = STUDIO.replace("\\", "/") + "/specs/environments"
PREVIEW_DIR = REPO + "/Docs/AssetStudio/onizleme/cevre"
KIT_BLEND = WORK + "/" + KIT + ".blend"

ELEVATION = math.radians(35.0)

# Trim sheet: 2048 px = 4 m. Her satir (v0, v1) metre, alttan yukari. U yonu 4 m'de doser.
TRIM_SIZE = 4.0
TRIM_ROWS = {
    "roll": (0.00, 0.25),
    "cove": (0.25, 0.50),
    "goldbar": (0.50, 0.75),
    "dentil": (0.75, 1.00),
    "quatre": (1.00, 1.50),
    "star": (1.50, 2.00),
    "tracery": (2.00, 3.00),
    "panel": (3.00, 4.00),
}

# Yaprak atlasi kareleri (u0, v0, u1, v1)
LEAF_CELLS = {
    "sprayA": (0.0, 0.5, 0.5, 1.0),
    "sprayB": (0.5, 0.5, 1.0, 1.0),
    "carpet": (0.0, 0.0, 0.5, 0.5),
    "leaf0": (0.5, 0.25, 0.75, 0.5),
    "leaf1": (0.75, 0.25, 1.0, 0.5),
    "leaf2": (0.5, 0.0, 0.75, 0.25),
    "leaf3": (0.75, 0.0, 1.0, 0.25),
}

# Zemin cikartma atlasi ve on plan atlasi kareleri (u0, v0, u1, v1)
DECAL_CELLS = {"crest0": (0.0, 0.5, 0.5, 1.0), "crest1": (0.5, 0.5, 1.0, 1.0),
               "crack0": (0.0, 0.0, 0.5, 0.5), "crack1": (0.5, 0.0, 1.0, 0.5)}
FORE_CELLS = {"leaf0": (0.0, 0.75, 0.25, 1.0), "leaf1": (0.25, 0.75, 0.5, 1.0),
              "leaf2": (0.0, 0.5, 0.25, 0.75), "leaf3": (0.25, 0.5, 0.5, 0.75), "spray": (0.5, 0.5, 1.0, 1.0),
              "stone": (0.01, 0.01, 0.49, 0.49), "crystal": (0.51, 0.01, 0.99, 0.49)}
FIT_DISTANCE = 6.0          # on plan parcalari kameranin bu kadar onune baglanir (m)

VIOLET = "#8B5CF6"
CYAN = "#22D3EE"


def _m(slot, shader, tex, params, tile=None, px=None, emission=False, mra=True, normal=True):
    rec = {"slot": slot, "shader": shader, "textures": {}, "params": dict(params)}
    if tex:
        rec["textures"]["baseColor"] = "Textures/T_%s_BaseColor.png" % tex
        if normal:
            rec["textures"]["normal"] = "Textures/T_%s_Normal.png" % tex
        if mra:
            rec["textures"]["mra"] = "Textures/T_%s_MRA.png" % tex
        if emission:
            rec["textures"]["emission"] = "Textures/T_%s_Emission.png" % tex
    if tile:
        rec["tileMeters"] = tile
        rec["texelsPerMeter"] = px / tile
    return rec


_LIT = {"baseColor": "#FFFFFF", "metallic": 1, "smoothness": 1, "normalStrength": 1.0, "tiling": 1}


def _lit(**kw):
    d = dict(_LIT)
    d.update(kw)
    return d


# metallic/smoothness = 1: deger MRA dokusundan gelir (carpan). UV'ler dosemeyi zaten icerir (tiling = 1).
MATERIALS = [
    _m("EnvFloor", "floor", "EnvFloor", _lit(rim=0.0, wetSmoothness=0.93, damp=0.25, wetF0=0.07, wetDarken=0.82, macroUv=1), 4.0, 2048),
    _m("EnvMasonry", "surface", "EnvMasonry", _lit(rim=0.25), 4.0, 2048),
    _m("EnvStone", "surface", "EnvStone", _lit(rim=0.25), 2.0, 1024),
    _m("EnvRock", "surface", "EnvRock", _lit(rim=0.35, emissionColor=VIOLET, emissionStrength=2.2), 4.0, 1024,
       emission=True),
    _m("EnvTrim", "surface", "EnvTrim", _lit(rim=0.25, emissionColor="#FFFFFF", emissionStrength=2.0), 4.0, 2048,
       emission=True),
    _m("EnvMetal", "surface", "EnvMetal", _lit(rim=0.3), 2.0, 1024),
    _m("EnvGold", "surface", "EnvGold", _lit(rim=0.0), 2.0, 1024),
    _m("EnvInlay", "surface", "EnvGold", _lit(rim=0.0, emissionColor=VIOLET, emissionStrength=0.0,
       tierEmission=[0.0, 0.1, 0.2, 0.32], tempoChannel=2), 2.0, 1024),
    _m("EnvBanner", "cloth", "EnvBanner", _lit(metallic=0, rim=0.2, doubleSided=True, windStrength=0.12)),
    _m("EnvBark", "surface", "EnvBark", _lit(metallic=0, rim=0.25), 2.0, 1024),
    _m("EnvFoliage", "foliage", "EnvFoliage", _lit(metallic=0, normalStrength=0.8, rim=0.1, alphaCutoff=0.45,
       doubleSided=True, windStrength=0.05, translucency=0.5)),
    _m("EnvCrystal", "crystal", "EnvCrystal", _lit(metallic=0, normalStrength=0.7, rim=1.0, emissionColor="#FFFFFF",
       emissionStrength=4.2), emission=True),
    _m("EnvGlowViolet", "crystal", None, {"baseColor": VIOLET, "metallic": 0, "smoothness": 0.3,
       "emissionColor": "#9B6CFF", "emissionStrength": 6.0, "rim": 0}),
    _m("EnvGlowCyan", "crystal", None, {"baseColor": CYAN, "metallic": 0, "smoothness": 0.3,
       "emissionColor": CYAN, "emissionStrength": 3.0, "rim": 0}),
    _m("EnvGlowAmber", "crystal", None, {"baseColor": "#C88A3C", "metallic": 0, "smoothness": 0.3,
       "emissionColor": "#FFB45A", "emissionStrength": 4.0, "rim": 0}),
    _m("EnvCrack", "crystal", None, {"baseColor": "#0C0A12", "metallic": 0, "smoothness": 0.4,
       "emissionColor": "#A070FF", "emissionStrength": 0.0, "rim": 0, "tierEmission": [0.0, 0.0, 0.3, 2.5]}),
    _m("EnvFloorDecal", "surface", "EnvFloorDecal", _lit(rim=0.0, alphaCutoff=0.5)),
    _m("EnvForeground", "foreground", "EnvForeground", {"baseColor": "#FFFFFF", "alphaCutoff": 0.45,
       "rimColor": "#5A3D9C", "emissionStrength": 2.2}, emission=True, mra=False, normal=False),
    _m("EnvFlame", "fog", "EnvFlame", {"baseColor": "#FFFFFF", "blend": "additive", "emissionStrength": 2.5,
       "doubleSided": True, "flicker": 0.25}, mra=False, normal=False),
    _m("EnvMist", "fog", "EnvMist", {"baseColor": "#FFFFFF", "blend": "alpha", "softDepth": 1.5, "scroll": 0.01},
       mra=False, normal=False),
    _m("EnvShaft", "fog", "EnvShaft", {"baseColor": "#FFFFFF", "blend": "additive", "softDepth": 1.0},
       mra=False, normal=False),
    _m("EnvSky", "skycard", "EnvCloudSea", {"baseColor": "#FFFFFF", "emissionStrength": 1.0, "unlit": True,
       "scroll": 0.004}, mra=False, normal=False),
]


for _rec in MATERIALS:
    if _rec["slot"] == "EnvFloor":
        _rec["textures"]["channels"] = "Textures/T_astral_slice_Channels.png"


def write_json(path, data):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=1)
        fh.write("\n")


def read_json(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
