# Suite du projet : à lire en premier

Ce fichier remplace la mémoire de la conversation. **Une conversation = une étape.** À la fin d'une étape, mets-le à jour.

**Suite demandée le 2026-12-25 : `docs/superpowers/plans/2026-12-25-grande-suite.md`** (0.3.7 détails, puis meubles à déplacer, grenades, relever, barricades, météo, magasin, voix).

**À faire ensuite (2026-12-26) : `docs/a-faire.md`** (haut de l'écran avec boussole : lui proposer des versions d'abord ; trois corrections acceptées).

## Reprendre ici (2026-12-27, après-midi)
**0.7.4a à n faites en local le 2026-12-27 au soir** : tous les visuels validés sont codés (dernier : menu du casque, `Runtime/UI/OperatorDesk`, `tools/blender/regie.py`, `Editor/RegieBuilder`). Restent : versions PC et Android, son accord pour publier. Prêts mais pas mis en jeu, attendre sa réponse : `docs/preparation/unity/thermique` et `docs/preparation/unity/defi`.
**0.7.3 EN LIGNE depuis le 2026-12-27 au soir (PC et Android, sa demande), code compris.** Sous-versions suivantes : 0.7.4a… en local ; chaque publication redemande son accord. Téléphone bloqué en 0.7.0 : petite appli `tools/depannage` (envoyée, son retour attendu). Avant de publier : `fouille-apk.py` (une passe de rendu sans nom de fichier écrit met le chemin du PC dans l'appli). À essayer par lui : `docs/essais-0.7.2.md`. PowerPoint tenu à jour : `.superpowers/diapo` (`bash faire.sh --bureau`).
**Attendent sa réponse** (`docs/a-faire.md`, « Questions de la session qui code ») : trois voix russes, mise en ligne des cassettes (`.superpowers/cassettes`, 32 fois deux fichiers, publication `cassettes-1`), balancement au casque, glace et penderie, 33 visuels.
- **Allures** : `Core/FootPlanter` (pieds, sol réel, en l'air), `Core/GaitPose` (buste, bassin), appliqués par `BodySolver.SolveTrunk` ; film avant/après : `bash .superpowers/allures.sh <dossier>`.
- **Voix** : `tools/voix` (jamais publié) ; `russe.py`, `cassettes.py`, `marechal.py`.
- **Essais complets** : `python .superpowers/moities.py`, mettre les deux moitiés dans `moitie1.txt`, `python .superpowers/morceaux.py 10`, puis `bash .superpowers/morceau.sh 0 1…`.

### Avant (2026-12-27, 1 h 15)
**0.7.0 EN LIGNE** (v0.7.0, cinq fichiers, code sur `main`), son accord direct. Essais complets réussis : 1589 EditMode, 573 PlayMode. À essayer par lui : `docs/essais-0.7.0.md` (la session « El manitou » lui donne la liste et note ses réponses dans `docs/a-faire.md`).
**En cours : 0.7.1a, 0.7.1b…** dans l'ordre de `docs/a-faire.md`, seul la nuit du 26 au 27, sans questions. GitHub : seulement avec son accord pour chaque nouvelle version.
- **Essais complets sans saturer la mémoire** : un seul Unity, `python .superpowers/morceaux.py 6` puis `bash .superpowers/morceau.sh 0 1…` (moitié 1) ; `MatchDirectorTests` à part.
- Mise à jour réelle d'une ancienne version : voir le petit serveur décrit dans `tools/essai-maj.sh`.
- `docs/preparation` ne part pas sur GitHub (l'histoire y est écrite) : `tools/publier-github.sh` le retire.

### Avant (2026-12-26, 17 h)
**0.6.4 à 0.6.9 faites, commitées en local et installées sur son PC (`Builds/Diagnostic`), 0.6.9 EN LIGNE depuis le 2026-12-26 (son accord), dépôt public.** Chaque nouvelle publication redemande son accord. Mécaniques, départs égaux, mise à jour légère et entraînement : voir `docs/a-faire.md`, qui range aussi toutes ses nouvelles demandes (« Pris en compte »). Plusieurs y attendent sa réponse : ne pas les coder avant.
**Publier** : les cinq fichiers listés dans `docs/a-faire.md`, « Mise à jour légère », par `gh release`, après `tools/publier-github.sh`. Ordre : APK (`.superpowers/android.sh`) copié en `Builds/VRFPS-<version>.apk`, puis `tools/paquet-maj.sh` et `tools/passage.sh`.

### Avant (2026-12-26, 10 h 15)
0.5.0 à 0.6.1 commitées et installées sur son PC ; code et page d'accueil (README) envoyés sur GitHub (privé) le 2026-12-26 avec son accord, puis publication d'essai `essai-0.6.1` (PC et Android), qu'il essaie sur son téléphone. Chaque envoi redemande son accord ; tenir le README à jour avec. Fichiers prêts, fouillés (rien de privé ; appli : `python .superpowers/fouille-apk.py`) : `Builds/VRFPS-0.6.1-PC.zip` (par `tools/paquet-maj.sh`, qui efface le nom du compte) et `Builds/VRFPS-0.6.1.apk`. Reste : ses essais (`docs/essais-casque.md`), puis publier et fusionner seulement quand il le dit.
**État au 2026-12-26 12:30 : 0.6.2 commitée (local) et installée dans Builds/Diagnostic ; APK et archive PC prêts dans Builds/. PAS en ligne : attendre son accord.** Essais : EditMode 1493, PlayMode 551, tous réussis.

**0.6.3 (2026-12-26, après-midi), installée, pas en ligne, sans APK** : boussole en haut de l'écran et ses autres retours du test au clavier, commités en local, pas en ligne : `docs/a-faire.md`. Au départ d'une manche, l'arme vient seule en main : un essai qui se sert des mains directement commence par `HandsEmpty()`.

**0.6.2 : ses retours de l'essai au téléphone (Poco F8 Pro, 2026-12-26).** Chaleur et façades : bien. Faits :
- **Menus à plat** au clavier et au téléphone (`Desktop/FlatMenu` : seconde caméra par-dessus la vue, tout est posé à y = −300) : tablette, salle de préparation, magasin (`ShopRoom.Flat` : ÉQUIPEMENT, PEINTURE, TENUE). `PointerScreen.Flat` : ce qu'ouvre un écran du décor (PRENDRE devient OUVRIR, ou un doigt dessus). Au casque, on vise toujours.
- **Sélecteur de tir** : pièce à part (`<Arme>_Selector`, `FireSelector`, `SelectorRules`), tournée par le pouce chez tous les joueurs ; pouce calé par `GripFit.FitThumbToSelector`, la main glisse de 2 cm au plus. Sûreté du pompe derrière la détente.
- **Peinture** : `WeaponPaint.shader` lit la matière cuite de l'arme ; le bleu du masque dit ce qui se peint (`atelier.PAINTED`).
- **Boutons** : DOS G à gauche, DOS D à droite, arme rangée écrite dessous (places déjà choisies gardées) ; MICRO toujours là, l'allume puis devient PARLER.
- **Carabine et semi-auto** : vrais modèles à eux (polymère vert à cale-main ; noyer à long canon). **Pas de pay to win (sa règle)** : armes et équipements de départ gratuits pour tous, points rendus (`ShopRules.Refunded`) ; le magasin ne vend que de l'apparence.

**Contrôle complet (0.6.1).** Les sept modes joués à quatre avec 6 robots, 60 s chacun : aucune erreur, aucun message perdu. Stand et ville trois fois de suite (`bash .superpowers/endurance.sh nom 3 -mode survie -ville 4222 -bots 6`, option `-endurance <tours>` avec `-prepa`) : la mémoire revient au même point à chaque retour. Corrigés : bots qui restaient plantés, formes simples des portes jamais rendues en quittant une ville, recherche du joueur clavier à chaque image au casque, barre des boutons sur tablette, façades détaillées dessinées trop loin sur téléphone. Mesurer seul : des essais lancés en même temps font croire à des à-coups. Les corps tombés gardent bien leurs versions simplifiées (`BakeMesh` les copie), le compte de `-bilan-familles` montre toujours la version complète. Suites : EditMode 1492, PlayMode 548, aucun échec. Des centaines d'échecs « script missing » dans la copie seulement : cache de la copie périmé (`miroir.sh` le refait maintenant).
**0.6.0, tous les modèles refaits dans Blender.** Atelier : `tools/blender/` (`bash .superpowers/bl.sh <script>.py [noms]`, `essai` = sans cuisson) ; un fichier `modeles/<chemin>.vm` remplace le maillage du même chemin (`BlenderModels`). Images cuites dans `Textures/Cuites` (couleur, relief, masque : métal R, ombre G, brillance A), réglées par `TextureImportRules` et nulle part ailleurs. Ville : `facade.py` fait les pièces du kit, `CityKitBuilder` les range dans `Resources/VRFPS/CityKit`, `CityMesher` les étire ; `CityMesher.Stand` remplace les boîtes d'après matière et forme, `Simple` donne la forme de loin et d'ombre.
**Pièges trouvés** : un maillage articulé sans `BlenderModels.Lighter` coûte autant à 100 m qu'à 1 m ; la transparence d'une image est ignorée si l'import ne la demande pas (tout brille) ; le jeu PC se construit sans compression, sinon la recherche de données privées ne voit rien. Mesure : `-bilan-familles` (sans chaque famille d'objets), `-bilan-detail`, et les pires images avec leur place. 0.6.0 contre 0.5.3, 8 robots en ville : 5,1 ms contre 5,2 (pire 1 % : 8,7 contre 7,9) ; stand 3,2 contre 3,0.
**Ce que coûte une image (0.5.3)** : `bash .superpowers/bilan.sh nom 3 -ville 1561293967 -bots 8` (option `-bilan <s>` du jeu : un tour sur soi complet, puis sans les ombres, sans l'ombre de contact… ; `-bilan-scripts` : sans chaque script ; `-image-telephone` : réglages du téléphone). Le processeur du jeu prend moins de 1,5 ms ; les ombres sont le premier coût (1,3 à 2,7 ms), puis l'ombre de contact (1,1 ms). Corrigé : battants de porte dessinés dans toute la ville et pour chaque zone d'ombre (ombre à moins de 25 m, rien derrière l'œil), trois zones d'ombre au lieu de quatre. Seul en ville avec 8 bots : 5,8 → 5,3 ms, 3,15 → 2,36 millions de triangles ; stand 3,1 → 3,0 ms, 1,01 → 0,90 million. À deux sur le même PC : stand 6,5 → 5,5 ms ; ville 7,7 et 8,1 ms, pas mieux (deux jeux se partagent la carte). Reste à gagner : caisses de munitions (9 000 triangles chacune), arbres du stand.
Essais rapides : `bash .superpowers/miroir.sh <dossier>` (copie jetable, Unity fermé) puis `bash .superpowers/complet.sh <dossier>` : les deux suites entières en 16 min, moitié dans la copie. Un échec se rejoue seul avant de conclure.

GitHub (dépôt privé, sa demande du 2026-12-26) : tout l'historique, commit par commit, par `BRANCHE=feat/ratelier bash tools/publier-github.sh --envoyer` (copie nettoyée, jamais de `git push` direct) ; une étiquette `code-<version>` par version ; jeux à installer dans les publications.

## En cours (2026-12-23, soir)
Consigne de l'utilisateur : **enchaîner les étapes 4, 5 et 6 seul**, sans attendre ses essais, puis lui donner **une seule liste de tout ce qu'il y a à tester**.
Tout reste sur `feat/ratelier` : rien de fusionné ni publié avant son essai. `master` = `feat/proto-vr` = 93a89d7 (étape 2).
- Étape 3 et suites (course, carte au menu, taches, mort animée) : faites, installées dans « VRFPS à tester » (339c11d).
- Étape 4 (modes) : faite, plan et règles dans `docs/superpowers/plans/2026-12-23-modes.md`. Essai court au clavier : `-mode melee|equipes|drapeau|drapeaux|zone|survie|royale` avec `-ville`. Mesuré avec 1 invité et 8 bots en équipes, sur ce PC : aucune erreur, aucun message perdu, 16 ms de médiane. Jamais vu au casque.
- Étape 5 (objets) : faite, plan `docs/superpowers/plans/2026-12-23-objets.md`. `LootRules` (quantités), `LootDirector` (places tirées par l'hôte, prise, caisses). Ville 1561293967 : 110 objets dont 40 armes ; 109 pris au clavier sur 110 en un passage, le dernier mal abordé par le test (joueur derrière un mur).
- Étape 6 (décor) : faite. `CityDetail` (habillage tiré de la position de chaque bâtiment, sans effet sur les places ni les tirages), `CityGrass` (touffes), textures calculées, rien de téléchargé. Détails dessinés à moins de 60 m environ, intérieurs à moins de 120 m. Images : `CityAssets.Capture`.
- Vérifié le 2026-12-24 après la refonte : EditMode 1184/1184, PlayMode 460/460 ; 1 invité et des bots en ville, 0 erreur, image hôte 3 à 4 ms de médiane en 1080p (2,3 avant). Avant la refonte : essai à deux (1 invité, 8 bots, battle royale) sans erreur, image hôte 2,9 ms de médiane en 1080p.
- Bots (sa demande, 2026-12-23) : ils commencent au pistolet et vont à pied chercher une arme dans sa caisse, qui se vide (`Bot.SeekArm`, `LootDirector.ServerWeaponFor`). Plus d'arme qui apparaît seule. Survie : à partir de la vague 3, détour de 60 m au plus.
- Étape 7 (téléphone, sa demande) : le vrai jeu au doigt, mêmes parties que le casque et le PC. Fait : `TouchPad`, `TouchControls` (sur PC : `-tactile`), `PhoneQuality`, `PhoneBuild` (APK). Module Android installé avec son accord, appli construite (`Builds/Telephone/VRFPS.apk`), outils pris dans `%USERPROFILE%/UnityAndroid/pret/SDK`. Limite connue : un téléphone rejoint par code ou joue seul contre des bots, il n'ouvre pas de partie sur Internet (cloudflared est un programme Windows). Jamais essayé sur un téléphone.
- Étape 8 (refonte visuelle, sa demande du 2026-12-24 : « une vraie direction artistique », logo, « 0 question ») : règles dans `docs/da/direction-artistique.md`, sources CC0 dans `docs/da/sources.md`. Matières et ciels photographiés (`tools/matieres.py`, `tools/ciels.py`), combattants refaits, façades salies et chaînes d'angle, armes éclaircies, menu dans une ruine au crépuscule, logo et icône.
- Menu dans la planque, casque démarré par le jeu, chargements filmés, vrais soldats (sa demande du 2026-12-24) : faits, `docs/superpowers/plans/2026-12-24-menu-planque.md`. Jamais vus au casque.
- Retours du 2026-12-24 : `docs/retours-2026-12-24.md`, points 1 à 65 faits, 25 à 65 à essayer. Marche : `FootPlanter` ; tenue : `HandPoseSnap.Clamp` ; arme inclinée : `DesktopPlayer.Inspect` ; inventaire à la souris : `DesktopPlayer.Bag` ; rechargement à la main : `DesktopPlayer.Reload` ; gestes et dispersion : `DesktopPlayer.Carry`.
- Salle de préparation : c'est le stand. `City.IsLobby` (graine 0), `City.ServerLaunch` / `ServerBack`, liste et équipes dans `MatchDirector` (`LobbyNet`, `Launch`), écrans `UI/LobbyBoard`, passages `LoadingScreen.Pass`. Un joueur n'entre dans la manche que quand sa ville est debout (`City.StandsFor`). Ligne de commande : `-prepa` (attend), `-prepa 15` (se lance seule après 15 s).
- Armes (points 33 à 37, 2026-12-24 au soir) : un `AmmoType` est une sorte de chargeur ; `WeaponCatalog.MagazinesFor / Accepts / RoundOf` disent ce qui va où et quelle cartouche. Chargeur montré : `WeaponView.ShowMagazine`. Silencieux : `Optic.Suppressor`, `WeaponState.Suppressed`, `WeaponView.Screw`. Mitraillette : `WeaponId.Smg`, modèle dans `WeaponPrefabBuilder.Smg.cs`. Recul : `RecoilSway`. Une arme de plus : l'ajouter à la fin de `WeaponId`, puis suivre `Smg` partout. Calage des mains gardé dans `Library/VRFPS` tant que rien ne change (`GripFit.SolveOnce`).
- Style moderne, façon Bodycam (points 39 à 42, « Je veux du moderne ») : cotes et recherche dans `docs/da/recherche-realisme.md`. Fusil : `WeaponPrefabBuilder.Rifle.cs` (`Stock` et `SlottedGuard` servent aussi au pompe et au précision). Budget d'une arme : 15 000 triangles, chargeurs éteints compris. Usure des métaux : `handled` dans `tools/matieres.py`. Rendu caméra : `FilmLook`, posé seulement avec `DesktopPlayer`, éteint par `DesktopPlayer.Pointing`.
- Ville vivante (points 54 à 59, 0.3.5). Ouvertures : `CityPassages` (la liste, la même partout, sans tirage dans `CityPlan`), `CityOpenings` (seuls les changements passent sur le réseau ; vitres sur la couche 2 « Ignore Raycast » : elles arrêtent un corps, pas un regard ; battants dessinés par `RenderMeshInstanced`), `VaultRules` (franchir = courir dedans). Ciel : `SkyPlan` (trajets purs), `CitySky` (hôte : `Launch`), modèles `SkyMeshes`, essai `-ciel patrouille|transport|artillerie|combat`. Voitures : `CarMeshes`, choisies par `CityDetail.CarLook`. Ambiance : `SfxPlayer.Ambience`. Films : `CinemaStudio.Films` puis `tools/cinema.sh` ; `VRFPS_BROUILLON=1` ne tourne que quatre images par film. Un son de plus : `tools/sons/ajout.py`, plus une recette dans `SoundCatalog` (exigée par les essais).
- Détails (0.3.7) : `Furniture` (modèle, taille et boîtes de chaque meuble), `CityFurniture` (places, tirage à part de `CityPlan` ; une pièce meublée se traverse toujours), `CityFurnishing` (dessin par lots des seuls intérieurs, collisions de tout). Le mobilier de dehors est fondu dans la ville (`Furniture.Outdoors`) : dessiné à part, il coûtait 1,7 ms par image. Façades : `CityDetail.Extras`. Voir un intérieur dans le jeu construit : `-heberger -ville 1561293967 -chez 7` (seul dans la partie). Mesuré à deux avec 8 bots : 6,3 à 7,4 ms selon le départ (0.3.6 : 6,6 à 6,9). Photos : `CityAssets.CaptureFurniture`. Un meuble de plus : à la fin de `FurnitureKind`, puis `Size`, `Solids`, `Model`.
- Deux bras, munitions, meubles à déplacer (0.3.8). Bras : `DesktopPlayer.Arms` (`MainItem` = arme de la main de tir ; ne plus lire `SoleItem` au clavier, il est nul à deux armes), `TouchPad.Hide` (boutons inutiles cachés). Boîtes de cartouches : `LootKind.Rounds`, `LootNet.Left` (ce qui reste), `DesktopPlayer.Filling` (cliquer-déposer), `ChestRig.Filling` (près d'une boîte, les poches donnent le chargeur à garnir). Chargeurs entamés : `Furniture.Top` (place libre sur un meuble), `LootDirector.OnFurniture`. Meubles : `FurnitureMoves` (poids, bascule, ce qui est posé dessus, traversée des balles), `FurnitureMover` (sur l'objet « City » de la scène ; une main le tient, au casque comme à l'écran ; seuls les meubles déplacés passent sur le réseau).
- Grenades, fumée, souffle (0.3.9). `GrenadeRules` (règles et vol à pas fixes), `PlayerGrenades` (stock tenu par l'hôte, mains par le joueur), `ThrownGrenade` (chaque machine calcule son vol, l'hôte seul blesse), `Blast` (dégâts, traces gardées sur le décor, 16 au plus, 7 au téléphone), `SmokeCloud` (cache des bots ; la lunette thermique ne dessine pas la fumée). Souffle : `Breath`, `BodyNoise`. Ouïe des bots : `Bot.Noise(auteur, lieu, portée)`, à appeler pour tout nouveau bruit.
- Relever, soins, plaques (0.4.0). `CareRules`, `RescueRules` (règles), `PlayerCare` (stock tenu par l'hôte, mains par le joueur ; mêmes places et mêmes durées au casque et à l'écran), `Rescuer` (anneau et repère), `MatchGame.Help` (l'hôte compte), `WristGauge` (santé au poignet, casque), `DesktopOverlay.ShowHealth` (barre, PC et téléphone), `DesktopPlayer.Care`. La santé ne remonte seule que jusqu'à 60. Essais en ville : hériter de `CityPlay`. Jamais de `WaitForEndOfFrame` dans un essai : sans fenêtre, il n'arrive jamais. `tools/run-tests.sh` arrête Unity au bout de `VRFPS_LIMITE` secondes (3600).
- Barricades et sortes de bots (0.4.1). `BoardRules` (règles), `Barricades` (sur l'objet « City » ; seules les ouvertures clouées passent sur le réseau), `PlayerBoards` (planches comptées par l'hôte, marteau toujours là), `DesktopPlayer.Boards` (E tenu : clouer ; appui court : ouvrir). Un corps bute dans les planches, un regard passe entre, une balle traverse et abîme. `BotKinds` (vagues, santé, arme, tenue), `BotNeeds` (se soigner, secourir, bruits), `Bot.BreakThrough` (coups de pied). Le code des portes traversées dans `Ballistics.s_doors` : ≥ 0 porte, −1 meuble, ≤ −2 planche.
- Météo et caméra au casque (0.4.2). `WeatherRules` (tirée avec la ville : clair une fois sur deux ; vue et ouïe des bots, éclairs sans message réseau), `CityWeather` (carte des toits, pluie, orage), `LensDrops` + `LensRain` (gouttes sur l'objectif, écran et casque), `HeadsetLook` (rendu caméra au casque : réglage personnel `SettingId.Immersion`, Net au départ ; ni courbure ni balancement, exprès). Options de lancement : `-temps clair|pluie|brouillard|orage`.
- Magasin et progression (0.5.0). `Progress` (points, achats, choix ; texte avec somme de contrôle), `ProgressFile` (hors du jeu installé, copie de secours ; dans l'éditeur, un dossier à part : jamais la vraie), `ShopRules` (articles, prix, gains ; ne jamais renommer un article), `MatchEarnings` (points de la manche), `PlayerStyle` (équipement de départ et peintures vus par tous), `PaintCoat`, `ShopRoom` et `ShopMirror` (pièce derrière le pas de tir, construite par `ShopBuilder`). Armes : `WeaponId.Dmr`, `WeaponId.Carbine` ; `WeaponCatalog.Family` : tout ce qui marche comme le fusil. Gratuites depuis la 0.6.2 (pas de pay to win).
- Voix de proximité (0.5.1). `VoiceRules` (portée 32 m, seuils), `VoiceCodec` (8 ko/s, chaque paquet se lit seul), `VoiceBuffer`, `PlayerVoice` (réglage personnel `SettingId.Voice` : micro éteint au départ ; l'hôte ne donne la voix qu'aux joueurs proches ; rien n'est gardé), `VoiceMouth` (son placé sur la tête, étouffé par un mur). Les bots entendent la voix par `Bot.Noise`. Essais : `PlayerVoice.Fake`, jamais le vrai micro.
- Coin équipement (0.5.2). Accessoires : `Optic.Flashlight` et `Laser`, `MountPlace` (rail, bouche, côté), `OpticRules.PlaceOf / On / TakeOff / Switch`, `WeaponState.Side` et `Lit`, `WeaponView.SidePoint` et `MountPose` (où tout accessoire se fixe), `SideBeam` (lumière sans ombres, donc portée coupée au premier mur ; `Seen` pour les bots). Meubles : `WeaponRack` (debout), `OpticLocker.Holds` (deux casiers), `MagazineRack` (l'hôte compte, `RackRules.MagLimit`) ; places communes au stand et à la ville dans `CityShelter`. Un accessoire de plus : à la fin de `Optic`, puis `PlaceOf`, `OpticLocker.Accessories`, `OpticPrefabBuilder`. Matière lumineuse : `Materials.Get(emissive)` (Unity l'éteignait au réimport). Photos : `VisualPreview.CaptureRack / CaptureSides / CaptureBeams`, dans la copie par `.superpowers/photos.sh`.
- Bords et voitures (points 60 à 65, 0.3.6) : `CityEdge` (contour), `CityBarrier`, `CityBeyond` (décor au-delà), `CarShape` (ce qui arrête une balle, vitres, banquette ; à accorder avec `CarMeshes`), `CarPane`. Survie : `MatchGame.ArmsOut`, `LootDirector.Armory`. Sac : `MagazineLedger.GiveMag(type, bagRoom)`, `PlayerBag.StoreHeldMag`. Boutons du téléphone : `TouchLayout`, `TouchEditor`. Photos : `CityAssets.CaptureEdges`.
- Relief : `CityMountain`, `CityRise` ; `CityTerrain.Follow` fait suivre au sol les plats que `Relax` a déplacés.
- **Reste : ses essais** (`docs/essais-casque.md`, parties étapes 4, 5, 6), puis son accord pour fusionner. Aucun des trois n'a été vu au casque.
- Choix faits sans lui, à confirmer : râtelier, casier et bac absents dans les modes ; objets repris reviennent après 75 s sauf en battle royale ; combat libre en ville : râtelier gardé ; l'habillage n'arrête pas les balles.

### Fait le 2026-12-23 (sa demande ci-dessous)
- Cause du n° 1 trouvée dans ses journaux : le casque dit souvent « manette non suivie » ; après 0,5 s l'arme était rangée d'office, et étuis pleins elle restait « en main » dans l'inventaire avec une main déclarée libre → plus aucune prise de cette main. Ce n'était pas le retour au râtelier d'une arme lâchée tôt (3c50a4b), qui n'est pas dans la version d'avant l'avatar, pourtant bloquée aussi. Rangement d'office retiré dans les deux versions : `feat/ratelier` fbdcfa5, `essai/avant-avatar` d09a225.
- Les deux jeux du bureau reconstruits avec la correction : « VRFPS à tester » (`Builds/Diagnostic`, avec l'avatar et tout) et « VRFPS avant avatar » (dossier principal `Builds/Avant-avatar`), journaux gardés. Icône de « VRFPS avant avatar » changée (étoile, shell32 n° 43) pour les distinguer.
- **Validé au casque par l'utilisateur le 2026-12-23** (prise au râtelier, à l'étui, lâcher puis reprise). La version d'avant l'avatar ne sert plus : il retire lui-même son raccourci.
- Remarque de l'utilisateur, sans rien à changer : la limite de 2 exemplaires par modèle compte aussi celui rangé dans l'étui (un pistolet à l'étui → un seul de plus au râtelier). C'est la règle voulue (`CopiesOf` : portés + au sol). Il la trouve correcte.

Sa demande (gardée telle quelle) : je pense avoir trouver la raison du beg, tu t'es obstiné a renvoyeer une arme dans le ratelier si elle venait a etre lachée trop tot, en changeant cette regle qui pourtant je t'avais dit que ce n'etait pas un problème et que je preferait sans, tu as du créer ce bug, qui me desactive toute interaction (sauf avec mon plastron va savoir) bref, dans tout les cas retire moi ca, fait une pause (sauf si je te redis dans le message que tu as eu que je suis pas dispo, ce qui est fort probable me connaissant quoi que on serat mardi a 21h donc ca devrait pas.) puis change l'icone de avant avatar (les deux son bugé donc bon.) change également le à tester avec la meme correction mais avec avatard et tout. MERCI (et a l'avenir ne prend pas forcement un bug pour une erreur, tu sais que les creeper dans minecraft existe pour ça)

## Pour l'utilisateur : la commande à chaque étape
1. `/clear`
2. `/model opus` ou `/model sonnet` (voir le tableau)
3. `Lis docs/suite.md et fais la prochaine étape.`

## Étapes
| N° | Étape | Modèle | État |
|---|---|---|---|
| 1 | Essai réel du pont Cloudflare | opus | fait : on le garde |
| 2 | Menu de démarrage et parties à 10 avec bots | opus | fait, validé après corrections (2 bis) |
| 2 bis | Corrections de `docs/corrections-2026-12-10.md` | opus | fait, validé le 2026-12-23 |
| 3 | Ville de 300 m générée, formes simples, jouable | opus (son choix) | construite, à essayer |
| 4 | Modes : mêlée, équipes, drapeau, survie, zone à tenir, battle royale | opus | faite, à essayer |
| 5 | Armes à l'intérieur, autres objets partout, départ pistolet + 1 chargeur | sonnet | faite, à essayer |
| 6 | Maisons et décor réalistes | sonnet | faite, à essayer |
| 7 | Application mobile : jouer au doigt | opus | appli construite, à essayer sur son téléphone |
| 8 | Refonte visuelle, logo | opus | faite, à essayer |

### Étape 1 : résultat (2026-12-10)
**Décision : on garde Cloudflare.** Deux fenêtres clavier sur ce PC, 4 bots, `tools/essai-pont.sh` :

| | Direct (même PC) | Pont, 30 s (Marseille) | Pont, 3 min (Paris) |
|---|---|---|---|
| Connexion | 0,5 s | 1,1 s | 1,0 s |
| Aller-retour médian | 16 ms (une image) | 50 ms | 41 ms |
| 95 % / 99 % / pire | 17 / 17 / 17 ms | 58 / 67 / 175 ms | 50 / 58 / 91 ms |
| Messages perdus | 0 | 0 | 0 |
| Trous du flux de plus de 50 ms / 100 ms | 0 / 0 | 1 / 1 | 1 / 0 |

- Débit par invité : 17 Ko/s reçus, 4 Ko/s envoyés. À 10 joueurs, l'hôte enverrait peut-être 3 Mbit/s : estimation, à mesurer.
- Limites de l'essai : les deux joueurs étaient sur la même connexion. Un ami ailleurs, en Wi-Fi ou avec des pertes, n'est pas
  mesuré (le pont passe par TCP : un paquet perdu retarde tous les suivants).
- Ce qui ne marche pas : Unity Transport vers Cloudflare en direct. Il met l'adresse IP dans « Host », Cloudflare répond 403.
  D'où le relais `Runtime/Net/BridgeLink.cs` chez l'invité (chiffre, met le bon nom, certificat vérifié). L'invité n'a rien à
  installer ; seul l'hôte a besoin de `cloudflared`.
- Côté hôte : `-pont` écoute en WebSocket sur 127.0.0.1 seulement. Une partie est soit directe, soit par le pont, pas les deux.
- Mesurer une liaison : `-mesure <s>` des deux côtés (`NetworkProbe`), résumé dans le journal de l'invité.

### Étape 2 : résultat (2026-12-10)
Conception : `docs/superpowers/plans/2026-12-10-menu-parties-a-10.md`. Menu et code à 6 caractères (choix B) validés par l'utilisateur.
- Le jeu s'ouvre sur la scène `Menu` (`Runtime/UI/StartMenu.cs`, pages dans `Core/StartMenuModel.cs`), qui passe la main à `Range`
  par `SessionBootstrap.Request`. Règles des parties : `Core/MatchRules.cs`. Hôte : `Runtime/Net/MatchHost.cs` (entrée, bots aux
  places vides, réseau local `LanBeacon`, pont `BridgeHost`, annuaire `CodeBook`).
- **Pour les modes (étape 4)** : l'adversaire choisi est dans `SessionSettings.Match`, **connu de l'hôte seul** ; un invité croit être
  au stand. Suffisant aujourd'hui (tout le combat se calcule chez l'hôte), à partager si un mode doit s'afficher chez l'invité.
- **Annuaire en ligne** (accord de l'utilisateur) : service `vrfps-codes` de son compte Cloudflare, code dans `annuaire/`,
  adresse dans `CodeBook.DefaultUrl`. Le remettre à jour : `npx wrangler deploy` dans `annuaire/`, **après son accord**. Essai :
  `node annuaire/test/essai.mjs <adresse>`, en local avec `npx wrangler dev --port 8787` et `-annuaire http://127.0.0.1:8787`.
- Son freinage par adresse IP agit avec environ 3 s de retard (55 à 62 demandes passent au lieu de 30).

| Mesures (tout sur ce PC) | |
|---|---|
| Image de l'hôte, 10 joueurs (9 sans affichage) | 2,6 ms, 99 % sous 3,6 |
| Image de l'hôte, 2 joueurs + 8 bots | 3,0 ms, 99 % sous 4,6 |
| Entrée par code, réseau local | 0,6 s |
| Entrée par code, Internet (annuaire puis pont) | 1,1 s de connexion, aller-retour 57 ms, 99 % sous 69, aucune perte |
| Hôte fermé brutalement | son `cloudflared` disparaît aussi |

Pas essayé : deux PC différents, au casque, 10 joueurs par le pont (débit de l'hôte toujours estimé à 3 Mbit/s).

### Étape 3 : résultat (2026-12-23)
Plan et croquis : `docs/superpowers/plans/2026-12-23-ville.md`. Demande précisée ce jour : **toutes les parties différentes**, d'une maison dans les arbres à
la ville sans un arbre, couverts partout, aucun chevauchement, bâtiments par modules (**accord donné**), arbres réalistes de plusieurs espèces, moins
de détail de loin (« plus tu zoomes, plus c'est précis »).
- **Plan** `Core/City/` (calcul pur) : `CityPlan(graine)` → rues, bâtiments (`CityBuilding`, cases de 3 m, jusqu'à 8 étages, escaliers, toits, ruines), débris,
  arbres, 10 abris de départ, terrain aplani sous chaque emprise. Rien n'est posé sans passer par `Free`. Genres : Clearing, Hamlet, Town, Dense.
- **Construction** `Runtime/City/` : `City` (objet réseau de la scène Range) partage la seule graine ; `CityMesher` fond les pièces par quartier de 50 m ; le stand
  est désactivé. La carte se choisit dans « Créer une partie » (`MatchSetup.Map` : stand, ville au hasard, ou un genre ; l'hôte cherche une graine de ce genre, `CityPlan.SeedOf`). Une empreinte vérifie que l'invité a la même ville (sinon erreur au journal).
- **Étape 6** : changer l'apparence des `CityPiece` (matière, forme) dans `CityMesher` et `CityAssets`, sans toucher aux places.
- **Étape 5** : en attendant, râtelier et casier suivent le joueur dans son abri ; bac à munitions dans les 10 abris (`AmmoCrate.AddCopy`).
  `CityBuilding.Rooms()` donne un point par étage, utile pour poser les armes à l'intérieur.
- **Détail selon la taille à l'écran** (la lunette le ramène) : 3 niveaux par arbre, intérieurs des bâtiments plus dessinés au-delà d'environ 120 m.
- Bots : terrain de marche calculé en arrière-plan, étages compris ; ils vont souvent vers un adversaire et marchent 1,4 fois plus vite qu'au stand.
- Une ville précise : `VRFPS.exe -clavier -heberger -ville <graine> -bots 5` (sans nombre : au hasard) ; la graine de chaque partie est au journal.
  Captures : `-executeMethod VRFPS.EditorTools.CityAssets.Capture` (`.superpowers/shots/city_*`).

| Mesures (ce PC, clavier) | image de l'hôte, médiane / 99 % sous |
|---|---|
| Ville dense (114 bâtiments), 10 joueurs | 2,9 / 4,6 ms |
| Ville dense, 2 joueurs + 8 bots | 2,7 / 4,6 ms |
| Hameau (210 arbres), 2 joueurs + 8 bots | 3,7 / 4,9 ms |
| Construction de la ville | 0,4 à 1,2 s |

Pas mesuré au casque.
- **Course** (demandée le 2026-12-23) : `Core/RunRules`, 4 m/s au lieu de 2, vers l'avant seulement. Manette : appui sur le joystick gauche (nouvel appui ou joystick lâché : arrêt).
  Clavier : Maj tenue, pas en visant ni accroupi.

### Ses retours sur la ville (2026-12-23)
Fluidité bonne, arbres « plutôt bien », bâtiments encore simplistes (à améliorer plus tard, étape 6). Fusion pas encore demandée ni accordée.
- **Taches de sang** : du côté d'où vient le tir (haut = devant, bas = derrière). Son choix : la tache **ne bouge pas** quand il se tourne, elle reste où
  elle est apparue, puis s'efface (`HurtMarks`, `HurtSide`).
- **Tête des autres joueurs** : l'ancien cube provisoire (`HeadVisual`) cachait la vraie tête, retiré ; la tête vient de `PlayerBody`.
- Course au casque et au clavier : validée (« parfait », pas de nausée). Taches : validées. À deux : pas encore essayé.
- **Mort en troisième personne** (son accord le 2026-12-23) : `FallenBody` (copie articulée du corps, chute physique propre à chaque machine, arme à part),
  `DeathView` (vue fixe à 2,7 m, « TIREUR » et distance), `DeathRules` (4,5 s, noir court à la coupe et au retour). `PlayerInputs.Suspended` : commandes coupées, armes gardées.
  Les bots tombent pareil (demandé le 2026-12-23) ; leur corps reste 10 s.
- **Lanceur** : clavier en plein écran (2), petite fenêtre pour jouer à deux (4), sans pilote de casque (`XR_RUNTIME_JSON`) : bloqué, il figeait le jeu au démarrage.
- **Tests pendant qu'il joue au casque** : `export XR_RUNTIME_JSON=C:/aucun-casque.json` avant `run-tests.sh PlayMode`, sinon Unity reste bloqué sur OpenXR.

### Étapes 4 à 6
Demande exacte de l'utilisateur et règles proposées : `docs/superpowers/specs/2026-12-10-modes-de-jeu-demande.md`.
- Validés par lui : modes survie, zone à tenir, battle royale. Le reste de la proposition (retour en équipe, drapeau en solo,
  bâtiments par modules, code court) n'a reçu ni objection ni accord net : le rappeler en une question au début de l'étape concernée.
- Déjà écrit, pas branché : `Core/BattleRules.cs` (cercle et manches), prévu pour 150 m et 5 combattants, à adapter à 300 m et 10.
- `CircleSchedule.StartRadius` (110 m) : à passer à environ 200 m pour couvrir les coins de la ville. Centre de la ville : `City.Center`.
- Chaque étape a trop de travail pour être improvisée : court plan dans `docs/superpowers/plans/`, puis exécution.

## État du code (2026-12-10)
- Tests : EditMode 1190, PlayMode 473, tous réussis (2026-12-24, après-midi) ; essai à deux avec et sans salle de préparation : 0 erreur.
- Pièges de la refonte : la moyenne de chaque texture est imposée dans `matieres.py`, les teintes des matériaux en dépendent ; `SkyPhotos` cale la rotation du ciel sur le soleil de `SunMath` ; un maillage refait par `PrefabBuilder` ne se voit sur les captures qu'au lancement suivant d'Unity.
- Finis : armes, rechargements, sac, avatar, bots et santé, joueur clavier-souris, choix casque ou clavier, optimisation.
- Essais au casque commencés (deux armes, sons et sac validés) : liste dans `docs/essais-casque.md`, remplie par l'utilisateur. Ses retours passent avant
  une nouvelle étape s'ils signalent un bug majeur. Bugs mineurs : `docs/bugs-mineurs.md`.
- GitHub : dépôt **privé** depuis le 2026-12-10 au soir, à sa demande ; source en retard, arrêté aux bots (889fd4a).

## Règles de travail
- Répondre en français, simplement. Test d'abord, puis le code. Bug mineur : le noter, ne pas s'interrompre.
- Utilisateur absent : avancer dans l'étape sans questions, choisir et noter le choix, résumer à la fin.
- Économiser l'usage : pas d'agents sauf nécessité, sorties de commandes courtes, seulement les tests utiles en cours de route et
  les deux suites à la fin. À la limite : enregistrer ce qui est fini et testé.
- Jeu original : pas de copie d'un jeu existant. Textures, sons et objets : licence CC0 seulement, source notée.
- **GitHub : jamais de `git push`.** L'histoire locale contient des données privées. Publier seulement par
  `tools/publier-github.sh --envoyer`, et seulement avec son accord pour cette publication.
- `git stash` nu interdit (pile partagée entre copies de travail).

## Commandes
- Travail dans la copie `.claude/worktrees/munitions`, branche `feat/ratelier`.
- Tests : `tools/run-tests.sh EditMode|PlayMode [VRFPS.Tests.Classe[.Methode]]`, un seul Unity à la fois, ne pas toucher `Assets`
  pendant ce temps. Erreurs de compilation : `grep "error CS" .superpowers/logs/EditMode.log | sort -u`.
- Scène et prefabs : Unity 6000.4.10f1 `-batchmode -quit -projectPath . -executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll`.
  Jeu construit : `...KeyboardBuild.Build` vers `Builds/Clavier`, à recopier ensuite dans `Builds/Clavier` du dossier principal.
- Après une construction ou des tests, annuler par `git checkout --` ce qui a été sali sans raison : `DefaultVolumeProfile`,
  `UniversalRenderPipelineGlobalSettings`, `Settings/URP`, `ProjectSettings`, `Materials/MuzzleFlash`, `ButtonRed`, `LampLensOn`,
  `RangeVolume` ; supprimer `Assets/XR/Settings/OpenXR Editor Settings.asset*`.
- Jouer : `tools/jouer.cmd` (menu). Essais : `tools/essai-dix.sh [invités] [bots] [secondes] [graine]` (partie pleine, en ville avec une graine),
  `tools/essai-code.sh local|internet` (entrée par le menu avec le code ; « internet » ouvre un pont).
- Lancer à deux sans menu : `VRFPS.exe -clavier -heberger -port <n> -bots <n>` et `-clavier -rejoindre <ip> -port <n>`.
- Par un pont : hôte avec `-pont`, `cloudflared tunnel --url http://127.0.0.1:<port>`, invité `-rejoindre https://….trycloudflare.com`.
  Essai complet, ouverture et fermeture comprises : `tools/essai-pont.sh [secondes] [bots] [direct|pont|tout]`. **Le oui de
  l'utilisateur ne valait que pour les essais des étapes 1 et 2 : le redemander avant d'ouvrir un pont.**
- Installateur pour les amis : `tools/installateur.sh <version> <ISCC.exe>` (Inno Setup en version portable), puis
  `gh release create` sur PhoenixUtima/VRFPS, **avec son accord à chaque publication**. v0.1.0 publiée le 2026-12-10, même
  construction que `Builds/Clavier` du dossier principal : reconstruire le jeu chez lui empêche de jouer avec ceux qui ont la v0.1.0.
  Appli Android 0.3.1 mise en ligne le 2026-12-25 avec son accord (`android-essai-3`, pré-version, dépôt privé).
  Appli Android 0.3.3 mise en ligne le 2026-12-25 avec son accord (`android-essai-4`, pré-version, dépôt privé).
  Avant de publier : PC et téléphone construits depuis la même `Range.unity` (ses numéros réseau changent à chaque reconstruction des scènes ; sinon ils ne se rejoignent pas).
- Mise à jour par le jeu : augmenter `bundleVersion`, construire PC et téléphone, `tools/paquet-maj.sh`, publier sous l'étiquette `v<version>` les
  fichiers `VRFPS-<version>-PC.zip` et `VRFPS-<version>.apk` (**avec son accord**). Le jeu lit la dernière version publiée, sans compte : il faut
  donc un dépôt public (`Updater.Depot`). Essai complet sans rien publier : `tools/essai-maj.sh <dossier vide> [abime]`.
- Fusion locale, depuis le dossier principal : `git merge --ff-only feat/ratelier`, puis `git branch -f master feat/proto-vr`.
  N'y toucher ni à `MuzzleFlash.mat`, ni à `VirtualProjectsConfig.json`, ni à `.claude/`.

## Pièges connus
- `collider.bounds` et `ClosestPoint` datent du dernier pas de physique : `Physics.SyncTransforms()` avant de viser une zone de prise.
- Ponts gratuits Cloudflare : adresse publiée parfois 2 à 20 min après l'ouverture (ticket cloudflared 1835) ; ne pas interroger le DNS avant, il
  retient « inconnue ». Passer par `BridgeEdge`.
- Un test à l'écran qui charge une scène en remplacement doit laisser une scène nommée « InitTestScene… », sinon les tests réseau
  suivants n'arrivent plus à connecter leurs invités (voir `StartMenuTests.Close`).
- Zones de prise et repères des armes : ne pas les bouger, `GripFitTests` en dépend.
- `Mathf.Max`/`Min` à trois valeurs ou plus crée de la mémoire à chaque appel : imbriquer. `FrameMemoryTests` surveille.
- Windows refuse qu'un script mette la fenêtre du jeu devant : ne pas envoyer de touches simulées, elles partent ailleurs.

- Ville : tout ce qui décide d'une place doit venir de `CityRandom` et de calculs simples (sinus arrondis dans `Footprint`), sinon deux machines n'ont pas la
  même ville. Ajouter un tirage au milieu change toutes les villes d'une graine : sans gravité, mais les graines notées ici ne valent plus.
- Râtelier et casier ne doivent pas être « statiques » : ils se déplacent en ville.

## Fin d'étape
1. Deux suites de tests réussies, jeu reconstruit si besoin, enregistrement, fusion locale.
2. Mettre à jour ici : prochaine étape, tableau, état du code, décisions, pièges.
3. Dire à l'utilisateur ce qui est fini, ce qu'il doit essayer, et **lui rappeler la commande**, avec le modèle de l'étape suivante.
