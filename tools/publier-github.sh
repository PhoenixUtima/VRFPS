#!/usr/bin/env bash
# Publie une branche (BRANCHE=..., master par défaut) sur GitHub (branche main) depuis une COPIE nettoyée ; le dépôt local n'est jamais modifié.
#   tools/publier-github.sh           prépare et vérifie seulement
#   tools/publier-github.sh --envoyer prépare, vérifie, puis envoie
# Retiré de toute l'histoire : adresse mail (remplacée par celle, anonyme, de GitHub), nom du compte Windows,
# liens des sessions Claude, fichiers __pycache__, docs/preparation et tools/voix (l'histoire du jeu, à ne dévoiler à personne). Même entrée = mêmes commits : les envois suivants s'ajoutent.
set -euo pipefail
DEPOT="${DEPOT:-VRFPS}"; BRANCHE="${BRANCHE:-master}"
racine=$(git rev-parse --show-toplevel)
mail=$(git -C "$racine" config user.email)
compte=$(basename "$HOME")
login=$(gh api user --jq .login)
anonyme=$(gh api user --jq '"\(.id)+\(.login)@users.noreply.github.com"')
[ -n "$mail" ] && [ -n "$compte" ] && [ -n "$anonyme" ] || { echo "identité introuvable"; exit 1; }

tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
git clone -q --bare --no-local --single-branch --no-tags --branch "$BRANCHE" "$racine" "$tmp/copie.git"
printf '%s <%s> <%s>\n' "$login" "$anonyme" "$mail" > "$tmp/mailmap"
printf '%s==>%s\n%s==>utilisateur\n' "$mail" "$anonyme" "$compte" > "$tmp/textes"
printf 'regex:(?m)^Claude-Session:.*\\n?==>\n%s==>%s\n%s==>utilisateur\n' "$mail" "$anonyme" "$compte" > "$tmp/messages"
cd "$tmp/copie.git"
uvx --quiet --from git-filter-repo git-filter-repo --quiet --force --mailmap "$(cygpath -m "$tmp/mailmap")" \
  --replace-text "$(cygpath -m "$tmp/textes")" --replace-message "$(cygpath -m "$tmp/messages")" \
  --invert-paths --path-glob '*__pycache__*' --path-glob 'docs/preparation/*' --path-glob 'tools/voix/*'

# Contrôle : tous les objets (fichiers de toutes les versions, messages, auteurs), binaires compris.
git cat-file --batch-all-objects --batch --buffer > "$tmp/objets"
for motif in "$mail" "$compte" "claude.ai/code/session" "PRIVATE KEY" "ghp_" "gho_" "github_pat_"; do
  n=$(grep -a -i -c -F -- "$motif" "$tmp/objets" || true)
  case "$motif" in "$mail"|"$compte") nom="(identité)";; *) nom="$motif";; esac
  echo "contrôle $nom : $n"
  # Ce script cite lui-même les motifs ; deux autres cherchent aussi les clés privées. Tolérés dans eux seuls.
  permis='^tools/publier-github.sh$'; [ "$motif" != "PRIVATE KEY" ] || permis='^tools/(publier-github|installateur|paquet-maj)\.sh$'
  if [ "$n" -gt 0 ]; then
    hors=$(git log --all --format= --name-only -i -G"$(printf '%s' "$motif" | sed 's/[.[\*^$+?(){}|]/\\&/g')" | sort -u | grep -vE "$permis" || true)
    msg=$(git log --all --format='%an %ae %cn %ce %B' | grep -i -c -F -- "$motif" || true)
    if [ -n "$hors" ] || [ "$msg" -gt 0 ] || [ "$nom" = "(identité)" ]; then echo "ARRÊT : trace restante"; echo "$hors"; exit 1; fi
  fi
done
# Cassettes : ni leurs codes, ni un enregistrement en clair, sous aucune forme.
python - "$(cygpath -m "$racine")" "$(cygpath -m "$tmp/objets")" <<'PY' || { echo "ARRÊT : cassettes en clair, ou codes, dans l'envoi"; exit 1; }
import base64, glob, os, sys
root, objects = sys.argv[1:]; data = open(objects, 'rb').read(); low = data.lower(); keys = open(root + '/.superpowers/codes-cassettes.bytes', 'rb').read(); found = 0
assert len(keys) >= 1024 and len(keys) % 32 == 0
for i in range(0, len(keys), 32):
    k = keys[i:i + 32]; found += k in data or k.hex().encode() in low or base64.b64encode(k)[:42] in data
clear = glob.glob(root + '/.superpowers/cassettes/*.ogg'); assert clear
for f in clear: b = open(f, 'rb').read(); found += b[len(b) // 2:len(b) // 2 + 64] in data
print('contrôle cassettes :', found); sys.exit(found > 0)
PY
[ -z "$(git log --all --format= --name-only | grep -i 'CassetteCodes')" ] || { echo "ARRÊT : fichier des codes dans l'histoire"; exit 1; }
echo "commits : $(git rev-list --count "$BRANCHE") ; auteurs : $(git log --format='%ae' | sort -u | tr '\n' ' ')"
# Une étiquette par version du jeu : le dernier commit qui la porte.
declare -A vues
while read -r c; do
  v=$(git show "$c:ProjectSettings/ProjectSettings.asset" 2>/dev/null | sed -n 's/^  bundleVersion: *\([0-9.]*\).*/\1/p')
  [ -z "$v" ] || [ -n "${vues[$v]:-}" ] || { vues[$v]=1; git tag "code-$v" "$c"; }
done < <(git log --format=%H "$BRANCHE" -- ProjectSettings/ProjectSettings.asset)
echo "versions : $(git tag -l 'code-*' | sort -V | tr '\n' ' ')"
[ "${1:-}" = "--envoyer" ] || { echo "Copie propre. Rien n'a été envoyé."; exit 0; }
url="https://github.com/$login/$DEPOT.git"
# Branche jamais forcée : si la suite ne prolonge pas ce qui est en ligne, l'envoi est refusé.
git push "$url" "$BRANCHE:main"
git push "$url" --tags --force
