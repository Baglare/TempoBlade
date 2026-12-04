#!/usr/bin/env bash
# Omurga dalgasi saf-mantik konsol testi. Unity acmadan derler ve calistirir.
# Kullanim: bash Tools/OmurgaHarness/run.sh      (cikis kodu: basarisiz kontrol varsa 1)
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
mkdir -p "$OUT"

# Gercek kaynak dosyalar (kopyalanmaz, yoluyla derlenir)
SRC=(
  "Progression/WeaponRarity.cs"
  "Progression/WeaponUpgradeRules.cs"
  "Progression/Inventory/InventoryState.cs"
  "Progression/Inventory/ItemIds.cs"
  "Managers/Save/RunEndRules.cs"
  "Managers/Save/SaveFileIO.cs"
  "Managers/Save/SaveMigrations.cs"
  "Managers/SaveManager.cs"
  "Managers/Save/SaveSandbox.cs"
  "Progression/ProgressionResourceModels.cs"
  "Progression/ProgressionResourceWalletService.cs"
  "Progression/WeaponProgressionService.cs"
  "Progression/PactContractService.cs"
  "Analysis/PlayerStyleTypes.cs"
  "Managers/TreeProgressionTypes.cs"
  "Progression/Inventory/InventoryService.cs"
  "Combat/AttackMotion.cs"
  "ScriptableObjects_Data/WeaponKitSO.cs"
  "ScriptableObjects_Data/Items/LootTableSO.cs"
  "Combat/Olcu/ComboNote.cs"
  "Combat/Olcu/ComboPattern.cs"
  "Combat/Olcu/OlcuTimingProfile.cs"
  "Combat/Olcu/ComboPatternMatcher.cs"
  "Progression/Loot/LootRoller.cs"
  "Progression/Shop/ShopStockData.cs"
  "Progression/Shop/ShopStockDefaults.cs"
  "Progression/Shop/ShopPricing.cs"
  "Progression/Shop/ShopStockResolver.cs"
  "Progression/Nabiz/PulseRing.cs"
  "Progression/Nabiz/PulseToken.cs"
  "Progression/Nabiz/CrossPulseRules.cs"
  "Player/Kits/RhythmTracker.cs"
  "Player/Kits/SeamGeometry.cs"
  "Combat/Core/CombatFact.cs"
  "Progression/SkillTree/SkillTreeIds.cs"
  "Progression/SkillTree/PerkCatalogData.cs"
  "Progression/SkillTree/PerkCatalog.cs"
  "Progression/SkillTree/SkillXpCurve.cs"
  "Progression/SkillTree/SkillTreeState.cs"
  "Progression/SkillTree/SkillTreeRules.cs"
  "Progression/SkillTree/SkillXpLedger.cs"
  "UI/Callout/CalloutRules.cs"
  "UI/Callout/CalloutCatalog.cs"
  "UI/TempoPedia/TempoPediaRules.cs"
  "UI/TempoPedia/TempoPediaCatalog.cs"
  "Managers/AudioTypes.cs"
  "Managers/AudioRouting.cs"
  "Core/RunLayout.cs"
  "Enemy/Brain/EnemyFieldPoints.cs"
  "Enemy/Bosses/BossSetPieceRules.cs"
)
RSP="$OUT/build.rsp"
{
  echo "-nologo -noconfig -nostdlib+ -target:exe -debug- -nullable:disable -langversion:latest"
  echo "-out:\"$OUT/OmurgaHarness.dll\""
  echo "-define:UNITY_6000_6_5"
  for f in "$REF"/*.dll; do echo "-r:\"$f\""; done
  echo "-r:\"$U/Managed/UnityEngine/UnityEngine.CoreModule.dll\""
  echo "-r:\"$U/Managed/UnityEngine/UnityEngine.JSONSerializeModule.dll\""
  echo "-r:\"$U/Managed/UnityEngine/UnityEngine.ScriptingModule.dll\""
  for f in "${SRC[@]}"; do echo "\"$S/$f\""; done
  echo "\"$HERE/Stubs.cs\""
  echo "\"$HERE/Program.cs\""
  echo "\"$HERE/SkillTreeMigrationTests.cs\""
  echo "\"$HERE/EdgeWave2Tests.cs\""
  echo "\"$HERE/CombatV3OlcuTests.cs\""
  echo "\"$HERE/CalloutAudioTests.cs\""
  echo "\"$HERE/SesIcerigiTests.cs\""
  echo "\"$HERE/TempoPediaTests.cs\""
  echo "\"$HERE/KosuYapisiTests.cs\""
  echo "\"$HERE/VahsiDevTests.cs\""
  echo "\"$HERE/BosslarTests.cs\""
} > "$RSP"
"$DOTNET" exec "$CSC" "@$RSP"

# Calistirma: UnityEngine.CoreModule yalniz tip cozumu icin yanina kopyalanir (yerel yerel cagrilar calistirilmaz).
cp -f "$U/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$OUT/" 2>/dev/null || true
cat > "$OUT/OmurgaHarness.runtimeconfig.json" <<'JSON'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" } } }
JSON
"$DOTNET" exec --runtimeconfig "$OUT/OmurgaHarness.runtimeconfig.json" "$OUT/OmurgaHarness.dll" "$@"
