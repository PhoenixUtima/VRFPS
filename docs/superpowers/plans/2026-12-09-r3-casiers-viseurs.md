# R3 — Casiers de viseurs, viseurs qui tombent, menu Y supprimé : plan

> Exécution : en ligne, dans cette session (pas de sous-agents, consigne de l'utilisateur). Cases `- [ ]` à cocher.

**But :** les viseurs se prennent dans un casier à côté du râtelier, se montent sur le rail, tombent au sol quand on
les lâche ailleurs et se ramassent ; le bouton Y ne fait plus rien.

**Architecture :** plus d'inventaire de viseurs rangés (le sac viendra en R4). Un viseur est soit **monté** (dans le
`WeaponState` de son arme, comme aujourd'hui), soit **tenu** (local, `RailMount`), soit **au sol** (`DroppedOptic`,
objet réseau simulé par l'hôte, calqué sur `DroppedMagazine`). Les casiers (`OpticLocker`, objet local comme
`WeaponRack`) créent un viseur tenu ; un viseur tenu relâché devant son casier disparaît.

**Pile :** Unity 6000.4.10f1, NGO 2, tests NetcodeIntegrationTest.

**Conception :** `docs/superpowers/specs/2026-12-09-rateliers-sac-design.md` (étape 3).

## Contraintes globales

- Viseurs **personnels** : seul leur propriétaire ramasse un viseur au sol ; l'hôte refuse sans erreur les autres.
- **4 viseurs au sol au plus par joueur** (`SettingId.DetachedOptics`, 1 à 8, 4 par défaut, réglage de l'hôte, rendu
  actif) : au-delà, le plus ancien **posé** disparaît. Tombé sous `DroppedWeapon.LostBelowY` : il disparaît.
- Un viseur au sol ou tenu ne relie jamais la caméra de lunette ni le HUD (seul `OpticMount.Current` le fait).
- Reposer une arme au râtelier : elle disparaît **avec son viseur** (conforme à la conception ; le choix provisoire
  de R2 qui rendait le viseur à l'inventaire tombe avec l'inventaire).
- Départ : viseurs montés par défaut (point rouge, holo, ×8) ; ×4, vision nocturne et thermique sont dans les casiers.
- Réglages de réticule et palette : **restent par type** (`SightSettingsNet`) ; pas de numéro de viseur (YAGNI : un
  viseur au sol est identifié par son `NetworkObject`, son propriétaire par une `NetworkVariable`).
- Éditions de fichiers en Python : `open(..., newline='')` (garder LF/CRLF d'origine).
- Après `BuildAll` : remettre `ButtonRed.mat`, `LampLensOn.mat`, `RangeVolume.asset` ; commiter `Range.unity` à la tâche 3.
- `tools/run-tests.sh EditMode|PlayMode [Classe]` ; un commit par tâche sur `feat/ratelier` ; jamais de push.

## Review Focus

1. Viseur ramassé puis refusé par l'hôte (déjà disparu, évincé au même moment) : la main se vide, la copie réapparaît
   si elle existe encore, pas de viseur fantôme. (Tâche 2, `Claim_Refused_HandEmpties`.)
2. Cinquième viseur posé alors qu'un ramassage du plus ancien est en route : un seul des deux gagne, sans erreur.
   (Couvert par la vérification « encore apparu » de l'hôte.)
3. Arme ramassée par un autre avec un viseur monté : le viseur part avec l'arme ; s'il le démonte, il devient le sien.
4. Main qui tient un viseur et passe devant le casier d'un autre type : il tombe, il ne disparaît pas.
   (Tâche 3, `ReleaseAtOtherLocker_Drops`.)
5. Viseur tenu au moment où l'on lâche l'arme : rien ne se monte sur une arme au sol ; le viseur reste tenu.

---

### Tâche 1 : plus de menu Y ni de viseurs rangés

**Fichiers :**
- supprimer `Runtime/UI/OpticWheel.cs`, `Runtime/UI/RadialMenu.cs`, `Core/RadialSelection.cs` (+ .meta),
  `Tests/EditMode/RadialSelectionTests.cs`, les tests Y de `Tests/PlayMode/WheelTests.cs` ;
- `PlayerInputs` (bouton Y, `OpticPanelPressed`), `HandInteraction` (`ToggleOpticWheel`), `PlayerPrefabFactory`,
  `PrefabBuilder`, `MenuSounds` (sons de la roue), `RigLocomotion` (`StickMenuOpen`) ;
- `Core/OpticInventory.cs` remplacé par `Core/OpticRules.cs` ; `PlayerLoadout.Optics` retiré ; `ReturnToRack` ne
  détache plus rien ; `RailMount` : démonter → tenu ; tenu relâché hors rail → disparaît (provisoire, tâche 2) ;
- noms des viseurs : `WeaponCatalog.OpticName(Optic)` (repris d'`OpticWheel.Name`).

**Interfaces produites :**
- `OpticRules.TryAttach(WeaponState weapon, Optic optic, float railPos) : bool` — refuse `None` et l'incompatible ;
  remplace le viseur monté ; RailPos bornée au rail.
- `OpticRules.Detach(WeaponState weapon) : Optic` — renvoie le viseur retiré (`None` s'il n'y en avait pas).
- `RailMount.BeginCarry(HandSide, Optic)` inchangé ; `RailMount.Release(HandSide, Vector3 velocity)`.

- [ ] Tests : `OpticRulesTests` (Attach_Compatible_ClampsRail, Attach_ReplacesMounted, Attach_None_Refused,
  Detach_ReturnsOptic_LeavesNone) ; `InventoryTests`/`NightVisionTests`/`SightAssetsTests` adaptés ;
  `RackTests.Return_RemovesWeaponWithItsOptic` ; `WheelTests.DetachThenReleaseInAir_HandEmpties`.
- [ ] Échec, implémentation, `BuildAll` (prefab joueur), suites ; commit `feat(R3): plus de menu Y ni de viseurs rangés`.

### Tâche 2 : le viseur tombe, se ramasse, limite au sol

**Fichiers :** `Runtime/Sights/DroppedOptic.cs`, `Runtime/Sights/OpticDrops.cs` (nouveaux) ; `RailMount`,
`HandInteraction` (`GrabOrder.DroppedOptic`), `PlayerPrefabFactory`, `PrefabBuilder` (prefab `DroppedOptic`),
`SceneBuilder` (liste des prefabs réseau), `SessionRules` (`DetachedOptics` actif), `AmmoSettings`/réglages lus par
l'hôte ; `WeaponDisplay.BuildOpticCopy`.

**Interfaces produites :**
- `DroppedOptic` : `Configure(GameObject)`, `Init(Optic type, ulong owner, Vector3 v, Vector3 w)`, `Type`,
  `OwnerPlayer`, `DroppedOrder` (hôte), `static On(NetworkManager)`, `Distance(Vector3 palm)`, `Hide()`, `Show()`.
- `OpticDrops` (sur le joueur) : `DroppedOptic DroppedPrefab` ; propriétaire `Drop(Optic, Pose, v, w)`,
  `bool PickUp(DroppedOptic, HandSide)` ; hôte `int GroundLimit` (réglage `DetachedOptics`).
- `RailMount.Release` : sans accroche, appelle `OpticDrops.Drop` avec la vitesse de la main.

- [ ] Tests PlayMode `OpticDropTests` (hôte + 1 client) : `Released_FallsAndClientSeesIt`,
  `FifthDrop_OldestPlacedVanishes`, `PickUp_Own_CarriedThenMounted`, `OtherPlayersOptic_NotPickedUp_ForgedRefused`,
  `Claim_Refused_HandEmpties`, `FellBelowWorld_Vanishes`, `DroppedScope_NeverBindsCamera`.
- [ ] Échec, implémentation, `BuildAll`, suites ; commit `feat(R3): le viseur lâché tombe, se ramasse, 4 au sol au plus`.

### Tâche 3 : casiers de viseurs dans la scène

**Fichiers :** `Runtime/Range/OpticLocker.cs` (nouveau, comme `WeaponRack`), `Core/GrabChain.cs`
(`GrabOrder.Locker = 560`), `HandInteraction`, `RailMount.Release` (casier avant le sol), `SceneBuilder`
(`BuildLockers`, apparition), `VisualPreview.CaptureLockers`, README.

**Interfaces produites :**
- `OpticLocker` : `static List<OpticLocker> All`, `Transform[] Slots` (un par viseur, `Optic` 1 à 6),
  `CreateSlots()`, `static CreateForTests(pos, rot)`, `Optic? SlotAt(palm, reach)`, `bool Near(palm, optic, reach)`,
  `static AnySlotAt`, `static AnyNear`, `BuildCopies(OpticView[] prefabs)`.
- Portées : `RackRules.GrabReach` (12 cm) pour prendre, `RackRules.ReturnReach` (25 cm) pour reposer.

- [ ] Tests : `LockerSceneTests.FiveLockers_NextToRacks_RigBetween` (5 casiers, 6 cases, chaque casier à moins de
  1,5 m d'un râtelier, apparition à moins de 1,5 m du casier central) ; PlayMode `LockerHandTests` :
  `GripAtThermalSlot_CarriesThermal`, `GripWithWeaponHand_TakesNothing`, `ReleaseAtOwnSlot_Deleted`,
  `ReleaseAtOtherLocker_Drops`, `CarriedThenMounted_OnHeldWeapon`.
- [ ] Échec, implémentation, `BuildAll`, capture lue avant commit, suites, README (casiers, Y libre, viseur qui
  tombe) ; commit `feat(R3): casiers de viseurs à côté du râtelier`, puis fusion `--ff-only` dans `feat/proto-vr` et
  `master`.

## Hors périmètre

Sac (R4) ; viseurs numérotés avec leurs propres réglages ; viseur tenu vu par les autres (il reste local).
