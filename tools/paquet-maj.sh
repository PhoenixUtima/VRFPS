#!/bin/bash
# Fait l'archive de mise à jour du PC (bouton « Mise à jour » du menu) à partir du jeu construit. N'envoie rien.
# usage : paquet-maj.sh [version]     résultat : Builds/VRFPS-<version>-PC.zip     (version : celle de ProjectSettings)
# Une version publiée se compose de cette archive et de l'appli VRFPS-<version>.apk, sous l'étiquette v<version> :
# Updater.cs lit la dernière version publiée (pas les essais) et choisit le fichier d'après sa fin de nom.
# Le nom du compte Windows, présent dans des chemins de débogage, est remplacé dans la copie.
set -euo pipefail
cd "$(dirname "$0")/.."
V=${1:-$(sed -n 's/^  bundleVersion: //p' ProjectSettings/ProjectSettings.asset | tr -d '\r')}
# cloudflared contient une clé d'essai de ses auteurs : copié tel quel, si sa signature Cloudflare est bonne.
powershell -NoProfile -Command "\$s = Get-AuthenticodeSignature Builds/Clavier/cloudflared/cloudflared.exe; if (\$s.Status -ne 'Valid' -or \$s.SignerCertificate.Subject -notmatch 'Cloudflare') { exit 1 }" || { echo "ARRÊT : cloudflared.exe n'est pas signé par Cloudflare"; exit 1; }
python - "$V" "$(basename "$HOME")" <<'P'
import os, re, sys, zipfile
version, compte = sys.argv[1:]; racine = "Builds/Clavier"; sortie = f"Builds/VRFPS-{version}-PC.zip"
paires = [(compte.encode(e), ("x" * len(compte)).encode(e)) for e in ("ascii", "utf-16le")]  # même longueur
with zipfile.ZipFile(sortie + ".tmp", "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for d, _, fs in os.walk(racine):
        if "DoNotShip" in d: continue
        for f in fs:
            p = os.path.join(d, f); b = open(p, "rb").read()
            if f == "cloudflared.exe":
                z.writestr("cloudflared/" + f, b); continue
            for m, r in paires: b = re.sub(re.escape(m), r, b, flags=re.I)
            if re.search(rb"[\w.]+@gmail\.com|gh[op]_\w{20}|PRIVATE KEY-", b): sys.exit("ARRÊT : donnée privée dans " + f)
            z.writestr(os.path.relpath(p, racine).replace("\\", "/"), b)
    z.write("Assets/VRFPS/Audio/Recorded/CREDITS.md", "CREDITS-sons.txt")
os.replace(sortie + ".tmp", sortie); print(sortie, os.path.getsize(sortie) >> 20, "Mo")
P
