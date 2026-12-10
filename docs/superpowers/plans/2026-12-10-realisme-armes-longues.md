# Réalisme plus, armes longues (étape 15.5, suite du pistolet)

**But :** donner au fusil d'assaut et au fusil de précision ce que le pistolet a reçu : une **vraie fenêtre d'éjection**
(un trou dans la carcasse, pas un aplat) et une **chambre creuse** où l'on voit la balle ou l'étui au contrôle de
chambre, la culasse ou le verrou visibles par la fenêtre.

**Spec :** `specs/2026-12-07-synthese-ajouts.md`, ligne 15.5 (validée le 2026-12-10), et `docs/reference-pistolet.md`
pour l'esprit. Le fusil à pompe a déjà une fenêtre qui s'ouvre (a091c79) : on n'y touche que si le même défaut s'y voit.

**Défaut corrigé au passage :** `docs/bugs-mineurs.md`, entrée du 2026-12-10 (balle seule) : au contrôle de chambre du
fusil et du précision, la balle passe devant le cache plaqué sur la carcasse.

## État actuel (WeaponPrefabBuilder)
- Fusil (`Rifle`) : la fenêtre est un aplat caoutchouc (`k.Box(Rub, … RiflePortZ0 …)`, x 0,0120). La culasse mobile
  (`carrier`) est une plaque devant cet aplat. La balle de chambre est à x 0,0115, juste devant le fond.
- Précision (`Sniper`) : même principe (aplat à x 0,0158, plaque `port` du verrou, balle à x 0,0150).
- Constantes : `RiflePortZ0 = 0.001`, `RiflePortLength = 0.058`, `RiflePortY = 0.0765` ; `SniperPortZ0 = −0.004`,
  `SniperPortLength = 0.058`.

## Tâches

### Tâche 1 : contrat (tests rouges, session principale ou agent)
- `Tests/EditMode/OpenPortTests.cs`, pour Rifle et Sniper :
  - `Prefab_Port_IsARealHole` : un rayon tiré de l'extérieur à droite (x +0,10) vers le centre de la fenêtre, culasse
    reculée (`ShowAtRest` avec une chambre ouverte, ou pose de `ActionMoving` à la course maximale), ne rencontre pas
    la carcasse avant x 0 (on voit dedans).
  - `Prefab_PressCheck_RoundSeenThroughPort` : au contrôle de chambre (culasse entrouverte), le premier objet touché
    par un rayon vers la balle de chambre est la balle elle-même, à l'intérieur de la carcasse (x de la balle < x de
    la paroi).
  - `Prefab_BoltClosed_PortShowsBolt` : culasse fermée, le rayon touche la culasse mobile (enfant d'`ActionMoving`) et
    non le vide.

### Tâche 2 : modèle (agent avec Unity)
- Carcasse supérieure du fusil en parois, comme la glissière du pistolet : partie pleine, parois avec la fenêtre
  droite découpée, partie pleine. La culasse mobile devient un bloc cylindrique (corps de culasse + porte-culasse)
  qui recule dans la carcasse et se voit par la fenêtre. Le cache de culasse reste un volet ouvert contre la carcasse,
  sous la fenêtre.
- Précision : boîte de culasse creuse, fenêtre découpée en haut à droite, corps de verrou cylindrique visible qui
  recule avec le levier ; la balle se voit verrou ouvert.
- Balle de chambre ramenée dans l'axe du canon (x 0), visible par la fenêtre, et non plus devant la carcasse.
- Les zones de prise, repères (`ChamberPort`, `EjectionBolt`), courses et cotes de tir ne changent pas.
- Photos `VisualPreview` : fusil et précision, culasse fermée, contrôle de chambre et culasse reculée, vus de
  droite et de la fenêtre.

### Tâche 3 : intégration
- Construire, passer les deux suites et la tâche 1 au vert, faire les photos.
- Rayer la ligne du bug mineur, commit, avance rapide de master. Liste de vérification au casque dans le résumé.
