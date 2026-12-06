# Prototype FPS VR — document de conception

Date : 2026-12-06 · Statut : validé

## 1. Intention

Un FPS VR sur PC où le maniement des armes est le cœur du plaisir : tenir l'arme à une ou deux mains, viser dans une vraie lunette, changer d'arme et de viseur sans casser l'immersion. Le jeu est **solo pour l'instant mais pensé dès le départ pour le multijoueur** : le prototype tourne déjà sur une architecture réseau (le solo = une partie hébergée à un seul joueur), pour ne rien réécrire le jour où on ajoute d'autres joueurs.

Le prototype prend la forme d'un **stand de tir** : il sert à valider les sensations (prise en main, lunette, HUD, changement d'arme) avant d'investir dans des ennemis et des niveaux.

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs du prototype**
- Arme tenue à une main ou à deux mains, la deuxième main sur le garde-main stabilise et oriente l'arme.
- 4 armes, interverties depuis un inventaire (X).
- Plusieurs viseurs par arme, changés à la main sur le rail, rangés dans un inventaire (Y).
- Lunettes réalistes (zoom uniquement dans la lentille, ombre de lunette si l'œil est mal placé).
- HUD dans le réticule quand l'œil est bien aligné dans le viseur.
- HUD de casque « façon Tony Stark » le reste du temps.
- Architecture réseau en place (hôte local), testable avec un 2ᵉ joueur simulé sur écran.

**Non-objectifs (plus tard)**
- Ramasser des armes au sol ou sur une étagère, étuis sur le corps.
- Rechargement réaliste (sortir/insérer le chargeur à la main).
- Ennemis, IA, niveaux, campagne.
- Multijoueur par Internet (salons, matchmaking, relais) — seulement l'architecture et le test local.
- Graphismes finaux, sons travaillés.

**Anti-objectifs (échec même si « ça marche »)**
- Une lunette qui n'est qu'une image zoomée collée sur un disque, sans effet d'œil/ombre.
- Un HUD qui gêne la visée ou masque le centre de la vue.
- Un jeu qui donne la nausée (mouvements de caméra imposés, saccades sous 72 i/s).
- Un code solo qu'il faudra réécrire pour le multi.

## 3. Contraintes

- Matériel : PC avec RTX 4060, casque Meta Quest via Meta Horizon Link (doit aussi marcher sous SteamVR).
- Moteur : **Unity 6 (6000.4.10f1)**, déjà installé.
- Cible : 72 à 90 images/seconde stables dans le casque, lunette active comprise.

## 4. Approches envisagées

| Approche | Pour | Contre |
|---|---|---|
| **A. Réseau dès le départ, solo = partie à un joueur** *(choisie)* | Rien à réécrire pour passer en multi ; les tirs/dégâts sont déjà gérés par l'hôte | Prototype ~20-30 % plus long |
| B. Solo pur bien rangé, réseau branché plus tard | Prototype plus rapide | Grosse reprise des tirs et armes au passage en multi |
| Unreal Engine | Multi intégré nativement | Logique surtout en Blueprints (binaires), que Claude ne peut pas éditer proprement |

**Choix de l'utilisateur : A**, parce que le multi est l'horizon visé.

## 5. Ce qui a été décidé avec l'utilisateur

- Solo d'abord, conçu pour le multi (approche A).
- Prise de l'arme à une ou deux mains.
- Lunette réaliste.
- HUD **dans le réticule** quand on voit assez dedans ; **sinon HUD façon Tony Stark**.
- **Viseurs sur rail, à la main** : on retire le viseur du rail, il part dans un inventaire de viseurs (ouvert avec **Y**), on y attrape un autre viseur et on le glisse sur le rail.
- **Armes** : **X** intervertit l'arme en main avec une arme de l'inventaire. Ramassage au sol / étagère **après le prototype**.
- **Recharger : B.** **A : mode de tir** (coup par coup / rafale / auto selon l'arme), affiché dans l'hologramme de munitions ; à terme remplacé par un sélecteur sur l'arme basculé au pouce.
- **Gâchettes** : la gâchette de la manette qui tient la poignée tire ; la gâchette de l'autre manette (sur le canon) affiche les balles restantes en hologramme.
- **Prise par la gâchette latérale (grip)** : une main = l'arme tenue par la poignée ; deuxième main = elle attrape le canon là où elle le touche vraiment (pas de prise dans le vide). Changer de main : lâcher la 2ᵉ main, lui faire prendre la poignée, lâcher la poignée avec la 1ʳᵉ, reprendre le canon avec la 1ʳᵉ.
- **Long terme** : le moins de boutons possible, tout passe par les gâchettes principale et latérale ; les boutons du prototype sont provisoires.

## 6. Conception technique

### 6.1 Socle
- Unity 6, rendu **URP**.
- **OpenXR** (profils Meta Quest Touch + Valve Index / HTC Vive pour SteamVR).
- **XR Interaction Toolkit 3.x** (prises, interacteurs, locomotion, simulateur de casque).
- **Netcode for GameObjects 2.x** + Unity Transport ; **Multiplayer Play Mode** pour lancer un 2ᵉ joueur dans l'éditeur.

### 6.2 Joueur
- Prefab joueur réseau : tête + deux mains synchronisées (transform piloté par le propriétaire).
- Ce qui ne concerne que le joueur local (caméras, lunettes rendues, HUD) n'existe que chez lui.
- Locomotion : **déplacement fluide** au joystick (gauche) + rotation par crans (droit). **Pas de téléportation** (décision utilisateur).
- Réglage de l'œil directeur. Pas de réglage droitier/gaucher : la main qui tient la poignée devient la main de tir, quelle qu'elle soit. *(choix de Claude)*

### 6.3 Prise de l'arme (gâchette latérale)
- **Une main** : appuyer sur la gâchette latérale près de l'arme → l'arme est tenue **par la poignée** (elle se cale dans la main) ; cette main devient la **main de tir**.
- **Deux mains** : l'autre main appuie sur sa gâchette latérale ; si la paume **touche réellement le canon / garde-main** (zone qui épouse la pièce, tolérance de 3 cm), elle l'attrape et l'arme s'oriente de la poignée vers cette main (visée stabilisée). Main dans le vide : rien ne se passe.
- **Changer de main** (geste réaliste, sans bouton) : la main du canon lâche → elle prend la poignée (passage de relais : la poignée change de main dès que la nouvelle main la saisit, l'ancienne se retrouve libre) → l'ancienne main de tir lâche → elle reprend le canon. La main de tir et la main du canon s'inversent automatiquement.
- Lâcher la poignée sans autre main sur l'arme : l'arme retourne dans l'inventaire (pas de chute au sol dans le prototype). *(choix de Claude ; le sol et les étagères viendront après)*
- À une main, une arme longue a plus de balancement et de recul qu'à deux mains ; le pistolet se tient bien à une main. *(choix de Claude, pour le réalisme)*
- Recul appliqué visuellement à l'arme (remontée + retour), plus marqué à une main.

### 6.4 Les 4 armes *(choix de Claude)*
| Arme | Mains | Viseurs compatibles |
|---|---|---|
| Pistolet | 1 ou 2 | Mires, point rouge |
| Fusil d'assaut | 2 (1 possible) | Mires, point rouge, holographique, lunette ×4 |
| Fusil à pompe | 2 (1 possible) | Mires, point rouge, holographique |
| Fusil de précision | 2 (1 possible) | Mires, lunette ×4, lunette ×8 |

Modèles en formes simples (prototype). Munitions par chargeur ; rechargement par bouton pour le prototype.

### 6.5 Viseurs
- **Mires** : géométrie sur l'arme, rien de spécial.
- **Point rouge / holographique** : réticule projeté « à l'infini » par shader, il reste sur la cible quand la tête bouge (parallaxe correcte), visible seulement à travers la vitre du viseur.
- **Lunettes ×4 / ×8** : une caméra placée dans la lunette rend la vue zoomée sur une texture affichée dans la lentille. Le shader de la lentille calcule, **pour chaque œil**, la position de l'œil par rapport à l'axe de la lunette : l'image et le réticule se décalent, une ombre noire en anneau envahit la lentille si l'œil est trop loin ou décentré (comme une vraie lunette).
- **Changement sur rail, à la main** :
  - La main libre (ou celle du canon) attrape le viseur monté et le tire hors du rail → il part automatiquement dans l'**inventaire de viseurs**.
  - **Y** ouvre/ferme l'inventaire de viseurs : un panneau holographique près de la main, qui montre les viseurs disponibles (les incompatibles avec l'arme sont grisés).
  - On attrape un viseur dans le panneau et on l'approche du rail : il s'aligne (aimantation + aperçu de la position), on le glisse le long du rail pour régler sa position avant/arrière, on lâche → il est fixé.
  - Un viseur lâché ailleurs que sur le rail retourne dans l'inventaire.
  - Sans viseur monté, on vise avec les mires (rabattables).
- Performance : une seule caméra de lunette active (arme en main), à résolution réduite, coupée quand la lunette n'est pas proche de l'œil.

### 6.6 HUD dans le réticule
- S'affiche quand l'œil directeur est **dans la zone de visée** du viseur (distance et angle sous des seuils réglables), avec un fondu.
- Contenu : munitions, nom de l'arme, viseur actif / grossissement, distance de la cible visée (télémètre).
- Dessiné dans la lentille (lunette) ou sur la vitre (point rouge, holo), en périphérie du réticule pour ne pas gêner la visée. Rien pour les mires.

### 6.7 HUD de casque « Tony Stark »
- Affichage légèrement courbé, sur les bords de la vision, qui suit la tête avec un très léger retard (effet visière).
- Contenu : arme et munitions, viseur actif, score / cibles touchées, petit indicateur réseau (hôte / joueurs).
- Se fond quand le HUD du réticule est actif. Le centre de la vue reste toujours libre.

### 6.8 Inventaire d'armes (X)
- **X** ouvre l'inventaire d'armes : panneau holographique du même style que celui des viseurs, avec les 4 armes.
- On attrape une arme dans le panneau (gâchette latérale) → elle arrive dans la main par la poignée, et l'arme qu'on tenait part dans l'inventaire (interversion). *(proposition de Claude)*
- Chaque arme garde dans l'inventaire son viseur monté et ses munitions.
- L'arme en main est synchronisée en réseau.

### 6.8 bis Hologramme de munitions
- La **gâchette principale de la main du canon** (celle qui ne tire pas) affiche, tant qu'on la presse, le nombre de balles restantes en hologramme au-dessus de l'arme (balles du chargeur + chargeurs de réserve).

### 6.9 Tirs et réseau
- Le joueur appuie sur la gâchette → demande de tir envoyée à l'hôte (origine + direction du canon).
- L'hôte vérifie (munitions, cadence), fait le lancer de rayon, applique les touches aux cibles.
- Effets (flash, impact, son) diffusés à tous les joueurs ; le tireur les voit immédiatement chez lui sans attendre l'hôte.
- État partagé : arme en main, viseur monté et sa position sur le rail, inventaire, munitions, quelle main tient quoi, cibles (touchées / score).
- État strictement local : rendu des lunettes, HUD, panneaux d'inventaire, hologramme de munitions.

### 6.10 Stand de tir
- Couloirs avec cibles fixes à 10, 25, 50, 100 et 200 m, quelques cibles mobiles, un panneau de score.
- Bouton pour réinitialiser les cibles.

### 6.11 Commandes *(décidées avec l'utilisateur)*
| Action | Commande |
|---|---|
| Tenir par la poignée / attraper le canon | Gâchette latérale (grip) |
| Tirer | Gâchette principale de la main sur la poignée |
| Hologramme des balles restantes | Gâchette principale de la main sur le canon |
| Inventaire de viseurs | Y |
| Inventaire d'armes | X |
| Recharger | B |
| Mode de tir (coup par coup / rafale / auto, selon l'arme) | A |
| Se déplacer / tourner | Joystick gauche / droit |

Objectif long terme : supprimer les boutons au profit des gestes (gâchettes principale et latérale seulement). Les boutons X, Y, B sont des raccourcis de prototype.

### 6.12 Tests
- Tests automatiques sur la logique pure : interversion d'armes dans l'inventaire, compatibilité viseur/arme et position sur le rail, passage de relais entre les mains, munitions/cadence, calcul de la zone de visée de l'œil.
- Test du multi : 2ᵉ joueur via Multiplayer Play Mode avec le simulateur de casque sur écran.
- Test dans le casque à chaque étape visuelle (lunette, HUD, prise à deux mains).

## 7. Laissé au développeur
- Valeurs exactes (seuils de zone de visée, recul, cadences, dégâts).
- Organisation des dossiers et noms des scripts.
- Formes et matériaux provisoires des armes et du stand.

## 8. Emplacement
Projet dans `C:\Users\utilisateur\Documents\0VRFPS`, dépôt git local (pas de mise en ligne sans accord).
