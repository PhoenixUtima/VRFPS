# Synthèse des ajouts : à valider en une fois

Date : 2026-12-07 · Résume trois dossiers : **munitions et rechargement**, **tablette, râteliers et rappel**, **viseurs, heure,
avatar et armes** (même dossier `specs/`). Il suffit de répondre aux questions du §3 ; le détail reste dans les dossiers.

## 1. Ordre de réalisation proposé

Chaque étape se teste dans le casque, et le jeu reste jouable entre deux étapes.

| # | Étape | Ce que tu verras |
|---|---|---|
| 1 | **Numéro unique pour chaque objet** (armes d'abord) | Rien : tout doit marcher comme avant. C'est la fondation des chargeurs, des râteliers et des viseurs. |
| 2 | Munitions : chargeurs qui gardent leurs balles, avec le même système de numéros | Affichage `29+1` ; B change encore le chargeur d'un coup |
| 3 | **Plaque porte-chargeurs** visible sur la poitrine, prise et rangement à la main | Chargeurs sur le plastron, chez toi et chez les autres |
| 4 | Éjecter, insérer, armer la culasse à la main | Le vrai geste de rechargement |
| 5 | Modes créatif et réel, bacs à munitions | Bac par type ; le bac provisoire actuel disparaît |
| 6 | Menu des réglages sur le bouton ≡ | Mode, douilles, chargeurs au sol réglables |
| 7 | Tablette à chaque poste, qu'on actionne en tirant dessus | Laser depuis le canon, aucune balle perdue |
| 8 | **Avatar : torse et bras**, montés sur la plaque de l'étape 3 | Ton corps quand tu baisses les yeux |
| 9 | Coin équipement : râtelier d'armes, puis rappel d'arme à plus de 10 m | Plusieurs exemplaires d'une arme |
| 10 | Viseurs : couleur et réticules réglables par les boutons du viseur | Point rouge ou vert, formes de réticule |
| 11 | Viseurs physiques : ils tombent, plusieurs exemplaires, présentoir dans le coin équipement | Limite de 4 viseurs au sol |
| 12 | Heure de la journée, lune, projecteurs | Aube, midi, nuit… |
| 13 | Lunettes vision nocturne, puis thermique | Elles prennent leur sens la nuit |
| 14 | Avatar : jambes, accroupi, réglage de la taille, couleurs de tenue | |
| 15 | Finitions : douilles qu'on attrape, fusil à pompe chargé cartouche par cartouche | |
| 16 | Nouvelles armes : d'abord un outil qui fabrique les armes à partir de pièces, puis pistolet-mitrailleur, puis fusil de tireur (DMR) | |
| 17 | Plus tard : bots, micro battle royale | |

Les étapes 10 et 12 sont petites et ne dépendent de rien : on peut les avancer si tu veux une pause visuelle entre deux
gros chantiers.

## 2. Contradictions et recouvrements entre les dossiers

| Sujet | Ce qui ne collait pas | Recommandation |
|---|---|---|
| Numéros d'objets | Chaque dossier avait inventé le sien : armes, chargeurs, viseurs | **Un seul système** pour tous les objets, fait une fois à l'étape 1. Le numéro dit à qui appartient l'objet, donc aucun doublon possible entre joueurs. |
| Mode par défaut | Un dossier proposait « réel », l'autre « créatif » | **Créatif** : le stand sert surtout à essayer. Le réel se choisit en un clic dans le menu. |
| Plaque porte-chargeurs | Deux dossiers prévoyaient chacun leur plaque (munitions et avatar) | **Une seule plaque**, construite à l'étape 3 à l'endroit où viendra le torse ; l'avatar (étape 8) s'y accroche sans rien refaire. |
| Râtelier, présentoir de viseurs, bacs | Trois meubles différents par stand | **Un seul « coin équipement » par stand**, même règle partout : prendre crée un exemplaire, reposer le fait disparaître. |
| Arme reposée au râtelier | Un dossier rendait le viseur à l'inventaire, mais les viseurs deviennent des objets physiques | **Tout ce qui est monté sur l'arme part avec elle** (viseur, chargeur). En créatif, rien n'est perdu de toute façon. |
| Limite de 4 viseurs | Pas claire : 4 détachés, ou 4 au sol ? | **4 au sol, par joueur** ; au 5ᵉ, le plus ancien disparaît. |
| Chargeurs au sol | Plafond de 12 dans un dossier, de 20 dans l'autre ; durées différentes | **12 par joueur** (réglable). Chargeur éjecté : **il reste en réel, il disparaît après 10 s en créatif.** |
| Heure | 4 heures prévues d'un côté, 6 de l'autre ; nuit grisée ou non | **6 heures au choix** (aube, midi, 17 h actuel, crépuscule, nuit de pleine lune, nuit noire), nuit utilisable dès l'étape 12 grâce aux projecteurs. |
| Boutons de la manette | Éjection, roue des viseurs et menu se marchaient dessus | **X** armes · **Y** appui long = viseurs · **A** mode de tir · **B** (ou Y si la main gauche tient l'arme) = éjecter · **≡** menu |
| Fusil à pompe et fusil de précision | Un dossier les transformait, l'autre voulait de nouvelles armes | Le fusil à pompe **actuel** devient manuel (étape 15). Le fusil de précision reste semi-automatique ; le fusil à verrou sera une **nouvelle** arme. |
| Plus d'armes | Le passage à plus de 4 armes était prévu deux fois | Réglé par l'étape 1. L'étape 16 ne garde que l'outil qui assemble les armes par pièces. |

## 3. Questions (les plus importantes d'abord)

Il suffit de répondre « d'accord » ou de corriger les points qui ne te conviennent pas.

1. **L'ordre du §1** te convient-il ? → *Oui, numéros d'objets d'abord, puis munitions.*
2. **Créatif** : chargeurs infinis mais on recharge quand même à la main ? → *Oui, le geste fait partie du plaisir.*
3. **Mode par défaut** : créatif ou réel ? → *Créatif.*
4. **Rechargement réaliste** (une balle reste dans l'arme : `29+1`, la culasse reste ouverte à vide, on arme seulement si
   l'arme est vide) ? → *Oui.*
5. **Boutons** comme au §2 (Y appui long pour les viseurs, B ou Y pour éjecter, ≡ pour le menu) ? → *Oui.*
6. **En multijoueur, qui change les réglages ?** → *L'hôte seul ; les autres voient le menu sans pouvoir le changer.*
7. **Coin équipement** : derrière la ligne de tir, contre le mur de séparation à droite, hors des balles ? → *Oui.*
8. **Exemplaires d'une même arme** : par joueur, de 1 à 5, 2 par défaut ? → *Oui.*
9. **Chacun ne ramasse et ne rappelle que ses propres objets** (armes, chargeurs, viseurs) ? → *Oui.*
10. **Viseurs** : vrais objets pris au présentoir ; la roue des viseurs (Y) n'existe plus qu'en créatif ? → *Oui.*
11. **Mode réel, au départ** : 3 chargeurs par arme longue, 2 pour le pistolet, 8 cartouches de fusil à pompe ; poches du
    plastron selon les armes portées sur le dos et la cuisse ? → *Oui.*
12. **Bacs** : infinis (un chargeur plein à chaque prise), et un chargeur relâché au-dessus disparaît ? → *Oui.*
13. **Avatar** : soldat simple, corps entier sans la tête, option « mains seules » ; on abandonne la ressemblance par la
    caméra du Quest (impossible avec Link) pour des couleurs choisies au menu ? → *Oui.*
14. **Rappel d'arme** : seuil fixe de 10 m, case grisée en dessous ? → *Oui.*
15. **Équipement de départ** : garder les 4 armes sur soi, et au plus 4 armes en réserve dans le menu X ? → *Oui.*
16. **Réglage des viseurs** : boutons sur le viseur (appui court = réticule, appui long = couleur) ? → *Oui.*
17. **Formes de réticule** : point rouge = point, point + cercle, chevron ; holo = cercle + point, cercle + croix,
    triangle, fer à cheval ? → *Oui.*
18. **Vision nocturne ×4 et thermique ×3** en lunettes ; vision nocturne sur le casque plus tard ? → *Oui.*
19. **Nouvelles armes** : pistolet-mitrailleur puis DMR ; fusil à verrou après le rechargement manuel ? → *Oui.*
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
