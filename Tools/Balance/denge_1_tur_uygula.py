# -*- coding: utf-8 -*-
"""
Denge 1. tur: secilen degerleri varliklara yazar (bir kez calistirilir; tekrar calistirmak ayni sonucu verir).
Degerler denge_hesap.py ile hesaplanip secildi; gerekce ve tablo Docs/design/denge-1-tur.md.
Kullanim (depo kokunden): py -3 Tools/Balance/denge_1_tur_uygula.py
Sonra: py -3 Tools/Balance/denge_hesap.py --denetle
"""
import os
import re

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
W = "Assets/_Project/ScriptableObjects/Weapons/"
E = "Assets/_Project/ScriptableObjects/Enemies/"
PR = "Assets/_Project/Prefabs/Enemies/"

# Silah: hasar, saldiri araligi (sn), menzil. Kimlik notu belgede.
SILAH = {
    "Weapon_Starter.asset": (20, 0.50, 0.95),                               # Yetim Celik: olcu
    "Generated/Weapon_Gen_sword_fay_hatti.asset": (21, 0.55, 1.05),         # agir, uzun kilic
    "Generated/Weapon_Gen_sword_kirik_akor.asset": (19, 0.43, 0.90),        # hizli ritim kilici
    "Weapon_Dagger.asset": (17.5, 0.40, 0.55),                              # Igne: en yakin, en hizli
    "Generated/Weapon_Gen_dualblades_ikiz_kiymik.asset": (20, 0.60, 0.70),  # Igne'den agir ve uzun
    "GeneratedV2/Weapon_Gen_dualswords_birbirini_arayan.asset": (22, 0.50, 0.75),
    "GeneratedV2/Weapon_Gen_katana_son_cinlama.asset": (20, 0.54, 1.00),
    "GeneratedV2/Weapon_Gen_spear_onden_giden.asset": (19, 0.49, 1.20),
    "GeneratedV2/Weapon_Gen_scythe_kalan_iplik.asset": (24, 0.63, 1.00),
    "Generated/Weapon_Gen_greatsword_dikilitas.asset": (30, 0.80, 1.00),
    "GeneratedV2/Weapon_Gen_warhammer_coken_yildiz.asset": (44, 1.24, 0.85),
}
# Yukseltme artislari duz eklemeydi (her silaha +1..+5 hasar, -0,01..-0,05 sn): hizli silahi orantisiz buyutuyordu.
# Artik baslangic kilicinin dizisi silahin hasarina (20'ye gore) ve araligina (0,5'e gore) oranlanir.
OLCU_HASAR, OLCU_ARALIK = 20.0, 0.5

# Dusman (EnemySO): can, hasar. None = degismez.
DUSMAN = {
    "Normal/Enemy_Melee.asset": (None, 11),
    "Normal/Enemy_Assassin.asset": (None, 12),
    "Normal/Enemy_Dasher.asset": (None, 12),
    "Normal/Enemy_Deadeye.asset": (None, 12),
    "Normal/Enemy_Caster.asset": (None, 14),
    "Normal/Enemy_Warden.asset": (150, 15),
    "Normal/Enemy_Duelist.asset": (None, 12),
    "Normal/Enemy_Colossus.asset": (None, 14),
    "Route/Enemy_BossEcho.asset": (950, 19),
    "Normal/Enemy_Boss.asset": (1100, 20),
    "Route/Enemy_Heroine.asset": (1150, 21),
    "Route/Enemy_DemonKing.asset": (1250, 22),
    "Route/Enemy_ShadowDemon.asset": (1350, 23),
    "Route/Enemy_ShadowHuman.asset": (1350, 23),
}
# Prefab alanlari (hamle hasari bu alanlardan gelen dusmanlar ve Duellocu gard kapasitesi).
PREFAB = {
    "Enemy_Kamikaze.prefab": {"explosionDamage": 22},
    "Enemy_Resonator.prefab": {"soundBurstDamage": 7},
    "Enemy_Warden.prefab": {"closePunishDamage": 20, "collisionDamage": 18},
    "Enemy_Duelist.prefab": {"blocksToBreakGuard": 5},
}


def oku(yol):
    with open(os.path.join(KOK, yol), encoding="utf-8", newline="") as f:
        return f.read()


def yaz(yol, metin):
    with open(os.path.join(KOK, yol), "w", encoding="utf-8", newline="") as f:
        f.write(metin)


def sayi(x):
    return ("%.4f" % x).rstrip("0").rstrip(".")


def alan_yaz(metin, ad, deger, girinti="  "):
    yeni, n = re.subn(rf"^({girinti}{ad}: )[^\r\n]*", lambda m: m.group(1) + sayi(deger), metin, count=1, flags=re.M)
    if n != 1:
        raise SystemExit(f"alan bulunamadi: {ad}")
    return yeni


def dizi_oku(metin, ad):
    m = re.search(rf"^  {ad}:\r?\n((?:  - [^\r\n]*\r?\n)+)", metin, re.M)
    return [float(x) for x in re.findall(r"  - ([-0-9.]+)", m.group(1))]


def dizi_yaz(metin, ad, degerler):
    m = re.search(rf"^  {ad}:(\r?\n)((?:  - [^\r\n]*\r?\n)+)", metin, re.M)
    nl = m.group(1)
    govde = "".join(f"  - {sayi(v)}{nl}" for v in degerler)
    return metin[:m.start(2)] + govde + metin[m.end(2):]


def main():
    olcu = oku(W + "Weapon_Starter.asset")
    olcu_hasar_dizi = dizi_oku(olcu, "damagePerLevel")
    olcu_hiz_dizi = dizi_oku(olcu, "speedPerLevel")
    for yol, (hasar, aralik, menzil) in SILAH.items():
        m = oku(W + yol)
        m = alan_yaz(m, "damage", hasar)
        m = alan_yaz(m, "attackRate", aralik)
        m = alan_yaz(m, "range", menzil)
        m = dizi_yaz(m, "damagePerLevel", [round(v * hasar / OLCU_HASAR * 2) / 2 for v in olcu_hasar_dizi])
        m = dizi_yaz(m, "speedPerLevel", [round(v * aralik / OLCU_ARALIK, 3) for v in olcu_hiz_dizi])
        yaz(W + yol, m)
    for yol, (can, hasar) in DUSMAN.items():
        m = oku(E + yol)
        if can is not None:
            m = alan_yaz(m, "maxHealth", can)
        if hasar is not None:
            m = alan_yaz(m, "damage", hasar)
        yaz(E + yol, m)
    for yol, alanlar in PREFAB.items():
        m = oku(PR + yol)
        for ad, v in alanlar.items():
            m = alan_yaz(m, ad, v)
        yaz(PR + yol, m)
    print("yazildi:", len(SILAH), "silah,", len(DUSMAN), "dusman,", len(PREFAB), "prefab")


if __name__ == "__main__":
    main()
