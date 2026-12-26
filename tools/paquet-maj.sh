#!/bin/bash
# Fait l'archive du PC et son sommaire .blocs (les deux se publient : avec le sommaire, le jeu ne télécharge que ce qui a changé), et le sommaire de l'appli si elle est là.
# Fait l'archive de mise à jour du PC (bouton « Mise à jour » du menu) à partir du jeu construit. N'envoie rien.
# usage : paquet-maj.sh [version]     résultat : Builds/VRFPS-<version>-Windows.zip     (version : celle de ProjectSettings)
# Une version publiée se compose de cette archive et de l'appli VRFPS-<version>.apk, sous l'étiquette v<version> :
# Updater.cs lit la dernière version publiée (pas les essais) et choisit le fichier d'après sa fin de nom.
# Le nom du compte Windows, présent dans des chemins de débogage, est remplacé dans la copie.
set -euo pipefail
cd "$(dirname "$0")/.."
V=${1:-$(sed -n 's/^  bundleVersion: //p' ProjectSettings/ProjectSettings.asset | tr -d '\r')}
# cloudflared contient une clé d'essai de ses auteurs : copié tel quel, si sa signature Cloudflare est bonne.
powershell -NoProfile -Command "\$s = Get-AuthenticodeSignature Builds/Clavier/cloudflared/cloudflared.exe; if (\$s.Status -ne 'Valid' -or \$s.SignerCertificate.Subject -notmatch 'Cloudflare') { exit 1 }" || { echo "ARRÊT : cloudflared.exe n'est pas signé par Cloudflare"; exit 1; }
python - "$V" "$(basename "$HOME")" <<'P'
import os, re, sys
sys.path.insert(0, "tools"); import blocs_maj
version, compte = sys.argv[1:]; racine = "Builds/Clavier"; sortie = f"Builds/VRFPS-{version}-Windows.zip"
paires = [(compte.encode(e), ("x" * len(compte)).encode(e)) for e in ("ascii", "utf-16le")]  # même longueur
def fichiers():
    for d, _, fs in os.walk(racine):
        if "DoNotShip" in d: continue
        for f in fs:
            p = os.path.join(d, f); b = open(p, "rb").read()
            if f == "cloudflared.exe":
                yield "cloudflared/" + f, b; continue
            b = bytearray(b); bas = b.lower()
            for m, r in paires:
                i = bas.find(m.lower())
                while i >= 0: b[i:i + len(m)] = r; i = bas.find(m.lower(), i + len(m))
            b = bytes(b)
            # Recherche simple d'abord : l'expression entière prenait plus d'une minute sur les images et les sons.
            if (b"@gmail.com" in b and re.search(rb"[\w.]@gmail\.com", b)) or re.search(rb"gh[op]_\w{20}|PRIVATE KEY-", b): sys.exit("ARRÊT : donnée privée dans " + f)
            yield os.path.relpath(p, racine).replace("\\", "/"), b
    yield "CREDITS-sons.txt", open("Assets/VRFPS/Audio/Recorded/CREDITS.md", "rb").read()


taille, sommaire = blocs_maj.zip(sortie + ".tmp", fichiers())
os.replace(sortie + ".tmp", sortie); os.replace(sortie + ".tmp.blocs", sortie + ".blocs")
print(sortie, taille >> 20, "Mo ; sommaire", sommaire >> 10, "Ko")
appli = f"Builds/VRFPS-{version}.apk"
if os.path.exists(appli): print(appli + ".blocs", blocs_maj.apk(appli) >> 10, "Ko")
P
