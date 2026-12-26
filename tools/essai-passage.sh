#!/bin/bash
# Essai complet du passage depuis une ancienne version (0.6.3), sans rien publier : la vraie 0.6.3 met à jour par son bouton, reçoit
# Builds/VRFPS-passage-PC.zip, qui l'amène à la version de Builds/VRFPS-<version>-Windows.zip.
# usage : essai-passage.sh <dossier de travail vide> <archive 0.6.3> [leger|morceau]   (morceau : blocs abîmés, la 0.6.3 doit rester et s'ouvrir)
set -uo pipefail
cd "$(dirname "$0")/.."; T=$1; CAS=${3:-leger}; mkdir -p "$T/mon jeu/journaux" "$T/serveur" "$T/temp"; PORT=$([ $CAS = leger ] && echo 7895 || echo 7894)
Z=$(ls -t Builds/VRFPS-*-Windows.zip | head -1); echo garde > "$T/mon jeu/journaux/a-moi.txt"
python -c "import sys,zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])" "$2" "$T/mon jeu"
cat > "$T/serveur/serveur.py" <<'P'
import hashlib, http.server, json, os, re, sys
z, dossier, port, cas = sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4]
lire = lambda p: open(p, "rb").read()
F = {"VRFPS-passage-PC.zip": lire("Builds/VRFPS-passage-PC.zip"), os.path.basename(z): lire(z), os.path.basename(z) + ".blocs": lire(z + ".blocs")}
ici = f"http://127.0.0.1:{port}/"; envoye = [0]
J = json.dumps({"tag_name": "v99.0.0", "html_url": "", "assets": [{"name": n, "size": len(b), "digest": "sha256:" + hashlib.sha256(b).hexdigest(), "browser_download_url": ici + n} for n, b in F.items()]}).encode()
class S(http.server.BaseHTTPRequestHandler):
    def rend(s, code, r, *tetes):
        s.send_response(code); s.send_header("Content-Length", str(len(r)))
        for k, v in tetes: s.send_header(k, v)
        s.end_headers(); s.wfile.write(r)
    def do_GET(s):
        if s.path == "/latest": return s.rend(200, J)
        if not s.path.startswith("/vrai/"): return s.rend(302, b"", ("Location", ici + "vrai" + s.path))  # comme GitHub
        b = F[s.path[6:]]; m = re.match(r"bytes=(\d+)-(\d+)$", s.headers.get("Range", "")); code, tetes = 200, ()
        if m:
            code, tetes = 206, (("Content-Range", f"bytes {m[1]}-{m[2]}/{len(b)}"),); b = b[int(m[1]):int(m[2]) + 1]
            if cas != "leger": b = bytes(x ^ 0x55 for x in b)
        envoye[0] += len(b); open(dossier + "/envoye.txt", "w").write(f"{envoye[0] / 1e6:.2f} Mo envoyés en tout"); s.rend(code, b, *tetes)
    def log_message(s, *a): pass
srv = http.server.ThreadingHTTPServer(("127.0.0.1", port), S); open(dossier + "/pret", "w").close(); srv.serve_forever()
P
python "$T/serveur/serveur.py" "$Z" "$T/serveur" $PORT $CAS & SERVEUR=$!
until [ -f "$T/serveur/pret" ] || ! kill -0 $SERVEUR; do sleep 1; done
W=$(cygpath -w "$T/mon jeu"); export TMP=$(cygpath -w "$T/temp") TEMP=$(cygpath -w "$T/temp") VRFPS_MAJ_ESSAI=http://127.0.0.1:$PORT
"$T/mon jeu/VRFPS.exe" -clavier -menu -maj-essai http://127.0.0.1:$PORT -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile "$(cygpath -w "$T")\\jeu.log" >/dev/null &
for i in $(seq 70); do sleep 1; [ -f "$T/mon jeu/VRFPS-maj.exe" ] && vu=1; [ "${vu:-}" ] && [ ! -d "$T/temp/VRFPS-passage" ] && break; done; sleep 12
python - "$T/mon jeu" "$Z" "$2" <<'P'
import sys, zipfile, os
def ecarts(p):
    z = zipfile.ZipFile(p); return sum(not os.path.exists(q := os.path.join(sys.argv[1], n)) or open(q, "rb").read() != z.read(n) for n in z.namelist())
print("fichiers différents de la nouvelle version :", ecarts(sys.argv[2]), "; de l'ancienne :", ecarts(sys.argv[3]))
P
echo "== $CAS : $(cat "$T/serveur/envoye.txt") ; secondes : $i ; journaux : $(cat "$T/mon jeu/journaux/a-moi.txt") ; restes : $(ls -A "$T/mon jeu" | grep -E "maj|ancienne|neuf" | tr '\n' ' ') ; erreur : $(cat "$T/temp/VRFPS-passage-erreur.txt" 2>/dev/null)"
powershell -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { \$_.ExecutablePath -like '$W\\*' } | ForEach-Object { 'ouvert : ' + \$_.Name + ' ' + \$_.CommandLine.Substring(0, 0); Stop-Process -Id \$_.ProcessId }"
kill $SERVEUR 2>/dev/null; grep -aE "Exception|VRFPS\]" "$T/jeu.log" | head -5; true
