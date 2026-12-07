# Étape 6 — Menu des réglages sur le bouton ≡ : plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un menu flottant, ouvert par ≡ (manette gauche) et touché du doigt, règle les paramètres partagés de la partie. Seul l'hôte peut les changer ; les autres les voient en lecture seule.

**Architecture :**
- **Règles en Core**, en C# pur testé en EditMode : `SettingId`, `SessionValues` (valeurs fixes, sans tableau), `SessionRules` (bornes, défauts, pas, libellés) et `TabletMenuModel` (pages, lignes, boutons).
- **`SessionSettings`** : un objet réseau de scène. Il publie un `SessionSettingsNet` écrit par l'hôte seul, et applique l'heure (`TimeOfDay`) et la durée des douilles (`FxManager`).
- **`MenuTablet`** : un écran construit par code (quads + TextMeshPro, comme `RadialMenu`), placé dans le monde à l'ouverture, touché par le bout du doigt d'une main libre.
- **Hors de cette étape :** le laser depuis le canon et les tablettes de poste sont l'étape 7 (utilisateur-65). Elle réutilise `MenuTablet.TryPressAt`.

**Tech Stack :** Unity 6000.4.10f1, URP, OpenXR, NGO 2.14, XRI 3.7, TextMeshPro, NUnit (EditMode + PlayMode NetcodeIntegrationTest).

**Spec :**
- `docs/superpowers/specs/2026-12-07-tablette-menu-rateliers-design.md`, §2 (« Bouton ≡ », « Contenu »), §3.2 (réglages) et §4 (autorité).
- `docs/superpowers/specs/2026-12-07-synthese-ajouts.md`, §1 étape 6 et questions 6, 11 et 12 bis. Les réponses validées de la synthèse priment sur le dossier.

## Global Constraints

- Changer un réglage = **hôte seul** (synthèse Q6). Un invité voit le menu, mais ses boutons « − / + » sont grisés, avec le bandeau « Réglages : hôte seulement ».
- ≡ = `<XRController>{LeftHand}/{MenuButton}`. Le menu marche partout, même sans tablette au stand.
- Tablette flottante :
  - posée à **0,45 m** devant la tête, cap horizontal seulement, face au joueur ;
  - fixe dans le monde ;
  - refermée par ≡ ou quand la tête s'en éloigne de plus de **1,5 m**.
- Réglages pas encore actifs : **affichés grisés, avec « bientôt »**.
- Une seule pression par appui (front montant). La main qui tient une arme ou une douille ne touche pas la tablette.
- Défauts validés :
  - mode **Réel** ;
  - dotation : **2** chargeurs de pistolet, **3** de fusil, **3** de précision, **8** cartouches ;
  - chargeurs au sol : **restent** ;
  - douilles : **45 s** ;
  - heure : `SunMath.Default` (Afternoon) ;
  - exemplaires par modèle : **2** (de 1 à 5) ;
  - viseurs détachés : **4** (de 1 à 8).
- Le plafond de chargeurs au sol (12 par joueur, `AmmoSettings.MaxDroppedPerPlayer`) n'est **pas** un réglage : c'est la synthèse 12 bis qui fait foi, pas le dossier (5 à 50).
- Pas de sauvegarde des réglages entre deux parties (non demandé).
- Fichiers CRLF : garder la fin de ligne de chaque fichier. Après BuildAll, annuler les fichiers parasites listés dans le ledger de l'étape 1.

## Review Focus

1. **Un invité qui touche « + »** : rien ne part vers l'hôte. Et un `RequestChangeRpc` forgé par un invité est refusé côté hôte (contrôle de l'expéditeur).
2. **Valeur hors bornes** (RPC forgé, ou flux corrompu) : bornée par `SessionRules.Clamp`, côté hôte comme à la lecture.
3. **Doigt posé sur la tablette pendant plusieurs images** : une seule pression. Ressortir de 3 cm puis revenir en donne une seconde.
4. **Main qui tient une arme et frôle la tablette** : aucune pression. Lâcher l'arme rend le doigt actif.
5. **Joueur qui rejoint après des changements** : il voit les valeurs courantes, l'heure appliquée comprise, sans attendre un nouveau changement.

---

### Task 1 : Règles des réglages (Core)

**Files :**
- Create : `Assets/VRFPS/Core/SessionRules.cs` (contient `SettingId`, `SessionValues`, `SessionRules`)
- Test : `Assets/VRFPS/Tests/EditMode/SessionRulesTests.cs`

**Interfaces :**
- Produces :
  - `enum SettingId : byte { Time, Casings, Mode, PistolMags, RifleMags, SniperMags, Shells, DroppedMags, DroppedDelay, CopiesPerModel, DetachedOptics, Bots, Map }`
  - `struct SessionValues : IEquatable<SessionValues>` : un champ `byte` par réglage ; `static SessionValues Defaults` ; `int Get(SettingId)` ; `SessionValues With(SettingId, int)` (borne la valeur).
  - `static class SessionRules` :
    - `int Min(SettingId)`, `int Max(SettingId)`, `int Default(SettingId)` ;
    - `bool Cycles(SettingId)` : vrai pour les listes Time, Casings, Mode, DroppedMags, DroppedDelay, Bots et Map ; faux pour les nombres ;
    - `int Clamp(SettingId, int)` et `int Step(SettingId, int value, int delta)` ;
    - `bool IsActive(SettingId)` ;
    - `string Label(SettingId)` et `string Format(SettingId, int)` ;
    - `float CasingLifeSeconds(int casingsValue)`.
- Valeurs fixées par le spec :

| Réglage | Valeurs (Format) | Défaut | Actif à la fin de l'étape 6 |
|---|---|---|---|
| Time | `DayPreset` : Aube, Midi, Après-midi, Crépuscule, Nuit de lune, Nuit noire | Après-midi | oui |
| Casings | Tout de suite, 10 s, 45 s, 2 min, Toujours | 45 s | oui |
| Mode | Réel, Créatif | Réel | tâche 5 |
| PistolMags / RifleMags / SniperMags | 0 à 5 (`AmmoSettings.MaxMagsPerType`) | 2 / 3 / 3 | tâche 5 |
| Shells | 0 à 16 | 8 | tâche 5 |
| DroppedMags | Restent, Disparaissent, Disparaissent après délai | Restent | tâche 5 |
| DroppedDelay | 10 s, 30 s, 60 s, 2 min | 60 s | tâche 5 |
| CopiesPerModel | 1 à 5 | 2 | non (étape 9) |
| DetachedOptics | 1 à 8 | 4 | non (étape 11) |
| Bots | Non, Oui | Non | non |
| Map | Stand extérieur | Stand extérieur | non |

- [ ] **Step 1 : Écrire les tests qui échouent**

Tests (EditMode, `SessionRulesTests`) :
- `Defaults_MatchValidatedValues` : `SessionValues.Defaults.Get(...)` vaut Afternoon, l'index de 45 s, Real, 2, 3, 3, 8, Stay, l'index de 60 s, 2 et 4.
- `Step_Numbers_Clamp` : `Step(PistolMags, 5, +1) == 5`, `Step(PistolMags, 0, -1) == 0` et `Step(CopiesPerModel, 1, -1) == 1`.
- `Step_Lists_Cycle` : `Step(Time, (int)DayPreset.DarkNight, +1) == (int)DayPreset.Dawn` et `Step(Mode, 0, -1) == 1`.
- `With_ClampsOutOfRange` : `Defaults.With(Shells, 200).Get(Shells) == 16` et `With(Time, 99)` donne une valeur entre `Min` et `Max`.
- `CasingLife_PerChoice` : 1,5 / 10 / 45 / 120 / `float.PositiveInfinity`.
- `Inactive_AreFlagged` : `IsActive(Time)` et `IsActive(Casings)` sont vrais ; `IsActive(CopiesPerModel)` et `IsActive(Bots)` sont faux.
- `Format_French` : `Format(Casings, 2) == "45 s"` et `Format(Mode, 0) == "Réel"`.
- `Equality_ByValue` : `Defaults.With(Shells, 9) != Defaults` et `Defaults.With(Shells, 8) == Defaults`.

- [ ] **Step 2 : Lancer les tests : ils échouent**

Run : `tools/run-tests.sh EditMode SessionRulesTests > .superpowers/logs/em.txt; head -1 .superpowers/logs/em.txt`
Expected : échec de compilation (types absents).

- [ ] **Step 3 : Implémenter `SessionRules.cs`**

- « Tout de suite » vaut 1,5 s : la douille reste visible le temps d'être éjectée et attrapée (étape 15).
- Les munitions sont `IsActive == false` jusqu'à la tâche 5. C'est un `switch`, que la tâche 5 modifie.

- [ ] **Step 4 : Lancer les tests : ils passent**

Même commande. Expected : `result="Passed"`.

- [ ] **Step 5 : Commit**

```bash
git add Assets/VRFPS/Core/SessionRules.cs* Assets/VRFPS/Tests/EditMode/SessionRulesTests.cs*
git commit -m "feat(menu): règles des réglages de partie (Core)"
```

---

### Task 2 : Modèle du menu (Core)

**Files :**
- Create : `Assets/VRFPS/Core/TabletMenuModel.cs`
- Test : `Assets/VRFPS/Tests/EditMode/TabletMenuModelTests.cs`

**Interfaces :**
- Consumes : `SettingId`, `SessionValues` et `SessionRules` (Task 1).
- Produces :
  - `enum MenuPage : byte { Partie, Munitions, Objets }`
  - `enum TabletButtonKind : byte { Tab, Minus, Plus, Close }`
  - `readonly struct TabletButton { Kind; Index }` : `Index` = page pour Tab, rang de la ligne pour Minus et Plus.
  - `readonly struct MenuRow { SettingId Id; string Label; string Value; bool Editable; string Hint }`
  - `sealed class TabletMenuModel` :
    - `TabletMenuModel(bool canEdit)` ; `bool CanEdit { get; set; }` ; `MenuPage Page` ;
    - `static IReadOnlyList<SettingId> RowsOf(MenuPage)` ; `IReadOnlyList<MenuRow> Rows(SessionValues)` ;
    - `bool Press(TabletButton b, SessionValues v, out SettingId id, out int value)` : vrai seulement pour une demande de changement ;
    - `bool CloseRequested { get; }` : passe à vrai après Close.
- Pages :
  - Partie = Mode, Time, Bots, Map ;
  - Munitions = PistolMags, RifleMags, SniperMags, Shells, DroppedMags, DroppedDelay ;
  - Objets = Casings, CopiesPerModel, DetachedOptics.
- Hint :
  - `"bientôt"` si le réglage n'est pas actif ;
  - sinon `"hôte seulement"` si `!CanEdit` ;
  - sinon `""`.
- `Editable = IsActive && CanEdit`.

- [ ] **Step 1 : Écrire les tests qui échouent**

- `Tab_ChangesPage_NoRequest` : `Press(Tab 1)` renvoie faux et `Page == Munitions`.
- `Plus_OnEditableRow_RequestsNextValue` : page Partie, ligne Time, `Press(Plus, rang de Time)` renvoie vrai, avec `id == Time` et `value == Step(Time, v, +1)`.
- `Guest_CannotRequest` : avec `canEdit:false`, `Press(Plus …)` renvoie faux et Hint vaut `"hôte seulement"`.
- `Inactive_Row_GreyedSoon` : la ligne Bots a `Editable == false` et `Hint == "bientôt"`, et `Press` dessus renvoie faux.
- `Rows_ShowFormattedValues` : sur la page Objets, la ligne Casings vaut `"45 s"`.
- `OutOfRangeRowIndex_Ignored` : `Press(Plus, 99)` renvoie faux, sans exception.
- `Close_SetsCloseRequested`.

- [ ] **Step 2 : Lancer les tests : ils échouent**

Run : `tools/run-tests.sh EditMode TabletMenuModelTests > .superpowers/logs/em.txt; head -1 .superpowers/logs/em.txt`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter `TabletMenuModel.cs`**

- [ ] **Step 4 : Lancer les tests : ils passent**

Expected : `result="Passed"`.

- [ ] **Step 5 : Commit** : `feat(menu): modèle des pages et boutons du menu (Core)`

---

### Task 3 : Réglages partagés en réseau, heure et douilles branchées

**Files :**
- Modify : `Assets/VRFPS/Runtime/Net/NetStates.cs` (+ `SessionSettingsNet`)
- Create : `Assets/VRFPS/Runtime/Session/SessionSettings.cs`
- Modify : `Assets/VRFPS/Runtime/Fx/FxManager.cs:619` (durée lue dans les réglages)
- Modify : `Assets/VRFPS/Editor/SceneBuilder.cs` (`BuildSessionSettings`, appelé dans `BuildRange` avant `BuildNetwork`)
- Test : `Assets/VRFPS/Tests/PlayMode/SessionSettingsTests.cs` (hôte + 1 client, `UseFreePort` comme les autres classes NetcodeIntegrationTest)

**Interfaces :**
- Consumes : `SessionValues` et `SessionRules` (Task 1).
- Produces :
  - `struct SessionSettingsNet : INetworkSerializable, IEquatable<SessionSettingsNet>`. Il enveloppe `SessionValues Values` et sérialise un `byte` par réglage, dans l'ordre de `SettingId`. À la lecture, chaque valeur est bornée par `SessionRules.Clamp`.
  - `class SessionSettings : NetworkBehaviour` :
    - `static SessionSettings Current` ; `NetworkVariable<SessionSettingsNet> Net` (écriture : serveur) ;
    - `SessionValues Values` (`Net.Value.Values` une fois apparu, `SessionValues.Defaults` avant) ;
    - `static SessionValues CurrentValues` (`Current ? Current.Values : Defaults`) ;
    - `void Request(SettingId id, int value)` : chez l'hôte, applique directement ; chez un invité, ne fait rien (le menu ne l'appelle pas) ;
    - `[Rpc(SendTo.Server)] void RequestChangeRpc(byte id, int value, RpcParams rpc = default)` : refuse si `rpc.Receive.SenderClientId != NetworkManager.ServerClientId` ;
    - `event Action<SessionValues> Changed`.
  - `static float SessionSettings.CasingLife` = `SessionRules.CasingLifeSeconds(CurrentValues.Get(Casings))`.
- Heure :
  - à l'apparition chez l'hôte, `Time` reprend `TimeOfDay.Current.Preset` (le préréglage choisi dans l'inspecteur reste le point de départ) ;
  - à chaque changement chez l'hôte, il écrit `TimeOfDay.Current.Preset`. `TimeOfDay` publie déjà sa propre variable aux invités : on ne la double pas.

- [ ] **Step 1 : Écrire les tests qui échouent**

- `Host_Change_ReachesClient` : l'hôte appelle `Request(Casings, 4)`, puis on attend que la valeur chez le client soit 4.
- `Client_ForgedRpc_Refused` : un appel de `RequestChangeRpc` côté client, par réflexion, laisse la valeur inchangée chez l'hôte. Réutiliser l'aide `InvokeRpc` de `TwoPlayerTests`, en la déplaçant dans `TestNetwork.cs` si besoin.
- `Host_TimeChange_AppliesToTimeOfDay` : avec un `TimeOfDay` présent dans la scène de test, `Request(Time, (int)DayPreset.Noon)` donne `Applied == Noon`, chez l'hôte comme chez le client.
- `LateJoiner_SeesCurrentValues` : l'hôte change Shells, puis un 2ᵉ client se connecte et lit la bonne valeur.
- `Serialization_ClampsCorruptValues` : un aller-retour `FastBufferWriter` → `FastBufferReader` d'une valeur hors bornes (écrite à la main) revient bornée.
- `FxManager_UsesSessionCasingLife` : avec Casings = « Tout de suite », une douille éjectée est rendue au pool après 1,5 s plus une marge (adapter le test des douilles existant dans `FxTests`).

- [ ] **Step 2 : Lancer les tests : ils échouent**

Run : `tools/run-tests.sh PlayMode SessionSettingsTests > .superpowers/logs/pm.txt; head -1 .superpowers/logs/pm.txt`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter `SessionSettingsNet`, `SessionSettings`, le branchement dans FxManager et `BuildSessionSettings`**

`FxRules.CasingLife` reste la valeur par défaut, utilisée hors réseau et dans les tests sans réglages.

- [ ] **Step 4 : Lancer BuildAll, annuler le bruit, puis les deux suites complètes**

Expected : EditMode et PlayMode `result="Passed"`, avec 6 tests PlayMode de plus qu'avant.

- [ ] **Step 5 : Commit** : `feat(menu): réglages partagés en réseau (hôte seul), heure et douilles branchées`

---

### Task 4 : Bouton ≡ et tablette flottante touchée du doigt

**Files :**
- Modify : `Assets/VRFPS/Runtime/Player/PlayerInputs.cs` (+ `event Action MenuPressed`, liaison `{MenuButton}` gauche ; ajouter l'action à `ForEach`)
- Create : `Assets/VRFPS/Runtime/UI/MenuTablet.cs`
- Create : `Assets/VRFPS/Runtime/Player/MenuHands.cs` (composant du joueur local : ≡, doigts)
- Modify : `Assets/VRFPS/Editor/PlayerPrefabFactory.cs` (ajoute `MenuHands`), puis régénérer le prefab
- Modify : `Assets/VRFPS/Editor/VisualPreview.cs` (+ `CaptureMenuTablet`)
- Test : `Assets/VRFPS/Tests/PlayMode/MenuTabletTests.cs`

**Interfaces :**
- Consumes :
  - `TabletMenuModel` et `TabletButton` (Task 2) ;
  - `SessionSettings.Current`, `Request` et `Changed` (Task 3) ;
  - `PlayerLoadout.Grip.Value.Holds(HandSide)` ;
  - `CasingHands`, pour savoir si la main tient une douille (lire son API actuelle).
- Produces (l'étape 7 réutilise `TryPressAt` pour le laser et la tablette de poste) :
  - `class MenuTablet : MonoBehaviour` :
    - `static MenuTablet Create(string name)` ;
    - `void OpenAt(Pose pose)`, `void Close()`, `bool IsOpen` ;
    - `TabletMenuModel Model` ;
    - `bool TryHit(Vector3 world, out TabletButton b, out float depth)` : `depth` = distance signée au plan de l'écran ;
    - `bool TryPressAt(Vector3 world)` : appuie sur le bouton sous ce point, joue le clic (ou le refus si la ligne est grisée), envoie la demande et rafraîchit l'écran.
  - `const float MenuTablet.Width = 0.36f, Height = 0.24f`.
  - `class MenuHands : NetworkBehaviour` (propriétaire seulement) :
    - `const float OpenDistance = 0.45f, AutoCloseDistance = 1.5f, PokeDepth = 0.015f, ReleaseDepth = 0.03f` ;
    - `Vector3 FingerTip(HandSide)` : paume + 9 cm vers l'avant de la main ; constante `FingerTipOffset`, à régler au casque ;
    - `MenuTablet Tablet`.

- [ ] **Step 1 : Écrire les tests qui échouent**

- `Menu_OpensInFrontOfHead` : appeler l'ouverture comme ≡ le fait (méthode `Toggle()` de MenuHands). La tablette doit être à 0,45 m de la tête, à ±1 cm, à la hauteur de la tête, tournée vers elle. Elle ne bouge pas quand la tête tourne ensuite.
- `Menu_ClosesWhenWalkingAway` : la tête se déplace de 1,6 m, et `IsOpen` passe à faux.
- `Poke_Plus_ChangesSettingOnHost` : sur la page Objets, le bout du doigt de la main droite libre sur « + » de Casings passe la valeur de 45 s à 2 min.
- `Poke_HeldFinger_PressesOnce` : le doigt reste 30 images dans la zone, ce qui fait une seule pression. Il sort à 4 cm puis revient, ce qui en fait une seconde.
- `Poke_HandHoldingWeapon_Ignored` : avec une arme dans la main droite (`Equip`), le doigt sur « + » ne change rien.
- `Guest_Poke_SendsNothing` : chez le client, toucher « + » laisse la valeur inchangée chez l'hôte, et la ligne affiche « hôte seulement ».
- `Menu_RefreshesOnRemoteChange` : l'hôte change Time pendant que le menu du client est ouvert, et le texte de la ligne se met à jour chez le client.

- [ ] **Step 2 : Lancer les tests : ils échouent**

Run : `tools/run-tests.sh PlayMode MenuTabletTests > .superpowers/logs/pm.txt; head -1 .superpowers/logs/pm.txt`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter**

- Écran construit comme `RadialMenu` : quads, `TextMeshPro`, matériau non éclairé et `NightDimmer` pour la nuit. Pas d'EventSystem.
- Disposition : 3 onglets en haut, jusqu'à 6 lignes « libellé — valeur — [−] [+] », bandeau d'aide en bas et bouton ✕.
- Le bord de chaque bouton s'éclaire quand un doigt est à moins de 3 cm.

- [ ] **Step 4 : Lancer les tests : ils passent, puis BuildAll, l'annulation du bruit et les deux suites complètes**

Expected : tout `result="Passed"`.

- [ ] **Step 5 : Capture**

Lancer `VisualPreview.CaptureMenuTablet` (jour et nuit), puis regarder `.superpowers/shots/menu_tablet_*.png`. Les textes doivent être lisibles, l'écran sans débordement et les lignes grisées clairement distinctes.

- [ ] **Step 6 : Commit** : `feat(menu): bouton ≡ et tablette flottante touchée du doigt`

---

### Task 5 : Réglages des munitions branchés (après la fusion de feat/munitions E2)

**Préalable :** feat/munitions (E1-E2) est fusionnée dans feat/proto-vr. Avant de commencer, demander à utilisateur-a5 l'interface finale des réglages côté hôte (aujourd'hui `PlayerMagazines.DefaultSettings`, de type `AmmoSettings`) et le moment où chaque réglage prend effet.

**Files :**
- Modify : `Assets/VRFPS/Core/SessionRules.cs` (`IsActive` vrai pour Mode, *Mags, Shells, DroppedMags et DroppedDelay)
- Modify : `Assets/VRFPS/Runtime/Session/SessionSettings.cs` (+ `AmmoSettings ToAmmo()` ; chez l'hôte, à l'apparition puis à chaque changement, il écrit `PlayerMagazines.DefaultSettings`, ou ce qui le remplacera)
- Supprime : les champs d'inspecteur d'`AmmoSettings` devenus inutiles, s'il en reste ailleurs
- Test : `SessionRulesTests`, `SessionSettingsTests`

**Interfaces :**
- Consumes : `AmmoSettings` (Mode, PistolMags, RifleMags, SniperMags, StartShells, DroppedMags, DroppedVanishSeconds).
- Produces : `AmmoSettings SessionSettings.ToAmmo()`.
- Correspondance : `DroppedDelay` index → 10, 30, 60 ou 120 s.
- Prise d'effet (règle par défaut, à confirmer avec utilisateur-a5 avant le code) :
  - la dotation s'applique à la prochaine dotation, c'est-à-dire à l'arrivée d'un joueur ou à un remplissage du plastron ;
  - Mode et DroppedMags s'appliquent tout de suite.

- [ ] **Step 1 : Tests qui échouent**

- `Ammo_Rows_Active` : `IsActive(Mode)` est vrai.
- `ToAmmo_MapsEveryField` : chaque champ suit la valeur du réglage, et DroppedDelay 3 donne 120 s.
- `Host_ModeChange_ReachesServerLedger` : passer en Créatif chez l'hôte donne le mode Créatif dans les réglages utilisés par l'hôte.

- [ ] **Step 2 : Ils échouent** (Run : `tools/run-tests.sh EditMode SessionRulesTests` puis `PlayMode SessionSettingsTests`)

- [ ] **Step 3 : Implémenter**

- [ ] **Step 4 : BuildAll, annulation du bruit, puis les deux suites complètes. Expected : `result="Passed"`.**

- [ ] **Step 5 : Commit** : `feat(menu): réglages des munitions dans le menu`

---

## Essai au casque (après la tâche 4, puis après la tâche 5)

- ≡ ouvre la tablette devant soi, et ≡ la referme. S'éloigner de 2 m la referme aussi.
- Du doigt de la main libre : changer d'onglet, passer l'heure à « Nuit de lune », passer les douilles à « Tout de suite », puis à « Toujours ».
- Une arme en main : le doigt de cette main n'appuie plus, celui de l'autre main oui.
- Avec un 2ᵉ joueur : il voit les mêmes valeurs, et ses boutons sont grisés avec « hôte seulement ».
- Vérifier que ≡ réagit bien sous SteamVR / Link. Sinon, prévoir une liaison de secours (risque noté dans le dossier §7).
