# -*- coding: utf-8 -*-
"""
K30/K33 ekonomi olcumu: Unity ScriptableObject YAML varliklarini olcum programinin okuyacagi tek JSON'a cevirir.
Yalniz OKUR; hicbir varliga yazmaz. Cikti: Docs/design/olcum-verileri/k30-k33/ekonomi-veri.json
Kullanim: py -3 Tools/EkonomiOlcum/veri_cevir.py <depo koku> <cikti.json>
"""
import json, os, re, sys, struct
import yaml

ROOT = sys.argv[1]
OUT = sys.argv[2]
P = os.path.join(ROOT, "Assets", "_Project")


def kit_weapon_ids():
    """WeaponKitCatalog.KitIdForWeapon'daki 'case WeaponIds.X' satirlari -> WeaponIds.cs sabit degerleri (salt okuma)."""
    s = os.path.join(P, "Scripts")
    consts = dict(re.findall(r'public const string (\w+) = "([^"]+)"', open(os.path.join(s, "ScriptableObjects_Data", "WeaponIds.cs"), encoding="utf-8").read()))
    cat = open(os.path.join(s, "Player", "Kits", "WeaponKitCatalog.cs"), encoding="utf-8").read()
    body = cat[cat.index("KitIdForWeapon(string weaponId)"):]
    body = body[:body.index("default")]
    return {consts[n] for n in re.findall(r"case WeaponIds\.(\w+):", body) if n in consts}


KIT_WEAPON_IDS = kit_weapon_ids()


# ---------------------------------------------------------------- yardimcilar
def all_metas():
    m = {}
    for dp, dn, fn in os.walk(os.path.join(ROOT, "Assets")):
        for f in fn:
            if f.endswith(".meta"):
                full = os.path.join(dp, f)
                try:
                    with open(full, encoding="utf-8", errors="replace") as h:
                        for line in h:
                            if line.startswith("guid:"):
                                m[line.split()[1].strip()] = full[:-5]
                                break
                except OSError:
                    pass
    return m


GUID = all_metas()
ANOMALIES = []


def rel(p):
    return os.path.relpath(p, ROOT).replace("\\", "/")


def load_so(path):
    """Tek belgeli ScriptableObject: Unity etiketlerini atip MonoBehaviour govdesini dondurur."""
    with open(path, encoding="utf-8") as h:
        text = h.read()
    text = re.sub(r"^%TAG.*$", "", text, flags=re.M)
    text = re.sub(r"^--- !u!\d+ &-?\d+.*$", "---", text, flags=re.M)
    docs = [d for d in yaml.safe_load_all(text) if d]
    for d in docs:
        if "MonoBehaviour" in d:
            return d["MonoBehaviour"]
    return docs[0] if docs else {}


def load_multi(path):
    with open(path, encoding="utf-8", errors="replace") as h:
        text = h.read()
    text = re.sub(r"^%TAG.*$", "", text, flags=re.M)
    text = re.sub(r"^--- !u!\d+ &-?\d+.*$", "---", text, flags=re.M)
    return [d for d in yaml.safe_load_all(text) if d]


def ref_guid(r):
    if isinstance(r, dict) and r.get("fileID", 0) not in (0, None) and r.get("guid"):
        return r["guid"]
    return None


def asset_name(r):
    g = ref_guid(r)
    if not g or g not in GUID:
        return None
    return os.path.splitext(os.path.basename(GUID[g]))[0]


def decode_int_array(v, label=""):
    """Unity int[] serilestirmesi: liste ya da hex dizgisi (little-endian int32)."""
    if v is None:
        return None
    if isinstance(v, list):
        return [int(x) for x in v]
    s = str(v).strip()
    if s == "":
        return []
    clean = re.sub(r"[^0-9a-fA-F]", "", s)
    if clean != s:
        ANOMALIES.append(label + ": int[] hex dizgisinde onaltilik olmayan karakter atildi: ..." + s[-12:])
    clean = clean[: len(clean) - len(clean) % 8]
    b = bytes.fromhex(clean)
    return [struct.unpack("<i", b[i:i + 4])[0] for i in range(0, len(b) - len(b) % 4, 4)]


def decode_float_array(v):
    if v is None:
        return None
    if isinstance(v, list):
        return [float(x) for x in v]
    s = str(v).strip()
    if s == "":
        return []
    b = bytes.fromhex(s)
    return [struct.unpack("<f", b[i:i + 4])[0] for i in range(0, len(b) - len(b) % 4, 4)]


def script_guid(class_name):
    for g, p in GUID.items():
        if p.endswith(os.sep + class_name + ".cs") or p.endswith("/" + class_name + ".cs"):
            return g
    return None


SCRIPT = {c: script_guid(c) for c in ["EnemyBase", "EnemyBoss", "EnemyDuelist", "EnemyWarden", "EnemyBerserker",
                                       "EnemyAssassin", "RoomLayout", "EnemyBrain"]}
# EnemyBase'ten tureyen her betik EnemyBase sayilir (GetComponent<EnemyBase> alt siniflari da bulur).
ENEMY_SCRIPTS = set()
for dp, dn, fn in os.walk(os.path.join(P, "Scripts")):
    for f in fn:
        if f.endswith(".cs"):
            try:
                src = open(os.path.join(dp, f), encoding="utf-8", errors="replace").read()
            except OSError:
                continue
            for m in re.finditer(r"class\s+(\w+)\s*:\s*(EnemyBase|EnemyBrain)\b", src):
                g = script_guid(m.group(1))
                if g:
                    ENEMY_SCRIPTS.add(g)
if SCRIPT["EnemyBase"]:
    ENEMY_SCRIPTS.add(SCRIPT["EnemyBase"])
if SCRIPT["EnemyBrain"]:
    ENEMY_SCRIPTS.add(SCRIPT["EnemyBrain"])


def prefab_scripts(guid, depth=0):
    """Prefab kok nesnesindeki (ve varyant kaynaklarindaki) MonoBehaviour betik guid'leri."""
    if not guid or guid not in GUID or depth > 4:
        return set()
    path = GUID[guid]
    # Model (FBX) kaynakli varyant: betik tasimaz, ikili dosyadir.
    if not os.path.exists(path) or not path.endswith(".prefab"):
        return set()
    out = set()
    for d in load_multi(path):
        mb = d.get("MonoBehaviour")
        if mb:
            g = ref_guid(mb.get("m_Script"))
            if g:
                out.add(g)
        pi = d.get("PrefabInstance")
        if pi:
            src = ref_guid(pi.get("m_SourcePrefab"))
            out |= prefab_scripts(src, depth + 1)
    return out


def prefab_door_count(guid):
    if not guid or guid not in GUID:
        return None
    for d in load_multi(GUID[guid]):
        mb = d.get("MonoBehaviour")
        if mb and ref_guid(mb.get("m_Script")) == SCRIPT["RoomLayout"]:
            doors = mb.get("rewardDoors") or []
            return len(doors)
    return None


# ---------------------------------------------------------------- dusmanlar
boss_mirror = {}
enemies = {}
for dp, dn, fn in os.walk(os.path.join(P, "ScriptableObjects", "Enemies")):
    for f in sorted(fn):
        if not f.endswith(".asset"):
            continue
        path = os.path.join(dp, f)
        d = load_so(path)
        if "goldDrop" not in d:  # Enemies/Elite altindaki EliteProfileSO varliklari dusman degildir
            continue
        name = d.get("m_Name")
        pg = ref_guid(d.get("prefab"))
        scripts = prefab_scripts(pg)
        bp = ref_guid(d.get("bossProfile"))
        mirror = False
        if bp and bp in GUID:
            mirror = bool(int(load_so(GUID[bp]).get("isMirror", 0) or 0))
        enemies[name] = {
            "file": rel(path),
            "enemyName": d.get("enemyName"),
            "hasPrefab": pg is not None,
            "prefabHasEnemyBase": bool(scripts & ENEMY_SCRIPTS),
            "prefabHasEnemyBoss": SCRIPT["EnemyBoss"] in scripts,
            "duelCapable": bool(scripts & {SCRIPT[c] for c in ["EnemyDuelist", "EnemyWarden", "EnemyBerserker", "EnemyAssassin"]}),
            "maxHealth": float(d.get("maxHealth", 100)),
            "damage": float(d.get("damage", 10)),
            "moveSpeed": float(d.get("moveSpeed", 3.5)),
            "attackRange": float(d.get("attackRange", 1.5)),
            "goldDrop": int(d.get("goldDrop", 5)),
            "countsForProgression": bool(int(d.get("countsForProgression", 1))),
            "eliteEligible": bool(int(d.get("eliteEligible", 1))),
            "eliteCostMultiplier": float(d.get("eliteCostMultiplier", 1)),
            "combatClass": int(d.get("combatClass", 0)),
            "faction": int(d.get("faction", 0)),
            "routeCounterpart": asset_name(d.get("routeCounterpart")),
            "hasBossProfile": bp is not None,
            "bossIsMirror": mirror,
            "lootTable": asset_name(d.get("lootTable")),
        }

# ---------------------------------------------------------------- ganimet tablolari
loot = {}
for f in sorted(os.listdir(os.path.join(P, "ScriptableObjects", "Loot"))):
    if not f.endswith(".asset"):
        continue
    d = load_so(os.path.join(P, "ScriptableObjects", "Loot", f))
    loot[d["m_Name"]] = {
        "dropChance": float(d.get("dropChance", 1)),
        "rolls": int(d.get("rolls", 1)),
        "maxBiasMultiplier": float(d.get("maxBiasMultiplier", 4)),
        "entries": [{
            "itemId": e.get("itemId"), "weight": float(e.get("weight", 1)),
            "minCount": int(e.get("minCount", 1)), "maxCount": int(e.get("maxCount", 1)),
            "biases": [{"key": int(b.get("key", 0)), "weaponType": int(b.get("weaponType", 0)),
                        "multiplier": float(b.get("multiplier", 1))} for b in (e.get("biases") or [])],
        } for e in (d.get("entries") or [])],
        "guaranteed": [{"itemId": g.get("itemId"), "count": int(g.get("count", 1)),
                        "onlyIfNotOwned": bool(int(g.get("onlyIfNotOwned", 1)))} for g in (d.get("guaranteed") or [])],
    }

# ---------------------------------------------------------------- elit profilleri (ad ve mekanik: tekrar anahtari)
elite_profiles = {}
for f in sorted(os.listdir(os.path.join(P, "ScriptableObjects", "Enemies", "Elite"))):
    if f.endswith(".asset"):
        d = load_so(os.path.join(P, "ScriptableObjects", "Enemies", "Elite", f))
        elite_profiles[d["m_Name"]] = {"eliteMechanicType": int(d.get("eliteMechanicType", 0) or 0)}

# ---------------------------------------------------------------- odalar
rooms = {}
for sub in ["Rooms", os.path.join("Rooms", "Route")]:
    base = os.path.join(P, "ScriptableObjects", sub)
    for f in sorted(os.listdir(base)):
        if not f.endswith(".asset"):
            continue
        path = os.path.join(base, f)
        d = load_so(path)
        waves = []
        for w in (d.get("waves") or []):
            groups = []
            for g in (w.get("enemyGroups") or []):
                groups.append({
                    "enemy": asset_name(g.get("enemyType")),
                    "eliteSpawnMode": int(g.get("eliteSpawnMode", 0)),
                    "eliteChance": float(g.get("eliteChance", 0.15)),
                    "isElite": bool(int(g.get("isElite", 0))),
                    "eliteProfile": asset_name(g.get("eliteProfile")),
                    "count": int(g.get("count", 0)),
                    "spawnDelay": float(g.get("spawnDelay", 0.5)),
                })
            waves.append({"waveDelay": float(w.get("waveDelay", 1)), "groups": groups})
        cfg = d.get("eliteSpawnConfig")
        pg = ref_guid(d.get("roomPrefab"))
        rooms[d["m_Name"]] = {
            "file": rel(path),
            "roomName": d.get("roomName"),
            "waves": waves,
            "isBossRoom": bool(int(d.get("isBossRoom", 0))),
            "encounterType": int(d.get("encounterType", 0)),
            "difficulty": int(d.get("difficulty", 1)),
            "densityKind": int(d.get("densityKind", 0)),
            "eliteSpawnConfig": {k: (float(v) if not isinstance(v, bool) else v) for k, v in cfg.items()} if isinstance(cfg, dict) else None,
            "goldReward": int(d.get("goldReward", 0)),
            "extraKillGold": int(d.get("extraKillGold", 0)),
            "doorCount": prefab_door_count(pg),
            "prefab": rel(GUID[pg]) if pg in GUID else None,
        }

# ---------------------------------------------------------------- rota bolumu
ch = load_so(os.path.join(P, "Resources", "RouteChapter.asset"))


def route(r):
    return {
        "rooms": [asset_name(x) for x in (r.get("rooms") or [])],
        "parentBossRoom": asset_name(r.get("parentBossRoom")),
        "otherParentBossRoom": asset_name(r.get("otherParentBossRoom")),
        "finalBossRoom": asset_name(r.get("finalBossRoom")),
    }


chapter = {
    "commonRooms": [asset_name(x) for x in (ch.get("commonRooms") or [])],
    "formChoiceBossRoom": asset_name(ch.get("formChoiceBossRoom")),
    "echoBossRoom": asset_name(ch.get("echoBossRoom")),
    "human": route(ch.get("human") or {}),
    "demon": route(ch.get("demon") or {}),
}

# ---------------------------------------------------------------- silahlar
weapons = []
for dp, dn, fn in os.walk(os.path.join(P, "ScriptableObjects", "Weapons")):
    for f in sorted(fn):
        if not f.endswith(".asset") or f.startswith("Kit_"):
            continue
        d = load_so(os.path.join(dp, f))
        if "weaponType" not in d:
            continue
        usd = d.get("upgradeScalingData") or {}
        weapons.append({
            "file": rel(os.path.join(dp, f)),
            "name": d.get("m_Name"),
            "weaponName": d.get("weaponName"),
            "weaponId": d.get("weaponId"),
            "weaponType": int(d.get("weaponType", 0)),
            "price": int(d.get("price", 0)),
            "upgradeCosts": decode_int_array(d.get("upgradeCosts"), rel(os.path.join(dp, f)) + " upgradeCosts"),
            "successRates": decode_float_array(d.get("successRates")),
            "overrideUseArrays": bool(int(usd.get("useOverrideArrays", 0) or 0)),
            "overrideUpgradeCosts": decode_int_array(usd.get("upgradeCosts"), rel(os.path.join(dp, f)) + " upgradeScalingData.upgradeCosts"),
            "overrideSuccessRates": decode_float_array(usd.get("successRates")),
            # Yemin secenekleri kitten gelir: WeaponKitDefaults.GetOaths -> WeaponKitCatalog.KitIdForWeapon(weaponId).
            # Asset'teki "kit" alani degil, katalogdaki eslesme belirleyicidir.
            "hasKitAssetField": ref_guid(d.get("kit")) is not None,
            "hasKit": d.get("weaponId") in KIT_WEAPON_IDS,
        })

# ---------------------------------------------------------------- esyalar ve dukkan
items = {}
for f in sorted(os.listdir(os.path.join(P, "ScriptableObjects", "Items"))):
    if f.endswith(".asset"):
        d = load_so(os.path.join(P, "ScriptableObjects", "Items", f))
        if d.get("itemId"):
            items[d["itemId"]] = {"buyPrice": int(d.get("buyPrice", 0)), "sellPrice": int(d.get("sellPrice", 0)),
                                  "isUnique": bool(int(d.get("isUnique", 0)))}
db = load_so(os.path.join(P, "Resources", "ItemDatabase.asset"))
db_items = [asset_name(x) for x in (db.get("items") or [])]

shop = load_so(os.path.join(P, "Resources", "ShopStock.asset"))
shop_out = {
    "baseEntries": [{"itemId": e["itemId"], "priceOverride": int(e.get("priceOverride", 0))} for e in (shop.get("baseEntries") or [])],
    "dailyPool": [{"itemId": e["itemId"], "weight": float(e.get("weight", 1)), "minQuantity": int(e.get("minQuantity", 1)),
                   "maxQuantity": int(e.get("maxQuantity", 1)), "priceOverride": int(e.get("priceOverride", 0))}
                  for e in (shop.get("dailyPool") or [])],
    "dailySlotCount": int(shop.get("dailySlotCount", 3)),
    "specials": [{"itemId": e.get("itemId"), "everyNDays": int(e.get("everyNDays", 1)), "dayOffset": int(e.get("dayOffset", 0)),
                  "quantity": int(e.get("quantity", 1)), "priceOverride": int(e.get("priceOverride", 0))}
                 for e in (shop.get("specials") or [])],
}

# ---------------------------------------------------------------- odul kapilari ve form ayari
gold_reward = load_so(os.path.join(P, "ScriptableObjects", "Rewards", "GoldReward.asset"))
possible = []
with open(os.path.join(P, "Scenes", "Gameplay.unity"), encoding="utf-8", errors="replace") as h:
    lines = h.read().splitlines()
for i, line in enumerate(lines):
    if line.strip() == "possibleRewards:":
        j = i + 1
        while j < len(lines) and lines[j].strip().startswith("- {"):
            g = re.search(r"guid: (\w+)", lines[j])
            if g and g.group(1) in GUID:
                possible.append(os.path.splitext(os.path.basename(GUID[g.group(1)]))[0])
            j += 1
        break
hft = load_so(os.path.join(P, "Resources", "HeroFormTuning.asset"))

data = {
    "kaynak": "Tools/EkonomiOlcum/veri_cevir.py (salt okunur YAML cevirisi)",
    "enemies": enemies,
    "lootTables": loot,
    "eliteProfiles": elite_profiles,
    "rooms": rooms,
    "chapter": chapter,
    "weapons": weapons,
    "items": items,
    "itemDatabase": db_items,
    "shop": shop_out,
    "goldRewardDefaultAmount": int(gold_reward.get("defaultGoldAmount", 10)),
    "possibleRewards": possible,
    "routeEnemySwapChance": float(hft.get("routeEnemySwapChance", 0)),
    "anomalies": ANOMALIES,
}
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "w", encoding="utf-8") as h:
    json.dump(data, h, ensure_ascii=False, indent=1, sort_keys=True)
print("veri yazildi:", OUT, "dusman", len(enemies), "oda", len(rooms), "silah", len(weapons), "tablo", len(loot))
