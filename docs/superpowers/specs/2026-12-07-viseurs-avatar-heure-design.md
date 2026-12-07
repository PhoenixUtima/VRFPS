# Viseurs, heure de la journée, avatar, nouvelles armes — dossier de conception

Date : 2026-12-07 · Branche : `feat/proto-vr` · État : **à valider par l'utilisateur, aucun code écrit**
Sources : `plans/2026-12-07-retours-test-complet.md` (B1, B7, B8, P2, P5, P7) et le code actuel.

---

## 0. Ce qui existe aujourd'hui (constat)

- **Viseurs** : 4 types (`Optic` : RedDot, Holo, Scope4x, Scope8x). Un viseur est un *type*, pas un objet :
  `OpticInventory` = liste de types ; `WeaponState.Optic` = un type ; `WeaponSlotNet` envoie ce type.
  Détaché, un viseur « retourne à l'inventaire » (abstrait) et ne tombe pas.
- **Point rouge / holo** (`ReflexSight.shader`) : réticule calculé par œil d'après l'angle avec l'axe du viseur
  (stéréo instancié, juste dans les deux yeux, coût nul en plus). Il ne sait dessiner que des formes **rondes**
  (point, anneau) car il n'utilise qu'un angle, pas une position 2D. Couleur dans le *matériau partagé*.
- **Lunettes** : une seule `ScopeCamera` mono (768–1024 px, sans post-traitement, texture LDR) filme pour les
  deux yeux — un seul rendu en plus quel que soit le nombre d'yeux. Bonne base pour thermique et nocturne.
- **Lumière** (`RangeLighting`) : figée à la génération (soleil 17°, ambiance trilight, brouillard, sonde
  de reflets rendue une fois). Rien ne change en jeu.
- **Avatar** (`PlayerAvatar`) : tête + 2 mains synchronisées ; cube de tête caché chez soi ; gants articulés.
  Pas de corps.
- **Armes** : `WeaponId` à 4 valeurs, `LoadoutNet` à **4 emplacements fixes** (`_s0.._s3`, `_l0.._l3`) ;
  les identifiants d'armes sont cités en dur dans ~12 fichiers d'exécution/éditeur et ~11 fichiers de tests.
  `WeaponPrefabBuilder` n'est pas un générateur paramétrique : une **fonction écrite à la main par arme**
  (~60 lignes de `MeshKit` : boîtes chanfreinées, tours, extrusions, rail, garde-main, poignée) + des cotes
  (`Shape`) + des repères standard (GripPoint, BarrelPoint, Muzzle, RailStart/End, zones de prise).

Rendu : OpenXR en **Single Pass Instanced**, MSAA 4x, HDR, post-traitement ACES + bloom, PC → Quest par Link.

---

## 1. Viseurs

### Intention / expérience joueur
Les viseurs deviennent de **vrais objets** : on en prend un sur un présentoir, on le monte, on l'arrache, il
tombe s'il est lâché, on peut en avoir plusieurs du même type. Chaque exemplaire garde ses réglages
(couleur, réticule, luminosité). La nuit, thermique et vision nocturne prennent tout leur sens.

### 1a. Couleur et réticules (petit, indépendant)
- **Shader** : ajouter les coordonnées 2D angulaires (projection de la direction œil→fragment sur les axes
  droite/haut du viseur, en degrés). Elles permettent toutes les formes : point, cercle + point, croix,
  chevron, triangle. Toujours calculé par œil → reste sur la cible, coût négligeable.
- **Réglages par exemplaire** via `MaterialPropertyBlock` (couleur, type de réticule, luminosité) au lieu
  du matériau partagé. Rouge `(1, 0.12, 0.06)`, vert `(0.2, 1, 0.25)`.
- **Tailles adaptées au casque** : un vrai point de 2 MOA ferait moins d'un pixel en VR ; on garde des tailles
  lisibles (le point actuel ≈ 0,1° de rayon ≈ 2 px).
- **Luminosité automatique** selon l'heure (sinon le point « bave » dans le bloom la nuit), réglable à la main.
- **Interaction** : boutons sur le viseur (le holo en a déjà 3 modélisés) — l'autre main touche le bouton +
  gâchette : appui court = réticule suivant, appui long = couleur, bouton +/− = luminosité. Marche avant la tablette.

### 1b. Viseurs physiques, plusieurs exemplaires, limite de 4
- **Prérequis : P2 (identifiant unique par objet).** `OpticItem { Id, Type, Couleur, Réticule, Luminosité }` ;
  `WeaponState.Optic` devient une référence d'item ; `WeaponSlotNet` ajoute l'Id (+ couleur pour les autres joueurs).
- **`DroppedOptic`** calqué sur `DroppedWeapon` (Rigidbody, NetworkTransform autorité hôte, propriétaire).
  Arraché du rail puis lâché, ou lâché hors du rail → il tombe avec la vitesse de la main.
  Ramassage : `HandInteraction` cherche déjà l'arme au sol la plus proche ; on étend aux viseurs.
- **Source** : un **présentoir par stand** (un exemplaire de chaque type, réapparaît quand on le prend).
- **Limite (4 par défaut, réglable au menu)** : nombre de viseurs **au sol** par joueur ; au 5ᵉ, le plus ancien
  disparaît (fondu court). Tombé hors du monde → disparaît.
- Un viseur au sol n'active jamais la caméra de lunette (seul celui monté sur l'arme en main, comme aujourd'hui).

### 1c. Vision nocturne et thermique
Deux nouveaux types ajoutés **à la fin** de l'énum (`NightVision`, `Thermal`) : ce sont des lunettes qui
réutilisent `ScopeCamera` (un seul rendu mono pour les deux yeux, comme aujourd'hui).

| | Vision nocturne (×4 proposé) | Thermique (×3 proposé) |
|---|---|---|
| Rendu caméra | scène normale, texture **HDR** (ARGBHalf, sinon bandes à fort gain) | 2ᵉ *renderer* URP sur la caméra de lunette : passe `RenderObjects` avec matériau de remplacement « chaleur », fond froid |
| Lentille | luminance × gain auto, phosphore vert (ou blanc), grain animé, vignette, halo des lumières | palette blanc-chaud / noir-chaud (bouton), légère floue + bruit |
| Données | aucune | composant `HeatSource` (valeur par objet) : joueurs 1,0 ; canon chauffe au tir puis refroidit ; douilles fraîches ; plaques touchées ; sol plus chaud le jour (lié à l'heure) |
| Coût | ≈ coût d'une lunette actuelle | **moins** qu'une lunette (shader sans éclairage, sans ombres) |

Le thermique n'a d'intérêt qu'avec des sources de chaleur : joueurs en multi, bots plus tard, et des
**silhouettes chaudes** sur les cibles du stand. Des lunettes NV « sur le casque » (vue entière) sont possibles
mais coûtent une passe plein écran dans les deux yeux : à garder pour plus tard.

### P7 (dézoom à l'envers sur point rouge / holo)
En vrai, un viseur collimaté vu de face ne montre rien (juste la vitre). **Je recommande de ne pas faire P7** :
pas de gain de jeu, et le quad est déjà invisible de face (Cull Back).

---

## 2. Heure de la journée

- **`Core/SunMath`** (pur, testable) : heure → direction du soleil (arc simplifié, latitude fixe), et dégradés :
  couleur/intensité de la lumière, 3 couleurs d'ambiance, couleur du brouillard, exposition.
- **`Runtime/Range/TimeOfDay`** : `NetworkVariable<float>` heure (écrite par l'hôte), appliquée chez chacun :
  lumière principale, `RenderSettings` (ambiance, brouillard), exposition du volume, luminosité des réticules,
  chaleur du sol pour le thermique. Le ciel procédural suit déjà `RenderSettings.sun`.
- **Nuit** : une **seule** lumière directionnelle qui joue le soleil le jour et la lune la nuit (bleutée, faible) →
  une seule carte d'ombres, pas de lumière en plus. Ciel procédural sans étoiles : ciel d'étoiles en option.
- **Projecteurs de stand** (4–6 spots sans ombre) pour pouvoir jouer la nuit ; la NV prend son sens loin d'eux.
- **Sonde de reflets** : passer en « par script », re-rendue seulement quand l'heure change, faces étalées sur
  plusieurs images (évite un à-coup visible en VR).
- `RangeLighting.Build` fournit les valeurs par défaut (l'heure actuelle ≈ 17 h) au lieu de valeurs figées.
- **Risque Link** : l'encodage vidéo de Link fait des **blocs et des bandes dans les zones sombres**. Nuit de
  pleine lune « lisible » par défaut, *dithering* activé la nuit, nuit noire en option.

---

## 3. Avatar du joueur

### Intention
Se voir en baissant les yeux (torse, bras qui rejoignent les gants, jambes), et voir les autres joueurs comme
des corps et non plus un cube et deux mains.

### Approche
- **Corps en segments rigides générés** (comme armes et gants : maillages `MeshKit`, pas de peau, pas d'asset
  externe) : casque, torse avec **plaque porte-chargeurs** (sert directement à B4), bassin, bras, avant-bras,
  cuisses, tibias, bottes. ~5–8 k triangles, 2–3 matériaux, projette son ombre (gros gain de présence).
- **Solveur maison dans `Core`** (testable en EditMode, sans Animator ni Animation Rigging) :
  - torse sous la tête (cou), lacet du torse qui suit la tête avec zone morte (~40°) et la direction des mains ;
  - **bras : IK analytique 2 os** épaule → coude → poignet, coude orienté vers le bas/l'extérieur ; cible = le
    **poignet du gant affiché** (pas la manette) pour que le bras suive la main posée sur le canon ;
  - **jambes** : pieds plantés, pas procédural quand le bassin s'éloigne, genoux pliés (IK 2 os jusqu'au sol)
    quand on s'accroupit ;
  - **taille calibrée** au démarrage (hauteur du casque debout), bouton « recalibrer » au menu.
  - **Accroupissement : un seul signal pour l'avatar et l'étui de cuisse.** Le signal existe déjà depuis b8e79df :
    `HolsterRig.EyeHeight` (NetworkVariable écrite par le propriétaire depuis le rig XR, hauteur debout calibrée)
    et `HolsterRig.StandRatio`. L'avatar lit **ce même signal** (pas de deuxième mesure), pour que bassin, genoux
    et étui descendent ensemble. À l'étape A2, le déplacer dans un composant commun (par ex. `BodyHeight` sur le
    joueur) lu par `HolsterRig` et par le solveur du corps.
- **Réseau : rien à ajouter.** Chaque client résout le corps à partir de la tête et des mains déjà synchronisées.
- Chez soi : tête et cou cachés, torse légèrement reculé pour ne pas voir l'intérieur.

### Ressemblance par la caméra du Quest — réponse franche
- Un jeu **PC via Link n'a pas accès aux images des caméras du Quest**. L'accès caméra de Meta (Passthrough
  Camera API) est réservé aux applis **Android natives** sur Quest 3/3S ; via Link, le passthrough (outil de
  développement) est composé par Meta, l'appli ne reçoit jamais les pixels. *(État à notre connaissance fin 2026.)*
- Même en natif, les caméras regardent vers l'extérieur : il faudrait retirer le casque et le tourner vers soi.
- Et en vue à la 1ʳᵉ personne on ne voit **jamais son propre visage** : la ressemblance ne sert qu'aux autres en multi.
- Alternatives : (a) **personnalisation manuelle** (teinte de peau, cheveux/barbe, couleur de tenue, casque oui/non)
  — recommandé ; (b) photo par webcam PC avant de mettre le casque → couleurs de peau/cheveux seulement
  (un visage photo plaqué sur une tête simple donne un résultat dérangeant) ; (c) Meta Avatars SDK : avatar
  dessin animé, lourd, lié à la plateforme Meta — déconseillé.

---

## 4. Plus d'armes

**Ce que permet le générateur aujourd'hui** : des armes de belle facture, mais chacune demande une fonction de
modèle à la main + cotes + fiche `WeaponCatalog` + son (`GunSynth`/`SoundCatalog`) + effets (`FxRules`) + recul
(`RecoilSway`) + poses de main, et surtout **`LoadoutNet` est limité à 4 armes**. Il faut d'abord :
1. **Généraliser** `WeaponId`/`LoadoutNet` à N armes (à faire avec P2, identifiants uniques) ;
2. **Générateur par pièces** (carcasse, crosse, garde-main, canon, chargeur, poignée, mire) assemblées par des
   données → une arme ≈ 20 lignes de données. À faire avant la 6ᵉ arme.

**Ordre recommandé** (sans marques, formes génériques) :
1. **Pistolet-mitrailleur** — compact, rafale rapide, utilisable à une main : rien de nouveau à inventer.
2. **Fusil semi-auto de tireur (DMR)** — entre fusil d'assaut et précision, idéal avec la ×4 / thermique.
3. **Fusil à verrou** et **pompe manuelle** — après le rechargement manuel (B3) : armer à la main est le vrai
   plaisir VR. (Le fusil de précision et le fusil à pompe actuels tirent sans action manuelle.)
4. Plus tard : revolver (rechargement par barillet), mitrailleuse légère.

---

## 5. Impact sur le code existant

| Zone | Changement |
|---|---|
| `ReflexSight.shader` | coordonnées 2D, `_ReticleType`, luminosité ; valeurs par `MaterialPropertyBlock` |
| `ScopeLens.shader` | mots-clés de lentille `NV` / `THERMAL` + palette |
| `Enums.Optic`, `OpticView`, `OpticMount.Prefabs`, `ScopeCamera` | 2 types en fin d'énum, tableau dimensionné sur l'énum, texture HDR pour NV, renderer thermique |
| `OpticInventory`, `WeaponState`, `WeaponSlotNet` | items à identifiant (P2) |
| `RailMount`, `HandInteraction` | lâcher → `DroppedOptic` ; ramasser au sol |
| Nouveaux | `DroppedOptic`, présentoir, `HeatSource`, `TimeOfDay`, `Core/SunMath`, `Core/TwoBoneIK`, solveur et maillage du corps |
| `OpticPrefabBuilder` | corps NV et thermique (boîtier épais, compartiment pile) |
| `RangeLighting`, `RangeDecor` | valeurs par défaut au lieu de figées, sonde par script, projecteurs, renderer thermique dans l'asset URP |
| `PlayerAvatar`, `PlayerPrefabFactory`, `HandVisual` | racine du corps, tête casquée pour les autres, poignet exposé comme cible d'IK |
| `WeaponId`, `LoadoutNet`, `WeaponPrefabBuilder` + ~23 fichiers | passage à N armes ; générateur par pièces |

---

## 6. Étapes livrables et testables

| # | Étape | Dépend de | Tests |
|---|---|---|---|
| V1 | Couleur + réticules + luminosité, boutons sur le viseur | — | EditMode : cycle des réglages ; PlayMode : bloc de propriétés appliqué ; casque : réticule net dans les 2 yeux |
| H1 | Heure fixe choisie (préréglages), lune, projecteurs, sonde | — | EditMode : soleil haut à 12 h, sous l'horizon à 0 h ; PlayMode : l'heure change `RenderSettings` chez un client |
| A1 | Torse + bras en IK + plaque porte-chargeurs | (avec B4) | EditMode : IK atteint la cible, coude jamais inversé ; casque : bras qui suivent sur poignée et canon |
| V2 | Viseurs physiques, présentoir, limite 4 | P2 | EditMode : limite et ordre de disparition ; PlayMode : un viseur lâché tombe et reste au sol, le 5ᵉ efface le plus ancien |
| V3 | Lunette vision nocturne | H1 | PlayMode : texture HDR, gain ; casque : lisible de nuit, saturée de jour |
| V4 | Lunette thermique + sources de chaleur | H1, V2 | PlayMode : canon plus chaud après tir ; casque : silhouette blanche sur fond froid |
| A2 | Jambes, accroupi (signal `EyeHeight`/`StandRatio` partagé avec l'étui, déplacé dans un composant commun) | A1 | EditMode : pied planté tant que le bassin bouge peu ; bassin et étui descendent du même rapport |
| A3 | Personnalisation (peau, tenue, casque) | tablette B6 | PlayMode : couleurs vues par l'autre client |
| W0 | N armes + générateur par pièces | P2 | tests existants passés à N armes |
| W1–W2 | Pistolet-mitrailleur, puis DMR | W0 | fiches, recul, son, prise en main |

---

## 7. Risques

- **Performance (rendu sur le GPU du PC, puis encodage Link)** : une seule caméra de lunette active à la fois
  (règle actuelle conservée) ; projecteurs sans ombre et peu nombreux (limite de lumières par objet en Forward) ;
  sonde re-rendue seulement au changement d'heure.
- **Nuit et compression Link** (blocs, bandes) — voir §2.
- **P2 est un gros changement** touchant beaucoup de fichiers et de tests ; il conditionne V2, V4 et W0.
- **IK** : coudes peu naturels et bras trop courts/longs → calibrage, étirement limité à ~5 %, sinon la main
  garde la position de la manette.
- **Corps vu de l'intérieur** ou traversant l'arme épaulée → recul du torse, cou caché.
- **Thermique** sans sources de chaleur = écran gris : prévoir des cibles chaudes dès V4.

---

## 8. Questions à l'utilisateur (avec ma recommandation)

1. **Réglage du réticule et de la couleur** : boutons sur le viseur, ou dans le menu ?
   → *Boutons sur le viseur* (court = réticule, long = couleur), comme en vrai, et ça marche avant la tablette.
2. **Réticules proposés** : point rouge = point, point + cercle, chevron ; holo = cercle + point, cercle + croix,
   triangle, fer à cheval. Ça vous va ? → *Oui, on pourra en ajouter facilement.*
3. **P7 (dézoom à l'envers sur point rouge / holo)** : → *Ne pas le faire* (un viseur vu de face ne montre rien).
4. **D'où viennent les viseurs** : présentoir par stand, et la roue des viseurs actuelle ?
   → *Présentoir par stand ; la roue reste seulement en mode créatif.*
5. **La limite de 4** compte-t-elle les viseurs au sol seulement, par joueur ? → *Oui : au sol, par joueur, le
   plus ancien disparaît.*
6. **Multijoueur** : peut-on ramasser le viseur d'un autre ? → *Non, même règle que les armes (chacun les siens).*
7. **NV et thermique** : lunettes à grossissement (NV ×4, thermique ×3) ou viseurs ×1 ? Et lunettes NV sur le
   casque ? → *Lunettes d'abord ; NV sur casque plus tard (coût plein écran dans les 2 yeux).*
8. **Heure** : fixe choisie au menu, ou cycle qui défile ? → *Fixe avec préréglages (aube, midi, 17 h actuel,
   crépuscule, nuit de pleine lune, nuit noire) ; cycle accéléré en option plus tard.*
9. **Noirceur de la nuit** : → *Pleine lune lisible par défaut* (Link compresse mal le très sombre), nuit noire en option.
10. **Style de l'avatar** : → *Soldat simple en segments, casque, plaque porte-chargeurs, couleur de tenue au menu.*
11. **Se voir soi-même** : corps entier, ou bras seulement ? → *Corps entier sans la tête, option « mains seules ».*
12. **Ressemblance** : → *Abandonner la caméra du Quest (impossible via Link) ; personnalisation manuelle.*
13. **Ordre dans P1** : faire le torse de l'avatar (A1) **avec** le plastron porte-chargeurs (B4), puisque c'est
    la même pièce ? → *Oui* ; V1 et H1, petits et indépendants, peuvent se glisser tôt ; V2/V3/V4 après P2.
14. **Armes à ajouter en premier** : → *Pistolet-mitrailleur, puis DMR ; verrou et pompe manuelle après B3.*
15. **Générateur d'armes par pièces** avant la 6ᵉ arme ? → *Oui, en même temps que le passage à N armes (P2).*
