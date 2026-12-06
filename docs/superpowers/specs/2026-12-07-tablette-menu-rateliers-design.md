# Tablette de menu, râteliers, rappel d'arme et identifiants d'objets : dossier de conception

Date : 2026-12-07 · Statut : **à valider par l'utilisateur** · Couvre les retours B2, B6 et B9 et les propositions P2 et P4
de `docs/superpowers/plans/2026-12-07-retours-test-complet.md`.

## 1. Intention

Réunir tous les réglages de partie dans **un seul menu**, utilisable sans quitter la peau du tireur : on tire sur une
tablette posée au stand, comme sur une cible. Ajouter des **râteliers** pour prendre plusieurs exemplaires d'une arme, et
un **rappel** pour récupérer une arme lâchée loin. Ces trois ajouts reposent sur une même refonte : **chaque objet a un
identifiant unique** (P2), au lieu d'être désigné par son type (`WeaponId`).

## 2. Expérience du joueur

- **Tablette (une par poste de tir)** : petit écran incliné sur l'établi, à droite, hors de la ligne de tir. Quand le canon
  vise la tablette, un **laser fin part de la bouche du canon** et un point montre l'endroit visé (P4). Un appui sur la
  gâchette « clique » : on entend un clic d'interface, **pas de coup de feu, pas de recul, aucune balle décomptée**, pas de
  douille, pas d'impact. Sans arme en main, on touche la tablette du doigt (comme le bouton de remise à zéro).
- **Bouton ≡ (manette gauche)** : ouvre la même tablette, flottante, à 45 cm devant le joueur et fixe dans le monde. Elle se
  manipule de la même façon (canon ou doigt) et se referme avec ≡ ou quand on s'éloigne. Elle marche partout, même sur une
  carte sans tablette.
- **Contenu** : pages simples à gros boutons (« − valeur + », bascules). Les réglages qui dépendent d'un chantier pas encore
  fait sont affichés **grisés « bientôt »**.
- **Râtelier (un par poste)** : contre le séparateur de couloir, derrière la ligne de tir, une arme de chaque modèle posée
  dessus. On l'attrape à la gâchette latérale : un **nouvel exemplaire** arrive dans la main, le râtelier reste garni. Tant
  qu'on a atteint la limite d'exemplaires de ce modèle, l'emplacement est grisé. Lâcher une arme près d'un emplacement de
  son modèle la **repose** : elle disparaît, son viseur retourne dans l'inventaire de viseurs. Dos, cuisse et menu X ne
  changent pas.
- **Rappel** : dans le menu X, chaque arme à soi tombée au sol à **plus de 10 m** apparaît avec une icône de rappel et sa
  distance. Si on l'attrape, elle disparaît du sol et apparaît dans la main. À moins de 10 m, la case est grisée (« à
  portée »). On ne voit **que ses propres armes**.

## 3. Modèle de données

### 3.1 Identifiants d'objets (P2)

| Élément | Choix |
|---|---|
| `ItemId` (nouveau, `Core/ItemId.cs`) | 32 bits : **12 bits pour le joueur propriétaire** + **20 bits de compteur** propre à ce joueur. Unique par construction : aucun aller-retour réseau pour en créer un. `0` = aucun objet. |
| Modèle d'arme | `WeaponId` est gardé tel quel et devient « le modèle » (Pistolet, Fusil…). Les sons, particules, douilles, prefabs (`WeaponRig.Prefabs`) et le catalogue restent indexés par modèle : **ils ne changent pas**. |
| `WeaponState` | Gagne `Item` (ItemId) ; `Id` est renommé `Model`. Munitions, mode, viseur et position sur le rail restent propres à chaque exemplaire. |
| `WeaponInventory` | Dictionnaires indexés par `ItemId`. Mêmes verbes qu'aujourd'hui (`TryTake`, `TryDraw`, `TryHolster`, `Drop`, `TryPickUp`, `Stow`), plus `Add(state, location)` (râtelier), `Remove(item)` (reposer) et `CountOf(model)`. L'équipement de départ reste le même : 4 armes créées avec les numéros 1 à 4. |
| Arme au sol | **Elle sort de l'inventaire** et vit dans `DroppedWeapon` (ItemId, modèle, propriétaire, viseur, munitions). La ramasser ou la rappeler la remet dans l'inventaire. L'inventaire ne contient donc que ce qu'on porte : main + 3 étuis + réserve (**4 au plus**), soit **8 objets au maximum**. |
| Viseurs et chargeurs | Ils recevront aussi un `ItemId` dans leurs chantiers (viseurs multiples, chargeurs à nombre de balles P3). Ce n'est pas fait ici, mais le format est prêt. |

### 3.2 État réseau

- **`LoadoutNet`** (écrit par le propriétaire, comme aujourd'hui) : `InHand` (ItemId) + **8 emplacements fixes**
  `{ItemId, modèle, emplacement, WeaponSlotNet}` et un nombre d'emplacements utilisés. Ces champs fixes reprennent la forme
  actuelle (4 champs `_s0…_s3`). C'est voulu : pas de tableau, donc pas de copie partagée dans `NetworkVariable`, et aucune
  nouveauté NGO à valider.
- **`AmmoNet`** (écrit par l'hôte) : 8 emplacements `{ItemId, chargeur, réserve}`. L'hôte crée l'entrée quand un nouvel
  objet apparaît dans le `LoadoutNet` (plein en créatif), la recopie depuis `DroppedWeapon` au ramassage et la supprime quand
  l'objet sort.
- **`GripNet`** : inchangé.
- **`SessionSettingsNet`** (nouveau, écrit **par l'hôte uniquement**) : un objet réseau de scène `SessionSettings` porte
  tous les réglages partagés.

| Réglage | Valeurs | Défaut | Actif dès |
|---|---|---|---|
| Mode | Réel / Créatif | Créatif | chantier munitions |
| Bots | Oui / Non | Non | chantier bots |
| Carte | liste | Stand extérieur | 2ᵉ carte |
| Heure | Aube / Midi / Fin d'après-midi / Nuit | Fin d'après-midi | étape 2 (soleil temps réel, pas d'éclairage précalculé) |
| Viseurs détachés max | 1 à 8 | 4 | chantier viseurs multiples |
| Chargeurs au sol max | 5 à 50 | 20 | chantier rechargement manuel |
| Douilles | Disparaissent tout de suite / restent 10 s / 45 s / 2 min / toujours | 45 s | étape 2 (`FxRules.CasingLife`, plafond `MaxCasings` = 120 gardé) |
| Chargeurs vides | Restent / disparaissent (après 30 s) | Restent | chantier rechargement manuel |
| Exemplaires par modèle | 1 à 5, **par joueur** | 2 | étape 4 |

Les règles (bornes, valeurs suivantes, défauts) sont dans un fichier C# pur (`Core/SessionRules.cs`) testable en EditMode.
Si l'on baisse une limite, rien n'est supprimé : on bloque seulement les nouveaux objets.

## 4. Autorité réseau

| Action | Qui décide | Comment |
|---|---|---|
| Naviguer dans la tablette | Chaque joueur, chez lui | Page affichée en local : deux joueurs peuvent être sur des pages différentes. |
| Changer un réglage | **Hôte** | `RequestChangeRpc(réglage, valeur)` → l'hôte vérifie que la demande vient de lui-même (voir Q1), borne la valeur et écrit `SessionSettingsNet`. Tout le monde voit la nouvelle valeur. |
| Clic sur la tablette (tir sans balle) | Le tireur, chez lui | Rayon local depuis la bouche du canon sur la couche « Tablette » (30 m au plus). Si la tablette est visée, l'appui va à la tablette et `FireControl.Tick` ne reçoit pas la gâchette : **aucune demande de tir n'est envoyée**. La couche « Tablette » est retirée du masque du rayon de tir de l'hôte (`WeaponFiring.ServerShot`) : une tablette ne bloque jamais les balles des autres. |
| Prendre au râtelier | Le propriétaire (prédiction), puis vérification par l'hôte | Il crée l'ItemId, met l'arme en main et publie. L'hôte voit un objet inconnu dans le `LoadoutNet` et vérifie la limite d'exemplaires et la capacité. En cas de refus (rare : limite changée au même instant), il envoie un RPC au propriétaire qui retire l'objet, comme `ResyncAmmoRpc` aujourd'hui. |
| Reposer au râtelier | Le propriétaire | `Inventory.Remove` puis publication ; l'hôte supprime l'entrée de munitions. |
| Lâcher / ramasser | Inchangé | Propriétaire → `SpawnDroppedRpc` / `DespawnDroppedRpc`, qui portent désormais l'ItemId. L'hôte vérifie déjà que `OwnerPlayer` correspond. |
| Rappel | Le propriétaire | Même chemin que le ramassage, sans contrôle de distance par la main. La liste du menu X ne contient que `DroppedWeapon.All` dont `OwnerPlayer == LocalClientId`, et l'hôte refuse de faire disparaître l'arme d'un autre. **Il est impossible de toucher à l'arme d'un autre joueur, à aucun niveau.** |

## 5. Impact sur le code

| Fichier | Changement |
|---|---|
| `Core/ItemId.cs`, `Core/SessionRules.cs`, `Core/TabletMenuModel.cs` | **Nouveaux**, C# pur testable : identifiant ; réglages ; pages, boutons et passage à la valeur suivante. |
| `Core/Enums.cs` | + `GameMode`, `CasingPolicy`, `TimeOfDay`. `WeaponLocation` : inchangé (`Dropped` sert le temps du transfert). |
| `Core/WeaponState.cs`, `Core/WeaponInventory.cs` | Indexés par ItemId (§3.1). C'est le cœur de l'étape 1. |
| `Runtime/Net/NetStates.cs` | `LoadoutNet` et `AmmoNet` sur 8 emplacements indexés par ItemId ; + `SessionSettingsNet`. |
| `Runtime/Weapons/PlayerLoadout.cs` | `Equip/PickUp/RecoverDropped` par ItemId ; + `TakeFromRack`, `ReturnToRack`, `Recall` ; `AdoptServerAmmo` par objet ; tri des munitions côté hôte. |
| `Runtime/Weapons/DroppedWeapon.cs` | + `NetworkVariable` ItemId, état visible (viseur, rail) et munitions ; `Init(item, model, …)`. |
| `Runtime/Weapons/HolsterRig.cs` | `_shown` indexé par ItemId ; parcourt le `LoadoutNet` au lieu du catalogue. |
| `Runtime/Weapons/WeaponFiring.cs` | `_fire`, `_serverShots`, `_serverReloadEnd` indexés par ItemId ; `FireRpc` porte l'ItemId ; interception de la gâchette quand la tablette est visée ; masque de rayon sans la couche « Tablette ». |
| `Runtime/Weapons/WeaponRig.cs` | Objet affiché suivi par ItemId (le prefab reste choisi par modèle). |
| `Runtime/UI/WeaponWheel.cs` | Liste les objets portés (nombre variable, déjà permis par `RadialMenu`) + les cases de rappel. |
| `Runtime/Player/PlayerInputs.cs` | + `MenuPressed` (`<XRController>{LeftHand}/{MenuButton}`). |
| `Runtime/Player/HandInteraction.cs` | Priorités de la gâchette latérale : menu X → emplacement de râtelier → viseur → arme ; ≡ ouvre ou ferme la tablette flottante ; doigt sur la tablette. |
| `Runtime/Session/SessionSettings.cs` | **Nouveau** : objet réseau de scène, réglages + RPC de changement. |
| `Runtime/UI/MenuTablet.cs`, `Runtime/UI/TabletPointer.cs` | **Nouveaux** : écran construit par code (TextMeshPro + quads, comme `RadialMenu`, sans EventSystem) ; laser et point. |
| `Runtime/Range/WeaponRack.cs` | **Nouveau** : emplacements, copies affichées, grisé selon la limite du joueur local. |
| `Runtime/Fx/FxManager.cs`, `Editor/RangeLighting.cs` | Durée et règle des douilles lues dans les réglages ; heure : soleil, ciel et ambiance appliqués à l'exécution (4 préréglages). |
| `Editor/SceneBuilder.cs`, `Editor/RangeDecor.cs`, `Editor/ProjectSetup.cs` | `BuildTablets`, `BuildRacks` (un par couloir, `x = (i−2)·LaneWidth`), objet `SessionSettings` ; maillages de la tablette et du râtelier ; couche « Tablette ». |
| Tests | À adapter : `InventoryTests` (42 usages) et `HolsterTests` (53). Nouveaux : unicité des ItemId, `SessionRules`, `TabletMenuModel`, limite du râtelier, droit au rappel (> 10 m, propriétaire). Sons et effets : rien à changer (ils sont indexés par modèle). |

## 6. Étapes livrables, dans un ordre sûr

1. **Identifiants d'objets, sans rien de visible.** Refonte §3.1 et §3.2 avec les 4 mêmes armes. *Test* : toutes les suites
   EditMode et PlayMode passent (après adaptation), et dans le casque tout se comporte comme avant (étuis, lâcher, ramasser,
   tir, munitions, 2ᵉ joueur simulé). C'est l'étape la plus risquée : elle passe seule, avec son propre commit.
2. **Réglages partagés + menu ≡.** `SessionSettings`, `TabletMenuModel`, tablette flottante utilisable au doigt et au
   canon. Réglages actifs : douilles et heure ; les autres sont grisés. *Test* : changer la durée des douilles et l'heure,
   et vérifier que le 2ᵉ joueur voit les mêmes valeurs.
3. **Tablettes de poste + tir sans balle + laser (P4).** *Test* : tirer sur la tablette en coup par coup, en rafale et en
   auto. Les munitions ne bougent pas, il n'y a ni son de tir ni impact, une cible derrière la tablette n'est pas touchée,
   et un autre joueur peut tirer à travers la zone de la tablette.
4. **Râteliers + limite d'exemplaires.** *Test* : avec une limite de 2, prendre 2 fusils (le 3ᵉ est refusé), en reposer
   un, en reprendre un ; un 2ᵉ joueur a sa propre limite ; une réserve pleine est refusée.
5. **Rappel d'arme.** *Test* : une arme lâchée à 12 m est rappelable, une arme à 8 m est grisée. Deux fusils au sol se
   distinguent. Le joueur B ne voit pas les armes de A et ne peut pas les rappeler.
6. **Branchements ultérieurs** : réel/créatif (chantier munitions), chargeurs au sol et chargeurs vides (rechargement
   manuel), viseurs détachés (viseurs multiples), carte, bots. Chaque chantier dégrise sa ligne.

**Lien avec P1** : l'étape 1 devrait passer **avant** le chantier munitions, car les chargeurs à nombre de balles (P3)
auront eux aussi besoin d'identifiants. Les étapes 2 à 5 peuvent se faire après les munitions, comme prévu par P1.

## 7. Risques

- **Étape 1 (refonte)** : elle touche la sérialisation réseau et 5 classes centrales. Pour la contenir, on garde la forme
  « champs fixes » des structures réseau, on fait une seule étape sans aucun ajout visible, et on fait les tests à 2 joueurs
  avant de continuer.
- **Prédiction au râtelier** : le refus de l'hôte doit retirer proprement l'arme de la main (prise, étui, affichage). C'est
  un cas rare, mais il faut un test PlayMode pour lui.
- **Gâchette sur la tablette en mode auto** : si l'on tire en continu et que le laser entre sur la tablette, le tir s'arrête
  net. On ne compte qu'**un clic par appui** (front montant), sinon une rafale ferait défiler les pages.
- **Tablette prise dans la ligne de tir** : la placer hors de l'axe des couloirs et sur sa propre couche, exclue du rayon
  de l'hôte.
- **Bouton ≡ sous SteamVR** : la liaison `{MenuButton}` peut différer de Quest Link. À vérifier dans le casque ; sinon, on
  ajoute une liaison de secours.
- **Heure de la journée** : changer le soleil est simple (éclairage temps réel). La nuit demande une lumière de stand et
  sera liée aux viseurs thermique et vision nocturne (B8). Au début, la nuit peut rester grisée.
- **Objets au sol qui s'accumulent** (armes, plus tard chargeurs et viseurs) : la limite par réglage fait disparaître le
  plus ancien. Les armes d'un joueur qui part sont déjà supprimées (`PlayerLoadout.OnNetworkDespawn`).

## 8. Questions pour l'utilisateur (avec ma recommandation)

1. **Qui peut changer les réglages en multijoueur ?** → *Reco : l'hôte seul* ; les invités voient le menu en lecture.
   (Autre possibilité : tout le monde, la dernière décision gagne.)
2. **Bouton ≡ : disponible même quand il y a une tablette au stand ?** → *Reco : oui, toujours* (un seul geste à retenir,
   jamais bloqué).
3. **Réglages pas encore actifs : grisés « bientôt » ou cachés ?** → *Reco : grisés*, pour voir ce qui arrive.
4. **Sans arme en main : toucher la tablette du doigt, ou pointer avec un laser depuis la main ?** → *Reco : le doigt*
   (même principe que le bouton de remise à zéro).
5. **Où mettre le râtelier ?** « Devant chaque stand » : je propose **derrière la ligne de tir, contre le séparateur à
   droite**, hors des balles. Ou préfères-tu juste devant l'établi, côté cibles ?
6. **Limite d'exemplaires : par joueur et par modèle ?** → *Reco : oui, réglable de 1 à 5, défaut 2.*
7. **Reposer une arme au râtelier** : elle disparaît et son viseur retourne dans l'inventaire de viseurs ; ses munitions
   sont perdues. → *Reco : oui.*
8. **Équipement de départ** : garder les 4 armes sur soi (comme maintenant) ou partir les mains vides et tout prendre au
   râtelier ? → *Reco : garder* en créatif ; en réel, à trancher avec le chantier munitions.
9. **Réserve du menu X** : limitée à 4 armes ? → *Reco : oui* (8 objets portés au plus, menu X lisible).
10. **Rappel** : seuil fixe à 10 m, case grisée en dessous, petite animation (disparition au sol, apparition en main) ?
    → *Reco : oui, 10 m fixe.*
11. **Heure** : 4 préréglages ou curseur continu ? → *Reco : 4 préréglages*, la nuit grisée tant que la vision nocturne
    n'est pas faite.
12. **Douilles et chargeurs** : les valeurs du tableau §3.2 te conviennent-elles (douilles 45 s par défaut, chargeurs au sol
    20 au plus, chargeurs vides qui restent) ?
13. **Ordre** : faire l'étape 1 (identifiants) **avant** le chantier munitions ? → *Reco : oui.*
