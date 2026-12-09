# Sons réels (CC0) — conception courte

**Date :** 2026-12-09 · **Demande :** `docs/idees-plus-tard.md`, « Sons réalistes ».

## Intention

Remplacer les sons fabriqués par le code (`Runtime/Audio/Synth`) par de vrais enregistrements, pour que le stand sonne
vrai. Licence CC0 ou équivalent seulement ; crédits et licence de chaque fichier notés dans le dépôt.

- **Buts :** un enregistrement réel pour chacun des 33 sons de `SoundId` que l'utilisateur valide à l'oreille.
- **Hors sujet :** nouveaux sons (nouvelles actions), changement des règles de lecture (distances, propagation,
  limites de voix) ; ces réglages restent ceux de `SoundCatalog`.
- **À éviter :** un son retenu sans licence vérifiée ; un mélange où un menu couvre un tir (niveaux incohérents).

## Approches

1. **Freesound, versions d'écoute HQ (OGG ~192 kb/s), sans compte** — retenue par l'utilisateur.
2. Freesound, fichiers originaux (compte + clé d'accès de l'utilisateur) — plus tard peut-être.
3. Packs Kenney (CC0) en complément pour les menus — plus tard peut-être.

## Ce qui est décidé

- **Choix à l'oreille par l'utilisateur (méthode A).** Claude ne peut pas écouter : il ne fait que présélectionner.
- **Page de choix :** un fichier HTML local (`tools/sons/choix.html`), ouvert dans le navigateur. Pour chaque son du
  jeu : sa description en français, 2 ou 3 candidats Freesound CC0 (lecteur, titre, auteur, durée, lien vers la page),
  cases à cocher, et « aucun, cherche autre chose ». Un bouton copie les choix ; l'utilisateur les colle dans la
  conversation. *(Mon choix : plusieurs cases cochées = plusieurs variantes jouées en alternance, comme aujourd'hui.)*
- **Présélection (mon choix) :** recherche Freesound filtrée CC0, licence relue sur la page de chaque son, durée et
  description lues ; tirs enregistrés en extérieur de préférence (écho naturel des buttes).
- **Traitement (mon choix), ffmpeg :** silences coupés, WAV 48 kHz mono, niveaux égalisés par famille (tirs >
  mécanique > cibles > menus > ambiance), crête au réglage `Peak` actuel. Tirs lointains : candidat « distant » retenu,
  sinon dérivé du tir proche choisi (passe-bas + atténuation), noté comme tel dans les crédits.
- **Intégration (mon choix) :** les enregistrements vont dans `Assets/VRFPS/Audio/Recorded/` (`<SoundId>_<n>.wav`).
  `SoundBankBuilder` prend les enregistrements d'un son s'il y en a (nombre de variantes = nombre de fichiers), sinon
  garde la synthèse. Un son sans choix garde donc le son actuel jusqu'au tour suivant. Test EditMode du choix.
- **Crédits :** `Assets/VRFPS/Audio/Recorded/CREDITS.md` — fichier, son du jeu, titre, auteur, lien, licence (CC0),
  traitement appliqué.

## Laissé à l'exécution

Mots de recherche par son, choix des 2-3 candidats, réglages exacts de coupe et de niveau, et vérification au casque
par l'utilisateur à la fin (liste fournie).
