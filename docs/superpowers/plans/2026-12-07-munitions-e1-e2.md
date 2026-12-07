# Munitions E1-E2 — plan de code

> **Pour les agents qui exécutent :** SOUS-COMPÉTENCE REQUISE : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases `- [ ]`.

**But :** les chargeurs deviennent des objets numérotés qui gardent leurs balles. L'hôte les tient dans un `MagazineLedger`, et `MagazineNet` / `ChamberNet` les diffusent à la place d'`AmmoNet`. Le HUD affiche `29+1 / 90`. La SÉCU devient un cran du sélecteur A. B garde un échange de chargeur minuté, provisoire jusqu'à l'étape 4 de la synthèse.

**Architecture :** toutes les règles sont en Core pur (`MagazineLedger`, testé en EditMode). Côté Runtime, un nouveau `PlayerMagazines` (NetworkBehaviour) contient deux ledgers :
- le **ledger de l'hôte**, qui fait foi ;
- un **ledger miroir** sur chaque machine, reconstruit depuis les `NetworkList` et utilisé par le propriétaire pour prédire ses tirs.

`AmmoState` ne sert plus qu'à l'affichage, ce qui laisse le HUD presque intact.

**Pile :** Unity 6000.4.10f1, Netcode for GameObjects 2.14, NUnit (EditMode + PlayMode avec `NetcodeIntegrationTest`).

**Dossier de conception :** `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` (validé), et la synthèse `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` (étape 2 et note de mise en œuvre).

**Prérequis :** l'étape 1 (plan `docs/superpowers/plans/2026-12-07-etape1-numeros-objets.md`) est **faite**. Ce plan utilise son interface telle que utilisateur-b9 l'a figée :
- `ItemId` (`Value`, `None`, `IsNone`, `Make`, `CreatedFor` — « créé pour », pas « porté par »), `ItemCreator { Owner, Host }`, `ItemIdAllocator(ulong owner, ItemCreator creator).Next()` ;
- `NetIds.Serialize(s, ref ItemId)` ;
- `WeaponState.Item`, `WeaponState.Model` ;
- `Inventory.Get(ItemId)`, `Inventory.All`, `Inventory.FindModel(WeaponId)` ;
- `PlayerLoadout.InHandItem` ;
- `LoadoutNet.InHandItem`, `Count`, `Entry(i)` (`.Item`, `.Model`, `.Location`, `.Slot`), `TryFind`, `ModelOf` ;
- `FireRpc` / `ReloadRpc` qui portent l'ItemId.

Les raccourcis par modèle (`RequestFire/RequestReload(WeaponId)`, `Equip(WeaponId)`, `LoadoutNet.WithInHand(WeaponId)`) n'existent plus que dans les tests PlayMode, comme extensions de `Tests/PlayMode/ModelShortcuts.cs` ; le code de jeu passe par l'ItemId. Si un nom diffère dans le code livré, c'est le code de l'étape 1 qui fait foi.

## Contraintes globales

- Core (`Assets/VRFPS/Core`) ne référence ni Unity Netcode ni UnityEngine au-delà de ce qu'il utilise déjà. Les règles des munitions vivent **uniquement** dans `MagazineLedger`.
- L'hôte fait foi. Le client n'écrit jamais l'état des munitions ; il le prédit dans son miroir, et l'hôte l'écrase.
- Commentaires et messages de test en français, dans le style des fichiers existants.
- Valeurs fixées par le dossier :
  - SÉCU = cran du sélecteur A, cycle SÉCU → coup par coup → rafale → auto (selon l'arme) ; mode de départ **coup par coup** ; le mode est conservé quand l'arme est rangée.
  - `GameMode.Real` par défaut.
  - Dotation de départ : 3 chargeurs fusil d'assaut, 3 fusil de précision, 2 pistolet, 8 cartouches.
  - Créatif : 1 chargeur par type, infini, mais le rechargement reste obligatoire.
  - Affichage `29+1`.
  - Un chargeur à moitié vide garde ses balles.
- Arme neuve : chargeur de `MagazineSize` balles inséré puis **armé**, soit `MagazineSize − 1` dans le chargeur plus 1 dans la chambre (14+1, 29+1, 4+1 ; le fusil à pompe a un tube de 7+1). Le total ne change pas par rapport à aujourd'hui.
- **Deux armes en main** (utilisateur, 2026-12-07 ; étape à part) et **arme au dernier qui l'a tenue** : ne jamais supposer une seule arme en main par joueur, ni indexer un état par (joueur, modèle). L'état des munitions et du rechargement est rattaché à l'arme (`ItemId`) ; un geste en cours, à la main (`HandSide`). Le chargeur engagé et la cartouche chambrée suivent l'arme quand elle change de porteur (transfert à l'étape 9).
- Poches du plastron en E1-E2 : fixes, une par chargeur de la dotation (3 / 3 / 2). Les poches selon les armes portées arriveront à l'étape 3.
- Hors périmètre : pas de visuel de chargeur, pas de geste, pas de bac par type (étapes 3 à 5). `WeaponSpec.ReserveAmmo` et `ReloadSeconds` restent (l'audio et le minutage provisoire de B s'en servent) ; ils seront retirés à l'étape 4.
- Tests : `tools/run-tests.sh EditMode|PlayMode [filtre]` (le filtre est un nom de test complet ou partiel, par ex. `VRFPS.Tests.MagazineLedgerTests`). Unity doit être fermé sur le projet.
- Un commit par tâche, sur la branche de travail ; **jamais de push** sans l'accord de l'utilisateur.

## Points à surveiller

1. **Tir refusé ou prédit en double** : le miroir du propriétaire doit revenir exactement à l'état de l'hôte (`ResyncAmmoRpc`). Test : Tâche 8, `RejectedShot_ResyncsOwnerMirror`.
2. **B quand le plastron ne contient que des chargeurs vides ou moins pleins** : refus, sans échange en boucle ni chargeur perdu. Test : Tâche 5, `QuickSwap_Refused_WhenNoFullerMagOnChest`.
3. **Changer d'arme pendant le rechargement** : aucune balle ni aucun chargeur perdu. Test : Tâche 8, `Server_SwitchWeapon_CancelsReload_KeepsAmmo` (adapté).
4. **SÉCU** : la gâchette ne tire pas et ne fait pas de clic à vide, et l'hôte refuse un tir forgé en SÉCU. Tests : Tâche 1, `Safe_NeverFires` et `Server_RejectsFireInSafe`.
5. **LoadoutNet du propriétaire arrivé après le spawn chez l'hôte** : l'hôte crée la chambre de l'arme à la première demande au lieu de refuser. Test : Tâche 7, `ServerConsumeShot_UnknownWeaponFromLoadout_IsLoadedFirst`.

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/Enums.cs` (modifié) | + `FireMode.Safe` (ajouté **à la fin** : les octets déjà publiés ne bougent pas), `AmmoType`, `FeedKind`, `MagLocation`, `GameMode` |
| `Core/WeaponSpec.cs`, `Core/WeaponCatalog.cs` (modifiés) | + `AmmoType Ammo`, `FeedKind Feed` ; `Safe` en tête des modes ; `MagazineCapacity(AmmoType)` |
| `Core/WeaponState.cs` (modifié) | Mode de départ `Semi` (et non plus `FireModes[0]`) |
| `Core/FireControl.cs` (modifié) | Démarre sur `Semi`, ne tire pas en `Safe` (T1) ; plus de munitions en paramètre (T8) |
| `Core/AmmoState.cs` (réécrit en T8) | Vue en lecture seule : `Magazine`, `Chambered`, `Reserve` |
| `Core/AmmoSettings.cs` (nouveau) | Réglages de l'hôte : mode, dotation |
| `Core/MagazineState.cs` (nouveau) | `MagazineState` (un chargeur) et `ChamberState` (une arme : chargeur inséré ou tube, chambre, culasse) |
| `Core/MagazineLedger.cs` (nouveau) | Toutes les règles |
| `Runtime/Net/NetStates.cs` (modifié) | + `MagazineNet`, `ChamberNet` ; − `AmmoNet` (T8) |
| `Runtime/Weapons/PlayerMagazines.cs` (nouveau) | Ledger de l'hôte, `NetworkList`s, miroir, vue, prédiction |
| `Runtime/Net/PlayerPrefabFactory.cs` (modifié) | + `PlayerMagazines` |
| `Runtime/Weapons/WeaponFiring.cs`, `PlayerLoadout.cs` (modifiés) | Tir et B via `PlayerMagazines` ; − `Ammo`, − `AdoptServerAmmo` |
| `Runtime/UI/HudLogic.cs`, `AmmoHologram.cs` ; `Runtime/Audio/SfxPlayer.cs` ; `Runtime/Range/AmmoCrate.cs` (modifiés) | Lecture de la nouvelle vue ; le bac bouche-trou appelle `ServerRefillAll` |
| Tests | Nouveaux : `EditMode/MagazineLedgerTests.cs`, `EditMode/MagazineNetTests.cs`, `PlayMode/MagazineNetworkTests.cs`. Adaptés : `FireControlTests`, `WeaponCatalogTests`, `HudLogicTests`, `InventoryTests`, `FiringTests`, `RangeTests`, `TwoPlayerTests` |

---

# E1 — Core (aucun changement réseau ; en jeu, seule la SÉCU est visible)

### Tâche 1 : cran SÉCU sur le sélecteur A

**Fichiers :**
- Modifier : `Core/Enums.cs`, `Core/WeaponCatalog.cs`, `Core/WeaponState.cs`, `Core/FireControl.cs`, `Runtime/UI/HudLogic.cs`, `Runtime/Weapons/WeaponFiring.cs`
- Tester : `Tests/EditMode/FireControlTests.cs`, `WeaponCatalogTests.cs`, `HudLogicTests.cs`, `Tests/PlayMode/FiringTests.cs`

**Interfaces :**
- Produit : `enum FireMode : byte { Semi, Burst, Auto, Safe }` ; `WeaponSpec.FireModes` commence par `Safe` (pistolet, fusil à pompe, fusil de précision : `{ Safe, Semi }` ; fusil d'assaut : `{ Safe, Semi, Burst, Auto }`) ; `FireControl` démarre sur `Semi` ; `HudText.Mode(FireMode.Safe) == "SÛR"`.

- [ ] **Étape 1 : écrire les tests qui échouent**

```csharp
// FireControlTests
[Test] public void StartsInSemi()
{ Assert.AreEqual(FireMode.Semi, new FireControl(WeaponCatalog.Get(WeaponId.Rifle)).Mode); }

[Test] public void CycleMode_Rifle()      // remplace l'ancien
{ var (fc, _) = Make(WeaponId.Rifle);
  Assert.AreEqual(FireMode.Burst, fc.CycleMode()); Assert.AreEqual(FireMode.Auto, fc.CycleMode());
  Assert.AreEqual(FireMode.Safe, fc.CycleMode()); Assert.AreEqual(FireMode.Semi, fc.CycleMode()); }

[Test] public void CycleMode_Pistol()     // remplace l'ancien
{ var (fc, _) = Make(WeaponId.Pistol);
  Assert.AreEqual(FireMode.Safe, fc.CycleMode()); Assert.AreEqual(FireMode.Semi, fc.CycleMode()); }

[Test] public void Safe_NeverFires()
{ var (fc, ammo) = Make(WeaponId.Rifle); fc.SetMode(FireMode.Safe);
  for (int i = 0; i < 50; i++) Assert.AreEqual(0, fc.Tick(i * 0.1f, i % 2 == 0, ref ammo)); }
// Auto_RespectsCadence et Burst_FiresThreeThenStops : inchangés (CycleMode depuis Semi donne toujours Burst puis Auto).

// WeaponCatalogTests.Rifle_Values
CollectionAssert.AreEqual(new[] { FireMode.Safe, FireMode.Semi, FireMode.Burst, FireMode.Auto }, r.FireModes);
// + pour chaque spec : Assert.AreEqual(FireMode.Safe, spec.FireModes[0]); CollectionAssert.Contains(spec.FireModes, FireMode.Semi);

// HudLogicTests.HudText_Formats
Assert.AreEqual("SÛR", HudText.Mode(FireMode.Safe));

// InventoryTests (nouveau)
[Test] public void NewWeapon_StartsInSemi()
{ var inv = new WeaponInventory();   // joueur 0 (étape 1)
  foreach (var item in inv.All) Assert.AreEqual(FireMode.Semi, inv.Get(item).Mode); }
```

```csharp
// FiringTests (PlayMode)
[UnityTest] public IEnumerator Server_RejectsFireInSafe()
{
    var t = Target(new Vector3(1f, 1f, 0.2f));
    yield return Equip(WeaponId.Rifle);                       // aide existante
    // mode SÉCU publié par le propriétaire dans l'entrée LoadoutNet de l'arme en main
    Loadout.Inventory.Get(Loadout.InHandItem.Value).Mode = FireMode.Safe; Loadout.Publish();
    yield return null;
    Firing.RequestFire(Loadout.InHandItem.Value, Origin, Vector3.forward);
    yield return null; yield return null;
    Assert.AreEqual(0, t.Hits);
}
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode VRFPS.Tests.FireControlTests`. Attendu : erreur de compilation sur `FireMode.Safe`.
- [ ] **Étape 3 : implémenter**
  - Ajouter `Safe` à la fin de `FireMode`.
  - Mettre les tableaux de modes dans `WeaponCatalog`.
  - `WeaponState.CreateDefault` : `Mode = FireMode.Semi`.
  - `FireControl(WeaponSpec)` : `_modeIndex` = index de `Semi`.
  - `Tick` : `if (Mode == FireMode.Safe) { _burstRemaining = 0; return 0; }`, après la mise à jour de `_wasHeld`.
  - `HudText.Mode` : `FireMode.Safe => "SÛR"`.
  - `WeaponFiring` côté propriétaire : ne pas lever `AnyDryFire` en `Safe`.
  - `WeaponFiring.ServerAccept` : refuser si le mode de l'entrée en main est `Safe`. Lire le mode publié par le propriétaire : `Loadout.Value.Get(item).Mode` (`WeaponSlotNet`, valeur par défaut si le numéro est absent ; confirmé par l'étape 1).
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode VRFPS.Tests.FiringTests`. Attendu : tout passe.
- [ ] **Étape 5 : commit** : `feat(armes): cran SÉCU sur le sélecteur A, départ en coup par coup`

### Tâche 2 : types de munition et réglages de l'hôte

**Fichiers :**
- Modifier : `Core/Enums.cs`, `Core/WeaponSpec.cs`, `Core/WeaponCatalog.cs`
- Créer : `Core/AmmoSettings.cs`
- Tester : `Tests/EditMode/WeaponCatalogTests.cs`, `Tests/EditMode/AmmoSettingsTests.cs` (nouveau)

**Interfaces :**
- Produit :
  - `enum AmmoType : byte { Pistol9, Rifle556, Shell12, Sniper308 }`
  - `enum FeedKind : byte { DetachableMag, TubeShells }`
  - `enum MagLocation : byte { InWeapon, Chest, Hand, Dropped }`
  - `enum GameMode : byte { Real, Creative }`
  - `WeaponSpec.Ammo` (`AmmoType`), `WeaponSpec.Feed` (`FeedKind`), en paramètres du constructeur après `magazineSize`
  - `static int WeaponCatalog.MagazineCapacity(AmmoType t)` (le `MagazineSize` de la première arme de ce type)
  - `[Serializable] sealed class AmmoSettings { public GameMode Mode = GameMode.Real; public int PistolMags = 2, RifleMags = 3, SniperMags = 3, StartShells = 8; public int StartMags(AmmoType t); }` : en créatif, `StartMags` renvoie 1 pour tout type à chargeur ; `Shell12` renvoie toujours 0 (les cartouches sont comptées dans `StartShells`).

- [ ] **Étape 1 : tests**

```csharp
// WeaponCatalogTests
[Test] public void AmmoTypes()
{ Assert.AreEqual(AmmoType.Pistol9, WeaponCatalog.Get(WeaponId.Pistol).Ammo);
  Assert.AreEqual(AmmoType.Rifle556, WeaponCatalog.Get(WeaponId.Rifle).Ammo);
  Assert.AreEqual(AmmoType.Shell12, WeaponCatalog.Get(WeaponId.Shotgun).Ammo);
  Assert.AreEqual(AmmoType.Sniper308, WeaponCatalog.Get(WeaponId.Sniper).Ammo);
  Assert.AreEqual(FeedKind.TubeShells, WeaponCatalog.Get(WeaponId.Shotgun).Feed);
  Assert.AreEqual(FeedKind.DetachableMag, WeaponCatalog.Get(WeaponId.Sniper).Feed);
  Assert.AreEqual(30, WeaponCatalog.MagazineCapacity(AmmoType.Rifle556));
  Assert.AreEqual(15, WeaponCatalog.MagazineCapacity(AmmoType.Pistol9)); }

// AmmoSettingsTests
[Test] public void Defaults_AreReal_332_And8Shells()
{ var s = new AmmoSettings();
  Assert.AreEqual(GameMode.Real, s.Mode);
  Assert.AreEqual(3, s.StartMags(AmmoType.Rifle556)); Assert.AreEqual(3, s.StartMags(AmmoType.Sniper308));
  Assert.AreEqual(2, s.StartMags(AmmoType.Pistol9)); Assert.AreEqual(0, s.StartMags(AmmoType.Shell12));
  Assert.AreEqual(8, s.StartShells); }

[Test] public void Settings_Creative_OneMagPerType()
{ var s = new AmmoSettings { Mode = GameMode.Creative };
  Assert.AreEqual(1, s.StartMags(AmmoType.Rifle556)); Assert.AreEqual(1, s.StartMags(AmmoType.Pistol9)); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.WeaponCatalogTests`. Attendu : erreur de compilation.
- [ ] **Étape 3 : implémenter** comme dans le bloc Interfaces.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode`.
- [ ] **Étape 5 : commit** : `feat(munitions): types de munition, alimentation et réglages de l'hôte`

### Tâche 3 : chargeurs, chambres et dotation (`MagazineLedger`, mise en place)

**Fichiers :** créer `Core/MagazineState.cs` et `Core/MagazineLedger.cs` ; tester `Tests/EditMode/MagazineLedgerTests.cs`.

**Interfaces :**
- Consomme : `ItemId`, `ItemIdAllocator`, `ItemCreator` (étape 1) ; `AmmoSettings`, `WeaponCatalog.MagazineCapacity` (T2).
- Produit :
  - `sealed class MagazineState { ItemId Id {get;} AmmoType Type {get;} int Capacity {get;} int Rounds; MagLocation Where; ItemId Weapon; int Slot; MagazineState(ItemId id, AmmoType type, int rounds) }`. `Capacity` vient du catalogue. `Weapon` sert si `Where == InWeapon`, `Slot` (index de poche) si `Where == Chest`.
  - `sealed class ChamberState { ItemId Weapon {get;} WeaponId Model {get;} ItemId Inserted; int TubeRounds; bool Chambered; bool BoltLocked; ChamberState(ItemId weapon, WeaponId model) }`
  - `sealed class MagazineLedger` :
    - `MagazineLedger(AmmoSettings settings, ItemIdAllocator ids)` : `ids` peut être null pour un miroir, qui ne crée jamais de chargeur ;
    - `AmmoSettings Settings {get;}`, `IReadOnlyList<MagazineState> Magazines {get;}`, `IReadOnlyList<ChamberState> Chambers {get;}`, `int ChestShells {get;}` ;
    - `ChamberState Chamber(ItemId weapon)` (null si inconnue) ;
    - `ChamberState EnsureWeapon(ItemId weapon, WeaponId model)` : idempotent ; arme neuve = chargeur plein inséré et armé, ou tube plein et armé pour le fusil à pompe ;
    - `void FillChest()` : vide les poches et les cartouches, puis applique la dotation (`StartMags` par type, poches 0..n-1 ; `ChestShells = StartShells`) ;
    - `int LoadedRounds(ItemId weapon)` (balles dans le chargeur inséré ou le tube, hors chambre), `int ChestRounds(AmmoType t)` (somme des chargeurs en poche du type, ou `ChestShells` pour `Shell12`).

- [ ] **Étape 1 : tests** (aide commune : `static MagazineLedger New(GameMode m = GameMode.Real)` qui crée le ledger avec `new ItemIdAllocator(1, ItemCreator.Host)` et `EnsureWeapon` sur `W(model)`, où `W(model) = WeaponInventory.StarterItem(1, model)` (numéros 1 à 4, fournis par l'étape 1), puis `FillChest()`)

```csharp
[Test] public void NewWeapon_IsLoadedAndChambered()
{ var l = New();
  Assert.AreEqual(29, l.LoadedRounds(W(WeaponId.Rifle))); Assert.IsTrue(l.Chamber(W(WeaponId.Rifle)).Chambered);
  Assert.AreEqual(14, l.LoadedRounds(W(WeaponId.Pistol))); Assert.AreEqual(4, l.LoadedRounds(W(WeaponId.Sniper)));
  Assert.AreEqual(7, l.Chamber(W(WeaponId.Shotgun)).TubeRounds); Assert.IsTrue(l.Chamber(W(WeaponId.Shotgun)).Inserted.IsNone); }

[Test] public void Chest_HasStartingAllowance()
{ var l = New();
  Assert.AreEqual(90, l.ChestRounds(AmmoType.Rifle556)); Assert.AreEqual(30, l.ChestRounds(AmmoType.Pistol9));
  Assert.AreEqual(15, l.ChestRounds(AmmoType.Sniper308)); Assert.AreEqual(8, l.ChestRounds(AmmoType.Shell12));
  Assert.AreEqual(3 + 8, l.Magazines.Count);                    // 3 insérés + 3 + 3 + 2 en poche
  CollectionAssert.AreEqual(new[] { 0, 1, 2 }, l.Magazines.Where(m => m.Where == MagLocation.Chest && m.Type == AmmoType.Rifle556).Select(m => m.Slot).OrderBy(s => s)); }

[Test] public void MagIds_AreUnique_HostCreated_ForPlayer()
{ var l = New();
  Assert.AreEqual(l.Magazines.Count, l.Magazines.Select(m => m.Id).Distinct().Count());
  Assert.IsTrue(l.Magazines.All(m => m.Id.Creator == ItemCreator.Host && m.Id.CreatedFor(1))); }

[Test] public void EnsureWeapon_IsIdempotent()
{ var l = New(); int n = l.Magazines.Count;
  Assert.AreSame(l.Chamber(W(WeaponId.Rifle)), l.EnsureWeapon(W(WeaponId.Rifle), WeaponId.Rifle));
  Assert.AreEqual(n, l.Magazines.Count); }

[Test] public void Creative_OneMagPerType()
{ var l = New(GameMode.Creative); Assert.AreEqual(30, l.ChestRounds(AmmoType.Rifle556)); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineLedgerTests`. Attendu : erreur de compilation.
- [ ] **Étape 3 : implémenter.** Listes internes `List<MagazineState>` et `List<ChamberState>`. Le chargeur inséré a `Where = InWeapon` et `Weapon = arme`.
- [ ] **Étape 4 : réussite** : même commande.
- [ ] **Étape 5 : commit** : `feat(munitions): MagazineLedger, chargeurs numérotés et dotation de départ`

### Tâche 4 : tir avec chambre et culasse bloquée

**Fichiers :** `Core/MagazineLedger.cs` ; tests dans `MagazineLedgerTests.cs`.

**Interfaces :** produit `bool ConsumeShot(ItemId weapon)` et `void ForceState(ItemId weapon, int loadedRounds, bool chambered)` (pour les tests et le diagnostic : fixe les balles du chargeur inséré ou du tube et la chambre ; `BoltLocked = !chambered && loadedRounds == 0`).

Règle de `ConsumeShot` : refusé (`false`) si l'arme est inconnue ou non chambrée. Sinon, la chambre se vide, puis une balle est reprise dans le chargeur inséré ou le tube s'il en reste (`Chambered = true`) ; s'il n'en reste pas, `BoltLocked = true`. Renvoie `true`.

- [ ] **Étape 1 : tests**

```csharp
[Test] public void Shot_ConsumesChamber_ThenFeedsFromMag()
{ var l = New(); var r = W(WeaponId.Rifle);
  Assert.IsTrue(l.ConsumeShot(r)); Assert.AreEqual(28, l.LoadedRounds(r)); Assert.IsTrue(l.Chamber(r).Chambered); }

[Test] public void LastRound_LocksBolt_ThenRefuses()
{ var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 0, true);
  Assert.IsTrue(l.ConsumeShot(p));
  Assert.IsFalse(l.Chamber(p).Chambered); Assert.IsTrue(l.Chamber(p).BoltLocked);
  Assert.IsFalse(l.ConsumeShot(p)); }

[Test] public void FullMagazine_GivesCapacityShots()
{ var l = New(); var p = W(WeaponId.Pistol); int n = 0; while (l.ConsumeShot(p)) n++;
  Assert.AreEqual(15, n); }

[Test] public void Shotgun_FeedsFromTube()
{ var l = New(); var s = W(WeaponId.Shotgun); Assert.IsTrue(l.ConsumeShot(s)); Assert.AreEqual(6, l.Chamber(s).TubeRounds); }

[Test] public void UnknownWeapon_Refused()
{ Assert.IsFalse(New().ConsumeShot(ItemId.Make(1, ItemCreator.Owner, 99))); }
```

- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineLedgerTests`
- [ ] **Étape 5 : commit** : `feat(munitions): tir par la chambre, culasse bloquée à vide`

### Tâche 5 : échange provisoire (B) et créatif

**Fichiers :** `Core/MagazineLedger.cs` ; tests dans `MagazineLedgerTests.cs`.

**Interfaces :** produit `bool CanQuickSwap(ItemId weapon)`, `bool QuickSwap(ItemId weapon)` et `void RefillAll()` (pour le bac bouche-trou : chaque arme redevient neuve, avec un chargeur plein armé, puis `FillChest()`).

Règles de `QuickSwap`. Elles sont provisoires et disparaîtront à l'étape 4 ; elles sont écrites pour garder exactement le compte des balles.
- **Chargeur amovible, mode réel** : on prend en poche le chargeur du type de l'arme qui a le plus de balles, et il faut qu'il en ait **plus** que le chargeur inséré, sinon c'est refusé. Le chargeur inséré prend **la poche libérée**, avec ses balles ; le chargeur pris est inséré.
- **Chargeur amovible, mode créatif** : refusé si le chargeur inséré est plein. Sinon, le chargeur inséré est supprimé et un chargeur plein neuf (nouvel `ItemId`) est inséré ; les poches ne bougent pas.
- **Tube (fusil à pompe)** : on ajoute `min(capacité − TubeRounds, ChestShells)` cartouches (en créatif, jusqu'à la capacité, sans décompter). Refusé si rien ne peut entrer.
- **Dans tous les cas** : si la chambre est vide et que le chargeur ou le tube a des balles, une balle est chambrée et `BoltLocked = false`. C'est l'armement automatique provisoire, jusqu'à l'étape 4.

- [ ] **Étape 1 : tests**

```csharp
[Test] public void QuickSwap_HalfEmptyMag_KeepsItsRounds()
{ var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 12, true);
  var old = l.Chamber(r).Inserted;
  Assert.IsTrue(l.QuickSwap(r));
  Assert.AreEqual(30, l.LoadedRounds(r)); Assert.IsTrue(l.Chamber(r).Chambered);
  var back = l.Magazines.Single(m => m.Id.Equals(old));
  Assert.AreEqual(MagLocation.Chest, back.Where); Assert.AreEqual(12, back.Rounds);
  Assert.AreEqual(60 + 12, l.ChestRounds(AmmoType.Rifle556)); }

[Test] public void QuickSwap_TakesFullestMag_AndReusesItsPouch()
{ var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 12, true); l.QuickSwap(r); // poche A : 12
  l.ForceState(r, 5, true);
  var fullest = l.Magazines.Where(m => m.Where == MagLocation.Chest).OrderByDescending(m => m.Rounds).First();
  int pouch = fullest.Slot;
  l.QuickSwap(r);
  Assert.AreEqual(30, l.LoadedRounds(r));
  Assert.AreEqual(pouch, l.Magazines.Single(m => m.Where == MagLocation.Chest && m.Rounds == 5).Slot); }

[Test] public void QuickSwap_Refused_WhenNoFullerMagOnChest()
{ var l = New(); var p = W(WeaponId.Pistol);
  foreach (var m in l.Magazines.Where(m => m.Type == AmmoType.Pistol9 && m.Where == MagLocation.Chest)) m.Rounds = 3;
  l.ForceState(p, 3, true);
  Assert.IsFalse(l.CanQuickSwap(p)); Assert.IsFalse(l.QuickSwap(p));
  Assert.AreEqual(3, l.LoadedRounds(p)); Assert.AreEqual(6, l.ChestRounds(AmmoType.Pistol9)); }

[Test] public void QuickSwap_Empty_RechambersFromNewMag()
{ var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false);
  Assert.IsTrue(l.Chamber(r).BoltLocked);
  Assert.IsTrue(l.QuickSwap(r));
  Assert.AreEqual(29, l.LoadedRounds(r)); Assert.IsTrue(l.Chamber(r).Chambered); Assert.IsFalse(l.Chamber(r).BoltLocked); }

[Test] public void QuickSwap_TotalRoundsConserved_Real()
{ var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 7, true);
  int before = 7 + 1 + l.ChestRounds(AmmoType.Rifle556);
  l.QuickSwap(r);
  Assert.AreEqual(before, l.LoadedRounds(r) + 1 + l.ChestRounds(AmmoType.Rifle556)); }

[Test] public void QuickSwap_Creative_FreshMag_ChestUntouched()
{ var l = New(GameMode.Creative); var r = W(WeaponId.Rifle); l.ForceState(r, 3, true);
  var old = l.Chamber(r).Inserted;
  Assert.IsTrue(l.QuickSwap(r));
  Assert.AreEqual(30, l.LoadedRounds(r)); Assert.IsFalse(l.Chamber(r).Inserted.Equals(old));
  Assert.IsFalse(l.Magazines.Any(m => m.Id.Equals(old)));
  Assert.AreEqual(30, l.ChestRounds(AmmoType.Rifle556)); }

[Test] public void QuickSwap_Shotgun_LoadsShellsFromChest()
{ var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 2, true);
  Assert.IsTrue(l.QuickSwap(s)); Assert.AreEqual(8, l.Chamber(s).TubeRounds); Assert.AreEqual(2, l.ChestShells); }

[Test] public void RefillAll_RestoresNewState()
{ var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false); l.QuickSwap(r); l.RefillAll();
  Assert.AreEqual(29, l.LoadedRounds(r)); Assert.AreEqual(90, l.ChestRounds(AmmoType.Rifle556)); }
```

- [ ] **Étape 2 : échec** · [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineLedgerTests`
- [ ] **Étape 5 : commit** : `feat(munitions): échange provisoire de chargeur (B) et mode créatif`

**Fin de E1** : `tools/run-tests.sh EditMode` et `tools/run-tests.sh PlayMode` passent en entier. En jeu, A fait le tour SÉCU → modes ; le reste est inchangé.

---

# E2 — réseau (`MagazineNet` / `ChamberNet` remplacent `AmmoNet`)

### Tâche 6 : structures réseau et miroir

**Fichiers :**
- Modifier : `Runtime/Net/NetStates.cs`, `Core/MagazineLedger.cs`
- Créer : `Tests/EditMode/MagazineNetTests.cs` (style `GripNetTests`, aller-retour par `FastBufferWriter` / `FastBufferReader`)

**Interfaces :**
- Produit :
  - `struct MagazineNet : INetworkSerializable, IEquatable<MagazineNet>` : champs `ItemId _id, _weapon` (sérialisés par `NetIds.Serialize`), `byte _type, _rounds, _where, _slot` ; `static MagazineNet From(MagazineState m)` ; `MagazineState ToState()`.
  - `struct ChamberNet : INetworkSerializable, IEquatable<ChamberNet>` : `ItemId _weapon, _inserted`, `byte _model, _tube, _flags` (bit 0 = chambrée, bit 1 = culasse bloquée) ; `From(ChamberState)` ; `ChamberState ToState()`.
  - `MagazineLedger.Restore(IEnumerable<MagazineState> magazines, IEnumerable<ChamberState> chambers, int chestShells)` : remplace tout l'état (sert au miroir).
- Les deux structures doivent rester `unmanaged` : seulement des champs valeur, pas de tableau, condition pour `NetworkList`.

- [ ] **Étape 1 : tests**

```csharp
[Test] public void MagazineNet_RoundTrip()
{ var m = new MagazineState(ItemId.Make(2, ItemCreator.Host, 7), AmmoType.Rifle556, 12)
          { Where = MagLocation.InWeapon, Weapon = ItemId.Make(2, ItemCreator.Owner, 2) };
  var back = RoundTrip(MagazineNet.From(m)).ToState();
  Assert.AreEqual(m.Id, back.Id); Assert.AreEqual(12, back.Rounds); Assert.AreEqual(30, back.Capacity);
  Assert.AreEqual(MagLocation.InWeapon, back.Where); Assert.AreEqual(m.Weapon, back.Weapon); }

[Test] public void ChamberNet_RoundTrip_Flags()
{ var c = new ChamberState(ItemId.Make(2, ItemCreator.Owner, 1), WeaponId.Pistol)
          { Inserted = ItemId.Make(2, ItemCreator.Host, 3), Chambered = false, BoltLocked = true };
  var back = RoundTrip(ChamberNet.From(c)).ToState();
  Assert.AreEqual(WeaponId.Pistol, back.Model); Assert.IsFalse(back.Chambered); Assert.IsTrue(back.BoltLocked);
  Assert.AreEqual(c.Inserted, back.Inserted); }

[Test] public void Equality_SeesRoundsAndFlags()
{ var a = MagazineNet.From(new MagazineState(ItemId.Make(1, ItemCreator.Host, 1), AmmoType.Pistol9, 5));
  var b = MagazineNet.From(new MagazineState(ItemId.Make(1, ItemCreator.Host, 1), AmmoType.Pistol9, 4));
  Assert.AreNotEqual(a, b); }

[Test] public void Restore_MirrorsLedger()          // dans MagazineNetTests : utilise MagazineNet (Runtime)
{ var l = New(); l.ConsumeShot(W(WeaponId.Rifle));
  var mirror = new MagazineLedger(new AmmoSettings(), null);
  mirror.Restore(l.Magazines.Select(m => MagazineNet.From(m).ToState()), l.Chambers.Select(c => ChamberNet.From(c).ToState()), l.ChestShells);
  Assert.AreEqual(28, mirror.LoadedRounds(W(WeaponId.Rifle))); Assert.AreEqual(90, mirror.ChestRounds(AmmoType.Rifle556)); }
```

L'aide `New()` / `W()` de `MagazineLedgerTests` est à dupliquer dans `MagazineNetTests`, ou à rendre `internal static` dans une classe d'aide commune.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests.MagazineNetTests`
- [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite** · [ ] **Étape 5 : commit** : `feat(réseau): MagazineNet et ChamberNet`

### Tâche 7 : `PlayerMagazines` (à côté d'`AmmoNet`, qui n'est pas encore retiré)

**Fichiers :** créer `Runtime/Weapons/PlayerMagazines.cs` ; modifier `Runtime/Net/PlayerPrefabFactory.cs` (ajouter le composant juste après `PlayerLoadout`) ; tester `Tests/PlayMode/MagazineNetworkTests.cs` (hôte + 1 client, sur le modèle de `TwoPlayerTests`).

**Interfaces :**
- Consomme : T3 à T6 ; `PlayerLoadout.Loadout` (`Count`, `Entry(i).Item` / `.Model`) ; `PlayerLoadout.Inventory` (`All`, `Get(item).Ammo`).
- Produit, dans `class PlayerMagazines : NetworkBehaviour` :
  - `static AmmoSettings DefaultSettings` (réglages utilisés par l'hôte jusqu'à l'étape 6) ;
  - `NetworkList<MagazineNet> Magazines`, `NetworkList<ChamberNet> Chambers` (lecture : tous ; écriture : hôte) ; `NetworkVariable<byte> ChestShells` (écriture : hôte) ;
  - `MagazineLedger Mirror {get;}` (sur chaque machine, reconstruit à chaque changement des listes) ; `MagazineLedger Server {get;}` (hôte seulement, sinon null) ;
  - `event Action Changed` (levé après chaque reconstruction du miroir) ;
  - `AmmoState View(ItemId weapon)` : ajouté en T8, quand `AmmoState` devient la vue ;
  - hôte : `bool ServerConsumeShot(ItemId weapon)`, `bool ServerCanQuickSwap(ItemId weapon)`, `bool ServerQuickSwap(ItemId weapon)`, `void ServerRefillAll()`, `void ServerForceState(ItemId weapon, int loadedRounds, bool chambered)`. Chacune appelle d'abord `EnsureWeapon` sur toutes les entrées de `Loadout.Value`, applique la règle du ledger, puis `ServerPublish()` ;
  - propriétaire : `bool PredictShot(ItemId weapon) => Mirror.ConsumeShot(weapon)` ; `void AdoptServer()` (reconstruit le miroir depuis les listes).
- Comportement :
  - **Hôte, `OnNetworkSpawn`** : `Server = new MagazineLedger(DefaultSettings, new ItemIdAllocator(OwnerClientId, ItemCreator.Host))`, `EnsureWeapon` sur chaque entrée de `Loadout.Value`, `FillChest()`, `ServerPublish()`. S'abonner aussi à `Loadout.OnValueChanged` pour charger les armes qui apparaissent.
  - **`ServerPublish`** : aligne chaque liste sur l'état du ledger. Remplacer les éléments qui diffèrent, ajouter en fin, retirer la fin, sans `Clear()`, pour que les deltas restent petits.
  - Reconstruire le miroir **au plus une fois par image** : drapeau mis par `OnListChanged`, traité dans `Update`.

- [ ] **Étape 1 : tests**

```csharp
public class MagazineNetworkTests : NetcodeIntegrationTest
{
    public MagazineNetworkTests() : base(HostOrServer.Host) { }
    protected override int NumberOfClients => 1;
    protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);
    // aides : HostMags (PlayerMagazines du joueur hôte, chez l'hôte), ClientViewOfHostMags (le même objet vu par le client),
    //         Item(model) = WeaponInventory.StarterItem(hostClientId, model)

    [UnityTest] public IEnumerator HostSpawn_LoadsEveryWeapon_AndFillsChest()
    { yield return null;
      Assert.AreEqual(4, HostMags.Chambers.Count); Assert.AreEqual(11, HostMags.Magazines.Count); Assert.AreEqual(8, HostMags.ChestShells.Value);
      Assert.AreEqual(29, HostMags.Mirror.LoadedRounds(Item(WeaponId.Rifle)));
      Assert.IsTrue(HostMags.Mirror.Chamber(Item(WeaponId.Rifle)).Chambered);
      Assert.AreEqual(90, HostMags.Mirror.ChestRounds(AmmoType.Rifle556)); }

    [UnityTest] public IEnumerator Client_SeesHostAmmo()
    { HostMags.ServerConsumeShot(Item(WeaponId.Rifle));
      yield return WaitForConditionOrTimeOut(() => ClientViewOfHostMags.Mirror.LoadedRounds(Item(WeaponId.Rifle)) == 28);
      AssertOnTimeout("munitions de l'hôte non vues par le client"); }

    [UnityTest] public IEnumerator ServerConsumeShot_UnknownWeaponFromLoadout_IsLoadedFirst()
    { var item = Item(WeaponId.Pistol);
      HostMags.Server.Restore(new MagazineState[0], new ChamberState[0], 0);     // simule un spawn avant LoadoutNet
      Assert.IsTrue(HostMags.ServerConsumeShot(item));
      yield return null; yield return null;
      Assert.AreEqual(13, HostMags.Mirror.LoadedRounds(item)); }
}
```

En T8, ces assertions passent à `View(...)`, et on ajoute `Owner_InventoryView_FollowsServer` : `ServerForceState(Item(Sniper), 1, false)`, deux images, puis `Assert.AreEqual(new AmmoState(1, false, 15), HostLoadout.Inventory.Get(item).Ammo)`.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.MagazineNetworkTests`
- [ ] **Étape 3 : implémenter** · [ ] **Étape 4 : réussite** : même commande, puis `tools/run-tests.sh PlayMode` en entier (rien d'autre ne doit casser).
- [ ] **Étape 5 : commit** : `feat(réseau): PlayerMagazines, ledger de l'hôte et miroir`

### Tâche 8 : basculer sur `PlayerMagazines` et retirer `AmmoNet`

Une seule tâche, car tout ce qui lit `AmmoNet` doit changer dans la même compilation.

**Fichiers :**
- Modifier :
  - `Core/AmmoState.cs`, `Core/FireControl.cs`, `Core/WeaponState.cs`
  - `Runtime/Net/NetStates.cs` (− `AmmoNet`)
  - `Runtime/Weapons/PlayerLoadout.cs` (− `Ammo`, − `OnAmmoChanged`, − `AdoptServerAmmo`)
  - `Runtime/Weapons/WeaponFiring.cs`
  - `Runtime/UI/HudLogic.cs`, `Runtime/UI/AmmoHologram.cs:63`
  - `Runtime/Audio/SfxPlayer.cs:387-393`
  - `Runtime/Range/AmmoCrate.cs:48`
- Tester (adapter) : `FireControlTests`, `HudLogicTests`, `InventoryTests:71-75`, `FiringTests`, `RangeTests:117-143`, `TwoPlayerTests:121-122`, `MagazineNetworkTests` (assertions `View`).

**Interfaces :**
- Produit :
  - `[Serializable] readonly struct AmmoState : IEquatable<AmmoState> { int Magazine; bool Chambered; int Reserve; AmmoState(int magazine, bool chambered, int reserve); }`. Elle n'a plus `Full`, `TryConsume`, `CanReload` ni `Reload`. `WeaponState.CreateDefault` : `Ammo = new AmmoState(spec.MagazineSize - 1, true, 0)` (vue provisoire avant le premier miroir).
  - `MagazineLedger.View(weapon) = new AmmoState(LoadedRounds, Chambered, ChestRounds(type))` ; `PlayerMagazines.View(weapon) => Mirror.View(weapon)`.
  - Chez le propriétaire, après chaque reconstruction du miroir : `Inventory.Get(item).Ammo = View(item)` pour chaque `item` de `Inventory.All`, puis `PlayerLoadout.RaiseChanged()` (nouveau : `public void RaiseChanged() => Changed?.Invoke();`). Cela remplace `AdoptServerAmmo`.
  - `FireControl` :
    - `int Tick(float now, bool triggerHeld, bool chambered)` : renvoie 0 ou 1 et ne consomme rien ; l'appelant consomme. Une rafale s'arrête si la chambre est vide.
    - `bool BeginReload(float now, bool canSwap)` ; `IsReloading` passe à faux après `ReloadSeconds`, **sans toucher aux munitions**.
  - `HudText.Loaded(AmmoState a)` = `"29+1"` ou `"0"` ; `HudText.Ammo(a)` = `$"{Loaded(a)} / {a.Reserve}"`.
- Changements dans `WeaponFiring`, avec les clés par ItemId posées par l'étape 1 :
  - **Propriétaire** :
    - `chambered = _mags.View(item).Chambered` ;
    - `AnyDryFire` si la gâchette est pressée, pas de chambre, pas de SÉCU et pas de rechargement en cours ;
    - quand `Tick` renvoie 1 : `_mags.PredictShot(item)` puis `RequestFire` ;
    - B : `BeginReload(Time.time, _mags.Mirror.CanQuickSwap(item))`, puis `RequestReload(item)`.
  - **Hôte** :
    - `ServerAccept` : en main, pas de rechargement en cours, pas en SÉCU, cadence respectée, puis `_mags.ServerConsumeShot(item)` ;
    - `ServerReload` : vérifie `_mags.ServerCanQuickSwap(item)` puis lance le minuteur ;
    - fin du minuteur : `_mags.ServerQuickSwap(item)` ;
    - `ResyncAmmoRpc` → `_mags.AdoptServer()`.
- `SfxPlayer.OnReload` : l'arme est `loadout.Loadout.Value.InHandItem`, et `ammo = mags.View(item)`. Appeler `ReloadSequence.For(weapon, ammo.Chambered ? ammo.Magazine + 1 : 0, ammo.Reserve)` (vide = chambre vide).
- `AmmoCrate` : `player.GetComponent<PlayerMagazines>().ServerRefillAll()` remplace `loadout.Ammo.Value = AmmoNet.Default`.
- `AmmoHologram` : `$"<size=150%>{HudText.Loaded(s.Ammo)}</size> / {s.Ammo.Reserve}\n…"`.

- [ ] **Étape 1 : réécrire et adapter les tests**

```csharp
// FireControlTests : Make renvoie seulement la FireControl ; supprimer Full_UsesSpec, Reload_TransfersMin,
// Reload_FullMagazine_Refused, Reload_NoReserve_Refused, NoAmmo_NoShot (remplacés par ceux-ci)
[Test] public void Semi_RequiresTriggerRelease()
{ var fc = Make(WeaponId.Pistol);
  Assert.AreEqual(1, fc.Tick(0f, true, true)); Assert.AreEqual(0, fc.Tick(1f, true, true));
  Assert.AreEqual(0, fc.Tick(1.1f, false, true)); Assert.AreEqual(1, fc.Tick(1.2f, true, true)); }
[Test] public void NotChambered_NoShot() { Assert.AreEqual(0, Make(WeaponId.Pistol).Tick(0f, true, false)); }
[Test] public void Burst_StopsWhenChamberEmpties()
{ var fc = Make(WeaponId.Rifle); fc.CycleMode();
  Assert.AreEqual(1, fc.Tick(0f, true, true)); Assert.AreEqual(0, fc.Tick(0.2f, true, false));
  Assert.AreEqual(0, fc.Tick(0.4f, true, true), "rafale annulée, il faut relâcher"); }
[Test] public void Reload_Refused_WhenCannotSwap() { var fc = Make(WeaponId.Rifle); Assert.IsFalse(fc.BeginReload(0f, false)); Assert.IsFalse(fc.IsReloading); }
[Test] public void Reload_EndsAfterReloadSeconds_NoFireMeanwhile()
{ var fc = Make(WeaponId.Rifle); Assert.IsTrue(fc.BeginReload(0f, true));
  Assert.AreEqual(0, fc.Tick(0.5f, true, true)); Assert.IsTrue(fc.IsReloading);
  fc.Tick(2.3f, false, true); Assert.IsFalse(fc.IsReloading); }
// Auto_RespectsCadence, Burst_FiresThreeThenStops, CancelReload, Safe_NeverFires : passer chambered = true.

// HudLogicTests
Assert.AreEqual("29+1 / 90", HudText.Ammo(new AmmoState(29, true, 90)));
Assert.AreEqual("0 / 90", HudText.Ammo(new AmmoState(0, false, 90)));

// InventoryTests.WeaponKeepsStateWhenStored : s.Ammo = new AmmoState(12, true, 50) ; même assertion sur Magazine.

// FiringTests (Item(model) = Loadout.Inventory.FindModel(model).Value ; Mags = PlayerMagazines du joueur hôte)
Host_Fire_HitsShootable            : … Assert.AreEqual(new AmmoState(28, true, 90), Mags.View(Item(WeaponId.Rifle)));
RejectedShot_ResyncsOwnerMirror    : Equip(Pistol) ; Mags.Mirror.ForceState(Item(Rifle), 10, true) ; tir du fusil (refusé, pas en main)
                                     → Assert.AreEqual(29, Mags.View(Item(WeaponId.Rifle)).Magazine);
Server_RejectsFireWithoutAmmo      : Mags.ServerForceState(Item(Rifle), 0, false) → 0 touche.
Server_Reload_SwapsAfterDelay      : Equip(Pistol) ; ServerForceState(Item(Pistol), 2, true) ; RequestReload ; une image → Magazine 2 ;
                                     1,8 s → View == (15, true, 15 + 2)   // le chargeur de 2 balles est rangé avec ses balles
Server_EmptyReload_Rechambers      : ServerForceState(Item(Pistol), 0, false) ; RequestReload ; 1,8 s → View == (14, true, 15 + 0)
Server_SwitchWeapon_CancelsReload_KeepsAmmo : comme aujourd'hui, assertions sur View == (2, true, 30).

// RangeTests.AmmoCrate_HandInside_RefillsEveryWeapon : vider avec ServerForceState(Rifle, 0, false) et (Pistol, 2, true) ;
// mêmes cas « main loin / à côté / dessous » (View inchangée) ; main dedans → View(Rifle) == (29, true, 90), Refills == 1.

// TwoPlayerTests:121 : … .GetComponent<PlayerMagazines>().View(item).Magazine == 28 (le tir consomme la chambre et en reprend une).
```

- [ ] **Étape 2 : vérifier que la compilation échoue sur les nouveaux appels** : `tools/run-tests.sh EditMode`
- [ ] **Étape 3 : implémenter** les changements listés dans Interfaces.
- [ ] **Étape 4 : réussite complète** : `tools/run-tests.sh EditMode` puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec. Vérifier aussi : `grep -rn "AmmoNet\|AdoptServerAmmo\|\.Ammo\.Value" Assets/VRFPS` ne renvoie rien.
- [ ] **Étape 5 : commit** : `feat(munitions): l'hôte tient les chargeurs (MagazineNet/ChamberNet), AmmoNet retiré`

### Tâche 9 : vérification dans le casque, et journal

- [ ] Lancer la scène du stand et vérifier dans le casque :
  1. HUD `29+1 / 90` pour le fusil d'assaut, `14+1 / 30` pour le pistolet.
  2. A : SÉCU (« SÛR », la gâchette ne fait rien) → coup par coup → rafale → auto.
  3. Ranger l'arme en SÉCU puis la ressortir : elle est toujours en SÉCU.
  4. Tirer 18 balles, appuyer sur B : `30+1 / 72`, avec les sons du rechargement.
  5. Vider le chargeur : la culasse se bloque, clic à vide ; appuyer sur B : `29+1`.
  6. Le bac bouche-trou remet tout à neuf.
  7. Avec un 2ᵉ joueur simulé, les compteurs sont identiques des deux côtés.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md` (« Munitions E1-E2 faites », avec le commit).
- [ ] **Commit** : `docs: journal munitions E1-E2`
