# Retours après le test complet (2026-12-07)

Retours de l'utilisateur après avoir testé toute l'application. Classés en **retouches** (faites sans
proposition) et **ajouts** (avec mes propositions, à valider).

## A. Retouches (à faire tout de suite)

| # | Retour | Ce que je fais | État |
|---|---|---|---|
| A1 | L'étui de cuisse reste à hauteur du sol, même en haut des collines | Étuis placés par rapport au casque seulement (plus par rapport à l'origine du joueur) | fait (db5df58) ; accroupi corrigé (0b4ff23) |
| A2 | Armes du dos trop dures à prendre et à ranger | Zone du dos agrandie : main derrière la tête, au-dessus des épaules, côté gauche ou droit selon la main | fait (db5df58) ; poitrine exclue (0b4ff23) |
| A3 | Main sur le canon : un poignet tourné de 180° (paume vers le bas) n'en fait que 90° à l'écran | La main du canon suit la vraie rotation du poignet autour du canon | fait (db5df58) ; plus de bascule (0b4ff23) |
| A4 | Lunettes ×4 / ×8 : trop dures à utiliser (boîte à œil réaliste) | Image fixe, comme un écran filmé par une caméra au bout du viseur, visible seulement en visant dans l'axe (dézoom à l'envers retiré à la demande de l'utilisateur) | fait (db5df58) ; objectif visible, masque par œil (0b4ff23) |
| A5 | Prise de l'arme : la main traverse l'arme ; doit pouvoir se prendre de partout | Prise n'importe où (là où on attrape) ; près de la poignée → la main se cale sur la poignée ; index le long du pontet, sur la détente seulement quand on touche la gâchette de la manette | index sécurité/détente fait (733ba2a) ; main sur la poignée et prise n'importe où : en cours |
| A6 | Doigts trop longs | Phalanges raccourcies | fait (733ba2a) |
| A7 | Les douilles traversent le sol et disparaissent | Collision corrigée ; elles restent au sol un moment (réglage prévu dans le menu) | fait (db5df58) |
| A8 | À 0 munition il faut relancer | Bac à munitions par couloir (bouche-trou en attendant le rechargement manuel) | fait (733ba2a) |
| A9 | Textes « 100 m » et « 200 m » réduits par l'utilisateur dans la scène | Réglage reporté dans le générateur (RangeDecor.SignBoard) ; diff d'origine gardé dans `.superpowers/backup/` | fait |

## B. Ajouts demandés (à concevoir, à valider avant de coder)

1. **Avatar du joueur** (corps visible en regardant vers le bas). En option : ressemblance approximative via la caméra du Quest.
2. **Râteliers devant chaque stand** : prendre et reposer les armes ; le système dos / cuisse reste.
3. **Munitions** : bac de chaque type de munition ; **rechargement manuel** (sortir le chargeur, en prendre un, l'insérer, armer) ; éjection de douille qu'on peut attraper.
4. **Porte-chargeurs sur le plastron** : on y voit les chargeurs.
5. **Modes** : *créatif* (un chargeur de chaque type au plastron, infini) et *réel* (prendre dans la boîte, ranger au plastron, recharger ; on part avec des chargeurs).
6. **Menu sur une tablette par stand** : on tire dessus (pistolet ou n'importe quelle arme, sans décompter de balles) pour naviguer. S'il n'y a pas de tablette sur la carte, menu sur la manette (bouton ≡ de la manette gauche).
   Contenu : réel / créatif, bots oui / non, carte, heure, limite de viseurs détachés (4 par défaut), limite de chargeurs au sol, douilles (rester / disparaître / durée), chargeurs vides (rester / disparaître), nombre d'exemplaires d'une même arme sortis du râtelier (1 à X).
7. **Plus d'armes.**
8. **Viseurs** : couleur du point (rouge / vert), type de réticule holographique ; viseurs qui tombent ; plusieurs exemplaires de chaque type, limite de 4 viseurs non montés (réglable) ; viseurs thermique et vision nocturne (avec l'heure de la journée).
9. **Rappel d'arme** : arme au sol à plus de 10 m, choisie dans le menu X → elle disparaît du sol et apparaît dans la main. En multijoueur, chaque arme appartient à un joueur : rappeler la sienne ne touche jamais celle d'un autre.
10. **Plus tard** : mode bots (déplacement, tirs, entre eux aussi) ; micro battle royale à 4–5 (1 joueur + bots, ou invités).

### Mes propositions (à valider)

- **P1 — Ordre de réalisation** : munitions + rechargement manuel + plastron + bac (3, 4, 5, A8) d'abord, car c'est ce qui bloque le jeu ; puis la tablette de menu (6), qui accueille tous les réglages ; puis râteliers (2) et viseurs multiples (8) ; puis avatar (1) ; puis armes (7) ; bots en dernier (10).
- **P2 — Chaque objet a un identifiant unique** (arme, viseur, chargeur) au lieu d'un « type » : ça rend possibles plusieurs exemplaires de la même arme ou du même viseur, les râteliers, le rappel d'arme sans conflit en multijoueur, et les bots. C'est un gros changement de modèle : à faire *avant* les râteliers et les viseurs multiples.
- **P3 — Chargeur avec son nombre de balles** : un chargeur à moitié vide reste à moitié vide quand on le range au plastron (mode réel).
- **P4 — Tablette** : pointeur laser depuis le canon quand on vise la tablette (on voit où on va cliquer) ; le tir sur la tablette ne fait aucun son de balle.
- **P5 — Avatar** : corps simple (torse, bras en cinématique inverse depuis les mains, jambes qui suivent le déplacement), couleur de tenue choisie dans le menu, avant la ressemblance par caméra (la caméra du Quest n'est pas accessible facilement depuis un jeu PC Link).
- **P6 — Rangement de chargeurs sur le plastron** : 3 emplacements par type d'arme portée ; la main près du plastron attrape le chargeur de l'arme tenue.
- ~~P7 — Arme à l'envers = dézoom~~ : abandonné (l'utilisateur a fait retirer le dézoom des lunettes).

## Journal

- **db5df58** : étuis relatifs au casque, zone du dos agrandie, roulis de la main du canon, lunettes en image fixe et dézoom à l'envers, douilles qui restent au sol (120, 45 s), panneaux 100/200 m.
- **733ba2a** : bac à munitions sur chaque établi (bouche-trou), doigts raccourcis, index le long du pontet tant que la gâchette n'est pas touchée (contact de gâchette OpenXR, synchronisé), outils de mesure des prises, 3 dossiers de conception des ajouts.
- **0b4ff23** : corrections de la relecture (session parallèle) : lentille avant visible, masque par œil, cône de la caméra de lunette, hystérésis de la main du canon, étui de cuisse accroupi, poitrine exclue de la zone du dos, fuite de RenderTexture.
- En cours dans des sessions parallèles : prise n'importe où sur l'arme (branche feat/prise-partout), main calée sur la poignée sans la traverser (branche feat/prise-poignee).
- **Dézoom retiré** : à la demande de l'utilisateur, la lunette regardée par l'objectif ne montre plus d'image.
- Reste connu (mineur) : l'étui de cuisse descend de quelques cm quand on baisse la tête pour le regarder.
- **5bf04c3 + f81e1c0** (munitions E4) : chargeur retiré à la main (SÉCU s'il reste des balles), puits en surbrillance à 10 cm, emboîtement à 5 cm et 35°, arme affichée sans chargeur (en main, à l'étui, chez les autres). B réservé au fusil à pompe. Correctif : `MagWellHands` manquait au prefab du joueur (nouveau test prefab ↔ fabrique). Vérif casque à faire.
- **feat/culasse-pa** : culasse du pistolet attrapable (arrière de la glissière, main libre), tirée de 4 cm puis relâchée : éjecte la balle chambrée et chambre ; recul au tir, ouverte à vide, vue par tous ; insérer un chargeur dans le pistolet ne chambre plus. Autres armes : chambrage provisoire à l'insertion (choix utilisateur). Vérif casque à faire.
