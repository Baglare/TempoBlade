#!/usr/bin/env bash
# Yayin build'i derleme denetimi (Unity acmadan, yaklasik): Assembly-CSharp'i editor/development simgeleri OLMADAN derler
# (UNITY_EDITOR*, DEBUG, DEVELOPMENT_BUILD, TB_SMOKE cikarilir) ve cikan DLL'de Developer Mode tiplerinin bulunmadigini
# denetler. Gercek yayin build'inin yerini tutmaz (Unity'nin player simgeleri farklidir); hizli bir erken uyaridir.
# Kullanim: bash Tools/release-compile-check.sh   (cikis: 0 temiz, 1 derleme hatasi, 2 Developer Mode sizmis)
export MSYS_NO_PATHCONV=1
cd "$(dirname "${BASH_SOURCE[0]}")/.."
U="C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Data"
R=$(ls -d Library/Bee/artifacts/*E.dag | head -1)
T=$(cygpath -m "${TMP:-/tmp}")/tbrel; mkdir -p "$T"
sed -E "s#^-out:.*#-out:\"$T/Assembly-CSharp.dll\"#; /^\"?-refout:/d; /^-define:(UNITY_EDITOR|UNITY_EDITOR_64|UNITY_EDITOR_WIN|DEBUG|DEVELOPMENT_BUILD|TB_SMOKE)$/d" "$R/Assembly-CSharp.rsp" > "$T/raw.rsp"
echo >> "$T/raw.rsp"
: > "$T/a.rsp"
while IFS= read -r line; do
  f="${line%\"}"; f="${f#\"}"
  if [[ "$f" == Assets/*.cs && ! -f "$f" ]]; then continue; fi
  printf '%s\n' "$line" >> "$T/a.rsp"
done < "$T/raw.rsp"
while IFS= read -r f; do
  [[ "$f" == */Editor/* ]] && continue
  grep -qF "\"$f\"" "$T/a.rsp" || echo "\"$f\"" >> "$T/a.rsp"
done < <(find Assets -name '*.cs' -not -path '*/Plugins/*' | sort)
"$U/DotNetSdk/dotnet.exe" exec "$U/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" -noconfig "@$T/a.rsp" 2>&1 | grep -E "error [A-Z]+[0-9]+" | sort -u > "$T/err"
N=$(wc -l < "$T/err"); echo "yayin derlemesi: $N hata"; head -20 "$T/err"
[ "$N" -gt 0 ] && exit 1
LEAK=$(grep -a -o -E "DevModeRoot|DevGeneralCategory|DevScenarios|DevModeEditorKeys|DevEventLog|DevCategory|DevCharacterOps|DevEncounter|DevBossControl|DevStory|DevAssetLab|DevInputReplay|DevPerfCounters|DevNextRoll" "$T/Assembly-CSharp.dll" | sort -u)
if [ -n "$LEAK" ]; then echo "Developer Mode sizmis: $LEAK"; exit 2; fi
echo "Developer Mode tipleri yayin DLL'inde yok"
exit 0
