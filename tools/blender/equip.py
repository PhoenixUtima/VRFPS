"""Équipement porté et munitions : plastron, radio, poche, cartouchière, sac d'inventaire, cartouches. Cotes de WeaponPrefabBuilder.cs, ChestLayout.cs, RoundMeshes.cs.
  bl.sh equip.py [Plastron Sac Munitions] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

FINE = dict(zoom=1.0, edge=0.0012, round=0.0007, ao=0.014, dust=(0.040, 0.034, 0.025))
look('cordura', (0.078, 0.084, 0.060), 0.92, cloth=1, wear=0.22, worn=(0.16, 0.165, 0.13), grain=0.00034, scale=2400, var=0.20)
look('sangle', (0.060, 0.066, 0.046), 0.88, cloth=1, wear=0.35, worn=(0.15, 0.155, 0.12), grain=0.00030, scale=2900, var=0.16)
look('biais', (0.046, 0.050, 0.036), 0.90, cloth=1, wear=0.45, worn=(0.14, 0.14, 0.11), grain=0.00026, scale=2600, var=0.16)
look('fil', (0.135, 0.140, 0.105), 0.85, cloth=1, wear=0.0, grain=0.0002, scale=5000)
look('velours', (0.036, 0.040, 0.029), 0.98, wear=0.15, grain=0.0009, scale=2600, var=0.18)
look('kydex', (0.020, 0.021, 0.020), 0.55, wear=0.55, worn=(0.075, 0.075, 0.070), grain=0.00018, scale=1500, var=0.12)
look('toilesac', (0.100, 0.098, 0.062), 0.94, cloth=1, wear=0.25, worn=(0.20, 0.19, 0.14), grain=0.00042, scale=1900, var=0.24)
look('doublure', (0.150, 0.142, 0.100), 0.94, cloth=1, wear=0.15, worn=(0.24, 0.22, 0.17), grain=0.00036, scale=2100, var=0.20)
look('filclair', (0.42, 0.39, 0.27), 0.85, cloth=1, wear=0.0, grain=0.0002, scale=5000)
look('cuir', (0.150, 0.075, 0.034), 0.55, wear=0.65, worn=(0.30, 0.18, 0.09), grain=0.00035, scale=1300, var=0.32)
look('cuirfonce', (0.085, 0.042, 0.020), 0.58, wear=0.65, worn=(0.24, 0.14, 0.07), grain=0.00035, scale=1300, var=0.28)
look('douille', (0.60, 0.395, 0.150), 0.27, 1.0, wear=0.25, worn=(0.74, 0.54, 0.26), grain=0.000006, scale=2600, var=0.30, scratch=0.5)
look('cuivre', (0.52, 0.235, 0.115), 0.30, 1.0, wear=0.2, worn=(0.70, 0.40, 0.24), grain=0.00002, var=0.26, scratch=0.3)
look('amorce', (0.62, 0.56, 0.44), 0.32, 1.0, wear=0.0, grain=0.00001, var=0.12)
look('vernis', (0.17, 0.020, 0.030), 0.30, wear=0.0, grain=0.0, var=0.1)
look('tubechasse', (0.36, 0.018, 0.013), 0.36, wear=0.25, worn=(0.50, 0.08, 0.06), grain=0.000008, var=0.10)
look('imprime', (0.60, 0.57, 0.48), 0.45, wear=0.4, worn=(0.40, 0.03, 0.02), grain=0.0, var=0.06)
look('ecranvert', (0.050, 0.075, 0.040), 0.12, wear=0.0, grain=0.0, var=0.05)


def ribbon(path, w, t, mat, side_=(1, 0, 0)):
    """Sangle plate qui suit un tracé ; side_ : sens de la largeur."""
    s = Vector(side_).normalized(); v, f = [], []
    P = [Vector(p) for p in path]
    for i, p in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); n = d.cross(s).normalized()
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)): v.append(tuple(p + s * (a * w / 2) + n * (b * t / 2)))
    k = len(P)
    f = [(i * 4 + j, i * 4 + (j + 1) % 4, i * 4 + 4 + (j + 1) % 4, i * 4 + 4 + j) for i in range(k - 1) for j in range(4)] + [(3, 2, 1, 0), tuple(range(k * 4 - 4, k * 4))]
    return bevel(atelier._obj('sangle', v, f, mat), min(t * 0.3, 0.0006), 1, 60)


def webbing(x0, x1, y, z, h, tacks, mat='sangle', puff=0.0013, t=0.0016):
    """Rangée de sangle cousue : un peu bombée entre deux points d'arrêt."""
    xs = sorted(tacks); pts = []
    ends = [x0] + xs + [x1]
    for a, b in zip(ends, ends[1:]):
        for i in range(4):
            k = i / 4; pts.append((a + (b - a) * k, y, z + puff * math.sin(math.pi * k)))
    pts.append((x1, y, z))
    o = [ribbon(pts, h, t, mat, (0, 1, 0))]
    for x in xs: o.append(box((x, y, z + t / 2 + 0.0002), (0.0020, h * 0.86, 0.0007), 'fil'))
    return o


def stitch(pts, r=0.00045, mat='fil', closed=False): return tube(pts, r, mat, 3, closed)


def buckle(x, y, z, w=0.044):
    """Boucle à dégrafage rapide."""
    a = bevel(box((x, y, z), (w, 0.024, 0.0095), 'plastique'), 0.0022, 2)
    cut(a, box((x, y + 0.0060, z + 0.004), (w * 0.52, 0.0070, 0.006), 'dark'))
    return [a, bevel(box((x, y - 0.002, z + 0.0050), (w * 0.34, 0.012, 0.0028), 'plastique'), 0.0009), *[bevel(box((x + s * w * 0.47, y + 0.001, z), (0.0045, 0.011, 0.0070), 'plastique'), 0.0014) for s in (-1, 1)], bevel(box((x, y - 0.0125, z), (w * 0.86, 0.0045, 0.0060), 'plastique'), 0.0014)]


def plate():
    w, h, d = 0.30, 0.22, 0.020
    out = [(-w / 2, -h / 2, 0.016), (w / 2, -h / 2, 0.016), (w / 2, h / 2 - 0.030, 0.010), (w / 2 - 0.028, h / 2, 0.012), (-w / 2 + 0.028, h / 2, 0.012), (-w / 2, h / 2 - 0.030, 0.010)]
    p = front(out, -d / 2, d / 2 - 0.0036, 'cordura', 4); bevel(p, 0.0050, 3)
    slice_z(p, *[-w / 2 + w * i / 14 for i in range(1, 14)], axis='x'); slice_z(p, *[-h / 2 + h * i / 10 for i in range(1, 10)], axis='y')
    bend(p, lambda x, y, z: (x, y, z + (0.0011 * mnoise.noise(Vector((x * 26, y * 26, 1))) - 0.0004 if z > 0 else 0)))
    ring = fillet([(x * 0.985, y * 0.980, r) for x, y, r in out], 4)
    o = [p, tube([(q.x, q.y, d / 2 - 0.0055) for q in ring], 0.0036, 'biais', 7, True)]
    ring2 = fillet([(x * 0.945, y * 0.925, r) for x, y, r in out], 4); o.append(stitch([(q.x, q.y, d / 2 - 0.0034) for q in ring2], closed=True))
    for row in range(4):
        y = 0.062 - row * 0.044; o += webbing(-w / 2 + 0.010, w / 2 - 0.010, y, d / 2 - 0.0026, 0.025, [-0.133 + i * 0.038 for i in range(8)])
    o.append(bevel(box((0, 0.0905, d / 2 - 0.0026), (0.120, 0.022, 0.0022), 'velours'), 0.0005))
    o.append(bevel(box((0, 0.0905, d / 2 - 0.0010), (0.082, 0.0185, 0.0016), 'cordura'), 0.0005)); o.append(text('PHX', (0, 0.0905, d / 2 - 0.0001), 0.0125, 'fil', 0.0006))
    o.append(stitch([(x, y, d / 2 - 0.0002) for x, y in ((-0.0395, 0.0825), (0.0395, 0.0825), (0.0395, 0.0985), (-0.0395, 0.0985))], closed=True))
    for x in (-0.10, 0.10):
        o.append(ribbon([(x, 0.085, 0.0070), (x, 0.100, 0.0085), (x, 0.112, 0.0060)], 0.030, 0.0026, 'sangle'))
        o += buckle(x, 0.118, 0.0015)
        o.append(ribbon([(x, 0.124, 0.0040), (x, 0.136, 0.0035), (x, 0.152, -0.0010), (x, 0.175, -0.0100)], 0.034, 0.0050, 'sangle'))
        o.append(ribbon([(x, 0.132, 0.0072), (x, 0.112, 0.0108), (x + 0.001, 0.085, 0.0120), (x + 0.002, 0.066, 0.0128)], 0.024, 0.0016, 'sangle'))
    Piece('Ammo/ChestPlate', *o)
    return w


def radio(at):
    c = cushion(-0.030, 0.030, -0.080, 0.014, -0.018, 0.018, 'cordura', 0.008, 0.0010, 5, crease=0.0006, seed=3)
    o = [c, bevel(box((0, 0.0135, 0), (0.0615, 0.0070, 0.0375), 'biais'), 0.0020, 2)]
    o += [ribbon([(-0.0315, -0.012, 0.010), (-0.0310, -0.012, 0.0190), (0.0310, -0.012, 0.0190), (0.0315, -0.012, 0.010)], 0.020, 0.0018, 'sangle', (0, 1, 0)), bevel(box((0, -0.012, 0.0205), (0.026, 0.024, 0.0040), 'plastique'), 0.0010)]
    o += [stitch([(-0.024, y, 0.0186), (0.024, y, 0.0186)]) for y in (-0.034, -0.070)]
    b = bevel(box((0, 0.0335, 0), (0.052, 0.053, 0.030), 'plastique'), 0.0035, 3)
    for i in range(5): cut(b, box((-0.010, 0.0250 + i * 0.0036, 0.0150), (0.022, 0.0014, 0.0026), 'dark'))
    cut(b, box((0.0140, 0.0300, 0.0150), (0.0150, 0.0170, 0.0016), 'dark'))
    o += [b, box((0.0140, 0.0300, 0.0143), (0.0145, 0.0165, 0.0006), 'ecranvert'), text('446.09', (0.0140, 0.0320, 0.0146), 0.0034, 'dark', 0.0002), text('CH 3', (0.0140, 0.0268, 0.0146), 0.0030, 'dark', 0.0002)]
    for i in range(3): o.append(bevel(box((-0.0165 + i * 0.0075, 0.0520, 0.0152), (0.0058, 0.0038, 0.0016), 'gris.x' if i else 'peint.rouge'), 0.0005))
    def dial(x, r, top_):
        k = lathe([(0.0590, 0), (0.0590, r), (0.0590 + top_ * 0.85, r * 0.94), (0.0590 + top_, r * 0.80), (0.0590 + top_, 0)], (x, 0, 0), 'y', 24, 'kydex')
        for i in range(12): a = R(30 * i); cut(k, cyl((x + math.cos(a) * r * 1.03, 0.0590 + top_ * 0.6, math.sin(a) * r * 1.03), r * 0.10, top_ * 0.9, 'y', 6, 'kydex'))
        return k
    o += [dial(-0.0145, 0.0068, 0.0125), dial(0.0025, 0.0052, 0.0088)]
    o.append(lathe([(0.0575, 0), (0.0575, 0.0062), (0.0640, 0.0062), (0.0680, 0.0056), (0.0790, 0.0050), (0.0820, 0.0040), (0.1850, 0.0031), (0.1880, 0.0024), (0.1890, 0)], (0.0180, 0, 0), 'y', 18, 'caoutchouc'))
    # cordon du micro, torsadé, qui rentre sous le plastron
    path = []
    for i in range(97):
        t = i / 96; cx, cy, cz = -0.024 - 0.004 * math.sin(t * 3.1), 0.048 - 0.115 * t, 0.0165 + 0.006 * math.sin(math.pi * t)
        a = t * 2 * math.pi * 16; path.append((cx + 0.0030 * math.cos(a), cy, cz + 0.0030 * math.sin(a)))
    o.append(tube(path, 0.0010, 'caoutchouc', 4))
    Piece('Ammo/ChestRadio', *o, at=at)


def pouch(at):
    w, h, d, t, top_ = 0.072, 0.12, 0.04, 0.003, -0.03
    cy = top_ - h / 2
    shell = bevel(box((0, cy, 0), (w - 0.003, h, d - 0.001), 'kydex'), 0.0050, 3, 60)
    mouth = front([(-w / 2 + 0.004, top_ - h + 0.004), (w / 2 - 0.004, top_ - h + 0.004), (w / 2 - 0.004, top_ + 0.02), (-w / 2 + 0.004, top_ + 0.02)], -d / 2 + 0.0035, d / 2 - 0.0035, 'dark', 1); cut(shell, mouth)
    dip = front([(-0.017, top_ + 0.01), (0.017, top_ + 0.01), (0.017, top_ - 0.018, 0.012), (-0.017, top_ - 0.018, 0.012)], 0.004, 0.04, 'kydex', 5); cut(shell, dip)
    low = h * 0.64
    sleeve = bevel(box((0, top_ - h + low / 2 - 0.0005, 0.0002), (w + 0.0025, low, d + 0.0025), 'cordura'), 0.0062, 3, 60)
    slice_z(sleeve, *[top_ - h + low * i / 6 for i in range(1, 6)], axis='y'); slice_z(sleeve, *[-w / 2 + w * i / 6 for i in range(1, 6)], axis='x')
    bend(sleeve, lambda x, y, z: (x * (1 + 0.012 * mnoise.noise(Vector((x * 40, y * 40, z * 40)))), y, z + (0.0010 * mnoise.noise(Vector((x * 45, y * 45, 2))) + 0.0010 * (1 - (x / 0.036) ** 2) if z > 0 else 0)))
    cut(sleeve, box((0, top_ - h + low / 2 + 0.004, 0), (w - 0.004, low + 0.004, d - 0.004), 'dark'))
    o = [shell, sleeve]
    rim = [(q.x, top_ - h + low - 0.002, q.y) for q in fillet([(-w / 2 - 0.0006, -d / 2 - 0.0006, 0.006), (w / 2 + 0.0006, -d / 2 - 0.0006, 0.006), (w / 2 + 0.0006, d / 2 + 0.0010, 0.006), (-w / 2 - 0.0006, d / 2 + 0.0010, 0.006)], 3)]
    o.append(tube(rim, 0.0026, 'biais', 6, True)); 
    for y in (top_ - h + 0.017, top_ - h + 0.045): o += webbing(-w / 2 + 0.003, w / 2 - 0.003, y, d / 2 + 0.0028, 0.018, [-0.030, 0, 0.030], puff=0.0011)
    for sx in (-1, 1): o.append(tube([(sx * 0.026, top_ - 0.046, d / 2 + 0.0030), (sx * 0.0255, top_ - 0.030, d / 2 + 0.0014), (sx * 0.024, top_ - 0.012, d / 2 + 0.0012), (sx * 0.018, top_ - 0.0045, d / 2 + 0.0016), (0, top_ - 0.0030, d / 2 + 0.0020)], 0.0016, 'caoutchouc', 6))
    o.append(ribbon([(0, top_ + 0.0005, d / 2 + 0.0022), (0, top_ - 0.006, d / 2 + 0.0042), (0, top_ - 0.016, d / 2 + 0.0046), (0, top_ - 0.026, d / 2 + 0.0040)], 0.014, 0.0020, 'sangle')); o.append(box((0, top_ - 0.010, d / 2 + 0.0056), (0.011, 0.0016, 0.0006), 'fil'))
    Piece('Ammo/Pouch', *o, at=at)


def bandolier(at):
    t, h, L = 0.008, 0.05, 0.16
    b = bevel(box((-0.001, 0, 0), (t - 0.002, h, L), 'cuir'), 0.0016, 2)
    slice_z(b, *[-L / 2 + L * i / 10 for i in range(1, 10)])
    bend(b, lambda x, y, z: (x + 0.0005 * mnoise.noise(Vector((y * 40, z * 40, 1))), y, z))
    o = [b]
    for y in (-h / 2 + 0.0035, h / 2 - 0.0035): o.append(stitch([(0.0032, y, -L / 2 + 0.004), (0.0032, y, L / 2 - 0.004)], 0.0005, 'filclair'))
    pitch, R0 = 0.019, 0.0118
    path = []
    # Une seule lanière, cousue entre chaque cartouche.
    for i in range(8):
        zc = (i - 3.5) * pitch
        for k in range(17):
            a = math.pi * (k / 16); path.append((0.0040 + 0.0100 + R0 * math.sin(a) * 1.0 - 0.0100 * (1 - math.sin(a)), 0, zc - min(R0, pitch / 2) * math.cos(a)))
    o.append(ribbon(path, h * 0.52, 0.0018, 'cuirfonce', (0, 1, 0)))
    for i in range(9):
        z = (i - 4) * pitch; o += [box((0.0052, y, z), (0.0016, 0.0050, 0.0012), 'filclair') for y in (-0.008, 0, 0.008)]
    for z in (-L / 2 + 0.0045, L / 2 - 0.0045):
        for y in (-0.018, 0.018): o.append(lathe([(0.002, 0), (0.002, 0.0030), (0.0042, 0.0028), (0.0052, 0.0014), (0.0053, 0)], (0, y, z), 'x', 12, 'laiton'))
    Piece('Ammo/Bandolier', *o, at=at)


def bag():
    gx, gz = 0.44, 0.33; w, d, wall, t = gx + 0.05, gz + 0.05, 0.075, 0.016
    o = []
    base = cushion(-w / 2, w / 2, -0.024, 0.0004, -d / 2, d / 2, 'toilesac', 0.010, 0.0, 9, crease=0.0); o.append(base)
    o.append(bx(-gx / 2 - 0.006, gx / 2 + 0.006, -0.002, 0.0008, -gz / 2 - 0.006, gz / 2 + 0.006, 'doublure', 0))
    for a in ((-w / 2, -w / 2 + t, -d / 2, d / 2), (w / 2 - t, w / 2, -d / 2, d / 2), (-w / 2, w / 2, -d / 2, -d / 2 + t), (-w / 2, w / 2, d / 2 - t, d / 2)):
        o.append(cushion(a[0], a[1], -0.018, wall, a[2], a[3], 'toilesac', 0.0070, 0.0022, 8, crease=0.0016, seed=int(a[0] * 100 + a[2] * 1000) % 50))
    ring = fillet([(-w / 2 + t / 2, -d / 2 + t / 2, 0.016), (w / 2 - t / 2, -d / 2 + t / 2, 0.016), (w / 2 - t / 2, d / 2 - t / 2, 0.016), (-w / 2 + t / 2, d / 2 - t / 2, 0.016)], 4)
    dens = []
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]; n = max(1, int((b - a).length / 0.03)); dens += [a.lerp(b, k / n) for k in range(n)]
    o.append(tube([(q.x, wall + 0.0015 + 0.0008 * math.sin(i * 1.7), q.y) for i, q in enumerate(dens)], 0.0062, 'biais', 8, True))
    # Fermeture à glissière, tout le tour, sous le passepoil.
    for s in (-1, 1): o.append(stitch([(q.x * 1.034, wall - 0.010, q.y * 1.045) for q in dens], 0.0007, 'filclair', True)) if s > 0 else None
    # Quadrillage : fils piqués, en pointillé.
    C = 0.055
    for c in range(9):
        x = -gx / 2 + c * C
        o.append(tube([(x, 0.0011 + (0.0004 if i % 2 else -0.0006), -gz / 2 + gz * i / 44) for i in range(45)], 0.00075, 'filclair', 3))
    for r in range(7):
        z = -gz / 2 + r * C
        o.append(tube([(-gx / 2 + gx * i / 58, 0.0011 + (0.0004 if i % 2 else -0.0006), z) for i in range(59)], 0.00075, 'filclair', 3))
    # Rabat replié derrière, sa doublure, sa patte de velcro.
    flap = cushion(-w / 2 + 0.008, w / 2 - 0.008, -0.008, 0.008, -0.088, 0.088, 'toilesac', 0.006, 0.003, 9, crease=0.003, seed=8)
    parts = [flap, *[stitch([(-w / 2 + 0.020, y, -0.074), (w / 2 - 0.020, y, -0.074), (w / 2 - 0.020, y, 0.074), (-w / 2 + 0.020, y, 0.074)], 0.0006, 'filclair', True) for y in (0.0088,)],
             bx(-0.03, 0.03, 0.006, 0.0115, 0.040, 0.092, 'sangle', 0.002), bx(-0.024, 0.024, 0.011, 0.0128, 0.046, 0.086, 'velours', 0.0004)]
    for q in parts: rotate(q, (0, 0, 0), (-35, 0, 0)); bend(q, lambda x, y, z: (x, y + wall + 0.040, z + d / 2 + 0.070)); o.append(q)
    for x in (-0.13, 0.13):
        o.append(ribbon([(x, -0.020, -d / 2 - 0.004), (x, 0.020, -d / 2 - 0.0055), (x, 0.050, -d / 2 - 0.0055), (x, wall + 0.004, -d / 2 - 0.002), (x, wall + 0.0095, -d / 2 + 0.006)], 0.028, 0.0026, 'sangle'))
        o += buckle(x, wall * 0.45, -d / 2 - 0.0085, 0.040)
        o.append(ribbon([(x + 0.002, 0.024, -d / 2 - 0.0125), (x + 0.004, 0.004, -d / 2 - 0.0150), (x + 0.007, -0.014, -d / 2 - 0.0135)], 0.020, 0.0016, 'sangle'))
    hy, hz = 0.07, gz / 2 + 0.045
    o.append(lathe([(-0.052, 0), (-0.052, 0.0095), (-0.049, 0.0112), (0.049, 0.0112), (0.052, 0.0095), (0.052, 0)], (0, hy, hz), 'x', 16, 'caoutchouc'))
    for x in (-0.07, 0.07):
        o.append(ribbon([(x, 0.030, d / 2 + 0.002), (x, 0.052, d / 2 + 0.008), (x * 0.94, 0.064, hz - 0.004), (x * 0.80, hy, hz), (x * 0.45, hy, hz)], 0.022, 0.0050, 'sangle', (0.2, 0.6, 0.6)))
    Piece('Ammo/Bag', *o)


def cartridge(name, length, rows, mats, at, sub=None):
    """rows : (z, r, matière) de la base à la pointe ; une pièce par matière qui se suit."""
    o = []; i = 0
    while i < len(rows) - 1:
        j = i
        while j + 1 < len(rows) and rows[j + 1][2] == rows[i][2]: j += 1
        seg = [(z - length / 2, r) for z, r, _ in rows[i:j + 1]]
        o.append((seg, rows[i][2])); i = j + 1
    objs = []
    for seg, m in o:
        prof = [(seg[0][0], 0)] + seg + [(seg[-1][0], 0)] if seg[0][1] > 0 or seg[-1][1] > 0 else seg
        prof = [p for k, p in enumerate(prof) if k == 0 or p != prof[k - 1]]
        objs.append(lathe(prof, (0, 0, 0), 'z', 26, m))
    return objs


def head(rim, groove, body, primer, L, mark):
    """Culot : fond tourné, gorge d'extraction, amorce au fond de son logement, marquage du bord."""
    b = lathe([(0, 0), (0, rim - 0.0003), (0.0003, rim), (0.0011, rim), (0.0015, groove), (0.0024, groove), (0.0031, body), (0.0040, body), (0.0040, 0)], (0, 0, -L / 2), 'z', 26, 'douille')
    cut(b, cyl((0, 0, -L / 2), primer * 1.10, 0.0008, 'z', 20, 'dark'))
    p = lathe([(0.0002, 0), (0.0002, primer * 0.8), (0.0004, primer), (0.0008, primer), (0.0008, 0)], (0, 0, -L / 2), 'z', 18, 'amorce')
    o = [b, p]
    r = (primer * 1.1 + rim) / 2
    for i, ch in enumerate(mark):
        a = 2 * math.pi * i / len(mark); t = text(ch, (0, 0, 0), min(rim - primer, 0.0032) * 0.50, 'dark', 0.00006)
        bend(t, lambda x, y, z: (-x, y, -z)); c, s = math.cos(-a), math.sin(-a)
        bend(t, lambda x, y, z: ((x) * c - (y + r) * s, (x) * s + (y + r) * c, z - L / 2 - 0.00001)); o.append(t)
    return o


def ogive(z0, z1, r0, a, b, tip, n=12):
    return [(z0 + (z1 - z0) * i / n, tip + (r0 - tip) * max(0, 1 - (i / n) ** a) ** b, 'cuivre') for i in range(1, n + 1)]


def rounds():
    ATELIER.update(FINE); ATELIER.update(edge=0.0004, round=0.0002, ao=0.005, dust=(0.05, 0.04, 0.03))
    D, C = 'douille', 'cuivre'
    L = 0.0297; o = head(0.00498, 0.0040, 0.00493, 0.0021, L, 'PHX·9×19·')
    o += cartridge('', L, [(0.0038, 0.00493, D), (0.0188, 0.00482, D), (0.01915, 0.00470, D), (0.01905, 0.00456, 'vernis'), (0.01925, 0.00456, 'vernis'), (0.0188, 0.00451, C), (0.0218, 0.00451, C)] + ogive(0.0218, L, 0.00451, 2, 0.55, 0.0011), None, None)
    Piece('Ammo/Round_Pistol9', *o, at=(-0.03, 0, 0))
    L = 0.0574; o = head(0.0048, 0.0041, 0.00479, 0.0018, L, 'PHX·5,56·')
    o += cartridge('', L, [(0.0038, 0.00479, D), (0.0362, 0.00450, D), (0.0368, 0.00438, D), (0.0391, 0.00328, D), (0.0397, 0.00318, D), (0.0445, 0.00318, D), (0.0447, 0.00306, D), (0.0446, 0.00290, 'vernis'), (0.04485, 0.00290, 'vernis'), (0.0444, 0.00285, C), (0.0458, 0.00285, C), (0.0459, 0.00275, C), (0.0463, 0.00275, C), (0.0464, 0.00285, C), (0.0478, 0.00285, C)] + ogive(0.0478, L, 0.00285, 1.6, 0.95, 0.0004), None, None)
    Piece('Ammo/Round_Rifle556', *o, at=(-0.012, 0, 0))
    L = 0.0711; o = head(0.00601, 0.0052, 0.00600, 0.0023, L, 'PHX·7,62×51·')
    o += cartridge('', L, [(0.0038, 0.00600, D), (0.0396, 0.00577, D), (0.0402, 0.00565, D), (0.0430, 0.00441, D), (0.0436, 0.00431, D), (0.0510, 0.00431, D), (0.0512, 0.00418, D), (0.0511, 0.00396, 'vernis'), (0.05135, 0.00396, 'vernis'), (0.0508, 0.00391, C), (0.0533, 0.00391, C), (0.0534, 0.00380, C), (0.0539, 0.00380, C), (0.0540, 0.00391, C), (0.0560, 0.00391, C)] + ogive(0.0560, L, 0.00391, 1.6, 0.95, 0.0005), None, None)
    Piece('Ammo/Round_Sniper308', *o, at=(0.008, 0, 0))
    # Cartouche de chasse : culot embouti, tube cannelé imprimé, sertissage en étoile à six plis.
    L = 0.070; R0 = 0.0103
    o = [cut(lathe([(0, 0), (0, 0.0109), (0.0004, 0.0112), (0.0013, 0.0112), (0.0017, 0.0105), (0.0024, 0.01052), (0.0030, 0.0107), (0.0148, 0.0107), (0.0152, 0.0104), (0.0152, 0)], (0, 0, -L / 2), 'z', 32, D), cyl((0, 0, -L / 2), 0.0040, 0.0010, 'z', 20, 'dark')),
         lathe([(0.0001, 0), (0.0001, 0.0036), (0.0006, 0.0038), (0.0006, 0)], (0, 0, -L / 2), 'z', 20, D), lathe([(0.0000, 0), (0.0000, 0.0024), (0.0004, 0.0028), (0.0004, 0)], (0, 0, -L / 2 - 0.00002), 'z', 16, 'amorce')]
    v, f, n = [], [], 48
    zs = [(0.0148, R0), (0.0600, R0), (0.0650, 0.0101), (0.0676, 0.0096), (0.0692, 0.0084), (0.0696, 0.0070), (0.0686, 0.0050), (0.0672, 0.0026), (0.0664, 0.0004)]
    for k, (z, r) in enumerate(zs):
        for i in range(n):
            a = 2 * math.pi * i / n; star = 0.5 + 0.5 * math.cos(a * 6)
            deep = 0.0 if k < 3 else (-0.0011 * star * min(1, (k - 2) / 3) * (r / 0.0104 + 0.25))
            v.append((r * math.cos(a), r * math.sin(a), z + deep - L / 2))
    for k in range(len(zs) - 1):
        for i in range(n): f.append((k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i))
    f += [tuple(range(n))[::-1], tuple(range((len(zs) - 1) * n, len(zs) * n))]
    o.append(atelier._obj('tube', v, f, 'tubechasse'))
    for s, h, y in (('CAL. 12', 0.0042, 0.004), ('PHX 00 BUCK · 70', 0.0026, -0.002)):
        t = text(s, (0, 0, 0), h, 'imprime', 0.00008)
        bend(t, lambda x, yy, z: ((R0 + 0.00003 + max(0, z)) * math.cos((yy + y) / R0), -(R0 + 0.00003 + max(0, z)) * math.sin((yy + y) / R0), x + 0.006)); o.append(t)
    Piece('Ammo/Round_Shell12', *o, at=(0.032, 0, 0))
    return [dict(yaw=60, pitch=30, dist=0.16), dict(yaw=205, pitch=25, dist=0.16)]


def gear():
    ATELIER.update(FINE)
    plate(); radio((-0.174, 0.010, -0.008)); pouch((0.24, 0.09, 0)); bandolier((0.34, 0, 0))
    return [dict(yaw=12, pitch=10, dist=0.85), dict(yaw=60, pitch=20, dist=0.75, at=(0.2, 0, 0))]


def sack_():
    ATELIER.update(FINE); ATELIER.update(edge=0.0016, ao=0.03); bag(); return [dict(yaw=180, pitch=50), dict(yaw=215, pitch=25)]


ALL = dict(Plastron=(gear, 2048), Sac=(sack_, 2048), Munitions=(rounds, 1024))


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    for a in [a for a in args if a != 'essai'] or list(ALL):
        clean(); v = ALL[a][0](); make('Equip_' + a, ALL[a][1], bake_it=not trial, views=v, res=(1200, 850))


if __name__ == '__main__': main()
