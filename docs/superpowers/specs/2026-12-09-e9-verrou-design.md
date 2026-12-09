# E9 — Verrou du fusil de précision — conception courte (validée le 2026-12-09)

## Pourquoi
Le fusil de précision tire encore en semi-automatique (spéc. munitions, étape 9). L'utilisateur veut le geste réaliste
(choix A), **avec tolérance**.

## Décidé avec l'utilisateur
1. Attraper : la main qui ne tient pas l'arme, au contact de la boule ou du levier (zone large ~4 cm), gâchette latérale.
2. Lever : le levier tourne autour de l'axe du canon en suivant la main ; levée validée dès 45° (sur 60°). Pas levé :
   le verrou ne recule pas.
3. Tirer : course 9 cm, douille (ou balle) éjectée à droite dès 6 cm ; plus court : la chambre se voit dans la fenêtre.
4. Pousser : au retour, la balle suivante du chargeur est chambrée.
5. Rabaisser : fermé sous 15°. Tolérance : lâché tout en avant, le verrou retombe seul (fermé) ; lâché en arrière ou à
   mi-course, il reste ouvert.
6. Gâchette sans effet tant que le verrou n'est pas fermé ; douille dans la chambre → clic à vide.
- Insérer un chargeur ne chambre plus (comme le pistolet) ; verrou visible chez les autres (levée + course) ; sons à
  l'ouverture et à la fermeture ; levier et corps du verrou mobiles, fenêtre d'éjection comme le fusil à pompe.

## Approches
- A (retenue) : réaliste en quatre temps, tolérances larges.
- B : deux temps (levée et rabattement automatiques) — rejetée par l'utilisateur.

## Choix laissés au constructeur (mes choix)
- Core `BoltThrow` (pur) : angle + course ; rotation seulement en place, recul seulement levé ≥ 45° ; événements Opened /
  Closed comme `ActionStroke`. `ActionRules` : fusil de précision ByHand + CyclesByHand, seuil 6 cm, `LockedDeg` = 15,
  `BoltLiftOk` = 45. Le verrou ne reste jamais bloqué ouvert (comme la pompe).
- Réseau : `ActionNet` gagne l'angle (octet, degrés).
- Vue : `ActionMoving` = verrou (recule) ; enfant `BoltLift` = levier + corps (tourne autour de l'axe du canon) ;
  `ActionZone` sur la boule ; fenêtre (EjectionBolt + ChamberRound laiton) comme le fusil à pompe.
- Arme rangée ou lâchée verrou ouvert : il se referme seul (et chambre s'il avait été ouvert), comme la pompe.
- Sons : BoltOpen au seuil, BoltClose au retour ; plus de cycle de verrou automatique après le tir.

## Étapes
1. Core + règles + registre (EditMode).  2. Réseau, animateur, prise (PlayMode BoltTests).  3. Modèle + captures + fusion.
