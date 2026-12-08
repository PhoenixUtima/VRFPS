# Bugs mineurs repérés, à corriger plus tard

Consigne (2026-12-08) : seul un bug majeur interrompt l'étape en cours ; tout bug mineur vu en route est noté ici
(date, où, symptôme, piste), puis corrigé lors d'une passe dédiée. Rayer la ligne une fois corrigé, avec le commit.

| Date | Où | Symptôme | Piste |
|---|---|---|---|
| 2026-12-08 | Douilles (CasingGrabTests) | ~~Douille tenue ramenée à son ancienne pose selon le rythme des images~~ | corrigé : f17b593 |
| 2026-12-08 | Arme au sol (DroppedWeapon) | Une arme lâchée sans chargeur l'affiche quand même (copie WeaponDisplay sans lien au miroir) ; hors périmètre E4 | régler `WeaponView.Magazine` dans DroppedWeapon d'après la chambre de l'exemplaire |
| 2026-12-08 | Sons E4 (MagWellHands) | Sons MagOut / MagIn joués chez le propriétaire seulement, et non vérifiés par un test | les envoyer aux autres joueurs (comme ReloadFxRpc) et ajouter un test PlayedLog |
