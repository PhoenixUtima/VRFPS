#!/bin/bash
# Compare la liaison directe et un pont Cloudflare temporaire, avec deux fenêtres clavier sur ce PC.
# usage : essai-pont.sh [secondes] [bots] [direct|pont|tout]
# Le pont rend la partie joignable depuis Internet : accord de l'utilisateur avant de lancer. Il est fermé et vérifié à la fin.
# Ne ferme que son propre cloudflared : un autre tourne sur ce PC en service.
cd "$(dirname "$0")/.."
S=${1:-30}; BOTS=${2:-4}; WHAT=${3:-tout}; PORT=7801
GAME="$(pwd -W)/Builds/Clavier/VRFPS.exe"; LOGS="$(pwd -W)/.superpowers/logs"
CF="/c/Program Files (x86)/cloudflared/cloudflared.exe"
WIN="-screen-fullscreen 0 -screen-width 854 -screen-height 480"
HOST=; GUEST=; TUNNEL=; URL=
stop() { [ -n "$1" ] && kill "$1" 2>/dev/null && wait "$1" 2>/dev/null; }
clean() {
  stop "$GUEST"; stop "$TUNNEL"; stop "$HOST"
  if [ -n "$TUNNEL" ]; then
    sleep 20 # juste après la fermeture, Cloudflare répond encore 502
    kill -0 "$TUNNEL" 2>/dev/null && echo "ATTENTION : cloudflared (pid $TUNNEL) tourne encore"
    [ -n "$URL" ] && echo "pont fermé, l'adresse répond : HTTP $(curl -s -m 10 -o /dev/null -w '%{http_code}' "$URL") (530 ou 000 = plus rien derrière)"
  fi
  HOST=; GUEST=; TUNNEL=; URL=
}
trap clean EXIT
guest() { # nom, arguments
  "$GAME" -clavier $WIN -mesure "$S" -logFile "$LOGS/essai-$1-invite.log" "${@:2}" >/dev/null 2>&1 & GUEST=$!
  for _ in $(seq $((S + 60))); do kill -0 $GUEST 2>/dev/null || break; sleep 1; done
  echo "== $1"; grep -hE "\[VRFPS\] (connecté|mesure|pont)" "$LOGS/essai-$1-invite.log" || echo "AUCUNE MESURE"
}
if [ "$WHAT" != pont ]; then
  "$GAME" -clavier -heberger -port $PORT -bots "$BOTS" -mesure 1 $WIN -logFile "$LOGS/essai-direct-hote.log" >/dev/null 2>&1 & HOST=$!
  sleep 8; guest direct -rejoindre 127.0.0.1 -port $PORT; clean
fi
if [ "$WHAT" != direct ]; then
  "$GAME" -clavier -heberger -pont -port $PORT -bots "$BOTS" -mesure 1 $WIN -logFile "$LOGS/essai-pont-hote.log" >/dev/null 2>&1 & HOST=$!
  sleep 8
  "$CF" tunnel --no-autoupdate --url "http://127.0.0.1:$PORT" > "$LOGS/essai-pont-cloudflared.log" 2>&1 & TUNNEL=$!
  for _ in $(seq 30); do grep -q "Registered tunnel connection" "$LOGS/essai-pont-cloudflared.log" && break; sleep 1; done
  URL=$(grep -o "https://[a-z0-9-]*\.trycloudflare\.com" "$LOGS/essai-pont-cloudflared.log" | head -1)
  grep -o "location=[a-z0-9]* protocol=[a-z0-9]*" "$LOGS/essai-pont-cloudflared.log" | head -1
  if [ -z "$URL" ]; then echo "pas d'adresse :"; tail -5 "$LOGS/essai-pont-cloudflared.log"; exit 1; fi
  sleep 5 # le temps que le nom soit connu partout
  guest pont -rejoindre "$URL"; clean
fi
