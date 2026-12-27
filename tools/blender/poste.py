"""Touches moulées et lampes de la radio (page « Rejoindre »). Mêmes formes que docs/preparation/maquettes/rendu.py ; places en pixels de cette maquette.
  bl.sh poste.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

PX, CX, CY = 0.0007119, 789, 459                      # un pixel de la maquette sur la vraie radio (m) ; milieu de sa façade
U = 100 * PX
KEY, ERASE, WIDE, JOIN = (79, 65), (351.7, 65), (254, 66), (340, 76)
# Coin haut gauche et taille de chaque touche : 1 à 0, A à Z, EFFACER, RETOUR, COLLER, REJOINDRE (les mêmes que VRFPS.Core.RadioKeys)
KEYS = [(334 + i % 10 * 90.9, 325 + i // 10 * 80, *KEY) for i in range(36)] + [(879.4, 565, *ERASE), (309, 689, *WIDE), (598, 689, *WIDE), (887, 684, *JOIN)]
NICHES = [(264, 134, 224, 166, 0.060), (516, 134, 544, 166, 0.021), (1088, 134, 224, 166, 0.060)]   # et leur profondeur (m)


def place(x, y, w, h):
    """Pixels -> bords en mètres : x0, x1, y0, y1."""
    return (x - CX) * PX, (x + w - CX) * PX, (CY - y - h) * PX, (CY - y) * PX


def corner(w, h, r, n=5):
    p = []
    for sx, sy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for k in range(n): a = R(a0 + 90 * k / (n - 1)); p.append((sx * (w / 2 - r) + r * math.cos(a), sy * (h / 2 - r) + r * math.sin(a)))
    return p


def key(w, h, u=U, top_=.17, soft=.05, dip=.035, e=.035, flat=1.0, mat='touche'):
    """Touche moulée : flancs en pente, arête arrondie, dessus creusé. Milieu en zéro, tournée vers −z, dessus à −0.17 unité de sa base. u : mètres par unité ; flat : écrase son relief."""
    w, h = w / 100, h / 100; rows = [(corner(w, h, .07), -.16)]
    for t in (0, 1): rows.append((corner(w - 2 * e * t, h - 2 * e * t, .07), (top_ - soft) * t))
    for t in (30, 60, 90): a = R(t); d = e + soft * (1 - math.cos(a)); rows.append((corner(w - 2 * d, h - 2 * d, .065), top_ - soft + soft * math.sin(a)))
    d0 = e + soft; m = min(w, h) / 2 - d0; v, f = [], []
    for t in (.18, .38, .58, .78, .94):
        d = d0 + m * t; q = corner(w - 2 * d, h - 2 * d, max(.065 * (1 - t), .003))
        rows.append((q, [top_ - dip * (1 - min(1, abs(x) / (w / 2 - d0)) ** 4) * (1 - min(1, abs(y) / (h / 2 - d0)) ** 2) for x, y in q]))
    for q, z in rows: v += [(x * u, y * u, -(z if isinstance(z, float) else z[i]) * u * flat) for i, (x, y) in enumerate(q)]
    n = len(rows[0][0])
    for k in range(len(rows) - 1): f += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
    f.append(tuple(range((len(rows) - 1) * n, len(rows) * n)))
    return atelier._obj('touche', v, f, mat)


def arc(profile, mat, a0, a1, seg=20):
    """Pièce tournée ouverte vers −z ; profil (rayon, hauteur), avec son dos pour ne pas disparaître vue de derrière."""
    v, f, n = [], [], len(profile)
    for k in range(seg + 1):
        a = R(a0 + (a1 - a0) * k / seg)
        for r, y in profile: v.append((r * math.sin(a) * U, y * U, -r * math.cos(a) * U))
    for k in range(seg): f += [(k * n + i, k * n + i + 1, (k + 1) * n + i + 1, (k + 1) * n + i) for i in range(n - 1)]
    o = atelier._obj('arc', v, f, mat); m = o.modifiers.new('s', 'SOLIDIFY'); m.thickness = 0.0006; atelier.apply(o); return o


def lamp():
    """Lampe debout : culot, micas, anode ouverte vers le joueur, grille, tiges, filament. Le verre est à part (HideoutBuilder), la lumière aussi (RadioFace)."""
    t = lambda p, m, at=(0, 0, 0), s=28: lathe([(y * U, r * U) for r, y in p], at, 'y', s, m)
    o = [t([(0, 0), (.262, 0), (.275, .05), (.270, .31), (.24, .34), (0, .34)], 'culot'), t([(.262, .33), (.278, .30), (.283, .33), (.277, .37), (.255, .372)], 'zinc')]
    for y in (.50, 1.24): o.append(t([(0, y - .010), (.195, y - .010), (.195, y + .010), (0, y + .010)], 'mica', s=24))
    o.append(arc([(.150, .54), (.150, 1.20)], 'anode', 48, 312))
    for a in (48, 312):                               # ailettes de l'anode
        s, q = math.sin(R(a)), math.cos(R(a)); o.append(bevel(box((.192 * s * U, .87 * U, -.150 * q * U), (.085 * U, .66 * U, .010 * U), 'anode'), 0.0002))
    for y in (.64, .87, 1.10): o.append(arc([(.153, y - .014), (.162, y), (.153, y + .014)], 'anode', 48, 312))
    for x in (-.078, .078): o.append(tube([(x * U, .46 * U, 0), (x * U, 1.30 * U, 0)], .009 * U, 'cuivrelampe', 6))
    o.append(tube([(.086 * U * math.sin(k * math.pi / 4), (.56 + .62 * k / 96) * U, -.062 * U * math.cos(k * math.pi / 4)) for k in range(97)], .0050 * U, 'zinc', 3))
    for x in (-.180, .180): o.append(tube([(x * U, .34 * U, 0), (x * U, 1.34 * U, 0)], .009 * U, 'zinc', 6))
    o.append(t([(0, .52), (.032, .52), (.032, 1.22), (0, 1.22)], 'cathode', s=12))
    dome = [(.246 * math.cos(a), 1.545 - .226 + .226 * math.sin(a)) for a in [R(q) for q in (28, 40, 52, 64, 76, 90)]]
    o.append(t([(r, y) if i < 5 else (0, y) for i, (r, y) in enumerate(dome)], 'getter', s=24))    # dépôt argenté, sous le bout du verre
    return o


look('touche', (0.017, 0.016, 0.0145), 0.36, wear=0.30, worn=(0.045, 0.042, 0.037), grain=0.00005, scale=1600, var=0.16)
look('culot', (0.020, 0.016, 0.014), 0.24, wear=0.2, worn=(0.06, 0.05, 0.045), grain=0.00002)
look('mica', (0.24, 0.20, 0.14), 0.30, wear=0.0, grain=0.00001)
look('anode', (0.075, 0.072, 0.070), 0.45, 0.6, wear=0.1, grain=0.00004, var=0.12)
look('cuivrelampe', (0.60, 0.30, 0.16), 0.32, 1.0, wear=0.0, grain=0.0)
look('cathode', (0.16, 0.14, 0.12), 0.8, wear=0.0, grain=0.00002)
look('getter', (0.42, 0.42, 0.43), 0.18, 1.0, wear=0.0, grain=0.0, var=0.25)

if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.9, edge=0.0010, round=0.0006, ao=0.012, dust=(0.030, 0.026, 0.021))
    for i, (n, s) in enumerate((('RadioKey', KEY), ('RadioErase', ERASE), ('RadioWide', WIDE), ('RadioJoin', JOIN))): Piece('Range/' + n, key(*s), at=(0, 0.20 - i * 0.07, 0))
    Piece('Range/RadioLamp', *lamp(), at=(0.22, 0, 0))
    make('Stand_Radio', 1024, bake_it=not trial, views=[dict(yaw=180, pitch=10, at=(0.05, 0.09, 0), dist=0.75, lens=45), dict(yaw=200, pitch=15, at=(0.22, 0.055, 0), dist=0.28, lens=45)], res=(1000, 800))
