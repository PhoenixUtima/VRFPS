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

## Mécaniques : toutes validées par lui le 2026-12-26 (choix : `docs/superpowers/specs/2026-12-26-mecaniques-design.md`)
Dans l'ordre : se pencher et difficulté des bots, puis tutoriel court, ennemi abattu confirmé, coup de crosse, s'allonger, signaler un lieu.
