# Viseurs : couleur et réticules réglables par les boutons du viseur (étape 10, V1)

Date : 2026-12-07 · Branche : `feat/viseurs-reglages` (depuis 06f5038)
Sources : `specs/2026-12-07-synthese-ajouts.md` (étape 10, questions 16-17), `specs/2026-12-07-viseurs-avatar-heure-design.md` (§1a, V1).

## Ce qu'on obtient
- Point rouge : **point**, **point + cercle**, **chevron**. Holo : **cercle + point**, **cercle + croix**, **triangle**, **fer à cheval**.
- Couleur **rouge** `(1, 0.12, 0.06)` ou **verte** `(0.2, 1, 0.25)`.
- Main libre (ou en prise libre) au contact du bouton du viseur monté sur l'arme en main + **gâchette principale** :
  appui court (< 0,5 s, au relâchement) = réticule suivant ; appui long (0,5 s atteintes, sans attendre le relâchement) = couleur suivante.
  Vibration à chaque changement. La main de la poignée (tir) et la main du canon (hologramme des munitions) ne règlent pas.
- Réglages **propres à chaque exemplaire**, appliqués par `MaterialPropertyBlock` sur la vitre (le matériau partagé ne change pas).
  Aujourd'hui un joueur a un seul exemplaire de chaque type : le réglage est rangé par type de viseur et par joueur ;
  l'étape 11 (viseurs physiques, identifiants) le rattachera à l'objet.
- Les autres joueurs voient le même réticule (petite variable réseau, 4 octets, écrite par le propriétaire).
- Hors champ : viseurs physiques (étape 11), luminosité (+/−, auto selon l'heure : avec l'heure, étape 12), lunettes.

## Découpage (TDD à chaque étape)
1. **Core/SightReticles** (pur) : listes de réticules par viseur, réticule par défaut, suivant, couleur suivante, couleur RVB,
   rayon du cercle ; **Core/SightSettings** (réglages d'un viseur) et **SightSettingsBook** (réglages par viseur) ;
   **Core/PressTimer** (appui court / long). → EditMode.
2. **Shader ReflexSight** : coordonnées angulaires 2D (droite / haut du viseur), `_ReticleType`, formes par distances signées
   (point, cercle, segments, triangle, arc), anticrénelage `fwidth`. Calcul toujours par œil. → EditMode : propriétés présentes.
3. **Runtime/Sights/SightLook** : applique les réglages à une vitre (bloc de propriétés). **SightTuning** (sur le joueur) :
   réglages du propriétaire + `NetworkVariable<SightSettingsNet>`, appui sur la gâchette au contact du bouton, application à
   l'optique montée chez tous les clients. **OpticView.Button** (repère du bouton). → PlayMode (hôte seul + deux joueurs).
4. **OpticPrefabBuilder** : repère `Button` (holo : bouton du milieu à l'arrière ; point rouge : bouton latéral), réticule par
   défaut dans le matériau ; `PlayerPrefabFactory` ajoute `SightTuning`. Régénération (`SceneBuilder.BuildAll`), bruit annulé.
5. Suites complètes, README (commandes), commit.

## Fichiers touchés
Nouveaux : `Core/SightReticles.cs`, `Core/PressTimer.cs`, `Runtime/Sights/SightLook.cs`, `Runtime/Sights/SightTuning.cs`,
`Runtime/Sights/SightSettingsNet.cs`, tests EditMode/PlayMode. Modifiés : `Shaders/ReflexSight.shader`, `Runtime/Sights/OpticView.cs`,
`Editor/OpticPrefabBuilder.cs`, `Runtime/Net/PlayerPrefabFactory.cs`, `Tests/PlayMode/TestTemplates.cs`, README, prefabs générés.
Non touchés (demande de la session principale) : PlayerLoadout, NetStates, WeaponInventory, HandVisual, HandPoseLibrary,
HolsterLayout/HolsterRig, PlayerInputs (on s'abonne seulement à `TriggerPressed/TriggerReleased`).

## Risques
- Bouton repéré par la **paume** (pas le bout de l'index, dont la position appartient aux fichiers de mains réservés) : portée 5 cm.
- Copies d'armes dans les étuis : réticule par défaut (non visible de l'extérieur de toute façon).
- Lisibilité des formes au casque (tailles en degrés à régler, non vérifiable ici).
