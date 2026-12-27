"""Gros tampon de bois de la carte (page « Créer une partie »), avec les punaises de ses photos. Mêmes formes que docs/preparation/maquettes/rendu.py.
  bl.sh tampon.py [CarteTampon] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
import comptoir                                      # ses matières : gomme, chêne, noyer, laiton

look('tete', (0.030, 0.085, 0.050), 0.22, wear=0.35, worn=(0.10, 0.14, 0.11), grain=0.00002)
U = 0.0981                                           # une unité de la maquette (100 px) sur la vraie table (m)


def stamp():
    """Semelle dans z = 0, poignée tournée vers −z."""
    b = lambda w, h, z0, z1, m, e, n=3: bevel(bx(-w / 2 * U, w / 2 * U, -h / 2 * U, h / 2 * U, -z1 * U, -z0 * U, m, 0), e, n)
    grip = [(.50, .30), (.50, .66), (.56, .68), (.63, .64), (.68, .46), (.80, .30), (1.00, .25), (1.20, .28), (1.40, .40), (1.60, .50), (1.78, .52), (1.95, .46), (2.07, .32), (2.12, .14), (2.13, 0)]
    ring = [(.515, .69), (.515, .73), (.545, .735), (.565, .70), (.565, .60), (.515, .60)]
    turn = lambda p, m: lathe([(-z * U, r * U) for z, r in p], (0, 0, 0), 'z', 48, m)
    return [b(3.34, 2.79, .0, .10, 'gomme', .001, 1), b(3.42, 2.87, .10, .52, 'chene.x', .006), turn(grip, 'noyer.z'), turn(ring, 'laiton')]


def pin(): return [lathe([(0.012, 0), (0.012, 0.0014), (0.0, 0.0014), (-0.0005, 0.0060), (-0.0022, 0.0066), (-0.0052, 0.0060), (-0.0070, 0.0038), (-0.0075, 0)], (0, 0, 0), 'z', 24, 'tete')]


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.35, edge=0.0014, round=0.0008, ao=0.030, dust=(0.020, 0.017, 0.013))
    Piece('Range/MenuStamp', *stamp()); Piece('Range/MenuPin', *pin())
    make('Stand_Tampon', 1024, bake_it=not trial, views=[dict(yaw=200, pitch=-35, at=(0, 0, -0.08), dist=0.9, lens=45)], res=(1000, 800))
