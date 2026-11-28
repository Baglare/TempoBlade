#!/usr/bin/env bash
# Unity'yi acmadan Assembly-CSharp ve Assembly-CSharp-Editor derleme denetimi (CLAUDE.md'deki yol).
# Unity'nin son derlemesinden kalan .rsp dosyalarini kullanir; Unity'nin henuz gormedigi yeni .cs dosyalarini kendisi ekler,
# silinmis dosyalari cikarir. Kullanim: bash Tools/compile-check.sh   (cikis kodu: hata varsa 1)
export MSYS_NO_PATHCONV=1
cd "$(dirname "${BASH_SOURCE[0]}")/.."
U="C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Data"
R=$(ls -d Library/Bee/artifacts/*E.dag | head -1)
T=$(cygpath -m "$TMP")/tbc; mkdir -p "$T"
CSC=("$U/DotNetSdk/dotnet.exe" exec "$U/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" -noconfig)

prep() { # $1 = rsp adi, $2 = cikti dll, $3 = "editor" ise yalniz Editor klasorleri
  sed -E "s#^-out:.*#-out:\"$T/$2\"#; /^\"?-refout:/d" "$R/$1.rsp" > "$T/$1.raw"; echo >> "$T/$1.raw"
  # silinmis kaynaklari at
  : > "$T/$1.rsp"
  while IFS= read -r line; do
    f="${line%\"}"; f="${f#\"}"
    if [[ "$f" == Assets/*.cs && ! -f "$f" ]]; then continue; fi
    printf '%s\n' "$line" >> "$T/$1.rsp"
  done < "$T/$1.raw"
  # yeni kaynaklari ekle
  while IFS= read -r f; do
    if [[ "$3" == editor ]]; then [[ "$f" == */Editor/* ]] || continue; else [[ "$f" == */Editor/* ]] && continue; fi
    grep -qF "\"$f\"" "$T/$1.rsp" || echo "\"$f\"" >> "$T/$1.rsp"
  done < <(find Assets -name '*.cs' -not -path '*/Plugins/*' | sort)
}

prep Assembly-CSharp Assembly-CSharp.dll runtime
"${CSC[@]}" "@$T/Assembly-CSharp.rsp" 2>&1 | grep -E "error [A-Z]+[0-9]+" | sort -u > "$T/a.err"
A=$(wc -l < "$T/a.err"); echo "Assembly-CSharp: $A hata"; head -${MAXERR:-40} "$T/a.err"
[ "$A" -gt 0 ] && exit 1

prep Assembly-CSharp-Editor Assembly-CSharp-Editor.dll editor
sed -i -E "s#\"?[^\" ]*Assembly-CSharp\.ref\.dll\"?#\"$T/Assembly-CSharp.dll\"#" "$T/Assembly-CSharp-Editor.rsp"
"${CSC[@]}" "@$T/Assembly-CSharp-Editor.rsp" 2>&1 | grep -E "error [A-Z]+[0-9]+" | sort -u > "$T/e.err"
E=$(wc -l < "$T/e.err"); echo "Assembly-CSharp-Editor: $E hata"; head -${MAXERR:-40} "$T/e.err"
[ "$E" -gt 0 ] && exit 1
exit 0
