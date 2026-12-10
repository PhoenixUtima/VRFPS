# Bugs mineurs repérés, à corriger plus tard

Consigne (2026-12-08) : seul un bug majeur interrompt l'étape en cours ; tout bug mineur vu en route est noté ici
(date, où, symptôme, piste), puis corrigé lors d'une passe dédiée. Rayer la ligne une fois corrigé, avec le commit.

| Date | Où | Symptôme | Piste |
|---|---|---|---|
| 2026-12-08 | Douilles (CasingGrabTests) | ~~Douille tenue ramenée à son ancienne pose selon le rythme des images~~ | corrigé : f17b593 |
| 2026-12-08 | Arme au sol (DroppedWeapon) | ~~Une arme lâchée sans chargeur l'affiche quand même~~ | corrigé : 8400b1c |
| 2026-12-08 | Sons E4 (MagWellHands) | ~~Sons MagOut / MagIn joués chez le propriétaire seulement~~ | corrigé : 8400b1c (ManeuverSounds) |
| 2026-12-08 | Culasse du pistolet (ActionGrip) | ~~Son de culasse joué chez le propriétaire seulement ; balle éjectée affichée comme une douille~~ | corrigé : son 8400b1c, balle = cartouche à l'unité depuis E11+ (1bf4105) |
| 2026-12-08 | Culasse du pistolet, client | ~~Après la manœuvre, le compteur (+1) et la culasse bloquée attendent la réponse de l'hôte~~ | corrigé 2e981b3 (Rack, arrêtoir prédits et rejoués) |
- ~~Pistolet : la zone de prise de la glissière (prioritaire) recouvre le viseur monté~~ corrigé 011201f : le plus proche de la paume gagne.
- ~~À faire avec les autres culasses mobiles : jamais comme prise de soutien.~~ fait en E10 (WeaponRig refuse la prise sur la zone d'action).
- ~~2026-12-09 (E8) : `FireControl.BeginReload`/`IsReloading` et `AudioLogic.ReloadSequence` ne servent plus~~ supprimés 011201f.
- 2026-12-09 (E9) : ~~les sons du verrou ne sont joués que chez le tireur~~ (corrigé 8400b1c). ~~Au contrôle de chambre du fusil de précision, seul l'étui de la balle se voit (la pointe reste sous la fenêtre).~~ (corrigé 3f071bb, avec les balles 7,62 qui dépassaient du chargeur)
- 2026-12-09 (E10) : ~~sons de l'arrêtoir et du levier chez le tireur seulement~~ (corrigé 8400b1c). B ne se prédit pas : sur un client, la culasse ne se bloque ou ne se libère qu'à la réponse de l'hôte.
- 2026-12-09 (E11) : ~~sons des cartouches à l'unité chez le tireur seulement~~ (corrigé 8400b1c). ~~Haut du chargeur qui ne baisse qu'à la réponse de l'hôte~~ et ~~cartouche refusée restée visible~~ : corrigés 0f60983. Reste : une cartouche tenue s'affiche comme une douille chez les autres (vrai depuis E7) ; seule une cartouche de fusil à pompe éjectée pleine passe encore par les douilles (les autres armes : cartouche à l'unité depuis E11+).
- 2026-12-09 (R2) : une arme prise au râtelier puis lâchée avant que l'hôte l'ait vue (moins d'un échange réseau) : le lâcher est refusé et l'arme revient dans un étui au lieu de tomber. Rien n'est perdu.
- 2026-12-09 (R2) : une arme au sol peut être ramassée de n'importe quelle distance par un client trafiqué (l'hôte vérifie le premier preneur, pas la portée de la main) ; le rappel, lui, est vérifié.
- 2026-12-09 (R4) : ~~en créatif, un chargeur pris au plastron puis lâché dans le sac avant la réponse de l'hôte (moins d'un échange réseau) s'affiche en double dans le sac jusqu'à 1,5 s (numéro provisoire + vrai numéro). Rien n'est compté en trop chez l'hôte.~~ (corrigé 2026-12-10, BagPendingMagTests)
- 2026-12-09 (R4) : les copies rangées dans le sac (chargeurs, viseurs, armes noirs) se détachent peu sur la toile olive sombre ; à revoir avec l'éclairage en casque.
- 2026-12-09 (une arme par main) : avec deux armes en main, le laser de la tablette part de la main forte (qui tient une arme) et la gâchette ne clique pas l'écran (elle tire) ; il faut ranger une arme pour utiliser la tablette. À faire : pas de laser si la main forte tient une arme (ScreenPointer.LaserHand).
- 2026-12-09 (une arme par main) : deux armes du même modèle partagent leur chaleur (lunette thermique) et l'effet de recul de culasse du dernier tir (PlayerHeat, ActionAnimator gardent l'état par modèle).
- 2026-12-10 (balle seule) : ~~fusil d'assaut et précision, au contrôle de chambre (culasse entrouverte), la balle passe devant le cache de culasse : fenêtre et cache sont plaqués sur la carcasse (pas de vrai trou), la balle doit en sortir pour se voir entière culasse ouverte.~~ (réglé 2026-12-10 par les carcasses creuses de l'étape 15.5, 14cceff, OpenPortTests)
- 2026-12-10 (avatar, solveur) : ~~un joueur distant est toujours dessiné à la taille de référence (1,65 m), car la hauteur debout mesurée (HolsterRig.StandingHeight) n'est pas partagée sur le réseau.~~ (corrigé en 3b : BodyHeight partage la hauteur debout, BodyHeightTests)
- 2026-12-10 (avatar, solveur) : ~~le sac à dos n'est caché que chez le propriétaire quand il ouvre son sac, car l'état ouvert/fermé n'est pas partagé ; les autres joueurs le voient toujours.~~ (corrigé en 3b : PlayerBag partage l'état ouvert, AppearanceTests)
- 2026-12-10 (avatar, solveur) : au fusil épaulé, la crosse entre un peu dans l'épaule et le haut du torse (le corps ne connaît pas l'arme).
- 2026-12-10 (avatar, solveur) : une main tendue au-delà de la portée du bras (bras 1,05 × plus l'épaule avancée de 10 cm) laisse un écart entre l'avant-bras et le gant.
- 2026-12-10 (avatar, solveur) : sans tête ni cou, le casque flotte environ 10 cm au-dessus du col ; le torse penche vers l'avant (26° à la base) pour rester derrière le plastron, ce qui voûte un peu la silhouette de profil.
- [À décider] Avatar : silhouette penchée de profil (torse incliné de 26 à 38°). Le plastron est ancré aux yeux (ChestLayout.PlateForward −0,14 : il est derrière les yeux), et le torse s'incline pour rester derrière lui. Vrai remède : ancrer le plastron au torse plutôt qu'aux yeux, mais cela change la prise des chargeurs validée au casque.
- 2026-12-10 (avatar, jambes) : l'étui de cuisse pend 10 à 15 cm devant la cuisse (debout comme accroupi) : sa place avant/arrière est liée aux yeux (HolsterLayout), alors que le corps recule derrière le plastron. Sa hauteur suit bien le bassin (même rapport). Même cause que le plastron ancré aux yeux (voir [À décider]).
- 2026-12-10 (avatar, jambes) : stick poussé d'un coup à fond depuis l'arrêt, le second pied traîne environ 0,3 s au-delà de la portée de la jambe (la botte suit le bout de la jambe tendue, sans rester au sol) ; en marche établie, chaque pied posé reste à portée.
- 2026-12-10 (avatar, jambes) : accroupi très bas (yeux sous 55 % de la hauteur debout), le bassin ne descend plus au rapport des yeux (le torse ne tiendrait plus sous la tête) ; l'étui, lui, continue jusqu'à 45 %.
