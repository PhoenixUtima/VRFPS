# Étape 7 : tablette à chaque poste, actionnée au tir — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Objectif :** poser une tablette sur l'établi de chaque poste. Quand le canon la vise, un laser part de la bouche du canon. Un appui sur la gâchette « clique » sans tirer et sans user de balle. Sans arme en main, on la touche du doigt.

**Architecture :**
- **Tout est local.** La tablette n'est pas un objet réseau, et chaque joueur navigue chez lui (dossier §4). Un clic sur la tablette n'envoie **aucun** message à l'hôte. Le registre des chargeurs (`MagazineLedger`) n'est donc jamais touché.
- **La règle de la gâchette** tient dans une classe C# pure, `TabletTrigger`. Elle est placée juste avant `FireControl.Tick` et décide qui reçoit l'appui : l'arme ou la tablette.
- **La couche « Tablette »** est retirée du rayon de tir de l'hôte : une tablette n'arrête jamais une balle.
- **Le contenu du menu** (réglages, étape 6 de utilisateur-52) arrive dans une seule tâche, la tâche 7. Avant elle, la tablette affiche une page provisoire.

**Tech :** Unity 6000.4.10f1, URP, NGO 2.14, XRI 3.7, OpenXR, TextMeshPro. Tests NUnit EditMode et PlayMode (`NetcodeIntegrationTest`).

**Dossier :**
- `docs/superpowers/specs/2026-12-07-tablette-menu-rateliers-design.md` : §2 (expérience), §4 (ligne « Clic sur la tablette »), §5, §6 étape 3, §7 (risques).
- `docs/superpowers/specs/2026-12-07-synthese-ajouts.md` : ligne 7 et Q21.

## Contraintes globales

- Le clic ne produit **ni coup de feu, ni recul, ni balle décomptée, ni douille, ni impact**. Il produit seulement un clic d'interface (dossier §2).
- **Un clic par appui** (front montant). En auto, si le laser entre sur la tablette pendant le tir, le tir s'arrête net (§7).
- Rayon local depuis la bouche du canon, **30 m au plus**. La tablette ne réagit que si le premier obstacle touché est sur la couche « Tablette » (§4).
- La couche « Tablette » est exclue du masque de `WeaponFiring.ServerShot` (§4).
- La tablette est sur l'établi, **à droite, inclinée, hors de la ligne de tir**. Il y en a **une par couloir**, à `x = (i−2)·LaneWidth` (§2, §5).
- Sans arme dans la main : on touche du doigt, comme pour le bouton RESET (§8 Q4, synthèse Q21).
- Les réglages pas encore actifs sont grisés « bientôt », et ≡ reste toujours disponible (Q21). Ce sont des affaires de contenu : tâche 7 et étape 6.
- Règles du projet :
  - Prefabs et scène générés par code (`SceneBuilder.BuildAll` en batch).
  - Après génération, remettre en état `ButtonRed.mat`, `MuzzleFlash.mat`, `LampLensOn.mat` et `RangeVolume.asset` s'ils n'ont été que renumérotés.
  - Fichiers C# en CRLF.
  - `TestNetwork.UseFreePort(m_NetworkManagers)` dans toute nouvelle `NetcodeIntegrationTest`.
  - Tests : `tools/run-tests.sh EditMode|PlayMode [filtre] > .superpowers/logs/em.txt`, Unity fermé.
  - Captures avant/après, avec la carte graphique.
  - Jamais de push.

## Points de contact avec les munitions (utilisateur-a5, E2) — à valider avec lui

Le clic ne passe pas par l'hôte. **Rien ne change donc dans `MagazineLedger`, `PlayerMagazines`, `MagazineNet` ou `ChamberNet`.** Seule la tâche 5 touche `WeaponFiring.cs`, en trois endroits :

1. **Chez le propriétaire**, la valeur `held` (gâchette de la main de tir) reste une variable à part, passée à `FireControl.Tick`. E2 la garde : `Tick(now, held, chambered)`. La tâche 5 insère `held = _tabletTrigger.Step(held, aiming)` juste avant.
2. **Le clic à vide (`AnyDryFire`)** doit lire le `held` filtré. Sinon, un clic sur la tablette avec la chambre vide ferait aussi « clac ». E2 réécrit cette condition (`pas de chambre`). La tâche 5 se contente de la brancher sur la variable filtrée.
3. **`ServerShot`** : masque `Physics.DefaultRaycastLayers & ~TabletLayers.Mask`. E2 ne touche pas ce rayon.

**Ordre** : la tâche 5 démarre **après la fusion de E2 (T8) dans `feat/proto-vr`**, sur une branche rebasée. Les tâches 1 à 4 et 6 ne touchent pas `WeaponFiring` et peuvent se faire avant.

## Review Focus

1. **Gâchette gardée en sortant de la tablette** : en coup par coup, appuyer sur la tablette, puis sortir le canon en gardant le doigt appuyé. **Aucun coup ne doit partir** avant un relâchement. Testé en tâche 1 (`StaysConsumedUntilRelease`) et en tâche 5.
2. **Chambre vide ou SÉCU** : le clic sur la tablette marche quand même, et sans « clac » à vide. Testé en tâche 5 (`EmptyChamber_TabletClick_NoDryFire`, `Safe_TabletStillClicks`).
3. **Pendant un rechargement**, le clic marche, et le rechargement n'est ni annulé ni accéléré. Testé en tâche 5 (`Reloading_TabletClick_ReloadUnchanged`).
4. **Un mur ou une cible entre le canon et la tablette** : pas de laser, et la gâchette tire normalement. Testé en tâche 4 (`Obstacle_BeforeTablet_NotAiming`).
5. **Tenir l'arme d'une main et toucher la tablette de l'autre** : le doigt libre clique, la main qui tient l'arme ne clique jamais par contact. Testé en tâche 6 (`HandHoldingWeapon_DoesNotTouch`).

---

## Fichiers

| Fichier | Rôle |
|---|---|
| `Core/TabletTrigger.cs` (nouveau) | Règle de la gâchette : arme ou tablette, front montant, verrou jusqu'au relâchement. |
| `Core/TabletLayers.cs` (nouveau) | `Layer = 8`, `Name = "Tablette"`, `Mask`. |
| `Runtime/UI/TabletSurface.cs` (nouveau) | Le contrat. Collider de l'écran sur la couche Tablette, passage monde → UV, `Click(uv)`, `Hover(uv?)`, événements. Tout ce qui le porte reçoit laser et doigt, y compris la tablette flottante de l'étape 6. |
| `Runtime/UI/MenuTablet.cs` (nouveau) | Écran construit par code (cadre, verre, TextMeshPro, curseur, éclat au clic) et racine `Content` pour le menu ; page provisoire avant la tâche 7. |
| `Runtime/UI/TabletPointer.cs` (nouveau) | Chez le propriétaire : rayon depuis la bouche du canon, laser fin, point, survol. |
| `Runtime/UI/TabletTouch.cs` (nouveau) | Chez le propriétaire : bout de l'index d'une main libre contre l'écran. |
| `Runtime/Audio/MenuSounds.cs` | Clic de tablette → `SoundId.MenuSelect` en 2D. |
| `Runtime/Player/Hands/HandVisual.cs` | `+ Vector3 IndexTip`. |
| `Runtime/Weapons/WeaponFiring.cs` | Tâche 5 seulement (voir « Points de contact »). |
| `Editor/ProjectSetup.cs` | Couche 8 « Tablette » dans `TagManager.asset`. |
| `Editor/SceneBuilder.cs` | `BuildTablets(root)`, appelé dans `BuildLanes` après `BuildResetButton`. |
| `Editor/PlayerPrefabFactory` (ou là où sont ajoutés les composants du joueur) | `+ TabletPointer`, `+ TabletTouch`. |

---

### Tâche 1 : règle de la gâchette `TabletTrigger`

**Fichiers :**
- Créer : `Assets/VRFPS/Core/TabletTrigger.cs`
- Tester : `Assets/VRFPS/Tests/EditMode/TabletTriggerTests.cs`

**Interfaces :**
- Produit : `public sealed class TabletTrigger`.
  - `public bool Step(bool held, bool aimingTablet)` : renvoie la gâchette à donner à l'arme.
  - `public bool Clicked { get; }` : vrai pendant l'image où un appui est allé à la tablette.
- Règles :
  - **front montant** (`held && !wasHeld`) **sur la tablette** → `Clicked = true`, verrou posé ;
  - gâchette tenue **sur la tablette**, sans front montant → verrou posé, pas de clic ;
  - **verrou posé** → l'arme reçoit `false` ;
  - **relâchement** → verrou levé ;
  - sinon → l'arme reçoit `held`.

- [ ] **Étape 1 : écrire les tests**

```csharp
[Test] public void OffTablet_PassesThrough()
{ var g = new TabletTrigger(); Assert.IsTrue(g.Step(true, false)); Assert.IsFalse(g.Clicked); Assert.IsFalse(g.Step(false, false)); }
[Test] public void PressOnTablet_ClicksOnce_WeaponGetsNothing()
{ var g = new TabletTrigger();
  Assert.IsFalse(g.Step(true, true)); Assert.IsTrue(g.Clicked);
  Assert.IsFalse(g.Step(true, true)); Assert.IsFalse(g.Clicked, "un clic par appui"); }
[Test] public void StaysConsumedUntilRelease()
{ var g = new TabletTrigger(); g.Step(true, true);
  Assert.IsFalse(g.Step(true, false), "sortie de la tablette doigt appuyé : pas de tir");
  Assert.IsFalse(g.Step(false, false)); Assert.IsTrue(g.Step(true, false), "nouvel appui : l'arme tire"); }
[Test] public void HeldFireEntersTablet_StopsWithoutClick()
{ var g = new TabletTrigger(); Assert.IsTrue(g.Step(true, false));
  Assert.IsFalse(g.Step(true, true)); Assert.IsFalse(g.Clicked, "en auto, le tir s'arrête net, sans clic");
  Assert.IsFalse(g.Step(true, false), "reste arrêté jusqu'au relâchement"); }
[Test] public void ReleaseThenPressOnTablet_ClicksAgain()
{ var g = new TabletTrigger(); g.Step(true, true); g.Step(false, true);
  g.Step(true, true); Assert.IsTrue(g.Clicked); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode TabletTriggerTests`. Attendu : la compilation échoue (`TabletTrigger` inconnu).
- [ ] **Étape 3 : implémenter `TabletTrigger`** dans `Core/TabletTrigger.cs`, namespace `VRFPS.Core`, en CRLF.
- [ ] **Étape 4 : vérifier la réussite** avec la même commande. Attendu : 5 réussites.
- [ ] **Étape 5 : commit** : `feat(tablette): règle de la gâchette, un clic par appui`

---

### Tâche 2 : couche « Tablette », `TabletSurface` et écran `MenuTablet`

**Fichiers :**
- Créer :
  - `Assets/VRFPS/Core/TabletLayers.cs`
  - `Assets/VRFPS/Runtime/UI/TabletSurface.cs`
  - `Assets/VRFPS/Runtime/UI/MenuTablet.cs`
- Modifier :
  - `Assets/VRFPS/Editor/ProjectSetup.cs` (`Configure` : nommer la couche 8)
  - `ProjectSettings/TagManager.asset` (régénéré)
  - `Assets/VRFPS/Runtime/Audio/MenuSounds.cs`
- Tester :
  - `Assets/VRFPS/Tests/EditMode/TabletAssetsTests.cs`
  - `Assets/VRFPS/Tests/PlayMode/TabletSurfaceTests.cs`

**Interfaces :**
- Produit :
  - `public static class TabletLayers { public const int Layer = 8; public const string Name = "Tablette"; public static int Mask => 1 << Layer; }`
  - `public class TabletSurface : MonoBehaviour` :
    - `public Vector2 Size = new Vector2(0.30f, 0.20f);` : surface utile, en mètres, dans le plan XY local, face vers −Z local.
    - `public Vector2 ToUv(Vector3 world)` : (0,0) en bas à gauche, (1,1) en haut à droite, non borné.
    - `public bool Contains(Vector2 uv)`.
    - `public void Click(Vector2 uv)`, `public void Hover(Vector2? uv)`.
    - `public event Action<Vector2> Clicked`, `public event Action<Vector2?> Hovered`, `public static event Action<TabletSurface> AnyClick`.
    - `public static bool TryGet(Collider c, out TabletSurface s)`.
    - `Awake` : `BoxCollider` de `Size × 0,01 m` et `gameObject.layer = TabletLayers.Layer`.
  - `public class MenuTablet : MonoBehaviour` :
    - `public static MenuTablet Build(Transform parent, string name)` : cadre noir mat de 0,34 × 0,24 × 0,015 m, verre, `TabletSurface`, racine `public Transform Content`, curseur (rond de 8 mm qui suit `Hovered`), éclat de 0,15 s sur `Clicked`.
    - Page provisoire : titre `RÉGLAGES` et ligne `bientôt`, en TextMeshPro, avec `NightDimmer` (`NightScale` 0,45).
  - `MenuSounds` : `TabletSurface.AnyClick` → `Sfx.Play2D(SoundId.MenuSelect)`.

- [ ] **Étape 1 : écrire les tests**

```csharp
// EditMode : TabletAssetsTests
[Test] public void Layer8_IsTablette() { Assert.AreEqual(TabletLayers.Layer, LayerMask.NameToLayer(TabletLayers.Name)); }
[Test] public void ServerShotMask_ExcludesTablette()
{ Assert.AreEqual(0, (Physics.DefaultRaycastLayers & ~TabletLayers.Mask) & TabletLayers.Mask); }

// PlayMode : TabletSurfaceTests (sans réseau)
[UnityTest] public IEnumerator Uv_CornersAndCenter()
{ var t = MenuTablet.Build(null, "T"); _go = t.gameObject; t.transform.rotation = Quaternion.Euler(30f, 0f, 0f); yield return null;
  var s = t.GetComponentInChildren<TabletSurface>(); var tr = s.transform;
  AssertUv(new Vector2(0.5f, 0.5f), s.ToUv(tr.position));
  AssertUv(new Vector2(1f, 1f), s.ToUv(tr.TransformPoint(new Vector3(0.15f, 0.10f, 0f))));
  AssertUv(new Vector2(0f, 0f), s.ToUv(tr.TransformPoint(new Vector3(-0.15f, -0.10f, 0f))));
  Assert.IsFalse(s.Contains(new Vector2(1.05f, 0.5f))); }
[UnityTest] public IEnumerator Surface_OnTabletteLayer_ColliderFound()
{ … Assert.AreEqual(TabletLayers.Layer, s.gameObject.layer);
  Assert.IsTrue(Physics.Raycast(s.transform.position - s.transform.forward * 0.5f, s.transform.forward, out var hit, 1f));
  Assert.IsTrue(TabletSurface.TryGet(hit.collider, out var found)); Assert.AreSame(s, found); }
[UnityTest] public IEnumerator Click_RaisesEvents()
{ … int clicks = 0, any = 0; s.Clicked += uv => clicks++; System.Action<TabletSurface> a = _ => any++; TabletSurface.AnyClick += a;
  try { s.Click(new Vector2(0.2f, 0.7f)); Assert.AreEqual(1, clicks); Assert.AreEqual(1, any); }
  finally { TabletSurface.AnyClick -= a; } }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode TabletAssetsTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter.** Dans `ProjectSetup.Configure`, nommer la couche 8 dans `TagManager.asset` par `SerializedObject("layers")`, puis lancer `ProjectSetup.Configure` en batch. Construire l'écran comme `RadialMenu` : quads, TextMeshPro, sans EventSystem.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode TabletSurfaceTests`. Attendu : 0 échec.
- [ ] **Étape 5 : commit** : `feat(tablette): couche Tablette, surface cliquable et écran construit par code`

---

### Tâche 3 : une tablette par poste dans la scène du stand

**Fichiers :**
- Modifier :
  - `Assets/VRFPS/Editor/SceneBuilder.cs` (`BuildTablets`, appelé dans `BuildLanes` après `BuildResetButton(root)`)
  - `Assets/VRFPS/Scenes/Range.unity` (régénérée)
- Tester : `Assets/VRFPS/Tests/EditMode/TabletAssetsTests.cs`

**Interfaces :**
- Consomme : `MenuTablet.Build` (tâche 2).
- Produit : objets `Tablet_{i}` (i = 0..4), enfants de `Range`.
  - Écran centré en `((i−2)·LaneWidth + 0.55, BenchSize.y + 0.10, 0.30)`.
  - Incliné de 35° vers le tireur : face vers −Z et vers le haut.
  - Pied construit par code.

- [ ] **Étape 0 : capture avant** (vue depuis le poste central, à hauteur d'yeux), avec la carte graphique.
- [ ] **Étape 1 : écrire les tests**

```csharp
[Test] public void FiveTablets_OnTheBenchToTheRight_OutOfTheFiringLine()
{ /* ouvrir Range.unity en additif, comme NightRetouchTests */
  var tablets = …GetComponentsInChildren<TabletSurface>(true);
  Assert.AreEqual(5, tablets.Length);
  foreach (var s in tablets)
  { int lane = Mathf.RoundToInt(s.transform.position.x / SceneBuilder.LaneWidth);
    float dx = s.transform.position.x - lane * SceneBuilder.LaneWidth;
    Assert.That(dx, Is.InRange(0.4f, 0.8f), s.name + " : à droite de l'axe du couloir");
    Assert.AreEqual(TabletLayers.Layer, s.gameObject.layer);
    Assert.Less(Vector3.Dot(s.transform.forward, Vector3.forward), 0f, "l'écran regarde le tireur");
    // ligne de visée du tireur (yeux 1,6 m, z = −0,5) vers la cible de son couloir : ne coupe pas la tablette
    var eye = new Vector3(lane * SceneBuilder.LaneWidth, 1.6f, -0.5f);
    var target = new Vector3(lane * SceneBuilder.LaneWidth, 1.3f, 25f);
    Assert.IsFalse(s.GetComponent<Collider>().Raycast(new Ray(eye, (target - eye).normalized), out _, 30f)); } }
[Test] public void TabletTexts_HaveNightDimmer() { /* déjà couvert par NightRetouchTests.RangeTexts_AllDimAtNight : il doit rester vert */ }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh EditMode TabletAssetsTests`. Attendu : `0 ≠ 5`.
- [ ] **Étape 3 : implémenter `BuildTablets`**, puis lancer `SceneBuilder.BuildAll` en batch. Remettre en état les matériaux et `RangeVolume.asset` s'ils n'ont été que renumérotés.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`. Attendu : 0 échec, y compris `NightRetouchTests`.
- [ ] **Étape 5 : capture après** (même vue, à 17 h et en nuit noire), dans `.superpowers/shots/apres/`.
- [ ] **Étape 6 : commit** : `feat(tablette): une tablette sur l'établi de chaque poste`

---

### Tâche 4 : laser et point depuis la bouche du canon (`TabletPointer`)

**Fichiers :**
- Créer : `Assets/VRFPS/Runtime/UI/TabletPointer.cs`
- Modifier : la fabrique du joueur (`PlayerPrefabFactory.Populate` et le builder du prefab) : `+ TabletPointer`
- Tester : `Assets/VRFPS/Tests/PlayMode/TabletPointerTests.cs`

**Interfaces :**
- Consomme : `TabletSurface`, `TabletLayers` (tâche 2) ; `WeaponRig.Current.Muzzle`.
- Produit : `public class TabletPointer : NetworkBehaviour` (actif chez le propriétaire seulement).
  - `public const float MaxRange = 30f;`
  - `public static bool Aim(Vector3 origin, Vector3 dir, out TabletSurface surface, out Vector3 point)` : `Physics.Raycast(origin, dir, out hit, MaxRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)`. Vrai si le **premier** obstacle est sur la couche Tablette **et** si `surface.Contains(uv)`.
  - `public bool Aiming { get; }`, `public TabletSurface Target { get; }`, `public Vector3 Point { get; }` : recalculés dans `Update`, depuis la bouche du canon de l'arme en main.
  - `public void Click()` : `Target.Click(Target.ToUv(Point))` si `Aiming`.
  - Visuel : `LineRenderer` de 1,5 mm, rouge, sans ombre, de la bouche au point, plus un point de 8 mm. Les deux sont visibles seulement si `Aiming`. `Target.Hover(uv)` chaque image ; `Hover(null)` à la sortie.

- [ ] **Étape 1 : écrire les tests** (PlayMode, sans réseau pour `Aim`)

```csharp
[UnityTest] public IEnumerator Aim_HitsTablet_ReturnsSurfaceAndPoint()
{ var t = MenuTablet.Build(null, "T"); t.transform.position = new Vector3(0f, 1f, 5f); yield return null; Physics.SyncTransforms();
  Assert.IsTrue(TabletPointer.Aim(new Vector3(0f, 1f, 0f), Vector3.forward, out var s, out var p));
  Assert.AreEqual(5f, p.z, 0.02f); }
[UnityTest] public IEnumerator Obstacle_BeforeTablet_NotAiming()
{ … var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = new Vector3(0f, 1f, 2f); Physics.SyncTransforms();
  Assert.IsFalse(TabletPointer.Aim(new Vector3(0f, 1f, 0f), Vector3.forward, out _, out _)); }
[UnityTest] public IEnumerator BeyondMaxRange_NotAiming()   { /* tablette à z = 31 */ Assert.IsFalse(…); }
[UnityTest] public IEnumerator OnTheFrame_OutsideScreen_NotAiming() { /* viser le cadre, hors de Size */ Assert.IsFalse(…); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode TabletPointerTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter `TabletPointer`** et l'ajouter au joueur.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh PlayMode TabletPointerTests`, puis la suite PlayMode complète. Attendu : 0 échec.
- [ ] **Étape 5 : commit** : `feat(tablette): laser et point depuis la bouche du canon`

---

### Tâche 5 : tirer sur la tablette sans balle (branchement dans `WeaponFiring`)

**À commencer après la fusion de E2 (T8)**, sur une branche rebasée sur `feat/proto-vr`. Prévenir utilisateur-a5 avant de toucher `WeaponFiring.cs`.

**Fichiers :**
- Modifier : `Assets/VRFPS/Runtime/Weapons/WeaponFiring.cs`
- Tester :
  - `Assets/VRFPS/Tests/PlayMode/TabletFiringTests.cs` (nouvelle `NetcodeIntegrationTest`, hôte, 1 client pour le tir à travers)
  - `FiringTests` (ajout)

**Interfaces :**
- Consomme : `TabletTrigger` (tâche 1), `TabletPointer` (tâche 4), `TabletLayers.Mask` (tâche 2), `MagazineLedger` et `PlayerMagazines` d'E2, en lecture seule dans les tests.
- Produit, dans `WeaponFiring` :
  - Champ `readonly TabletTrigger _tabletTrigger = new TabletTrigger();`.
  - **Point d'essai** `public System.Func<HandSide, bool> TriggerOverride { get; set; }` : `null` en jeu. Les tests l'utilisent pour simuler la gâchette, à la place de `_inputs.TriggerHeld`.
  - Dans `Update` (propriétaire), juste après le calcul de `held` :
    `held = _tabletTrigger.Step(held, _pointer && _pointer.Aiming); if (_tabletTrigger.Clicked) _pointer.Click();`
    Ensuite, `AnyDryFire`, `_triggerWasHeld` et `Tick` lisent ce `held` filtré.
  - `ServerShot` : masque `Physics.DefaultRaycastLayers & ~TabletLayers.Mask`.

- [ ] **Étape 1 : écrire les tests**

Montage commun :
- arme en main via `Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(id)` et `Loadout.GripModel.ForceGrip(HandSide.Right)` ;
- `Rig.Current` présent (voir `BodyStorageTests.Stand`) ;
- tablette posée à 3 m devant la bouche du canon, `Physics.SyncTransforms()` ;
- `bool trig` relié à `Firing.TriggerOverride = _ => trig` ;
- une `FakeShootable` 2 m derrière la tablette ;
- compteurs `AnyShot`, `AnyDryFire`, `TabletSurface.AnyClick`.

```csharp
[UnityTest] public IEnumerator Semi_ClickOnTablet_NoShotNoAmmo()
{ var before = Mags.View(Item(WeaponId.Rifle));
  trig = true; yield return null; trig = false; yield return null;
  Assert.AreEqual(1, clicks); Assert.AreEqual(0, shots); Assert.AreEqual(0, target.Hits);
  Assert.AreEqual(before, Mags.View(Item(WeaponId.Rifle)), "aucune balle décomptée"); }
[UnityTest] public IEnumerator Burst_ClickOnTablet_OneClickNoShot()  { /* CycleMode → rafale ; appui 0,5 s */ Assert.AreEqual(1, clicks); Assert.AreEqual(0, shots); }
[UnityTest] public IEnumerator Auto_HeldOneSecond_OneClickNoShot()   { /* mode auto ; appui 1 s */ Assert.AreEqual(1, clicks); Assert.AreEqual(0, shots); }
[UnityTest] public IEnumerator Auto_FireThenSweepOntoTablet_StopsNet()
{ /* auto, canon hors tablette : tir ; tourner le canon sur la tablette en gardant l'appui */
  int atEntry = shots; yield return Frames(10); Assert.AreEqual(atEntry, shots); Assert.AreEqual(0, clicks); }
[UnityTest] public IEnumerator Semi_LeaveTabletStillHeld_NoShotUntilRelease()
{ trig = true; yield return null; AimAway(); yield return Frames(5); Assert.AreEqual(0, shots);
  trig = false; yield return null; trig = true; yield return Frames(2); Assert.AreEqual(1, shots); }
[UnityTest] public IEnumerator EmptyChamber_TabletClick_NoDryFire()
{ Mags.ServerForceState(Item(WeaponId.Rifle), 0, false); yield return Frames(2);
  trig = true; yield return null; Assert.AreEqual(1, clicks); Assert.AreEqual(0, dry); }
[UnityTest] public IEnumerator Safe_TabletStillClicks()            { /* mode Safe */ Assert.AreEqual(1, clicks); }
[UnityTest] public IEnumerator Reloading_TabletClick_ReloadUnchanged()
{ /* chargeur entamé, RequestReload ; clic pendant le rechargement */
  Assert.AreEqual(1, clicks); /* après ReloadSeconds : le rechargement est fait, comme sans clic */ }

// FiringTests (hôte) : la tablette ne bloque pas les balles
[UnityTest] public IEnumerator Server_Shot_PassesThroughTablette()
{ var t = Target(new Vector3(1f, 1f, 0.2f)); var tab = MenuTablet.Build(null, "T"); _spawned.Add(tab.gameObject);
  tab.transform.position = Origin + Vector3.forward * 5f; Physics.SyncTransforms();
  yield return Equip(WeaponId.Rifle); Firing.RequestFire(Item(WeaponId.Rifle), Origin, Vector3.forward);
  yield return null; yield return null; Assert.AreEqual(1, t.Hits); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode TabletFiringTests`. Attendu : la compilation échoue (`TriggerOverride`), puis des échecs sur `shots`.
- [ ] **Étape 3 : implémenter** les trois changements listés dans Interfaces, rien d'autre dans `WeaponFiring`.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec ; `FiringTests` et `TwoPlayerTests` inchangés.
- [ ] **Étape 5 : commit** : `feat(tablette): tirer sur la tablette clique sans balle ; la tablette n'arrête pas les tirs`

---

### Tâche 6 : toucher la tablette du doigt, sans arme dans cette main (`TabletTouch`)

**Fichiers :**
- Créer : `Assets/VRFPS/Runtime/UI/TabletTouch.cs`
- Modifier :
  - `Assets/VRFPS/Runtime/Player/Hands/HandVisual.cs` (`+ IndexTip`)
  - la fabrique du joueur (`+ TabletTouch`)
- Tester : `Assets/VRFPS/Tests/PlayMode/TabletTouchTests.cs`

**Interfaces :**
- Consomme : `TabletSurface` (tâche 2) ; `PlayerLoadout.GripModel.PartOf(HandSide)` ; `HandVisual`.
- Produit :
  - `HandVisual.IndexTip` : `Bones[HandSkeleton.FingerBone(0, 2)].TransformPoint(0f, 0f, defs[FingerBone(0,2)].Length)`, en position monde.
  - `public class TabletTouch : NetworkBehaviour` (propriétaire seulement) :
    - `public const float PressDepth = 0.01f, ReleaseDistance = 0.03f;` ;
    - pour chaque main où `PartOf(side) == GripPart.None` : distance signée du bout de l'index au plan de l'écran (positive devant) ;
    - appui quand la distance est ≤ `PressDepth` et que `Contains(uv)` est vrai : `Click(uv)`, une fois ;
    - réarmement quand la distance dépasse `ReleaseDistance` ;
    - surfaces cherchées par `Physics.OverlapSphere(tip, 0.05f, TabletLayers.Mask)` ;
    - `public Func<HandSide, Vector3?> TipOverride` : point d'essai, `null` en jeu.

- [ ] **Étape 1 : écrire les tests** (`NetcodeIntegrationTest` hôte, `UseFreePort`)

```csharp
[UnityTest] public IEnumerator FreeFinger_PushIn_ClicksOnce_ThenRearms()
{ tip = Front(0.05f); yield return null; tip = Front(0.005f); yield return Frames(3); Assert.AreEqual(1, clicks);
  tip = Front(0.02f); yield return null; tip = Front(0.005f); yield return null; Assert.AreEqual(1, clicks, "pas réarmé sous 3 cm");
  tip = Front(0.04f); yield return null; tip = Front(0.005f); yield return null; Assert.AreEqual(2, clicks); }
[UnityTest] public IEnumerator HandHoldingWeapon_DoesNotTouch()
{ Loadout.GripModel.ForceGrip(HandSide.Right); /* bout de l'index droit sur l'écran */ yield return Frames(3); Assert.AreEqual(0, clicks); }
[UnityTest] public IEnumerator OutsideScreen_NoClick()  { /* bout de l'index sur le cadre */ Assert.AreEqual(0, clicks); }
```

- [ ] **Étape 2 : vérifier l'échec** : `tools/run-tests.sh PlayMode TabletTouchTests`. Attendu : la compilation échoue.
- [ ] **Étape 3 : implémenter** `IndexTip` et `TabletTouch`, puis les ajouter au joueur.
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh PlayMode`. Attendu : 0 échec.
- [ ] **Étape 5 : commit** : `feat(tablette): toucher la tablette du doigt`

---

### Tâche 7 : brancher le contenu du menu (interface de l'étape 6, utilisateur-52)

**Seule tâche qui dépend de l'étape 6.** Les noms ci-dessous sont **provisoires**. On les remplace par l'interface que utilisateur-52 enverra : le modèle `TabletMenuModel` et la vue qui le dessine.

**Fichiers :**
- Modifier : `Assets/VRFPS/Runtime/UI/MenuTablet.cs` (retirer la page provisoire, poser la vue du menu dans `Content`)
- Tester : `Assets/VRFPS/Tests/PlayMode/TabletSurfaceTests.cs` (ajout)

**Interfaces :**
- Consomme (provisoire, à confirmer avec l'étape 6) :
  - une vue qui se construit dans une racine de taille `TabletSurface.Size` : `Build(Transform root, Vector2 size)` ;
  - qui reçoit `Click(Vector2 uv)` et `Hover(Vector2? uv)` ;
  - et qui lit `SessionSettings` (l'hôte modifie, les invités lisent : Q6).
- Produit :
  - `MenuTablet.Build` pose cette vue ;
  - `TabletSurface.Clicked` et `Hovered` lui sont transmis ;
  - **la tablette flottante ≡ de l'étape 6 porte un `TabletSurface` sur la couche Tablette**, et reçoit donc le laser (tâche 4), le tir sans balle (tâche 5) et le doigt (tâche 6) sans autre code.

- [ ] **Étape 1 : écrire les tests** : clic sur l'UV d'un bouton actif → la valeur change dans `SessionSettings` (chez l'hôte). Clic sur un réglage grisé « bientôt » → rien ne change. Chez un invité, le menu est en lecture seule.
- [ ] **Étape 2 : vérifier l'échec.**
- [ ] **Étape 3 : brancher.**
- [ ] **Étape 4 : vérifier la réussite** : `tools/run-tests.sh EditMode`, puis `tools/run-tests.sh PlayMode`. Attendu : 0 échec.
- [ ] **Étape 5 : capture après** (tablette du poste central, de jour et de nuit).
- [ ] **Étape 6 : commit** : `feat(tablette): le menu des réglages sur les tablettes de poste`

---

### Tâche 8 : vérification dans le casque, et journal

- [ ] Lancer la scène du stand et vérifier dans le casque (dossier §6, étape 3) :
  1. Canon sur la tablette : laser fin et point ; rien quand un séparateur ou une cible est devant.
  2. Coup par coup, rafale, auto : un clic par appui, pas de coup de feu, pas de recul, compteur de munitions inchangé, pas de douille ni d'impact. La cible derrière n'est pas touchée.
  3. En auto, tirer puis balayer sur la tablette : le tir s'arrête net. Ressortir doigt appuyé : rien avant un relâchement.
  4. Arme vide ou en SÉCU : le clic marche, sans clic à vide.
  5. Arme dans une main : l'index de l'autre main touche la tablette et clique.
  6. 2ᵉ joueur simulé : il tire à travers la zone de la tablette d'un autre poste, et ses balles passent.
  7. Nuit noire : textes de la tablette lisibles sans briller.
- [ ] Ajouter une ligne au journal de `docs/superpowers/plans/2026-12-07-retours-test-complet.md` (« Étape 7 tablette faite », avec le commit).
- [ ] **Commit** : `docs: journal étape 7 tablette`
