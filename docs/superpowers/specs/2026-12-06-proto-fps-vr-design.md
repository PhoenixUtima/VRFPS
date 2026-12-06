# Prototype FPS VR — document de conception

Date : 2026-12-06 · Statut : à valider

## 1. Intention

Un FPS VR sur PC où le maniement des armes est le cœur du plaisir : tenir l'arme à une ou deux mains, viser dans une vraie lunette, changer d'arme et de viseur sans casser l'immersion. Le jeu est **solo pour l'instant mais pensé dès le départ pour le multijoueur** : le prototype tourne déjà sur une architecture réseau (le solo = une partie hébergée à un seul joueur), pour ne rien réécrire le jour où on ajoute d'autres joueurs.

Le prototype prend la forme d'un **stand de tir** : il sert à valider les sensations (prise en main, lunette, HUD, changement d'arme) avant d'investir dans des ennemis et des niveaux.

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs du prototype**
- Arme tenue à une main ou à deux mains, la deuxième main sur le garde-main stabilise et oriente l'arme.
- 4 armes, changées via une roue.
- Plusieurs viseurs par arme, changés sur l'arme.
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
- Changement d'arme par **roue** ; ramassage au sol / étagère **après le prototype**.
- Changement de viseur visible sur l'arme.

## 6. Conception technique

### 6.1 Socle
- Unity 6, rendu **URP**.
- **OpenXR** (profils Meta Quest Touch + Valve Index / HTC Vive pour SteamVR).
- **XR Interaction Toolkit 3.x** (prises, interacteurs, locomotion, simulateur de casque).
- **Netcode for GameObjects 2.x** + Unity Transport ; **Multiplayer Play Mode** pour lancer un 2ᵉ joueur dans l'éditeur.

### 6.2 Joueur
- Prefab joueur réseau : tête + deux mains synchronisées (transform piloté par le propriétaire).
- Ce qui ne concerne que le joueur local (caméras, lunettes rendues, HUD) n'existe que chez lui.
- Locomotion : déplacement au joystick (gauche) + rotation par crans (droit), téléportation en option. *(choix de Claude : standard VR, limite la nausée)*
- Réglage main dominante (droitier/gaucher) et œil directeur. *(choix de Claude)*

### 6.3 Prise de l'arme
- Main principale sur la poignée : l'arme suit la main.
- Main secondaire sur le garde-main : l'arme s'oriente de la main principale vers la main secondaire (visée stabilisée).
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
- **Changement** : un bouton de la main qui tient le garde-main (ou de la main principale à une main) fait défiler les viseurs compatibles ; le viseur change physiquement sur le rail avec une petite animation.
- Performance : une seule caméra de lunette active (arme en main), à résolution réduite, coupée quand la lunette n'est pas proche de l'œil.

### 6.6 HUD dans le réticule
- S'affiche quand l'œil directeur est **dans la zone de visée** du viseur (distance et angle sous des seuils réglables), avec un fondu.
- Contenu : munitions, nom de l'arme, viseur actif / grossissement, distance de la cible visée (télémètre).
- Dessiné dans la lentille (lunette) ou sur la vitre (point rouge, holo), en périphérie du réticule pour ne pas gêner la visée. Rien pour les mires.

### 6.7 HUD de casque « Tony Stark »
- Affichage légèrement courbé, sur les bords de la vision, qui suit la tête avec un très léger retard (effet visière).
- Contenu : arme et munitions, viseur actif, score / cibles touchées, petit indicateur réseau (hôte / joueurs).
- Se fond quand le HUD du réticule est actif. Le centre de la vue reste toujours libre.

### 6.8 Roue d'armes
- Maintenir un bouton → une roue de 4 secteurs apparaît autour de la main ; on choisit en orientant le joystick (ou en pointant), on relâche pour équiper.
- L'arme apparaît dans la main dominante ; l'arme équipée est synchronisée en réseau.

### 6.9 Tirs et réseau
- Le joueur appuie sur la gâchette → demande de tir envoyée à l'hôte (origine + direction du canon).
- L'hôte vérifie (munitions, cadence), fait le lancer de rayon, applique les touches aux cibles.
- Effets (flash, impact, son) diffusés à tous les joueurs ; le tireur les voit immédiatement chez lui sans attendre l'hôte.
- État partagé : arme équipée, viseur actif, munitions, cibles (touchées / score).
- État strictement local : rendu des lunettes, HUD, roue.

### 6.10 Stand de tir
- Couloirs avec cibles fixes à 10, 25, 50, 100 et 200 m, quelques cibles mobiles, un panneau de score.
- Bouton pour réinitialiser les cibles.

### 6.11 Commandes *(choix de Claude, ajustables)*
| Action | Commande |
|---|---|
| Prendre / lâcher | Bouton de prise (grip) |
| Tirer | Gâchette |
| Recharger | A / X (main de l'arme) |
| Changer de viseur | B / Y |
| Roue d'armes | Clic du joystick de la main dominante (maintenu) |
| Se déplacer / tourner | Joystick gauche / droit |

Quand la roue est ouverte, le joystick sert à choisir dans la roue et la rotation est suspendue (pas de conflit avec la rotation par crans).

### 6.12 Tests
- Tests automatiques sur la logique pure : sélection dans la roue, cycle des viseurs compatibles, munitions/cadence, calcul de la zone de visée de l'œil.
- Test du multi : 2ᵉ joueur via Multiplayer Play Mode avec le simulateur de casque sur écran.
- Test dans le casque à chaque étape visuelle (lunette, HUD, prise à deux mains).

## 7. Laissé au développeur
- Valeurs exactes (seuils de zone de visée, recul, cadences, dégâts).
- Organisation des dossiers et noms des scripts.
- Formes et matériaux provisoires des armes et du stand.

## 8. Emplacement
Projet dans `C:\Users\utilisateur\Documents\0VRFPS`, dépôt git local (pas de mise en ligne sans accord).
