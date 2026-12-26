#!/bin/bash
# Fait Builds/VRFPS-passage-PC.zip : le petit programme que reçoivent les versions 0.6.3 et d'avant (elles prennent le premier « -PC.zip »).
# Il va chercher lui-même les morceaux de la dernière version : le même fichier se republie tel quel avec CHAQUE version. Voir tools/passage/Passage.cs.
set -euo pipefail
cd "$(dirname "$0")/.."; E="/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Data"; F='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; O=Builds/passage
mkdir -p $O; R=""; for d in mscorlib System System.Core System.Drawing System.Windows.Forms System.Net.Http System.Web.Extensions; do R="$R -r:$F\\$d.dll"; done
"$E/NetCoreRuntime/dotnet.exe" "$E/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -target:winexe -platform:x64 -optimize+ -debug- -deterministic -langversion:9 \
  "-pathmap:$(pwd -W | tr / '\\')=." $R "-res:Builds\\Clavier\\VRFPS.exe,jeu.exe" -out:$O/VRFPS.exe tools/passage/Passage.cs Assets/VRFPS/Core/UpdateBlocks.cs
python - $O/VRFPS.exe "$(basename "$HOME")" <<'P'
import sys, zipfile
b = open(sys.argv[1], "rb").read()
for e in ("ascii", "utf-16le"): assert sys.argv[2].encode(e).lower() not in b.lower(), "ARRÊT : nom du compte dans le programme"
with zipfile.ZipFile("Builds/VRFPS-passage-PC.zip", "w", zipfile.ZIP_DEFLATED) as z: z.writestr(zipfile.ZipInfo("VRFPS.exe", (2026, 1, 1, 0, 0, 0)), b, zipfile.ZIP_DEFLATED)
import os; print("Builds/VRFPS-passage-PC.zip", os.path.getsize("Builds/VRFPS-passage-PC.zip") >> 10, "Ko")
P
