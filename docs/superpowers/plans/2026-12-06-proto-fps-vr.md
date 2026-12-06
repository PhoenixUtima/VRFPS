# Prototype FPS VR — plan de construction

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** un stand de tir VR jouable (Quest via Link / SteamVR) avec 4 armes tenues à une ou deux mains, viseurs montés à la main sur rail, lunettes réalistes, HUD réticule + HUD casque, le tout sur une architecture réseau hôte (solo = partie à un joueur).

**Architecture :** toute la logique de règles (armes, munitions, cadence, prise des mains, inventaires, rail, optique) vit en C# pur dans `VRFPS.Core`, testée en EditMode. `VRFPS.Runtime` branche cette logique sur XR (entrées, mains), Netcode for GameObjects (état partagé, tirs validés par l'hôte) et le rendu (shaders, caméra de lunette, HUD). Les scènes et prefabs sont générés par des scripts éditeur (`VRFPS.Editor`) lancés en batch, pour rester reproductibles et éditables en texte.

**Tech Stack :** Unity 6000.4.10f1, URP, OpenXR, XR Interaction Toolkit 3.x, Input System, Netcode for GameObjects 2.x + Unity Transport, Multiplayer Play Mode, Unity Test Framework.

**Spec :** `docs/superpowers/specs/2026-12-06-proto-fps-vr-design.md`

## Global Constraints

- Moteur : Unity **6000.4.10f1** (`C:\Program Files\Unity\Hub\Editor\6000.4.10f1\Editor\Unity.exe`), rendu **URP**, rendu stéréo **Single Pass Instanced**.
- XR via **OpenXR** avec profils Oculus Touch, Valve Index, HTC Vive. Doit tourner via Meta Horizon Link **et** SteamVR.
- Netcode for GameObjects **majeure 2**, XR Interaction Toolkit **majeure 3** ; arrêter et signaler si une autre majeure est résolue.
- Performance : **72 à 90 i/s stables** dans le casque, lunette active comprise (RTX 4060).
- Solo = **hôte local** ; rien ne doit supposer l'absence d'autres joueurs.
- Strictement local (jamais synchronisé) : rendu des lunettes, HUD, panneaux d'inventaire, hologramme de munitions.
- Le centre de la vue reste toujours libre de HUD.
- Commandes : grip = tenir / attraper ; gâchette main poignée = tirer ; gâchette main canon = hologramme munitions ; **Y** = inventaire viseurs ; **X** = inventaire armes ; **B** = recharger ; **A** = mode de tir ; joystick gauche = déplacement ; joystick droit = rotation par crans.
- Pas de réglage droitier/gaucher : la main sur la poignée est la main de tir. Réglage **œil directeur** (gauche/droit, défaut droit).
- Aucun `git push` sans accord explicite de l'utilisateur.
- Commande batch (référencée `$UNITY` plus bas, depuis la racine du projet, éditeur fermé) :
  `UNITY="/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe"`
  - Tests EditMode : `"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Temp/editmode.xml -logFile Temp/editmode.log` puis `grep -o 'result="[A-Za-z]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' Temp/editmode.xml | head -1`
  - Tests PlayMode : idem avec `-testPlatform PlayMode` et `Temp/playmode.xml`.
  - Méthode éditeur : `"$UNITY" -batchmode -quit -projectPath . -executeMethod <Classe.Methode> -logFile Temp/exec.log`

## Review Focus

1. **Les deux mains pressent le grip dans la même frame près de l'arme** → la première traitée gagne, l'autre prend la pièce restante si elle est à portée ; jamais deux mains sur la même pièce. *(test : Task 4 `BothHandsSameFrame_NeverShareAPart`)*
2. **Perte de suivi d'une manette qui tient l'arme** (manette hors champ > 0,5 s) → traitée comme un lâcher de cette main ; l'arme ne reste pas figée en l'air. *(test : Task 4 `TrackingLost_OnGripHand_ActsAsRelease`)*
3. **Recharger chargeur plein, sans réserve, ou tirer pendant le rechargement** → B sans effet si plein ou réserve vide ; aucun tir pendant le rechargement ; changer d'arme annule le rechargement sans perdre de balles. *(tests : Task 3)*
4. **Un 2ᵉ joueur rejoint en cours de partie** → il voit immédiatement l'arme en main, le viseur monté et sa position sur le rail, et quelle main tient quoi chez l'autre joueur. *(test : Task 7 `LateJoiner_SeesLoadoutAndGrip`)*
5. **Lâcher un viseur ou une arme dans le vide / attacher un viseur incompatible** → retour à l'inventaire, jamais d'objet perdu ni dupliqué ; le nombre total de viseurs est constant. *(tests : Task 5 `OpticCount_IsConserved`)*

---

## Structure des fichiers

```
Assets/VRFPS/
  Core/                     VRFPS.Core.asmdef (aucune dépendance hors UnityEngine)
    Enums.cs                HandSide, GripPart, Optic, FireMode, WeaponId
    WeaponSpec.cs           données d'une arme
    WeaponCatalog.cs        les 4 armes et leurs valeurs
    AmmoState.cs            chargeur + réserve
    FireControl.cs          modes de tir, cadence, rechargement
    GripModel.cs            quelle main tient quelle pièce, passage de relais
    WeaponState.cs          état d'une arme (munitions, mode, optique, position rail)
    WeaponInventory.cs      arme en main + armes rangées
    OpticInventory.cs       viseurs rangés, montage/démontage
    RailMath.cs             aimantation et position sur le rail
    EyeBox.cs               alignement de l'œil dans un viseur
    ScopeOptics.cs          champ de la caméra de lunette
    TwoHandAim.cs           orientation de l'arme à deux mains
  Runtime/                  VRFPS.Runtime.asmdef (Core, Netcode, XRI, InputSystem, URP, XR.CoreUtils)
    Input/VRFPS.inputactions, PlayerInputs.cs
    Net/SessionBootstrap.cs, PlayerAvatar.cs, NetStates.cs
    Weapons/IShootable.cs, WeaponView.cs, WeaponRig.cs, PlayerLoadout.cs, WeaponFiring.cs, RecoilSway.cs
    Sights/OpticView.cs, ScopeCamera.cs, RailMount.cs
    UI/HoloPanel.cs, OpticInventoryPanel.cs, WeaponInventoryPanel.cs, AmmoHologram.cs, ReticleHud.cs, HelmetHud.cs
    Range/Target.cs, MovingTarget.cs, Scoreboard.cs, ResetButton.cs
  Shaders/ReflexSight.shader, ScopeLens.shader, Holo.shader
  Editor/                   VRFPS.Editor.asmdef
    ProjectSetup.cs, PrefabBuilder.cs, SceneBuilder.cs
  Tests/EditMode/           VRFPS.Tests.EditMode.asmdef
  Tests/PlayMode/           VRFPS.Tests.PlayMode.asmdef
```

## Types partagés (référence pour toutes les tâches)

```csharp
namespace VRFPS.Core {
  public enum HandSide : byte { Left, Right }
  public enum GripPart : byte { None, Grip, Barrel }
  public enum Optic : byte { None, RedDot, Holo, Scope4x, Scope8x }   // None = mires
  public enum FireMode : byte { Semi, Burst, Auto }
  public enum WeaponId : byte { Pistol, Rifle, Shotgun, Sniper }
}
```

---

### Task 1 : Projet Unity, paquets, XR et socle de tests

**Files :**
- Create : projet Unity à la racine (`VRFPS.Tests.EditMode` référence Core **et** Runtime) (`Assets/`, `Packages/`, `ProjectSettings/`), `.gitignore`
- Create : `Assets/VRFPS/Editor/ProjectSetup.cs`, les 5 `.asmdef`, `Assets/VRFPS/Tests/EditMode/SmokeTests.cs`

**Interfaces :**
- Produces : assemblies `VRFPS.Core`, `VRFPS.Runtime`, `VRFPS.Editor`, `VRFPS.Tests.EditMode`, `VRFPS.Tests.PlayMode` ; `VRFPS.EditorTools.ProjectSetup.Run()`.

- [ ] **Step 1 :** créer le projet : `"$UNITY" -batchmode -quit -createProject "C:/Users/utilisateur/Documents/0VRFPS" -logFile Temp/create.log` (le dossier contient déjà `docs/` et `.git` : c'est attendu). Ajouter le `.gitignore` Unity standard (`Library/ Temp/ Obj/ Logs/ UserSettings/ Build*/ *.csproj *.sln`).
- [ ] **Step 2 :** écrire `ProjectSetup.Run()` : ajoute par `PackageManager.Client.AddAndRemove` (sans version, Unity choisit la compatible) `com.unity.render-pipelines.universal`, `com.unity.inputsystem`, `com.unity.xr.openxr`, `com.unity.xr.interaction.toolkit`, `com.unity.netcode.gameobjects`, `com.unity.transport`, `com.unity.multiplayer.playmode`, `com.unity.test-framework` ; vérifie les majeures (NGO 2, XRI 3) ; crée et assigne un asset URP (`Assets/VRFPS/Settings/URP.asset` + renderer) dans Graphics et Quality ; active le loader OpenXR pour Standalone, les profils Oculus Touch / Valve Index / HTC Vive, rendu Single Pass Instanced ; Input System comme seul gestionnaire d'entrées. Le lancer en deux passes (paquets, puis config après recompilation) via `-executeMethod VRFPS.EditorTools.ProjectSetup.Run`.
- [ ] **Step 3 :** créer les 5 asmdef (Tests avec `UNITY_INCLUDE_TESTS`, références nunit) et `SmokeTests.Core_Assembly_Loads` qui vérifie `typeof(VRFPS.Core.WeaponId).Assembly.GetName().Name == "VRFPS.Core"`.
- [ ] **Step 4 :** lancer les tests EditMode. Attendu : `result="Passed" ... failed="0"`. Vérifier dans `Packages/manifest.json` les paquets et dans `Temp/exec.log` l'absence d'erreur OpenXR.
- [ ] **Step 5 :** commit `chore: projet Unity 6 URP + OpenXR + NGO + XRI, socle de tests`.

### Task 2 : Catalogue des armes

**Files :** Create `Core/Enums.cs`, `Core/WeaponSpec.cs`, `Core/WeaponCatalog.cs` · Test `Tests/EditMode/WeaponCatalogTests.cs`

**Interfaces :**
- Produces : `sealed class WeaponSpec { WeaponId Id; string DisplayName; bool LongGun; int MagazineSize; int ReserveAmmo; float RoundsPerMinute; float ReloadSeconds; FireMode[] FireModes; int Pellets; float DamagePerPellet; float SpreadDeg; Optic[] CompatibleOptics; float RailMin; float RailMax; float RailDefault; }` (propriétés en lecture seule) ; `static class WeaponCatalog { IReadOnlyList<WeaponSpec> All; WeaponSpec Get(WeaponId); bool IsCompatible(WeaponId, Optic) }` — `Optic.None` toujours compatible.

Valeurs (positions de rail en mètres depuis l'arrière du rail) :

| Id | Nom | Long | Chargeur | Réserve | Coups/min | Recharge (s) | Modes | Plombs × dégâts | Dispersion | Optiques | Rail min/max/défaut |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Pistol | Pistolet | non | 15 | 45 | 400 | 1.6 | Semi | 1 × 25 | 0 | RedDot | 0 / 0.02 / 0.01 |
| Rifle | Fusil d'assaut | oui | 30 | 90 | 700 | 2.2 | Semi, Burst, Auto | 1 × 30 | 0 | RedDot, Holo, Scope4x | 0 / 0.18 / 0.08 |
| Shotgun | Fusil à pompe | oui | 8 | 24 | 70 | 2.8 | Semi | 8 × 12 | 4° | RedDot, Holo | 0 / 0.12 / 0.05 |
| Sniper | Fusil de précision | oui | 5 | 20 | 40 | 2.5 | Semi | 1 × 100 | 0 | Scope4x, Scope8x | 0 / 0.20 / 0.06 |

- [ ] **Step 1 : tests** — `All_HasFourWeapons` (Count == 4, Ids distincts) ; `Rifle_Values` (MagazineSize 30, RoundsPerMinute 700, FireModes == {Semi, Burst, Auto}) ; `Compatibility` (`IsCompatible(Pistol, Scope8x)` false, `IsCompatible(Sniper, Scope8x)` true, `IsCompatible(Shotgun, None)` true) ; `RailDefault_WithinBounds` pour chaque arme.
- [ ] **Step 2 :** lancer, attendu FAIL (types absents).
- [ ] **Step 3 :** implémenter avec les valeurs du tableau.
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat(core): catalogue des 4 armes`.

### Task 3 : Munitions, modes de tir, cadence, rechargement

**Files :** Create `Core/AmmoState.cs`, `Core/FireControl.cs` · Test `Tests/EditMode/FireControlTests.cs`

**Interfaces :**
- Consumes : `WeaponSpec`.
- Produces : `struct AmmoState { int Magazine; int Reserve; bool TryConsume(); bool CanReload(int magazineSize); void Reload(int magazineSize); static AmmoState Full(WeaponSpec) }` (Reload transfère `min(manque, Reserve)`) ; `class FireControl { FireControl(WeaponSpec spec); FireMode Mode {get;} FireMode CycleMode(); bool IsReloading {get;} bool BeginReload(float now, ref AmmoState ammo); void CancelReload(); int Tick(float now, bool triggerHeld, ref AmmoState ammo); }` — `Tick` renvoie 0 ou 1 tir pour cette frame et finalise le rechargement quand `now >= début + ReloadSeconds`. `const int BurstCount = 3`.

- [ ] **Step 1 : tests** —
  - `Semi_RequiresTriggerRelease` : Tick(0,true)=1, Tick(1,true)=0, Tick(1.1,false)=0, Tick(1.2,true)=1.
  - `Auto_RespectsCadence` (Rifle, Auto) : sur 1,0 s gâchette tenue avec Tick toutes les 0,005 s → total tirs ∈ [11, 12] (700 coups/min ≈ 11,67).
  - `Burst_FiresThreeThenStops` : gâchette tenue 2 s → exactement 3 tirs ; relâcher puis tenir → 3 de plus.
  - `CycleMode_Rifle` : Semi→Burst→Auto→Semi ; `CycleMode_Pistol` reste Semi.
  - `NoAmmo_NoShot` : Magazine 0 → Tick renvoie 0.
  - `Reload_FullMagazine_Refused` ; `Reload_NoReserve_Refused` ; `Reload_TransfersMin` (Mag 10/30, Reserve 5 → Mag 15, Reserve 0 après ReloadSeconds).
  - `NoFire_WhileReloading` ; `CancelReload_KeepsAmmo` (Magazine et Reserve inchangés).
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter (intervalle = 60 / RoundsPerMinute).
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat(core): munitions, modes de tir, cadence, rechargement`.

### Task 4 : Prise de l'arme par les mains

**Files :** Create `Core/GripModel.cs`, `Core/TwoHandAim.cs` · Test `Tests/EditMode/GripModelTests.cs`, `Tests/EditMode/TwoHandAimTests.cs`

**Interfaces :**
- Produces :
  ```csharp
  public enum GrabResult { None, TookGrip, TookBarrel, HandoffGrip }
  public enum ReleaseResult { None, ReleasedBarrel, ReleasedGrip, ReturnedToInventory }
  public sealed class GripModel {
    public const float ContactTolerance = 0.03f, TrackingLossSeconds = 0.5f;   // prise au contact réel
    public HandSide? GripHand { get; }   public HandSide? BarrelHand { get; }
    public bool IsHeld { get; }          public bool TwoHanded { get; }
    public HandSide? FiringHand => GripHand;   public HandSide? AmmoHoloHand => BarrelHand;
    public void ForceGrip(HandSide hand);                      // arme sortie de l'inventaire
    public GrabResult TryGrab(HandSide hand, float gripSurfaceDist, float barrelSurfaceDist); // distance paume → surface de la zone (0 = contact/dedans)
    public ReleaseResult Release(HandSide hand);
    public ReleaseResult TrackingLost(HandSide hand);          // = Release
    public void Clear();
  }
  public static class TwoHandAim {
    public const float MinHandSpacing = 0.05f;
    public static Quaternion Compute(Vector3 gripPos, Quaternion gripRot, Vector3 barrelHandPos);
  }
  ```
  Règles : une main libre qui presse le grip prend la pièce **libre ou relayable la plus proche à portée** ; prendre la poignée tenue par l'autre main = `HandoffGrip` (l'ancienne main devient libre, son relâchement suivant renvoie `None`) ; lâcher la poignée avec une main sur le canon = `ReleasedGrip`, l'arme reste tenue par le canon, sans main de tir ; lâcher la dernière main = `ReturnedToInventory`. `TwoHandAim` : `LookRotation(barrel − grip, gripRot * up)` ; mains plus proches que `MinHandSpacing` → `gripRot`.

- [ ] **Step 1 : tests** —
  - `ForceGrip_SetsFiringHand` ; `SecondHand_OnBarrel_TakesBarrel` (dist 0.0 et 0.02) ; `SecondHand_NotTouching_Nothing` (dist 0.05 → None, TwoHanded false : on n'attrape pas le vide).
  - `FullHandSwap_Sequence` : ForceGrip(Right) ; TryGrab(Left, 0.30, 0.0)=TookBarrel ; Release(Left)=ReleasedBarrel ; TryGrab(Left, 0.0, 0.25)=HandoffGrip (GripHand Left) ; Release(Right)=None ; TryGrab(Right, 0.30, 0.01)=TookBarrel → FiringHand Left, AmmoHoloHand Right.
  - `ReleaseGrip_WithBarrelHeld_KeepsWeapon_NoFiringHand` ; `ReleaseLastHand_ReturnsToInventory`.
  - `BothHandsSameFrame_NeverShareAPart` : arme non tenue après Clear puis ForceGrip(Right) ; TryGrab(Left, 0.01, 0.01) puis TryGrab(Right, 0.01, 0.01) → GripHand ≠ BarrelHand, aucune pièce attribuée deux fois.
  - `TrackingLost_OnGripHand_ActsAsRelease` (avec main sur canon → ReleasedGrip).
  - `TwoHandAim_PointsAtBarrelHand` (grip (0,0,0), barrel (0,0,0.4) → forward ≈ (0,0,1) à 1e-4) ; `TwoHandAim_HandsTooClose_ReturnsGripRot`.
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat(core): prise à une/deux mains et passage de relais`.

### Task 5 : Inventaires d'armes et de viseurs, rail

**Files :** Create `Core/WeaponState.cs`, `Core/WeaponInventory.cs`, `Core/OpticInventory.cs`, `Core/RailMath.cs` · Test `Tests/EditMode/InventoryTests.cs`, `Tests/EditMode/RailMathTests.cs`

**Interfaces :**
- Consumes : `WeaponCatalog`, `AmmoState`, `FireMode`, `Optic`.
- Produces :
  - `sealed class WeaponState { WeaponId Id; AmmoState Ammo; FireMode Mode; Optic Optic; float RailPos; static WeaponState CreateDefault(WeaponSpec) }` — optique de départ : Pistol None, Rifle RedDot, Shotgun Holo, Sniper Scope8x.
  - `sealed class WeaponInventory { WeaponInventory(); WeaponId? InHand; IReadOnlyList<WeaponId> Stored; WeaponState Get(WeaponId); bool TryTake(WeaponId id, out WeaponId? previous); void Stow(); }` — départ : rien en main, 4 armes rangées ; `TryTake` d'une arme non rangée → false.
  - `sealed class OpticInventory { OpticInventory(); bool Contains(Optic); IReadOnlyList<Optic> Stored; bool Detach(WeaponState w); bool TryAttach(WeaponState w, Optic o, float railPos); }` — départ : Scope4x (RedDot, Holo, Scope8x étant montés par défaut sur les armes, total = 1 de chaque) ; `TryAttach` refuse si absent de l'inventaire ou incompatible ; si l'arme a déjà une optique, elle est d'abord rangée ; `railPos` borné dans [RailMin, RailMax].
  - `static class RailMath { const float SnapDistance = 0.06f; static bool TrySnap(Vector3 opticPos, Vector3 railStart, Vector3 railEnd, out float railPos); }` — distance du point au segment ≤ SnapDistance → railPos = distance le long du rail depuis railStart.

- [ ] **Step 1 : tests** —
  - `TryTake_FromEmptyHand` (previous null, InHand Rifle, Stored sans Rifle) ; `TryTake_Swaps` (Rifle en main, TryTake(Sniper) → previous Rifle, Rifle de retour dans Stored) ; `TryTake_NotStored_False`.
  - `WeaponKeepsStateWhenStored` (Rifle : Ammo 12, Mode Auto → rangé puis repris → identique).
  - `Detach_PutsOpticInInventory` ; `Attach_Incompatible_Refused` (Scope8x sur Rifle) ; `Attach_Occupied_SwapsOptic` ; `Attach_ClampsRailPos` (Rifle, 0.5 → 0.18).
  - `OpticCount_IsConserved` : séquence aléatoire déterministe (seed 42, 500 opérations Detach/TryAttach sur les 4 armes) → pour chaque Optic ≠ None, (inventaire + montées) == 1.
  - `RailSnap_Close` (point à 0.03 du milieu d'un rail de 0.2 → true, railPos ≈ 0.1) ; `RailSnap_Far` (0.10 → false).
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat(core): inventaires d'armes et de viseurs, aimantation au rail`.

### Task 6 : Optique — alignement de l'œil et champ de lunette

**Files :** Create `Core/EyeBox.cs`, `Core/ScopeOptics.cs` · Test `Tests/EditMode/OpticsTests.cs`

**Interfaces :**
- Produces :
  - `public readonly struct EyeBoxParams { float EyeRelief; float ReliefTolerance; float Radius; float MaxAngleDeg; static EyeBoxParams Scope /* 0.08, 0.04, 0.015, 12 */; static EyeBoxParams Reflex /* 0.30, 0.30, 0.03, 15 */; static EyeBoxParams For(Optic) }`
  - `static class EyeBox { const float HudThreshold = 0.5f; static float Alignment(Vector3 eyePos, Vector3 eyeForward, Vector3 lensCenter, Vector3 lensForward, EyeBoxParams p); static Vector2 LateralOffset(Vector3 eyePos, Vector3 lensCenter, Quaternion lensRot); }`
    Alignment = 0 si l'œil est devant la lentille ; sinon produit de trois facteurs `1 − smoothstep` : écart latéral sur [0, Radius], écart de dégagement oculaire |distance axiale − EyeRelief| sur [0, ReliefTolerance], angle regard/axe sur [MaxAngle/2, MaxAngle].
  - `static class ScopeOptics { static float Magnification(Optic) /* 4 ou 8, sinon 1 */; static float CameraFovDeg(float lensRadius, float eyeToLens, float magnification) /* 2·atan((lensRadius/eyeToLens)/mag) */ }`

- [ ] **Step 1 : tests** — `Centered_AtRelief_IsOne` (≥ 0.999) ; `LateralAtRadius_IsZero` ; `EyeInFrontOfLens_IsZero` ; `HalfRadius_IsBetween` (0 < a < 1) ; `LookingAway_IsZero` (angle 20°) ; `ReflexIsForgiving` (latéral 0.01, distance 0.5 → Reflex ≥ 0.5, Scope = 0) ; `ScopeFov_4x` (CameraFovDeg(0.02, 0.08, 4) ≈ 7.15 à 0.01) ; `ScopeFov_8x_HalfOf4x_Approx`.
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat(core): alignement de l'œil et optique de lunette`.

### Task 7 : Joueur en réseau, entrées, locomotion, scène de base

**Files :** Create `Runtime/Input/VRFPS.inputactions`, `Runtime/Input/PlayerInputs.cs`, `Runtime/Net/SessionBootstrap.cs`, `Runtime/Net/PlayerAvatar.cs`, `Runtime/Net/NetStates.cs`, `Editor/PrefabBuilder.cs`, `Editor/SceneBuilder.cs` · Test `Tests/PlayMode/SessionTests.cs`

**Interfaces :**
- Consumes : `GripModel` (via états réseau), `WeaponId`, `Optic`, `FireMode`.
- Produces :
  - `PlayerInputs` (MonoBehaviour local) : événements `Action<HandSide> GripPressed, GripReleased, TriggerPressed, TriggerReleased` ; `bool TriggerHeld(HandSide)` ; `Action ReloadPressed /*B*/, FireModePressed /*A*/, WeaponPanelPressed /*X*/, OpticPanelPressed /*Y*/` ; `Pose HandPose(HandSide)`, `Pose HeadPose`, `bool IsTracked(HandSide)`.
  - `NetStates.cs` : `struct LoadoutNet : INetworkSerializable, IEquatable<LoadoutNet>` (arme en main ou 255, et pour chacune des 4 armes : Optic, RailPos, FireMode) ; `struct GripNet` (main poignée, main canon, −1 = aucune) ; `struct AmmoNet` (4 × Magazine/Reserve en `short`).
  - `PlayerAvatar` (NetworkBehaviour, prefab joueur) : tête et deux mains synchronisées par `NetworkTransform` en autorité propriétaire ; chez le propriétaire, suit l'XR Origin local ; chez les autres, simple représentation (casque + mains).
  - `SessionBootstrap` : au démarrage lance l'hôte (`127.0.0.1:7777`) ; un joueur virtuel Multiplayer Play Mode tagué `Client` rejoint en client ; sans casque détecté, active le simulateur de casque XRI.
  - `SceneBuilder.BuildAll()` : génère `Assets/VRFPS/Scenes/Range.unity` (sol, XR Origin avec `ContinuousMoveProvider` joystick gauche 2 m/s et `SnapTurnProvider` 45° joystick droit, NetworkManager, SessionBootstrap) ; `PrefabBuilder.BuildAll()` génère le prefab joueur.
- Réglage œil directeur : `PlayerPrefs` clé `vrfps.dominantEye` (0 gauche, 1 droit, défaut 1).
- **Pas de téléportation** (décision utilisateur) : déplacement fluide au joystick uniquement.

- [ ] **Step 1 :** importer le simulateur de casque depuis les samples du paquet XRI installé (copier `Samples~/XR Device Simulator` ou l'équivalent de la version résolue vers `Assets/Samples/`).
- [ ] **Step 2 : tests PlayMode** — `Host_SpawnsOnePlayer` (StartHost dans la scène générée → 1 `PlayerAvatar`, IsOwner) ; `LateJoiner_SeesLoadoutAndGrip` (hôte écrit LoadoutNet {Rifle, Scope4x à 0.12} et GripNet {Right, Left} ; un 2ᵉ NetworkManager client rejoint ensuite → il lit les mêmes valeurs sur l'avatar de l'hôte en moins de 2 s).
- [ ] **Step 3 :** lancer les tests PlayMode, attendu FAIL.
- [ ] **Step 4 :** implémenter, puis `-executeMethod VRFPS.EditorTools.PrefabBuilder.BuildAll` et `SceneBuilder.BuildAll`.
- [ ] **Step 5 :** lancer EditMode + PlayMode, attendu PASS.
- [ ] **Step 6 : point casque (utilisateur)** — ouvrir `Range.unity`, Play avec le Quest via Link : on voit ses mains, on se déplace et tourne par crans sans à-coups. Puis Multiplayer Play Mode avec 1 joueur virtuel : il apparaît et ses mains bougent chez l'hôte.
- [ ] **Step 7 :** commit `feat: joueur en réseau, entrées, locomotion, scène de base`.

### Task 8 : Armes en main — prise, visée à deux mains, recul, tir validé par l'hôte

**Files :** Create `Runtime/Weapons/IShootable.cs`, `Runtime/Weapons/WeaponView.cs`, `WeaponRig.cs`, `PlayerLoadout.cs`, `WeaponFiring.cs`, `RecoilSway.cs`, ajout dans `Editor/PrefabBuilder.cs` (4 prefabs d'armes en formes simples) · Test `Tests/PlayMode/FiringTests.cs`

**Interfaces :**
- Consumes : `PlayerInputs`, `GripModel`, `TwoHandAim`, `FireControl`, `WeaponInventory`, `LoadoutNet`, `GripNet`, `AmmoNet`, `WeaponCatalog`.
- Produces :
  - `WeaponView` (sur chaque prefab d'arme) : `Transform GripPoint, BarrelPoint, Muzzle, RailStart, RailEnd, IronSights` ; `CapsuleCollider GripZone, BarrelZone` (triggers épousant la poignée et le garde-main/canon réels) ; `WeaponId Id`. Chaque main a un point de paume (`PlayerInputs.HandPose` + décalage paume).
  - `PlayerLoadout` (NetworkBehaviour sur le joueur) : `NetworkVariable<LoadoutNet>` et `NetworkVariable<GripNet>` (écriture propriétaire), `NetworkVariable<AmmoNet>` (écriture serveur) ; expose `WeaponInventory Inventory`, `OpticInventory Optics`, `GripModel Grip`, `event Action Changed`.
  - `WeaponRig` (sur le joueur) : instancie localement la vue de l'arme en main chez tous les clients ; chez le propriétaire, traduit `GripPressed/Released` en `GripModel.TryGrab/Release` avec la distance paume → surface de `GripZone` / `BarrelZone` (`Collider.ClosestPoint`, 0 si la paume est dedans) ; pose l'arme sur `GripPoint` (une main) ou via `TwoHandAim` (deux mains) ; chez les autres, reconstruit la pose depuis `GripNet` + mains synchronisées ; suit `IsTracked` et appelle `TrackingLost` après 0,5 s.
  - `RecoilSway` : recul visuel (remontée 4° pistolet / 3° fusil / 8° pompe / 6° précision, retour en 0,12 s) multiplié par 2 pour une arme longue tenue à une main ; balancement 0,8° (arme longue à une main) contre 0,15° sinon.
  - `WeaponFiring` : chez le propriétaire, `FireControl.Tick` avec la gâchette de `FiringHand` → effets locaux immédiats + `[Rpc(SendTo.Server)] FireRpc(Vector3 origin, Vector3 dir, WeaponId id, uint shotSeq)` ; l'hôte vérifie munitions et cadence (intervalle ≥ 0,8 × 60/RPM), lance `Pellets` rayons (dispersion `SpreadDeg`, aléa seedé par `shotSeq`), appelle `Target.ApplyHit` (Task 9) sur l'interface `IShootable { void ApplyHit(float damage, Vector3 point, ulong shooter); }`, met à jour `AmmoNet`, puis `[Rpc(SendTo.ClientsAndHost)] ShotFxRpc(...)` ignoré par le tireur. B → `ReloadRpc`, A → `FireControl.CycleMode` écrit dans `LoadoutNet`. Changer d'arme annule le rechargement.

- [ ] **Step 1 : tests PlayMode** — `Host_Fire_HitsShootable` (cible `IShootable` factice à 10 m dans l'axe, FireRpc → ApplyHit reçu une fois, dégâts 30 pour le Rifle) ; `Server_RejectsTooFastFire` (2 FireRpc à 10 ms d'intervalle pour le Sniper → 1 seul tir compté) ; `Server_RejectsFireWithoutAmmo` ; `Shotgun_Fires8Pellets`.
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter ; générer les prefabs d'armes (`PrefabBuilder.BuildAll`). Tant que les panneaux n'existent pas (Task 11), une touche de debug clavier `1-4` équipe une arme dans `WeaponRig`, retirée en Task 11.
- [ ] **Step 4 :** lancer EditMode + PlayMode, attendu PASS.
- [ ] **Step 5 : point casque (utilisateur)** — prise à une main, deuxième main sur le canon seulement quand elle le touche vraiment (rien si elle presse dans le vide), changement de main complet par le geste, recul plus fort à une main, tir.
- [ ] **Step 6 :** commit `feat: armes en main, deux mains, recul, tir validé par l'hôte`.

### Task 9 : Stand de tir, cibles, score

**Files :** Create `Runtime/Range/Target.cs`, `MovingTarget.cs`, `Scoreboard.cs`, `ResetButton.cs` ; ajout dans `Editor/SceneBuilder.cs` · Test `Tests/PlayMode/RangeTests.cs`

**Interfaces :**
- Consumes : `IShootable` (Task 8).
- Produces : `Target : NetworkBehaviour, IShootable` (`NetworkVariable<bool> Down`, points par distance : 10 m → 1, 25 → 2, 50 → 3, 100 → 5, 200 → 10 ; se relève après 3 s) ; `MovingTarget` (va-et-vient ±4 m à 3 m/s, piloté par l'hôte) ; `Scoreboard` (`NetworkVariable<int> Score, Hits`) ; `ResetButton` (bouton physique poussé par une main → relève toutes les cibles et remet le score à 0, exécuté par l'hôte).
- Scène : 5 couloirs de 3 m, ligne de tir à z = 0, cibles fixes à 10, 25, 50, 100, 200 m, cibles mobiles à 25 et 50 m, tableau de score et bouton reset sur l'établi, joueur au couloir central.

- [ ] **Step 1 : tests** — `Hit_AddsDistancePoints` (cible 100 m touchée → Score 5, Hits 1) ; `DownTarget_IgnoresHits` ; `Target_RaisesAfter3s` ; `Reset_ClearsScoreAndRaises`.
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter, régénérer la scène.
- [ ] **Step 4 :** lancer, attendu PASS.
- [ ] **Step 5 :** commit `feat: stand de tir, cibles et score`.

### Task 10 : Rendu des viseurs — mires, point rouge, holo, lunettes

**Files :** Create `Shaders/ReflexSight.shader`, `Shaders/ScopeLens.shader`, `Runtime/Sights/OpticView.cs`, `Runtime/Sights/ScopeCamera.cs` ; prefabs d'optiques dans `Editor/PrefabBuilder.cs`

**Interfaces :**
- Consumes : `EyeBox`, `ScopeOptics`, `Optic`.
- Produces : `OpticView` (sur chaque prefab d'optique) : `Optic Type`, `Transform LensCenter` (axe = forward), `float LensRadius` ; `ScopeCamera` (une seule instance locale) : `void Bind(OpticView scope)` / `Unbind()`.
- **Point rouge / holo** (`ReflexSight.shader`, URP, Single Pass Instanced) : sur la vitre, pour chaque fragment, direction œil→fragment (`_WorldSpaceCameraPos`, donc par œil) ; le réticule est visible là où l'angle avec l'axe du viseur est < rayon angulaire : point rouge 0,1°, holo = anneau 1,08° + point central 0,1°. Le réticule reste sur la cible quand la tête bouge.
- **Lunette** (`ScopeCamera` + `ScopeLens.shader`) : caméra de lunette sur `LensCenter`, champ = `CameraFovDeg(LensRadius, distance œil-lentille, grossissement)`, rendu dans une texture 1024² (×8) ou 768² (×4), désactivée si aucune lunette n'est montée sur l'arme en main ou si l'œil est à plus de 0,3 m de la lentille. Le shader de lentille calcule par œil le décalage latéral (`EyeBox.LateralOffset` reproduit en HLSL) : décale l'image et le réticule, et applique une ombre en anneau dont le rayon intérieur diminue avec l'écart (noir complet à `Radius`).
- **Mires** : géométrie sur `WeaponView.IronSights`, rabattues quand une optique est montée.

- [ ] **Step 1 :** implémenter shaders, `OpticView`, `ScopeCamera` ; générer les prefabs d'optiques ; monter les optiques par défaut (Task 5) sur les armes.
- [ ] **Step 2 :** lancer EditMode + PlayMode (non-régression), attendu PASS ; vérifier dans `Temp/exec.log` que les shaders compilent sans erreur.
- [ ] **Step 3 : point casque (utilisateur)** — lunette ×8 : zoom seulement dans la lentille, ombre qui apparaît en décalant l'œil, réticule qui se décale ; point rouge qui reste sur la cible en bougeant la tête ; mesure des i/s (Frame Timing / OVR Metrics) ≥ 72 avec la lunette active.
- [ ] **Step 4 :** commit `feat: rendu des viseurs et lunettes réalistes`.

### Task 11 : Inventaires en main — viseurs sur rail (Y) et armes (X)

**Files :** Create `Runtime/UI/HoloPanel.cs`, `OpticInventoryPanel.cs`, `WeaponInventoryPanel.cs`, `Runtime/Sights/RailMount.cs`, `Shaders/Holo.shader` · Test `Tests/PlayMode/PanelTests.cs`

**Interfaces :**
- Consumes : `PlayerInputs`, `PlayerLoadout` (Inventory, Optics, Grip), `RailMath`, `WeaponView.RailStart/RailEnd`, `OpticView`.
- Produces : `HoloPanel` (panneau holographique local à 0,25 m devant la main gauche, orienté vers la tête, emplacements attrapables au grip) ; `OpticInventoryPanel` (Y ouvre/ferme ; optiques rangées, incompatibles grisées et non attrapables) ; `WeaponInventoryPanel` (X ouvre/ferme ; armes rangées ; attraper une arme → `Inventory.TryTake` puis `Grip.ForceGrip` sur cette main) ; `RailMount` (une main libre ou la main du canon attrape l'optique montée et l'éloigne de plus de `SnapDistance` → `Optics.Detach` ; une optique tenue près du rail affiche un fantôme à la position `TrySnap`, glisse le long du rail, lâchée → `TryAttach` ; lâchée hors rail → retour inventaire). Toute modification passe par `LoadoutNet`.
- Retirer la touche de debug `1-4` de la Task 8.

- [ ] **Step 1 : tests PlayMode (entrées simulées)** — `X_Grab_EquipsAndStowsPrevious` ; `Y_Panel_IncompatibleNotGrabbable` (Pistol en main : Scope8x non attrapable) ; `DetachThenDropInAir_ReturnsToInventory` ; `AttachViaRail_UpdatesLoadoutNet` (position transmise au réseau).
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** lancer EditMode + PlayMode, attendu PASS.
- [ ] **Step 5 : point casque (utilisateur)** — retirer la lunette du fusil à la main, ouvrir Y, prendre le point rouge, le glisser sur le rail, régler sa position ; X pour passer au fusil de précision et revenir ; l'arme retrouve son viseur et ses munitions.
- [ ] **Step 6 :** commit `feat: inventaires de viseurs (rail) et d'armes`.

### Task 12 : HUD — réticule, casque Tony Stark, hologramme de munitions

**Files :** Create `Runtime/UI/ReticleHud.cs`, `HelmetHud.cs`, `AmmoHologram.cs` · Test `Tests/EditMode/HudLogicTests.cs`

**Interfaces :**
- Consumes : `EyeBox` (œil directeur via `PlayerPrefs vrfps.dominantEye`), `PlayerLoadout`, `Scoreboard`, `GripModel.AmmoHoloHand`, `PlayerInputs.TriggerHeld`.
- Produces :
  - `static class HudFade { const float FadeSeconds = 0.15f; static float Step(float current, bool visible, float dt); }` (dans Runtime, testable sans scène).
  - `ReticleHud` : visible si `EyeBox.Alignment ≥ HudThreshold` pour l'optique montée (rien pour les mires) ; dessiné dans la lentille ou sur la vitre, en périphérie (anneau extérieur au-delà de 60 % du rayon) ; contenu : munitions (chargeur / réserve), nom de l'arme, optique + grossissement, mode de tir, distance de la cible visée (rayon depuis la bouche, en m).
  - `HelmetHud` : visière courbe à 1,2 m, suit la tête avec un lissage de 0,08 s ; éléments à ±25° horizontal / −15° vertical (jamais dans les 15° centraux) ; contenu : arme + munitions, optique, mode de tir, score / touches, indicateur réseau (hôte, nombre de joueurs) ; opacité = 1 − opacité du `ReticleHud`.
  - `AmmoHologram` : tant que la gâchette de `AmmoHoloHand` est pressée, hologramme au-dessus de l'arme (chargeur, réserve, mode de tir).

- [ ] **Step 1 : tests** — `Fade_ReachesOneIn015s` ; `Fade_ReachesZeroIn015s` ; `Fade_ClampsBetween0And1`.
- [ ] **Step 2 :** lancer, attendu FAIL.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** lancer EditMode + PlayMode, attendu PASS.
- [ ] **Step 5 : point casque (utilisateur)** — le HUD du réticule apparaît quand l'œil est bien placé et la visière s'efface ; la visière ne gêne jamais le centre ; gâchette de la main du canon → hologramme des balles ; A change le mode de tir et l'affichage suit.
- [ ] **Step 6 :** commit `feat: HUD réticule, visière et hologramme de munitions`.

### Task 13 : Validation finale à deux joueurs et performance

**Files :** Create `README.md` (lancement, commandes, test multi)

- [ ] **Step 1 :** lancer EditMode + PlayMode complets, attendu `failed="0"`.
- [ ] **Step 2 : point casque (utilisateur)** — séance complète de 10 min : 4 armes, tous les viseurs, changements de main, rechargements, toutes les distances ; i/s ≥ 72 en permanence (lunette ×8 comprise).
- [ ] **Step 3 :** Multiplayer Play Mode avec un joueur virtuel : il voit l'arme, le viseur, les mains et les tirs de l'hôte ; les cibles tombent chez les deux.
- [ ] **Step 4 :** README (commandes, test multi, lancement batch) ; commit `docs: README du prototype`.
