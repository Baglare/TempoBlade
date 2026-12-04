# -*- coding: utf-8 -*-
"""Hat 3D: Vahsi (Berserker) ve Dev (Colossus) rota odalarina yerlestirilir. Gerekce: Docs/design/vahsi-dev.md bolum 6.

Kural: her yerlesim ayni dalgadan yaklasik ayni toplam cani cikarir (kosu suresi sismez; RunLayout oda sayar, dusman degil).
Hepsi yarigi olan arenalarda (fay ve meydan): yarik zekasi ve Dev'in "ters cevirme" anlari ancak orada olur.
Ortak bolumdeki Room_07 kosu_yapisi_uygula.py'de yazilir (o betik ortak odalarin sahibidir).

Kullanim: py -3 Tools/Balance/vahsi_dev_uygula.py [--kok <worktree>] [--kontrol]
Tekrar calistirmak ayni sonucu verir (yerlesim zaten varsa dokunmaz). --kontrol yalniz denetler, yazmaz (cikis 1 = eksik).
"""
import argparse
import os
import re
import sys

ap = argparse.ArgumentParser()
ap.add_argument("--kok", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
ap.add_argument("--kontrol", action="store_true")
A = ap.parse_args()
SO = os.path.join(A.kok, "Assets", "_Project", "ScriptableObjects")


def oku(yol):
    with open(yol, encoding="utf-8", newline="") as f:
        return f.read()


def guid(ad):
    return re.search(r"guid: ([0-9a-f]{32})", oku(os.path.join(SO, "Enemies", "Normal", "Enemy_" + ad + ".asset.meta"))).group(1)


TURLER = ("Assassin", "Caster", "Dasher", "Duelist", "Kamikaze", "Melee", "Trapper", "Berserker", "Colossus")
G = {t: guid(t) for t in TURLER}

# (oda, dalga sirasi 0'dan, [(tur, yeni adet)], eklenen tur). Can dengesi yorumda (Piyade 100, Kamikaze/Dasher 70,
# Suikastci 60, Kahin 95, Dikisci 100, Duellocu 145; Vahsi 150, Dev 320).
YERLESIM = [
    ("Route_Human_01", 1, [("Kamikaze", 0), ("Caster", 2)], "Colossus"),   # -305 +320  fay (kirik)
    ("Route_Human_03", 0, [("Assassin", 2)], "Berserker"),                  # -120 +150  meydan (kirik)
    ("Route_Human_03", 2, [("Kamikaze", 1), ("Dasher", 3)], "Colossus"),    # -280 +320
    ("Route_Demon_01", 1, [("Duelist", 2)], "Berserker"),                   # -145 +150  fay (butun)
    ("Route_Demon_03", 0, [("Melee", 2)], "Berserker"),                     # -200 +150  meydan (butun)
    ("Route_Demon_03", 3, [("Trapper", 2)], "Colossus"),                    # -300 +320
]

GRUP = re.compile(r"    - enemyType: \{fileID: 11400000, guid: ([0-9a-f]{32}), type: 2\}\r?\n(?:      .*\r?\n)+?      spawnDelay: .*\r?\n")


def dalgalar(t):
    """[(baslangic, bitis)] dalga metin araliklari."""
    yerler = [m.start() for m in re.finditer(r"  - waveDelay: ", t)]
    son = re.search(r"\n  isBossRoom: ", t).start() + 1
    return [(b, yerler[i + 1] if i + 1 < len(yerler) else son) for i, b in enumerate(yerler)]


eksik, yazilan = [], []
for oda in sorted({y[0] for y in YERLESIM}):
    yol = os.path.join(SO, "Rooms", "Route", oda + ".asset")
    t = oku(yol)
    nl = "\r\n" if "\r\n" in t else "\n"
    # Sondan basa: dalga araliklari kaymasin.
    for _, dalga, azalt, ek in sorted([y for y in YERLESIM if y[0] == oda], key=lambda y: -y[1]):
        b, e = dalgalar(t)[dalga]
        blok = t[b:e]
        if G[ek] in blok:
            continue  # zaten yerlesik
        eksik.append("%s dalga %d: %s" % (oda, dalga + 1, ek))
        gruplar = list(GRUP.finditer(blok))
        for tur, adet in azalt:
            m = next((g for g in gruplar if g.group(1) == G[tur]), None)
            if m is None:
                sys.exit("%s dalga %d: %s grubu yok" % (oda, dalga + 1, tur))
        yeni = blok
        for tur, adet in azalt:
            m = next(g for g in GRUP.finditer(yeni) if g.group(1) == G[tur])
            g = m.group(0)
            yeni = yeni[:m.start()] + (re.sub(r"count: \d+", "count: %d" % adet, g) if adet > 0 else "") + yeni[m.end():]
        sablon = gruplar[0].group(0)
        grup = re.sub(r"guid: [0-9a-f]{32}", "guid: " + G[ek], sablon, count=1)
        grup = re.sub(r"eliteSpawnMode: \d+", "eliteSpawnMode: 0", grup)
        grup = re.sub(r"eliteProfile: .*", "eliteProfile: {fileID: 0}", grup)
        grup = re.sub(r"count: \d+", "count: 1", grup)
        yeni = yeni + grup if yeni.endswith(nl) else yeni + nl + grup
        t = t[:b] + yeni + t[e:]
    if not A.kontrol and t != oku(yol):
        with open(yol, "w", encoding="utf-8", newline="") as f:
            f.write(t)
        yazilan.append(oda)

if A.kontrol:
    print("eksik yerlesim: " + (", ".join(eksik) or "yok"))
    sys.exit(1 if eksik else 0)
print("yazilan: " + (", ".join(yazilan) or "yok (zaten yerlesik)"))
