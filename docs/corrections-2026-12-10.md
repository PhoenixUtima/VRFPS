# À corriger : essai de l'utilisateur du 2026-12-10 (soir), version 0.1.0

Passe avant l'étape 3. **Terminé : les quatre points sont corrigés et validés par l'utilisateur (2026-12-23), fusionnés.** La suite de ce fichier est de l'histoire. « Vu dans le code » = lu, pas reproduit ; « piste » = supposition.
Pour chaque point : reproduire d'abord (test qui échoue), corriger, puis **faire essayer par l'utilisateur avant de fusionner**.

| N° | Problème signalé | Ce qu'on sait |
|---|---|---|
| 1 | Casque : impossible de prendre une arme récupérable | **Corrigé et validé au casque le 2026-12-23.** Cause trouvée dans ses journaux du 2026-12-11 : le casque dit souvent que la manette n'est plus suivie (« suivie False »). Au bout de 0,5 s, `WeaponRig.OnTrackingLost` rangeait l'arme d'office ; étuis pleins, l'inventaire la gardait en main alors que la main était déclarée libre → plus aucune prise de cette main (le plastron, qui ne regarde que la main, marchait encore). Même code dans la version d'avant l'avatar. Rangement d'office retiré (choix de l'utilisateur : pas de retour automatique), et `PlayerLoadout.Stow` sans étui libre laisse l'arme tenue. Test : `RackHandTests.Stow_HolstersFull_WeaponStaysHeld_HandStillGrabs`. Corrigé aussi sur `essai/avant-avatar` (d09a225) |
| 2 | Internet : il faut `cloudflared` sur le PC de celui qui crée la partie | **Corrigé et validé par l'utilisateur le 2026-12-23.** `KeyboardBuild` met `cloudflared/cloudflared.exe` et sa licence à côté du jeu, `BridgeHost.Find` le prend en premier (vu dans le journal du jeu construit). Essai réel : adresse prête après 263 s, invité entré par le code en 1 s, 51 ms, aucune perte. Pas essayé sur un PC sans cloudflared. **Découvert pendant l'essai :** depuis le 15 décembre, Cloudflare publie l'adresse d'un pont gratuit 2 à 20 minutes après son ouverture (ticket cloudflared 1835, confirmé par eux) : le code arrivait avant que quiconque puisse entrer. Maintenant `BridgeEdge.Reachable` demande à Cloudflare même, et le code n'est donné qu'une fois le pont joignable (message d'attente) ; l'invité dont le DNS ne connaît pas encore l'adresse passe par l'entrée commune. Certaines adresses ont un niveau de plus (`….z1.trycloudflare.com`) : l'annuaire en ligne les accepte depuis le 2026-12-23 (remis en ligne avec son accord, vérifié) |
| 3 | Clavier-souris, fusil de précision : gestes qui semblent aléatoires | **Corrigé et validé par l'utilisateur le 2026-12-23.** Trois causes reproduites : la course du verrou était mesurée dans le monde et non par rapport à l'arme (`ActionGrip` : marcher ou tourner la faussait, au casque aussi), la zone de prise datait du dernier pas de physique (main à côté en tournant), et un geste raté recommençait sans fin en bloquant les touches. Maintenant : on reste en joue, une touche pressée pendant le verrou est jouée juste après, deux essais au plus par tir puis « F : manœuvrer la culasse », et rien tant que la main libre tient un objet. Tests `DesktopPlayerTests.Sniper_*` |
| 4 | Clavier-souris, fusil d'assaut : se bloque dans le corps | **Corrigé et validé par l'utilisateur le 2026-12-23.** Reproduit : l'arme reculait de 24 à 34 cm devant les séparations des postes, le râtelier et l'armoire à viseurs. Maintenant elle se relève, canon vers le haut (`DesktopAim.Raise`, `DesktopPlayer.RaiseNeeded`), et ne recule jamais de plus de 10 cm. Au clavier seulement : rien ne change au casque. Test `NearAnObstacle_WeaponRises_InsteadOfEnteringTheBody` |

## Leçon
Les suites de tests étaient toutes réussies et n'ont rien vu : elles appellent les gestes directement, sans jouer au casque ni
longtemps au clavier. Ne plus publier une version que l'utilisateur n'a pas essayée.

## État laissé
- Dépôt GitHub **privé** (demande de l'utilisateur) : le lien de la 0.1.0 ne marche plus. Ne pas le rendre public sans son accord.
- Dossier principal, `feat/proto-vr` et `master` : revenus à 2172594 (avant l'étape 2), jeu reconstruit à cette version.
  L'étape 2 reste entière sur `feat/ratelier`. **Ne pas fusionner avant que l'utilisateur ait validé les corrections.**
- Copie du jeu 0.1.0 : `Builds/v0.1.0-essai/Clavier` de cette copie de travail. Journaux : `.superpowers/logs/retour-2026-12-10/`
  (le journal casque s'arrête avant que le casque ne s'active : il n'aide pas pour le n° 1).
- Bureau de l'utilisateur, deux raccourcis (sa demande) : « VRFPS avant avatar » → dossier principal `Builds/Avant-avatar` (1117fb0, branche
  `essai/avant-avatar` : seuls ajouts, la construction en exe et l'attente du casque ; ni clavier-souris, ni bots, ni menu) ; « VRFPS à tester » →
  `tools/diagnostic-prises.cmd` de cette copie de travail. Mettre les prochaines versions à essayer dans `Builds/Diagnostic`, sans toucher à l'autre.
- Si les armes se prennent avec la version d'avant l'avatar, la cause du n° 1 est entre 1117fb0 et 2172594.

## Reprise (mardi 2026-12-15, plus d'usage avant)
1. Lire les journaux de ses essais : `Builds/Diagnostic/journaux/` (lignes `[PRISE] APPUI`) et, dans le dossier principal, `Builds/Avant-avatar/journaux/`.
2. Lui demander si les armes se prennent avec « VRFPS avant avatar », et où ça bloque avec « VRFPS à tester » (râtelier, sol, les deux).
3. Corriger le n° 1 d'après ces preuves (test qui échoue d'abord), puis les n° 2, 3 et 4. Version à essayer dans `Builds/Diagnostic`, rien de fusionné avant son accord.
