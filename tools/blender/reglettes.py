"""Vieilles réglettes à néon de la planque (choix 23, 25 et 26 du joueur) : au-dessus de la table, du tableau des réglages et de la feuille des touches.
Elles éclairent le panneau, jamais le joueur : on ne voit que leur dos de tôle. Repère de la page : x à droite, y en haut, +z vers le mur ; origine au
milieu du bord haut du panneau. Le tube lui-même est posé par HideoutBuilder.cs (Neon), aux mêmes cotes.
  bl.sh reglettes.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
look('reglette', (0.085, 0.108, 0.092), 0.50, 0.12, wear=0.95, worn=(0.15, 0.075, 0.04), grain=0.00022, scale=1100, spots=0.10, var=0.42)
look('emailsale', (0.40, 0.38, 0.30), 0.42, 0.0, wear=0.5, worn=(0.18, 0.09, 0.05), grain=0.0001, scale=1300, var=0.30)
look('cable', (0.016, 0.016, 0.017), 0.62, wear=0.3, grain=0.0001, var=0.15)
N, T = Vector((0, -0.94, 0.342)), Vector((0, 0.342, 0.94))      # vers où elle s'ouvre ; en travers


def strip(L, wall, at, foot):
    """L : longueur ; wall : z du mur ; at : milieu du dos (y, z) ; foot : y des pattes."""
    P = Vector((0, *at)); q = lambda x, a, b: tuple(P + Vector((x, 0, 0)) + T * a + N * b); zy = lambda a, b, r=None: (lambda v: (v[2], v[1]) + ((r,) if r else ()))(q(0, a, b)); h = L / 2; o = []
    out = [(.068, .041), (.070, .034), (.033, -.002), (.031, -.050), (-.031, -.050), (-.033, -.002), (-.070, .034), (-.068, .041)]
    inn = [(-.0655, .0405), (-.0675, .035), (-.0310, -.0005), (-.0290, -.048), (.0290, -.048), (.0310, -.0005), (.0675, .035), (.0655, .0405)]
    o.append(bevel(side([zy(*p) for p in out + inn], -h, h, 'reglette', 1), 0.0009, 1)); slice_z(o[0], *[-h + L * i / 10 for i in range(1, 10)], axis='x')
    o += [side([zy(*p) for p in ((-.030, .002), (.030, .002), (.030, .0035), (-.030, .0035))], -h + 0.004, h - 0.004, 'emailsale', 1)]
    for s in (-1, 1):
        x0, x1 = sorted((s * (h - .002), s * (h + .0015))); o.append(side([zy(*p) for p in out], x0, x1, 'reglette', 1))
        x0, x1 = sorted((s * (h - .048), s * (h - .022))); o.append(bevel(side([zy(*p) for p in ((-.014, .002), (.014, .002), (.014, .060), (-.014, .060))], x0, x1, 'emailsale', 1), 0.002, 1))
        x = s * L * .36; e = q(x, 0, -.054); o.append(tube([(x, foot, wall - .006), (x, foot + .030, wall - .05), (x, (foot + e[1]) / 2 + .055, (wall + e[2]) / 2 + .02), (x, e[1] + .045, e[2] + .012), e], .0085, 'reglette', 10))
        o.append(bevel(bx(x - .028, x + .028, foot - .030, foot + .030, wall - .010, wall, 'reglette', 0), .0015, 1))
        for u in (-.020, .020): o.append(lathe([(-.004, 0), (-.004, .0042), (0, .0060), (0, 0)], (x, foot + u, wall - .010), 'z', 8, 'zinc'))
        x0, x1 = x - .024, x + .024; o.append(bevel(side([zy(*p) for p in ((-.022, -.058), (.022, -.058), (.022, -.050), (-.022, -.050))], x0, x1, 'reglette', 1), .001, 1))
    for i in range(9):                                                     # rivets, sur le flanc qu'on voit
        x = -h + .05 + (L - .10) * i / 8; c = q(x, -.0325, -.026); o.append(ball(c, .0042, 'zinc', 8))
    e = q(h * .93, .010, -.050); o.append(tube([e, (e[0] + .02, e[1] + .05, e[2] + .06), (h * .97, foot + .02, wall - .012), (h * .97, foot + .35, wall - .010)] if wall > .06 else [e, (e[0] + .03, e[1] + .03, e[2] + .06), (h + .02, foot, wall + .02), (h + .02, foot - .30, wall + .03)], .0050, 'cable', 7))
    return o


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; trial = 'essai' in args
    clean(); ATELIER.update(dict(zoom=0.10, edge=0.0016, round=0.0012, ao=0.03, dust=(0.10, 0.085, 0.062)))
    Piece('Range/NeonBoard', *strip(1.80, .120, (.085, -.180), .165)); Piece('Range/NeonSheet', *strip(1.28, .100, (.085, -.200), .165), at=(0, .7, 0)); Piece('Range/NeonTable', *strip(1.24, .010, (.075, -.200), -.022), at=(0, 1.4, 0))
    make('Planque_Neons', 2048, bake_it=not trial, views=[dict(yaw=180, pitch=-8, at=(0, .08, 0), dist=1.5, lens=30), dict(yaw=215, pitch=12, at=(.5, .08, 0), dist=0.8, lens=40), dict(yaw=180, pitch=-8, at=(0, 1.45, 0), dist=1.3, lens=35)], res=(1200, 700))


if __name__ == '__main__': main()
