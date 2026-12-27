"""Caisses à trouver en ville : deux caisses de bois peint empilées, celle du dessus ouverte sur un lit de toile (choix 18A du joueur).
Longue pour une arme, courte pour le reste. Repère : y = 0 au sol, l'objet se pose à y = 0,60, le couvercle est vers −z (le mur), l'écrit vers +z.
  bl.sh caisses.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

look('vert', (0.085, 0.100, 0.060), 0.82, wear=0.55, worn=(0.30, 0.235, 0.15), grain=0.0004, scale=260, var=0.30)
look('toile', (0.34, 0.265, 0.155), 0.95, wear=0.25, worn=(0.22, 0.165, 0.09), grain=0.0006, scale=900, var=0.22)
look('fer', (0.050, 0.047, 0.043), 0.52, metal=0.8, wear=0.45, worn=(0.24, 0.13, 0.06), grain=0.0001, scale=700, var=0.2)
trial = 'essai' in sys.argv; clean()
ATELIER.update(zoom=0.9, edge=0.0025, round=0.0015, ao=0.10)
D, E, RIM, BED = 0.44, 0.020, 0.660, 0.598


def chest(name, L, half):
    o, w, d = [], L / 2, D / 2
    for y0, y1 in ((0.0, 0.290), (0.300, RIM)):
        for s in (-1, 1):
            o.append(bx(-w, w, y0 + 0.02 * (y0 == 0), y1, s * d - E * (s > 0), s * d + E * (s < 0), 'vert', 0.003))
            o.append(bx(s * w - E * (s > 0), s * w + E * (s < 0), y0 + 0.02 * (y0 == 0), y1, -d + E, d - E, 'vert', 0))
            # Deux traverses devant et derrière, une poignée de bois à chaque bout.
            for x in (-half, half): o.append(bx(x - 0.032, x + 0.032, y0, y1, s * d, s * (d + 0.016), 'vert', 0))
            o.append(bx(s * w, s * (w + 0.022), (y0 + y1) / 2 - 0.022, (y0 + y1) / 2 + 0.022, -0.11, 0.11, 'vert', 0))
            for x in (-1, 1):
                for y in (y0 + 0.045, y1 - 0.040): o.append(bx(x * (w + 0.0025) - x * 0.062, x * (w + 0.0025), y - 0.030, y + 0.030, s * (d - 0.02), s * (d + 0.0035), 'fer', 0))
    o += [bx(-w, w, 0.270, 0.292, -d, d, 'vert', 0.002), bx(-w + E, w - E, BED - 0.05, BED, -d + E, d - E, 'toile', 0.006)]
    # Couvercle ouvert, un peu en arrière, et ses deux charnières.
    lid = [bx(-w, w, 0, 0.43, -0.024, 0, 'vert', 0.003)] + [bx(x - 0.032, x + 0.032, 0.03, 0.40, 0, 0.014, 'vert', 0) for x in (-half, half)]
    for b in lid: rotate(b, (0, 0, 0), (-9, 0, 0)); bend(b, lambda x, y, z: (x, y + RIM - 0.002, z - d - 0.002))
    o += lid + [cyl((x, RIM, -d - 0.004), 0.008, 0.07, 'x', 6, 'fer') for x in (-half * 0.72, half * 0.72)]
    Piece(name, *o)


chest('City/CaisseArme', 1.24, 0.42)
Piece.all[-1].at = Vector((0, 0, 0))
chest('City/CaisseObjet', 0.62, 0.20)
Piece.all[-1].at = Vector((1.25, 0, 0))
make('Ville_Caisses', 1024, bake_it=not trial, views=[dict(yaw=25, pitch=28, dist=3.4, lens=50), dict(yaw=-150, pitch=20, dist=3.4, lens=50)], res=(900, 640))
