# -*- coding: utf-8 -*-
"""
Denge 1. tur hesabi: "kac vurusta olur" tablosu (Docs/design/denge-1-tur.md).

Sayilari elle tutmaz; dogrudan oyunun verisinden okur:
  - silah varliklari (ScriptableObjects/Weapons/**.asset): hasar, saldiri araligi, menzil, tur, kendi kombo adimlari
  - WeaponCombatDefinitions.cs: tur ritmi (bekleme/hazirlik carpani), toparlanma carpani, menzil profili, yay, darbe gecikmesi
  - WeaponComboDefaults.cs: kombo adimi bos silahlarin tur varsayilani
  - CombatCoreRules.cs (ActionRules): en kisa toparlanma, toparlanmada saldiriya gecis orani
  - Player.prefab: savurus suresi; HeroFormTuning.asset: Tempo kademesi hasar carpanlari (T0-T3)
  - dusman varliklari (ScriptableObjects/Enemies/**, Bosses/**) + prefab hasar alanlari + EnemyMoveLibrary.cs hamle carpanlari

Kullanim (depo kokunden):
  py -3 Tools/Balance/denge_hesap.py                 # bugunku verinin tablosu (markdown)
  py -3 Tools/Balance/denge_hesap.py --eski 2c4df09  # ayni tablo, eski degerler git'ten okunup yanina yazilir
  py -3 Tools/Balance/denge_hesap.py --denetle        # hedef disi deger varsa cikis kodu 1

Model (PlayerCombat.BeginAttackAction ile ayni):
  hazirlik = adim.windupTime x tur.windupMultiplier + darbe gecikmesi (atilma vurusunda + atilma suresi, darbe gecikmesi yok)
  etkin    = (vurus sayisi - 1) x vuruslar arasi + savurus (0,14 sn)
  ritim    = max(adim.cooldownAfter, silah.attackRate) x tur.cooldownMultiplier x tur.recoveryMultiplier
  adim suresi (sonraki saldirinin yasal ani) = max(ritim, hazirlik + etkin + enKisaToparlanma x gecisOrani)
  Vurus = hasar ani (cok vuruslu adimin her darbesi ayri sayilir). Kombo bastan, kusursuz basisla ve hepsi isabetle dongulenir.
  Kombo bitirisi, Karsilik Gucu, perk, form adim bonusu ve yukseltme seviyesi dahil degil (seviye 0, perksiz).
"""
import argparse
import math
import os
import re
import subprocess
import sys

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
P = "Assets/_Project/"
ESKI_REF = None  # --eski ile git ref


def oku(yol):
    """Depo kokune gore dosya; --eski verildiyse o ref'teki hali."""
    if ESKI_REF:
        try:
            return subprocess.check_output(["git", "show", f"{ESKI_REF}:{yol}"], cwd=KOK).decode("utf-8")
        except subprocess.CalledProcessError:
            return None
    tam = os.path.join(KOK, yol)
    if not os.path.exists(tam):
        return None
    with open(tam, encoding="utf-8") as f:
        return f.read()


def ls(klasor, uzanti=".asset"):
    if ESKI_REF:
        out = subprocess.check_output(["git", "ls-tree", "-r", "--name-only", ESKI_REF, klasor], cwd=KOK).decode("utf-8")
        return sorted(l for l in out.splitlines() if l.endswith(uzanti))
    sonuc = []
    for d, _, fs in os.walk(os.path.join(KOK, klasor)):
        for f in fs:
            if f.endswith(uzanti):
                sonuc.append(os.path.relpath(os.path.join(d, f), KOK).replace("\\", "/"))
    return sorted(sonuc)


def yaml_metin(s):
    """Unity YAML tirnakli kacisli dizesini (\\u0130, \\xC7) coz."""
    s = s.strip()
    if s.startswith('"') and s.endswith('"'):
        s = s[1:-1]
        s = re.sub(r"\\u([0-9A-Fa-f]{4})", lambda m: chr(int(m.group(1), 16)), s)
        s = re.sub(r"\\x([0-9A-Fa-f]{2})", lambda m: chr(int(m.group(1), 16)), s)
    return s


def alan(metin, ad, girinti="  ", varsayilan=None):
    m = re.search(rf"^{girinti}{ad}: (.*)$", metin, re.M)
    return m.group(1).strip() if m else varsayilan


def f(x):
    return float(str(x).rstrip("f"))


# ───────────────────────── koddan okunan tablolar ─────────────────────────

TURLER = ["Unknown", "Sword", "DualBlades", "Greatsword", "Spear", "Katana", "Scythe", "DemonHand", "WarHammer", "DualSwords"]
TUR_TR = {"Sword": "Kılıç", "DualBlades": "Hançer", "Greatsword": "Büyük kılıç", "Spear": "Mızrak", "Katana": "Katana",
          "Scythe": "Tırpan", "DemonHand": "İblis Eli", "WarHammer": "Çekiç", "DualSwords": "Çift kılıç"}


def sozluk_oku(kod, sozluk_adi):
    """`Dictionary<WeaponType, X> Ad = new() { { WeaponType.T, new X { a = 1f, b = 2f } }, ... }` -> {T: {a:1,b:2}}"""
    m = re.search(rf"{sozluk_adi} = new\(\)\s*\{{(.*?)\n\s*\}};", kod, re.S)
    sonuc = {}
    for tur, govde in re.findall(r"\{\s*WeaponType\.(\w+),\s*new \w+\s*\{(.*?)\}\s*\}", m.group(1)):
        d = {}
        for k, v in re.findall(r"(\w+)\s*=\s*([-0-9.]+)f?", govde):
            d[k] = float(v)
        sonuc[tur] = d
    return sonuc


def duz_sozluk_oku(kod, sozluk_adi):
    """`Dictionary<WeaponType, float> Ad = new() { { WeaponType.T, 100f }, ... }`"""
    m = re.search(rf"{sozluk_adi} = new\(\)\s*\{{(.*?)\n\s*\}};", kod, re.S)
    return {t: float(v) for t, v in re.findall(r"WeaponType\.(\w+),\s*([-0-9.]+)f", m.group(1))}


def kombo_varsayilanlari(kod):
    """WeaponComboDefaults.Build: case bloklari -> adim listesi."""
    govde = kod[kod.index("private static ComboStepData[] Build"):]
    sonuc = {}
    # her 'case'/'default' grubunu sirayla ayir
    parcalar = re.split(r"\n\s*(?=case WeaponType\.|default:)", govde)
    bekleyen = []
    for p in parcalar[1:]:
        basliklar = re.findall(r"case WeaponType\.(\w+):", p)
        varsayilan = p.lstrip().startswith("default:")
        adimlar = []
        for tip, args in re.findall(r"\b(Step|Multi)\(([^;]*?)\)(?:,|\s*\n)", p):
            a = [x.strip() for x in args.split(",")]
            if tip == "Step":
                sayilar = [x for x in a if not x.startswith("AttackMotion") and x not in ("finish", "true", "false")]
                adim = dict(tip=0, carpan=f(sayilar[0]), hazirlik=f(sayilar[1]), bekleme=f(sayilar[2]), vurus=1, arasi=0.0)
            else:
                sayilar = [x for x in a if not x.startswith("AttackMotion")]
                adim = dict(tip=1, carpan=f(sayilar[0]), vurus=int(sayilar[1]), arasi=f(sayilar[2]),
                            hazirlik=f(sayilar[3]), bekleme=f(sayilar[4]))
            adim["atilma"] = 0.0
            adimlar.append(adim)
        bekleyen += basliklar
        if adimlar:
            for t in bekleyen:
                sonuc[t] = adimlar
            if varsayilan:
                sonuc["_default"] = adimlar
            bekleyen = []
    return sonuc


def kurallar():
    kod = oku(P + "Scripts/Combat/Core/CombatCoreRules.cs")
    r = {}
    for ad in ("minAttackRecovery", "recoveryToAttackFrom01"):
        r[ad] = f(re.search(rf"public float {ad} = ([0-9.]+f)", kod).group(1))
    oyuncu = oku(P + "Prefabs/Player.prefab")
    r["sweep"] = f(alan(oyuncu, "sweepDuration", "  ", "0.14"))
    r["oyuncuCan"] = f(alan(oyuncu, "maxHealth", "  ", "100"))
    form = oku(P + "Resources/HeroFormTuning.asset")
    r["kademe"] = {}
    for ad in ("none", "human", "demon"):
        blok = form[form.index(f"\n  {ad}:"):]
        m = re.search(r"tierDamageMultipliers:\n((?:\s+- [0-9.]+\n)+)", blok)
        r["kademe"][ad] = [float(x) for x in re.findall(r"- ([0-9.]+)", m.group(1))]
    return r


# ───────────────────────── silahlar ─────────────────────────

def kombo_adimlari_asset(metin):
    if re.search(r"^  comboSteps: \[\]", metin, re.M):
        return []
    m = re.search(r"^  comboSteps:\n(.*?)(?=^  \w)", metin, re.S | re.M)
    if not m:
        return []
    adimlar = []
    for blok in re.split(r"^  - ", m.group(1), flags=re.M)[1:]:
        g = lambda k, v="0": f(alan("    " + blok, k, "    ", v))
        adimlar.append(dict(tip=int(g("type")), carpan=g("damageMultiplier", "1"), hazirlik=g("windupTime"),
                            bekleme=g("cooldownAfter"), vurus=max(1, int(g("hitCount"))) if int(g("type")) == 1 else 1,
                            arasi=g("timeBetweenHits"), atilma=g("dashDuration"), etkin=g("activeTime"),
                            toparlanma=g("recoveryTime")))
    return adimlar


def silahlar():
    kod = oku(P + "Scripts/ScriptableObjects_Data/WeaponCombatDefinitions.cs")
    ritim = sozluk_oku(kod, "AttackRhythmProfiles")
    menzil = sozluk_oku(kod, "RangeProfiles")
    toparlanma = sozluk_oku(kod, "RecoveryProfiles")
    denge = sozluk_oku(kod, "StabilityProfiles")
    yay = duz_sozluk_oku(kod, "ArcDegrees")
    gecikme = duz_sozluk_oku(kod, "ImpactLeads")
    kombolar = kombo_varsayilanlari(oku(P + "Scripts/ScriptableObjects_Data/WeaponComboDefaults.cs"))
    liste = []
    for yol in ls(P + "ScriptableObjects/Weapons"):
        if "/Kits/" in yol:
            continue
        m = oku(yol)
        if m is None or "weaponType:" not in m:
            continue
        tur = TURLER[int(alan(m, "weaponType"))]
        if "overrideDefaultProfile: 1" in m:
            print(f"UYARI: {yol} profil ezmesi kullaniyor; hesap tur varsayilanini kullanir", file=sys.stderr)
        adimlar = kombo_adimlari_asset(m) or kombolar.get(tur, kombolar["_default"])
        liste.append(dict(
            yol=yol, ad=yaml_metin(alan(m, "displayNameTr") or alan(m, "weaponName")), tur=tur,
            hasar=f(alan(m, "damage")), aralik=f(alan(m, "attackRate")), menzil=f(alan(m, "range")),
            ofset=f(alan(m, "attackOffset")), fiyat=int(alan(m, "price", "  ", "0")), adimlar=adimlar,
            kendi_kombo=bool(kombo_adimlari_asset(m)),
            bekleme_c=ritim[tur]["cooldownMultiplier"], hazirlik_c=ritim[tur]["windupMultiplier"],
            toparlanma_c=toparlanma[tur]["recoveryMultiplier"], menzil_c=menzil[tur]["rangeMultiplier"],
            ofset_b=menzil[tur].get("attackOffsetBonus", 0.0), yay=yay[tur], gecikme=gecikme[tur],
            denge_c=denge[tur]["stabilityDamageMultiplier"]))
    return liste


def adim_sureleri(s, r):
    """Her kombo adiminin baslangicindan sonraki saldirinin yasal anina kadar gecen sure (sn)."""
    sureler = []
    for a in s["adimlar"]:
        atilma = a["tip"] == 2
        hazirlik = max(0.0, a["hazirlik"] * s["hazirlik_c"]) + (a.get("atilma", 0.0) if atilma else s["gecikme"])
        etkin = a.get("etkin", 0.0) or ((a["vurus"] - 1) * max(0.01, a["arasi"]) + r["sweep"])
        ritim = max(a["bekleme"], s["aralik"]) * max(0.15, s["bekleme_c"] * s["toparlanma_c"])
        t = r["recoveryToAttackFrom01"]
        if a.get("toparlanma", 0.0) > 0:
            sureler.append(hazirlik + etkin + a["toparlanma"] * t)
        else:
            toparlanma = max(r["minAttackRecovery"], (ritim - hazirlik - etkin) / max(0.05, t))
            sureler.append(hazirlik + etkin + toparlanma * t)
    return sureler


def vurus_dizisi(s):
    """Kombo boyunca hasar anlarinin carpanlari (tek dongu)."""
    d = []
    for a in s["adimlar"]:
        n = a["vurus"] if a["tip"] == 1 else 1
        d += [a["carpan"] / n] * n
    return d


def kac_vurus(s, can, kademe=1.0):
    """Kombo bastan dongulenirken can kac hasar aninda biter (vurus, tus basisi)."""
    dizi = vurus_dizisi(s)
    basis_dizi = []
    for i, a in enumerate(s["adimlar"]):
        basis_dizi += [i] * (a["vurus"] if a["tip"] == 1 else 1)
    toplam, vurus, basis, son = 0.0, 0, 0, -1
    i = 0
    while toplam < can - 1e-6 and vurus < 999:
        toplam += s["hasar"] * dizi[i % len(dizi)] * kademe
        vurus += 1
        adim_kimligi = (i // len(dizi), basis_dizi[i % len(dizi)])
        if adim_kimligi != son:
            basis += 1
            son = adim_kimligi
        i += 1
    return vurus, basis


def saniyelik(s, r, kademe=1.0):
    return s["hasar"] * sum(vurus_dizisi(s)) * kademe / sum(adim_sureleri(s, r))


def erisim(s):
    return s["ofset"] + s["ofset_b"] + s["menzil"] * s["menzil_c"]


# ───────────────────────── dusmanlar ─────────────────────────

ARKETIP = {"Melee": "Melee", "Duelist": "Duelist", "Warden": "Warden", "Assassin": "Assassin", "Caster": "Caster",
           "Trapper": "Trapper", "Resonator": "Resonator", "Berserker": "Berserker", "Colossus": "Colossus",
           "Dasher": "Dasher", "Deadeye": "Deadeye", "Kamikaze": "Kamikaze", "WardenLinker": "WardenLinker"}
TR_AD = {"Melee": "Piyade", "Duelist": "Düellocu", "Warden": "Muhafız", "Assassin": "Suikastçı", "Caster": "Başsız Kâhin",
         "Trapper": "Dikişçi", "Resonator": "Çatlak Çan", "Berserker": "Vahşi", "Colossus": "Dev", "Dasher": "Kıymık Sırtlı",
         "Deadeye": "Yatay Göz", "Kamikaze": "Kapanan Halka", "WardenLinker": "Kilit Yüzlü"}
ROL = {"Kamikaze": "Kalabalık", "Assassin": "Kalabalık", "Dasher": "Kalabalık",
       "Melee": "Standart", "Caster": "Standart", "Deadeye": "Standart", "Trapper": "Standart", "Resonator": "Standart",
       "WardenLinker": "Standart", "Warden": "Dayanıklı", "Duelist": "Dayanıklı", "Berserker": "Ağır (Dalga 3)",
       "Colossus": "Ağır (Dalga 3)"}
# Mini boss (2A, kosu-yapisi.md): verisinde combatClass 2; boss govdesini kullanir ama daha kisa bant.
ROL_HEDEF = {"Kalabalık": (2, 3), "Standart": (4, 5), "Dayanıklı": (7, 9), "Mini boss": (25, 35), "Boss": (40, 60)}
# Bilerek bu turda cozulmeyenler (belgede "Bilinen aciklar"): Vahsi'nin uc agir zinciri tek tabanla banda sigmaz;
# Vahsi Dalga 3'te (3D) yeniden ele alinir. Tabloda gorunur, --denetle'yi kirmaz.
BILINEN_ACIK = {"Berserker"}
HAFIF_ESIK = 0.75  # hafif tehdit hamlesinin carpani bunun altindaysa "hafif" (itme, kalkan vurusu)
HASAR_HEDEF = {"hafif": (6, 8), "normal": (10, 14), "ağır": (18, 25), "boss": (15, 30)}

# Hamle hasarini EnemySO.damage yerine prefab alaninden alan hamleler (EnemyX.MoveDamage).
# (prefab alani, hamle id (None = butun hamleler), sinif)
OZEL_HASAR = {"Kamikaze": ("explosionDamage", None, "ağır"), "Resonator": ("soundBurstDamage", "sound_burst", "hafif")}


def hamleler():
    kod = oku(P + "Scripts/Enemy/Brain/EnemyMoveLibrary.cs")
    sonuc = {}
    bloklar = re.split(r"\n    public static (?:List<AttackDefinition>|void) ", kod)
    for b in bloklar[1:]:
        ad = re.match(r"(\w+)\(", b).group(1)
        if ad not in ARKETIP:
            continue
        sonuc[ad] = []
        for m in re.finditer(r'\bA\("(\w+)",\s*\w+,\s*ThreatWeight\.(\w+),((?:\s*[-0-9.]+f,){7})\s*([-0-9.]+)f', b):
            sonuc[ad].append(dict(id=m.group(1), agirlik=m.group(2), carpan=float(m.group(4))))
    return sonuc


def hamle_sinifi(h):
    if h["agirlik"] in ("Heavy", "Area"):
        return "ağır"
    return "hafif" if h["carpan"] < HAFIF_ESIK else "normal"


def guid_haritasi():
    harita = {}
    for kl in (P + "Prefabs/Enemies", P + "ScriptableObjects/Bosses"):
        for yol in ls(kl, ".meta"):
            m = oku(yol)
            g = re.search(r"guid: ([0-9a-f]+)", m or "")
            if g:
                harita[g.group(1)] = yol[:-5]
    return harita


def arketip_bul(prefab_metin):
    for ad in re.findall(r"m_EditorClassIdentifier: Assembly-CSharp::Enemy(\w+)\n", prefab_metin or ""):
        if ad in ARKETIP or ad == "Boss":
            return ad
    return None


def dusmanlar():
    gh = guid_haritasi()
    hl = hamleler()
    liste = []
    for yol in ls(P + "ScriptableObjects/Enemies") + []:
        if "/Elite/" in yol:
            continue
        m = oku(yol)
        if not m or "maxHealth:" not in m or "Dummy" in yol:
            continue
        pg = re.search(r"^  prefab: \{fileID: \d+, guid: ([0-9a-f]+)", m, re.M)
        prefab_yol = gh.get(pg.group(1)) if pg else None
        prefab = oku(prefab_yol) if prefab_yol else None
        bp = re.search(r"^  bossProfile: \{fileID: \d+, guid: ([0-9a-f]+)", m, re.M)
        boss = gh.get(bp.group(1)) if bp else None
        ark = arketip_bul(prefab)
        d = dict(yol=yol, ad=yaml_metin(alan(m, "enemyName")), can=f(alan(m, "maxHealth")), hasar=f(alan(m, "damage")),
                 arketip=ark, prefab=prefab_yol, boss=boss)
        if boss or ark == "Boss":
            d["rol"] = "Mini boss" if alan(m, "combatClass") == "2" else "Boss"
            bm = oku(boss) if boss else ""
            d["hamleler"] = [dict(id=f"boss_{i}", agirlik="Boss", carpan=float(x))
                             for i, x in enumerate(re.findall(r"^\s+damageMultiplier: ([0-9.]+)", bm or "", re.M))]
        else:
            if ark is None or ark == "Dummy":
                continue
            d["rol"] = ROL.get(ark, "?")
            d["tr"] = TR_AD.get(ark, d["ad"])
            d["hasar_kaynak"] = "EnemySO.damage"
            d["hamleler"] = list(hl.get(ark, []))
            if ark in OZEL_HASAR:
                fld, hid, _ = OZEL_HASAR[ark]
                d["ozel"] = (fld, f(alan(prefab, fld)), hid, OZEL_HASAR[ark][2])
            if ark == "Warden":
                d["ozel_warden"] = dict(punish=f(alan(prefab, "closePunishDamage")), carpma=f(alan(prefab, "collisionDamage")))
        liste.append(d)
    return liste


def hamle_hasarlari(d, taban_ezme=None):
    """(hamle id, sinif, hasar) listesi."""
    taban = d["hasar"] if taban_ezme is None else taban_ezme
    sonuc = []
    for h in d["hamleler"]:
        if d["rol"] in ("Boss", "Mini boss"):
            sonuc.append((h["id"], "boss", taban * h["carpan"]))
            continue
        hd = taban * h["carpan"]
        sinif = hamle_sinifi(h)
        if "ozel" in d and (d["ozel"][2] is None or d["ozel"][2] == h["id"]):
            hd, sinif = d["ozel"][1], d["ozel"][3]
        if "ozel_warden" in d and h["id"] == "punish":
            hd = d["ozel_warden"]["punish"]
        sonuc.append((h["id"], sinif, hd))
    if "ozel" in d and d["ozel"][2] is None and not d["hamleler"]:
        sonuc.append((d["ozel"][0], "ağır", d["ozel"][1]))
    if "ozel_warden" in d:
        sonuc.append(("berserk_charge", "ağır", d["ozel_warden"]["carpma"]))
    return sonuc


# ───────────────────────── rapor ─────────────────────────

def sayi(x, n=1):
    s = f"{x:.{n}f}".replace(".", ",")
    return s[:-2] if n and s.endswith(",0") else s


def rapor(eski=None):
    r = kurallar()
    sl = silahlar()
    dl = dusmanlar()
    kademe = r["kademe"]["none"]
    referans = next(s for s in sl if s["yol"].endswith("Weapon_Starter.asset"))
    ref_sn = saniyelik(referans, r)
    piyade = next(d for d in dl if d.get("arketip") == "Melee")
    satirlar = []
    hatalar = []

    satirlar.append(f"Referans: {referans['ad']} T0 saniyelik hasarı **{sayi(ref_sn)}**; bant ±%20 = {sayi(ref_sn*0.8)}–{sayi(ref_sn*1.2)}. "
                    f"Piyade canı {sayi(piyade['can'],0)}. Tempo kademesi hasar çarpanları (formsuz): "
                    + ", ".join(f"T{i} ×{sayi(k,2)}" for i, k in enumerate(kademe)) + ".")
    satirlar.append("")
    satirlar.append("### Silahlar")
    satirlar.append("")
    satirlar.append("| Silah | Tür | Hasar | Aralık (sn) | Erişim | Yay | Kombo çarpanları | Döngü (sn) | Sn. hasar T0 | Bant | Piyade T0 / T1 / T2 / T3 (vuruş) | Tuş (T0) | Hedef |")
    satirlar.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    HEDEF = silah_hedefleri()
    eski_map = {e["yol"]: e for e in (eski or {}).get("silah", [])}
    for s in sorted(sl, key=lambda x: (TURLER.index(x["tur"]), x["ad"])):
        sn = saniyelik(s, r)
        oran = sn / ref_sn
        vuruslar = [kac_vurus(s, piyade["can"], k)[0] for k in kademe]
        tus = kac_vurus(s, piyade["can"])[1]
        hedef = HEDEF.get(s["tur"])
        tamam_v = hedef is None or hedef[0] <= vuruslar[0] <= hedef[1]
        tamam_b = 0.8 - 1e-6 <= oran <= 1.2 + 1e-6
        if not tamam_v:
            hatalar.append(f"{s['ad']}: Piyade T0 {vuruslar[0]} vuruş, hedef {hedef}")
        if not tamam_b:
            hatalar.append(f"{s['ad']}: saniyelik hasar oranı {oran:.2f} bant dışı")
        e = eski_map.get(s["yol"])
        def ek(yeni, eski_v, n=2):
            return sayi(yeni, n) if e is None or abs(yeni - eski_v) < 1e-6 else f"{sayi(eski_v, n)} → **{sayi(yeni, n)}**"
        kombo = " · ".join(sayi(a["carpan"], 2) + (f"×{a['vurus']}" if a["tip"] == 1 else "") + ("ᵃ" if a["tip"] == 2 else "")
                           for a in s["adimlar"])
        sn_s = sayi(sn) if e is None else f"{sayi(e['sn'])} → **{sayi(sn)}**"
        v_s = " / ".join(map(str, vuruslar)) if e is None else f"{' / '.join(map(str, e['vurus']))} → **{' / '.join(map(str, vuruslar))}**"
        hd = "—" if hedef is None else (f"{hedef[0]}" if hedef[0] == hedef[1] else f"{hedef[0]}–{hedef[1]}")
        satirlar.append(f"| {s['ad']} | {TUR_TR[s['tur']]} | {ek(s['hasar'], e['hasar'] if e else 0, 1)} | {ek(s['aralik'], e['aralik'] if e else 0)} | "
                        f"{ek(erisim(s), e['erisim'] if e else 0)} | {sayi(s['yay'],0)}° | {kombo} | {sayi(sum(adim_sureleri(s, r)),2)} | {sn_s} | "
                        f"{'✓' if tamam_b else '✗'} {sayi(oran*100,0)}% | {v_s} | {tus} | {hd} {'✓' if tamam_v else '✗'} |")
    satirlar.append("")
    satirlar.append("ᵃ atılma vuruşu. Erişim = attackOffset + tür ofseti + menzil × tür menzil çarpanı. "
                    "Vuruş = hasar anı (çok vuruşlu adımın her darbesi ayrı), Tuş = kaç kez saldırıya basıldı.")
    satirlar.append("")

    satirlar.append("### Moblar: kılıçla kaç vuruş (Yetim Çelik)")
    satirlar.append("")
    satirlar.append("| Mob | Veri | Rol | Can | Gard | T0 | T1 | T2 | T3 | Hedef (T0) |")
    satirlar.append("|---|---|---|---|---|---|---|---|---|---|")
    eski_d = {e["yol"]: e for e in (eski or {}).get("dusman", [])}
    for d in sorted(dl, key=lambda x: (["Kalabalık", "Standart", "Dayanıklı", "Ağır (Dalga 3)", "Mini boss", "Boss"].index(x["rol"]), x["can"])):
        vur = [kac_vurus(referans, d["can"], k)[0] for k in kademe]
        hedef = ROL_HEDEF.get(d["rol"])
        tamam = hedef is None or hedef[0] <= vur[0] <= hedef[1]
        if not tamam:
            hatalar.append(f"{d.get('tr', d['ad'])}: kılıçla {vur[0]} vuruş, hedef {hedef}")
        e = eski_d.get(d["yol"])
        can_s = sayi(d["can"], 0) if not e or e["can"] == d["can"] else f"{sayi(e['can'],0)} → **{sayi(d['can'],0)}**"
        v0 = str(vur[0]) if not e or e["v0"] == vur[0] else f"{e['v0']} → **{vur[0]}**"
        gard = gard_ozeti(d, referans)
        satirlar.append(f"| {d.get('tr', d['ad'])} | `{os.path.basename(d['yol'])[:-6]}` | {d['rol']} | {can_s} | {gard} | {v0} | {vur[1]} | {vur[2]} | {vur[3]} | "
                        f"{'—' if not hedef else f'{hedef[0]}–{hedef[1]}'} {'✓' if tamam else '✗'} |")
    satirlar.append("")

    satirlar.append("### Düşman hasarı (oyuncu canı %s)" % sayi(r["oyuncuCan"], 0))
    satirlar.append("")
    satirlar.append("Sınıf: ağır/alan tehdidi (kızıl, Parry'lenmez) = ağır 18–25; hafif tehdit ve çarpan < 0,75 (itme, kalkan vuruşu) = hafif 6–8; "
                    "diğer hafif tehdit = normal 10–14; boss 15–30. Değer ekranda yuvarlandığı haliyle denetlenir. Taban = `EnemySO.damage` "
                    "(Kapanan Halka patlaması ve Çatlak Çan ses patlaması prefab alanından, Muhafız ceza ve çarpma vuruşu prefab alanından).")
    satirlar.append("")
    satirlar.append("| Mob | Taban | Hesaplanan en iyi taban | Hafif | Normal | Ağır / boss | Hedef dışı |")
    satirlar.append("|---|---|---|---|---|---|---|")
    for d in sorted(dl, key=lambda x: (["Kalabalık", "Standart", "Dayanıklı", "Ağır (Dalga 3)", "Mini boss", "Boss"].index(x["rol"]), x["can"])):
        hh = hamle_hasarlari(d)
        gr = {"hafif": [], "normal": [], "ağır": [], "boss": []}
        disari = []
        for hid, sinif, hd in hh:
            gr[sinif].append(hd)
            lo, hi = HASAR_HEDEF[sinif]
            if not hedefte(hd, sinif):
                disari.append(f"{hid} {sayi(hd)}" + (" (bilinen açık)" if d.get("arketip") in BILINEN_ACIK else ""))
        if disari and d.get("arketip") not in BILINEN_ACIK:
            hatalar.append(f"{d.get('tr', d['ad'])} hasar hedef dışı: {', '.join(disari)}")
        aralik = lambda v: "—" if not v else (sayi(min(v)) if abs(min(v) - max(v)) < 0.05 else f"{sayi(min(v))}–{sayi(max(v))}")
        taban = d["hasar"]
        e = eski_d.get(d["yol"])
        oneri = taban_oner(d)
        taban_s = sayi(taban) if not e or abs(e["taban"] - taban) < 1e-6 else f"{sayi(e['taban'])} → **{sayi(taban)}**"
        oneri_s = "—" if not oneri else f"{sayi(oneri[0])} ({oneri[1]}/{oneri[2]} hamle bantta)"
        satirlar.append(f"| {d.get('tr', d['ad'])} | {taban_s} | {oneri_s} | {aralik(gr['hafif'])} | {aralik(gr['normal'])} | "
                        f"{aralik(gr['ağır'] + gr['boss'])} | {', '.join(disari) or '—'} |")
    satirlar.append("")
    return satirlar, hatalar, dict(silah=[dict(yol=s["yol"], hasar=s["hasar"], aralik=s["aralik"], erisim=erisim(s),
                                                 sn=saniyelik(s, r), vurus=[kac_vurus(s, piyade["can"], k)[0] for k in kademe]) for s in sl],
                                     dusman=[dict(yol=d["yol"], can=d["can"], v0=kac_vurus(referans, d["can"])[0],
                                                  taban=d["hasar"]) for d in dl])


def hedefte(hd, sinif):
    """Ekranda yuvarlanan deger hedef bandinda mi."""
    lo, hi = HASAR_HEDEF[sinif]
    return lo <= round(hd + 1e-9) <= hi


def taban_oner(d):
    """Hamle carpanlarina gore en cok hamleyi bandina sokan taban hasar (esitlikte bant ortasina en yakin)."""
    hh = hamle_hasarlari(d, 1.0)
    if not hh or all(h[0] in ("berserk_charge",) or (("ozel" in d) and (d["ozel"][2] is None or d["ozel"][2] == h[0])) for h in hh):
        return None
    en_iyi = None
    for i in range(40, 401):
        b = i / 10
        t = hamle_hasarlari(d, b)
        icerde = sum(1 for _, sn, hd in t if hedefte(hd, sn))
        sapma = sum(abs(hd - sum(HASAR_HEDEF[sn]) / 2) for _, sn, hd in t)
        anahtar = (-icerde, sapma)
        if en_iyi is None or anahtar < en_iyi[0]:
            en_iyi = (anahtar, b, icerde, len(t))
    return en_iyi[1], en_iyi[2], en_iyi[3]


def gard_profili(d):
    """(kapasite, onden can carpani, gard hasar carpani) koddaki DefaultGuardProfile'dan; gardsizsa None."""
    ark = d.get("arketip")
    if ark == "Warden":
        kod = oku(P + "Scripts/Enemy/EnemyWarden.cs")
        g = kod[kod.index("DefaultGuardProfile"):]
        return (f(re.search(r"capacity = ([0-9.]+f)", g).group(1)), f(re.search(r"healthReduction = ([0-9.]+f)", g).group(1)),
                f(re.search(r"guardDamageMultiplier = ([0-9.]+f)", g).group(1)))
    if ark == "Duelist":
        kod = oku(P + "Scripts/Enemy/EnemyDuelist.cs")
        g = kod[kod.index("DefaultGuardProfile"):]
        blok = int(f(alan(oku(d["prefab"]), "blocksToBreakGuard", "  ", "3")))
        return (blok * f(re.search(r"blocksToBreakGuard\) \* ([0-9.]+f)", g).group(1)), f(re.search(r"healthReduction = ([0-9.]+f)", g).group(1)),
                f(re.search(r"guardDamageMultiplier = ([0-9.]+f)", g).group(1)))
    return None


def gard_kirma(silah, profil):
    """Gard kalkikken onden vuran silah gardi kac vurusta kirar (gard hasari = can hasari x gard carpani)."""
    if not profil:
        return None
    dizi = vurus_dizisi(silah)
    toplam, i = 0.0, 0
    while toplam < profil[0] - 1e-6 and i < 999:
        toplam += silah["hasar"] * dizi[i % len(dizi)] * profil[2]
        i += 1
    return i


def gard_ozeti(d, silah=None):
    p = gard_profili(d)
    if not p:
        return "—"
    kir = f", kılıç {gard_kirma(silah, p)} vuruşta kırar" if silah else ""
    return f"{sayi(p[0])} (önden can ×{sayi(1 - p[1], 2)}{kir})"


def silah_hedefleri():
    """Belgedeki hedef tablosu (Piyade, T0, vurus): tur -> (en az, en cok)."""
    return {"Sword": (5, 5), "DualBlades": (8, 8), "DualSwords": (7, 7), "Katana": (5, 5), "Spear": (5, 5),
            "Scythe": (4, 4), "Greatsword": (2, 3), "WarHammer": (2, 2)}


def main():
    global ESKI_REF
    ap = argparse.ArgumentParser()
    ap.add_argument("--eski", help="karsilastirma icin git ref'i (eski degerler)")
    ap.add_argument("--denetle", action="store_true", help="hedef disi deger varsa cikis kodu 1")
    a = ap.parse_args()
    eski = None
    if a.eski:
        ESKI_REF = a.eski
        _, _, eski = rapor()
        ESKI_REF = None
    satirlar, hatalar, _ = rapor(eski)
    sys.stdout.reconfigure(encoding="utf-8")
    print("\n".join(satirlar))
    print("### Hedef dışı")
    print()
    print("\n".join(f"- {h}" for h in hatalar) if hatalar else "- yok")
    if a.denetle and hatalar:
        sys.exit(1)


if __name__ == "__main__":
    main()
