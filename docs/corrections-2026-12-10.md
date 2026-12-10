# À corriger : essai de l'utilisateur du 2026-12-10 (soir), version 0.1.0

Passe avant l'étape 3. Rien n'est corrigé. « Vu dans le code » = lu, pas reproduit ; « piste » = supposition.
Pour chaque point : reproduire d'abord (test qui échoue), corriger, puis **faire essayer par l'utilisateur avant de fusionner**.

| N° | Problème signalé | Ce qu'on sait |
|---|---|---|
| 1 | Casque : impossible de prendre une arme récupérable | **Même bug avec l'ancienne version 2172594** (essai de l'utilisateur) : le menu et l'étape 2 n'y sont pour rien. Cause encore inconnue. Journal casque de cet essai : partie de 40 s, aucune erreur, rien sur les prises. Pistes non prouvées : paume à moins de 3 cm de l'arme au sol (`GripModel.ContactTolerance`) ou 12 cm de l'emplacement du râtelier, prise prioritaire qui répond avant, suivi de la manette, limite de 2 exemplaires (peu probable en 40 s). **En cours** : `tools/diagnostic-prises.cmd` lance `Builds/Diagnostic` (option `-journal-prises`, `GrabLog`) et note chaque appui dans `Builds/Diagnostic/journaux/` (un fichier daté par lancement) ; corriger seulement après avoir lu ce journal |
| 2 | Internet : il faut `cloudflared` sur le PC de celui qui crée la partie | Confirmé : l'installateur 0.1.0 ne le contient pas, le jeu affiche « pas installé ». Le pont ouvert est déjà sans compte. À faire : livrer `cloudflared.exe` (licence Apache 2.0, la joindre) avec le jeu ; `BridgeHost.Find` doit prendre d'abord celui du jeu (vérifier le dossier que donne `AppDomain.BaseDirectory` dans le jeu construit) ; essayer sur un PC, ou un chemin, sans cloudflared. Celui qui rejoint n'en a pas besoin |
| 3 | Clavier-souris, fusil de précision : gestes qui semblent aléatoires | Vu dans le code : 0,2 s après chaque tir, `DesktopPlayer.WatchAction` manœuvre le verrou tout seul, ce qui sort de la visée (`Aim && !Busy`) et bloque les autres touches. Si la manœuvre rate (« Culasse hors d'atteinte »), elle recommence sans fin. **Choix de l'utilisateur (2026-12-10) : verrou automatique.** À faire : le manœuvrer sans quitter la visée, ne jamais boucler si le geste rate, ne pas bloquer les autres touches ; F reste possible |
| 4 | Clavier-souris, fusil d'assaut : se bloque dans le corps | Pas reproduit. Le corps du joueur n'a aucun obstacle ; piste : `WeaponRig.ResolveWalls` repousse l'arme hors de l'établi, du râtelier ou d'un mur sans limite, donc jusque dans le joueur. À faire : reproduire près de l'établi et du râtelier, borner la poussée et relever l'arme au lieu de la reculer |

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
