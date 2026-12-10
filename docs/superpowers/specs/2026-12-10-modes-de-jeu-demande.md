# Parties à 10, modes de jeu, ville générée : demande et proposition

Remplace les règles de la fiche 2026-12-10-battle-royale-design.md (carte de 150 m, 5 combattants). Le cercle et les manches
de Core/BattleRules.cs restent utilisables. **Proposition en attente de l'accord de l'utilisateur.**

## Demandé (2026-12-10, ses mots)
« Il y a 10 joueurs max, les joueurs non connecter son en bot, pont cloudflare pour le pont inter joueurs, (il faudra faire une
app mobile aussi xD) Plusieurs mode de jeu, Stand de tir, [J vs Bot, J vs J/Bot, J vs J] > Pour ces trois la sous mods, Capture
de drapeau (solo / équipe); mêlée générale (dernier en vie, avec X respawn), équipe contre équipe (derniere en vie respawn de
plus en plus longue tant qu'il y a des joueurs de l'equipe en vie, plus il y en a plus la regen va vite (mais augmente a chaque
mort)), sugestion ? Départ pistolet seul avec 1 chargeur. En fonction du mode de jeu, il y a du temps, un objectifs, un cercle
(aléatoire), autres... Pour la carte 300 metre serait bien. Des models de maison réaliste, de murs, d'element de ville, tout ca
pour générer une carte plus ou moins avec du dénivelé, les batiments généré aléatoirement, les spawn aussi, les objets armes
uniquement en interieur, les objets autres un peu partout mais de manière equilibrée. Donc il faudrat faire un menu de démarage
plutot que dapparaitre directement dans le stand de tir. »

## Vérifié
- Pont Cloudflare : Unity Transport 2.7.5 sait passer en WebSocket chiffré vers un nom de domaine (UseWebSockets,
  UseEncryption, SetClientSecrets) ; cloudflared est installé sur ce PC. Sur le papier seulement : aucun essai fait.
  Limite : tout passe en TCP, une perte de paquet retarde la suite. En réseau local, garder la liaison directe (UDP).
- Jamais essayé à plus de 2 joueurs et 4 bots.

## Proposé
- Adversaires : J vs Bots = joueurs alliés contre les bots ; J vs J/Bots = places vides en bots ; J vs J = sans bots.
- Un joueur qui part devient un bot, un joueur qui arrive prend la place d'un bot.
- Retour en équipe : (5 s + 5 s par mort déjà subie), décompté ×1 avec un allié debout, +0,25 par allié de plus ; équipe entière
  à terre = perdu.
- Drapeau en solo : un seul drapeau au centre, chacun le rapporte à sa base. En équipe : un drapeau par camp.
- **Validé par l'utilisateur (2026-12-10)**, modes en plus : survie par vagues (joueurs contre bots), zone à tenir, battle royale (mêlée, 0 retour, cercle).
- Rejoindre par un code court ; l'adresse du pont est cachée derrière.
- Maisons : bâtiments par modules faits pour le jeu (vraies portes, fenêtres, étages), textures photo et objets CC0.
- Carte tirée d'une graine partagée : chaque machine construit la même ville.

## Ordre proposé
1. Essai réel du pont Cloudflare. 2. Menu de démarrage et parties à 10. 3. Ville de 300 m jouable, formes simples.
4. Mêlée, équipes, drapeau, cercle. 5. Objets et armes à trouver. 6. Maisons et décor réalistes. 7. Application mobile.
