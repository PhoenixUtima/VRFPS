# E10 — Levier d'armement du fusil d'assaut + arrêtoir de culasse sur B — conception courte (2026-12-09)

## Décidé avec l'utilisateur
- Levier en T à l'arrière, sous le bout du rail (style AR) : la main libre le prend (gâchette latérale, zone ~4 cm),
  le tire droit vers soi sur 7 cm (éjection à 4 cm ; plus court : contrôle de chambre), lâché il revient seul et chambre.
- Insérer un chargeur ne chambre plus ; dernière balle tirée : culasse bloquée ouverte.
- **B = arrêtoir de culasse, au fusil d'assaut et au pistolet** : glissière/levier tiré au-delà du seuil + B → culasse
  bloquée ouverte (la balle chambrée part, rien ne remonte) ; culasse bloquée + B → libérée (elle avance et chambre).
- Au tir, la culasse recule dans la fenêtre, pas le levier ; culasse bloquée : le levier reste en avant.

## Approches
- A (retenue) levier en T arrière ; B levier latéral gauche ; C levier latéral droit mobile.

## Mes choix
- Ledger : `LockOpen` (éjecte, bloque, refusé pour pompe et verrou) et `ReleaseLock` (avance et chambre ; même chargeur
  vide, elle avance à vide). Tirer le levier, culasse bloquée : `Rack` comme aujourd'hui.
- B libère sans animation locale : la culasse suit l'état de l'hôte. B pour bloquer : la pièce tenue ne peut plus
  revenir sous le seuil en attendant l'hôte, puis la main la lâche.
- `WeaponView.HandleStaysForward` (fusil d'assaut) : le levier ne suit que la main ; la culasse vue dans la fenêtre
  suit la course, le recul et le blocage.
- Sons : levier tiré ChargingHandle, retour/libération SlideRelease.
- Idée différée « B + chargeur en main droite → cartouche » : quand elle viendra, elle passera avant l'arrêtoir si la
  main droite tient un chargeur.
- Zone du levier derrière le rail (pas sur un viseur monté en arrière).
