# Suite du projet : à lire en premier

Ce fichier remplace la mémoire de la conversation. **Une conversation = une étape.** À la fin d'une étape, mets-le à jour.

**Prochaine étape : 1 (essai du pont Cloudflare).**

## Pour l'utilisateur : la commande à chaque étape
1. `/clear`
2. `/model opus` ou `/model sonnet` (voir le tableau)
3. `Lis docs/suite.md et fais la prochaine étape.`

## Étapes
| N° | Étape | Modèle | État |
|---|---|---|---|
| 1 | Essai réel du pont Cloudflare | opus | à faire |
| 2 | Menu de démarrage et parties à 10 avec bots | opus | à faire |
| 3 | Ville de 300 m générée, formes simples, jouable | sonnet | à faire |
| 4 | Modes : mêlée, équipes, drapeau, survie, zone à tenir, battle royale | opus | à faire |
| 5 | Armes à l'intérieur, autres objets partout, départ pistolet + 1 chargeur | sonnet | à faire |
| 6 | Maisons et décor réalistes | sonnet | à faire |
| 7 | Application mobile (rôle à décider : jouer ou accompagner) | à voir | plus tard |

### Étape 1 en détail
- But : savoir si deux joueurs se rejoignent et jouent correctement à travers Cloudflare, avant de bâtir le menu dessus.
- **Avant d'ouvrir le pont, avoir le oui explicite de l'utilisateur** : il rend le jeu de ce PC joignable depuis Internet par une
  adresse temporaire. Fermer le pont dès le test fini et vérifier qu'il est fermé.
- Piste : `cloudflared tunnel --url http://localhost:<port>` côté hôte ; côté jeu, `UnityTransport.UseWebSockets` (l'hôte en
  clair sur ce PC, l'invité chiffré vers le nom de domaine, port 443, `UseEncryption` + `SetClientSecrets(nom)`). Pas encore essayé.
- `SessionBootstrap` n'accepte aujourd'hui qu'une liaison directe ; la garder pour le réseau local.
- Mesurer : connexion réussie, aller-retour en ms, à-coups, comparés à la liaison directe. Deux fenêtres clavier suffisent.
- Fini quand : le résultat chiffré est écrit ici, avec la décision (on garde Cloudflare ou non).

### Étapes 2 à 6
Demande exacte de l'utilisateur et règles proposées : `docs/superpowers/specs/2026-12-10-modes-de-jeu-demande.md`.
- Validés par lui : modes survie, zone à tenir, battle royale. Le reste de la proposition (retour en équipe, drapeau en solo,
  bâtiments par modules, code court) n'a reçu ni objection ni accord net : le rappeler en une question au début de l'étape concernée.
- Déjà écrit, pas branché : `Core/BattleRules.cs` (cercle et manches), prévu pour 150 m et 5 combattants, à adapter à 300 m et 10.
- Jamais essayé à plus de 2 joueurs et 4 bots : mesurer dès l'étape 2.
- Chaque étape a trop de travail pour être improvisée : court plan dans `docs/superpowers/plans/`, puis exécution.

## État du code (2026-12-10)
- Tests : EditMode 1056, PlayMode 426, tous réussis.
- Finis : armes, rechargements, sac, avatar, bots et santé, joueur clavier-souris, choix casque ou clavier, optimisation.
- Rien de récent n'a été essayé au casque : liste dans `docs/essais-casque.md`, remplie par l'utilisateur. Ses retours passent avant
  une nouvelle étape s'ils signalent un bug majeur. Bugs mineurs : `docs/bugs-mineurs.md`.
- GitHub public en retard : il s'arrête aux bots (889fd4a).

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
- Lancer à deux : `VRFPS.exe -clavier -heberger -port <n> -bots <n>` et `-clavier -rejoindre <ip> -port <n>`.
- Fusion locale, depuis le dossier principal : `git merge --ff-only feat/ratelier`, puis `git branch -f master feat/proto-vr`.
  N'y toucher ni à `MuzzleFlash.mat`, ni à `VirtualProjectsConfig.json`, ni à `.claude/`.

## Pièges connus
- Zones de prise et repères des armes : ne pas les bouger, `GripFitTests` en dépend.
- `Mathf.Max`/`Min` à trois valeurs ou plus crée de la mémoire à chaque appel : imbriquer. `FrameMemoryTests` surveille.
- Windows refuse qu'un script mette la fenêtre du jeu devant : ne pas envoyer de touches simulées, elles partent ailleurs.

## Fin d'étape
1. Deux suites de tests réussies, jeu reconstruit si besoin, enregistrement, fusion locale.
2. Mettre à jour ici : prochaine étape, tableau, état du code, décisions, pièges.
3. Dire à l'utilisateur ce qui est fini, ce qu'il doit essayer, et **lui rappeler la commande**, avec le modèle de l'étape suivante.
