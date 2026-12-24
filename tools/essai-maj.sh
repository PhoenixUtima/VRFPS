#!/bin/bash
# Essai complet du bouton « Mise à jour » sur ce PC, sans rien publier : un faux GitHub local annonce la version 99.0.0,
# une copie du jeu la télécharge, se remplace et se relance. usage : essai-maj.sh <dossier de travail vide> [abime]
# abime : l'empreinte est fausse, le jeu doit refuser et rester comme il est.
set -uo pipefail
cd "$(dirname "$0")/.."; T=$1; CAS=${2:-bon}; mkdir -p "$T/mon jeu" "$T/serveur"; PORT=7899
cp -r Builds/Clavier/. "$T/mon jeu/"; mkdir -p "$T/mon jeu/journaux"; echo garde > "$T/mon jeu/journaux/a-moi.txt"
Z=$(ls -t Builds/VRFPS-*-PC.zip | head -1)
cat > "$T/serveur/serveur.py" <<'P'
import hashlib, http.server, json, shutil, sys, zipfile
source, dossier, port, cas = sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4]
z = dossier + "/essai-PC.zip"; shutil.copy(source, z)
with zipfile.ZipFile(z, "a") as a: a.writestr("nouvelle-version.txt", "99.0.0")
b = open(z, "rb").read(); h = hashlib.sha256(b).hexdigest() if cas == "bon" else "0" * 64
class S(http.server.BaseHTTPRequestHandler):
    def do_GET(s):
        r = json.dumps({"tag_name": "v99.0.0", "html_url": "", "assets": [{"name": "essai-PC.zip", "size": len(b), "digest": "sha256:" + h, "browser_download_url": f"http://127.0.0.1:{port}/essai-PC.zip"}]}).encode() if s.path == "/latest" else b
        s.send_response(200); s.send_header("Content-Length", str(len(r))); s.end_headers(); s.wfile.write(r)
    def log_message(s, *a): pass
http.server.ThreadingHTTPServer(("127.0.0.1", port), S).serve_forever()
P
python "$T/serveur/serveur.py" "$Z" "$T/serveur" $PORT $CAS & SERVEUR=$!
W=$(cygpath -w "$T/mon jeu"); sleep 4
"$T/mon jeu/VRFPS.exe" -clavier -menu -maj-essai http://127.0.0.1:$PORT -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile "$(cygpath -w "$T")\\jeu.log" & JEU=$!
for i in $(seq 60); do sleep 1; [ -f "$T/mon jeu/nouvelle-version.txt" ] && [ ! -d "$T/mon jeu/.ancienne-version" ] && break; [ $CAS != bon ] && [ $i -ge 25 ] && break; done
sleep 6
echo "nouvelle version en place : $([ -f "$T/mon jeu/nouvelle-version.txt" ] && echo oui || echo non) ; journaux gardés : $(cat "$T/mon jeu/journaux/a-moi.txt")"
echo "ancienne version restée : $([ -d "$T/mon jeu/.ancienne-version" ] && echo oui || echo non) ; secondes : $i"
# Seulement les jeux de ce dossier d'essai.
powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='VRFPS.exe'\" | Where-Object { \$_.ExecutablePath -like '$W\\*' } | ForEach-Object { 'relancé : ' + \$_.CommandLine; Stop-Process -Id \$_.ProcessId }"
kill $SERVEUR 2>/dev/null; grep -iE "mise à jour|Exception|abîmé" "$T/jeu.log" | head
cat "$LOCALAPPDATA/Temp/VRFPS-maj/erreur.txt" 2>/dev/null; true
