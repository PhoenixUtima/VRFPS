# Prototype v2 : corrections après le premier essai au casque

Retours de l'utilisateur après le premier essai (2026-12-06) :
- l'arme tenue à une main pointe vers le haut quand la manette vise droit devant (90° de trop) ;
- l'arme fait des tourbillons à deux mains ;
- les panneaux X/Y doivent devenir de petits menus en rond, animés à l'ouverture et à la fermeture, où l'on choisit avec le joystick gauche ;
- améliorer la qualité visuelle :
  - HUD plus proche ;
  - rendu des armes ;
  - style, textures, ambiance ;
  - particules ;
- travailler les sons en profondeur ;
- des mains à la place des blocs.

## Décisions (prises par Claude, à confirmer au casque)

### Repère de la main
- Cause des 90° : la pose « grip » d'OpenXR a son axe avant dans l'axe du poing fermé, qui est vertical quand on tient une crosse de pistolet.
- Correction : chaque main de l'avatar reçoit un enfant `Grip` tourné de (90, 0, 0). Dans ce repère, l'avant suit la direction du tir et le haut est vers le haut.
- L'arme et les mains visibles utilisent ce même repère : il n'y a qu'un réglage, `PlayerAvatar.GripEuler`.

### Visée à deux mains
- Le haut de l'arme est le haut de la main de la poignée, projeté perpendiculairement au canon.
- S'il devient presque parallèle au canon, on utilise un repli stable, et on garde le dernier haut valable.

### Menus en rond
- X ouvre le menu des armes, Y celui des viseurs. L'ouverture et la fermeture sont animées.
- Armes (précision de l'utilisateur après coup) : on prend l'arme **à la main**, comme l'ancien panneau. Le menu apparaît à 25 cm devant la main gauche, reste fixe, la case survolée par une main s'éclaire ; le déplacement reste possible et le menu se ferme si l'on s'éloigne de 1,5 m.
- Viseurs : le joystick gauche sélectionne une case ; on valide en relâchant le joystick (geste « pousser puis relâcher »). Le déplacement est suspendu pendant ce menu.
- Ré-appuyer sur X ou Y ferme sans rien changer.
- Le menu des viseurs contient « Mire » (aucun viseur). Choisir un viseur le monte directement sur le rail, à sa position par défaut ; les viseurs incompatibles sont grisés.
- On peut toujours faire glisser le viseur monté sur le rail, ou l'en retirer à la main.

### Rangement des armes (demande suivante de l'utilisateur)
- Choix de l'utilisateur : deux armes longues dans le dos (une par épaule, dégainées et rangées par-dessus l'épaule), le pistolet à la cuisse droite ; la troisième arme longue est en réserve, accessible par le menu X qui l'échange avec une arme du dos.
- Choix de l'utilisateur : une arme lâchée ailleurs que dans un étui tombe au sol ; on la ramasse à la main.
- Mes choix : le buste suit le cap de la tête avec une zone morte de 35° ; perte de suivi de la manette → l'arme est rangée, jamais lâchée ; une arme tombée sous le monde (y < −20 m) revient dans un étui libre ; seul son propriétaire peut ramasser son arme ; l'arme au sol est simulée par l'hôte.
- Tous les viseurs sont compatibles avec toutes les armes (demande de l'utilisateur). Un viseur monté sur une autre arme reste grisé.

### Murs et vibrations (demande de l'utilisateur)
- L'arme tenue est repoussée hors du décor (boîte englobante, jusqu'à 3 itérations), sans bloquer la main ; le joueur, les déclencheurs et les objets physiques libres (douilles, armes au sol) sont ignorés.
- Vibrations : contact du mur (plus fort selon l'enfoncement), dégainer, ranger, ramasser, lâcher, survol et choix dans les menus.

### Mains
- Mains gantées construites par code : paume, phalanges et pouce articulés.
- Les doigts suivent la gâchette latérale (majeur, annulaire, auriculaire) et la gâchette (index).
- Main sur l'arme : pose de prise. La main du canon colle visuellement au garde-main.

### Rendu
- Textures générées par code avec leurs cartes de relief : gravier, terre, béton, bois, métal, polymère, acier peint.
- Armes refaites avec des volumes biseautés et des détails : poignée inclinée, chargeur, pontet, fenêtre d'éjection, rail crénelé.
- Ciel procédural, soleil de fin d'après-midi, brume légère, post-traitement (tonemapping ACES, bloom léger).
- Décor : buttes de terre, auvent au-dessus du pas de tir, sacs de sable, arbres simples.

### Particules
- Tir : éclair et lumière au canon, fumée, douilles éjectées (physiques).
- Impacts : étincelles sur l'acier et marque d'impact qui s'efface, poussière sur la terre.
- Ambiance : poussière dans le soleil sous l'auvent.

### Sons
Tous les sons sont synthétisés par code en fichiers WAV : aucune ressource externe, résultat reproductible.
- Tirs par arme, en couches : claquement, corps, grave, écho de la butte.
- Mécanique : chargeur sorti puis remis, culasse, clic à vide, sélecteur de tir, douilles qui tintent.
- Cibles : « ding » métallique joué avec le retard du son (distance / 343 m/s), chute, remontée.
- Interface : ouverture et fermeture du menu, survol, validation, clic de viseur.
- Ambiance : vent en boucle, oiseaux. Pas sur le gravier.

## Tâches
1. Repère de la main, visée à deux mains stable, HUD rapproché.
2. Menus en rond (remplacent les panneaux).
3. Mains gantées articulées.
4. Textures, matériaux, armes et viseurs refaits, décor, lumière, post-traitement.
5. Particules (tir, douilles, impacts, ambiance).
6. Sons (synthèse, banque, lecture spatialisée, retards).
