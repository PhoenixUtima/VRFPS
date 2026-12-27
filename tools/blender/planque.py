"""La planque du menu, dans le repère de la scène (joueur en zéro, face à +z). Cotes de HideoutBuilder.cs : les pages du menu restent libres.
  bl.sh planque.py [Murs Metal Bois Decor] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from equip import ribbon, stitch
import stand
import poste

L, RT, BK, FR, HI = -2.7, 2.7, -2.3, 3.9, 2.9
BASE = dict(zoom=0.05, edge=0.003, round=0.002, ao=0.05, dust=(0.10, 0.085, 0.065))
ORDER = ['Slab', 'Brick', 'Wood', 'Bags', 'Metal', 'Black']
look('Slab', (0.33, 0.32, 0.30), 0.9); look('Brick', (0.26, 0.10, 0.065), 0.9); look('Wood', (0.24, 0.16, 0.09), 0.8); look('Bags', (0.30, 0.25, 0.16), 0.95); look('Metal', (0.10, 0.12, 0.09), 0.5, 0.4); look('Black', (0.03, 0.03, 0.03), 0.5)
look('vertarmee', (0.082, 0.096, 0.058), 0.52, 0.15, wear=0.85, worn=(0.20, 0.17, 0.13), grain=0.00025, scale=1300, spots=-0.10, var=0.18)
look('vertclair', (0.150, 0.170, 0.115), 0.55, 0.10, wear=0.7, worn=(0.16, 0.12, 0.08), grain=0.00020, scale=1500, spots=-0.10, var=0.16)
look('facade', (0.018, 0.019, 0.019), 0.52, 0.2, wear=0.45, worn=(0.10, 0.10, 0.10), grain=0.00012, scale=1700, var=0.14)
look('cable', (0.016, 0.016, 0.017), 0.62, wear=0.3, grain=0.0001, var=0.15)
look('blancmarque', (0.52, 0.51, 0.46), 0.6, wear=0.4, worn=(0.10, 0.11, 0.09), grain=0.0)
look('jaunemarque', (0.52, 0.34, 0.03), 0.6, wear=0.5, worn=(0.10, 0.11, 0.09), grain=0.0)
look('ampoule', (0.90, 0.72, 0.45), 0.20, wear=0.0, grain=0.0)
look('voyant', (0.55, 0.05, 0.02), 0.18, wear=0.0, grain=0.0)
look('voyantvert', (0.06, 0.45, 0.10), 0.18, wear=0.0, grain=0.0)
look('casque', (0.110, 0.110, 0.066), 0.85, cloth=1, wear=0.35, worn=(0.20, 0.19, 0.13), grain=0.00035, scale=1900, var=0.45)


def put(objs, at, rot):
    q, c = unity_rot(rot), Vector(at)
    for o in (objs if isinstance(objs, (list, tuple)) else [objs]): bend(o, lambda x, y, z: tuple(c + q @ Vector((x, y, z))))
    return objs


# ---------- Murs ----------

def broken(x0, x1, height, rng, place, seed):
    """Mur de briques au bord arraché : contour en marches de briques ; height(x) : hauteur voulue."""
    step, course = 0.115, 0.075
    pts, x, prev = [(x0, 0)], x0, None
    while x < x1 - 0.001:
        n = min(x1, x + step * rng.choice([1, 1, 2, 2, 3]))
        h = max(0.30, round((height((x + n) / 2) + rng.uniform(-0.07, 0.07)) / course) * course)
        pts += [(x, h), (n, h)]; x = n
    pts.append((x1, 0))
    clean_ = []
    for p in pts:
        if not clean_ or (abs(p[0] - clean_[-1][0]) + abs(p[1] - clean_[-1][1])) > 1e-6: clean_.append(p)
    w = place(clean_, -0.15, 0.15); bevel(w, 0.006, 1)
    o = [w]
    # briques descellées, sur la crête
    for i in range(1, len(clean_) - 2):
        a, b = clean_[i], clean_[i + 1]
        if a[1] == b[1] and b[0] - a[0] > 0.10 and a[1] < HI - 0.1 and rng.random() < 0.45:
            c = ((a[0] + b[0]) / 2, a[1] + 0.034, rng.uniform(-0.07, 0.07)); yaw = rng.uniform(-28, 28)
            o.append(('brique', c, yaw, rng.uniform(-3, 3)))
    return o


def brick(c, rot, rng, mat='Brick', k=1.0):
    b = box((0, 0, 0), (0.215 * k * rng.uniform(0.6, 1.0), 0.065 * k, 0.102 * k), mat)
    slice_z(b, 0.0, 0.03, axis='x')
    bend(b, lambda x, y, z: (x + 0.006 * mnoise.noise(Vector((x * 30, y * 30, c[0] * 9))), y + 0.004 * mnoise.noise(Vector((x * 30, z * 30, c[2] * 9))), z)); bevel(b, 0.005)
    return put(b, c, rot)


def chunk(c, s, rng, mat='Slab'):
    """Gravat : bloc aux faces cassées."""
    o = ball((0, 0, 0), 1.0, mat, 7); k = rng.uniform(0, 90)
    bend(o, lambda x, y, z: tuple(Vector((x * 1.25, y * 0.7, z)) * s * 0.62 * (0.82 + 0.50 * mnoise.cell(Vector((x * 1.4 + k, y * 1.4, z * 1.4))))))
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = 0.55; atelier.apply(o)
    return put(o, c, (rng.uniform(-25, 25), rng.uniform(0, 360), rng.uniform(-25, 25)))


def plaster(outline, place, rng, t=0.014):
    """Reste d'enduit au bord irrégulier."""
    pts = []
    for i in range(len(outline)):
        a, b = Vector(outline[i]), Vector(outline[(i + 1) % len(outline)]); n = max(2, int((b - a).length / 0.10))
        for k in range(n):
            p = a.lerp(b, k / n); d = 0.0 if (p.y < 0.02 or p.y > HI - 0.02) else 0.10
            pts.append((p.x + d * mnoise.noise(Vector((p.x * 5, p.y * 5, 3))) + rng.uniform(-0.012, 0.012) * (d > 0), p.y + d * mnoise.noise(Vector((p.x * 5, p.y * 5, 8)))))
    return bevel(place(pts, 0, t), 0.004)


def walls():
    ATELIER.update(BASE); rng = random.Random(11); o = []
    mid = (FR + BK) / 2
    fl = bx(-4.5, 4.5, -0.2, 0.0, BK - 0.1, FR + 1.3, 'Slab', 0); o.append(fl)
    o += [bx(L - 0.3, -2.05, 0, HI, BK - 0.3, BK, 'Brick', 0), bx(-1.05, RT + 0.3, 0, HI, BK - 0.3, BK, 'Brick', 0), bx(-2.05, -1.05, 2.08, HI, BK - 0.3, BK, 'Brick', 0)]  # ouverture vers le magasin (annexe.py)
    o.append(bx(L - 0.3, L, 0, HI, BK, FR, 'Brick', 0))
    sideways = lambda x0, x1: (lambda pts, a, b: side([(y, z) for z, y in pts], x0, x1, 'Brick', 1))
    R1 = lambda z: min(HI, HI - max(0, z - 0.9) * 0.55)
    # side() : contour (z, y) ; voir atelier
    def right(pts, a, b): return side(pts, RT, RT + 0.3, 'Brick', 1)
    loose = broken(BK, FR, R1, rng, right, 1); o.append(loose[0])
    for _, c, yaw, tilt in loose[1:]: o.append(brick((RT + 0.15 + c[2], c[1], c[0]), (tilt, 90 + yaw, tilt), rng))
    def H(x):
        g = abs(x - 0.35); return 0.62 if g < 1.45 else min(HI, 1.15 + (g - 1.45) * 1.9)
    def frontw(pts, a, b): return front(pts, FR - 0.15, FR + 0.15, 'Brick', 1)
    loose = broken(L, RT, H, rng, frontw, 2); o.append(loose[0])
    for _, c, yaw, tilt in loose[1:]: o.append(brick((c[0], c[1], FR + c[2]), (tilt, yaw, tilt), rng))
    # briques arrachées qui dépassent des bords verticaux de la brèche
    for i in range(26):
        x = rng.choice([-1, 1]) * rng.uniform(1.45, 2.4) + 0.35
        if L < x < RT and H(x) < HI: o.append(brick((x, H(x) + rng.uniform(-0.02, 0.06), FR + rng.uniform(-0.09, 0.09)), (rng.uniform(-12, 12), rng.uniform(-35, 35), rng.uniform(-14, 14)), rng))
    # enduit : restes sur le mur de gauche, le fond et la droite
    onleft = lambda pts, a, b: side(pts, L, L + 0.014, 'Slab', 1)
    onright = lambda pts, a, b: side(pts, RT - 0.014, RT, 'Slab', 1)
    onback = lambda pts, a, b: front(pts, BK, BK + 0.014, 'Slab', 1)
    o += [plaster([(BK, 1.15), (-0.9, 0.95), (0.2, 1.85), (1.5, 2.15), (2.0, 1.5), (2.9, 1.25), (3.5, 1.9), (3.0, HI), (BK, HI)], onleft, rng), plaster([(BK, 0.0), (-1.2, 0.0), (-1.5, 0.55), (BK, 0.7)], onleft, rng), plaster([(1.2, 0.0), (3.0, 0.0), (2.7, 0.45), (1.6, 0.6)], onleft, rng),
          plaster([(BK, 0.9), (-0.8, 0.7), (0.4, 1.3), (0.9, 2.2), (0.2, HI), (BK, HI)], onright, rng), plaster([(L, 1.9), (-1.8, 2.3), (0.1, 2.25), (0.3, HI), (L, HI)], onback, rng), plaster([(1.5, 0.3), (RT, 0.4), (RT, HI), (1.55, HI), (1.8, 1.6)], onback, rng), plaster([(L, 0), (-1.7, 0), (-1.9, 0.8), (L, 1.0)], onback, rng)]
    # plafond cassé
    edge = [(L - 0.3 + (RT - L + 0.6) * i / 34, 1.9 + 0.36 * mnoise.noise(Vector((i * 0.31, 2, 0))) + 0.13 * mnoise.noise(Vector((i * 1.1, 5, 0)))) for i in range(35)]
    c = top([(L - 0.3, BK - 0.3), *edge, (RT + 0.3, BK - 0.3)], HI, HI + 0.2, 'Slab', 1); o.append(bevel(c, 0.012))
    for i in range(1, 34, 2):  # treillis d'acier plié
        x, z = edge[i]; n = rng.uniform(0.25, 0.75); a, b = rng.uniform(-0.25, 0.25), rng.uniform(0.15, 0.95)
        o.append(tube([(x, HI + 0.09, z - 0.10), (x + a * n * 0.2, HI + 0.09 - 0.05 * b * n, z + n * 0.35), (x + a * n * 0.6, HI + 0.09 - 0.35 * b * n, z + n * 0.70), (x + a * n, HI + 0.09 - 0.85 * b * n, z + n * 0.95)], 0.0065, 'Metal', 6))
    for z in (1.55, 1.30): o.append(tube([(L, HI - 0.004, z), (0, HI - 0.012, z + 0.02), (RT, HI - 0.004, z)], 0.006, 'Metal', 5))
    for x in (-1.55, 1.35):
        b = bx(x - 0.08, x + 0.08, HI - 0.18, HI - 0.001, BK, FR, 'Wood', 0); slice_z(b, *[BK + (FR - BK) * i / 16 for i in range(1, 16)])
        bend(b, lambda px, y, z: (px + 0.006 * mnoise.noise(Vector((z * 2, y * 6, x))), y + 0.007 * mnoise.noise(Vector((z * 2, px * 9, 4))), z)); o.append(bevel(b, 0.010))
    for i in range(110):  # gravats
        s = rng.uniform(0.035, 0.17) if i % 7 else rng.uniform(0.18, 0.28)
        if i % 3 == 0: at = (rng.uniform(2.0, 2.68), s * 0.22, rng.uniform(1.7, 3.7))
        else: at = (rng.uniform(-2.5, 2.5), s * 0.22, 3.72 - abs(rng.gauss(0, 0.20)) if i % 2 else rng.uniform(4.05, 4.7))
        o.append(chunk(at, s, rng, 'Slab') if i % 2 else brick((at[0], 0.035 + s * 0.15, at[2]), (rng.uniform(-22, 22), rng.uniform(0, 180), rng.uniform(-14, 14)), rng))
    for i in range(140):  # miettes
        a = (rng.uniform(-2.6, 2.6), 0.006, rng.choice([rng.uniform(2.4, 3.72), rng.uniform(-2.2, 3.6)])); o.append(chunk(a, rng.uniform(0.012, 0.035), rng, rng.choice(['Slab', 'Brick'])))
    for row in range(4):
        for i in range(4 - row // 2):
            s = stand.sack(row * 7 + i, 'Bags')[:3]; at = (-2.35 + i * 0.5 + row % 2 * 0.25, 0.066 + row * 0.128, 3.40)
            o += put([q for q in s], at, (rng.uniform(-2, 2), rng.uniform(-6, 6), rng.uniform(-2, 2)))
    return o


# ---------- Bois : table, planche, caisses, porte ----------

def crate(at=(0, 0, 0)):
    """Caisse de matériel, posée au sol à at."""
    o = []; w, h, d = 1.05, 0.52, 0.58; rng = random.Random(int(at[0] * 100 + at[1] * 10))
    for s in (-1, 1):
        for i in range(3):
            y0 = 0.012 + i * (h - 0.03) / 3; o.append(bx(-w / 2, w / 2, y0, y0 + (h - 0.03) / 3 - 0.005, s * (d / 2 - 0.022) - 0.009, s * (d / 2 - 0.022) + 0.009, 'brut.x', 0.002, (0, 0, rng.uniform(-0.15, 0.15))))
            o.append(bx(s * (w / 2 - 0.02) - 0.009, s * (w / 2 - 0.02) + 0.009, y0, y0 + (h - 0.03) / 3 - 0.005, -d / 2 + 0.03, d / 2 - 0.03, 'brut.z', 0.002))
    for i in range(4): z0 = -d / 2 + i * d / 4; o.append(bx(-w / 2 - 0.004, w / 2 + 0.004, h - 0.020, h - 0.001 - 0.0015 * rng.random(), z0 + 0.002, z0 + d / 4 - 0.003, 'brut.x', 0.002))
    for s in (-1, 1):
        for e in (-1, 1):
            o.append(bx(s * 0.44 - 0.045, s * 0.44 + 0.045, 0.0, h - 0.022, e * (d / 2 - 0.004) - 0.010, e * (d / 2 - 0.004) + 0.010, 'brut.y', 0.003))
            for y in (0.06, 0.17, 0.23, 0.34, 0.40, 0.46): o.append(lathe([(0, 0), (0, 0.006), (e * 0.0018, 0.005), (e * 0.0024, 0)], (s * 0.44 + rng.uniform(-0.02, 0.02), y, e * (d / 2 + 0.006)), 'z', 7, 'rouille'))
        o.append(tube([(s * (w / 2 - 0.012), 0.36, -0.10), (s * (w / 2 + 0.018), 0.335, -0.095), (s * (w / 2 + 0.030), 0.27, -0.04), (s * (w / 2 + 0.030), 0.27, 0.04), (s * (w / 2 + 0.018), 0.335, 0.095), (s * (w / 2 - 0.012), 0.36, 0.10)], 0.009, 'ficelle', 7))
        o.append(bx(s * (w / 2 - 0.012) - 0.010, s * (w / 2 - 0.012) + 0.010, 0.33, 0.40, -0.14, 0.14, 'brut.z', 0.003))
    for e in (-1, 1): t = text('PHX · MATÉRIEL', (0, 0.30, 0), 0.052, 'blancmarque', 0.0008); put(t, (0, 0, e * (d / 2 - 0.0125)), (0, 0 if e > 0 else 180, 0)); o.append(t)
    return o


def pin(x, y, z=-0.0): return lathe([(z + 0.012, 0), (z + 0.012, 0.0035), (z + 0.004, 0.0035), (z + 0.002, 0.0105), (z - 0.003, 0.0112), (z - 0.006, 0.0085), (z - 0.0068, 0)], (x, y, 0), 'z', 16, 'laiton')


def table():
    o, rng = [], random.Random(4)
    for i in range(6): z0 = 0.355 + i * 0.1417; o.append(bx(-0.775 + rng.uniform(-0.006, 0.006), 0.775 + rng.uniform(-0.006, 0.006), 0.650, 0.695 - rng.uniform(0, 0.003), z0 + 0.0015, z0 + 0.1400, 'chene.x', 0.004, seg=2))
    for z in (0.42, 1.14): o.append(bx(-0.66, 0.66, 0.560, 0.650, z - 0.014, z + 0.014, 'chene.x', 0.003))
    for x in (-0.7, 0.7):
        o.append(bx(x - 0.014, x + 0.014, 0.560, 0.650, 0.46, 1.10, 'chene.z', 0.003)); o.append(bx(x - 0.016, x + 0.016, 0.14, 0.20, 0.46, 1.10, 'chene.z', 0.003))
        for z in (0.42, 1.14): o.append(bx(x - 0.04, x + 0.04, 0, 0.652, z - 0.04, z + 0.04, 'chene.y', 0.005))
    for x in (-0.36, 0.36): o.append(bx(x - 0.022, x + 0.022, 0.69, 1.12, 1.085, 1.115, 'brut.y', 0.003))
    o.append(bx(-0.45, 0.45, 0.86, 0.93, 1.112, 1.130, 'brut.x', 0.003))
    return o


def tray():
    """Le plateau penché, droit : posé ensuite à sa place."""
    b = [bx(-0.63 + i * 0.21, -0.42 + i * 0.21 - 0.0012, -0.42, 0.42, 0.010, 0.032, 'brut.y', 0.002) for i in range(6)] + [bx(-0.62, 0.62, y - 0.025, y + 0.025, 0.032, 0.050, 'brut.x', 0.003) for y in (-0.30, 0.30)]
    b += [pin(x, y) for x in (-0.52, 0.52) for y in (-0.36, 0.36)]
    return b


def sheet_():
    o = [bx(-0.66, 0.66, -0.43 + i * 0.172, -0.43 + (i + 1) * 0.172 - 0.0015, 0.020 + 0.0015 * (i % 2), 0.045, 'brut.x', 0.002) for i in range(5)] + [bx(s * 0.52 - 0.03, s * 0.52 + 0.03, -0.45, 0.45, 0.045, 0.085, 'brut.y', 0.003) for s in (-1, 1)]
    o += [pin(s * 0.585, u * 0.365, 0.005) for s in (-1, 1) for u in (-1, 1)]
    return o


# ---------- Métal : radio, tableau, liaison, écriteau, porte ----------

def screwz(x, y, z, r=0.006, mat='zinc'):
    h = lathe([(z + 0.003, 0), (z + 0.003, r), (z - 0.0008, r), (z - 0.0022, r * 0.75), (z - 0.0026, 0)], (x, y, 0), 'z', 14, mat)
    return cut(h, box((x, y, z - 0.0022), (r * 1.5, 0.0013, 0.0020), 'dark'))


def dial(x, y, z, r, mat='facade'):
    """Bouton moleté, avec son repère et sa graduation."""
    k = lathe([(z + 0.008, 0), (z + 0.008, r * 1.10), (z + 0.004, r * 1.12), (z + 0.002, r), (z - 0.018, r * 0.93), (z - 0.021, r * 0.82), (z - 0.021, 0)], (x, y, 0), 'z', 28, mat)
    for i in range(14): a = R(i * 360 / 14); cut(k, cyl((x + math.cos(a) * r * 1.03, y + math.sin(a) * r * 1.03, z - 0.012), r * 0.095, 0.022, 'z', 6, mat))
    a = R(35 + (x * 997) % 110); o = [k, rotate(box((x, y + r * 0.45, z - 0.0212), (0.0022, r * 0.75, 0.0008), 'blancmarque'), (x, y, 0), (0, 0, math.degrees(a) - 90))]
    for i in range(9):
        b = R(-30 + i * 30); o.append(rotate(box((x, y + r * 1.42, z + 0.0068), (0.0016, r * 0.22, 0.0010), 'blancmarque'), (x, y, 0), (0, 0, math.degrees(b) - 90)))
    return o


def zcase(w, h, z0, z1, cy, mat, r=0.03, b=0.006):
    o = front([(-w / 2, cy - h / 2, r), (w / 2, cy - h / 2, r), (w / 2, cy + h / 2, r), (-w / 2, cy + h / 2, r)], z0, z1, mat, 4); return bevel(o, b, 2)


def label(s, x, y, z, h, mat='blancmarque'):
    """Texte lu depuis −z."""
    t = text(s, (0, 0, 0), h, mat, 0.0008); bend(t, lambda a, b, c: (-a, b, -c)) ; return bend(t, lambda a, b, c: (a + x, b + y, c + z))


def radio_():
    o = []
    c = zcase(0.98, 0.86, 0.026, 0.322, -0.02, 'vertarmee', 0.035, 0.008)
    cut(c, front([(-0.400, -0.255, 0.010), (0.400, -0.255, 0.010), (0.400, 0.255, 0.010), (-0.400, 0.255, 0.010)], -0.01, 0.040, 'dark', 3))
    for s in (-1, 1):
        for i in range(9): cut(c, box((s * 0.492, -0.26 + i * 0.055, 0.20), (0.016, 0.022, 0.17), 'vertarmee'))
    o.append(c)
    f = front([(-0.397, -0.252, 0.010), (0.397, -0.252, 0.010), (0.397, 0.252, 0.010), (-0.397, 0.252, 0.010)], 0.014, 0.041, 'facade', 3)
    for x, y, w, h in poste.KEYS: x0, x1, y0, y1 = poste.place(x - 3, y - 3, w + 6, h + 6); cut(f, box(((x0 + x1) / 2, (y0 + y1) / 2, 0.011), (x1 - x0, y1 - y0, 0.022), 'dark'))      # logement de chaque touche
    for x, y, w, h, deep in poste.NICHES:             # creux des lampes et de l'afficheur, leur cadre moulé
        x0, x1, y0, y1 = poste.place(x, y, w, h); q = lambda d, r: [(x0 - d, y0 - d, r), (x1 + d, y0 - d, r), (x1 + d, y1 + d, r), (x0 - d, y1 + d, r)]
        hole = lambda: front(q(0, 0.004), 0.0, 0.014 + deep, 'dark', 3)
        cut(f, hole())
        if deep > 0.03: cut(c, hole())
        b = front(q(0.0065, 0.009), 0.0105, 0.020, 'facade', 4); cut(b, front(q(0, 0.004), 0.0, 0.05, 'facade', 3)); o.append(bevel(b, 0.0016, 2))
    o.append(bevel(f, 0.0012))
    rim = front([(-0.418, -0.273, 0.018), (0.418, -0.273, 0.018), (0.418, 0.273, 0.018), (-0.418, 0.273, 0.018)], 0.012, 0.030, 'facade', 3)
    cut(rim, front([(-0.399, -0.254, 0.010), (0.399, -0.254, 0.010), (0.399, 0.254, 0.010), (-0.399, 0.254, 0.010)], -0.02, 0.05, 'facade', 3)); o.append(bevel(rim, 0.002))
    for x in (-0.408, 0.408):
        for y in (-0.262, -0.09, 0.09, 0.262): o.append(screwz(x, y, 0.011, 0.0055))
    for s in (-1, 1):
        o.append(tube([(s * 0.452, -0.165, 0.030), (s * 0.452, -0.163, -0.030), (s * 0.452, -0.150, -0.045), (s * 0.452, 0.0, -0.047), (s * 0.452, 0.190, -0.045), (s * 0.452, 0.203, -0.030), (s * 0.452, 0.205, 0.030)], 0.0105, 'zinc', 10))
        for y in (-0.165, 0.205): o.append(lathe([(0.030, 0), (0.030, 0.021), (0.020, 0.021), (0.017, 0.015), (0.017, 0)], (s * 0.452, y, 0), 'z', 18, 'zinc'))
    for i in range(4): o += dial(-0.30 + i * 0.13, 0.33, 0.020, 0.026)
    for i, t in enumerate(('VOLUME', 'FRÉQ.', 'BANDE', 'SQUELCH')): o.append(label(t, -0.30 + i * 0.13, 0.283, 0.0255, 0.011))
    g = zcase(0.250, 0.105, 0.016, 0.040, 0.33, 'facade', 0.010, 0.002); bend(g, lambda x, y, z: (x + 0.285, y, z))
    for i in range(9): cut(g, front([(0.181 + i * 0.026 - 0.0065, 0.290, 0.006), (0.181 + i * 0.026 + 0.0065, 0.290, 0.006), (0.181 + i * 0.026 + 0.0065, 0.370, 0.006), (0.181 + i * 0.026 - 0.0065, 0.370, 0.006)], 0.0, 0.034, 'dark', 3))
    o.append(g); o += [screwz(0.285 + s * 0.117, 0.33 + u * 0.044, 0.015, 0.0045) for s in (-1, 1) for u in (-1, 1)]
    for i in range(6):
        x = -0.35 + i * 0.14; o.append(bevel(box((x, -0.36, 0.022), (0.086, 0.034, 0.016), 'facade'), 0.003, 2)); o.append(label(str(i + 1), x, -0.36, 0.0142, 0.016)); o.append(bevel(box((x, -0.325, 0.025), (0.016, 0.008, 0.006), 'voyantvert' if i == 2 else 'dark'), 0.0015))
    for x in (-0.36, -0.27):  # prises de combiné
        o.append(lathe([(0.030, 0), (0.030, 0.024), (0.016, 0.024), (0.016, 0.018), (0.004, 0.018), (0.004, 0.013), (0.020, 0.013), (0.020, 0)], (x, -0.415, 0), 'z', 20, 'zinc'))
    o.append(label('PHX · ÉMETTEUR-RÉCEPTEUR TR-7', 0.16, -0.415, 0.0255, 0.015))
    o += [bevel(box((s * 0.36, -0.462, z), (0.09, 0.028, 0.05), 'caoutchouc'), 0.006, 2) for s in (-1, 1) for z in (0.07, 0.27)]
    # antenne fouet, sa base isolée, un ressort
    a = [lathe([(0.0, 0), (0.0, 0.026), (0.012, 0.026), (0.018, 0.016), (0.050, 0.013), (0.055, 0.009), (0.055, 0)], (0, 0, 0), 'y', 18, 'ceramique'), lathe([(0.050, 0), (0.050, 0.0048), (1.05, 0.0022), (1.052, 0.0055), (1.062, 0.0055), (1.064, 0)], (0, 0, 0), 'y', 8, 'chrome')]
    a.append(tube([(0.0085 * math.cos(i * 0.9), 0.055 + i * 0.0011, 0.0085 * math.sin(i * 0.9)) for i in range(50)], 0.0014, 'zinc', 5)); o += put(a, (0.40, 0.408, 0.2), (8, 0, 0))
    # combiné posé dessus, son cordon
    h = [cushion(-0.115, 0.115, 0.012, 0.040, -0.020, 0.020, 'facade', 0.012, 0.002, 5), lathe([(0, 0), (0, 0.031), (0.016, 0.034), (0.030, 0.026), (0.036, 0)], (-0.100, 0.0, 0), 'y', 20, 'facade'), lathe([(0, 0), (0, 0.031), (0.016, 0.034), (0.030, 0.026), (0.036, 0)], (0.100, 0.0, 0), 'y', 20, 'facade')]
    o += put(h, (-0.12, 0.411, 0.17), (0, 14, 0))
    path = []
    for i in range(150):
        t = i / 149; cx = -0.225 - 0.25 * math.sin(t * math.pi * 0.62) - 0.05 * t; cy = 0.425 - 0.84 * t ** 1.2; cz = 0.15 - 0.17 * min(1, t * 2.2) - 0.02 * math.sin(t * math.pi)
        if t > 0.9: cx = cx + (-0.36 - cx) * (t - 0.9) * 10; cy = cy + (-0.415 - cy) * (t - 0.9) * 10; cz = cz + (0.005 - cz) * (t - 0.9) * 10
        a = i * 1.15; path.append((cx + 0.0085 * math.cos(a), cy, cz + 0.0085 * math.sin(a)))
    o.append(tube(path, 0.0028, 'cable', 5))
    return put(o, (1.38, 0.98, 0.62), (0, 65, 0))


def board_():
    o = []
    c = zcase(1.86, 1.22, 0.020, 0.130, 0, 'vertclair', 0.020, 0.006); cut(c, front([(-0.880, -0.560, 0.008), (0.880, -0.560, 0.008), (0.880, 0.560, 0.008), (-0.880, 0.560, 0.008)], -0.01, 0.034, 'dark', 2)); o.append(c)
    o.append(bevel(front([(-0.878, -0.558, 0.008), (0.878, -0.558, 0.008), (0.878, 0.558, 0.008), (-0.878, 0.558, 0.008)], 0.0125, 0.030, 'facade', 2), 0.002))
    for s in (-1, 1):
        for u in (-1, 1): o.append(screwz(s * 0.905, u * 0.585, 0.019, 0.0095))
        o.append(tube([(s * 0.905, -0.45, 0.012), (s * 0.905, 0.45, 0.012)], 0.0065, 'zinc', 10)) if s < 0 else None
    for y in (-0.36, 0.0, 0.36): o.append(lathe([(y - 0.05, 0), (y - 0.05, 0.0105), (y + 0.05, 0.0105), (y + 0.05, 0)], (-0.905, 0, 0.012), 'y', 14, 'vertclair'))
    o += [bevel(box((0.905, 0.02, 0.012), (0.026, 0.11, 0.016), 'zinc'), 0.004, 2), bevel(box((0.905, 0.045, -0.006), (0.016, 0.070, 0.022), 'facade'), 0.005, 2)]
    # goulottes et câbles jusqu'au plafond
    for i, x in enumerate((-0.62, -0.47, 0.50)):
        r = (0.024, 0.016, 0.024)[i]; m = ('zinc', 'cable', 'zinc')[i]
        o.append(tube([(x, 0.600, 0.074), (x, 0.80, 0.074), (x + 0.004, 1.10, 0.076), (x, 1.42, 0.074)], r, m, 14))
        o.append(lathe([(0.606, 0), (0.606, r * 1.45), (0.632, r * 1.45), (0.638, r * 1.15), (0.650, r * 1.10), (0.650, 0)], (x, 0, 0.074), 'y', 18, 'zinc'))
        for y in (0.86, 1.22): o += [bevel(box((x, y, 0.074 - 0.002), (r * 2.5, 0.022, r * 2.12), 'zinc'), 0.004), *[screwz(x + s * r * 1.65, y, 0.107, 0.005) for s in (-1, 1)], box((x, y, 0.112), (r * 4.3, 0.020, 0.004), 'zinc')]
    o.append(tube([(0.72, 0.60, 0.09), (0.75, 0.75, 0.085), (0.70, 0.92, 0.095), (0.78, 1.12, 0.10), (0.76, 1.42, 0.09)], 0.009, 'cable', 8))
    # petite plaque de danger, sous le coffret
    tri = front([(-0.055, -0.045, 0.010), (0.055, -0.045, 0.010), (0, 0.050, 0.010)], 0.118, 0.121, 'jaunemarque', 4); bolt = front([(0.006, 0.026), (-0.014, -0.006), (-0.002, -0.006), (-0.008, -0.032), (0.014, 0.004), (0.002, 0.004)], 0.1165, 0.119, 'facade', 1)
    o += [bend(q, lambda x, y, z: (x - 0.70, y - 0.69, z)) for q in (tri, bolt)]
    return put(o, (L + 0.12, 1.5, 0.7), (0, -90, 0))


def terminal_():
    o = []
    c = zcase(1.02, 0.78, 0.030, 0.250, -0.04, 'vertarmee', 0.030, 0.007); cut(c, front([(-0.445, -0.285, 0.008), (0.445, -0.285, 0.008), (0.445, 0.285, 0.008), (-0.445, 0.285, 0.008)], -0.01, 0.045, 'dark', 2)); o.append(c)
    o.append(bevel(front([(-0.443, -0.283, 0.008), (0.443, -0.283, 0.008), (0.443, 0.283, 0.008), (-0.443, 0.283, 0.008)], 0.0095, 0.030, 'facade', 2), 0.0015))
    hood = front([(-0.470, 0.288), (0.470, 0.288), (0.470, 0.304, 0.006), (-0.470, 0.304, 0.006)], -0.055, 0.036, 'vertarmee', 3); o.append(bevel(hood, 0.004))
    for i in range(12):
        x = -0.36 + i * 0.045; k = bevel(box((x, -0.36, 0.022), (0.033, 0.033, 0.018), 'facade'), 0.004, 2); o.append(k); o.append(label('1234567890#*'[i], x, -0.36, 0.0132, 0.014))
    for x in (0.30, 0.38): o += dial(x, -0.36, 0.022, 0.021)
    o.append(label('LIAISON', -0.36, -0.402, 0.0295, 0.012)); o.append(bevel(box((0.45, -0.345, 0.026), (0.012, 0.012, 0.012), 'voyantvert'), 0.003)); o.append(bevel(box((0.45, -0.375, 0.026), (0.012, 0.012, 0.012), 'voyant'), 0.003))
    o += [screwz(s * 0.485, y, 0.029, 0.008) for s in (-1, 1) for y in (-0.40, -0.04, 0.32)]
    for x, r in ((-0.3, 0.015), (-0.2, 0.011), (0.34, 0.015)):
        o.append(tube([(x, 0.33, 0.16), (x + 0.01, 0.55, 0.165), (x - 0.012, 0.85, 0.19), (x, 1.12, 0.20), (x + 0.004, 1.40, 0.20)], r, 'cable', 10)); o.append(lathe([(0.348, 0), (0.348, r * 1.9), (0.366, r * 1.9), (0.374, r * 1.4), (0.390, r * 1.3), (0.390, 0)], (x, 0, 0.16), 'y', 16, 'zinc'))
    for x in (-0.40, 0.40): o.append(bx(x - 0.03, x + 0.03, -0.47, -0.40, 0.05, 0.25, 'zinc', 0.004))
    return put(o, (-0.36, 1.5, BK + 0.25), (0, 180, 0))  # entre la porte du magasin et celle de sortie


def door_():
    o = []
    for x in (0.36, 1.44): o.append(bx(x - 0.045, x + 0.045, 0, 2.13, BK, BK + 0.085, 'rouille', 0.004))
    o.append(bx(0.315, 1.485, 2.04, 2.13, BK, BK + 0.085, 'rouille', 0.004))
    leaf_ = bx(0.41, 1.39, 0.012, 2.035, BK + 0.010, BK + 0.058, 'vertclair', 0.005); o.append(leaf_)
    for y0, y1 in ((0.10, 0.60), (0.72, 1.12), (1.72, 1.95)):
        o.append(bevel(bx(0.50, 1.30, y0, y1, BK + 0.052, BK + 0.066, 'vertclair', 0), 0.010, 2))
    for y in (0.66, 1.18, 1.66): o.append(bevel(bx(0.43, 1.37, y - 0.022, y + 0.022, BK + 0.056, BK + 0.078, 'vertclair', 0), 0.004))
    for i in range(10):
        for x in (0.440, 1.360): o.append(lathe([(0, 0), (0, 0.009), (0.003, 0.0075), (0.0048, 0.004), (0.0052, 0)], (x, 0.10 + i * 0.205, BK + 0.058), 'z', 8, 'vertclair'))
    for y in (0.25, 1.05, 1.85): o.append(lathe([(y - 0.06, 0), (y - 0.06, 0.013), (y + 0.06, 0.013), (y + 0.06, 0)], (0.405, 0, BK + 0.075), 'y', 12, 'zinc'))
    o += [bevel(bx(1.225, 1.315, 0.93, 1.13, BK + 0.058, BK + 0.070, 'zinc', 0), 0.003), tube([(1.27, 1.02, BK + 0.066), (1.27, 1.02, BK + 0.108), (1.262, 1.02, BK + 0.115), (1.16, 1.012, BK + 0.116)], 0.0095, 'zinc', 10), lathe([(0, 0), (0, 0.009), (0.004, 0.008), (0.004, 0)], (1.27, 0.965, BK + 0.070), 'z', 12, 'dark')]
    o += [bevel(bx(1.20, 1.46, 1.345 - 0.42, 1.36 - 0.42, BK + 0.07, BK + 0.075, 'zinc', 0), 0.001)] if False else []
    return o


def sign_():
    c = zcase(0.70, 0.40, 0.012, 0.038, -0.01, 'facade', 0.012, 0.003); o = [c]
    o += [screwz(s * 0.33, -0.01 + u * 0.18, 0.011, 0.007) for s in (-1, 1) for u in (-1, 1)]
    return put(o, (0.9, 1.42, BK + 0.13), (0, 180, 0))


# ---------- Petit décor ----------

def lamp(at, to, bulb=True):
    """Abat-jour d'atelier au bout de son fil, tourné vers ce qu'il éclaire."""
    d = (Vector(to) - Vector(at)).normalized(); f = Vector((0, 0, -1)) if abs(d.y) > 0.98 else Vector((0, 1, 0))
    o = [lathe([(-0.115, 0), (-0.115, 0.020), (-0.060, 0.024), (-0.050, 0.030), (-0.030, 0.045), (0.020, 0.105), (0.045, 0.150), (0.050, 0.156), (0.053, 0.155), (0.047, 0.147), (0.022, 0.101), (-0.026, 0.040), (-0.040, 0.020), (-0.040, 0)], (0, 0, 0), 'z', 32, 'vertarmee'), ball((0, 0, -0.002), 0.028, 'ampoule', 14)]
    z = d; x = f.cross(z).normalized(); y = z.cross(x)
    for q in o: bend(q, lambda a, b, c: tuple(Vector(at) + x * a + y * b + z * c))
    e = Vector(at) - d * 0.112; o.append(tube([tuple(e), tuple(e - d * 0.05 + Vector((0, 0.02, 0))), (e.x - d.x * 0.08, min(HI - 0.02, e.y + 0.11), e.z - d.z * 0.08), (e.x - d.x * 0.09, HI, e.z - d.z * 0.09)], 0.0045, 'cable', 7))
    o.append(lathe([(HI - 0.022, 0), (HI - 0.022, 0.018), (HI - 0.004, 0.040), (HI, 0.040), (HI, 0)], (e.x - d.x * 0.09, 0, e.z - d.z * 0.09), 'y', 16, 'facade'))
    return o


def helmet_(at, rot):
    o = []
    n, m = 40, 14; v, f = [], []
    def rim(a):
        fr = math.sin(a)
        if fr > 0: t = min(1, max(0, (fr - 0.25) / 0.45)); t = t * t * (3 - 2 * t); return -0.045 + 0.067 * t
        return -0.045 + 0.030 * fr
    def shell(a, t, g=0):
        r = rim(a); th = t * math.pi / 2; lev = 0.142 + (r - 0.142) * (1 - math.cos(th)); k = math.sin(min(th * 1.18, math.pi / 2)) ** 0.86; fl = 0.006 * t ** 6
        w = 0.0009 * mnoise.noise(Vector((math.cos(a) * 9, t * 9, math.sin(a) * 9)))
        return ((0.112 + g + fl + w) * k * math.cos(a), lev + g * math.cos(th), -0.072 + (0.134 + g + fl + w) * k * math.sin(a))
    for g, order in ((0, 1), (-0.008, -1)):
        b = len(v)
        for i in range(m + 1):
            for k in range(n): v.append(shell(2 * math.pi * k / n, max(0.02, i / m), g))
        for i in range(m):
            for k in range(n): f.append((b + i * n + k, b + i * n + (k + 1) % n, b + (i + 1) * n + (k + 1) % n, b + (i + 1) * n + k)[::order])
        f.append(tuple(range(b, b + n)))
    for k in range(n): f.append((m * n + k, m * n + (k + 1) % n, (m + 1) * n + m * n + (k + 1) % n, (m + 1) * n + m * n + k))
    me = bpy.data.meshes.new('casque'); me.from_pydata([B(p) for p in v], [], f); h = bpy.data.objects.new('casque', me); bpy.context.scene.collection.objects.link(h); me.materials.append(atelier.material('casque')); h['mat'] = 'casque'
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); o.append(h)
    o.append(tube([shell(2 * math.pi * k / 40, 1.0, -0.004) for k in range(40)], 0.0048, 'caoutchouc', 7, True))
    o.append(tube([shell(2 * math.pi * k / 40, 0.80, 0.0035) for k in range(40)], 0.0030, 'caoutchouc', 5, True))  # élastique du couvre-casque
    o += [bevel(box((0, 0.070, 0.060), (0.040, 0.044, 0.010), 'facade', (-17, 0, 0)), 0.003, 2), bevel(box((0, 0.080, 0.066), (0.024, 0.016, 0.010), 'facade', (-17, 0, 0)), 0.002)]
    for s in (-1, 1):
        o.append(bevel(box((s * 0.1160, 0.012, -0.075), (0.009, 0.018, 0.115), 'facade', (4, 0, 0)), 0.003, 2))
        for z in (-0.12, -0.075, -0.03): o.append(lathe([(s * 0.119, 0), (s * 0.119, 0.004), (s * 0.1225, 0.0035), (s * 0.1225, 0)], (0, 0.012 - (z + 0.075) * 0.07, z), 'x', 10, 'zinc'))
        o.append(ribbon([(s * 0.092, -0.030, -0.045), (s * 0.098, -0.058, -0.030), (s * 0.110, -0.078, 0.005), (s * 0.105, -0.080, 0.060), (s * 0.05, -0.079, 0.092)], 0.015, 0.0022, 'velcro' if False else 'tissu.anthracite', (0, 0.3, 1)))
    return put(o, at, rot)


def props():
    rng = random.Random(8); o = []
    for at, to in (((0.05, 2.45, 0.62), (0, 0.9, 0.75)), ((0.75, 2.5, 1.55), (1.6, 1.2, 2.95)), ((0.2, 2.4, -0.1), (1.4, 1.1, 0.6)), ((-1.2, 2.5, 0.2), (L, 1.4, 0.7)), ((-1.45, 2.55, 2.2), (L, 1.5, 2.42)), ((0, 2.5, -0.9), (0, 1.35, BK))):
        d = (Vector(to) - Vector(at)).normalized(); o += lamp(tuple(Vector(at) - d * 0.045), to)
    # fil d'une lampe à l'autre, sous le plafond
    o.append(tube([(L + 0.02, HI - 0.05, 0.5), (-1.25, HI - 0.012, 0.18), (-0.5, HI - 0.05, 0.4), (0.06, HI - 0.012, 0.64), (0.5, HI - 0.045, 1.1), (0.72, HI - 0.012, 1.5)], 0.0045, 'cable', 6))
    # jerrican, seau, caisses de munitions, boîtes et gourde
    def ammo(at, yaw):
        q = [bevel(box((0, 0.088, 0), (0.095, 0.172, 0.280), 'vertarmee'), 0.004, 2), bevel(box((0, 0.180, 0), (0.104, 0.016, 0.292), 'vertarmee'), 0.004, 2), tube([(0, 0.190, -0.055), (0, 0.208, -0.050), (0, 0.210, 0.050), (0, 0.190, 0.055)], 0.0045, 'zinc', 7), bevel(box((0, 0.150, 0.148), (0.040, 0.070, 0.008), 'zinc'), 0.002)]
        for s in (-1, 1): t = text('5,56 · 840', (0, 0, 0), 0.026, 'jaunemarque', 0.0006); put(t, (s * 0.0478, 0.10, 0), (0, 90 * s, 0)); q.append(t)
        return put(q, at, (0, yaw, 0))
    o += ammo((-2.22, 0, 1.52), 72) + ammo((-2.05, 0, 1.36), 100) + ammo((-2.15, 0.189, 1.45), 80)
    can = [bevel(front([(-0.17, 0, 0.03), (0.17, 0, 0.03), (0.17, 0.42, 0.05), (0.10, 0.47, 0.02), (-0.17, 0.47, 0.03)], -0.082, 0.082, 'vertarmee', 4), 0.018, 3)]
    for s in (-1, 1): can += [tube([(-0.12, 0.07, s * 0.0835), (0.12, 0.36, s * 0.0835)], 0.010, 'vertarmee', 6), tube([(0.12, 0.07, s * 0.0835), (-0.12, 0.36, s * 0.0835)], 0.010, 'vertarmee', 6)]
    can += [tube([(-0.09, 0.460, z), (-0.08, 0.505, z), (0.03, 0.505, z), (0.05, 0.462, z)], 0.008, 'vertarmee', 7) for z in (-0.05, 0, 0.05)] + [rotate(lathe([(0.45, 0), (0.45, 0.034), (0.482, 0.034), (0.486, 0.028), (0.500, 0.028), (0.500, 0)], (0.135, 0, 0), 'y', 18, 'zinc'), (0.135, 0.45, 0), (0, 0, -24))]
    o += put(can, (2.36, 0, 0.52), (0, 62, 0))
    # sur la table : quart, crayons, boussole, chargeur vide
    o += put([lathe([(0, 0), (0, 0.036), (0.004, 0.040), (0.078, 0.042), (0.082, 0.0435), (0.080, 0.040), (0.006, 0.037), (0.006, 0)], (0, 0, 0), 'y', 26, 'email'), tube([(0.041, 0.066, 0), (0.066, 0.064, 0), (0.070, 0.040, 0), (0.060, 0.020, 0), (0.040, 0.018, 0)], 0.0038, 'email', 8), cyl((0, 0.058, 0), 0.0385, 0.002, 'y', 20, 'dark')], (0.70, 0.695, 0.50), (0, 40, 0))
    for i, (x, z, a) in enumerate(((-0.70, 0.47, 18), (-0.68, 0.50, 32))): o += put([lathe([(-0.085, 0), (-0.085, 0.0036), (0.070, 0.0036), (0.086, 0.0006), (0.086, 0)], (0, 0.0036, 0), 'z', 6, ['laque.rouge', 'laque.jaune'][i])], (x, 0.695, z), (0, a, 0))
    o += put([lathe([(0, 0), (0, 0.030), (0.010, 0.031), (0.012, 0.028), (0.010, 0.026), (0.008, 0)], (0, 0, 0), 'y', 28, 'laiton'), bx(-0.0012, 0.0012, 0.009, 0.0098, -0.020, 0.020, 'voyant', 0), rotate(lathe([(0, 0), (0, 0.030), (0.006, 0.031), (0.007, 0)], (0, 0.004, 0.062), 'y', 28, 'laiton'), (0, 0.004, 0.031), (-68, 0, 0))], (-0.71, 0.695, 1.06), (0, 30, 0))
    # papiers au sol, bouteille, douilles
    for i in range(9):
        p = bx(-0.105, 0.105, 0, 0.0008, -0.148, 0.148, 'papier', 0); slice_z(p, *[-0.105 + 0.035 * k for k in range(1, 6)], axis='x'); k = rng.uniform(0, 9)
        bend(p, lambda x, y, z: (x, y + 0.004 + 0.010 * max(0, mnoise.noise(Vector((x * 12, z * 9, k)))), z)); o.append(put(p, (rng.uniform(-1.8, 1.8), 0.001 + i * 0.0004, rng.uniform(1.5, 3.2)), (0, rng.uniform(0, 360), 0)))
    for i in range(26):
        s = lathe([(0, 0), (0, 0.0048), (0.001, 0.0048), (0.036, 0.0045), (0.040, 0.0032), (0.0447, 0.0032), (0.0447, 0)], (0, 0.0048, -0.022), 'z', 8, 'laiton'); o.append(put(s, (rng.gauss(1.45, 0.28), 0, rng.gauss(2.55, 0.25)), (0, rng.uniform(0, 360), 0)))
    b = lathe([(0, 0), (0, 0.034), (0.004, 0.037), (0.165, 0.037), (0.190, 0.030), (0.215, 0.0145), (0.275, 0.0135), (0.278, 0.0155), (0.290, 0.0155), (0.290, 0)], (0, 0, 0), 'y', 24, 'laque.vert'); o.append(put(b, (-1.62, 0, 2.95), (0, 0, 0)))
    b = lathe([(0, 0), (0, 0.034), (0.004, 0.037), (0.165, 0.037), (0.190, 0.030), (0.215, 0.0145), (0.275, 0.0135), (0.278, 0.0155), (0.290, 0.0155), (0.290, 0)], (0, 0, 0), 'y', 24, 'laque.vert'); o.append(put(b, (-1.45, 0.037, 3.02), (90, 50, 0)))
    return o


def main():
    args = sys.argv[sys.argv.index('--') + 1:]; trial = 'essai' in args; todo = [a for a in args if a != 'essai'] or ['Murs', 'Metal', 'Bois', 'Decor']
    eye = dict(lens=24, at=(0, 1.35, 3.0), dist=3.1)
    if 'Murs' in todo:
        clean(); ATELIER.update(BASE); o = walls(); write_tiled('Range/MenuRuin', o, ORDER); Piece('Range/MenuRuin', o[0]); photo('Planque_Murs', baked=False, views=[dict(yaw=180, pitch=3, **eye), dict(yaw=135, pitch=12, lens=20, at=(1, 1.2, 1), dist=3.2)], res=(1200, 800))
    if 'Metal' in todo:
        clean(); ATELIER.update(BASE); ATELIER.update(zoom=0.12, edge=0.0022, ao=0.04)
        Piece('Range/MenuRadio', *radio_()); Piece('Range/MenuBoard', *board_()); Piece('Range/MenuTerminal', *terminal_()); Piece('Range/MenuDoorSign', *sign_()); Piece('Range/MenuDoor', *door_())
        make('Planque_Metal', 4096, bake_it=not trial, views=[dict(yaw=245, pitch=8, at=(1.38, 1.0, 0.62), dist=1.5, lens=35), dict(yaw=90, pitch=5, at=(L + 0.1, 1.6, 0.7), dist=2.4, lens=35), dict(yaw=0, pitch=3, at=(0, 1.4, BK), dist=2.8, lens=32)], res=(1200, 900))
    if 'Bois' in todo:
        clean(); ATELIER.update(BASE)
        Piece('Range/MenuTable', *table()); Piece('Range/MenuTray', *tray(), at=(0, 1.2, 0.74), repeat=[((0, 0.93, 0.74), (58, 0, 0))]); Piece('Range/MenuSheet', *sheet_(), at=(0, 2.2, 0.9), repeat=[((L + 0.10, 1.55, 2.42), (0, -90, 0))])
        Piece('Range/MenuCrates', *crate(), at=(1.6, 0, 1.2), repeat=[((2.2, 0, 1.55), (0, 82, 0)), ((2.22, 0.52, 1.55), (0, 88, 0)), ((-2.2, 0, 2.35), (0, 96, 0)), ((1.62, 0, 0.62), (0, 65, 0))])
        make('Planque_Bois', 2048, bake_it=not trial, views=[dict(yaw=180, pitch=35, at=(0, 0.8, 0.8), dist=1.8, lens=35), dict(yaw=200, pitch=15, at=(1.0, 1.0, 1.0), dist=3.4, lens=35)], res=(1200, 900))
    if 'Decor' in todo:
        clean(); ATELIER.update(BASE); ATELIER.update(zoom=0.3, edge=0.0015, ao=0.02)
        Piece('Range/MenuProps', *props()); Piece('Range/MenuHelmet', *helmet_((-2.18, 0.605, 2.55), (0, 120, 0)))
        make('Planque_Decor', 2048, bake_it=not trial, views=[dict(yaw=60, pitch=20, at=(-2.18, 0.6, 2.5), dist=0.9, lens=50), dict(yaw=50, pitch=22, at=(-2.1, 0.15, 1.45), dist=1.0, lens=40), dict(yaw=170, pitch=15, at=(0.05, 2.4, 0.7), dist=1.3, lens=40), dict(yaw=190, pitch=40, at=(0, 0.72, 0.8), dist=1.4, lens=40)], res=(1200, 900))


if __name__ == '__main__': main()
