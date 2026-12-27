"""Pièces du tableau électrique (page « Réglages ») : étiquettes vissées, touches, voyants, leviers, curseurs. Mêmes formes que docs/preparation/maquettes/rendu.py ;
posées sur la façade par BoardFace, chacune son pied en z = 0, tournée vers −z.
  bl.sh tableau.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
import poste

PX = 0.001582; U = 100 * PX; FLAT = 0.62               # un pixel de la maquette sur le tableau (m) ; relief des touches, réduit : elles dépassent moins vers la main

look('plaque', (0.016, 0.015, 0.0135), 0.38, wear=0.45, worn=(0.055, 0.050, 0.043), grain=0.00008, scale=1300, var=0.18)
look('laquenoire', (0.006, 0.005, 0.0045), 0.10, wear=0.0, grain=0.0)
look('verrevoyant', (0.20, 0.040, 0.010), 0.10, wear=0.0, grain=0.0)
look('bakelite', (0.115, 0.100, 0.080), 0.30, wear=0.4, worn=(0.20, 0.17, 0.13), grain=0.00006, scale=1500, var=0.14)
look('traitambre', (0.75, 0.24, 0.03), 0.45, wear=0.15, worn=(0.4, 0.14, 0.03), grain=0.0)

k = lambda w, h, **o: poste.key(w, h, U, flat=FLAT, mat=o.pop('mat', 'plaque'), **o)
turn = lambda p, m, x=0, y=0, s=28: lathe([(-z * U, r * U) for r, z in p], (x * U, y * U, 0), 'z', s, m)


def plate():
    w = 300; o = [k(w, 46, top_=.10, soft=.03, dip=0, e=.02)]
    for s in (-1, 1): h = turn([(.055, .045), (.055, .062), (.050, .078), (.03, .088), (0, .092)], 'zinc', s * (w / 2 - 13) / 100, 0, 18); cut(h, box((s * (w / 2 - 13) / 100 * U, 0, -.092 * U), (.09 * U, .014 * U, .030 * U), 'dark')); o.append(h)
    return o


def frame(w, h, wide, high, inside):
    """Cadre moulé autour d'un fond : fente d'un curseur, vitre d'un afficheur."""
    w, h = w / 100 * U, h / 100 * U; t, d = wide * U, high * U; q = lambda e, r: [(-w / 2 - e, -h / 2 - e, r), (w / 2 + e, -h / 2 - e, r), (w / 2 + e, h / 2 + e, r), (-w / 2 - e, h / 2 + e, r)]
    b = front(q(t, min(t * 1.2, .010)), -d, 0.001, 'plaque', 4); cut(b, front(q(0, min(h * .4, .005)), -1, 1, 'plaque', 3)); bevel(b, min(t, d) * .35, 2)
    return [b, front(q(t * .4, .001), -.0010, 0.001, inside, 2)]


def led(): return [turn([(.155, 0), (.155, .05), (.148, .066), (.135, .075), (.118, .066), (.115, .03)], 'chrome'), turn([(.113, .02)] + [(.113 * math.cos(a), .04 + .078 * math.sin(a)) for a in [R(q) for q in (0, 18, 36, 54, 72)]] + [(0, .118)], 'verrevoyant', s=24)]


def base(): return [turn([(.30, 0), (.30, .03), (.285, .043), (.17, .048), (.17, .03)], 'zinc', s=36), turn([(.165, .035), (.165, .115), (.13, .150), (.085, .125), (.085, .06)], 'chrome', s=6), turn([(.090, .05), (.080, .13), (0, .135)], 'dark', s=16)]


def lever():
    """Levier droit devant lui, pivot en zéro."""
    return [turn([(.050, 0), (.055, .06), (.072, .30), (.095, .42), (.122, .52), (.127, .56), (.118, .605), (.090, .640), (.045, .657), (0, .660)], 'chrome', s=24)]


def knob():
    o = [poste.key(46, 52, U, .24, .06, .05, .045, FLAT, 'bakelite')]
    for x in (-.115, -.075, .075, .115): o.append(box((x * U, 0, -.236 * U * FLAT), (.010 * U, .34 * U, .012 * U), 'bakelite'))   # stries sous le doigt
    o.append(box((0, 0, -.205 * U * FLAT), (.028 * U, .37 * U, .060 * U), 'traitambre')); return o


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.55, edge=0.0016, round=0.0009, ao=0.020, dust=(0.035, 0.030, 0.023))
    all_ = [('Plate', plate(), 0, .30), ('Choice', [k(172, 50)], .42, .30), ('Duo', [k(190, 50)], .42, .18), ('Big', [k(382, 74)], 0, .18), ('Led', led(), .42, .08), ('Base', base(), .52, .08), ('Lever', lever(), .62, .08), ('Knob', knob(), .32, .08), ('Slot', frame(540, 12, .05, .04, 'dark'), 0, .02), ('Screen', frame(92, 40, .06, .05, 'laquenoire'), 0, .08)]
    for n, o, x, y in all_: Piece('Range/Board' + n, *o, at=(x, y, 0))
    make('Stand_Tableau', 1024, bake_it=not trial, views=[dict(yaw=180, pitch=8, at=(.15, .16, 0), dist=1.35, lens=45), dict(yaw=205, pitch=18, at=(.48, .08, 0), dist=.55, lens=45)], res=(1000, 700))
