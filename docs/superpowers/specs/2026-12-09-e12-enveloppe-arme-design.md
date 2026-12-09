# E12 — Enveloppe des armes tenues (collisions et prise « ailleurs »)

Demande de l'utilisateur (2026-12-08, notée « plus tard », reprise en autonomie le 2026-12-09) : revoir les collisions de
l'arme tenue et sa zone de prise, trop large.

## Constat

L'arme tenue est un seul pavé englobant toute l'arme plus 1,5 cm de marge (`WeaponDisplay.EnsureBody`). Ce pavé sert :
1. à repousser l'arme hors des murs (`WeaponRig.ResolveWalls`) : ses coins vides (sous le canon devant le chargeur, sous
   la crosse, au-dessus du garde-main…) butent contre le décor alors que l'arme ne touche rien ;
2. à « tenir l'arme ailleurs » (`GripModel`, 3 cm de tolérance) : on peut l'attraper dans le vide ;
3. au corps physique de l'arme au sol (`DroppedWeapon`) : elle repose sur ses coins vides.

## Choix (pris seul, utilisateur absent)

- Enveloppe = plusieurs pavés alignés sur l'arme, calculés à la génération : l'arme est découpée en tranches de 4 cm
  le long du canon ; chaque tranche reçoit le pavé de ce qu'elle contient (points des maillages, arêtes échantillonnées
  tous les 1 cm pour ne pas rater un long cylindre) ; les tranches voisines presque identiques (±5 mm) sont fusionnées.
- Stockée dans `WeaponView.BodyParts` (pavés en repère de l'arme). Au jeu : un `BoxCollider` par pavé sur l'objet « Body »,
  plus un pavé pour le viseur monté. Sans pavés (armes de test), l'ancien pavé unique reste.
- Même marge (1,5 cm) et même tolérance de prise (3 cm) qu'avant : seule la forme change.
- Mur, prise « ailleurs » et arme au sol utilisent tous l'enveloppe.

## Approches écartées

- Colliders convexes (MeshCollider convex) : un seul convexe garde les mêmes vides ; une décomposition convexe demande un
  outil externe.
- Pavés posés à la main par arme : fragile à chaque retouche du modèle.

## À éviter

- Une arme qui traverse un mur par un trou entre deux pavés (les tranches se touchent, marge comprise).
- Une baisse de fluidité : au plus ~16 pavés par arme.
