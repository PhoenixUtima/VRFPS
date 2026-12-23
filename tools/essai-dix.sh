#!/bin/bash
# Partie pleine sur ce PC : une fenêtre d'hôte, des invités sans affichage, et des bots. Mesure les images de l'hôte et la liaison.
# usage : essai-dix.sh [invités] [bots] [secondes] [graine] [mode]    (graine : jouer dans cette ville ; sans elle, au stand)
# mode : melee, equipes, drapeau, drapeaux, zone, survie, royale
# Les invités chargent aussi ce PC : en vrai, l'hôte va plutôt mieux.
cd "$(dirname "$0")/.."
N=${1:-9}; BOTS=${2:-0}; S=${3:-20}; CITY="${4:+-ville $4} ${5:+-mode $5}"; PORT=7811; CODE=ABC234
GAME="$(pwd -W)/Builds/Clavier/VRFPS.exe"; LOGS="$(pwd -W)/.superpowers/logs"
PIDS=()
trap 'kill "${PIDS[@]}" 2>/dev/null; wait 2>/dev/null' EXIT # attendre : l'essai suivant reprend les mêmes journaux
rm -f "$LOGS"/dix-*.log
"$GAME" -clavier -heberger -port $PORT -code $CODE -bots "$BOTS" $CITY -mesure "$S" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
  -logFile "$LOGS/dix-hote.log" >/dev/null 2>&1 & PIDS+=($!)
sleep 10
for i in $(seq "$N"); do
  "$GAME" -batchmode -nographics -clavier -rejoindre 127.0.0.1 -port $PORT -code $CODE -mesure $((S + 15)) \
    -logFile "$LOGS/dix-$i.log" >/dev/null 2>&1 & PIDS+=($!)
  sleep 1
done
for _ in $(seq $((S + 45))); do grep -q "mesure hôte" "$LOGS/dix-hote.log" && break; sleep 1; done
grep -h "mesure hôte" "$LOGS/dix-hote.log" || echo "AUCUNE MESURE DE L'HÔTE"
echo "invités entrés : $(grep -l "connecté en" "$LOGS"/dix-[0-9]*.log 2>/dev/null | wc -l) sur $N"
for _ in $(seq 30); do [ "$(grep -l "\[VRFPS\] mesure" "$LOGS"/dix-[0-9]*.log 2>/dev/null | wc -l)" -ge "$N" ] && break; sleep 1; done
grep -h "\[VRFPS\] mesure" "$LOGS/dix-1.log"
grep -h "\[VRFPS\] manche" "$LOGS/dix-hote.log" | head -5
grep -hoE "ville [0-9]+ .*" "$LOGS"/dix-*.log | sort | uniq -c | cut -c1-140
echo "erreurs : $(cat "$LOGS"/dix-*.log | grep -cE "Exception|\[Error\]")"
grep -hE "Exception" "$LOGS"/dix-*.log | sort | uniq -c | sort -rn | head -5 | cut -c1-200
