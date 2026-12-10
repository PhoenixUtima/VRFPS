#!/bin/bash
# Fait l'installateur .exe du jeu construit (Builds/Clavier). N'envoie rien.
# usage : installateur.sh <version> <ISCC.exe d'Inno Setup>     résultat : Builds/VRFPS-Installateur-<version>.exe
# Le nom du compte Windows, présent dans des chemins de débogage, est remplacé dans une copie : le dépôt est public.
# Tous les joueurs d'une partie doivent avoir la même construction : publier celle qu'on joue soi-même.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$1; ISCC=$2; compte=$(basename "$HOME")
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
cp -r Builds/Clavier "$tmp/jeu"; rm -rf "$tmp/jeu/"*DoNotShip
cp Assets/VRFPS/Audio/Recorded/CREDITS.md "$tmp/jeu/CREDITS-sons.txt"
python - "$(cygpath -w "$tmp/jeu")" "$compte" <<'P'
import os, re, sys
racine, compte = sys.argv[1:]
paires = [(compte.encode(e), ("x" * len(compte)).encode(e)) for e in ("ascii", "utf-16le")]  # même longueur
for d, _, fs in os.walk(racine):
    for f in fs:
        p = os.path.join(d, f)
        avant = apres = open(p, "rb").read()
        for m, r in paires: apres = re.sub(re.escape(m), r, apres, flags=re.I)
        if apres != avant:
            open(p, "wb").write(apres)
            print("nom du compte remplacé :", f)
        if re.search(rb"[\w.]+@gmail\.com|gh[op]_\w{20}|PRIVATE KEY-", apres): sys.exit("ARRÊT : donnée privée dans " + f)
P
MSYS_NO_PATHCONV=1 "$ISCC" /Qp "/DVersion=$V" "/DJeu=$(cygpath -w "$tmp/jeu")" "/DSortie=$(cygpath -w "$PWD/Builds")" "$(cygpath -w "$PWD/tools/installateur.iss")"
ls -la "Builds/VRFPS-Installateur-$V.exe"; sha256sum "Builds/VRFPS-Installateur-$V.exe"
