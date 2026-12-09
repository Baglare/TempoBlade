#!/usr/bin/env bash
# K30/K33 ekonomi olcumu (Unity'siz simulasyon). Oyunun GERCEK saf kaynak dosyalarini derler (kopyalamaz) ve
# Tools/EkonomiOlcum/Program.cs ile kosar. Varlik verisi (ScriptableObject YAML) once veri_cevir.py ile JSON'a cevrilir.
# Kullanim: bash Tools/EkonomiOlcum/run.sh [--tohum 200] [--kosu 30]
# Cikti: Docs/design/olcum-verileri/k30-k33/ (ekonomi-veri.json, CSV/JSON sonuclar). Kayit klasorlerine dokunmaz.
set -e
export MSYS_NO_PATHCONV=1
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -W)"            # C:/... bicimi
ROOT="$(cd "$HERE/../.." && pwd -W)"
S="$ROOT/Assets/_Project/Scripts"
U="C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Data"
DN="$U/DotNetSdk"
DOTNET="$DN/dotnet.exe"
CSC="$DN/sdk/8.0.318/Roslyn/bincore/csc.dll"
REF="$DN/packs/Microsoft.NETCore.App.Ref/8.0.21/ref/net8.0"
OUT="$HERE/out"
DATA="$ROOT/Docs/design/olcum-verileri/k30-k33"
mkdir -p "$OUT" "$DATA"

# 1) Varlik verisi -> JSON (salt okunur)
py -3 "$HERE/veri_cevir.py" "$ROOT" "$DATA/ekonomi-veri.json"

# 2) Gercek kaynak dosyalar (kopyalanmaz, yoluyla derlenir)
SRC=(
  "Enemy/Brain/EncounterDensity.cs"
  "Enemy/Brain/ThreatComplexity.cs"
  "Enemy/Brain/EncounterRoles.cs"
  "Enemy/Brain/AttackDefinition.cs"
  "Enemy/Brain/EnemyMoveLibrary.cs"
  "Enemy/Brain/BossCombat.cs"
  "Enemy/Brain/EnemyBrainCore.cs"
  "Enemy/Brain/ArchetypeIdentity.cs"
  "Enemy/Brain/AttackPressure.cs"
  "Combat/Core/ActionTimeline.cs"
  "Combat/Core/ThreatLedger.cs"
  "Combat/Core/PlayerDefense.cs"
  "Core/RunLayout.cs"
  "ScriptableObjects_Data/Items/LootTableSO.cs"
  "Progression/Inventory/ItemIds.cs"
  "Progression/Loot/LootRoller.cs"
  "Progression/Loot/LootDefaults.cs"
  "Progression/WeaponRarity.cs"
  "Progression/WeaponUpgradeRules.cs"
  "Progression/Shop/ShopStockData.cs"
  "Progression/Shop/ShopPricing.cs"
  "Progression/Shop/ShopStockResolver.cs"
  "Combat/Core/CombatFact.cs"
  "Combat/Core/KillCredit.cs"
  "Combat/Core/CombatCoreRules.cs"
  "Combat/Core/TempoEconomy.cs"
  "Progression/SkillTree/SkillTreeIds.cs"
  "Progression/SkillTree/PerkCatalogData.cs"
  "Progression/SkillTree/PerkCatalog.cs"
  "Progression/SkillTree/SkillXpCurve.cs"
  "Progression/SkillTree/SkillTreeState.cs"
  "Progression/SkillTree/SkillTreeRules.cs"
  "Progression/SkillTree/SkillXpLedger.cs"
)
RSP="$OUT/build.rsp"
{
  echo "-nologo -noconfig -nostdlib+ -target:exe -debug- -optimize+ -nullable:disable -langversion:latest -nowarn:CS0649,CS0414,CS0169"
  echo "-out:\"$OUT/EkonomiOlcum.dll\""
  echo "-define:UNITY_6000_6_5"
  for f in "$REF"/*.dll; do echo "-r:\"$f\""; done
  echo "-r:\"$U/Managed/UnityEngine/UnityEngine.CoreModule.dll\""
  for f in "${SRC[@]}"; do echo "\"$S/$f\""; done
  echo "\"$HERE/Stubs.cs\""
  echo "\"$HERE/Veri.cs\""
  echo "\"$HERE/Program.cs\""
} > "$RSP"
"$DOTNET" exec "$CSC" "@$RSP"

# 3) Calistirma: UnityEngine.CoreModule yalniz tip cozumu icin yanina kopyalanir (yerel cagri yapilmaz).
cp -f "$U/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$OUT/" 2>/dev/null || true
cat > "$OUT/EkonomiOlcum.runtimeconfig.json" <<'JSON'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" } } }
JSON
"$DOTNET" exec --runtimeconfig "$OUT/EkonomiOlcum.runtimeconfig.json" "$OUT/EkonomiOlcum.dll" \
  --veri "$DATA/ekonomi-veri.json" --cikti "$DATA" "$@" | tee "$DATA/calistirma-ciktisi.txt"
exit "${PIPESTATUS[0]}"
