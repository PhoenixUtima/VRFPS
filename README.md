# VRFPS — prototype de FPS en réalité virtuelle (PC VR)

Stand de tir en solo, mais conçu pour le multijoueur : le solo est une partie hébergée par un seul joueur
(Netcode for GameObjects). Le joueur tient les armes à une ou deux mains, vise dans de vraies lunettes
(image grossie dans la lentille, ombre quand l'œil est mal placé), monte les viseurs à la main sur un rail,
et lit son HUD dans le viseur ou, sinon, sur une visière façon Tony Stark.

- Conception : `docs/superpowers/specs/2026-12-06-proto-fps-vr-design.md`
- Plan d'implémentation : `docs/superpowers/plans/2026-12-06-proto-fps-vr.md`

## Prérequis

- Unity **6000.4.10f1** avec URP (déjà configuré dans le projet).
- Casque PC VR via OpenXR : Quest avec **Meta Horizon Link** (testé), Valve Index ou HTC Vive.
- Sans casque : on joue au clavier et à la souris (voir « Clavier et souris »).

## Lancer

1. Ouvrir le dossier dans Unity Hub.
2. Ouvrir la scène `Assets/VRFPS/Scenes/Range.unity`.
3. Casque branché et Link actif, appuyer sur **Play**. La partie démarre en hôte (solo) sur 127.0.0.1:7777.

## Commandes

| Action | Commande |
|---|---|
| Se déplacer (fluide, sans téléportation) | joystick gauche, relatif au regard, 2 m/s |
| Courir | appui sur le joystick gauche en avançant, 4 m/s ; nouvel appui ou joystick lâché : arrêt |
| Tourner | joystick droit, crans de 45° |
| Tenir l'arme par la poignée | gâchette latérale, la main **au contact** de la poignée |
| Tenir le canon (deux mains) | gâchette latérale de l'autre main, **au contact** du garde-main |
| Tenir l'arme ailleurs (crosse, carcasse, bout du canon…) | gâchette latérale **au contact** de l'arme : elle reste tenue là où on l'a attrapée (sans tirer) ; avec l'autre main sur la poignée, cette main sert de soutien pour viser à deux mains |
| Tirer | gâchette principale de la main sur la poignée |
| Voir les balles restantes (hologramme) | gâchette principale de la main sur le canon |
| Recharger (chargeurs) | à la main : prendre un chargeur dans une poche du plastron (gâchette latérale, main libre), l'emboîter dans l'arme, armer ; sortir le chargeur engagé avec l'autre main ; insérer un chargeur ne chambre pas : armer ou B si la culasse est bloquée |
| Pomper (fusil à pompe) | la main qui tient le garde-main est la pompe : la tirer vers soi (la douille sort), puis la repousser (une cartouche monte) ; lâchée à mi-course, elle reste ouverte ; on peut tirer dès la pompe refermée (pas de délai) ; une cartouche pleine éjectée tombe et se ramasse (gâchette latérale), puis se charge comme une cartouche de la cartouchière |
| Manœuvrer le verrou (fusil de précision) | main libre sur la boule du levier (gâchette latérale) : lever le levier (au moins 45°), tirer le verrou vers soi (la douille sort), le repousser (une balle monte), rabaisser le levier ; lâché tout en avant il retombe seul, lâché reculé il reste ouvert |
| Armer (fusil d'assaut) | main libre sur le levier en T à l'arrière, sous le bout du rail (gâchette latérale) : le tirer vers soi (la balle sort vers 4 cm), le lâcher : il revient seul et chambre ; tiré à moitié, la balle se voit dans la fenêtre |
| Bloquer / libérer la culasse (pistolet, fusil d'assaut) | **B** : glissière ou levier tiré au bout → culasse bloquée ouverte (la balle chambrée sort) ; culasse bloquée → B la libère, elle avance et chambre |
| Cartouches à l'unité (pistolet, fusils) | chargeur en **main droite + B** : la cartouche du dessus tombe ; la ramasser (main libre, gâchette latérale, en l'air ou au sol) ; l'approcher de la fenêtre d'éjection d'une arme tenue par l'autre main, sans chargeur et chambre vide : elle est chambrée (culasse bloquée → elle se ferme) ; l'approcher du haut d'un chargeur tenu par l'autre main : elle y retourne ; lâchée ailleurs, elle retombe ; une balle chambrée éjectée en manœuvrant (levier, glissière, verrou, B) se ramasse aussi ; le haut du chargeur montre ses deux dernières cartouches |
| Charger des cartouches | prendre une cartouche à la cartouchière (hanche côté main faible, gâchette latérale), l'approcher de la fenêtre sous le fusil à pompe tenu par l'autre main : elle entre seule ; lâchée près de la cartouchière elle y retourne, ailleurs elle tombe et se ramasse |
| Changer le mode de tir (coup par coup / rafale / auto) | **A** |
| Dégainer une arme longue | main par-dessus l'épaule (droite : fusil, gauche : précision au départ), gâchette latérale |
| Dégainer le pistolet | main sur la cuisse droite, gâchette latérale |
| Ranger l'arme | la lâcher par-dessus une épaule libre (arme longue) ou sur la cuisse (pistolet) |
| Lâcher l'arme | la lâcher ailleurs : elle tombe au sol (avec l'élan de la main) ; la ramasser à la main, par la poignée, par le canon ou n'importe où (elle reste là où on l'attrape) |
| Prendre une arme au râtelier | un râtelier mural par poste, juste à côté de l'apparition : main sur une arme, gâchette latérale → un exemplaire neuf en main (2 armes longues + 1 pistolet portés au plus ; limite d'exemplaires par modèle dans l'onglet Objets) ; une arme grisée ne se prend pas |
| Reposer une arme au râtelier | la lâcher devant l'emplacement de son modèle (moins de 25 cm) : elle y retourne avec son viseur |
| Ramasser l'arme d'un autre | à la main, comme la sienne, ses balles comprises ; si deux joueurs l'attrapent ensemble, le premier vu par l'hôte l'a |
| Rappeler une arme (créatif) | ≡ → onglet **Armes** : vos armes au sol, avec leur distance ; « Rappel » (plus de 10 m) la remet dans un étui libre |
| Prendre un viseur au casier | un casier par poste, derrière l'apparition : main libre sur une case, gâchette latérale → ce viseur en main (autant qu'on veut) ; le lâcher devant sa case pour le ranger |
| Monter un viseur | viseur en main près du rail **libre** de l'arme tenue : un fantôme montre l'accroche, lâcher pour le monter |
| Régler / retirer le viseur | gâchette latérale de la main libre sur le viseur monté : le faire glisser sur le rail, ou l'en éloigner pour le garder en main |
| Lâcher un viseur | ailleurs que sur le rail ou sa case : il tombe ; seul vous pouvez le ramasser ; 4 au sol au plus par joueur (réglage « Viseurs détachés »), le plus ancien posé disparaît |
| Réticule et couleur du point rouge / holo | main libre au contact du bouton du viseur (côté droit du point rouge, arrière du holo) + gâchette principale : appui court = réticule suivant (point rouge : point, point + cercle, chevron ; holo : cercle + point, cercle + croix, triangle, fer à cheval), appui long = rouge ↔ vert |
| Palette des lunettes vision nocturne / thermique | même geste sur le bouton du milieu, sur le dessus à l'arrière : appui court = phosphore vert ↔ blanc (vision nocturne), blanc-chaud ↔ noir-chaud (thermique) |
| Menu ≡ (réglages) | **≡** (manette gauche) : la tablette s'ouvre devant soi ; la viser au laser (canon de l'arme tenue, sinon main forte vide) et valider à la gâchette ; le doigt n'appuie plus ; sur l'écran des scores, bouton « Menu » visé de la même façon |
| Remettre le score à zéro | appuyer avec la main sur le bouton rouge de l'établi |

L'arme tenue ne traverse pas les murs : elle est repoussée hors du décor et la manette vibre au contact. Son volume épouse sa forme (quelques pavés le long de l'arme, pas un grand pavé englobant) : rien ne bute dans le vide sous le canon ou sous la crosse, et on ne l'attrape pas dans ce vide.
Vibrations aussi pour : dégainer, ranger, ramasser, lâcher, survol et choix dans les menus.

Pour changer de main : lâcher le canon, prendre la poignée avec cette main, lâcher la poignée avec la
première main, puis reprendre le canon avec elle. Presser la gâchette latérale dans le vide n'attrape rien.
Lâcher la poignée pendant que l'autre main tient l'arme (canon ou ailleurs) : l'arme reste où elle est, dans cette main.

Œil directeur (pour le HUD du viseur) : droit par défaut. Pour le passer à gauche, mettre
`PlayerPrefs` `vrfps.dominantEye` à `left`.

## Bots

Menu ≡, page Partie, ligne « Bots » : Non, ou 1 à 4 (l'hôte choisit). Ils se promènent derrière la ligne de tir, tirent sur
le premier joueur ou bot qu'ils voient, rechargent, tombent et reviennent ailleurs 5 s plus tard.

Tant qu'il y a des bots, les joueurs peuvent être blessés, y compris entre eux : l'image rougit, la santé remonte après 6 s
sans être touché. À zéro, l'écran s'assombrit 3 s puis on revient à son poste avec ses armes. Sans bots, le stand reste sans danger.

Essai rapide sans casque : `tools\clavier.cmd -heberger -bots 3`.

Adresse des bots (réaction, précision, rafales) : `BotSkill` dans `Core/BotBrain.cs` ; santé et dégâts : `Vitality` dans
`Core/BodyHit.cs`.

## Lancer le jeu : casque ou clavier-souris

- **Dans l'éditeur** : menu *VRFPS > Play avec le casque* ou *VRFPS > Play au clavier-souris* (coché, gardé d'une fois à
  l'autre), puis Play.
- **Sans l'éditeur** : double-clic sur `tools/jouer.cmd`, qui demande casque ou clavier-souris et le nombre de bots.

En mode casque, le jeu attend que le casque soit prêt ; Entrée permet de jouer au clavier-souris à la place. Sans aucun
logiciel de casque sur le PC, il passe de lui-même au clavier.

## Clavier et souris

Le joueur clavier-souris tient le rôle du casque et des manettes : les prises, les étuis, les chargeurs et le réseau
sont ceux du jeu VR. Cliquer dans la fenêtre pour jouer.

| Touche | Action |
|---|---|
| ZQSD, souris | se déplacer, regarder |
| Maj (tenue) | courir, vers l'avant ; pas en visant ni accroupi |
| Clic gauche / droit | tirer ou cliquer un écran / viser |
| 1, 2, 3 | arme du dos à droite, à gauche, pistolet (même touche : ranger) |
| R | recharger (fusil à pompe : cartouche par cartouche, tirer pour arrêter) |
| F, B, V | armer / pomper / verrou, arrêtoir, mode de tir |
| E | prendre ou poser ce qui est sous le réticule, appuyer sur un bouton |
| T, G | retirer le viseur, lâcher |
| C, Tab | s'accroupir, menu ≡ |
| Échap, H | libérer la souris, cacher l'aide |

Pas faits au clavier (à tester en VR) : deux armes à la fois, sac, boutons des viseurs, cartouches à l'unité des
armes à chargeur.

## Tester à deux : un casque, un clavier

**Dans l'éditeur** : *Window > Multiplayer > Multiplayer Play Mode*, activer **Player 2**, puis Play. L'éditeur
principal héberge avec le casque, Player 2 rejoint au clavier dans sa fenêtre. Avec le tag **`VR`**, Player 2 reste un
joueur VR.

**Avec l'exécutable** (plus léger, peut rester ouvert d'une partie à l'autre : il se reconnecte seul) : menu
*VRFPS > Construire le jeu*, à refaire quand le jeu change, puis double-clic sur `tools/clavier.cmd`.
`clavier.cmd -rejoindre <ip>` rejoint un autre PC ; `clavier.cmd -heberger` ouvre une partie sans casque.

Chaque invité apparaît à un poste voisin de celui de l'hôte.

Le même scénario est vérifié automatiquement par `TwoPlayerTests` (hôte et client dans le même processus).

## Commandes en batch (Unity fermé)

```bash
U="/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe"

# Mise en place (une fois) : paquets, puis réglages URP/OpenXR/Input, puis ressources TextMeshPro
"$U" -batchmode -quit -projectPath . -executeMethod VRFPS.EditorTools.ProjectSetup.AddPackages
"$U" -batchmode -quit -projectPath . -executeMethod VRFPS.EditorTools.ProjectSetup.Configure
"$U" -batchmode -quit -projectPath . -importPackage "Library/PackageCache/com.unity.ugui@<version>/Package Resources/TMP Essential Resources.unitypackage"

# Régénérer prefabs (armes, viseurs, joueur) et scène du stand
"$U" -batchmode -quit -nographics -projectPath . -executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll

# Tests (résultats dans .superpowers/logs/)
tools/run-tests.sh EditMode
tools/run-tests.sh PlayMode
```

Les prefabs et la scène sont **générés par code** (`Assets/VRFPS/Editor`). Une retouche faite à la main dans
l'éditeur sera écrasée à la prochaine génération : modifier plutôt les générateurs.

## Organisation

| Dossier | Contenu |
|---|---|
| `Assets/VRFPS/Core` | règles pures, testées sans scène : catalogue d'armes, tir, munitions, prise, inventaires, rail, zone de l'œil, optique, stand |
| `Assets/VRFPS/Runtime/Net` | joueur en réseau, états synchronisés, démarrage de la session |
| `Assets/VRFPS/Runtime/Player` | entrées, déplacement, répartition des prises |
| `Assets/VRFPS/Runtime/Weapons` | arme en main, recul, tir validé par l'hôte |
| `Assets/VRFPS/Runtime/Sights` | montage des viseurs, rail, caméra de lunette |
| `Assets/VRFPS/Runtime/Range` | cibles, cibles mobiles, score, bouton reset, râteliers, casiers de viseurs |
| `Assets/VRFPS/Runtime/UI` | tablette ≡, HUD du viseur, visière, hologramme de munitions |
| `Assets/VRFPS/Shaders` | point rouge/holo collimaté, lentille de lunette, hologramme |
| `Assets/VRFPS/Editor` | mise en place du projet, générateurs de prefabs et de scène |
| `Assets/VRFPS/Tests` | tests EditMode et PlayMode (réseau avec `NetcodeIntegrationTest`) |

## À vérifier dans le casque

Ces points ne peuvent pas être testés automatiquement :

- **Prise** : une main sur la poignée ; la deuxième sur le canon seulement quand elle le touche ; ailleurs sur l'arme, prise libre
  à l'endroit attrapé (sans saut, soutien de la visée si l'autre main tient la poignée) ; changement de main complet par le geste ;
  recul plus fort quand on tient une arme longue à une main. L'orientation de l'arme dans la main se règle avec
  `PlayerAvatar.GripEuler` (90° par défaut).
- **Lunette ×8** : grossissement seulement dans la lentille ; ombre qui apparaît quand on décale l'œil ; réticule qui se décale.
- **Point rouge / holo** : le réticule reste sur la cible quand on bouge la tête.
- **Vision nocturne ×4 / thermique ×3** (casier de viseurs, heure « nuit » dans `TimeOfDay`) : la vision nocturne est lisible la nuit,
  saturée le jour, avec du grain et un halo sur les projecteurs. En thermique, les joueurs sont blancs, les cibles tièdes et le canon
  chauffe en tirant puis refroidit ; le ciel est froid. Garder au moins 72 images/s avec l'une des deux.
- **Casiers de viseurs (R3)** : derrière l'apparition, six cases nommées ; prendre la lunette ×4, retirer le point rouge du
  fusil (il reste en main), le lâcher au sol, monter la ×4 sur le rail libre puis la faire glisser ; reposer un viseur devant
  sa case (il disparaît), devant une autre case il tombe ; un cinquième viseur au sol fait disparaître le plus ancien ; un
  autre joueur ne ramasse pas vos viseurs. X et Y ne font plus rien.
- **Râtelier (R2)** : apparition à côté du râtelier du poste ; prendre la pompe (grisée une fois la limite atteinte ou la
  place d'arme longue prise), la reposer devant son emplacement ; une arme lâchée garde ses balles, un autre joueur peut la
  ramasser ; en créatif, ≡ → Armes → « Rappel » ramène une arme lâchée à plus de 10 m dans son étui.
- **Dos / cuisse** : les armes rangées se voient sur le corps (dos gauche, dos droit, cuisse droite) et suivent le buste
  quand on tourne la tête au-delà de 35° ; dégainer par-dessus l'épaule, ranger au même endroit ; lâcher ailleurs → au sol,
  ramassage à la main. Les points d'accroche se règlent dans `HolsterLayout` (portée 16 cm au dos, 14 cm à la cuisse).
- **Murs** : l'arme glisse le long du mur sans le traverser ; vibration au contact, plus forte quand on pousse.
- **HUD de visée** : en mettant en joue (à la mire comme avec une optique, sans alignement précis), arme et munitions,
  mode de tir, optique et distance apparaissent autour du centre du regard, par-dessus tout, jamais dans la lunette ;
  ils disparaissent quand on baisse l'arme. Plus de visière permanente. Gâchette de la main du canon → hologramme des balles ;
  A change le mode de tir et l'affichage suit.
- **Tablette ≡ au laser (R1)** : le laser de la main vide part bien dans l'axe de la manette (sinon régler
  `ScreenPointer.HandLaserTilt`) ; un coup de gâchette = un clic ; avec une arme, aucune balle ne part sur la tablette.
- **Fusil à pompe et cartouchière (E8)** : clic à vide après le tir tant qu'on n'a pas pompé ; la douille sort à droite au pompage ;
  la pompe ne bouge pas en visant à deux mains ; pomper une cartouche non tirée l'éjecte. Cartouchière bien placée à la hanche
  (réglages hauteur, écart, sensibilité dans l'onglet Équipement de la tablette), à droite pour un gaucher ; une cartouche
  approchée de la fenêtre de chargement entre avec un son.
- **Verrou du fusil de précision (E9)** : clic à vide après le tir tant qu'on n'a pas manœuvré ; le verrou ne recule pas si
  le levier n'est pas assez levé ; la douille sort à droite vers 6 cm ; tiré à moitié, la balle se voit dans la fenêtre ;
  gâchette sans effet levier levé ; lâché tout en avant il retombe et se ferme ; insérer un chargeur ne chambre pas ; un
  autre joueur voit le levier et le verrou bouger.
  Toute la pièce se prend : levier, boule et manchon arrière. Tenu par le manchon (près de l'axe), le verrou coulisse
  sans tourner : fermé, il ne bouge pas ; ouvert, on le tire et le repousse, et lâché en avant il retombe fermé. À vérifier :
  la main qui règle la lunette par son arrière ne doit pas attraper le verrou.
- **Levier d'armement et arrêtoir (E10)** : le levier en T se prend derrière le rail (pas sur un viseur), jamais comme prise
  de soutien ; tiré au bout, la balle sort à droite ; lâché, il revient et chambre ; au tir seule la culasse recule dans la
  fenêtre, le levier ne bouge pas ; dernière balle → culasse bloquée ouverte, levier en avant ; nouveau chargeur puis B → chambré ;
  levier ou glissière tiré + B → reste ouverte ; une main sur la glissière, le levier ou le verrou ne tient jamais l'arme à deux mains ;
  un autre joueur voit le levier et la culasse bouger.
- **Cartouches (E11)** : haut de chargeur avec deux cartouches décalées (la dernière change de côté à chaque balle, rien si
  vide), en main, en poche et au sol ; chargeur en main droite + B → une cartouche tombe (pas d'arrêtoir dans ce cas) ;
  la rattraper en l'air ou au sol ; ramassée près du chargeur, elle n'y retourne qu'après s'en être éloignée puis
  rapprochée ; chambrée à la main dans le pistolet, le fusil d'assaut, le fusil de précision (pas avec un chargeur engagé,
  pas le fusil à pompe, pas une mauvaise munition) ; cartouches réalistes partout (chambre, éjectée, cartouchière) ;
  un autre joueur voit tomber et disparaître les cartouches ; remplir les munitions efface celles au sol.
  Balle chambrée éjectée par une manœuvre (pas le fusil à pompe) : elle sort par la fenêtre, une seule (pas de doublon), ramassable.
- **Enveloppe (E12)** : approcher l'arme tenue d'un coin de table par le dessous du canon, devant le chargeur : elle ne doit buter qu'au contact réel ; idem sous la crosse. Attraper « ailleurs » à 3 cm du vide sous le canon ne doit plus prendre l'arme. Arme lâchée : elle repose sur sa forme, pas sur des coins invisibles.
- **Pompe, retouches** : tirer, pomper vite puis tirer : aucun délai (idem verrou du sniper) ; pomper une cartouche non tirée : elle tombe rouge et pleine, se ramasse, entre dans le tube ; douille vide grise, bout éclaté en pétales.
- **Performance** : au moins 72 images/s en permanence, lunette ×8 comprise (Frame Timing / OVR Metrics).
