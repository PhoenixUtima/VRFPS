# À faire

Demandé le 2026-12-26, après le test de la 0.6.2 au clavier (stand, mêlée, survie). Parties 1 à 3 faites le même jour, version 0.6.3, publiée : **à lui faire essayer**.

## Fait, à essayer
1. **Haut de l'écran : version A, choisie par lui** (règle de boussole, `docs/superpowers/specs/2026-12-26-boussole-design.md`). Clavier et téléphone. Casque inchangé.
2. **Arme en main** au départ et au retour d'une manche (`DesktopPlayer.StepReady`) ; une touche pressée pendant le geste attend son tour.
3. **Arme prise en regardant n'importe où dessus**, avec son nom (`DesktopPlayer.Target`, `PickRules.Off`, `LootDirector.Seen`) ; la main va toujours à la poignée.
4. **Survie** : « Les armes s'en vont dans 10 s » (`MatchGame.WarnArms`), avant la première vague et à chaque pause. Joueurs dans leur propre tenue.
5. **Blessures** : rouge sur les bords seulement, à l'écran (`PlayerHealth.ShowVeil`). Casque inchangé.
6. **Retour face au mur** : le regard d'avant s'ajoutait à l'abri ; `DesktopPlayer.FaceAhead`, appelé par `SessionBootstrap.Settle`.
7. **Textes du bas** plus gros, sur fond sombre ; **râtelier** éclairé (`WeaponRack.AddLamp`).
8. **Menus** : Échap revient d'une page ; adversaires « Personne » et « Joueurs seuls » ; « Retour au menu » dans le cadre.

## À décider avec lui
- La boussole au casque : à essayer à part, une bande fixe devant les yeux peut gêner.

## Départs (sa demande du 2026-12-26, faite en 0.6.5)
Équipes : une grande plateforme commune par camp (`CityPlan.Bases`, `CityShelter.Base`), les deux à la même distance du milieu. Drapeau du centre : tous les abris sur un cercle (`CityPlan.RingCount`), le drapeau au centre exact (`CityPlan.Middle`). Zone : toujours aussi loin d'une base que de l'autre. Tout est posé avant les bâtiments : les villes d'une même graine ont changé.

## Mise à jour légère (sa demande du 2026-12-26) : ne télécharger que ce qui a changé, dans le jeu
- Mesuré 0.6.4 → 0.6.5 par blocs découpés selon le contenu : PC environ 1 Mo au lieu de 497. APK : 244 Mo sur 304, parce que `data.unity3d` est compressé par tranches fixes qui se décalent toutes.
- Voie choisie : l'archive PC reste un zip normal, mais chaque bloc y est décompressable seul (vidage complet) ; un petit sommaire à côté dit où ils sont ; le jeu compare avec ses propres fichiers et ne demande que les morceaux manquants (requêtes « Range »). Rien de plus à envoyer. Contrôle : empreinte de chaque fichier.
- Téléphone : même principe sur l'APK (relu depuis l'appli installée, refait à l'identique, installé par `PackageInstaller`), après avoir redécoupé `data.unity3d` par fichier. Android demande toujours l'accord la première fois.
- La première version qui sait le faire se télécharge encore en entier.

## Mécaniques : toutes validées par lui le 2026-12-26 (choix : `docs/superpowers/specs/2026-12-26-mecaniques-design.md`)
Dans l'ordre : se pencher et difficulté des bots, puis tutoriel court, ennemi abattu confirmé, coup de crosse, s'allonger, signaler un lieu.
