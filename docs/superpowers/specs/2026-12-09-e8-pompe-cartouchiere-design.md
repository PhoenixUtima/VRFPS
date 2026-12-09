# E8 — Fusil à pompe manœuvré à la main et cartouchière (conception)

Date : 2026-12-09. Branche : `feat/pompe` (depuis `feat/proto-vr` = `231ab29`).

## Intention

Le fusil à pompe se manie comme un vrai : on charge les cartouches une par une, prises sur une cartouchière, et on
pompe après chaque tir. C'est la suite des chargeurs (E1-E4) et de la culasse du pistolet. Le but est le réalisme et
le moins de boutons possible : plus de B pour recharger le fusil à pompe.

## Décidé par l'utilisateur

- 2026-12-08 :
  - cartouchière à la **hanche gauche** (droite pour un gaucher), **8 cartouches** ;
  - **une cartouche par prise** ;
  - la cartouche **entre par-dessous** dans le tube, **toute seule dès qu'on l'approche** de la fenêtre de chargement ;
  - **éjection à droite** ;
  - **pompe après chaque tir**.
- 2026-12-09 :
  - **Pompe (choix A)** : la main posée sur le garde-main *est* la pompe. Reculer puis repousser la main manœuvre la
    pompe. La visée à deux mains continue de marcher.
  - **Cartouche lâchée (choix A)** : lâchée près de la cartouchière, elle y retourne ; lâchée ailleurs, elle tombe et
    elle est **perdue**.
- Règles générales déjà en place : l'hôte fait foi ; une arme manuelle refuse un second tir sans manœuvre (clic à
  vide) ; une balle chambrée éjectée par une manœuvre est perdue ; Core sans Netcode ni MonoBehaviour.

## Objectifs

1. Le tir laisse une douille dans la chambre. La gâchette ne fait plus qu'un clic à vide tant qu'on n'a pas pompé.
2. Reculer la pompe d'au moins 6 cm éjecte la douille (ou la cartouche chambrée, perdue) à droite. La repousser
   jusqu'au bout chambre la cartouche suivante du tube.
3. La main libre prend une cartouche à la cartouchière. Approchée sous la boîte de culasse de l'arme tenue par l'autre
   main, la cartouche entre dans le tube (si le tube n'est pas plein).
4. Tout est vu par les autres joueurs : position de la pompe, cartouche en main, cartouches de la cartouchière, douille
   éjectée.
5. B ne recharge plus le fusil à pompe. Il ne fait plus rien sur aucune arme.

## Hors champ

- Verrou du fusil de précision (E9), culasse du fusil d'assaut, culasses « toute la pièce prenable » pour les autres
  armes : plus tard.
- Cartouches au sol ramassables (choix B écarté) ; caisse de munitions ; regarnir la cartouchière.
- Collisions et zone de prise des armes tenues (chantier noté pour plus tard).

## À éviter (échec même si « ça marche »)

- Une pompe qui tremblote ou s'ouvre toute seule pendant qu'on vise à deux mains.
- Une arme qui se tord ou qui saute quand la main recule pour pomper.
- Une cartouche qui entre dans le tube alors que la main passe simplement près de l'arme pour viser. Elle n'entre que
  si cette main tient une cartouche.
- Une main affichée qui reste au garde-main pendant que la pompe recule.

## Approches envisagées

| Approche | Pour | Contre |
|---|---|---|
| **Retenue : réutiliser la culasse du pistolet.** `ActionStroke` mesure la course, `ActionAnimator` affiche la pièce, `PlayerMagazines.RequestRack` chambre. Une source de course de plus : la main du canon. | Peu de code nouveau ; mêmes règles (seuil, éjection, chambrage) déjà testées ; affichage chez les autres déjà fait (`ActionNet`). | `ActionGrip` gère deux sources de course : glissière attrapée, ou pompe tenue par la main du canon. |
| Un système de pompe entièrement séparé | Indépendant du pistolet | Logique dupliquée (seuil, ressort, réseau), deux endroits à régler |

L'utilisateur a laissé les choix techniques. Retenu : la première.

## Conception

### 1. Règles des munitions (Core, `MagazineLedger`)

- `ActionRules.ByHand(Shotgun)` devient vrai : l'arme se manœuvre à la main.
- `ChamberState.Spent` est un nouveau champ (douille vide en chambre), publié dans `ChamberNet` (bit 4).
- `ConsumeShot` sur le fusil à pompe : `Chambered = false` et `Spent = true`, sans reprise de cartouche. Un second
  appui reste refusé tant que `Spent` est vrai ou que la chambre est vide.
- `Rack` (à la fermeture de la pompe) :
  - éjecte la douille (`EjectedSpent`) ou la cartouche chambrée (`EjectedLive`, perdue) ;
  - puis reprend une cartouche du tube.
  - Le fusil à pompe ne reste jamais bloqué ouvert (`BoltLocked` toujours faux).
- `QuickSwap` / `CanQuickSwap` : toujours faux. B ne fait plus rien.
- La pompe neuve (apparition, `RefillAll`) reste comme aujourd'hui : 7 cartouches dans le tube et 1 chambrée.
- Cartouches en main, une par main au plus (`ShellInHand(hand)`) :
  - `TakeShell(hand)` : refusé si la main tient déjà une cartouche ou un chargeur, ou si la cartouchière est vide. En
    réel, la cartouchière perd une cartouche ; en créatif, elle n'en perd pas.
  - `LoadShell(weapon, hand)` : refusé si le tube est plein, si l'arme n'est pas à tube ou si la main n'a pas de
    cartouche. La cartouche passe dans le tube. On peut charger la pompe ouverte ou fermée.
  - `ReturnShell(hand)` : la cartouche retourne dans la cartouchière (créatif : elle disparaît).
  - `DropShell(hand)` : la cartouche est perdue.
- Réseau : les cartouches en main sont publiées par l'hôte (deux bits dans un octet à côté de `ChestShells`).

### 2. La pompe (propriétaire, `ActionGrip`)

- Active quand la main du canon (`GripModel.BarrelHand`) et la main de tir tiennent le fusil à pompe. Pas besoin de
  geste à part.
- Course = écart de référence − écart actuel entre les deux mains, mesuré le long de l'axe de l'arme. L'écart de
  référence est pris quand la main du canon saisit l'arme, pompe à sa position du moment.
- **Zone morte de 1 cm** : sous 1 cm, la pompe ne bouge pas, pour ne pas trembloter pendant qu'on vise.
- Les seuils sont ceux de `ActionRules.For(Shotgun)` : ouverture à 6 cm, course maximale de 8,5 cm.
- Au seuil, la douille ou la cartouche est éjectée à droite. Au retour en place, `RequestRack`.
- **Main du canon lâchée** : la pompe reste où elle est (pas de ressort, comme une vraie pompe). La reprendre repart de
  cette position.
- **Arme qui quitte la main** (rangée, lâchée) en pleine manœuvre : la pompe revient en place. Elle chambre si le seuil
  a été franchi, comme le pistolet.
- Gâchette sans effet tant que la pompe n'est pas en place (règle existante `ActionGrip.IsOpen`).
- La visée à deux mains garde sa formule. La direction main de tir → main du canon ne change pas quand la main recule
  le long de l'axe.
- Sons : `PumpRack` à l'ouverture et à la fermeture (provisoire).

### 3. Le modèle du fusil à pompe (`WeaponPrefabBuilder`)

- La pompe devient une pièce mobile à part (`ActionMoving`, axe vers l'arrière). Le garde-main, la zone du canon
  (`BarrelZone`) et le repère `BarrelPoint` restent attachés à la pompe, pour que la main affichée la suive.
- Nouveau repère `LoadingPort` (fenêtre de chargement, sous la boîte de culasse, devant le pontet).
- Le port d'éjection est à droite, déjà utilisé par les douilles au tir. Au tir, plus de douille : elle sort au
  pompage.
- Pas de zone `ActionZone` sur le fusil à pompe : la main libre qui touche la pompe prend le canon, ce qui active la
  pompe.

### 4. La cartouchière (`ShellBandolier`, nouveau, et `BandolierLayout` en Core)

- Position :
  - hanche gauche (droite pour un gaucher, `HolsterRig.LeftHanded`) ;
  - déduite de la tête et du cap du corps, comme l'étui de cuisse ;
  - suit l'accroupissement (`EyeHeight`).
- Visuel : une bande de 8 passants, avec les cartouches visibles. En réel, elle en montre autant qu'il en reste (au
  plus 8). En créatif, toujours 8.
- Prise : gâchette latérale, main libre (ni arme ni chargeur) à portée de la bande. Une cartouche passe en main. Ordre
  `GrabOrder.Shells = 450`, déjà réservé.
- Cartouche en main : affichée dans la main chez tous, d'après l'état publié. Chez le propriétaire, elle s'affiche tout
  de suite (prédiction).
- Entrée auto : chez le propriétaire, chaque image, si la main qui tient une cartouche passe à moins de 4 cm du
  `LoadingPort` du fusil à pompe tenu par l'autre main, et que le tube n'est pas plein : `RequestLoadShell`, son
  `ShellInsert`, vibration.
- Lâcher :
  - à portée de la cartouchière : elle y retourne ;
  - ailleurs : elle tombe (effet visuel chez tous, sans objet réseau) et elle est perdue.

### 5. Réglages de la page Joueur (proposition, l'utilisateur peut refuser)

Trois réglages personnels, sur le modèle de ceux de l'étui, gardés d'une partie à l'autre (`PlayerPrefs`) :
- **Cartouchière : hauteur** ;
- **Cartouchière : écart** (distance au milieu du corps) ;
- **Cartouchière : sensibilité** (distance de prise).

Ils passent par `BodyFit`.

### 6. Tests

- EditMode :
  - règles du ledger : tir, `Spent`, second tir refusé, `Rack` douille ou cartouche, cartouches prises, chargées,
    rendues, perdues, créatif ;
  - course de la pompe (zone morte, seuil) ;
  - `BandolierLayout` (côté gaucher, prise, accroupi).
- PlayMode :
  - pomper au doigt simulé chambre, chez l'hôte et chez un client ;
  - cartouche prise puis approchée sous l'arme : elle entre dans le tube ;
  - cartouche lâchée ailleurs : elle est perdue ;
  - pompe active pendant la visée à deux mains, sans dérive de la visée ;
  - le prefab régénéré a `LoadingPort` et la pompe mobile.
- Captures avant/après du fusil à pompe (pompe ouverte, cartouchière).
- Vérification au casque par l'utilisateur, en dernière tâche.

## Laissé au constructeur (choix de l'assistant, à vérifier au casque)

- Place de la cartouchière par défaut, à caler au casque (point de départ : 18 cm
  à gauche de l'axe, 5 cm devant, 0,75 m sous les yeux, mis à l'échelle de l'accroupissement).
- Portée de prise de la cartouchière : 12 cm. Portée de retour : la même.
- Distance d'entrée sous l'arme : 4 cm.
- Dotation au-delà de 8 (le menu permet jusqu'à 16) : la bande montre 8 cartouches au plus, le reste compte quand même
  et reste visible au compteur.
- Forme de la cartouche en main : celle de la douille du fusil à pompe, avec son culot laiton.
