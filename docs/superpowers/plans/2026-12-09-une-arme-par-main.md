# Une arme par main : plan de code

> Exécution : en ligne, une seule session, sans sous-agents (règle du projet). Étapes en cases à cocher.
> Remplace `2026-12-07-deux-armes.md` (écrit avant la suppression de la réserve, des menus X/Y et l'arrivée du
> râtelier, du sac et du HUD de visée).

**But :** tenir une arme dans chaque main, de n'importe quel type, chacune tirant avec la gâchette de sa main. Avec une
seule arme, tout reste comme aujourd'hui (tenue à deux mains, prise libre, crosse + canon).

**Architecture :**
- `WeaponLocation.Hand` devient `HandLeft` / `HandRight` : la **main principale** de l'arme (la main sur la poignée,
  sinon celle qui la porte).
- Nouveau `Core/HeldWeapons` : une `GripModel` par arme tenue (au plus 2). Il remplace la `GripModel` unique de
  `PlayerLoadout`.
- Réseau : `LoadoutNet` garde sa forme (8 entrées, l'emplacement dit la main). La `GripNet` unique devient
  `HandsNet` : deux `GripNet`, rangées par main principale.
- `WeaponRig` tient une vue par arme tenue, indexée par numéro d'arme. Un passage de poignée d'une main à l'autre ne
  reconstruit pas la vue.

**Spec :** décisions de l'utilisateur (synthèse 2026-12-07 point 23, puis réponses du 2026-12-09, ci-dessous).

## Global Constraints

Décisions de l'utilisateur :
- Une arme par main, de n'importe quel type, chacune tire avec sa gâchette. Tenue à deux mains si l'autre main est libre.
- **Mode de tir** : le bouton de la manette qui tient la **poignée** change le mode de cette arme. A (droite), X (gauche).
  Deux armes : A règle l'arme de droite, X celle de gauche. Une arme : seul le bouton de la main sur la poignée agit.
- **Culasse et arrêtoir (B)** : avec deux armes, impossible (mains prises). B ne fait rien.
- **Lunette** : la vue grossie est celle de la lunette dans laquelle on vise.
- **Munitions affichées** : celles de l'arme tenue en joue (HUD de visée). L'hologramme à double gâchette est retiré,
  et le compteur du fusil à pompe au rechargement est en place (fait le 2026-12-09, c9f941a).
- **Deuxième arme : partout**, avec la main libre : étui, râtelier, sac créatif, sol. La limite du mode réel reste
  (2 armes longues + 1 pistolet au total, armes en main comprises).
- Recharger : seulement avec une main libre (aucun geste spécial). Les chargeurs, cartouches et culasses demandent
  déjà une main vide ; avec deux armes, c'est donc impossible.

Règles du projet :
- Une main tient au plus une arme. Une arme tenue à deux mains occupe les deux mains : pas de deuxième arme.
- Une main qui tient une arme ne prend rien d'autre (étui, râtelier, sac, sol, plastron, cartouchière, viseur).
- Avec une seule arme, rien ne change. Les tests existants passent, adaptés seulement dans leur écriture. **Seul
  changement voulu :** une arme tenue à la poignée par la main gauche change de mode avec X, plus avec A.
- Vérification : `tools/run-tests.sh EditMode [filtre]` et `tools/run-tests.sh PlayMode [filtre]` (Unity fermé).
  Attendu : `failed="0"` et aucune ligne `error CS`. Les deux suites passent après chaque tâche. Un commit par tâche,
  avec les lignes d'attribution de la session. Fusion ff dans `feat/proto-vr` puis `master` à la fin, sans push.

## Review Focus

1. **Passage de poignée d'une main à l'autre** (fusil : poignée droite + canon gauche, puis la droite lâche). La main
   principale passe à gauche. L'emplacement réseau et la place dans `HandsNet` changent dans le même `Publish`, et la
   vue n'est pas reconstruite. Tâche 3 : `Handoff_MovesPrincipal_KeepsView`, `Remote_SeesHandoff_SamePose`.
2. **Main vide qui lâche sa gâchette latérale pendant que l'autre tient une arme** : aucun effet sur l'autre arme.
   Tâche 3 : `ReleaseEmptyHand_OtherWeaponUntouched`.
3. **Perte de suivi avec deux armes** : seule l'arme de la main perdue est rangée ; les deux mains perdues, les deux
   sont rangées. Tâche 3 : `TrackingLost_OneHand_OnlyThatWeaponStowed`, `TrackingLost_BothHands_BothStowed`.
4. **Hôte avec deux armes** : accepte le tir des deux numéros tenus, refuse un numéro rangé. Tâche 4 :
   `Server_AcceptsBothHeldItems`, `Server_RefusesHolsteredItem_WithTwoHands`.
5. **Deux viseurs** (fusil point rouge + précision lunette 8×) : chaque arme montre le sien ; la caméra de lunette suit
   l'arme épaulée et ne saute pas sur l'autre quand on n'épaule rien. Tâche 5 :
   `TwoWeapons_EachShowsItsOptic`, `Scope_FollowsAimedWeapon`.

---

### Task 1 : emplacements HandLeft / HandRight et inventaire par main (Core + LoadoutNet)

**Files :**
- Modify : `Core/Enums.cs`, `Core/WeaponInventory.cs`, `Core/ChestLayout.cs`, `Runtime/Net/NetStates.cs` (`LoadoutNet`).
- Modify (pour compiler) : `PlayerLoadout` et les consommateurs de `InHand` / `InHandModel` / `InHandItem` (SfxPlayer,
  PlayerBag, ScreenPointer, RailMount, AimHud, ChestRig, LooseRounds, PlayerMagazines, WeaponRig, WeaponFiring).
  **Règle provisoire jusqu'à la tâche 3** : `PlayerLoadout` range l'arme de l'autre main avant d'en prendre une, pour
  qu'une seule arme soit tenue.
- Test : `Tests/EditMode/InventoryTests.cs`, `LoadoutNetTests.cs`, `HolsterTests.cs` ; raccourcis de test
  `Tests/PlayMode/ModelShortcuts.cs`.

**Interfaces — Produces :**
```csharp
public enum WeaponLocation : byte { HandLeft, HandRight, BackLeft, BackRight, Thigh }
// WeaponInventory
public static bool IsHand(WeaponLocation l);
public static WeaponLocation HandLocation(HandSide hand);
public static HandSide? HandOf(WeaponLocation l);
public ItemId? InHand(HandSide hand);
public IReadOnlyList<ItemId> Held { get; }                  // gauche puis droite
public bool IsHeld(ItemId item);
public ItemId? Sole { get; }                                 // l'arme tenue s'il n'y en a qu'une, sinon null
public bool TryTake(ItemId item, HandSide hand);             // rangée → main ; faux si la main tient déjà une arme
public bool TryDraw(WeaponLocation holster, HandSide hand, out ItemId item);
public bool TryHolster(ItemId item, WeaponLocation holster); // arme tenue → étui libre qui l'accepte
public bool TryAdd(WeaponState state, HandSide hand);        // arrivée (sol, râtelier, sac) ; main libre + place
public bool Stow(ItemId item);                               // tenue → étui libre (perte de suivi)
public bool SetHand(ItemId item, HandSide hand);             // tenue seulement ; faux si l'autre arme a cette main
// supprimés : InHand {get;}, InHandModel, TryTake(item, out previous), TryHolster(holster), Stow()
// LoadoutNet
public ItemId? InHand(HandSide hand);
public bool IsHeld(ItemId item);
public bool HoldsModel(WeaponId model);
// supprimé : InHandItem
// ModelShortcuts (tests) : InHandOnly(this WeaponInventory) = Sole, AssertionException si deux armes
```

- [ ] **Step 1 : tests.** Adapter l'écriture (`InHand` → `InHand(HandSide.Right)` ou `Sole`, `WeaponLocation.Hand` →
  `HandRight`), puis ajouter dans `InventoryTests` :
  `TwoWeapons_OnePerHand`, `TryTake_BusyHand_Refused`, `TryAdd_BusyHand_Refused_FreeHand_Ok`,
  `TryAdd_RealLimit_CountsHeldWeapons` (2 longues + 1 pistolet), `TryHolster_ByItem_OtherHandKeeps`,
  `Stow_OnlyThatWeapon`, `SetHand_MovesPrincipal_RefusesOccupiedHand`, `HandLocation_RoundTrips`, `Sole_NullWithTwo`.
  Dans `LoadoutNetTests` : `TwoHands_RoundTrip` (InHand(Left), InHand(Right), IsHeld, HoldsModel).
- [ ] **Step 2 :** `tools/run-tests.sh EditMode` → échec de compilation.
- [ ] **Step 3 :** implémenter, puis les retouches de compilation (les consommateurs utilisent `Sole` jusqu'à leur
  tâche) et la règle provisoire.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `PlayMode` → tout passe.
- [ ] **Step 5 :** commit `refactor(core): emplacements HandLeft/HandRight, inventaire par main`.

---

### Task 2 : `HeldWeapons`, une prise par arme tenue (Core, ajout seul)

**Files :** Create `Core/HeldWeapons.cs` ; Test `Tests/EditMode/HeldWeaponsTests.cs`.

**Interfaces — Consumes :** `GripModel` (avec crosse + canon, 5c33339). **Produces :**
```csharp
public sealed class HeldWeapons
{
    public IReadOnlyList<ItemId> Items { get; }                  // au plus 2
    public bool Holds(ItemId item);
    public GripModel For(ItemId item);                           // KeyNotFoundException si non tenue
    public ItemId? ItemAt(HandSide hand);                        // arme que cette main touche
    public bool HandFree(HandSide hand);
    public HandSide? PrincipalHand(ItemId item);                 // poignée, sinon SupportHand
    public bool TryTake(ItemId item, HandSide hand, GripPart part, Pose anchor); // faux si main prise ou arme tenue
    public GrabResult TryGrab(ItemId item, HandSide hand, float gripDist, float barrelDist, float bodyDist, Pose anchor);
    public ReleaseResult Release(HandSide hand, out ItemId? item); // ReturnedToInventory → l'arme quitte Items
    public void Remove(ItemId item);
    public void Clear();
    public IEnumerable<(ItemId item, HandSide hand)> Triggers { get; } // chaque arme tenue par la poignée
    public ItemId? GrippedBy(HandSide hand);                     // arme dont cette main tient la poignée (mode A/X)
    public bool BothHandsArmed { get; }                          // deux armes tenues (B refusé)
}
```
- [ ] **Step 1 : tests** : `TryTake_OnePerHand`, `TryTake_BusyHandOrHeldItem_Refused`,
  `FreeHandOnHeldWeapon_TwoHanded`, `TwoWeapons_NoHandFree_GrabNone`, `Release_LastHand_ItemLeaves`,
  `ReleaseEmptyHand_None`, `ReleaseGripOfTwoHanded_PrincipalMoves`, `Triggers_OnePerGripHand` (par le canon : pas de
  gâchette), `GrippedBy_TwoHandedLeftGrip_IsLeft` (fusil poignée gauche + canon droit : GrippedBy(Left) = fusil,
  GrippedBy(Right) = null).
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.HeldWeaponsTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (liste ordonnée `(ItemId, GripModel)`, `TryGrab` délègue à la `GripModel` de l'arme).
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` → tout passe.
- [ ] **Step 5 :** commit `feat(core): HeldWeapons, une prise par arme tenue`.

---

### Task 3 : tenir deux armes (PlayerLoadout, HandsNet, WeaponRig, mains ; étui, râtelier, sac, sol)

**Files :**
- Modify : `Runtime/Net/NetStates.cs` (+ `HandsNet`, `GripNet` reste), `Runtime/Weapons/PlayerLoadout.cs`,
  `WeaponRig.cs`, `Runtime/Player/HandInteraction.cs`, `Hands/HandVisual.cs`, `CasingHands.cs`, `PlayerBag.cs`,
  `Runtime/Range/WeaponRack.cs` (prise), `Runtime/Weapons/ChestRig.cs`, `ShellBandolier.cs`, `MagWellHands.cs`,
  `LooseRounds.cs`, `ActionGrip.cs`, `Runtime/Sights/RailMount.cs`, `SightTuning.cs`, `OpticDrops.cs`,
  `Runtime/Player/ScreenPointer.cs` (`GripModel.PartOf(hand)` → `Held.HandFree(hand)` ; `Grip.Value` → l'arme visée par
  ce code : celle de l'autre main, ou `Sole`).
- Test : `Tests/EditMode/GripNetTests.cs` ; PlayMode : `BodyStorageTests`, `TwoPlayerTests`, `HandTests`,
  `RackHandTests`, `BagCreativeTests`, `FreeGripTests`, et adaptation d'écriture ailleurs (`Loadout.GripModel` →
  `Loadout.HeldGrip()`, `.Grip.Value` → `.SoleGrip()`).

**Interfaces — Consumes :** Tasks 1-2. **Produces :**
```csharp
public struct HandsNet : INetworkSerializable, IEquatable<HandsNet>
{   public static HandsNet None { get; }
    public static HandsNet From(HeldWeapons held);   // chaque arme sous sa PrincipalHand
    public GripNet For(HandSide principal);
    public bool Holds(HandSide hand); }
// PlayerLoadout
public readonly NetworkVariable<HandsNet> Hands;    // remplace Grip
public HeldWeapons Held { get; }                     // remplace GripModel
public bool HandFree(HandSide hand);
public bool Equip(ItemId item, HandSide hand);      // faux si la main n'est pas libre
public bool Draw(WeaponLocation holster, HandSide hand);
public bool PickUp(DroppedWeapon weapon, HandSide hand, GripPart part);
public bool TakeFromRack(WeaponId model, HandSide hand);   // nom actuel conservé, main libre requise
public bool TakeFromBag(BagItem item, HandSide hand);      // idem
public ReleaseOutcome ReleaseHeld(HandSide hand, WeaponLocation? holsterAtPalm, Pose weaponPose, Vector3 velocity, Vector3 angular);
public bool ReturnToRack(ItemId item);              // inchangé, par numéro
public void Stow(ItemId item);
// Publish() : Inventory.SetHand(item, Held.PrincipalHand(item)) pour chaque arme tenue, puis Loadout et Hands.
// La règle provisoire de la tâche 1 est retirée.
// WeaponRig
public IReadOnlyList<WeaponView> Views { get; }
public WeaponView ViewOf(ItemId item);
public WeaponView ViewIn(HandSide principal);
public WeaponView ViewHeldBy(HandSide hand, out GripNet grip); // l'arme que touche cette main (HandVisual)
public WeaponView Current { get; }                  // seule arme tenue, sinon null (consommateurs à une arme)
public bool TryGrabWeapon(HandSide hand);           // inchangé : l'arme tenue au contact, si elle est la seule
public bool ReleaseWeapon(HandSide hand);           // l'arme de cette main seulement
// État par arme (vue, boîte, recul, vitesse, murs) dans une classe imbriquée.
// ModelShortcuts : HeldGrip(this PlayerLoadout) = Held.For(seule arme) ; SoleGrip() = Hands.Value.For(sa main principale)
```
Comportement : `HandInteraction.GripPressed` garde son ordre de prises. Étui, râtelier, sac, sol, plastron,
cartouchière, douille et viseur exigent `HandFree(hand)`. Une main libre qui touche l'arme tenue la prend en soutien,
seulement si c'est la seule arme tenue.

- [ ] **Step 1 : tests**
  - EditMode `HandsNet_TwoWeapons_RoundTrip`.
  - PlayMode `BodyStorageTests` : `TwoWeapons_DrawBoth_BothShown` (pistolet main gauche, fusil main droite, deux vues
    actives, étuis vides), `TwoWeapons_ReleaseOne_OtherStays`, `TwoWeapons_NoFreeHand_PickUpAndDrawRefused`,
    `ReleaseEmptyHand_OtherWeaponUntouched` (même instance de vue), `Handoff_MovesPrincipal_KeepsView`,
    `TrackingLost_OneHand_OnlyThatWeaponStowed`, `TrackingLost_BothHands_BothStowed`,
    `HolsterEach_IntoItsHolster`.
  - `RackHandTests` : `Rack_SecondWeapon_WithFreeHand` (pistolet en main gauche, fusil pris au râtelier main
    droite), `Rack_Real_LimitCountsHeld` (2 longues + pistolet déjà portés : refus).
  - `BagCreativeTests` : `Bag_TakeWeapon_WithFreeHand_KeepsOther`.
  - `TwoPlayerTests` : `Client_SeesHostTwoWeapons` (vues aux bonnes mains, < 2 cm), `Remote_SeesHandoff_SamePose`.
  - `HandTests` : `EachHandPosesOnItsWeapon`.
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.GripNetTests` → échec de compilation.
- [ ] **Step 3 :** implémenter, puis adapter l'écriture des tests existants.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `PlayMode` → tout passe.
- [ ] **Step 5 :** commit `feat(armes): une arme dans chaque main (prise, lâcher, étui, râtelier, sac, sol, réseau)`.

---

### Task 4 : chaque gâchette tire son arme ; A / X pour le mode, B refusé à deux armes, hôte

**Files :** Modify `Runtime/Player/PlayerInputs.cs` (X : `FireModePressed(HandSide)`), `Runtime/Weapons/WeaponFiring.cs`,
`ActionGrip.cs` (B), `Runtime/Audio/SfxPlayer.cs`, `Runtime/Fx/*` si le recul est par vue. Test :
`Tests/PlayMode/FiringTests.cs`, `PistolSlideTests.cs` ou `RifleHandleTests.cs` (B), `AudioTests.cs`.

**Interfaces — Consumes :** Task 3 (`Held.Triggers`, `Held.GrippedBy`, `Held.BothHandsArmed`, `WeaponRig.ViewOf`).
**Produces :**
```csharp
// PlayerInputs
public event Action<HandSide> FireModePressed;       // A = Right, X = Left (remplace l'événement sans main)
// WeaponFiring
public FireMode? OwnerCycleMode(HandSide hand);      // arme Held.GrippedBy(hand) ; null sinon (rien ne change)
// Propriétaire, Update : pour chaque (item, hand) de Held.Triggers : gâchette de cette main, contrôle de tir de CET
//   item, PredictShot, RequestFire(item, bouche de ViewOf(item)), vibration sur les mains de CETTE arme.
//   _triggerWasHeld par main.
// Hôte : ServerAccept exige net.IsHeld(item) (au lieu de InHandItem == item).
// ActionGrip.BoltCatch : ne fait rien quand Held.BothHandsArmed (vibration courte).
```
- [ ] **Step 1 : tests** (`FiringTests` sauf mention)
  - `TwoWeapons_EachTriggerFiresItsWeapon` (gâchette gauche : pistolet seul baisse ; droite : fusil seul).
  - `Server_AcceptsBothHeldItems`, `Server_RefusesHolsteredItem_WithTwoHands`.
  - `Mode_TwoWeapons_AForRight_XForLeft`.
  - `Mode_OneWeapon_OnlyGripHandButton` (poignée droite : X ne change rien, A oui ; poignée gauche : l'inverse).
  - `BoltCatch_TwoWeapons_DoesNothing` (fichier des tests de l'arrêtoir) ; avec une arme, inchangé.
  - `Reload_TwoWeapons_NoFreeHand` : plastron et cartouchière refusent une main qui tient une arme.
- [ ] **Step 2 :** `tools/run-tests.sh PlayMode VRFPS.Tests.FiringTests` → échec de compilation.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** `tools/run-tests.sh PlayMode` puis `EditMode` → tout passe.
- [ ] **Step 5 :** commit `feat(tir): chaque gâchette tire l'arme de sa main ; A/X pour le mode ; B refusé à deux armes`.

---

### Task 5 : viseurs, lunette visée, HUD de visée et compteur du pompe pour deux armes

**Files :** Modify `Runtime/Sights/OpticMount.cs` (un viseur par vue tenue), `ScopeCamera.cs` (liaison), `PlayerHeat.cs`
(chaque vue), `SightTuning.cs` (bouton du viseur le plus proche parmi les armes tenues), `Runtime/UI/AimHud.cs`,
`ShellCounter.cs`. Test : `Tests/PlayMode/SightsTests.cs`, `SightTuningTests.cs`, `PlayerHeatTests.cs`,
`AimHudTests.cs` (ou fichier existant), `BandolierTests.cs`.

**Interfaces — Produces :**
```csharp
// OpticMount
public OpticView OpticOn(ItemId item);              // null sans viseur ou non tenue
public IReadOnlyList<OpticView> Held { get; }
// Arme épaulée : la première arme tenue dont la ligne de visée passe par l'œil (AimDetect.Aiming), sinon aucune.
// Calcul partagé dans WeaponRig :
public ItemId? Aimed { get; }
// ScopeCamera : liée à la lunette de l'arme épaulée ; personne n'épaule → reste liée à la dernière.
// AimHud : affiche l'arme épaulée (nom, munitions, mode, viseur, distance).
// ShellCounter : le fusil à pompe tenu (avec une arme seulement : la cartouche demande la main libre).
```
- [ ] **Step 1 : tests**
  - `SightsTests` : `TwoWeapons_EachShowsItsOptic` (point rouge sur le fusil, lunette 8× sur le précision, mires
    masquées), `Scope_FollowsAimedWeapon` (épauler le précision → caméra liée à sa lunette ; épauler le fusil à
    lunette ×4 → bascule ; n'épauler aucune → reste sur la dernière).
  - `AimHud` : `TwoWeapons_ShowsAimedWeaponAmmo`.
  - `PlayerHeatTests` : `TwoWeapons_EachViewHeats`.
  - `SightTuningTests` : test existant, adapté seulement dans l'écriture.
- [ ] **Step 2 :** `tools/run-tests.sh PlayMode VRFPS.Tests.SightsTests` → échec de compilation.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `PlayMode` → tout passe.
- [ ] **Step 5 :** commit `feat(viseurs): un viseur par arme ; la lunette et le HUD suivent l'arme épaulée`.

---

### Task 6 : sons, restes et vérification au casque

**Files :** `Runtime/Audio/SfxPlayer.cs` (sons de prise, lâcher et viseur par arme tenue) ; restes trouvés par le grep.
Test : `AudioTests.cs` : `OpticChange_OnLeftWeapon_PlaysAttachSound`.

- [ ] **Step 1 :** test audio, échec, implémentation.
- [ ] **Step 2 : restes.** `grep -rn "InHandItem\|InHandModel\|WeaponLocation.Hand\b\|\.GripModel\b\|Grip\.Value" Assets/VRFPS/Runtime`
  → aucun résultat ; chaque `Sole` / `Current` restant est relu (correct avec deux armes ?).
- [ ] **Step 3 :** `tools/run-tests.sh EditMode` puis `PlayMode` → `failed="0"`. `SceneBuilder.BuildAll` (prefab joueur).
- [ ] **Step 4 :** commit, fusion ff, mémoire, liste de vérification au casque :
  - une arme : tout comme avant (deux mains, crosse + canon, étuis, râtelier, sac, tir, A, B, lunette) ;
  - deux armes : dégainer pistolet + fusil ; tirer avec chaque gâchette ; A arme droite, X arme gauche ; B sans effet ;
    lâcher une arme, l'autre reste ; ranger chacune ; deuxième arme prise au râtelier, au sac et au sol ; deux
    viseurs, la lunette suit l'arme épaulée ; HUD de l'arme épaulée ;
  - 2ᵉ joueur : voit les deux armes aux bonnes mains.
