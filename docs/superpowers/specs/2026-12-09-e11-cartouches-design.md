# E11 — Cartouches : haut du chargeur, cartouche à l'unité, nouveau visuel (conception courte)

Demande (2026-12-09) : « Fait les cartouches », « on doit voir les cartouches dans le haut du chargeur », « améliore le
visuel des cartouches », « direct qui tombe », « si je la rapproche du chargeur la balle retourne dans le chargeur ».

## Intention
Rendre la munition tangible : on voit si un chargeur est vide, on peut sortir une cartouche à la main et la mettre
directement dans la chambre d'une arme sans chargeur, ou la remettre dans un chargeur.

## Comportement validé
1. **Haut du chargeur** : deux cartouches visibles sur deux rangs décalés (pistolet, fusil d'assaut, précision) ; la
   cartouche du dessus change de côté à chaque balle retirée (parité) ; plus rien de visible quand il est vide. Partout :
   en main, dans la poche, au sol.
2. **Chargeur en main droite + B** : la cartouche du dessus sort et **tombe** (physique, comme une douille). B sert à
   cela avant l'arrêtoir quand la main droite tient un chargeur.
3. **Ramasser** : main libre, gâchette latérale près d'une cartouche tombée (en l'air ou au sol) → tenue en main.
4. **Approchée de la fenêtre d'éjection** d'une arme tenue par l'autre main, **sans chargeur**, chambre vide, bonne
   munition → elle est chambrée (culasse bloquée → elle se ferme). Fusil à pompe exclu (il a ses cartouches).
5. **Approchée d'un chargeur** tenu par l'autre main, même munition, pas plein → elle y retourne.
6. **Lâchée ailleurs** : elle retombe, toujours ramassable.
7. **Visuel** : vraie cartouche par révolution (étui laiton avec gorge d'extraction, épaulement pour les fusils, amorce,
   balle cuivrée en ogive), cartouche de chasse avec culot à rebord, amorce, tube rainuré, sertissage en étoile ; douilles
   plus rondes. Même modèle partout : chambre, éjectée (corrige « balle éjectée sans pointe »), tombée, haut du chargeur,
   cartouchière, en main.

## Approches envisagées
- **A (retenue)** : comme la cartouchière (E8) — l'hôte fait foi sur les cartouches **en main** (registre) et sur le
  compte des cartouches **au sol** (non publié) ; les cartouches au sol sont des objets locaux (comme les douilles),
  numérotés, montrés chez tous par RPC et retirés chez tous quand le propriétaire en ramasse une.
- B : objets réseau (NetworkObject) par cartouche — exact chez tous mais lourd (apparitions réseau à chaque B).
- C : cartouche directement dans l'autre main — refusée par l'utilisateur (« direct qui tombe »).

## Mes choix (à corriger si besoin)
- Seul le propriétaire ramasse ses cartouches (comme ses douilles) ; les autres les voient tomber.
- Les cartouches au sol restent jusqu'au ramassage ou au remplissage des munitions (pas d'expiration à 45 s).
- Sons : sortie du chargeur = clic léger ; chambrage = fermeture de culasse ; retour au chargeur = son d'insertion.
- Chambrer à la main ne remet pas de chargeur : l'arme tire une balle puis reste culasse bloquée (pistolet, fusil
  d'assaut) ou attend la manœuvre (précision).

## Complément (validé « Oui », 2026-12-09) : balle éjectée ramassable

- Une balle chambrée éjectée par une manœuvre (glissière, levier, verrou, ou B culasse tirée) devient une cartouche
  à l'unité : elle sort par la fenêtre comme avant, retombe, et se ramasse, se chambre, se rend au chargeur comme les autres.
- Pas pour le fusil à pompe (une cartouche de chasse éjectée reste un simple effet, comme avant).
- Registre : Rack et LockOpen comptent la balle éjectée parmi les cartouches au sol (hôte).
- Réseau : le tireur la montre tout de suite (numéro à lui) et passe ce numéro avec la manœuvre ; l'hôte la diffuse ;
  sans numéro (manœuvre décidée par l'hôte), l'hôte en attribue un dans une plage à part (≥ 0x8000).

