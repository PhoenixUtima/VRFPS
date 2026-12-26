#!/bin/bash
# Essai complet du bouton « Mise à jour » sur ce PC, sans rien publier : un faux GitHub local annonce la version 99.0.0,
# une copie du jeu la télécharge, se remplace et se relance. usage : essai-maj.sh <dossier de travail vide> [cas]
#   leger   (par défaut) seuls les morceaux changés doivent partir
#   ancien  le serveur ne sait pas donner de morceaux : tout le fichier, et ça marche
#   morceau les morceaux arrivent abîmés : tout le fichier, et ça marche
#   abime   le fichier entier aussi est abîmé : le jeu doit refuser et rester comme il est
# Plusieurs cas peuvent tourner ensemble, chacun dans son dossier.
set -uo pipefail
cd "$(dirname "$0")/.."; T=$1; CAS=${2:-leger}; mkdir -p "$T/mon jeu" "$T/serveur" "$T/temp"
case $CAS in leger) PORT=7899;; ancien) PORT=7898;; morceau) PORT=7897;; abime) PORT=7896;; *) echo "cas inconnu"; exit 2;; esac
cp -r Builds/Clavier/. "$T/mon jeu/"; mkdir -p "$T/mon jeu/journaux"; echo garde > "$T/mon jeu/journaux/a-moi.txt"
cat > "$T/serveur/serveur.py" <<'P'
import hashlib, http.server, json, os, re, sys
sys.path.insert(0, "tools"); import blocs_maj
racine, dossier, port, cas = sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4]
z = dossier + "/essai-Windows.zip"; donnees = "VRFPS_Data/sharedassets1.assets.resS"
def fichiers():
    for d, _, fs in os.walk(racine):
        if "DoNotShip" in d: continue
        for f in fs:
            p = os.path.join(d, f); n = os.path.relpath(p, racine).replace("\\", "/"); b = open(p, "rb").read()
            yield n, b + b"fin ajoutee" * 5000 if n == donnees else b
    yield "nouvelle-version.txt", b"99.0.0"
if not os.path.exists(z): blocs_maj.zip(z, fichiers())
b = open(z, "rb").read(); l = open(z + ".blocs", "rb").read(); envoye = [0, 0]
sha = lambda x: "sha256:" + hashlib.sha256(x).hexdigest()
class S(http.server.BaseHTTPRequestHandler):
    def rend(s, code, r, *tetes):
        s.send_response(code); s.send_header("Content-Length", str(len(r)))
        for k, v in tetes: s.send_header(k, v)
        s.end_headers(); s.wfile.write(r)
    def do_GET(s):
        ici = f"http://127.0.0.1:{port}/"
        if s.path == "/latest":
            return s.rend(200, json.dumps({"tag_name": "v99.0.0", "html_url": "", "assets": [{"name": n, "size": len(x), "digest": h, "browser_download_url": ici + n} for n, x, h in
                (("essai-Windows.zip", b, "sha256:" + "0" * 64 if cas == "abime" else sha(b)), ("essai-Windows.zip.blocs", l, sha(l)))]}).encode())
        if not s.path.startswith("/vrai/"): return s.rend(302, b"", ("Location", ici + "vrai" + s.path))  # comme GitHub
        if s.path.endswith(".blocs"): return s.rend(200, l)
        m = re.match(r"bytes=(\d+)-(\d+)$", s.headers.get("Range", ""))
        if m and cas != "ancien":
            r = b[int(m[1]):int(m[2]) + 1]; envoye[0] += len(r); envoye[1] += 1
            if cas != "leger": r = bytes(x ^ 0x55 for x in r)
            s.rend(206, r, ("Content-Range", f"bytes {m[1]}-{m[2]}/{len(b)}"))
        else: envoye[0] += len(b); s.rend(200, b)
        open(dossier + "/envoye.txt", "w").write(f"{envoye[0] / 1e6:.2f} Mo envoyés sur {len(b) / 1e6:.0f}, {envoye[1]} morceaux")
    def log_message(s, *a): pass
srv = http.server.ThreadingHTTPServer(("127.0.0.1", port), S); open(dossier + "/pret", "w").close(); srv.serve_forever()
P
python "$T/serveur/serveur.py" Builds/Clavier "$T/serveur" $PORT $CAS & SERVEUR=$!
W=$(cygpath -w "$T/mon jeu"); until [ -f "$T/serveur/pret" ] || ! kill -0 $SERVEUR; do sleep 1; done
export TMP=$(cygpath -d "$T/temp") TEMP=$(cygpath -d "$T/temp") # chemin court, comme avec un long nom d'utilisateur
"$T/mon jeu/VRFPS.exe" -clavier -menu -maj-essai http://127.0.0.1:$PORT -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile "$(cygpath -w "$T")\\jeu.log" >/dev/null & JEU=$!
for i in $(seq 75); do sleep 1; [ -f "$T/mon jeu/nouvelle-version.txt" ] && [ ! -d "$T/mon jeu/.ancienne-version" ] && break; [ $CAS = abime ] && [ $i -ge 40 ] && break; done
sleep 6
memes=$(python - "$T/mon jeu" "$T/serveur/essai-Windows.zip" <<'P'
import sys, zipfile, os
z = zipfile.ZipFile(sys.argv[2]); print(sum(not os.path.exists(p := os.path.join(sys.argv[1], n)) or open(p, "rb").read() != z.read(n) for n in z.namelist()))
P
)
echo "== $CAS : nouvelle version en place : $([ -f "$T/mon jeu/nouvelle-version.txt" ] && echo oui || echo non) ; fichiers différents de la nouvelle version : $memes ; journaux gardés : $(cat "$T/mon jeu/journaux/a-moi.txt")"
echo "ancienne version restée : $([ -d "$T/mon jeu/.ancienne-version" ] && echo oui || echo non) ; secondes : $i ; $(cat "$T/serveur/envoye.txt")"
# Seulement les jeux de ce dossier d'essai.
powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='VRFPS.exe'\" | Where-Object { \$_.ExecutablePath -like '$W\\*' } | ForEach-Object { 'encore ouvert ou relancé : ' + \$_.CommandLine; Stop-Process -Id \$_.ProcessId }"
kill $SERVEUR 2>/dev/null; grep -iE "mise à jour|Exception|abîmé" "$T/jeu.log" | head
cat "$T/temp/VRFPS-maj/erreur.txt" 2>/dev/null; true
