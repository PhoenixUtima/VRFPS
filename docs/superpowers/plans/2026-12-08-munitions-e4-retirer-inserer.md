# Munitions E4 : retirer et insérer le chargeur à la main (plan de code)

> **Pour qui exécute :** SOUS-COMPÉTENCE REQUISE : superpowers:executing-plans (une seule session, pas de sous-agents : consigne de l'utilisateur du 2026-12-08), tâche par tâche. Les étapes utilisent des cases `- [ ]`.

**But :** recharger devient un geste. La main libre attrape le chargeur sous l'arme tenue et le sort, si l'arme est en SÉCU ou si le chargeur est vide. Puis elle approche un chargeur du puits : à moins de 5 cm et 35°, il s'emboîte tout seul. Le puits s'allume à l'approche. L'échange instantané par B disparaît pour les armes à chargeur.

**Architecture :**
- Règles dans `MagazineLedger` (`TakeFromWeapon`, `Insert`), géométrie pure dans `Core/MagWellLayout`.
- Intentions par main dans `PlayerMagazines`, sur le modèle de E3 (RPC ordonnés, l'hôte vérifie, le propriétaire affiche tout de suite).
- Un nouveau `MagWellHands` (NetworkBehaviour) gère la prise sous l'arme (`GrabOrder.MagWell`), l'emboîtement, la surbrillance du puits et l'affichage du chargeur engagé. Il s'appuie sur `ChestRig` pour le chargeur en main.

**Pile :** Unity 6000.4.10f1, NGO 2.14, NUnit (EditMode + PlayMode `NetcodeIntegrationTest`).

**Dossier de conception :** `docs/superpowers/specs/2026-12-07-munitions-rechargement-design.md` (validé) : §2 gestes 2 et 4, §4, §6 E4, Q5, Q5 bis, Q5 quater, Q20.

**Point de départ :** feat/proto-vr = b0a324c (E3 finie).

## Contraintes globales

- Core sans Netcode ni MonoBehaviour. L'hôte fait foi ; le client envoie des intentions par main et affiche le geste tout de suite.
- **SÉCU exigée seulement s'il reste des balles dans le chargeur** (Q5 quater) : chargeur vide → retrait libre. Hors SÉCU avec des balles, la main qui passe près du puits ne sort rien.
- **Pas de bouton d'éjection** (Q5) : le chargeur se retire à la main (gâchette latérale).
- **Emboîtement** : moins de **5 cm** entre le haut du chargeur et l'entrée du puits, moins de **35°** entre les axes. Il est automatique, sans relâcher : clic, vibration dans les deux mains, et la main se vide.
- **Le puits s'allume à l'approche** d'un chargeur compatible (décision du plan : à moins de 10 cm).
- Deux mains prises (une arme dans chaque main) : rien ne se retire ni ne s'insère (Q20). Le code est rattaché à la main ; « l'arme de l'autre main » se lit dans `Grip` et `InHandItem`.
- La chambre ne bouge pas au retrait : rechargement tactique.
- **Provisoire jusqu'à E5** (décision du plan, pour que le jeu reste jouable) : insérer dans une arme à chambre vide chambre une balle tout seul et débloque la culasse. La branche `feat/mecanismes` (E5) retirera ce chambrage automatique au profit du levier.
- **B** ne sert plus qu'au fusil à pompe (cartouches de la cartouchière) jusqu'à E8.
- Décision du plan sur les modèles : le chargeur détaillé de chaque arme générée devient un enfant à part, `WeaponView.Magazine`, caché quand aucun chargeur n'est engagé. Le chargeur en main reste le `MagazineView` de E3.
- Sons existants : `MagOutPistol/Rifle/Sniper`, `MagInPistol/Rifle/Sniper`.
- Tests : `tools/run-tests.sh EditMode|PlayMode [filtre]`. Toute nouvelle `NetcodeIntegrationTest` appelle `TestNetwork.UseFreePort`. Après génération, remettre `ButtonRed.mat`, `LampLensOn.mat`, `Range.unity` et `RangeVolume.asset`.
- Un commit par tâche, **jamais de push** sans accord.

## Points à surveiller

1. **Retrait hors SÉCU avec des balles** : refusé, sans vibration ni son. Tests : T1 `TakeFromWeapon_RequiresSafe_WhenRoundsLeft` ; T4 `NotSafe_HandOnMag_TakesNothing`.
2. **Mauvais type près du puits** (chargeur de pistolet sur le fusil d'assaut) : pas d'emboîtement, pas de surbrillance. Tests : T1 `Insert_Refused_WrongType` ; T4 `WrongTypeMag_NearWell_NoGlowNoInsert`.
3. **Puits déjà occupé** : `Insert` est refusé, et le chargeur reste en main. Test : T1 `Insert_Refused_WhenMagInserted`.
4. **Retirer puis réinsérer très vite** (le client n'a pas encore la confirmation) : les RPC sont ordonnés, l'hôte termine avec le chargeur engagé. Test : T3 `Client_TakeOutThenInsertAtOnce_EndsInserted`.
5. **Arme rangée sans chargeur** : à l'étui, elle s'affiche sans chargeur, et le fusil à pompe se recharge encore avec B. Tests : T4 `HolsteredWeapon_WithoutMag_ShowsNoMag` ; T1 `QuickSwap_OnlyForTube`.

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/MagWellLayout.cs` (nouveau) | Constantes et calcul pur : emboîtement, surbrillance |
| `Core/MagazineLedger.cs` (modifié) | `TakeFromWeapon`, `Insert` ; `CanQuickSwap` / `QuickSwap` limités au tube |
| `Runtime/Weapons/WeaponView.cs` (modifié) | `MagWell`, `MagZone`, `Magazine`, `MagWellGlow` |
| `Editor/WeaponPrefabBuilder.cs` (modifié) | Géométrie du chargeur sortie dans `Magazine`, repères et zone, lueur du puits |
| `Runtime/Weapons/PlayerMagazines.cs` (modifié) | `RequestTakeFromWeapon`, `RequestInsert`, `ServerTakeFromWeapon`, `ServerInsert` |
| `Runtime/Weapons/ChestRig.cs` (modifié) | `ShowInHand`, `HandOff` (prise et lâcher affichés pour un autre geste que la plaque) |
| `Runtime/Weapons/MagWellHands.cs` (nouveau) | Prise sous l'arme, emboîtement, lueur du puits, chargeur engagé visible |
| `Runtime/Weapons/HolsterRig.cs` (modifié) | Copies à l'étui : chargeur affiché seulement s'il est engagé |
| `Runtime/Net/PlayerPrefabFactory.cs`, `Runtime/Player/HandInteraction.cs` (modifiés) | + `MagWellHands` ; inscription `GrabOrder.MagWell` |
| Tests | Nouveaux : `EditMode/MagWellLayoutTests.cs`, `PlayMode/MagWellTests.cs`. Complétés ou adaptés : `MagazineLedgerTests`, `FireControlTests`, `GeneratedAssetsTests`, `MagazineNetworkTests`, `MagazineCreativeNetworkTests`, `FiringTests`, `AudioTests`, `TestTemplates` |

---

### Tâche 1 : règles et géométrie (`MagazineLedger`, `MagWellLayout`)

**Interfaces :**
- Produit :
  - `MagazineLedger.TakeFromWeapon(ItemId weapon, HandSide hand, bool safe) : bool` : refusé si l'arme est inconnue ou à tube, sans chargeur engagé, si la main tient déjà un chargeur, ou si `!safe` et que le chargeur a des balles. Sinon, le chargeur passe en main (`Where = Hand`, `Slot = hand`, `Weapon = None`) et `Inserted = None`. La chambre ne change pas.
  - `MagazineLedger.Insert(ItemId weapon, HandSide hand) : bool` : refusé sans chargeur en main, si l'arme est à tube ou inconnue, si un chargeur est déjà engagé, ou si le type diffère de `WeaponCatalog.Get(model).Ammo`. Sinon, le chargeur est engagé (`InWeapon`, `Weapon`, `Slot = 0`). Provisoire jusqu'à E5 : si la chambre est vide, `Feed`.
  - `CanQuickSwap` renvoie faux pour une arme à chargeur amovible (B ne sert plus qu'au tube) ; `QuickSwap` suit.
  - `static class MagWellLayout` :
    - `const float InsertReach = 0.05f`, `InsertAngleDeg = 35f`, `GlowReach = 0.10f` ;
    - `bool CanSeat(Vector3 magTop, Vector3 magUp, Vector3 wellMouth, Vector3 wellUp)` : distance ≤ `InsertReach` et angle(magUp, wellUp) ≤ `InsertAngleDeg` ;
    - `bool Glows(Vector3 magTop, Vector3 wellMouth)` : distance ≤ `GlowReach`.

- [ ] **Étape 1 : tests EditMode**

```csharp
// MagazineLedgerTests (ledger de l'hôte avec dotation, fusil d'assaut chargé 29+1)
[Test] public void TakeFromWeapon_RequiresSafe_WhenRoundsLeft()
{ Assert.IsFalse(L.TakeFromWeapon(Rifle, HandSide.Left, safe: false));
  Assert.IsTrue(L.TakeFromWeapon(Rifle, HandSide.Left, safe: true));
  Assert.AreEqual(29, L.InHand(HandSide.Left).Rounds); Assert.IsTrue(L.Chamber(Rifle).Inserted.IsNone);
  Assert.IsTrue(L.Chamber(Rifle).Chambered, "rechargement tactique : la chambre reste"); }

[Test] public void TakeFromWeapon_EmptyMag_NoSafeNeeded()
{ L.ForceState(Rifle, 0, false); Assert.IsTrue(L.TakeFromWeapon(Rifle, HandSide.Left, safe: false)); }

[Test] public void TakeFromWeapon_Refused_HandFull_NoMag_Tube()
{ L.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
  Assert.IsFalse(L.TakeFromWeapon(Rifle, HandSide.Left, true), "main déjà chargée");
  Assert.IsTrue(L.TakeFromWeapon(Rifle, HandSide.Right, true));
  Assert.IsFalse(L.TakeFromWeapon(Rifle, HandSide.Right, true), "plus de chargeur engagé");
  Assert.IsFalse(L.TakeFromWeapon(Shotgun, HandSide.Right, true), "tube"); }

[Test] public void Insert_SeatsMag_ChambersIfEmpty_Provisional()
{ L.ForceState(Rifle, 0, false); L.TakeFromWeapon(Rifle, HandSide.Right, false);
  L.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
  Assert.IsTrue(L.Insert(Rifle, HandSide.Left));
  Assert.IsNull(L.InHand(HandSide.Left)); Assert.AreEqual(new AmmoState(29, true, 60), L.View(Rifle));
  Assert.IsFalse(L.Chamber(Rifle).BoltLocked); }

[Test] public void Insert_Refused_WrongType()
{ L.TakeFromWeapon(Rifle, HandSide.Right, true); L.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
  Assert.IsFalse(L.Insert(Rifle, HandSide.Left)); Assert.IsNotNull(L.InHand(HandSide.Left)); }

[Test] public void Insert_Refused_WhenMagInserted()
{ L.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
  Assert.IsFalse(L.Insert(Rifle, HandSide.Left)); Assert.IsNotNull(L.InHand(HandSide.Left)); }

[Test] public void QuickSwap_OnlyForTube()
{ L.ForceState(Rifle, 3, true); Assert.IsFalse(L.CanQuickSwap(Rifle));
  L.ForceState(Shotgun, 2, true); Assert.IsTrue(L.CanQuickSwap(Shotgun)); }

// MagWellLayoutTests
[Test] public void CanSeat_WithinReachAndAngle()
{ Assert.IsTrue(MagWellLayout.CanSeat(new Vector3(0, -0.04f, 0), Vector3.up, Vector3.zero, Vector3.up));
  Assert.IsFalse(MagWellLayout.CanSeat(new Vector3(0, -0.06f, 0), Vector3.up, Vector3.zero, Vector3.up), "6 cm");
  Assert.IsTrue(MagWellLayout.CanSeat(Vector3.zero, Quaternion.Euler(30, 0, 0) * Vector3.up, Vector3.zero, Vector3.up));
  Assert.IsFalse(MagWellLayout.CanSeat(Vector3.zero, Quaternion.Euler(40, 0, 0) * Vector3.up, Vector3.zero, Vector3.up), "40°"); }

[Test] public void Glows_Within10cm()
{ Assert.IsTrue(MagWellLayout.Glows(new Vector3(0.09f, 0, 0), Vector3.zero));
  Assert.IsFalse(MagWellLayout.Glows(new Vector3(0.11f, 0, 0), Vector3.zero)); }
```

Tests existants à adapter : ceux de `MagazineLedgerTests` et `FireControlTests` qui utilisent B (`QuickSwap`, `CanQuickSwap`, `BeginReload` avec échange) sur une arme à chargeur sont réécrits avec le fusil à pompe, ou supprimés quand ils ne vérifiaient que l'échange de chargeur (l'échange garde ses balles : c'est maintenant `TakeFromWeapon` + `StoreInChest` + `TakeFromChest` + `Insert`, à tester ainsi une fois sous le nom `ManualReload_KeepsRounds`).

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode` → erreur de compilation (`TakeFromWeapon`, `MagWellLayout`).
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode` en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): retirer et insérer un chargeur (règles), B réservé au tube`

### Tâche 2 : chargeur séparé, puits et zone dans les armes générées

**Interfaces :**
- Produit, dans `WeaponView` :
  - `Transform MagWell` : entrée du puits ; `up` = sens d'insertion (vers l'intérieur de l'arme), `right` = avant du chargeur, ce qui place un `MagazineView` engagé avec `MagazineView` sur `MagWell` (avant du chargeur, +x, vers l'avant de l'arme). Rotation : `Quaternion.LookRotation(Vector3.left, insertUp)` dans le repère de l'arme ;
  - `Collider MagZone` : zone de déclenchement autour de la partie visible du chargeur (talon pour le pistolet), prise à `GripModel.ContactTolerance` ;
  - `GameObject Magazine` : maillage du chargeur de l'arme (`{Id}_Magazine.asset`) ;
  - `GameObject MagWellGlow` : anneau `Holo` à l'entrée du puits, inactif.
  - Ces 4 champs restent null pour le fusil à pompe.
- Générateur (`WeaponPrefabBuilder`) : les appels qui dessinent le chargeur passent du `MeshKit` du modèle à un `MeshKit` `Magazine`, sans changer leur géométrie :
  - pistolet : le talon de chargeur `Box(Poly, (0, -0.0735, -0.030), …)` ;
  - fusil d'assaut : les deux `Extrude` « Chargeur courbe et son talon » et les nervures ;
  - fusil de précision : la `Box(Met, (0, 0.016, 0.104), (0.020, 0.030, 0.060))` du chargeur amovible.

  Positions des repères (repère de l'arme) :
  - pistolet : `MagWell` en `(0, −0.070, −0.029)`, insertion le long de la poignée (inclinée de 18°, axe `Quaternion.Euler(-18, 0, 0) * up`) ; `MagZone` : boîte 3,4 × 1,4 × 5,6 cm centrée sur le talon ;
  - fusil d'assaut : `MagWell` en `(0, 0.030, 0.084)`, insertion vers le haut ; `MagZone` : capsule le long du chargeur visible, de `(0, 0.0, 0.088)` à `(0, −0.095, 0.108)`, rayon 2,2 cm ;
  - fusil de précision : `MagWell` en `(0, 0.001, 0.104)`, insertion vers le haut ; `MagZone` : boîte 2,6 × 3,6 × 6,6 cm centrée sur le chargeur.
- `TestTemplates.Create` : pour le pistolet, le fusil d'assaut et le fusil de précision, `MagWell` en `(0, −0.05, 0.05)` (insertion vers le haut), `Magazine` = objet vide, `MagWellGlow` = objet vide inactif, et `MagZone` = `BoxCollider` déclencheur 4 × 8 × 6 cm centré en `(0, −0.09, 0.05)`.

- [ ] **Étape 1 : test** (`GeneratedAssetsTests`)

```csharp
[Test] public void MagWeapons_HaveWellZoneMagazineAndGlow_ShotgunNone()
{ foreach (var id in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper })
  { var v = LoadWeapon(id);
    Assert.IsNotNull(v.MagWell, id + " puits"); Assert.IsTrue(v.MagZone && v.MagZone.isTrigger, id + " zone");
    Assert.IsNotNull(v.Magazine.GetComponent<MeshFilter>().sharedMesh, id + " chargeur");
    Assert.IsFalse(v.MagWellGlow.activeSelf, id + " lueur éteinte"); }
  Assert.IsNull(LoadWeapon(WeaponId.Shotgun).MagWell); }
```

- [ ] **Étape 2 : échec** : `tools/run-tests.sh EditMode VRFPS.Tests` → compilation (`MagWell` inconnu).
- [ ] **Étape 3 : implémenter**, régénérer (commande `SceneBuilder.BuildAll`), remettre le bruit de génération.
- [ ] **Étape 4 : réussite** : `tools/run-tests.sh EditMode` puis `PlayMode` en entier. Le calage de la main (`GripFit`) ne doit pas changer, car le chargeur ne touchait pas la poignée. Si un calage change, le noter dans le compte rendu.
- [ ] **Étape 5 : commit** (prefabs et maillages compris) : `feat(armes): chargeur séparé, puits et zone de prise générés`

### Tâche 3 : intentions réseau (`PlayerMagazines`)

**Interfaces :**
- Consomme : T1.
- Produit :
  - propriétaire : `void RequestTakeFromWeapon(ItemId weapon, HandSide hand)` → `TakeFromWeaponRpc`, `void RequestInsert(ItemId weapon, HandSide hand)` → `InsertRpc`, sur le modèle de E3 ;
  - hôte :
    - `bool ServerTakeFromWeapon(ItemId weapon, HandSide hand)` : refusé si l'arme n'est pas `InHandItem` du `LoadoutNet`, ou si la main la tient (`Grip.Value.Holds(hand)`). Sinon `Server.TakeFromWeapon(weapon, hand, safe: entry.Slot.Mode == FireMode.Safe)`, puis publication ;
    - `bool ServerInsert(ItemId weapon, HandSide hand)` : mêmes contrôles d'arme et de main, puis `Server.Insert`, puis publication.
- Adapter : `FiringTests` (les 3 appels `RequestReload(Pistol)`), `AudioTests` (`RequestReload(Rifle)`) et `MagazineCreativeNetworkTests` (`CanQuickSwap` du fusil d'assaut). B sur une arme à chargeur ne fait plus rien ; ces tests passent au fusil à pompe ou au geste à la main (`ServerTakeFromWeapon` + `ServerInsert`), selon ce qu'ils vérifiaient.

- [ ] **Étape 1 : tests** (`MagazineNetworkTests`, aides `ClientReady`, `ClientEquip`, `ClientMags` de E3 ; `ClientRifle` = l'exemplaire du client)

```csharp
[UnityTest] public IEnumerator Client_TakesMagOutInSafe_ThenInsertsFromChest()
{ yield return ClientReady(); yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  yield return ClientSetMode(ClientRifle, FireMode.Safe);
  ClientMags.RequestTakeFromWeapon(ClientRifle, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
  AssertOnTimeout("chargeur jamais sorti");
  Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).Inserted.IsNone);
  ServerViewOfClientMags.ServerStore(HandSide.Left);       // aide de test : StoreInChest + publication
  ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
  ClientMags.RequestInsert(ClientRifle, HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => !ClientMags.Mirror.Chamber(ClientRifle).Inserted.IsNone);
  AssertOnTimeout("chargeur jamais engagé"); }

[UnityTest] public IEnumerator Server_RefusesTakeOut_NotSafe_WithRounds()
{ yield return ClientReady(); yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientRifle, HandSide.Left)); }

[UnityTest] public IEnumerator Server_RefusesTakeOut_WithHandHoldingWeapon_OrWeaponNotInHand()
{ yield return ClientReady(); yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  yield return ClientSetMode(ClientRifle, FireMode.Safe);
  Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientRifle, HandSide.Right));
  Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientItem(WeaponId.Sniper), HandSide.Left), "arme à l'étui"); }

[UnityTest] public IEnumerator Client_TakeOutThenInsertAtOnce_EndsInserted()
{ yield return ClientReady(); yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
  yield return ClientSetMode(ClientRifle, FireMode.Safe);
  ClientMags.RequestTakeFromWeapon(ClientRifle, HandSide.Left);
  ClientMags.RequestInsert(ClientRifle, HandSide.Left);    // même image
  yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null
                                            && !ServerViewOfClientMags.Server.Chamber(ClientRifle).Inserted.IsNone);
  AssertOnTimeout("le chargeur aurait dû revenir dans l'arme"); }
```

Aides : `ClientSetMode(item, mode)` règle `Inventory.Get(item).Mode` chez le propriétaire, puis `Publish`, puis attend le `LoadoutNet` chez l'hôte. `ServerStore(hand)` est une aide de test et de diagnostic de `PlayerMagazines`, sur le modèle de `ServerForceMagRounds`.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.MagazineNetworkTests` → compilation.
- [ ] **Étape 3 : implémenter** et adapter les tests B.
- [ ] **Étape 4 : réussite** : `MagazineNetworkTests`, puis `PlayMode` en entier.
- [ ] **Étape 5 : commit** : `feat(munitions): intentions retirer / insérer, contrôles de l'hôte`

### Tâche 4 : gestes à la main, emboîtement, lueur du puits (`MagWellHands`)

**Interfaces :**
- Consomme : T1 à T3 ; `ChestRig.HandMagView(hand)`, `Carried` ; `WeaponRig.Current` ; `HolsterRig.ViewFor(item)` ; `Haptics.Pulse`, `Sfx.Play`.
- Produit :
  - dans `ChestRig` :
    - `public void ShowInHand(HandSide hand, MagazineState mag, Vector3 palm)` : la prise en attente de E3 (`Grabbed`), réutilisée ;
    - `public MagazineState HandOff(HandSide hand)` : efface la vue en main tout de suite, comme `Release`, mais sans RPC, et renvoie le chargeur (null sans chargeur) ;
  - `[DefaultExecutionOrder(112)] class MagWellHands : NetworkBehaviour` :
    - `bool TryTakeOut(HandSide hand, Vector3 palm)` (propriétaire), inscrit à `GrabOrder.MagWell`. Refusé si la main tient l'arme ou un chargeur, si l'arme en main n'a pas de `MagZone`, si la paume est à plus de `GripModel.ContactTolerance` de `MagZone`, si `Mirror.Chamber(item).Inserted` est vide, ou si le mode n'est pas `Safe` et que le chargeur engagé a des balles. Sinon : `ShowInHand`, `RequestTakeFromWeapon`, `Haptics.Pulse(hand, 0.3f, 0.03f)`, son `MagOut*` du modèle ;
    - chaque `LateUpdate`, chez le propriétaire, pour chaque main qui porte un chargeur (`ChestRig.HandMagView`) et qui ne tient pas l'arme : si l'arme en main a un `MagWell`, pas de chargeur engagé (miroir ou prédiction) et le même type de munition :
      - `MagWellLayout.Glows(vue.position, MagWell.position)` → `MagWellGlow` allumé ;
      - `CanSeat(vue.position, vue.up, MagWell.position, MagWell.up)` → `HandOff`, `RequestInsert`, `Haptics.Pulse` sur les deux mains (0.4, 0.05), son `MagIn*`.
    - `bool IsWellLit` (tests).
    - Chargeur engagé visible, sur chaque machine : `WeaponRig.Current.Magazine` est actif si le miroir a un chargeur engagé. Chez le propriétaire, la prédiction l'emporte pendant `ChestRig.PendingTimeout` après un retrait ou une insertion, puis le miroir reprend la main.
  - `HolsterRig` : la copie à l'étui affiche `Magazine` seulement si le miroir a un chargeur engagé dans cette arme.
  - `HandInteraction` : `Register(GrabOrder.MagWell, HandGrab.Of(_wells.TryTakeOut))`. Le lâcher est déjà pris en charge par `GrabOrder.Chest` (`ChestRig.Release`).
  - `PlayerPrefabFactory` : + `MagWellHands` après `ChestRig`.

- [ ] **Étape 1 : tests** (`PlayMode/MagWellTests.cs` : hôte + 1 client, sol, prefab `DroppedMagazine`, `Stand()` et `HostEquip` de `ChestRigTests` ; `Well` = `HostRig.Current.MagWell` ; `SetMode(mode)` = mode de l'arme en main chez le propriétaire, puis `Publish`)

```csharp
[UnityTest] public IEnumerator Safe_HandOnMag_TakesItOut_WeaponShowsNoMag()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle); yield return SetMode(FireMode.Safe);
  HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
  HostHands.GripPressed(HandSide.Left);
  Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "affiché tout de suite");
  Assert.IsFalse(HostRig.Current.Magazine.activeSelf, "le chargeur a quitté l'arme");
  yield return null; yield return null;
  Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone); Assert.AreEqual("29", HostChest.HeldLabel(HandSide.Left)); }

[UnityTest] public IEnumerator NotSafe_HandOnMag_TakesNothing()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle);
  HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
  HostHands.GripPressed(HandSide.Left); yield return null;
  Assert.IsNull(HostChest.HandMagView(HandSide.Left)); Assert.IsTrue(HostRig.Current.Magazine.activeSelf); }

[UnityTest] public IEnumerator EmptyMag_TakesOut_WithoutSafe()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle);
  HostMags.ServerForceState(HostRifle, 0, false); yield return null; yield return null;
  HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
  HostHands.GripPressed(HandSide.Left); yield return null; yield return null;
  Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Left)); }

[UnityTest] public IEnumerator MagNearWell_Glows_ThenSeats()
{ yield return TakeRifleMagOut_AndStoreIt();            // arme sans chargeur, SÉCU
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556); HostHands.GripPressed(HandSide.Left);
  yield return null; yield return null;
  yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.08f, Well.rotation);   // 8 cm sous le puits
  Assert.IsTrue(HostWells.IsWellLit); Assert.IsTrue(HostRig.Current.MagWellGlow.activeSelf);
  Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "pas encore emboîté");
  yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.03f, Well.rotation);   // 3 cm
  Assert.IsNull(HostChest.HandMagView(HandSide.Left), "main vidée"); Assert.IsTrue(HostRig.Current.Magazine.activeSelf);
  yield return null; yield return null;
  Assert.IsFalse(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone); Assert.IsFalse(HostWells.IsWellLit); }

[UnityTest] public IEnumerator TiltedMag_DoesNotSeat()
{ yield return TakeRifleMagOut_AndStoreIt();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556); HostHands.GripPressed(HandSide.Left);
  yield return null; yield return null;
  yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.02f, Well.rotation * Quaternion.Euler(50f, 0f, 0f));
  Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "50° : refusé"); }

[UnityTest] public IEnumerator WrongTypeMag_NearWell_NoGlowNoInsert()
{ yield return TakeRifleMagOut_AndStoreIt();
  HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9); HostHands.GripPressed(HandSide.Left);
  yield return null; yield return null;
  yield return MoveHeldMagTo(HandSide.Left, Well.position, Well.rotation);
  Assert.IsFalse(HostWells.IsWellLit); Assert.IsNotNull(HostChest.HandMagView(HandSide.Left)); }

[UnityTest] public IEnumerator Client_SeesHostWeaponWithoutMag()
{ yield return Stand(); yield return HostEquip(WeaponId.Rifle); yield return SetMode(FireMode.Safe);
  HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center; HostHands.GripPressed(HandSide.Left);
  yield return WaitForConditionOrTimeOut(() => ClientViewOfHostRig.Current && !ClientViewOfHostRig.Current.Magazine.activeSelf);
  AssertOnTimeout("le client voit encore le chargeur dans l'arme"); }

[UnityTest] public IEnumerator HolsteredWeapon_WithoutMag_ShowsNoMag()
{ yield return TakeRifleMagOut_AndStoreIt();
  HostLoadout.Stow(); yield return null; yield return null;            // le fusil d'assaut retourne dans son étui
  Assert.IsFalse(HostHolsters.ViewFor(HostRifle).Magazine.activeSelf); }
```

Aides : `TakeRifleMagOut_AndStoreIt()` = fusil d'assaut en main, SÉCU, `ServerTakeFromWeapon(Left)` puis `ServerStore(Left)`, deux images. `MoveHeldMagTo(hand, pos, rot)` place la main de façon que la vue du chargeur tenu arrive à cette pose : poser `GripFrame` d'après `GripPoint`, comme `HoldAt` à l'envers. Puis une image.

- [ ] **Étape 2 : échec** : `tools/run-tests.sh PlayMode VRFPS.Tests.MagWellTests` → compilation.
- [ ] **Étape 3 : implémenter.**
- [ ] **Étape 4 : réussite** : `MagWellTests`, `ChestRigTests`, puis `EditMode` et `PlayMode` en entier (l'ordre des prises a changé : `BodyStorageTests`, `FreeGripTests` et `WheelTests` doivent rester verts).
- [ ] **Étape 5 : commit** : `feat(munitions): retirer le chargeur à la main, emboîtement dans le puits, puits en surbrillance`

### Tâche 5 : vérification dans le casque, et journal

- [ ] Dans le casque :
  1. Fusil d'assaut en main, hors SÉCU : la main gauche serre sous l'arme, rien ne sort.
  2. A jusqu'à « SÛR », puis serrer sous l'arme : le chargeur sort dans la main (`29` au-dessus) et l'arme n'a plus de chargeur.
  3. Le ranger sur la plaque, en prendre un autre : le puits s'allume à l'approche, et le chargeur s'emboîte à moins de 5 cm (clic, vibration dans les deux mains).
  4. Vider un chargeur en tirant : on le retire sans SÉCU.
  5. Chambre vide, puis insertion : une balle est chambrée toute seule (provisoire jusqu'à la culasse).
  6. Pistolet : on retire par le talon sous la poignée, et on insère le long de la poignée.
  7. Fusil à pompe : B recharge encore les cartouches.
  8. Arme rangée sans chargeur : elle s'affiche sans chargeur à l'étui.
  9. Un 2ᵉ joueur voit l'arme sans chargeur et le chargeur dans la main.
  10. Noter les réglages à revoir : `InsertReach`, `InsertAngleDeg`, `GlowReach`, et la taille des zones `MagZone`.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md`.
- [ ] **Commit** : `docs: journal munitions E4`
