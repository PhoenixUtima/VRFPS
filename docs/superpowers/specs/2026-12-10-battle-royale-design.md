# Micro battle royale (étape 16, deuxième partie)

Demandé le 2026-12-07 (« micro battle royale à 4–5, 1 joueur + bots, ou invités ») et le 2026-12-10. Les quatre règles
ont été proposées à l'utilisateur ; tout le reste est un choix fait en son absence, réglable.

## Règles proposées
1. Une petite carte à part, environ 150 m : maisons, murets, arbres.
2. Éliminé jusqu'à la fin de la manche, en spectateur ; puis nouvelle manche.
3. Départ avec le pistolet seul ; le reste se trouve dans les maisons.
4. Un cercle qui rétrécit en 5 minutes environ et blesse ceux qui sont dehors.

## Choix
- **Lancer** : menu Partie, ligne « Carte » : Stand extérieur ou Village. Choisir Village (hôte) emmène tout le monde et lance
  les manches à la chaîne ; revenir au Stand rend le stand comme avant.
- **Combattants** : la ligne « Bots » décide. À « Non », les bots complètent jusqu'à 5, sinon une partie seul n'aurait pas
  d'adversaire.
- **Manche** : 10 s de préparation (personne ne peut blesser), jeu, fin quand il reste un combattant, 8 s d'annonce, suivante.
- **Cercle** : centre tiré au hasard à chaque manche, rayon de départ couvrant toute la carte. Quatre paliers : attente puis
  rétrécissement ; dégâts par seconde croissants (1, 2, 5, 10). Au dernier palier le rayon finit à 0 : la manche finit toujours.
- **Santé** : pas de récupération automatique hors du cercle ; dedans, comme au stand.
- **Spectateur** : le joueur éliminé voit la carte d'en haut du bord du cercle, sans arme ni corps ; il se déplace librement au
  sol. Pas de vue collée dans la tête d'un autre : elle donne la nausée en casque.
- **Butin** : une trentaine d'emplacements dans les maisons ; à chaque manche un tirage, armes longues et leurs chargeurs ou
  cartouches, viseurs. Ce qui traîne est ramassé entre deux manches.

## Structure
- Core `CircleSchedule` : rayon, centre et dégâts à un instant (pur). Core `BattleRound` : préparation, jeu, fin, vainqueur (pur).
- Runtime/Battle `BattleDirector` (objet réseau de la scène) : l'hôte décide, partage phase, heure de départ, centre, survivants.
- Carte : racine « Village » dans la même scène, 1200 m à l'est, éteinte au stand. Pas de deuxième scène : les joueurs, réglages
  et objets réseau restent en place.
- `BotDirector.Area` suit la carte ; en manche, un bot tombé ne revient pas, et un bot hors du cercle y retourne.

## Écarté
Scène séparée chargée par le réseau : tout recharger pour rien. Parachute : hors sujet pour 150 m. Équipes : à 5, chacun pour soi.
