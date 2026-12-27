"""Plateau du comptoir du magasin : planches, afficheurs à segments, pots de peinture, ticket, tampon « Payé ». Cotes de CounterBoard.cs : un pixel de
la maquette vaut un millimètre, origine au milieu du plateau, face vers −z.
  bl.sh comptoir.py [Comptoir] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from stand import lerp

POTS = [[('sable', (.52, .42, .27)), ('brun', (.20, .12, .07)), ('rouille', (.36, .13, .05)), ('ocre', (.50, .30, .08))],
        [('vertforet', (.1, .17, .1)), ('vertsauge', (.34, .38, .27)), ('coyote', (.4, .3, .19)), ('ardoise', (.22, .25, .27)), ('bleunuit', (.085, .115, .19)), ('briquesombre', (.21, .095, .07))],
        [('bronze', (.36, .22, .11)), ('acier', (.56, .57, .58)), ('laiton', (.66, .52, .24)), ('or', (.90, .66, .20))]]
for g, row in enumerate(POTS):
    for n, c in row: look('pot.' + n, c, 0.36 if g == 2 else 0.22, 0.85 if g == 2 else 0.0, wear=0.0, grain=0.00001, var=0.06); look('croute.' + n, tuple(v * 0.62 for v in c), 0.6, wear=0.0, grain=0.0002, var=0.12)
look('boitier', (0.060, 0.064, 0.064), 0.44, 0.5, wear=0.8, worn=(0.20, 0.20, 0.20), grain=0.00006, scale=2600)
look('noirverre', (0.0045, 0.0065, 0.0045), 0.55, wear=0.0, grain=0.0, var=0.0)
look('fer', (0.12, 0.118, 0.112), 0.42, 0.7, wear=0.6, worn=(0.30, 0.30, 0.29), grain=0.00012, spots=-0.1)
look('ticket', (0.66, 0.64, 0.58), 0.85, wear=0.0, grain=0.00005, var=0.05)
look('gomme', (0.13, 0.035, 0.030), 0.8, wear=0.1, grain=0.0001)
X = lambda px: (px - 800) / 1000
Y = lambda py: (450 - py) / 1000


def planks(x0, x1, seed):
    """Dix planches horizontales, gauchies, un trait noir entre elles."""
    o, rng = [], random.Random(seed); y, i = -52, 0
    while y < 950:
        h = 100.4; k = 'brut.x' if (i * 7 + seed) % 3 else 'gris.x'; q = bx(X(x0), X(x1), Y(y + h - 1.6), Y(y), 0.0, 0.020, k, 0)
        slice_z(q, *[lerp(X(x0), X(x1), (j + 1) / 8) for j in range(7)], axis='x'); a, b = rng.uniform(0, 90), rng.uniform(-0.0012, 0.0012)
        bend(q, lambda x, yy, z: (x, yy, z + b + 0.0016 * mnoise.noise(Vector((x * 2.1 + a, yy * 4, i * 3.3))))); o.append(bevel(q, 0.0028, 1)); y += h; i += 1
    return o + [bx(X(x0) + 0.002, X(x1) - 0.002, Y(949), Y(-51), 0.012, 0.024, 'dark', 0)]


def display(x0, y0, x1, y1, high=0.030):
    g = 13 if y1 - y0 > 40 else 7; r = 0.006
    ring = lambda m, q: [(X(x0 - m), Y(y1 + m), q), (X(x1 + m), Y(y1 + m), q), (X(x1 + m), Y(y0 - m), q), (X(x0 - m), Y(y0 - m), q)]
    c = bevel(front(ring(g, r), -high, 0.004, 'boitier', 2), 0.0022, 1); cut(c, front(ring(0.8, 0.002), -high - 0.01, -high + 0.0100, 'boitier', 1))
    o = [c, bx(X(x0), X(x1), Y(y1), Y(y0), -high + 0.008, -high + 0.012, 'noirverre', 0)]
    if g > 10: o += [vis(X(a), Y(b), -high) for a in (x0 - 6.6, x1 + 6.6) for b in (y0 - 6.6, y1 + 6.6)]
    return o


def vis(x, y, z, r=0.0034):
    h = lathe([(z + 0.001, r), (z - 0.0012, r), (z - 0.0020, r * 0.7), (z - 0.0022, 0)], (x, y, 0), 'z', 9, 'zinc')
    return join(h, box((x, y, z - 0.00215), (r * 1.4, 0.0009, 0.0004), 'dark'))


def pot(px, py, r, name, rng):
    x, y, k = X(px), Y(py), r / 1000; o = []
    o.append(lathe([(0.004, 0), (0.004, k * .97), (-0.048, k * .97), (-0.051, k * 1.02), (-0.054, k * .97), (-0.058, k * .97), (-0.062, k * 1.05), (-0.068, k * 1.04), (-0.070, k * .95), (-0.067, k * .88), (-0.036, k * .86), (-0.036, 0)], (x, y, 0), 'z', 26, 'fer'))
    s = lathe([(-0.030, 0), (-0.0492, 0), (-0.0498, k * .30), (-0.0486, k * .62), (-0.0496, k * .868), (-0.030, k * .868)], (x, y, 0), 'z', 26, 'pot.' + name); o.append(s)
    # croûte de peinture séchée, coulée par endroits sur le bord
    a, b = rng.uniform(0, 50), rng.uniform(0, 50); c = lathe([(-0.052, k * .855), (-0.0702, k * .872), (-0.0716, k * .93), (-0.0706, k * 1.00), (-0.066, k * 1.045), (-0.060, k * 1.00), (-0.060, k * .90)], (x, y, 0), 'z', 34, 'croute.' + name)
    def drip(u, v, z):
        t = math.atan2(v - y, u - x); q = math.hypot(u - x, v - y); w = max(0.0, min(1.0, 0.5 + 1.3 * mnoise.noise(Vector((math.cos(t) * 1.6 + a, math.sin(t) * 1.6 + b, 0)))))
        if q > k * .885: q = k * .885 + (q - k * .885) * w
        return (x + q * math.cos(t), y + q * math.sin(t), z + (0.0035 * (1 - w) if z < -0.064 else 0))
    o.append(bend(c, drip)); f = rng.uniform(0, math.pi)
    o.append(tube([(x + k * 1.12 * math.cos(f + q * math.pi / 14), y + k * 1.12 * math.sin(f + q * math.pi / 14), -0.058 + 0.004 * math.sin(q * math.pi / 14)) for q in range(15)], 0.0015, 'zinc', 4))
    o += [lathe([(-0.050, 0), (-0.050, 0.0045), (-0.064, 0.0045), (-0.066, 0.003), (-0.066, 0)], (x + s_ * k * 1.08 * math.cos(f), y + s_ * k * 1.08 * math.sin(f), 0), 'z', 10, 'zinc') for s_ in (-1, 1)]
    return o


def paper():
    q = bx(X(1222), X(1550), Y(874), Y(-46), -0.0032, -0.0028, 'ticket', 0)
    slice_z(q, *[lerp(X(1222), X(1550), (j + 1) / 6) for j in range(5)], axis='x'); slice_z(q, *[lerp(Y(874), Y(-46), (j + 1) / 36) for j in range(35)], axis='y')
    def wave(x, y, z):
        d = Y(-46) - y; t = (x - X(1222)) / 0.328
        return (x + 0.0012 * mnoise.noise(Vector((y * 14, 3, 0))), y, z - 0.0016 * math.sin(d * 14) - 0.0008 * math.sin(t * 5 + d * 9) - 0.030 * math.exp(-(d / 0.045) ** 2) - 0.004 * max(0, t - 0.9) * 10 * (0.5 + 0.5 * math.sin(d * 6)))
    return bend(q, wave)


def stamp():
    """Tampon de bois : semelle de caoutchouc dans z = 0, poignée tournée vers −z."""
    w, h = 0.262, 0.140
    o = [bevel(bx(-w / 2, w / 2, -h / 2, h / 2, -0.006, 0.0, 'gomme', 0), 0.001), bevel(bx(-w / 2 - 0.006, w / 2 + 0.006, -h / 2 - 0.006, h / 2 + 0.006, -0.034, -0.005, 'chene.x', 0), 0.005, 3)]
    o.append(lathe([(-0.030, 0), (-0.030, 0.040), (-0.036, 0.041), (-0.040, 0.034), (-0.046, 0.024), (-0.070, 0.0185), (-0.095, 0.021), (-0.110, 0.031), (-0.128, 0.0375), (-0.146, 0.035), (-0.158, 0.024), (-0.163, 0.010), (-0.164, 0)], (0, 0, 0), 'z', 40, 'noyer.z'))
    return o + [lathe([(-0.034, 0.0405), (-0.034, 0.0435), (-0.0365, 0.0440), (-0.039, 0.0425), (-0.039, 0.0345), (-0.034, 0.0345)], (0, 0, 0), 'z', 36, 'laiton')]


def foot():
    """Joues et traverses qui tiennent le plateau penché sur le comptoir (inclinaison TILT de ShopBuilder.cs)."""
    o = []
    for s in (-1, 1):
        x = s * 0.70; o += [bx(x - 0.016, x + 0.016, -0.47, 0.47, 0.020, 0.075, 'brut.y', 0.003)]
    return o + [bx(-0.76, 0.76, y - 0.03, y + 0.03, 0.020, 0.045, 'brut.x', 0.003) for y in (-0.36, 0.36)]


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.35, edge=0.0010, round=0.0008, ao=0.030, dust=(0.020, 0.017, 0.013)); rng = random.Random(4)
    o = planks(-20, 1620, 1)
    for i in range(6): o += display(38 + i * 196, 204, 206 + i * 196, 272)
    for g, x in enumerate((36, 424, 812)):
        row = POTS[g]; p = 66 if len(row) < 5 else 60
        for k, (n, _) in enumerate(row): o += pot(x + 186 + (k - (len(row) - 1) / 2) * p, 364, 28 if len(row) < 5 else 27, n, rng)
        o += display(x + 44, 412, x + 338, 480)
    for i in range(5): o += display(44 + i * 234, 676, 242 + i * 234, 742)
    for q in ((38, 11, 470, 37), (38, 296, 470, 322), (38, 502, 470, 528), (420, 802, 1170, 848)): o += display(*q, high=0.022)
    o += display(44, 792, 372, 862); o.append(paper())
    Piece('Range/ShopCounter', *o)
    Piece('Range/ShopCounterSides', *planks(-420, -21, 5), *planks(1621, 2020, 8))
    Piece('Range/ShopStamp', *stamp()); Piece('Range/ShopCounterFoot', *foot())
    for p, d in zip(Piece.all[1:], ((0, 0, 0.0), (0.0, 0, 0.6), (0, 0, 0.9))): pass
    make('Stand_Comptoir', 4096, bake_it=not trial, views=[dict(yaw=180, pitch=0, at=(0, 0, 0), dist=3.0, lens=66), dict(yaw=200, pitch=-35, at=(0.1, 0.05, 0), dist=1.0, lens=45)], res=(1600, 900))
