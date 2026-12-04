"""Hat 2D: baglamsal savunma (karsilama) tariflerini her silahin genel Parry tarifinden uretir.

Kullanim (depo kokunden):  py -3 Tools/AssetStudio/defense_specs.py [--weapons Sword,Katana] [--check]
Cikti: Tools/AssetStudio/specs/stances/Hero_<Silah>_<Hareket>.json  (tb.stance/1, kind "parry", spec.defenseMove)

Klasik karsilama (kullanici karari 2026-12-04). Klip, genel Parry klibinin temas anindan (startFrom) baslar: tusa
basildiginda genel Parry oynar, Parry TUTTUGU an bu klip devralir. Karsilama bolumu activeEnd'e kadardir; oyunda bu
bolum bir sonraki savunmanin yasal oldugu ana kadar biter (surucu gerekirse hizlandirir), sonrasi durusa donus.
Yonler karakter uzayinda: grip [sag, ileri, yukari] m, az (+ sag), el (+ yukari). Saldirinin "sagdan sola"si
saldiranin sagidir: bicak kahramanin SOLUNDAN gelir.
Uretim deterministiktir; duzeltme buraya islenir, JSON elle duzeltilmez.
"""
import argparse
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
STANCES = os.path.join(HERE, "specs", "stances")
WEAPONS = ["Sword", "Katana", "Greatsword", "Spear", "Scythe", "WarHammer", "DualBlades", "DualSwords", "DemonHand"]
MOVES = ["Parry_RTL", "Parry_LTR", "Parry_Thrust", "Parry_Overhead", "Parry_Heavy", "BloodAccept_Slam"]

# Genel Parry klibinde temas ani (contactAt 0,28 x 0,55 sn): karsilama klibi buradan devralir.
CONTACT_AT = 0.154

LENGTH = {"Parry_Heavy": 0.5, "BloodAccept_Slam": 0.55}
ACTIVE_END = {"Parry_Heavy": 0.6, "BloodAccept_Slam": 0.62, "Parry_Overhead": 0.65}

IDENTITY = {
    "Parry_RTL": "Soldan gelen kesigi sol yanda dik bicakla tutar, darbeyle saga esner, bicagi disa ve asagi savurur.",
    "Parry_LTR": "Sagdan gelen kesigi sag yanda tutar, sola esner, bicagi disa ve asagi savurur (RTL'nin aynasi).",
    "Parry_Thrust": "Saplamayi bicagi onunde sagdan sola supurerek yana siyirir; govde ters yone kayar.",
    "Parry_Overhead": "Yukaridan inisi basin ustunde yatay bicakla karsilar, dizler kirilir, bicagi yukari ve yana iter.",
    "Parry_Heavy": "Agir savurusu onde capraz bicakla karsilar, geri itilir (arka ayak surtunur), sonra one iter.",
    "BloodAccept_Slam": "Kanli Kabul: darbeyi savunmadan govdeye alir; silah kolu acilir, dizler coker, emilen gucle dogrulur.",
}


def load(name):
    with open(os.path.join(STANCES, name + ".json"), encoding="utf-8") as f:
        return json.load(f)


def key(at, grip, az, el, wp=0.3, flow=0.0, **extra):
    k = {"at": at, "grip": [round(v, 3) for v in grip], "az": az, "el": el, "wp": wp, "flow": flow}
    k.update(extra)
    return k


def mirror_key(k):
    """Sag-sol aynasi: x ve azimut isaret degistirir."""
    if k.get("free"):
        return dict(k)
    m = dict(k)
    m["grip"] = [-k["grip"][0], k["grip"][1], k["grip"][2]]
    m["az"] = -k["az"]
    return m


def mirror_layer(l):
    m = copy.deepcopy(l)
    if "chest" in m:
        m["chest"] = [-m["chest"][0], -m["chest"][1], m["chest"][2]]
    if "hipRot" in m:
        m["hipRot"] = [-m["hipRot"][0], -m["hipRot"][1], m["hipRot"][2]]
    if "hips" in m:
        m["hips"] = [-m["hips"][0], m["hips"][1], m["hips"][2]]
    if "head" in m:
        m["head"] = [-m["head"][0], m["head"][1]]
    return m


# Iki elli silahin karsilama yayinin temas pozuna gore olcegi (1 = tam yay).
SOFTEN = {}
# Klip suresi carpani: mizragin uzun sapi destek elini cok yol aldirir; ayni hareket daha cok kareye yayilinca dirsek
# karesi basina daha az doner (oyunda karsilama bolumu yine kural suresine hizlandirilir).
LENGTH_SCALE = {"Spear": 1.5}
# Ilk anahtari 0,2'ye geciktirilen tek elli silahlar (genis boynuz balcak ilk karelerde govdeye giriyordu).
LATE_FIRST = {"DemonHand"}


def blade_plan(move, two):
    """Ana bicagin anahtarlari. two: iki elli tutus (tutus noktasi saga ve biraz yukari kayar)."""
    dx, dz = (0.1, 0.06) if two else (0.0, 0.0)
    g = lambda x, y, z: [x + dx, y, z + dz]
    if two and move == "Parry_RTL":
        # Iki el: genel Parry'nin temas pozu zaten sol capraz (az -56, el 34); oradan yumusak dikelir. Erken ve dik
        # anahtar destek kolunun dirsegini 2. karede 45 derece sicratiyordu.
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.2, [0.06, 0.5, 1.24], -66, 50),                       # sol yanda capraz-dik bicak
            key(0.38, [0.08, 0.44, 1.2], -56, 52, flow=0.4),            # darbe: saga esner
            key(0.58, [0.12, 0.52, 1.1], -80, 18, flow=1.0),            # disa ve asagi savurur
            {"at": 1, "free": True},
        ]
    if two and move == "Parry_Overhead":
        # Iki el: tavan gardi. Bicak basin onunde yataya yakin, iki el sag ust; asili gard iki elde kafaya giriyordu.
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.24, [0.16, 0.42, 1.36], -40, 10),
            key(0.42, [0.16, 0.4, 1.32], -42, 6, flow=0.4),             # darbe: dizler kirilir
            key(0.62, [0.18, 0.46, 1.4], -30, 14, flow=1.0),            # yukari iter
            {"at": 1, "free": True},
        ]
    if move == "Parry_RTL":
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.12, g(-0.16, 0.48, 1.2), -58, 72),                    # sol yanda dik bicak
            key(0.3, g(-0.1, 0.42, 1.18), -44, 76, flow=0.4),           # darbe: saga esner
            key(0.5, g(-0.12, 0.5, 1.0), -92, 10, flow=1.0),            # disa ve asagi savurur
            {"at": 1, "free": True},
        ]
    if move == "Parry_LTR":
        return [mirror_key(k) for k in blade_plan("Parry_RTL", False)] if not two else [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.12, g(0.2, 0.48, 1.2), 58, 72),
            key(0.3, g(0.14, 0.42, 1.18), 44, 76, flow=0.4),
            key(0.5, g(0.22, 0.5, 1.0), 92, 10, flow=1.0),
            {"at": 1, "free": True},
        ]
    if move == "Parry_Thrust":
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.1, g(0.14, 0.56, 1.0), 26, 14),                       # bel hizasinda one uzanir
            key(0.38, g(-0.08, 0.52, 0.98), -48, 10, flow=1.0),         # ucu yana siyirir
            key(0.6, g(0.0, 0.5, 1.04), -30, 24, flow=0.6),
            {"at": 1, "free": True},
        ]
    if move == "Parry_Overhead":
        return [
            {"at": 0, "free": True, "flow": 0.3},
            # Asili gard: el sag yukarida, bicak ucu sola ve hafif asagi. Bilek -70 derece donmeli; genel Parry pozundan
            # 6 karede yetismiyor (cozucu 0,5 m kaciriyordu), yakalama 0,3'te.
            key(0.3, g(0.22, 0.32, 1.4), -60, -14),
            key(0.45, g(0.22, 0.31, 1.36), -62, -16, flow=0.4),         # darbe: dizler kirilir
            key(0.65, g(0.24, 0.36, 1.48), -45, -4, flow=1.0),          # yukari ve yana iter
            {"at": 1, "free": True},
        ]
    if move == "Parry_Heavy":
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.1, g(0.02, 0.42, 1.16), -16, 62),
            key(0.34, g(0.0, 0.32, 1.1), -18, 60, flow=0.5),            # geri itilir
            key(0.6, g(0.06, 0.56, 1.14), 14, 52, flow=1.0),            # one iter
            {"at": 1, "free": True},
        ]
    if move == "BloodAccept_Slam":
        return [
            {"at": 0, "free": True, "flow": 0.3},
            key(0.12, g(0.26, 0.32, 1.0), 44, -12),                     # kol acilir, gogus acik
            key(0.42, g(0.24, 0.3, 0.86), 40, -18, flow=0.5),           # coker
            key(0.72, g(0.2, 0.46, 1.2), 18, 34, flow=1.0),             # emilen gucle dogrulur
            {"at": 1, "free": True},
        ]
    raise ValueError(move)


# Fabrika kabulunu gecemeyen karsilamalar (2026-12-04 deneme kosulari). Tarif yazilmaz, varsa silinir; oyunda bu
# durumlarda genel Parry klibi oynar. Mizrak: uzun sapta destek dirsegi her yayda 35-56 derece sicriyor (yalniz
# yukaridan karsilama geciyor). Cift kilic sagdan sola ve saplama: uzun bicaklar birbirine ve balcaga degiyor.
EXCLUDE = {
    ("Spear", "Parry_RTL"), ("Spear", "Parry_LTR"), ("Spear", "Parry_Thrust"), ("Spear", "Parry_Heavy"),
    ("Spear", "BloodAccept_Slam"), ("DualSwords", "Parry_RTL"), ("DualSwords", "Parry_Thrust"),
}


def late_first(keys, weapon):
    if weapon not in LATE_FIRST:
        return keys
    return [dict(k, at=0.2) if not k.get("free") and 0 < k["at"] < 0.2 else k for k in keys]


def two_hand_plan(move, generic, weapon):
    """Iki el: ilk anahtar en erken 0,2'de (destek kolu temas pozundan yetissin), son kare genel Parry'nin acik durus
    anahtari (serbest donus destek kolunu durusa 5 dereceden yakin getiremiyordu). Omuzda duran silahlar (durusta bicak
    geriye bakar) genel Parry gibi once dikelir, sonra omza iner. Mizrak (uzun sap, destek eli ileride) temas pozundan
    daha az uzaklasir: ayni yay mizrakta destek dirsegini 35-50 derece sicratiyordu."""
    keys = blade_plan(move, True)
    contact = next((k for k in generic["bladeKeys"] if abs(k.get("at", -1) - 0.26) < 1e-6 and "grip" in k), None)
    soften = SOFTEN.get(weapon, 1.0)
    out = []
    for k in keys:
        k = dict(k)
        if not k.get("free"):
            if 0 < k["at"] < 0.2:
                k["at"] = 0.2
            if soften < 1.0 and contact is not None:
                k["grip"] = [round(c + (v - c) * soften, 3) for v, c in zip(k["grip"], contact["grip"])]
                k["az"] = round(contact["az"] + (k["az"] - contact["az"]) * soften, 1)
                k["el"] = round(contact["el"] + (k["el"] - contact["el"]) * soften, 1)
        out.append(k)
    last = generic["bladeKeys"][-1]
    if not last.get("free") and "grip" in last:
        end = {kk: (list(v) if isinstance(v, list) else v) for kk, v in last.items()}
        end["at"] = 1
        out[-1] = end
        if abs(last["az"]) > 120:
            upright = next((k for k in generic["bladeKeys"] if "grip" in k and k.get("el", 0) >= 75 and k["at"] > 0.6), None)
            inner = max(k["at"] for k in out[:-1] if not k.get("free"))
            if upright is not None:
                u = {kk: (list(v) if isinstance(v, list) else v) for kk, v in upright.items()}
                u["at"] = round(max(0.8, inner + 0.15), 3) if inner + 0.15 < 0.95 else 0.9
                out.insert(len(out) - 1, u)
    return out


def layers_plan(move, base_chest):
    """Govde: genel Parry'nin temas pozundan (base_chest) baslar."""
    c0 = list(base_chest)
    if move in ("Parry_RTL", "Parry_LTR"):
        L = [
            {"at": 0, "chest": c0, "hips": [0, 0.04, -0.06]},
            {"at": 0.12, "chest": [-10, -2, 8], "hips": [0.0, 0.04, -0.06], "flow": 0.3},
            {"at": 0.3, "chest": [10, -5, -4], "hips": [0.03, -0.02, -0.07], "hipRot": [6, 0, 0], "flow": 0.5},
            {"at": 0.5, "chest": [-26, 2, 10], "hips": [-0.03, 0.06, -0.06], "hipRot": [-8, 0, 0], "flow": 1.0},
            {"at": 1, "chest": [0, 0, 0], "hips": [0, 0, 0]},
        ]
        return L if move == "Parry_RTL" else [mirror_layer(l) for l in L]
    if move == "Parry_Thrust":
        return [
            {"at": 0, "chest": c0, "hips": [0, 0.04, -0.06]},
            {"at": 0.1, "chest": [8, 0, 8], "hips": [0.02, 0.04, -0.06], "flow": 0.3},
            {"at": 0.38, "chest": [-24, -3, 6], "hips": [0.08, 0.02, -0.06], "hipRot": [10, 0, 0], "flow": 1.0},
            {"at": 0.6, "chest": [-14, 0, 8], "hips": [0.05, 0.03, -0.05], "flow": 0.6},
            {"at": 1, "chest": [0, 0, 0], "hips": [0, 0, 0]},
        ]
    if move == "Parry_Overhead":
        return [
            {"at": 0, "chest": c0, "hips": [0, 0.04, -0.06]},
            {"at": 0.3, "chest": [-6, 0, -4], "hips": [0, 0.0, -0.1], "head": [0, 10], "flow": 0.3},
            {"at": 0.45, "chest": [-6, 0, 2], "hips": [0, -0.02, -0.16], "head": [0, 6], "flow": 0.4},
            {"at": 0.65, "chest": [-18, 2, -6], "hips": [0.02, 0.04, -0.08], "head": [0, 4], "flow": 1.0},
            {"at": 1, "chest": [0, 0, 0], "hips": [0, 0, 0]},
        ]
    if move == "Parry_Heavy":
        return [
            {"at": 0, "chest": c0, "hips": [0, 0.04, -0.06]},
            {"at": 0.1, "chest": [-4, 0, -6], "hips": [0, -0.04, -0.09], "flow": 0.3},
            {"at": 0.34, "chest": [4, 0, -12], "hips": [0, -0.14, -0.12], "flow": 0.5},
            {"at": 0.6, "chest": [-14, 0, 14], "hips": [0, 0.08, -0.07], "flow": 1.0},
            {"at": 1, "chest": [0, 0, 0], "hips": [0, 0, 0]},
        ]
    if move == "BloodAccept_Slam":
        return [
            {"at": 0, "chest": c0, "hips": [0, 0.04, -0.06]},
            {"at": 0.12, "chest": [6, 0, 20], "hips": [0, 0.0, -0.12], "head": [0, -8], "flow": 0.3},
            {"at": 0.42, "chest": [8, 2, 28], "hips": [0, -0.02, -0.18], "head": [0, -10], "flow": 0.5},
            {"at": 0.72, "chest": [-6, 0, -8], "hips": [0, 0.04, -0.04], "head": [0, 6], "flow": 1.0},
            {"at": 1, "chest": [0, 0, 0], "hips": [0, 0, 0]},
        ]
    raise ValueError(move)


def feet_plan(move, generic_feet):
    """Ayaklar genel Parry'nin temas pozunda (sol ayak onde) baslar, durusa doner. Agirda arka ayak surtunur."""
    start = next(f for f in generic_feet if abs(f["at"] - 0.2) < 1e-6)
    idle = generic_feet[0]
    L0, R0 = list(start["L"]), list(start["R"])
    feet = [
        {"at": 0, "L": L0, "R": R0},
        {"at": 0.62, "L": L0, "R": R0},
        {"at": 0.95, "L": list(idle["L"]), "R": list(idle["R"]), "liftL": 0.04},
    ]
    if move == "Parry_Heavy":
        back = [R0[0], R0[1] - 0.12] + R0[2:]
        feet = [
            {"at": 0, "L": L0, "R": R0},
            {"at": 0.3, "L": L0, "R": back, "dragR": True},
            {"at": 0.62, "L": L0, "R": back},
            {"at": 0.95, "L": list(idle["L"]), "R": list(idle["R"]), "liftL": 0.04},
        ]
    return feet


def build(weapon, move):
    g = load("Hero_%s_Parry" % weapon)
    grip = g.get("grip", "oneHand")
    two = grip == "twoHand"
    base_chest = next((l["chest"] for l in g["layers"] if abs(l["at"] - 0.32) < 1e-6), [-12, 0, 6])
    spec = {
        "schema": "tb.stance/1",
        "clip": "Hero_%s_%s" % (weapon, move),
        "kind": "parry",
        "defenseMove": move,
        "activeEnd": ACTIVE_END.get(move, 0.55),
        "layer": g.get("layer", "weaponType"),
        "weaponType": weapon,
        "previewWeaponId": g["previewWeaponId"],
        "grip": grip,
        "timing": {"length": round(LENGTH.get(move, 0.4) * LENGTH_SCALE.get(weapon, 1.0), 3), "fps": 60, "loop": False},
        "donor": dict(g["donor"]),
        "contactAt": 0.02,
        "startFrom": {"clip": "Hero_%s_Parry" % weapon, "at": CONTACT_AT},
        "endAt": {"clip": "Hero_%s_Idle" % weapon, "at": 0},
        "layers": layers_plan(move, base_chest),
        "bladeKeys": two_hand_plan(move, g, weapon) if two else late_first(blade_plan(move, two), weapon),
        "feet": feet_plan(move, g["feet"]),
        "style": dict(g.get("style", {"gaze": 0.85, "refWeight": 0.1})),
        "identity": IDENTITY[move],
    }
    # Temas (anahtar) pozu: ilk serbest olmayan bicak anahtari. Kusursuz Parry karsilamasi kural suresine sigmazsa klip
    # buradan baslar (sure uzatilmaz; yol haritasi 2D karari B).
    spec["keyPose"] = next(k["at"] for k in spec["bladeKeys"] if not k.get("free"))
    if grip == "dual":
        # Cift silah, harekete gore ikinci bicak (deneme kosularinda bicak araligini koruyan duzen):
        #  RTL/LTR: ayni yanda paralel, 0,26 m solda, 0,15 m geride; Overhead: ayna capraz (X);
        #  Kanli Kabul: kollar acik, ayna; Agir ve saplama: ikinci bicak asagida, disa bakan bekleme gardinda
        #  (ayna X'te iki bicak ortada birbirine giriyordu).
        off = []
        for k in spec["bladeKeys"]:
            if k.get("free"):
                off.append(dict(k))
                continue
            o = dict(k)
            x, y, z = k["grip"]
            if move in ("Parry_RTL", "Parry_LTR"):
                sep = 0.34 if weapon == "DualSwords" else 0.26     # cift kilicin uzun bicaklari daha genis aralik ister
                o["grip"] = [round(x - sep, 3), round(y - 0.15, 3), round(z - 0.08, 3)]
            elif move == "Parry_Overhead":
                o["grip"] = [round(-x, 3), round(y - 0.15, 3), round(z - 0.08, 3)]
                o["az"] = -k["az"]
            elif move == "BloodAccept_Slam":
                o["grip"] = [round(min(-x, x) - 0.12, 3), round(y - 0.15, 3), round(z - 0.1, 3)]
                o["az"] = -k["az"]
            else:
                hit = k is spec["bladeKeys"][2]
                if weapon == "DualSwords":
                    # uzun bicak: daha asagida ve disarida (saplama sola siyirirken ana bicak ustunden gecer)
                    o["grip"] = [-0.34, 0.36, 0.82 if hit else 0.86]
                    o["az"], o["el"] = -60, -28
                else:
                    o["grip"] = [-0.3, 0.32, 0.94 if hit else 0.98]
                    o["az"], o["el"] = -40, -16
            off.append(o)
        spec["offKeys"] = off
    return spec


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--weapons", default=",".join(WEAPONS))
    ap.add_argument("--moves", default=",".join(MOVES))
    ap.add_argument("--check", action="store_true", help="yazmaz; diskteki tarifle farki bildirir")
    a = ap.parse_args()
    changed = 0
    for w in [x for x in a.weapons.split(",") if x]:
        for m in [x for x in a.moves.split(",") if x]:
            if (w, m) in EXCLUDE:
                path = os.path.join(STANCES, "Hero_%s_%s.json" % (w, m))
                if os.path.isfile(path):
                    changed += 1
                    if not a.check:
                        os.remove(path)
                    print("SIL  " + os.path.basename(path))
                continue
            spec = build(w, m)
            path = os.path.join(STANCES, spec["clip"] + ".json")
            text = json.dumps(spec, ensure_ascii=False, indent=1) + "\n"
            old = open(path, encoding="utf-8").read() if os.path.isfile(path) else None
            if old != text:
                changed += 1
                if not a.check:
                    with open(path, "w", encoding="utf-8", newline="\n") as f:
                        f.write(text)
            print(("FARK " if old != text else "ayni ") + spec["clip"])
    print("TB_RESULT " + json.dumps({"changed": changed, "check": a.check}))
    return 1 if (a.check and changed) else 0


if __name__ == "__main__":
    sys.exit(main())
