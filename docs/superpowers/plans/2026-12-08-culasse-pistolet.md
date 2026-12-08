# Culasse du pistolet attrapable et déplaçable — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (une seule session, pas d'agents — consigne utilisateur).

**Objectif :** au pistolet seul, la main libre attrape la glissière, la tire vers l'arrière, la relâche. Au-delà de
4 cm, la balle chambrée est éjectée (perdue) et une balle du chargeur est chambrée. La glissière recule à chaque tir et
reste ouverte à vide ; tous les joueurs la voient.

**Décision utilisateur (2026-12-08) :** pas de culasses mobiles pour les autres armes pour l'instant (plan de base),
**sauf le pistolet**. Les autres armes gardent le chambrage provisoire d'E4 à l'insertion.

**Spec :** `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` §2 points 1 et 5 ; reprend les
tâches 2 à 5 de `feat/mecanismes:docs/superpowers/plans/2026-12-07-mecanismes-culasse-pompe-verrou.md`, réduites au
pistolet.

**Branche :** `feat/culasse-pa`, partie de `master` = `5bf04c3` (E4).

## Contraintes globales

- Course minimale : **4 cm** (`ActionRules.For(Pistol).Threshold = 0.040`), course max 4,5 cm, puis relâcher.
- Armer avec une balle chambrée l'éjecte : elle est **perdue** (le total baisse d'une balle).
- Culasse ouverte à vide (`BoltLocked`), recul visible à chaque tir.
- Pistolet : l'insertion d'un chargeur **ne chambre plus** (`ActionRules.ByHand(Pistol)`). Les autres armes : inchangé.
- Sans chargeur, armer ne bloque pas la culasse ouverte (pas de chargeur vide pour la retenir).
- Prise de la glissière : main libre, l'autre main tient le pistolet, paume à `GripModel.ContactTolerance` de
  `WeaponView.ActionZone` ; priorité `GrabOrder.Action` (100).
- Glissière ouverte (tirée à la main) : la gâchette ne fait rien.
- L'hôte fait foi ; le propriétaire prédit dans `Mirror`. Sons provisoires (`SlideRelease`).
- Prefabs générés (`SceneBuilder.BuildAll`), bruit de génération remis en état ; jamais de push.

## Review Focus

1. Relâcher avant 4 cm : rien n'est éjecté ni chambré (`ShortPull_RoundCountUnchanged`).
2. Armer avec une balle chambrée : −1 balle exactement (`Rack_WithChamberedRound_LosesOne`).
3. Pistolet rangé en pleine manœuvre : au-delà de 4 cm le ressort ramène et arme, en deçà rien
   (`Holstered_MidPull_SpringsAndRacks`).
4. Insertion sur culasse bloquée : reste ouverte et vide jusqu'à la manœuvre (`Insert_Pistol_DoesNotChamber`).
5. Main de soutien sous la poignée : toujours la prise de soutien, pas la glissière (`SupportZone_StillSupport`).

## Tâches

1. **Core** : `ActionRules` (+ `ByHand`), `ActionStroke`, `MagazineLedger.Rack` → `RackResult`, `Insert` sans
   chambrage pour le pistolet. Tests EditMode `ActionGestureTests`, `ActionLedgerTests`.
   Commit `feat(culasse): règles de la culasse du pistolet (Core)`.
2. **Prefab** : glissière séparée (`ActionMoving`, mire dessus), `ActionAxis`, `ActionZone`, `EjectionPort`.
   Gabarits de test. Commit `feat(armes): glissière du pistolet séparée, zone de prise`.
3. **Jeu** : `ActionAnimator` (pose chez tous : manuel publié, bloquée, recul), `ActionGrip` (prise, course, ressort,
   `RequestRack`), `PlayerMagazines.RequestRack/RackRpc/RackFxRpc`, gâchette ignorée ouverte, éjection, sons.
   Tests PlayMode `PistolSlideTests`. Commit `feat(culasse): armer la culasse du pistolet à la main`.
4. **Casque** : liste de vérification + ligne de journal. Commit `docs: journal culasse du pistolet`.
