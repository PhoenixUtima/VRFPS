#!/usr/bin/env bash
# Publie master sur GitHub (branche main) depuis une COPIE nettoyée ; le dépôt local n'est jamais modifié.
#   tools/publier-github.sh           prépare et vérifie seulement
#   tools/publier-github.sh --envoyer prépare, vérifie, puis envoie
# Retiré de toute l'histoire : adresse mail (remplacée par celle, anonyme, de GitHub), nom du compte Windows,
# liens des sessions Claude, fichiers __pycache__. Même entrée = mêmes commits : les envois suivants s'ajoutent.
set -euo pipefail
DEPOT="${DEPOT:-VRFPS}"
racine=$(git rev-parse --show-toplevel)
mail=$(git -C "$racine" config user.email)
compte=$(basename "$HOME")
login=$(gh api user --jq .login)
anonyme=$(gh api user --jq '"\(.id)+\(.login)@users.noreply.github.com"')
[ -n "$mail" ] && [ -n "$compte" ] && [ -n "$anonyme" ] || { echo "identité introuvable"; exit 1; }

tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
git clone -q --bare --no-local --single-branch --branch master "$racine" "$tmp/copie.git"
printf '%s <%s> <%s>\n' "$login" "$anonyme" "$mail" > "$tmp/mailmap"
printf '%s==>%s\n%s==>utilisateur\n' "$mail" "$anonyme" "$compte" > "$tmp/textes"
printf 'regex:(?m)^Claude-Session:.*\\n?==>\n%s==>%s\n%s==>utilisateur\n' "$mail" "$anonyme" "$compte" > "$tmp/messages"
cd "$tmp/copie.git"
uvx --quiet --from git-filter-repo git-filter-repo --quiet --force --mailmap "$(cygpath -m "$tmp/mailmap")" \
  --replace-text "$(cygpath -m "$tmp/textes")" --replace-message "$(cygpath -m "$tmp/messages")" \
  --invert-paths --path-glob '*__pycache__*'

# Contrôle : tous les objets (fichiers de toutes les versions, messages, auteurs), binaires compris.
git cat-file --batch-all-objects --batch --buffer > "$tmp/objets"
for motif in "$mail" "$compte" "claude.ai/code/session" "PRIVATE KEY" "ghp_" "gho_" "github_pat_"; do
  n=$(grep -a -i -c -F -- "$motif" "$tmp/objets" || true)
  case "$motif" in "$mail"|"$compte") nom="(identité)";; *) nom="$motif";; esac
  echo "contrôle $nom : $n"
  # Ce script cite lui-même les motifs : toléré dans lui seul.
  if [ "$n" -gt 0 ]; then
    hors=$(git log --all --format= --name-only -i -G"$(printf '%s' "$motif" | sed 's/[.[\*^$+?(){}|]/\\&/g')" | sort -u | grep -v '^tools/publier-github.sh$' || true)
    msg=$(git log --all --format='%an %ae %cn %ce %B' | grep -i -c -F -- "$motif" || true)
    if [ -n "$hors" ] || [ "$msg" -gt 0 ] || [ "$nom" = "(identité)" ]; then echo "ARRÊT : trace restante"; echo "$hors"; exit 1; fi
  fi
done
echo "commits : $(git rev-list --count master) ; auteurs : $(git log --format='%ae' | sort -u | tr '\n' ' ')"
[ "${1:-}" = "--envoyer" ] || { echo "Copie propre. Rien n'a été envoyé."; exit 0; }
git push "https://github.com/$login/$DEPOT.git" master:main
