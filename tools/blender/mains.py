"""Petits objets tenus en main : grenade, fumigène, bandage, plaque, marteau, planche. Mêmes repères que GrenadeModel.cs, CareModel.cs, PlayerBoards.cs, Barricades.cs.
  bl.sh mains.py [Grenade Fumigene Bandage Plaque Marteau Planche] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

FINE = dict(zoom=1.0, edge=0.0011, round=0.0006, ao=0.012, dust=(0.010, 0.0085, 0.0065))
ATELIER.update(FINE)
look('olive', (0.052, 0.060, 0.030), 0.50, 0.15, wear=0.75, worn=(0.20, 0.20, 0.18), grain=0.00012, scale=1400, var=0.20)
look('gristube', (0.150, 0.160, 0.155), 0.46, 0.15, wear=0.65, worn=(0.36, 0.36, 0.35), grain=0.00006, scale=1800, var=0.12)
look('jaunebande', (0.50, 0.33, 0.035), 0.50, wear=0.7, worn=(0.10, 0.10, 0.07), grain=0.0001, var=0.14)
look('blancbande', (0.55, 0.55, 0.52), 0.50, wear=0.6, worn=(0.16, 0.17, 0.16), grain=0.0001, var=0.12)
look('noirmat', (0.030, 0.031, 0.032), 0.55, 0.25, wear=0.7, worn=(0.26, 0.26, 0.25), grain=0.00008, scale=1500, var=0.18)
look('orangebande', (0.52, 0.17, 0.02), 0.50, wear=0.7, worn=(0.10, 0.09, 0.07), grain=0.0001, var=0.14)
look('acier', (0.30, 0.295, 0.285), 0.38, 0.95, wear=0.6, worn=(0.52, 0.52, 0.50), grain=0.00005, var=0.30, scratch=0.8)
look('acierpeint', (0.052, 0.060, 0.030), 0.46, 0.35, wear=0.95, worn=(0.36, 0.36, 0.34), grain=0.00006, var=0.15)
look('gaze', (0.62, 0.59, 0.51), 0.95, cloth=1, wear=0.0, grain=0.00020, scale=2600, var=0.10)
look('sangle', (0.060, 0.070, 0.038), 0.90, cloth=1, wear=0.2, grain=0.00020, scale=2600, var=0.15)
look('ceramiq', (0.036, 0.040, 0.034), 0.80, cloth=1, wear=0.45, worn=(0.16, 0.15, 0.12), grain=0.00022, scale=2200, var=0.18)
look('etiquette', (0.50, 0.47, 0.38), 0.75, wear=0.35, worn=(0.25, 0.23, 0.19), grain=0.00004, var=0.12)
look('encre', (0.020, 0.020, 0.020), 0.70, wear=0.0, grain=0.0, var=0.05)
look('manche', (0.36, 0.215, 0.095), 0.48, wood='y', grain=0.00006, wear=0.35, worn=(0.20, 0.12, 0.06), grainy=0.55, var=0.14)
look('gommerouge', (0.32, 0.022, 0.018), 0.66, wear=0.35, worn=(0.15, 0.05, 0.04), grain=0.0002, scale=900, var=0.12)
m = 0.001


def pin(r=0.0105):
    ring = [(-0.026, 0.052 + math.cos(2 * math.pi * i / 28) * r, math.sin(2 * math.pi * i / 28) * r) for i in range(28)]
    o = [tube(ring, 0.0011, 'acier', 8, True), tube([(-0.0262, 0.052 + 0.0002, -0.0016), (-0.021, 0.052, -0.0010), (-0.016, 0.052, 0), (0.0145, 0.052, 0), (0.0175, 0.0528, 0.0014)], 0.0010, 'acier', 7), tube([(-0.0262, 0.052, 0.0016), (-0.021, 0.052, 0.0010), (-0.016, 0.052, 0.0006)], 0.0010, 'acier', 7), tube([(0.0125, 0.052, -0.0006), (0.0175, 0.0512, -0.0016)], 0.0009, 'acier', 6)]
    return o


def spoon(low):
    """Cuillère : tôle emboutie qui suit l'allumeur puis le corps."""
    pts = [(-0.0075, 0.0600), (0.006, 0.0612), (0.018, 0.0612), (0.0245, 0.0585), (0.0275, 0.052), (0.0295, 0.040), (0.0340, 0.026), (0.0362, 0.008), (0.0360, low + 0.006), (0.0385, low)]
    v, f = [], []
    for i, (x, y) in enumerate(pts):
        a, b = Vector(pts[max(0, i - 1)]), Vector(pts[min(len(pts) - 1, i + 1)])
        d = (b - a).normalized(); n = Vector((-d.y, d.x)) * -1
        if n.x + n.y < 0: n = -n
        w = 0.0062 if i < 4 else 0.0060
        for z, up in ((-w, -0.0016), (-w * 0.72, 0.0), (w * 0.72, 0.0), (w, -0.0016)):
            v.append((x + n.x * up, y + n.y * up, z))
        for z, up in ((w, -0.0028), (w * 0.72, -0.0012), (-w * 0.72, -0.0012), (-w, -0.0028)):
            v.append((x + n.x * up, y + n.y * up, z))
    for i in range(len(pts) - 1):
        for k in range(8): f.append((i * 8 + k, i * 8 + (k + 1) % 8, (i + 1) * 8 + (k + 1) % 8, (i + 1) * 8 + k))
    f += [tuple(range(8))[::-1], tuple(range((len(pts) - 1) * 8, len(pts) * 8))]
    return atelier._obj('cuillere', v, f, 'acierpeint')


def fuse():
    o = [lathe([(0.031, 0), (0.031, 0.0135), (0.0325, 0.0140), (0.0350, 0.0140), (0.0365, 0.0125), (0.0440, 0.0118), (0.0455, 0.0098), (0.0565, 0.0095), (0.0590, 0.0075), (0.0590, 0)], (0, 0, 0), 'y', 32, 'acier')]
    for i in range(16): cut(o[0], rotate(box((0, 0.0335, 0.0145), (0.0012, 0.006, 0.0022), 'acier'), (0, 0, 0), (0, i * 22.5, 0)))
    o += [bevel(box((0.0, 0.0520, 0), (0.0235, 0.0072, 0.0080), 'acier'), 0.0010), bevel(box((0.0105, 0.0575, 0), (0.0090, 0.0050, 0.0150), 'acier'), 0.0008), cyl((0.0125, 0.0572, 0), 0.0016, 0.0185, 'z', 10, 'acier')]
    return o


def frag():
    prof = [(-45, 0), (-45, 9), (-44, 14), (-41, 19), (-37, 23.5), (-31, 27), (-23, 29.6), (-14, 30.8), (-5, 31.1), (4, 30.9), (12, 29.6), (20, 27), (26, 23.2), (30, 19), (32.5, 15), (34, 14), (34, 0)]
    b = lathe([(y * m, r * m) for y, r in prof], (0, 0, 0), 'y', 48, 'olive')
    cut(b, lathe([(-0.0014, 0.0300), (-0.0014, 0.034), (0.0014, 0.034), (0.0014, 0.0300), (-0.0014, 0.0300)], (0, -0.0010, 0), 'y', 48, 'olive'))
    band = lathe([(-0.0215, 0.0290), (-0.0210, 0.02995), (-0.0155, 0.03085), (-0.0150, 0.0300), (-0.0215, 0.0290)], (0, 0, 0), 'y', 48, 'jaunebande')
    Piece('Held/Grenade', b, band, *fuse())
    Piece('Held/Grenade_goupille', *pin()); Piece('Held/Grenade_cuillere', spoon(-0.024))
    return 'Main_Grenade', marks('Grenade', -0.03, 0.03, -0.045, 0.035, [['GREN. FRAG.', 0.0, 0.0120, 0.0042, 1, -1], ['PHX M1', 0.0, 0.0060, 0.0034, 1, -1]])


def smoke():
    b = lathe([(y * m, r * m) for y, r in ((-62, 0), (-60.5, 24), (-62, 25.5), (-62, 27), (-61, 28.2), (-57.5, 28.2), (-56, 27.2), (-55, 27), (31.5, 27), (32.5, 28.2), (36.5, 28.2), (38, 27), (38, 25), (37, 24), (37, 13), (38, 12), (38, 0))], (0, 0, 0), 'y', 48, 'gristube')
    for i in range(4):
        a = R(45 + 90 * i); cut(b, cyl((math.cos(a) * 0.0185, 0.037, math.sin(a) * 0.0185), 0.0033, 0.004, 'y', 14, 'dark'))
        cut(b, cyl((math.cos(a) * 0.013, -0.0605, math.sin(a) * 0.013), 0.0040, 0.004, 'y', 14, 'dark'))
    band = lathe([(0.006, 0.0268), (0.0062, 0.02715), (0.0188, 0.02715), (0.019, 0.0268), (0.006, 0.0268)], (0, 0, 0), 'y', 48, 'blancbande')
    Piece('Held/Fumigene', b, band, *fuse())
    Piece('Held/Fumigene_goupille', *pin()); s = spoon(-0.024); Piece('Held/Fumigene_cuillere', s)
    return 'Main_Fumigene', marks('Fumigene', -0.03, 0.03, -0.062, 0.040, [['FUMIGÈNE', 0.0, -0.0080, 0.0060, 1, -1], ['BLANC', 0.0, -0.0170, 0.0050, 1, -1], ['PHX F2 · LOT 41', 0.0, -0.0430, 0.0030, 1, -1]])


def flash():
    """Aveuglante : tube d'acier percé entre deux bouts à six pans, charge claire au fond des trous."""
    core = lathe([(y * m, r * m) for y, r in ((-52, 0), (-52, 15), (28, 15), (28, 0))], (0, 0, 0), 'y', 32, 'gristube')
    b = lathe([(y * m, r * m) for y, r in ((-50, 17), (-50, 22.4), (26, 22.4), (26, 17), (-50, 17))], (0, 0, 0), 'y', 48, 'noirmat')
    for row in range(4):
        for i in range(6):
            a = R(60 * i + (30 if row % 2 else 0)); cut(b, rotate(cyl((0.020, (-38 + row * 17) * m, 0), 0.0056, 0.016, 'x', 18, 'dark'), (0, 0, 0), (0, math.degrees(-a), 0)))
    ends = [bevel(lathe([(y0 * m, 0), (y0 * m, 27.5 * m), (y1 * m, 27.5 * m), (y1 * m, 0)], (0, 0, 0), 'y', 6, 'noirmat'), 0.0012, 2) for y0, y1 in ((-62, -48), (24, 38))]
    band = lathe([(-0.0145, 0.0222), (-0.0143, 0.02272), (-0.0107, 0.02272), (-0.0105, 0.0222), (-0.0145, 0.0222)], (0, 0, 0), 'y', 48, 'blancbande')
    Piece('Held/Aveuglante', core, b, band, *ends, *fuse())
    Piece('Held/Aveuglante_goupille', *pin()); Piece('Held/Aveuglante_cuillere', spoon(-0.024))
    return 'Main_Aveuglante', None


def impact():
    """À impact : boule lisse, plus petite que la grenade, cerclée d'orange, talon plat."""
    prof = [(-38, 0), (-38, 11), (-37, 13), (-34, 15.5), (-30, 20), (-24, 24.2), (-16, 27), (-8, 28), (0, 28), (8, 27), (16, 24.2), (22, 20.5), (27, 16.5), (31, 14.5), (34, 14), (34, 0)]
    b = lathe([(y * m, r * m) for y, r in prof], (0, 0, 0), 'y', 48, 'olive')
    for y in (-0.0130, 0.0050): cut(b, lathe([(y - 0.0009, 0.0262), (y - 0.0009, 0.032), (y + 0.0009, 0.032), (y + 0.0009, 0.0262), (y - 0.0009, 0.0262)], (0, 0, 0), 'y', 48, 'olive'))
    band = lathe([(-0.0092, 0.0276), (-0.0090, 0.0283), (0.0010, 0.0283), (0.0012, 0.0276), (-0.0092, 0.0276)], (0, 0, 0), 'y', 48, 'orangebande')
    Piece('Held/Impact', b, band, *fuse())
    Piece('Held/Impact_goupille', *pin()); Piece('Held/Impact_cuillere', spoon(-0.020))
    return 'Main_Impact', marks('Impact', -0.03, 0.03, -0.038, 0.035, [['IMPACT', 0.0, 0.0140, 0.0050, 1, -1], ['PHX M7', 0.0, -0.0190, 0.0034, 1, -1]])


def bandage():
    ends = []
    for s in (1, -1):
        for i in range(9): r = 4 + i * 2.65; ends.append(r)
    prof = [(-36, 0), (-36, 3)]
    for i in range(9): r = 4 + i * 2.5; prof += [(-37.2 + (i % 3) * 0.5, r), (-36.0, r + 1.7)]
    prof += [(-35, 26.4), (-32, 27.2), (0, 27.8), (32, 27.2), (35, 26.4)] + [(-y, r) for y, r in reversed(prof[1:])] + [(36, 0)]
    b = lathe([(y * m, r * m) for y, r in prof], (0, 0, 0), 'y', 40, 'gaze')
    bend(b, lambda x, y, z: (x * (1 + 0.02 * mnoise.noise(Vector((x, y, z)) * 60)), y + 0.0008 * math.sin(math.atan2(z, x) * 1), z * (1 + 0.02 * mnoise.noise(Vector((x, y, z)) * 60 + Vector((5, 0, 0))))))
    flap = [(28.4 * m * math.cos(R(a)) * (1 + k), 0, 28.4 * m * math.sin(R(a)) * (1 + k)) for a, k in ((20, 0), (30, 0.0), (42, 0.01), (52, 0.03), (60, 0.07))]
    v = []
    for x, _, z in flap:
        for y, t in ((-0.0345, 0), (0.0345, 0), (0.0345, 0.0009), (-0.0345, 0.0009)): v.append((x * (1 + t * 30), y, z * (1 + t * 30)))
    f = [(i * 4 + k, i * 4 + (k + 1) % 4, i * 4 + 4 + (k + 1) % 4, i * 4 + 4 + k) for i in range(4) for k in range(4)] + [(3, 2, 1, 0), (16, 17, 18, 19)]
    band = lathe([(y * m, r * m) for y, r in ((-11, 27.4), (-10.5, 29.0), (10.5, 29.0), (11, 27.4), (-11, 27.4))], (0, 0, 0), 'y', 40, 'sangle')
    clip = [bevel(box((0, 0, 0.0298), (0.026, 0.027, 0.0036), 'plastique'), 0.0010, 2)]
    cut(clip[0], box((-0.006, 0, 0.0300), (0.004, 0.021, 0.02), 'dark'), box((0.006, 0, 0.0300), (0.004, 0.021, 0.02), 'dark'))
    clip.append(bevel(box((0.0, 0, 0.0305), (0.030, 0.0205, 0.0012), 'sangle'), 0.0004))
    Piece('Held/Bandage', b, atelier._obj('bout', v, f, 'gaze'), band, *clip)
    return 'Main_Bandage', None


def plate():
    half, up, thick, ct = 0.078, 0.100, 0.009, 0.035
    p = front([(-half, -up, 0.012), (half, -up, 0.012), (half, up - ct, 0.010), (half - ct * 0.9, up, 0.010), (-half + ct * 0.9, up, 0.010), (-half, up - ct, 0.010)], -thick, thick, 'ceramiq', 4)
    bevel(p, 0.0045, 3)
    slice_z(p, *[-half + 2 * half * i / 14 for i in range(1, 14)], axis='x'); slice_z(p, *[-up + 2 * up * i / 10 for i in range(1, 10)], axis='y')
    curve = lambda x, y, z: (x, y, z - x * x * 2.2 - y * y * 0.35 + 0.0006 * mnoise.noise(Vector((x * 40, y * 40, 3))))
    seam = [(-half + 0.006, -up + 0.006), (half - 0.006, -up + 0.006), (half - 0.006, up - ct - 0.002), (half - ct * 0.9 - 0.002, up - 0.006), (-half + ct * 0.9 + 0.002, up - 0.006), (-half + 0.006, up - ct - 0.002)]
    path = []
    for i in range(6):
        a, b = Vector(seam[i]), Vector(seam[(i + 1) % 6]); n = max(2, int((b - a).length / 0.012)); path += [(*(a.lerp(b, k / n)), thick) for k in range(n)]
    o = [bend(p, curve), bend(tube(path, 0.0007, 'sangle', 5, True), curve)]
    lab = bx(-0.036, 0.036, -0.034, 0.014, thick - 0.0002, thick + 0.0006, 'etiquette', 0); slice_z(lab, *[-0.03 + 0.012 * i for i in range(6)], axis='x'); o.append(bend(lab, curve))
    for t, y, s in (('PROTECTION BALISTIQUE', 0.0065, 0.0050), ('PLAQUE NIV. IV', -0.0030, 0.0085), ('FACE CONTRE LE CORPS', -0.0130, 0.0044), ('PHX · 2,6 KG · LOT 0417', -0.0205, 0.0038), ('MANIPULER AVEC SOIN', -0.0275, 0.0038)): o.append(bend(text(t, (0, y, thick + 0.0007), s, 'encre', 0.0002), curve))
    Piece('Held/Plaque', *o)
    return 'Main_Plaque', None


def hammer():
    h = lathe([(-0.086, 0), (-0.086, 0.0125), (-0.082, 0.0150), (-0.070, 0.0155), (-0.055, 0.0140), (-0.020, 0.0142), (0.020, 0.0132), (0.044, 0.0128)], (0, 0, 0), 'y', 20, 'gommerouge')
    h2 = lathe([(0.040, 0), (0.040, 0.0112), (0.060, 0.0098), (0.120, 0.0092), (0.170, 0.0104), (0.182, 0.0112), (0.219, 0.0110), (0.219, 0)], (0, 0, 0), 'y', 20, 'manche')
    h = lathe([(-0.086, 0), (-0.086, 0.0125), (-0.082, 0.0150), (-0.070, 0.0155), (-0.055, 0.0140), (-0.020, 0.0142), (0.020, 0.0132), (0.044, 0.0126), (0.046, 0.0110), (0.046, 0)], (0, 0, 0), 'y', 20, 'gommerouge')
    for o in (h, h2): bend(o, lambda x, y, z: (x * 0.82, y, z * 1.18))
    for i in range(9): cut(h, bend(lathe([(-0.0007, 0.0118), (-0.0007, 0.02), (0.0007, 0.02), (0.0007, 0.0118), (-0.0007, 0.0118)], (0, -0.050 + i * 0.010, 0), 'y', 20, 'gommerouge'), lambda x, y, z: (x * 0.82, y, z * 1.18)))
    eye = bevel(box((0, 0.200, 0.0), (0.025, 0.036, 0.034), 'acier'), 0.005, 3)
    cut(eye, bend(lathe([(0.17, 0), (0.17, 0.0112), (0.23, 0.0112), (0.23, 0)], (0, 0, 0), 'y', 20, 'dark'), lambda x, y, z: (x * 0.82, y, z * 1.18)))
    neck = lathe([(0.012, 0), (0.012, 0.0125), (0.020, 0.0110), (0.036, 0.0108), (0.044, 0.0128), (0.0465, 0.0155), (0.0575, 0.0160), (0.0590, 0.0145), (0.0595, 0)], (0, 0.200, 0), 'z', 28, 'acier')
    claws = side([(-0.010, 0.186, 0.004), (-0.012, 0.215, 0.004), (-0.034, 0.212, 0.03), (-0.058, 0.199, 0.05), (-0.078, 0.176, 0.001), (-0.076, 0.1735, 0.001), (-0.056, 0.190, 0.05), (-0.034, 0.196, 0.03)], -0.0145, 0.0145, 'acier', 5)
    cut(claws, top([(-0.0006, -0.030), (0.0006, -0.030), (0.0062, -0.085), (-0.0062, -0.085)], 0.15, 0.24, 'acier'))
    bevel(claws, 0.0012)
    wedge = [box((0, 0.2192, 0), (0.0020, 0.0014, 0.018), 'acier'), box((0, 0.2192, 0.004), (0.010, 0.0014, 0.0016), 'acier')]
    Piece('Held/Marteau', h, h2, eye, neck, claws, *wedge)
    return 'Main_Marteau', marks('Marteau', -0.04, 0.06, 0.17, 0.23, [['16 oz', 0.0, 0.2000, 0.0060, 0, 1], ['PHX', 0.0, 0.2000, 0.0070, 0, -1]])


def board():
    """Planche de 1 m ; le jeu l'allonge entre les clous."""
    ATELIER.update(zoom=0.06, edge=0.0035, round=0.0025, ao=0.03, dust=(0.02, 0.017, 0.013))
    look('sapin.x', (0.30, 0.205, 0.110), 0.80, wood='x', grain=0.00028, wear=0.45, worn=(0.20, 0.14, 0.08), grainy=0.50, var=0.18)
    rng = random.Random(4)
    p = bx(-0.5, 0.5, -0.085, 0.085, -0.014, 0.014, 'sapin.x', 0)
    slice_z(p, *[-0.5 + i / 16 for i in range(1, 16)], axis='x')
    bend(p, lambda x, y, z: (x + (0.004 * mnoise.noise(Vector((y * 60, z * 30, 1 if x > 0 else 7))) if abs(x) > 0.49 else 0), y + 0.0022 * mnoise.noise(Vector((x * 7, 3 if y > 0 else 9, 0))), z + 0.0012 * mnoise.noise(Vector((x * 5, y * 8, 2)))))
    bevel(p, 0.0030, 2)
    for x0, y0, L in ((-0.5, 0.030, 0.10), (0.5, -0.045, 0.14), (0.5, 0.050, 0.06)):  # fentes au bout
        s = 1 if x0 > 0 else -1; cut(p, front([(x0 + s * 0.02, y0 - 0.0016), (x0 + s * 0.02, y0 + 0.0016), (x0 - s * L, y0 + 0.002)], -0.03, 0.03, 'dark'))
    for x, y, r in ((-0.22, 0.03, 0.013), (0.12, -0.04, 0.010), (0.30, 0.045, 0.008)):  # nœuds
        for s in (-1, 1): cut(p, lathe([(s * 0.0128, 0), (s * 0.0128, r * 0.8), (s * 0.0150, r)], (x, y, 0), 'z', 14, 'chene.z')) if False else None
    o = [p]
    for x in (-0.44, 0.44):
        for y in (-0.045, 0.045):
            for s in (-1, 1): d = (rng.uniform(-0.004, 0.004), rng.uniform(-0.004, 0.004)); o.append(lathe([(s * 0.0125, 0), (s * 0.0125, 0.0052), (s * 0.0152, 0.0055), (s * 0.0160, 0.0040), (s * 0.0160, 0)], (x + d[0], y + d[1], 0), 'z', 12, 'zinc'))
    Piece('Held/Planche', *o)
    return 'Main_Planche', None


ALL = dict(Grenade=(frag, 1024), Fumigene=(smoke, 1024), Aveuglante=(flash, 1024), Impact=(impact, 1024), Bandage=(bandage, 1024), Plaque=(plate, 1024), Marteau=(hammer, 1024), Planche=(board, 1024))


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    for a in [a for a in args if a != 'essai'] or list(ALL):
        clean(); ATELIER.update(FINE)
        name, e = ALL[a][0]()
        make(name, ALL[a][1], engraving=e, bake_it=not trial, views=[dict(yaw=60, pitch=18), dict(yaw=10, pitch=20)], res=(900, 700))


if __name__ == '__main__': main()
