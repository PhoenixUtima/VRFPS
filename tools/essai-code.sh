#!/bin/bash
# Vrai chemin d'un ami : l'hôte ouvre la partie, l'invité entre par le menu avec le code, et la liaison est mesurée.
# usage : essai-code.sh local|internet [secondes] [annuaire]     annuaire : adresse d'un autre service (essais)
# Le code n'arrive que quand Cloudflare a publié l'adresse : parfois plusieurs minutes (ATTENTE=<s>, 560 par défaut).
# « internet » ouvre un pont : accord de l'utilisateur avant de lancer. Le jeu le ferme lui-même, vérifié à la fin.
cd "$(dirname "$0")/.."
HOW=${1:-local}; S=${2:-20}; DIR=${3:+-annuaire $3}
GAME="$(pwd -W)/Builds/Clavier/VRFPS.exe"; LOGS="$(pwd -W)/.superpowers/logs"; H="$LOGS/code-hote.log"; G="$LOGS/code-invite.log"
WIN="-screen-fullscreen 0 -screen-width 854 -screen-height 480"
HOST=; GUEST=
trap 'kill $GUEST $HOST 2>/dev/null; wait 2>/dev/null' EXIT
bridges() { tasklist 2>/dev/null | grep -ci cloudflared; }
BEFORE=$(bridges); rm -f "$H" "$G"
CODE=ABC234; [ "$HOW" = local ] && ASK="-code $CODE"
"$GAME" -clavier -heberger -ouvrir "$HOW" $ASK $DIR -bots 3 -mesure "$S" $WIN -logFile "$H" >/dev/null 2>&1 & HOST=$!
if [ "$HOW" = internet ]; then
  for _ in $(seq ${ATTENTE:-560}); do CODE=$(grep -o "sur Internet, code [A-Z0-9]*" "$H" 2>/dev/null | grep -o "[A-Z0-9]*$"); [ -n "$CODE" ] && break; sleep 1; done
  [ -z "$CODE" ] && { echo "PAS DE CODE"; grep "\[VRFPS\]" "$H" | tail -5; exit 1; }
  echo "code reçu, cloudflared en plus : $(($(bridges) - BEFORE))"; sleep 5
else sleep 8; fi
"$GAME" -clavier -menu -code "$CODE" $DIR $WIN -mesure "$S" -logFile "$G" >/dev/null 2>&1 & GUEST=$!
for _ in $(seq $((S + 60))); do kill -0 $GUEST 2>/dev/null || break; sleep 1; done
grep -hE "\[VRFPS\] (connecté|mesure|pont|annuaire)" "$G" || echo "AUCUNE MESURE"
kill $HOST; wait $HOST 2>/dev/null; HOST=; sleep 2 # l'hôte tué d'un coup, comme un plantage
echo "cloudflared restés après la fermeture brutale de l'hôte : $(($(bridges) - BEFORE))"
