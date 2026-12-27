"""Pièces de façade, d'intérieur et de rue : petits modules que la ville étire et répète (CityMesher.Kit). Textures répétées du jeu.
Repère : x le long du mur, y vers le haut, dehors = −z ; origine au centre de la boîte de la pièce (celle de CityPiece).
kit.txt : pour chaque pièce, sa taille de modèle et la marge qui ne s'étire pas sur chaque axe.
  bl.sh facade.py [noms…]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from planque import put

MATS = ['PlasterCream', 'PlasterOchre', 'PlasterGrey', 'Brick', 'Concrete', 'Roof', 'Wood', 'MetalGreen', 'MetalRust', 'MetalWhite', 'Rubble', 'Sandbag', 'Hay', 'Bark', 'Trim', 'PaintBlue', 'PaintGreen', 'PaintRed', 'PaintWhite', 'Zinc', 'Dark', 'Glass', 'CarGlass', 'Paper', 'PlasterRose', 'Planks', 'Tiling', 'Rug', 'Grime',
        'ClothBlue', 'Cloth', 'Cardboard', 'Ceramic', 'Leaf', 'PaintYellow', 'Enamel', 'Linen', 'LacquerRed', 'LacquerBlue', 'LacquerGreen']
ORDER = ['A', 'B'] + MATS
VIEW = dict(A=(0.55, 0.52, 0.46), B=(0.75, 0.74, 0.70), Concrete=(0.40, 0.39, 0.37), Roof=(0.42, 0.17, 0.10), Wood=(0.28, 0.18, 0.10), PaintWhite=(0.75, 0.74, 0.70), Zinc=(0.34, 0.36, 0.38), Dark=(0.05, 0.05, 0.055), Leaf=(0.10, 0.20, 0.06), Glass=(0.2, 0.25, 0.27), Planks=(0.40, 0.28, 0.17), Brick=(0.36, 0.16, 0.11), PaintRed=(0.4, 0.06, 0.05), Trim=(0.7, 0.68, 0.62), Hay=(0.6, 0.48, 0.2), Bark=(0.10, 0.07, 0.05), MetalRust=(0.24, 0.13, 0.08), Sandbag=(0.42, 0.35, 0.24), PaintYellow=(0.7, 0.45, 0.05), Enamel=(0.8, 0.79, 0.75))
for n, c in VIEW.items(): look(n, c, 0.35 if n == 'Glass' else 0.6, 0.6 if n in ('Zinc', 'Dark') else 0.0)
KIT, TODO = {}, {}


def part(size, margin=(0, 0, 0)):
    def deco(f): TODO[f.__name__] = (f, size, margin); return f
    return deco


def prof(pts, x0, x1, mat): return side(pts, x0, x1, mat, 2)          # contour (z, y), long selon x
def upr(pts, y0, y1, mat): return top(pts, y0, y1, mat, 2)             # contour (x, z), debout


# ---------- Ouvertures ----------

@part((1.8, 1.52, 0.30), (0.42, 0.40, 0.15))
def Window():
    """Encadrement mouluré, appui à larmier, dormant à feuillure. Trou : 1,40 × 1,20, bas à −0,62."""
    o = []; L, B, T, W = 0.70, -0.62, 0.58, 0.15  # demi-largeur, bas, haut ; z du nu du mur : +0,03
    f = -W + 0.12  # nu du mur dans la boîte (0,12 devant, 0,18 derrière)
    for s in (-1, 1):
        p = [(L, f), (L, f - 0.026), (L + 0.018, f - 0.034), (L + 0.085, f - 0.034), (L + 0.095, f - 0.046), (L + 0.125, f - 0.046), (L + 0.135, f - 0.030), (L + 0.135, f)]
        o.append(upr([(s * x, z) for x, z in p], B, T + 0.02, 'A'))
    # Linteau : bandeau mouluré, petite corniche, clé.
    o.append(prof([(f, T), (f - 0.030, T), (f - 0.036, T + 0.014), (f - 0.036, T + 0.085), (f - 0.050, T + 0.096), (f - 0.050, T + 0.118), (f - 0.078, T + 0.134), (f - 0.078, T + 0.150), (f, T + 0.165)], -L - 0.16, L + 0.16, 'A'))
    o.append(front([(-0.045, T), (0.045, T), (0.062, T + 0.125), (-0.062, T + 0.125)], f - 0.058, f - 0.02, 'A', 1))
    # Appui en pente, nez et goutte d'eau, oreilles.
    o.append(prof([(f + 0.03, B), (f - 0.10, B - 0.018), (f - 0.112, B - 0.026), (f - 0.112, B - 0.062), (f - 0.090, B - 0.062), (f - 0.084, B - 0.052), (f - 0.074, B - 0.062), (f - 0.040, B - 0.094), (f, B - 0.094)], -L - 0.18, L + 0.18, 'A'))
    # Dormant : cadre à feuillure, joint de mastic.
    z0, z1 = f + 0.08, f + 0.15
    for s in (-1, 1): o += [bx(s * L, s * (L - 0.034), B, T, z0, z1, 'B', 0.004), bx(s * (L - 0.034), s * (L - 0.050), B, T, z0 + 0.034, z1, 'B', 0.003)]
    o += [bx(-L, L, T - 0.034, T, z0, z1, 'B', 0.004), bx(-L, L, T - 0.050, T - 0.034, z0 + 0.034, z1, 'B', 0.003)]
    o.append(prof([(z0 - 0.022, B), (z0 - 0.022, B + 0.010), (z0 + 0.006, B + 0.022), (z0 + 0.030, B + 0.040), (z1, B + 0.040), (z1, B)], -L, L, 'B'))
    return o


@part((1.72, 2.40, 0.56), (0.42, 0.45, 0.28))
def Doorway():
    """Encadrement de porte à socles, seuil usé. Trou : 1,40 × 2,20 ; bas du trou à −1,18 + 0,02 = −1,17."""
    o = []; L, B, T = 0.70, -1.18, 1.02; f = -0.28 + 0.31
    for s in (-1, 1):
        p = [(L, f), (L, f - 0.028), (L + 0.020, f - 0.038), (L + 0.090, f - 0.038), (L + 0.100, f - 0.050), (L + 0.130, f - 0.050), (L + 0.138, f - 0.034), (L + 0.138, f)]
        o.append(upr([(s * x, z) for x, z in p], B + 0.24, T + 0.02, 'A')); o.append(bx(s * L, s * (L + 0.148), B - 0.01, B + 0.25, f - 0.060, f + 0.01, 'A', 0.008))
    o.append(prof([(f, T), (f - 0.034, T), (f - 0.040, T + 0.014), (f - 0.040, T + 0.080), (f - 0.056, T + 0.092), (f - 0.056, T + 0.112), (f - 0.095, T + 0.134), (f - 0.095, T + 0.152), (f, T + 0.172)], -L - 0.158, L + 0.158, 'A'))
    o.append(prof([(f + 0.25, B - 0.02), (f + 0.25, B + 0.026), (f - 0.24, B + 0.018), (f - 0.282, B + 0.010), (f - 0.300, B - 0.008), (f - 0.300, B - 0.020)], -L - 0.15, L + 0.15, 'Concrete'))
    return o


@part((0.68, 1.20, 0.075), (0.08, 0.20, 0.0375))
def Shutter():
    """Volet persienné : cadre assemblé, lames inclinées, pentures, espagnolette. Le mur est à +0,0375."""
    o = []; X, Y = 0.34, 0.60; z0, z1 = -0.018, 0.016
    for s in (-1, 1): o.append(bx(s * X, s * (X - 0.070), -Y, Y, z0, z1, 'A', 0.004))
    for a, b in ((-Y, -Y + 0.10), (-0.045, 0.045), (Y - 0.08, Y)): o.append(bx(-X + 0.066, X - 0.066, a, b, z0 + 0.002, z1 - 0.002, 'A', 0.003))
    for a, b in ((-Y + 0.10, -0.045), (0.045, Y - 0.08)):
        n = 9; d = (b - a) / n
        for i in range(n): y = a + (i + 0.5) * d; o.append(prof([(z0 + 0.003, y - d * 0.62), (z0 + 0.007, y - d * 0.62), (z1 - 0.003, y + d * 0.40), (z1 - 0.007, y + d * 0.40)], -X + 0.068, X - 0.068, 'A'))
    for y in (-0.40, 0.44):
        o.append(front([(-X - 0.004, y - 0.016), (X - 0.16, y - 0.011), (X - 0.12, y - 0.018), (X - 0.10, y), (X - 0.12, y + 0.018), (X - 0.16, y + 0.011), (-X - 0.004, y + 0.016)], z0 - 0.005, z0 + 0.001, 'Dark', 1)); o.append(rod(-X - 0.002, z0 - 0.002, 0.009, y - 0.03, y + 0.03, 'Dark', 8))
        for x in (-0.27, 0.10): o.append(lathe([(0, 0.007), (0.004, 0)], (x, y, z0 - 0.005), 'z', 5, 'Dark', (0, 180, 0)))
    o += [rod(X - 0.034, z0 - 0.010, 0.0055, -Y + 0.03, Y - 0.03, 'Dark', 6), bx(X - 0.045, X - 0.023, -0.10, -0.02, z0 - 0.018, z0, 'Dark', 0.003), bx(X - 0.150, X - 0.028, -0.066, -0.050, z0 - 0.024, z0 - 0.015, 'Dark', 0.003)]
    return o


def scroll(c, r, turns, way, mat, w=0.007):
    """Volute de fer forgé dans le plan de la façade."""
    from equip import ribbon
    p = []; n = int(14 * turns)
    for i in range(n + 1): t = i / n; a = way * t * turns * 2 * math.pi - math.pi / 2; q = r * (1 - 0.72 * t); p.append((c[0] + q * math.cos(a), c[1] + q * math.sin(a), c[2]))
    v, f = [], []
    for i, q in enumerate(p):
        d = Vector(p[min(i + 1, n)]) - Vector(p[max(i - 1, 0)]); d.normalize(); nn = Vector((-d.y, d.x, 0)) * 0.003
        for s, z in ((-1, -w), (1, -w), (1, w), (-1, w)): v.append((q[0] + nn.x * s, q[1] + nn.y * s, q[2] + z))
    f = [(i * 4 + j, i * 4 + (j + 1) % 4, i * 4 + 4 + (j + 1) % 4, i * 4 + 4 + j) for i in range(n) for j in range(4)] + [(3, 2, 1, 0), (n * 4, n * 4 + 1, n * 4 + 2, n * 4 + 3)]
    return atelier._obj('volute', v, f, mat)


@part((1.90, 1.36, 0.78), (0.10, 0.60, 0.39))
def Balcony():
    """Dalle moulurée sur deux consoles, garde-corps en fer forgé. Dessus de dalle à −0,32 ; mur à +0,39."""
    o = []; X, D, Y = 0.95, -0.36, -0.32; W = 0.39
    o.append(prof([(W, Y), (D - 0.02, Y - 0.008), (D - 0.03, Y - 0.018), (D - 0.03, Y - 0.052), (D - 0.012, Y - 0.066), (D + 0.012, Y - 0.082), (D + 0.030, Y - 0.140), (W, Y - 0.140)], -X, X, 'Concrete'))
    for x in (-0.62, 0.62): o.append(prof([(W, Y - 0.14), (D + 0.20, Y - 0.14), (D + 0.17, Y - 0.185), (D + 0.24, Y - 0.225), (D + 0.40, Y - 0.235), (D + 0.56, Y - 0.28), (W - 0.06, Y - 0.345), (W, Y - 0.350)], x - 0.065, x + 0.065, 'Concrete'))
    z = D + 0.022; I = 'Dark'; top_ = Y + 1.0
    # Main courante, lisses, poteaux à boule.
    o += [bx(-X + 0.01, X - 0.01, top_ - 0.016, top_, z - 0.024, z + 0.024, I, 0.006), bx(-X + 0.02, X - 0.02, top_ - 0.17, top_ - 0.158, z - 0.010, z + 0.010, I, 0), bx(-X + 0.02, X - 0.02, Y + 0.075, Y + 0.090, z - 0.010, z + 0.010, I, 0)]
    for s in (-1, 1):
        x = s * (X - 0.028)
        o += [bx(x - 0.012, x + 0.012, Y, top_ + 0.01, z - 0.012, z + 0.012, I, 0.002), put(ball((0, 0, 0), 0.024, I, 8), (x, top_ + 0.030, z), (0, 0, 0))]
        o += [bx(x - 0.020, x + 0.020, top_ - 0.016, top_, z, W, I, 0.005), bx(x - 0.008, x + 0.008, top_ - 0.17, top_ - 0.158, z, W, I, 0), bx(x - 0.008, x + 0.008, Y + 0.075, Y + 0.090, z, W, I, 0)]
        for i in range(1, 5): zz = z + i * 0.145; o.append(box((x, (Y + 0.09 + top_ - 0.16) / 2, zz), (0.012, top_ - 0.25 - Y, 0.012), I))
    n = 15
    for i in range(1, n):
        x = -X + 0.028 + (2 * X - 0.056) * i / n; o.append(box((x, (Y + 0.08 + top_ - 0.165) / 2, z), (0.013, top_ - 0.245 - Y, 0.013), I))
        if i % 2: o.append(lathe([(-0.016, 0.0065), (-0.008, 0.014), (0.008, 0.014), (0.016, 0.0065)], (x, Y + 0.50, z), 'y', 6, I))
    for i in range(6):
        c = -X + 0.028 + (2 * X - 0.056) * (i + 0.5) / 6
        for s in (-1, 1): o.append(scroll((c + s * 0.062, top_ - 0.087, z), 0.066, 1.3, s, I))
    return o


@part((1.90, 0.46, 1.06), (0.1, 0.23, 0.53))
def Awning():
    """Store banne : toile rayée tendue sur ses bras, lambrequin à festons."""
    o = []; n = 11; X = 0.92; fz, fy, bz, by = -0.46, -0.12, 0.49, 0.19
    for i in range(n):
        a, b = -X + 2 * X * i / n, -X + 2 * X * (i + 1) / n; m = 'A' if i % 2 == 0 else 'PaintWhite'
        P = [(bz, by), (0.2, by - 0.105), (-0.1, by - 0.205), (fz, fy)]
        v = [(x, y + k, z) for z, y in P for x in (a, b) for k in (0, 0.004)]
        f = []
        for j in range(3): q = j * 4; f += [(q + 1, q + 3, q + 7, q + 5), (q, q + 4, q + 6, q + 2)]
        f += [(q + d, q + d + 1, q + d + 5, q + d + 4) for q in (0, 4, 8) for d in (0, 2)] + [(0, 1, 3, 2), (12, 13, 15, 14)]  # bords fermés : le dessous se voit aussi
        o.append(atelier._obj('toile', v, f, m))
        # Feston du lambrequin.
        k = 5; v = [(a, fy, fz), (b, fy, fz)] + [(b + (a - b) * j / k, fy - 0.10 - 0.035 * math.sin(math.pi * j / k), fz - 0.004) for j in range(k + 1)]
        v += [(x, y, z + 0.003) for x, y, z in v]; h = k + 3; f = [tuple(range(h)), tuple(range(h, 2 * h))[::-1]] + [(j, j + h, (j + 1) % h + h, (j + 1) % h) for j in range(h)]
        o.append(atelier._obj('feston', v, f, m))
    o += [cyl((0, by + 0.008, bz - 0.02), 0.030, 1.86, 'x', 10, 'Zinc'), cyl((0, fy, fz), 0.013, 1.86, 'x', 8, 'Zinc')]
    for s in (-1, 1): x = s * 0.80; o += [tube([(x, by - 0.20, bz + 0.02), (x, by - 0.24, 0.02), (x, fy, fz)], 0.011, 'Zinc', 6), bx(x - 0.03, x + 0.03, by - 0.24, by + 0.05, bz + 0.02, bz + 0.04, 'Zinc', 0.004)]
    return o


def tile(x, y, z, L, r, mat='Roof', seg=6, down=False, t=0.012):
    """Tuile canal le long de z, un peu conique."""
    v, f = [], []
    for zz, rr in ((z, r), (z + L, r * 0.84)):
        for q in (rr, rr - t):
            for i in range(seg + 1): a = math.pi * i / seg; s = -1 if down else 1; v.append((x + q * math.cos(a), y + s * q * math.sin(a) * 0.72, zz))
    k = seg + 1
    for i in range(seg): f += [(i, i + 1, 2 * k + i + 1, 2 * k + i), (k + i, 3 * k + i, 3 * k + i + 1, k + i + 1), (i, k + i, k + i + 1, i + 1)]
    f += [(0, 2 * k, 3 * k, k), (seg, k + seg, 3 * k + seg, 2 * k + seg)]
    return atelier._obj('tuile', v, f, mat)


@part((2.10, 0.62, 0.95), (0.45, 0.31, 0.475))
def Porch():
    """Auvent de porte : trois rangs de tuiles sur chevrons et consoles à jambe de force."""
    o = []; W = 0.475; sl = 22; rng = random.Random(4); C = math.cos(R(sl)); S = math.sin(R(sl))
    g = []
    for i in range(11):
        x = -0.95 + i * 0.19
        for r in range(3): g.append(tile(x + rng.uniform(-0.004, 0.004), 0.045 + r * 0.004, -0.92 + r * 0.29 + rng.uniform(-0.01, 0.01), 0.36, 0.070))
        if i < 10: g.append(tile(x + 0.095, 0.052, -0.90, 0.90, 0.066, down=True, seg=4))
    g += [bx(-1.02, 1.02, -0.012, 0.008, -0.88, 0.02, 'Planks', 0), bx(-1.03, 1.03, -0.045, 0.035, -0.895, -0.872, 'Wood', 0.004)]
    g += [bx(x - 0.03, x + 0.03, -0.075, -0.010, -0.86, 0.02, 'Wood', 0.005) for x in (-0.85, -0.28, 0.28, 0.85)]
    put(g, (0, 0.20, W - 0.03), (-sl, 0, 0)); o += g
    for x in (-0.85, 0.85):
        o += [bx(x - 0.045, x + 0.045, -0.30, 0.16, W - 0.075, W, 'Wood', 0.006), bx(x - 0.045, x + 0.045, -0.115, -0.035, W - 0.80, W - 0.05, 'Wood', 0.006)]
        o.append(prof([(W - 0.07, -0.29), (W - 0.07, -0.21), (W - 0.25, -0.15), (W - 0.45, -0.10), (W - 0.60, -0.10), (W - 0.40, -0.17), (W - 0.18, -0.26)], x - 0.035, x + 0.035, 'Wood'))
    o.append(bx(-0.92, 0.92, -0.05, 0.02, W - 0.83, W - 0.75, 'Wood', 0.006))
    o.append(prof([(W, 0.235), (W - 0.02, 0.24), (W - 0.03, 0.20), (W - 0.14, 0.165), (W - 0.14, 0.160), (W, 0.18)], -1.03, 1.03, 'Zinc'))
    return o


@part((2.20, 0.22, 1.05), (0.12, 0.11, 0.3))
def Canopy():
    """Marquise de béton : nez à goutte d'eau, solin de zinc, hublot dessous."""
    W = 0.525
    return [prof([(W, 0.05), (-W + 0.05, 0.03), (-W + 0.02, 0.055), (-W, 0.050), (-W, -0.075), (-W + 0.045, -0.075), (-W + 0.052, -0.060), (-W + 0.068, -0.060), (-W + 0.075, -0.075), (W, -0.105)], -1.10, 1.10, 'Concrete'),
            prof([(-W - 0.004, 0.056), (-W + 0.05, 0.060), (-W + 0.05, 0.056), (-W, 0.052), (-W, 0.020), (-W - 0.004, 0.020)], -1.10, 1.10, 'Zinc'), prof([(W, 0.105), (W - 0.02, 0.10), (W - 0.03, 0.056), (W - 0.12, 0.050), (W, 0.046)], -1.10, 1.10, 'Zinc'),
            lathe([(0, 0.095), (0.012, 0.095), (0.020, 0.085)], (0, -0.088, 0.05), 'y', 14, 'Dark', (90, 0, 0)), lathe([(0.012, 0.082), (0.036, 0.066), (0.046, 0.030), (0.048, 0)], (0, -0.088, 0.05), 'y', 12, 'PaintWhite', (90, 0, 0))]


@part((0.18, 0.34, 0.22), (0, 0, 0))
def Lantern():
    """Lanterne d'entrée sur bras courbé."""
    W = 0.11; o = [lathe([(0, 0.045), (0.010, 0.045), (0.016, 0.030), (0.016, 0)], (0, 0.03, W), 'z', 10, 'Dark', (0, 180, 0)), tube([(0, 0.03, W - 0.01), (0, 0.10, W - 0.05), (0, 0.145, W - 0.09), (0, 0.135, 0.0)], 0.007, 'Dark', 6)]
    q = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    v = [(x * r, y, z * r) for y, r in ((-0.135, 0.040), (0.060, 0.062)) for x, z in q]; o.append(atelier._obj('verre', v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (0, 3, 2, 1)], 'PaintWhite'))
    for x, z in q: o.append(tube([(x * 0.041, -0.140, z * 0.041), (x * 0.064, 0.062, z * 0.064)], 0.0055, 'Dark', 4))
    o += [lathe([(0.058, 0), (0.058, 0.100), (0.066, 0.100), (0.105, 0.030), (0.125, 0.022), (0.135, 0)], (0, 0, 0), 'y', 4, 'Dark', (-90, 45, 0)), lathe([(-0.165, 0), (-0.158, 0.012), (-0.146, 0.060), (-0.136, 0.060), (-0.136, 0)], (0, 0, 0), 'y', 4, 'Dark', (-90, 45, 0))]
    return o


@part((0.86, 0.62, 0.40), (0, 0, 0))
def Conditioner():
    """Bloc de climatisation : grille ronde, hélice, ouïes, équerres, tuyaux gainés."""
    W = 0.20; F = -0.16; o = [bx(-0.40, 0.40, -0.26, 0.27, F, W - 0.08, 'PaintWhite', 0.012, seg=2)]
    c = (-0.11, 0.005); o.append(lathe([(0, 0.215), (-0.010, 0.215), (-0.016, 0.205), (-0.004, 0.198), (0.004, 0.198), (0.004, 0)], (c[0], c[1], F - 0.001), 'z', 28, 'Dark'))
    for r in (0.05, 0.10, 0.15): o.append(lathe([(-0.012, r), (-0.009, r + 0.004), (-0.006, r)], (c[0], c[1], F), 'z', 24, 'Dark'))
    for i in range(12): o.append(box((c[0] + 0.12 * math.cos(i * math.pi / 6), c[1] + 0.12 * math.sin(i * math.pi / 6), F - 0.009), (0.17, 0.004, 0.004), 'Dark', (0, 0, i * 30)))
    o.append(lathe([(-0.018, 0), (-0.016, 0.030), (-0.006, 0.034)], (c[0], c[1], F), 'z', 14, 'PaintWhite'))
    for i in range(3): a = i * 120; o.append(box((c[0] + 0.09 * math.cos(R(a)), c[1] + 0.09 * math.sin(R(a)), F + 0.0), (0.13, 0.07, 0.003), 'Zinc', (22, 0, a)))
    for i in range(9): o.append(bx(0.17, 0.36, -0.20 + i * 0.045, -0.186 + i * 0.045, F - 0.005, F + 0.001, 'Dark', 0))
    for s in (-1, 1): o += [bx(s * 0.30 - 0.02, s * 0.30 + 0.02, -0.285, -0.262, F + 0.02, W, 'Zinc', 0.003), bx(s * 0.30 - 0.02, s * 0.30 + 0.02, -0.31, 0.02, W - 0.006, W, 'Zinc', 0), tube([(s * 0.30, -0.28, F + 0.08), (s * 0.30, -0.30, W - 0.01)], 0.007, 'Zinc', 6)]
    o += [tube([(0.39, -0.16, 0.05), (0.42, -0.17, 0.08), (0.42, -0.19, W - 0.03), (0.42, 0.29, W - 0.03)], 0.016, 'PaintWhite', 6), tube([(0.39, -0.19, 0.03), (0.405, -0.23, 0.10), (0.38, -0.30, W - 0.02)], 0.008, 'Dark', 6)]
    return o


@part((0.70, 0.72, 0.70), (0, 0, 0))
def Dish():
    """Parabole sur platine, bras et tête."""
    W = 0.35; q = (18, 0, 0); g = [lathe([(0.075, 0.33), (0.068, 0.335), (0.040, 0.27), (0.012, 0.16), (0.0, 0.0)], (0, 0, 0), 'z', 24, 'PaintWhite'), lathe([(0.075, 0.33), (0.047, 0.26), (0.020, 0.155), (0.009, 0.0)][::-1], (0, 0, 0), 'z', 24, 'PaintWhite')]
    for o_ in g: bend(o_, lambda x, y, z: (x, y, -z))
    g += [tube([(0, -0.31, -0.045), (0, -0.30, -0.20), (0, -0.09, -0.44)], 0.009, 'Zinc', 6), tube([(0, -0.09, -0.44), (0, -0.05, -0.39)], [0.022, 0.030], 'Dark', 10), bx(-0.05, 0.05, -0.08, 0.08, 0.008, 0.030, 'Zinc', 0.004), tube([(0, -0.31, -0.05), (0, -0.05, 0.03)], 0.007, 'Zinc', 6)]
    put(g, (0, 0.02, 0.09), q)
    return g + [tube([(0, 0.02, 0.11), (0, 0.0, 0.17), (0, -0.09, 0.22), (0, -0.10, W - 0.01)], 0.019, 'Zinc', 8), bx(-0.06, 0.06, -0.18, -0.02, W - 0.010, W, 'Zinc', 0.003), tube([(0, -0.12, -0.33), (0.03, -0.30, -0.10), (0.02, -0.33, 0.20), (0.01, -0.30, W - 0.01)], 0.004, 'Dark', 5)]


@part((1.10, 0.52, 0.30), (0.10, 0, 0))
def Planter():
    """Jardinière de terre cuite fleurie, sur équerres."""
    rng = random.Random(8); W = 0.15
    o = [prof([(W - 0.03, -0.02), (W - 0.05, -0.20), (-W + 0.06, -0.20), (-W + 0.02, -0.02), (-W, -0.02), (-W, 0.015), (W, 0.015), (W, -0.02)], -0.55, 0.55, 'Roof'), bx(-0.52, 0.52, 0.0, 0.022, -W + 0.02, W - 0.02, 'Bark', 0)]
    for s in (-1, 1): o += [bx(s * 0.36 - 0.012, s * 0.36 + 0.012, -0.215, -0.202, -W + 0.03, W, 'Dark', 0), bx(s * 0.36 - 0.012, s * 0.36 + 0.012, -0.26, 0.0, W - 0.006, W, 'Dark', 0)]
    for i in range(80):
        x, z = rng.uniform(-0.49, 0.49), rng.uniform(-0.10, 0.08); yaw = rng.uniform(0, 360); o.append(leaf((x, 0.02, z), yaw, rng.uniform(15, 75), rng.uniform(0.10, 0.20), rng.uniform(0.045, 0.070), 'Leaf', 0.5, 2))
    for i in range(24):
        x, z, y = rng.uniform(-0.50, 0.50), rng.uniform(-0.15, 0.05), rng.uniform(0.10, 0.21); r = rng.uniform(0.028, 0.042); tilt = (rng.uniform(-70, -10), rng.uniform(-60, 60), 0)
        v = [(0, 0, 0)] + [(r * (1 if k % 2 == 0 else 0.62) * math.cos(k * math.pi / 5), r * (1 if k % 2 == 0 else 0.62) * math.sin(k * math.pi / 5), -0.006) for k in range(10)]; o.append(put(atelier._obj('fleur', v, [(0, k + 1, (k + 1) % 10 + 1) for k in range(10)] + [(0, (k + 1) % 10 + 1, k + 1) for k in range(10)], 'A' if i % 4 else 'PaintWhite'), (x, y, z), tilt)); o.append(tube([(x, 0.02, z + 0.02), (x, y, z)], 0.0025, 'Leaf', 3))
    return o


# ---------- Moulures étirées ----------

@part((2.0, 0.20, 0.09), (0.02, 0.10, 0.045))
def Course():
    """Bandeau d'étage : tore, listel, goutte d'eau."""
    W = 0.045; return [prof([(W, 0.10), (-0.030, 0.082), (-0.040, 0.074), (-0.040, 0.050), (-0.020, 0.038), (-0.008, 0.030), (-0.008, -0.010), (0.004, -0.020), (0.012, -0.040), (0.026, -0.060), (0.026, -0.092), (W, -0.098)], -1, 1, 'A')]


@part((2.0, 0.80, 0.05), (0.02, 0.10, 0.025))
def Skirt():
    """Soubassement de pierre à chanfrein."""
    return [prof([(0.025, 0.40), (0.004, 0.392), (-0.014, 0.372), (-0.018, 0.350), (-0.018, -0.40), (0.025, -0.40)], -1, 1, 'A')]


@part((0.46, 0.28, 0.045), (0.05, 0.05, 0.02))
def Quoin():
    """Pierre d'angle à bossage."""
    X, Y = 0.23, 0.14; q = [(-X, -Y), (X, -Y), (X, Y), (-X, Y)]; v = [(x, y, 0.0225) for x, y in q] + [(x * 0.985, y * 0.985, -0.006) for x, y in q] + [(x - math.copysign(0.018, x), y - math.copysign(0.018, y), -0.0215) for x, y in q]
    return [atelier._obj('pierre', v, [(i + r * 4, (i + 1) % 4 + r * 4, (i + 1) % 4 + r * 4 + 4, i + r * 4 + 4) for r in (0, 1) for i in range(4)] + [(8, 9, 10, 11)], 'A')]


@part((0.14, 3.0, 0.14), (0.07, 0.2, 0.07))
def Downspout():
    """Descente d'eau : tuyau, manchon et collier de chaque étage."""
    c = (0.0, -0.005); o = [rod(c[0], c[1], 0.043, -1.5, 1.5, 'Zinc', 10), rod(c[0], c[1], 0.049, 1.30, 1.42, 'Zinc', 10, 0.004)]
    for y in (0.95, -0.9): o += [rod(c[0], c[1], 0.050, y - 0.012, y + 0.012, 'Zinc', 10), bx(-0.010, 0.010, y - 0.012, y + 0.012, 0.03, 0.07, 'Zinc', 0)]
    return o


@part((1.0, 0.16, 0.19), (0.04, 0.08, 0.095))
def Gutter():
    """Gouttière demi-ronde : ourlet, crochet, joint."""
    n = 8; r = 0.075; v = []; o = []
    out_ = [(-r * math.cos(math.pi * i / n), 0.03 - r * math.sin(math.pi * i / n)) for i in range(n + 1)]; in_ = [(-(r - 0.003) * math.cos(math.pi * i / n), 0.03 - (r - 0.003) * math.sin(math.pi * i / n)) for i in range(n + 1)][::-1]
    o.append(side(out_ + in_, -0.5, 0.5, 'Zinc', 1)); o.append(cyl((0, 0.034, -r), 0.008, 1.0, 'x', 6, 'Zinc'))
    k = [(-(r + 0.004) * math.cos(math.pi * i / n), 0.03 - (r + 0.004) * math.sin(math.pi * i / n)) for i in range(n + 1)]; o.append(side(k + [(z * 0.99, y + 0.001) for z, y in out_][::-1], -0.014, 0.014, 'Zinc', 1))
    return o + [bx(-0.014, 0.014, 0.03, 0.036, r - 0.004, 0.095, 'Zinc', 0)]


@part((1.0, 0.16, 0.44), (0.0, 0.08, 0.22))
def Eave():
    """Rive basse du toit : cinq tuiles et leurs creux, à poser dans la pente. Le bas du toit est à −z."""
    o = []; rng = random.Random(3)
    for i in range(5): x = -0.4 + i * 0.2; o += [tile(x, 0.005 + rng.uniform(-0.003, 0.004), -0.21 + rng.uniform(-0.012, 0.008), 0.40, 0.072), tile(x + 0.1, 0.0, -0.19, 0.38, 0.066, down=True, seg=4)]
    return o


@part((0.40, 0.17, 0.30), (0.0, 0.08, 0.15))
def Ridge():
    """Tuile faîtière et son bourrelet."""
    def arc(r, y): return [(-r * math.cos(math.pi * i / 8), y + r * 0.86 * math.sin(math.pi * i / 8)) for i in range(9)]
    return [side(arc(0.135, -0.05) + arc(0.120, -0.05)[::-1], -0.2, 0.2, 'Roof', 1), side(arc(0.148, -0.052) + arc(0.133, -0.052)[::-1], -0.2, -0.135, 'Roof', 1)]


@part((0.80, 1.90, 0.68), (0.4, 0.78, 0.34))
def Chimney():
    """Souche de briques à corbeau, solin de zinc, dalle et deux mitrons."""
    X, Z = 0.32, 0.26; o = [box((0, -0.29, 0), (2 * X, 1.32, 2 * Z), 'Brick')]; y = 0.37
    for k, h in ((0.025, 0.065), (0.050, 0.065)): o.append(bx(-X - k, X + k, y, y + h, -Z - k, Z + k, 'Brick', 0.004)); y += h
    o.append(bx(-X - 0.075, X + 0.075, y, y + 0.075, -Z - 0.075, Z + 0.075, 'Concrete', 0.012)); y += 0.075
    for x in (-0.15, 0.15): o += [lathe([(y - 0.005, 0.14), (y + 0.05, 0.115), (y + 0.05, 0)], (x, 0, 0), 'y', 12, 'Concrete'), lathe([(y + 0.02, 0.095), (y + 0.24, 0.078), (y + 0.255, 0.092), (y + 0.29, 0.092), (y + 0.30, 0.080), (y + 0.30, 0.066), (y + 0.12, 0.062), (y + 0.12, 0)], (x, 0, 0), 'y', 14, 'Roof')]
    return o


@part((2.0, 0.09, 0.36), (0.03, 0.045, 0.10))
def Coping():
    """Couvertine pliée : pente vers le toit, larmiers des deux côtés, un joint debout."""
    Z = 0.18; p = [(-Z, -0.045), (-Z - 0.0, 0.022), (Z, 0.004), (Z, -0.045), (Z - 0.006, -0.045), (Z - 0.006, -0.004), (-Z + 0.006, 0.012), (-Z + 0.006, -0.045)]
    return [prof(p, -1, 1, 'Zinc'), prof([(-Z - 0.003, -0.040), (-Z - 0.003, 0.034), (Z + 0.003, 0.016), (Z + 0.003, -0.040), (Z, -0.040), (Z, 0.004), (-Z, 0.022), (-Z, -0.040)], -0.02, 0.02, 'Zinc')]


@part((1.10, 3.50, 0.50), (0.55, 1.10, 0.25))
def Antenna():
    """Mât haubané, râteau et trombone."""
    o = [rod(0, 0, 0.022, -1.75, 1.72, 'Zinc', 8), bx(-0.09, 0.09, -1.75, -1.74, -0.09, 0.09, 'Zinc', 0)]; y = 1.50
    o.append(box((0, y, 0), (1.06, 0.018, 0.018), 'Zinc'))
    for i in range(9): x = -0.50 + i * 0.125; ln = 0.46 - i * 0.022; o.append(cyl((x, y + 0.012, 0), 0.005, ln, 'z', 5, 'Zinc'))
    for i in range(4): o.append(cyl((-0.51, y - 0.12 + i * 0.08, 0), 0.005, 0.48, 'z', 5, 'Zinc'))
    o += [box((-0.51, y, 0), (0.012, 0.30, 0.012), 'Zinc'), bx(-0.05, 0.02, y - 0.07, y - 0.01, -0.02, 0.03, 'Dark', 0.004), tube([(0, y - 0.05, 0.03), (0.03, 0.6, 0.03), (0.025, -1.0, 0.028)], 0.004, 'Dark', 5)]
    o += [box((0.0, 0.86, 0), (0.60, 0.014, 0.014), 'Zinc')] + [cyl((-0.27 + i * 0.09, 0.86, 0), 0.0035, 0.18, 'y', 4, 'Zinc') for i in range(7)]
    return o


@part((0.44, 1.42, 0.17), (0.22, 0.65, 0.085))
def Meter():
    """Coffret de compteur : porte, hublot, serrure, gaine."""
    W = 0.085; o = [bx(-0.20, 0.20, 0.09, 0.69, W - 0.13, W, 'Zinc', 0.008), bx(-0.185, 0.185, 0.105, 0.675, W - 0.142, W - 0.128, 'Zinc', 0.005), prof([(W, 0.71), (W - 0.15, 0.695), (W - 0.15, 0.685), (W, 0.69)], -0.21, 0.21, 'Zinc')]
    o += [bx(-0.11, 0.11, 0.43, 0.60, W - 0.148, W - 0.140, 'Dark', 0.004), bx(-0.09, 0.09, 0.45, 0.58, W - 0.1495, W - 0.147, 'Glass', 0), lathe([(0, 0.016), (0.005, 0.014), (0.006, 0)], (0.13, 0.32, W - 0.142), 'z', 10, 'Dark', (0, 180, 0)), front([(-0.03, 0.20), (0.03, 0.20), (0, 0.255)], W - 0.1435, W - 0.141, 'PaintYellow', 1)]
    o += [bx(-0.205, -0.190, y - 0.03, y + 0.03, W - 0.14, W - 0.11, 'Dark', 0) for y in (0.2, 0.58)]
    return o + [rod(0, W - 0.035, 0.022, -0.71, 0.10, 'Dark', 8), bx(-0.04, 0.04, -0.36, -0.34, W - 0.06, W, 'Zinc', 0.002), rod(0.06, W - 0.025, 0.012, -0.71, 0.10, 'Dark', 6)]


@part((0.26, 0.22, 0.035), (0, 0, 0))
def Vent():
    """Grille d'aération à lames."""
    o = [bx(-0.13, 0.13, a, b, -0.0175, 0.0175, 'Zinc', 0.003) for a, b in ((-0.11, -0.088), (0.088, 0.11))] + [bx(s * 0.13, s * 0.108, -0.09, 0.09, -0.0175, 0.0175, 'Zinc', 0.003) for s in (-1, 1)] + [box((0, 0, 0.012), (0.22, 0.18, 0.004), 'Dark')]
    return o + [prof([(-0.013, -0.086 + i * 0.029), (-0.011, -0.086 + i * 0.029), (0.010, -0.062 + i * 0.029), (0.008, -0.062 + i * 0.029)], -0.11, 0.11, 'Zinc') for i in range(6)]


@part((2.0, 0.06, 0.05), (0.02, 0.03, 0.025))
def Cables():
    """Deux câbles agrafés, un peu détendus."""
    o = []
    for y, r, s in ((0.015, 0.009, 0.004), (-0.014, 0.007, 0.007)): o.append(tube([(-1 + i * 0.25, y - s * abs(math.sin(i * math.pi / 2 + 0.0)) * 1.2, 0.012) for i in range(9)], r, 'Dark', 6))
    return o + [bx(x - 0.008, x + 0.008, -0.026, 0.028, 0.0, 0.025, 'PaintWhite', 0) for x in (-1 + 0.02, -0.5, 0, 0.5, 1 - 0.02)]


# ---------- Dedans ----------

@part((1.00, 0.66, 0.14), (0, 0, 0))
def Radiator():
    """Radiateur de fonte à colonnes, robinet et pieds. Ici le mur est à −z."""
    o = []; W = -0.07
    for i in range(11):
        x = -0.45 + i * 0.088
        for z in (-0.028, 0.030): o.append(bx(x - 0.036, x + 0.036, -0.23, 0.24, z - 0.020, z + 0.020, 'PaintWhite', 0))
        o += [bx(x - 0.041, x + 0.041, 0.21, 0.28, -0.052, 0.054, 'PaintWhite', 0.014), bx(x - 0.041, x + 0.041, -0.27, -0.20, -0.052, 0.054, 'PaintWhite', 0)]
    for x in (-0.45, 0.43): o.append(bx(x - 0.03, x + 0.03, -0.33, -0.26, -0.035, 0.035, 'PaintWhite', 0.008))
    return o + [rod(0.485, 0, 0.011, -0.33, -0.235, 'Zinc', 8), cyl((0.475, -0.235, 0), 0.016, 0.05, 'x', 8, 'Zinc'), lathe([(0, 0.020), (0.05, 0.024), (0.055, 0)], (0.485, -0.215, 0), 'y', 10, 'PaintWhite'), cyl((-0.49, 0.245, 0), 0.012, 0.03, 'x', 8, 'Zinc')]


@part((0.40, 1.85, 0.11), (0.0, 0.12, 0.0))
def Curtain():
    """Rideau plissé, tête froncée, anneaux. Mur à −z."""
    n = 27; v, f = [], []; rows = [(0.90, 0.35), (0.82, 0.62), (-0.2, 1.0), (-0.915, 1.12)]; t = 0.004
    for y, k in rows:
        for i in range(n + 1): u = i / n; z = 0.012 + 0.030 * k * math.sin(u * 4.5 * 2 * math.pi + 0.2 * y) + 0.006 * math.sin(u * 17); x = -0.19 + 0.38 * u * (0.97 + 0.03 * k); v += [(x, y, z), (x, y, z - t)]
    w = (n + 1) * 2
    for r in range(len(rows) - 1):
        for i in range(n): a, b = r * w + i * 2, (r + 1) * w + i * 2; f += [(a, a + 2, b + 2, b), (a + 1, b + 1, b + 3, a + 3)]
        f += [(r * w, (r + 1) * w, (r + 1) * w + 1, r * w + 1), (r * w + n * 2, r * w + n * 2 + 1, (r + 1) * w + n * 2 + 1, (r + 1) * w + n * 2)]
    for r, s in ((0, 1), (len(rows) - 1, -1)): f += [tuple((r * w + i * 2, r * w + i * 2 + 1, r * w + i * 2 + 3, r * w + i * 2 + 2)[::s]) for i in range(n)]
    o = [atelier._obj('rideau', v, f, 'A')]
    return o + [lathe([(-0.003, 0.016), (-0.003, 0.021), (0.003, 0.021), (0.003, 0.016)], (-0.17 + i * 0.085, 0.905, 0.012), 'x', 7, 'Dark') for i in range(5)]


@part((1.0, 0.05, 0.10), (0.09, 0.025, 0.05))
def Rod():
    """Tringle à boules sur deux supports. Mur à −z."""
    o = [cyl((0, 0, 0.012), 0.011, 0.92, 'x', 8, 'Dark')]
    for s in (-1, 1): o += [lathe([(0, 0.011), (0.006, 0.016), (0.014, 0.012), (0.026, 0.022), (0.036, 0.018), (0.040, 0)], (s * 0.458, 0, 0.012), 'x', 8, 'Dark', (0, 90 * s, 0)), bx(s * 0.42 - 0.006, s * 0.42 + 0.006, -0.012, 0.012, -0.05, 0.012, 'Dark', 0)]
    return o


@part((0.40, 0.58, 0.40), (0, 0, 0))
def Ceiling():
    """Suspension : pavillon, fil, abat-jour émaillé, ampoule."""
    return [lathe([(0.29, 0.045), (0.275, 0.045), (0.262, 0.020), (0.262, 0)], (0, 0, 0), 'y', 12, 'Dark'), rod(0, 0, 0.004, -0.10, 0.27, 'Dark', 5), lathe([(-0.06, 0.012), (-0.10, 0.028), (-0.15, 0.030)], (0, 0, 0), 'y', 10, 'Dark'),
            lathe([(-0.118, 0.030), (-0.135, 0.060), (-0.170, 0.110), (-0.215, 0.165), (-0.245, 0.190), (-0.255, 0.190), (-0.255, 0.184), (-0.222, 0.160), (-0.177, 0.105), (-0.142, 0.055), (-0.142, 0)], (0, 0, 0), 'y', 24, 'PaintWhite'), lathe([(-0.15, 0.016), (-0.185, 0.020), (-0.215, 0.032), (-0.240, 0.026), (-0.250, 0)], (0, 0, 0), 'y', 12, 'Enamel')]


@part((0.52, 0.46, 0.030), (0.06, 0.06, 0.015))
def Picture():
    """Cadre mouluré, passe-partout. Mur à −z."""
    X, Y = 0.26, 0.23; o = []
    P = [(0, -0.015), (0, 0.007), (0.010, 0.015), (0.022, 0.012), (0.030, 0.004), (0.042, 0.004), (0.042, -0.015)]
    ring = [(-X, -Y, 1, 1), (X, -Y, -1, 1), (X, Y, -1, -1), (-X, Y, 1, -1)]; v = [(x + sx * a, y + sy * a, z) for x, y, sx, sy in ring for a, z in P]; k = len(P)
    o.append(atelier._obj('cadre', v, [(i * k + j, ((i + 1) % 4) * k + j, ((i + 1) % 4) * k + (j + 1) % k, i * k + (j + 1) % k) for i in range(4) for j in range(k)], 'Wood'))
    return o + [box((0, 0, -0.008), (2 * X - 0.08, 2 * Y - 0.08, 0.008), 'Enamel'), box((0, 0, -0.0055), (2 * X - 0.15, 2 * Y - 0.15, 0.006), 'A')]


@part((2.0, 0.11, 0.022), (0.01, 0.055, 0.011))
def Skirting():
    """Plinthe moulurée. Mur à −z."""
    return [side([(-0.011, -0.055), (0.009, -0.055), (0.009, 0.022), (0.006, 0.030), (0.004, 0.044), (-0.002, 0.055), (-0.011, 0.055)], -1, 1, 'A', 1)]


# ---------- Rue ----------

@part((0.44, 5.60, 1.72), (0, 0, 0))
def Lamp():
    """Lampadaire : fût conique, embase boulonnée, trappe, crosse courbe, tête. Le pied est à z = +0,66, le bras va vers −z."""
    B, P = -2.8, 0.66; o = [lathe([(B, 0.13), (B + 0.55, 0.13), (B + 0.62, 0.105), (B + 0.70, 0.088), (B + 5.05, 0.050), (B + 5.10, 0.060), (B + 5.16, 0.060), (B + 5.18, 0.040), (B + 5.18, 0)], (0, 0, P), 'y', 14, 'Dark')]
    o += [bx(-0.20, 0.20, B + 0.19, B + 0.215, P - 0.20, P + 0.20, 'Dark', 0.006), bx(-0.055, 0.055, B + 0.75, B + 1.05, P - 0.096, P - 0.07, 'Dark', 0.006)]
    for x in (-0.15, 0.15):
        for z in (-0.15, 0.15): o.append(lathe([(B + 0.21, 0.020), (B + 0.235, 0.020), (B + 0.235, 0.010), (B + 0.262, 0.010), (B + 0.262, 0)], (x, 0, P + z), 'y', 6, 'Zinc'))
    o.append(tube([(0, B + 5.12, P), (0, B + 5.32, P - 0.05), (0, B + 5.42, P - 0.20), (0, B + 5.45, P - 0.42), (0, B + 5.44, P - 1.02)], [0.036, 0.034, 0.032, 0.030, 0.028], 'Dark', 8))
    z = P - 1.25; h = B + 5.42
    v = [(sx * w, h + y, z + sz) for y, w, a, b in ((0.055, 0.07, -0.14, 0.24), (0.030, 0.13, -0.24, 0.27), (-0.030, 0.145, -0.27, 0.27)) for sx, sz in ((-1, a), (1, a), (1, b), (-1, b))]
    o.append(bevel(atelier._obj('tete', v, [(0, 1, 2, 3), (11, 10, 9, 8)] + [(r * 4 + i, r * 4 + 4 + i, r * 4 + 4 + (i + 1) % 4, r * 4 + (i + 1) % 4) for r in (0, 1) for i in range(4)], 'Zinc'), 0.010)); o.append(bx(-0.105, 0.105, h - 0.052, h - 0.026, z - 0.22, z + 0.16, 'PaintWhite', 0.012))
    return o


@part((1.0, 0.24, 0.18), (0.03, 0.12, 0.09))
def Kerb():
    """Bordure de trottoir : arête arrondie, joints. La chaussée est du côté −z."""
    return [prof([(0.09, 0.12), (-0.045, 0.12), (-0.066, 0.114), (-0.076, 0.100), (-0.090, -0.12), (0.09, -0.12)], -0.496, 0.496, 'Trim')]


@part((2.20, 1.36, 0.74), (0, 0, 0))
def Barrier():
    """Séparateur de béton : arêtes cassées, trous de levage, tenon, bandes rouges."""
    Y = -0.68; o = [bevel(prof([(0.36, Y), (0.36, Y + 0.43), (0.185, Y + 0.68), (0.145, Y + 1.31), (0.120, Y + 1.335), (-0.120, Y + 1.335), (-0.145, Y + 1.31), (-0.185, Y + 0.68), (-0.36, Y + 0.43), (-0.36, Y)], -1.09, 1.09, 'Concrete'), 0.018, 1)]
    for x in (-0.70, 0.70): o.append(prof([(0.1755, Y + 0.90), (0.1555, Y + 1.10), (-0.1555, Y + 1.10), (-0.1755, Y + 0.90)], x - 0.17, x + 0.17, 'PaintRed'))
    for x in (-0.45, 0.45): o += [tube([(x - 0.05, Y + 1.32, 0), (x - 0.045, Y + 1.36, 0), (x + 0.045, Y + 1.36, 0), (x + 0.05, Y + 1.32, 0)], 0.009, 'Dark', 6)]
    for s in (-1, 1): o += [bx(s * 1.085, s * 1.098, Y + 0.75, Y + 1.15, -0.03, 0.03, 'Dark', 0.004)]
    return o


@part((6.0, 2.60, 2.60), (0, 0, 0))
def Container():
    """Conteneur maritime : tôle trapézoïdale, cadre, coins moulés, portes à barres."""
    o = []; X, Y, Z = 3.0, 1.30, 1.30; m = 'A'
    def wave(a, b, z, s):
        p, x = [], a; d = 0.036
        while x < b - 0.01: p += [(x, 0), (x + 0.07, 0), (x + 0.138, d), (x + 0.208, d)]; x += 0.276
        p = [q for q in p if q[0] < b] + [(b, 0)]; v = [(q[0], y, z - s * (q[1] + k)) for q in p for y in (-Y + 0.15, Y - 0.10) for k in (0,)]
        # Une vraie épaisseur, bords fermés : deux feuilles séparées seraient tournées toutes les deux vers le dehors (_obj), et le dedans invisible.
        n = len(v); e = len(p) - 1; v += [(q[0], q[1], q[2] - s * 0.003) for q in v]; f = [(0, 1, n + 1, n), (2 * e, 2 * e + 1, n + 2 * e + 1, n + 2 * e)]
        for i in range(e): a_, b_ = i * 2, i * 2 + 2; f += [(a_, a_ + 1, b_ + 1, b_), (n + a_, n + b_, n + b_ + 1, n + a_ + 1), (a_, b_, n + b_, n + a_), (a_ + 1, n + a_ + 1, n + b_ + 1, b_ + 1)]
        return atelier._obj('tole', v, f, m)
    for s in (-1, 1): o.append(wave(-X + 0.12, X - 0.12, s * (Z - 0.02), s)); o += [bx(-X + 0.1, X - 0.1, Y - 0.12, Y - 0.03, s * Z, s * (Z - 0.07), m, 0.006), bx(-X + 0.1, X - 0.1, -Y + 0.02, -Y + 0.17, s * Z, s * (Z - 0.07), m, 0.006)]
    for x in (-X, X):
        for s in (-1, 1): o.append(bx(x, x - math.copysign(0.12, x), -Y + 0.1, Y - 0.1, s * Z, s * (Z - 0.12), m, 0.010))
        for y in (-Y, Y):
            for s in (-1, 1): o += [bx(x, x - math.copysign(0.18, x), y, y - math.copysign(0.12, y), s * Z, s * (Z - 0.165), 'Dark', 0.010)]
        o += [bx(x, x - math.copysign(0.10, x), -Y + 0.02, -Y + 0.16, -Z + 0.1, Z - 0.1, m, 0.006), bx(x, x - math.copysign(0.10, x), Y - 0.13, Y - 0.02, -Z + 0.1, Z - 0.1, m, 0.006)]
    o.append(bx(-X + 0.05, X - 0.05, Y - 0.06, Y - 0.035, -Z + 0.05, Z - 0.05, m, 0)); o += [bx(-X + 0.1, X - 0.1, Y - 0.037, Y - 0.025, z - 0.10, z + 0.10, m, 0.006) for z in (-0.9, -0.45, 0, 0.45, 0.9)]
    o.append(bx(-X + 0.05, X - 0.05, -Y + 0.13, -Y + 0.15, -Z + 0.05, Z - 0.05, 'Planks', 0))
    o.append(box((-X + 0.075, 0, 0), (0.02, 2 * Y - 0.28, 2 * Z - 0.2), m)); o += [bx(-X + 0.066, -X + 0.040, y - 0.09, y + 0.09, -Z + 0.14, Z - 0.14, m, 0.010) for y in (-0.8, -0.4, 0, 0.4, 0.8)]
    for s in (-1, 1):  # portes ouvertes, rabattues le long des flancs
        o0, o = o, []
        o.append(box((X - 0.075, 0, s * 0.60), (0.03, 2 * Y - 0.30, 1.15), m)); o += [bx(X - 0.062, X - 0.040, y - 0.24, y + 0.24, s * 0.12, s * 1.08, m, 0.012) for y in (-0.72, 0.0, 0.72)]
        for z in (0.24, 0.86):
            o.append(rod(X - 0.020, s * z, 0.017, -Y + 0.05, Y - 0.05, 'Zinc', 8)); o += [bx(X - 0.045, X - 0.002, y - 0.035, y + 0.035, s * z - 0.045, s * z + 0.045, 'Zinc', 0.006) for y in (-1.10, -0.55, 0.55, 1.10)]; o.append(bx(X - 0.028, X - 0.008, -0.28, -0.245, s * z - 0.02, s * (z + 0.36 if z < 0.5 else z - 0.36), 'Zinc', 0.004))
        o += [bx(X - 0.085, X - 0.035, y - 0.07, y + 0.07, s * 1.155, s * 1.20, 'Zinc', 0.008) for y in (-0.95, -0.35, 0.35, 0.95)]
        put(o, (0, 0, 0), (0, 0, 0))
        for q in o: bend(q, (lambda k: lambda x, y, z: (X - 0.03 - (k * 1.17 - k * z) * k if False else X - 0.02 - (1.18 - abs(z)), y, k * (Z + 0.012 + (X - x) * 0.62)))(s))
        o = o0 + o
    return o


@part((1.0, 1.0, 1.0), (0.14, 0.14, 0.14))
def Crate():
    """Caisse de planches : lames jointives, cadre, écharpe, clous."""
    o = []; H = 0.5; e = 0.022; w = 0.095; rng = random.Random(6)
    n = 7
    for a in range(4):
        g = []
        for i in range(n): y0 = -H + 0.004 + i * (1 - 0.008) / n; g.append(bx(-H + e, H - e, y0 + 0.002, y0 + 0.992 / n - 0.002, -H + e + rng.uniform(0, 0.003), -H + e + 0.02, 'Planks', 0))
        ex = H if a % 2 == 0 else H - e
        for y in (-H, H - w): g.append(bx(-ex, ex, y, y + w, -H, -H + e, 'Planks', 0.004))
        for s in (-1, 1): g.append(bx(s * ex, s * (ex - w), -H + w, H - w, -H, -H + e, 'Planks', 0.004))
        for x in (-H + 0.05, H - 0.05):
            for y in (-H + 0.045, H - 0.045): g.append(lathe([(0, 0.0045), (0.0015, 0.003), (0.0015, 0)], (x, y, -H), 'z', 5, 'Dark', (0, 180, 0)))
        L = 2 * H - 2 * w; g.append(box((0, 0, -H + e * 0.5), (L * 1.36, 0.075, e * 0.96), 'Planks', (0, 0, 45 if a % 2 else -45)))
        put(g, (0, 0, 0), (0, 90 * a, 0)); o += g
    for s in (-1, 1):
        for i in range(n): x0 = -H + e + i * (1 - 2 * e) / n; o.append(bx(x0 + 0.002, x0 + (1 - 2 * e) / n - 0.002, s * (H - 0.001), s * (H - 0.021), -H + e, H - e, 'Planks', 0))
    return o


# ---------- Barrages, débris, escaliers ----------

def rock(size, seed, mat, sub=2, rough=0.22, flat=0.55):
    """Morceau cassé : boule facettée, coupée par des plans au hasard."""
    import bmesh
    rng = random.Random(seed); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    planes = [(Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized(), rng.uniform(flat, 0.9)) for _ in range(9)]
    for v in bm.verts:
        for n, d in planes:
            k = v.co.dot(n)
            if k > d: v.co -= n * (k - d) * 0.92
        v.co *= 1 + rng.uniform(-rough, rough) * 0.16
    lo = [min(v.co[i] for v in bm.verts) for i in range(3)]; hi = [max(v.co[i] for v in bm.verts) for i in range(3)]
    q = [tuple(((v.co[i] - lo[i]) / (hi[i] - lo[i]) - 0.5) * size[i] for i in range(3)) for v in bm.verts]; f = [tuple(v.index for v in g.verts) for g in bm.faces]; bm.free()
    return atelier._obj('roche', q, f, mat)


@part((1.0, 0.6, 0.7), (0, 0, 0))
def Stone(): return [rock((1.0, 0.6, 0.7), 5, 'A', 1, flat=0.35)]


@part((1.0, 0.6, 0.7), (0, 0, 0))
def Stone2(): return [rock((1.0, 0.6, 0.7), 12, 'A', 1, flat=0.32)]


def debris(o, rng, H, n, spots, bricks, lumps, boards, bars):
    """Débris à demi enfouis dans un monticule de hauteur H(x, z) : ils suivent sa pente, rien ne flotte."""
    from mathutils import Vector as V3
    def lay(objs, x, z, sink, tilt):
        e = 0.08; g = (H(x + e, z) - H(x - e, z)) / (2 * e), (H(x, z + e) - H(x, z - e)) / (2 * e)
        put(objs, (0, 0, 0), (0, rng.uniform(0, 360), 0)); put(objs, (x, H(x, z) - sink, z), (math.degrees(math.atan(g[1])) + rng.gauss(0, tilt), 0, -math.degrees(math.atan(g[0])) + rng.gauss(0, tilt)))
        o.extend(objs if isinstance(objs, list) else [objs])
    for i in range(bricks):
        x, z = spots(); half = rng.random() < 0.45
        lay(box((0, 0.03, 0), (0.105 if half else 0.215, 0.062, 0.102), 'Brick'), x, z, rng.uniform(0.012, 0.035), 11)
    for i in range(lumps):
        x, z = spots(); s = rng.uniform(0.11, 0.27); lay(rock((s, s * rng.uniform(0.45, 0.7), s * 0.8), 60 + i, ('Concrete', 'Concrete', 'A')[i % 3], 1, flat=0.35), x, z, -s * 0.06, 14)
    for i in range(boards):
        x, z = spots(0.6); L = rng.uniform(0.7, 1.25); lay(bx(-L / 2, L / 2, 0, 0.028, -0.05, 0.05, 'Planks', 0.003), x, z, 0.012, 4)
    for i in range(bars):
        x, z = spots(0.7); a = rng.uniform(0, 6.28); y = H(x, z); c, s = math.cos(a), math.sin(a)
        o.append(tube([(x, y - 0.15, z), (x + c * 0.05, y + 0.08, z + s * 0.05), (x + c * 0.18, y + 0.15, z + s * 0.16), (x + c * 0.40, y + 0.16, z + s * 0.36)], 0.007, 'MetalRust', 5))


def mound(X, Z, n, m, H, mat='A', z0=None):
    """Peau d'un monticule, tournée vers le haut ; elle finit sous le sol."""
    z0 = -Z if z0 is None else z0; P = lambda i, k: (-X + 2 * X * i / n, z0 + (Z - z0) * k / m)
    v = [(x, H(x, z), z) for i in range(n + 1) for k in range(m + 1) for x, z in (P(i, k),)]; w = m + 1
    t = atelier._obj('tas', v, [(i * w + k, (i + 1) * w + k, (i + 1) * w + k + 1, i * w + k + 1) for i in range(n) for k in range(m)], mat)
    if sum(p.normal.z * p.area for p in t.data.polygons) < 0: t.data.flip_normals()  # feuille ouverte : _obj la tourne vers le bas
    return t


@part((3.80, 1.00, 3.20), (0, 0, 0))
def Heap():
    """Tas de gravats d'immeuble : monticule, briques, morceaux de béton, planches, ferraille. Sol à −0,20 ; les pans de mur se posent à part (Masonry, Slab)."""
    rng = random.Random(9)
    def H(x, z):
        r = math.hypot(x / 1.86, z / 1.56); r *= 1.06 + 0.30 * mnoise(x * 1.1 + 7, z * 1.1) + 0.16 * mnoise(x * 3.1, z * 3.1 + 5)
        k = max(0.0, 1 - r); return -0.20 - 0.12 * min(1, max(0, r - 0.86) / 0.14) + 0.62 * (k * k * (3 - 2 * k)) ** 0.75 + (0.07 * mnoise(x * 2.6, z * 2.6) + 0.035 * mnoise(x * 6, z * 6)) * min(1, k * 4)
    def spots(f=0.93): a, r = rng.uniform(0, 6.28), math.sqrt(rng.uniform(0.02, 1)) * f; return math.cos(a) * r * 1.80, math.sin(a) * r * 1.50
    o = [mound(1.89, 1.59, 24, 20, H)]; debris(o, rng, H, 0, spots, 90, 18, 5, 3)
    def around(f=1): a, r = rng.uniform(0, 6.28), rng.uniform(0.82, 1.03); return math.cos(a) * r * 1.78, math.sin(a) * r * 1.48
    debris(o, rng, lambda x, z: max(-0.20, H(x, z)), 0, around, 44, 12, 0, 0); return o  # le bord s'éparpille


@part((2.00, 0.60, 0.90), (0, 0, 0))
def Scree():
    """Éboulis au pied d'un mur : le mur est à +z, l'éboulis descend vers −z. Sol à −0,20."""
    rng = random.Random(31)
    def H(x, z):
        u = (z + 0.42) / 0.87; e = max(0.0, 1 - (x / 0.99) ** 4); return -0.24 + (0.40 + 0.16 * mnoise(x * 1.7, 4)) * max(0, u) ** 1.25 * e + 0.05 * mnoise(x * 4, z * 4) * e * max(0, min(1, u * 3))
    def spots(f=0.9): return rng.uniform(-0.9, 0.9) * f, 0.40 - 0.78 * rng.random() ** 1.3
    o = [mound(0.99, 0.45, 16, 8, H, z0=-0.44)]; debris(o, rng, H, 0, spots, 34, 8, 1, 0); return o


ROW = 1.25 / 16  # rang de briques de la texture


def masonry(rows, half, seed):
    """Pan de mur tombé d'un bloc : bord cassé en escalier le long des rangs, enduit resté sur une face. Épaisseur selon z."""
    rng = random.Random(seed); o = []; T = 0.125; a, b = -half, half; n0 = -rows // 2
    for r in range(rows):
        u = abs((r + 0.5) / rows * 2 - 1); lim = half * (1 - 0.45 * u ** 3)
        a = max(-lim, min(-half * 0.45, a + rng.choice((-0.156, 0, 0.078, 0.156)))) if r else -lim * 0.8; b = min(lim, max(half * 0.45, b + rng.choice((-0.156, -0.078, 0, 0.156)))) if r else lim * 0.8
        y = (n0 + r) * ROW; o.append(box(((a + b) / 2, y + ROW / 2, 0), (b - a, ROW, 2 * T), 'A'))
        for s, x in ((-1, a), (1, b)):  # briques à moitié arrachées
            if rng.random() < 0.55: w = rng.uniform(0.03, 0.09); z = rng.choice((-1, 1)) * T * 0.48; o.append(box((x + s * w / 2, y + ROW / 2, z), (w, ROW - 0.012, T * 0.9), 'A'))
        if 0 < r < rows - 1:
            p, q = a + rng.uniform(0.03, 0.22), b - rng.uniform(0.03, 0.30)
            if r > rows * 0.25: o.append(box(((p + q) / 2, y + ROW / 2, T + 0.007), (q - p, ROW, 0.016), 'B'))
    return o


@part((1.40, 1.10, 0.30), (0, 0, 0))
def Masonry(): return masonry(14, 0.68, 4)


@part((0.90, 0.63, 0.30), (0, 0, 0))
def Masonry2(): return masonry(8, 0.43, 12)


@part((1.50, 0.18, 1.00), (0, 0, 0))
def Slab():
    """Dalle de béton cassée : bords déchiquetés, ferraille qui dépasse. Épaisseur selon y."""
    rng = random.Random(17); n = 15; P = []
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); k = 1 / max(abs(c), abs(s)) ** 0.8; r = rng.uniform(0.80, 0.98); P.append((max(-0.64, min(0.64, c * k * 0.66 * r)), max(-0.44, min(0.44, s * k * 0.46 * r))))
    lo = [(x * rng.uniform(0.86, 0.99), z * rng.uniform(0.86, 0.99)) for x, z in P]; mi = [(x * 1.03 * rng.uniform(0.95, 1.0), z * 1.03 * rng.uniform(0.95, 1.0)) for x, z in P]
    v = [(x, y, z) for y, q in ((-0.08, lo), (0.0, mi), (0.08, P)) for x, z in q]
    o = [atelier._obj('dalle', v, [tuple(range(n)), tuple(range(2 * n, 3 * n))[::-1]] + [(r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i) for r in (0, 1) for i in range(n)], 'A')]
    for i, z in enumerate((-0.27, -0.09, 0.09, 0.27)):
        for s in (-1, 1):
            if (i + s) % 3 == 0: continue
            L = rng.uniform(0.68, 0.74); o.append(tube([(s * 0.40, 0.01, z), (s * 0.62, 0.012, z), (s * L, rng.uniform(-0.05, 0.05), z + rng.uniform(-0.05, 0.05))], 0.0065, 'MetalRust', 5))
    return o


def mnoise(x, y, s=0):
    from mathutils import noise
    return noise.noise(Vector((x + 3.1 + s, y - 1.7, 0.5 + s)))


@part((1.10, 0.30, 0.30), (0, 0, 0))
def Jagged():
    """Haut de mur arraché : briques et enduit en escalier. Le bas est à −0,15."""
    rng = random.Random(21); o = []; n = 5; w = 1.10 / n
    for i in range(n):
        x = -0.55 + (i + 0.5) * w; h = rng.uniform(0.06, 0.28); o.append(bx(x - w / 2, x + w / 2, -0.15, -0.15 + h * 0.55, -0.15, 0.15, 'A', 0.010))
        for s in (-1, 1):
            if rng.random() < 0.75: k = h * rng.uniform(0.6, 1.0); o.append(put(rock((w * rng.uniform(0.7, 1.0), k * 0.7, 0.13), 40 + i * 2 + s, 'A', 1), (x, -0.15 + h * 0.5 + k * 0.12, s * 0.075), (rng.uniform(-9, 9), rng.uniform(-14, 14), rng.uniform(-12, 12))))
    o.append(tube([(0.2, -0.15, 0.02), (0.21, 0.02, 0.03), (0.27, 0.13, 0.06)], 0.007, 'MetalRust', 5))
    return o


@part((0.62, 0.28, 0.40), (0.10, 0, 0))
def Bag():
    """Sac de sable : ventre qui s'affaisse, coutures, bouts pincés."""
    n, m = 14, 16; v, f = [], []
    for i in range(n + 1):
        u = i / n * 2 - 1; e = (1 - abs(u) ** 5.0) ** 0.5; wy = 0.14 * (0.28 + 0.72 * e); wz = 0.20 * (0.80 + 0.20 * e)
        for k in range(m):
            a = 2 * math.pi * k / m; c, s = math.cos(a), math.sin(a); sq = lambda t: math.copysign(abs(t) ** 0.62, t); w = 0.010 * mnoise(u * 3, a * 1.5)
            v.append((u * 0.31 + 0.004 * math.sin(a * 3) * (abs(u) > 0.98), sq(s) * (wy + w) - 0.004, sq(c) * (wz + w)))
    f = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n) for k in range(m)] + [tuple(range(m))[::-1], tuple(range(n * m, (n + 1) * m))]
    return [atelier._obj('sac', v, f, 'Sandbag'), tube([(-0.30, 0.055, 0), (-0.24, 0.115, 0), (-0.1, 0.139, 0), (0.1, 0.139, 0), (0.24, 0.115, 0), (0.30, 0.055, 0)], 0.0045, 'Hay', 4)]


@part((1.10, 1.35, 1.10), (0.12, 0.12, 0.12))
def Gabion():
    """Gabion : toile gonflée derrière un treillis, terre au-dessus."""
    X, Y = 0.53, 0.675; o = []; n = 5; v, f = [], []
    for s in range(4):
        b = len(v)
        for i in range(n * 2 + 1):
            for k in range(n * 2 + 1):
                a, h = -1 + i / n, -1 + k / n; p = 0.030 * abs(math.sin(math.pi * a * 1.5)) * abs(math.sin(math.pi * h * 2)); d = X - 0.035 + p; q = [(a * (X - 0.03), d), (d, -a * (X - 0.03)), (-a * (X - 0.03), -d), (-d, a * (X - 0.03))][s]; v.append((q[0], h * (Y - 0.02), q[1]))
        w = n * 2 + 1; f += [(b + i * w + k, b + (i + 1) * w + k, b + (i + 1) * w + k + 1, b + i * w + k + 1) for i in range(n * 2) for k in range(n * 2)]
    o.append(atelier._obj('toile', v, f, 'Sandbag'))
    v = [(-X + 0.04 + i * (2 * X - 0.08) / 6, Y - 0.05 + 0.045 * mnoise(i * 0.9, k * 0.9) + 0.035 * (1 - max(abs(i - 3), abs(k - 3)) / 3), -X + 0.04 + k * (2 * X - 0.08) / 6) for i in range(7) for k in range(7)]
    o.append(atelier._obj('terre', v, [(i * 7 + k, i * 7 + k + 1, i * 7 + k + 8, i * 7 + k + 7) for i in range(6) for k in range(6)], 'Bark'))
    for s in range(4):
        g = [box((0, -Y + 0.015 + i * (2 * Y - 0.03) / 8, X + 0.006), (2 * X, 0.007, 0.007), 'Zinc') for i in range(9)] + [box((-X + 0.0 + i * 2 * X / 7, 0, X + 0.010), (0.007, 2 * Y - 0.03, 0.007), 'Zinc') for i in range(8)]; put(g, (0, 0, 0), (0, 90 * s, 0)); o += g
    return o


@part((2.0, 0.90, 0.60), (0.10, 0.10, 0.10))
def Block():
    """Bloc de béton coulé, un peu évasé : arêtes cassées, joints de coffrage, anneaux, éclats."""
    o = [bevel(prof([(0.30, -0.45), (0.30, -0.32), (0.155, 0.30), (0.135, 0.44), (-0.135, 0.44), (-0.155, 0.30), (-0.30, -0.32), (-0.30, -0.45)], -1, 1, 'Concrete'), 0.018)]
    for x in (-0.55, 0.55): o.append(tube([(x - 0.055, 0.43, 0), (x - 0.05, 0.485, 0), (x + 0.05, 0.485, 0), (x + 0.055, 0.43, 0)], 0.009, 'Dark', 6))
    return o + [prof([(0.292, -0.302), (0.288, -0.298), (0.284, -0.302)], -0.99, 0.99, 'Concrete')]


@part((2.0, 3.10, 0.26), (0.15, 0.4, 0.13))
def TWall():
    """Haut mur préfabriqué : joints creux, trous de banche, anneaux."""
    X, Y, Z = 1.0, 1.55, 0.13; o = [bx(-X, X, -Y, Y - 0.02, -Z + 0.008, Z - 0.008, 'Concrete', 0.022)]
    for s in (-1, 1):
        for x0, x1 in ((-X + 0.05, -0.012), (0.012, X - 0.05)):
            for y0, y1 in ((-Y + 0.05, 0.10), (0.125, Y - 0.10)): o.append(bx(x0, x1, y0, y1, s * (Z - 0.012), s * Z, 'Concrete', 0.005))
        for x in (-0.55, 0.55):
            for y in (-0.7, 0.55, 1.15): o.append(cyl((x, y, s * (Z + 0.0004)), 0.018, 0.002, 'z', 8, 'Dark'))
    return o + [tube([(x - 0.06, Y - 0.03, 0), (x - 0.05, Y + 0.05, 0), (x + 0.05, Y + 0.05, 0), (x + 0.06, Y - 0.03, 0)], 0.011, 'Dark', 6) for x in (-0.6, 0.6)]


@part((2.6, 2.20, 0.05), (0.05, 0.05, 0.025))
def Fence():
    """Panneau de treillis soudé, plis de raideur."""
    o = []; X, Y = 1.29, 1.10
    for i in range(27): o.append(box((-X + i * 2 * X / 26, 0, 0), (0.0055, 2 * Y, 0.0055), 'Zinc'))
    ys = [-Y + 0.02 + i * (2 * Y - 0.04) / 10 for i in range(11)]
    return o + [box((0, y, 0.006 if i % 3 else 0.016), (2 * X, 0.0055, 0.0055), 'Zinc') for i, y in enumerate(ys)] + [box((0, ys[i] + 0.03, 0.016), (2 * X, 0.0055, 0.0055), 'Zinc') for i in (0, 3, 6, 9)]


@part((2.1, 0.56, 0.56), (0, 0, 0))
def Razor():
    """Rouleau de barbelé : spires, lames, deux fils tendus."""
    r = 0.25; T = 7; n = T * 14; P = [(-1.05 + 2.1 * i / n, r * math.sin(i / 14 * 2 * math.pi), r * math.cos(i / 14 * 2 * math.pi)) for i in range(n + 1)]
    o = [tube(P, 0.0035, 'Zinc', 4), tube([(-1.05, -0.2, 0.05), (1.05, -0.2, 0.05)], 0.0028, 'Zinc', 4), tube([(-1.05, 0.2, -0.04), (1.05, 0.2, -0.04)], 0.0028, 'Zinc', 4)]
    v, f = [], []
    for i in range(1, n, 2):
        p = Vector(P[i]); d = (Vector(P[i + 1]) - Vector(P[i - 1])).normalized(); u = Vector((0, p.y, p.z)).normalized(); b = len(v)
        v += [tuple(p + u * 0.020), tuple(p + d * 0.020), tuple(p - u * 0.020), tuple(p - d * 0.020)]; f += [(b, b + 1, b + 2, b + 3), (b + 3, b + 2, b + 1, b)]
    return o + [atelier._obj('lames', v, f, 'Zinc')]


@part((0.13, 1.35, 0.13), (0.02, 0.05, 0.02))
def Beam():
    """Barreau de croix de fer : profilé en I, platine soudée, trous."""
    a = 0.065; w = 0.012; o = [upr([(-a, -a), (a, -a), (a, -a + w), (w / 2, -a + w), (w / 2, a - w), (a, a - w), (a, a), (-a, a), (-a, a - w), (-w / 2, a - w), (-w / 2, -a + w), (-a, -a + w)], -0.675, 0.675, 'A')]
    return o + [bx(-a - 0.012, a + 0.012, -0.10, 0.10, -a - 0.010, -a, 'A', 0.003), bx(-a - 0.012, a + 0.012, -0.10, 0.10, a, a + 0.010, 'A', 0.003)] + [cyl((x, y, s * (a + 0.013)), 0.010, 0.008, 'z', 6, 'Dark') for x in (-0.04, 0.04) for y in (-0.06, 0.06) for s in (-1, 1)]


@part((0.31, 0.28, 1.50), (0.05, 0.10, 0.05))
def Step():
    """Marche de pierre : nez arrondi, contremarche en retrait, usée au milieu. On monte vers +x."""
    v, f = [], []; Z = 0.75; n = 6; pr = [(-0.130, -0.14), (-0.130, 0.095), (-0.150, 0.100), (-0.158, 0.112), (-0.158, 0.126), (-0.150, 0.138), (-0.136, 0.140), (0.155, 0.140), (0.155, -0.14)]; m = len(pr)
    for i in range(n + 1):
        z = -Z + 2 * Z * i / n; use = 0.007 * math.cos(z / Z * math.pi / 2) ** 2
        for j, (x, y) in enumerate(pr): v.append((x + use * (2 <= j <= 5), y - use * (5 <= j <= 6), z))
    f = [(i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j) for i in range(n) for j in range(m)] + [tuple(range(m))[::-1], tuple(range(n * m, n * m + m))]
    return [atelier._obj('marche', v, f, 'A')]


@part((1.60, 1.00, 0.06), (0.05, 0, 0))
def Guard():
    """Garde-corps d'escalier : main courante de bois, barreaux carrés, pieds."""
    o = [bevel(bx(-0.80, 0.80, 0.445, 0.495, -0.028, 0.028, 'Wood', 0), 0.012, 2), bx(-0.80, 0.80, 0.430, 0.446, -0.012, 0.012, 'A', 0), bx(-0.80, 0.80, -0.44, -0.425, -0.012, 0.012, 'A', 0)]
    for i in range(14): o.append(box((-0.74 + i * 1.48 / 13, 0, 0), (0.014, 0.87, 0.014), 'A'))
    for x in (-0.785, 0.785): o += [box((x, -0.03, 0), (0.028, 0.94, 0.028), 'A'), bx(x - 0.014 if x > 0 else x - 0.012, x + 0.012 if x > 0 else x + 0.014, -0.50, -0.488, -0.03, 0.03, 'A', 0)]
    return o


@part((2.10, 1.15, 1.20), (0.10, 0.10, 0.10))
def Bale():
    """Balle de paille : flancs bosselés, ficelles qui serrent, brins qui dépassent."""
    rng = random.Random(2); X, Y, Z = 1.05, 0.575, 0.60; o = []; n = 14; m = 24; v, f = [], []; ties = (-0.55, 0.0, 0.55)
    for i in range(n + 1):
        x = -X + 2 * X * i / n; pinch = max(math.exp(-((x - t) / 0.05) ** 2) for t in ties) * 0.035; e = 1 - 0.05 * (abs(x) / X) ** 8
        for k in range(m):
            a = 2 * math.pi * k / m; c, s = math.cos(a), math.sin(a); q = max(abs(c), abs(s)) ** 0.88; w = 0.03 * mnoise(x * 3 + a, a * 2); v.append((x, (s / q) * (Y - 0.02 - pinch + w) * e, (c / q) * (Z - 0.02 - pinch + w) * e))
    f = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n) for k in range(m)] + [tuple(range(m))[::-1], tuple(range(n * m, n * m + m))]; o.append(atelier._obj('paille', v, f, 'Hay'))
    for i in range(150):
        s = rng.randrange(4); x = rng.uniform(-X, X); h = rng.uniform(-0.9, 0.9); p = [(x, Y - 0.03, h * Z), (x, h * Y, Z - 0.03), (x, h * Y, -Z + 0.03), (x, Y - 0.03, h * Z)][s]; d = [(0, 1, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0)][s]; q = Vector(p); e = q + Vector(d) * rng.uniform(0.02, 0.07) + Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.05, 0.05), rng.uniform(-0.05, 0.05))); r = Vector((0.004, 0.003, 0.004))
        o.append(atelier._obj('brin', [tuple(q - r), tuple(q + r), tuple(e)], [(0, 1, 2), (2, 1, 0)], 'Hay'))
    return o


@part((4.30, 0.55, 0.55), (0.30, 0, 0))
def Trunk():
    """Tronc couché : écorce crevassée, bouts sciés, moignons de branches."""
    n, m = 18, 18; v, f = [], []
    for i in range(n + 1):
        x = -2.15 + 4.3 * i / n; r = 0.262 - 0.045 * i / n
        for k in range(m): a = 2 * math.pi * k / m; q = r * (1 + 0.10 * mnoise(x * 1.2, math.cos(a) * 1.5 + math.sin(a), 2) + 0.045 * math.cos(a * 7 + 0.8 * x)); v.append((x, q * math.sin(a), q * math.cos(a)))
    f = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n) for k in range(m)]
    o = [atelier._obj('tronc', v, f, 'Bark'), atelier._obj('bout', v[:m], [tuple(range(m))[::-1]], 'Planks'), atelier._obj('bout', v[-m:], [tuple(range(m))], 'Planks')]
    for x, a in ((-0.9, 0.4), (0.5, 2.4), (1.3, 4.9)): d = Vector((0.35, math.sin(a), math.cos(a))).normalized(); p = Vector((x, math.sin(a) * 0.20, math.cos(a) * 0.20)); o.append(tube([tuple(p), tuple(p + d * 0.12), tuple(p + d * 0.20)], [0.055, 0.042, 0.038], 'Bark', 7))
    return o


@part((1.0, 0.10, 0.60), (0.03, 0.03, 0.03))
def Board():
    """Pièce de bois ou de tôle aux arêtes cassées."""
    return [bx(-0.5, 0.5, -0.05, 0.05, -0.3, 0.3, 'A', 0.008)]


# ---------- Battants ----------
HANDLE = -1  # une fenêtre n'a qu'une poignée : un seul battant, côté pièce

@part((0.70, 2.20, 0.15), (0.16, 0.5, 0.075))
def Leaf():
    """Battant de porte : cadre, deux panneaux à plate-bande, plaque et béquille, paumelles. Gond à −x."""
    o = []; X, Y = 0.35, 1.10; b0 = -Y + 0.012; t = 0.020; m = 'A'
    rails = [(b0, b0 + 0.20), (-0.17, -0.02), (Y - 0.13, Y - 0.010)]
    for x0, x1 in ((-X + 0.003, -X + 0.105), (X - 0.105, X - 0.003)): o.append(bx(x0, x1, b0, Y - 0.010, -t, t, m, 0.003))
    for a, b in rails: o.append(bx(-X + 0.104, X - 0.104, a, b, -t, t, m, 0.003))
    for a, b in ((rails[0][1], rails[1][0]), (rails[1][1], rails[2][0])):
        o.append(box((0, (a + b) / 2, 0), (2 * X - 0.20, b - a, 0.012), m))
        for s in (-1, 1):
            q = lambda d: [(-X + 0.105 + d, a + d), (X - 0.105 - d, a + d), (X - 0.105 - d, b - d), (-X + 0.105 + d, b - d)]
            lev = [(0, 0.017), (0.012, 0.015), (0.022, 0.007), (0.045, 0.007), (0.075, 0.014)]; v = [(x, y, s * z) for d, z in lev for x, y in q(d)]; f = [(r * 4 + i, r * 4 + (i + 1) % 4, r * 4 + 4 + (i + 1) % 4, r * 4 + 4 + i) for r in range(4) for i in range(4)] + [(16, 17, 18, 19)]
            o.append(atelier._obj('panneau', v, f if s > 0 else [g[::-1] for g in f], m))
    for s in (-1, 1):
        k = s * t; o += [bx(X - 0.078, X - 0.030, -0.19, 0.05, k, k + s * 0.005, 'Zinc', 0.002), cyl((X - 0.054, -0.055, k + s * 0.018), 0.010, 0.032, 'z', 8, 'Zinc'), tube([(X - 0.054, -0.055, k + s * 0.036), (X - 0.075, -0.055, k + s * 0.042), (X - 0.165, -0.060, k + s * 0.040)], [0.0095, 0.009, 0.0075], 'Zinc', 8), cyl((X - 0.054, -0.135, k + s * 0.0055), 0.006, 0.002, 'z', 6, 'Dark')]
    o.append(bx(X - 0.006, X + 0.008, b0, Y - 0.010, 0.001, 0.011, m, 0))   # feuillure : les deux battants se recouvrent, le jour ne passe plus entre eux
    for y in (-0.80, 0.02, 0.85): o += [rod(-X, 0.0, 0.009, y - 0.05, y + 0.05, 'Dark', 8, 0.003), bx(-X, -X + 0.035, y - 0.045, y + 0.045, -t - 0.002, t + 0.002, 'Dark', 0)]
    return o


def sash(broken, handle=True):
    """Battant de fenêtre : moulures, petit bois, mastic, crémone. Gond à −x ; pied du trou à −0,60."""
    o = []; X, B, T = 0.325, -0.60 + 0.045, 0.60 - 0.055; w, m = 0.055, 'A'
    P = [(0, -0.020), (0, 0.020), (w - 0.014, 0.020), (w - 0.008, 0.012), (w, 0.009), (w, -0.004), (w - 0.012, -0.016), (w - 0.020, -0.020)]; k = len(P); x1 = X - 0.003
    ring = [(-X, B, 1, 1), (x1, B, -1, 1), (x1, T, -1, -1), (-X, T, 1, -1)]; v = [(x + sx * a, y + sy * a, z) for x, y, sx, sy in ring for a, z in P]
    o.append(atelier._obj('cadre', v, [(i * k + j, i * k + (j + 1) % k, ((i + 1) % 4) * k + (j + 1) % k, ((i + 1) % 4) * k + j) for i in range(4) for j in range(k)], m))
    if handle: k = HANDLE; o += [bx(x1 - 0.036, x1 - 0.014, B + 0.42, B + 0.54, k * 0.018, k * 0.030, 'Dark', 0.003), tube([(x1 - 0.025, B + 0.48, k * 0.028), (x1 - 0.025, B + 0.48, k * 0.046), (x1 - 0.030, B + 0.39, k * 0.050)], 0.006, 'Dark', 6)]
    for y in (B + 0.12, T - 0.12): o.append(rod(-X, 0.004, 0.007, y - 0.035, y + 0.035, 'Dark', 6, 0.002))
    if not broken:
        y = B + (T - B) * 0.62; o += [front([(-X + w - 0.004, y - 0.013), (x1 - w + 0.004, y - 0.013), (x1 - w + 0.004, y + 0.013), (-X + w - 0.004, y + 0.013)], -0.014, 0.014, m, 1), box((0, (B + T) / 2, 0.002), (2 * X - 2 * w + 0.01, T - B - 2 * w + 0.01, 0.005), 'Glass')]
    return o


@part((0.65, 1.20, 0.13), (0.09, 0.2, 0.065))
def Sash(): return sash(False)


@part((0.65, 1.20, 0.13), (0.09, 0.2, 0.065))
def SashBroken(): return sash(True)


@part((0.65, 1.20, 0.13), (0.09, 0.2, 0.065))
def SashBlind(): return sash(False, False)


@part((0.65, 1.20, 0.13), (0.09, 0.2, 0.065))
def SashBlindBroken(): return sash(True, False)


def main():
    args = [a for a in sys.argv[sys.argv.index('--') + 1:] if a != 'essai']; path = os.path.join(atelier.OUT, 'Kit', 'kit.txt'); os.makedirs(os.path.dirname(path), exist_ok=True)
    kit = {}
    for n, (f, size, margin) in TODO.items():
        kit[n] = (*size, *margin)
        if args and n not in args: continue
        clean(); objs = f(); write_tiled('Kit/' + n, objs, ORDER)
        # Une image de contrôle par pièce.
        clean(); p = Piece('Kit/' + n, *f()); finish(p.o); lo = [min(v.co[i] for v in p.o.data.vertices) for i in range(3)]; hi = [max(v.co[i] for v in p.o.data.vertices) for i in range(3)]
        over = [round(max(-lo[i] - s / 2, hi[i] - s / 2), 3) for i, s in ((0, size[0]), (2, size[1]), (1, size[2]))]
        if max(over) > 0.03: print('   dépasse :', over)
        inside = n in ('Radiator', 'Curtain', 'Rod', 'Picture', 'Skirting')
        photo('Kit_' + n, baked=False, views=[dict(yaw=28 if inside else 208, pitch=16)], res=(800, 600), lens=60)
    open(path, 'w', newline='\n').write(''.join(f"{n} {' '.join(f'{v:g}' for v in k)}\n" for n, k in kit.items())); print(len(kit), 'pièces')


if __name__ == '__main__': main()
