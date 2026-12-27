# VRFPS

FPS réaliste où l'on manipule ses armes à la main : au **casque VR sur PC**, au **clavier et à la souris**, ou sur **téléphone Android**.
Tous jouent dans la même partie, jusqu'à 10 places, avec des bots si on veut. Projet en cours, Unity 6.

Version : **0.7.4**. À installer depuis les [publications](../../releases/latest) ; ensuite, le bouton « Mise à jour » du menu s'en charge.

## Le jeu

- **Sept armes** : pistolet, pistolet-mitrailleur, fusil d'assaut, carabine courte, fusil semi-automatique, fusil à pompe, fusil de précision.
  Chargeurs, culasse, pompe et verrou se manœuvrent pour de vrai.
- **À monter dessus** : point rouge, holo, lunettes ×4 et ×8, vision nocturne, thermique (cap, distance, traces de pas encore tièdes), silencieux, lampe, laser.
- **Équipement** : grenade, fumigène, molotov, aveuglante, grenade à impact (à trouver en ville), bandages, plaques, planches à clouer aux portes et aux fenêtres, sac.
- **Villes** : une nouvelle à chaque partie (clairière, hameau, bourg ou ville dense), où l'on entre dans les bâtiments. Portes et fenêtres s'ouvrent
  et se cassent, les meubles se poussent et se renversent, le feu brûle, les lampadaires s'allument la nuit, et une armoire électrique détruite éteint le quartier. Les balles traversent le bois et la tôle. Des haut-parleurs
  parlent, des oiseaux s'envolent sur votre passage, des cassettes sont cachées. Beau temps, pluie, brouillard ou orage.
- **Magasin** : les points gagnés en jouant paient des peintures ; formes de poignée au choix ; une arme neuve se marque un peu au fil des manches, sans effet sur le tir ; armes et équipements de départ sont gratuits pour tous.
- **Penderie motorisée** au magasin : casque, veste et pantalon se mélangent dans les couleurs de son camp.
- **Stand de tir** : cinq lignes, chacune avec sa tablette, et un défi de 60 secondes à trois niveaux.
- **Voix de proximité**, micro éteint au départ.
- **À l'écran** (clavier, téléphone) : l'image d'une caméra. Tant qu'on est en vie, seulement une règle de boussole, l'heure, le numéro de la caméra
  et son rythme cardiaque, qui dit l'état de santé. Les balles se comptent à l'œil, par la bande transparente du chargeur ; le bilan s'affiche une fois à terre.

| Mode | But |
|---|---|
| Combat libre | se battre sans fin, sans gagnant ; aussi au stand de tir |
| Mêlée générale | tous contre tous, bots compris |
| Équipe contre équipe | mettre toute l'équipe adverse à terre en même temps |
| Capture du drapeau | tous contre tous : rapporter 3 fois le drapeau du centre à son abri |
| Capture du drapeau par équipes | voler le drapeau adverse et le rapporter 3 fois |
| Zone à tenir | rester seul dans la zone ; 100 points gagnent |
| Survie | tenir 10 vagues de bots, ensemble |
| Battle royale | deux équipes, une seule vie, un cercle qui se referme |

## Installer et jouer

- **PC** (Windows 64 bits) : décompresser le fichier `-Windows.zip` (pas `-passage-PC.zip`, réservé au bouton des anciennes versions), lancer `VRFPS.exe`. Casque ou clavier se choisit dans le jeu.
  Casque par OpenXR : essayé avec un Quest et Meta Horizon Link.
- **Android** : ouvrir le fichier `.apk` et accepter l'installation depuis cette source.
- **Jouer à plusieurs** : l'hôte crée la partie, les autres entrent son code à 6 caractères, sur le réseau local ou par Internet.
  Un téléphone rejoint une partie par Internet mais ne peut pas en ouvrir une. Tout le monde doit avoir la même version.

**Première fois ?** « Entraînement », à l'accueil, montre les gestes un par un au stand (clavier et téléphone ; chaque étape se passe).

**Mises à jour** : dans le jeu, bouton « Mise à jour » ; il ne télécharge que ce qui a changé. Sur Android, il faut autoriser une fois le jeu à
s'installer lui-même.

La partie commence dans une salle de préparation : on y prend ses armes, on choisit son équipe, puis l'hôte lance.

## Au casque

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
| Lancer une grenade ou un fumigène | le prendre en haut du plastron ; gâchette principale de cette main, ou l'autre main refermée sur l'anneau : la goupille part ; ouvrir la main en lançant. Goupille en place, il retourne au plastron |
| Lancer un molotov | pareil, au milieu du plastron ; l'autre main tient un briquet : l'approcher du chiffon et serrer l'allume |
| Se soigner | bandage ou plaque à la hanche : tenir le bandage contre l'autre avant-bras, la plaque contre la poitrine, jusqu'au bout |
| Barricader | planches à la ceinture, derrière ; marteau devant : approcher la planche d'une porte ou d'une fenêtre, puis la clouer d'un vrai coup |
| Lampe ou laser monté sur l'arme | gâchette principale de la main de soutien : allumer, éteindre |
| Parler | joystick droit enfoncé, micro réglé sur « En appuyant » (menu ≡) ; il est éteint au départ |
| Dégainer une arme longue | main par-dessus l'épaule (droite : fusil, gauche : précision au départ), gâchette latérale |
| Dégainer le pistolet | main sur la cuisse droite, gâchette latérale |
| Ranger l'arme | la lâcher par-dessus une épaule libre (arme longue) ou sur la cuisse (pistolet) |
| Lâcher l'arme | la lâcher ailleurs : elle tombe au sol (avec l'élan de la main) ; la ramasser à la main, par la poignée, par le canon ou n'importe où (elle reste là où on l'attrape) |
| Prendre une arme au râtelier | au râtelier, armes debout : main sur une arme, gâchette latérale → un exemplaire neuf en main (2 armes longues + 1 pistolet portés au plus ; limite d'exemplaires par modèle dans l'onglet Objets) ; une arme grisée ne se prend pas |
| Reposer une arme au râtelier | la lâcher devant l'emplacement de son modèle (moins de 25 cm) : elle y retourne avec son viseur |
| Ramasser l'arme d'un autre | à la main, comme la sienne, ses balles comprises ; si deux joueurs l'attrapent ensemble, le premier vu par l'hôte l'a |
| Rappeler une arme (créatif) | ≡ → onglet **Armes** : vos armes au sol, avec leur distance ; « Rappel » (plus de 10 m) la remet dans un étui libre |
| Prendre un chargeur plein | un râtelier par sorte de chargeur : main dessus, gâchette latérale ; le glisser dans une poche ou dans l'arme |
| Prendre un viseur au casier | deux casiers, viseurs d'un côté, silencieux, lampe et laser de l'autre : main libre sur une case, gâchette latérale → ce viseur en main (autant qu'on veut) ; le lâcher devant sa case pour le ranger |
| Monter un viseur | viseur en main près du rail **libre** de l'arme tenue : un fantôme montre l'accroche, lâcher pour le monter |
| Régler / retirer le viseur | gâchette latérale de la main libre sur le viseur monté : le faire glisser sur le rail, ou l'en éloigner pour le garder en main |
| Lâcher un viseur | ailleurs que sur le rail ou sa case : il tombe ; seul vous pouvez le ramasser ; 4 au sol au plus par joueur (réglage « Viseurs détachés »), le plus ancien posé disparaît |
| Réticule et couleur du point rouge / holo | main libre au contact du bouton du viseur (côté droit du point rouge, arrière du holo) + gâchette principale : appui court = réticule suivant (point rouge : point, point + cercle, chevron ; holo : cercle + point, cercle + croix, triangle, fer à cheval), appui long = rouge ↔ vert |
| Palette des lunettes vision nocturne / thermique | même geste sur le bouton du milieu, sur le dessus à l'arrière : appui court = phosphore vert ↔ blanc (vision nocturne), blanc-chaud ↔ noir-chaud (thermique) |
| Menu ≡ (réglages) | **≡** (manette gauche) : la tablette s'ouvre devant soi ; la viser au laser (canon de l'arme tenue, sinon main forte vide) et valider à la gâchette ; le doigt n'appuie plus ; sur l'écran des scores, bouton « Menu » visé de la même façon |
| Remettre le score à zéro | appuyer avec la main sur le bouton rouge de l'établi |

L'arme tenue ne traverse pas les murs : elle est repoussée et la manette vibre.

Pour changer de main : lâcher le canon, prendre la poignée avec cette main, lâcher la poignée avec la
première main, puis reprendre le canon avec elle. Presser la gâchette latérale dans le vide n'attrape rien.
Lâcher la poignée pendant que l'autre main tient l'arme (canon ou ailleurs) : l'arme reste où elle est, dans cette main.

## Clavier et souris

Toutes les touches se changent dans Réglages, page « Touches ». Celles d'origine, sur un clavier français :

| Touche | Action |
|---|---|
| Z Q S D, souris | se déplacer, regarder |
| Maj (tenue) | courir |
| C | s'accroupir, se relever ; tenue : s'allonger |
| Ctrl gauche / Espace (tenues) | se pencher à gauche / à droite |
| W | coup de crosse (ou de poing) |
| Tab | signaler un lieu à son équipe |
| Clic gauche / droit | tirer / viser (une arme dans chaque main : le clic droit tire la seconde) |
| 1, 2, 3 | arme du dos à droite, à gauche, pistolet |
| R / F / B | recharger / actionner la culasse / arrêtoir de culasse |
| V | mode de tir |
| E / X | prendre avec la main droite / avec la main gauche |
| G | lâcher |
| A | inventaire |
| I ou molette enfoncée | voir l'arme de près |
| T | ôter le viseur |
| 4 / 5 / 6 | sortir une grenade / un fumigène / un molotov ; un appui de plus passe à l'autre sorte, puis range ; ensuite clic droit : ôter la goupille ou allumer, clic gauche : lancer |
| H / J (tenues) | bandage / plaque |
| L | lampe ou laser |
| N | parler |
| Échap / F11 | menu, ou retour à la page d'avant / plein écran ou fenêtre |

## Téléphone

Pouce gauche pour marcher, pouce droit pour regarder, un bouton par action. Les boutons se déplacent et changent de taille dans Réglages, page « Boutons ».

## Développer

Unity **6000.4.10f1** (URP, OpenXR, Netcode for GameObjects). Scènes : `Assets/VRFPS/Scenes/Menu.unity` (accueil) et `Range.unity` (stand ; la ville s'y construit).

- **Dans l'éditeur** : menu *VRFPS > Play avec le casque* ou *VRFPS > Play au clavier-souris*, puis Play.
- **Construire** : *VRFPS > Construire le jeu*, puis `tools/jouer.cmd` ; *VRFPS > Construire l'appli Android*.
- **Essai rapide au clavier** : `tools\clavier.cmd -heberger -bots 3`. En ville, avec un mode : ajouter `-ville 1234 -mode zone`
  (`melee`, `equipes`, `drapeau`, `drapeaux`, `zone`, `survie`, `royale`).
- **À deux sur un PC** : `tools/clavier.cmd` rejoint la partie déjà ouverte sur ce PC.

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

Les modèles 3D viennent de Blender : programmes dans `tools/blender`, résultats dans `tools/blender/modeles`.

## Organisation

| Dossier | Contenu |
|---|---|
| `Assets/VRFPS/Core` | règles pures, testées sans scène : armes, munitions, modes, bots, météo, plan des villes |
| `Assets/VRFPS/Runtime/City` | villes : bâtiments, meubles, portes, barricades, objets à ramasser, météo |
| `Assets/VRFPS/Runtime/Combat` | santé, bots, manches, grenades, corps qui tombent |
| `Assets/VRFPS/Runtime/Desktop` | joueur au clavier-souris et au doigt |
| `Assets/VRFPS/Runtime/Net` | joueur en réseau, connexion, corps vu par les autres |
| `Assets/VRFPS/Runtime/Player` | mains, déplacement, étuis, sac |
| `Assets/VRFPS/Runtime/Weapons`, `Sights` | armes en main, chargeurs, viseurs et lunettes |
| `Assets/VRFPS/Runtime/Range`, `Shop`, `UI`, `Audio`, `Voice`, `Fx` | stand, magasin, menus, sons, voix, effets |
| `Assets/VRFPS/Editor` | générateurs de prefabs, de scènes et de textures |
| `Assets/VRFPS/Tests` | tests EditMode et PlayMode |
| `annuaire` | petit service qui relie un code de partie à son hôte |
| `docs` | [où en est le projet](docs/suite.md), [essais au casque à faire](docs/essais-casque.md), [bugs mineurs connus](docs/bugs-mineurs.md), [origine des images](docs/da/sources.md) |
