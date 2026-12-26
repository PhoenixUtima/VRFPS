# À faire

Demandé le 2026-12-26, après le test de la 0.6.2 au clavier (stand, mêlée, survie). **Rien n'est commencé dans le code.**

## 1. Haut de l'écran : nouvel affichage (versions à lui proposer d'abord, il choisit)
Sa demande : la boussole est un curseur en haut de l'écran ; retirer les infos qui y sont aujourd'hui ; les remplacer par un affichage qui colle avec le jeu.
**Lui montrer plusieurs versions en images, puis attendre son choix avant de coder.** Pistes, à dessiner sur de vraies captures :
- **A. Règle graduée** : fine bande de caps (N, NE, E…) qui défile sous un curseur fixe ; temps et score en petit de chaque côté.
- **B. Incrustation caméra** : même écriture que « CAM 07 », cap en degrés et petit curseur, infos de manche dans le bloc de la caméra.
- **C. Presque rien** : le curseur et le cap seuls ; temps et score n'apparaissent que quand ils changent.

À savoir :
- Retirés du haut : `MatchHud.Top` et `Own` (vivants, temps, retours, abattus, vague). Leur trouver une place dans chaque version.
- Fichiers : `Runtime/UI/MatchHud.cs` (textes, casque), `Runtime/Desktop/DesktopOverlay.cs` (PC, téléphone).
- Aujourd'hui illisible sur un ciel clair : prévoir un fond sombre léger. Ni réticule ni mini-carte (proposé, pas contredit).
- À décider avec lui : la même chose au casque ? Objectif (drapeau, zone, cercle) montré sur la boussole ?

## 2. Corrections acceptées (« oui tu peux appliquer »)
1. **Arme en main au départ et au retour** (clavier, téléphone) : sortir seule l'arme longue, sinon le pistolet. Pas de texte d'aide (point 50 de ses retours). Au casque, rien ne change. Piste : `PlayerLoadout.StartKitRpc` prévient, `DesktopPlayer` sort l'arme par `DrawOrStow` une fois libre et plus `Frozen`.
2. **Prendre une arme en regardant n'importe où dessus**, avec son nom (« E  prendre : fusil à pompe »). Aujourd'hui `DesktopPlayer.Target` ne compte que 18 cm (`PickRadius`) autour de la poignée au râtelier et au sol, du milieu de l'arme sur les caisses. Garder la poignée comme point où va la main. Nom : `LootItem.Name`, `WeaponCatalog`.
3. **Survie : prévenir à 10 s** que les caisses d'armes s'en vont (`MatchGame.ArmsOut`, début de manche et pauses). Elles partent toujours à 30 s : c'est sa demande (point 60).

Essais à relancer : `DesktopPlayerTests`, `LootDirectorTests`, `MatchDirectorTests`, `ShopTests`.

## 3. Autres retours du test (proposés, pas encore validés un par un)
- Filtre rouge des blessures : seulement sur les bords, il couvre toute l'image.
- Retour en jeu parfois face au mur de l'abri : regarder vers la sortie.
- Textes du bas trop petits et pâles.
- Râtelier du stand noir sur noir : l'éclairer.
- Échap ne revient pas en arrière dans « Créer une partie » ; « Aucun » et « Sans bots » se confondent ; « Retour au menu » déborde du cadre ; tenue bleu vif en survie.

## 4. Idées de mécaniques (à valider)
Tutoriel court au stand ; se pencher à gauche et à droite (clavier, téléphone) ; difficulté des bots ; ennemi abattu confirmé sobrement ; coup de crosse ou couteau ; s'allonger ; signaler un lieu aux coéquipiers.
