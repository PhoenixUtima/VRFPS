# Bugs mineurs repérés, à corriger plus tard

Consigne (2026-12-08) : seul un bug majeur interrompt l'étape en cours ; tout bug mineur vu en route est noté ici
(date, où, symptôme, piste), puis corrigé lors d'une passe dédiée. Rayer la ligne une fois corrigé, avec le commit.

| Date | Où | Symptôme | Piste |
|---|---|---|---|
| 2026-12-08 | Douilles (CasingGrabTests) | ~~Douille tenue ramenée à son ancienne pose selon le rythme des images~~ | corrigé : f17b593 |
| 2026-12-08 | Arme au sol (DroppedWeapon) | ~~Une arme lâchée sans chargeur l'affiche quand même~~ | corrigé : 8400b1c |
| 2026-12-08 | Sons E4 (MagWellHands) | ~~Sons MagOut / MagIn joués chez le propriétaire seulement~~ | corrigé : 8400b1c (ManeuverSounds) |
| 2026-12-08 | Culasse du pistolet (ActionGrip) | ~~Son de culasse joué chez le propriétaire seulement ; balle éjectée affichée comme une douille~~ | corrigé : son 8400b1c, balle = cartouche à l'unité depuis E11+ (1bf4105) |
| 2026-12-08 | Culasse du pistolet, client | Après la manœuvre, le compteur (+1) et la culasse bloquée attendent la réponse de l'hôte (pas de prédiction) | rejouer Rack dans le miroir comme PredictShot |
- Pistolet : la zone de prise de la glissière (prioritaire) recouvre le viseur monté ; l'attraper pour l'enlever risque de manœuvrer la glissière (déjà le cas avec l'ancienne zone arrière).
- ~~À faire avec les autres culasses mobiles : jamais comme prise de soutien.~~ fait en E10 (WeaponRig refuse la prise sur la zone d'action).
- 2026-12-09 (E8) : `FireControl.BeginReload`/`IsReloading` et `AudioLogic.ReloadSequence` ne servent plus depuis le retrait de B : à supprimer lors d'une passe de nettoyage.
- 2026-12-09 (E9) : ~~les sons du verrou ne sont joués que chez le tireur~~ (corrigé 8400b1c). Au contrôle de chambre du fusil de précision, seul l'étui de la balle se voit (la pointe reste sous la fenêtre).
- 2026-12-09 (E10) : ~~sons de l'arrêtoir et du levier chez le tireur seulement~~ (corrigé 8400b1c). B ne se prédit pas : sur un client, la culasse ne se bloque ou ne se libère qu'à la réponse de l'hôte.
- 2026-12-09 (E11) : ~~sons des cartouches à l'unité chez le tireur seulement~~ (corrigé 8400b1c). Cartouche sortie par B affichée tout de suite chez le tireur, mais le haut du chargeur ne baisse qu'à la réponse de l'hôte (pas de prédiction). Une cartouche ou douille tenue s'affiche comme une douille chez les autres (déjà vrai en E7). Si l'hôte refuse une sortie (état désynchronisé), la cartouche montrée chez le tireur reste visible sans pouvoir être ramassée.
