# Deux armes en main : plan de code

> **Remplacé** par `2026-12-09-une-arme-par-main.md` (réserve et menus X/Y supprimés depuis, décisions du 2026-12-09).

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** tenir une arme dans chaque main, de n'importe quel type, chacune tirant avec la gâchette de sa main. Avec une seule arme, tout reste comme aujourd'hui, y compris la tenue à deux mains quand l'autre main est libre.

**Architecture :**
- Une arme tenue a une **main principale** : la main sur la poignée, sinon la main de soutien. `WeaponLocation.Hand` devient `HandLeft` / `HandRight`, qui disent cette main principale.
- Le nouveau `Core/HeldWeapons` tient une `GripModel` par arme tenue (au plus 2). Il remplace le `GripModel` unique de `PlayerLoadout`.
- Sur le réseau, `LoadoutNet` garde sa forme (8 entrées). Le `GripNet` unique devient `HandsNet` : deux `GripNet`, rangés par main principale.
- `WeaponRig` affiche et pose une vue par arme tenue. Le tir, les viseurs, le HUD et les sons passent de « l'arme en main » à « chaque arme tenue ».

**Tech Stack :** Unity 6000.4.10f1, NGO 2.14, NUnit (EditMode / PlayMode, `NetcodeIntegrationTest`).

**Spec :** `docs/superpowers/specs/2026-12-07-synthese-ajouts.md`, point 23. Base : liste « une seule arme en main » de la relecture finale de l'étape 1 (`.superpowers/sdd/etape1/progress.md`).

## Global Constraints

- **Démarrage après la fusion de E2** (munitions par chargeur : `PlayerMagazines`, `MagazineNet`, `ChamberNet`, `AmmoNet` retiré) dans `feat/proto-vr`. Avant la tâche 1, rebaser `feat/deux-armes` sur `feat/proto-vr`. Si un nom de E2 diffère de ce plan, le code de E2 fait foi.
- Décisions de l'utilisateur (point 23) :
  - une arme par main, de n'importe quel type, chacune tire ;
  - tenue à deux mains si l'autre main est libre ;
  - pour recharger en tenant deux armes, il faut d'abord en ranger ou en poser une ; aucun geste spécial.
- **La réserve reste** ; elle disparaît à l'étape 9 (râtelier, utilisateur-24, qui part des noms de ce plan).
- **Avec une seule arme, rien ne change** : les tests existants passent, adaptés seulement dans leur écriture.
- Une main tient au plus une arme. Une arme tenue à deux mains occupe les deux mains : pas de deuxième arme.
- Aucun nouveau bouton. Une main qui tient une arme ne peut rien prendre d'autre : « deux mains occupées = on ne ramasse rien ».
- Choix par défaut, à faire valider par l'utilisateur avant la tâche 4 (questions en fin de plan) :
  - avec deux armes, **A** (mode) et **Y** (menu des viseurs) visent l'arme de la main droite ;
  - **B** est refusé (vibration courte) ;
  - la caméra de lunette suit la lunette la plus proche de l'œil.
- Vérification : `tools/run-tests.sh EditMode [filtre]` et `tools/run-tests.sh PlayMode [filtre]` (Unity fermé). Attendu : `failed="0"` et aucune ligne `error CS`. Les deux suites passent après chaque tâche ; un commit par tâche, avec les lignes d'attribution de la session.

## Review Focus

1. **Passage de poignée d'une main à l'autre** (fusil poignée droite + canon gauche, puis la droite lâche) : la main principale passe à gauche. L'emplacement réseau et la place dans `HandsNet` changent dans le même `Publish`, et la vue n'est pas reconstruite (même instance). Tâche 3 : `Handoff_MovesPrincipal_KeepsView` et `Remote_SeesHandoff_SamePose`.
2. **Main vide qui lâche la gâchette latérale pendant que l'autre tient une arme** : aucun effet sur l'autre arme. Tâche 3 : `ReleaseEmptyHand_OtherWeaponUntouched`.
3. **Perte de suivi avec deux armes** : seule l'arme de la main perdue est rangée. Si les deux mains sont perdues, les deux sont rangées : étui libre, sinon réserve. Tâche 3 : `TrackingLost_OneHand_OnlyThatWeaponStowed` et `TrackingLost_BothHands_BothStowed`.
4. **Hôte avec deux armes** : il accepte le tir des deux numéros tenus, refuse un numéro rangé, et ne coupe pas le rechargement d'une arme encore tenue quand on dégaine l'autre. Tâche 4 : `Server_AcceptsBothHeldItems`, `DrawSecond_DuringReload_ReloadCompletes`.
5. **Deux viseurs à la fois** (fusil point rouge + précision lunette 8×) : chaque arme affiche le sien, et une seule caméra de lunette se lie. Tâche 5 : `TwoWeapons_EachShowsItsOptic` et `NearestToEye_PicksClosest`.

---

### Task 1 : emplacements HandLeft / HandRight et inventaire par main (Core + LoadoutNet)

**Files :**
- Modify : `Core/Enums.cs`, `Core/WeaponInventory.cs`, `Runtime/Net/NetStates.cs` (`LoadoutNet`).
- Modify (pour compiler) :
  - `Runtime/Weapons/PlayerLoadout.cs` : la main est passée aux appels de l'inventaire. **Règle provisoire jusqu'à la tâche 3** : avant de prendre une arme, `PlayerLoadout` range l'arme de l'autre main (`Inventory.Stow(item)`), pour qu'une seule arme soit tenue et que rien ne change.
  - Consommateurs de `InHand`, `InHandModel`, `InHandItem` et `InHandWeapon` → `MainWeapon` / `MainModel` : WeaponFiring, WeaponRig, SfxPlayer, OpticWheel, RailMount, HelmetHud.
- Test : `Tests/EditMode/InventoryTests.cs`, `HolsterTests.cs`, `LoadoutNetTests.cs` (adaptés puis complétés) ; `Tests/PlayMode/ModelShortcuts.cs` ; asserts PlayMode (`InHandModel` → `MainModel`, `WeaponLocation.Hand` → `HandRight`).

**Interfaces — Produces :**
```csharp
public enum WeaponLocation : byte { HandLeft, HandRight, BackLeft, BackRight, Thigh, Reserve, Dropped }
// WeaponInventory
public static bool IsHand(WeaponLocation l);
public static WeaponLocation HandLocation(HandSide hand);
public static HandSide? HandOf(WeaponLocation l);
public ItemId? InHand(HandSide hand);
public IReadOnlyList<ItemId> Held { get; }        // gauche puis droite
public ItemId? MainWeapon { get; }                // main droite, sinon main gauche (cible de A et Y)
public WeaponId? MainModel { get; }
public bool TryTake(ItemId item, HandSide hand, out ItemId? previous); // previous = l'arme de CETTE main, rangée (étui libéré, sinon étui libre, sinon réserve)
public bool TryDraw(WeaponLocation holster, HandSide hand, out ItemId item);
public bool TryHolster(ItemId item, WeaponLocation holster);
public bool Drop(ItemId item);                    // faux si l'arme n'est pas tenue
public bool TryPickUp(ItemId item, HandSide hand);
public void Stow(ItemId item);
public bool SetHand(ItemId item, HandSide hand);  // arme tenue seulement ; faux si l'autre arme a déjà cette main
// supprimés : ItemId? InHand {get;}, InHandModel, Drop(), Stow(), TryTake/TryDraw/TryPickUp sans main, TryHolster(holster)
// LoadoutNet
public ItemId? InHand(HandSide hand);
public bool IsHeld(ItemId item);
public bool HoldsModel(WeaponId model);
public ItemId? MainWeapon { get; }                // même règle que l'inventaire
public LoadoutNet WithHand(ItemId? item, HandSide hand); // l'arme qui occupait cette main → Reserve ; null vide la main
// supprimés : InHandItem, InHandWeapon, WithInHandItem
// ModelShortcuts (tests)
public static LoadoutNet WithInHand(this LoadoutNet n, WeaponId? model); // vide les deux mains puis WithHand(item, Right)
```

- [ ] **Step 1 : tests.** Adapter l'écriture des appels :
  - `TryTake(x, out p)` → `TryTake(x, HandSide.Right, out p)` ;
  - `InHand` → `InHand(HandSide.Right)` ;
  - `Drop()` → `Drop(item)` ;
  - `WeaponLocation.Hand` → `HandRight`.

  Puis ajouter (`InventoryTests`, avec `It(m)` = `StarterItem(0, m)`) :
```csharp
[Test] public void TwoWeapons_OnePerHand()
{ var inv = new WeaponInventory();
  Assert.IsTrue(inv.TryTake(It(WeaponId.Pistol), HandSide.Left, out _));
  Assert.IsTrue(inv.TryTake(It(WeaponId.Rifle), HandSide.Right, out var prev));
  Assert.IsNull(prev);
  Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left)); Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
  CollectionAssert.AreEqual(new[] { It(WeaponId.Pistol), It(WeaponId.Rifle) }, inv.Held);
  Assert.AreEqual(WeaponLocation.HandLeft, inv.Location(It(WeaponId.Pistol))); Assert.AreEqual(It(WeaponId.Rifle), inv.MainWeapon); }
[Test] public void TryTake_BusyHand_PutsOnlyThatHandsWeaponAway()
{ var inv = new WeaponInventory(); inv.TryTake(It(WeaponId.Pistol), HandSide.Left, out _); inv.TryTake(It(WeaponId.Rifle), HandSide.Right, out _);
  Assert.IsTrue(inv.TryTake(It(WeaponId.Sniper), HandSide.Right, out var prev));
  Assert.AreEqual(It(WeaponId.Rifle), prev); Assert.AreEqual(WeaponLocation.BackLeft, inv.Location(It(WeaponId.Rifle))); // étui libéré par le précision
  Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left)); }
[Test] public void Drop_OnlyThatWeapon()
{ /* pistolet G, fusil D */ Assert.IsTrue(inv.Drop(It(WeaponId.Rifle)));
  Assert.AreEqual(WeaponLocation.Dropped, inv.Location(It(WeaponId.Rifle))); Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
  Assert.IsFalse(inv.Drop(It(WeaponId.Shotgun))); }
[Test] public void TryHolster_ByItem_OtherHandKeeps()
{ /* pistolet G, fusil D ; étui dos droit libéré par le fusil */ Assert.IsTrue(inv.TryHolster(It(WeaponId.Rifle), WeaponLocation.BackRight));
  Assert.IsNull(inv.InHand(HandSide.Right)); Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
  Assert.IsFalse(inv.TryHolster(It(WeaponId.Pistol), WeaponLocation.BackRight)); }
[Test] public void TryPickUp_IntoThatHand()
{ /* fusil D lâché, pistolet G */ Assert.IsTrue(inv.TryPickUp(It(WeaponId.Rifle), HandSide.Right));
  Assert.AreEqual(WeaponLocation.HandRight, inv.Location(It(WeaponId.Rifle))); Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left)); }
[Test] public void SetHand_MovesPrincipal_RefusesOccupiedHand()
{ /* fusil D */ Assert.IsTrue(inv.SetHand(It(WeaponId.Rifle), HandSide.Left)); Assert.AreEqual(WeaponLocation.HandLeft, inv.Location(It(WeaponId.Rifle)));
  inv.TryTake(It(WeaponId.Pistol), HandSide.Right, out _); Assert.IsFalse(inv.SetHand(It(WeaponId.Pistol), HandSide.Left));
  Assert.IsFalse(inv.SetHand(It(WeaponId.Sniper), HandSide.Left)); /* non tenue */ }
[Test] public void Stow_OnlyThatWeapon() { /* pistolet G, fusil D */ inv.Stow(It(WeaponId.Pistol));
  Assert.AreEqual(WeaponLocation.Thigh, inv.Location(It(WeaponId.Pistol))); Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right)); }
[Test] public void HandLocation_RoundTrips()
{ foreach (HandSide h in Enum.GetValues(typeof(HandSide))) { Assert.AreEqual(h, WeaponInventory.HandOf(WeaponInventory.HandLocation(h)));
    Assert.IsTrue(WeaponInventory.IsHand(WeaponInventory.HandLocation(h))); }
  Assert.IsNull(WeaponInventory.HandOf(WeaponLocation.Thigh)); }
// LoadoutNetTests
[Test] public void TwoHands_RoundTrip()
{ /* inventaire pistolet G, fusil D */ var back = RoundTrip(LoadoutNet.FromInventory(inv));
  Assert.AreEqual(It(WeaponId.Pistol), back.InHand(HandSide.Left)); Assert.AreEqual(It(WeaponId.Rifle), back.InHand(HandSide.Right));
  Assert.IsTrue(back.IsHeld(It(WeaponId.Pistol))); Assert.IsTrue(back.HoldsModel(WeaponId.Rifle)); Assert.IsFalse(back.HoldsModel(WeaponId.Sniper));
  Assert.AreEqual(It(WeaponId.Rifle), back.MainWeapon); }
[Test] public void WithHand_ReplacesOnlyThatHand()
{ var n = LoadoutNet.Default.WithHand(It(WeaponId.Pistol), HandSide.Left).WithHand(It(WeaponId.Rifle), HandSide.Right)
                           .WithHand(It(WeaponId.Sniper), HandSide.Right);
  Assert.AreEqual(WeaponLocation.Reserve, n.Location(It(WeaponId.Rifle))); Assert.AreEqual(It(WeaponId.Pistol), n.InHand(HandSide.Left)); }
```
- [ ] **Step 2 :** `tools/run-tests.sh EditMode` → échec de compilation.
- [ ] **Step 3 :** implémenter les signatures, puis les retouches de compilation, la règle provisoire de `PlayerLoadout` et le raccourci `WithInHand`.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe.
- [ ] **Step 5 :** commit `refactor(core): emplacements HandLeft/HandRight, inventaire par main`.

---

### Task 2 : `HeldWeapons`, une prise par arme tenue (Core, ajout seul)

**Files :** Create `Core/HeldWeapons.cs` ; Test `Tests/EditMode/HeldWeaponsTests.cs`.

**Interfaces — Consumes :** `GripModel` (sans changement), `GrabResult`, `ReleaseResult`, `ItemId`. **Produces :**
```csharp
public sealed class HeldWeapons
{
    public IReadOnlyList<ItemId> Items { get; }             // au plus 2
    public bool Holds(ItemId item);
    public GripModel For(ItemId item);                       // KeyNotFoundException si non tenue
    public ItemId? ItemAt(HandSide hand);                    // arme que cette main touche (poignée ou soutien)
    public bool HandFree(HandSide hand);                     // ItemAt(hand) == null
    public HandSide? PrincipalHand(ItemId item);             // main sur la poignée, sinon main de soutien
    public bool TryTake(ItemId item, HandSide hand, GripPart part, Pose anchor); // faux si la main est prise ou l'arme déjà tenue ; part Grip/Barrel/Free → ForceGrip/ForceBarrel/ForceFree
    public GrabResult TryGrab(ItemId item, HandSide hand, float gripDist, float barrelDist, float bodyDist, Pose anchor); // None si la main n'est pas libre
    public ReleaseResult Release(HandSide hand, out ItemId? item); // ReturnedToInventory → l'arme quitte Items
    public ReleaseResult TrackingLost(HandSide hand, out ItemId? item);
    public void Remove(ItemId item);
    public void Clear();
    public bool CanReload { get; }                           // Items.Count == 1 (décision 23)
    public IEnumerable<(ItemId item, HandSide hand)> Triggers { get; } // chaque arme tenue par la poignée, avec la main de cette poignée
}
```

- [ ] **Step 1 : tests** (`HeldWeaponsTests` ; `P`, `R` = numéros quelconques ; `A` = `Pose.identity`)
```csharp
[Test] public void TryTake_OnePerHand()
{ var h = new HeldWeapons(); Assert.IsTrue(h.TryTake(P, HandSide.Left, GripPart.Grip, A)); Assert.IsTrue(h.TryTake(R, HandSide.Right, GripPart.Grip, A));
  Assert.AreEqual(P, h.ItemAt(HandSide.Left)); Assert.AreEqual(R, h.ItemAt(HandSide.Right));
  Assert.IsFalse(h.HandFree(HandSide.Left)); Assert.AreEqual(HandSide.Right, h.PrincipalHand(R)); Assert.IsFalse(h.CanReload); }
[Test] public void TryTake_BusyHandOrHeldItem_Refused()
{ h.TryTake(R, HandSide.Right, GripPart.Grip, A);
  Assert.IsFalse(h.TryTake(P, HandSide.Right, GripPart.Grip, A)); Assert.IsFalse(h.TryTake(R, HandSide.Left, GripPart.Grip, A)); Assert.AreEqual(1, h.Items.Count); }
[Test] public void FreeHandOnHeldWeapon_TwoHanded()
{ h.TryTake(R, HandSide.Right, GripPart.Grip, A);
  Assert.AreEqual(GrabResult.TookBarrel, h.TryGrab(R, HandSide.Left, 1f, 0f, 1f, A));
  Assert.IsTrue(h.For(R).TwoHanded); Assert.AreEqual(R, h.ItemAt(HandSide.Left)); Assert.IsTrue(h.CanReload); }
[Test] public void TwoWeapons_NoHandFree_GrabNone()
{ h.TryTake(P, HandSide.Left, GripPart.Grip, A); h.TryTake(R, HandSide.Right, GripPart.Grip, A);
  Assert.AreEqual(GrabResult.None, h.TryGrab(R, HandSide.Left, 0f, 0f, 0f, A)); Assert.IsFalse(h.For(R).TwoHanded); }
[Test] public void Release_LastHand_ItemLeaves()
{ h.TryTake(P, HandSide.Left, GripPart.Grip, A); h.TryTake(R, HandSide.Right, GripPart.Grip, A);
  Assert.AreEqual(ReleaseResult.ReturnedToInventory, h.Release(HandSide.Right, out var it)); Assert.AreEqual(R, it);
  Assert.IsFalse(h.Holds(R)); Assert.IsTrue(h.Holds(P)); Assert.IsTrue(h.HandFree(HandSide.Right)); }
[Test] public void ReleaseEmptyHand_None()
{ h.TryTake(P, HandSide.Left, GripPart.Grip, A);
  Assert.AreEqual(ReleaseResult.None, h.Release(HandSide.Right, out var it)); Assert.IsNull(it); Assert.IsTrue(h.Holds(P)); }
[Test] public void ReleaseGripOfTwoHanded_PrincipalMoves()
{ h.TryTake(R, HandSide.Right, GripPart.Grip, A); h.TryGrab(R, HandSide.Left, 1f, 0f, 1f, A);
  Assert.AreEqual(ReleaseResult.ReleasedGrip, h.Release(HandSide.Right, out _)); Assert.AreEqual(HandSide.Left, h.PrincipalHand(R)); }
[Test] public void Triggers_OnePerGripHand()
{ h.TryTake(P, HandSide.Left, GripPart.Grip, A); h.TryTake(R, HandSide.Right, GripPart.Barrel, A);
  CollectionAssert.AreEquivalent(new[] { (P, HandSide.Left) }, h.Triggers.ToArray()); } // par le canon : pas de gâchette
```
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.HeldWeaponsTests` → échec de compilation.
- [ ] **Step 3 :** implémenter. Liste ordonnée `(ItemId, GripModel)` ; `TryGrab` délègue à `GripModel.TryGrab` de l'arme désignée.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` → tout passe.
- [ ] **Step 5 :** commit `feat(core): HeldWeapons — une prise par arme tenue`.

---

### Task 3 : tenir deux armes (PlayerLoadout, HandsNet, WeaponRig, mains, prise et lâcher)

**Files :**
- Modify : `Runtime/Net/NetStates.cs` (+ `HandsNet`) ; `Runtime/Weapons/PlayerLoadout.cs` ; `Runtime/Weapons/WeaponRig.cs` ; `Runtime/Player/HandInteraction.cs` ; `Runtime/Player/Hands/HandVisual.cs` ; `Runtime/Player/CasingHands.cs` ; `Runtime/Audio/SfxPlayer.cs` (sons prise/lâcher par main) ; `Runtime/Sights/RailMount.cs`, `SightTuning.cs` (`GripModel.PartOf(hand)` → `Held.ItemAt(hand)`).
- Test : `Tests/EditMode/GripNetTests.cs` (+ `HandsNet`) ; `Tests/PlayMode/BodyStorageTests.cs`, `TwoPlayerTests.cs`, `HandTests.cs`, `FreeGripTests.cs` ; `ModelShortcuts.cs` ; adaptation d'écriture partout ailleurs :
  - `Loadout.GripModel` → `Loadout.HeldGrip()` ;
  - `.Grip.Value` → `.MainGrip()` ;
  - `ReleaseHeld(…)` → `ReleaseHeld(hand, …)`.

**Interfaces — Consumes :** Tasks 1-2. **Produces :**
```csharp
// NetStates
public struct HandsNet : INetworkSerializable, IEquatable<HandsNet>
{   public static HandsNet None { get; }
    public static HandsNet From(HeldWeapons held);          // chaque arme rangée sous sa PrincipalHand
    public GripNet For(HandSide principal);
    public bool Holds(HandSide hand);                        // une des deux armes touche cette main
}
// PlayerLoadout
public readonly NetworkVariable<HandsNet> Hands;            // remplace Grip (écriture : propriétaire)
public HeldWeapons Held { get; }                             // remplace GripModel
public bool HandFree(HandSide hand);
public ItemId? MainWeapon { get; }                           // Loadout.Value.MainWeapon
public bool Equip(ItemId item, HandSide hand);              // faux si la main n'est pas libre
public bool Draw(WeaponLocation holster, HandSide hand);    // idem
public bool PickUp(DroppedWeapon weapon, HandSide hand, GripPart part); // idem (deux mains prises = rien)
public ReleaseOutcome ReleaseHeld(HandSide hand, WeaponLocation? holsterAtPalm, Pose weaponPose, Vector3 velocity, Vector3 angularVelocity);
public void Stow(ItemId item);
// Publish() : pour chaque arme tenue, Inventory.SetHand(item, Held.PrincipalHand(item)) ; puis Loadout et Hands.
// La règle provisoire de la tâche 1 (une seule arme) est retirée.
// WeaponRig
public WeaponView ViewIn(HandSide principal);
public WeaponView ViewOf(ItemId item);
public IReadOnlyList<WeaponView> Views { get; }
public WeaponView Current { get; }                           // vue de MainWeapon (seule arme, ou celle de droite)
public WeaponView ViewHeldBy(HandSide hand, out GripNet grip); // pour HandVisual : l'arme que touche cette main
public Vector3 VelocityOf(ItemId item);
public bool InWallContact { get; }                           // l'une des armes
public void OnShot(ItemId item);
// État par arme (vue, boîte, recul, vitesse, murs) dans une classe imbriquée HeldView ; vues indexées par ItemId :
// passage de poignée = pas de reconstruction.
// ModelShortcuts (tests)
public static GripModel HeldGrip(this PlayerLoadout l);     // Held.For(seule arme tenue), AssertionException sinon
public static GripNet MainGrip(this PlayerLoadout l);       // Hands.Value.For(main principale de MainWeapon), None sans arme
```
Comportement : `HandInteraction.GripPressed` garde son ordre (menu, viseur monté, arme tenue au contact, étui, sol, douille). Étui, sol et menu X exigent `HandFree(hand)`. Une main libre qui touche une arme tenue la prend en soutien, comme aujourd'hui ; ce n'est possible que si cette arme est la seule tenue.

- [ ] **Step 1 : tests**
```csharp
// EditMode — GripNetTests
[Test] public void HandsNet_TwoWeapons_RoundTrip()
{ var h = new HeldWeapons(); h.TryTake(P, HandSide.Left, GripPart.Grip, A); h.TryTake(R, HandSide.Right, GripPart.Free, Anchor);
  var back = RoundTrip(HandsNet.From(h));
  Assert.AreEqual(HandSide.Left, back.For(HandSide.Left).GripHand); Assert.AreEqual(HandSide.Right, back.For(HandSide.Right).FreeHand);
  Assert.IsTrue(back.For(HandSide.Right).Anchor.HasValue); Assert.IsTrue(back.Holds(HandSide.Left) && back.Holds(HandSide.Right)); }
// PlayMode — BodyStorageTests
//   TwoWeapons_DrawBoth_BothShown :
//     Draw(Thigh, Left) puis Draw(BackRight, Right) → vrai et vrai ;
//     Rig.ViewIn(Left).Item == Item(Pistol), Rig.ViewIn(Right).Item == Item(Rifle), les deux actives ;
//     Holsters.ViewFor(Pistol) et ViewFor(Rifle) null ; Loadout.Loadout.Value.InHand(Left) == Item(Pistol).
//   TwoWeapons_ReleaseOne_OtherStays : lâcher en l'air la main droite → FindDropped(Rifle) non null ;
//     Rig.ViewIn(Left).Item == Item(Pistol) ; Loadout.HandFree(Right).
//   TwoWeapons_NoFreeHand_PickUpAndDrawRefused : deux armes tenues ;
//     Loadout.PickUp(lâchée, Left, Grip) == false et Loadout.Draw(BackLeft, Right) == false.
//   ReleaseEmptyHand_OtherWeaponUntouched : pistolet en main gauche ; Hands.GripReleased(Right)
//     → Rig.ViewIn(Left) même instance (AreSame) ; Loadout.Inventory.InHand(Left) == Item(Pistol).
//   Handoff_MovesPrincipal_KeepsView : fusil poignée droite, canon gauche (TryGrabWeapon(Left) au contact du canon) ;
//     var v = Rig.ViewOf(rifle) ; lâcher la droite → Loadout.Loadout.Value.InHand(Left) == rifle ; Rig.ViewOf(rifle) AreSame v.
//   TrackingLost_OneHand_OnlyThatWeaponStowed : deux armes ; main droite non suivie > TrackingLossSeconds
//     → fusil dans un étui, pistolet toujours en main gauche.
//   TrackingLost_BothHands_BothStowed : les deux mains perdues → Held.Items vide ; pistolet Thigh ; fusil BackRight.
// PlayMode — TwoPlayerTests
//   Client_SeesHostTwoWeapons : l'hôte tient pistolet G et fusil D →
//     chez le client, ViewIn(Left)/ViewIn(Right) avec les bons Item, à moins de 2 cm des vues de l'hôte.
//   Remote_SeesHandoff_SamePose : l'hôte fait le passage de poignée → chez le client,
//     même instance de vue avant et après, à la même pose (< 2 cm, < 1°).
// PlayMode — HandTests
//   EachHandPosesOnItsWeapon : pistolet G et fusil D → HandVisual gauche et droite en mode Crosse,
//     chacune sur la poignée de son arme (distance au GripPoint de sa vue < 1 cm).
```
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.GripNetTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (*Interfaces*, *Comportement*), puis adapter l'écriture des tests existants via `HeldGrip()` et `MainGrip()`.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe.
- [ ] **Step 5 :** commit `feat(armes): une arme dans chaque main (prise, lâcher, affichage, réseau)`.

---

### Task 4 : chaque gâchette tire son arme ; A, B et l'hôte (WeaponFiring, après E2)

**Files :** Modify `Runtime/Weapons/WeaponFiring.cs`, `Runtime/Audio/SfxPlayer.cs` (garde de séquence : `loadout.Loadout.Value.HoldsModel(c.Weapon)` ; `RailPosition` via `WeaponRig.ViewOf`). Test : `Tests/PlayMode/FiringTests.cs`, `AudioTests.cs`.

**Interfaces — Consumes :**
- Task 3 : `Held.Triggers`, `Held.CanReload`, `Held.For(item)`, `WeaponRig.ViewOf`, `OnShot(item)`, `MainWeapon`.
- E2 : `PlayerMagazines.View(item)`, `PredictShot(item)`, `ServerConsumeShot(item)`, `ServerCanQuickSwap(item)` ; `FireControl.Tick(now, held, chambered)`, `BeginReload(now, canSwap)`.

**Produces :**
```csharp
public bool OwnerReload();             // B : faux (et vibration courte) si Held.CanReload est faux ou sans arme ; sinon comme E2 sur l'arme tenue
public FireMode? OwnerCycleMode();     // A : sur MainWeapon ; null sans arme
// supprimé : public WeaponView View (remplacé par WeaponRig.ViewOf)
// Propriétaire, Update : pour chaque (item, hand) de Held.Triggers : gâchette de cette main, Control(item).Tick,
//   PredictShot, RequestFire(item, muzzle de ViewOf(item)), OnShot(item), vibration sur la main de poignée et la
//   main de soutien de CETTE arme. _triggerWasHeld devient un tableau par main. Une arme qui n'est plus tenue annule
//   son rechargement (CancelReload).
// Hôte : ServerAccept/ServerReload exigent net.IsHeld(item) (au lieu de MainWeapon == item).
//   ServerOnLoadoutChanged n'annule que les rechargements des numéros qui ne sont plus tenus.
```

- [ ] **Step 1 : tests** (`FiringTests`)
```csharp
//   Server_AcceptsBothHeldItems : pistolet G, fusil D ;
//     RequestFire(Item(Pistol)) puis RequestFire(Item(Rifle)) → mags.View(pistol).Magazine et View(rifle).Magazine baissent chacun de 1.
//   Server_RefusesHolsteredItem_WithTwoHands : deux armes ; RequestFire(Item(Sniper)) → munitions du précision inchangées.
//   Reload_WithTwoWeapons_Refused : deux armes, fusil entamé ; Assert.IsFalse(Firing.OwnerReload()) ;
//     attendre ReloadSeconds + 0,2 s → munitions du fusil inchangées.
//   Reload_OneWeapon_StillWorks : une arme ; Assert.IsTrue(Firing.OwnerReload()) (règle E2 inchangée).
//   DrawSecond_DuringReload_ReloadCompletes : fusil D seul, OwnerReload() ; puis Draw(Thigh, Left) ;
//     après ReloadSeconds → échange de chargeur fait (assertion E2 sur View(rifle)).
//   CycleMode_TwoWeapons_TargetsRightHand : pistolet G, fusil D (Semi) ;
//     OwnerCycleMode() == Burst ; Inventory.Get(Item(Rifle)).Mode == Burst ; mode du pistolet inchangé.
// AudioTests : adaptation (la garde de séquence passe par HoldsModel) ; un nouveau test
//   ReloadSequence_StopsWhenWeaponNoLongerHeld : séquence lancée, arme rangée → aucune étape suivante jouée.
```
- [ ] **Step 2 :** `tools/run-tests.sh PlayMode VRFPS.Tests.FiringTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (*Produces*). `OnReloadPressed` appelle `OwnerReload()`, `OnFireModePressed` appelle `OwnerCycleMode()`.
- [ ] **Step 4 :** `tools/run-tests.sh PlayMode` puis `tools/run-tests.sh EditMode` → tout passe.
- [ ] **Step 5 :** commit `feat(tir): chaque gâchette tire l'arme de sa main ; recharger demande une main libre`.

---

### Task 5 : viseurs sur deux armes (OpticMount, lunette, rail, réglage, réticule, chaleur)

**Files :**
- Modify :
  - `Runtime/Sights/OpticMount.cs` : un viseur par vue tenue ;
  - `Runtime/Sights/RailMount.cs` : cible = la seule arme tenue, main libre requise ;
  - `Runtime/Sights/SightTuning.cs` : bouton du viseur le plus proche, parmi les armes tenues ;
  - `Runtime/UI/ReticleHud.cs` : viseur le mieux aligné avec l'œil ;
  - `Runtime/Sights/PlayerHeat.cs` : chaque vue tenue ;
  - `Core/EyeBox.cs` : `NearestToEye`.
- Test : `Tests/EditMode/EyeBoxTests.cs` (ou fichier existant des tests EyeBox), `Tests/PlayMode/SightsTests.cs`, `SightTuningTests.cs`, `PlayerHeatTests.cs`.

**Interfaces — Consumes :** Task 3 (`WeaponRig.Views`, `ViewOf`, `Held`). **Produces :**
```csharp
// EyeBox
public static int NearestToEye(IReadOnlyList<Vector3> lensCenters, Vector3 eye); // -1 si vide
// OpticMount
public OpticView OpticOn(ItemId item);       // null sans viseur ou non tenue
public IReadOnlyList<OpticView> Held { get; } // viseurs des armes tenues
public OpticView Current { get; }            // viseur de MainWeapon (inchangé avec une arme)
// La caméra de lunette se lie à la lunette d'indice NearestToEye(lensCenters des lunettes tenues, HudEye.Position(tête)).
```

- [ ] **Step 1 : tests**
```csharp
[Test] public void NearestToEye_PicksClosest()
{ var eye = Vector3.zero;
  Assert.AreEqual(1, EyeBox.NearestToEye(new[] { new Vector3(0, 0, 0.3f), new Vector3(0, 0, 0.1f) }, eye));
  Assert.AreEqual(-1, EyeBox.NearestToEye(new Vector3[0], eye)); }
// PlayMode — SightsTests
//   TwoWeapons_EachShowsItsOptic : fusil D (RedDot), précision G (Scope8x) →
//     Mount.OpticOn(rifle).Type == RedDot ; Mount.OpticOn(sniper).Type == Scope8x ;
//     mires masquées sur les deux vues ; Mount.Held.Count == 2.
//   Scope_BindsNearestToEye : lunette du précision placée à 5 cm de l'œil et point rouge à 40 cm →
//     ScopeCamera.Local lié à la lunette du précision ; on inverse les distances → la caméra reste liée à une lunette
//     (le point rouge n'en est pas une).
//   Rail_TwoWeapons_GrabMountedRefused : deux armes ; Rail.TryGrabMounted(Left, …) == false.
// PlayMode — SightTuningTests
//   Tuning_OneWeaponFreeHand_StillWorks : test existant, adapté seulement dans l'écriture.
// PlayMode — PlayerHeatTests
//   TwoWeapons_EachViewHeats : tirer avec les deux → HeatSource > 0 sur les renderers des deux vues.
```
- [ ] **Step 2 :** `tools/run-tests.sh EditMode` → échec de compilation (`NearestToEye`).
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe.
- [ ] **Step 5 :** commit `feat(viseurs): un viseur par arme tenue ; la lunette suit l'œil`.

---

### Task 6 : HUD, menus et sons pour deux armes ; vérification au casque

**Files :**
- Modify :
  - `Runtime/UI/HudLogic.cs` : `HudText.Weapon`, `HudText.TwoWeapons` ;
  - `Runtime/UI/HelmetHud.cs` ;
  - `Runtime/UI/AmmoHologram.cs` : un texte par arme tenue, même règle d'apparition qu'aujourd'hui (soutien sur le canon + gâchette de cette main), appliquée à chaque arme ;
  - `Runtime/UI/OpticWheel.cs` : cible `MainWeapon` ;
  - `Runtime/UI/WeaponWheel.cs` : libellés « main gauche » / « main droite » ; `TryGrab` → `Equip(item, hand)` sans ranger l'autre arme ;
  - `Runtime/Audio/SfxPlayer.cs` : son de viseur pour chaque arme tenue dont le viseur change.
- Test : `Tests/EditMode/HudLogicTests.cs`, `Tests/PlayMode/WheelTests.cs`, `AudioTests.cs`.

**Interfaces — Consumes :** Tasks 1-5. **Produces :**
```csharp
public static string Weapon(WeaponState s);                        // bloc actuel : nom \n munitions \n mode (inchangé)
public static string TwoWeapons(WeaponState left, WeaponState right); // "G · " + Weapon(left) + "\n\n" + "D · " + Weapon(right)
public static string Where(WeaponLocation loc);                    // HandLeft « main gauche », HandRight « main droite »
```

- [ ] **Step 1 : tests**
```csharp
[Test] public void HelmetText_OneWeapon_Unchanged()
{ var s = WeaponState.CreateDefault(It(WeaponId.Rifle), WeaponCatalog.Get(WeaponId.Rifle));
  Assert.AreEqual($"{WeaponCatalog.Get(WeaponId.Rifle).DisplayName}\n<size=140%>{HudText.Ammo(s.Ammo)}</size>\n{HudText.Mode(s.Mode)}", HudText.Weapon(s)); }
[Test] public void HelmetText_TwoWeapons_LeftThenRight()
{ var t = HudText.TwoWeapons(pistol, rifle);
  StringAssert.StartsWith("G · " + WeaponCatalog.Get(WeaponId.Pistol).DisplayName, t);
  StringAssert.Contains("\n\nD · " + WeaponCatalog.Get(WeaponId.Rifle).DisplayName, t); }
// PlayMode — WheelTests
//   Wheel_GrabWithFreeHand_KeepsOtherWeapon : pistolet en main gauche ; menu X ; main droite sur la case du fusil
//     → TryGrab(Right) ; Inventory.InHand(Right) == rifle ; Inventory.InHand(Left) == pistol.
//   Wheel_ShowsWhichHand : Menu, case du pistolet → Detail contient « main gauche ».
//   OpticWheel_TwoWeapons_TargetsRightHand : pistolet G, fusil D ; choisir Holo
//     → Inventory.Get(rifle).Optic == Holo ; Optic du pistolet inchangé.
// PlayMode — AudioTests
//   OpticChange_OnLeftWeapon_PlaysAttachSound : deux armes ; le viseur de l'arme gauche change → OpticAttach joué une fois.
```
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.HudLogicTests` → échec de compilation.
- [ ] **Step 3 :** implémenter. Avec une arme, `HelmetHud` affiche `HudText.Weapon(s)` ; avec deux, `HudText.TwoWeapons(gauche, droite)`.
- [ ] **Step 4 : vérifier qu'aucun reste n'est oublié.**
  - `grep -rn "InHandItem\|InHandWeapon\|InHandModel\|WithInHandItem\|WeaponLocation.Hand\b\|\.GripModel\b\|Grip.Value" Assets/VRFPS/Runtime` → aucun résultat ;
  - `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → `failed="0"`.
- [ ] **Step 5 : vérification au casque** (par l'utilisateur ; résultat noté dans progress.md) :
  - **une arme** : tout comme avant (deux mains sur le fusil, prise libre, étuis, menus X/Y, tir, B, A, lunette) ;
  - **deux armes** :
    - dégainer pistolet + fusil ;
    - tirer avec chaque gâchette ;
    - B refusé (vibration) ;
    - A sur l'arme droite ;
    - Y sur l'arme droite ;
    - lâcher une arme, l'autre reste ;
    - ranger chacune dans son étui ;
    - deux viseurs affichés, lunette à l'œil ;
    - HUD gauche/droite ;
  - **2ᵉ joueur** : voit les deux armes aux bonnes mains.
- [ ] **Step 6 :** commit `feat(ui): HUD, menus et sons pour deux armes ; fin de l'étape deux armes`.

---

## Questions à faire valider par l'utilisateur (avant la tâche 4)

1. Avec deux armes, **A** change le mode de l'arme de la **main droite** ? (Alternative : de l'arme dont on presse la gâchette en dernier.)
2. Avec deux armes, le menu **Y** (viseurs) agit sur l'arme de la **main droite** ? (Alternative : menu refusé tant qu'on tient deux armes.)
3. Avec deux armes, **B** ne fait rien, avec une vibration courte, puisqu'il faut d'abord ranger une arme ? (Décision 23 appliquée au bouton.)
4. Deux lunettes tenues : la caméra de lunette suit celle qui est **la plus proche de l'œil** ?

## Liens avec les autres chantiers

- **E2 (utilisateur-a5)** : ce plan démarre après E2. Les `InHandItem` qu'E2 utilise (WeaponFiring, SfxPlayer.OnReload, tests) deviennent :
  - `MainWeapon` pour A, Y et le HUD ;
  - `IsHeld(item)` pour l'hôte ;
  - pendant un rechargement, l'arme tenue unique (`Held.Items[0]`).
- **Étape 9 (utilisateur-24)** : réutilise `HandFree(hand)` pour le râtelier et le rappel ; retire `Reserve` de `TryTake` (`previous`), de `WithHand` et de `PutAway`.
