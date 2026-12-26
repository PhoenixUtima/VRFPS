"""Gant tactique droit, doigts tendus, dans le repère de la racine de HandSkeleton.cs (mêmes articulations, mêmes rayons). Le gauche en est le miroir, fait par le jeu, comme les liaisons aux os.
  bl.sh gant.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

ATELIER.update(zoom=1.0, edge=0.0008, round=0.0005, ao=0.010, dust=(0.020, 0.018, 0.014))
look('gantissu', (0.030, 0.032, 0.036), 0.88, cloth=1, wear=0.10, worn=(0.07, 0.07, 0.07), grain=0.00022, scale=3200, var=0.16)
look('gantmaille', (0.018, 0.019, 0.022), 0.92, cloth=1, wear=0.05, grain=0.00040, scale=1700, var=0.14)
look('gantcuir', (0.105, 0.098, 0.086), 0.74, wear=0.40, worn=(0.20, 0.185, 0.155), grain=0.00030, scale=2000, var=0.30)
look('gantcuirfin', (0.055, 0.053, 0.050), 0.70, wear=0.45, worn=(0.13, 0.12, 0.10), grain=0.00025, scale=2200, var=0.25)
look('gantplaque', (0.022, 0.023, 0.025), 0.50, wear=0.75, worn=(0.115, 0.112, 0.105), grain=0.00016, scale=1700, var=0.14)
look('gantfil', (0.115, 0.110, 0.098), 0.85, cloth=1, wear=0.0, grain=0.0002, scale=5000, var=0.2)
look('velcro', (0.014, 0.014, 0.015), 0.98, wear=0.0, grain=0.0006, scale=3000, var=0.12)

# ---------- Squelette (copie de HandSkeleton.cs) ----------
PALM = Vector((0.031, -0.004, -0.012))
KNUCKLES = [(-0.001, 0.0285, 0.040), (0.001, 0.009, 0.044), (-0.001, -0.010, 0.041), (-0.004, -0.0275, 0.033)]
SPLAY = [3.5, 0, -3.5, -8]
LEN = [(0.037, 0.0215, 0.018), (0.040, 0.0245, 0.019), (0.0375, 0.023, 0.018), (0.0295, 0.0172, 0.0156)]
RAD = [(0.0103, 0.0095, 0.0087), (0.0107, 0.0099, 0.0090), (0.0101, 0.0094, 0.0086), (0.0091, 0.0084, 0.0078)]


def frame(at, fwd, up):
    f = Vector(fwd).normalized(); r = Vector(up).cross(f).normalized(); u = f.cross(r)
    return Matrix(((r.x, u.x, f.x, at[0]), (r.y, u.y, f.y, at[1]), (r.z, u.z, f.z, at[2]), (0, 0, 0, 1)))


CHAINS = []
for i in range(4):
    a = R(SPLAY[i]); CHAINS.append((frame(PALM + Vector(KNUCKLES[i]), (0, math.sin(a), math.cos(a)), (1, 0, 0)), LEN[i], RAD[i], 0.86))
THUMB = (frame(PALM + Vector((-0.004, 0.022, -0.034)), (-0.30, 0.30, 0.90), (0.55, 0.80, 0.05)), (0.0405, 0.029, 0.0246), (0.0128, 0.0112, 0.0103), 0.88)
P0 = Matrix.Translation(PALM)


def loft(m, rings, e, mat, seg=24):
    """rings : (z, demi-largeur x, demi-largeur y, décalage y) dans le repère m."""
    sp = lambda v: math.copysign(abs(v) ** e, v)
    v, f = [], []
    for r in rings:
        z, ax, by = r[:3]; oy = r[3] if len(r) > 3 else 0; ox = r[4] if len(r) > 4 else 0
        for k in range(seg):
            a = 2 * math.pi * k / seg; v.append(tuple(m @ Vector((ox + ax * sp(math.cos(a)), oy + by * sp(math.sin(a)), z))))
    n = len(rings)
    for i in range(n - 1):
        for k in range(seg): f.append((i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k))
    f += [tuple(range(seg))[::-1], tuple(range((n - 1) * seg, n * seg))]
    return atelier._obj('loft', v, f, mat)


def finger(chain, thumb=False):
    m, L, Rr, last = chain
    total, r = sum(L), []
    joints = [0, L[0], L[0] + L[1], total]
    radii = [Rr[0], Rr[1], Rr[2], Rr[2] * last]
    for i in range(5): a = math.pi / 2 * (1 - i / 4); r.append((-Rr[0] * math.sin(a), max(0.0004, Rr[0] * math.cos(a))))
    for j in range(3):
        for k in range(1, 9):
            t = k / 8; w = radii[j] + (radii[j + 1] - radii[j]) * t
            r.append((joints[j] + L[j] * t, w * (1 - 0.075 * math.sin(math.pi * t))))
    for i in range(1, 7): a = math.pi / 2 * i / 6; r.append((total + radii[3] * math.sin(a), max(0.0004, radii[3] * math.cos(a))))
    rings = []
    for z, w in r:
        tip = max(0, (z - joints[2] - L[2] * 0.3) / (L[2] * 0.7 + radii[3]))
        rings.append((z, w * (1.0 + 0.03 * tip), w * (1.0 - 0.10 * tip * tip), -w * 0.06 * tip))
    return loft(m, rings, 0.92, 'gantissu', 20)


def body():
    rings = []
    for i in range(22):
        t = i / 21; z = -0.054 + 0.102 * t
        end = (1 - abs(2 * t - 1) ** 3.2) ** (1 / 3.2) if 0 < t < 1 else 0.02
        s = min(1, t * 1.6); s = s * s * (3 - 2 * s)
        rings.append((z, max(0.0006, (0.0165 - 0.0025 * t) * end), max(0.0006, (0.034 + 0.0085 * s) * end)))
    parts = [loft(P0, rings, 0.66, 'gantissu', 32)] + [finger(c) for c in CHAINS] + [finger(THUMB)]
    wrist = [(-0.0895, 0.0225, 0.0310), (-0.080, 0.0228, 0.0312), (-0.070, 0.0212, 0.0296), (-0.062, 0.0205, 0.0290), (-0.052, 0.0205, 0.0300), (-0.040, 0.0180, 0.0330), (-0.030, 0.0120, 0.0300)]
    parts.append(loft(P0, wrist, 0.88, 'gantissu', 28))
    # Coussins : éminence du pouce, bord de la main, peau entre pouce et index.
    def blob(at, r, s, m=P0):
        o = ball((0, 0, 0), 1.0, 'gantissu', 16); return bend(o, lambda x, y, z: tuple(m @ Vector((at[0] + x * r * s[0], at[1] + y * r * s[1], at[2] + z * r * s[2]))))
    parts += [blob((-0.0085, 0.0155, -0.020), 0.015, (0.62, 0.95, 1.5)), blob((-0.0085, -0.0225, -0.014), 0.013, (0.65, 0.95, 1.9)), blob((-0.006, 0.026, 0.002), 0.013, (0.55, 0.85, 1.6))]
    o = join(*parts)
    m = o.modifiers.new('r', 'REMESH'); m.mode, m.voxel_size, m.adaptivity = 'VOXEL', 0.00085, 0
    apply(o)
    m = o.modifiers.new('s', 'SMOOTH'); m.factor, m.iterations = 0.5, 5
    apply(o)
    # Plis du tissu : en travers des articulations (dessus) et au poignet.
    inv = [(c[0].inverted(), c) for c in CHAINS + [THUMB]]
    def fold(x, y, z):
        p = Vector((x, y, z)); q = p - PALM; d = 0.0; n = Vector((0, 0, 0))
        for k, (iv, c) in enumerate(inv):
            l = iv @ p; r0 = c[2][0]
            if l.z < (0.012 if k == 4 else -0.004) or math.hypot(l.x, l.y) > r0 * 1.35: continue
            j1, j2 = c[1][0], c[1][0] + c[1][1]
            for j in (j1, j2):
                g = math.exp(-((l.z - j) / 0.0055) ** 2); up = l.y / r0
                d += -0.00042 * g * (0.5 + 0.5 * math.cos((l.z - j + 0.0006 * math.sin(l.x * 700)) * 2 * math.pi / 0.0030)) * (0.55 + 0.45 * abs(up))
            d += 0.00025 * mnoise.noise(p * 190)
            n = (c[0].to_3x3() @ Vector((l.x, l.y, 0))).normalized(); break
        else:
            n = Vector((q.x, q.y * 0.35, 0)).normalized()
            g = math.exp(-((q.z + 0.047) / 0.011) ** 2)
            d += -0.0011 * g * (0.5 + 0.5 * math.sin(q.z * 1150 + 2.2 * mnoise.noise(Vector((q.y * 45, q.x * 45, 1)))))
            d += 0.0007 * mnoise.noise(p * 75)
        return tuple(p + n * d)
    bend(o, fold)
    return o


def decimate(o, count):
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, count / tris(o)); return apply(o)


class Skin:
    """Projette des pièces cousues sur la surface du gant."""
    def __init__(self, o):
        me = o.data; self.t = BVHTree.FromPolygons([Vector((v.co.x, v.co.z, v.co.y)) for v in me.vertices], [tuple(p.vertices) for p in me.polygons])

    def hit(self, m, u, v, axis, sign):
        """Point de la surface vu depuis le côté « sign » de l'axe (0 : x, 1 : y) du repère m ; u : l'autre axe, v : z."""
        at = Vector((sign * 0.05, u, v)) if axis == 0 else Vector((u, sign * 0.05, v))
        way = Vector((-sign, 0, 0)) if axis == 0 else Vector((0, -sign, 0))
        p, n, _, _ = self.t.ray_cast(m @ at, m.to_3x3() @ way)
        if p is None:
            p, n, _, _ = self.t.find_nearest(m @ Vector((0, u, v) if axis == 0 else (u, 0, v)))
        if n.dot(m.to_3x3() @ way) > 0: n = -n
        return p, n

    def patch(self, m, pts, h, mat, axis=1, sign=1, cell=0.004, extra=None, b=0.0006, seg=4):
        """Pièce de contour pts (u, v[, rayon]) épaisse de h."""
        o = front(pts, -0.0009, h, mat, seg)
        us, vs = [p[0] for p in pts], [p[1] for p in pts]
        if b: bevel(o, min(b, h * 0.6), 1, 60)
        k = lambda a, c: [a + cell * i for i in range(1, int((c - a) / cell) + 1)]
        slice_z(o, *k(min(us), max(us)), axis='x'); slice_z(o, *k(min(vs), max(vs)), axis='y')
        bm = bmesh.new(); bm.from_mesh(o.data)  # le dessous, contre le tissu, ne se voit jamais
        bmesh.ops.delete(bm, geom=[q for q in bm.faces if all(v.co.y < -0.00085 for v in q.verts)], context='FACES')
        bm.to_mesh(o.data); bm.free()
        def f(x, y, z):
            p, n = self.hit(m, x, y, axis, sign)
            return tuple(p + n * (z + (extra(x, y) if extra and z > 0 else 0)))
        return bend(o, f)

    def seam(self, m, line, mat='gantfil', r=0.00042, axis=1, sign=1, lift=0.0002, closed=False):
        pts = []
        for u, v in line: p, n = self.hit(m, u, v, axis, sign); pts.append(tuple(p + n * lift))
        return tube(pts, r, mat, 3, closed)


def inset(pts, d):
    c = Vector((sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)))
    out = []
    for i in range(len(pts)):
        a, p, b = (Vector(pts[(i + k) % len(pts)][:2]) for k in (-1, 0, 1))
        n1 = Vector((-(p - a).y, (p - a).x)).normalized(); n2 = Vector((-(b - p).y, (b - p).x)).normalized()
        if n1.dot(c - p) < 0 and n2.dot(c - p) < 0: n1, n2 = -n1, -n2
        out.append((p + (n1 + n2) * d / max(0.5, 1 + n1.dot(n2)), pts[i][2] if len(pts[i]) > 2 else 0))
    return [(p.x, p.y, max(0, r - d)) for p, r in out]


def dense(pts, step=0.003):
    ring = fillet(pts, 3); out = []
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]; n = max(1, int((b - a).length / step))
        out += [tuple(a.lerp(b, k / n)) for k in range(n)]
    return out


def main():
    trial = 'essai' in sys.argv
    clean()
    b = body(); s = Skin(b); o = []
    decimate(b, 6600)
    # Doigts : cuir dessous d'un bout à l'autre, coussins dessus, coutures de côté.
    for i, (m, L, Rr, last) in enumerate(CHAINS + [THUMB]):
        th = i == 4; end = sum(L); w = Rr[1]
        z0 = 0.031 if th else 0.010
        under = [(-w * 0.74, z0, 0.004), (w * 0.74, z0, 0.004), (w * 0.72, end - 0.002, 0.004), (w * 0.42, end + 0.0052, 0.003), (-w * 0.42, end + 0.0052, 0.003), (-w * 0.72, end - 0.002, 0.004)]
        o.append(s.patch(m, under, 0.00065, 'gantcuirfin' if i in (0, 4) else 'gantcuir', 1, -1, 0.0042, b=0.0003))
        o.append(s.seam(m, dense(inset(under, 0.0013), 0.0065), axis=1, sign=-1, lift=0.0006, closed=True))
        if i in (0, 4):  # bout tactile
            tip = [(-w * 0.55, end - 0.010, 0.003), (w * 0.55, end - 0.010, 0.003), (w * 0.5, end + 0.001, 0.003), (w * 0.30, end + 0.0045, 0.002), (-w * 0.30, end + 0.0045, 0.002), (-w * 0.5, end + 0.001, 0.003)]
            o.append(s.patch(m, tip, 0.0011, 'gantcuir', 1, -1, 0.0035, b=0.0003))
        for j in range(2):
            if th and j == 0: a0, a1 = 0.022, L[0] - 0.005
            else: a0 = (0.0125 if j == 0 else L[0] + 0.0055); a1 = L[0] - 0.0055 if j == 0 else L[0] + L[1] - 0.0050
            r = Rr[j]; ww = r * (0.62 if j == 0 else 0.55)
            pad = [(-ww, a0, 0.0025), (ww, a0, 0.0025), (ww * 0.92, a1, 0.0025), (-ww * 0.92, a1, 0.0025)]
            h = 0.0022 if j == 0 else 0.0016
            ribs = lambda x, y, a0=a0, a1=a1, ww=ww: 0.0009 * max(0, 1 - (x / ww) ** 2) * (1 if (y - a0) * 1000 % 5.0 > 1.4 else -0.2)
            o.append(s.patch(m, pad, h, 'gantplaque', 1, 1, 0.0032, ribs if j == 0 else None, b=0.0007))
    # Paume : grande pièce de cuir, renforts au talon et au pli du pouce.
    palm = [(-0.027, -0.038, 0.006), (0.004, -0.038, 0.006), (0.0035, -0.020, 0.010), (0.013, 0.004, 0.012), (0.027, 0.018, 0.006), (0.030, 0.034, 0.005), (-0.031, 0.027, 0.006), (-0.0345, 0.000, 0.012)]
    o.append(s.patch(P0, palm, 0.0008, 'gantcuir', 0, -1, 0.0045, b=0.0003)); o.append(s.seam(P0, dense(inset(palm, 0.0016), 0.0065), axis=0, sign=-1, lift=0.0008, closed=True))
    for q in ([(-0.0255, -0.036, 0.005), (-0.010, -0.036, 0.005), (-0.012, 0.000, 0.006), (-0.0325, 0.002, 0.006)], [(-0.031, 0.013, 0.004), (0.026, 0.0195, 0.004), (0.0275, 0.0315, 0.004), (-0.030, 0.0255, 0.004)]):
        o.append(s.patch(P0, q, 0.0019, 'gantcuirfin', 0, -1, 0.004, b=0.0005)); o.append(s.seam(P0, dense(inset(q, 0.0015), 0.0065), axis=0, sign=-1, lift=0.0019, closed=True))
    # Dos : maille aérée, coque des jointures, étiquette.
    back = [(-0.029, -0.038, 0.006), (0.027, -0.038, 0.006), (0.034, 0.012, 0.006), (-0.034, 0.010, 0.006)]
    o.append(s.patch(P0, back, 0.0009, 'gantmaille', 0, 1, 0.005, b=0.0003)); o.append(s.seam(P0, dense(back, 0.0065), axis=0, sign=1, lift=0.0008, closed=True))
    guard = [(-0.0330, 0.016, 0.006), (-0.022, 0.0175, 0.004), (0.020, 0.0215, 0.004), (0.0325, 0.0215, 0.005), (0.0330, 0.043, 0.006), (0.020, 0.0480, 0.006), (0.000, 0.0490, 0.007), (-0.020, 0.0455, 0.007), (-0.0325, 0.037, 0.006)]
    def bumps(u, v):
        h = 0.0
        for k in range(4): h = max(h, 0.0046 * math.exp(-((u - KNUCKLES[k][1]) / 0.0062) ** 4 - ((v - KNUCKLES[k][2] + 0.004) / 0.0105) ** 4))
        edge = 0.0005 if abs(v - 0.0235) < 0.001 else 0
        return h - edge
    o.append(s.patch(P0, guard, 0.0022, 'gantplaque', 0, 1, 0.0030, bumps, b=0.0009))
    tag = [(-0.012, -0.022, 0.002), (0.012, -0.022, 0.002), (0.012, -0.008, 0.002), (-0.012, -0.008, 0.002)]
    o.append(s.patch(P0, tag, 0.0021, 'gantplaque', 0, 1, 0.004, b=0.0005))
    label = text('PHX', (0, 0, 0), 0.0070, 'gantcuir', 0.0004)
    def lay(x, y, z): p, n = s.hit(P0, x, -0.015 + y, 0, 1); return tuple(p + n * (0.0021 + max(0, z)))
    o.append(bend(label, lay))
    # Poignet : sangle, velcro, languette, ourlets.
    band = lambda z0, z1, x, y, mat, h=0.0011: loft(P0, [(z0, x - 0.002, y - 0.002), (z0, x + h * 0.6, y + h * 0.6), (z0 + 0.0008, x + h, y + h), (z1 - 0.0008, x + h, y + h), (z1, x + h * 0.6, y + h * 0.6), (z1, x - 0.002, y - 0.002)], 0.88, mat, 28)
    o += [band(-0.0785, -0.0560, 0.0225, 0.0312, 'gantissu', 0.0008), band(-0.0920, -0.0870, 0.0226, 0.0311, 'gantcuirfin', 0.0010)]
    strap = [(-0.022, -0.0775, 0.003), (0.0225, -0.0775, 0.006), (0.0225, -0.0570, 0.006), (-0.022, -0.0570, 0.003)]
    s2 = Skin(o[-2])
    o.append(s2.patch(P0, strap, 0.0019, 'gantcuirfin', 0, 1, 0.004, b=0.0005)); o.append(s2.seam(P0, dense(inset(strap, 0.0016), 0.0065), axis=0, sign=1, lift=0.0019, closed=True))
    hook = [(0.0125, -0.0750, 0.002), (0.0205, -0.0750, 0.003), (0.0205, -0.0595, 0.003), (0.0125, -0.0595, 0.002)]
    o.append(s2.patch(P0, hook, 0.0024, 'gantplaque', 0, 1, 0.004, b=0.0004))
    o.append(tube([tuple(PALM + Vector(p)) for p in ((-0.0215, -0.005, -0.088), (-0.0250, -0.005, -0.094), (-0.0258, -0.001, -0.0995), (-0.0258, 0.004, -0.0995), (-0.0250, 0.008, -0.094), (-0.0215, 0.008, -0.088))], 0.0014, 'gantfil', 6))
    p = Piece('Held/Gant', b, *o)
    make('Main_Gant', 2048, bake_it=not trial, sharp=48, views=[dict(yaw=65, pitch=18), dict(yaw=-75, pitch=10), dict(yaw=20, pitch=50)], res=(1300, 900))


if __name__ == '__main__': main()
