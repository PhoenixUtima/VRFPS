# Essais au casque à faire

Coché : essayé par l'utilisateur. Le reste n'a pas encore été essayé au casque. Note « ok » ou ce qui cloche, une ligne suffit.
Lancer : « VRFPS à tester » sur le bureau (ou `tools\jouer.cmd`), puis « Jouer au casque » dans le jeu.

## Tous les modèles refaits (0.6.0)
- [ ] Stand : les armes, chargeurs, râteliers, casiers et établis paraissent vrais de près. Rien ne brille comme du plastique mouillé.
- [ ] Gants : les doigts se plient sur la poignée et la détente ; la main ne traverse pas l'arme.
- [ ] Prendre, ranger, recharger chaque arme : les gestes tombent au même endroit qu'avant (poignées, chargeurs, viseurs).
- [ ] Plastron, cartouchière, sac, grenades, soins, marteau, planches : on les trouve et on les prend comme avant.
- [ ] Ville : portes, fenêtres, volets, balcons, toits, barrages, sacs de sable, gravats. Regarder de près puis s'éloigner : rien ne saute à l'œil quand le détail change.
- [ ] Intérieurs : escaliers et garde-corps ; monter reste doux, sans secousse.
- [ ] Barrages au bord de la carte : on ne passe toujours pas.
- [ ] Fluidité au casque, en ville avec des bots, comme en 0.5.3.

## Magasin (0.5.0)
- [ ] Accueil, « Magasin » : on arrive dans la boutique, on y marche. Casque, PC, téléphone.
- [ ] Finir une manche (plus de 45 s) : points gagnés affichés à la fin.
- [ ] Comptoir : acheter demande deux appuis. Textes lisibles, à portée au casque ?
- [ ] Établi : peindre chaque partie d'une arme ; les autres joueurs voient la peinture.
- [ ] Glace : se voir bouger, changer de tenue. Au casque, l'image est-elle à la bonne distance ?
- [ ] Équipement de départ : il est là en début de manche.
- [ ] Fusil semi-automatique et carabine courte : gris au râtelier tant que pas achetés ; tenue, visée, rechargement.
- [ ] Après une mise à jour : points et achats toujours là.

## Coin équipement (0.5.2)
- [ ] Râtelier : armes debout, canon en haut, poignée vers toi. Prise et repose à la main au casque : à bonne hauteur ?
- [ ] Six râteliers à chargeurs, un par sorte : prendre un chargeur plein, le ranger dans sa poche ou le reposer.
- [ ] Deux casiers : viseurs d'un côté ; silencieux, lampe et laser de l'autre.
- [ ] Lampe et laser sur chaque arme : à droite du garde-main, sous le canon pour le pistolet.
- [ ] Allumer, éteindre : casque, gâchette de la main de soutien ; PC, touche L ; téléphone, bouton LAMPE.
- [ ] Laser : le point tombe où l'arme pointe, visible de loin, vu par les autres joueurs.
- [ ] Lampe : assez forte la nuit et dans les maisons ? Un bot éclairé te voit de plus loin.
- [ ] Casque : le joystick droit enfoncé ouvre maintenant bien le micro (il ne marchait pas en 0.5.1).
- [ ] Au stand : assez de place pour sortir du coin équipement (par la gauche) ?

## Voix (0.5.1)
- [ ] Au départ, micro éteint : aucun témoin affiché, les autres ne t'entendent pas.
- [ ] Menu ≡, « Micro » : En appuyant (casque : joystick droit enfoncé ; PC : N ; téléphone : PARLER) ou Toujours. Le témoin s'affiche.
- [ ] Téléphone : Android demande l'accord ; refusé, le jeu continue sans micro.
- [ ] À deux : voix claire, qui vient du joueur, plus faible de loin et derrière un mur. Retard supportable ?
- [ ] Parler près d'un bot ennemi : il vient voir.

## Troisième passe de corrections du 2026-12-24
Détail : `docs/retours-2026-12-24.md`, points 25 à 29.
- [ ] Tirer sans viser : plus de réticule, balles très dispersées ; en joue, précis. PC et téléphone.
- [ ] Clavier, R : l'arme s'incline dans la main ; chargeur dehors, chargeur neuf, culasse. Fusil, précision, pistolet, pompe.
- [ ] Clavier, I : même inclinaison, viseur à glisser.
- [ ] Clavier, A : inventaire. Clic pour équiper, glisser pour déplacer. Il ne s'ouvre plus tout seul en tournant.
- [ ] Clavier, 2 : le bras gauche sort l'arme et la passe à la main droite ; 2 encore : l'inverse.
- [ ] Téléphone : bouton SAC.

## Deuxième passe de corrections du 2026-12-24
Dans l'ordre d'une partie. Détail : `docs/retours-2026-12-24.md`, points 15 à 24.
- [x] Créer une partie (réseau local ou Internet, n'importe quel mode) : on arrive au stand, grand écran avec le code, on marche, on tire.
- [ ] Prendre une arme au râtelier, un viseur au casier : l'écran dit avec quoi on part. Un seul pistolet en ville.
- [ ] Pupitre : équipe, Prêt, Lancer (Entrée au clavier). Lisible et à portée au casque ?
- [ ] Un ami entre avec le code : il apparaît sur l'écran ; l'hôte lance, les deux arrivent en ville ; retour au stand après la manche.
- [ ] Vue qui bouge en marchant : assez au clavier ? Au casque, pas de nausée ?
- [ ] Clavier, mains vides : bras le long du corps, à l'arrêt, en marchant, en courant.
- [ ] Clavier : prendre et ranger l'arme du dos, par-dessus l'épaule.
- [ ] Zone : jamais de départ juste à côté.
- [ ] Montagne : la route, le sentier, la vue d'en haut ; bots qui y montent ; fluidité au casque.
- [ ] Drapeau, zone, survie : jamais commentés.

## Corrections du 2026-12-24 (l'après-midi)
Dans l'ordre d'une partie. Le reste est validé : `docs/retours-2026-12-24.md`.
- [x] Le jeu s'ouvre en plein écran ; F11 et le bouton Réglages, Écran passent en fenêtre.
- [x] Mêlée : les bots se battent entre eux, chacun sa couleur.
- [x] Équipes et battle royale : bleus contre rouges, choix de l'équipe au panneau.
- [x] Un combattant tombe : son arme et ses chargeurs restent au sol, on les ramasse. Au retour, on a l'arme choisie.
- [x] Bots : ils ne voient plus de trop loin sur les côtés, moins bien si on est accroupi ; ils se tournent vers un tir.
- [x] Marche : longs pas chez les autres ; son plus long ; aucun bruit accroupi.
- [ ] Vue qui bouge en marchant : au clavier, puis au casque. Nausée : Réglages, Vue en marchant, Stable.
- [ ] Main avant sur le canon, comme sur ta photo : toi au casque, toi au clavier, les bots.
- [ ] Clavier, mains vides, regarder par terre : la main reste droite.
- [ ] Clavier, touche I : arme de près, cliquer sur le viseur, puis sur un viseur de l'inventaire.
- [x] Mort : la tienne au ralenti, et celle des bots.
- [x] Départ : abri, maison écroulée ou bivouac.

## Menu dans la planque, chargements, soldats (2026-12-24)
- [x] Double-clic : le jeu s'ouvre directement. « Jouer au casque » : casque démarré (journal du 2026-12-24, 11 h 03).
- [ ] Logiciel Meta bloqué : le jeu se rouvre au clavier après 45 s et le dit. (2026-12-24 : marche, vu dans son journal, avec 20 s ; le casque a démarré au deuxième essai)
- [ ] Au casque : accueil lisible devant soi, carte sur la table, radio à droite, tableau à gauche. Laser et doigt. ≡ : recentre.
- [ ] La table ne gêne pas, taille et hauteur des objets crédibles.
- [ ] Chargement au casque : grand écran immobile, pas de nausée, retour en douceur dans la partie.
- [ ] Clavier : caméra d'un poste à l'autre, réglages (volume, souris, image) retenus au lancement suivant.
- [ ] Les soldats, homme et femme, de près et de loin ; ses propres bras ; réglage « Silhouette » (menu en jeu, page Équipement).

## Nouvelle apparence (2026-12-24)
- [ ] Image toujours fluide au casque, au stand puis dans la ville dense (nouvelles textures, ombres de contact).
- [ ] Lumière de 17 h : trop dorée, trop sombre dans les pièces ? Essayer aussi midi et la nuit.
- [ ] Les autres joueurs : silhouette crédible de près, couleur du joueur reconnaissable de loin malgré le camouflage.
- [ ] Ses propres bras et jambes, vus de ses yeux, quand on tire et quand on s'accroupit.
- [ ] Armes et balles en main : le métal fait-il vrai ?
- [ ] Façades de près et de loin : pas de scintillement sur la crasse au pied des murs.

## Menu et parties (nouveau)
- [ ] Créer une partie, J vs J/Bots, 10 places : 9 bots, image fluide ?
- [ ] J vs Bots : les bots ne se tirent pas dessus, tes balles passent à travers un ami.
- [ ] Rejoindre avec un code, au clavier du panneau (2e fenêtre ou autre PC, réseau local puis Internet).
- [ ] Le code se lit sur la tablette, page Partie. « Retour au menu » : deux appuis.
- [ ] On entend les pas des autres joueurs et des bots, au bon endroit.

## Ville (nouveau, 2026-12-23)
« Créer une partie », ligne « Carte », puis « Lancer ». En relancer plusieurs : chaque ville est différente. Adversaires « Aucun » : visite tranquille.
- [ ] Image fluide dans une ville dense et dans une ville boisée ; pas de secousse pendant la construction (1 s au début).
- [ ] Abri de départ : râtelier, casier et munitions à portée de main, comme au stand.
- [ ] Entrer dans un bâtiment, monter l'escalier jusqu'au toit, redescendre : on ne se coince pas, pas d'à-coups.
- [ ] Arbres : assez réalistes ? changement de détail visible en approchant ou à la lunette ?
- [x] Course (appui sur le joystick gauche en avançant). **ok, pas de nausée (2026-12-23)**
- [ ] Assez de couverts, équilibre entre villes vides et villes pleines.
- [x] Dénivelé : **pas assez poussé (2026-12-24)**, prochaine étape (voir `docs/suite.md`).
- [ ] Bots : on les croise assez souvent, ils entrent dans les bâtiments.
- [x] Taches de sang du côté du tir. **se voient bien (2026-12-23)**
- [ ] Mort en troisième personne : la coupe vers la vue extérieure gêne-t-elle au casque ? durée (4,5 s) ? « TIREUR » lisible ?
- [ ] À plusieurs : la tête des autres (cagoule, casque), plus de cube.
- [ ] Hors combat : retour dans un autre abri, loin des autres.

## Modes de jeu (étape 4)
Menu, « Créer une partie », ligne « Mode » (en ville seulement).
- [ ] Le menu : lignes Mode et Retours lisibles, faciles à changer au laser.
- [ ] Chacun pour soi, équipes : score lisible, coéquipiers reconnaissables, retour dans un abri.
- [ ] Drapeau (seul puis en équipes) : on voit où aller, prise et dépôt clairs.
- [ ] Zone à tenir : zone visible de loin, points qui montent.
- [ ] Survie : vagues ni trop faciles ni trop dures, sac et retours.
- [ ] Battle royale : cercle visible, vitesse, dégâts dehors ; suivre un joueur une fois éliminé (nausée ?).

## Objets à trouver (étape 5)
- [ ] Départ au pistolet avec un seul chargeur ; un chargeur de pistolet dans l'abri. Trop peu, assez ?
- [ ] Prendre sur une caisse à la main : arme (bande rouge), viseur (bleue), chargeur ou cartouches (jaune, vont seuls au plastron).
- [ ] Les armes sont dans les bâtiments : assez faciles à trouver ? caisses jamais dans le passage ?
- [ ] Les bots commencent aussi au pistolet, puis vont à pied chercher une arme dans sa caisse, qui se vide.

## Décor (étape 6)
- [ ] Façades, volets, balcons, toits, voitures, rues, herbe, intérieurs : ce qui fait encore « simpliste ».
- [ ] Image toujours fluide au casque en ville dense ; détails qui apparaissent d'un coup en approchant ?
- [ ] Image toute blanche au lancement ? (vue une fois en essai automatique, jamais reproduite)

## Démarrage
- [ ] Casque pas encore mis : le jeu attend, puis démarre quand tu le mets. Entrée = clavier.
- [ ] Image fluide, seul puis avec 4 bots.

## Corps
- [ ] Tête penchée très bas, ou en boule par terre : le corps ne se retourne pas.
- [ ] Avatar : bras, jambes, accroupi, taille (bouton Recalibrer), page joueur (couleurs, casque, mains seules).
- [ ] Attraper un chargeur du plastron, le pistolet de l'étui, la bandoulière et l'arme dans le dos : tout suit bien le torse.

## Armes
- [ ] Pistolet 1911 : culasse, canon qui bascule, balle posée à la main.
- [ ] Fusil, précision, pompe : fenêtre d'éjection, balle dans l'axe, rechargement.
- [x] Une arme dans chaque main : chaque gâchette tire la sienne, A à droite et X à gauche changent le mode. **ok (2026-12-10)**
- [x] Sons : tirs de près et de loin, rechargement, cibles. **ok (2026-12-10), mais on n'entend pas les pas des autres joueurs**
- [x] Sac d'inventaire : se lit-il bien (contraste) ? **oui (2026-12-10)**

## Bots et à deux
- [ ] 4 bots : difficulté, voile rouge quand tu es touché, retour au poste.
- [ ] Toi au casque qui héberges, une deuxième fenêtre au clavier (`tools\clavier.cmd`) : chacun voit l'autre bouger et tirer.

## Visages et mise à jour (points 30 à 32)
- [ ] Visages de près au casque : yeux, peau, jointure du cou ; toujours fluide à plusieurs.
- [ ] Accueil, bouton « Mise à jour » au casque : message lisible, page ouverte sur l'écran du PC.
- [ ] Téléphone : recharger au doigt (fusil, pompe, précision, pistolet), marcher en même temps, FERMER, ACCROUPI.

## Armes, chargeurs, silencieux (points 33 à 37)
- [ ] Précision : tête = une balle, corps = deux.
- [ ] Recul : une balle, puis une rafale, à une main et à deux. Trop fort, trop faible ?
- [ ] Silencieux : le prendre au casier, l'approcher du bout du canon, tirer, le reprendre à la main.
- [ ] Fusil d'assaut : tambour et petit chargeur au plastron (on prend bien celui qu'on vise ?), dans le puits, puis au sol.
- [ ] Mitraillette : tenue (main sur la poignée), chargeur par-dessous, bouton d'armement à gauche, visée, à une main.

## Armes modernes, équipement, rendu caméra (points 38 à 42)
- [ ] Fusil d'assaut, pompe, précision refaits : tenue des deux mains, visée, rechargement, levier et verrou au même endroit qu'avant ?
- [ ] En joue sans viseur (pompe, précision) : la crosse ne gêne pas la vue.
- [ ] Tambour : rond vu de face, facile à mettre et à retirer.
- [ ] Plastron, poches, radio : rien ne gêne la prise des chargeurs ; antenne pas dans la vue.
- [ ] PC et téléphone, Réglages, « Rendu : Caméra / Net » : trop fort, trop faible ? Fluide sur le téléphone ?
- [ ] Au casque : aucune déformation d'image, et pas de ligne « Rendu » dans Réglages.

## Lunettes et ombres (2026-12-25, 0.3.2)
- Lunettes ×4 et ×8 : réticule lisible, centre rouge, image stable, pas d'ombre qui gêne quand l'œil bouge.
- Vision nocturne et thermique : grain sans rayures, croix claire dans la thermique.
- Holo : toute la vitre est dégagée ; le bouton de réglage a baissé de 2,5 mm avec le boîtier.
- Fluidité inchangée (réglage d'ombres du casque non modifié).

## Menu et visée (2026-12-25, 0.3.3)
- [ ] Le menu grandit en s'ouvrant, sans gêner ; ses boutons répondent tout de suite.
- [ ] Rien n'est ajouté à la visée au casque : l'arme suit les mains comme avant.
- [ ] Les bots épaulent leur arme ; en marchant ils tirent moins juste.

## Menus à zoom (2026-12-25, 0.3.4)
- [ ] Menu ≡ : l'écran de départ se vise bien au laser ; la page qui grandit ne gêne pas.
- [ ] Accueil : la page grandit sans donner la nausée ; Mise à jour et Quitter s'affichent devant soi.

## Ville vivante (2026-12-25, 0.3.5)
- [ ] Porte et fenêtre : poser la main sur le battant et serrer pour l'ouvrir ou le fermer ; coup de poing dans une vitre.
- [ ] Franchir une fenêtre en courant : 0,7 s, sans nausée ; sinon, le dire (à remplacer par un passage plus lent ou un fondu).
- [ ] Avions et chute : volume sonore supportable, fluidité pendant le feu.
- [ ] Écran de chargement : les trois mises en page se lisent sur l'écran fixe.

## Bords, voitures, survie (2026-12-25, 0.3.6)
- [ ] Survie : on commence au milieu des caisses ; 30 s suffisent pour s'équiper à la main ; elles reviennent entre les vagues.
- [ ] Poche pleine : lâcher un chargeur dessus le range dans le sac.
- [ ] Prendre l'arme posée sur la banquette d'une voiture, à travers la vitre.
- [ ] Barrages : on bute dessus sans secousse ; les montagnes au loin ne scintillent pas.

## Meubles et rues (2026-12-25, 0.3.7)
- [ ] Traverser quelques appartements : on ne se coince pas, les meubles ont la bonne taille.
- [ ] S'abriter derrière un meuble : il arrête les balles là où on le voit.
- [ ] Les meubles apparaissent sans saut gênant en approchant d'une fenêtre.
- [ ] Rue meublée : aucun ralentissement en tournant la tête.

## Bras, munitions, meubles (2026-12-25, 0.3.8)
- [ ] Boîte de cartouches ouverte sur un meuble : la main dedans en sort une ; la pousser dans le chargeur tenu par l'autre main. Le compte de la boîte baisse. Près d'elle, la poche donne le chargeur à garnir, pas le plus plein.
- [ ] Meuble : le saisir, il suit la main à l'allure de son poids ; à deux mains il tourne. Tiré ou poussé d'un coup sec par le haut, il bascule. Vérifier que la marche freinée par le poids ne donne pas la nausée.
- [ ] Ce qui est posé dessus tombe, puis disparaît ; un chargeur ou une boîte tombe à côté et se ramasse.
- [ ] Clavier : E = main droite, X = main gauche ; appui court prend, tenu la souris déplace ce bras. X tenu + 1, 2 ou 3 : la gauche sort l'arme ; clic droit la tire.
- [ ] Clavier : E tenu sur un meuble et marcher, il suit ; E et X ensemble, à deux mains. Appui court : il bascule, puis se relève.
- [ ] Clavier et téléphone : E sur une boîte, cliquer dans la boîte, glisser la balle sur le chargeur, lâcher.
- [ ] Téléphone : MAIN G et TIRER G à gauche ; seuls les boutons utiles restent affichés.

## Grenades, fumée, souffle (2026-12-25, 0.3.9)
- [ ] Grenade et fumigène en haut du plastron : les prendre, ôter la goupille (gâchette de cette main, ou l'autre main sur l'anneau), lancer d'un vrai geste. La portée paraît juste ; goupille en place, elle revient au plastron.
- [ ] Explosion : elle fait peur sans gêner la vue ; la trace et les trous restent au sol et aux murs ; meubles renversés, vitres cassées.
- [ ] Fumée : les bots ne voient plus au travers ; la lunette thermique, si. Fluidité au milieu du nuage.
- [ ] Courir longtemps : le souffle s'entend de plus en plus fort, jusqu'à un plafond ; ensuite c'est le repos qui s'allonge. Pas agaçant.
- [ ] Un bot de dos se retourne quand on court ou qu'on tire près de lui ; en marchant doucement, non.
- [ ] Clavier : 4 et 5 tenues puis lâchées. Téléphone : GREN. et FUMI., cachés quand il n'y en a plus.

## Relever, soins, plaques (2026-12-25, 0.4.0)
- [ ] Allié à terre : l'anneau sur sa poitrine se voit ; une main posée 4 s le relève. On l'atteint sans se faire mal en se baissant.
- [ ] Bandage à la hanche gauche, plaque juste derrière : les prendre sans attraper une cartouche ni le pistolet.
- [ ] Bandage tenu contre l'autre avant-bras 3 s ; plaque tenue contre la poitrine 2 s. Lâcher avant la fin annule.
- [ ] Santé au poignet gauche : lisible en levant la main, invisible sinon.
- [ ] Clavier : H bandage, J plaque, E tenu pour relever. Téléphone : SOIN, PLAQUE, RELEVER.
- [ ] Explosion : la boule de feu orange se voit bien en plein soleil.

## Barricades et bots (2026-12-25, 0.4.1)
- [ ] Planches (à ramasser) : une main en tient une contre l'ouverture, elle se cale ; l'autre prend le marteau à la ceinture et tape. Quatre bons coups. Amusant, pas fatigant ; le coup se sent dans la main.
- [ ] Prendre le marteau ou une planche sans attraper autre chose à la ceinture.
- [ ] Un bot arrêté par les planches les casse à coups de pied ; on a le temps de réagir. On tire entre deux planches.
- [ ] Survie : coureur, tireur et blindé se reconnaissent de loin ; le blindé n'est pas interminable.
- [ ] Battle royale : à terre, un bot allié vient relever.
- [ ] Clavier : E tenu devant une porte, planches en poche, cloue ; appui court ouvre toujours. Téléphone : CLOUER.

## Météo et caméra au casque (2026-12-26, 0.4.2)
- [ ] Menu ≡, page Partie : « Caméra au casque » sur Léger puis Complet. Est-ce agréable, ou est-ce que ça gêne ? Net la coupe tout de suite.
- [ ] Complet sous la pluie : chaque goutte sur l'objectif paraît unique (pas dédoublée entre les deux yeux) et ne gêne pas la visée. Tourner la tête vite les chasse.
- [ ] Même avec Complet, la main touche bien ce qu'elle semble toucher ; l'image reste fluide.
- [ ] Pluie : elle s'arrête sous un toit, à l'œil et à l'oreille. Orage : l'éclair d'abord, le tonnerre ensuite ; pas trop violent dans le casque.
- [ ] Brouillard : les bots ne voient pas plus loin que toi.
- [ ] L'hôte choisit la météo dans le menu ≡, réglage « Météo » (au hasard par défaut, clair une fois sur deux).
