"""Établi de peinture du magasin, en chaîne d'usine : tapis à lames d'acier, bandeau, cuves et leurs robinets, afficheurs, plaques de motifs. Cotes de
BenchBoard.cs : un pixel de la maquette vaut un millimètre, origine au milieu du tableau, face vers −z.
  bl.sh etabli.py [Etabli] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from comptoir import X, Y, vis, look as _look

TANKS = [('origine', (.42, .42, .40), 0), ('noir', (.035, .037, .04), 0), ('gris', (.24, .25, .26), 0), ('olive', (.17, .19, .09), 0), ('blanc', (.72, .71, .66), 0),
         ('sable', (.52, .42, .27), 0), ('brun', (.20, .12, .07), 0), ('rouille', (.36, .13, .05), 0), ('ocre', (.50, .30, .08), 0), ('vertforet', (.1, .17, .1), 0),
         ('vertsauge', (.34, .38, .27), 0), ('coyote', (.4, .3, .19), 0), ('ardoise', (.22, .25, .27), 0), ('bleunuit', (.085, .115, .19), 0), ('briquesombre', (.21, .095, .07), 0),
         ('bronze', (.36, .22, .11), 1), ('acier', (.56, .57, .58), 1), ('laiton', (.66, .52, .24), 1), ('or', (.90, .66, .20), 1)]
for n, c, m in TANKS: look('cuve.' + n, c, 0.34 if m else 0.16, 0.85 if m else 0.0, wear=0.0, grain=0.00001, var=0.05)
look('machine', (0.155, 0.165, 0.160), 0.50, 0.20, wear=0.9, worn=(0.36, 0.36, 0.35), grain=0.00010, scale=1700, spots=-0.22, var=0.14)
look('capot', (0.070, 0.075, 0.075), 0.46, 0.35, wear=0.8, worn=(0.24, 0.24, 0.24), grain=0.00008, scale=2200)
look('lame', (0.40, 0.405, 0.41), 0.34, 0.95, wear=0.35, worn=(0.55, 0.55, 0.55), grain=0.00006, scale=2600, var=0.12)
look('charniere', (0.20, 0.20, 0.205), 0.38, 0.95, wear=0.7, worn=(0.50, 0.50, 0.50), grain=0.00008)
look('fond', (0.012, 0.012, 0.013), 0.85, wear=0.0, grain=0.0001)
look('jaunemachine', (0.60, 0.40, 0.035), 0.48, wear=0.8, worn=(0.20, 0.17, 0.13), grain=0.00008, spots=-0.1)
look('noirmachine', (0.022, 0.022, 0.023), 0.50, wear=0.8, worn=(0.22, 0.21, 0.19), grain=0.00008, spots=-0.1)
look('touche', (0.050, 0.053, 0.056), 0.52, 0.1, wear=0.7, worn=(0.20, 0.20, 0.20), grain=0.00010, scale=2600)
look('noirverre', (0.0045, 0.0045, 0.0045), 0.55, wear=0.0, grain=0.0, var=0.0)
look('ambre', (0.60, 0.20, 0.010), 0.18, wear=0.0, grain=0.0, var=0.0)
look('plaque', (0.17, 0.19, 0.09), 0.62, wear=0.5, worn=(0.33, 0.33, 0.31), grain=0.0001)

FACE = -0.045                      # tôle du tableau de commande
rect = lambda x0, y0, x1, y1, m=0.0, r=0.0: [(X(x0 - m), Y(y1 + m), r), (X(x1 + m), Y(y1 + m), r), (X(x1 + m), Y(y0 - m), r), (X(x0 - m), Y(y0 - m), r)]


def plate(x0, y0, x1, y1, z0, z1, k, r=0.003, b=0.0016): return bevel(front(rect(x0, y0, x1, y1, 0, r), z0, z1, k, 1), b, 1)


def bezel(x0, y0, x1, y1, m=9, high=0.010):
    """Cadre d'acier autour d'une vitre ; la vitre est dans le plan de BenchBoard.Glass."""
    c = bevel(front(rect(x0, y0, x1, y1, m, 0.004), FACE - high, FACE + 0.004, 'capot', 1), 0.0022, 1)
    cut(c, front(rect(x0, y0, x1, y1, 0, 0.002), FACE - high - 0.01, FACE - 0.0015, 'capot', 1))
    return [c, bx(X(x0), X(x1), Y(y1), Y(y0), FACE - 0.0035, FACE, 'noirverre', 0)]


def key(x0, y0, x1, y1, k):
    """Gros bouton carré dans son cadre."""
    c = bevel(front(rect(x0, y0, x1, y1, 7, 0.005), FACE - 0.006, FACE + 0.004, 'capot', 1), 0.0020, 1)
    return [c, bevel(front(rect(x0, y0, x1, y1, -1, 0.005), FACE - 0.013, FACE - 0.004, k, 2), 0.0028, 2)]


def rivets(xs, y, z, r=0.0052):
    return [lathe([(z + 0.001, r), (z - 0.0010, r), (z - 0.0026, r * 0.72), (z - 0.0033, 0)], (X(x), Y(y), 0), 'z', 8, 'zinc') for x in xs]


def tank(px, py, name):
    x, y, k = X(px), Y(py), 0.042; b = -0.030
    o = [lathe([(b, k * .90), (b - 0.050, k * .97), (b - 0.054, k * 1.04), (b - 0.062, k * 1.04), (b - 0.063, k * .93), (b - 0.040, k * .89), (b - 0.040, 0)], (x, y, 0), 'z', 24, 'fonte'),
         lathe([(b - 0.044, k * .885), (b - 0.0495, k * .885), (b - 0.0485, k * .60), (b - 0.0495, 0)], (x, y, 0), 'z', 24, 'cuve.' + name)]
    # Robinet : descend du collecteur, se coude au-dessus de la cuve.
    return o + [tube([(x + 0.010, y + 0.062, b - 0.012), (x + 0.010, y + 0.060, b - 0.066), (x + 0.010, y + 0.048, b - 0.078), (x + 0.010, y + 0.022, b - 0.078)], 0.0052, 'chrome', 8),
                lathe([(y + 0.012, 0.0), (y + 0.012, 0.0070), (y + 0.024, 0.0075), (y + 0.026, 0.0)], (x + 0.010, 0, b - 0.078), 'y', 10, 'laiton')]


def lid():
    """Couvercle d'une cuve pas encore achetée ; le trou du milieu laisse voir la teinte. Au centre de la cuve."""
    k, b = 0.042, -0.030 - 0.064
    return [lathe([(b, k * .22), (b, k * 1.08), (b - 0.004, k * 1.10), (b - 0.0062, k * 1.06), (b - 0.0062, k * .90), (b - 0.0035, k * .84), (b - 0.0035, k * .50), (b - 0.0065, k * .44), (b - 0.0065, k * .27), (b - 0.005, k * .22), (b, k * .22)], (0, 0, 0), 'z', 28, 'zinc')] + \
        [bevel(bx(s * k * 1.06 - 0.005, s * k * 1.06 + 0.005, -0.009, 0.009, b - 0.009, b + 0.010, 'charniere', 0), 0.0012, 1) for s in (-1, 1)]


def slat():
    """Une lame du tapis, au pas de 80 : tôle percée et charnière. Origine au milieu du tapis."""
    h = 0.166; o = [bevel(bx(-0.0375, 0.0275, -h, h, -0.0085, -0.004, 'lame', 0), 0.0010, 1)]
    for i in range(8): o.append(lathe([(-0.0086, 0), (-0.0088, 0.0048)], (-0.005, -h + 0.0245 + i * 0.0404, 0), 'z', 8, 'fond'))
    for i in range(7): o.append(lathe([(-h + i * 0.0475 + 0.001, 0), (-h + i * 0.0475 + 0.001, 0.0062), (-h + i * 0.0475 + 0.0455, 0.0062), (-h + i * 0.0475 + 0.0455, 0)], (0.0345, 0, -0.0068), 'y', 8, 'charniere' if i % 2 else 'lame'))
    return o


def board():
    o = [bx(X(0), X(1600), Y(402), Y(60), 0.004, 0.010, 'fond', 0)]
    # Poutre du haut.
    o += [plate(0, -30, 1600, 38, -0.050, 0.010, 'machine'), plate(0, 40, 1600, 66, -0.040, 0.010, 'machine')] + rivets(range(40, 1600, 120), 15, -0.050) + rivets(range(100, 1600, 200), 52, -0.040)
    # Bandeau jaune et noir : biais découpés, un seul sur la machine.
    band = lambda x0, x1, k: bevel(front([(X(x0), Y(434), 0), (X(x1), Y(434), 0), (X(x1 + 32), Y(398), 0), (X(x0 + 32), Y(398), 0)], -0.052, 0.0, k, 1), 0.0006, 1)
    strip = [band(x, x + 38, 'jaunemachine' if (x // 38) % 2 else 'noirmachine') for x in range(-76, 1634, 38)]
    frame = bx(X(0), X(1600), Y(434), Y(398), -0.06, 0.01, 'machine', 0)
    o += [intersect(s, copy(frame)) for s in strip[:2]] + strip[2:-3] + [intersect(s, copy(frame)) for s in strip[-3:]]; bpy.data.objects.remove(frame)
    o += rivets(range(100, 1600, 200), 411, -0.052)
    # Tôle du tableau, avec la fosse des cuves.
    p = front(rect(0, 434, 1600, 930, 0, 0), FACE, 0.0, 'machine', 1); cut(p, front(rect(22, 514, 1060, 878, 0, 0.004), FACE - 0.02, -0.022, 'machine', 1)); o.append(bevel(p, 0.0014, 1))
    o.append(plate(12, 504, 1070, 514, FACE - 0.006, FACE + 0.002, 'machine', 0.001)); o.append(plate(12, 878, 1070, 888, FACE - 0.006, FACE + 0.002, 'machine', 0.001))
    o += [plate(a, 504, a + 10, 888, FACE - 0.006, FACE + 0.002, 'machine', 0.001) for a in (12, 1060)]
    o += [bx(X(22), X(1060), Y(y + 14), Y(y), -0.034, -0.020, 'noir', 0) for y in range(520, 876, 26)]
    # Deux collecteurs d'où partent les robinets.
    for y, x1 in ((500, 1056), (682, 930)): o.append(lathe([(X(24), 0.0), (X(24), 0.0085), (X(x1), 0.0085), (X(x1), 0.0)], (0, Y(y), -0.042), 'x', 10, 'zinc'))
    for i, (n, _, _) in enumerate(TANKS):
        x, y = 78 + i % 10 * 104, 562 + i // 10 * 182; o += tank(x, y, n)
        o += bezel(x - 24, y + 88, x + 16, y + 111, 5, 0.008)
    # Afficheurs, boutons, plaques.
    o += bezel(141, 447, 551, 490, 8) + bezel(1091, 525, 1569, 568, 8)
    o += key(35, 441, 113, 489, 'jaunemachine') + key(579, 441, 657, 489, 'jaunemachine')
    for i in range(5): o += key(695 + i * 178, 441, 848 + i * 178, 489, 'touche')
    o += key(1088, 802, 1315, 864, 'touche') + key(1339, 802, 1572, 864, 'touche')
    for i in range(6):
        x, y = 1085 + i % 3 * 168, 594 + i // 3 * 98; o.append(plate(x, y, x + 154, y + 86, FACE - 0.004, FACE + 0.001, 'plaque', 0.002))
        o += rivets((x + 8, x + 146), y + 8, FACE - 0.0052, 0.0034) + rivets((x + 8, x + 146), y + 78, FACE - 0.0052, 0.0034)
    # Gyrophare.
    return o + [lathe([(0.0, 0), (0.0, 0.0), (-0.050, 0.024), (-0.056, 0.024), (-0.058, 0.020)], (X(1556), Y(6), 0), 'z', 16, 'capot'), lathe([(-0.055, 0.0185), (-0.070, 0.0180), (-0.080, 0.012), (-0.083, 0)], (X(1556), Y(6), 0), 'z', 18, 'ambre')]


def hoods():
    """De chaque côté, le tunnel où l'arme entre et disparaît, et son pied de machine."""
    o = []
    for s in (-1, 1):
        a, b = (0.800, 1.830) if s > 0 else (-1.830, -0.800); lo, hi = Y(434), Y(-30); end = s * 1.830
        o += [bevel(bx(a, b, lo, hi, -0.152, -0.140, 'machine', 0), 0.0030, 1), bx(a, b, hi - 0.012, hi, -0.142, 0.010, 'machine', 0.002), bx(a, b, lo, lo + 0.012, -0.142, 0.010, 'machine', 0.002),
              bx(min(end, end - s * 0.012), max(end, end - s * 0.012), lo, hi, -0.142, 0.010, 'machine', 0.002), bx(a, b, lo, hi, 0.004, 0.010, 'fond', 0)]
        m = s * 0.806; o.append(bevel(bx(m - 0.010, m + 0.010, lo + 0.004, hi - 0.004, -0.158, -0.138, 'capot', 0), 0.0025, 1))
        for i in range(7): o.append(bevel(bx(s * 1.32 - 0.26, s * 1.32 + 0.26, lo + 0.13 + i * 0.030, lo + 0.142 + i * 0.030, -0.1555, -0.150, 'capot', 0), 0.0012, 1))
        o += [lathe([(-0.151, 0.0055), (-0.1535, 0.0055), (-0.1560, 0)], (a + 0.05 + (b - a - 0.10) * i / 5, y, 0), 'z', 8, 'zinc') for i in range(6) for y in (lo + 0.028, hi - 0.028)]
        # Sous le tunnel : tôle, trappe, conduite.
        o += [bevel(bx(a, b, Y(930), lo, FACE, 0.0, 'machine', 0), 0.0014, 1), bevel(bx(s * 1.30 - 0.34, s * 1.30 + 0.34, Y(880), Y(480), FACE - 0.006, FACE + 0.002, 'machine', 0), 0.0022, 1)]
        o += [lathe([(FACE - 0.005, 0.0055), (FACE - 0.0085, 0.0055), (FACE - 0.011, 0)], (s * 1.30 + u * 0.315, v, 0), 'z', 8, 'zinc') for u in (-1, 1) for v in (Y(856), Y(504))]
        o.append(tube([(s * 1.735, Y(930), FACE - 0.026), (s * 1.735, Y(500), FACE - 0.026), (s * 1.735, Y(466), FACE - 0.040), (s * 1.735, Y(446), -0.075)], 0.014, 'zinc', 10))
        o += [bevel(bx(s * 1.735 - 0.028, s * 1.735 + 0.028, Y(v) - 0.010, Y(v) + 0.010, FACE - 0.030, FACE, 'capot', 0), 0.0015, 1) for v in (560, 820)]
    return o


TILT, HIGH = 24.0, 1.30          # ShopBuilder.cs


def foot():
    """Bâti sous le tableau, dessiné debout sur le sol puis ramené dans le repère du tableau penché."""
    W = 1.80; o = [bevel(bx(-W, W, 0.0, 0.09, 0.02, 0.56, 'noir', 0), 0.004, 1), bevel(bx(-W + 0.02, W - 0.02, 0.09, 0.80, 0.06, 0.52, 'machine', 0), 0.005, 1)]
    for i in range(5): o.append(bevel(bx(-W + 0.10 + i * 0.71, -W + 0.74 + i * 0.71, 0.16, 0.72, 0.052, 0.064, 'machine', 0), 0.0025, 1))
    for i in range(6): o.append(bevel(bx(-0.30, 0.26, 0.24 + i * 0.042, 0.258 + i * 0.042, 0.046, 0.056, 'capot', 0), 0.0012, 1))
    o += [bevel(bx(-W + 0.66 + i * 0.71, -W + 0.69 + i * 0.71, 0.40, 0.50, 0.038, 0.056, 'zinc', 0), 0.002, 1) for i in (0, 1, 3, 4)]
    o += [bevel(bx(s * (W - 0.05) - 0.04, s * (W - 0.05) + 0.04, 0.09, 1.55, 0.44, 0.52, 'noir', 0), 0.003, 1) for s in (-1, 1)]
    c, s = math.cos(math.radians(TILT)), math.sin(math.radians(TILT))
    def back(x, y, z): y -= HIGH; return (x, y * c + z * s, -y * s + z * c)
    return [bend(q, back) for q in o]


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.35, edge=0.0010, round=0.0008, ao=0.030, dust=(0.020, 0.017, 0.013))
    Piece('Range/ShopBench', *board())
    Piece('Range/ShopBenchBelt', *slat(), at=(0, 0.218, 0), repeat=[((X(40 + i * 80), 0, 0), (0, 0, 0)) for i in range(-2, 22)])
    Piece('Range/ShopBenchLid', *lid(), at=(X(78 + 5 * 104), Y(744), 0))
    Piece('Range/ShopBenchSides', *hoods()); Piece('Range/ShopBenchFoot', *foot())
    make('Stand_Etabli', 4096, bake_it=not trial, views=[dict(yaw=180, pitch=0, at=(0, 0, 0), dist=3.0, lens=66), dict(yaw=205, pitch=20, at=(0.2, 0.0, 0), dist=1.6, lens=40), dict(yaw=215, pitch=6, at=(0, -0.3, 0.1), dist=5.0, lens=40)], res=(1600, 900))
