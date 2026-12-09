# Étape 11 — Viseurs physiques : plan

Date : 2026-12-07 · Branche : `feat/viseurs-physiques` (depuis 528af43)
Sources : `specs/2026-12-07-synthese-ajouts.md` (étape 11 ; questions 9, 10 ; tableau « Limite de 4 viseurs »),
`specs/2026-12-07-viseurs-avatar-heure-design.md` §1b, `specs/2026-12-07-tablette-menu-rateliers-design.md`
(réglage « Viseurs détachés max », coin équipement), `plans/2026-12-07-etape1-numeros-objets.md`, commit b19b87a.

**But :**
- chaque viseur est un objet numéroté (`ItemId`, créateur `Owner`), avec ses propres réglages ;
- arraché du rail puis lâché, il **tombe** et se **ramasse** à la main ;
- au plus **4 viseurs au sol par joueur** : au 5ᵉ, le plus ancien disparaît ;
- plus tard, un **présentoir** dans le coin équipement de l'étape 9.

Les six types (point rouge, holo, ×4, ×8, vision nocturne, thermique) suivent le **même système**.

**Règles fixées par la synthèse :**
- les viseurs restent **personnels** : seul leur propriétaire les ramasse, ils ne changent jamais de main (question 9) ;
- tout ce qui est monté sur une arme part avec elle (râtelier, arme ramassée par un autre) ;
- la roue Y ne reste qu'en créatif **une fois le présentoir en place** (question 10).

**Découpage :**
- **Partie A** (tâches 1 à 4) : numéros, viseur qui tombe et se ramasse, limite. Elle ne dépend de rien.
- **Partie B** (tâche 5) : présentoir. Elle viendra **après l'étape 9** (coin équipement, planifié par utilisateur-24).

## Architecture

- **`Optic` reste le type** (catalogue, prefabs `OpticMount.Prefabs`, `ScopeOptics`, HUD), comme `WeaponId` à l'étape 1.
  L'inventaire, l'état réseau des armes, le viseur au sol et les réglages passent à l'`ItemId` du viseur.
- **`OpticState`** (Core) : `Item`, `Type`, `Look` (réticule + couleur, étape 10), `Palette` (NV / thermique, étape 13).
  Les réglages vivent **dans l'objet** : un viseur remonté après une chute garde son réticule.
  C'est la fin du rangement « par type » de l'étape 10 (`SightSettingsBook`) et de la variable `SightSettingsNet`.
- **`OpticInventory`** (Core) passe par numéro, comme `WeaponInventory`. Un viseur est dans l'un de ces états :
  - `Stored` : rangé, choisi par la roue Y ;
  - `Mounted` : monté sur une arme de l'inventaire ;
  - `Carried` : tenu en main hors du rail ;
  - `Dropped` : au sol, dans `DroppedOptic`.

  `WeaponState.Optic` (type) reste, pour ne pas toucher tous les lecteurs. Il gagne `WeaponState.OpticItem`.
  `OpticInventory` garantit la cohérence des deux.
- **Réseau**, deux voies :
  - viseur monté : il voyage dans le `WeaponSlotNet` de son arme (numéro, type et réglages, 1 octet tassé), donc tout le
    monde voit le bon réticule ;
  - viseur au sol : `DroppedOptic`, un `NetworkObject` créé par l'hôte comme `DroppedWeapon`, qui porte numéro, type,
    propriétaire et réglages.

  Les viseurs rangés et tenus en main restent locaux, comme aujourd'hui.
- **Numéros** :
  - viseurs de départ : `StarterOptic(owner, type) = ItemId.Make(owner, Owner, 16 + (uint)type)`, soit les numéros 17 à 22,
    sans collision avec les armes de départ (1 à 4) ;
  - les objets créés en jeu (armes du râtelier, viseurs du présentoir) prennent leur numéro dans **un seul allocateur
    par joueur**, côté propriétaire, créateur `Owner`, à partir de `ItemSerials.FirstFree = 64`. **Décidé avec utilisateur-24** :
    l'étape 9 (plan ede917b, `feat/ratelier`) crée `Core/ItemSerials.cs` (et le test
    `ItemSerialsTests.FirstFree_AboveStartersAndOptics`, qui couvre les viseurs 17 à 22) ainsi que
    `PlayerLoadout.Ids` (`ItemIdAllocator`, créé chez le propriétaire dans `OnNetworkSpawn`). Le présentoir le réutilise.
    Les chargeurs (utilisateur-a5) utilisent le créateur `Host` : pas de collision.

## Contraintes globales

- Partie A : la roue Y reste comme aujourd'hui pour tous les modes. Sans présentoir, c'est la seule source de viseurs.
- L'inventaire de départ ne change pas : point rouge sur le fusil, holo sur le pompe, ×8 sur le précision ; ×4, vision
  nocturne et thermique rangées.
- Un viseur au sol n'active jamais la caméra de lunette, ni le HUD du viseur. Seul le viseur monté sur l'arme en main le fait.
- Ramassage, lâcher et rappel : seulement par le propriétaire du numéro. L'hôte refuse sans erreur un numéro étranger ou
  périmé, ou un numéro déjà au sol.
- Mêmes règles que les étapes précédentes : TDD, `tools/run-tests.sh`, un commit par tâche, les deux suites vertes après
  chaque tâche, bruit de régénération remis en état, jamais de push.

## Points à surveiller en revue

1. **Doublons** : un même numéro ne peut pas être à la fois au sol et dans l'inventaire (monté ou rangé). Le lâcher
   et le ramassage passent par l'hôte, qui vérifie (tests `DropOptic_Duplicate_Refused`, `PickUp_Foreign_Refused`).
2. **Ordre d'éviction** : au 5ᵉ viseur au sol, c'est le plus ancien **posé** qui disparaît, pas le plus ancien créé.
   Ramasser puis relâcher remet le viseur en fin de file.
3. **Viseur évincé ou tombé hors du monde** :
   - en partie A, il **revient rangé** dans l'inventaire du propriétaire : sans présentoir, sinon on perdrait la vision
     nocturne pour toujours ;
   - en partie B, il **disparaît** (le présentoir est la source).
4. **Arme qui change de main** (étape 9, « arme = dernier porteur ») : son viseur monté part avec elle. Le numéro du viseur
   garde son propriétaire de création. Ramassé au sol plus tard, il reste à celui qui l'a créé.
   La règle exacte arrivera avec l'étape 9 ; la partie A prépare seulement le champ.
5. **Client pas encore publié** : à l'apparition, ses numéros de viseurs sont ceux du joueur 0 jusqu'à sa première
   publication (même cas qu'à l'étape 1). Le viseur monté affiché doit suivre le numéro publié.
6. **Réglages** : appliqués par numéro, chez tous, et le matériau partagé reste intact (même test qu'à l'étape 10).
   Vision nocturne et thermique : la palette suit l'objet.

---

### Tâche 1 : viseurs numérotés (Core)

**Fichiers :** `Core/OpticState.cs` (nouveau), `Core/OpticInventory.cs`, `Core/WeaponState.cs` (+ `OpticItem`),
`Core/SightReticles.cs` : `SightSettingsBook` est retiré une fois remplacé. (`ItemSerials` et l'allocateur viennent de
l'étape 9 ; la partie A n'en a pas besoin.)
Tests : `Tests/EditMode/OpticInventoryTests.cs` (nouveau), `InventoryTests` adaptés.

**Interfaces produites (namespace `VRFPS.Core`) :**
```csharp
public sealed class OpticState { public ItemId Item { get; } public Optic Type { get; } public SightSettings Look; public LensPalette Palette; }
public enum OpticLocation : byte { Stored, Mounted, Carried, Dropped }
public sealed class OpticInventory
{   public static ItemId StarterOptic(ulong owner, Optic type);
    public OpticInventory(ulong owner, WeaponInventory weapons); // départ : viseurs montés par défaut + ×4, NV, thermique rangées
    public IReadOnlyList<ItemId> All { get; }      public OpticState Get(ItemId item);
    public OpticLocation Location(ItemId item);    public ItemId? MountedOn(ItemId optic); // numéro de l'arme
    public IReadOnlyList<ItemId> Stored { get; }   public ItemId? FindStored(Optic type);  // roue Y
    public bool TryAttach(WeaponState weapon, ItemId optic, float railPos);   // depuis Stored ou Carried
    public ItemId? Detach(WeaponState weapon, OpticLocation to);              // vers Stored (roue) ou Carried (main)
    public bool Drop(ItemId optic);       // Carried → Dropped
    public bool PickUp(ItemId optic);     // Dropped → Carried
    public bool Recover(ItemId optic);    // Dropped → Stored (évincé ou perdu, partie A)
    public bool Remove(ItemId optic);     // Dropped → retiré de l'inventaire (partie B)
    public ItemId Add(Optic type, ItemIdAllocator ids, OpticLocation at);     // présentoir (partie B)
}
public static class OpticGroundLimit { public const int Default = 4;
    public static IReadOnlyList<ItemId> Evict(IReadOnlyList<ItemId> droppedOldestFirst, int limit); } // ceux à retirer
```
**Tests :**
- numéros de départ distincts de ceux des armes ;
- montage, démontage, lâcher, ramassage et récupération, avec refus pour un numéro inconnu ou dans le mauvais état ;
- un seul viseur par arme : monter sur une arme déjà équipée renvoie l'ancien dans l'état demandé ;
- incompatibilité refusée ;
- l'éviction garde les 4 plus récents ; limite 1 et 8 ;
- les réglages suivent l'objet après démontage et remontage ;
- `FindStored` renvoie le premier rangé de ce type.

### Tâche 2 : réseau et réglages par numéro

**Fichiers :**
- `Runtime/Net/NetStates.cs` : `WeaponSlotNet` gagne le numéro du viseur et 1 octet de réglages (réticule 3 bits,
  couleur 1 bit, palette 1 bit). **C'est un fichier de utilisateur-52 : à faire quand il est libre.**
- `Runtime/Weapons/PlayerLoadout.cs` : `Optics` construit avec le propriétaire, publication inchangée.
- `Runtime/Sights/SightTuning.cs` : le réglage modifie l'`OpticState` du viseur monté puis publie. L'application lit le
  `WeaponSlotNet` de l'arme en main. `SightSettingsNet` est supprimé.
- `RailMount`, `OpticWheel` : par numéro (`FindStored` pour la roue).

**Tests :**
- EditMode : sérialisation de l'octet tassé, valeurs incohérentes ramenées au défaut ;
- PlayMode : réglage appliqué par numéro sur un hôte seul et vu par l'autre joueur ;
- deux exemplaires du même type (un monté, un rangé) gardent chacun leurs réglages ;
- la palette NV suit l'objet.

### Tâche 3 : le viseur tombe (`DroppedOptic`)

**Fichiers :**
- `Runtime/Sights/DroppedOptic.cs` (nouveau), calqué sur `DroppedWeapon` :
  - Rigidbody léger (0,3 kg), `NetworkRigidbody` avec l'hôte comme autorité ;
  - `NetworkVariable` pour le numéro, le type, le propriétaire et les réglages ;
  - visuel : copie du prefab d'optique (vitre aux réglages de l'objet ; lentille éteinte, jamais reliée à la caméra de
    lunette) ;
  - fondu court à la disparition.
- `Runtime/Sights/OpticDrops.cs` (nouveau, sur le joueur) : demandes à l'hôte (lâcher, ramasser), éviction par
  propriétaire, chute hors du monde (`LostBelowY`). Placé à part pour ne pas grossir `PlayerLoadout`.
- `RailMount.Release` : sans accroche, le viseur tenu tombe avec la vitesse de la main, au lieu de revenir rangé.
- `PlayerPrefabFactory` (+ `OpticDrops`), `SceneBuilder` / `OpticPrefabBuilder` (prefab réseau `DroppedOptic`, inscrit
  dans la liste des prefabs réseau).
- README : « l'éloigner pour le ranger » devient « le lâcher : il tombe ».

**Tests PlayMode :**
- lâché hors du rail, il tombe et reste au sol, vu par l'autre joueur ;
- le 5ᵉ au sol efface le plus ancien posé ;
- tombé sous `LostBelowY`, il revient rangé ;
- demande avec un numéro étranger, en double ou périmé : refusée ;
- une lunette au sol ne relie jamais la caméra ;
- les réglages restent visibles au sol.

### Tâche 4 : ramasser un viseur

**Fichiers :**
- `Runtime/Player/HandInteraction.cs` : **ne pas réécrire la chaîne de priorités.** Elle est déjà une liste ordonnée
  (`Core/GrabChain.cs`, utilisateur-a5, `feat/munitions` 6505ee6, à fusionner avant la tâche 4) :
  - une entrée est un `IHandGrab { bool TryGrab(HandSide, Vector3 palm); bool Release(HandSide, Vector3 velocity); }`
    ou un `HandGrab.Of(tryGrab, release)`, inscrite par `HandInteraction.Register(GrabOrder.X, grab)` ;
  - ordre : mécanismes 100 → **viseur monté `GrabOrder.MountedOptic` = 200** (déjà inscrit) → puits 300 → plastron 400
    → arme tenue 500 → **viseur au sol à soi `GrabOrder.DroppedOptic` = 700** (à inscrire ; 5 cm de la boîte) → arme
    au sol 800 ;
  - au relâchement, la chaîne passe `HandInteraction.PalmVelocity` dans le même ordre : remplacer la lambda de l'entrée
    `MountedOptic` dans `HandInteraction.Awake` pour transmettre la vitesse à `_rail.Release(hand, v)`.
- `RailMount.BeginCarry(hand, ItemId)` : le viseur ramassé est tenu en main. L'accrocher au rail le monte ; le relâcher
  ailleurs le fait retomber.
- Accord de utilisateur-52 pour `HandInteraction` (seulement les deux entrées ci-dessus).

**Tests PlayMode :**
- ramassé puis accroché, il est monté avec ses réglages ;
- ramassé puis relâché, il retombe et passe en fin de file d'éviction ;
- le viseur d'un autre joueur ne se prend pas ;
- un viseur au sol passe après le viseur monté et avant l'arme.

### Tâche 5 (partie B, après l'étape 9) : présentoir du coin équipement

**Fichiers :**
- `Runtime/Range/OpticRack.cs` (nouveau) : un emplacement par type (6), un modèle immobile sur chacun.
  - Prendre un viseur crée un exemplaire neuf (`OpticInventory.Add` avec `PlayerLoadout.Ids`), tenu en main, et l'emplacement
    se regarnit.
  - Reposer un viseur tenu sur le présentoir le **supprime**.
- Mise en place dans le coin équipement de l'étape 9 (SceneBuilder ou générateur du coin, selon ce qui sera fait).
- Roue Y : seulement en créatif. Éviction et chute hors du monde : `Remove` au lieu de `Recover`.
- Limite « Viseurs détachés max » (1 à 8, défaut 4) lue dans les réglages de session (étape 6) ; d'ici là, champ
  d'inspecteur.

**Tests :**
- prendre crée un numéro neuf ;
- reposer supprime le viseur ;
- un évincé disparaît ;
- roue Y absente en mode réel, présente en créatif ;
- limite réglable.

## Fichiers des autres sessions

- `NetStates.cs` (`WeaponSlotNet`) et `PlayerLoadout.cs` (construction de `Optics`) : tâche 2. **Le reste n'y touche pas.**
- `HandInteraction.cs` : tâche 4, deux entrées de la chaîne `GrabChain` (utilisateur-a5), rien d'autre.
- Tâche 5 : coin équipement de l'étape 9 (utilisateur-24).

## Questions (choix par défaut entre parenthèses ; 1 à 3 acceptés a priori par utilisateur-52)

1. **Ranger un viseur sans la roue** : en partie A, un viseur ne se range que par la roue Y ; tenu en main, il se monte
   ou il tombe. *(Oui. Une « poche à viseur » sur le corps pourra venir avec l'avatar, étapes 8 et 14.)*
2. **Viseur tenu en main vu par les autres** : il reste local, comme aujourd'hui ; les autres le voient une fois monté
   ou au sol. *(Oui, plus tard sinon.)*
3. **Partie A, viseur évincé ou perdu** : il revient rangé. *(Oui ; il disparaîtra une fois le présentoir arrivé.)*
4. **Allocateur partagé à partir du numéro 64** pour tous les objets créés en jeu (armes du râtelier, viseurs du présentoir) :
   **décidé avec utilisateur-24** (voir Architecture, « Numéros »).
