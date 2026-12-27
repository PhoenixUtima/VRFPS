"""Magasin de l'accueil : la pièce derrière la planque, aux places du monde (HideoutBuilder.cs, Annex). On y entre par une porte de tôle ; au fond, de
gauche à droite en entrant : la glace, la penderie, l'établi de peinture, le comptoir. Les vêtements de la penderie sortent par deux ouvertures
sombres : dans le mur de gauche, et dans la gaine de brique entre elle et l'établi.
  bl.sh annexe.py [Piece] [Meubles] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
import auvent
from auvent import flaking, ibeam, put, plank, ORDER, R

A, B, NEAR, FAR, HIGH = -5.55, 5.20, -2.60, -6.10, 2.80     # x de droite à gauche en entrant, mur de la porte, mur du fond
DOOR, TALL = (-2.05, -1.05), 2.08                            # la même ouverture que dans planque.py, walls()
MIRROR, COUNTER = 3.90, -4.45
RACK = 2.45                                                  # milieu de la veste (docs/preparation/unity/penderie : sa droite est -x)
HATCH = (RACK - 0.693, 1.870, 0.213)                         # trappe du bras : milieu, demi-côté
PIER = (0.42, 1.17, 1.05)                                    # gaine : de x à x, profondeur
SLOT = (0.05, 0.86, 0.10, 2.34)                              # passage des vêtements : z depuis le mur du fond, hauteur


def room():
    K, N, T = 'Brique', 'Noir', 0.15; o = [bx(A - T, B + T, -0.2, 0.0, FAR - T, NEAR + 0.19, 'Beton', 0), bx(A - T, B + T, HIGH, HIGH + 0.18, FAR - T, NEAR, 'Beton', 0)]
    o += [bx(A - T, A, 0, HIGH, FAR, NEAR, K, 0)]
    hx, hy, hr = HATCH; o += [bx(A - T, hx - hr, 0, HIGH, FAR - T, FAR, K, 0), bx(hx + hr, B + T, 0, HIGH, FAR - T, FAR, K, 0), bx(hx - hr, hx + hr, 0, hy - hr, FAR - T, FAR, K, 0), bx(hx - hr, hx + hr, hy + hr, HIGH, FAR - T, FAR, K, 0)]
    a, b, c, e = SLOT; px0, px1, deep = PIER
    def pierced(x0, x1, z1): return [bx(x0, x1, 0, HIGH, FAR + b, z1, K, 0), bx(x0, x1, 0, HIGH, FAR, FAR + a, K, 0), bx(x0, x1, 0, c, FAR + a, FAR + b, K, 0), bx(x0, x1, e, HIGH, FAR + a, FAR + b, K, 0)]
    def lined(x, s): return [bx(*sorted((x - s * 0.012, x + s * 0.10)), c - 0.05, e + 0.05, FAR + b - 0.012, FAR + b + 0.05, N, 0.004)] + [bx(*sorted((x - s * 0.012, x + s * 0.10)), *q, FAR + a, FAR + b, N, 0.004) for q in ((c - 0.05, c + 0.012), (e - 0.012, e + 0.05))]
    o += pierced(B, B + T, NEAR) + lined(B, 1) + pierced(px1 - 0.12, px1, FAR + deep) + lined(px1, -1) + [bx(px0, px0 + 0.12, 0, HIGH, FAR, FAR + deep, K, 0), bx(px0 + 0.12, px1 - 0.12, 0, HIGH, FAR + deep - 0.12, FAR + deep, K, 0)]
    # derrière l'ouverture du mur : un réduit noir, le temps que le vêtement disparaisse
    o += [bx(B + 0.90, B + 0.95, 0, HIGH, FAR, FAR + 1.0, N, 0), bx(B + T, B + 0.95, 0, HIGH, FAR + 0.95, FAR + 1.0, N, 0), bx(B + T, B + 0.95, 0, HIGH, FAR - 0.05, FAR, N, 0), bx(B + T, B + 0.95, HIGH - 0.05, HIGH, FAR, FAR + 1.0, N, 0), bx(B + T, B + 0.95, -0.05, 0.0, FAR, FAR + 1.0, N, 0)]
    z = NEAR - 0.10; o += [bx(A, DOOR[0], 0, HIGH, z, NEAR, K, 0), bx(DOOR[1], B, 0, HIGH, z, NEAR, K, 0), bx(DOOR[0], DOOR[1], TALL, HIGH, z, NEAR, K, 0)]
    w, d = B - A, z - FAR
    o += [flaking(w, HIGH, 61, 0.55, lambda u, y, q: (B - u, y, FAR + q), hole=(B - hx - hr, hy - hr, B - hx + hr, hy + hr)), flaking(d, HIGH, 67, 0.60, lambda u, y, q: (A + q, y, FAR + u)), flaking(d, HIGH, 71, 0.50, lambda u, y, q: (B - q, y, FAR + u), hole=(a, c, b, e)),
          flaking(DOOR[0] - A - 0.06, HIGH, 73, 0.50, lambda u, y, q: (A + u, y, z - q)), flaking(B - DOOR[1] - 0.06, HIGH, 79, 0.55, lambda u, y, q: (DOOR[1] + 0.06 + u, y, z - q))]
    o += [flaking(px1 - px0, HIGH, 83, 0.55, lambda u, y, q: (px0 + u, y, FAR + deep + q)), flaking(deep, HIGH, 89, 0.50, lambda u, y, q: (px1 + q, y, FAR + deep - u), hole=(deep - b, c, deep - a, e))]
    for x in (-3.5, 0.3, 3.3): o += ibeam((x, HIGH - 0.08, (FAR + z) / 2), d - 0.02, 0.15, 0.08, (0, 0, 0), N, (-1.0, 0.6))
    # Encadrement d'acier, des deux côtés du mur.
    for x in DOOR: o.append(bx(x - 0.045, x + 0.045, 0, TALL + 0.045, z - 0.03, NEAR + 0.33, N, 0.004))
    o.append(bx(DOOR[0], DOOR[1], TALL, TALL + 0.09, z - 0.03, NEAR + 0.33, N, 0.004))
    # Réglettes, l'une devant l'établi, l'autre entre le comptoir et la porte.
    for x0, x1, zz in ((-2.6, -0.3, -4.55), (-5.0, -3.9, -4.55), (3.35, 4.45, -4.45), (1.75, 2.95, -4.45)):
        o.append(side([(zz - 0.13, HIGH - 0.225), (zz - 0.055, HIGH - 0.17), (zz + 0.055, HIGH - 0.17), (zz + 0.13, HIGH - 0.225), (zz + 0.06, HIGH - 0.150), (zz - 0.06, HIGH - 0.150)], x0 - 0.03, x1 + 0.03, N, 1))
        o += [lathe([(x0, 0), (x0, 0.013), (x1, 0.013), (x1, 0)], (0, HIGH - 0.200, zz + q), 'x', 12, 'Tube') for q in (-0.04, 0.04)] + [tube([(x, HIGH - 0.15, zz), (x, HIGH, zz)], 0.004, N, 5) for x in (x0 + 0.15, x1 - 0.15)]
    return o


def door():
    """Battant de tôle ; charnière à l'origine, fermé vers +x, poignée des deux côtés."""
    w, o = DOOR[1] - DOOR[0] - 0.10, []
    o.append(bx(0, w, 0.012, TALL - 0.008, -0.022, 0.022, 'tole', 0.004))
    for y0, y1 in ((0.12, 0.66), (0.80, 1.28), (1.42, 1.94)):
        for s in (-1, 1): o.append(bevel(bx(0.09, w - 0.09, y0, y1, *sorted((s * 0.018, s * 0.030)), 'tole', 0), 0.009, 2))
    for s in (-1, 1): o += [bevel(bx(w - 0.115, w - 0.035, 0.94, 1.12, *sorted((s * 0.020, s * 0.032)), 'zinc', 0), 0.003, 1), tube([(w - 0.075, 1.03, s * 0.028), (w - 0.075, 1.03, s * 0.068), (w - 0.085, 1.03, s * 0.074), (w - 0.185, 1.022, s * 0.075)], 0.0095, 'zinc', 9)]
    return o + [lathe([(y - 0.06, 0), (y - 0.06, 0.014), (y + 0.06, 0.014), (y + 0.06, 0)], (-0.006, 0, -0.026), 'y', 12, 'zinc') for y in (0.25, 1.04, 1.83)]


def goods():
    o, z = [], FAR
    # Cadre de la glace.
    gw, gh, gy = 1.2, 2.05, 1.14; q = z + 0.035
    o += [bx(MIRROR + s * (gw / 2 + 0.045) - 0.045, MIRROR + s * (gw / 2 + 0.045) + 0.045, gy - gh / 2 - 0.09, gy + gh / 2 + 0.09, z + 0.005, z + 0.085, 'chene.y', 0.006) for s in (-1, 1)]
    o += [bx(MIRROR - gw / 2, MIRROR + gw / 2, gy + s * (gh / 2 + 0.045) - 0.045, gy + s * (gh / 2 + 0.045) + 0.045, z + 0.005, z + 0.085, 'chene.x', 0.006) for s in (-1, 1)] + [bx(MIRROR - gw / 2 - 0.02, MIRROR + gw / 2 + 0.02, gy - gh / 2 - 0.02, gy + gh / 2 + 0.02, z + 0.002, q, 'noir', 0)]
    for s in (-1, 1): o += [lathe([(q + 0.05, 0), (q + 0.05, 0.007), (q + 0.053, 0.006), (q + 0.054, 0)], (MIRROR + s * (gw / 2 + 0.045), gy + u * 0.9, 0), 'z', 10, 'laiton') for u in (-1, 1)]
    # Tapis devant la glace, portant de trois vestes à côté, tabouret, bottes.
    o.append(bevel(bx(MIRROR - 0.62, MIRROR + 0.62, 0, 0.012, z + 0.55, z + 1.40, 'caoutchouc', 0), 0.004, 1))
    o += put([lathe([(0.60, 0), (0.60, 0.165), (0.612, 0.172), (0.628, 0.170), (0.634, 0.160), (0.634, 0)], (0, 0, 0), 'y', 28, 'chene.x')] + [tube([(0.10 * math.cos(R(a)), 0.60, 0.10 * math.sin(R(a))), (0.19 * math.cos(R(a)), 0.0, 0.19 * math.sin(R(a)))], 0.011, 'tole', 8) for a in (45, 135, 225, 315)]
             + [tube([(0.155 * math.cos(R(a)), 0.22, 0.155 * math.sin(R(a))) for a in range(0, 360, 20)], 0.007, 'tole', 6, True)], (-3.52, 0, -3.35), (0, 0, 0))
    # Comptoir : lames, plateau épais, plinthe.
    a, b = COUNTER - 1.02, COUNTER + 1.02
    o += [plank(a, b, 0.955, 1.005, z + 0.04 + i * 0.1165, z + 0.04 + i * 0.1165 + 0.1145, 'chene.x', i) for i in range(6)]
    n = 18; o += [bx(a + 0.04 + i * (b - a - 0.08) / n, a + 0.04 + (i + 1) * (b - a - 0.08) / n - 0.002, 0.08, 0.955, z + 0.672, z + 0.689, 'chene.y', 0.003) for i in range(n)]
    o += [bx(a + 0.04, b - 0.04, 0.08, 0.955, z + 0.04, z + 0.672, 'dark', 0), bx(a + 0.03, b - 0.03, 0.0, 0.085, z + 0.04, z + 0.675, 'tole', 0.003), bx(a + 0.02, b - 0.02, 0.930, 0.956, z + 0.675, z + 0.708, 'chene.x', 0.004)]
    # Étagère de caisses au-dessus du comptoir, trois manteaux au mur de la porte.
    y = 2.12; o += [bx(COUNTER - 0.95, COUNTER + 0.95, y, y + 0.028, z + 0.01, z + 0.30, 'brut.x', 0.003)] + [front([(COUNTER + s, y), (COUNTER + s + 0.02, y), (COUNTER + s + 0.02, y - 0.22), (COUNTER + s, y - 0.22)], z + 0.012, z + 0.03, 'tole', 1) for s in (-0.7, 0.68)]
    o += [tube([(COUNTER + s + 0.01, y - 0.21, z + 0.02), (COUNTER + s + 0.01, y - 0.01, z + 0.26)], 0.008, 'tole', 6) for s in (-0.7, 0.68)]
    rng = random.Random(5); x = COUNTER - 0.90
    for i, (w, h, k) in enumerate(((0.34, 0.20, 'carton'), (0.28, 0.16, 'laque.vert'), (0.38, 0.24, 'brut.x'), (0.26, 0.18, 'carton'), (0.30, 0.15, 'laque.gris'))):
        o += put([bevel(bx(-w / 2, w / 2, 0, h, -0.11, 0.11, k, 0), 0.004, 1)] + ([bx(-0.02, 0.02, h, h + 0.001, -0.11, 0.11, 'ruban', 0)] if k == 'carton' else [bx(-w * 0.2, w * 0.2, h * 0.35, h * 0.65, 0.110, 0.1115, 'papier', 0)]), (x + w / 2, y + 0.028, z + 0.155), (0, rng.uniform(-4, 4), 0)); x += w + 0.055
    # Caisse enregistreuse et registre, au bout du comptoir, contre le mur.
    return o


def main():
    args = sys.argv[sys.argv.index('--') + 1:]; trial = 'essai' in args; todo = [q for q in args if q != 'essai'] or ['Piece', 'Meubles']; wide = (1200, 750)
    BASE = dict(zoom=0.08, edge=0.0025, round=0.0018, ao=0.05, dust=(0.07, 0.06, 0.047))
    if 'Piece' in todo:
        clean(); ATELIER.update(BASE); o = room(); write_tiled('Range/MenuAnnex', o, ORDER); Piece('a', o[0]); photo('Annexe', baked=False, views=[dict(yaw=180, pitch=4, at=(-1.55, 1.3, -5), dist=2.2, lens=16), dict(yaw=0, pitch=4, at=(-1.55, 1.3, -3.5), dist=2.2, lens=16), dict(yaw=180, pitch=4, at=(3.0, 1.2, -5.2), dist=2.2, lens=16)], res=wide)
    if 'Meubles' in todo:
        clean(); ATELIER.update(BASE); Piece('Range/MenuAnnexGoods', *goods()); Piece('Range/MenuAnnexDoor', *door(), at=(DOOR[0] + 0.05, 0, NEAR - 0.05))
        make('Planque_Magasin', 4096, bake_it=not trial, views=[dict(yaw=180, pitch=8, at=(COUNTER, 1.1, -5.8), dist=3.4, lens=30), dict(yaw=180, pitch=4, at=(MIRROR, 1.1, -5.8), dist=3.4, lens=30), dict(yaw=0, pitch=4, at=(-1.55, 1.1, -2.7), dist=3.2, lens=30)], res=wide)


if __name__ == '__main__': main()
