# Menu dans le jeu, chargements filmés, vrais soldats (2026-12-24)

Demande : « un vrai menu […] un truc qui fait partie du jeu », pour le casque, le clavier et le téléphone, « avec des petits écrans de chargement,
avec cinématique », et « revoir aussi le skin des bonhommes ». Proposition de la planque acceptée le jour même (« tu peux lancer comme tu l'as mis »).

## Ce qui est fait
- **Plus de fenêtre noire** : le raccourci ouvre directement le jeu en plein écran. Casque ou clavier se choisit dans le jeu (page « Gate »), le
  choix est retenu (`Preferences`) ; au casque il repart seul après 5 s, sauf clic. On change d'avis dans Réglages.
- **Casque démarré par le jeu** (`XrStart`), seulement s'il est choisi. Logiciel bloqué : après 45 s un gardien, sur un autre fil, rouvre le jeu au
  clavier avec l'explication et ferme l'ancien. Vérifier : `VRFPS.exe -menu -essai-blocage`.
  Unity interrogeait le logiciel du casque avant même la première image (`xrsdk-pre-init-library` dans `boot.config`) : ligne retirée à la construction.
- **La planque** (`HideoutBuilder`, `StartMenu`, `MenuStation`) : accueil devant la brèche, carte punaisée sur la table (créer), radio (rejoindre),
  tableau électrique (réglages). Clavier et téléphone : la caméra va de l'un à l'autre. Casque : on se tourne, laser ou doigt ; ≡ recentre.
- **Réglages** : volume, souris, qualité d'image (Légère, Équilibrée, Belle), casque ou clavier.
- **Chargements** (`LoadingScreen`) : scène filmée du genre de ville choisi, but, conseils, avance ; 6 s au moins, un clic passe. Au casque : grand
  écran immobile dans le noir. Films et photos : `CinemaStudio.Films` puis `tools/cinema.sh` ; `CinemaStudio.Photos`.
- **Soldats** : deux modèles CC0 articulés (`tools/combattants.py`, `FighterMeshes`), `FighterPuppet` partagé par les bots, le menu et les films.

## Choix faits sans lui
« Rejoindre » ne dit pas quelle ville : film d'une ville au hasard. Partie lancée en ligne de commande au casque : pas de film.
