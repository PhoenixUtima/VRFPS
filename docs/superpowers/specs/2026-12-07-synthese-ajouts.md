# Synthèse des ajouts : à valider en une fois

Date : 2026-12-07 · Résume trois dossiers : **munitions et rechargement**, **tablette, râteliers et rappel**, **viseurs, heure,
avatar et armes** (même dossier `specs/`). Il suffit de répondre aux questions du §3 ; le détail reste dans les dossiers.
**Mise à jour (2026-12-07)** : ajout de tes premières réponses (sécurité au lieu d'un bouton d'éjection, sécurité
comme cran du sélecteur A, rechargement obligatoire, mode réel par défaut, pas de nouvelle arme pour le moment, accroupi
automatique). Elles sont marquées **validé** au §3.

## 1. Ordre de réalisation proposé

Chaque étape se teste dans le casque, et le jeu reste jouable entre deux étapes.

| # | Étape | Ce que tu verras |
|---|---|---|
| 1 | **Numéro unique pour chaque objet** (armes d'abord) | Rien : tout doit marcher comme avant. C'est la fondation des chargeurs, des râteliers et des viseurs. |
| 2 | Munitions : chargeurs qui gardent leurs balles, avec le même système de numéros | Affichage `29+1` ; B change encore le chargeur d'un coup (provisoire, jusqu'à l'étape 4) |
| 3 | **Plaque porte-chargeurs** visible sur la poitrine, prise et rangement à la main | Chargeurs sur le plastron, chez toi et chez les autres |
| 4 | Mettre la **sécurité**, retirer le chargeur à la main, en insérer un, armer la culasse (balle visible dans la chambre) | Le vrai geste de rechargement, sans bouton d'éjection |
| 5 | Modes réel (par défaut) et créatif, bacs à munitions | Bac par type ; le bac provisoire actuel disparaît |
| 6 | Menu des réglages sur le bouton ≡ | Mode, douilles, chargeurs au sol réglables |
| 7 | Tablette à chaque poste, qu'on actionne en tirant dessus | Laser depuis le canon, aucune balle perdue |
| 8 | **Avatar : torse et bras**, montés sur la plaque de l'étape 3 | Ton corps quand tu baisses les yeux |
| 9 | Coin équipement : râtelier d'armes, puis rappel d'arme à plus de 10 m | Plusieurs exemplaires d'une arme |
| 10 | Viseurs : couleur et réticules réglables par les boutons du viseur | Point rouge ou vert, formes de réticule |
| 11 | Viseurs physiques : ils tombent, plusieurs exemplaires, présentoir dans le coin équipement | Limite de 4 viseurs au sol |
| 12 | Heure de la journée, lune, projecteurs | Aube, midi, nuit… |
| 13 | Lunettes vision nocturne, puis thermique | Elles prennent leur sens la nuit |
| 14 | Avatar : jambes, **accroupi automatique quand tu te baisses** (l'étui de cuisse suit, c'est déjà commencé), réglage de la taille, couleurs de tenue | Ton corps s'accroupit avec toi |
| 15 | Finitions : douilles qu'on attrape, fusil à pompe chargé cartouche par cartouche | |
| 16 | Plus tard : bots, micro battle royale | |

**Pas maintenant** (décidé) : nouvelles armes (pistolet-mitrailleur, fusil de tireur DMR, fusil à verrou), et donc aussi
l'outil qui fabrique les armes à partir de pièces. L'étape 1 laisse la porte ouverte pour les ajouter plus tard.

Les étapes 10 et 12 sont petites et ne dépendent de rien : on peut les avancer si tu veux une pause visuelle entre deux
gros chantiers.

## 2. Contradictions et recouvrements entre les dossiers

| Sujet | Ce qui ne collait pas | Recommandation |
|---|---|---|
| Numéros d'objets | Chaque dossier avait inventé le sien : armes, chargeurs, viseurs | **Un seul système** pour tous les objets, fait une fois à l'étape 1. Le numéro dit à qui appartient l'objet, donc aucun doublon possible entre joueurs. |
| Mode par défaut | Un dossier proposait « réel », l'autre « créatif » | **Réel** (**validé**). Le créatif se choisit en un clic dans le menu ; dans les deux modes, on recharge à la main. |
| Plaque porte-chargeurs | Deux dossiers prévoyaient chacun leur plaque (munitions et avatar) | **Une seule plaque**, construite à l'étape 3 à l'endroit où viendra le torse ; l'avatar (étape 8) s'y accroche sans rien refaire. |
| Râtelier, présentoir de viseurs, bacs | Trois meubles différents par stand | **Un seul « coin équipement » par stand**, même règle partout : prendre crée un exemplaire, reposer le fait disparaître. |
| Arme reposée au râtelier | Un dossier rendait le viseur à l'inventaire, mais les viseurs deviennent des objets physiques | **Tout ce qui est monté sur l'arme part avec elle** (viseur, chargeur). En créatif, rien n'est perdu de toute façon. |
| Limite de 4 viseurs | Pas claire : 4 détachés, ou 4 au sol ? | **4 au sol, par joueur** ; au 5ᵉ, le plus ancien disparaît. |
| Chargeurs au sol | Plafond de 12 dans un dossier, de 20 dans l'autre ; durées différentes | **12 par joueur** (réglable). Chargeur lâché : **il reste en réel, il disparaît après 10 s en créatif.** |
| Heure | 4 heures prévues d'un côté, 6 de l'autre ; nuit grisée ou non | **6 heures au choix** (aube, midi, 17 h actuel, crépuscule, nuit de pleine lune, nuit noire), nuit utilisable dès l'étape 12 grâce aux projecteurs. |
| Boutons de la manette | Éjection, roue des viseurs et menu se marchaient dessus | Plus de bouton d'éjection (**validé**) : **X** armes · **Y** viseurs (appui simple, roue en créatif) · **A** sélecteur de tir, avec la **sécurité comme cran** (sécurité → coup par coup → rafale → auto, selon l'arme) · **≡** menu. **B ne sert plus à rien** pour l'instant (libre pour plus tard). |
| Fusil à pompe et fusil de précision | Un dossier les transformait, l'autre voulait de nouvelles armes | Le fusil à pompe **actuel** devient manuel (étape 15). Le fusil de précision reste semi-automatique. Pas de fusil à verrou pour le moment. |
| Plus d'armes | Le passage à plus de 4 armes était prévu deux fois | **Pas de nouvelle arme pour le moment** (**validé**). L'étape 1 suffit à les rendre possibles plus tard ; l'outil d'armes par pièces est reporté avec elles. |

## 3. Questions (les plus importantes d'abord)

Il suffit de répondre « d'accord » ou de corriger les points qui ne te conviennent pas. Les lignes marquées **validé**
sont déjà réglées.

1. **L'ordre du §1** te convient-il ? → *Oui, numéros d'objets d'abord, puis munitions.*
2. **Validé** : on recharge à la main dans tous les modes ; en créatif, les chargeurs sont infinis.
3. **Validé** : mode **réel** par défaut.
4. **Validé** : rechargement réaliste (une balle reste dans l'arme : `29+1` ; la culasse reste ouverte à vide ; on arme
   seulement si l'arme est vide) ; la balle visible dans la chambre est un plus (étape 4).
5. **Validé** : pas de bouton d'éjection. On met la **sécurité**, puis la main libre attrape le chargeur et le retire ;
   sans sécurité, le chargeur ne sort pas.
5 bis. **Validé** : la sécurité est un **cran du sélecteur de tir (A)**, sur chaque arme. B ne sert plus à rien.
5 ter. **Validé** : une arme sortie de l'étui garde le mode qu'elle avait quand on l'a rangée, sécurité comprise ;
   au départ, toutes les armes sont en coup par coup.
5 quater. **Validé** : la sécurité n'est exigée pour retirer le chargeur que s'il reste des balles ; un chargeur vide
   (culasse ouverte) se retire directement.
6. **En multijoueur, qui change les réglages ?** → *L'hôte seul ; les autres voient le menu sans pouvoir le changer.*
7. **Coin équipement** : derrière la ligne de tir, contre le mur de séparation à droite, hors des balles ? → *Oui.*
8. **Exemplaires d'une même arme** : par joueur, de 1 à 5, 2 par défaut ? → *Oui.*
9. **Chacun ne ramasse et ne rappelle que ses propres objets** (armes, chargeurs, viseurs) ? → *Oui.*
10. **Viseurs** : vrais objets pris au présentoir ; la roue des viseurs (Y) n'existe plus qu'en créatif ? → *Oui.*
11. **Mode réel, au départ** : 3 chargeurs pleins par arme longue, 2 pour le pistolet, 8 cartouches de fusil à pompe ?
    → *Oui.*
11 bis. **Poches du plastron** : selon les armes portées sur le dos et la cuisse (pas celles en réserve), plutôt que
    des poches fixes ? → *Oui, selon les armes portées.*
12. **Bacs** : infinis (un chargeur plein à chaque prise), et un chargeur relâché au-dessus disparaît ? → *Oui.*
12 bis. **Chargeur lâché** : il tombe et reste au sol en réel (au plus 12 par joueur, le plus ancien disparaît) ; il
    disparaît après 10 s en créatif ? → *Oui.*
12 ter. **Fusil à pompe** : cartouches glissées une par une dans le tube (prises sur une cartouchière du plastron),
    puis on pompe ? → *Oui, en fin de chantier (étape 15) ; d'ici là, chargement simplifié.*
12 quater. **Fusil de précision** : verrou à manœuvrer à la main après chaque tir ? → *Pas maintenant : il reste
    semi-automatique ; le verrou viendra plus tard, avec les nouvelles armes.*
13. **Avatar** : soldat simple, corps entier sans la tête, option « mains seules » ; on abandonne la ressemblance par la
    caméra du Quest (impossible avec Link) pour des couleurs choisies au menu ? → *Oui.*
13 bis. **Validé** : l'avatar s'accroupit tout seul quand tu te baisses, et l'étui de cuisse suit.
14. **Rappel d'arme** : seuil fixe de 10 m, case grisée en dessous ? → *Oui.*
15. **Équipement de départ** : garder les 4 armes sur soi, et au plus 4 armes en réserve dans le menu X ? → *Oui.*
16. **Réglage des viseurs** : boutons sur le viseur (appui court = réticule, appui long = couleur) ? → *Oui.*
17. **Formes de réticule** : point rouge = point, point + cercle, chevron ; holo = cercle + point, cercle + croix,
    triangle, fer à cheval ? → *Oui.*
18. **Vision nocturne ×4 et thermique ×3** en lunettes ; vision nocturne sur le casque plus tard ? → *Oui.*
19. **Validé** : pas de nouvelle arme pour le moment (plus tard).
20. **Proposition P7** (point rouge tenu à l'envers = dézoom) : ne pas la faire, car un vrai viseur vu de face ne montre
    rien ? → *Ne pas la faire.*
21. **Petits détails du menu** : ≡ toujours disponible, même avec une tablette ; réglages pas encore actifs affichés en
    gris ; sans arme en main, on touche la tablette du doigt ? → *Oui.*
22. **Douilles** : elles restent 45 s par défaut ; une douille attrapée n'est visible que par soi ? → *Oui.*

---

**Note pour la mise en œuvre** (pas utile à l'utilisateur) :
- Format unique `ItemId` : joueur propriétaire + compteur, avec un bit qui indique qui a créé l'objet (le propriétaire
  pour les armes et viseurs, l'hôte pour les chargeurs, que gère le `MagazineLedger` de l'hôte). Ainsi, les objets créés
  par le propriétaire et ceux créés par l'hôte ne peuvent jamais avoir le même numéro.
- L'étape 1 **ne touche pas `AmmoNet`** : il y a encore un exemplaire par modèle, et c'est le chantier munitions qui le
  remplace par `MagazineNet` et `ChamberNet`, indexés par l'ItemId de l'arme. On évite ainsi une refonte faite deux fois.
- L'heure vit dans `SessionSettings` (tous les réglages au même endroit) ; `TimeOfDay` la lit. `SessionSettings` est
  créé par le premier chantier qui en a besoin (le mode, à l'étape 5).
