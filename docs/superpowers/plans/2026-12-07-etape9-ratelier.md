# Étape 9 : coin équipement (râtelier d'armes) et rappel d'arme — plan

> **Pour les agents :** sous-skill requis : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans.
> Les étapes utilisent des cases à cocher (`- [ ]`).

**But :** un râtelier par poste donne de nouveaux exemplaires d'armes (2 par modèle au plus). La réserve disparaît : on
porte 5 armes au plus. Une arme au sol appartient à son dernier porteur, et n'importe qui peut la ramasser avec ses
balles. Une arme à soi tombée à plus de 10 m se rappelle depuis le menu X.

**Architecture :**
- Les règles sont en Core pur, testé en EditMode : inventaire sans réserve, `RackRules`, `RecallRules`, `CarryTracker`,
  transfert des munitions dans le `MagazineLedger`.
- L'arme au sol sort de l'inventaire : `DroppedWeapon` porte son état (viseur, rail, mode) et son porteur.
- Tout passage d'une arme au sol vers une main (ramassage, rappel) passe par une **prise réservée par l'hôte**. Le premier
  arrivé l'emporte, l'autre reçoit un refus qui vide proprement sa main.
- Le râtelier est un objet de scène local (copies affichées, sans réseau). Prendre crée un numéro chez le propriétaire ;
  l'hôte vérifie la limite et peut refuser.

**Tech :** Unity 6000.4.10f1, NGO 2, NUnit EditMode/PlayMode.

**Spec :** `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` (§1 étape 9 ; §3 points 7, 8, 9 modifié, 14, 23) et
`docs/superpowers/specs/2026-12-07-tablette-menu-rateliers-design.md` (§2, §3, §4 « Prendre / Reposer / Lâcher /
Rappel », §6 étapes 4-5).

## Ordre et dépendances (à valider par utilisateur-52)

Ce plan se code **après** deux autres chantiers :
1. **munitions E1-E2** (utilisateur-a5, `feat/munitions`) : `MagazineLedger`, `PlayerMagazines`, `MagazineNet` / `ChamberNet`.
2. **deux armes en main** (utilisateur-b9, `docs/superpowers/plans/2026-12-07-deux-armes.md`, `feat/deux-armes`). Noms figés
   par b9 et repris tels quels ici :
   - `WeaponLocation.HandLeft / HandRight` ;
   - `WeaponInventory.IsHand`, `HandLocation(HandSide)`, `HandOf(WeaponLocation)`, `InHand(HandSide)`, `Held` ;
   - `TryTake(item, hand, out previous)`, `TryDraw(holster, hand, out item)`, `TryHolster(item, holster)`, `Drop(item)`,
     `TryPickUp(item, hand)`, `Stow(item)`, `SetHand(item, hand)` ;
   - `HeldWeapons` (`For`, `ItemAt`, `HandFree`) ;
   - `LoadoutNet.InHand(HandSide)`, `IsHeld`, `WithHand(item, hand)` ;
   - `PlayerLoadout.Hands` (`HandsNet`), `HandFree(HandSide)`, `ReleaseHeld(hand, holsterAtPalm, pose, vel, ang)`.
   La garde « deux mains occupées = rien au sol » est portée par b9 (`PickUp`, `TryPickUp`). Ici, on réutilise
   `HandFree` pour le râtelier et le rappel.

Avant la tâche 1 : fusionner `feat/proto-vr` (avec E1-E2 et « deux mains ») dans `feat/ratelier`, puis relire les noms
ci-dessus dans le code livré. **Si un nom diffère, le code livré fait foi** ; noter alors un `Ruling:` dans le registre.

## Précisions de la validation (utilisateur-52, 2026-12-07)

1. **Ordre** : chargeurs E2, E3 et E4 (utilisateur-a5), puis culasse mobile et 5 bis, pompe et verrou (utilisateur-65,
   `feat/mecanismes`), puis « deux armes en main » (b9, plan 6b45143), et enfin cette étape 9. Pas de code avant.
2. **Limite d'exemplaires** : si l'étape 6 (plan f4952c6) est fusionnée avant ce code, la limite se lit par
   `SessionSettings.CurrentValues.Get(SettingId.CopiesPerModel)`, côté hôte pour le refus, et `SessionRules.IsActive(CopiesPerModel)`
   passe à vrai. Sinon, garder `RackRules.DefaultCopies` et noter un `Ruling:`.
3. **Allocateur** : pas de deuxième classe. `ItemIdAllocator(owner, creator, nextSerial = 1)` existe déjà (étape 1,
   repris par `feat/munitions`) : on lui passe `ItemSerials.FirstFree`.
4. **Pompe** : `feat/mecanismes` teste la pompe portée. En passant à `GiveFromRack` (tâche 2, étape 4), adapter aussi
   ces tests.

## Contraintes globales

- Arme = **dernier joueur qui l'a tenue**. Le numéro (`ItemId`) ne change jamais. Son `Owner` reste « créé pour », et le
  porteur est tenu à part (inventaire, `DroppedWeapon.OwnerPlayer`).
- L'arme d'un autre ne se prend **qu'au sol**, jamais dans sa main ni dans ses étuis. Elle arrive avec son chargeur
  engagé et sa cartouche chambrée.
- **Réserve supprimée** : sur soi, 2 mains + 2 dans le dos + 1 à la cuisse, soit **5 armes au plus**. Au départ : pistolet
  à la cuisse, fusil d'assaut dans le dos à droite, fusil de précision dans le dos à gauche ; **la pompe est au râtelier**.
- Exemplaires : **par joueur et par modèle, de 1 à 5, 2 par défaut** (réglage de l'hôte à l'étape 6 ; d'ici là, une
  constante).
- Râtelier : derrière la ligne de tir, contre le séparateur de droite de chaque poste. Prendre crée un exemplaire, et le
  râtelier reste garni. Reposer fait disparaître l'arme avec tout ce qui est monté dessus.
- Rappel : seuil fixe de **10 m** ; en dessous, la case est grisée. On ne rappelle que ses propres armes (porteur).
- Le menu X ne montre que ce qu'on porte, plus les cases de rappel.
- Tests : `tools/run-tests.sh EditMode|PlayMode [filtre]`. Toute nouvelle `NetcodeIntegrationTest` appelle
  `TestNetwork.UseFreePort(m_NetworkManagers)` dans `OnServerAndClientsCreated`.
- Un commit par tâche, sur `feat/ratelier`. **Jamais de push.** Après `BuildAll`, remettre en état `ButtonRed.mat`,
  `MuzzleFlash.mat` et `LampLensOn.mat`, et ne pas commiter `Range.unity` ni `RangeVolume.asset` si seuls des
  identifiants ont changé.

## Points d'attention pour la relecture

Ce sont des cas que le spec implique et qu'un joueur rencontrera. Chacun a son test dans la tâche indiquée.
1. **Deux joueurs saisissent la même arme au sol** dans le même instant : un seul l'obtient, et la main de l'autre se
   vide sans arme fantôme. Tâche 4, `TwoPlayers_GrabSameGroundWeapon_OnlyOneGetsIt`.
2. **Le lâcher arrive chez l'hôte après le LoadoutNet** qui ne contient déjà plus l'arme : il est accepté, et seul un
   numéro jamais porté est refusé. Tâche 3, `CarryTracker_RecentlyCarried_StillAccepted`. Tâche 4,
   `Drop_AfterLoadoutUpdate_IsAccepted`.
3. **Arme reprise par un autre** : l'ancien porteur ne peut plus la rappeler ni la relâcher. Tâche 4,
   `PickedByOther_FormerCarrierCannotDropIt` ; tâche 8, `Recall_OtherPlayersWeapon_Refused`.
4. **Pas de munitions gratuites** : une arme ramassée garde ses balles, même si l'hôte l'avait déjà rechargée à neuf en la
   voyant apparaître dans le LoadoutNet du nouveau porteur. Tâche 5, `Attach_ReplacesFreshState`. Tâche 6,
   `ForeignPickUp_KeepsRemainingRounds`.
5. **Perte de suivi de la manette sans étui libre** (plus de réserve) : l'arme tombe au sol au lieu de rester figée
   dans la main ou de disparaître. Tâche 2, `Stow_NoFreeHolster_DropsWeapon`.

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/Enums.cs` | `WeaponLocation` sans `Reserve` ni `Dropped` |
| `Core/WeaponInventory.cs` | Seulement ce qu'on porte (5 au plus) ; `TryAdd`, `Remove`, `TryStore`, `CountOf` |
| `Core/CarryTracker.cs` (nouveau) | Hôte : armes portées récemment par un joueur (règle du lâcher) |
| `Core/ItemSerials.cs` (nouveau) | `FirstFree = 64` : premier numéro des créations en jeu (râtelier, présentoir) |
| `Core/RackRules.cs` (nouveau) | Limite d'exemplaires, portée de prise et de dépôt |
| `Core/RecallRules.cs` (nouveau) | Seuil de 10 m, droit au rappel |
| `Core/MagazineLedger.cs` | + `DetachWeapon`, `AttachWeapon`, `ForgetWeapon` (fichier de utilisateur-a5, ajout seulement) |
| `Runtime/Net/NetStates.cs` | `LoadoutNet.Location` → `WeaponLocation?` ; `WithHand` sans réserve |
| `Runtime/Weapons/DroppedWeapon.cs` | + état visible (`WeaponSlotNet`) ; visuel construit depuis cet état |
| `Runtime/Weapons/PlayerLoadout.cs` | Lâcher / prise réservée / refus ; `TakeFromRack`, `ReturnToRack`, `Recall` |
| `Runtime/Weapons/PlayerMagazines.cs` | Hôte : transfert des munitions à la prise, oubli au dépôt (fichier de utilisateur-a5) |
| `Runtime/Weapons/WeaponFiring.cs` | Purge de `_fire` / `_serverShots` par numéro ; `IsOwner` dans `TryModelOf` |
| `Runtime/Weapons/WeaponRig.cs` | Dépôt au râtelier au lâcher |
| `Runtime/Range/WeaponRack.cs` (nouveau) | Emplacements, copies affichées, grisé pour le joueur local |
| `Runtime/UI/WeaponWheel.cs` | Armes portées + cases de rappel |
| `Runtime/Player/HandInteraction.cs` | Priorité : menu X → râtelier → optique → arme → étui → sol → douille |
| `Editor/SceneBuilder.cs`, `Editor/RangeDecor.cs` | `BuildRacks` (un par poste), maillage du râtelier |
| `Editor/VisualPreview.cs` | `CaptureRack` |
| Tests | Adaptés : `InventoryTests`, `HolsterTests`, `LoadoutNetTests`, `Tests/PlayMode/ModelShortcuts.cs` et ses usages. Nouveaux : `ItemSerialsTests`, `CarryTrackerTests`, `RackRulesTests`, `RecallRulesTests`, `MagazineTransferTests` (EditMode) ; `GroundPickUpTests`, `RackTests`, `RecallTests` (PlayMode) |

---

### Tâche 1 : inventaire sans réserve

**Fichiers :** `Core/Enums.cs`, `Core/WeaponInventory.cs`, `Tests/EditMode/InventoryTests.cs`, `HolsterTests.cs`, et tout
usage de `WeaponLocation.Reserve` ou `WeaponLocation.Dropped` (grep : `NetStates.cs`, `WeaponWheel.Where`, tests).

**Interfaces :**
- Consomme : l'API de b9 (voir « Ordre et dépendances »).
- Produit :
  - `enum WeaponLocation : byte { HandLeft, HandRight, BackLeft, BackRight, Thigh }` ;
  - dans `WeaponInventory` :
    - `const int MaxCarried = 5` ;
    - `bool TryAdd(WeaponState state, HandSide hand)` : la main doit être libre, le numéro absent, et le total < 5 ;
    - `bool TryStore(WeaponState state)` : dans un étui libre qui l'accepte ;
    - `WeaponState Remove(ItemId item)` : null si absente ;
    - `int CountOf(WeaponId model)`.
  - Disparaissent : `Drop(ItemId)`, `TryPickUp(ItemId, HandSide)`, `Recover(ItemId)` (l'arme au sol n'est plus dans
    l'inventaire) et `Stored` (remplacé par `All`, qui ne contient plus que ce qu'on porte).
  - `TryTake(item, hand, out previous)` : l'arme qui occupait cette main va dans un étui libre qui l'accepte, **sinon
    refus sans rien changer**.
  - `Stow(item)` renvoie `bool` : faux s'il n'y a pas d'étui libre (l'arme reste en main ; tâche 2).

- [ ] **Étape 1 : tests** dans `InventoryTests`. Réécrire les tests qui supposaient la réserve, puis ajouter :
  - `Start_ThreeWeapons_ShotgunNotCarried` : `All.Count == 3`, `CountOf(Shotgun) == 0`, pistolet `Thigh`, fusil
    d'assaut `BackRight`, fusil de précision `BackLeft` ;
  - `TryAdd_IntoFreeHand_ThenCountsAndLocates` : `TryAdd(new WeaponState(id, Shotgun), Right)`, puis
    `InHand(Right) == id` et `CountOf(Shotgun) == 1` ;
  - `TryAdd_BusyHand_OrDuplicate_OrSixth_Refused` ;
  - `TryTake_PreviousNeedsAHolster_RefusedWhenNoneFree` : deux fusils d'assaut dans le dos, un troisième en main
    droite ; prendre le fusil de précision dans la main droite est refusé, et l'inventaire reste inchangé ;
  - `Remove_ReturnsStateWithAmmoOpticMode_AndFreesHand` ;
  - `TryStore_PicksAcceptingFreeHolster_ElseFalse`.
- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.InventoryTests`, compilation en échec puis tests
  rouges.
- [ ] **Étape 3 : implémenter.** `StartLocation` n'a plus de cas par défaut. La pompe n'est plus créée.
  `StarterItem(owner, Shotgun)` reste réservé (numéro 3) et n'est pas utilisé.
- [ ] **Étape 4 : adapter** `HolsterTests`, `LoadoutNetTests` et les autres usages jusqu'à une compilation propre. Lancer
  `tools/run-tests.sh EditMode` : vert.
- [ ] **Étape 5 : commit** `feat(inventaire): plus de réserve, 5 armes portées, la pompe au râtelier`.

### Tâche 2 : publication, arme au sol hors inventaire, perte de suivi

**Fichiers :** `Runtime/Net/NetStates.cs`, `Runtime/Weapons/DroppedWeapon.cs`, `Runtime/Weapons/PlayerLoadout.cs`,
`Tests/PlayMode/ModelShortcuts.cs`, tests PlayMode qui utilisent la pompe (`FiringTests`, `TwoPlayerTests`,
`BodyStorageTests`, `SightTuningTests`, `FxTests`, `CasingGrabTests`).

**Interfaces :**
- Produit :
  - `LoadoutNet.Location(ItemId) → WeaponLocation?` (null si inconnue) ;
  - `LoadoutNet.WithHand` : l'arme qui occupait la main va dans un étui libre, sinon la demande est refusée (`this`
    inchangé) ;
  - `DroppedWeapon.Init(ItemId item, WeaponId model, ulong carrier, WeaponSlotNet slot, Vector3 velocity, Vector3 angular)`,
    `WeaponSlotNet Slot { get; }` ;
  - `PlayerLoadout` : `_pendingDrops : Dictionary<ItemId, WeaponState>`. Une arme lâchée y attend la réponse de l'hôte :
    son apparition au sol la retire, un refus la remet en place par `TryStore`, sinon dans la main qui l'a lâchée si
    elle est libre ;
  - extension de test `ModelShortcuts.GiveFromRack(this PlayerLoadout l, WeaponId model, HandSide hand)` (appelle
    `TakeFromRack`, tâche 7). D'ici la tâche 7, elle fait un `Inventory.TryAdd` direct suivi de `Publish`.

- [ ] **Étape 1 : tests**
  - EditMode `LoadoutNetTests.Location_Unknown_IsNull` et `WithHand_NoFreeHolster_Unchanged` ;
  - PlayMode (`HolsterTests` ou `FreeGripTests`, existants) :
    - `Drop_LeavesInventory_DroppedCarriesSlot` : lâcher le fusil d'assaut avec le point rouge. Il sort de `Inventory`
      et du `LoadoutNet`, et `DroppedWeapon.Slot.Optic == RedDot` ;
    - `Stow_NoFreeHolster_DropsWeapon` : les deux étuis du dos sont pleins, un troisième fusil est en main. Une perte de
      suivi le fait tomber au sol (un `DroppedWeapon` apparaît).
- [ ] **Étape 2 : échec.**
- [ ] **Étape 3 : implémenter.**
  - `ReleaseHeld` (chemin du lâcher) : `Remove`, puis mise en attente dans `_pendingDrops`, `Publish`, et enfin
    `SpawnDroppedRpc` avec le `WeaponSlotNet` de l'état.
  - `BuildVisual` lit `Slot` au lieu du LoadoutNet du propriétaire. Le prefab vient toujours du `WeaponRig` de
    n'importe quel joueur, parce que les prefabs sont les mêmes pour tous.
  - Perte de suivi : si `Stow(item)` est faux, l'arme est lâchée à sa pose actuelle, sans vitesse.
  - `RecoverDropped` (arme tombée hors du monde) : `TryStore(état)`, sinon dans une main libre. L'état est reconstruit
    depuis le `DroppedWeapon` (voir tâche 4 : `StateFrom`).
- [ ] **Étape 4 : adapter** les tests qui équipent la pompe : `l.GiveFromRack(Shotgun, hand)` au lieu de
  `l.Equip(Shotgun, hand)`. Lancer les suites EditMode et PlayMode : vert.
- [ ] **Étape 5 : commit** `feat(armes): l'arme au sol sort de l'inventaire et porte son état`.

### Tâche 3 : `CarryTracker` et nouvelle règle du lâcher

**Fichiers :** créer `Core/CarryTracker.cs`, `Tests/EditMode/CarryTrackerTests.cs` ; modifier `PlayerLoadout.cs`.

**Interfaces :**
- Produit :
  - `sealed class CarryTracker` :
    - `const float GraceSeconds = 2f` ;
    - `void Observe(IEnumerable<ItemId> carriedNow, float time)` : les armes absentes depuis la dernière observation
      gardent leur heure de départ ;
    - `bool Carried(ItemId item, float time)` : vrai si portée maintenant, ou partie depuis moins de `GraceSeconds` ;
    - `void Forget(ItemId item)`.
  - `PlayerLoadout.AcceptDropRequest(ItemId item, bool carriedBySender, IEnumerable<ItemId> alreadyOnGround)` :
    `!item.IsNone && carriedBySender && !alreadyOnGround.Contains(item)`. `CreatedFor` n'y sert plus.
  - Hôte : `PlayerLoadout._carried : CarryTracker`. Il est alimenté par `Loadout.OnValueChanged` (et au spawn) avec
    `Time.time`. `Forget` est appelé quand le lâcher est accepté.

- [ ] **Étape 1 : tests** `CarryTrackerTests` :
  - `CarriedNow_True` ;
  - `CarryTracker_RecentlyCarried_StillAccepted` (partie à t, interrogée à t + 1,9 s) ;
  - `GoneLongAgo_False` (t + 2,1 s) ;
  - `NeverCarried_False` ;
  - `Forget_RemovesImmediately` ;
  - `AcceptDropRequest_ForeignCreatedButCarried_Accepted` : un numéro créé pour le joueur 1, porté par le joueur 2,
    est accepté pour le joueur 2.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite**
  (`tools/run-tests.sh EditMode VRFPS.Tests.CarryTrackerTests`).
- [ ] **Étape 5 : commit** `feat(armes): le lâcher est accepté pour le porteur (arme au dernier qui l'a tenue)`.

### Tâche 4 : prise d'une arme au sol réservée par l'hôte (la sienne ou celle d'un autre)

**Fichiers :** `PlayerLoadout.cs`, `DroppedWeapon.cs`, `HandInteraction.cs` (le filtre `OwnerPlayer` de `TryPickUp`
disparaît) ; créer `Tests/PlayMode/GroundPickUpTests.cs` (hôte + 1 client, `UseFreePort`).

**Interfaces :**
- Produit :
  - `static WeaponState DroppedWeapon.StateFrom(DroppedWeapon w)` : numéro, modèle, viseur, rail et mode viennent de
    `Slot`. Les munitions viennent ensuite de l'hôte (tâche 6) ;
  - `PickUp(DroppedWeapon, HandSide, GripPart)` : sans comparaison au propriétaire. Il prédit la prise
    (`Inventory.TryAdd(StateFrom(w), hand)`, prise, `Publish`, `w.Hide()`) puis envoie
    `ClaimDroppedRpc(ulong networkObjectId, uint item, bool recall)` ;
  - hôte, `ClaimDroppedRpc` : l'objet existe encore et porte ce numéro ; `recall` exige en plus la règle de la tâche 8.
    Accepté : le serveur fait `w.NetworkObject.Despawn(true)` et `_carried.Observe` est mis à jour, puis le transfert
    des munitions de la tâche 6 est appelé. Refusé : `ClaimRefusedRpc(uint item)` au demandeur ;
  - propriétaire, `ClaimRefusedRpc` : `Inventory.Remove(item)`, la prise de cette main est vidée, puis `Publish`. La
    copie au sol réapparaît (`Show()`) si elle existe encore ;
  - `DespawnDroppedRpc` disparaît ; `RecoverDropped` passe aussi par `ClaimDroppedRpc`.

- [ ] **Étape 1 : tests** `GroundPickUpTests` :
  - `ClientPicksHostsDroppedWeapon_WithItsStateAndNumber` : l'hôte lâche son fusil d'assaut (point rouge, mode rafale).
    Le client le ramasse. Chez le client, `Inventory.Get(item)` a le même numéro, le point rouge et la rafale. L'arme au
    sol a disparu chez tous, et le LoadoutNet du client la contient ;
  - `PickedByOther_FormerCarrierCannotDropIt` : après la prise par le client, un `SpawnDroppedRpc` forgé par l'hôte pour
    ce numéro est refusé (aucune arme au sol) ;
  - `TwoPlayers_GrabSameGroundWeapon_OnlyOneGetsIt` : hôte et client appellent `PickUp` dans la même image. Un seul
    inventaire contient le numéro au bout d'une seconde ; l'autre a la main libre et `Inventory.Contains == false` ;
  - `Drop_AfterLoadoutUpdate_IsAccepted` : le propriétaire publie son LoadoutNet sans l'arme, attend 3 images, puis
    envoie le lâcher. L'arme apparaît au sol.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite**, puis les suites complètes.
- [ ] **Étape 5 : commit** `feat(armes): ramasser l'arme d'un autre au sol, prise réservée par l'hôte`.

### Tâche 5 : transfert des munitions dans le ledger (Core)

**Fichiers :** `Core/MagazineLedger.cs` (utilisateur-a5 : ajout de méthodes, sans changer l'existant) ; créer
`Tests/EditMode/MagazineTransferTests.cs`.

**Interfaces :**
- Consomme (E1-E2) : `MagazineLedger`, `ChamberState`, `MagazineState`, `EnsureWeapon`, `Chamber`, `LoadedRounds`.
- Produit :
  - noms convenus avec utilisateur-a5 (2026-12-07) ;
  - `(ChamberState chamber, MagazineState inserted) DetachWeapon(ItemId weapon)` : retire la chambre et le chargeur
    engagé de ce ledger ; `chamber` est null si l'arme est inconnue, et `inserted` est null pour le fusil à pompe ou
    quand le chargeur est retiré ;
  - `void AttachWeapon(ChamberState chamber, MagazineState inserted)` : **remplace** tout état déjà présent pour cette arme (y compris un chargeur
    plein créé par `EnsureWeapon`, qui est supprimé) ;
  - `void ForgetWeapon(ItemId weapon)` : supprime la chambre et le chargeur inséré (arme reposée au râtelier).

- [ ] **Étape 1 : tests** :
  - `Detach_ThenAttach_KeepsRoundsChamberAndMagazineId` : 12 balles et la chambre armée d'un côté, la même chose de
    l'autre ;
  - `Attach_ReplacesFreshState` : le ledger B a déjà fait `EnsureWeapon` (plein). Après `AttachWeapon`, B a 12 balles
    et ne garde aucun chargeur en trop ;
  - `Detach_Unknown_IsNull` ;
  - `Forget_RemovesChamberAndInsertedOnly` (les poches ne bougent pas) ;
  - `Shotgun_TubeTravelsWithWeapon`.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite**.
- [ ] **Étape 5 : commit** `feat(munitions): le chargeur engagé et la chambre suivent l'arme d'un ledger à l'autre`.

### Tâche 6 : transfert des munitions à la prise (réseau)

**Fichiers :** `Runtime/Weapons/PlayerMagazines.cs`, `PlayerLoadout.cs` ; tests dans `GroundPickUpTests`.

**Interfaces :**
- Produit :
  - `bool PlayerMagazines.ServerHandOver(ItemId weapon, PlayerMagazines to)` (nom de utilisateur-a5), côté hôte, sur le
    PlayerMagazines de l'ancien porteur : `DetachWeapon` dans son `Server`, puis `AttachWeapon` dans `to.Server`, puis
    `ServerPublish` des deux. Faux si l'arme est inconnue. Ordre : il est appelé dans `ClaimDroppedRpc` accepté, donc
    souvent après le LoadoutNet du nouveau porteur, qui a déjà déclenché `EnsureWeapon`. C'est pourquoi
    `AttachWeapon` remplace l'état neuf ;
  - `void ServerForget(ItemId weapon)`.
  - Le ledger de l'ancien porteur **garde** les munitions d'une arme au sol (rien n'est supprimé au lâcher).
  - Au départ d'un joueur, ses armes au sol disparaissent, comme aujourd'hui.
- Appelé par l'hôte dans `ClaimDroppedRpc` accepté, quand `from != to` (le porteur précédent est
  `DroppedWeapon.OwnerPlayer`).

- [ ] **Étape 1 : tests** :
  - `ForeignPickUp_KeepsRemainingRounds` : l'hôte tire 5 balles au fusil d'assaut puis le lâche. Le client le ramasse.
    Le miroir du client montre 24+1, et le ledger de l'hôte ne contient plus cette arme ;
  - `OwnPickUp_NoTransfer_SameRounds`.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite**.
- [ ] **Étape 5 : commit** `feat(munitions): l'arme ramassée arrive avec ses balles`.

### Tâche 7 : règles du râtelier, prendre et reposer

**Fichiers :** créer `Core/RackRules.cs`, `Core/ItemSerials.cs`, `Tests/EditMode/RackRulesTests.cs`, `ItemSerialsTests.cs` ; modifier `PlayerLoadout.cs`,
`WeaponFiring.cs` (purges), `ModelShortcuts.cs` ; créer `Tests/PlayMode/RackTests.cs` (hôte + 1 client, `UseFreePort`).

**Interfaces :**
- Produit :
  - `static class RackRules` :
    - `const int MinCopies = 1, MaxCopies = 5, DefaultCopies = 2` ;
    - `const float GrabReach = 0.12f, ReturnReach = 0.25f` ;
    - `static bool CanTake(int carriedOfModel, int onGroundOfModel, int limit, bool handFree, int carriedTotal)` :
      `handFree && carriedTotal < WeaponInventory.MaxCarried && carriedOfModel + onGroundOfModel < limit` ;
  - `PlayerLoadout` :
    - `public ItemIdAllocator Ids { get; private set; }` : créé chez le propriétaire dans `OnNetworkSpawn`, par
      `new ItemIdAllocator(OwnerClientId, ItemCreator.Owner, ItemSerials.FirstFree)`. C'est l'allocateur commun à
      toutes les créations en jeu côté propriétaire : le râtelier ici, le présentoir de viseurs à l'étape 11 B (accord
      avec la session « VRFPS prise partout ») ;
  - `Core/ItemSerials.cs` (nouveau) : `public const uint FirstFree = 64;`. Sous 64, les numéros fixes de départ : armes 1
    à 4 (`StarterItem` = modèle + 1) ; viseurs 17 à 22 (`16 + (uint)Optic`, étape 11). Les chargeurs (créateur `Host`)
    ne peuvent pas entrer en collision ;
  - test EditMode `ItemSerialsTests.FirstFree_AboveStartersAndOptics` : `FirstFree > StarterItem(_, Shotgun).Serial`
    et `FirstFree > 16 + nombre de viseurs` ;
    - `int CopyLimit` : `SettingId.CopiesPerModel` si l'étape 6 est là, sinon `RackRules.DefaultCopies` (voir les précisions, point 2) ;
    - `int CopiesOf(WeaponId model)` : portées plus au sol avec `OwnerPlayer == OwnerClientId` ;
    - `bool TakeFromRack(WeaponId model, HandSide hand)` : `CanTake`, puis `WeaponState.CreateDefault(Ids.Next(), spec)`,
      `TryAdd`, prise par la poignée, `Publish` ;
    - `bool ReturnToRack(ItemId item)` : `Remove`, prise vidée, `Publish`, puis `ReturnedToRackRpc(item)` vers l'hôte,
      qui fait `ServerForget` et `_carried.Forget` ;
    - hôte : à chaque `Loadout.OnValueChanged`, un numéro créé pour ce joueur par lui-même qui n'a jamais été vu
      (ni porté, ni au sol) est compté. S'il dépasse `CopyLimit`, l'hôte envoie `RackRefusedRpc(uint item)` ;
    - propriétaire, `RackRefusedRpc` : `Remove`, prise vidée, `Publish`.
  - `WeaponFiring` : sur `Loadout.OnValueChanged`, les numéros sortis du LoadoutNet sont retirés de `_fire`,
    `_serverShots` et `_serverReloadEnd`. `TryModelOf` ne consulte `Inventory` que si `IsOwner`.
  - `ModelShortcuts.GiveFromRack` appelle désormais `TakeFromRack`.

- [ ] **Étape 1 : tests**
  - `RackRulesTests` :
    - `CanTake_UnderLimit_FreeHand` ;
    - `CanTake_AtLimit_CountsGround` (1 porté + 1 au sol avec une limite de 2 : refus) ;
    - `CanTake_BusyHand_Refused` ;
    - `CanTake_FiveCarried_Refused`.
  - `RackTests` :
    - `TakeTwoRifles_ThirdRefused_ReturnOne_TakeAgain` (limite 2 ; la main gauche prend, la droite range au dos, etc.) ;
    - `NewCopy_HasFreshNumber_AndHostLoadsIt` : numéro de série ≥ `ItemSerials.FirstFree` (64), et chambre pleine chez l'hôte ;
    - `ClientHasOwnLimit` : l'hôte a 2 fusils d'assaut, le client peut encore en prendre 2 ;
    - `ForgedCopyOverLimit_HostRefuses_OwnerDropsIt` : le client ajoute un troisième fusil d'assaut directement dans
      `Inventory` puis publie. Il disparaît de son inventaire ;
    - `Firing_PurgesStateOfReturnedWeapon` : tirer, reposer, puis `WeaponFiring` n'a plus d'entrée pour ce numéro
      (accès interne exposé pour le test par `internal` + `InternalsVisibleTo`, déjà en place pour les tests).
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite** et suites complètes.
- [ ] **Étape 5 : commit** `feat(râtelier): prendre un exemplaire, le reposer, limite par joueur`.

### Tâche 8 : râtelier dans la scène et dans la main

**Fichiers :** créer `Runtime/Range/WeaponRack.cs` ; modifier `Editor/SceneBuilder.cs` (`BuildRacks`),
`Editor/RangeDecor.cs` (maillage), `Runtime/Player/HandInteraction.cs`, `Runtime/Weapons/WeaponRig.cs`,
`Editor/VisualPreview.cs` (`CaptureRack`) ; tests dans `RackTests`.

**Interfaces :**
- Produit :
  - `class WeaponRack : MonoBehaviour` :
    - `static readonly List<WeaponRack> All` ;
    - `Transform[] Slots` (un par `WeaponId`, dans l'ordre du catalogue) ;
    - `WeaponId? SlotAt(Vector3 palm, float reach)` ;
    - `bool Near(Vector3 palm, WeaponId model, float reach)` ;
    - `void Refresh(PlayerLoadout local)` : copie grisée (matériau atténué) quand `CanTake` est faux pour la main la
      plus proche. Les copies sont construites par `WeaponDisplay.BuildCopy`, sans collider de prise ;
  - `SceneBuilder.BuildRacks` : un râtelier par poste, en `x = (i − 2)·LaneWidth + 1,25`, `z = −1,4`, tourné vers le
    centre du couloir. Il est derrière la ligne de tir et contre le séparateur de droite. Position à valider sur la
    capture ;
  - `HandInteraction.GripPressed` : `weaponWheel.TryGrab` → **`TryRack`** (main libre, emplacement à `GrabReach`) →
    `rail.TryGrabMounted` → `rig.TryGrabWeapon` → `TryDraw` → `TryPickUp` → douille ;
  - lâcher (`WeaponRig.ReleaseWeapon`) : si la dernière main lâche l'arme à `ReturnReach` de l'emplacement de son
    modèle sur un râtelier, alors `ReturnToRack`, avant l'étui et le sol.

- [ ] **Étape 1 : tests** (`RackTests`, avec un `WeaponRack` construit dans le test) :
  - `GripAtShotgunSlot_PutsNewShotgunInHand` ;
  - `ReleaseNearOwnSlot_ReturnsToRack_ElsewhereDrops` ;
  - `SlotGreyed_AtLimit_ForLocalPlayerOnly`.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter**, puis `BuildAll` et retrait du bruit de génération.
- [ ] **Étape 4 : réussite**, puis `VisualPreview.CaptureRack` (sans `-nographics`) : vue du poste depuis le joueur et
  vue de trois quarts. Lire les images : le râtelier ne doit pas être dans l'axe de tir, et les copies ne doivent pas se
  traverser.
- [ ] **Étape 5 : commit** `feat(râtelier): un râtelier par poste, prise et dépôt à la main`.

### Tâche 9 : rappel d'arme à plus de 10 m, menu X

**Fichiers :** créer `Core/RecallRules.cs`, `Tests/EditMode/RecallRulesTests.cs` ; modifier `Runtime/UI/WeaponWheel.cs`,
`PlayerLoadout.cs` ; créer `Tests/PlayMode/RecallTests.cs` (hôte + 1 client, `UseFreePort`).

**Interfaces :**
- Produit :
  - `static class RecallRules` :
    - `const float MinDistance = 10f, ServerSlack = 1f` ;
    - `static bool CanRecall(ulong carrier, ulong me, float distance, bool handFree)` :
      `carrier == me && distance > MinDistance && handFree` ;
    - côté hôte, la distance est mesurée de la tête du demandeur à l'arme, avec `MinDistance − ServerSlack`.
  - `PlayerLoadout.Recall(DroppedWeapon w, HandSide hand)` : `CanRecall`, puis le même chemin que `PickUp`
    (`GripPart.Grip`) avec `recall: true`. L'hôte refuse si le porteur n'est pas le demandeur ou si l'arme est trop
    près ;
  - `WeaponWheel` : une case par arme portée (`Inventory.All`, triées par modèle puis numéro), puis une case par arme
    au sol dont on est le porteur (`DroppedWeapon.On(NetworkManager)`, `OwnerPlayer == OwnerClientId`). Le détail
    affiche la distance (« 12 m ») ou « à moins de 10 m », grisé. `TryGrab` sur une case de rappel appelle `Recall`.
    `Where` n'a plus de cas « réserve » ni « au sol ».

- [ ] **Étape 1 : tests**
  - `RecallRulesTests` :
    - `Over10m_Own_FreeHand_True` ;
    - `Under10m_False` ;
    - `OtherCarrier_False` ;
    - `BusyHand_False`.
  - `RecallTests` :
    - `DroppedAt12m_Recall_ArrivesInHand` ;
    - `DroppedAt8m_SlotGreyed_RecallRefused` ;
    - `TwoRiflesOnGround_DistinctSlots` ;
    - `Recall_OtherPlayersWeapon_Refused` : le client n'a pas de case pour l'arme de l'hôte, et un `ClaimDroppedRpc`
      forgé avec `recall` est refusé ;
    - `Wheel_ListsOnlyCarriedPlusRecall`.
- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite**.
- [ ] **Étape 5 : suites complètes** EditMode et PlayMode, avec `UseFreePort` sur toute `NetcodeIntegrationTest`.
  Commit `feat(rappel): rappeler une arme à soi tombée à plus de 10 m`.

## Hors périmètre

- Réglage de la limite d'exemplaires dans le menu (étape 6 ; d'ici là, `PlayerLoadout.CopyLimit`).
- Présentoir de viseurs et viseurs physiques (étape 11). Une arme reposée emporte son viseur, et l'`OpticInventory` ne
  change pas.
- Bacs par type de munition (étape 5).
- Prise dans la main ou l'étui d'un autre joueur : refusée par la règle (au sol seulement), rien à coder.
