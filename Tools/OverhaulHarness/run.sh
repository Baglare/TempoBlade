#!/usr/bin/env bash
# Combat Overhaul dalgasi saf-mantik konsol denemesi. Unity acmadan derler ve calistirir.
# Kullanim: bash Tools/OverhaulHarness/run.sh      (cikis kodu: basarisiz kontrol varsa 1)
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
OUT="$HERE/${HARNESS_OUT:-out}"  # paralel kosu: HARNESS_OUT=out-ad (yalniz klasor adi; kok yolu buna gore cozulur)
mkdir -p "$OUT"

# Gercek kaynak dosyalar (kopyalanmaz, yoluyla derlenir). Yeni saf sinif eklenince buraya yaz.
SRC=(
  "Combat/Core/CombatCoreRules.cs"
  "Combat/Core/ActionTimeline.cs"
  "Combat/Core/CooldownLedger.cs"
  "Combat/Core/ActionResolver.cs"
  "Combat/Core/PlayerGuard.cs"
  "Combat/Core/PlayerDefense.cs"
  "Combat/Core/PlayerMotion.cs"
  "Combat/Core/TimedSlows.cs"
  "Combat/Core/CombatFact.cs"
  "Combat/Core/KillCredit.cs"
  "Combat/Core/ThreatLedger.cs"
  "Combat/Core/SweepGeometry.cs"
  "Combat/Core/TempoEconomy.cs"
  "Combat/Core/CombatMath.cs"
  "Combat/Core/ClashMomentum.cs"
  "Combat/Core/ImpactCameraMath.cs"
  "Enemy/Brain/AttackDefinition.cs"
  "Enemy/Brain/EnemyBrainCore.cs"
  "Enemy/Brain/AttackPressure.cs"
  "Enemy/Brain/ArchetypeIdentity.cs"
  "Enemy/Brain/BossCombat.cs"
  "Enemy/Brain/StrikeFairness.cs"
  "Enemy/Brain/ThreatComplexity.cs"
  "Enemy/Brain/EncounterRoles.cs"
  "Enemy/Brain/EnemyMoveLibrary.cs"
  "Enemy/Brain/EncounterDensity.cs"
  "Enemy/Brain/EnemyRouteRules.cs"
  "Progression/SkillTree/SkillTreeIds.cs"
  "Progression/SkillTree/PerkCatalogData.cs"
  "Progression/SkillTree/PerkCatalog.cs"
  "Progression/SkillTree/SkillXpCurve.cs"
  "Progression/SkillTree/SkillTreeState.cs"
  "Progression/SkillTree/SkillTreeRules.cs"
  "Progression/SkillTree/SkillXpLedger.cs"
  "Progression/SkillTree/Runtime/PerkStatKeys.cs"
  "Progression/SkillTree/Runtime/PerkTriggers.cs"
  "Progression/SkillTree/Runtime/PerkRules.cs"
  "Progression/SkillTree/Runtime/PerkRegistry.cs"
  "Progression/SkillTree/Runtime/PerkRegistry.Guard.cs"
  "Progression/SkillTree/Runtime/Perks/GuardRules.cs"
  "Progression/SkillTree/Runtime/Perks/GuardRules.Specs.cs"
  "Progression/SkillTree/Runtime/PerkRegistry.Edge.cs"
  "Progression/SkillTree/Runtime/Perks/EdgeRules.cs"
  "Combat/Olcu/ComboNote.cs"
  "Progression/SkillTree/Runtime/Perks/EdgeRules.Cadence2.cs"
  "Progression/SkillTree/Runtime/Perks/EdgeRules.Overdrive2.cs"
  "Progression/SkillTree/Runtime/Perks/EdgeRules.Demon2.cs"
  "UI/RunReport/RunReportBuilder.cs"
  "UI/SkillTree/SealLayout.cs"
  "UI/SkillTree/SealLabelLayout.cs"
  "UI/SkillTree/PerkGlyphSeed.cs"
  "UI/SkillTree/SkillTreeUiText.cs"
  "UI/HudMath.cs"
  "UI/WeaponIdentity/WeaponIdentityMath.cs"
  "Progression/SkillTree/Runtime/Wave2XpRules.cs"
  "Progression/Nabiz/CrossPulseRules.cs"
  "Progression/SkillTree/HiddenSynergies.cs"
  "VFX/Visual3D/DefenseAnimationMatch.cs"
  "AstralSlice/OnseziReadRules.cs"
  "ScriptableObjects_Data/WeaponContactTiming.cs"
)
RSP="$OUT/build.rsp"
{
  echo "-nologo -noconfig -nostdlib+ -target:exe -debug- -nullable:disable -langversion:latest"
  echo "-out:\"$OUT/OverhaulHarness.dll\""
  for f in "$REF"/*.dll; do echo "-r:\"$f\""; done
  for f in "${SRC[@]}"; do echo "\"$S/$f\""; done
  # K20: kit tanimlari ve saf kit kurallari klasorden alinir (her kit kendi dosyasini ekler; bu liste degismez).
  echo "\"$S/ScriptableObjects_Data/WeaponIds.cs\""
  echo "\"$S/Player/Kits/WeaponKitCatalog.cs\""
  for f in "$S"/Player/Kits/Defs/*.cs "$S"/Player/Kits/Rules/*.cs; do [ -f "$f" ] && echo "\"$f\""; done
  for f in "$HERE"/*.cs; do echo "\"$f\""; done
} > "$RSP"
"$DOTNET" exec "$CSC" "@$RSP"

cat > "$OUT/OverhaulHarness.runtimeconfig.json" <<'JSON'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" } } }
JSON
"$DOTNET" exec --runtimeconfig "$OUT/OverhaulHarness.runtimeconfig.json" "$OUT/OverhaulHarness.dll" "$@"
