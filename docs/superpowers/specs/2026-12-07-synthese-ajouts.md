# Synthèse des ajouts : validée

Date : 2026-12-07 · Résume trois dossiers : **munitions et rechargement**, **tablette, râteliers et rappel**, **viseurs, heure,
avatar et armes** (même dossier `specs/`). Il suffit de répondre aux questions du §3 ; le détail reste dans les dossiers.
**Mise à jour (2026-12-07)** : ajout de tes premières réponses (sécurité au lieu d'un bouton d'éjection, sécurité
comme cran du sélecteur A, rechargement obligatoire, mode réel par défaut, pas de nouvelle arme pour le moment, accroupi
automatique, puis toutes les questions sur les munitions, dont la pompe et le verrou dès maintenant). Elles sont
marquées **validé** au §3.

## 1. Ordre de réalisation proposé

Chaque étape se teste dans le casque, et le jeu reste jouable entre deux étapes.

| # | Étape | Ce que tu verras |
|---|---|---|
| 1 | **Numéro unique pour chaque objet** (armes d'abord) | Rien : tout doit marcher comme avant. C'est la fondation des chargeurs, des râteliers et des viseurs. |
| 2 | Munitions : chargeurs qui gardent leurs balles, avec le même système de numéros | Affichage `29+1` ; B change encore le chargeur d'un coup (provisoire, jusqu'à l'étape 4) |
| 3 | **Plaque porte-chargeurs** visible sur la poitrine, prise et rangement à la main | Chargeurs sur le plastron, chez toi et chez les autres ; les poches s'allument quand la main approche |
| 4 | Mettre la **sécurité**, retirer le chargeur à la main, en insérer un, armer la culasse (balle visible dans la chambre) | Le vrai geste de rechargement, sans bouton d'éjection ; le puits du chargeur s'allume à l'approche |
| 5 | Modes réel (par défaut) et créatif, dotation de départ, un bac par type de munition | Le bac provisoire actuel disparaît |
| 5 bis | **Fusil à pompe** chargé cartouche par cartouche, pompe après chaque tir ; **fusil de précision à verrou** (à manœuvrer après chaque tir) | Les deux armes actuelles deviennent manuelles |
| 6 | Menu des réglages sur le bouton ≡ | Mode, dotation, douilles, chargeurs au sol réglables (d'ici là, réglés dans l'éditeur) |
| 7 | Tablette à chaque poste, qu'on actionne en tirant dessus | Laser depuis le canon, aucune balle perdue |
| 8 | **Avatar : torse et bras**, montés sur la plaque de l'étape 3 | Ton corps quand tu baisses les yeux |
| 9 | Coin équipement : râtelier d'armes, puis rappel d'arme à plus de 10 m | Plusieurs exemplaires d'une arme |
| 10 | Viseurs : couleur et réticules réglables par les boutons du viseur | Point rouge ou vert, formes de réticule |
| 11 | Viseurs physiques : ils tombent, plusieurs exemplaires, présentoir dans le coin équipement | Limite de 4 viseurs au sol |
| 12 | Heure de la journée, lune, projecteurs | Aube, midi, nuit… |
| 13 | Lunettes vision nocturne, puis thermique | Elles prennent leur sens la nuit |
| 14 | Avatar : jambes, **accroupi automatique quand tu te baisses** (l'étui de cuisse suit, c'est déjà commencé), réglage de la taille, couleurs de tenue | Ton corps s'accroupit avec toi |
| 15 | Finitions : douilles qu'on attrape (vues par tous tant qu'on les tient) | |
| 15.5 | Réalisme plus (ajout 2026-12-10) : culasses creuses avec vraie fenêtre d'éjection, chambres creuses où l'on voit l'étui ou la balle, canon qui bascule au recul ; d'abord sur le pistolet (fait avant l'avatar, voir docs/reference-pistolet.md), puis étendu aux autres armes | Les armes ont l'air d'armes vraies, de près |
| 16 | Plus tard : bots, micro battle royale | |

**Pas maintenant** (décidé) : nouvelles armes (pistolet-mitrailleur, fusil de tireur DMR), et donc aussi l'outil qui
fabrique les armes à partir de pièces. L'étape 1 laisse la porte ouverte pour les ajouter plus tard. Le verrou, lui,
arrive dès maintenant sur le fusil de précision actuel (étape 5 bis).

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
| Chargeurs au sol | Plafond de 12 dans un dossier, de 20 dans l'autre ; durées différentes | **Réglage de l'hôte** (**validé**) : ils restent, disparaissent tout de suite ou disparaissent après un délai ; plafond de 12 par joueur. |
| Heure | 4 heures prévues d'un côté, 6 de l'autre ; nuit grisée ou non | **6 heures au choix** (aube, midi, 17 h actuel, crépuscule, nuit de pleine lune, nuit noire), nuit utilisable dès l'étape 12 grâce aux projecteurs. |
| Boutons de la manette | Éjection, roue des viseurs et menu se marchaient dessus | Plus de bouton d'éjection (**validé**) : **X** armes · **Y** viseurs (appui simple, roue en créatif) · **A** sélecteur de tir, avec la **sécurité comme cran** (sécurité → coup par coup → rafale → auto, selon l'arme) · **≡** menu. **B ne sert plus à rien** pour l'instant (libre pour plus tard). |
| Fusil à pompe et fusil de précision | Un dossier les transformait, l'autre voulait de nouvelles armes | **Les deux armes actuelles deviennent manuelles** (**validé**, étape 5 bis) : pompe après chaque tir, verrou après chaque tir. Pas de nouvelle arme pour cela. |
| Plus d'armes | Le passage à plus de 4 armes était prévu deux fois | **Pas de nouvelle arme pour le moment** (**validé**). L'étape 1 suffit à les rendre possibles plus tard ; l'outil d'armes par pièces est reporté avec elles. |

## 3. Questions

**2026-12-07 : toutes validées par l'utilisateur (« parfait »), avec les recommandations ci-dessous pour celles qui n'avaient pas encore de réponse.** (les plus importantes d'abord)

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
   **Modifié le 2026-12-07 pour les armes** : une arme appartient au **dernier joueur qui l'a tenue**. Ramasser l'arme d'un autre au sol la rend mienne (ramassage et rappel pour moi seul). Chargeurs et viseurs restent personnels. Le numéro d'objet ne change jamais de main (son champ « propriétaire » = joueur pour qui il a été créé) ; le porteur est tenu à part (inventaire, `DroppedWeapon.OwnerPlayer`). Mis en œuvre à l'étape 9 (le contrôle `OwnedBy` du lâcher sera remplacé par « expéditeur = porteur, numéro pas déjà au sol »). Reste à demander : prise dans la main/l'étui d'un autre (proposé : au sol seulement) ; inventaire plein (refus ou l'arme tenue tombe).
10. **Viseurs** : vrais objets pris au présentoir ; la roue des viseurs (Y) n'existe plus qu'en créatif ? → *Oui.*
11. **Validé** : la dotation de départ est un réglage de l'hôte ; par défaut, 3 chargeurs pour le fusil d'assaut, 3 pour
    le fusil de précision, 2 pour le pistolet et 8 cartouches pour le fusil à pompe.
11 bis. **Validé** : les poches du plastron et le puits du chargeur s'allument quand la main approche.
12. **Validé** : un bac par type de munition.
12 bis. **Validé** : les chargeurs au sol sont un réglage de l'hôte (ils restent, disparaissent tout de suite ou
    disparaissent après un délai), avec un plafond de 12 par joueur.
12 ter. **Validé** : fusil à pompe chargé cartouche par cartouche, avec la pompe à manœuvrer après chaque tir
    (étape 5 bis).
12 quater. **Validé** : verrou à manœuvrer après chaque tir sur le fusil de précision actuel, dès maintenant
    (étape 5 bis).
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
22. **Douilles** : elles restent 45 s par défaut ? → *Oui.* (**Validé** : une douille attrapée est vue par tous tant
    qu'on la tient.)
23. **Validé le 2026-12-07** (réponses directes de l'utilisateur, relayées par les sessions) :
    - l'arme d'un autre ne se prend **qu'au sol**, jamais dans sa main ni dans ses étuis ; elle arrive avec son chargeur
      engagé et sa cartouche chambrée (ses balles la suivent) ;
    - **deux armes en main**, une par main, de n'importe quel type, chacune tire ; tenue à deux mains si l'autre main est
      libre ;
    - sur soi : 2 armes au plus dans le dos, 1 pistolet à la cuisse ; **réserve supprimée** (au plus 5 armes portées) ; le
      menu X ne montre que ce qu'on porte ; au départ la pompe est posée ailleurs (râtelier) ; deux mains occupées = on
      ne ramasse rien ;
    - pour recharger en tenant deux armes, il faut d'abord en ranger ou en poser une (pas de geste spécial).
    Mise en œuvre : l'étape 1 garde la réserve (rien de visible ne change) ; la réserve disparaît avec le râtelier
    (étape 9) ; « deux armes en main » devient une **étape à part**, après l'étape 1 et avant les munitions par chargeur.
    `LoadoutNet` déduit déjà l'arme en main de l'emplacement (deux mains = deux valeurs d'emplacement).

---

**Note pour la mise en œuvre** (pas utile à l'utilisateur) :
- Format unique `ItemId` : joueur propriétaire + compteur, avec un bit qui indique qui a créé l'objet (le propriétaire
  pour les armes et viseurs, l'hôte pour les chargeurs, que gère le `MagazineLedger` de l'hôte). Ainsi, les objets créés
  par le propriétaire et ceux créés par l'hôte ne peuvent jamais avoir le même numéro.
- L'étape 1 **ne touche pas `AmmoNet`** : il y a encore un exemplaire par modèle, et c'est le chantier munitions qui le
  remplace par `MagazineNet` et `ChamberNet`, indexés par l'ItemId de l'arme. On évite ainsi une refonte faite deux fois.
- L'heure vit dans `SessionSettings` (tous les réglages au même endroit) ; `TimeOfDay` la lit.
- Le chantier munitions crée `Core/AmmoSettings` (mode, dotation de départ, chargeurs au sol et plafond), réglable dans
  l'inspecteur en attendant la tablette et porté sur le réseau par `AmmoSettingsHolder`. À l'étape 6, il **rejoint
  `SessionSettings`** : un seul objet de réglages de l'hôte, et plus de `AmmoSettingsHolder` séparé. Les autres réglages
  du menu (douilles, heure, limites…) s'y ajoutent.
