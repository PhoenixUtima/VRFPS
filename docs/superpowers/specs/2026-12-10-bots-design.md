# Bots (étape 16, première partie)

Demandé le 2026-12-07 (« mode bots : déplacement, tirs, entre eux aussi ; micro battle royale à 4–5 ») et le 2026-12-10
(« tu commences les bots et le battle royale »). Cette partie : des adversaires qui marchent sur la carte actuelle, et une
santé pour tout le monde. Elle sert de socle à la battle royale.

## Choix (faits en l'absence de l'utilisateur, tous réglables)
- Menu Partie, ligne « Bots » : Non, 1 à 4. Défaut Non : le stand reste un stand.
- Chacun pour soi : un bot tire sur le premier joueur ou bot qu'il voit.
- Santé 100, tête ×2,5. Un joueur touché récupère après 6 s sans être touché. À zéro : écran rouge sombre 3 s, puis retour
  à son poste, santé pleine, armes gardées. Un bot tombe et revient ailleurs 5 s plus tard.
- Les dégâts entre joueurs ne comptent que s'il y a des bots : à deux au stand, rien ne change.
- Un bot n'est pas un tireur parfait : 0,6 s de réaction, 4° d'erreur au début, 1,2° après 2,5 s de visée, rafales, rechargement.

## Structure
- Core `BodyHit` : rayon contre tête, buste, jambes (calcul pur, pas de collider : rien ne gêne les mains ni les armes).
- Core `Vitality`, `BotBrain` : santé, décisions de tir.
- Runtime/Combat `IBody` + `Ballistics` : le tir des joueurs et des bots passe par le même rayon sur l'hôte.
- `PlayerHealth` (prefab joueur), `Bot` (prefab réseau, décidé par l'hôte), `BotDirector` (scène : suit le réglage).
- Déplacement : `NavMeshAgent` sur un maillage calculé au lancement d'après les colliders (vaudra pour toute carte).
- Corps : mêmes `PlayerBody` et `HandVisual` que les joueurs, posés par `BodySolver`.

## Écarté
Bot = joueur complet avec inventaire et gestes : très lourd, et invisible pour l'adversaire. Collider par membre : gêne les
prises et les armes. Arbre de comportement : inutile pour « se promener, voir, tirer ».
