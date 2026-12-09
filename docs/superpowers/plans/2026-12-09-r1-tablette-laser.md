# R1 : tablette ≡ au laser — plan

> **Pour les agents :** sous-skill requis : superpowers:executing-plans (une seule session, pas d'agents).
> Les étapes utilisent des cases à cocher (`- [ ]`).

**But :** toute la tablette ≡ se vise au laser, de la main de la gâchette, et la gâchette valide ; le toucher au doigt
disparaît.

**Architecture :** `ScreenPointer` (joueur local) vise déjà l'écran des scores au canon. Il vise en plus la tablette
flottante, et il marche aussi sans arme : le laser part alors de la main forte, et `ScreenPointer` lit lui-même la
gâchette de cette main. `MenuHands` ne fait plus qu'ouvrir et fermer la tablette.

**Tech :** Unity 6000.4.10f1, NGO 2, NUnit PlayMode.

**Spec :** `docs/superpowers/specs/2026-12-09-rateliers-sac-design.md` (décision 2, choix « Laser de la tablette »).

## Contraintes globales

- Laser avec arme en main : il part du canon, la main de tir valide, aucune balle ne part (comme l'écran des scores).
- Laser sans arme : il part de la **main forte** (réglage personnel `LeftHanded` : gauche si 1, sinon droite) ; pas de
  laser si cette main tient un objet (douille, cartouche, chargeur).
- Un appui = un clic (front montant), même gâchette gardée.
- Tests : `tools/run-tests.sh EditMode|PlayMode [Classe]`. Un commit par tâche, sur `feat/ratelier`. Jamais de push.

## Review Focus

1. Tablette flottante **et** écran des scores sur la trajectoire : le plus proche gagne.
2. Main forte qui tient une douille : pas de laser, pas de clic.
3. Gâchette gardée en arrivant sur un bouton : pas de clic tant qu'on ne relâche pas.
4. Le bout du doigt dans la tablette n'appuie plus sur rien.
5. Tablette fermée : le laser ne la vise plus.

---

### Tâche 1 : laser sur la tablette flottante, avec ou sans arme

**Fichiers :** `Runtime/Player/ScreenPointer.cs`, `Runtime/Player/MenuHands.cs`, `Tests/PlayMode/ScreenPointerTests.cs`,
`Tests/PlayMode/MenuTabletTests.cs`, `README.md`.

**Interfaces produites :**
- `ScreenPointer` :
  - `public static readonly Quaternion HandLaserTilt` (identité ; « à régler au casque ») : direction du laser de la
    main = `main.rotation * HandLaserTilt * Vector3.forward`, origine = position de la main ;
  - `public HandSide? LaserHand` : main de tir si une arme est tenue ; sinon main forte, null si elle tient un objet ;
  - `Refresh()` vise aussi `MenuHands.Tablet` ouverte et non posée sur un écran (rayon contre son plan, dans
    `MenuTablet.Width × Height`) : `Menu` = la tablette, `Screen` = null ;
  - `ConsumeTrigger(bool held)` marche sans arme ; `Update` l'appelle avec `PlayerInputs.TriggerHeld(LaserHand)` quand
    aucune arme n'est tenue (avec arme, c'est toujours `WeaponFiring`).
- `MenuHands` : plus de toucher (retrait de `FingerTip`, `FingerTipOffset`, `PokeDepth`, `ReleaseDepth`,
  `BehindLimit`, `_armed`) ; le survol vient du laser (`Tablet.LaserPoint`).

- [ ] **Étape 1 : tests** (rouges)
  - `ScreenPointerTests` :
    - `EmptyHand_AimsFloatingTablet_TriggerPresses` : tablette ouverte, main droite vide visant l'onglet Objets ;
      `ConsumeTrigger(true)` vrai, page Objets, laser visible ;
    - `Weapon_AimsFloatingTablet_TriggerPresses_NoShot` : pistolet en main, canon sur l'onglet Objets ; même résultat ;
    - `LeftHanded_EmptyHands_LaserFromLeftHand` : `LaserHand == Left` ;
    - `StrongHandHoldsCasing_NoLaser` : `LaserHand == null`, `ConsumeTrigger(true)` faux ;
    - `ClosedTablet_NotAimed`.
  - `MenuTabletTests` : `Poke(...)` devient `Press(...)` (visée de la main + gâchette) ; `Poke_HeldFinger_PressesOnce`
    devient `Laser_HeldTrigger_PressesOnce` ; `Poke_HandHoldingWeapon_Ignored` devient `Finger_NoLongerPresses`.
- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.ScreenPointerTests`.
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : réussite** des deux classes, puis suites EditMode et PlayMode complètes.
- [ ] **Étape 5 : README** (menu ≡ : laser et gâchette) ; commit `feat(R1): tablette ≡ au laser, gâchette pour valider`.
