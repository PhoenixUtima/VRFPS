# E8 — Fusil à pompe à la main et cartouchière : plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (une seule session, pas de sous-agent : consigne de l'utilisateur). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** le fusil à pompe se charge cartouche par cartouche depuis une cartouchière de hanche et se pompe à la main du canon après chaque tir.

**Architecture :**
- **Règles** dans `MagazineLedger` (Core, hôte qui fait foi, miroir chez chacun).
- **Pompe** : `ActionGrip` gagne une deuxième source de course, la main du canon. La course est calculée en Core par `PumpTravel`. `ActionAnimator` affiche la pièce chez tous, avec `ActionNet` qui existe déjà.
- **Cartouchière** : nouveau composant joueur `ShellBandolier`, sur le modèle de `ChestRig` (affiché tout de suite chez le propriétaire, l'hôte confirme). Sa position vient de `BandolierLayout` (Core), sur le modèle de `HolsterLayout`.

**Tech Stack :** Unity 6000.4.10f1, URP, NGO 2, XRI 3, NUnit EditMode et PlayMode (`NetcodeIntegrationTest`).

**Spec :** `docs/superpowers/specs/2026-12-09-e8-pompe-cartouchiere-design.md`

**Chemins :** tout est sous `Assets/VRFPS/`, dans le worktree `.claude/worktrees/munitions`, branche `feat/pompe`.

## Global Constraints

- **Valeurs du fusil à pompe :**
  - pompe : ouverture à **6 cm**, course max **8,5 cm** (`ActionRules.For(Shotgun)`, inchangé) ;
  - **zone morte 1 cm** ;
  - cartouchière de **8** cartouches visibles au plus ;
  - entrée d'une cartouche à **4 cm** du `LoadingPort` ;
  - prise et retour à la cartouchière à **12 cm** (réglable) ;
  - tube **7 + 1**.
- **Hôte qui fait foi** : le client envoie des intentions et prédit dans `PlayerMagazines.Mirror`. Chaque RPC vérifie `SenderClientId == OwnerClientId`.
- **Core** : ni Netcode ni MonoBehaviour.
- **Fichiers C#** : en CRLF.
- **Toute nouvelle `NetcodeIntegrationTest`** : `TestNetwork.UseFreePort(m_NetworkManagers)` et `PlayerPrefabFactory.Populate`.
- **Tests** : `tools/run-tests.sh EditMode|PlayMode [filtre] > .superpowers/logs/em.txt`, éditeur Unity fermé. Les suites complètes doivent rester vertes (base : 583 EditMode / 223 PlayMode).
- **Génération** :
  - après toute retouche de `PlayerPrefabFactory`, `WeaponPrefabBuilder` ou d'un prefab, relancer `-executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll` en batch ;
  - puis remettre `ButtonRed.mat`, `MuzzleFlash.mat`, `LampLensOn.mat`, `Range.unity` et `RangeVolume.asset` s'ils n'ont été que renumérotés.
- **Gaucher** : la cartouchière passe à droite (`HolsterRig.LeftHanded`, ou `BodyFit.LeftHanded`). L'éjection reste à droite de l'arme.
- **Bugs mineurs** vus en route : à noter dans `docs/bugs-mineurs.md`, sans les corriger.
- **Jamais de push.**

## Review Focus

1. **Visée à deux mains tenue longtemps** : la main du canon dérive de quelques millimètres. La pompe ne doit ni bouger ni s'ouvrir. → `PumpTravel_InsideDeadZone_IsZero` (T3), `Pump_AimDrift_DoesNotOpen` (T3).
2. **Pomper avec une cartouche déjà chambrée (non tirée)** : elle est éjectée et perdue ; le total baisse d'exactement 1. → `Rack_Shotgun_ChamberedLive_LosesOne` (T1).
3. **Gâchette pressée deux fois sans pomper** : un clic à vide, aucun plomb. → `Pump_SecondPullWithoutPumping_DryFire` (T3).
4. **Main qui tient une cartouche et qui saisit l'arme ou une poche** : la cartouche reste en main, et la main ne prend ni l'arme ni un chargeur. → `ShellInHand_BlocksChestAndWeaponGrab` (T6).
5. **Tube plein et cartouche approchée sous l'arme** : rien n'entre, la cartouche reste en main, pas de son. → `LoadShell_TubeFull_StaysInHand` (T5).

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/ActionRules.cs` | `ByHand` vrai pour le fusil à pompe ; nouveau `CyclesByHand` ; `PumpDeadZone`. |
| `Core/PumpTravel.cs` (nouveau) | Course de la pompe d'après l'écart des deux mains. |
| `Core/MagazineState.cs`, `Core/MagazineLedger.cs` | `Spent`, `RackResult.EjectedSpent`, cartouches en main, suppression de `QuickSwap`. |
| `Runtime/Net/MagazineNet.cs` | `ChamberNet` : `SpentBit = 4`. |
| `Runtime/Weapons/PlayerMagazines.cs` | `ShellHands` publié ; RPC des cartouches ; plus de `ServerQuickSwap`. |
| `Runtime/Weapons/WeaponFiring.cs`, `Runtime/Audio/SfxPlayer.cs` | B retiré (rechargement automatique supprimé). |
| `Runtime/Weapons/WeaponView.cs`, `Editor/WeaponPrefabBuilder.cs` | Pompe mobile, `LoadingPort`, modèles de la cartouchière et de la cartouche. |
| `Runtime/Weapons/ActionGrip.cs`, `ActionAnimator.cs`, `Runtime/Fx/FxManager.cs`, `Runtime/Fx/FxRules.cs` | Pompe pilotée par la main du canon ; douille éjectée au pompage, pas au tir. |
| `Core/SessionRules.cs`, `Core/BodyFit.cs`, `Core/TabletMenuModel.cs`, `Runtime/UI/MenuTablet.cs` | 3 réglages de la cartouchière ; 5e onglet « Équipement ». |
| `Core/BandolierLayout.cs` (nouveau) | Place de la cartouchière, zone de prise. |
| `Runtime/Weapons/ShellBandolier.cs` (nouveau) | Cartouchière vue par tous ; prise, cartouche en main, entrée auto, lâcher. |
| `Runtime/Net/PlayerPrefabFactory.cs`, `Runtime/Player/HandInteraction.cs` | Branchement du composant, `GrabOrder.Shells`. |

---

### Tâche 1 : règles du fusil à pompe dans le ledger, B retiré

**Fichiers :**
- Modifier :
  - `Core/ActionRules.cs`, `Core/MagazineState.cs`, `Core/MagazineLedger.cs`
  - `Runtime/Net/MagazineNet.cs`
  - `Runtime/Weapons/PlayerMagazines.cs`, `Runtime/Weapons/WeaponFiring.cs`, `Runtime/Audio/SfxPlayer.cs`
- Tester :
  - `Tests/EditMode/MagazineLedgerTests.cs`, `ActionGestureTests.cs`, `MagazineNetTests.cs`
  - `Tests/PlayMode/FiringTests.cs`, `AudioTests.cs`, `MagazineCreativeNetworkTests.cs`

**Interfaces :**
- Produit :
  - `ActionRules.ByHand(id)` : vrai pour `Pistol` et `Shotgun`.
  - `ActionRules.CyclesByHand(WeaponId id)` : vrai pour `Shotgun` (manœuvre après chaque tir ; le verrou s'y ajoutera en E9).
  - `ActionRules.PumpDeadZone = 0.01f`.
  - `ChamberState.Spent` (bool).
  - `RackResult(bool ejectedLive, bool ejectedSpent, bool chambered)`, avec la propriété `EjectedSpent`.
  - Cartouches en main :
    - `MagazineLedger.ShellInHand(HandSide) : bool` ;
    - `int ShellHands` (bit 1 = gauche, bit 2 = droite) ;
    - `TakeShell(HandSide) : bool`, `LoadShell(ItemId weapon, HandSide) : bool`, `ReturnShell(HandSide) : bool`, `DropShell(HandSide) : bool`.
  - `Restore(mags, chambers, chestShells, shellHands)` : 4e paramètre ajouté.
  - `PlayerMagazines.ShellHands` : `NetworkVariable<byte>`, écrit par le serveur.
- Supprimé :
  - `MagazineLedger.QuickSwap` et `CanQuickSwap` ;
  - `PlayerMagazines.ServerQuickSwap` et `ServerCanQuickSwap` ;
  - dans `WeaponFiring` : `RequestReload`, `ReloadRpc`, `ServerReload`, `ServerTickReloads`, `ReloadFxRpc`, `AnyReloadStarted`, l'abonnement à `ReloadPressed` ;
  - dans `SfxPlayer` : `OnReload`.
  - `FireControl.BeginReload` et `ReloadSequence` restent (inutilisés) : à noter dans `docs/bugs-mineurs.md` pour une passe de nettoyage.

- [ ] **Étape 1 : écrire les tests EditMode** (dans `MagazineLedgerTests`, avec les assistants `New()` et `W()` existants)

```csharp
[Test] public void Shotgun_Shot_LeavesSpentCase_NoFeed()
{ var l = New(); var s = W(WeaponId.Shotgun);
  Assert.IsTrue(l.ConsumeShot(s)); var c = l.Chamber(s);
  Assert.IsFalse(c.Chambered); Assert.IsTrue(c.Spent); Assert.IsFalse(c.BoltLocked); Assert.AreEqual(7, c.TubeRounds);
  Assert.IsFalse(l.ConsumeShot(s), "second tir sans pomper refusé"); }
[Test] public void Rack_Shotgun_AfterShot_EjectsSpentAndFeeds()
{ var l = New(); var s = W(WeaponId.Shotgun); l.ConsumeShot(s);
  var r = l.Rack(s); Assert.IsTrue(r.EjectedSpent); Assert.IsFalse(r.EjectedLive); Assert.IsTrue(r.Chambered);
  Assert.IsFalse(l.Chamber(s).Spent); Assert.AreEqual(6, l.Chamber(s).TubeRounds); }
[Test] public void Rack_Shotgun_ChamberedLive_LosesOne()
{ var l = New(); var s = W(WeaponId.Shotgun);
  var r = l.Rack(s); Assert.IsTrue(r.EjectedLive); Assert.IsTrue(r.Chambered); Assert.AreEqual(6, l.Chamber(s).TubeRounds); }
[Test] public void Rack_Shotgun_EmptyTube_NeverLocksOpen()
{ var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 0, true); l.ConsumeShot(s);
  var r = l.Rack(s); Assert.IsFalse(r.Chambered); Assert.IsFalse(l.Chamber(s).BoltLocked); }
[Test] public void Rifle_Shot_StillAutoFeeds() // semi-auto inchangée
{ var l = New(); var r = W(WeaponId.Rifle); l.ConsumeShot(r); Assert.IsTrue(l.Chamber(r).Chambered); Assert.IsFalse(l.Chamber(r).Spent); }
[Test] public void TakeShell_Real_TakesFromChest_OnePerHand()
{ var l = New(); l.FillChest(); Assert.AreEqual(8, l.ChestShells);
  Assert.IsTrue(l.TakeShell(HandSide.Left)); Assert.AreEqual(7, l.ChestShells); Assert.IsTrue(l.ShellInHand(HandSide.Left));
  Assert.IsFalse(l.TakeShell(HandSide.Left), "une à la fois"); Assert.AreEqual(1, l.ShellHands); }
[Test] public void TakeShell_Refused_WhenChestEmptyOrHandHoldsMag() { /* ChestShells = 0 → faux ; main avec chargeur (TakeFromChest) → faux */ }
[Test] public void TakeShell_Creative_ChestUnchanged()
{ var l = New(GameMode.Creative); l.FillChest(); int n = l.ChestShells; Assert.IsTrue(l.TakeShell(HandSide.Left)); Assert.AreEqual(n, l.ChestShells); }
[Test] public void LoadShell_AddsToTube_HandEmpty()
{ var l = New(); l.FillChest(); var s = W(WeaponId.Shotgun); l.ForceState(s, 5, true); l.TakeShell(HandSide.Left);
  Assert.IsTrue(l.LoadShell(s, HandSide.Left)); Assert.AreEqual(6, l.Chamber(s).TubeRounds); Assert.IsFalse(l.ShellInHand(HandSide.Left)); }
[Test] public void LoadShell_TubeFull_StaysInHand()
{ var l = New(); l.FillChest(); var s = W(WeaponId.Shotgun); l.TakeShell(HandSide.Left);
  Assert.IsFalse(l.LoadShell(s, HandSide.Left)); Assert.IsTrue(l.ShellInHand(HandSide.Left)); }
[Test] public void LoadShell_Refused_ForMagWeaponOrNoShell() { /* fusil d'assaut → faux ; main vide → faux */ }
[Test] public void ReturnShell_BackToChest_DropShell_Lost()
{ var l = New(); l.FillChest(); l.TakeShell(HandSide.Left); l.TakeShell(HandSide.Right);
  Assert.IsTrue(l.ReturnShell(HandSide.Left)); Assert.AreEqual(7, l.ChestShells);
  Assert.IsTrue(l.DropShell(HandSide.Right)); Assert.AreEqual(7, l.ChestShells); Assert.AreEqual(0, l.ShellHands); }
```

  Dans les mêmes fichiers :
  - **À supprimer** : les quatre tests `QuickSwap_*`. Dans `ActionGestureTests.cs:21`, remplacer l'assertion par `Assert.IsTrue(ActionRules.ByHand(WeaponId.Shotgun))`, et ajouter `Assert.IsTrue(ActionRules.CyclesByHand(WeaponId.Shotgun)); Assert.IsFalse(ActionRules.CyclesByHand(WeaponId.Pistol));`.
  - **`MagazineNetTests`** : un aller-retour `ChamberNet.From(c).ToState()` doit garder `Spent = true`.
  - **Si `New(GameMode)` n'existe pas**, l'ajouter à côté de `New()`.

- [ ] **Étape 2 :** lancer `tools/run-tests.sh EditMode MagazineLedger`. Attendu : échec à la compilation (`TakeShell`, `Spent`, `EjectedSpent` inconnus).

- [ ] **Étape 3 : écrire le code du ledger**
  - `ConsumeShot` :
    - si `ActionRules.CyclesByHand(c.Model)` : `Chambered = false`, `Spent = true`, `BoltLocked = false`, sans `Feed` ;
    - sinon : comme aujourd'hui.
  - `Rack` :
    - `live = Chambered` et `spent = Spent` ;
    - puis `Spent = false` et `Chambered = false`, puis `Feed` ;
    - pour un tube, `BoltLocked = false`.
  - `LoadNew` remet `Spent = false`.
  - `TakeShell` :
    - refusé si `ShellInHand(hand)`, si `InHand(hand) != null`, ou en réel si `ChestShells == 0` ;
    - en réel, `ChestShells--`.
  - `LoadShell` : refusé si l'arme est inconnue, n'est pas à tube, si `TubeRounds >= TubeCapacity` ou si la main n'a pas de cartouche.
  - `ReturnShell` : en réel, `ChestShells++`.
  - `TakeFromChest` et `PickUp` refusent aussi une main qui tient une cartouche.

- [ ] **Étape 4 : écrire le code réseau et retirer B**
  - `ChamberNet` : `SpentBit = 4`.
  - `PlayerMagazines` :
    - publie `ShellHands` dans `ServerPublish` ;
    - abonne `OnShellsChanged` ;
    - passe `ShellHands.Value` à `Restore`.
  - Supprimer le chemin de B listé dans **Interfaces**, avec ses tests :
    - `FiringTests` : `Server_ShotgunReload_LoadsShellsAfterDelay`, `Server_EmptyShotgunReload_Rechambers`, ainsi que le test des lignes 255-265 qui appelle `RequestReload` ;
    - `AudioTests.Reload_Shotgun_PlaysShellInserts` ;
    - l'extension `ModelShortcuts.RequestReload` ;
    - les assertions `CanQuickSwap` de `MagazineCreativeNetworkTests`. Les retirer sans remplacement : c'était « B refusé ».
  - Si un test de `FiringTests` tire deux fois avec le fusil à pompe, il pompe désormais par `HostMags.ServerRack(item)` entre les deux tirs.

- [ ] **Étape 5 :** lancer `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : tout vert.

- [ ] **Étape 6 : commit**
  - Message : `feat(pompe): douille gardée en chambre, cartouches tenues en main, B retiré`.
  - Ajouter une ligne dans `docs/bugs-mineurs.md` : « `FireControl.BeginReload` et `ReloadSequence` ne servent plus ».

---

### Tâche 2 : modèle du fusil à pompe (pompe mobile, fenêtre de chargement)

**Fichiers :**
- Modifier : `Runtime/Weapons/WeaponView.cs`, `Editor/WeaponPrefabBuilder.cs`
- Tester : `Tests/EditMode/GeneratedAssetsTests.cs`

**Interfaces :**
- Produit :
  - `WeaponView.LoadingPort` (Transform) : fenêtre de chargement, `up` = sens d'entrée de la cartouche. Nul pour les autres armes.
  - Fusil à pompe :
    - `ActionMoving` = la pompe (maillage `Shotgun_Pump.asset`), au repos à l'origine, `ActionAxis = Vector3.back` ;
    - `BarrelZone` et `BarrelPoint` sont enfants de `ActionMoving` ;
    - `ActionZone` reste nul.

- [ ] **Étape 1 : écrire le test** `Shotgun_HasMovingPump_LoadingPort_NoActionZone`
  - `ActionMoving` non nul ;
  - `BarrelZone.transform.IsChildOf(ActionMoving)` et `BarrelPoint.IsChildOf(ActionMoving)` ;
  - `LoadingPort` non nul, sous la boîte de culasse : `localPosition.y < 0.035f`, et `0f < localPosition.z < 0.14f` ;
  - `ActionZone == null` ;
  - les trois autres armes ont `LoadingPort == null`.
- [ ] **Étape 2 :** lancer `tools/run-tests.sh EditMode GeneratedAssets`. Attendu : échec.
- [ ] **Étape 3 : construire la pompe**
  - Dans `WeaponPrefabBuilder.Shotgun`, le profil `pump` (tour à partir de z = 0,240) va dans un `MeshKit` à part, passé comme la glissière du pistolet (`slide`). Les barres d'action restent fixes.
  - Dans `Build`, pour `Shotgun` :
    - `v.ActionMoving = pumpKit.Build("Pump", …)`, `ActionAxis = Vector3.back` ;
    - zone du canon et `BarrelPoint` créés sous `v.ActionMoving`, aux mêmes coordonnées locales qu'avant (la pompe est à l'origine) ;
    - `v.LoadingPort = Point(root, "LoadingPort", new Vector3(0f, 0.030f, 0.090f))`, tourné pour que `up` regarde vers le haut (entrée par-dessous) ;
    - le point exact est à vérifier sur une capture.
- [ ] **Étape 4 : générer et vérifier**
  - Lancer `SceneBuilder.BuildAll`, puis remettre le bruit de génération (voir Global Constraints).
  - Lancer `tools/run-tests.sh EditMode`. Attendu : tout vert, y compris `GripFitTests`, car la poignée n'a pas bougé.
- [ ] **Étape 5 : capture et commit**
  - Capture avant/après du fusil à pompe (`VisualPreview`), pompe à 0 et à 8,5 cm, dans `.superpowers/shots/`.
  - Commit : `feat(pompe): pompe mobile et fenêtre de chargement du fusil à pompe`.

---

### Tâche 3 : la main du canon manœuvre la pompe

**Fichiers :**
- Créer : `Core/PumpTravel.cs`
- Modifier : `Runtime/Weapons/ActionGrip.cs`, `Runtime/Weapons/ActionAnimator.cs`, `Runtime/Fx/FxRules.cs`, `Runtime/Fx/FxManager.cs`, `Runtime/Weapons/PlayerMagazines.cs`
- Tester : `Tests/EditMode/ActionGestureTests.cs`, `Tests/PlayMode/PumpTests.cs` (nouveau, sur le modèle de `PistolSlideTests`), `Tests/EditMode/FxRulesTests.cs`

**Interfaces :**
- Consomme : `ActionRules.CyclesByHand`, `PumpDeadZone`, `RackResult.EjectedSpent` (T1) ; pompe `ActionMoving` et `BarrelZone` enfant (T2).
- Produit :
  - `PumpTravel.From(float referenceSpacing, float spacing, float baseTravel, float maxTravel) : float`. Formule : `clamp(baseTravel + max(0, (referenceSpacing − spacing) − PumpDeadZone), 0, maxTravel)`.
    - Les écarts sont mesurés le long de l'axe avant de l'arme, de la main de tir à la main du canon.
    - `baseTravel` est la course déjà là quand la main du canon saisit l'arme.
  - `FxRules.EjectsOnShot(WeaponId) : bool` : faux pour `CyclesByHand`.
  - `ActionGrip.PumpHand : HandSide?` : main qui tient la pompe, null sinon (tests).
  - `PlayerMagazines.RackEjected` est aussi levé pour une douille (`EjectedLive || EjectedSpent`).

- [ ] **Étape 1 : écrire les tests EditMode**

```csharp
[Test] public void PumpTravel_InsideDeadZone_IsZero() => Assert.AreEqual(0f, PumpTravel.From(0.40f, 0.392f, 0f, 0.085f));
[Test] public void PumpTravel_PullBack_MinusDeadZone() => Assert.AreEqual(0.05f, PumpTravel.From(0.40f, 0.34f, 0f, 0.085f), 1e-5f);
[Test] public void PumpTravel_ClampedAndKeepsBase()
{ Assert.AreEqual(0.085f, PumpTravel.From(0.40f, 0.20f, 0f, 0.085f)); Assert.AreEqual(0.03f, PumpTravel.From(0.40f, 0.40f, 0.03f, 0.085f), 1e-5f); }
[Test] public void FxRules_ShotgunEjectsOnPumpNotOnShot()
{ Assert.IsFalse(FxRules.EjectsOnShot(WeaponId.Shotgun)); Assert.IsTrue(FxRules.EjectsOnShot(WeaponId.Pistol)); }
```

- [ ] **Étape 2 :** lancer `tools/run-tests.sh EditMode ActionGesture`. Attendu : échec à la compilation.
- [ ] **Étape 3 : écrire `PumpTravel` et `FxRules.EjectsOnShot`.** Dans `FxManager.Shot`, n'appeler `EjectCasing` que si `FxRules.EjectsOnShot(id)`.
- [ ] **Étape 4 : écrire le test PlayMode `PumpTests`**
  - Mise en place : l'hôte tient le fusil à pompe (`Equip(shotgun, Right)`), main gauche sur `BarrelZone.bounds.center`, `GripPressed(Left)`. Il tient alors à deux mains.
  - Assistant `Pump(float d)` : la main gauche recule de `d` le long de `-view.forward` en 5 images, puis revient en 5 images.

```csharp
[UnityTest] public IEnumerator Pump_AfterShot_EjectsSpent_ChambersNext()
// tir (Firing.RequestFire) → Mirror.Chamber(s).Spent ; Pump(0.08f) → Chambered, !Spent, TubeRounds 6 ; FxManager.LastCasing changé au seuil
[UnityTest] public IEnumerator Pump_SecondPullWithoutPumping_DryFire()
// deux appuis de gâchette (Tick simulé comme FiringTests) sans pomper → 1 tir, AnyDryFire levé, TubeRounds 7
[UnityTest] public IEnumerator Pump_ShortPull_NoRack() // Pump(0.04f) : chambre inchangée, pas de douille
[UnityTest] public IEnumerator Pump_AimDrift_DoesNotOpen()
// main gauche ±8 mm le long de l'axe pendant 30 images : Travel(view) == 0, IsOpen faux
[UnityTest] public IEnumerator Pump_ReleasedMidStroke_StaysOpen_TriggerBlocked()
// recule 5 cm, GripReleased(Left) → la pompe reste à ~5 cm (±0,5 cm), IsOpen vrai, gâchette sans tir
[UnityTest] public IEnumerator Pump_WeaponHolsteredMidStroke_ReturnsAndRacks()
// après un tir, recule 7 cm puis arme lâchée/rangée → Chambered, !Spent
[UnityTest] public IEnumerator Pump_SeenByClient()
// course vue chez le client (ClientViewOfHostRig.Current.ActionMoving) ≈ celle de l'hôte, à ±5 mm
[UnityTest] public IEnumerator Pump_TwoHandAim_DirectionUnchanged()
// rotation de l'arme avant/après un recul de 6 cm le long de l'axe : écart < 1°
```

- [ ] **Étape 5 :** lancer `tools/run-tests.sh PlayMode PumpTests`. Attendu : échec (la pompe ne bouge pas).
- [ ] **Étape 6 : faire marcher la pompe dans `ActionGrip`**
  - Dans `Update`, chez le propriétaire, si l'arme en main est un `CyclesByHand` :
    - la pompe est active quand `Grip.Value.BarrelHand` et `GripHand` tiennent l'arme ;
    - à la prise de la main du canon, on mémorise l'écart de référence et la course de base ;
    - chaque image, `ActionStroke.Step(PumpTravel.From(…))`. On réutilise `Handle` : `Opened` éjecte et `Closed` envoie `RequestRack`.
  - Le son est `PumpRack` (au lieu de `SlideRelease`) pour `CyclesByHand`.
  - À l'ouverture : `FxManager.EjectRound(v, model)` si une cartouche est chambrée, ou `EjectCasing` (rendu public : `EjectSpent(view, id)`) si `Spent`.
  - **Main du canon lâchée** : la course est gardée (aucun ressort). Elle sert de base à la reprise.
  - **Arme qui quitte la main** : le ressort revient en `SpringSeconds`, comme pour le pistolet.
  - `TryGrab` (glissière attrapée) reste réservé aux armes qui ont une `ActionZone`.
- [ ] **Étape 7 : ajuster `ActionAnimator`**
  - `RecoilTravel` renvoie 0 pour `CyclesByHand` (la pompe ne recule pas au tir).
  - `OnRackEjected` chez les autres : `EjectSpent` ou `EjectRound`, selon un `bool spent` ajouté à l'événement `RackEjected(ItemId, bool spent)` et à `RackFxRpc`.
- [ ] **Étape 8 :** lancer `tools/run-tests.sh PlayMode`, puis `tools/run-tests.sh EditMode`. Attendu : tout vert, `PistolSlideTests` compris.
- [ ] **Étape 9 : commit** `feat(pompe): la main du canon manœuvre la pompe, douille éjectée au pompage`.

---

### Tâche 4 : réglages de la cartouchière et onglet « Équipement »

**Fichiers :**
- Modifier : `Core/SessionRules.cs`, `Core/BodyFit.cs`, `Core/TabletMenuModel.cs`, `Runtime/UI/MenuTablet.cs`
- Tester : `Tests/EditMode/SessionRulesTests.cs`, `TabletMenuModelTests.cs`, `Tests/PlayMode/MenuTabletTests.cs`

**Interfaces :**
- Produit :
  - `SettingId.BeltHeight`, `BeltSide`, `BeltReach`, ajoutés **après** `ThighReach`. Ils sont personnels (`IsPersonal` tient déjà par `>= LeftHanded`), et `SessionValues` gagne trois octets.
  - Valeurs des réglages :

    | Réglage | Libellé | Bornes | Défaut |
    |---|---|---|---|
    | `BeltHeight` | « Cartouchière : hauteur » | décalage 0-20, pas de 2 cm | 10 |
    | `BeltSide` | « Cartouchière : écart » | 10 à 30 cm | 18 |
    | `BeltReach` | « Cartouchière : sensibilité » | 3 à 15, ×2 cm | 6 (12 cm) |

  - `BodyFit.BeltRaise`, `BeltSide`, `BeltReach` (mètres).
  - `MenuPage.Equipement` (5e page, nom affiché « Équipement ») = `ThighHeight, ThighSide, ThighReach, BeltHeight, BeltSide, BeltReach`. `Joueur` garde `LeftHanded` et les trois réglages du plastron. `PageCount = 5`.
  - Onglets de `MenuTablet` : 5 onglets de 0,058 m au pas de 0,062 m, à partir de x = −0,148, police 0,085.

- [ ] **Étape 1 : écrire les tests**
  - `SessionRulesTests` : défauts → `BodyFit.Default.BeltSide == 0.18f`, `BeltReach == 0.12f`, `BeltRaise == 0f` ; bornes ; `Label(BeltReach) == "Cartouchière : sensibilité"` ; `Format(BeltReach, 6) == "12 cm"`.
  - `TabletMenuModelTests` : lignes des pages `Joueur` et `Equipement`, telles que listées dans **Interfaces**.
  - Dans `MenuTabletTests.cs:274`, le `Plus(ThighSide, …)` passe sur `MenuPage.Equipement`. Ajouter un test : `Plus(BeltSide, MenuPage.Equipement)` fait passer `holsters.Fit.BeltSide` au-dessus de 0,185.
- [ ] **Étape 2 :** lancer `tools/run-tests.sh EditMode SessionRules`. Attendu : échec.
- [ ] **Étape 3 : écrire le code.** `Meters` multiplie aussi `BeltReach` par 2. `IsOffset` inclut `BeltHeight`.
- [ ] **Étape 4 : vérifier**
  - Lancer `tools/run-tests.sh EditMode`, puis `PlayMode MenuTablet`. Attendu : vert.
  - Capture de la tablette sur l'onglet Équipement, pour vérifier que les cinq libellés tiennent.
- [ ] **Étape 5 : commit** `feat(menu): onglet Équipement — étui et cartouchière (hauteur, écart, sensibilité)`.

---

### Tâche 5 : place de la cartouchière et cartouches à l'hôte

**Fichiers :**
- Créer : `Core/BandolierLayout.cs`
- Modifier : `Runtime/Weapons/PlayerMagazines.cs`
- Tester : `Tests/EditMode/BandolierLayoutTests.cs` (nouveau), `Tests/PlayMode/ShellNetworkTests.cs` (nouveau)

**Interfaces :**
- Consomme : T1 (règles des cartouches) ; `BodyFit.Belt*` (T4).
- Produit :
  - `BandolierLayout.Capacity = 8`, `BandolierLayout.LoadReach = 0.04f`, `BandolierLayout.HipDrop = 0.75f` (sous les yeux, debout).
  - `BandolierLayout.Pose(Vector3 head, Quaternion bodyYaw, float eyeHeight, BodyFit fit) : Pose` :
    - centre de la bande : x = ∓`fit.BeltSide` (gauche pour un droitier), z = +0,05 ;
    - y = tête − `HolsterLayout.ThighDropAt` mis à l'échelle de `HipDrop` + `fit.BeltRaise` ;
    - rotation : cap du corps.
  - `BandolierLayout.InReach(Vector3 palm, Pose belt, BodyFit fit) : bool` : distance au centre ≤ `fit.BeltReach`.
  - `BandolierLayout.Shown(int chestShells, GameMode mode) : int` : vaut `Capacity` en créatif, `min(chestShells, Capacity)` en réel.
  - `PlayerMagazines` :
    - `RequestTakeShell(HandSide)`, `RequestLoadShell(ItemId weapon, HandSide)`, `RequestReleaseShell(HandSide, bool onBelt, Vector3 pos, Vector3 velocity)` ;
    - côté hôte : `ServerTakeShell`, `ServerLoadShell` (arme en main tenue par l'autre main, comme `WeaponInOtherHand`), `ServerReleaseShell` ;
    - `event Action<Vector3, Vector3> ShellDropped(pos, vel)`, levé chez tous par une RPC `ClientsAndHost`, pour l'effet de chute.

- [ ] **Étape 1 : écrire les tests EditMode** `BandolierLayoutTests`
  - droitier : bande à gauche (`local.x < 0`) ; gaucher : à droite ;
  - accroupi (`eyeHeight` 1,0) : la bande descend moins sous les yeux que debout ;
  - `InReach` vrai à 11 cm, faux à 13 cm (portée par défaut 12 cm) ;
  - `Shown(12, Real) == 8`, `Shown(3, Real) == 3`, `Shown(0, Creative) == 8`.
- [ ] **Étape 2 : écrire les tests PlayMode** `ShellNetworkTests` (hôte et un client, le client est le propriétaire)

```csharp
[UnityTest] public IEnumerator TakeShell_SeenByAll()            // client RequestTakeShell(Left) → miroir hôte et client : ShellInHand(Left), ChestShells 7
[UnityTest] public IEnumerator LoadShell_HeldShotgun_AddsToTube() // client tient la pompe main droite, tube 6 → RequestLoadShell → 7
[UnityTest] public IEnumerator LoadShell_ShotgunNotInOtherHand_Refused() // arme non tenue → refusé, cartouche gardée
[UnityTest] public IEnumerator ReleaseShell_OnBelt_Returns_Elsewhere_LostAndFxForAll() // ChestShells 8 puis 7 ; ShellDropped levé chez l'hôte et le client
```

- [ ] **Étape 3 :** lancer les deux filtres. Attendu : échec.
- [ ] **Étape 4 : écrire le code.** Les RPC suivent `TakeFromChestRpc` (contrôle de l'expéditeur), puis `ServerApply`.
- [ ] **Étape 5 :** lancer `tools/run-tests.sh EditMode`, puis `PlayMode`. Attendu : vert.
- [ ] **Étape 6 : commit** `feat(cartouchière): place sur la hanche, cartouches prises, chargées, rendues à l'hôte`.

---

### Tâche 6 : la cartouchière en jeu (prise, cartouche en main, entrée auto)

**Fichiers :**
- Créer : `Runtime/Weapons/ShellBandolier.cs`
- Modifier :
  - `Editor/WeaponPrefabBuilder.cs` : `BuildBandolier()` et `BuildShell()`, nouveaux maillages dans `AmmoMeshDir` ;
  - `Runtime/Net/PlayerPrefabFactory.cs`, `Runtime/Player/HandInteraction.cs`, `Editor/SceneBuilder.cs` (si les modèles y sont passés, comme pour `ChestRig`) ;
  - `Runtime/Weapons/ChestRig.cs`, `Runtime/Weapons/WeaponRig.cs` : une main qui tient une cartouche ne prend rien d'autre.
- Tester : `Tests/PlayMode/BandolierTests.cs` (nouveau), `Tests/EditMode/GeneratedAssetsTests.cs`, le test prefab↔fabrique existant

**Interfaces :**
- Consomme : T2 (`LoadingPort`), T5 (`BandolierLayout`, `Request*Shell`, `ShellDropped`), `HolsterRig.Fit`, `BodyYaw`, `EyeHeight`.
- Produit :
  - `ShellBandolier : NetworkBehaviour`, `[DefaultExecutionOrder(111)]`, avec les champs `GameObject Belt` (bande à 8 passants, enfants « Loop0..7 ») et `GameObject Shell`.
  - Méthodes :
    - `TryTake(HandSide, Vector3 palm) : bool` ;
    - `Release(HandSide, Vector3 velocity) : bool` ;
    - `Holds(HandSide) : bool` (miroir ou prise en attente) ;
    - `Transform BeltView` (tests).
  - Prise en attente : comme `ChestRig._pending`, `PendingTimeout = 0.5f`.
  - Inscription `GrabOrder.Shells` dans `HandInteraction`.

- [ ] **Étape 1 : écrire les tests PlayMode** `BandolierTests` (hôte propriétaire, joueur debout comme `PistolSlideTests.Stand`)

```csharp
[UnityTest] public IEnumerator Belt_OnLeftHip_RightWhenLeftHanded()       // BeltView à gauche de la tête (repère du corps) ; SetLeftHanded(true) → à droite
[UnityTest] public IEnumerator Belt_ShowsRemainingShells()                 // 8 passants pleins ; après une prise : 7
[UnityTest] public IEnumerator Grab_AtBelt_ShellInHand_ShownAtOnce()       // main gauche au centre de la bande, GripPressed → Holds(Left) dès l'image suivante
[UnityTest] public IEnumerator ShellNearLoadingPort_EntersTube()           // pompe tenue main droite, tube 6 ; main gauche (cartouche) à 3 cm du LoadingPort → tube 7, main vide, son ShellInsert
[UnityTest] public IEnumerator ShellNearLoadingPort_TubeFull_StaysInHand() // tube 7 → cartouche gardée, aucun son
[UnityTest] public IEnumerator EmptyHandNearLoadingPort_NothingHappens()   // main vide sous l'arme → tube inchangé
[UnityTest] public IEnumerator Release_NearBelt_Returns_Elsewhere_Lost()
[UnityTest] public IEnumerator ShellInHand_BlocksChestAndWeaponGrab()      // main avec cartouche sur une poche ou sur la poignée → ni chargeur ni arme pris, cartouche gardée
[UnityTest] public IEnumerator Creative_BeltAlwaysFull()
```

  - Dans `GeneratedAssetsTests` : le prefab Player a un `ShellBandolier` dont `Belt` et `Shell` ne sont pas nuls, et `Belt` a 8 enfants `Loop*`.
- [ ] **Étape 2 :** lancer `tools/run-tests.sh PlayMode BandolierTests`. Attendu : échec.
- [ ] **Étape 3 : écrire `ShellBandolier`**
  - `LateUpdate`, chez tous :
    - poser la bande (`BandolierLayout.Pose`) ;
    - allumer `Shown(ChestShells, mode)` passants ;
    - afficher une cartouche dans chaque main qui en tient une (miroir, ou prise en attente chez le propriétaire).
  - Chez le propriétaire, entrée auto : si la main tient une cartouche, que l'autre main tient le fusil à pompe (`GripHand` ou `BarrelHand`), que la distance au `LoadingPort` est ≤ 4 cm et que le tube n'est pas plein dans le miroir :
    - `RequestLoadShell` ;
    - la cartouche est cachée en attendant l'hôte ;
    - son `ShellInsert` et vibration.
  - `Release` :
    - à portée de la bande : `RequestReleaseShell(onBelt: true)` ;
    - sinon : `onBelt: false`, avec la vitesse de la paume.
  - `ShellDropped` : chute d'une douille de fusil à pompe, avec `FxManager.EjectSpent` à la position donnée, ou une variante `DropShell(pos, vel)` si la pose diffère trop.
- [ ] **Étape 4 : bloquer les autres prises pour une main qui tient une cartouche**
  - `ChestRig.TryTake`, `TryPickUp`, `MagWellHands.TryTakeOut` et `WeaponRig.TryGrabWeapon` refusent si `ShellBandolier.Holds(hand)`.
  - Pour l'arme : `HandInteraction` passe le contrôle, ou `WeaponRig` lit le composant.
- [ ] **Étape 5 : modèles et génération**
  - `BuildBandolier` : bande de cuir de 16 × 5 cm avec 8 passants. `BuildShell` : cartouche rouge à culot laiton, mêmes dimensions que `FxRules.CasingSize(Shell)`.
  - Les brancher dans `PlayerPrefabFactory`, puis lancer `SceneBuilder.BuildAll` et remettre le bruit de génération.
- [ ] **Étape 6 :** lancer `tools/run-tests.sh EditMode`, puis `PlayMode`. Attendu : tout vert.
- [ ] **Étape 7 : capture et commit**
  - Capture : joueur avec la cartouchière, et main tenant une cartouche sous la pompe.
  - Commit : `feat(cartouchière): prise à la hanche, cartouche en main vue par tous, entrée auto dans le tube`.

---

### Tâche 7 : fusion et vérification au casque

- [ ] **Étape 1 : relancer les suites complètes**
  - `tools/run-tests.sh EditMode` puis `PlayMode` : tout vert. Noter les nombres de tests.
- [ ] **Étape 2 : fusionner**
  - Avance rapide de `feat/proto-vr` puis de `master` sur `feat/pompe`, dans le dossier principal (`git merge --ff-only feat/pompe`). Pas de push.
  - Ajouter une ligne au journal du README.
- [ ] **Étape 3 : liste à vérifier au casque, à donner à l'utilisateur**
  1. Tirer, puis presser la gâchette : clic à vide.
  2. Pomper : la douille sort à droite, et le tir suivant part.
  3. Viser longtemps à deux mains : la pompe ne bouge pas.
  4. Pomper une cartouche non tirée : elle sort, et le compteur baisse de 1.
  5. Lâcher la pompe à mi-course : elle reste ouverte, et la gâchette ne fait rien.
  6. Cartouchière à la hanche gauche, bien placée. Régler la hauteur, l'écart et la sensibilité dans l'onglet Équipement.
  7. Prendre une cartouche et la passer sous l'arme : elle entre (son), le compteur monte.
  8. Lâcher une cartouche près de la cartouchière, puis ailleurs.
  9. Option gaucher : la cartouchière passe à droite.
  10. B ne fait plus rien.
- [ ] **Étape 4 : retours de l'utilisateur.** Les noter. Les bugs mineurs vont dans `docs/bugs-mineurs.md`.
