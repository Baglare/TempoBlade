# -*- coding: utf-8 -*-
"""Kosu yapisi (Dalga 2, Hat 2A) verisini yazar. Ayrinti ve gerekce: Docs/design/kosu-yapisi.md.

Yazilanlar (tekrar calistirmak ayni sonucu verir; GUID'ler addan turetilir):
  - yeni oda verileri (ortak bolum, rota, elit, mini boss, yer tutucu boss odalari)
  - dort YER TUTUCU boss (EnemySO + BossProfileSO; Dalga 3'te 3A/3F gercekleriyle degisir)
  - elit profillerinin can carpani (standardin x1,8'i: profil x sinif carpani 1,15)
  - Rota I savas odalarina birer olasilikli elit
  - Resources/RouteChapter.asset: ortak bolum listesi ve rota oda listeleri
  - AstralSlice/Data/AstralArenaCatalog.asset: yeni odalarin arena eslesmesi (AstralArenaBuilder.Map ile ayni)

Kullanim: py -3 Tools/Balance/kosu_yapisi_uygula.py [--kok <worktree>]
Unity acik degilken calistir; Unity yeni dosyalari ilk acilista ice aktarir.
"""
import argparse
import hashlib
import json
import os
import re
import sys

ap = argparse.ArgumentParser()
ap.add_argument("--kok", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
KOK = ap.parse_args().kok
P = os.path.join(KOK, "Assets", "_Project")
SO = os.path.join(P, "ScriptableObjects")


def oku(yol):
    with open(yol, encoding="utf-8") as f:
        return f.read()


def yaz(yol, metin):
    os.makedirs(os.path.dirname(yol), exist_ok=True)
    eski = oku(yol) if os.path.exists(yol) else None
    if eski == metin:
        return False
    with open(yol, "w", encoding="utf-8", newline="\n") as f:
        f.write(metin)
    return True


def guid_of(yol):
    return re.search(r"guid: ([0-9a-f]{32})", oku(yol + ".meta")).group(1)


def yeni_guid(ad):
    return hashlib.md5(("tempoblade-2a/" + ad).encode("utf-8")).hexdigest()


META_VARLIK = """fileFormatVersion: 2
guid: {g}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""
META_KLASOR = """fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def varlik_yaz(yol, metin):
    """Varlik + .meta (meta varsa GUID'i korunur)."""
    ad = os.path.basename(yol)[:-6]
    meta = yol + ".meta"
    g = guid_of(yol) if os.path.exists(meta) else yeni_guid(ad)
    degisti = yaz(yol, metin)
    if not os.path.exists(meta):
        yaz(meta, META_VARLIK.format(g=g))
    return g, degisti


def klasor(yol):
    os.makedirs(yol, exist_ok=True)
    if not os.path.exists(yol + ".meta"):
        yaz(yol + ".meta", META_KLASOR.format(g=yeni_guid("klasor/" + os.path.basename(yol))))


def ys(s):
    """YAML cift tirnakli metin (Unity'nin yazdigi kacis bicimi)."""
    return json.dumps(s, ensure_ascii=True)


def sub1(pattern, repl, string, count=1, flags=re.M):
    """re.sub, ama yeni metin aynen yazilir (kacislar yorumlanmaz)."""
    return re.sub(pattern, lambda _: repl, string, count=count, flags=flags)


def alan_yaz(t, alan, deger, girinti="  "):
    """Tek satirlik alani degistirir (deger aynen yazilir; re kacis yorumu yok)."""
    return sub1(r"^%s%s: .*$" % (girinti, alan), "%s%s: %s" % (girinti, alan, deger), t)


def ref(g, file_id=11400000, tip=2):
    return "{fileID: %d, guid: %s, type: %d}" % (file_id, g, tip) if g else "{fileID: 0}"


# ───────────────────────── mevcut varliklar ─────────────────────────

DUSMAN = {ad: guid_of(os.path.join(SO, "Enemies", "Normal", "Enemy_" + ad + ".asset")) for ad in
          ("Assassin", "Caster", "Dasher", "Deadeye", "Duelist", "Kamikaze", "Melee", "Resonator", "Trapper", "Warden",
           "WardenLinker")}
ELIT = {ad: guid_of(os.path.join(SO, "Enemies", "Elite", "Elite_" + ad + "_Default.asset")) for ad in DUSMAN}
# Hat 3D (vahsi-dev.md): Vahsi ve Dev oda listesinde; elit profili ve can carpani yazilmaz (yalniz normal grup).
AGIR = {ad: guid_of(os.path.join(SO, "Enemies", "Normal", "Enemy_" + ad + ".asset")) for ad in ("Berserker", "Colossus")}

# Eski (V1, F8 kapali) oda prefab'lari: kapi yonleri ve dogus noktalari buradan (AstralRoom ayni yonleri alir).
PREFAB_ODA_4KAPI = (10492444346853689, "e5eb78cb357cbd44f925e5f85c6b20f3")  # Room_01
PREFAB_ODA_3KAPI = (4536495119821451193, "369bf93ef8fee914c93cdb3d471b8339")  # Room_02, Route_*_01/03
PREFAB_BOSS = (4093619640667474176, "2e3066cb74a56de49abb8851628648d6")  # Room_Boss ve butun boss odalari
ODA_SCRIPT = "cd69033b2150d1a489f48d5ec80d8ec4"

# ───────────────────────── 1) elit can carpani ─────────────────────────
# Hedef (denge-1-tur.md bant tablosu): elit standardin x1,8'i. Calisma aninda sinif carpani (EnemyClassTuning V3 elit
# 1,15) profilin ustune biner: 1,55 x 1,15 = 1,78.
ELIT_CAN = 1.55
for ad in DUSMAN:
    yol = os.path.join(SO, "Enemies", "Elite", "Elite_" + ad + "_Default.asset")
    t = oku(yol)
    t2 = sub1(r"^  healthMultiplier: [0-9.]+$", "  healthMultiplier: %s" % ELIT_CAN, t, count=1, flags=re.M)
    yaz(yol, t2)

# ───────────────────────── 2) yer tutucu boss'lar ─────────────────────────
# Mevcut bir boss'un govdesi ve hamle havuzu, kendi adi, cani ve hasari. Hepsi "(yer tutucu)" adini tasir.
# Can/hasar: denge-1-tur.md boss bandi 40-60 kilic vurusu (~23 can/vurus), hasar 15-30; ilk buyuk boss alt uc.
YER_TUTUCU = [
    # dosya adi, gorunen ad, kaynak profil, govde (EnemySO adi), can, hasar, sinif (0 boss gibi, 2 mini boss), taraf,
    # faz 2 esigi, faz 2 bekleme carpani, faz 1 hamleleri, faz 2 hamleleri (None = kaynaktan)
    dict(ad="IlkBuyukBoss", isim="Saniye Bekçisi (yer tutucu)", kaynak="Boss_BuyukSeytan", govde=None,
         can=950, hasar=19, sinif=0, taraf=2, esik=0.6, bekleme=0.75,
         # Buyuk Seytan'dan ayrissin: cagirma yok, gecikmeli vurus ve sicrama ile "zayif ama guclu"
         f1=[(0, 3, 0, 2.5, 0.6, 0, 0.6, 3, 2.5, 1.0, 0), (8, 2, 0, 3.0, 0.7, 4, 0.7, 2, 2.5, 1.0, 0),
             (4, 1.5, 0, 3.5, 0.8, 6, 0.9, 3, 3.0, 1.3, 1)],
         f2=[(5, 2, 2.5, 12, 0.8, 5, 0.9, 3, 2.5, 1.2, 1), (2, 1.5, 0, 99, 0.6, 7, 0.6, 3, 2.5, 1.0, 0),
             (8, 2, 0, 3.0, 0.7, 4, 0.7, 2, 2.5, 1.0, 0)]),
    dict(ad="RotaKomutan", isim="Kralın Komutanı (yer tutucu)", kaynak="Boss_DemonKing", govde="Enemy_DemonKing",
         can=1150, hasar=21, sinif=0, taraf=2, esik=0.5, bekleme=0.85, f1=None, f2=None),
    dict(ad="RotaSovalye", isim="Heroine'in Şövalyesi (yer tutucu)", kaynak="Boss_Heroine", govde="Enemy_Heroine",
         can=1100, hasar=21, sinif=0, taraf=1, esik=0.5, bekleme=0.85, f1=None, f2=None),
]
HAMLE_ALAN = ("type", "weight", "minRange", "maxRange", "recovery", "moveCooldown", "windup", "count", "radius",
              "damageMultiplier", "heavy")


def hamle_yaml(hamleler):
    satir = []
    for h in hamleler:
        d = dict(zip(HAMLE_ALAN, h))
        satir.append("  - type: %d" % d["type"])
        for k in ("weight", "minRange", "maxRange", "recovery", "moveCooldown", "windup", "count", "radius",
                  "damageMultiplier"):
            satir.append("    %s: %s" % (k, ("%g" % d[k])))
        satir.append("    duration: 1.2")
        satir.append("    summon: {fileID: 0}")
        satir.append("    heavy: %d" % d["heavy"])
    return "\n".join(satir)


ECHO = os.path.join(SO, "Enemies", "Route", "Enemy_BossEcho.asset")
klasor(os.path.join(SO, "Enemies", "YerTutucu"))
# Mini boss (Hat 3A): Ors Parcasi elle yazilan kalici veridir (Enemies/MiniBoss/Enemy_OrsParcasi, Bosses/Boss_OrsParcasi;
# yer tutucu "Kirik Kalip"in GUID'leri korundu). Bu betik ona dokunmaz, yalniz mini boss odasina baglar.
BOSS_GUID = {"MiniBoss": guid_of(os.path.join(SO, "Enemies", "MiniBoss", "Enemy_OrsParcasi.asset"))}
for yt in YER_TUTUCU:
    # profil
    kaynak = oku(os.path.join(SO, "Bosses", yt["kaynak"] + ".asset"))
    t = sub1(r"^  m_Name: .*$", "  m_Name: Boss_YerTutucu_" + yt["ad"], kaynak, count=1, flags=re.M)
    t = sub1(r"^  displayName: .*$", "  displayName: " + ys(yt["isim"]), t, count=1, flags=re.M)
    for alan in ("introLine", "phase2Line", "deathLine"):  # hikaye yok: replik yazilmaz (Dalga 3 / yazi masasi)
        t = sub1(r"^  %s: .*$" % alan, "  %s: " % alan, t, count=1, flags=re.M)
    t = sub1(r"^  phase2HealthThreshold: .*$", "  phase2HealthThreshold: %g" % yt["esik"], t, count=1, flags=re.M)
    t = sub1(r"^  phase2CooldownMultiplier: .*$", "  phase2CooldownMultiplier: %g" % yt["bekleme"], t, count=1,
               flags=re.M)
    if yt["f1"]:
        t = sub1(r"^  phase1Moves:\n(?:  - .*\n(?:    .*\n)*)+", "  phase1Moves:\n" + hamle_yaml(yt["f1"]) + "\n", t,
                   count=1, flags=re.M)
    if yt["f2"]:
        t = sub1(r"^  phase2Moves:\n(?:  - .*\n(?:    .*\n)*)+", "  phase2Moves:\n" + hamle_yaml(yt["f2"]) + "\n", t,
                   count=1, flags=re.M)
    pg, _ = varlik_yaz(os.path.join(SO, "Bosses", "Boss_YerTutucu_" + yt["ad"] + ".asset"), t)
    # dusman verisi
    t = oku(ECHO)
    t = sub1(r"^  m_Name: .*$", "  m_Name: Enemy_YerTutucu_" + yt["ad"], t, count=1, flags=re.M)
    t = sub1(r"^  enemyName: .*$", "  enemyName: " + ys(yt["isim"]), t, count=1, flags=re.M)
    t = sub1(r"^  maxHealth: .*$", "  maxHealth: %d" % yt["can"], t, count=1, flags=re.M)
    t = sub1(r"^  damage: .*$", "  damage: %d" % yt["hasar"], t, count=1, flags=re.M)
    t = sub1(r"^  combatClass: .*$", "  combatClass: %d" % yt["sinif"], t, count=1, flags=re.M)
    t = sub1(r"^  faction: .*$", "  faction: %d" % yt["taraf"], t, count=1, flags=re.M)
    t = sub1(r"^  goldDrop: .*$", "  goldDrop: %d" % (yt["can"] // 25), t, count=1, flags=re.M)
    govde = guid_of(os.path.join(SO, "Enemies", "Route", yt["govde"] + ".asset")) if yt["govde"] else None
    t = sub1(r"^  bossProfile: .*\n", "  bossProfile: %s\n  bodyStandIn: %s\n" % (ref(pg), ref(govde)), t, count=1,
               flags=re.M)
    t = sub1(r"^  lootTable: .*$", "  lootTable: {fileID: 0}", t, count=1, flags=re.M)  # rolune gore kod varsayilani
    BOSS_GUID[yt["ad"]], _ = varlik_yaz(os.path.join(SO, "Enemies", "YerTutucu", "Enemy_YerTutucu_" + yt["ad"] + ".asset"),
                                        t)

# ───────────────────────── 3) oda verileri ─────────────────────────
ELITE_CONFIG = """  eliteSpawnConfig:
    enableEliteConversion: 1
    basePressure: 0.18
    waveIndexPressureStep: 0.12
    runProgressPressureStep: 0.24
    easyDifficultyModifier: -0.08
    normalDifficultyModifier: 0
    hardDifficultyModifier: 0.14
    eliteEncounterModifier: 0.1
    miniBossEncounterModifier: 0.16
    bossEncounterModifier: 0.2
    baseEliteBudget: 0.85
    budgetPerPressure: 1.75
    candidateScanBase: 0.45
    candidateScanPressureScale: 0.28
    conversionChanceBase: 0.12
    conversionChancePerPressure: 0.26
    maxConversionChance: 0.9
    repeatDampingPerOccurrence: 0.12
    minimumRepeatWeight: 0.55
    repeatHistoryDepth: 8
    enableAdaptiveModifier: 1
    adaptivePressureMagnitude: 0.18
"""
ELIT_ZORUNLU, ELIT_OLASI = 2, 3  # EliteSpawnMode.ForceElite, ChanceBased
OLASI_ELIT = 0.3


def grup(tur, adet, elit=None):
    """tur: normal dusman adi ya da ('boss', ad). elit: None, 'zorunlu' ya da 'olasi'."""
    g = BOSS_GUID[tur[1]] if isinstance(tur, tuple) else DUSMAN[tur] if tur in DUSMAN else AGIR[tur]
    mod = ELIT_ZORUNLU if elit == "zorunlu" else ELIT_OLASI if elit == "olasi" else 0
    profil = ELIT[tur] if elit else None
    return ("    - enemyType: %s\n      eliteSpawnMode: %d\n      eliteChance: %g\n      isElite: 0\n"
            "      eliteProfile: %s\n      count: %d\n      spawnDelay: %g\n") % (
        ref(g), mod, OLASI_ELIT if elit == "olasi" else 0.15, ref(profil), adet, 0.0 if isinstance(tur, tuple) else 0.3)


def oda(ad, isim, prefab, dalgalar, tur=0, zorluk=1, altin=75, boss=False):
    """tur: EncounterType (0 normal, 1 elit, 2 mini boss, 3 boss). zorluk: 0 kolay, 1 normal, 2 zor."""
    d = []
    for dalga in dalgalar:
        d.append("  - waveDelay: 1\n    enemyGroups:\n" + "".join(grup(*g) for g in dalga))
    return ("%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n"
            "  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
            "  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n"
            "  m_Script: {fileID: 11500000, guid: %s, type: 3}\n  m_Name: %s\n"
            "  m_EditorClassIdentifier: Assembly-CSharp::RoomSO\n  roomName: %s\n  roomPrefab: %s\n  waves:\n%s"
            "  isBossRoom: %d\n  encounterType: %d\n  difficulty: %d\n  miniBossEncounter: {fileID: 0}\n"
            "  densityKind: 0\n%s  goldReward: %d\n  extraKillGold: 0\n") % (
        ODA_SCRIPT, ad, ys(isim), ref(prefab[1], prefab[0], 3), "".join(d), 1 if boss else 0, tur, zorluk,
        ELITE_CONFIG, altin)


ODALAR = os.path.join(SO, "Rooms")
ROTA = os.path.join(ODALAR, "Route")
YENI = [
    # ── Ortak A: 3 savas + mini boss (nesneler sirayla tanitilir: devrik -> fay -> meydan)
    (ODALAR, "Room_03", "Kırık Eşik", PREFAB_ODA_3KAPI, dict(zorluk=0, altin=50), [
        [("Melee", 6), ("Dasher", 3), ("Caster", 2)],
        [("Melee", 5), ("Dasher", 3), ("Caster", 2), ("Kamikaze", 2)]]),
    (ODALAR, "Room_04", "Fay Geçidi", PREFAB_ODA_3KAPI, dict(zorluk=0, altin=50), [
        [("Melee", 5), ("Kamikaze", 3), ("Deadeye", 2)],
        [("Assassin", 3), ("Melee", 4), ("Deadeye", 2), ("Kamikaze", 2)]]),
    (ODALAR, "Room_MiniBoss", "Boş Kalıp", PREFAB_BOSS, dict(tur=2, altin=125, boss=True), [
        [(("boss", "MiniBoss"), 1)]]),
    # ── Ortak B: 2 savas + elit + ilk buyuk boss
    (ODALAR, "Room_05", "Yıldız Meydanı II", PREFAB_ODA_4KAPI, dict(altin=75), [
        [("Melee", 5), ("Warden", 1), ("Deadeye", 2), ("Dasher", 3)],
        [("Duelist", 1), ("Melee", 4), ("Caster", 2), ("Trapper", 2), ("Kamikaze", 2)]]),
    (ODALAR, "Room_Elite_Ortak", "Fay Yarığı: Elit", PREFAB_ODA_3KAPI, dict(tur=1, altin=150), [
        [("Duelist", 1, "zorunlu"), ("Melee", 3), ("Deadeye", 2)],
        [("Kamikaze", 1, "zorunlu"), ("Kamikaze", 2), ("Melee", 3), ("Caster", 1)]]),
    (ODALAR, "Room_Boss_Ilk", "Yıldız Meydanı: Saniye Bekçisi", PREFAB_BOSS, dict(tur=3, altin=200, boss=True), [
        [("Melee", 3), ("Dasher", 2), ("Caster", 2), ("Kamikaze", 2)],
        [(("boss", "IlkBuyukBoss"), 1)]]),
    # ── Ortak C: 2 savas (+ Room_Boss: Buyuk Seytan)
    (ODALAR, "Room_06", "Devrik Avlu", PREFAB_ODA_3KAPI, dict(altin=75), [
        [("Melee", 5, "olasi"), ("Assassin", 3), ("Resonator", 2)],
        [("Warden", 2), ("WardenLinker", 1), ("Melee", 4), ("Caster", 2), ("Dasher", 3)]]),
    (ODALAR, "Room_07", "Fay Kıyısı", PREFAB_ODA_3KAPI, dict(zorluk=2, altin=100), [
        [("Duelist", 2, "olasi"), ("Melee", 4), ("Deadeye", 2), ("Kamikaze", 2)],
        [("Assassin", 3), ("Caster", 3), ("Trapper", 2), ("Melee", 2), ("Berserker", 1), ("Resonator", 1)]]),  # Hat 3D: Vahsi
    # ── Insan rotasi (Seytan Kalesi; agirlikla seytan dusmanlar)
    (ROTA, "Room_Boss_Komutan", "Şeytan Kalesi: Taht Kapısı", PREFAB_BOSS, dict(tur=3, altin=300, boss=True), [
        [("Assassin", 2), ("Caster", 2), ("Dasher", 2)],
        [(("boss", "RotaKomutan"), 1)]]),
    (ROTA, "Route_Human_04", "Şeytan Kalesi IV", PREFAB_ODA_3KAPI, dict(zorluk=2, altin=100), [
        [("Assassin", 4), ("Caster", 3, "olasi"), ("Kamikaze", 3)],
        [("Resonator", 2), ("Dasher", 4), ("Assassin", 3), ("Kamikaze", 3), ("Caster", 2)]]),
    (ROTA, "Route_Human_Elite", "Şeytan Kalesi: Elit", PREFAB_ODA_3KAPI, dict(tur=1, altin=150), [
        [("Caster", 1, "zorunlu"), ("Assassin", 3), ("Dasher", 2)],
        [("Assassin", 1, "zorunlu"), ("Resonator", 2), ("Kamikaze", 3)]]),
    # ── Iblis rotasi (Insan Kralligi; agirlikla insan dusmanlar)
    (ROTA, "Room_Boss_Sovalye", "İnsan Krallığı: Saray Kapısı", PREFAB_BOSS, dict(tur=3, altin=300, boss=True), [
        [("Melee", 2), ("Duelist", 2), ("Deadeye", 2)],
        [(("boss", "RotaSovalye"), 1)]]),
    (ROTA, "Route_Demon_04", "İnsan Krallığı IV", PREFAB_ODA_3KAPI, dict(zorluk=2, altin=100), [
        [("Melee", 4), ("Duelist", 2), ("Deadeye", 3, "olasi")],
        [("Warden", 2), ("WardenLinker", 2), ("Melee", 4), ("Trapper", 2), ("Deadeye", 2)]]),
    (ROTA, "Route_Demon_Elite", "İnsan Krallığı: Elit", PREFAB_ODA_3KAPI, dict(tur=1, altin=150), [
        [("Trapper", 1, "zorunlu"), ("Melee", 3), ("Deadeye", 2)],
        [("Warden", 1, "zorunlu"), ("Duelist", 1), ("Melee", 3), ("WardenLinker", 1)]]),
]
ODA_GUID = {}
for klas, ad, isim, prefab, ayar, dalgalar in YENI:
    ODA_GUID[ad], _ = varlik_yaz(os.path.join(klas, ad + ".asset"), oda(ad, isim, prefab, dalgalar, **ayar))
for ad in ("Room_01", "Room_02", "Room_Boss"):
    ODA_GUID[ad] = guid_of(os.path.join(ODALAR, ad + ".asset"))
for ad in ("Route_Human_01", "Route_Human_02", "Route_Human_03", "Route_Demon_01", "Route_Demon_02", "Route_Demon_03",
           "Room_Boss_DemonKing", "Room_Boss_Heroine"):
    ODA_GUID[ad] = guid_of(os.path.join(ROTA, ad + ".asset"))

# Rota I'nin ikinci odasinda ilk grup olasilikli elit (karsi taraf dusmani: rota degisimi elit profilini dusurmez).
for ad, tur in (("Route_Human_02", "Dasher"), ("Route_Demon_02", "Deadeye")):
    yol = os.path.join(ROTA, ad + ".asset")
    t = oku(yol)
    ilk = re.search(r"    - enemyType: \{fileID: 11400000, guid: %s, type: 2\}\n      eliteSpawnMode: \d\n"
                    r"      eliteChance: [0-9.]+\n      isElite: 0\n      eliteProfile: .*\n" % DUSMAN[tur], t)
    if not ilk:
        sys.exit("%s: %s grubu bulunamadi" % (ad, tur))
    yeni = ("    - enemyType: %s\n      eliteSpawnMode: %d\n      eliteChance: %g\n      isElite: 0\n      eliteProfile: %s\n"
            % (ref(DUSMAN[tur]), ELIT_OLASI, OLASI_ELIT, ref(ELIT[tur])))
    yaz(yol, t[:ilk.start()] + yeni + t[ilk.end():])

# ───────────────────────── 4) kosu sirasi (RouteChapter) ─────────────────────────
ORTAK = ["Room_03", "Room_04", "Room_01", "Room_MiniBoss",            # A
         "Room_02", "Room_05", "Room_Elite_Ortak", "Room_Boss_Ilk",    # B
         "Room_06", "Room_07", "Room_Boss"]                            # C (+ form secimi)
INSAN = ["Route_Human_01", "Route_Human_02", "Room_Boss_Komutan",      # Rota I
         "Route_Human_03", "Route_Human_04", "Route_Human_Elite"]      # Rota II (+ Demon King)
IBLIS = ["Route_Demon_01", "Route_Demon_02", "Room_Boss_Sovalye",
         "Route_Demon_03", "Route_Demon_04", "Route_Demon_Elite"]      # (+ Heroine)


def liste(adlar, girinti):
    return "".join("%s- %s\n" % (girinti, ref(ODA_GUID[a])) for a in adlar)


yol = os.path.join(P, "Resources", "RouteChapter.asset")
t = oku(yol)
t = sub1(r"^  commonRooms:\n(?:  - .*\n)*", "", t, flags=re.M)
t = sub1(r"^  formChoiceBossRoom: ", "  commonRooms:\n" + liste(ORTAK, "  ") + "  formChoiceBossRoom: ", t, count=1,
           flags=re.M)
for blok, adlar in (("human", INSAN), ("demon", IBLIS)):
    m = re.search(r"^  %s:\n    rooms:\n(?:    - .*\n)*" % blok, t, re.M)
    t = t[:m.start()] + "  %s:\n    rooms:\n" % blok + liste(adlar, "    ") + t[m.end():]
yaz(yol, t)

# ───────────────────────── 5) arena katalogu ─────────────────────────
# AstralArenaBuilder.Map ile ayni eslesme (ikisi birlikte degisir). Elit odalari fay arenasinda: yarik var, levha az.
ARENA = {"Room_03": "oda_devrik_kirik", "Room_04": "oda_fay_kirik", "Room_05": "oda_meydan_kirik",
         "Room_Boss_Ilk": "oda_meydan_kirik", "Room_06": "oda_devrik_kirik", "Room_07": "oda_fay_kirik",
         "Room_Elite_Ortak": "oda_fay_kirik", "Room_MiniBoss": "boss_bos_kalip",
         "Route_Human_04": "oda_devrik_kirik", "Route_Human_Elite": "oda_fay_kirik", "Room_Boss_Komutan": "boss_taht_salonu",
         "Route_Demon_04": "oda_devrik_butun", "Route_Demon_Elite": "oda_fay_butun", "Room_Boss_Sovalye": "boss_saray_avlusu"}
yol = os.path.join(P, "AstralSlice", "Data", "AstralArenaCatalog.asset")
t = oku(yol)
for oda_ad, sahne in ARENA.items():
    prefab = os.path.join(P, "AstralSlice", "Prefabs", "Arenas", sahne + ".prefab")
    # katalogdaki ayni prefab'in mevcut kaydindan kok nesnenin fileID'si (her arena zaten en az bir odaya esli)
    var = re.search(r"arena: \{fileID: (\d+), guid: %s, type: 3\}" % guid_of(prefab), t)
    if not var:
        sys.exit("katalogda arena yok: " + sahne)
    satir = "  - room: %s\n    arena: {fileID: %s, guid: %s, type: 3}\n" % (oda_ad, var.group(1), guid_of(prefab))
    eski = re.search(r"^  - room: %s\n    arena: .*\n" % re.escape(oda_ad), t, re.M)
    if eski:
        t = t[:eski.start()] + satir + t[eski.end():]
    else:
        kural = re.search(r"^  rift:\n", t, re.M)  # girdiler yarik kurallarindan once
        t = (t[:kural.start()] + satir + t[kural.start():]) if kural else t.rstrip("\n") + "\n" + satir
yaz(yol, t)

print("Kosu yapisi yazildi: %d yeni oda, %d yer tutucu boss, elit can x%s." % (len(YENI), len(YER_TUTUCU), ELIT_CAN))
print("Ortak: " + " > ".join(ORTAK))
print("Insan rotasi: " + " > ".join(INSAN) + " > Room_Boss_DemonKing")
print("Iblis rotasi: " + " > ".join(IBLIS) + " > Room_Boss_Heroine")
