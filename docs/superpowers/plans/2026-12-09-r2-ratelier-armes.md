# R2 : râtelier d'armes — plan

> **Pour les agents :** sous-skill requis : superpowers:executing-plans (une seule session, pas d'agents).
> Remplace `2026-12-07-etape9-ratelier.md` (écrit avant les chargeurs et en supposant deux armes en main).

**But :**
- un râtelier par poste donne des exemplaires neufs ;
- la réserve et le menu X disparaissent ;
- en réel comme en créatif, on porte **2 armes longues + 1 pistolet** (le sac créatif viendra en R4) ;
- une arme au sol appartient à son dernier porteur et se ramasse par n'importe qui, avec ses balles ;
- en créatif, une arme à soi à plus de 10 m se rappelle depuis la tablette ≡.

**Architecture :**
- **Règles en Core**, testées en EditMode : inventaire plafonné, `RackRules`, `RecallRules`, `CarryTracker`, transfert
  dans `MagazineLedger`.
- **Arme au sol** : elle sort de l'inventaire ; `DroppedWeapon` porte son état visible (`WeaponSlotNet`) et son porteur.
- **Prise réservée par l'hôte** : toute prise d'une arme au sol, ramassage ou rappel, passe par lui ; le premier arrivé
  l'emporte. Le chargeur engagé et la chambre passent du registre de l'ancien porteur à celui du nouveau.
- **Râtelier** : objet de scène local, sans réseau. Prendre crée un numéro chez le propriétaire (`PlayerLoadout.Ids`, à
  partir de 64) ; l'hôte compte les exemplaires et refuse au-delà de la limite.

**Tech :** Unity 6000.4.10f1, NGO 2, NUnit EditMode/PlayMode.

**Spec :** `docs/superpowers/specs/2026-12-09-rateliers-sac-design.md`.

## Contraintes globales

- `ItemId` d'une arme : il ne change jamais. Le porteur est tenu à part : inventaire de celui qui la porte,
  `DroppedWeapon.Carrier` au sol.
- Exemplaires par joueur et par modèle : `SettingId.CopiesPerModel` (1 à 5, 2 par défaut ; existe déjà). Ils sont comptés
  portés + au sol avec `Carrier == joueur`.
- Départ : pistolet à la cuisse, fusil d'assaut dans le dos à droite, précision dans le dos à gauche. **La pompe est au
  râtelier** ; `StarterItem(_, Shotgun)` (numéro 3) reste réservé.
- Rappel : créatif seulement ; plus de 10 m (hôte : 9 m de marge) ; seulement ses propres armes ; l'arme va dans un étui
  libre qui l'accepte, sinon refus.
- Après `BuildAll` : `git checkout -- ButtonRed.mat LampLensOn.mat Range.unity RangeVolume.asset`, sauf si la scène
  change pour de vrai (râteliers, point d'apparition) : alors on commite `Range.unity`.
- Une commande de test : `tools/run-tests.sh EditMode|PlayMode [Classe]`. Un commit par tâche sur `feat/ratelier`.
  Jamais de push.

## Review Focus

1. Deux joueurs saisissent la même arme au sol dans la même image : un seul l'obtient ; la main de l'autre se vide, sans
   arme fantôme. (Tâche 2.)
2. Le LoadoutNet du nouveau porteur arrive chez l'hôte avant la prise : le registre ne crée pas de chargeur neuf
   gratuit. (Tâche 2, `PickedUp_LoadoutFirst_NoFreshMagazine`.)
3. Une arme reprise par un autre ne peut plus être lâchée ni rappelée par l'ancien porteur. (Tâches 2 et 5.)
4. Exemplaire forgé au-delà de la limite : l'hôte refuse, et le propriétaire le perd. (Tâche 3.)
5. Arme tombée hors du monde : elle disparaît (on en reprend une au râtelier), sans erreur. (Tâche 2.)

---

### Tâche 1 : plus de réserve ni de menu X ; l'arme au sol sort de l'inventaire

**Fichiers :** `Core/Enums.cs`, `Core/WeaponInventory.cs`, `Runtime/Net/NetStates.cs`, `Runtime/Weapons/PlayerLoadout.cs`,
`Runtime/Weapons/DroppedWeapon.cs`, `Runtime/Player/HandInteraction.cs`, `Runtime/UI/WeaponWheel.cs` (supprimé),
`Runtime/Net/PlayerPrefabFactory.cs`, `Editor/*` (références au menu X), tests (`InventoryTests`, `HolsterTests`,
`LoadoutNetTests`, `WheelTests`, `ModelShortcuts` et les usages de la pompe).

**Interfaces produites :**
- `enum WeaponLocation : byte { Hand, BackLeft, BackRight, Thigh }`.
- `WeaponInventory` :
  - `const int MaxLongGuns = 2, MaxPistols = 1` ;
  - `bool CanCarry(WeaponId model)` : place libre dans sa catégorie ;
  - `bool TryAdd(WeaponState s)` : `CanCarry`, numéro absent ; l'arme tenue va dans un étui libre qui l'accepte (il en
    reste toujours un, puisque les plafonds valent le nombre d'étuis) ; la nouvelle arrive en main ;
  - `WeaponState Remove(ItemId)` : null si absente ;
  - `bool TryStore(WeaponState s)` : dans un étui libre qui l'accepte ;
  - `int CountOf(WeaponId)`.
  - Disparaissent : `Drop`, `TryPickUp`, `Recover`, `Stored`, et `TryTake` en public (il reste privé, pour `TryDraw`).
- `LoadoutNet.Location(ItemId) → WeaponLocation?` (null si inconnue).
- `DroppedWeapon` :
  - `Init(ItemId item, WeaponId model, ulong carrier, WeaponSlotNet slot, Vector3 v, Vector3 w)` ;
  - `ulong Carrier`, qui remplace `OwnerPlayer` ;
  - `WeaponSlotNet Slot` ;
  - `static WeaponState StateFrom(DroppedWeapon)` ;
  - le visuel se construit depuis `Slot`, avec les prefabs du `WeaponRig` de n'importe quel joueur.
- `PlayerLoadout.ReleaseHeld` : l'arme lâchée sort de l'inventaire et part dans `SpawnDroppedRpc(item, model, slot, …)`.
- `PickUp` reste réservé à son porteur jusqu'à la tâche 2, et passe par `TryAdd(StateFrom(w))`.
- Test : `ModelShortcuts.Equip(l, Shotgun, hand)` ajoute un exemplaire par `TryAdd` (remplacé par `TakeFromRack` à la
  tâche 3).
- Le menu X disparaît : `WeaponWheel`, `GrabOrder.Wheel`, `PlayerInputs.WeaponPanelPressed` (X n'a plus d'action) et
  les lignes du README.

- [ ] **Étape 1 : tests** (`InventoryTests`) :
  - `Start_ThreeWeapons_ShotgunNotCarried` ;
  - `TryAdd_IntoHand_HeldGoesToHolster` ;
  - `TryAdd_ThirdLongGun_OrSecondPistol_Refused` ;
  - `Remove_ReturnsState_AndFreesSlot` ;
  - `TryStore_AcceptingFreeHolster_ElseFalse` ;
  - `LoadoutNetTests.Location_Unknown_IsNull` ;
  - PlayMode `BodyStorageTests.Drop_LeavesInventory_DroppedCarriesSlot` (fusil avec point rouge et mode rafale lâché :
    absent de l'inventaire et du LoadoutNet ; au sol, `Slot.Optic == RedDot` et le mode est rafale ; ramassé, il
    revient avec les deux).
- [ ] **Étape 2 : échec**, puis **implémenter**, puis adapter les tests existants jusqu'à une compilation propre.
- [ ] **Étape 3 : suites EditMode et PlayMode vertes** ; commit `feat(R2): plus de réserve ni de menu X, 2 armes longues + 1 pistolet, l'arme au sol porte son état`.

### Tâche 2 : ramasser l'arme d'un autre, prise réservée par l'hôte, munitions qui suivent

**Fichiers :** `Core/CarryTracker.cs` (nouveau), `Core/MagazineLedger.cs`, `Runtime/Weapons/PlayerMagazines.cs`,
`PlayerLoadout.cs`, `DroppedWeapon.cs`, `HandInteraction.cs` (le filtre de porteur de `TryPickUp` disparaît) ;
tests : `CarryTrackerTests`, `MagazineTransferTests` (EditMode), `GroundPickUpTests` (PlayMode, hôte + 1 client,
`UseFreePort`).

**Interfaces produites :**
- `CarryTracker` :
  - `const float GraceSeconds = 2f` ;
  - `Observe(IEnumerable<ItemId> carried, float time)` ;
  - `bool Carried(ItemId, float time)` : porté maintenant, ou parti depuis moins de 2 s ;
  - `Forget(ItemId)`.
- `MagazineLedger` :
  - `(ChamberState chamber, MagazineState inserted) DetachWeapon(ItemId)` : null, null si l'arme est inconnue ;
  - `AttachWeapon(ChamberState, MagazineState)` : remplace tout état présent pour cette arme ;
  - `ForgetWeapon(ItemId)` : retire la chambre et le chargeur inséré.
- `PlayerMagazines` :
  - `bool ServerHandOver(ItemId weapon, PlayerMagazines to)` ;
  - `void ServerForget(ItemId)` ;
  - `EnsureWeapons` ne crée **pas** d'état neuf pour une arme connue d'un autre registre ou présente au sol.
- `PlayerLoadout` :
  - `AcceptDropRequest(ItemId item, bool carriedBySender, IEnumerable<ItemId> onGround)` ;
  - hôte : `CarryTracker _carried`, alimenté par `Loadout.OnValueChanged` ;
  - `PickUp` : pour toute arme au sol, il prédit (`TryAdd`, prise, `Publish`, `Hide`) puis envoie
    `ClaimDroppedRpc(ulong netId, uint item, bool recall)`.
  - Hôte, prise acceptée : `Despawn`, et `ServerHandOver` si l'ancien porteur n'est pas le preneur.
  - Hôte, prise refusée : `ClaimRefusedRpc(item)` ; le propriétaire fait `Remove`, vide la prise et `Publish`, puis la
    copie au sol réapparaît.
  - `DespawnDroppedRpc` et `RecoverDropped` disparaissent. Sous `LostBelowY`, l'hôte fait `Despawn` +
    `ServerForget`.

- [ ] **Étape 1 : tests** :
  - `CarryTrackerTests` : `CarriedNow_True`, `RecentlyCarried_StillAccepted` (t + 1,9 s), `GoneLongAgo_False`
    (t + 2,1 s), `Forget_RemovesImmediately` ;
  - `MagazineTransferTests` : `Detach_ThenAttach_KeepsRoundsChamberAndMagazineId`, `Attach_ReplacesFreshState`,
    `Detach_Unknown_IsNull`, `Forget_RemovesChamberAndInsertedOnly`, `Shotgun_TubeTravelsWithWeapon` ;
  - `GroundPickUpTests` :
    - `ClientPicksHostsDroppedWeapon_WithStateNumberAndRounds` : l'hôte tire 5 balles, lâche son fusil avec le point
      rouge ; le client le ramasse ; même numéro et même viseur ; le miroir du client montre 24 + 1 ; le registre de
      l'hôte n'a plus l'arme ;
    - `PickedUp_LoadoutFirst_NoFreshMagazine` ;
    - `TwoPlayers_GrabSameGroundWeapon_OnlyOneGetsIt` ;
    - `PickedByOther_FormerCarrierCannotDropIt` ;
    - `FellBelowWorld_Despawned_AndForgotten`.
- [ ] **Étape 2 : échec · implémenter · réussite**, puis les suites ; commit `feat(R2): ramasser l'arme d'un autre, prise réservée par l'hôte, balles comprises`.

### Tâche 3 : prendre au râtelier et reposer (règles et réseau)

**Fichiers :** `Core/RackRules.cs`, `Core/ItemSerials.cs` (nouveaux), `PlayerLoadout.cs`, `WeaponFiring.cs`,
`ModelShortcuts.cs` ; tests `RackRulesTests`, `ItemSerialsTests` (EditMode), `RackTests` (PlayMode, hôte + 1 client).

**Interfaces produites :**
- `ItemSerials.FirstFree = 64`.
- `RackRules` :
  - `const float GrabReach = 0.12f, ReturnReach = 0.25f` ;
  - `static bool CanTake(int copiesOfModel, int limit, bool canCarry)`.
- `PlayerLoadout` :
  - `ItemIdAllocator Ids` : créé chez le propriétaire, `new ItemIdAllocator(OwnerClientId, ItemCreator.Owner, ItemSerials.FirstFree)` ;
  - `int CopyLimit` : `SessionSettings.CurrentValues.Get(SettingId.CopiesPerModel)` ;
  - `int CopiesOf(WeaponId)` ;
  - `bool CanTakeFromRack(WeaponId)` ;
  - `bool TakeFromRack(WeaponId model, HandSide hand)` : `CanTake`, puis `CreateDefault(Ids.Next())`, `TryAdd`, prise par
    la poignée, `Publish` ;
  - `bool ReturnToRack(ItemId)` : `Remove`, prise vidée, `Publish`, puis `ReturnedToRackRpc` ; l'hôte fait
    `ServerForget` et `_carried.Forget`.
  - Hôte, à chaque changement de LoadoutNet : une arme créée par ce joueur (série ≥ 64), jamais vue, qui fait dépasser
    la limite → `RackRefusedRpc(item)` ; le propriétaire fait `Remove`, vide la prise et `Publish`.
- `WeaponFiring` purge `_fire` / `_serverShots` des numéros sortis du LoadoutNet (accès `internal` pour le test).
- `ModelShortcuts.Equip(l, Shotgun, hand)` appelle `TakeFromRack`.

- [ ] **Étape 1 : tests** :
  - `RackRulesTests` : `UnderLimit_True`, `AtLimit_False`, `CannotCarry_False` ;
  - `ItemSerialsTests.FirstFree_AboveStartersAndOptics` (> 4 et > 16 + nombre de viseurs) ;
  - `RackTests` :
    - `TakeShotgun_NewNumber_LoadedByHost` (série ≥ 64, chambre pleine) ;
    - `TwoShotguns_ThirdRefused_ReturnOne_TakeAgain` ;
    - `CopiesOnGroundCount` ;
    - `ClientHasOwnLimit` ;
    - `ForgedCopyOverLimit_HostRefuses_OwnerLosesIt` ;
    - `Return_ForgetsAmmo_AndFiringState`.
- [ ] **Étape 2 : échec · implémenter · réussite**, puis les suites ; commit `feat(R2): prendre un exemplaire au râtelier, le reposer, limite par joueur`.

### Tâche 4 : le râtelier dans la scène et à la main ; apparition à côté

**Fichiers :** `Runtime/Range/WeaponRack.cs` (nouveau), `Editor/SceneBuilder.cs` (`BuildRacks`, point d'apparition),
`Editor/RangeDecor.cs` (maillage), `HandInteraction.cs`, `Runtime/Weapons/WeaponRig.cs` (lâcher), `Editor/VisualPreview.cs`
(`CaptureRack`) ; tests dans `RackTests`, `ScoreboardSceneTests` (ou un test de scène voisin).

**Interfaces produites :**
- `WeaponRack : MonoBehaviour` :
  - `static readonly List<WeaponRack> All` ;
  - `Transform[] Slots` (un par `WeaponId`, ordre du catalogue) ;
  - `WeaponId? SlotAt(Vector3 palm, float reach)` ;
  - `bool Near(Vector3 palm, WeaponId model, float reach)` ;
  - `void Refresh(PlayerLoadout local)` : copie grisée si `CanTakeFromRack` est faux. Les copies viennent de
    `WeaponDisplay.BuildCopy`, sans collider.
- `GrabOrder.Rack = 550` : après l'arme tenue, avant les étuis ; main sans arme.
- Lâcher de la dernière main à `ReturnReach` de l'emplacement de son modèle : `ReturnToRack`, avant l'étui et le sol.
- **Scène** : un râtelier par poste, debout derrière la ligne de tir à droite du poste,
  `x = (i − 2)·LaneWidth + 1,2`, `z = −1,2`, tourné vers le centre du poste. Le rig apparaît en `(0,4 ; 0 ; −1,0)`.
  Position à valider sur la capture.

- [ ] **Étape 1 : tests** :
  - `GripAtShotgunSlot_PutsNewShotgunInHand` ;
  - `ReleaseNearOwnSlot_ReturnsToRack_ElsewhereDrops` ;
  - `SlotGreyed_AtLimit` ;
  - scène : 5 râteliers, aucun dans l'axe de tir, rig à moins de 1,2 m du râtelier central.
- [ ] **Étape 2 : échec · implémenter · `BuildAll` · réussite**, puis capture `VisualPreview.CaptureRack` (sans
  `-nographics`), à lire avant de commiter.
- [ ] **Étape 3 : suites** ; commit `feat(R2): un râtelier par poste, prise et dépôt à la main, apparition à côté`.

### Tâche 5 : rappel en créatif depuis la tablette

**Fichiers :** `Core/RecallRules.cs` (nouveau), `Core/TabletMenuModel.cs` (page « Armes », créatif seulement),
`Runtime/UI/MenuTablet.cs`, `Runtime/Player/MenuHands.cs`, `PlayerLoadout.cs` ; tests `RecallRulesTests`,
`TabletMenuModelTests` (EditMode), `RecallTests` (PlayMode).

**Interfaces produites :**
- `RecallRules` :
  - `const float MinDistance = 10f, ServerSlack = 1f` ;
  - `static bool CanRecall(GameMode mode, ulong carrier, ulong me, float distance, bool canStore)`.
- `TabletMenuModel` :
  - page `MenuPage.Armes`, visible seulement en créatif ;
  - une ligne par arme à soi au sol (modèle, distance « 12 m », grisée à moins de 10 m) ;
  - bouton `TabletButtonKind.Recall`.
- `PlayerLoadout.Recall(DroppedWeapon w)` : `CanRecall`, puis `TryStore(StateFrom(w))`, `Publish`, `Hide`, et
  `ClaimDroppedRpc(…, recall: true)`. L'hôte vérifie : mode créatif, porteur = demandeur, distance tête → arme
  > 9 m.

- [ ] **Étape 1 : tests** :
  - `RecallRulesTests` : `Creative_Over10m_Own_True`, `Real_False`, `Under10m_False`, `OtherCarrier_False`,
    `NoHolster_False` ;
  - `TabletMenuModelTests.ArmesPage_OnlyInCreative` ;
  - `RecallTests` : `DroppedAt12m_Recall_BackInHolster`, `DroppedAt8m_RowGreyed`,
    `ForgedRecall_OtherPlayersWeapon_Refused`.
- [ ] **Étape 2 : échec · implémenter · réussite**, puis les suites complètes. README : râtelier, rappel, X libre.
  Commit `feat(R2): rappel d'une arme à plus de 10 m depuis la tablette (créatif)`, puis fusion `--ff-only` dans
  `feat/proto-vr` et `master`.

## Hors périmètre

- Sac d'inventaire (R4).
- Viseurs physiques et casiers (R3). Une arme reposée emporte son viseur ; `OpticInventory` ne change pas en R2.
- Deux armes en main.
