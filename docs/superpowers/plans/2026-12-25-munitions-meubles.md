# 0.3.8 : munitions balle par balle, meubles à déplacer, une arme par main

## Ses mots (dictés le 2026-12-25 au soir ; « bot » = « boîte »)
> au casque, c'est bien un main qui sort la balle […] Au PC, au téléphone, c'est du cliquer déposer. Donc, tu sors une balle de bot dans le chargeur. Tu fais comme si ici et la boîte qui est posée, en gros, il va pour attraper son bras droit ou son bras gauche. Il tient un chargeur, il le met dans le chargeur, etc. Les appartements, peut y avoir des chargeurs entamés, ouais, ou des vides, c'est bien. Les meubles, tu peux les pousser, les renverser, ouais. S'il y a des objets sur la table, ils tombent, ils disparaissent au bout d'un moment pour éviter trop de lag. Pour l'arme, apparemment, PC au téléphone, faut qu'on puisse en fait attraper main droite, main gauche, qu'on puisse en fait genre déplacer nos membres, bras séparément, entre autres. […] mais sans que ça prenne trop de place non plus sur l'écran. Parce que là, actuellement, il y a tous les boutons qui sont condensés à droite. Donc en soi, il y a quand même assez de place sur l'autre côté.

Le reste est choisi sans lui. Règle : même possibilité et même durée au casque, au PC et au téléphone.

## 1. Boîtes de cartouches
- Nouvelle sorte de butin, à la fin de `LootKind` : une boîte ouverte d'une seule munition, 20 à 30 cartouches (12 pour le fusil de précision). Elle garde son compte pour tout le monde.
- Casque : la main plongée dedans en sort **une** cartouche (`MagazineLedger.PickRound` existe, il manque « prise dans une boîte »). On la pousse dans le chargeur tenu par l'autre main (`ReturnRound`, déjà fait) ou dans la chambre.
- PC et téléphone : **cliquer-déposer, balle par balle**. La boîte est posée devant, vue de près comme le rechargement (`DesktopPlayer.Reload`) ; un bras tient le chargeur, l'autre va à la boîte. On clique dans la boîte (la main en sort une balle), on glisse, on lâche sur le chargeur. Lâchée à côté : elle tombe et se ramasse. Jamais de remplissage tout seul.
- Durée : le geste fait la durée ; la main ne va pas plus vite qu'une vraie (0,5 s au moins par cartouche).

## 2. Pagaille dans les appartements
- Chargeurs isolés, entamés ou vides, posés sur tables, lits, bureaux et plans de travail (`CityFurniture` donne les dessus libres). L'hôte tire les places, comme `LootDirector`.
- Un chargeur vide a de la valeur : il se garnit à une boîte.

## 3. Meubles à déplacer
- Seulement ceux qu'un homme pousse : canapé, fauteuil, table, commode, armoire, bibliothèque, réfrigérateur, bureau, palette, poubelle, conteneur à roulettes. `CityFurnishing` les redessine à leur nouvelle place ; leur boîte suit.
- Le réseau ne transporte que les meubles déplacés (numéro, place, lacet, renversé). Un seul joueur à la fois tient un meuble ; l'hôte décide.
- Casque : une ou deux mains sur le meuble, il glisse avec elles ; tirer le haut vers soi le renverse. PC et téléphone : touche tenue pour le tirer en marchant, un appui court le renverse.
- Balles : un meuble laisse passer une partie des dégâts selon sa matière (mou 60 %, bois 35 %, métal 10 %), au lieu de tout arrêter.
- Ce qui est posé dessus (assiettes, livres, lampe, écran, chargeurs) tombe quand le meuble bouge ou se renverse, puis disparaît après une vingtaine de secondes ; au plus 40 objets tombés à la fois, 15 au téléphone. Décor : chaque machine fait tomber les siens. Un chargeur à ramasser, lui, tombe mais reste.
- Les bots contournent : obstacle découpé dans leur terrain de marche.

## 4. Deux bras séparés au PC et au téléphone
- Chaque main prend, tient, pose et tire pour elle-même : prendre à gauche, prendre à droite. Une arme par main, ou un chargeur dans l'une et une balle dans l'autre.
- PC : clic gauche = main droite, clic droit = main gauche quand elle tient une arme (sinon viser, comme aujourd'hui). Une touche tenue par bras le détache du regard : la souris déplace alors cette main seule, pour attraper, pousser, passer l'arme au coin d'un mur.
- Téléphone : un petit bouton par main, de chaque côté de l'écran ; le glisser déplace ce bras. Les boutons sont aujourd'hui tassés à droite : en passer une partie à gauche, au-dessus du joystick, et n'afficher que ceux qui servent à ce moment. L'organisation choisie par le joueur (`TouchLayout`) est gardée.
- Dispersion comme au casque sans appui quand l'arme n'est tenue que d'une main.

## Ordre
Les deux bras (4) d'abord pour prendre et tenir, car le cliquer-déposer s'en sert ; puis 1 et 2, puis 3. Chaque partie a ses essais avant la suivante. Fluidité à ne pas dépasser : 7,5 ms sur la mesure `essai-dix.sh 1 8 8 1561293967 equipes`.

## Choix faits en route
- Meubles déplaçables : ceux des intérieurs. Ceux de la rue (poubelles, bennes) restent fixes : ils sont fondus dans le dessin de la ville, les en sortir coûte à chaque image.
- Lits et palettes se poussent mais ne se renversent pas. Éviers, comptoirs, sanitaires, établis et rayonnages d'atelier : scellés.
- Pas de touche à part : la touche d'une main (E ou X, MAIN et MAIN G au doigt) tenue sur un meuble le saisit, un appui court le renverse. Un objet posé dessus passe d'abord.
- Le terrain des bots garde le trou de l'ancienne place : ils ne passent pas là où le meuble était, mais contournent sa nouvelle place.
