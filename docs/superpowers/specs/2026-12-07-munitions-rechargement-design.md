# Munitions, chargeurs et rechargement manuel — document de conception

Date : 2026-12-07 · Statut : **en partie validé** (décisions du 2026-12-07 : pas de bouton d'éjection, on retire le chargeur à la main une fois l'arme en SÉCU ; rechargement obligatoire dans tous les modes ; chambre réaliste, idéalement visible ; mode réel par défaut) · Source : retours du test complet, section B (points 3, 4, 5) et propositions P1, P3, P6.

## 1. Intention

Recharger devient un **geste** et non plus un bouton : on éjecte le chargeur, on en prend un sur son plastron, on l'enfonce dans l'arme, on arme la culasse. Chaque chargeur est un **objet** qui garde son nombre de balles. Il existe deux modes :
- **Créatif** : un chargeur de chaque type au plastron, qui se recharge tout seul sans fin. **Il faut quand même recharger** (décision de l'utilisateur) : on garde le geste, sans gérer de stock.
- **Réel** : on part avec un nombre limité de chargeurs. On en prend d'autres dans le bac du stand et on les range au plastron. Un chargeur à moitié vide reste à moitié vide.

Ce chantier remplace le bac bouche-trou (A8, `AmmoCrate`) et l'ancien rechargement minuté (bouton B). D'après P1, c'est la priorité n° 1.

**Hors sujet ici** : la tablette de menu (B6) et les réglages qu'elle portera (limites au sol, durées). On prévoit seulement les valeurs par défaut et l'endroit où brancher ces réglages.

## 2. Ce que vit le joueur, geste par geste

Exemple avec le fusil d'assaut tenu dans la main droite, sur la poignée.

1. **Tir jusqu'au bout.** Après la dernière balle, la **culasse reste ouverte** : la gâchette fait un clic sec, l'hologramme affiche `0`, et la manette vibre une fois de façon distincte.
2. **Mettre en SÉCU, puis retirer le chargeur à la main.** Il n'y a pas de bouton d'éjection. On passe l'arme en **SÉCU** avec le bouton du mode de tir (A) : SÉCU devient un cran du sélecteur, dans le cycle SÉCU → coup par coup → rafale → auto. L'hologramme affiche « SÛR » et la gâchette ne tire plus. On attrape alors le chargeur sous l'arme avec la main libre (gâchette latérale) et on le tire : il sort du puits et reste dans la main. On peut le ranger au plastron (étape 7) ou le lâcher pour qu'il tombe au sol. Tant que l'arme n'est pas en SÉCU, le chargeur ne se retire pas : la main libre qui passe près du puits ne le sort pas par accident. **Exception** : quand le chargeur est vide (culasse bloquée), il n'y a pas besoin de SÉCU, on le retire directement. La SÉCU n'est exigée que s'il reste des balles.
3. **Prendre un chargeur.** On porte la main libre au plastron et on serre la gâchette latérale (grip) : la main prend un chargeur **de l'arme tenue** (P6). Si aucune arme n'est en main, elle prend le chargeur le plus proche de la paume. L'hologramme de la main affiche le nombre de balles du chargeur (`30`, `12`…).
4. **Insérer.** On approche le chargeur du puits. Quand il est assez près et assez bien aligné (moins de 5 cm, moins de 35° d'écart), il **s'emboîte d'un coup** : clic, vibration dans les deux mains, et la main libre se retrouve vide.
5. **Armer, puis sortir de SÉCU.** La main libre attrape le levier d'armement (la culasse pour le pistolet, la pompe pour le fusil à pompe), le tire vers l'arrière d'au moins 4 cm, puis le relâche. Une balle entre dans la chambre et l'hologramme affiche `29+1`. Un appui sur A fait quitter la SÉCU et l'arme est prête.
   - **Chambre visible** (bonus demandé) : quand on tire le levier, on voit dans la fenêtre d'éjection la balle chambrée, ou la chambre vide. La cartouche du haut est aussi visible sur le chargeur tant qu'il n'est pas vide.
   - Si on change de chargeur alors qu'il **reste une balle dans la chambre** (rechargement tactique), il n'y a pas besoin d'armer.
   - Si on arme alors qu'une balle est déjà chambrée, elle est éjectée et perdue en mode réel : c'est le comportement réaliste.
6. **Douilles.** À chaque tir, une douille sort par la fenêtre d'éjection, comme aujourd'hui. On peut l'**attraper au vol ou au sol** avec la gâchette latérale, la garder en main et la lancer.
7. **Ranger.** Un chargeur relâché tout près du plastron va dans la première poche libre de son type, avec son nombre de balles. S'il n'y a plus de poche libre, il tombe.
8. **Le bac (mode réel).** Il y a un bac par type de munition devant chaque stand. On y plonge la main avec la gâchette latérale serrée et on en ressort un chargeur plein. Relâcher un chargeur au-dessus du bac le « recycle » : il disparaît.

## 3. Modèle de données (Core, C# pur, testable sans Unity)

| Élément | Contenu | Remarques |
|---|---|---|
| `AmmoType` (enum) | `Pistol9`, `Rifle556`, `Shell12`, `Sniper308` | Sert pour les bacs, le HUD et les futures armes (B7) qui partageront un type |
| `MagKind` (enum) | Le modèle de chargeur qu'une arme accepte | Correspond 1 pour 1 à `AmmoType` aujourd'hui ; permettra plus tard deux armes en 9 mm avec des chargeurs différents |
| `WeaponSpec` | + `AmmoType`, `MagKind`, `Feed` (`DetachableMag` / `TubeShells`) | `ReserveAmmo` et `ReloadSeconds` disparaissent à la fin du chantier |
| `MagazineState` (nouveau) | `MagId Id` (entier unique attribué par l'hôte), `MagKind Kind`, `int Rounds`, `int Capacity`, `MagLocation Where`, `byte Slot` | **L'objet central**. Il s'applique déjà P2 (identifiant unique) aux chargeurs |
| `MagLocation` (enum) | `InWeapon`, `Chest`, `Hand`, `Dropped` | `Slot` = l'arme (si `InWeapon`), la poche (si `Chest`) ou la main (si `Hand`) |
| `WeaponState` | `AmmoState Ammo` est remplacé par `MagId? Inserted`, `bool Chambered`, `bool BoltLocked` | |
| `MagazineLedger` (nouveau) | Tous les chargeurs d'un joueur et les règles : `Eject`, `Insert`, `TakeFromChest`, `Store`, `TakeFromCrate`, `Drop`, `PickUp`, `Rack`, `ConsumeShot` | C'est là que vivent les règles, pas dans les MonoBehaviour. Les tests unitaires portent sur cette classe |
| `ChestLayout` (nouveau) | Positions des poches sur le plastron, `SlotAt(palm)`, à partir de la tête et du cap du corps | Même principe que `HolsterLayout` (placé d'après le casque, cf. A1) |
| `GameMode` (enum) | `Creative`, `Real` | Choisi par l'hôte, le même pour tous les joueurs ; **`Real` par défaut** |
| `FireMode` | + `Safe`, cran du sélecteur (A) sur toutes les armes ; le mode est conservé quand l'arme est rangée (même `Safe`) ; mode de départ : `Semi` | En `Safe` : aucun tir, et le chargeur peut être retiré à la main |

**Tir** : il consomme la balle **chambrée**, puis rechambre depuis le chargeur s'il reste des balles. Sinon la culasse se bloque (`BoltLocked`). `AmmoState` reste une simple **vue calculée** pour le HUD (`chargeur+chambre / total au plastron`), ce qui évite de casser d'un coup `AmmoHologram`, `HudLogic`, `WeaponWheel` et `SfxPlayer`.

**Créatif** : les poches marquées *infinies* donnent un chargeur plein à chaque prise et ne se vident jamais. Un chargeur éjecté disparaît au bout de 10 s (réglage prévu dans la tablette). Les balles se décomptent dans le chargeur, voir Q1.

## 4. Autorité réseau (l'hôte fait foi)

- **L'hôte possède le `MagazineLedger`** de chaque joueur. Le client envoie des **intentions** (`TakeFromWeaponRpc(main)`, que l'hôte refuse si l'arme n'est pas en SÉCU, `TakeFromChestRpc(slot, main)`, `InsertRpc(magId)`, `StoreRpc(magId, poche)`, `RackRpc`, `TakeFromCrateRpc(type, main)`, `PickUpMagRpc(objet)`). L'hôte vérifie chaque intention : que le chargeur appartient au joueur, qu'il est au bon endroit, que la main est libre et que la poche est du bon type. Il applique ensuite l'intention et publie le nouvel état.
- **Ce qui est publié** : un `NetworkList<MagazineNet>` par joueur (id, type, balles, endroit, emplacement : 6 octets par chargeur, moins de 20 chargeurs) et un `ChamberNet` par arme (chargeur inséré, chambrée, culasse bloquée). Ces deux éléments remplacent `AmmoNet`. Tous les joueurs voient ainsi le plastron, les chargeurs en main et les armes des autres.
- **Prédiction locale** comme pour le tir actuel : le propriétaire voit tout de suite le chargeur en main ou inséré. Si l'hôte refuse, il reçoit une resynchronisation (`ResyncAmmoRpc` existe déjà) et l'objet revient à sa place.
- **Tir** : `ServerAccept` consomme la balle chambrée dans le ledger de l'hôte au lieu de `AmmoNet`.
- **Chargeur au sol** : c'est un objet réseau simulé par l'hôte, sur le modèle de `DroppedWeapon`, avec un **plafond** par défaut de 12 par joueur (les plus anciens disparaissent ; réglage prévu dans la tablette). Seul son propriétaire peut le ramasser, comme pour les armes (B9).
- **Douilles** : elles restent **locales et cosmétiques**, comme aujourd'hui : elles ne passent pas par le réseau, et l'attraper ne change rien au jeu (Q8).

## 5. Ce que ça change dans le code existant

| Fichier | Changement |
|---|---|
| `Core/Enums.cs` | + `AmmoType`, `MagKind`, `MagLocation`, `GameMode`, `FeedKind` |
| `Core/WeaponSpec.cs`, `WeaponCatalog.cs` | + type de munition, modèle de chargeur, alimentation ; − réserve et durée de rechargement à la fin |
| `Core/AmmoState.cs` | Devient une vue en lecture seule pour le HUD (`Reload`, `CanReload` disparaissent) |
| `Core/WeaponState.cs` | Chargeur inséré, balle chambrée, culasse bloquée |
| `Core/FireControl.cs` | Suppression du rechargement minuté ; `Tick` consomme la chambre ; le clic à vide dépend de `Chambered` |
| **Nouveaux Core** | `MagazineState.cs`, `MagazineLedger.cs`, `ChestLayout.cs` + tests EditMode |
| `Runtime/Net/NetStates.cs` | `AmmoNet` est remplacé par `MagazineNet` et `ChamberNet` |
| `Runtime/Weapons/PlayerLoadout.cs` | La variable `Ammo` disparaît et la logique des chargeurs passe dans un **nouveau** `PlayerMagazines` (NetworkBehaviour : ledger de l'hôte et RPC d'intention), pour ne pas alourdir `PlayerLoadout` |
| `Runtime/Weapons/WeaponFiring.cs` | `ServerReload`, `ServerTickReloads` et `_serverReloadEnd` disparaissent ; B n'est plus le rechargement (bouton libre) ; A fait le tour SÉCU → modes de tir ; `ServerAccept` refuse le tir en SÉCU et passe par le ledger |
| `Core/FireControl.cs`, `WeaponCatalog` (sécurité) | `Safe` ajouté au cycle de chaque arme ; en `Safe`, `Tick` ne tire jamais. Le mode passe déjà par `WeaponSlotNet` : rien à ajouter au réseau |
| `Runtime/Weapons/WeaponView.cs` + prefabs/générateur | + repères `MagWell`, `ChargingHandle` (avec son axe et sa course), `EjectionPort` et un emplacement pour le chargeur visible |
| **Nouveaux Runtime** | `ChestRig` (plastron et poches visibles chez tous, sur le modèle de `HolsterRig`), `MagazineView` (un modèle par `MagKind`), `DroppedMagazine` (sur le modèle de `DroppedWeapon`) |
| `Runtime/Player/HandInteraction.cs` | Nouvelles prises : poche du plastron, chargeur au sol, levier d'armement, douille. Ordre de priorité à définir face à la prise du canon |
| `Runtime/Weapons/HolsterRig.cs` | Pas de changement de fond ; seulement réutilisé comme modèle (repère du corps) |
| `Runtime/Range/AmmoCrate.cs` | Réécrit : un bac par `AmmoType`, qui donne un chargeur en main (au lieu de tout remplir) et recycle les chargeurs relâchés au-dessus |
| `Runtime/Fx/Casing.cs`, `FxManager` | Douille attrapable (passage en cinématique quand on la tient) ; éjection d'une balle chambrée quand on arme |
| `Runtime/Audio/*` | Nouveaux sons : chargeur sorti, chargeur inséré, culasse armée, culasse bloquée, chargeur qui tombe. `ReloadSequence` disparaît |
| `Runtime/UI/AmmoHologram.cs`, `HudLogic`, `WeaponWheel` | Affichage `29+1 / 90` ; nombre de balles du chargeur tenu en main |
| Tests PlayMode existants | Ceux qui utilisent `AmmoNet`, `BeginReload` ou `AmmoCrate` sont à adapter étape par étape |

## 6. Étapes livrables (chacune testable dans le casque, jeu toujours jouable)

1. **E1 — Modèle Core et tests.** Ledger, chambre, culasse bloquée, `AmmoType`. En jeu, B fait encore un échange **instantané** avec un chargeur du plastron (invisible), pour que le jeu reste jouable. *Test* : tests unitaires ; HUD `14+1 / 30` ; un chargeur à moitié vide qu'on remet garde ses balles.
2. **E2 — Réseau.** `MagazineNet` et `ChamberNet` remplacent `AmmoNet` ; RPC d'intention ; resynchronisation en cas de refus. *Test* : 2ᵉ joueur simulé, munitions identiques des deux côtés, tir refusé si la chambre est vide.
3. **E3 — Plastron visible et prise en main.** Poches, chargeurs visibles chez tous, prise et rangement à la main. *Test* : on prend un chargeur, on le range, et le compte reste juste.
4. **E4 — SÉCU, retirer et insérer à la main.** Cran SÉCU sur A ; en SÉCU, la main libre retire le chargeur ; un chargeur lâché tombe au sol (objet réseau, avec plafond) ; insertion dans le puits ; ramassage au sol. L'échange instantané de E1 disparaît.
5. **E5 — Armer la culasse.** Levier ou culasse ou pompe à tirer ; culasse bloquée à vide ; éjection de la balle chambrée ; balle visible dans la fenêtre d'éjection et sur le haut du chargeur.
6. **E6 — Douilles attrapables** (local).
7. **E7 — Modes et bacs.** `GameMode` créatif ou réel (provisoirement réglé dans l'inspecteur ou par une touche, jusqu'à la tablette), bacs par type, recyclage. `AmmoCrate` (bouche-trou) et le rechargement minuté sont retirés.
8. **E8 — Fusil à pompe cartouche par cartouche** (si validé, Q6). D'ici là, le fusil à pompe garde un chargement simplifié.

## 7. Risques

- **Précision des gestes en VR** : une insertion trop stricte frustre, une insertion trop large paraît magique. Les tolérances (distance, angle, course du levier) seront mises en constantes et réglées au test dans le casque.
- **Conflits de prise** : la main de soutien sur le canon est tout près du levier d'armement et du puits. Il faut un ordre de priorité clair dans `HandInteraction`, sinon on attrape la mauvaise chose (cf. A5).
- **Latence** : sans prédiction locale, l'insertion donnerait une sensation de retard. Avec prédiction, il faut gérer les retours en arrière, qui sont rares (l'hôte et le client sont sur la même machine en solo).
- **Gros changement de modèle** : `AmmoNet` et `AmmoState` sont lus par le HUD, l'audio et les tests. La vue `AmmoState` conservée limite la casse, mais E1 et E2 touchent beaucoup de fichiers.
- **Modèles 3D** : les armes générées n'ont ni chargeur séparé, ni puits, ni levier. Il faut des repères et des maillages simples par arme, à faire dans le générateur de l'éditeur.
- **Objets au sol** : de nombreux chargeurs au sol, chacun un objet réseau, peuvent coûter en performance. D'où le plafond, et la disparition rapide en mode créatif.
- **Fusil à pompe et fusil de précision** n'ont pas la même mécanique (tube, verrou), donc chacun a son propre geste, d'où Q6 et Q7.

## 8. Questions à l'utilisateur (avec recommandation)

**Déjà tranché (2026-12-07)** : Q1 → rechargement obligatoire dans tous les modes ; Q4 → chambre réaliste, visible si possible ; Q5 → pas de bouton, on retire le chargeur à la main en SÉCU ; Q5 bis à quater → SÉCU = cran du sélecteur A, mode conservé à la sortie d'étui (semi au départ), SÉCU exigée seulement s'il reste des balles ; Q11 → mode réel par défaut. **Restent ouvertes : Q2, Q3, Q6, Q7, Q8, Q9, Q10.**

1. ~~**Créatif « infini »**~~ → **décidé** : chargeurs infinis, mais on recharge toujours.
2. **Mode réel, dotation de départ** : combien de chargeurs au plastron en plus de celui dans l'arme ? → **Reco : 3 par arme longue portée, 2 pour le pistolet, 8 cartouches de fusil à pompe**, tous pleins.
3. **Bacs** : *a)* infinis, un chargeur plein par prise ; *b)* stock limité par stand ; *c)* on y pose un chargeur vide et il se remplit. → **Reco : a)** pour le stand de tir (avec recyclage des chargeurs relâchés au-dessus). *b)* sera utile plus tard pour le battle royale.
4. ~~**Balle chambrée**~~ → **décidé** : réaliste (`29+1`, culasse bloquée à vide), chambre visible si possible.
5. ~~**Bouton d'éjection**~~ → **décidé** : pas de bouton ; on retire le chargeur à la main, arme en SÉCU.
5 bis. ~~**Le cran SÉCU**~~ → **décidé** : c'est un cran du sélecteur de tir (A).
5 ter. ~~**Arme sortie de l'étui**~~ → **décidé** : elle garde le mode qu'elle avait en étant rangée, même SÉCU ; au départ, coup par coup.
5 quater. ~~**Chargeur vide**~~ → **décidé** : la SÉCU n'est exigée que s'il reste des balles.
6. **Fusil à pompe** : cartouches insérées une par une dans le tube (prises sur une cartouchière du plastron), puis pompe ? → **Reco : oui, en dernière étape (E8)**. D'ici là, le chargement reste simplifié.
7. **Fusil de précision** : verrou manuel à manœuvrer après **chaque** tir ? → **Reco : pas maintenant.** On garde un semi-automatique à chargeur amovible et on fera le verrou avec les nouvelles armes (B7).
8. **Douille attrapée** : visible seulement par soi (locale), ou par tous (réseau) ? → **Reco : locale** (cosmétique, sans coût réseau).
9. **Poches du plastron** : *a)* fixes par type (toujours les mêmes) ; *b)* selon les armes portées (P6 : 3 par arme rangée sur soi). → **Reco : b)** limitée aux armes **sur le corps** (dos et cuisse, pas la réserve), soit au plus 3 + 3 + 2 poches lisibles.
10. **Chargeur éjecté** : il tombe au sol (et reste, avec un plafond de 12) ou il disparaît ? → **Reco : il tombe et reste en mode réel ; il disparaît après 10 s en mode créatif.** Les deux réglages iront dans la tablette.
11. ~~**Mode par défaut**~~ → **décidé** : réel (réglable provisoirement dans l'inspecteur jusqu'à la tablette ; l'hôte décide pour tous).
