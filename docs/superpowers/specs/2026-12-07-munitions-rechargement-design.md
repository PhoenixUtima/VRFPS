# Munitions, chargeurs et rechargement manuel — document de conception

Date : 2026-12-07 · Statut : **validé par l'utilisateur** (toutes les questions sont tranchées, voir §8) · Source : retours du test complet, section B (points 3, 4, 5) et propositions P1, P3, P6.

## 1. Intention

Recharger devient un **geste** et non plus un bouton : on met l'arme en SÉCU, on retire le chargeur à la main, on en prend un sur son plastron, on l'enfonce dans l'arme, puis on arme la culasse. Chaque chargeur est un **objet** qui garde son nombre de balles. Il existe deux modes, choisis par l'hôte et **réel par défaut** :
- **Créatif** : un chargeur de chaque type au plastron, qui se recharge tout seul sans fin. **Il faut quand même recharger** : on garde le geste, sans gérer de stock.
- **Réel** : on part avec la dotation fixée par l'hôte. On prend d'autres chargeurs dans le bac de leur type et on les range au plastron. Un chargeur à moitié vide reste à moitié vide.

Ce chantier remplace le bac bouche-trou (A8, `AmmoCrate`) et l'ancien rechargement minuté (bouton B). D'après P1, c'est la priorité n° 1.

**Paramètres de l'hôte** : ils seront affichés par la tablette de menu (B6), qui est hors sujet ici. Ce chantier crée les réglages (`AmmoSettings`) avec des valeurs par défaut, modifiables provisoirement dans l'inspecteur : mode, dotation de départ, comportement des chargeurs au sol.

## 2. Ce que vit le joueur, geste par geste

Exemple avec le fusil d'assaut tenu dans la main droite, sur la poignée.

1. **Tir jusqu'au bout.** Après la dernière balle, la **culasse reste ouverte** : la gâchette fait un clic sec, l'hologramme affiche `0`, et la manette vibre une fois de façon distincte.
2. **Retirer le chargeur à la main.** Il n'y a pas de bouton d'éjection. **S'il reste des balles**, on passe d'abord l'arme en **SÉCU** avec le bouton du mode de tir (A). Le cycle devient SÉCU → coup par coup → rafale → auto, l'hologramme affiche « SÛR » et la gâchette ne tire plus. **Si le chargeur est vide** (culasse bloquée), pas besoin de SÉCU. La main libre attrape le chargeur sous l'arme (gâchette latérale) et le tire : il sort du puits et reste dans la main. Hors SÉCU, avec des balles, le chargeur ne bouge pas : une main qui passe près du puits ne le sort pas par accident.
3. **Prendre un chargeur.** En approchant du plastron, la main fait **s'allumer la poche visée** (surbrillance), ce qui montre ce qu'on va attraper. On serre la gâchette latérale : la main prend un chargeur **de l'arme tenue** (P6). Si aucune arme n'est en main, elle prend celui de la poche allumée. L'hologramme de la main affiche le nombre de balles du chargeur (`30`, `12`…).
4. **Insérer.** On approche le chargeur du puits. Quand il est assez près et assez bien aligné (moins de 5 cm, moins de 35° d'écart), il **s'emboîte d'un coup** : clic, vibration dans les deux mains, et la main libre se retrouve vide. Le puits s'allume aussi à l'approche.
5. **Armer, puis sortir de SÉCU.** La main libre attrape le levier d'armement (la culasse pour le pistolet), le tire vers l'arrière d'au moins 4 cm, puis le relâche. Une balle entre dans la chambre et l'hologramme affiche `29+1`. Un appui sur A fait quitter la SÉCU.
   - **Chambre visible** : quand on tire le levier, on voit dans la fenêtre d'éjection la balle chambrée, ou la chambre vide. La cartouche du haut est aussi visible sur le chargeur tant qu'il n'est pas vide.
   - **Rechargement tactique** : s'il reste une balle dans la chambre, il n'y a pas besoin d'armer.
   - Si on arme alors qu'une balle est déjà chambrée, elle est éjectée et perdue.
6. **Douilles.** À chaque tir, une douille sort par la fenêtre d'éjection. On peut l'**attraper au vol ou au sol** avec la gâchette latérale. **Tant qu'un joueur la tient, tous les joueurs la voient dans sa main.** Une fois lâchée ou lancée, elle redevient un simple effet visuel.
7. **Ranger.** Un chargeur relâché sur une poche allumée y entre avec son nombre de balles. Si aucune poche libre ne lui convient, il tombe.
8. **Le bac.** Il y a **un bac par type de munition**. On y plonge la main avec la gâchette latérale serrée et on en ressort un chargeur plein de ce type (ou une cartouche pour le fusil à pompe). Relâcher un chargeur au-dessus d'un bac le « recycle » : il disparaît.
9. **Chargeur lâché au sol** : selon le réglage de l'hôte, il **reste**, **disparaît tout de suite**, ou **disparaît après un délai** réglable.

**Fusil à pompe** (alimentation par tube) : il n'y a pas de chargeur. On prend une cartouche sur la cartouchière du plastron et on la pousse dans la fenêtre de chargement, une par une. La **pompe**, tirée en arrière puis repoussée, chambre une cartouche **après chaque tir**, comme une vraie arme à pompe.

**Fusil de précision** (à verrou) : chargeur amovible comme les autres. **Après chaque tir**, on manœuvre le verrou : on lève le levier, on le tire en arrière (la douille sort), on le repousse et on le rabaisse pour chambrer la balle suivante.

## 3. Modèle de données (Core, C# pur, testable sans Unity)

| Élément | Contenu | Remarques |
|---|---|---|
| `AmmoType` (enum) | `Pistol9`, `Rifle556`, `Shell12`, `Sniper308` | Il y a un bac par type ; le type sert aussi au HUD et aux futures armes (B7) |
| `MagKind` (enum) | Le modèle de chargeur qu'une arme accepte | Correspond 1 pour 1 à `AmmoType` aujourd'hui ; permettra plus tard deux armes en 9 mm avec des chargeurs différents |
| `WeaponSpec` | + `AmmoType`, `MagKind`, `Feed` (`DetachableMag` / `TubeShells`), `Action` (`SemiAuto` / `Pump` / `Bolt`) | `ReserveAmmo` et `ReloadSeconds` disparaissent. Avec `Pump` ou `Bolt`, la chambre reste vide après chaque tir tant qu'on n'a pas manœuvré |
| `MagazineState` (nouveau) | `MagId Id` (entier unique attribué par l'hôte), `MagKind Kind`, `int Rounds`, `int Capacity`, `MagLocation Where`, `byte Slot` | **L'objet central**. Il applique déjà P2 (identifiant unique) aux chargeurs |
| `MagLocation` (enum) | `InWeapon`, `Chest`, `Hand`, `Dropped` | `Slot` = l'arme (si `InWeapon`), la poche (si `Chest`) ou la main (si `Hand`) |
| `WeaponState` | `AmmoState Ammo` est remplacé par `MagId? Inserted` (ou `int TubeRounds` pour le fusil à pompe), `bool Chambered`, `bool BoltLocked` | |
| `FireMode` | + `Safe`, cran du sélecteur A sur toutes les armes | Le mode est conservé quand l'arme est rangée, même `Safe` ; mode de départ : `Semi` |
| `MagazineLedger` (nouveau) | Tous les chargeurs d'un joueur et les règles : `TakeFromWeapon` (exige `Safe` s'il reste des balles), `Insert`, `TakeFromChest`, `Store`, `TakeFromCrate`, `Drop`, `PickUp`, `Rack`, `LoadShell`, `ConsumeShot` | C'est là que vivent les règles, pas dans les MonoBehaviour. Les tests unitaires portent sur cette classe |
| `ChestLayout` (nouveau) | Positions des poches, `SlotAt(palm)` (poche à allumer), à partir de la tête et du cap du corps | Même principe que `HolsterLayout` (placé d'après le casque, cf. A1). Poches selon les armes portées **sur le corps** (P6 : 3 pour chaque arme longue, 2 pour le pistolet, une cartouchière de 8 pour le fusil à pompe) |
| `AmmoSettings` (nouveau) | `GameMode` (`Real` par défaut), dotation de départ par type (défaut : 3 / 3 / 2 chargeurs, 8 cartouches), chargeurs au sol (`Stay` / `VanishNow` / `VanishAfter` + durée), plafond au sol (12 par joueur) | Fixé par l'hôte, le même pour tous ; affiché plus tard dans la tablette |

**Tir** : il consomme la balle **chambrée**. Une arme semi-automatique rechambre depuis le chargeur s'il reste des balles, sinon la culasse se bloque (`BoltLocked`). Avec une pompe ou un verrou, la chambre reste vide jusqu'à la manœuvre. `AmmoState` reste une simple **vue calculée** pour le HUD (`chargeur+chambre / total au plastron`), ce qui évite de casser d'un coup `AmmoHologram`, `HudLogic`, `WeaponWheel` et `SfxPlayer`.

**Créatif** : les poches marquées *infinies* donnent un chargeur plein à chaque prise et ne se vident jamais. Les balles se décomptent quand même dans le chargeur.

## 4. Autorité réseau (l'hôte fait foi)

- **L'hôte possède le `MagazineLedger`** de chaque joueur et les `AmmoSettings`. Le client envoie des **intentions** : `TakeFromWeaponRpc(main)`, `TakeFromChestRpc(slot, main)`, `InsertRpc(magId)`, `StoreRpc(magId, poche)`, `RackRpc`, `LoadShellRpc`, `TakeFromCrateRpc(type, main)`, `PickUpMagRpc(objet)`. L'hôte vérifie chaque intention : propriétaire du chargeur, emplacement, main libre, type de poche, SÉCU si des balles restent. Il applique ensuite l'intention et publie le nouvel état.
- **Ce qui est publié** : un `NetworkList<MagazineNet>` par joueur (id, type, balles, endroit, emplacement : 6 octets par chargeur, moins de 20 chargeurs) et un `ChamberNet` par arme (chargeur inséré ou cartouches dans le tube, chambrée, culasse bloquée). Ces deux éléments remplacent `AmmoNet`. Tous les joueurs voient ainsi le plastron, les chargeurs en main et les armes des autres.
- **Prédiction locale** comme pour le tir actuel : le propriétaire voit tout de suite le chargeur en main ou inséré. Si l'hôte refuse, il reçoit une resynchronisation (`ResyncAmmoRpc` existe déjà) et l'objet revient à sa place.
- **Tir** : `ServerAccept` refuse le tir en SÉCU ou si la chambre est vide, et consomme la balle dans le ledger de l'hôte.
- **Chargeur au sol** : c'est un objet réseau simulé par l'hôte, sur le modèle de `DroppedWeapon`. L'hôte applique le réglage (reste / disparaît tout de suite / disparaît après un délai) et le plafond (les plus anciens disparaissent). Seul son propriétaire peut le ramasser (cf. B9).
- **Douilles** : physique **locale** comme aujourd'hui. Quand un joueur en attrape une, son état publie « douille tenue dans telle main, de tel type » (`HeldCasingNet` à côté de `GripNet`, écrit par le propriétaire), et les autres la dessinent dans sa main. Au lâcher, un seul message (position, vitesse) permet aux autres de la voir partir ; ensuite chacun la simule chez soi, sans synchronisation.

## 5. Ce que ça change dans le code existant

| Fichier | Changement |
|---|---|
| `Core/Enums.cs` | + `AmmoType`, `MagKind`, `MagLocation`, `GameMode`, `FeedKind`, `ActionKind` ; `FireMode.Safe` |
| `Core/WeaponSpec.cs`, `WeaponCatalog.cs` | + type de munition, modèle de chargeur, alimentation, action (fusil à pompe = `Pump`, fusil de précision = `Bolt`), `Safe` dans les modes de chaque arme ; − réserve et durée de rechargement |
| `Core/AmmoState.cs` | Devient une vue en lecture seule pour le HUD (`Reload`, `CanReload` disparaissent) |
| `Core/WeaponState.cs` | Chargeur inséré ou tube, balle chambrée, culasse bloquée ; mode de départ `Semi` |
| `Core/FireControl.cs` | Suppression du rechargement minuté ; `Tick` consomme la chambre ; aucun tir en `Safe` ; le clic à vide dépend de `Chambered` |
| **Nouveaux Core** | `MagazineState.cs`, `MagazineLedger.cs`, `ChestLayout.cs`, `AmmoSettings.cs` + tests EditMode |
| `Runtime/Net/NetStates.cs` | `AmmoNet` est remplacé par `MagazineNet` et `ChamberNet` ; + `HeldCasingNet` |
| `Runtime/Weapons/PlayerLoadout.cs` | La variable `Ammo` disparaît ; la logique des chargeurs passe dans un **nouveau** `PlayerMagazines` (NetworkBehaviour : ledger de l'hôte et RPC d'intention) |
| `Runtime/Weapons/WeaponFiring.cs` | `ServerReload`, `ServerTickReloads` et `_serverReloadEnd` disparaissent ; B ne sert plus ; A fait le tour SÉCU → modes de tir ; `ServerAccept` passe par le ledger |
| `Runtime/Weapons/WeaponView.cs` + prefabs/générateur | + repères `MagWell` (ou `LoadingPort`), `ChargingHandle` / `Pump` / `BoltHandle` (avec son axe, sa course et sa rotation pour le verrou), `EjectionPort`, et un emplacement pour le chargeur visible |
| **Nouveaux Runtime** | `ChestRig` (plastron, poches visibles chez tous et surbrillance à l'approche, sur le modèle de `HolsterRig`), `MagazineView` (un modèle par `MagKind`), `DroppedMagazine` (sur le modèle de `DroppedWeapon`), `AmmoSettingsHolder` (réglages de l'hôte sur le réseau) |
| `Runtime/Player/HandInteraction.cs` | Nouvelles prises : chargeur dans l'arme, poche, chargeur au sol, levier, pompe, verrou, cartouche, douille. Ordre de priorité à définir face à la prise du canon |
| `Runtime/Range/AmmoCrate.cs` | Réécrit : un bac par `AmmoType`, qui donne un chargeur (ou une cartouche) en main et recycle les chargeurs relâchés au-dessus |
| `Runtime/Fx/Casing.cs`, `FxManager` | Douille attrapable (passage en cinématique quand on la tient), douille montrée chez les autres tant qu'elle est tenue, éjection de la balle chambrée quand on arme |
| `Runtime/Audio/*` | Nouveaux sons : chargeur sorti, chargeur inséré, culasse armée, culasse bloquée, pompe, verrou, cartouche insérée, chargeur qui tombe, clic de SÉCU. `ReloadSequence` disparaît |
| `Runtime/UI/AmmoHologram.cs`, `HudLogic`, `WeaponWheel` | Affichage `29+1 / 90` et « SÛR » ; nombre de balles du chargeur tenu en main |
| Tests PlayMode existants | Ceux qui utilisent `AmmoNet`, `BeginReload` ou `AmmoCrate` sont à adapter étape par étape |

## 6. Étapes livrables (chacune testable dans le casque, jeu toujours jouable)

1. **E1 — Modèle Core et tests.** Ledger, chambre, culasse bloquée, `Safe`, `AmmoType`, `AmmoSettings`. En jeu, B fait encore un échange **instantané** avec un chargeur du plastron (invisible), pour que le jeu reste jouable. *Test* : tests unitaires ; HUD `14+1 / 30` ; un chargeur à moitié vide qu'on remet garde ses balles.
2. **E2 — Réseau.** `MagazineNet` et `ChamberNet` remplacent `AmmoNet` ; RPC d'intention ; resynchronisation en cas de refus. *Test* : 2ᵉ joueur simulé, munitions identiques des deux côtés, tir refusé en SÉCU ou chambre vide.
3. **E3 — Plastron visible et prise en main.** Poches selon les armes portées, surbrillance à l'approche, chargeurs visibles chez tous, prise et rangement à la main.
4. **E4 — SÉCU, retirer et insérer à la main.** Cran SÉCU sur A ; on retire le chargeur à la main (SÉCU exigée s'il reste des balles) ; un chargeur lâché tombe au sol (objet réseau, réglage reste / disparaît / délai, plafond) ; insertion dans le puits ; ramassage au sol. L'échange instantané de E1 disparaît.
5. **E5 — Armer la culasse.** Levier ou culasse à tirer ; culasse bloquée à vide ; éjection de la balle chambrée ; balle visible dans la fenêtre d'éjection et sur le haut du chargeur.
6. **E6 — Douilles attrapables**, vues par tous tant qu'elles sont tenues.
7. **E7 — Modes et bacs.** Créatif ou réel, dotation de départ, un bac par type, recyclage. `AmmoCrate` (bouche-trou) et le rechargement minuté sont retirés.
8. **E8 — Fusil à pompe.** Cartouchière au plastron, cartouches une par une dans le tube, pompe après chaque tir. D'ici là, il garde un chargement simplifié.
9. **E9 — Fusil de précision à verrou.** Verrou à manœuvrer après chaque tir (lever, tirer, pousser, rabaisser). D'ici là, il reste semi-automatique.

## 7. Risques

- **Précision des gestes en VR** : une insertion trop stricte frustre, une insertion trop large paraît magique. Les tolérances (distance, angle, course, rotation du verrou) seront mises en constantes et réglées au test dans le casque. La surbrillance aide.
- **Conflits de prise** : la main de soutien sur le canon est tout près du chargeur, du levier, de la pompe et du verrou. Il faut un ordre de priorité clair dans `HandInteraction` (cf. A5). La règle de la SÉCU évite déjà le retrait accidentel du chargeur.
- **Fusil à pompe et verrou** : manœuvrer après chaque tir change fortement le rythme de ces armes, et la pompe tenue par la main du canon doit rester compatible avec la visée à deux mains. À valider au test (E8, E9).
- **Latence** : sans prédiction locale, l'insertion donnerait une sensation de retard. Avec prédiction, il faut gérer les retours en arrière, qui sont rares (l'hôte et le client sont sur la même machine en solo).
- **Gros changement de modèle** : `AmmoNet` et `AmmoState` sont lus par le HUD, l'audio et les tests. La vue `AmmoState` conservée limite la casse, mais E1 et E2 touchent beaucoup de fichiers.
- **Modèles 3D** : les armes générées n'ont ni chargeur séparé, ni puits, ni levier, ni pompe, ni verrou mobile. Il faut des repères et des maillages simples par arme, à faire dans le générateur de l'éditeur.
- **Objets au sol** : de nombreux chargeurs au sol, chacun un objet réseau, peuvent coûter en performance. D'où le plafond et le réglage de disparition.

## 8. Décisions de l'utilisateur (2026-12-07)

| # | Sujet | Décision |
|---|---|---|
| Q1 | Créatif « infini » | Chargeurs infinis, mais **on recharge toujours**, quel que soit le mode |
| Q2 | Dotation de départ (réel) | **Définie par l'hôte** (paramètre) ; défaut : 3 chargeurs par arme longue, 2 pour le pistolet, 8 cartouches |
| Q3 | Bacs | **Un bac par type de munition** (contenu infini par défaut ; un stock limité pourra devenir un paramètre de l'hôte) |
| Q4 | Chambre | Réaliste (`29+1`, culasse bloquée à vide) ; **balle visible dans la chambre** si possible |
| Q5 | Éjection | **Pas de bouton** : on attrape le chargeur à la main |
| Q5 bis | SÉCU | **Cran du sélecteur de tir (A)** |
| Q5 ter | Sortie d'étui | **Mode conservé**, même SÉCU ; au départ, coup par coup |
| Q5 quater | SÉCU exigée | **Seulement s'il reste des balles** |
| Q6 | Fusil à pompe | **Oui** : cartouches une par une, puis pompe |
| Q7 | Fusil de précision | **Oui** : verrou à manœuvrer après chaque tir |
| Q8 | Douille attrapée | **Vue par tous tant qu'elle est tenue** |
| Q9 | Plastron | **Zones en surbrillance** quand la main approche ; poches selon les armes portées (P6) |
| Q10 | Chargeurs au sol | **Paramètre** : reste, disparaît tout de suite, ou disparaît après un délai |
| Q11 | Mode par défaut | **Réel** |
| Q12 | Plastron sans l'arme | **Les chargeurs restent visibles même sans l'arme** : une poche s'affiche si l'arme est portée, si la poche contient des chargeurs ou si la main en tient un |
| Q13 | Lâcher loin de la plaque | **Le chargeur tombe au sol** (ramassable par son propriétaire seul) ; sur la plaque, il va dans la poche de son type |
| Q14 | Poches | **Une poche par type**, qui contient plusieurs chargeurs, avec un **petit compteur** (`×3`) quand il y en a plusieurs |
| Q15 | Disposition | **Une seule rangée**, groupée par type |
| Q16 | Cartouchière | **Pas avant** le chargement cartouche par cartouche (E8) |
| Q17 | Sons | Sons provisoires pour l'instant ; **de vrais sons de qualité plus tard** |
| Q18 | Propriété | Une **arme** appartient au dernier qui l'a tenue ; **chargeurs et viseurs restent personnels** (jusqu'à nouvel ordre) |
| Q18 bis | Arme d'un autre | Prise **seulement au sol** ; elle arrive avec ses balles : chargeur engagé et cartouche chambrée partent avec elle (le chargeur engagé devient celui du nouveau porteur) |
| Q19 | Deux armes | **Une arme par main**, chacune tire ; réserve supprimée (2 en main, 2 dans le dos, 1 pistolet à la cuisse). Étape à part |
| Q20 | Recharger avec deux armes | **Il faut d'abord ranger ou poser une arme** pour libérer une main : aucun geste spécial (« l'akimbo a ses avantages et ses inconvénients ») |
