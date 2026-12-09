# R4 — Sac d'inventaire : plan

> Exécution : en ligne, dans cette session (pas de sous-agents, consigne de l'utilisateur). Cases `- [ ]` à cocher.

**But :** une main vide gardée 3 s derrière le bas du dos ouvre devant soi un sac qui suit le joueur. En réel, on y
range viseurs, chargeurs et cartouches de chasse dans un quadrillage de 8 × 6 places. En créatif, il est sans limite,
avec des pages armes, chargeurs et viseurs.

**Architecture :**
- **Le sac ne se voit que chez son propriétaire**, comme la tablette.
- **Ce qui compte les munitions reste à l'hôte**, dans le registre des munitions :
  - un chargeur rangé passe en `MagLocation.Bag` et garde ses balles ;
  - les cartouches de chasse rangées sont un compteur `BagShells`.
- **Le reste est local au propriétaire**, comme les casiers en R3 :
  - les viseurs rangés ;
  - les armes du sac créatif ;
  - la place de chaque objet dans le quadrillage.
- **`InventoryBag` (Core) fait les calculs :** places occupées, première place libre, pages, passage de mode, et
  réalignement sur le registre.
- **`PlayerBag` (Runtime) fait le reste :** geste, vue, prises, lâchers, envois à l'hôte.

**Pile :** Unity 6000.4.10f1, NGO 2, tests NetcodeIntegrationTest.

**Conception :** `docs/superpowers/specs/2026-12-09-rateliers-sac-design.md` (étape 4, « Mes choix »).

## Contraintes globales

- **Réel :** 8 colonnes × 6 rangées, objets jamais tournés, première place libre (gauche → droite, haut → bas), pas
  d'arme.
  - Places, en colonnes × rangées :
    - chargeur de pistolet 1 × 2, de fusil d'assaut 2 × 3, de précision 2 × 2 ;
    - cartouche de chasse 1 × 1 ;
    - point rouge 2 × 2, holo 2 × 3, ×4 2 × 4, ×8 2 × 5 ;
    - vision nocturne et thermique 3 × 3.
  - Pas de place : vibration, l'objet reste en main.
- **Créatif :** sans limite, armes comprises. Trois pages : ARMES, CHARGEURS (cartouches comprises), VISEURS.
- **Réel → créatif :** tout reste.
- **Créatif → réel :**
  - les armes sortent du sac ;
  - le reste est replacé dans l'ordre d'arrivée : ce qui ne rentre plus disparaît (l'hôte retire les chargeurs et les
    cartouches).
- **Geste :** zone derrière le bas du dos, sous les étuis du dos.
  - La main est vide et la gâchette latérale relâchée.
  - Un anneau se remplit en 3 s, puis le sac s'ouvre (ou se ferme).
  - Il faut sortir de la zone pour recommencer.
- **Fermer :** attraper la poignée du sac, ou refaire le geste.
- **Ranger :** lâcher l'objet tenu au-dessus du sac ouvert.
- **Prendre :** gâchette latérale sur l'objet, main libre.
- **Plastron, cartouchière, dotation :** inchangés. Le remplissage (bac, remise à zéro) ne touche pas au sac.
- **Éditions de fichiers en Python :** `open(..., newline='')`.
- **Après `BuildAll` :** remettre `ButtonRed.mat`, `LampLensOn.mat` et `RangeVolume.asset`, ainsi que `Range.unity`
  s'il n'a pas vraiment changé.
- **Tests et commits :** `tools/run-tests.sh EditMode|PlayMode [Classe]` ; un commit par tâche sur `feat/ratelier` ;
  jamais de push.

## Review Focus

1. **Prise depuis le sac refusée par l'hôte** (chargeur déjà retiré par un passage en réel) : la main se vide, sans
   chargeur fantôme. (Tâche 4, `TakeMag_Refused_HandEmpties`.)
2. **Passage créatif → réel avec le sac ouvert :** le quadrillage se recompose aussitôt, rien ne se chevauche.
   (Tâche 5, `CreativeToReal_TrimsAndRelaysOut`.)
3. **Remplissage (bac) pendant que des chargeurs sont dans le sac :** ils y restent, avec leurs balles. (Tâche 2,
   `RefillAll_KeepsBag`.)
4. **Main qui tient l'arme, ou dont la gâchette est pressée, derrière le dos :** pas d'ouverture. Étuis du dos toujours
   accessibles. (Tâche 3.)
5. **Arme lâchée au-dessus du sac en réel :** elle tombe normalement après une vibration de refus, elle n'est jamais
   « collée » à la main. (Tâche 5, `RealMode_WeaponOverBag_Drops`.)

---

### Tâche 1 : `InventoryBag` (Core)

**Fichiers :**
- Créer :
  - `Core/InventoryBag.cs` (`BagKind`, `BagItem`, `BagPage`, `InventoryBag`) ;
  - `Tests/EditMode/InventoryBagTests.cs`.
- Modifier : `Core/Enums.cs` (rien d'autre).

**Interfaces produites :**
- `enum BagKind : byte { Magazine, Shell, Optic, Weapon }`.
- `enum BagPage : byte { Weapons, Magazines, Optics }`.
- `struct BagItem`, avec les fabriques `OfMag(ItemId, AmmoType)`, `OfShell()`, `OfOptic(Optic)` et
  `OfWeapon(WeaponId, Optic, float railPos, ItemId source)`.
  - Champs : `Kind`, `Ammo`, `Mag`, `Optic`, `Model`, `RailPos`, `Source` (arme d'origine, rappel), `Serial` (numéro
    local unique, donné par le sac).
- `static Vector2Int InventoryBag.Footprint(BagItem)` donne les places de la contrainte globale.
- `static BagPage InventoryBag.PageOf(BagItem)`.
- `const int Columns = 8, Rows = 6`.
- `InventoryBag(GameMode mode)`, avec `Mode`, `Items` (ordre d'arrivée) et `RectInt? CellOf(int serial)` (null en
  créatif).
- `bool TryAdd(ref BagItem item)` :
  - donne `Serial` ;
  - réel : refuse les armes, ou s'il n'y a pas de place ;
  - créatif : accepte tout.
- `bool CanAdd(BagItem item)`, sans rien changer.
- `BagItem? Remove(int serial)`.
- `int? SerialAt(int column, int row)` (réel).
- `IReadOnlyList<BagItem> Page(BagPage page)` (créatif, ordre d'arrivée).
- `List<BagItem> SetMode(GameMode mode)` renvoie ce qui a disparu :
  - créatif → réel : armes, puis surplus ;
  - le reste est replacé dans l'ordre d'arrivée.
- `void SyncAmmo(IEnumerable<(ItemId id, AmmoType type)> bagMags, int bagShells)` (réalignement sur le registre) :
  - retire les chargeurs absents et ajoute les nouveaux à la première place libre ;
  - ajuste les cartouches (les plus récentes partent en premier) ;
  - ce qui ne rentre pas reste en créatif ; en réel, ce qui ne rentre pas est ignoré (cas d'erreur seulement).

- [ ] Écrire les tests (ils doivent échouer) :
  - `Footprints_MatchSpec`, avec chacune des 11 valeurs.
  - `Real_FirstFreeCell_LeftToRightTopToBottom` : un chargeur AR va en (0,0)-(2,3), le suivant en (2,0), un PA en
    (4,0)…
  - `Real_FullBag_Refuses` : 4 chargeurs AR (24 places) plus 2 vision nocturne (18) font 42 places ; une 3ᵉ vision
    nocturne est refusée et l'objet n'est pas ajouté.
  - `Real_RefusesWeapons`.
  - `Remove_FreesCells_ReusedBySmallerItem`.
  - `Creative_Unlimited_AcceptsWeapons_PagedByCategory` : 30 armes acceptées ; `Page(Magazines)` contient les
    chargeurs et les cartouches.
  - `CreativeToReal_DropsWeaponsThenSurplusInArrivalOrder`.
  - `RealToCreative_KeepsAll`.
  - `SyncAmmo_AddsRemovesMagsAndShells`.
- [ ] Les écrire au vert ; lancer `tools/run-tests.sh EditMode VRFPS.Tests.InventoryBagTests`, attendu : tout passe.
- [ ] Commit `feat(sac): règles du sac d'inventaire (quadrillage réel, pages créatif)`.

### Tâche 2 : registre des munitions — sac

**Fichiers :**
- Modifier :
  - `Core/Enums.cs` (`MagLocation.Bag` en dernier) ;
  - `Core/MagazineLedger.cs` ;
  - `Runtime/Weapons/PlayerMagazines.cs` (`NetworkVariable<byte> BagShells`, envois, `Restore`).
- Tests : `Tests/EditMode/MagazineLedgerBagTests.cs`, `Tests/PlayMode/BagAmmoNetworkTests.cs`.

**Interfaces produites :**
- `MagazineLedger.BagShells`.
- `bool StoreInBag(HandSide hand)` : chargeur en main → `Bag`. Refusé sans chargeur.
- `bool TakeFromBag(ItemId mag, HandSide hand)` : refusé si la main tient un chargeur, une cartouche ou une balle, ou
  si le chargeur n'est pas dans le sac.
- `bool StoreShellInBag(HandSide hand)` et `bool TakeShellFromBag(HandSide hand)`.
- `void DiscardFromBag(IEnumerable<ItemId> mags, int shells)`.
- `IReadOnlyList<MagazineState> BagMags()`.
- `Restore(..., int bagShells = 0)`.
- `PlayerMagazines` :
  - côté propriétaire : `RequestStoreInBag(hand)`, `RequestTakeFromBag(ItemId, hand)`, `RequestStoreShellInBag(hand)`,
    `RequestTakeShellFromBag(hand)`, `RequestDiscardFromBag(ItemId[] mags, int shells)` ;
  - côté hôte : `Server…` du même nom, renvoyant `bool` ;
  - un refus de prise renvoie `BagTakeRefusedRpc(hand)`, qui déclenche l'événement `event Action<HandSide> BagTakeRefused`
    chez le propriétaire.

- [ ] Tests du registre (ils doivent échouer) :
  - `StoreInBag_KeepsRounds_TakeBack` ;
  - `TakeFromBag_HandBusy_Refused` ;
  - `Shells_StoreTake_Count` ;
  - `DiscardFromBag_RemovesOnlyBagItems` ;
  - `RefillAll_KeepsBag` ;
  - `FillChest_KeepsBag`.
- [ ] Test réseau `Client_StoresAndTakesMag_HostMirrors` : un client range un chargeur à 17 balles ; l'hôte le voit en
  `Bag` à 17 ; le client le reprend et le voit en main.
- [ ] Implémenter et passer au vert, puis lancer les deux suites.
- [ ] Commit `feat(sac): chargeurs et cartouches rangés dans le sac (registre des munitions)`.

### Tâche 3 : geste et sac qui s'ouvre

**Fichiers :**
- Créer :
  - `Core/BagGesture.cs` : `BagLayout` (zone, pose du sac) et `BagGesture` (minuterie) ;
  - `Runtime/Player/PlayerBag.cs` ;
  - `Tests/EditMode/BagGestureTests.cs` ;
  - `Tests/PlayMode/BagOpenTests.cs`.
- Modifier :
  - `Editor/WeaponPrefabBuilder.cs` : `BuildBag()` → `Prefabs/Gear/Bag.prefab`. Sac en toile vert olive, ouvert,
    incliné vers le joueur, rabat replié, poignée sur le dessus, quadrillage cousu sur le fond. Enfants `Grid` (origine
    au coin haut gauche, x = colonnes, −z = rangées) et `Handle`.
  - `Editor/PrefabBuilder.cs`, `Runtime/Net/PlayerPrefabFactory.cs` : ajouter `PlayerBag` au joueur.
  - `GrabOrder.Bag = 150` (avant le viseur monté, pour que le lâcher au-dessus du sac passe en premier).

**Interfaces produites :**
- `BagLayout.InZone(Vector3 palm, Vector3 head, Quaternion bodyYaw) : bool`. Repère du corps, origine aux yeux :
  −0,95 ≤ y ≤ −0,5, z ≤ −0,1, |x| ≤ 0,3.
- `BagLayout.BagPose(Vector3 head, Quaternion bodyYaw) : Pose` : 45 cm devant, 50 cm sous les yeux, incliné de 45°
  vers le joueur.
- `const float CellSize = 0.055f`.
- `BagGesture.HoldSeconds = 3f` ; `bool Tick(bool eligible, float dt)` est vrai une fois quand l'anneau est plein ;
  `float Progress` ; il faut un tick non éligible pour réarmer.
- `PlayerBag` (sur le joueur, actif chez le propriétaire seulement) :
  - `bool IsOpen`, `Transform View` ;
  - `void Open()`, `void Close()` ;
  - `float RingProgress(HandSide)` ;
  - `InventoryBag Contents` ;
  - `bool TryGrab(HandSide, Vector3 palm)` (poignée → ferme ; plus tard les objets) ;
  - `bool Release(HandSide, Vector3 velocity)` (renvoie faux pour l'instant).
- La vue suit `BagPose` à chaque image tant que le sac est ouvert. L'anneau est un petit disque qui se remplit autour de
  la main.

- [ ] Tests EditMode (ils doivent échouer) :
  - `InZone_LowerBack_NotShoulderHolsterNorThigh` : (0, −0,7, −0,2) est dans la zone ; la prise de l'étui du dos et
    celle de la cuisse n'y sont pas ;
  - `Gesture_FiresAfter3s_OnceUntilRearmed` ;
  - `Gesture_LeavingResets`.
- [ ] Tests PlayMode (ils doivent échouer) :
  - `HandBehindBack3s_OpensBag_FollowsPlayer` ;
  - `HandHoldingWeapon_DoesNotOpen` ;
  - `GripPressed_DoesNotOpen` ;
  - `GrabHandle_Closes` ;
  - `GestureAgain_Closes`.
- [ ] Implémenter, lancer `BuildAll` (fabrique modifiée), faire une capture `VisualPreview.CaptureBag` et la regarder.
- [ ] Les deux suites au vert ; commit `feat(sac): geste main dans le dos 3 s, sac ouvert qui suit le joueur`.

### Tâche 4 : réel — ranger et prendre

**Fichiers :**
- Modifier :
  - `Runtime/Player/PlayerBag.cs` ;
  - `Runtime/Weapons/ChestRig.cs` (rien d'autre que d'utiliser `ShowInHand` et `HandOff`) ;
  - `Runtime/Weapons/ShellBandolier.cs` : `public void HandOff(HandSide)` (cache la cartouche tenue sans message) ;
  - `Runtime/Sights/RailMount.cs` : `public Optic? HandOff(HandSide)` (vide la main sans rien faire tomber).
- Test : `Tests/PlayMode/BagRealTests.cs`.

**Interfaces consommées :** tâches 1 à 3.

**Comportement :**
- **Lâcher au-dessus du sac ouvert** (paume à moins de 12 cm du plan du quadrillage et dans son cadre) avec un chargeur,
  une cartouche de chasse ou un viseur :
  - s'il y a de la place (`CanAdd`) : l'objet est ajouté tout de suite (prédit), la main se vide (`HandOff`) et
    l'envoi part pour un chargeur ou une cartouche ;
  - sinon : `Haptics.Pulse(hand, 0.1f, 0.02f)`, renvoie vrai et l'objet reste en main.
  - Une balle d'arme à chargeur (`LooseRounds`) n'est pas acceptée : renvoie faux, elle tombe comme avant.
- **Prendre** (main libre, paume sur une case occupée, à moins de 6 cm du plan) :
  - chargeur → `ChestRig.ShowInHand` puis `RequestTakeFromBag` ;
  - cartouche → `ShellBandolier.HoldPicked` puis `RequestTakeShellFromBag` ;
  - viseur → `RailMount.BeginCarry`.
  - L'objet quitte le sac tout de suite. Un refus de l'hôte vide la main ; le réalignement remet le sac d'accord avec
    le registre.
- **Copies affichées :** chaque objet est une copie réduite de son modèle (`ChestRig.MagazinePrefabs`,
  `ShellBandolier.Shell`, `OpticMount.Prefabs`), sans collisions, centrée dans son rectangle, axe long le long des
  rangées.
- **Réalignement :** `Contents.SyncAmmo(Mirror.BagMags, Mirror.BagShells)` à chaque `PlayerMagazines.Changed`.

- [ ] Tests (ils doivent échouer) :
  - `ReleaseMagOverBag_Stored_HostKeepsRounds` ;
  - `ReleaseOverFullBag_Refused_StaysInHand` ;
  - `TakeMagFromBag_InHandWithRounds` ;
  - `ShellStoreAndTake` ;
  - `OpticStoreAndTake_BackOnRail` ;
  - `TakeMag_Refused_HandEmpties` ;
  - `LooseRifleRound_NotStored`.
- [ ] Implémenter, passer au vert, capture du sac garni (regarder l'image).
- [ ] Les deux suites au vert ; commit `feat(sac): ranger et prendre chargeurs, cartouches et viseurs (réel)`.

### Tâche 5 : créatif — pages, armes, rappel, passage de mode

**Fichiers :**
- Modifier :
  - `Runtime/Player/PlayerBag.cs` ;
  - `Runtime/Weapons/PlayerLoadout.cs` : `StoreInBag(ItemId)`, `TakeFromBag(BagItem, HandSide)`, et le rappel qui
    passe au sac quand aucun étui n'est libre ;
  - `Runtime/Weapons/WeaponRig.cs` : le lâcher d'arme passe d'abord par le sac.
- Test : `Tests/PlayMode/BagCreativeTests.cs`.

**Comportement :**
- **Créatif :**
  - Onglets ARMES, CHARGEURS et VISEURS en haut du sac (gâchette latérale dessus).
  - Grille de tuiles de 4 × 3 par page, avec ◀ ▶ quand il y en a plus.
  - Une arme lâchée au-dessus du sac (dernière main) disparaît de l'inventaire comme au râtelier, avec son viseur et sa
    position sur le rail.
  - Prise d'une arme du sac : nouvel exemplaire neuf avec ce viseur. La limite d'exemplaires du râtelier s'applique
    (`CanTakeFromRack`) ; en cas de refus, vibration.
- **Réel :** une arme au-dessus du sac → vibration de refus, puis lâcher normal.
- **Rappel créatif** sans étui libre : l'arme rappelée va dans le sac. Un refus de l'hôte la retire du sac
  (`Source`).
- **Passage de mode** (changement de `PlayerMagazines.Mode` vu par le propriétaire) : `Contents.SetMode`. Les chargeurs
  et cartouches disparus partent à l'hôte par `RequestDiscardFromBag`.

- [ ] Tests (ils doivent échouer) :
  - `Creative_StoreWeapon_TakeBackWithOptic` ;
  - `Creative_TakeWeapon_AtLimit_Refused` ;
  - `Creative_PagesAndArrows` ;
  - `RealMode_WeaponOverBag_Drops` ;
  - `Recall_NoFreeHolster_GoesToBag` ;
  - `CreativeToReal_TrimsAndRelaysOut` (l'hôte n'a plus les chargeurs en trop) ;
  - `RealToCreative_KeepsContents`.
- [ ] Implémenter, passer au vert, capture d'une page créative (regarder l'image).
- [ ] Les deux suites au vert ; commit `feat(sac): créatif sans limite par pages, armes, rappel, passage de mode`.
- [ ] Fusion ff dans `feat/proto-vr` et `master` ; mémoire ; journal des vérifications casque (liste pour
  l'utilisateur).
