#!/usr/bin/env bash
# UI-02 ortak UI kurallari (UIKitRules, HudCoreRules) icin kisa saf-mantik testi. Unity acilmaz; birkac saniye surer.
# Kullanim: bash Tools/UIHarness/run.sh      (cikis kodu: basarisiz kontrol varsa 1)
set -e
export MSYS_NO_PATHCONV=1
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -W)"
ROOT="$(cd "$HERE/../.." && pwd -W)"
S="$ROOT/Assets/_Project/Scripts"
U="C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Data"
DN="$U/DotNetSdk"
DOTNET="$DN/dotnet.exe"
CSC="$DN/sdk/8.0.318/Roslyn/bincore/csc.dll"
REF="$DN/packs/Microsoft.NETCore.App.Ref/8.0.21/ref/net8.0"
OUT="$HERE/out"
mkdir -p "$OUT"

SRC=(
  "UI/Kit/UIKitRules.cs"
  "UI/Hud/HudCoreRules.cs"
  "UI/Hud/TempoMeterV2Rules.cs"
  "UI/TempoPedia/TempoPediaRules.cs"
  "UI/TempoPedia/TempoPediaCatalog.cs"
  "UI/DonanSaniye/DonanSaniyeRules.cs"
  "UI/Callout/CalloutRules.cs"
  "UI/Callout/CalloutCatalog.cs"
  "UI/Hud/HudMessageRules.cs"
  "UI/Atelier/InventoryListRules.cs"
  "UI/SkillTree/SkillPlanDraft.cs"
  "UI/Theme/SettingsControlRules.cs"
  "UI/Kit/UIIconIds.cs"
  "UI/Kosu/KosuRules.cs"
  "UI/Hikaye/HikayeRules.cs"
  "Combat/Core/CombatFact.cs"
  "Combat/Core/KillCredit.cs"
  "Combat/Olcu/ComboNote.cs"
  "Progression/SkillTree/SkillTreeIds.cs"
  "Progression/SkillTree/PerkCatalogData.cs"
  "Progression/SkillTree/PerkCatalog.cs"
  "Progression/SkillTree/SkillXpCurve.cs"
  "Progression/SkillTree/SkillTreeState.cs"
  "Progression/SkillTree/SkillTreeRules.cs"
)
RSP="$OUT/build.rsp"
{
  echo "-nologo -noconfig -nostdlib+ -target:exe -debug- -nullable:disable -langversion:latest"
  echo "-out:\"$OUT/UIHarness.dll\""
  for f in "$REF"/*.dll; do echo "-r:\"$f\""; done
  for f in "${SRC[@]}"; do echo "\"$S/$f\""; done
  echo "\"$HERE/Program.cs\""
} > "$RSP"
"$DOTNET" exec "$CSC" "@$RSP"
cat > "$OUT/UIHarness.runtimeconfig.json" <<'JSON'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" } } }
JSON
"$DOTNET" exec --runtimeconfig "$OUT/UIHarness.runtimeconfig.json" "$OUT/UIHarness.dll" "$@"
