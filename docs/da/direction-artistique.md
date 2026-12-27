# Direction artistique

**Idée : fin d'été, ville abandonnée, photographiée par un reporter.** Rien n'est neuf, rien n'est spectaculaire : c'est crédible.

| Sujet | Règle |
|---|---|
| Lumière | Celle de l'heure et du temps qu'il fait (sa décision du 27 décembre : pas de doré partout), ombres bleutées mais lisibles |
| Couleurs | Un peu éteintes. Une seule couleur vive : l'ambre |
| Matières | Photographiées, usées : arêtes à nu, enduit écaillé, bois gris |
| Combattants | Tenue camouflée à la couleur du joueur, équipement et visage réels (modèles numérisés), homme ou femme |
| Armes | Acier gris sombre, jamais noir pur ; métal nu là où la main et le frottement passent |
| Interface | Charbon, blanc cassé, ambre pour ce qui est choisi ou visé ; coin coupé en bas à droite |
| Menu | Des objets de la planque, pas des fenêtres : lettres sur le décor, papier et encre rouge, façade de radio, tableau électrique |
| Chargements | Film pris dans le jeu, nom du lieu en grand en bas à gauche, une ligne ambre qui avance |
| Logo | Le V est un cran de mire, le guidon au milieu porte un point ambre ; lettres au pochoir |

| Couleur | Code | Usage |
|---|---|---|
| Ambre | `#F08A24` | logo, élément choisi, laser |
| Blanc cassé | `#E9E4D8` | textes, logo |
| Charbon | `#14171A` | fonds, icône |

Les couleurs de l'interface sont dans `PanelKit.cs`, la lumière dans `SunMath.cs`, les matières dans `tools/matieres.py`.
Sources et licences : `sources.md`.

## Une seule direction pour toute l'appli (À VALIDER)

**1. La question à se poser : qui montre cette page, la caméra ou un objet de la pièce ?**

| | La caméra | Un objet |
|---|---|---|
| Où | accueil, menu en partie, chargement, écritures du jeu | carte, radio, tableau, feuille, poste, porte, magasin, télévision |
| Aspect | image de caméscope : grain, lignes, trait fin | la page est faite dans la matière de l'objet, éclairée comme lui |
| Au survol | grésille une fois, 0,25 s au plus, sans flash | réagit à sa façon : voyant, encre, relief |
| Jamais | un cadre de couleur autour de tout | un grésillement, un bouton sombre collé sur du papier |

**2. On part de l'objet qui existe dans le jeu.** On ne le redessine pas ; les marques ajoutées (encre, tampon, pochoir, voyant) sont rares et prennent la lumière de la pièce.

**3. En partie, l'image reste vide.** Vivant : boussole, date et heure, numéro de caméra, cœur, et « Ennemi abattu » un instant. Le reste se lit dans le décor (fumée d'un but, nom sur une caisse) ou une fois à terre.

**4. La lumière dépend de l'heure et du temps, jamais dorée partout.** Le jeu n'est pas joyeux : ville quittée, usée, silencieuse.

**5. Une couleur, un sens.** Ambre : ce qui est choisi ou visé, une seule chose à la fois. Sur du papier, on entoure à l'encre rouge. Le rouge vif ne sert qu'au point d'enregistrement ; aucun brassard rouge.

**6. Peu d'écritures.** Celle du jeu, une à chasse fixe pour la caméra, le pochoir pour la peinture, une écriture à la main pour les corrections. Seulement des polices libres.

**7. Mêmes mots partout.** « Retour », « Lancer la partie », « Hôte seulement ».

**8. Même règle sur chaque appareil.** La zone à toucher ne bouge jamais ; au téléphone, 9 mm de haut au moins, traits fins ; au casque, rien ne fait bouger ni trembler la vue.
