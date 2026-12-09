# Mécanismes d'armes : culasse, pompe, verrou (étape 5 bis + E5, E8, E9) — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Objectif :** chaque arme se manœuvre à la main.
- **Pistolet et fusil d'assaut** : on tire la culasse ou le levier d'au moins 4 cm, puis on relâche. La culasse recule à chaque tir et reste ouverte à vide ; la balle chambrée se voit dans la fenêtre d'éjection.
- **Fusil à pompe** : on charge les cartouches une par une depuis la cartouchière, puis on pompe après chaque tir.
- **Fusil de précision** : après chaque tir, on lève le verrou, on le tire, on le pousse, puis on le rabaisse.

**Architecture :**
- **Règles des munitions** dans `MagazineLedger`, à l'hôte (Core, utilisateur-a5) : `ConsumeShot` selon l'action, nouveau `Rack`, cartouches tenues en main.
- **Règles du geste** dans deux classes C# pures :
  - `ActionStroke` : culasse, levier, pompe ;
  - `BoltCycle` : lever, tirer, pousser, rabaisser.
- **Chez le propriétaire**, `ActionGrip` lit la main et pilote ces classes. À la fermeture, il envoie `RequestRack`, avec prédiction dans le miroir.
- **Chez tous les joueurs**, `ActionAnimator` déplace la pièce mobile : recul au tir, culasse ouverte à vide, position publiée pendant la manœuvre, balle visible dans la fenêtre.
- **Douilles et balles éjectées** : on réutilise l'éjection de l'étape 15 (`FxManager`, utilisateur-24).

**Tech :** Unity 6000.4.10f1, URP, NGO 2.14, XRI 3.7, OpenXR. Tests NUnit EditMode et PlayMode (`NetcodeIntegrationTest`).

**Dossier :**
- `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` :
  - §2 points 1 et 5, paragraphes « Fusil à pompe » et « Fusil de précision » ;
  - §5 : lignes `WeaponView`, `HandInteraction`, `Casing/FxManager`, `Audio` ;
  - §6 : E5, E8, E9 ; §7 ; Q4, Q6, Q7, Q16, Q17, Q20.
- `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` : points 12 ter et 12 quater.

**Branche :** `feat/mecanismes`, partie de `feat/munitions` = `e1a3d29`.

**Prérequis avant toute ligne de code :**
- **E2 T8 fusionnée** dans `feat/munitions`. On compte sur :
  - `FireControl.Tick(now, held, chambered)` ;
  - `PlayerMagazines.View`, `PredictShot`, `ServerApply`, `Mirror`, `Server`, `Changed`, `ResyncAmmoRpc`.
- Rebaser `feat/mecanismes` sur le dernier commit vert de `feat/munitions`. Si un nom diffère dans le code livré, c'est le code qui fait foi.

## Contraintes globales

- **Course minimale du levier ou de la culasse : 4 cm**, puis relâcher (§2 point 5).
- **Culasse ouverte à vide** (`BoltLocked`) et **recul visible à chaque tir**, pour les armes semi-automatiques (§2 point 1, Q4).
- **Armer avec une balle déjà chambrée l'éjecte : elle est perdue** (§2 point 5).
- **Rechargement tactique** : avec une balle chambrée, pas besoin d'armer (§2 point 5).
- **Fusil à pompe** : cartouches **une par une** dans le tube, depuis la cartouchière du plastron, puis **pompe après chaque tir** (Q6, 12 ter). Pas de cartouchière avant cette étape (Q16).
- **Fusil de précision** : après chaque tir, **lever, tirer (la douille sort), pousser, rabaisser** (Q7, 12 quater).
- Autres décisions de l'utilisateur :
  - deux armes en main : il faut d'abord en ranger ou en poser une pour manœuvrer (Q20). L'action ne se saisit qu'avec une main **libre**, sur l'arme tenue **par l'autre main** ;
  - sons provisoires (Q17). On réutilise `SoundId.SlideRelease`, `ChargingHandle`, `PumpRack`, `BoltOpen`, `BoltClose` et `ShellInsert`, qui existent déjà.
- L'hôte fait foi : le client envoie des intentions et prédit dans `PlayerMagazines.Mirror`.
- Core n'utilise ni Netcode ni MonoBehaviour.
- Règles du projet :
  - Prefabs et scène générés par code : `WeaponPrefabBuilder`, `SceneBuilder.BuildAll` en batch.
  - Après génération, remettre en état `ButtonRed.mat`, `MuzzleFlash.mat`, `LampLensOn.mat` et `RangeVolume.asset` s'ils n'ont été que renumérotés.
  - Fichiers C# en CRLF.
  - `TestNetwork.UseFreePort(m_NetworkManagers)` dans toute nouvelle `NetcodeIntegrationTest`.
  - Tests : `tools/run-tests.sh EditMode|PlayMode [filtre] > .superpowers/logs/em.txt`, Unity fermé.
  - Captures avant/après, avec la carte graphique.
  - Jamais de push.

## Coordination

- **utilisateur-a5** (chargeurs, E2 → E3 → E4) possède `MagazineLedger`, `MagazineState`, `MagazineNet` et `PlayerMagazines`. Les ajouts des tâches 1, 5 et 9 dans ces fichiers lui ont été soumis le 2026-12-07. Ce sont surtout des ajouts : `ActionKind`, `Spent`, `Rack`, les cartouches en main, `RequestRack`. Un seul comportement change : `QuickSwap` n'arme plus. **Attendre son accord avant la tâche 1.**
- **HandInteraction** : ordre des prises après ce plan et E3. Toute prise nouvelle (viseurs au sol, étape 11) se range dans cette chaîne :
  - `GripPressed` : menu des armes → **`_action.TryGrab`** (ce plan) → viseur monté → `_chest.TryTake` (E3) → arme → étui → arme au sol → `_chest.TryPickUp` (E3) → **`_shells.TryTake`** (ce plan, tâche 9) → douilles.
  - `GripReleased` : douilles → **`_action.Release`** → **`_shells.Release`** → viseur → `_chest.Release` → arme.
- **Cartouchière** : il n'y a pas de poche `Shell12` dans E3. La tâche 9 l'ajoute, placée au bout de la plaque d'E3. Si `ChestRig` n'est pas encore fusionné, on utilise une version provisoire : `BandolierLayout`, côté gauche de la poitrine, d'après la tête et le cap du corps, comme `HolsterLayout`.
- **Douilles** (étape 15, utilisateur-24) : `FxManager.EjectCasing` et le pool des douilles sont réutilisés. On ajoute la balle non tirée, qui est attrapable comme une douille.

## Review Focus

1. **Relâcher le levier avant 4 cm** : on voit la chambre, mais rien n'est éjecté et rien n'est chambré. Testé en tâche 2 (`ShortPull_NoOpenNoRack`) et en tâche 5 (`ShortPull_RoundCountUnchanged`).
2. **Armer avec une balle chambrée** : elle sort et elle est perdue ; le total baisse d'exactement une balle. Testé en tâche 1 (`Rack_Chambered_EjectsLiveAndFeeds`) et en tâche 5 (`Rack_WithChamberedRound_LosesOne`).
3. **Fusil à pompe ou de précision, deuxième appui sans manœuvrer** : pas de tir, un clic à vide. Testé en tâche 7 (`Bolt_SecondPullWithoutCycling_DryFire`) et en tâche 8 (`Pump_SecondPullWithoutPumping_DryFire`).
4. **Main de soutien près du viseur ou du garde-main** : la prise de l'action ne vise que le levier, à 3 cm. Le garde-main donne toujours la prise du canon, et le viseur monté reste attrapable hors de ces 3 cm. Testé en tâche 5 (`BarrelZone_StillTakesBarrel`, `MountedOptic_OutsideReach_StillGrabbed`).
5. **L'arme quitte la main en pleine manœuvre** (rangée, lâchée) :
   - culasse ou levier tirés au-delà de 4 cm : le ressort ramène la pièce et arme, comme un relâchement ;
   - en deçà : rien ne se passe ;
   - verrou ouvert : il reste ouvert, et l'arme ne tire pas tant qu'il n'est pas refermé.
   Testé en tâche 5 (`WeaponHolstered_MidPull_SpringsAndRacks`) et en tâche 7 (`BoltLeftOpen_CannotFire`).

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/Enums.cs`, `Core/WeaponSpec.cs`, `Core/WeaponCatalog.cs` | `ActionKind` et `WeaponSpec.Action`. |
| `Core/MagazineState.cs`, `Core/MagazineLedger.cs` | `ChamberState.Spent` ; `ConsumeShot` selon l'action ; `Rack` ; `QuickSwap` sans armement ; cartouches en main (tâche 9). |
| `Core/ActionStroke.cs` (nouveau) | Geste linéaire : culasse, levier, pompe. |
| `Core/BoltCycle.cs` (nouveau) | Geste du verrou en 4 temps. |
| `Core/ActionRules.cs` (nouveau) | Constantes de geste par arme (`ActionRules.For(WeaponId)`). |
| `Runtime/Net/MagazineNet.cs` | `ChamberNet` : `SpentBit = 4`. |
| `Runtime/Net/ActionNet.cs` (nouveau) | Position de l'action manœuvrée, écrite par le propriétaire, pour l'affichage chez les autres. |
| `Runtime/Weapons/WeaponView.cs`, `Editor/WeaponPrefabBuilder.cs` | Pièces mobiles séparées et repères : `ActionMoving`, `ActionHandle`, `EjectionPort`, `ChamberRound`, `LoadingPort`, `BoltPivot`. |
| `Runtime/Weapons/ActionAnimator.cs` (nouveau) | Pose de la pièce mobile chez tous ; balle dans la fenêtre. |
| `Runtime/Weapons/ActionGrip.cs` (nouveau) | Prise de l'action par la main libre, pompe par la main du canon ; envoie `RequestRack`. |
| `Runtime/Weapons/PlayerMagazines.cs` | `RequestRack`, `RackRpc`, `ServerRack`, `RackFxRpc` ; cartouches (tâche 9). |
| `Runtime/Weapons/WeaponFiring.cs` | Gâchette ignorée si l'action est ouverte. |
| `Runtime/Fx/FxManager.cs`, `Runtime/Fx/FxRules.cs` | Pas de douille au tir pour Pump et Bolt ; `EjectRound(view, id, live)` ; le port d'éjection est lu dans la vue. |
| `Runtime/Audio/SfxPlayer.cs` | Sons d'ouverture et de fermeture par arme. |
| `Runtime/Player/HandInteraction.cs` | Chaîne des prises (voir Coordination). |
| `Runtime/Weapons/ShellBandolier.cs`, `Core/BandolierLayout.cs` (nouveaux, tâche 9) | Cartouchière de 8 cartouches, cartouches prises et chargées une par une. |

---

### Tâche 1 : la chambre selon l'action (Core, avec utilisateur-a5)

**Fichiers :**
- Modifier :
  - `Assets/VRFPS/Core/Enums.cs`, `WeaponSpec.cs`, `WeaponCatalog.cs`
  - `Assets/VRFPS/Core/MagazineState.cs`, `MagazineLedger.cs`
  - `Assets/VRFPS/Runtime/Net/MagazineNet.cs`
- Tester : `Assets/VRFPS/Tests/EditMode/ActionLedgerTests.cs` (nouveau), `MagazineLedgerTests` (adapter `QuickSwap`)

**Interfaces :**
- Produit :
  - `public enum ActionKind : byte { SemiAuto, Pump, Bolt }` ; `WeaponSpec.Action`. Le constructeur prend `ActionKind action` après `FeedKind feed`. Pistolet et fusil d'assaut : `SemiAuto`. Fusil à pompe : `Pump`. Fusil de précision : `Bolt`.
  - `ChamberState.Spent` (bool) ; `ChamberNet` le publie avec `SpentBit = 4` (`From` et `ToState`).
  - `ConsumeShot(weapon)` :
    - `SemiAuto` : comme aujourd'hui ;
    - `Pump` et `Bolt` : `Chambered = false`, `Spent = true`, **pas de `Feed`**, `BoltLocked = false`.
  - `public readonly struct RackResult { public readonly bool EjectedLive, EjectedSpent, Chambered; }`.
  - `public RackResult Rack(ItemId weapon)` :
    - éjecte la balle chambrée (perdue) ou la douille ;
    - puis `Feed` ;
    - `BoltLocked` seulement pour `SemiAuto` à vide ;
    - arme inconnue : `default`.
  - `QuickSwap` n'appelle plus `Feed` (il faut armer à la main), sauf pour le tube tant que la tâche 9 n'est pas faite.

- [ ] **Étape 1 : écrire les tests**

```csharp
static (MagazineLedger l, ItemId w) Make(WeaponId m) { var ids = new ItemIdAllocator(); var l = new MagazineLedger(new AmmoSettings(), ids); var w = ids.Next(); l.EnsureWeapon(w, m); return (l, w); }

[Test] public void Catalog_Actions()
{ Assert.AreEqual(ActionKind.SemiAuto, WeaponCatalog.Get(WeaponId.Pistol).Action); Assert.AreEqual(ActionKind.SemiAuto, WeaponCatalog.Get(WeaponId.Rifle).Action);
  Assert.AreEqual(ActionKind.Pump, WeaponCatalog.Get(WeaponId.Shotgun).Action); Assert.AreEqual(ActionKind.Bolt, WeaponCatalog.Get(WeaponId.Sniper).Action); }
[Test] public void Bolt_Shot_LeavesSpentCase_NoFeed()
{ var (l, w) = Make(WeaponId.Sniper); int loaded = l.LoadedRounds(w);
  Assert.IsTrue(l.ConsumeShot(w)); var c = l.Chamber(w);
  Assert.IsFalse(c.Chambered); Assert.IsTrue(c.Spent); Assert.IsFalse(c.BoltLocked); Assert.AreEqual(loaded, l.LoadedRounds(w));
  Assert.IsFalse(l.ConsumeShot(w), "deuxième tir sans manœuvre refusé"); }
[Test] public void Rack_AfterBoltShot_EjectsSpentAndFeeds()
{ var (l, w) = Make(WeaponId.Sniper); l.ConsumeShot(w); int loaded = l.LoadedRounds(w);
  var r = l.Rack(w); Assert.IsTrue(r.EjectedSpent); Assert.IsFalse(r.EjectedLive); Assert.IsTrue(r.Chambered);
  Assert.IsFalse(l.Chamber(w).Spent); Assert.AreEqual(loaded - 1, l.LoadedRounds(w)); }
[Test] public void Rack_Chambered_EjectsLiveAndFeeds()
{ var (l, w) = Make(WeaponId.Rifle); int loaded = l.LoadedRounds(w);
  var r = l.Rack(w); Assert.IsTrue(r.EjectedLive); Assert.IsTrue(r.Chambered); Assert.AreEqual(loaded - 1, l.LoadedRounds(w), "une balle perdue"); }
[Test] public void Rack_EmptyMag_SemiAuto_LocksOpen()
{ var (l, w) = Make(WeaponId.Pistol); l.ForceState(w, 0, true);
  var r = l.Rack(w); Assert.IsTrue(r.EjectedLive); Assert.IsFalse(r.Chambered); Assert.IsTrue(l.Chamber(w).BoltLocked); }
[Test] public void Pump_Shot_ThenRack_FeedsFromTube()
{ var (l, w) = Make(WeaponId.Shotgun); int tube = l.LoadedRounds(w); l.ConsumeShot(w);
  Assert.AreEqual(tube, l.LoadedRounds(w)); l.Rack(w); Assert.AreEqual(tube - 1, l.LoadedRounds(w)); Assert.IsTrue(l.Chamber(w).Chambered); }
[Test] public void QuickSwap_FromLockedOpen_DoesNotChamber()
{ var (l, w) = Make(WeaponId.Rifle); l.ForceState(w, 0, false); l.FillChest();
  Assert.IsTrue(l.QuickSwap(w)); Assert.IsFalse(l.Chamber(w).Chambered, "il faut armer à la main"); Assert.AreEqual(30, l.LoadedRounds(w));
  l.Rack(w); Assert.IsTrue(l.Chamber(w).Chambered); Assert.AreEqual(29, l.LoadedRounds(w)); }
[Test] public void ChamberNet_RoundTrips_Spent()
{ var c = new ChamberState(new ItemId(3), WeaponId.Sniper) { Spent = true }; Assert.IsTrue(ChamberNet.From(c).ToState().Spent); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode ActionLedgerTests`. Attendu : la compilation échoue (`ActionKind`, `Rack`).
- [ ] **Étape 3 : implémenter** les changements listés dans Interfaces ; adapter les tests de `QuickSwap` qui supposaient l'armement automatique.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`. Attendu : 0 échec.
- [ ] **Étape 5 : commit** : `feat(mécanismes): chambre selon l'action, Rack, douille dans la chambre`

---

### Tâche 2 : règles du geste, `ActionStroke` et `BoltCycle` (Core pur)

**Fichiers :**
- Créer : `Assets/VRFPS/Core/ActionStroke.cs`, `Assets/VRFPS/Core/BoltCycle.cs`, `Assets/VRFPS/Core/ActionRules.cs`
- Tester : `Assets/VRFPS/Tests/EditMode/ActionGestureTests.cs`

**Interfaces :**
- Produit :
  - `public readonly struct ActionRule { float Threshold, MaxTravel, LiftDeg; }` et `ActionRules.For(WeaponId)` :

    | Arme | Seuil | Course max | Lever le verrou |
    |---|---|---|---|
    | Pistolet | 0,040 m | 0,045 m | — |
    | Fusil d'assaut | 0,040 m | 0,070 m | — |
    | Fusil à pompe | 0,060 m | 0,085 m | — |
    | Fusil de précision | 0,070 m | 0,090 m | 60° |

    Constantes communes : `ActionRules.HomeEpsilon = 0.005f`, `ActionRules.LockedDeg = 10f`, `ActionRules.GrabReach = 0.03f`.
  - `public enum ActionEvent : byte { None, Opened, Closed }`.
  - `public sealed class ActionStroke` :
    - `ActionStroke(ActionRule rule)` ;
    - `ActionEvent Step(float travel)` : `travel` est borné à `[0, MaxTravel]`. Renvoie `Opened` la première fois que le seuil est atteint dans un cycle, puis `Closed` au retour sous `HomeEpsilon` après `Opened`. Un retour sans `Opened` ne renvoie rien ;
    - `float Travel` ; `bool IsOpen => Travel > HomeEpsilon` ;
    - `bool PressCheck => IsOpen && !_opened` (chambre visible sans éjecter).
  - `public sealed class BoltCycle` :
    - `BoltCycle(ActionRule rule)` ;
    - `ActionEvent Step(float liftDeg, float travel)`, avec les règles suivantes :
      - on ne peut reculer que si le verrou est levé à `≥ LiftDeg − 5` ;
      - on ne peut rabaisser que si la course est `≤ HomeEpsilon` ;
      - `Opened` au seuil de course ;
      - `Closed` quand le verrou est rabaissé sous `LockedDeg` après `Opened` ;
    - `bool IsOpen => Lift > LockedDeg || Travel > HomeEpsilon` ; `float Lift`, `float Travel`.

- [ ] **Étape 1 : écrire les tests**

```csharp
[Test] public void ShortPull_NoOpenNoRack()
{ var s = new ActionStroke(ActionRules.For(WeaponId.Rifle));
  Assert.AreEqual(ActionEvent.None, s.Step(0.03f)); Assert.IsTrue(s.PressCheck);
  Assert.AreEqual(ActionEvent.None, s.Step(0f)); Assert.IsFalse(s.IsOpen); }
[Test] public void FullPull_OpensOnce_ThenClosesOnReturn()
{ var s = new ActionStroke(ActionRules.For(WeaponId.Pistol));
  Assert.AreEqual(ActionEvent.Opened, s.Step(0.041f)); Assert.AreEqual(ActionEvent.None, s.Step(0.045f));
  Assert.IsFalse(s.PressCheck); Assert.AreEqual(ActionEvent.None, s.Step(0.02f));
  Assert.AreEqual(ActionEvent.Closed, s.Step(0.004f)); Assert.AreEqual(ActionEvent.None, s.Step(0f)); }
[Test] public void Travel_ClampedToMax() { var s = new ActionStroke(ActionRules.For(WeaponId.Pistol)); s.Step(0.2f); Assert.AreEqual(0.045f, s.Travel, 1e-6f); }
[Test] public void Bolt_FullCycle()
{ var b = new BoltCycle(ActionRules.For(WeaponId.Sniper));
  Assert.AreEqual(ActionEvent.None, b.Step(0f, 0.05f)); Assert.AreEqual(0f, b.Travel, 1e-6f, "verrou baissé : il ne recule pas");
  b.Step(60f, 0f); Assert.AreEqual(ActionEvent.Opened, b.Step(60f, 0.075f));
  b.Step(60f, 0.03f); Assert.AreEqual(ActionEvent.None, b.Step(5f, 0.03f)); Assert.Greater(b.Lift, 10f, "pas rabaissé tant qu'il n'est pas poussé");
  b.Step(60f, 0f); Assert.AreEqual(ActionEvent.Closed, b.Step(5f, 0f)); Assert.IsFalse(b.IsOpen); }
[Test] public void Bolt_LiftOnly_ThenDown_NoRack()
{ var b = new BoltCycle(ActionRules.For(WeaponId.Sniper)); b.Step(60f, 0f); Assert.IsTrue(b.IsOpen);
  Assert.AreEqual(ActionEvent.None, b.Step(0f, 0f)); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode ActionGestureTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter** les trois classes.
- [ ] **Étape 4 : vérifier la réussite** avec la même commande. Attendu : 5 réussites.
- [ ] **Étape 5 : commit** : `feat(mécanismes): règles du geste (culasse, levier, pompe, verrou)`

---

### Tâche 3 : pièces mobiles des armes générées

**Fichiers :**
- Modifier :
  - `Assets/VRFPS/Runtime/Weapons/WeaponView.cs`
  - `Assets/VRFPS/Editor/WeaponPrefabBuilder.cs` : `Pistol`, `Rifle`, `Shotgun`, `Sniper` et `Build`
  - `Assets/VRFPS/Runtime/Fx/FxRules.cs` et `FxManager.cs` : le port d'éjection vient de `view.EjectionPort` quand il existe
- Tester : `Assets/VRFPS/Tests/EditMode/WeaponActionAssetsTests.cs`

**Interfaces :**
- Produit, dans `WeaponView` :
  - `public Transform ActionMoving` : pièce qui recule. Culasse du pistolet ; porte-culasse du fusil d'assaut, visible par la fenêtre ; garde-main mobile du fusil à pompe ; corps du verrou du fusil de précision.
  - `public Transform ActionHandle` : point de prise. Arrière de la culasse du pistolet ; poignée en T du levier du fusil d'assaut, derrière le rail ; boule du levier de verrou à droite pour le fusil de précision. Il n'y en a pas pour le fusil à pompe : la pompe se prend par le canon.
  - `public Vector3 ActionAxis` : direction du recul dans le repère de l'arme, normalisée (−Z).
  - `public Transform BoltPivot` : fusil de précision seulement ; axe de rotation = axe du canon.
  - `public Transform EjectionPort` : à la position de `FxRules.Ejection(id).Port` d'aujourd'hui.
  - `public GameObject ChamberRound` : cartouche dans la chambre, sous le port, inactive par défaut.
  - `public Transform LoadingPort` : fusil à pompe seulement, sous la boîte de culasse, devant le pontet.
  - Le levier en T du fusil d'assaut est un enfant séparé (`ChargingHandle`) qui recule avec la main. Le porte-culasse (`ActionMoving`) recule au tir et quand le levier le tire.
- Les maillages concernés sont **découpés** du maillage principal en enfants séparés : même silhouette, même palette.

- [ ] **Étape 0 : capture avant** : les 4 armes de profil droit, avec l'outil de capture des armes existant, ou en scène, comme pour les captures de l'étape 15.
- [ ] **Étape 1 : écrire les tests**

```csharp
[TestCase(WeaponId.Pistol)] [TestCase(WeaponId.Rifle)] [TestCase(WeaponId.Shotgun)] [TestCase(WeaponId.Sniper)]
public void Prefab_HasActionParts(WeaponId id)
{ var v = LoadPrefab(id);
  Assert.IsNotNull(v.ActionMoving); Assert.AreNotSame(v.transform, v.ActionMoving);
  Assert.Greater(v.ActionMoving.GetComponentsInChildren<MeshFilter>().Length, 0, "pièce mobile visible");
  Assert.AreEqual(1f, v.ActionAxis.magnitude, 1e-4f); Assert.Less(v.ActionAxis.z, -0.9f, "recule vers l'arrière");
  Assert.IsNotNull(v.EjectionPort); Assert.IsNotNull(v.ChamberRound); Assert.IsFalse(v.ChamberRound.activeSelf);
  Assert.AreEqual(id == WeaponId.Shotgun, v.ActionHandle == null);
  Assert.AreEqual(id == WeaponId.Shotgun, v.LoadingPort != null);
  Assert.AreEqual(id == WeaponId.Sniper, v.BoltPivot != null); }
[TestCase(WeaponId.Pistol)] [TestCase(WeaponId.Rifle)] [TestCase(WeaponId.Shotgun)] [TestCase(WeaponId.Sniper)]
public void EjectionPort_MatchesFxRules(WeaponId id)
{ var v = LoadPrefab(id); Assert.Less(Vector3.Distance(FxRules.Ejection(id).Port, v.transform.InverseTransformPoint(v.EjectionPort.position)), 0.002f); }
[Test] public void ActionHandle_NotInsideBarrelZone()
{ foreach (WeaponId id in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper })
  { var v = LoadPrefab(id); Assert.Greater(WeaponView.SurfaceDistance(v.BarrelZone, v.ActionHandle.position), ActionRules.GrabReach, id + " : levier hors zone du canon"); } }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode WeaponActionAssetsTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter.** Découper les pièces, poser les repères, puis lancer `WeaponPrefabBuilder` et `SceneBuilder.BuildAll` en batch. Remettre en état les matériaux et `RangeVolume.asset`.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec ; les tests de prise et de visée (`FreeGripTests`, `WeaponPoseTests`, `SightsTests`) sont inchangés.
- [ ] **Étape 5 : capture après** : même cadrage, plus culasse ouverte (la pièce mobile à course max, posée à la main en éditeur pour la capture).
- [ ] **Étape 6 : commit** : `feat(mécanismes): pièces mobiles et repères des armes générées`

---

### Tâche 4 : la pièce mobile vue par tous (`ActionAnimator`, `ActionNet`)

**Fichiers :**
- Créer : `Assets/VRFPS/Runtime/Weapons/ActionAnimator.cs`, `Assets/VRFPS/Runtime/Net/ActionNet.cs`
- Modifier :
  - la fabrique du joueur (`PlayerPrefabFactory.Populate` et le builder du prefab) : `+ ActionAnimator`
  - `FxManager.Shot` : pas de douille au tir si `Action != SemiAuto`
- Tester : `Assets/VRFPS/Tests/PlayMode/ActionAnimatorTests.cs` (`NetcodeIntegrationTest`, hôte + 1 client)

**Interfaces :**
- Consomme :
  - `WeaponView.ActionMoving`, `ActionAxis`, `BoltPivot`, `ChamberRound` (tâche 3) ;
  - `PlayerMagazines.Chambers` ; `ChamberNet.BoltLocked`, `Chambered`, `Spent` ;
  - `WeaponFiring.AnyShot` ;
  - `ActionRules` (tâche 2).
- Produit :
  - `public struct ActionNet : INetworkSerializable, IEquatable<ActionNet> { ItemId Weapon; byte TravelMm; byte LiftDeg; }`. Valeur « rien » : `Weapon = ItemId.None`.
  - `ActionAnimator : NetworkBehaviour` :
    - `public readonly NetworkVariable<ActionNet> Manual` : écrite par le propriétaire ;
    - `public void SetManual(ItemId weapon, float travel, float liftDeg)`, chez le propriétaire ;
    - `public static float RecoilTravel(WeaponId id, float sinceShot)` : 0 → `MaxTravel` en 0,02 s, puis retour à 0 en 0,04 s ; `SemiAuto` seulement, 0 sinon.
  - Pose de `ActionMoving` pour chaque arme affichée :
    - `Manual` si elle porte sur cette arme ;
    - sinon `MaxTravel` si `BoltLocked` ;
    - sinon `RecoilTravel` ;
    - rotation de `BoltPivot` = `LiftDeg` autour de l'axe du canon.
  - `ChamberRound.activeSelf = Chambered && travel ≥ 0,005 m && travel < Threshold`, ou verrou levé avec une course sous le seuil. La chambre est visible pendant la vérification, comme une « vérification au doigt ».

- [ ] **Étape 1 : écrire les tests**

```csharp
[Test] public void Recoil_BackThenHome()
{ Assert.AreEqual(0.045f, ActionAnimator.RecoilTravel(WeaponId.Pistol, 0.02f), 1e-4f);
  Assert.AreEqual(0f, ActionAnimator.RecoilTravel(WeaponId.Pistol, 0.07f), 1e-4f);
  Assert.AreEqual(0f, ActionAnimator.RecoilTravel(WeaponId.Sniper, 0.02f), "verrou : pas de recul automatique"); }
[UnityTest] public IEnumerator Shot_SlideMovesBack_OnBothMachines()          { /* tir hôte ; dans les 0,03 s, ActionMoving recule de > 3 cm chez l'hôte et chez le client ; à 0,1 s, retour à la pose de repos (< 1 mm) */ }
[UnityTest] public IEnumerator EmptyMag_StaysOpen_OnBothMachines()           { /* ServerForceState(Pistol, 0, true) ; tir ; après 0,2 s : course = MaxTravel des deux côtés */ }
[UnityTest] public IEnumerator Manual_PublishedToOthers()                   { /* propriétaire SetManual(item, 0.03f, 0) ; client : course 0,03 ± 0,002 */ }
[UnityTest] public IEnumerator PressCheck_ShowsChamberedRound_Only()
{ /* SetManual(item, 0.02f, 0) avec balle chambrée → ChamberRound actif ; ForceState(…, chambered: false) → inactif ; SetManual(0.045f) → inactif (éjectée) */ }
[UnityTest] public IEnumerator BoltShot_NoCasingAtShot()                    { /* tir du fusil de précision : FxManager.LastCasing inchangé */ }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode ActionAnimatorTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh PlayMode`. Attendu : 0 échec ; `FxTests` et `CasingGrabTests` restent verts pour le pistolet et le fusil d'assaut.
- [ ] **Étape 5 : commit** : `feat(mécanismes): culasse qui recule au tir et reste ouverte à vide, vue par tous`

---

### Tâche 5 : armer à la main (E5) — prise, armement, éjection

**Fichiers :**
- Créer : `Assets/VRFPS/Runtime/Weapons/ActionGrip.cs`
- Modifier :
  - `Assets/VRFPS/Runtime/Weapons/PlayerMagazines.cs` : `RequestRack`, `RackRpc`, `ServerRack`, `RackFxRpc`
  - `Assets/VRFPS/Runtime/Player/HandInteraction.cs` : chaîne des prises (voir Coordination)
  - `Assets/VRFPS/Runtime/Weapons/WeaponFiring.cs` : gâchette ignorée si `_action.IsOpen(item)`
  - `Assets/VRFPS/Runtime/Fx/FxManager.cs` : `EjectRound(WeaponView view, WeaponId id, bool live)`. Pool des douilles ; une cartouche entière si `live` (pointe visible) ; attrapable comme une douille.
  - `Assets/VRFPS/Runtime/Audio/SfxPlayer.cs`
  - la fabrique du joueur : `+ ActionGrip`
- Tester : `Assets/VRFPS/Tests/PlayMode/ActionGripTests.cs` (`NetcodeIntegrationTest`, hôte + 1 client)

**Interfaces :**
- Consomme : tâches 1 à 4 ; `PlayerLoadout.GripModel`, `InHandItem` ; `WeaponRig.Current` ; `PlayerAvatar.Hand`.
- Produit :
  - `ActionGrip : NetworkBehaviour`, chez le propriétaire :
    - `public bool TryGrab(HandSide hand, Vector3 palm)`. Vrai seulement si :
      - la main ne tient rien (`PartOf(hand) == GripPart.None`) ;
      - l'autre main tient la poignée d'une arme dont `ActionHandle` existe ;
      - `Vector3.Distance(palm, ActionHandle.position) ≤ ActionRules.GrabReach`.
    - `public bool Release(HandSide hand)`.
    - `public bool IsOpen(ItemId weapon)`.
    - `Update` :
      - `travel = Vector3.Dot(palm − palmAtGrab, view.transform.TransformDirection(ActionAxis))` ;
      - le résultat passe par `ActionStroke.Step`, puis `ActionAnimator.SetManual`.
  - Quand on relâche, ou quand l'arme quitte la main : `travel` revient à 0 en 0,05 s (ressort), en passant par `Step`. Donc `Closed` si `Opened` a eu lieu.
  - **À `Opened`** :
    - `FxManager.EjectRound(view, id, live: Mirror.Chamber(w).Chambered)` si la chambre est pleine, `EjectCasing` si `Spent` ;
    - `Sfx` d'ouverture (`ChargingHandle` pour le fusil d'assaut, `SlideRelease` en sourdine pour le pistolet) ;
    - `Haptics.Pulse(hand, 0.4f, 0.03f)`.
  - **À `Closed`** :
    - `PlayerMagazines.RequestRack(item)` : prédiction `Mirror.Rack`, puis `RackRpc` ;
    - son de fermeture (`SlideRelease` ou `ChargingHandle`) ;
    - vibration dans les deux mains.
  - `PlayerMagazines` :
    - `public void RequestRack(ItemId weapon)` ;
    - `[Rpc(SendTo.Server)] RackRpc(ulong weapon)` → `ServerApply(l => { l.Rack(w); return true; })`. Seule l'arme d'un propriétaire **en main** est acceptée ; sinon `ResyncAmmoRpc` ;
    - `RackFxRpc(SendTo.NotOwner, weapon, live, spent)` : éjection jouée chez les autres.
  - `WeaponFiring`, chez le propriétaire : si `_action && _action.IsOpen(item)`, alors `held = false` avant `Tick`, et pas de clic à vide.

- [ ] **Étape 1 : écrire les tests**

Montage commun :
- `Stand()` ; fusil d'assaut tenu à la poignée par la main droite ;
- main gauche posée sur `ActionHandle`, puis `Hands.GripPressed(Left)` ;
- `Pull(d)` : la main gauche recule de `d` le long de l'axe, sur quelques images ;
- `Mags.View(item)` lu côté hôte.

```csharp
[UnityTest] public IEnumerator LockedOpen_Swap_ThenRack_Chambers()
{ Mags.ServerForceState(item, 0, false); yield return Frames(2); /* B : échange provisoire */
  Assert.AreEqual(new AmmoState(30, false, Reserve), Mags.View(item), "pas d'armement auto");
  yield return Pull(0.045f); Hands.GripReleased(HandSide.Left); yield return Frames(6);
  Assert.AreEqual(new AmmoState(29, true, Reserve), Mags.View(item)); }
[UnityTest] public IEnumerator ShortPull_RoundCountUnchanged()   { var v = Mags.View(item); yield return Pull(0.03f); Hands.GripReleased(HandSide.Left); yield return Frames(6); Assert.AreEqual(v, Mags.View(item)); }
[UnityTest] public IEnumerator Rack_WithChamberedRound_LosesOne()
{ var v = Mags.View(item); int casings = CasingCount(); yield return Pull(0.045f); Hands.GripReleased(HandSide.Left); yield return Frames(6);
  Assert.AreEqual(v.Magazine - 1, Mags.View(item).Magazine); Assert.IsTrue(Mags.View(item).Chambered); Assert.AreEqual(casings + 1, CasingCount(), "cartouche éjectée"); }
[UnityTest] public IEnumerator Pistol_Slide_SameGesture()          { /* pistolet, prise sur l'arrière de la culasse, Pull(0.042f) → armé */ }
[UnityTest] public IEnumerator HeldOpen_TriggerDoesNothing()       { /* Pull(0.02f) maintenu ; gâchette (TriggerOverride) → 0 AnyShot, 0 AnyDryFire */ }
[UnityTest] public IEnumerator BarrelZone_StillTakesBarrel()       { /* main gauche sur BarrelPoint → GripModel.BarrelHand == Left ; ActionGrip ne tient rien */ }
[UnityTest] public IEnumerator MountedOptic_OutsideReach_StillGrabbed() { /* point rouge monté, main sur le viseur à > 3 cm du levier → le viseur est pris */ }
[UnityTest] public IEnumerator WeaponHolstered_MidPull_SpringsAndRacks()
{ yield return Pull(0.045f); /* ranger le fusil d'assaut dans le dos */ yield return Frames(8); Assert.AreEqual(v.Magazine - 1, Mags.View(item).Magazine); }
[UnityTest] public IEnumerator Client_SeesRackEjection()           { /* le client compte une éjection de plus (RackFxRpc) */ }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode ActionGripTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter** ; ajouter, s'il n'existe pas déjà, le point d'essai ( `public Func<HandSide,bool> TriggerOverride` dans `WeaponFiring`, `null` en jeu).
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec.
- [ ] **Étape 5 : commit** : `feat(mécanismes): armer la culasse à la main (E5)`

---

### Tâche 6 : vérification d'E5 dans le casque (point d'étape)

- [ ] Fusil d'assaut, puis pistolet :
  1. La culasse recule à chaque tir et reste ouverte à vide.
  2. B (échange provisoire) : `30` sans `+1` ; armer d'au moins 4 cm et relâcher : `29+1`.
  3. Tirer de 2 cm : la balle se voit dans la fenêtre ; relâcher : rien ne change.
  4. Armer avec une balle chambrée : elle sort et on peut l'attraper ; le compteur perd une balle.
  5. Main de soutien sur le garde-main : prise du canon normale ; le point rouge s'attrape toujours.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md`.
- [ ] **Commit** : `docs: journal E5 culasse`

---

### Tâche 7 : fusil de précision à verrou (E9)

**Fichiers :**
- Modifier :
  - `Assets/VRFPS/Runtime/Weapons/ActionGrip.cs` : `BoltCycle` pour `ActionKind.Bolt`
  - `Assets/VRFPS/Runtime/Audio/SfxPlayer.cs` : `BoltOpen` quand le verrou se lève, `BoltClose` quand il se rabaisse
- Tester : `Assets/VRFPS/Tests/PlayMode/BoltActionTests.cs`

**Interfaces :**
- Consomme : `BoltCycle` (tâche 2), `WeaponView.BoltPivot` et `ActionHandle` (tâche 3), `ActionAnimator.SetManual` (tâche 4), `RequestRack` (tâche 5).
- Produit :
  - pour le fusil de précision, la main sur la boule du levier donne `liftDeg`. C'est l'angle, autour de l'axe du canon (`BoltPivot.forward`), entre la position de repos du levier et la paume projetée sur le plan perpendiculaire à l'axe, borné à `[0, LiftDeg + 10]` ;
  - `travel` comme en tâche 5 ;
  - `Opened` : éjection de la douille (`Spent`) ou de la cartouche ;
  - `Closed` : `RequestRack` ;
  - au relâchement, le verrou **reste là où il est** (pas de ressort).

- [ ] **Étape 1 : écrire les tests** (aides `Lift(deg)` et `Pull(d)` sur la main gauche)

```csharp
[UnityTest] public IEnumerator Bolt_ShotThenFullCycle_ChambersNext()
{ /* tir → View (4, false, …) */ yield return Lift(60f); yield return Pull(0.075f); yield return Pull(0f); yield return Lift(0f); yield return Frames(4);
  Assert.AreEqual(new AmmoState(3, true, Reserve), Mags.View(item)); Assert.AreEqual(casings + 1, CasingCount()); }
[UnityTest] public IEnumerator Bolt_SecondPullWithoutCycling_DryFire()   { /* deux appuis → 1 AnyShot, 1 AnyDryFire */ }
[UnityTest] public IEnumerator BoltLeftOpen_CannotFire()               { /* Lift(60), Release, gâchette → 0 tir ; ranger puis ressortir : toujours ouvert, toujours 0 tir */ }
[UnityTest] public IEnumerator Bolt_PullWithoutLifting_DoesNothing()   { /* Pull(0.08) sans lever → View inchangée, Travel 0 */ }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode BoltActionTests`.
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh PlayMode`. Attendu : 0 échec.
- [ ] **Étape 5 : capture** du fusil de précision, verrou levé et tiré.
- [ ] **Étape 6 : commit** : `feat(mécanismes): fusil de précision à verrou (E9)`

---

### Tâche 8 : pompe du fusil à pompe (E8, partie 1)

**Fichiers :**
- Modifier :
  - `Assets/VRFPS/Runtime/Weapons/ActionGrip.cs` (pompe par la main du canon)
  - `Assets/VRFPS/Runtime/Weapons/WeaponRig.cs` (`public float BarrelSlide` : décalage de la prise du canon le long de l'axe, lu par la pose de la main du canon)
- Tester : `Assets/VRFPS/Tests/PlayMode/PumpActionTests.cs`

**Interfaces :**
- Consomme : `ActionStroke` (règle du fusil à pompe) ; `GripModel.BarrelHand` ; `WeaponView.ActionMoving`.
- Produit, pour une arme `Pump` tenue à deux mains :
  - `travel = clamp(Dot(barrelPalm − barrelPalmAtGrab, axeRecul), 0, MaxTravel)` ;
  - `WeaponRig.BarrelSlide = travel` : la main reste sur le garde-main, qui coulisse ;
  - **l'orientation de l'arme ignore ce décalage** : `TwoHandAim` lit la prise du canon *au repos* ;
  - `Opened` : douille éjectée et son `PumpRack` ;
  - `Closed` : `RequestRack`.

- [ ] **Étape 1 : écrire les tests**

```csharp
[UnityTest] public IEnumerator Pump_ShotThenPump_ChambersNext()
{ /* tir → (7, false, …) */ yield return PumpStroke(0.07f); Assert.AreEqual(new AmmoState(6, true, Shells), Mags.View(item)); Assert.AreEqual(casings + 1, CasingCount()); }
[UnityTest] public IEnumerator Pump_SecondPullWithoutPumping_DryFire()   { /* 1 AnyShot, 1 AnyDryFire */ }
[UnityTest] public IEnumerator Pump_ShortStroke_NoRack()                 { yield return PumpStroke(0.04f); /* View inchangée */ }
[UnityTest] public IEnumerator Pump_StrokeKeepsAim()
{ var before = Rig.Current.Muzzle.forward; yield return PumpStroke(0.085f, hold: true);
  Assert.Less(Vector3.Angle(before, Rig.Current.Muzzle.forward), 1f, "pomper ne dévie pas la visée"); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode PumpActionTests`.
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh PlayMode`. Attendu : 0 échec ; `WeaponPoseTests` et `FreeGripTests` inchangés.
- [ ] **Étape 5 : commit** : `feat(mécanismes): pompe à manœuvrer après chaque tir (E8)`

---

### Tâche 9 : cartouchière et chargement cartouche par cartouche (E8, partie 2)

**Fichiers :**
- Créer :
  - `Assets/VRFPS/Core/BandolierLayout.cs`
  - `Assets/VRFPS/Runtime/Weapons/ShellBandolier.cs`
- Modifier :
  - `Core/MagazineLedger.cs` : `TakeShell`, `LoadShell`, `ReturnShell`, `HandShells` ; `QuickSwap` refusé pour le tube
  - `Runtime/Weapons/PlayerMagazines.cs` : `NetworkVariable<byte> HandShells`, RPC par main
  - `Runtime/Player/HandInteraction.cs`
  - `Editor/` : prefab du joueur et maillage de la boucle
- Tester :
  - `Assets/VRFPS/Tests/EditMode/ShellLedgerTests.cs`
  - `Assets/VRFPS/Tests/PlayMode/ShellLoadingTests.cs`

**Interfaces :**
- Produit, dans `MagazineLedger` (accord de utilisateur-a5) :
  - `public bool HasShell(HandSide hand)` ;
  - `public bool TakeShell(HandSide hand)` : refusé si la main en tient déjà une, ou si `ChestShells == 0` en réel. `ChestShells--` sauf en créatif ;
  - `public bool LoadShell(ItemId weapon, HandSide hand)` : la main doit tenir une cartouche, l'arme doit être `TubeShells` et `TubeRounds < MagazineSize`. Alors `TubeRounds++` et la cartouche quitte la main ;
  - `public void ReturnShell(HandSide hand)` : la cartouche retourne à la cartouchière (`ChestShells++` en réel) ;
  - `public byte HandShells` (bit `1 << (int)hand`), recopié par `Restore`.
- `public static class BandolierLayout` (provisoire si E3 n'est pas fusionné) :
  - `Pose Anchor(Pose head, float bodyYaw)` : côté gauche de la poitrine, 0,28 m sous les yeux, 0,10 m à gauche, 0,12 m devant ;
  - `int LoopAt(Pose anchor, Vector3 palm)` : boucle la plus proche à moins de 0,04 m, sinon −1 ;
  - 8 boucles espacées de 0,022 m.
- Une fois E3 fusionné, `ShellBandolier` se place au bout de la rangée de `ChestRig`. Ce changement d'une ligne est à faire avec utilisateur-a5.
- `ShellBandolier : NetworkBehaviour` :
  - dessine `min(ChestShells, 8)` cartouches chez tous (8 en créatif), et la cartouche tenue dans la main de chaque joueur (d'après `HandShells`) ;
  - `bool TryTake(HandSide hand, Vector3 palm)` : main libre et boucle visée ;
  - `bool Release(HandSide hand, Vector3 palm)` : à moins de 0,04 m de `LoadingPort` d'un fusil à pompe tenu par l'autre main, c'est un `LoadShellRpc`, avec le son `ShellInsert` ; sinon `ReturnShellRpc` ;
  - `const float InsertReach = 0.04f`.

- [ ] **Étape 1 : écrire les tests**

```csharp
// EditMode
[Test] public void TakeShell_Real_DecrementsChest_OnePerHand()
{ var (l, w) = Make(WeaponId.Shotgun); l.FillChest(); int s = l.ChestShells;
  Assert.IsTrue(l.TakeShell(HandSide.Left)); Assert.AreEqual(s - 1, l.ChestShells); Assert.IsFalse(l.TakeShell(HandSide.Left)); }
[Test] public void LoadShell_FillsTubeOneByOne_RefusedWhenFull()
{ var (l, w) = Make(WeaponId.Shotgun); l.FillChest(); l.ForceState(w, 6, true);
  l.TakeShell(HandSide.Left); Assert.IsTrue(l.LoadShell(w, HandSide.Left)); Assert.AreEqual(7, l.LoadedRounds(w)); Assert.IsFalse(l.HasShell(HandSide.Left));
  l.TakeShell(HandSide.Left); Assert.IsTrue(l.LoadShell(w, HandSide.Left));
  l.TakeShell(HandSide.Left); Assert.IsFalse(l.LoadShell(w, HandSide.Left), "tube plein"); }
[Test] public void ReturnShell_GoesBackToBandolier() { /* ChestShells revient à sa valeur */ }
[Test] public void Creative_TakeShell_Infinite()      { /* Mode = Creative, ChestShells = 0 → TakeShell vrai, ChestShells inchangé */ }
[Test] public void QuickSwap_Tube_Refused()          { /* fusil à pompe : CanQuickSwap faux */ }

// PlayMode (hôte + 1 client)
[UnityTest] public IEnumerator Bandolier_ShowsShells_OnBothMachines()  { /* 8 cartouches visibles chez l'hôte et chez le client */ }
[UnityTest] public IEnumerator TakeShell_InsertAtPort_LoadsTube()
{ /* fusil à pompe tenu (main droite) ; main gauche sur une boucle, GripPressed ; main sur LoadingPort, GripReleased */
  Assert.AreEqual(tube + 1, Mags.View(item).Magazine); Assert.AreEqual(shells - 1, Mags.View(item).Reserve); }
[UnityTest] public IEnumerator ReleaseAwayFromPort_ShellReturns()      { /* Reserve inchangée, rien dans la main */ }
[UnityTest] public IEnumerator Client_SeesShellInOwnersHand()          { /* client : une cartouche affichée dans la main gauche de l'hôte */ }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode ShellLedgerTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter** ; régénérer le prefab du joueur.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec.
- [ ] **Étape 5 : capture avant/après** : buste du joueur avec la cartouchière, vue à la 3ᵉ personne (comme les captures d'étuis).
- [ ] **Étape 6 : commit** : `feat(mécanismes): cartouchière et cartouches une par une (E8)`

---

### Tâche 10 : vérification dans le casque, et journal

- [ ] Fusil de précision :
  1. Tir, puis lever, tirer (la douille sort), pousser, rabaisser : `3+1`.
  2. Deuxième appui sans manœuvre : clic à vide.
  3. Verrou laissé ouvert : pas de tir.
- [ ] Fusil à pompe :
  1. Tir, puis pomper : douille éjectée et une cartouche chambrée.
  2. La visée ne bouge pas en pompant.
  3. Cartouches prises une par une à la cartouchière et poussées dans la fenêtre de chargement jusqu'à tube plein.
  4. Une cartouche lâchée ailleurs retourne à la cartouchière.
- [ ] 2ᵉ joueur simulé : il voit les culasses, le verrou, la pompe, les éjections et la cartouche en main.
- [ ] Réglages des seuils au casque : si 4 cm ou 60° sont trop durs ou trop mous, noter les valeurs dans `ActionRules` et dans le journal.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md` (« Mécanismes E5, E8, E9 faits », avec le commit).
- [ ] **Commit** : `docs: journal mécanismes culasse, pompe, verrou`
