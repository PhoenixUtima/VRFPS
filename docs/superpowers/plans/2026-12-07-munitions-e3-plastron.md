# Munitions E3 : plaque porte-chargeurs sur la poitrine (plan de code)

> **Pour les agents qui exécutent :** SOUS-COMPÉTENCE REQUISE : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases `- [ ]`.

**But :** une plaque visible sur la poitrine porte les chargeurs, chez soi et chez les autres joueurs. Les poches dépendent des armes portées. La main libre y prend un chargeur et l'y range ; la poche visée s'allume quand la main approche.

**Architecture :**
- La géométrie de la plaque est un calcul pur dans `Core/ChestLayout`, sur le modèle de `HolsterLayout` : poches, poses, zone, poche visée.
- Les règles de prise et de rangement sont dans le `MagazineLedger` de E1-E2, avec un chargeur en main = `MagLocation.Hand`.
- Le client envoie ses intentions **par main** : prendre, relâcher. Il n'envoie jamais un numéro de chargeur, si bien qu'un lâcher envoyé avant la confirmation de l'hôte s'applique quand même au bon chargeur.
- Un nouveau `ChestRig` dessine la plaque, les poches et les chargeurs d'après `MagazineNet`, que tout le monde reçoit déjà. Il gère aussi, chez le propriétaire seul, la surbrillance et la prise affichée tout de suite.

**Pile :** Unity 6000.4.10f1, Netcode for GameObjects 2.14, NUnit (EditMode + PlayMode avec `NetcodeIntegrationTest`).

**Dossiers de conception :**
- `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` (validé) : §2 gestes 3 et 7, §3 `ChestLayout`, §4, Q9 ;
- `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` : étape 3, « une seule plaque » au §2, question 11 bis.

**Prérequis :**
- L'**étape 1** (numéros d'objets) est finie : `LoadoutNet.Count` / `Entry(i)` (`.Item`, `.Model`, `.Location`), `HolsterRig` indexé par ItemId.
- **Munitions E1-E2** est fini (plan `2026-12-07-munitions-e1-e2.md`, tâches 3 à 9). Ce plan s'appuie sur :
  - `MagazineState` : `Id`, `Type`, `Capacity`, `Rounds`, `Where`, `Weapon`, `Slot` ;
  - `MagazineLedger` : `Settings`, `Magazines`, `Chamber`, `ChestRounds`, `QuickSwap`, `Restore`, le constructeur `(AmmoSettings, ItemIdAllocator)` (allocateur null pour un miroir), et `FillChest` (poches `0..n-1` **par type**) ;
  - `PlayerMagazines` : `Server`, `Mirror`, `Changed`, `ServerPublish`, `static DefaultSettings`, et `NetworkList<MagazineNet> Magazines` lisible par tous.

  Si un nom diffère dans le code livré, c'est ce code qui fait foi.

## Contraintes globales

- Core n'utilise ni Netcode ni MonoBehaviour. Les règles des chargeurs vivent **uniquement** dans `MagazineLedger`, et la géométrie dans `ChestLayout`.
- L'hôte fait foi. Le client n'écrit jamais l'état des chargeurs : il envoie une intention, affiche la prise tout de suite, et l'état publié par l'hôte fait foi.
- Une poche est identifiée par **(type de munition, numéro)**. C'est le `Slot` déjà posé par `FillChest`. Pour un chargeur en main, `Slot = (int)HandSide`.
- Valeurs fixées par le dossier :
  - poches selon les armes **portées sur le corps** : 3 par type d'arme longue, 2 pour le pistolet ;
  - zones en surbrillance quand la main approche ;
  - la main prend un chargeur **de l'arme tenue** (P6), sinon celui de la poche allumée ;
  - les chargeurs sont visibles chez tous ;
  - un chargeur relâché sur une poche libre de son type y entre avec ses balles ;
  - créatif : une poche infinie donne un chargeur plein à chaque prise et ne se vide jamais.
- Décisions de ce plan (les dossiers n'en disent rien) :
  - **Arme portée** = en main ou dans un étui. Une arme en réserve ou au sol ne porte pas ses poches. Ses chargeurs restent rangés au plastron, invisibles, et réapparaissent quand l'arme revient sur le corps.
  - **Chargeur relâché hors d'une poche** : il revient dans la poche libre de son type qui a le plus petit numéro. C'est provisoire jusqu'à E4, qui le fera tomber au sol : aucun chargeur ne se perd d'ici là.
  - **Créatif** : ranger ou relâcher un chargeur le fait disparaître (la poche reste pleine).
  - **Nombre de poches d'un type** = `Max(défaut, dotation de départ)`, avec une dotation bornée à 5 par type.
  - **Une seule rangée** de poches, centrée, groupée par type dans l'ordre du catalogue (9 mm, 5,56, 7,62).
  - **Cartouches du fusil à pompe** : pas de cartouchière à cette étape. Elle arrive avec le chargement cartouche par cartouche (étape 5 bis, E8). `Shell12` n'a donc aucune poche ici.
- Hors périmètre : insérer ou retirer un chargeur de l'arme (E4), chargeur au sol (E4), sons dédiés (l'étape réutilise `WeaponGrab` / `WeaponRelease`), avatar (étape 8, qui s'accrochera à cette plaque).
- Tests : `tools/run-tests.sh EditMode|PlayMode [filtre]`, lancé depuis la racine du dossier de travail ; une seule instance Unity par dossier. Toute nouvelle classe `NetcodeIntegrationTest` appelle `TestNetwork.UseFreePort(m_NetworkManagers)` dans `OnServerAndClientsCreated`.
- Prefabs régénérés par : `"/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -batchmode -projectPath . -executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll -quit -logFile .superpowers/logs/build.log`.
- Un commit par tâche, sur la branche de travail ; **jamais de push** sans l'accord de l'utilisateur.

## Points à surveiller

1. **Chargeur lâché loin de la plaque** : il revient dans une poche, jamais perdu. Tests : Tâche 2, `Return_GoesToLowestFreePouch` ; Tâche 5, `ReleaseAwayFromChest_ReturnsToPouch`.
2. **Lâcher envoyé avant la confirmation de l'hôte** (client avec latence) : les intentions sont ordonnées et désignées par la main, donc le lâcher s'applique au chargeur qui vient d'être pris. Test : Tâche 3, `Client_TakeThenReleaseAtOnce_EndsInPouch`.
3. **Arme passée en réserve alors que ses chargeurs sont au plastron** : ses poches disparaissent, ses chargeurs sont gardés et reviennent avec l'arme. Test : Tâche 4, `WeaponToReserve_HidesItsPouches_KeepsMags`.
4. **Dotation de l'hôte au-delà des poches par défaut** (5 chargeurs de fusil d'assaut) : 5 poches, chez l'hôte comme chez le client. Tests : Tâche 1, `PouchCount_FollowsAllowance_CappedAt5` ; Tâche 3, `Client_PouchCount_SeesExtraPouches`.
5. **Main qui tient l'arme, ou main déjà chargée** : elle ne prend rien, même si l'intention est forgée. Tests : Tâche 2, `Take_Refused_WhenHandFull` ; Tâche 3, `Server_RefusesTake_WithHandHoldingWeapon`.

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/ChestLayout.cs` (nouveau) | Poches selon les armes portées, poses, zone de la plaque, poche à prendre ou à remplir |
| `Core/AmmoSettings.cs` (modifié) | `MaxMagsPerType = 5` |
| `Core/MagazineLedger.cs` (modifié) | `InHand`, `AtPouch`, `TakeFromChest`, `StoreInChest`, `ReturnToChest` |
| `Runtime/Weapons/PlayerMagazines.cs` (modifié) | Intentions par main (RPC), vérifications de l'hôte, `PouchCount`, `Pouches` |
| `Runtime/Weapons/MagazineView.cs` (nouveau) | Modèle d'un chargeur (un par type) |
| `Runtime/Weapons/ChestRig.cs` (nouveau) | Plaque, poches et chargeurs visibles chez tous ; surbrillance, prise affichée tout de suite et compteur chez le propriétaire |
| `Runtime/Net/PlayerPrefabFactory.cs` (modifié) | + `ChestRig`, après `HolsterRig` |
| `Runtime/Player/HandInteraction.cs` (modifié) | Plastron dans l'ordre des prises ; lâcher |
| `Editor/WeaponPrefabBuilder.cs`, `Editor/PrefabBuilder.cs` (modifiés) | Maillages de la plaque, de la poche (avec `Glow`) et des 3 chargeurs ; branchés sur le prefab joueur |
| Tests | Nouveaux : `EditMode/ChestLayoutTests.cs`, `PlayMode/ChestRigTests.cs`. Complétés : `EditMode/AmmoSettingsTests.cs`, `EditMode/MagazineLedgerTests.cs`, `EditMode/GeneratedAssetsTests.cs`, `PlayMode/MagazineNetworkTests.cs`, `PlayMode/TestTemplates.cs` |

---

### Tâche 1 : géométrie de la plaque (`ChestLayout`)

**Fichiers :** créer `Core/ChestLayout.cs` ; modifier `Core/AmmoSettings.cs` ; tester `Tests/EditMode/ChestLayoutTests.cs` et `AmmoSettingsTests.cs`.

**Interfaces :**
- Consomme : `AmmoSettings.StartMags`, `WeaponCatalog` (`All`, `Ammo`, `Feed`, `LongGun`), `HolsterLayout` (même repère du corps : origine aux yeux, x à droite, y en haut, z devant).
- Produit :
  - `AmmoSettings.MaxMagsPerType = 5` (const) : `StartMags` ne renvoie jamais plus.
  - `readonly struct ChestPouch : IEquatable<ChestPouch> { AmmoType Type; int Slot; Vector3 Local; }` (`Local` : centre de l'ouverture dans le repère du corps).
  - `static class ChestLayout` :
    - constantes `PlateDrop = 0.36f` (sous les yeux, sans mise à l'échelle : le buste ne change pas quand on s'accroupit), `PlateForward = 0.12f`, `PouchPitch = 0.038f`, `GroupGap = 0.015f`, `PouchReach = 0.07f` ; zone : `ZoneMarginX = 0.06f`, `ZoneBelow = 0.12f`, `ZoneAbove = 0.10f`, `ZoneMinZ = 0.0f`, `ZoneMaxZ = 0.26f` ;
    - `int DefaultPouches(AmmoType t)` : 3 si la première arme de ce type est une arme longue, 2 sinon, 0 pour une alimentation par tube ;
    - `int PouchCount(AmmoType t, AmmoSettings s) => DefaultPouches(t) == 0 ? 0 : Math.Max(DefaultPouches(t), s.StartMags(t))` ;
    - `static bool IsCarried(WeaponLocation l)` : `Hand`, `BackLeft`, `BackRight`, `Thigh` ;
    - `IReadOnlyList<ChestPouch> Pouches(IEnumerable<WeaponId> carriedModels, Func<AmmoType, int> pouchCount)` : types distincts des modèles portés, triés par valeur d'`AmmoType`. Une rangée à `y = -PlateDrop`, `z = PlateForward`, centrée en x, pas `PouchPitch`, `GroupGap` en plus entre deux types ;
    - `Pose PouchPose(ChestPouch p, Vector3 head, Quaternion bodyYaw)` : position = `head + bodyYaw * p.Local`, rotation = `bodyYaw` (chargeur droit, haut vers le haut, face avant vers +z) ;
    - `bool InZone(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches)` : boîte du repère du corps, x dans `[minX − ZoneMarginX, maxX + ZoneMarginX]` des poches, y dans `[−PlateDrop − ZoneBelow, −PlateDrop + ZoneAbove]`, z dans `[ZoneMinZ, ZoneMaxZ]` ; faux sans poche ;
    - `int TakeTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches, Func<ChestPouch, bool> occupied, AmmoType? preferred)` : renvoie un index dans `pouches`, ou −1. Avec `preferred`, et la paume dans la zone : la poche occupée de ce type la plus proche de la paume. Sinon (ou s'il n'y en a aucune) : la poche occupée la plus proche à moins de `PouchReach` ;
    - `int StoreTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches, Func<ChestPouch, bool> occupied, AmmoType type)` : paume dans la zone → la poche **libre** de ce type la plus proche ; sinon −1.

- [ ] **Étape 1 : tests** (aides : `head = new Vector3(0, 1.6f, 0)`, `yaw = Quaternion.identity`, `Count(t) = ChestLayout.PouchCount(t, new AmmoSettings())`, `Default = Pouches({ Pistol, Rifle, Sniper }, Count)`, c'est-à-dire le chargement de départ sans le fusil à pompe en réserve)

```csharp
// AmmoSettingsTests
[Test] public void StartMags_CappedAt5()
{ Assert.AreEqual(5, new AmmoSettings { RifleMags = 9 }.StartMags(AmmoType.Rifle556)); }

// ChestLayoutTests
[Test] public void DefaultPouches_LongGun3_Pistol2_TubeNone()
{ Assert.AreEqual(3, ChestLayout.DefaultPouches(AmmoType.Rifle556)); Assert.AreEqual(3, ChestLayout.DefaultPouches(AmmoType.Sniper308));
  Assert.AreEqual(2, ChestLayout.DefaultPouches(AmmoType.Pistol9)); Assert.AreEqual(0, ChestLayout.DefaultPouches(AmmoType.Shell12)); }

[Test] public void PouchCount_FollowsAllowance_CappedAt5()
{ Assert.AreEqual(5, ChestLayout.PouchCount(AmmoType.Rifle556, new AmmoSettings { RifleMags = 7 }));
  Assert.AreEqual(2, ChestLayout.PouchCount(AmmoType.Pistol9, new AmmoSettings { PistolMags = 1 }));
  Assert.AreEqual(3, ChestLayout.PouchCount(AmmoType.Rifle556, new AmmoSettings { Mode = GameMode.Creative })); }

[Test] public void Pouches_FollowCarriedWeapons()
{ var p = Default;
  Assert.AreEqual(8, p.Count);
  CollectionAssert.AreEqual(new[] { AmmoType.Pistol9, AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Rifle556, AmmoType.Rifle556,
      AmmoType.Sniper308, AmmoType.Sniper308, AmmoType.Sniper308 }, p.Select(x => x.Type));
  CollectionAssert.AreEqual(new[] { 0, 1, 0, 1, 2, 0, 1, 2 }, p.Select(x => x.Slot));
  Assert.AreEqual(0f, p.First().Local.x + p.Last().Local.x, 1e-4f, "rangée centrée");
  Assert.AreEqual(0, ChestLayout.Pouches(new[] { WeaponId.Shotgun }, Count).Count, "pas de cartouchière à cette étape");
  Assert.AreEqual(3, ChestLayout.Pouches(new[] { WeaponId.Rifle, WeaponId.Rifle }, Count).Count, "un type = un groupe"); }

[Test] public void PouchPose_FollowsBodyYaw_NotHeadPitch()
{ var p = Default[2]; var turned = Quaternion.Euler(0, 90, 0);
  var pose = ChestLayout.PouchPose(p, head, turned);
  Assert.AreEqual(head + turned * p.Local, pose.position); Assert.AreEqual(1.6f - ChestLayout.PlateDrop, pose.position.y, 1e-4f); }

[Test] public void TakeTarget_WithWeaponType_AnywhereOnPlate()
{ var p = Default; var palmOverPistol = head + p[0].Local + new Vector3(0, 0, 0.03f);
  int i = ChestLayout.TakeTarget(palmOverPistol, head, yaw, p, _ => true, AmmoType.Rifle556);
  Assert.AreEqual(AmmoType.Rifle556, p[i].Type); Assert.AreEqual(0, p[i].Slot, "le chargeur de l'arme tenue le plus proche"); }

[Test] public void TakeTarget_NoWeapon_NearestOccupiedWithinReach()
{ var p = Default; var palm = head + p[3].Local + new Vector3(0.005f, 0.02f, 0.02f);   // un peu vers la poche 2 du 5,56
  Assert.AreEqual(3, ChestLayout.TakeTarget(palm, head, yaw, p, _ => true, null));
  Assert.AreEqual(4, ChestLayout.TakeTarget(palm, head, yaw, p, x => x.Slot != 1 || x.Type != AmmoType.Rifle556, null), "poche vide ignorée");
  Assert.AreEqual(-1, ChestLayout.TakeTarget(head + new Vector3(0, -0.36f, 0.5f), head, yaw, p, _ => true, null), "trop loin"); }

[Test] public void TakeTarget_PreferredTypeEmpty_FallsBackToNearest()
{ var p = Default; var palm = head + p[0].Local;
  Assert.AreEqual(0, ChestLayout.TakeTarget(palm, head, yaw, p, x => x.Type != AmmoType.Rifle556, AmmoType.Rifle556)); }

[Test] public void StoreTarget_NearestFreeOfItsType_OnlyInZone()
{ var p = Default; var palm = head + p[5].Local;
  // index 6 = (Sniper308, 1) : seule poche 7,62 libre
  Assert.AreEqual(6, ChestLayout.StoreTarget(palm, head, yaw, p, x => x.Type == AmmoType.Sniper308 && x.Slot != 1, AmmoType.Sniper308));
  Assert.AreEqual(-1, ChestLayout.StoreTarget(head + new Vector3(0, 0, 0.6f), head, yaw, p, _ => false, AmmoType.Sniper308)); }

[Test] public void InZone_FrontOfChestOnly()
{ var p = Default;
  Assert.IsTrue(ChestLayout.InZone(head + new Vector3(0, -0.36f, 0.15f), head, yaw, p));
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0, -0.36f, -0.1f), head, yaw, p), "dans le dos");
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0.2f, -0.83f, 0.02f), head, yaw, p), "cuisse");
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0, -0.36f, 0.15f), head, yaw, new ChestPouch[0])); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.ChestLayoutTests`. Attendu : erreur de compilation (`ChestLayout` inconnu).
- [ ] **Étape 3 : implémenter** `ChestLayout` et la borne de `StartMags`, comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode`, en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): géométrie de la plaque porte-chargeurs`

### Tâche 2 : prendre et ranger dans le ledger

**Fichiers :** modifier `Core/MagazineLedger.cs` ; tester `Tests/EditMode/MagazineLedgerTests.cs` (aides `New()` / `W()` de E1-E2).

**Interfaces :**
- Consomme : `ChestLayout.PouchCount` (T1).
- Produit, dans `MagazineLedger` :
  - `MagazineState InHand(HandSide hand)` : chargeur `Where == Hand && Slot == (int)hand`, ou null ;
  - `MagazineState AtPouch(AmmoType type, int slot)` : chargeur `Where == Chest`, de ce type et à cette poche, ou null ;
  - `bool TakeFromChest(AmmoType type, int slot, HandSide hand)` :
    - refusé si la main tient déjà un chargeur ou si la poche est vide ;
    - **réel** : le chargeur passe en `Hand`, avec `Slot = (int)hand` ;
    - **créatif** : un chargeur plein **neuf** (nouvel `ItemId`) va dans la main et la poche ne bouge pas. Refusé si le ledger n'a pas d'allocateur (miroir) ;
  - `bool StoreInChest(HandSide hand, int slot)` :
    - **réel** : refusé sans chargeur en main, si `slot >= ChestLayout.PouchCount(type, Settings)` ou si la poche est occupée ; sinon le chargeur passe en `Chest` à cette poche, avec ses balles ;
    - **créatif** : le chargeur en main est retiré du ledger (tout `slot` valide de son type est accepté) ;
  - `bool ReturnToChest(HandSide hand)` : **réel** : poche libre de son type de plus petit numéro (refusé si aucune, le chargeur reste alors en main) ; **créatif** : retiré du ledger.

- [ ] **Étape 1 : tests**

```csharp
[Test] public void Take_MovesMagToHand_PouchEmpties()
{ var l = New(); var m = l.AtPouch(AmmoType.Rifle556, 1);
  Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, 1, HandSide.Left));
  Assert.AreSame(m, l.InHand(HandSide.Left)); Assert.AreEqual(MagLocation.Hand, m.Where);
  Assert.IsNull(l.AtPouch(AmmoType.Rifle556, 1)); Assert.AreEqual(60, l.ChestRounds(AmmoType.Rifle556)); }

[Test] public void Take_Refused_WhenHandFull()
{ var l = New(); l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Left);
  Assert.IsFalse(l.TakeFromChest(AmmoType.Rifle556, 1, HandSide.Left));
  Assert.IsFalse(l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Right), "poche déjà vide"); }

[Test] public void Store_KeepsRounds_InChosenFreePouch()
{ var l = New(); l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Left); var m = l.InHand(HandSide.Left); m.Rounds = 12;
  Assert.IsFalse(l.StoreInChest(HandSide.Left, 1), "poche occupée");
  Assert.IsFalse(l.StoreInChest(HandSide.Left, 3), "au-delà des 3 poches");
  Assert.IsTrue(l.StoreInChest(HandSide.Left, 0));
  Assert.AreSame(m, l.AtPouch(AmmoType.Rifle556, 0)); Assert.AreEqual(12, m.Rounds); Assert.IsNull(l.InHand(HandSide.Left)); }

[Test] public void Store_AcceptsSwappedPouch()     // un chargeur pris en poche 2 peut être rangé en poche 0 libérée par B
{ var l = New(); l.TakeFromChest(AmmoType.Rifle556, 2, HandSide.Right); l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Left);
  Assert.IsTrue(l.StoreInChest(HandSide.Right, 0)); Assert.IsTrue(l.StoreInChest(HandSide.Left, 2)); }

[Test] public void Return_GoesToLowestFreePouch()
{ var l = New(); l.TakeFromChest(AmmoType.Sniper308, 1, HandSide.Left); l.TakeFromChest(AmmoType.Sniper308, 0, HandSide.Right);
  Assert.IsTrue(l.ReturnToChest(HandSide.Left)); Assert.IsNotNull(l.AtPouch(AmmoType.Sniper308, 0), "plus petite poche libre");
  Assert.IsTrue(l.ReturnToChest(HandSide.Right)); Assert.IsNotNull(l.AtPouch(AmmoType.Sniper308, 1));
  Assert.AreEqual(15, l.ChestRounds(AmmoType.Sniper308), "aucune balle perdue"); }

[Test] public void Creative_TakeNeverEmptiesPouch_StoreRemovesMag()
{ var l = New(GameMode.Creative); int n = l.Magazines.Count; var pouch = l.AtPouch(AmmoType.Rifle556, 0);
  Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Left));
  Assert.AreNotSame(pouch, l.InHand(HandSide.Left)); Assert.AreEqual(30, l.InHand(HandSide.Left).Rounds);
  Assert.AreSame(pouch, l.AtPouch(AmmoType.Rifle556, 0)); Assert.AreEqual(n + 1, l.Magazines.Count);
  Assert.IsTrue(l.StoreInChest(HandSide.Left, 0)); Assert.AreEqual(n, l.Magazines.Count);
  Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Right)); Assert.IsTrue(l.ReturnToChest(HandSide.Right));
  Assert.AreEqual(n, l.Magazines.Count, "aucune accumulation"); }

[Test] public void Mirror_CannotCreateCreativeMag()
{ var mirror = new MagazineLedger(new AmmoSettings { Mode = GameMode.Creative }, null);
  var src = New(GameMode.Creative); mirror.Restore(src.Magazines, src.Chambers, src.ChestShells);
  Assert.IsFalse(mirror.TakeFromChest(AmmoType.Rifle556, 0, HandSide.Left)); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineLedgerTests`. Attendu : erreur de compilation.
- [ ] **Étape 3 : implémenter** les cinq méthodes du bloc Interfaces.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode`, en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): prendre et ranger un chargeur au plastron (ledger)`

### Tâche 3 : intentions par main sur le réseau (`PlayerMagazines`)

**Fichiers :** modifier `Runtime/Weapons/PlayerMagazines.cs` ; tester `Tests/PlayMode/MagazineNetworkTests.cs` (hôte + 1 client, aides de E1-E2).

**Interfaces :**
- Consomme : T1, T2 ; `PlayerLoadout.Loadout` (`Count`, `Entry(i).Model`, `.Location`), `PlayerLoadout.Grip` (`NetworkVariable<GripNet>`, `Holds(hand)`).
- Produit, dans `PlayerMagazines` :
  - `int PouchCount(AmmoType t)` : `Max(ChestLayout.PouchCount(t, DefaultSettings), plus grand Slot des chargeurs Chest de ce type dans Mirror + 1)`. Un client voit ainsi les poches en plus réglées par l'hôte, même avant `AmmoSettingsHolder`.
  - `IReadOnlyList<ChestPouch> Pouches` : `ChestLayout.Pouches(modèles des entrées IsCarried de Loadout.Value, PouchCount)`, recalculé quand `Loadout` ou le miroir change.
  - Propriétaire : `void RequestTake(AmmoType type, int slot, HandSide hand)` → `TakeFromChestRpc` ; `void RequestRelease(HandSide hand, int slot)` (`slot` −1 = pas de poche visée) → `ReleaseMagRpc`.
  - `[Rpc(SendTo.Server)] void TakeFromChestRpc(AmmoType type, byte slot, HandSide hand)`, `[Rpc(SendTo.Server)] void ReleaseMagRpc(HandSide hand, sbyte slot)`. Les RPC NGO sont fiables et ordonnées : un lâcher envoyé juste après une prise est traité après elle.
  - Hôte :
    - `bool ServerTake(AmmoType type, int slot, HandSide hand)` : refusé si `Grip.Value.Holds(hand)` ou si le type n'a pas de poche visible dans `Pouches` ; sinon `Server.TakeFromChest`, puis `ServerPublish()` ;
    - `bool ServerRelease(HandSide hand, int slot)` : si `slot >= 0` et la poche est visible, `StoreInChest`, et en cas d'échec `ReturnToChest` ; puis `ServerPublish()`. Renvoie faux sans chargeur en main.

- [ ] **Étape 1 : tests** (`ClientMags` = le `PlayerMagazines` du joueur client, chez le client ; `ServerViewOfClientMags` = le même objet chez l'hôte)

```csharp
[UnityTest] public IEnumerator Client_TakesFromChest_HostAndClientAgree()
{ ClientMags.RequestTake(AmmoType.Rifle556, 1, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
  AssertOnTimeout("chargeur jamais arrivé en main");
  Assert.AreEqual(ServerViewOfClientMags.Server.InHand(HandSide.Left).Id, ClientMags.Mirror.InHand(HandSide.Left).Id);
  Assert.IsNull(ClientMags.Mirror.AtPouch(AmmoType.Rifle556, 1)); }

[UnityTest] public IEnumerator Client_TakeThenReleaseAtOnce_EndsInPouch()
{ ClientMags.RequestTake(AmmoType.Rifle556, 1, HandSide.Left);
  ClientMags.RequestRelease(HandSide.Left, -1);            // même image : le client n'a encore rien reçu
  yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null
                                            && ClientMags.Mirror.AtPouch(AmmoType.Rifle556, 1) != null);
  AssertOnTimeout("le chargeur n'est pas revenu dans sa poche");
  Assert.AreEqual(90, ClientMags.Mirror.ChestRounds(AmmoType.Rifle556)); }

[UnityTest] public IEnumerator Server_RefusesTake_WithHandHoldingWeapon()
{ // le client tient le fusil d'assaut par la poignée, main droite (raccourci Equip de ModelShortcuts)
  yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  Assert.IsFalse(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, 0, HandSide.Right));
  Assert.IsTrue(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, 0, HandSide.Left)); }

[UnityTest] public IEnumerator Server_RefusesTake_FromHiddenPouch()
{ // fusil à pompe seul porté : pas de poche 5,56 visible
  yield return ClientLoadoutOnly(WeaponId.Shotgun);
  Assert.IsFalse(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, 0, HandSide.Left)); }

[UnityTest] public IEnumerator Client_PouchCount_SeesExtraPouches()
{ ServerViewOfClientMags.Server.Restore(/* 5 chargeurs 5,56 aux poches 0..4 */ FiveRifleMags(ClientId), new ChamberState[0], 0);
  ServerViewOfClientMags.ServerPublish();
  yield return WaitForConditionOrTimeOut(() => ClientMags.PouchCount(AmmoType.Rifle556) == 5);
  AssertOnTimeout("le client ne voit que les poches par défaut"); }
```

Aides à écrire dans la classe de test :
- `ClientEquip(model, hand)` : `Equip` de `ModelShortcuts` côté client, puis attente de `Grip` chez l'hôte ;
- `ClientLoadoutOnly(model)` : chez le client, les autres armes passent en `Reserve` (`Loadout.Inventory` + `Publish()`), puis attente chez l'hôte ;
- `FiveRifleMags(owner)` : 5 `MagazineState` 5,56 pleins, `Where = Chest`, `Slot = 0..4`, avec des numéros `ItemId.Make(owner, ItemCreator.Host, 100 + i)`.

`ServerPublish` passe en `public` s'il ne l'est pas déjà.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.MagazineNetworkTests`. Attendu : erreur de compilation (`RequestTake` inconnu).
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : même commande, puis `tools/run-tests.sh PlayMode` en entier.
- [ ] **Étape 5 : commit** : `feat(réseau): prendre et relâcher un chargeur, intentions par main`

### Tâche 4 : plaque et chargeurs visibles chez tous (`ChestRig`, modèles)

**Fichiers :**
- Créer : `Runtime/Weapons/MagazineView.cs`, `Runtime/Weapons/ChestRig.cs`, `Tests/PlayMode/ChestRigTests.cs` (hôte + 1 client ; `OnCreatePlayerPrefab` : `Populate` + `TestTemplates.Create` ; `UseFreePort`)
- Modifier : `Runtime/Net/PlayerPrefabFactory.cs`, `Editor/WeaponPrefabBuilder.cs`, `Editor/PrefabBuilder.cs`, `Tests/PlayMode/TestTemplates.cs`, `Tests/EditMode/GeneratedAssetsTests.cs`

**Interfaces :**
- Consomme : T1, T3 ; `HolsterRig.BodyYaw` ; `PlayerAvatar.Head`, `GripFrame(hand)`.
- Produit :
  - `class MagazineView : MonoBehaviour { public AmmoType Type; public Transform GripPoint; }`. `GripPoint` est l'endroit où la main tient le chargeur ; l'origine du modèle est le centre du haut du chargeur, posé sur l'ouverture de la poche.
  - `[DefaultExecutionOrder(111)] class ChestRig : NetworkBehaviour`. Champs de prefab : `GameObject Plate`, `GameObject Pouch` (avec un enfant `Glow`, inactif), `MagazineView[] MagazinePrefabs = new MagazineView[4]` (index = `AmmoType` ; `Shell12` reste null).
  - Lecture, pour les tests et pour E4 :
    - `Transform PlateView` ;
    - `int PouchViewCount` ;
    - `Transform PouchView(AmmoType t, int slot)` ;
    - `MagazineView ChestMagView(AmmoType t, int slot)` ;
    - `MagazineView HandMagView(HandSide hand)`.
  - `LateUpdate`, sur chaque machine, d'après `PlayerMagazines.Pouches` et `Mirror` :
    - la plaque est à la pose de la rangée : centre `head + bodyYaw * (0, −PlateDrop − 0.05, PlateForward − 0.02)`, rotation `bodyYaw` ;
    - une vue de poche par `ChestPouch`, à `PouchPose`, reconstruite seulement quand la liste change ;
    - une vue de chargeur par `ItemId`, réutilisée : en poche visible à `PouchPose`, en main avec `GripPoint` sur `GripFrame(hand)` ; cachée si la poche n'est pas visible ;
    - colliders retirés des copies, comme pour l'étui de cuisse.
  - Générateur : `WeaponPrefabBuilder.BuildChestPlate()`, `BuildPouch()` et `BuildMagazine(AmmoType)`, enregistrés sous `Prefabs/Ammo/`, avec des maillages `MeshKit` simples :
    - plaque : 32 × 22 × 2 cm, vert olive ;
    - poche : boîte ouverte 3,6 × 7 × 3,4 cm, avec un `Glow` en matériau `Holo` ;
    - chargeurs : 9 mm droit 2,4 × 12 × 3,2 cm ; 5,56 courbe en 3 boîtes inclinées de 2,4 × 6,5 × 6 cm ; 7,62 court 2,2 × 9 × 7 cm.

    `PrefabBuilder.BuildPlayer` les assigne au `ChestRig`. `TestTemplates.Create` assigne des modèles minimaux : objets vides avec `GripPoint` et, pour la poche, un enfant `Glow`.

- [ ] **Étape 1 : tests**

```csharp
// ChestRigTests (PlayMode) — HostChest / ClientViewOfHostChest, Stand() comme dans BodyStorageTests
[UnityTest] public IEnumerator Plate_And8Pouches_ForStartingWeapons()
{ yield return Stand();
  Assert.IsNotNull(HostChest.PlateView); Assert.AreEqual(8, HostChest.PouchViewCount);
  Assert.IsNull(HostChest.PouchView(AmmoType.Shell12, 0), "pompe en réserve, pas de cartouchière"); }

[UnityTest] public IEnumerator ChestMags_SitInTheirPouches()
{ yield return Stand();
  foreach (var p in HostMags.Pouches)
  { var mag = HostChest.ChestMagView(p.Type, p.Slot); Assert.IsNotNull(mag, $"{p.Type} {p.Slot}");
    Assert.Less(Vector3.Distance(HostChest.PouchView(p.Type, p.Slot).position, mag.transform.position), 0.001f); } }

[UnityTest] public IEnumerator Client_SeesHostPlateAndMags()
{ yield return Stand();
  yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.PouchViewCount == 8
                                            && ClientViewOfHostChest.ChestMagView(AmmoType.Rifle556, 2) != null);
  AssertOnTimeout("plastron de l'hôte invisible chez le client"); }

[UnityTest] public IEnumerator MagInHand_FollowsHand_SeenByClient()
{ yield return Stand();
  HostMags.ServerTake(AmmoType.Pistol9, 0, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.HandMagView(HandSide.Left) != null);
  AssertOnTimeout("chargeur en main invisible chez le client");
  Assert.IsNull(HostChest.ChestMagView(AmmoType.Pistol9, 0));
  Assert.Less(Vector3.Distance(HostChest.HandMagView(HandSide.Left).GripPoint.position, HostAvatar.GripFrame(HandSide.Left).position), 0.001f); }

[UnityTest] public IEnumerator WeaponToReserve_HidesItsPouches_KeepsMags()
{ yield return Stand();
  yield return HostEquip(WeaponId.Rifle); yield return HostEquip(WeaponId.Shotgun);   // le fusil d'assaut part en réserve
  Assert.AreEqual(5, HostChest.PouchViewCount); Assert.IsNull(HostChest.ChestMagView(AmmoType.Rifle556, 0));
  Assert.AreEqual(90, HostMags.Mirror.ChestRounds(AmmoType.Rifle556), "chargeurs gardés");
  yield return HostEquip(WeaponId.Rifle);
  Assert.AreEqual(8, HostChest.PouchViewCount); Assert.IsNotNull(HostChest.ChestMagView(AmmoType.Rifle556, 0)); }

// GeneratedAssetsTests (EditMode)
[Test] public void PlayerPrefab_HasChestRig_WithPlatePouchAndMagazines()
{ var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<ChestRig>();
  Assert.IsNotNull(chest); Assert.IsNotNull(chest.Plate); Assert.IsNotNull(chest.Pouch.transform.Find("Glow"));
  foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 })
  { Assert.IsNotNull(chest.MagazinePrefabs[(int)t], t.ToString()); Assert.AreEqual(t, chest.MagazinePrefabs[(int)t].Type);
    Assert.IsNotNull(chest.MagazinePrefabs[(int)t].GripPoint); } }
```

`HostEquip(model)` : `Loadout.Equip(Loadout.Inventory.FindModel(model).Value, HandSide.Right)`, puis deux images.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests`. Attendu : erreur de compilation (`ChestRig` inconnu).
- [ ] **Étape 3 : implémenter** `MagazineView` et `ChestRig`, ajouter `ChestRig` dans `PlayerPrefabFactory` juste après `HolsterRig`, puis les maillages et leur branchement.
- [ ] **Étape 4 : réussite** :
  - `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests` ;
  - régénérer les prefabs (commande des Contraintes globales) ;
  - `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode`, en entier.
- [ ] **Étape 5 : commit** (prefabs et maillages générés compris) : `feat(munitions): plaque porte-chargeurs visible chez tous`

### Tâche 5 : prise et rangement à la main, surbrillance

**Fichiers :** modifier `Runtime/Weapons/ChestRig.cs` et `Runtime/Player/HandInteraction.cs` ; tester `Tests/PlayMode/ChestRigTests.cs`.

**Interfaces :**
- Consomme : T1 à T4 ; `PlayerLoadout.Grip`, `PlayerLoadout.Inventory.InHandModel` ; `Haptics.Pulse` ; `Sfx.Play`.
- Produit, dans `ChestRig` (propriétaire seulement ; ailleurs, renvoie faux ou null) :
  - `bool TryTake(HandSide hand, Vector3 palm)` :
    - refusé si la main tient l'arme (`Grip.Value.Holds(hand)`) ou porte déjà un chargeur, confirmé ou en attente ;
    - la poche est `ChestLayout.TakeTarget`, avec `occupied` lu dans `Mirror` et `preferred` = le type de l'arme en main si elle a un chargeur amovible ;
    - si une poche est trouvée : une **prise en attente** est affichée tout de suite (la vue du chargeur de la poche passe dans la main ; en créatif, une copie neuve), puis `RequestTake`, `Haptics.Pulse(hand, 0.3f, 0.03f)` et `Sfx.Play(SoundId.WeaponGrab, palm, 0.5f)` ;
  - `bool Release(HandSide hand, Vector3 palm)` :
    - faux si la main ne porte rien ;
    - sinon `slot = StoreTarget` (−1 hors zone), puis `RequestRelease(hand, slot)` ;
    - la prise en attente est effacée, et le chargeur est affiché tout de suite dans la poche visée, ou dans la poche libre au plus petit numéro ;
    - `Haptics.Pulse(hand, 0.25f, 0.03f)` et `Sfx.Play(SoundId.WeaponRelease, palm, 0.5f)` ;
  - `const float PendingTimeout = 0.5f` : une prise en attente non confirmée par `Mirror.InHand(hand)` dans ce délai est abandonnée (refus de l'hôte) ;
  - `bool IsLit(AmmoType t, int slot)`. Calculé à chaque `LateUpdate` pour chaque main qui ne tient pas l'arme : `StoreTarget` si elle porte un chargeur, sinon `TakeTarget`. La poche visée active son `Glow`. Quand la poche allumée d'une main change, `Haptics.Pulse(hand, 0.1f, 0.015f)` ;
  - `string HeldLabel(HandSide hand)` : nombre de balles du chargeur porté (`"30"`, `"12"`), affiché par un `TextMesh` au-dessus du chargeur, chez le propriétaire seul ; `null` sans chargeur.
- `HandInteraction` :
  - `GripPressed` : menu des armes → viseur monté → **`_chest.TryTake`** → arme → étui → arme au sol. Le plastron passe avant l'arme parce que sa zone est collée au buste, là où le canon passe rarement.
  - `GripReleased` : viseur → **`_chest.Release`** → arme.

- [ ] **Étape 1 : tests** (joueur hôte, `Stand()` ; `Pouch(t, s)` = position de `PouchView`)

```csharp
[UnityTest] public IEnumerator HandNearPouch_LightsIt_Others_StayDark()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Sniper308, 1) + new Vector3(0, 0.02f, 0.02f);
  yield return null;
  Assert.IsTrue(HostChest.IsLit(AmmoType.Sniper308, 1));
  Assert.IsTrue(HostChest.PouchView(AmmoType.Sniper308, 1).Find("Glow").gameObject.activeSelf);
  Assert.IsFalse(HostChest.IsLit(AmmoType.Sniper308, 0)); }

[UnityTest] public IEnumerator WithRifleInHand_FreeHandOnPlate_LightsRifleMag()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle);              // main droite
  HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9, 0);
  yield return null;
  Assert.IsTrue(HostChest.IsLit(AmmoType.Rifle556, 0), "chargeur de l'arme tenue (P6)");
  Assert.IsFalse(HostChest.IsLit(AmmoType.Pistol9, 0)); }

[UnityTest] public IEnumerator GripOnPouch_TakesMag_ShownAtOnce()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556, 1);
  HostHands.GripPressed(HandSide.Left);
  Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "affiché sans attendre l'hôte");
  yield return null; yield return null;
  Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Left)); Assert.AreEqual("30", HostChest.HeldLabel(HandSide.Left)); }

[UnityTest] public IEnumerator ReleaseOnFreePouch_StoresThere()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556, 1); HostHands.GripPressed(HandSide.Left);
  yield return null; yield return null;
  HostMags.ServerForceMagRounds(HandSide.Left, 12);                           // aide de test, voir ci-dessous
  HostHands.GripReleased(HandSide.Left);                                       // main toujours sur la poche 1, libre
  yield return null; yield return null;
  Assert.AreEqual(12, HostMags.Mirror.AtPouch(AmmoType.Rifle556, 1).Rounds);
  Assert.IsNull(HostChest.HandMagView(HandSide.Left)); }

[UnityTest] public IEnumerator ReleaseAwayFromChest_ReturnsToPouch()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556, 2); HostHands.GripPressed(HandSide.Left);
  yield return null;
  HostAvatar.LeftHand.position = new Vector3(-0.5f, 1.0f, 0.6f); HostHands.GripReleased(HandSide.Left);
  yield return null; yield return null;
  Assert.IsNotNull(HostMags.Mirror.AtPouch(AmmoType.Rifle556, 2)); Assert.AreEqual(90, HostMags.Mirror.ChestRounds(AmmoType.Rifle556)); }

[UnityTest] public IEnumerator HandHoldingWeapon_DoesNotTakeMag()
{ yield return Stand(); yield return HostEquip(WeaponId.Pistol);              // main droite sur la poignée
  HostAvatar.RightHand.position = Pouch(AmmoType.Pistol9, 0);
  Assert.IsFalse(HostChest.TryTake(HandSide.Right, HostAvatar.RightHand.position));
  yield return null;
  Assert.IsFalse(HostChest.IsLit(AmmoType.Pistol9, 0), "pas de surbrillance pour la main qui tient l'arme"); }

[UnityTest] public IEnumerator HolsterReach_StillDraws_ChestDoesNotSteal()
{ yield return Stand();
  HostAvatar.RightHand.position = HostHolsters.GrabPoint(WeaponLocation.BackRight); HostHands.GripPressed(HandSide.Right);
  yield return null;
  Assert.AreEqual(WeaponId.Rifle, HostLoadout.Inventory.InHandModel); Assert.IsNull(HostChest.HandMagView(HandSide.Right)); }
```

`PlayerMagazines.ServerForceMagRounds(HandSide hand, int rounds)` est une aide de test et de diagnostic, sur le modèle de `ServerForceState` : elle fixe les balles du chargeur en main puis publie.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests`. Attendu : erreur de compilation (`TryTake` inconnu).
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : même commande, puis `tools/run-tests.sh EditMode` et `tools/run-tests.sh PlayMode`, en entier (`BodyStorageTests`, `FreeGripTests` et `WheelTests` doivent rester verts : l'ordre des prises a changé).
- [ ] **Étape 5 : commit** : `feat(munitions): prendre et ranger un chargeur à la main, poches en surbrillance`

### Tâche 6 : vérification dans le casque, et journal

- [ ] Lancer la scène du stand et vérifier dans le casque :
  1. La plaque est visible en baissant les yeux, avec 8 chargeurs : 2 de pistolet, 3 de fusil d'assaut, 3 de fusil de précision.
  2. La main libre qui approche une poche l'allume, avec une petite vibration à chaque changement de poche.
  3. Fusil d'assaut en main : n'importe où sur la plaque, c'est un chargeur de fusil d'assaut qui s'allume.
  4. Serrer la gâchette latérale : le chargeur vient dans la main, le compteur affiche `30`. Le relâcher sur une poche libre : il y entre. Le relâcher loin : il revient dans une poche.
  5. Tirer, faire B (échange provisoire), puis reprendre le chargeur rangé : il garde ses balles (`12`…).
  6. Passer le fusil d'assaut en réserve (menu X) : ses 3 poches disparaissent ; elles reviennent avec lui.
  7. Atteindre les étuis du dos et de la cuisse marche comme avant.
  8. Avec un 2ᵉ joueur simulé, on voit sa plaque et le chargeur qu'il tient.
  9. Noter les réglages à revoir (hauteur `PlateDrop`, avancée, taille de la zone) : ce sont des constantes de `ChestLayout`.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md` (« Munitions E3 (plastron) faite », avec le commit et les réglages notés).
- [ ] **Commit** : `docs: journal munitions E3`
