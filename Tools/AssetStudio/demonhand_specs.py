"""Iblis Eli (DemonHand, form silahi) hareket tarifleri: kilicin V2 tariflerinden turetilir (Dalga 2, hat 2D).

Kullanici karari (2026-12-04): silah "Dogum Pencesi", "Onay, hareketleriyle". Iblis Eli kilica yakin tek elli bir
silahtir (PlayerMotion.DemonHand, WeaponComboDefaults: sagdan sola, soldan saga, Slam bitiris). Duruslar kilicinkiyle
ayni govde dilini kullanir; saldirilar kilicin kesiklerinden daha agir kurulur (ritim profili windup x1,16) ve bitiris
yukaridan inis yerine yere cakilan bir Slam'dir. Korunan kok tarifler (specs/moves/Hero_Sword_*.json) okunmaz; kaynak
specs/moves/astral/ ve specs/stances/ altindaki kilic tarifleridir.

    py -3 Tools/AssetStudio/demonhand_specs.py          # yazar
    py -3 Tools/AssetStudio/demonhand_specs.py --check  # yalniz farki bildirir
"""
import argparse
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
STANCES = os.path.join(HERE, "specs", "stances")
MOVES = os.path.join(HERE, "specs", "moves", "astral")
WEAPON_ID = "demonhand_dogum_pencesi"

STANCE_KINDS = ["Idle", "Run", "Sprint", "SprintFast", "Dash", "Hit", "Parry"]


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def swap(o):
    """Kilic adlarini Iblis Eli adlarina cevirir (klip kopruleri dahil)."""
    if isinstance(o, dict):
        return {k: swap(v) for k, v in o.items()}
    if isinstance(o, list):
        return [swap(v) for v in o]
    if isinstance(o, str):
        if o == "Sword":
            return "DemonHand"
        if o == "sword_fay_hatti":
            return WEAPON_ID
        return o.replace("Hero_Sword_", "Hero_DemonHand_")
    return o


def stance(kind):
    s = swap(load(os.path.join(STANCES, "Hero_Sword_%s.json" % kind)))
    s["previewWeaponId"] = WEAPON_ID
    return s


def mechanics(s, step, windup):
    """Oyun tarafinin sayilari (WeaponComboDefaults DemonHand + WeaponArchetypeDefaults; klip hizi bunlara oturur)."""
    m = s["mechanics"]
    m["arcDegrees"] = 90
    m["impactLead"] = 0.12
    m["reach"] = 1.87                      # Dogum Pencesi attackOffset 1,0 + range 0,87
    m["windup"] = round(windup + 0.07, 4)  # kilicta oldugu gibi adim kurulusu + 0,07
    m["impactTime"] = round(m["windup"] + m["active"] / 2, 4)
    m["source"] = "WeaponComboDefaults DemonHand adim %d + WeaponArchetypeDefaults; impactTime = windup + sweepDuration/2 (PlayerCombat)" % step


def slash(direction):
    s = swap(load(os.path.join(MOVES, "Hero_Sword_%s.json" % direction)))
    s["weaponId"] = WEAPON_ID
    t = s["timing"]
    # Ham Baski ritmi: kurulus %16 uzun, toparlanma biraz uzun; etkin evre ayni (vurus penceresi kuraldan gelir).
    t["windup"] = round(t["windup"] * 1.16, 3)
    t["recovery"] = round(t["recovery"] * 1.1, 3)
    # Pence cekisi: etkin evrenin sonunda bilek iceri, el govdeye dogru ceker (kanca kesigi).
    for k in s["bladeKeys"]:
        at = str(k.get("at", ""))
        if at.startswith("recovery:") and "grip" in k and not k.get("free"):
            k["grip"] = [k["grip"][0], round(k["grip"][1] - 0.08, 3), k["grip"][2]]
            break
    mechanics(s, 1 if direction == "RTL" else 2, 0.05)
    s["identity"] = "Iblis Eli: kisa kurulur, pencenin kancalariyla cekerek keser."
    return s


def slam():
    s = swap(load(os.path.join(MOVES, "Hero_Sword_Overhead.json")))
    s["clip"] = "Hero_DemonHand_Slam"
    s["weaponId"] = WEAPON_ID
    s["motion"] = "Slam"
    s["timing"] = {"windup": 0.28, "active": 0.12, "recovery": 0.62, "fps": 60}
    mechanics(s, 3, 0.12)
    # Yukaridan inisin sonu yere cakilir: darbe daha asagida ve onde, bicak ucu zemine bakar.
    for k in s["bladeKeys"]:
        at = str(k.get("at", ""))
        if at == "impact":
            k["grip"] = [0.1, 0.86, 0.78]
            k["el"] = -20
        elif at.startswith("active:"):
            k["grip"] = [0.12, 0.8, 0.56]
            k["el"] = -42
        elif at.startswith("recovery:"):
            k["grip"] = [0.16, 0.74, 0.62]
            k["el"] = -34
    s["identity"] = "Iblis Eli bitirisi: bastan iner, pence yere cakilir, on ayak vurur."
    return s


def outputs():
    out = {}
    for kind in STANCE_KINDS:
        out[os.path.join(STANCES, "Hero_DemonHand_%s.json" % kind)] = stance(kind)
    for d in ("RTL", "LTR"):
        out[os.path.join(MOVES, "Hero_DemonHand_%s.json" % d)] = slash(d)
    out[os.path.join(MOVES, "Hero_DemonHand_Slam.json")] = slam()
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args()
    changed = 0
    for path, spec in outputs().items():
        text = json.dumps(spec, ensure_ascii=False, indent=1) + "\n"
        old = open(path, encoding="utf-8").read() if os.path.isfile(path) else None
        if old != text:
            changed += 1
            if not a.check:
                with open(path, "w", encoding="utf-8", newline="\n") as f:
                    f.write(text)
        print(("FARK " if old != text else "ayni ") + os.path.basename(path))
    print("TB_RESULT " + json.dumps({"changed": changed, "check": a.check}))
    return 1 if (a.check and changed) else 0


if __name__ == "__main__":
    sys.exit(main())
