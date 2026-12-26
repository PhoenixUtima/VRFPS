"""Avions et épave : dessins à nous, sans marque. Nez vers +z, milieu du fuselage en 0. Mêmes tailles que SkyMeshes.cs.
  bl.sh aero.py Jet Cargo Epave [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from planque import put
from facade import rock

ATELIER.update(zoom=0.02, edge=0.010, round=0.010, ao=0.40, dust=(0.030, 0.027, 0.022))
look('peau', (0.150, 0.170, 0.190), 0.48, 0.10, wear=0.45, worn=(0.36, 0.36, 0.35), grain=0.00004, var=0.16, panel=(0.62, 0.46))
look('ventre', (0.215, 0.235, 0.255), 0.48, 0.10, wear=0.4, worn=(0.40, 0.40, 0.39), grain=0.00004, var=0.14, panel=(0.62, 0.46))
look('radome', (0.080, 0.086, 0.094), 0.55, wear=0.25, grain=0.00004, var=0.12)
look('verriere', (0.020, 0.026, 0.030), 0.05, 0.2, wear=0.0, grain=0.0, var=0.05)
look('tuyere', (0.12, 0.105, 0.095), 0.42, 0.9, wear=0.5, worn=(0.36, 0.32, 0.28), grain=0.0001, var=0.45)
look('alu', (0.42, 0.41, 0.39), 0.42, 0.9, wear=0.3, grain=0.00005, var=0.30)
look('missile', (0.50, 0.50, 0.47), 0.40, wear=0.2, grain=0.0, var=0.10)
look('calcine', (0.125, 0.112, 0.102), 0.88, 0.1, wear=0.7, worn=(0.24, 0.21, 0.18), grain=0.0010, scale=700, var=0.55, panel=(0.62, 0.46), burn=0.13, burnz=-0.7)
look('roussi', (0.150, 0.160, 0.172), 0.66, 0.1, wear=0.65, worn=(0.36, 0.34, 0.31), grain=0.0004, scale=700, var=0.45, panel=(0.62, 0.46), burn=0.08, burnz=-0.9)
look('fonddecale', (0.115, 0.120, 0.085), 0.80, 0.1, wear=0.5, worn=(0.30, 0.29, 0.26), grain=0.0006, scale=700, var=0.5, burn=0.20)
look('isolant', (0.270, 0.205, 0.105), 0.95, 0.0, wear=0.0, grain=0.004, scale=500, var=0.5, burn=0.12)
look('gaine', (0.020, 0.019, 0.019), 0.85, 0.0, wear=0.1, grain=0.0, var=0.3)
look('cratere', (0.120, 0.083, 0.054), 0.96, 0.0, wear=0.0, grain=0.0030, scale=900, var=0.35, crater=True)


def lerp(a, b, t): return a + (b - a) * t


def hull(stations, mat, n=28):
    """Fuselage : (z, y, demi-largeur, demi-hauteur, carrure 2 = rond, plus = carré)."""
    v, f = [], []
    for z, cy, w, h, e in stations:
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            v.append((math.copysign(abs(c) ** (2 / e), c) * w, cy + math.copysign(abs(s) ** (2 / e), s) * h, z))
    m = len(stations)
    for i in range(m - 1):
        for k in range(n): f.append((i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k))
    f += [tuple(range(n))[::-1], tuple(range((m - 1) * n, m * n))]
    return atelier._obj('coque', v, f, mat)


def smooth_line(st, k=3):
    """Ajoute des sections entre les sections données (courbe douce)."""
    out = []
    for i in range(len(st) - 1):
        p0, p1, p2, p3 = st[max(0, i - 1)], st[i], st[i + 1], st[min(len(st) - 1, i + 2)]
        for j in range(k):
            t = j / k
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) if q else lerp(b, c, t) for q, (a, b, c, d) in enumerate(zip(p0, p1, p2, p3))))
    out.append(st[-1])
    return [(z, y, max(0.01, w), max(0.01, h), e) for z, y, w, h, e in out]


def wing(root, tip, thick, mat, y=(0, 0), stand=False, n=5):
    """Aile : corde (avant, arrière) et distance à l'axe à l'emplanture et au bout ; profil bombé, bord d'attaque rond."""
    prof = [(0, 0), (0.012, 0.30), (0.05, 0.62), (0.14, 0.92), (0.30, 1.0), (0.50, 0.86), (0.72, 0.52), (1.0, 0.06)]
    ring = prof + [(c, -t) for c, t in reversed(prof[1:])]
    v, f = [], []
    for i in range(n + 1):
        k = i / n
        x, a, b = lerp(root[0], tip[0], k), lerp(root[1], tip[1], k), lerp(root[2], tip[2], k)
        th = lerp(thick[0], thick[1], k)
        for c, t in ring:
            q = (x, lerp(y[0], y[1], k) + t * th, lerp(a, b, c))
            v.append((q[1], q[0], q[2]) if stand else q)
    m = len(ring)
    for i in range(n):
        for j in range(m): f.append((i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j))
    f += [tuple(range(m))[::-1], tuple(range(n * m, (n + 1) * m))]
    return atelier._obj('aile', v, f, mat)


def line(o, a, b, w=0.012, tall=0.5, deep=None):
    """Joint de tôle droit d'un bout à l'autre, vu de dessus (x, z), sur les deux faces."""
    d = Vector((b[0] - a[0], b[1] - a[1])); L = d.length; yaw = math.degrees(math.atan2(d.x, d.y))
    t = box(((a[0] + b[0]) / 2, 0, (a[1] + b[1]) / 2), (w, 0.0, L), 'dark') if False else None
    return yaw, L


def seams_z(o, zs, grow, mk, w=0.012):
    """Joints en anneau : on creuse la peau de quelques millimètres."""
    for z in zs:
        c = box((0, 0, z), (12, 12, w), 'dark'); cut(c, mk(-0.008)); cut(o, c)
    return o


def paint_under(o, y, mat):
    """Dessous plus clair."""
    o.data.materials.append(material(mat)); k = len(o.data.materials) - 1
    for p in o.data.polygons:
        if p.normal.z < -0.25 and p.material_index == 0: p.material_index = k
    return o


def both(*objs):
    return [q for o in objs for q in (o, mirror_x(o))]


# ---------- Chasseur ----------

NOSE = smooth_line([(-1.0, 0.0, 0.86, 0.78, 2.4), (1.0, 0.0, 0.84, 0.78, 2.4), (3.2, 0.0, 0.70, 0.66, 2.2), (5.0, -0.02, 0.52, 0.50, 2.1), (6.2, -0.05, 0.355, 0.34, 2.0)])
CONE = smooth_line([(6.2, -0.05, 0.352, 0.337, 2), (7.2, -0.09, 0.175, 0.165, 2), (7.9, -0.115, 0.055, 0.050, 2), (8.3, -0.13, 0.012, 0.012, 2)])


def jet_front(nose=True, skin='peau'):
    mk = lambda g: hull([(z, y, w + g, h + g, e) for z, y, w, h, e in NOSE], skin)
    b = paint_under(seams_z(mk(0), (0.2, 1.5, 3.9, 4.6, 5.5), 0, mk), 0, 'ventre' if skin == 'peau' else skin)
    o = [b]
    if nose: o += [hull(CONE, 'radome', 24), tube([(0, -0.13, 8.25), (0, -0.13, 8.75)], [0.012, 0.005], 'alu', 8)]
    # Verrière : bulle, arceaux ; bosse dorsale.
    bub = smooth_line([(1.45, 0.62, 0.26, 0.30, 2), (2.1, 0.62, 0.40, 0.46, 2), (3.0, 0.60, 0.42, 0.50, 2), (3.9, 0.56, 0.34, 0.36, 2), (4.75, 0.44, 0.12, 0.10, 2)], 4)
    o.append(hull(bub, 'verriere' if skin == 'peau' else 'calcine', 24))
    for z in (2.05, 3.75):
        s = min(bub, key=lambda q: abs(q[0] - z))
        ring = hull([(z - 0.05, s[1], s[2] + 0.014, s[3] + 0.014, 2), (z + 0.05, s[1], s[2] + 0.014, s[3] + 0.014, 2)], skin, 24)
        o.append(cut(ring, hull([(z - 0.2, s[1], s[2] - 0.02, s[3] - 0.02, 2), (z + 0.2, s[1], s[2] - 0.02, s[3] - 0.02, 2)], skin, 24)))
    o.append(hull(smooth_line([(-3.0, 0.42, 0.10, 0.10, 2), (-2.0, 0.46, 0.32, 0.30, 2), (0.4, 0.50, 0.46, 0.46, 2), (1.5, 0.56, 0.42, 0.44, 2), (1.95, 0.60, 0.36, 0.40, 2)]), skin, 20))
    # Entrées d'air : caisson évidé, lèvre fine, couloir noir.
    inl = smooth_line([(-1.4, -0.12, 0.34, 0.44, 4), (0.6, -0.14, 0.36, 0.47, 5), (2.0, -0.15, 0.355, 0.475, 6)], 2)
    for s in (1, -1):
        c = hull(inl, skin, 28)
        bend(c, lambda x, y, z: (x + 1.05, y, z + (y + 0.62) * 0.35 * (1 if z > 1.9 else 0)))
        cut(c, bend(hull([(0.9, -0.15, 0.26, 0.36, 5), (2.8, -0.15, 0.325, 0.445, 6)], 'dark', 28), lambda x, y, z: (x + 1.05, y, z)))
        apex = wing((0.70, 4.3, 0.4), (1.62, 1.1, 0.4), (0.075, 0.035), skin, (0.06, 0.02), n=4)
        det = [c, apex, bx(1.18, 1.21, -0.72, -0.60, -0.6, 0.6, skin, 0.004), bx(0.30, 0.42, 0.40, 0.44, 4.95, 5.35, 'dark', 0)]
        o += det if s > 0 else []
        if s < 0: [bpy.data.objects.remove(d) for d in det]
    base = o[-4:]
    o += [mirror_x(d) for d in base]
    o += [tube([(0.33, -0.12, 5.6), (0.50, -0.16, 5.65), (0.52, -0.16, 5.95)], [0.014, 0.012, 0.006], 'alu', 6), bx(-0.012, 0.012, -0.95, -0.70, 1.2, 1.6, 'radome', 0.004)]
    return o


def jet_back(skin='peau', torn=False):
    st = smooth_line([(-6.2, -0.05, 1.12, 0.52, 3.2), (-4.6, -0.05, 1.18, 0.58, 3.4), (-2.6, -0.03, 1.20, 0.66, 3.4), (-0.6, -0.02, 1.18, 0.74, 3.0)])
    mk = lambda g: hull([(z, y, w + g, h + g, e) for z, y, w, h, e in st], skin, 36)
    b = paint_under(seams_z(mk(0), (-5.6, -4.3, -3.2, -1.8), 0, mk), 0, 'ventre' if skin == 'peau' else skin)
    for z in (-2.5, -3.7):
        for s in (-1, 1): cut(b, bx(s * 0.62 - 0.22, s * 0.62 + 0.22, 0.560 if z < -3 else 0.590, 0.9, z - 0.30, z + 0.30, 'dark', 0)) if False else None
    o = [b]
    for s in (-1, 1):
        # Tuyère : volets imbriqués, intérieur sombre.
        noz = lathe([(-6.95, 0.375), (-6.95, 0.395), (-6.55, 0.455), (-6.10, 0.515), (-5.95, 0.52), (-5.95, 0.44), (-6.4, 0.42), (-6.95, 0.375)], (s * 0.62, -0.05, 0), 'z', 40, 'tuyere')
        for i in range(20):
            a = 2 * math.pi * i / 20
            t = box((0, 0.48, -6.5), (0.012, 0.10, 1.1), 'dark')
            bend(t, lambda x, y, z: (x, y + (z + 6.1) * 0.14 + 0.055, z))
            cut(noz, bend(rotate(t, (0, 0, 0), (0, 0, math.degrees(a))), lambda x, y, z, s=s: (x + s * 0.62, y - 0.05, z)))
        o += [noz, lathe([(-6.0, 0), (-6.0, 0.43), (-5.9, 0.43), (-5.9, 0)], (s * 0.62, -0.05, 0), 'z', 24, 'dark'), lathe([(-6.35, 0), (-6.30, 0.07), (-6.0, 0.13), (-6.0, 0)], (s * 0.62, -0.05, 0), 'z', 16, 'tuyere'),
              lathe([(-6.12, 0.525), (-6.12, 0.545), (-5.2, 0.60), (-5.2, 0.45), (-6.0, 0.45), (-6.12, 0.525)], (s * 0.62, -0.05, 0), 'z', 36, 'alu')]
        for r in (0.18, 0.28, 0.38): o.append(tube([(s * 0.62 + r * math.cos(2 * math.pi * i / 20), -0.05 + r * math.sin(2 * math.pi * i / 20), -6.05) for i in range(20)], 0.012, 'tuyere', 5, True))
    fin = wing((0, -3.0, -5.9), (2.5, -5.2, -6.3), (0.085, 0.030), skin, stand=True)
    cut(fin, bx(-0.3, 0.3, 0.15, 2.05, -5.62, -5.605, 'dark', 0), bx(-0.3, 0.3, 2.05, 2.065, -5.9, -4.0, 'dark', 0))
    fin = [fin, bx(-0.05, 0.05, 2.12, 2.22, -6.55, -5.3, 'radome', 0.02)]
    tail = wing((1.05, -4.6, -6.5), (3.1, -6.35, -7.3), (0.072, 0.024), skin)
    for s in (1, -1):
        for f in fin:
            o.append(bend(copy(f), lambda x, y, z, s=s: tuple(Vector((s * 1.0, 0.35, 0)) + unity_rot((0, 0, -s * 16)) @ Vector((s * x, y, z)))))
            if s < 0: o[-1].data.flip_normals()  # le miroir retourne les faces
        o.append(tail if s > 0 else mirror_x(tail))
    for f in fin: bpy.data.objects.remove(f)
    for q in o:
        if sum(p.area * (1) for p in q.data.polygons) and q.data.polygons: pass
    return o


def jet_wing(skin='peau', arms=True):
    """Aile droite."""
    w = wing((1.05, 1.0, -3.6), (5.1, -1.9, -3.4), (0.135, 0.040), skin, (0, -0.12), n=8)
    # Volets, aileron, bec : joints creusés.
    def groove(a, b, w_=0.014):
        d = Vector((b[0] - a[0], 0, b[1] - a[1]))
        t = box((0, 0, 0), (w_, 0.6, d.length), 'dark')
        return bend(t, lambda x, y, z, q=unity_rot((0, math.degrees(math.atan2(d.x, d.z)), 0)): tuple(Vector(((a[0] + b[0]) / 2, 0, (a[1] + b[1]) / 2)) + q @ Vector((x, y, z))))
    core = wing((1.05, 1.0, -3.6), (5.1, -1.9, -3.4), (0.125, 0.032), skin, (0, -0.12), n=8)
    for a, b in (((1.2, -2.95), (4.6, -2.90)), ((3.1, -2.92), (3.1, -3.8)), ((4.6, -2.90), (4.6, -3.8)), ((1.3, 0.42), (5.0, -2.12)), ((2.2, 0.2), (2.2, -2.95)), ((3.9, -1.3), (3.9, -2.92)), ((1.05, -1.2), (5.05, -2.5))):
        g = groove(a, b); cut(g, copy(core)); cut(w, g)
    bpy.data.objects.remove(core)
    o = [paint_under(w, 0, 'ventre' if skin == 'peau' else skin)]
    if arms:
        for x, y, z0, z1, r in ((5.16, -0.13, -4.0, -0.75, 0.064), (3.0, -0.50, -3.2, 0.5, 0.098)):
            o.append(lathe([(z0, 0), (z0, r * 0.8), (z0 + 0.1, r), (z1 - 0.55, r), (z1 - 0.30, r * 0.85), (z1 - 0.10, r * 0.45), (z1, 0)], (x, y, 0), 'z', 18, 'missile'))
            o.append(lathe([(z1 - 0.95, r * 1.01), (z1 - 0.95, r * 1.02), (z1 - 0.88, r * 1.02), (z1 - 0.88, r * 1.01)], (x, y, 0), 'z', 18, 'laque.jaune'))
            for i in range(4):
                for z, c, h in ((z0 + 0.22, 0.34, r * 2.0), (z1 - 0.75, 0.20, r * 1.7)):
                    f = _fin(c, h); o.append(bend(rotate(f, (0, 0, 0), (0, 0, 45 + i * 90)), lambda a, b, d, x=x, y=y, z=z: (a + x, b + y, d + z)))
        o += [bevel(side([(-0.75, -0.10, 0.03), (-0.95, -0.42, 0.03), (-2.55, -0.42, 0.03), (-2.75, -0.10, 0.03)], 2.955, 3.045, 'radome'), 0.012, 2), bx(5.08, 5.16, -0.17, -0.09, -3.2, -1.6, 'radome', 0.01)]
    return o


def _fin(c, h): return side([(-c / 2, 0.02), (-c / 2, h), (0.0, h), (c / 2, 0.02)], -0.005, 0.005, 'missile')


def jet():
    Piece('Sky/Jet', *jet_front(), *jet_back(), *(w for o in jet_wing() for w in (o, mirror_x(o))))


# ---------- Cargo ----------

def cargo():
    st = smooth_line([(-15.0, 1.15, 0.12, 0.25, 2), (-12.5, 0.85, 0.75, 0.85, 2.1), (-9.0, 0.45, 1.55, 1.60, 2.2), (-4.0, 0.0, 2.1, 2.1, 2.2), (2.0, 0.0, 2.1, 2.1, 2.2), (9.0, 0.0, 2.1, 2.1, 2.2), (11.6, -0.10, 1.75, 1.72, 2.1), (13.2, -0.28, 0.98, 0.98, 2.0), (13.9, -0.36, 0.10, 0.12, 2.0)], 4)
    mk = lambda g: hull([(z, y, w + g, h + g, e) for z, y, w, h, e in st], 'peau', 44)
    b = seams_z(mk(0), (-10.8, -7.5, -4.2, -1.0, 2.2, 5.6, 9.0, 10.6), 0, mk, 0.022)
    # Vitres du poste : bandeau découpé à fleur.
    def glaze(objs):
        out = []
        for t in objs:
            k = mk(0.012); cut(k, mk(-0.05)); out.append(intersect(t, k)); out[-1].data.materials.clear(); out[-1].data.materials.append(material('verriere'))
        return out
    panes = []
    for s in (-1, 1):
        for i, (a, c) in enumerate(((0.05, 0.62), (0.68, 1.22))): panes.append(front([(s * a, 0.62), (s * c, 0.58), (s * c * 0.94, 1.02), (s * a, 1.10)], 11.6, 13.6, 'verriere'))
        panes.append(side([(12.05, 0.55, 0.05), (12.0, 1.0, 0.05), (11.35, 1.1, 0.05), (11.3, 0.55, 0.05)], s * 0.9, s * 2.3, 'verriere'))
        panes.append(side([(11.2, 0.55, 0.05), (11.2, 1.1, 0.05), (10.75, 1.1, 0.05), (10.75, 0.55, 0.05)], s * 0.9, s * 2.3, 'verriere'))
        for z in (7.5, 4.0, 0.5, -3.0): panes.append(cyl((s * 2.0, 0.55, z), 0.17, 0.8, 'x', 16, 'verriere'))
    o = [paint_under(b, 0, 'ventre')] + glaze(panes)
    # Porte d'équipage et rampe : joints.
    for s in (1,):
        ring = side([(9.4, -1.2, 0.1), (9.4, 0.7, 0.1), (8.5, 0.7, 0.1), (8.5, -1.2, 0.1)], 1.2, 2.6, 'dark'); cut(ring, side([(9.375, -1.175, 0.08), (9.375, 0.675, 0.08), (8.525, 0.675, 0.08), (8.525, -1.175, 0.08)], 1.0, 2.8, 'dark')); cut(ring, mk(-0.012)); cut(b, ring)
    w = wing((0.0, 4.0, -0.9), (19.5, 2.7, 0.4), (0.36, 0.12), 'peau', (1.95, 2.45), n=8)
    core = wing((0.0, 4.0, -0.9), (19.5, 2.7, 0.4), (0.345, 0.105), 'peau', (1.95, 2.45), n=8)
    for a, c in (((2.2, 0.25), (19.4, 1.02)), ((12.6, 0.6), (12.6, -1)), ((7.6, 0.4), (7.6, -1)), ((2.2, 3.2), (19.4, 2.3)), ((8.0, 0.4), (8.0, 3.4)), ((13.5, 0.4), (13.5, 3.4))):
        d = Vector((c[0] - a[0], 0, c[1] - a[1])); t = box((0, 0, 0), (0.025, 3, d.length), 'dark')
        bend(t, lambda x, y, z, q=unity_rot((0, math.degrees(math.atan2(d.x, d.z)), 0)): tuple(Vector(((a[0] + c[0]) / 2, 2.1, (a[1] + c[1]) / 2)) + q @ Vector((x, y, z))))
        cut(t, copy(core)); cut(w, t)
    bpy.data.objects.remove(core)
    t = wing((0.0, -11.2, -14.4), (7.6, -12.7, -14.2), (0.17, 0.06), 'peau', (1.15, 1.35), n=4)
    cut(t, bx(0.6, 7.3, 0.5, 2.0, -13.55, -13.53, 'dark', 0))
    o += [paint_under(w, 0, 'ventre'), mirror_x(w), t, mirror_x(t)]
    fin = wing((0.9, -9.0, -14.6), (7.6, -13.0, -15.4), (0.21, 0.08), 'peau', stand=True, n=5); cut(fin, bx(-1, 1, 1.6, 7.2, -14.05, -14.03, 'dark', 0)); o.append(fin)
    for s in (1, -1): o.append(hull(smooth_line([(-3.2, -1.45, 0.10, 0.15, 2.5), (-1.8, -1.45, 0.42, 0.55, 3), (3.2, -1.45, 0.42, 0.55, 3), (4.6, -1.45, 0.10, 0.12, 2.5)]), 'peau', 20)); bend(o[-1], lambda x, y, z, s=s: (x + s * 2.05, y, z))
    for x in (-10.4, -5.4, 5.4, 10.4):
        y = 1.72 + abs(x) * 0.026
        n = lathe([(-0.4, 0), (0.2, 0.28), (1.2, 0.55), (3.2, 0.64), (4.8, 0.60), (5.35, 0.46), (5.40, 0.40), (5.36, 0)], (x, y, 0), 'z', 26, 'ventre')
        n = seams_z(n, (2.2, 3.6, 4.7), 0, lambda g, x=x, y=y: lathe([(-0.4, 0), (0.2, 0.28 + g), (1.2, 0.55 + g), (3.2, 0.64 + g), (4.8, 0.60 + g), (5.35, 0.46 + g), (5.45, 0)], (x, y, 0), 'z', 26, 'ventre'), 0.02)
        cut(n, bx(x - 0.24, x + 0.24, y - 0.62, y - 0.40, 4.7, 5.8, 'dark', 0.0))
        o += [n, lathe([(5.40, 0), (5.40, 0.30), (5.75, 0.25), (6.0, 0.13), (6.12, 0)], (x, y, 0), 'z', 22, 'radome'), tube([(x + 0.55, y - 0.15, 2.6), (x + 0.68, y - 0.2, 1.9), (x + 0.70, y - 0.22, 1.2)], 0.10, 'tuyere', 10)]
    Piece('Sky/Cargo', *o)
    blades = []
    for i in range(4):
        b = wing((0.12, 0.10, -0.10), (2.05, 0.09, -0.07), (0.035, 0.012), 'radome', n=6)
        bend(b, lambda x, y, z: (x, y * math.cos(R(50 - x * 18)) - z * math.sin(R(50 - x * 18)), y * math.sin(R(50 - x * 18)) + z * math.cos(R(50 - x * 18))))
        tip = bx(1.88, 2.06, -0.1, 0.1, -0.15, 0.15, 'laque.jaune', 0)
        b = [b]; bpy.data.objects.remove(tip)
        blades += [rotate(q, (0, 0, 0), (0, 0, i * 90)) for q in b]
    Piece('Sky/Helice0', *blades)


# ---------- Épave ----------

def tear(objs, z, sign, seed, skin):
    """Coupe déchirée en dents, bord ouvert : tout ce qui dépasse z part."""
    rng = random.Random(seed)
    ring = []
    n = 34
    prof = [z + rng.uniform(-0.45, 0.25) for _ in range(n)]
    v = [(4.0 * math.cos(2 * math.pi * i / n), 4.0 * math.sin(2 * math.pi * i / n), prof[i]) for i in range(n)] + [(4.0 * math.cos(2 * math.pi * i / n), 4.0 * math.sin(2 * math.pi * i / n), z + sign * 9) for i in range(n)] + [(0, 0, z), (0, 0, z + sign * 9)]
    f = []
    for i in range(n):
        j = (i + 1) % n
        f += [(i, j, n + j, n + i), (2 * n, j, i), (2 * n + 1, n + i, n + j)]
    t = atelier._obj('déchirure', v, f, 'calcine')
    for o in objs: cut(o, copy(t), exact=False)
    bpy.data.objects.remove(t)
    return objs


def crumple(objs, seed, amp=0.05, freq=1.3):
    """Tôle froissée."""
    for o in objs: bend(o, lambda x, y, z: tuple(Vector((x, y, z)) + amp * Vector((mnoise.noise(Vector((x, y, z)) * freq + Vector((seed, 0, 0))), mnoise.noise(Vector((x, y, z)) * freq + Vector((0, seed, 5))), 0.5 * mnoise.noise(Vector((x, y, z)) * freq + Vector((9, 0, seed)))))))
    return objs


def ribs(z0, z1, w, h, n, y=0.0):
    """Cadres et lisses mis à nu dans la cassure."""
    o = []
    for i in range(n):
        z = lerp(z0, z1, i / max(1, n - 1)); r = hull([(z - 0.02, y, w, h, 2.8), (z + 0.02, y, w, h, 2.8)], 'alu', 24)
        o.append(cut(r, hull([(z - 0.1, y, w - 0.09, h - 0.09, 2.8), (z + 0.1, y, w - 0.09, h - 0.09, 2.8)], 'alu', 24)))
    for k in range(9):
        a = 2 * math.pi * k / 9
        o.append(tube([(w * 0.95 * math.cos(a), y + h * 0.95 * math.sin(a), z0 - 0.15), (w * 0.95 * math.cos(a), y + h * 0.95 * math.sin(a), z1 + 0.05 * (k % 3))], 0.018, 'alu', 5))
    return o


def cables(rng, z, way, w, h, n=7):
    """Faisceaux souples : tenus à la paroi, ils sortent de la cassure, pendent et finissent effilochés."""
    o = []
    for i in range(n):
        a = rng.uniform(0.05, 0.95) * math.pi if i % 3 else rng.uniform(-0.25, 1.25) * math.pi
        x0, y0 = 0.84 * w * math.cos(a), 0.84 * h * math.sin(a); L, hang = rng.uniform(0.45, 1.05), rng.uniform(0.35, 0.8); side_ = rng.uniform(-0.25, 0.25)
        for k in range(rng.randint(2, 4)):
            r = rng.choice((0.009, 0.013, 0.020)); dx, dy = rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03); q = rng.uniform(0.75, 1.1); p = [(x0 + dx, y0 + dy, z - way * 0.9), (x0 + dx, y0 + dy, z - way * 0.35)]
            for j in range(1, 7): t = j / 6 * q; p.append((x0 * (1 - 0.25 * t) + dx * (1 + 2 * t) + side_ * t * t, y0 + dy * (1 + 2 * t) - hang * t ** 2.2, z - way * 0.35 + way * L * (t - 0.35 * t * t) * 1.3))
            o.append(tube(p, r, rng.choice(('gaine', 'gaine', 'laque.rouge', 'gaine', 'isolant')), 6))
            e = Vector(p[-1])
            for _ in range(3): d = Vector((rng.uniform(-1, 1), rng.uniform(-1.4, 0.2), rng.uniform(-0.5, 1) * way)) * 0.06; o.append(tube([tuple(e), tuple(e + d * 0.5), tuple(e + d + Vector((0, -0.01, 0)))], 0.0035, 'alu', 4))
        o.append(lathe([(z - way * 0.55 - 0.02, 0.0), (z - way * 0.55 - 0.02, 0.055), (z - way * 0.55 + 0.02, 0.055), (z - way * 0.55 + 0.02, 0)], (x0, y0, 0), 'z', 8, 'alu'))  # collier
    return o


def innards(rng, z, way, w, h):
    """Dedans : tuyaux le long des parois, isolant brûlé qui pend."""
    o = []
    for a, r, m in ((2.6, 0.045, 'alu'), (0.5, 0.045, 'alu'), (2.2, 0.025, 'laque.rouge'), (0.95, 0.03, 'fonddecale'), (-0.6, 0.035, 'alu'), (3.6, 0.03, 'fonddecale')):
        x, y = 0.80 * w * math.cos(a), 0.80 * h * math.sin(a); k = rng.uniform(0.05, 0.35)
        o.append(tube([(x, y, z - way * 1.2), (x, y, z - way * 0.3), (x * 0.97, y - 0.02, z + way * k * 0.5), (x * 0.88, y - 0.10, z + way * k)], r, m, 9))
    for i in range(9):
        a = rng.uniform(-0.2, 1.2) * math.pi; q = rock((rng.uniform(0.18, 0.42), 0.07, rng.uniform(0.25, 0.55)), 80 + i, 'isolant', 2, 0.6)
        o.append(put(q, (0.86 * w * math.cos(a), 0.86 * h * math.sin(a), z - way * rng.uniform(0.1, 0.8)), (0, 0, math.degrees(a) - 90)))
    return o


def petals(o, z, seed, reach=0.7, amp=0.24):
    """Bord de la cassure retroussé, tantôt dehors, tantôt dedans."""
    def f(x, y, zz):
        k = max(0.0, 1 - abs(zz - z) / reach) ** 1.5; r = math.hypot(x, y) or 1; a = math.atan2(y, x); m = mnoise.noise(Vector((math.cos(a) * 2.6, math.sin(a) * 2.6, seed))) * 1.7 + 0.12
        return x + x / r * m * amp * k, y + y / r * m * amp * k, zz
    return bend(o, f)


def fan(x, y, z, r, way):
    """Entrée d'un réacteur : carter, ailettes, cône."""
    o = [lathe([(z - way * 0.35, r), (z + way * 0.10, r + 0.02), (z + way * 0.10, r - 0.02), (z - way * 0.35, r - 0.035)], (x, y, 0), 'z', 30, 'alu'), lathe([(z - way * 0.10, 0), (z - way * 0.10, r - 0.03), (z - way * 0.12, r - 0.03), (z - way * 0.12, 0)], (x, y, 0), 'z', 24, 'dark'),
         lathe([(z - way * 0.05, 0.10), (z + way * 0.10, 0.075), (z + way * 0.20, 0.0)], (x, y, 0), 'z', 16, 'tuyere')]
    for i in range(22):
        b = bend(box((0, (r + 0.06) / 2, 0), (0.075, r - 0.10, 0.007), 'tuyere'), lambda a, b_, c: (a * math.cos(0.7) - c * math.sin(0.7), b_, a * math.sin(0.7) + c * math.cos(0.7)))
        t = 2 * math.pi * i / 22; o.append(bend(b, lambda a, b_, c, t=t: (x + a * math.cos(t) - b_ * math.sin(t), y + a * math.sin(t) + b_ * math.cos(t), z + c)))
    return o


def wreck():
    rng = random.Random(7)
    f = jet_front(False, 'calcine')
    crumple(f, 3, 0.10)
    hollow = hull([(z, y, w - 0.05, h - 0.05, e) for z, y, w, h, e in NOSE if -9 < z], 'fonddecale'); bend(hollow, lambda x, y, z: (x, y, -1.4 if z <= -0.99 else z * 0.9))
    cut(f[0], hollow)
    tear(f, -0.55, -1, 11, 'calcine')
    f = [o for o in f if len(o.data.polygons)]; petals(f[0], -0.55, 3)
    cone = tear([hull([(z, y, w - 0.01, h - 0.01, e) for z, y, w, h, e in CONE], 'calcine', 24)], 6.75, 1, 5, 'calcine')
    wall_ = hull([(0.92, 0, 0.78, 0.70, 2.4), (0.96, 0, 0.78, 0.70, 2.4)], 'fonddecale', 24); cut(wall_, cyl((0.25, 0.15, 0.94), 0.16, 0.4, 'z', 16, 'dark'), bx(-0.52, -0.12, -0.30, 0.05, 0.8, 1.1, 'dark', 0))
    boxes = [bx(-0.5, -0.05, 0.12, 0.42, 0.55, 0.92, 'fonddecale', 0.01), bx(0.12, 0.48, -0.42, -0.12, 0.50, 0.92, 'calcine', 0.01), bx(-0.2, 0.2, -0.5, -0.36, 0.0, 0.9, 'alu', 0.006)]
    Piece('Sky/EpaveAvant', *f, *cone, wall_, *boxes, *ribs(-0.75, 0.9, 0.76, 0.68, 5), *innards(rng, -0.55, -1, 0.80, 0.72), *cables(rng, -0.55, -1, 0.80, 0.72, 8))
    b = crumple(jet_back('roussi'), 8, 0.08)
    st = [(-5.0, -0.05, 1.06, 0.48, 3.2), (-2.6, -0.03, 1.14, 0.60, 3.4), (0.3, -0.02, 1.12, 0.68, 3.0)]
    cut(b[0], hull(st, 'fonddecale', 30)); tear(b[:1], -1.0, 1, 23, 'calcine'); petals(b[0], -1.0, 8)
    wall_ = hull([(-2.18, -0.03, 1.12, 0.60, 3.3), (-2.14, -0.03, 1.12, 0.60, 3.3)], 'fonddecale', 30); cut(wall_, *[cyl((s * 0.60, -0.05, -2.16), 0.43, 0.4, 'z', 24, 'dark') for s in (-1, 1)])
    Piece('Sky/EpaveArriere', *[o for o in b if len(o.data.polygons)], wall_, *fan(0.60, -0.05, -2.0, 0.43, 1), *fan(-0.60, -0.05, -2.0, 0.43, 1), *ribs(-2.6, -0.95, 1.10, 0.58, 5), *innards(rng, -1.0, 1, 1.12, 0.62), *cables(rng, -1.0, 1, 1.12, 0.62, 9))
    for name, skin, seed in (('AileDebout', 'roussi', 4), ('AileTombee', 'calcine', 9)):
        w = crumple(jet_wing(skin, skin == 'roussi'), seed, 0.07)
        # Emplanture arrachée : longerons à nu.
        r = random.Random(seed); n = 16
        pts = [(0.6, 1.6)] + [(1.15 + r.uniform(0, 0.55), lerp(1.2, -3.8, i / n)) for i in range(n + 1)] + [(0.6, -4.2)]
        cut(w[0], top(pts, -1, 1, 'calcine'))
        spars = [bx(1.05 + r.uniform(0, 0.2), 2.2, -0.085, 0.085, z - 0.03, z + 0.03, 'alu', 0.004) for z in (-0.4, -1.4, -2.4)] + [tube([(1.0, 0.0, z), (1.6, 0.02, z - 0.05)], 0.02, 'gaine', 5) for z in (-0.8, -1.9)]
        Piece('Sky/Epave' + name, *w, *spars)


def crater():
    """Terre labourée et brûlée : bourrelet aux bords irréguliers, mottes, cailloux, tôles."""
    rng = random.Random(7); v, f, m = [], [], 72; rings = [0, 0.9, 1.7, 2.4, 3.0, 3.5, 4.0, 4.5, 5.0, 5.5, 6.1, 6.8]
    prof = [0.22, 0.20, 0.20, 0.22, 0.28, 0.35, 0.38, 0.30, 0.18, 0.07, -0.02, -0.30]
    def at(i, k):
        a = 2 * math.pi * k / m; c, s = math.cos(a), math.sin(a); r = rings[i] * (1 + (0.24 * mnoise.noise(Vector((c * 1.6, s * 1.6, 1.5))) + 0.10 * mnoise.noise(Vector((c * 5, s * 5, 7)))) * (rings[i] / 6.8) ** 2)
        q = Vector((c * r, s * r, 3.3)); g = mnoise.noise(q * 1.1) * 0.13 + mnoise.noise(q * 2.7) * 0.09 + mnoise.noise(q * 6) * 0.04
        return (c * r, prof[i] + g * (0.25 if i >= 10 else 0.7 if i == 9 else 1), s * r)
    v = [at(i, k) for i in range(len(rings)) for k in range(m)]
    for i in range(len(rings) - 1):
        for k in range(m): f.append((i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k))
    ground = atelier._obj('terre', v, f, 'cratere')
    if sum(p.normal.z * p.area for p in ground.data.polygons) < 0: ground.data.flip_normals()
    H = lambda x, z: min((( p[0] - x) ** 2 + (p[2] - z) ** 2, p[1]) for p in v)[1]
    o = [ground]
    for i in range(90):
        a, r, s = rng.uniform(0, 6.28), rng.uniform(2.6, 7.0), rng.uniform(0.06, 0.34) * rng.uniform(0.6, 1); x, z = math.cos(a) * r, math.sin(a) * r
        o.append(put(rock((s * 1.2, s * 0.75, s), 200 + i, 'cratere', 2 if s > 0.2 else 1, 0.6, 0.45), (x, max(H(x, z), 0 if r > 5.6 else -1) + s * 0.10, z), (rng.uniform(-30, 30), rng.uniform(0, 360), rng.uniform(-30, 30))))
    for i in range(34):
        a, r = rng.uniform(0, 6.28), rng.uniform(2.6, 7.4); w_, d = rng.uniform(0.15, 0.75), rng.uniform(0.12, 0.45); x_, z_ = math.cos(a) * r, math.sin(a) * r
        p = top([(rng.uniform(-w_, -w_ * 0.4), -d), (rng.uniform(0, w_), -d * rng.uniform(0.5, 1)), (w_, d * rng.uniform(0.2, 1)), (rng.uniform(-0.2, 0.4) * w_, d), (-w_, d * rng.uniform(0, 0.8))], -0.006, 0.006, rng.choice(['roussi', 'calcine', 'alu', 'calcine']))
        slice_z(p, -w_ * 0.4, 0, w_ * 0.4, axis='x'); c = rng.uniform(0.1, 0.8)
        q = unity_rot((rng.uniform(-22, 22), rng.uniform(0, 360), rng.uniform(-22, 22))); y_ = max(H(x_, z_), 0 if r > 5.6 else -1) + 0.02
        o.append(bend(p, lambda x, y, z: tuple(Vector((x_, y_, z_)) + q @ Vector((x, y + c * x * x, z)))))
    Piece('Sky/EpaveTerre', *o)


MARKS_ = [['417', 4.25, 0.02, 0.30, 1, 0], ['VALDRIE', 1.0, 0.20, 0.15, 1, 0], ['<cadre>', 2.35, -0.12, 0.20, 2, 0], ['DANGER', 2.35, -0.12, 0.075, 2, 0], ['NE PAS MARCHER', -2.9, 0.18, 0.055, 1, 0],
          ['VLD', -5.05, 1.55, 0.36, 1, 0], ['417', -5.45, 2.0, 0.20, 1, 0], ['<O>', -3.4, 0.02, 0.42, 2, 0], ['<O>', -3.4, 0.02, 0.24, 1, 0], ['<|>', -3.4, 0.02, 0.24, 2, 0]]


ALL = dict(Jet=(jet, 2048), Cargo=(cargo, 2048), Epave=(wreck, 2048), EpaveTerre=(crater, 2048))


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    for a in [a for a in args if a != 'essai'] or list(ALL):
        clean(); ALL[a][0]()
        if a == 'Epave' :
            place = {'Avant': (0, 0, 4), 'Arriere': (0, 0, -3), 'AileDebout': (4, 0, 0), 'AileTombee': (-10, 0, 0)}
            for p in Piece.all: p.at = Vector(place[p.name[9:]])
        make('Avion_' + a, ALL[a][1], engraving=marks('Avion', -7.0, 7.0, -0.9, 3.1, MARKS_, 300) if a in ('Jet', 'Epave') else None, bake_it=not trial, samples=16, views=[dict(yaw=40, pitch=22), dict(yaw=-140, pitch=16), dict(yaw=80, pitch=5)], res=(1400, 800))


if __name__ == '__main__': main()
