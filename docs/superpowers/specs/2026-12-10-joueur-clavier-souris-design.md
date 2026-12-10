# Joueur clavier-souris (instance de test)

Demande (2026-12-10) : « une instance clavier-souris seulement, pour les tests » — deux instances VR à la fois sont ingérables.

## Décision
Le joueur clavier-souris tient le rôle du casque et des manettes : il place la tête et les deux mains du rig et presse les
gâchettes (`PlayerInputs.VirtualHands`). Tout le reste (prises, étuis, plastron, puits, culasse, réseau) est le code du jeu,
inchangé : ce qu'on teste au clavier est ce que fait un joueur VR.

Écartés : simulateur XRI (une main à la fois, inutilisable pour jouer ; remplacé aussi « sans casque ») ; un second jeu de
règles « FPS plat » (testerait autre chose que le jeu).

## Qui joue au clavier
- Joueur virtuel Multiplayer Play Mode (Player 2…) : clavier et client, sauf tag `VR` (ancien comportement : client VR).
- Exécutable avec `-clavier` (`-heberger`, `-rejoindre <ip>`, `-port <n>`) : `tools/clavier.cmd` le lance.
- Éditeur principal sans casque actif : clavier, hôte.
L'instance clavier ne démarre jamais OpenXR (le casque reste à l'autre). Un client clavier attend l'hôte et se reconnecte seul.

## Commandes
Voir README. Le réticule au centre dit où va la main (E) et la balle ; clic droit : œil dans le viseur.

## Pas couvert (YAGNI)
Deux armes à la fois, sac d'inventaire, boutons des viseurs, cartouches à l'unité : restent à tester en VR.
