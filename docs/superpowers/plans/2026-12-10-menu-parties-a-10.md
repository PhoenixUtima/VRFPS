# Étape 2 : menu de démarrage et parties à 10 (conception et plan)

Validé par l'utilisateur le 2026-12-10 : le menu, et le choix B (vrai code à 6 caractères, avec un annuaire en ligne).
Ni la mise en ligne de l'annuaire sur son compte, ni l'ouverture d'un pont ne sont encore autorisées : demander.

## But
Arriver sur un menu, pas dans le stand. Créer une partie (adversaires, places, ouverture) ou en rejoindre une par un code, à 10
joueurs au plus, les places vides tenues par des bots. Hors de l'étape : les modes (étape 4), la ville (étape 3).

## Approches
- Menu : scène à part (choisie) ; panneau posé dans le stand (écarté : on serait encore dans le stand).
- Code : annuaire en ligne (choisi, B) ; invitation à coller, sans serveur (écartée) ; Unity Relay (écarté : autre compte, et il
  remplacerait le pont déjà validé).

## Conception
- **Annuaire** `annuaire/` : Worker Cloudflare et un Durable Object par code (réponse juste tout de suite, contrairement à KV).
  `POST /parties {adresse}` → `{code, cle}` ; `PUT /parties/CODE` avec la clé prolonge ; `GET` → `{adresse}` ; `DELETE` ferme.
  N'accepte que `*.trycloudflare.com`, oublie un code après 10 min sans nouvelles, limite les demandes par adresse IP.
- **Code** : 6 caractères sans ambigus (ni 0, O, 1, I, L). Il sert deux fois : trouver l'adresse, et être admis par l'hôte.
- **Admission** (hôte, ConnectionApproval) : code, même construction du jeu, places. Raison du refus montrée à l'invité.
- **Réseau local** : l'invité appelle « CODE » en diffusion UDP, l'hôte qui a ce code répond son port. Pas d'adresse à taper.
  Rejoindre cherche d'abord en local (1 s), puis dans l'annuaire. Moi seul : l'hôte n'écoute que sur ce PC.
- **Pont** : le jeu lance `cloudflared` dans un groupe Windows fermé avec lui, même s'il plante. La partie commence tout de suite ;
  l'état du pont et le code s'affichent sur la tablette et l'écran du PC. Un échec n'arrête pas la partie.
- **Adversaires** : J vs Bots (joueurs alliés, bots alliés entre eux), J vs J/Bots, J vs J (pas de bots), et « Aucun (stand) » pour
  garder le stand à plusieurs. Entre alliés, les balles passent sans blesser.
- **Bots** : l'hôte règle « Bots » à places − joueurs, à chaque arrivée et départ. Une seule source : le réglage existant, 0 à 9.
- **Apparition** : l'hôte donne à chacun la première des 10 places libres (5 postes × 2 rangs).
- **Retour au menu** : bouton sur la tablette (deux appuis). Hôte parti ou refus : menu, avec la raison.
- **Lignes de commande** : inchangées, elles sautent le menu. `-menu` : menu au clavier sans démarrer le casque. `-code`, `-annuaire`.
- **Pas** des autres joueurs et des bots.

## Ordre
1. Règles pures et tests : `JoinCode`, `MatchRules`, `StartMenuModel`, `SpawnSpots`, options de lancement.
2. Annuaire, essayé en local.
3. Réseau : `JoinTicket`/admission, `LanBeacon`, `BridgeHost`, `CodeBook`, `MatchHost`, reprise de `SessionBootstrap`.
4. Jeu : équipes, bots qui remplissent, pas, tablette (code, retour au menu).
5. Menu : `StartMenu` (panneau, laser, souris, saisie), scène, scripts de lancement.
6. Deux suites, jeu construit, essais à plusieurs fenêtres, mesure à 10 (joueurs + bots), puis essai réel après accord.
