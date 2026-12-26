# Haut de l'écran : règle de boussole (version A, choisie le 2026-12-26)

**But.** Remplacer les deux lignes de texte du haut, illisibles sur un ciel clair, par une boussole qui colle au jeu. Clavier et téléphone ; le casque garde ses lignes (une bande fixe devant les yeux est à essayer à part).

**Versions montrées.** A : règle graduée, tout d'un coup d'œil, la plus large. B : incrustation caméra, fidèle mais score dans le coin. C : cap seul, presque vide mais score invisible. **Choisie : A.**

**Contenu.**
- Curseur ambre fixe au milieu, la règle défile : trait tous les 5°, chiffre tous les 15°, N, NE, E… Le nord est +z, comme le soleil. Fond sombre qui s'efface aux bouts.
- À gauche : vague, score ou vivants. À droite : temps, bots restants ou cercle. Abattus en petit.
- Losange ambre : drapeau, base quand on le porte, zone, prochain cercle s'il faut bouger. Hors de la règle, il attend au bord. Aucun ennemi montré, sauf le drapeau qu'il porte, déjà visible en ville.
- Sous la règle : le but du mode avant le début, les points gagnés à la fin.
- Hors manche : la boussole seule. Téléphone : la date passe dessous ; écran trop étroit, la règle passe sous les boutons.

**Code.** `Core/CompassRules.cs` (calculs), `Desktop/CompassBar.cs` (dessin), `UI/MatchHud.cs` (`Left`, `Right`, `Under`, `Goals`).
