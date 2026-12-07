# Munitions E3 : plaque porte-chargeurs sur la poitrine (plan de code)

> **Pour les agents qui exécutent :** SOUS-COMPÉTENCE REQUISE : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases `- [ ]`.

**But :** une plaque visible sur la poitrine porte les chargeurs, chez soi et chez les autres, avec **une poche par type de munition** qui peut contenir plusieurs chargeurs. La main libre y prend un chargeur et l'y range ; la poche visée s'allume quand la main approche. Un chargeur relâché loin de la plaque **tombe au sol**, et seul son propriétaire peut l'y ramasser.

**Architecture :**
- La géométrie de la plaque est un calcul pur dans `Core/ChestLayout`, sur le modèle de `HolsterLayout`.
- Les règles (prendre, ranger, lâcher, ramasser, faire disparaître) sont dans le `MagazineLedger` de E1-E2. Un chargeur en main = `MagLocation.Hand` ; au sol = `MagLocation.Dropped`.
- Le client envoie ses intentions **par main** (prendre, relâcher, ramasser), jamais le numéro du chargeur qu'il tient. Un lâcher envoyé avant la confirmation de l'hôte s'applique donc quand même au bon chargeur.
- Le chargeur au sol est un objet réseau simulé par l'hôte (`DroppedMagazine`), sur le modèle de `DroppedWeapon`.
- `ChestRig` dessine la plaque, les poches et les chargeurs d'après `MagazineNet`, que tout le monde reçoit déjà. Chez le propriétaire seul, il gère aussi la surbrillance, la prise affichée tout de suite et les compteurs.

**Pile :** Unity 6000.4.10f1, Netcode for GameObjects 2.14, NUnit (EditMode + PlayMode avec `NetcodeIntegrationTest`).

**Dossiers de conception :**
- `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` (validé) : §2 gestes 3, 7 et 9, §3, §4, Q9, Q10, et les décisions E3 du §8 (Q12 à Q17) ;
- `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` : étape 3, questions 9, 11 bis et 12 bis.

**Prérequis :**
- L'**étape 1** (numéros d'objets) est finie : `LoadoutNet.Count` / `Entry(i)` (`.Item`, `.Model`, `.Location`), `HolsterRig` indexé par ItemId.
- **Munitions E1-E2** est fini (plan `2026-12-07-munitions-e1-e2.md`, tâches 3 à 9). Ce plan s'appuie sur :
  - `MagazineState` : `Id`, `Type`, `Capacity`, `Rounds`, `Where`, `Weapon`, `Slot` ;
  - `MagazineLedger` : `Settings`, `Magazines`, `Chamber`, `ChestRounds`, `QuickSwap`, `Restore`, le constructeur `(AmmoSettings, ItemIdAllocator)` (allocateur null pour un miroir), et `FillChest` (rangs `0..n-1` par type) ;
  - `PlayerMagazines` : `Server`, `Mirror`, `Changed`, `ServerPublish`, `ServerForceState`, `static DefaultSettings`, et `NetworkList<MagazineNet> Magazines` lisible par tous.

  Si un nom diffère dans le code livré, c'est ce code qui fait foi.
- **Prise des douilles** (utilisateur-24, `feat/douilles`) : elle s'ajoute **en dernier** dans `HandInteraction.GripPressed`. Si elle est fusionnée avant, rebaser la Tâche 5 en gardant les douilles en dernier.
- **Deux armes en main, réserve supprimée** (utilisateur, 2026-12-07 ; étape à part, placée par utilisateur-52) : une arme par main, chacune tire ; on porte au plus 2 armes en main, 2 dans le dos et 1 pistolet à la cuisse. Ce plan ne suppose jamais « une seule arme en main » : tout est rattaché à la main (`InHand(hand)`, `Grip.Value.Holds(hand)`). Si cette étape est faite avant E3, les tests qui envoient une arme « en réserve » (`HostEquip(WeaponId.Shotgun)`) la lâchent au sol à la place, et le point 7 du casque devient « lâcher le fusil d'assaut au sol ».

## Contraintes globales

- Core n'utilise ni Netcode ni MonoBehaviour. Les règles des chargeurs vivent **uniquement** dans `MagazineLedger`, et la géométrie dans `ChestLayout`.
- L'hôte fait foi. Le client n'écrit jamais l'état des chargeurs : il envoie une intention et affiche le geste tout de suite, puis l'état publié par l'hôte l'emporte.
- **Une poche par type** de munition à chargeur amovible. Un chargeur rangé a `Where = Chest` et `Slot` = son rang dans la poche (`0..n-1`, sans trou), ce qui reste compatible avec `FillChest` de E1-E2. Un chargeur en main a `Slot = (int)HandSide`.
- Décisions de l'utilisateur (2026-12-07) :
  - **Les chargeurs restent visibles même sans l'arme.** Une poche est affichée si l'arme de ce type est portée (en main ou dans un étui), si la poche contient au moins un chargeur, ou si une main tient un chargeur de ce type.
  - **Chargeur relâché trop loin : il tombe.** Relâché dans la zone de la plaque, il va dans la poche de son type. Relâché hors de la zone, ou si la poche est pleine, il tombe au sol avec la vitesse de la main.
  - **Une poche par type**, qui contient plusieurs chargeurs, avec un **petit affichage** quand il y en a plusieurs : `×3` sur le chargeur visible de la poche, `∞` en créatif.
  - **Une seule rangée**, groupée par type dans l'ordre d'`AmmoType` (9 mm, 5,56, 7,62).
  - **Pas de cartouchière** avant le chargement cartouche par cartouche (étape 5 bis, E8) : `Shell12` n'a pas de poche ici.
  - **Sons provisoires** `WeaponGrab` / `WeaponRelease` ; de vrais sons de qualité viendront plus tard.
- Valeurs fixées par les dossiers :
  - zones en surbrillance quand la main approche ;
  - la main prend un chargeur **de l'arme tenue** (P6), sinon celui de la poche allumée ;
  - les chargeurs sont visibles chez tous ;
  - chargeurs au sol : réglage de l'hôte (restent, disparaissent tout de suite, disparaissent après un délai), plafond de **12 par joueur** (le plus ancien disparaît) ;
  - seul le propriétaire ramasse ses chargeurs ;
  - créatif : poche infinie, qui donne un chargeur plein à chaque prise.
- Décisions de ce plan (à corriger au besoin) :
  - réglage par défaut des chargeurs au sol : **ils restent** ;
  - délai de disparition : 60 s ;
  - une poche contient au plus **5** chargeurs (`ChestLayout.PouchCapacity`), et la dotation est bornée à 5 par type ;
  - la main prend dans une poche **le chargeur le plus plein** ;
  - en créatif, ranger un chargeur le fait disparaître (la poche reste pleine).
- Règle de propriété (utilisateur, 2026-12-07) : une **arme** appartient au dernier joueur qui l'a tenue, mais les **chargeurs restent personnels**. Un `DroppedMagazine` n'est donc ramassé que par `OwnerPlayer`. Le porteur d'une arme se lit dans l'inventaire ou dans `DroppedWeapon.OwnerPlayer`, jamais dans `ItemId.Owner` (qui veut dire « créé pour »). On ne prend l'arme d'un autre que si elle est au sol. Elle arrive avec ses balles : son **chargeur engagé et sa cartouche chambrée partent avec elle**, et le chargeur engagé devient celui du nouveau porteur ; seuls les chargeurs isolés au sol restent à leur propriétaire. L'état d'une arme est déjà indexé par son `ItemId` (E1-E2) ; son transfert d'un ledger à l'autre appartient à l'étape 9.
- Hors périmètre : insérer ou retirer un chargeur de l'arme (E4), bacs par type (E7), avatar (étape 8, qui s'accrochera à cette plaque), menu des réglages (étape 6 ; d'ici là, réglage dans l'inspecteur via `PlayerMagazines.DefaultSettings`).
- Tests : `tools/run-tests.sh EditMode|PlayMode [filtre]`, lancé depuis la racine du dossier de travail ; une seule instance Unity par dossier. Toute nouvelle classe `NetcodeIntegrationTest` appelle `TestNetwork.UseFreePort(m_NetworkManagers)` dans `OnServerAndClientsCreated`.
- Prefabs régénérés par : `"/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -batchmode -projectPath . -executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll -quit -logFile .superpowers/logs/build.log`.
- Un commit par tâche, sur la branche de travail ; **jamais de push** sans l'accord de l'utilisateur.

## Points à surveiller

1. **Lâcher envoyé avant la confirmation de l'hôte** (client avec latence) : les intentions sont ordonnées et désignées par la main, donc le lâcher porte sur le chargeur qui vient d'être pris. Test : Tâche 4, `Client_TakeThenReleaseAtOnce_EndsInPouch`.
2. **Chargeur au sol au-delà du plafond, ou réglé pour disparaître** : le plus ancien disparaît au 13ᵉ ; « tout de suite » ne crée rien au sol ; « après un délai » le retire du ledger et du monde. Tests : Tâche 4, `Dropped_Cap12_OldestVanishes`, `Dropped_VanishNow`, `Dropped_VanishAfterDelay`.
3. **Chargeur ramassé dont l'arme n'est pas portée** : sa poche apparaît tant qu'on le tient, on peut donc le ranger. Tests : Tâche 1, `TypesShown_IncludesHeldAndStoredTypes` ; Tâche 5, `PickedUpMag_OfReserveWeapon_CanBeStored`.
4. **Poche pleine** : le chargeur relâché sur la plaque tombe au lieu de disparaître. Tests : Tâche 2, `Store_Refused_WhenPouchFull` ; Tâche 4, `ReleaseOnFullPouch_Drops`.
5. **Main qui tient l'arme, main déjà chargée, chargeur d'un autre joueur** : rien n'est pris, même avec une intention forgée. Tests : Tâche 2, `Take_Refused_WhenHandFull_OrPouchEmpty` ; Tâche 4, `Server_RefusesTake_WithHandHoldingWeapon`, `Server_RefusesPickUp_OfOtherPlayersMag`.

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/Enums.cs` (modifié) | + `DroppedMagRule { Stay, VanishNow, VanishAfter }` |
| `Core/AmmoSettings.cs` (modifié) | `MaxMagsPerType = 5`, `MaxDroppedPerPlayer = 12`, `DroppedMags`, `DroppedVanishSeconds` |
| `Core/ChestLayout.cs` (nouveau) | Types affichés, poches, poses, zone de la plaque, poche à prendre ou à remplir |
| `Core/MagazineLedger.cs` (modifié) | `InHand`, `PouchMags`, `TakeFromChest`, `StoreInChest`, `Drop`, `PickUp`, `Remove`, `DroppedOldestFirst` |
| `Runtime/Weapons/MagazineView.cs` (nouveau) | Modèle d'un chargeur (un par type) |
| `Runtime/Weapons/ChestRig.cs` (nouveau) | Plaque, poches, chargeurs et compteurs visibles chez tous ; surbrillance et geste immédiat chez le propriétaire |
| `Runtime/Weapons/DroppedMagazine.cs` (nouveau) | Chargeur au sol, objet réseau simulé par l'hôte |
| `Runtime/Weapons/PlayerMagazines.cs` (modifié) | Intentions par main (RPC), vérifications de l'hôte, apparition et disparition au sol, `Pouches` |
| `Runtime/Net/PlayerPrefabFactory.cs` (modifié) | + `ChestRig`, après `HolsterRig` |
| `Runtime/Player/HandInteraction.cs` (modifié) | Plastron et chargeur au sol dans l'ordre des prises ; lâcher |
| `Editor/WeaponPrefabBuilder.cs`, `Editor/PrefabBuilder.cs` (modifiés) | Maillages de la plaque, de la poche (avec `Glow`) et des 3 chargeurs ; prefab `DroppedMagazine` ; branchement sur le prefab joueur |
| Tests | Nouveaux : `EditMode/ChestLayoutTests.cs`, `PlayMode/ChestRigTests.cs`, `PlayMode/DroppedMagazineTests.cs`. Complétés : `EditMode/AmmoSettingsTests.cs`, `EditMode/MagazineLedgerTests.cs`, `EditMode/GeneratedAssetsTests.cs`, `PlayMode/MagazineNetworkTests.cs`, `PlayMode/TestTemplates.cs` |

---

### Tâche 1 : réglages et géométrie de la plaque (`AmmoSettings`, `ChestLayout`)

Cette tâche ne dépend ni de l'étape 1 ni de E1-E2 : elle peut être faite dès maintenant.

**Fichiers :** modifier `Core/Enums.cs` et `Core/AmmoSettings.cs` ; créer `Core/ChestLayout.cs` ; tester `Tests/EditMode/AmmoSettingsTests.cs` et `Tests/EditMode/ChestLayoutTests.cs`.

**Interfaces :**
- Consomme : `WeaponCatalog` (`Get`, `Ammo`, `Feed`) ; le repère du corps de `HolsterLayout` (origine aux yeux, x à droite, y en haut, z devant).
- Produit :
  - `enum DroppedMagRule : byte { Stay, VanishNow, VanishAfter }`.
  - `AmmoSettings` :
    - `const int MaxMagsPerType = 5` (`StartMags` ne renvoie jamais plus), `const int MaxDroppedPerPlayer = 12` ;
    - `DroppedMagRule DroppedMags = DroppedMagRule.Stay`, `float DroppedVanishSeconds = 60f`.
  - `readonly struct ChestPouch : IEquatable<ChestPouch> { AmmoType Type; Vector3 Local; }` (`Local` : centre de l'ouverture, repère du corps).
  - `static class ChestLayout` :
    - constantes `PlateDrop = 0.36f` (sous les yeux, sans mise à l'échelle : le buste ne change pas quand on s'accroupit), `PlateForward = 0.12f`, `PouchPitch = 0.075f`, `PouchCapacity = 5`, `PouchReach = 0.08f` ; zone : `ZoneMarginX = 0.06f`, `ZoneBelow = 0.12f`, `ZoneAbove = 0.10f`, `ZoneMinZ = 0.0f`, `ZoneMaxZ = 0.26f` ;
    - `static bool IsCarried(WeaponLocation l)` : `Hand`, `BackLeft`, `BackRight`, `Thigh` ;
    - `IReadOnlyList<AmmoType> TypesShown(IEnumerable<WeaponId> carriedModels, IEnumerable<AmmoType> ownedTypes)` : réunion des types à chargeur amovible des armes portées et des `ownedTypes` (types des chargeurs en poche ou en main), sans doublon, sans `FeedKind.TubeShells`, triée par valeur ;
    - `IReadOnlyList<ChestPouch> Pouches(IReadOnlyList<AmmoType> types)` : une rangée à `y = −PlateDrop`, `z = PlateForward`, centrée en x, pas `PouchPitch` ;
    - `Pose PouchPose(ChestPouch p, Vector3 head, Quaternion bodyYaw)` : position `head + bodyYaw * p.Local`, rotation `bodyYaw` ;
    - `bool InZone(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches)` : boîte du repère du corps, x dans `[minX − ZoneMarginX, maxX + ZoneMarginX]`, y dans `[−PlateDrop − ZoneBelow, −PlateDrop + ZoneAbove]`, z dans `[ZoneMinZ, ZoneMaxZ]` ; faux sans poche ;
    - `int TakeTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches, Func<AmmoType, bool> hasMag, AmmoType? preferred)` : renvoie un index dans `pouches`, ou −1. Avec `preferred`, si la paume est dans la zone et que cette poche a un chargeur : cette poche. Sinon, la poche non vide la plus proche à moins de `PouchReach` ;
    - `int StoreTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches, AmmoType type, Func<AmmoType, bool> full)` : paume dans la zone, poche de ce type affichée et non pleine → son index ; sinon −1.

- [ ] **Étape 1 : tests** (aides : `head = new Vector3(0, 1.6f, 0)`, `yaw = Quaternion.identity`, `Start = Pouches(TypesShown({ Pistol, Rifle, Sniper }, {}))`, c'est-à-dire le chargement de départ, fusil à pompe en réserve)

```csharp
// AmmoSettingsTests
[Test] public void StartMags_CappedAt5()
{ Assert.AreEqual(5, new AmmoSettings { RifleMags = 9 }.StartMags(AmmoType.Rifle556)); }

[Test] public void DroppedMags_DefaultStay_60s_Cap12()
{ var s = new AmmoSettings();
  Assert.AreEqual(DroppedMagRule.Stay, s.DroppedMags); Assert.AreEqual(60f, s.DroppedVanishSeconds); Assert.AreEqual(12, AmmoSettings.MaxDroppedPerPlayer); }

// ChestLayoutTests
[Test] public void TypesShown_CarriedWeapons_NoShells()
{ CollectionAssert.AreEqual(new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 },
      ChestLayout.TypesShown(new[] { WeaponId.Sniper, WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun }, new AmmoType[0])); }

[Test] public void TypesShown_IncludesHeldAndStoredTypes()     // les chargeurs restent visibles même sans l'arme
{ CollectionAssert.AreEqual(new[] { AmmoType.Pistol9, AmmoType.Sniper308 },
      ChestLayout.TypesShown(new[] { WeaponId.Pistol }, new[] { AmmoType.Sniper308, AmmoType.Sniper308 })); }

[Test] public void Pouches_OnePerType_CenteredRow()
{ var p = Start;
  Assert.AreEqual(3, p.Count);
  Assert.AreEqual(0f, p[1].Local.x, 1e-4f, "rangée centrée"); Assert.AreEqual(ChestLayout.PouchPitch, p[2].Local.x - p[1].Local.x, 1e-4f);
  Assert.AreEqual(-ChestLayout.PlateDrop, p[0].Local.y, 1e-4f); }

[Test] public void PouchPose_FollowsBodyYaw()
{ var turned = Quaternion.Euler(0, 90, 0); var pose = ChestLayout.PouchPose(Start[2], head, turned);
  Assert.AreEqual(head + turned * Start[2].Local, pose.position); Assert.AreEqual(turned, pose.rotation); }

[Test] public void TakeTarget_WithWeaponType_AnywhereOnPlate()
{ var palmOverPistol = head + Start[0].Local + new Vector3(0, 0, 0.03f);
  Assert.AreEqual(1, ChestLayout.TakeTarget(palmOverPistol, head, yaw, Start, _ => true, AmmoType.Rifle556), "poche de l'arme tenue (P6)");
  Assert.AreEqual(0, ChestLayout.TakeTarget(palmOverPistol, head, yaw, Start, t => t != AmmoType.Rifle556, AmmoType.Rifle556), "vide : la plus proche"); }

[Test] public void TakeTarget_NoWeapon_NearestNonEmptyWithinReach()
{ var palm = head + Start[2].Local + new Vector3(-0.02f, 0.02f, 0.02f);
  Assert.AreEqual(2, ChestLayout.TakeTarget(palm, head, yaw, Start, _ => true, null));
  Assert.AreEqual(1, ChestLayout.TakeTarget(palm, head, yaw, Start, t => t != AmmoType.Sniper308, null), "poche vide ignorée");
  Assert.AreEqual(-1, ChestLayout.TakeTarget(head + new Vector3(0, -0.36f, 0.5f), head, yaw, Start, _ => true, null), "trop loin"); }

[Test] public void StoreTarget_ItsTypeAnywhereInZone_UnlessFull()
{ var palm = head + Start[0].Local;
  Assert.AreEqual(2, ChestLayout.StoreTarget(palm, head, yaw, Start, AmmoType.Sniper308, _ => false));
  Assert.AreEqual(-1, ChestLayout.StoreTarget(palm, head, yaw, Start, AmmoType.Sniper308, t => t == AmmoType.Sniper308), "poche pleine");
  Assert.AreEqual(-1, ChestLayout.StoreTarget(head + new Vector3(0, 0, 0.6f), head, yaw, Start, AmmoType.Sniper308, _ => false), "hors zone"); }

[Test] public void InZone_FrontOfChestOnly()
{ Assert.IsTrue(ChestLayout.InZone(head + new Vector3(0, -0.36f, 0.15f), head, yaw, Start));
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0, -0.36f, -0.1f), head, yaw, Start), "dans le dos");
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0.2f, -0.83f, 0.02f), head, yaw, Start), "cuisse");
  Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0, -0.36f, 0.15f), head, yaw, new ChestPouch[0])); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.ChestLayoutTests`. Attendu : erreur de compilation (`ChestLayout` inconnu).
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode`, en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): réglages des chargeurs au sol et géométrie de la plaque`

### Tâche 2 : prendre, ranger, lâcher, ramasser (ledger)

**Fichiers :** modifier `Core/MagazineLedger.cs` ; tester `Tests/EditMode/MagazineLedgerTests.cs` (aides `New()` / `W()` de E1-E2, plus une surcharge `New(AmmoSettings)`).

**Interfaces :**
- Consomme : `ChestLayout.PouchCapacity` (T1).
- Produit, dans `MagazineLedger` :
  - `MagazineState InHand(HandSide hand)` : chargeur `Where == Hand && Slot == (int)hand`, ou null ;
  - `IReadOnlyList<MagazineState> PouchMags(AmmoType type)` : chargeurs `Chest` de ce type, triés par `Slot` ;
  - `bool TakeFromChest(AmmoType type, HandSide hand)` :
    - refusé si la main tient déjà un chargeur ou si la poche est vide ;
    - **réel** : le chargeur le plus plein de la poche (à égalité, le plus petit rang) passe en `Hand`, avec `Slot = (int)hand`, puis les rangs restants sont renumérotés `0..n-1` ;
    - **créatif** : un chargeur plein **neuf** (nouvel `ItemId`) va dans la main et la poche ne bouge pas. Refusé sans allocateur (miroir) ;
  - `bool StoreInChest(HandSide hand)` :
    - **réel** : refusé sans chargeur en main ou si la poche a déjà `PouchCapacity` chargeurs ; sinon le chargeur passe en `Chest`, au rang `n`, avec ses balles ;
    - **créatif** : le chargeur en main est retiré ;
  - `MagazineState Drop(HandSide hand)` : le chargeur en main passe en `Dropped` (`Slot = 0`), et la méthode le renvoie ; null sans chargeur ;
  - `bool PickUp(ItemId mag, HandSide hand)` : refusé si la main tient déjà un chargeur ou si le chargeur n'est pas `Dropped` ; sinon `Hand` ;
  - `bool Remove(ItemId mag)` : retire un chargeur du ledger (disparition au sol) ;
  - `IReadOnlyList<MagazineState> DroppedOldestFirst()` : chargeurs `Dropped`, dans l'ordre où ils ont été lâchés (compteur interne incrémenté par `Drop`, non publié : seul le ledger de l'hôte s'en sert).

- [ ] **Étape 1 : tests**

```csharp
[Test] public void Take_FullestMag_ToHand_RanksCompacted()
{ var l = New(); var p = l.PouchMags(AmmoType.Rifle556); p[0].Rounds = 10; p[2].Rounds = 20; var fullest = p[1];
  Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
  Assert.AreSame(fullest, l.InHand(HandSide.Left)); Assert.AreEqual(MagLocation.Hand, fullest.Where);
  CollectionAssert.AreEqual(new[] { 0, 1 }, l.PouchMags(AmmoType.Rifle556).Select(m => m.Slot)); }

[Test] public void Take_Refused_WhenHandFull_OrPouchEmpty()
{ var l = New(); l.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
  Assert.IsFalse(l.TakeFromChest(AmmoType.Pistol9, HandSide.Left), "main déjà chargée");
  l.TakeFromChest(AmmoType.Pistol9, HandSide.Right);
  l.Drop(HandSide.Left);
  Assert.IsFalse(l.TakeFromChest(AmmoType.Pistol9, HandSide.Left), "poche vide"); }

[Test] public void Store_KeepsRounds_AtEndOfPouch()
{ var l = New(); l.TakeFromChest(AmmoType.Rifle556, HandSide.Left); var m = l.InHand(HandSide.Left); m.Rounds = 12;
  Assert.IsTrue(l.StoreInChest(HandSide.Left));
  Assert.AreEqual(MagLocation.Chest, m.Where); Assert.AreEqual(2, m.Slot); Assert.AreEqual(12, m.Rounds); Assert.IsNull(l.InHand(HandSide.Left)); }

[Test] public void Store_Refused_WhenPouchFull()
{ var l = New(new AmmoSettings { RifleMags = 5 });                         // 5 chargeurs en poche
  var sixth = l.Magazines.First(m => m.Where == MagLocation.InWeapon && m.Type == AmmoType.Rifle556);
  sixth.Where = MagLocation.Hand; sixth.Slot = (int)HandSide.Left;          // le chargeur inséré, mis en main
  Assert.IsFalse(l.StoreInChest(HandSide.Left)); Assert.AreSame(sixth, l.InHand(HandSide.Left)); }

[Test] public void Drop_ThenPickUp_KeepsRounds()
{ var l = New(); l.TakeFromChest(AmmoType.Sniper308, HandSide.Right); var m = l.InHand(HandSide.Right); m.Rounds = 3;
  Assert.AreSame(m, l.Drop(HandSide.Right)); Assert.AreEqual(MagLocation.Dropped, m.Where); Assert.IsNull(l.InHand(HandSide.Right));
  Assert.IsTrue(l.PickUp(m.Id, HandSide.Left)); Assert.AreSame(m, l.InHand(HandSide.Left)); Assert.AreEqual(3, m.Rounds);
  Assert.IsFalse(l.PickUp(m.Id, HandSide.Right), "n'est plus au sol"); }

[Test] public void DroppedOldestFirst_FollowsDropOrder_RemoveForgets()
{ var l = New(); l.TakeFromChest(AmmoType.Rifle556, HandSide.Left); var a = l.Drop(HandSide.Left);
  l.TakeFromChest(AmmoType.Pistol9, HandSide.Left); var b = l.Drop(HandSide.Left);
  CollectionAssert.AreEqual(new[] { a, b }, l.DroppedOldestFirst());
  Assert.IsTrue(l.Remove(a.Id)); CollectionAssert.AreEqual(new[] { b }, l.DroppedOldestFirst());
  Assert.IsFalse(l.Magazines.Contains(a), "le chargeur disparu emporte ses balles"); }

[Test] public void Creative_TakeNeverEmptiesPouch_StoreRemovesMag()
{ var l = New(GameMode.Creative); int n = l.Magazines.Count; var pouch = l.PouchMags(AmmoType.Rifle556)[0];
  Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
  Assert.AreNotSame(pouch, l.InHand(HandSide.Left)); Assert.AreEqual(30, l.InHand(HandSide.Left).Rounds);
  Assert.AreEqual(1, l.PouchMags(AmmoType.Rifle556).Count); Assert.AreEqual(n + 1, l.Magazines.Count);
  Assert.IsTrue(l.StoreInChest(HandSide.Left)); Assert.AreEqual(n, l.Magazines.Count, "aucune accumulation"); }

[Test] public void Mirror_CannotCreateCreativeMag()
{ var src = New(GameMode.Creative); var mirror = new MagazineLedger(src.Settings, null);
  mirror.Restore(src.Magazines, src.Chambers, src.ChestShells);
  Assert.IsFalse(mirror.TakeFromChest(AmmoType.Rifle556, HandSide.Left)); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineLedgerTests`. Attendu : erreur de compilation.
- [ ] **Étape 3 : implémenter** les méthodes du bloc Interfaces.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode`, en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): prendre, ranger, lâcher et ramasser un chargeur (ledger)`

### Tâche 3 : plaque, poches et chargeurs visibles chez tous (`ChestRig`, modèles)

**Fichiers :**
- Créer : `Runtime/Weapons/MagazineView.cs`, `Runtime/Weapons/ChestRig.cs`, `Tests/PlayMode/ChestRigTests.cs` (hôte + 1 client ; `OnCreatePlayerPrefab` : `Populate` + `TestTemplates.Create` ; sol de test comme dans `BodyStorageTests` ; `UseFreePort`)
- Modifier : `Runtime/Weapons/PlayerMagazines.cs` (`Pouches`), `Runtime/Net/PlayerPrefabFactory.cs`, `Editor/WeaponPrefabBuilder.cs`, `Editor/PrefabBuilder.cs`, `Tests/PlayMode/TestTemplates.cs`, `Tests/EditMode/GeneratedAssetsTests.cs`

**Interfaces :**
- Consomme : T1, T2 ; `HolsterRig.BodyYaw` ; `PlayerAvatar.Head`, `GripFrame(hand)` ; `PlayerLoadout.Loadout` (`Count`, `Entry(i).Model`, `.Location`).
- Produit :
  - `PlayerMagazines.Pouches` (`IReadOnlyList<ChestPouch>`) : `ChestLayout.Pouches(TypesShown(modèles des entrées IsCarried, types des chargeurs Chest ou Hand du Mirror))`, recalculé quand `Loadout` ou le miroir change.
  - `class MagazineView : MonoBehaviour { public AmmoType Type; public Transform GripPoint; }`. L'origine du modèle est le centre du haut du chargeur, posé sur l'ouverture de la poche ; `GripPoint` est l'endroit où la main le tient.
  - `[DefaultExecutionOrder(111)] class ChestRig : NetworkBehaviour`. Champs de prefab : `GameObject Plate`, `GameObject Pouch` (avec un enfant `Glow`, inactif), `MagazineView[] MagazinePrefabs = new MagazineView[4]` (index = `AmmoType` ; `Shell12` reste null).
  - Lecture, pour les tests et pour E4 :
    - `Transform PlateView` ;
    - `int PouchViewCount` ;
    - `Transform PouchView(AmmoType t)` ;
    - `MagazineView PouchMagView(AmmoType t)` : le chargeur affiché dans la poche, c'est-à-dire celui que la main prendrait (le plus plein) ;
    - `string PouchLabel(AmmoType t)` : `"×n"` si n ≥ 2, `"∞"` en créatif, sinon null ;
    - `MagazineView HandMagView(HandSide hand)`.
  - `LateUpdate`, sur chaque machine, d'après `Pouches` et `Mirror` :
    - plaque : centre `head + bodyYaw * (0, −PlateDrop − 0.05, PlateForward − 0.02)`, rotation `bodyYaw`, largeur adaptée au nombre de poches (échelle x) ;
    - une vue par poche à `PouchPose`, reconstruite seulement quand la liste change ;
    - un seul chargeur visible par poche, avec `PouchLabel` affiché par un `TextMesh` posé sur sa face avant ;
    - chargeur en main : `GripPoint` sur `GripFrame(hand)` ;
    - vues réutilisées par `ItemId` ; colliders retirés des copies, comme pour l'étui de cuisse.
  - Générateur : `WeaponPrefabBuilder.BuildChestPlate()`, `BuildPouch()` et `BuildMagazine(AmmoType)`, enregistrés sous `Prefabs/Ammo/`, avec des maillages `MeshKit` simples :
    - plaque : 30 × 22 × 2 cm, vert olive ;
    - poche : boîte ouverte 6,5 × 8 × 4 cm, avec un `Glow` en matériau `Holo` ;
    - chargeurs : 9 mm droit 2,4 × 12 × 3,2 cm ; 5,56 courbe en 3 boîtes inclinées de 2,4 × 6,5 × 6 cm ; 7,62 court 2,2 × 9 × 7 cm.

    `PrefabBuilder.BuildPlayer` les assigne au `ChestRig`. `TestTemplates.Create` assigne des modèles minimaux : objets vides avec `GripPoint` et, pour la poche, un enfant `Glow`.

- [ ] **Étape 1 : tests** (`HostMags`, `HostChest`, `HostAvatar`, `ClientViewOfHostChest` ; `Stand()` comme dans `BodyStorageTests` ; `HostEquip(model)` = `Loadout.Equip(Loadout.Inventory.FindModel(model).Value, HandSide.Right)` puis deux images)

```csharp
[UnityTest] public IEnumerator Plate_ThreePouches_WithCounters()
{ yield return Stand();
  Assert.IsNotNull(HostChest.PlateView); Assert.AreEqual(3, HostChest.PouchViewCount);
  Assert.AreEqual("×3", HostChest.PouchLabel(AmmoType.Rifle556)); Assert.AreEqual("×2", HostChest.PouchLabel(AmmoType.Pistol9));
  Assert.IsNull(HostChest.PouchView(AmmoType.Shell12), "pas de cartouchière à cette étape"); }

[UnityTest] public IEnumerator PouchMag_SitsInItsPouch()
{ yield return Stand();
  foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 })
    Assert.Less(Vector3.Distance(HostChest.PouchView(t).position, HostChest.PouchMagView(t).transform.position), 0.001f, t.ToString()); }

[UnityTest] public IEnumerator Client_SeesHostPlateMagsAndCounters()
{ yield return Stand();
  yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.PouchViewCount == 3
                                            && ClientViewOfHostChest.PouchLabel(AmmoType.Sniper308) == "×3");
  AssertOnTimeout("plastron de l'hôte invisible chez le client"); }

[UnityTest] public IEnumerator MagInHand_FollowsHand_SeenByClient()
{ yield return Stand();
  HostMags.Server.TakeFromChest(AmmoType.Pistol9, HandSide.Left); HostMags.ServerPublish();
  yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.HandMagView(HandSide.Left) != null);
  AssertOnTimeout("chargeur en main invisible chez le client");
  Assert.IsNull(HostChest.PouchLabel(AmmoType.Pistol9), "un seul chargeur restant : pas de compteur");
  Assert.Less(Vector3.Distance(HostChest.HandMagView(HandSide.Left).GripPoint.position, HostAvatar.GripFrame(HandSide.Left).position), 0.001f); }

[UnityTest] public IEnumerator WeaponToReserve_MagsStayVisible()
{ yield return Stand();
  yield return HostEquip(WeaponId.Rifle); yield return HostEquip(WeaponId.Shotgun);   // le fusil d'assaut part en réserve
  Assert.AreEqual(3, HostChest.PouchViewCount, "ses chargeurs restent visibles");
  Assert.IsNotNull(HostChest.PouchMagView(AmmoType.Rifle556)); }

[UnityTest] public IEnumerator EmptyPouch_OfReserveWeapon_Disappears()
{ yield return Stand();
  yield return HostEquip(WeaponId.Pistol); yield return HostEquip(WeaponId.Shotgun);   // pistolet en réserve
  for (int i = 0; i < 2; i++) { HostMags.Server.TakeFromChest(AmmoType.Pistol9, HandSide.Left); HostMags.Server.Drop(HandSide.Left); }
  HostMags.ServerPublish(); yield return null; yield return null;
  Assert.AreEqual(2, HostChest.PouchViewCount); Assert.IsNull(HostChest.PouchView(AmmoType.Pistol9)); }

// GeneratedAssetsTests (EditMode)
[Test] public void PlayerPrefab_HasChestRig_WithPlatePouchAndMagazines()
{ var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<ChestRig>();
  Assert.IsNotNull(chest); Assert.IsNotNull(chest.Plate); Assert.IsNotNull(chest.Pouch.transform.Find("Glow"));
  foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 })
  { Assert.IsNotNull(chest.MagazinePrefabs[(int)t], t.ToString()); Assert.AreEqual(t, chest.MagazinePrefabs[(int)t].Type);
    Assert.IsNotNull(chest.MagazinePrefabs[(int)t].GripPoint); } }
```

Dans ces tests, les chargeurs lâchés par le ledger n'ont pas encore d'objet au sol (c'est la Tâche 4) : seul l'affichage du plastron est vérifié.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests`. Attendu : erreur de compilation (`ChestRig` inconnu).
- [ ] **Étape 3 : implémenter** `Pouches`, `MagazineView` et `ChestRig`, ajouter `ChestRig` dans `PlayerPrefabFactory` juste après `HolsterRig`, puis les maillages et leur branchement.
- [ ] **Étape 4 : réussite** :
  - `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests` ;
  - régénérer les prefabs (commande des Contraintes globales) ;
  - `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode`, en entier.
- [ ] **Étape 5 : commit** (prefabs et maillages générés compris) : `feat(munitions): plaque porte-chargeurs visible chez tous`

### Tâche 4 : intentions réseau et chargeur au sol (`PlayerMagazines`, `DroppedMagazine`)

**Fichiers :**
- Créer : `Runtime/Weapons/DroppedMagazine.cs`, `Tests/PlayMode/DroppedMagazineTests.cs` (hôte + 1 client, sol de test)
- Modifier : `Runtime/Weapons/PlayerMagazines.cs`, `Editor/PrefabBuilder.cs` (prefab `DroppedMagazine`, assigné à `PlayerMagazines.DroppedPrefab`)
- Tester aussi : `Tests/PlayMode/MagazineNetworkTests.cs`

**Interfaces :**
- Consomme : T1 à T3 ; `PlayerLoadout.Grip` (`NetworkVariable<GripNet>`, `Holds(hand)`) ; le modèle de `DroppedWeapon` (`Configure`, `Init`, `All`, `LostBelowY`, visuel construit depuis le joueur propriétaire).
- Produit :
  - `class DroppedMagazine : NetworkBehaviour` :
    - `static readonly List<DroppedMagazine> All` ;
    - `ItemId Mag`, `AmmoType Type`, `ulong OwnerPlayer` (`NetworkVariable`, écrites par l'hôte dans `Init`) ;
    - `static DroppedMagazine Configure(GameObject go)` : `Rigidbody` (masse 0,4 kg), `BoxCollider` aux dimensions du type (celles du générateur), `NetworkTransform` de l'hôte, `NetworkRigidbody` ;
    - `void Init(ItemId mag, AmmoType type, ulong owner, Vector3 velocity, Vector3 angular)` ;
    - `float Distance(Vector3 palm)` : distance au collider, ∞ sans collider ;
    - visuel : copie de `ChestRig.MagazinePrefabs[type]` du joueur propriétaire, construite dans `OnNetworkSpawn` ;
    - hôte : sous `DroppedWeapon.LostBelowY`, appelle `PlayerMagazines.ServerVanish(Mag)`.
  - Dans `PlayerMagazines` :
    - champ de prefab `DroppedMagazine DroppedPrefab` ;
    - propriétaire :
      - `void RequestTake(AmmoType type, HandSide hand)` → `TakeFromChestRpc` ;
      - `void RequestRelease(HandSide hand, bool onChest, Pose pose, Vector3 velocity, Vector3 angular)` → `ReleaseMagRpc` ;
      - `void RequestPickUp(DroppedMagazine m, HandSide hand)` → `PickUpMagRpc(ulong networkObjectId, HandSide hand)` ;
    - les RPC sont `[Rpc(SendTo.Server)]`. Les RPC NGO sont fiables et ordonnées : un lâcher envoyé juste après une prise est traité après elle ;
    - hôte :
      - `bool ServerTake(AmmoType type, HandSide hand)` : refusé si `Grip.Value.Holds(hand)` ou si la poche n'est pas dans `Pouches` ; sinon `Server.TakeFromChest`, puis `ServerPublish()`.
      - `bool ServerRelease(HandSide hand, bool onChest, Pose pose, Vector3 velocity, Vector3 angular)` : `onChest` et `StoreInChest` réussi → rangé. Sinon, `Drop`, puis selon `Settings.DroppedMags` :
        - `VanishNow` : `Remove`, rien n'apparaît au sol ;
        - sinon : un `DroppedMagazine` apparaît à `pose`, avec la vitesse de la main ;
        - ensuite, tant que `DroppedOldestFirst().Count > MaxDroppedPerPlayer`, le plus ancien disparaît (`ServerVanish`).

        Puis `ServerPublish()`. Renvoie faux sans chargeur en main.
      - `bool ServerPickUp(DroppedMagazine m, HandSide hand)` : refusé si `m.OwnerPlayer != OwnerClientId` ou `Grip.Value.Holds(hand)`. Sinon `Server.PickUp`, retrait de l'objet du monde (despawn), puis `ServerPublish()`.
      - `void ServerVanish(ItemId mag)` : `Remove`, retrait de l'objet du monde s'il existe, puis `ServerPublish()`.
      - `VanishAfter` : chaque `DroppedMagazine` retient l'heure où il est apparu, et l'hôte appelle `ServerVanish` une fois `DroppedVanishSeconds` écoulées.
      - `void ServerForceMagRounds(HandSide hand, int rounds)` : aide de test et de diagnostic, sur le modèle de `ServerForceState`. Elle fixe les balles du chargeur en main, puis publie.

- [ ] **Étape 1 : tests** (`ClientMags` = le `PlayerMagazines` du client, chez le client ; `ServerViewOfClientMags` = le même objet chez l'hôte ; `HostMags` = celui du joueur hôte ; `AwayPose = new Pose(new Vector3(0, 1, 0.5f), Quaternion.identity)`)

```csharp
// MagazineNetworkTests
[UnityTest] public IEnumerator Client_TakesFromChest_HostAndClientAgree()
{ ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
  AssertOnTimeout("chargeur jamais arrivé en main");
  Assert.AreEqual(ServerViewOfClientMags.Server.InHand(HandSide.Left).Id, ClientMags.Mirror.InHand(HandSide.Left).Id);
  Assert.AreEqual(2, ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count); }

[UnityTest] public IEnumerator Client_TakeThenReleaseAtOnce_EndsInPouch()
{ ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
  ClientMags.RequestRelease(HandSide.Left, true, AwayPose, Vector3.zero, Vector3.zero);   // même image
  yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null
                                            && ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count == 3);
  AssertOnTimeout("le chargeur n'est pas revenu dans sa poche");
  Assert.AreEqual(0, DroppedMagazine.All.Count); }

[UnityTest] public IEnumerator Server_RefusesTake_WithHandHoldingWeapon()
{ yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  Assert.IsFalse(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, HandSide.Right));
  Assert.IsTrue(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, HandSide.Left)); }

// DroppedMagazineTests
[UnityTest] public IEnumerator ReleaseAway_Drops_SeenByAll_KeepsRounds()
{ yield return ClientTake(AmmoType.Sniper308, HandSide.Left);
  ServerViewOfClientMags.ServerForceMagRounds(HandSide.Left, 3);
  yield return null; yield return null;
  ClientMags.RequestRelease(HandSide.Left, false, AwayPose, Vector3.zero, Vector3.zero);
  yield return WaitForConditionOrTimeOut(() => DroppedMagazine.All.Count == 2);       // copie de l'hôte + copie du client
  AssertOnTimeout("chargeur au sol absent");
  var d = ClientMags.Mirror.Magazines.Single(m => m.Where == MagLocation.Dropped);
  Assert.AreEqual(3, d.Rounds); }

[UnityTest] public IEnumerator ReleaseOnFullPouch_Drops()
{ yield return FillRiflePouchTo5_AndHoldSixth(HandSide.Left);
  ClientMags.RequestRelease(HandSide.Left, true, AwayPose, Vector3.zero, Vector3.zero);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.Magazines.Any(m => m.Where == MagLocation.Dropped));
  AssertOnTimeout("le 6ᵉ chargeur aurait dû tomber"); }

[UnityTest] public IEnumerator PickUp_OwnMag_BackInHand_ObjectGone()
{ yield return ClientDrop(AmmoType.Pistol9);
  ClientMags.RequestPickUp(ClientCopyOf(DroppedMagazine.All[0]), HandSide.Right);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Right) != null && DroppedMagazine.All.Count == 0);
  AssertOnTimeout("ramassage raté"); }

[UnityTest] public IEnumerator Server_RefusesPickUp_OfOtherPlayersMag()
{ yield return ClientDrop(AmmoType.Pistol9);
  Assert.IsFalse(HostMags.ServerPickUp(ServerCopyOf(DroppedMagazine.All[0]), HandSide.Left), "chargeur du client, ramassé par l'hôte"); }

[UnityTest] public IEnumerator Dropped_Cap12_OldestVanishes()
{ var first = ItemId.None;
  for (int i = 0; i < 13; i++)
  { ServerGiveAndDrop(ServerViewOfClientMags, AmmoType.Rifle556);
    if (i == 0) first = ServerViewOfClientMags.Server.DroppedOldestFirst()[0].Id; }
  yield return null;
  Assert.AreEqual(12, ServerViewOfClientMags.Server.DroppedOldestFirst().Count);
  Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Id == first), "le plus ancien a disparu"); }

[UnityTest] public IEnumerator Dropped_VanishNow()
{ ServerViewOfClientMags.Server.Settings.DroppedMags = DroppedMagRule.VanishNow;
  yield return ClientDrop(AmmoType.Pistol9);
  Assert.AreEqual(0, DroppedMagazine.All.Count);
  Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Where == MagLocation.Dropped)); }

[UnityTest] public IEnumerator Dropped_VanishAfterDelay()
{ var s = ServerViewOfClientMags.Server.Settings; s.DroppedMags = DroppedMagRule.VanishAfter; s.DroppedVanishSeconds = 0.3f;
  yield return ClientDrop(AmmoType.Pistol9);
  Assert.Greater(DroppedMagazine.All.Count, 0);
  yield return new WaitForSeconds(0.5f);
  Assert.AreEqual(0, DroppedMagazine.All.Count);
  Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Where == MagLocation.Dropped)); }
```

Aides à écrire dans les classes de test :
- `ClientEquip(model, hand)` : `Equip` de `ModelShortcuts` côté client, puis attente de `Grip` chez l'hôte.
- `ClientTake(type, hand)` : `RequestTake`, puis attente de `Mirror.InHand`.
- `ClientDrop(type)` : `ClientTake(type, Left)`, puis `RequestRelease(Left, false, AwayPose, …)`, puis attente que le chargeur ait quitté la main chez l'hôte.
- `FillRiflePouchTo5_AndHoldSixth(hand)` : `Restore` du ledger de l'hôte avec 5 chargeurs 5,56 en poche (rangs 0 à 4) et un 6ᵉ en main, puis `ServerPublish` et attente du miroir client.
- `ServerGiveAndDrop(mags, type)` : met un chargeur neuf en main par `Restore` (ou par `TakeFromChest` en créatif), puis `ServerRelease(Left, false, AwayPose, …)`.
- `ClientCopyOf(dropped)` / `ServerCopyOf(dropped)` : la copie de cet objet chez le client ou chez l'hôte, cherchée par `NetworkObjectId` et `NetworkManager`.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.DroppedMagazineTests`. Attendu : erreur de compilation (`DroppedMagazine` inconnu).
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces. Le prefab réseau `DroppedMagazine` se configure dans `PrefabBuilder` (comme `BuildDropped`), et dans les tests par `CreateNetworkObjectPrefab("DroppedMagazine")` puis `DroppedMagazine.Configure`.
- [ ] **Étape 4 : réussite** :
  - `tools/run-tests.sh PlayMode VRFPS.Tests.DroppedMagazineTests`, puis `VRFPS.Tests.MagazineNetworkTests` ;
  - régénérer les prefabs ;
  - `tools/run-tests.sh EditMode` et `tools/run-tests.sh PlayMode`, en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): intentions par main et chargeurs au sol`

### Tâche 5 : gestes à la main et surbrillance

**Fichiers :** modifier `Runtime/Weapons/ChestRig.cs` et `Runtime/Player/HandInteraction.cs` ; tester `Tests/PlayMode/ChestRigTests.cs` (+ prefab `DroppedMagazine`, comme en Tâche 4).

**Interfaces :**
- Consomme : T1 à T4 ; `PlayerLoadout.Grip`, l'arme tenue par l'autre main (d'après `Grip` et `Loadout`) ; `Haptics.Pulse` ; `Sfx.Play` ; la vitesse de la main, mesurée comme pour le lâcher d'une arme (celle que `ReleaseHeld` reçoit).
- Produit, dans `ChestRig` (propriétaire seulement ; ailleurs, renvoie faux ou null) :
  - `bool TryTake(HandSide hand, Vector3 palm)` :
    - refusé si la main tient l'arme (`Grip.Value.Holds(hand)`) ou porte déjà un chargeur, confirmé ou en attente ;
    - la poche est `ChestLayout.TakeTarget`, avec `hasMag` lu dans `Mirror` et `preferred` = le type de l'arme tenue par **l'autre main** si elle a un chargeur amovible (les deux mains prises : aucune prise possible, il faut d'abord ranger ou poser une arme — décision Q20 de l'utilisateur, l'akimbo a ses inconvénients) ;
    - si une poche est trouvée : une **prise en attente** est affichée tout de suite (la vue de `PouchMagView` passe dans la main ; en créatif, une copie neuve), puis `RequestTake`, `Haptics.Pulse(hand, 0.3f, 0.03f)` et `Sfx.Play(SoundId.WeaponGrab, palm, 0.5f)` ;
  - `bool TryPickUp(HandSide hand, Vector3 palm)` : refusé si la main tient l'arme ou un chargeur. Sinon, le `DroppedMagazine` du propriétaire le plus proche à moins de `GripModel.ContactTolerance` est ramassé (`RequestPickUp`), avec la même prise en attente et le même retour (vibration, son) ;
  - `bool Release(HandSide hand, Vector3 palm)` : faux si la main ne porte rien. Sinon :
    - `onChest = ChestLayout.StoreTarget(…) >= 0` ;
    - `RequestRelease(hand, onChest, pose de la vue en main, vitesse de la main, vitesse angulaire)` ;
    - la vue en main est effacée tout de suite (le chargeur réapparaît dans la poche ou au sol dès que l'état arrive) ;
    - `Haptics.Pulse(hand, 0.25f, 0.03f)` et `Sfx.Play(SoundId.WeaponRelease, palm, 0.5f)` ;
  - `const float PendingTimeout = 0.5f` : une prise en attente non confirmée par `Mirror.InHand(hand)` dans ce délai est abandonnée (refus de l'hôte) ;
  - `bool IsLit(AmmoType t)`. Calculé à chaque `LateUpdate` pour chaque main qui ne tient pas l'arme : `StoreTarget` si elle porte un chargeur, sinon `TakeTarget`. La poche visée active son `Glow`. Quand la poche allumée d'une main change, `Haptics.Pulse(hand, 0.1f, 0.015f)` ;
  - `string HeldLabel(HandSide hand)` : balles du chargeur porté (`"30"`, `"12"`), dans un `TextMesh` au-dessus du chargeur, chez le propriétaire seul ; `null` sans chargeur.
- `HandInteraction` :
  - `GripPressed` : menu des armes → viseur monté → **`_chest.TryTake`** → arme → étui → arme au sol → **`_chest.TryPickUp`** (→ douilles en dernier, quand `feat/douilles` est là). Le plastron passe avant l'arme parce que sa zone est collée au buste, là où le canon passe rarement.
  - `GripReleased` : viseur → **`_chest.Release`** → arme.

- [ ] **Étape 1 : tests** (joueur hôte, `Stand()` ; `Pouch(t)` = position de `PouchView(t)` ; aide `DropRifleMagAway()` = prise sur la poche 5,56, main déplacée en `(-0.5, 1, 0.6)`, lâcher, deux images)

```csharp
[UnityTest] public IEnumerator HandNearPouch_LightsIt_Others_StayDark()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Sniper308) + new Vector3(0, 0.02f, 0.02f);
  yield return null;
  Assert.IsTrue(HostChest.IsLit(AmmoType.Sniper308));
  Assert.IsTrue(HostChest.PouchView(AmmoType.Sniper308).Find("Glow").gameObject.activeSelf);
  Assert.IsFalse(HostChest.IsLit(AmmoType.Rifle556)); }

[UnityTest] public IEnumerator WithRifleInHand_FreeHandOnPlate_LightsRiflePouch()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle);              // main droite
  HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9);
  yield return null;
  Assert.IsTrue(HostChest.IsLit(AmmoType.Rifle556), "poche de l'arme tenue (P6)"); Assert.IsFalse(HostChest.IsLit(AmmoType.Pistol9)); }

[UnityTest] public IEnumerator GripOnPouch_TakesMag_ShownAtOnce()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
  HostHands.GripPressed(HandSide.Left);
  Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "affiché sans attendre l'hôte");
  yield return null; yield return null;
  Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Left)); Assert.AreEqual("30", HostChest.HeldLabel(HandSide.Left));
  Assert.AreEqual("×2", HostChest.PouchLabel(AmmoType.Rifle556)); }

[UnityTest] public IEnumerator ReleaseOnPlate_StoresWithItsRounds()
{ yield return Stand();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556); HostHands.GripPressed(HandSide.Left);
  yield return null; yield return null;
  HostMags.ServerForceMagRounds(HandSide.Left, 12);
  HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9);                     // n'importe où sur la plaque
  HostHands.GripReleased(HandSide.Left);
  yield return null; yield return null;
  CollectionAssert.Contains(HostMags.Mirror.PouchMags(AmmoType.Rifle556).Select(m => m.Rounds).ToList(), 12);
  Assert.IsNull(HostChest.HandMagView(HandSide.Left)); Assert.AreEqual(0, DroppedMagazine.All.Count); }

[UnityTest] public IEnumerator ReleaseAwayFromChest_Falls()
{ yield return Stand();
  yield return DropRifleMagAway();
  Assert.AreEqual(1, DroppedMagazine.All.Count); Assert.AreEqual(2, HostMags.Mirror.PouchMags(AmmoType.Rifle556).Count); }

[UnityTest] public IEnumerator GripOnDroppedMag_PicksItUp()
{ yield return Stand();
  yield return DropRifleMagAway();
  yield return new WaitForSeconds(0.5f);                                       // il est tombé sur le sol de test
  HostAvatar.RightHand.position = DroppedMagazine.All[0].transform.position;
  HostHands.GripPressed(HandSide.Right);
  yield return null; yield return null;
  Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Right)); Assert.AreEqual(0, DroppedMagazine.All.Count); }

[UnityTest] public IEnumerator PickedUpMag_OfReserveWeapon_CanBeStored()
{ yield return Stand();
  yield return HostEquip(WeaponId.Sniper); yield return HostEquip(WeaponId.Shotgun);     // fusil de précision en réserve
  for (int i = 0; i < 3; i++)                                                            // poche 7,62 vidée au sol
  { HostMags.Server.TakeFromChest(AmmoType.Sniper308, HandSide.Left);
    HostMags.ServerRelease(HandSide.Left, false, new Pose(new Vector3(0.3f * i, 0.2f, 1f), Quaternion.identity), Vector3.zero, Vector3.zero); }
  yield return new WaitForSeconds(0.5f);
  Assert.IsNull(HostChest.PouchView(AmmoType.Sniper308));
  HostAvatar.RightHand.position = DroppedMagazine.All[0].transform.position; HostHands.GripPressed(HandSide.Right);
  yield return null; yield return null;
  Assert.IsNotNull(HostChest.PouchView(AmmoType.Sniper308), "sa poche apparaît tant qu'on le tient");
  HostAvatar.RightHand.position = Pouch(AmmoType.Sniper308); HostHands.GripReleased(HandSide.Right);
  yield return null; yield return null;
  Assert.AreEqual(1, HostMags.Mirror.PouchMags(AmmoType.Sniper308).Count); }

[UnityTest] public IEnumerator HandHoldingWeapon_DoesNotTakeMag_NoGlow()
{ yield return Stand(); yield return HostEquip(WeaponId.Pistol);              // main droite sur la poignée
  HostAvatar.RightHand.position = Pouch(AmmoType.Pistol9);
  Assert.IsFalse(HostChest.TryTake(HandSide.Right, HostAvatar.RightHand.position));
  yield return null;
  Assert.IsFalse(HostChest.IsLit(AmmoType.Pistol9)); }

[UnityTest] public IEnumerator HolsterReach_StillDraws_ChestDoesNotSteal()
{ yield return Stand();
  HostAvatar.RightHand.position = HostHolsters.GrabPoint(WeaponLocation.BackRight); HostHands.GripPressed(HandSide.Right);
  yield return null;
  Assert.AreEqual(WeaponId.Rifle, HostLoadout.Inventory.InHandModel); Assert.IsNull(HostChest.HandMagView(HandSide.Right)); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.ChestRigTests`. Attendu : erreur de compilation (`TryTake` inconnu).
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : même commande, puis `tools/run-tests.sh EditMode` et `tools/run-tests.sh PlayMode`, en entier (`BodyStorageTests`, `FreeGripTests` et `WheelTests` doivent rester verts : l'ordre des prises a changé).
- [ ] **Étape 5 : commit** : `feat(munitions): prendre, ranger et ramasser un chargeur à la main, poches en surbrillance`

### Tâche 6 : vérification dans le casque, et journal

- [ ] Lancer la scène du stand et vérifier dans le casque :
  1. La plaque est visible en baissant les yeux, avec 3 poches : pistolet `×2`, fusil d'assaut `×3`, fusil de précision `×3`.
  2. La main libre qui approche une poche l'allume, avec une petite vibration à chaque changement de poche.
  3. Fusil d'assaut en main : n'importe où sur la plaque, c'est sa poche qui s'allume.
  4. Serrer la gâchette latérale : un chargeur vient dans la main, avec `30` au-dessus, et la poche passe à `×2`. Le relâcher sur la plaque : il est rangé. Le relâcher loin : il tombe.
  5. Ramasser un chargeur au sol avec la gâchette latérale. Un 2ᵉ joueur ne peut pas le ramasser.
  6. Tirer, faire B (échange provisoire), puis reprendre le chargeur rangé : il garde ses balles (`12`…).
  7. Passer le fusil d'assaut en réserve (menu X) : ses chargeurs restent visibles sur la plaque.
  8. Lâcher 13 chargeurs : le premier disparaît. Essayer, dans l'inspecteur, « disparaissent tout de suite » et « après un délai ».
  9. Atteindre les étuis du dos et de la cuisse marche comme avant.
  10. Avec un 2ᵉ joueur simulé, on voit sa plaque, ses compteurs, le chargeur qu'il tient et ceux qu'il lâche.
  11. Noter les réglages à revoir (hauteur `PlateDrop`, avancée, taille de la zone, écart des poches) : ce sont des constantes de `ChestLayout`.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md` (« Munitions E3 (plastron) faite », avec le commit et les réglages notés).
- [ ] **Commit** : `docs: journal munitions E3`
