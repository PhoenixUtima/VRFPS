# Râteliers, casiers de viseurs, sac d'inventaire, tablette au laser : conception

Date : 2026-12-09. Remplace, pour ce qui change, les plans du 2026-12-07 `etape9-ratelier.md` et
`etape11-viseurs-physiques.md` (écrits avant les chargeurs, les culasses, le plastron, et en supposant « deux armes en
main » déjà fait). « Une arme par main » vient **après** ce chantier.

## Pourquoi

Libérer les boutons **X** (menu des armes) et **Y** (menu des viseurs) : les armes et les viseurs se prennent dans le
monde, au coin équipement, et ce qu'on emporte se range sur soi (étuis, plastron, cartouchière, sac).

## Décisions de l'utilisateur

Validées plus tôt (synthèse du 2026-12-07), toujours vraies :
- coin équipement derrière la ligne de tir, contre le séparateur de droite de chaque poste ;
- exemplaires d'un modèle d'arme **par joueur, de 1 à 5, 2 par défaut** (réglage de l'hôte), au sol compris ;
- une arme appartient au **dernier joueur qui l'a tenue** ; l'arme d'un autre se prend **au sol seulement**, avec son
  chargeur engagé, sa cartouche chambrée et son viseur ;
- viseurs **personnels** (seul leur propriétaire les ramasse) ; **4 viseurs au sol au plus** par joueur, au 5ᵉ le plus
  ancien posé disparaît ;
- seuil de rappel : 10 m ; départ : pistolet à la cuisse, fusil d'assaut et précision dans le dos, **fusil à pompe au
  râtelier**.

Décidées le 2026-12-09 :
1. **Rappel d'une arme à soi à plus de 10 m** : **en créatif seulement**, depuis la tablette ≡. En réel, il faut aller la
   chercher.
2. **Tablette ≡ au laser** : visée par un laser, validée à la gâchette, pour **toute la tablette** (le toucher au doigt,
   qui bugue, disparaît).
3. **Casiers de viseurs** : un casier par type de viseur (6), à côté du râtelier d'armes. Le joueur **apparaît à côté**
   du râtelier et des casiers.
4. **Menu Y supprimé** ; **menu X supprimé**.
5. **Armes portées en réel** : **2 armes longues** (dans le dos ou en main) **et 1 pistolet** (cuisse ou main), rien
   d'autre. Pas de réserve.
6. **Sac d'inventaire** : il s'ouvre quand on garde **une main dans le dos 3 secondes** ; il a l'air d'un sac ; il **suit
   le joueur** tant qu'on ne l'a pas fermé à la main.
   - **Réel** : une seule page, un **quadrillage** de places en nombre fixe. On y met **des viseurs, des chargeurs, des
     cartouches** ; **pas d'armes**. Chaque objet prend un nombre de places : chargeur de pistolet **2** (1 × 2),
     chargeur de fusil d'assaut **2 × 3**, chargeur de précision **2 × 2** ; viseurs à ma discrétion.
     Le plastron est un autre inventaire (il ne change pas).
   - **Créatif** : **sans limite**, rangé **par catégorie** (pages **armes, chargeurs, viseurs**) ; on peut y mettre des
     armes, autant qu'on veut.
   - **Passer de réel à créatif** garde le contenu du sac. **Passer de créatif à réel** retire les armes et le surplus,
     automatiquement.

## Mes choix (à corriger si besoin)

- **Zone « main dans le dos »** : derrière le bas du dos, sous les étuis du dos (qui se prennent par-dessus l'épaule),
  main vide, gâchette latérale relâchée ; un anneau qui se remplit en 3 s, puis le sac s'ouvre devant soi.
- **Fermer le sac** : attraper sa poignée (gâchette latérale), ou main dans le dos 3 s à nouveau.
- **Taille du sac en réel : 8 × 6 = 48 places**. Par exemple 4 chargeurs de fusil d'assaut (24) + 2 de précision (8) +
  4 de pistolet (8) + 8 cartouches (8). Réglable plus tard si besoin.
- **Places** : cartouche de chasse 1 × 1 ; point rouge 2 × 2 ; holo 2 × 3 ; ×4 2 × 4 ; ×8 2 × 5 ; vision nocturne et
  thermique 3 × 3. Objets jamais tournés.
- **Ranger** : lâcher un objet tenu au-dessus du sac ouvert ; il se place dans la **première place libre** (de gauche à
  droite, de haut en bas). Pas de place : refus (vibration), l'objet reste en main. **Prendre** : gâchette latérale sur
  l'objet dans le sac.
- **Créatif → réel** : on retire d'abord les armes du sac, puis on garde ce qui rentre dans l'ordre où c'est entré ; le
  reste disparaît. Les armes portées au-delà de 2 longues + 1 pistolet tombent au sol.
- **Laser de la tablette** : comme l'écran des scores, il part du canon de l'arme tenue, sinon de la manette ; la
  gâchette de cette main valide ; aucune balle ne part.
- **Rappel (créatif)** : une ligne par arme à soi au sol à plus de 10 m (distance affichée, grisée en dessous) ; l'arme
  rappelée va dans un étui libre qui l'accepte, sinon dans le sac ; sinon refus.
- **Râtelier** : prendre une arme crée un exemplaire neuf (le râtelier reste garni) ; reposer une arme sur son
  emplacement la fait disparaître avec ce qui est monté dessus. Emplacement grisé si la limite est atteinte.
- **Casiers** : prendre un viseur crée un exemplaire neuf, tenu en main ; le reposer dans son casier le supprime.
- **Chargeurs et cartouches du sac** : nouvel emplacement du registre des munitions (`MagLocation.Bag`), cartouches du
  sac comptées à part de la cartouchière. La dotation de départ ne change pas (plastron, cartouchière).

## Approches envisagées

- **Tout d'un coup** : un seul chantier. Rejeté : trop gros pour être vérifié au casque d'un seul tenant.
- **Par étapes testables** (retenu) :
  1. tablette au laser ;
  2. râtelier d'armes : arme au sol hors inventaire et au dernier porteur, 2 longues + 1 pistolet en réel, réserve et
     menu X supprimés, apparition au coin équipement, rappel créatif à la tablette ;
  3. viseurs numérotés qui tombent, casiers de viseurs, menu Y supprimé ;
  4. sac d'inventaire (réel en quadrillage, créatif par pages, passage de mode).
- **Sac d'abord** : rejeté, l'utilisateur veut d'abord les deux râteliers.

## Hors périmètre

« Une arme par main » (après ce chantier), sons réalistes, avatar.
