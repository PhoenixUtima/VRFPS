# Étape 1 — Numéro unique pour chaque objet (armes) : plan de code

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** chaque arme est désignée par un `ItemId` unique (propriétaire + créateur + numéro) au lieu de son modèle `WeaponId`. **Rien de visible ne change.**

**Architecture :** `WeaponId` reste le **modèle** : catalogue, prefabs (`WeaponRig.Prefabs`), sons, effets et événements `WeaponFiring.Any*` ne changent pas. L'inventaire du propriétaire, `LoadoutNet`, `DroppedWeapon`, les étuis affichés, `WeaponRig` et le tir (`FireRpc`, côté hôte) passent à l'`ItemId`. Les raccourcis « par modèle » dont les tests ont besoin vivent dans le code de test (méthodes d'extension), pas dans le code de jeu.

**Tech Stack :** Unity 6000.4.10f1, NGO 2.14, NUnit (EditMode / PlayMode, `NetcodeIntegrationTest`).

**Spec :** `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` (étape 1 et note de mise en œuvre) ; `docs/superpowers/specs/2026-12-07-tablette-menu-rateliers-design.md` §3.1–3.2.

## Global Constraints

- Rien de visible ne change : mêmes 4 armes, mêmes emplacements de départ (Pistolet cuisse, Fusil dos droit, Précision dos gauche, Pompe réserve), mêmes menus X / Y, tir, munitions et vibrations.
- **`AmmoNet` n'est pas touché** : il reste indexé par modèle ; `WeaponState.Ammo` reste en place.
- Format `ItemId` (32 bits) : bits 31-20 = propriétaire (`clientId & 0xFFF`), bit 19 = créateur (1 = hôte), bits 18-0 = numéro (1…524 287) ; `Value == 0` = aucun objet.
- Numéros de départ : `StarterItem(owner, model)` = `ItemId.Make(owner, ItemCreator.Owner, (uint)model + 1)`, donc Pistol 1, Rifle 2, Shotgun 3, Sniper 4.
- `LoadoutNet` : 8 emplacements fixes (forme « champs fixes » comme aujourd'hui, pas de tableau) ; une arme au sol **reste** dans l'inventaire (emplacement `Dropped`) pendant l'étape 1. Elle n'en sortira qu'à l'étape des râteliers.
- Le code de jeu (`Runtime/`) n'appelle jamais `FindModel` pour désigner une arme précise. `FindModel` est réservé aux tests et aux ponts vers `AmmoNet`.
- Vérification : `tools/run-tests.sh EditMode [filtre]` et `tools/run-tests.sh PlayMode [filtre]` (Unity fermé, aucun autre lancement en cours). Le résultat doit afficher `failed="0"`, sans `error CS`.
- Après chaque tâche, les deux suites passent. Un commit par tâche, avec les lignes d'attribution de la session.

## Review Focus

1. **Le client n'a pas encore publié ses numéros** : au spawn, son `Loadout` montre les numéros du joueur 0 jusqu'à sa première publication. L'hôte doit alors détruire les copies d'étuis devenues obsolètes et n'en garder que 3 (test en tâche 4 : `Remote_HolsterViews_FollowOwnerIds`).
2. **Numéro périmé ou étranger reçu par l'hôte** (tir, arme lâchée) : refusé sans erreur ni effet (tests en tâches 3 et 5 : `DropRequest_*`, `Fire_UnknownItem_Refused`).
3. **Double demande d'arme au sol pour le même numéro** (double lâcher en réseau) : la seconde est refusée (tâche 3 : `DropRequest_Duplicate_Refused`).
4. **Méthodes d'inventaire appelées avec un numéro inconnu** : `TryTake` / `TryPickUp` / `Recover` renvoient `false`, sans exception (tâche 2 : `UnknownItem_IsRefused`).
5. **Arme tenue remplacée par une autre du même modèle** : `WeaponRig` doit reconstruire la vue sur un changement de numéro, pas seulement de modèle (tâche 4 : `RigView_CarriesInHandItem`).

---

### Task 1 : `ItemId`, `ItemCreator`, `ItemIdAllocator` (Core, ajout seul)

**Files :**
- Create : `Assets/VRFPS/Core/ItemId.cs`, `Assets/VRFPS/Core/ItemIdAllocator.cs`
- Modify : `Assets/VRFPS/Core/Enums.cs` (+ `public enum ItemCreator : byte { Owner, Host }`)
- Test : `Assets/VRFPS/Tests/EditMode/ItemIdTests.cs`

**Interfaces — Produces (namespace `VRFPS.Core`) :**
```csharp
public readonly struct ItemId : IEquatable<ItemId>, IComparable<ItemId>
{
    public const uint MaxSerial = 524287;            // 2^19 - 1
    public readonly uint Value;
    public ItemId(uint value);
    public static readonly ItemId None;              // Value 0
    public static ItemId Make(ulong owner, ItemCreator creator, uint serial); // 1..MaxSerial sinon ArgumentOutOfRangeException ; owner modulo 4096
    public ushort Owner { get; }
    public ItemCreator Creator { get; }
    public uint Serial { get; }
    public bool IsNone { get; }
    public bool OwnedBy(ulong clientId);             // !IsNone && Owner == (clientId & 0xFFF)
    public override string ToString();               // "#{Owner}{o|h}{Serial}", ex. "#1o2", "#0h7" ; None → "#none"
    // == != Equals GetHashCode (sur Value), CompareTo (sur Value)
}
public sealed class ItemIdAllocator
{
    public ItemIdAllocator(ulong owner, ItemCreator creator, uint nextSerial = 1);
    public ItemId Next();                            // InvalidOperationException au-delà de MaxSerial
}
```

- [ ] **Step 1 : écrire les tests** (`ItemIdTests`, même style que `InventoryTests`)

```csharp
[Test] public void Make_RoundTrips()
{ var id = ItemId.Make(5, ItemCreator.Host, 42);
  Assert.AreEqual(5, id.Owner); Assert.AreEqual(ItemCreator.Host, id.Creator); Assert.AreEqual(42u, id.Serial); Assert.IsFalse(id.IsNone); }
[Test] public void None_IsDefault()
{ Assert.AreEqual(ItemId.None, default(ItemId)); Assert.IsTrue(ItemId.None.IsNone); Assert.AreEqual(0u, ItemId.None.Value); }
[Test] public void Make_SerialOutOfRange_Throws()
{ Assert.Throws<ArgumentOutOfRangeException>(() => ItemId.Make(0, ItemCreator.Owner, 0));
  Assert.Throws<ArgumentOutOfRangeException>(() => ItemId.Make(0, ItemCreator.Owner, ItemId.MaxSerial + 1));
  Assert.AreEqual(ItemId.MaxSerial, ItemId.Make(4095, ItemCreator.Host, ItemId.MaxSerial).Serial); }
[Test] public void OwnerAndHost_NeverCollide()
{ Assert.AreNotEqual(ItemId.Make(3, ItemCreator.Owner, 7), ItemId.Make(3, ItemCreator.Host, 7));
  Assert.AreNotEqual(ItemId.Make(3, ItemCreator.Owner, 7), ItemId.Make(4, ItemCreator.Owner, 7)); }
[Test] public void Owner_WrapsAt4096() => Assert.AreEqual(3, ItemId.Make(4096 + 3, ItemCreator.Owner, 1).Owner);
[Test] public void OwnedBy_MatchesOwnerOnly()
{ var id = ItemId.Make(2, ItemCreator.Host, 1);
  Assert.IsTrue(id.OwnedBy(2)); Assert.IsFalse(id.OwnedBy(1)); Assert.IsFalse(ItemId.None.OwnedBy(0)); }
[Test] public void ToString_IsReadable()
{ Assert.AreEqual("#1o2", ItemId.Make(1, ItemCreator.Owner, 2).ToString());
  Assert.AreEqual("#0h7", ItemId.Make(0, ItemCreator.Host, 7).ToString()); Assert.AreEqual("#none", ItemId.None.ToString()); }
[Test] public void Allocator_StartsAtOne_AllDistinct()
{ var a = new ItemIdAllocator(9, ItemCreator.Owner);
  var ids = Enumerable.Range(0, 1000).Select(_ => a.Next()).ToList();
  Assert.AreEqual(1u, ids[0].Serial); Assert.AreEqual(1000, ids.Distinct().Count());
  Assert.IsTrue(ids.All(i => i.OwnedBy(9) && i.Creator == ItemCreator.Owner)); }
[Test] public void Allocator_Exhausted_Throws()
{ var a = new ItemIdAllocator(0, ItemCreator.Host, ItemId.MaxSerial);
  Assert.AreEqual(ItemId.MaxSerial, a.Next().Serial); Assert.Throws<InvalidOperationException>(() => a.Next()); }
```

- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.ItemIdTests` → échec de compilation (`ItemId` inconnu).
- [ ] **Step 3 :** implémenter les deux fichiers et l'enum. Décalages : owner `<< 20`, créateur `<< 19`, numéro sur les 19 bits bas.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` → tout passe (anciens tests compris).
- [ ] **Step 5 :** commit `feat(core): ItemId — numéro unique d'objet (propriétaire, créateur, numéro)`.

---

### Task 2 : inventaire du propriétaire par `ItemId` (Core)

**Files :**
- Modify : `Core/WeaponState.cs`, `Core/WeaponInventory.cs`, `Core/OpticInventory.cs` (`weapon.Id` → `weapon.Model`)
- Modify (compilation seulement) : `Runtime/Sights/RailMount.cs` (`Inventory.InHand` est désormais un `ItemId?` ; `state.Id` → `state.Model`), `Runtime/UI/OpticWheel.cs` et `Runtime/UI/HelmetHud.cs` (`Inventory.InHand` → `Get(item)` ; libellé par `state.Model`), `Runtime/Weapons/PlayerLoadout.cs` (`Draw` : `TryDraw(holster, out ItemId _)` ; `ReleaseHeld` : `var item = Inventory.Drop();` puis `SpawnDroppedRpc((byte)Inventory.Get(item.Value).Model, …)`)
- Test : `Tests/EditMode/InventoryTests.cs`, `Tests/EditMode/HolsterTests.cs` (adaptés) ; `Tests/PlayMode/ModelShortcuts.cs` (nouveau) ; dans les tests PlayMode, `Loadout.Inventory.InHand` comparé à un `WeaponId` devient `Loadout.Inventory.InHandModel`, et `Inventory.Stored` contient `Loadout.Item(WeaponId.X)`.

**Interfaces — Consumes :** Task 1. **Produces :**
```csharp
public sealed class WeaponState
{   public ItemId Item { get; }  public WeaponId Model { get; }   // « Id » renommé « Model »
    public WeaponState(ItemId item, WeaponId model);
    public static WeaponState CreateDefault(ItemId item, WeaponSpec spec); /* Ammo, Mode, Optic, RailPos inchangés */ }

public sealed class WeaponInventory
{   public static ItemId StarterItem(ulong owner, WeaponId model);
    public WeaponInventory();                    // = this(0)
    public WeaponInventory(ulong owner);         // 4 armes de départ, numéros StarterItem(owner, m), emplacements actuels
    public ulong Owner { get; }
    public IReadOnlyList<ItemId> All { get; }    // ordre du catalogue
    public bool Contains(ItemId item);
    public WeaponState Get(ItemId item);         // KeyNotFoundException si inconnu
    public WeaponLocation Location(ItemId item);
    public ItemId? InHand { get; }
    public WeaponId? InHandModel { get; }
    public IReadOnlyList<ItemId> Stored { get; } // étuis + réserve, triés par (Model, Item)
    public ItemId? At(WeaponLocation holster);
    public ItemId? FindModel(WeaponId model);    // premier exemplaire de ce modèle dans All
    public static bool IsHolster(WeaponLocation l);
    public static bool Accepts(WeaponLocation holster, WeaponId model);
    public bool TryTake(ItemId item, out ItemId? previous);
    public bool TryDraw(WeaponLocation holster, out ItemId item);
    public bool TryHolster(WeaponLocation holster);
    public ItemId? Drop();
    public bool TryPickUp(ItemId item);
    public void Stow();
    public bool Recover(ItemId item);
    // PONTS TEMPORAIRES (retirés en Task 6), marqués [Obsolete("Étape 1 : passer par ItemId")] :
    // WeaponState Get(WeaponId) ; WeaponLocation Location(WeaponId) ; bool TryTake(WeaponId, out WeaponId?) ;
    // bool TryPickUp(WeaponId) ; bool Recover(WeaponId)   — tous via FindModel
}
// Tests/PlayMode/ModelShortcuts.cs (namespace VRFPS.Tests) :
public static class ModelShortcuts
{   public static ItemId Item(this PlayerLoadout l, WeaponId model); // l.Inventory.FindModel(model) ?? throw new AssertionException(...)
}
```
Pas de pont pour `TryDraw` : deux surcharges qui ne diffèrent que par le paramètre `out` rendraient `out _` ambigu.

- [ ] **Step 1 : adapter et ajouter les tests EditMode.** Dans `InventoryTests` et `HolsterTests`, ajouter `static ItemId It(WeaponId m) => WeaponInventory.StarterItem(0, m);` et remplacer chaque `WeaponId.X` qui désigne une arme de l'inventaire par `It(WeaponId.X)`. `Accepts(…, WeaponId.X)` reste par modèle. Nouveaux tests dans `InventoryTests` :

```csharp
[Test] public void StarterItems_NumberedByCatalog()
{ var inv = new WeaponInventory(7);
  CollectionAssert.AreEqual(new uint[] { 1, 2, 3, 4 }, inv.All.Select(i => i.Serial).ToArray());
  Assert.IsTrue(inv.All.All(i => i.OwnedBy(7) && i.Creator == ItemCreator.Owner));
  Assert.AreEqual(WeaponId.Sniper, inv.Get(WeaponInventory.StarterItem(7, WeaponId.Sniper)).Model);
  Assert.AreEqual(WeaponLocation.Thigh, inv.Location(inv.FindModel(WeaponId.Pistol).Value)); }
[Test] public void StateCarriesItemAndModel()
{ var inv = new WeaponInventory(); var r = It(WeaponId.Rifle);
  Assert.AreEqual(r, inv.Get(r).Item); Assert.AreEqual(WeaponId.Rifle, inv.Get(r).Model); }
[Test] public void InHandModel_FollowsInHand()
{ var inv = new WeaponInventory(); Assert.IsNull(inv.InHandModel);
  inv.TryTake(It(WeaponId.Sniper), out _);
  Assert.AreEqual(It(WeaponId.Sniper), inv.InHand); Assert.AreEqual(WeaponId.Sniper, inv.InHandModel); }
[Test] public void UnknownItem_IsRefused()
{ var inv = new WeaponInventory(); var ghost = ItemId.Make(0, ItemCreator.Owner, 99);
  Assert.IsFalse(inv.Contains(ghost)); Assert.IsFalse(inv.TryTake(ghost, out _));
  Assert.IsFalse(inv.TryPickUp(ghost)); Assert.IsFalse(inv.Recover(ghost));
  Assert.Throws<KeyNotFoundException>(() => inv.Get(ghost)); Assert.IsNull(inv.InHand); }
[Test] public void OtherOwnersItems_AreUnknown()
{ var inv = new WeaponInventory(1);
  Assert.IsFalse(inv.Contains(WeaponInventory.StarterItem(2, WeaponId.Rifle)));
  Assert.IsFalse(inv.TryTake(WeaponInventory.StarterItem(2, WeaponId.Rifle), out _)); }
```

- [ ] **Step 2 :** `tools/run-tests.sh EditMode` → échec de compilation (nouvelles signatures).
- [ ] **Step 3 :** implémenter les signatures ci-dessus. Dictionnaires `Dictionary<ItemId, WeaponState>` et `Dictionary<ItemId, WeaponLocation>`, plus une `List<ItemId>` pour `All`. Ajouter les ponts `[Obsolete]`, faire les retouches de compilation listées dans *Files*, créer `ModelShortcuts` et adapter les asserts PlayMode (`InHandModel`, `Item(...)`).
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe.
- [ ] **Step 5 :** commit `refactor(core): inventaire des armes indexé par ItemId`.

---

### Task 3 : numéros propres au joueur, arme au sol par numéro (PlayerLoadout, DroppedWeapon)

**Files :**
- Modify : `Runtime/Weapons/PlayerLoadout.cs`, `Runtime/Weapons/DroppedWeapon.cs`, `Runtime/UI/WeaponWheel.cs` (appel `Equip`, voir Task 6 pour le reste)
- Test : `Tests/EditMode/DropRequestTests.cs` (nouveau), `Tests/PlayMode/BodyStorageTests.cs`, `Tests/PlayMode/TwoPlayerTests.cs`, `Tests/PlayMode/ModelShortcuts.cs`

**Interfaces — Consumes :** Tasks 1-2. **Produces :**
```csharp
// PlayerLoadout
public WeaponInventory Inventory { get; private set; }          // recréé au spawn du propriétaire
public WeaponId? InHand { get; }                                 // INCHANGÉ : modèle (Loadout.Value.InHandWeapon)
public bool Equip(ItemId item, HandSide hand);
public static bool AcceptDropRequest(ItemId item, ulong sender, IEnumerable<ItemId> alreadyOnGround);
// SpawnDroppedRpc(uint item, byte model, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular) — privé
// DroppedWeapon
public ItemId Item { get; }                                      // NetworkVariable<uint> _item
public WeaponId Id { get; }                                      // INCHANGÉ : modèle
public void Init(ItemId item, WeaponId model, ulong owner, Vector3 velocity, Vector3 angular);
public static DroppedWeapon Find(ItemId item);                   // dans All, ou null
// ModelShortcuts
public static bool Equip(this PlayerLoadout l, WeaponId model, HandSide hand); // l.Equip(l.Item(model), hand)
```
Comportements :
- `OnNetworkSpawn`, chez le propriétaire : si `Inventory.Owner != OwnerClientId`, faire `Inventory = new WeaponInventory(OwnerClientId)`, puis `AdoptServerAmmo()` et `Publish()`.
- `AdoptServerAmmo` : pour chaque `item` de `Inventory.All`, `Get(item).Ammo = Ammo.Value.Get(Get(item).Model)`.
- `PickUp` / `RecoverDropped` : `Inventory.TryPickUp(weapon.Item)` / `Inventory.Recover(weapon.Item)`.
- `SpawnDroppedRpc` côté hôte : ne fait apparaître l'arme que si `AcceptDropRequest(item, OwnerClientId, DroppedWeapon.All.Select(w => w.Item))` est vrai. Règle : `!item.IsNone && item.OwnedBy(sender) && !alreadyOnGround.Contains(item)`.

- [ ] **Step 1 : écrire les tests**

```csharp
// EditMode — DropRequestTests
[Test] public void DropRequest_OwnItem_Accepted() =>
    Assert.IsTrue(PlayerLoadout.AcceptDropRequest(WeaponInventory.StarterItem(1, WeaponId.Rifle), 1, new ItemId[0]));
[Test] public void DropRequest_ForeignItem_Refused() =>
    Assert.IsFalse(PlayerLoadout.AcceptDropRequest(WeaponInventory.StarterItem(2, WeaponId.Rifle), 1, new ItemId[0]));
[Test] public void DropRequest_None_Refused() => Assert.IsFalse(PlayerLoadout.AcceptDropRequest(ItemId.None, 0, new ItemId[0]));
[Test] public void DropRequest_Duplicate_Refused()
{ var r = WeaponInventory.StarterItem(1, WeaponId.Rifle); Assert.IsFalse(PlayerLoadout.AcceptDropRequest(r, 1, new[] { r })); }
// PlayMode — BodyStorageTests (sur le modèle de ReleaseInAir_DropsAndFalls_ThenPickUpByGrip)
//   ReleaseInAir_DroppedWeaponCarriesItem : après le lâcher du fusil,
//     Assert.AreEqual(Loadout.Item(WeaponId.Rifle), FindDropped(WeaponId.Rifle).Item);
//     Assert.AreSame(FindDropped(WeaponId.Rifle), DroppedWeapon.Find(Loadout.Item(WeaponId.Rifle)));
//   puis, après le ramassage par la poignée : Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand);
// PlayMode — TwoPlayerTests
//   EachPlayer_HasOwnItemIds : sur le joueur du client vu chez le client (propriétaire) :
//     var inv = clientPlayer.GetComponent<PlayerLoadout>().Inventory;
//     Assert.IsTrue(inv.All.All(i => i.OwnedBy(clientId) && i.Creator == ItemCreator.Owner));
//     CollectionAssert.AreEqual(new uint[] { 1, 2, 3, 4 }, inv.All.Select(i => i.Serial).ToArray());
//   et sur le joueur de l'hôte : Assert.IsTrue(hostInv.All.All(i => i.OwnedBy(HostId)));
```

- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.DropRequestTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (*Interfaces* et *Comportements*). Remplacer les appels de test `Equip(WeaponId.X, hand)` par le raccourci (même syntaxe, `using VRFPS.Tests` déjà présent). `WeaponWheel.TryGrab` appelle `_loadout.Equip(_loadout.Inventory.FindModel(id).Value, hand)` en attendant la Task 6.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe.
- [ ] **Step 5 :** commit `refactor(weapons): numéros d'armes propres à chaque joueur, arme au sol par numéro`.

---

### Task 4 : `LoadoutNet` par numéro et affichage partagé (étuis, arme tenue, viseur monté, sons)

**Files :**
- Modify : `Runtime/Net/NetStates.cs` (`LoadoutNet`, + `WeaponEntryNet`, + `NetIds`), `Runtime/Weapons/WeaponView.cs` (+ `Item`), `Runtime/Weapons/WeaponRig.cs`, `Runtime/Weapons/HolsterRig.cs`, `Runtime/Weapons/DroppedWeapon.cs` (`BuildVisual` : `Loadout.Value.Get(Item)`), `Runtime/Sights/OpticMount.cs` (`Get(view.Item)`), `Runtime/Audio/SfxPlayer.cs` (comparaison des viseurs par `InHandItem`)
- Test : `Tests/EditMode/LoadoutNetTests.cs` (nouveau), `Tests/PlayMode/TwoPlayerTests.cs`, `Tests/PlayMode/BodyStorageTests.cs`, `Tests/PlayMode/ModelShortcuts.cs`

**Interfaces — Consumes :** Tasks 1-3. **Produces (namespace `VRFPS.Net`) :**
```csharp
public static class NetIds { public static void Serialize<T>(BufferSerializer<T> s, ref ItemId id) where T : IReaderWriter; } // via Value (uint)
public struct WeaponEntryNet : INetworkSerializable, IEquatable<WeaponEntryNet>
{   public WeaponEntryNet(ItemId item, WeaponId model, WeaponLocation location, WeaponSlotNet slot);
    public ItemId Item { get; } public WeaponId Model { get; } public WeaponLocation Location { get; } public WeaponSlotNet Slot { get; } }
public struct LoadoutNet : INetworkSerializable, IEquatable<LoadoutNet>
{   public const int Capacity = 8;
    public static LoadoutNet Default { get; }                    // FromInventory(new WeaponInventory())
    public static LoadoutNet FromInventory(WeaponInventory inv); // ordre de inv.All ; InvalidOperationException si plus de 8
    public int Count { get; }
    public WeaponEntryNet Entry(int index);                      // 0..Count-1, sinon ArgumentOutOfRangeException
    public ItemId? InHandItem { get; }
    public WeaponId? InHandWeapon { get; }                       // modèle de InHandItem (nom inchangé)
    public bool TryFind(ItemId item, out WeaponEntryNet entry);
    public WeaponLocation Location(ItemId item);                 // Reserve si absent
    public WeaponSlotNet Get(ItemId item);                       // default si absent
    public WeaponId ModelOf(ItemId item);                        // KeyNotFoundException si absent
    public ItemId? FindModel(WeaponId model);
    public LoadoutNet WithInHandItem(ItemId? item);              // l'ancienne arme tenue passe en Reserve, la nouvelle en Hand
    public LoadoutNet WithSlot(ItemId item, WeaponSlotNet slot);
    public LoadoutNet WithLocation(ItemId item, WeaponLocation location);
}
// Sérialisation : _inHand (uint) ; _count (byte) ; puis seulement les _count premiers emplacements. À la lecture, remettre
// les autres à default. Equals et GetHashCode ne regardent que InHand, Count et les Count premiers emplacements.
// WeaponView : [System.NonSerialized] public ItemId Item;  — renseigné par WeaponRig sur chaque machine.
// WeaponRig : reconstruit la vue quand _loadout.Loadout.Value.InHandItem change (au lieu du modèle) ; _view.Item = cet item.
// HolsterRig : parcourt Entry(0..Count-1) ; _shown indexé par ItemId ; détruit les vues dont le numéro n'est plus
//   dans le Loadout ; public WeaponView ViewFor(ItemId item) ; public int ShownCount { get; }
// PlayerLoadout : public ItemId? InHandItem => Loadout.Value.InHandItem;
// ModelShortcuts (tests) :
public static LoadoutNet WithInHand(this LoadoutNet n, WeaponId model);       // n.WithInHandItem(n.FindModel(model))
public static LoadoutNet With(this LoadoutNet n, WeaponId model, WeaponSlotNet slot);
public static WeaponSlotNet Get(this LoadoutNet n, WeaponId model);
public static WeaponView ViewFor(this HolsterRig h, WeaponId model);         // via h.GetComponent<PlayerLoadout>().Loadout.Value
```
Les anciennes méthodes par modèle de `LoadoutNet` (`Location(WeaponId)`, `WithLocation(WeaponId, …)`, `WithInHand(WeaponId?)`, `Get(WeaponId)`, `With(WeaponId, …)`) **disparaissent du code de jeu**. Les tests gardent la même syntaxe grâce aux raccourcis.

- [ ] **Step 1 : écrire les tests**

```csharp
// EditMode — LoadoutNetTests (RoundTrip copié de GripNetTests, avec un tampon de 512 octets)
[Test] public void FromInventory_CopiesItemsModelsLocations()
{ var inv = new WeaponInventory(3); var net = LoadoutNet.FromInventory(inv);
  Assert.AreEqual(4, net.Count); Assert.IsNull(net.InHandItem);
  for (int i = 0; i < 4; i++) { var e = net.Entry(i); Assert.AreEqual(inv.All[i], e.Item);
    Assert.AreEqual(inv.Get(e.Item).Model, e.Model); Assert.AreEqual(inv.Location(e.Item), e.Location); } }
[Test] public void InHand_ItemAndModel()
{ var inv = new WeaponInventory(); var r = inv.FindModel(WeaponId.Rifle).Value; inv.TryTake(r, out _);
  var net = LoadoutNet.FromInventory(inv);
  Assert.AreEqual(r, net.InHandItem); Assert.AreEqual(WeaponId.Rifle, net.InHandWeapon); Assert.AreEqual(WeaponId.Rifle, net.ModelOf(r)); }
[Test] public void RoundTrip_KeepsEverything()
{ var inv = new WeaponInventory(5); inv.TryTake(inv.FindModel(WeaponId.Sniper).Value, out _);
  var net = LoadoutNet.FromInventory(inv); var back = RoundTrip(net);
  Assert.AreEqual(net, back); Assert.AreEqual(4, back.Count); Assert.AreEqual(net.InHandItem, back.InHandItem); }
[Test] public void Equals_SeesSlotChange()
{ var a = LoadoutNet.Default; var r = a.FindModel(WeaponId.Rifle).Value;
  var b = a.WithSlot(r, new WeaponSlotNet(Optic.Scope4x, 0.1f, FireMode.Auto));
  Assert.AreNotEqual(a, b); Assert.AreEqual(Optic.Scope4x, b.Get(r).Optic); }
[Test] public void WithInHandItem_SendsPreviousToReserve()
{ var n = LoadoutNet.Default; var r = n.FindModel(WeaponId.Rifle).Value; var p = n.FindModel(WeaponId.Pistol).Value;
  n = n.WithInHandItem(r).WithInHandItem(p);
  Assert.AreEqual(p, n.InHandItem); Assert.AreEqual(WeaponLocation.Reserve, n.Location(r)); Assert.AreEqual(WeaponLocation.Hand, n.Location(p)); }
[Test] public void UnknownItem_IsSafe()
{ var n = LoadoutNet.Default; var ghost = ItemId.Make(9, ItemCreator.Owner, 9);
  Assert.IsFalse(n.TryFind(ghost, out _)); Assert.AreEqual(default(WeaponSlotNet), n.Get(ghost));
  Assert.Throws<KeyNotFoundException>(() => n.ModelOf(ghost)); }
[Test] public void Default_EqualsFreshInventory() => Assert.AreEqual(LoadoutNet.FromInventory(new WeaponInventory()), LoadoutNet.Default);
// PlayMode — TwoPlayerTests
//   Remote_HolsterViews_FollowOwnerIds : attendre que l'hôte voie le Loadout du client avec ses numéros
//   (InHandItem == null && Entry(0).Item.OwnedBy(clientId)), puis, sur la copie du joueur client chez l'hôte :
//     Assert.AreEqual(3, holsters.ShownCount);   // dos droit, dos gauche, cuisse ; la pompe est en réserve
//     Assert.IsNotNull(holsters.ViewFor(WeaponInventory.StarterItem(clientId, WeaponId.Rifle)));
//     Assert.IsNull(holsters.ViewFor(WeaponInventory.StarterItem(0, WeaponId.Rifle)) , "vue du numéro provisoire détruite");
// PlayMode — BodyStorageTests
//   RigView_CarriesInHandItem : Loadout.Equip(WeaponId.Rifle, Right) → Assert.AreEqual(Loadout.InHandItem, Rig.Current.Item);
//   puis Equip(WeaponId.Pistol, Right) → nouvelle vue, Assert.AreEqual(Loadout.Item(WeaponId.Pistol), Rig.Current.Item).
```

- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.LoadoutNetTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (*Interfaces*). Dans `WeaponEntryNet`, écrire l'ItemId avec `NetIds.Serialize`. Pour les 8 emplacements, écrire des champs `_e0…_e7` avec accès par `switch`, comme `_s0…_s3` aujourd'hui.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → tout passe (`SessionTests`, `SightsTests`, `HandTests`, `AudioTests` passent via les raccourcis).
- [ ] **Step 5 :** commit `refactor(net): LoadoutNet indexé par ItemId (8 emplacements), étuis et arme tenue par numéro`.

---

### Task 5 : tir et rechargement par numéro (WeaponFiring)

**Files :**
- Modify : `Runtime/Weapons/WeaponFiring.cs`
- Test : `Tests/PlayMode/FiringTests.cs`, `Tests/PlayMode/ModelShortcuts.cs`

**Interfaces — Consumes :** Tasks 1-4 (`PlayerLoadout.InHandItem`, `LoadoutNet.ModelOf`, `TryFind`). **Produces :**
```csharp
public FireControl Control(ItemId item);                          // créé à la demande (spec du modèle), un par numéro
public void RequestFire(ItemId item, Vector3 origin, Vector3 direction);
public void RequestReload(ItemId item);
public event Action<WeaponId> LocalShot;                          // INCHANGÉ (modèle)
// FireRpc(uint item, Vector3 origin, Vector3 direction, uint seq) ; ReloadRpc(uint item) — privés
// Hôte : accepte seulement si Loadout.Value.InHandItem == item ; modèle = Loadout.Value.ModelOf(item) ;
//   _serverShots et _serverReloadEnd indexés par ItemId ; munitions lues et écrites dans AmmoNet par modèle (inchangé) ;
//   ServerOnLoadoutChanged compare InHandItem. Événements Any* : toujours le modèle.
// Propriétaire : _ownerLastInHand est un ItemId? ; le mode vient de Inventory.Get(item).Mode.
// ModelShortcuts :
public static void RequestFire(this WeaponFiring f, WeaponId model, Vector3 origin, Vector3 direction);
public static void RequestReload(this WeaponFiring f, WeaponId model);
//   → le numéro est pris dans f.GetComponent<PlayerLoadout>().Loadout.Value.FindModel(model)
```

- [ ] **Step 1 : écrire les tests** (`FiringTests`, même structure que `Server_RejectsWeaponNotInHand`)

```csharp
//   Fire_UnknownItem_Refused : Equip(WeaponId.Rifle) ; Firing.RequestFire(ItemId.Make(0, ItemCreator.Owner, 99), Origin, Vector3.forward);
//     attendre quelques images ; Assert.AreEqual(30, Loadout.Ammo.Value.Get(WeaponId.Rifle).Magazine);
//   Fire_ByItem_ConsumesModelAmmo : Firing.RequestFire(Loadout.Loadout.Value.InHandItem.Value, Origin, Vector3.forward);
//     attendre ; Assert.AreEqual(29, Loadout.Ammo.Value.Get(WeaponId.Rifle).Magazine);
// EditMode n'est pas possible (NetworkBehaviour) ; Control est vérifié en PlayMode :
//   Control_IsPerItem : var r = Loadout.Item(WeaponId.Rifle); var p = Loadout.Item(WeaponId.Pistol);
//     Assert.AreSame(Firing.Control(r), Firing.Control(r)); Assert.AreNotSame(Firing.Control(r), Firing.Control(p));
```

- [ ] **Step 2 :** `tools/run-tests.sh PlayMode VRFPS.Tests.FiringTests` → échec de compilation.
- [ ] **Step 3 :** implémenter (*Interfaces*). Les tests existants `RequestFire(WeaponId.X, …)` passent par le raccourci, sans modification.
- [ ] **Step 4 :** `tools/run-tests.sh PlayMode` puis `tools/run-tests.sh EditMode` → tout passe (`FxNetworkTests`, `TwoPlayerTests`, `AudioTests` compris).
- [ ] **Step 5 :** commit `refactor(weapons): tir et rechargement désignés par ItemId`.

---

### Task 6 : menus et HUD par numéro, retrait des ponts, vérification dans le casque

**Files :**
- Modify : `Runtime/UI/WeaponWheel.cs`, `Runtime/UI/AmmoHologram.cs` (`Get(view.Item)`), `Runtime/UI/ReticleHud.cs` (`Get(view.Item)`), `Runtime/UI/OpticWheel.cs` (la ligne « sur … » parcourt `Inventory.All`), `Core/WeaponInventory.cs` (retirer les 5 ponts `[Obsolete]`)
- Test : `Tests/PlayMode/WheelTests.cs`, `Tests/PlayMode/BodyStorageTests.cs`, `Tests/PlayMode/ModelShortcuts.cs`, `Tests/EditMode/*` (derniers appels par modèle)

**Interfaces — Consumes :** Tasks 1-5. **Produces :**
```csharp
// WeaponWheel : cases = Inventory.All (même ordre que le catalogue, donc mêmes places qu'aujourd'hui)
public int Count { get; }                       // Inventory.All.Count
public int IndexOf(ItemId item);
public Vector3 SlotPosition(ItemId item);
// TryGrab : _loadout.Equip(item, hand)
// ModelShortcuts :
public static int IndexOf(this WeaponWheel w, WeaponId model);
public static Vector3 SlotPosition(this WeaponWheel w, WeaponId model);
public static WeaponLocation Location(this WeaponInventory inv, WeaponId model);   // remplace le pont retiré, pour les tests
```

- [ ] **Step 1 : écrire le test** (`WheelTests`)

```csharp
//   Wheel_SlotsFollowInventoryOrder : yield return Setup(WeaponId.Rifle); WWheel.Toggle();
//     Assert.AreEqual(Loadout.Inventory.All.Count, WWheel.Count);
//     for (int i = 0; i < WWheel.Count; i++) Assert.AreEqual(i, WWheel.IndexOf(Loadout.Inventory.All[i]));
//     Assert.AreEqual(0, WWheel.IndexOf(WeaponId.Pistol));   // le pistolet reste en première case
```

- [ ] **Step 2 :** `tools/run-tests.sh PlayMode VRFPS.Tests.WheelTests` → échec de compilation.
- [ ] **Step 3 :** implémenter, puis retirer les ponts `[Obsolete]` de `WeaponInventory`. Corriger les appels restants (code de jeu : par numéro ; tests : `It(...)`, `Item(...)` ou le raccourci `Location`).
- [ ] **Step 4 : vérifier qu'aucun reste n'est oublié.**
  - `grep -rn "FindModel(" Assets/VRFPS/Runtime` → **aucun résultat**. Le pont vers `AmmoNet` passe par `Get(item).Model`, pas par `FindModel` ; le `FindModel` provisoire de `WeaponWheel` (Task 3) doit avoir disparu.
  - `grep -rn "Obsolete" Assets/VRFPS/Core` → rien.
  - `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode` → `failed="0"`.
- [ ] **Step 5 : vérification dans le casque, rien ne doit avoir changé** (à faire par l'utilisateur ; noter le résultat dans le journal du plan des retours) :
  dégainer et ranger aux 3 étuis ; menu X (4 cases, mêmes places, arme au sol grisée) ; menu Y (monter et démonter un viseur) ; lâcher puis ramasser par la poignée, le canon et ailleurs ; tir, rafale, auto, rechargement B, changement de mode A ; bac à munitions ; 2ᵉ joueur simulé qui voit les étuis et l'arme tenue de l'hôte.
- [ ] **Step 6 :** commit `refactor(ui): menus et HUD par ItemId ; fin de l'étape 1 (retrait des ponts par modèle)`.

---

## Hors étape 1 (rappel, pour ne pas le faire ici)

- Arme au sol qui sort de l'inventaire, `Add`/`Remove` d'exemplaires, limite d'exemplaires : étape 9 (râteliers).
- Viseurs avec numéro (`OpticInventory`) : étape 11. Chargeurs avec numéro (`MagazineLedger`, `ItemCreator.Host`) : plan munitions E1-E2.
- Remplacement d'`AmmoNet` par `MagazineNet` / `ChamberNet` indexés par l'ItemId de l'arme : plan munitions.
