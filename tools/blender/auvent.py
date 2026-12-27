"""Architecture du stand : auvent, magasin (pièce + meubles), écran de la salle de préparation, séparateurs, projecteurs, panneaux de distance.
Cotes de RangeDecor.cs, ShopBuilder.cs, SceneBuilder.cs, RangeLighting.cs.
  bl.sh auvent.py [Auvent Magasin Rayons Ecran Tablette Panneaux] [essai]
"""
import os, sys, mathutils
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from stand import cs, bolt, plank, lerp
from planque import dial, screwz, label, zcase, put, crate
from equip import ribbon

for n, c in dict(Vert=(0.10, 0.12, 0.075), Bois=(0.26, 0.17, 0.09), Noir=(0.05, 0.05, 0.05), Tube=(0.9, 0.85, 0.7), Beton=(0.34, 0.33, 0.31), Brique=(0.26, 0.10, 0.065), Enduit=(0.42, 0.40, 0.36)).items(): look(n, c, 0.6)
PAD = 0.015
RF, RB, RX, FY, BY, PX, PF, PB = 1.7, -4.6, 9.9, 3.15, 2.9, 9.3, 1.35, -4.2
roof = lambda z: BY + (FY - BY) * (z - RB) / (RF - RB)
SL = math.degrees(math.atan2(FY - BY, RF - RB))


def ibeam(c, length, h, w, rot, mat, stiff=()):
    """Profilé laminé, congés compris, axe z. stiff : raidisseurs."""
    t = max(0.008, h * 0.06); q = t * 0.35; r = t * 1.2
    pts = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, -h / 2 + t), (q, -h / 2 + t, r), (q, h / 2 - t, r), (w / 2, h / 2 - t), (w / 2, h / 2), (-w / 2, h / 2), (-w / 2, h / 2 - t), (-q, h / 2 - t, r), (-q, -h / 2 + t, r), (-w / 2, -h / 2 + t)]
    o = [front(pts, -length / 2, length / 2, mat, 2)]
    for z in stiff: o += [bx(s * q if s > 0 else -w / 2 + 0.004, w / 2 - 0.004 if s > 0 else -q, -h / 2 + t, h / 2 - t, z - 0.004, z + 0.004, mat, 0) for s in (-1, 1)]
    return put(o, c, rot)


def nut(x, y, z, axis='y', out=1, r=0.012, mat='Vert'):
    d = dict(x=(out, 0, 0), y=(0, out, 0), z=(0, 0, out))[axis]
    at = lambda k: (x + d[0] * k, y + d[1] * k, z + d[2] * k)
    return [cyl(at(0.002), r * 1.55, 0.004, axis, 10, mat), cyl(at(0.008), r, 0.010, axis, 6, mat)]


def sheeting(x0, x1, za, zb, fy, mat, period=0.2, amp=0.018, t=0.0012, sheet=1.0):
    """Tôle ondulée : plaques qui se recouvrent, l'une au-dessus de l'autre, vis à rondelle sur les creux."""
    o, x, k = [], x0, 0
    while x < x1 - 1e-6:
        e = min(x1, x + sheet + period * 0.5); n = int(round((e - x) / period * 8)); lift = 0.0022 * (k % 2)
        v, f = [], []
        for i in range(n + 1):
            u = x + (e - x) * i / n; w = amp * math.sin(u / period * 2 * math.pi)
            for z in (za, zb):
                for s in (0, t): v.append((u, fy(z) + w + s + lift, z))
        for i in range(n):
            a, b = i * 4, i * 4 + 4
            f += [(a + 1, a + 3, b + 3, b + 1), (a, b, b + 2, a + 2), (a, a + 1, b + 1, b), (a + 2, b + 2, b + 3, a + 3)]
        f += [(0, 2, 3, 1), (n * 4, n * 4 + 1, n * 4 + 3, n * 4 + 2)]
        o.append(atelier._obj('tole', v, f, mat)); x += sheet; k += 1
    return o


def canopy():
    G = 'Vert'; o = sheeting(-RX, RX, RB, RF, lambda z: roof(z), G)
    zs = [RB + 0.25, -3.1, -1.75, -0.4, 0.75, RF - 0.25]
    # Pannes en Z sous la tôle, chevrons en I, poutres sur poteaux.
    for z in zs:
        y = roof(z) - 0.020; b = side([(z - 0.022, y - 0.052), (z - 0.002, y - 0.052), (z - 0.002, y), (z + 0.022, y), (z + 0.022, y - 0.004), (z + 0.002, y - 0.004), (z + 0.002, y - 0.056), (z - 0.022, y - 0.056)], -RX + 0.02, RX - 0.02, G, 1); o.append(b)
        for i in range(50): x = -RX + 0.15 + i * 0.4; o.append(lathe([(0, 0), (0, 0.011), (0.003, 0.010), (0.004, 0.005), (0.009, 0.005), (0.010, 0)], (x, roof(z) + 0.0185, z), 'y', 6, G)) if x < RX else None
    mid = (RF + RB) / 2; ln = (RF - RB - 0.2) / math.cos(R(SL))
    for x in (-PX, -PX / 2, 0, PX / 2, PX): o += ibeam((x, roof(mid) - 0.078 - 0.075, mid), ln, 0.15, 0.09, (-SL, 0, 0), G, (PF - mid, PB - mid))
    for z in (PF, PB):
        yt = roof(z) - 0.078 - 0.150; h = yt - 0.3
        o += ibeam((0, yt - 0.15, z), PX * 2 + 0.4, 0.3, 0.15, (0, 90, 0), G, (-PX, -PX / 2, 0, PX / 2, PX))
        for x in (-PX, PX):
            for a in (-0.05, 0.05):
                for b in (-0.05, 0.05): o += nut(x + a, yt - 0.018, z + b, 'y', -1, 0.010)
            # poteau en H, platine, goussets, boulons d'ancrage
            o += ibeam((x, (h + PAD) / 2, z), h - PAD, 0.15, 0.15, (90, 0, 0), G)
            o += [bx(x - 0.16, x + 0.16, PAD, PAD + 0.018, z - 0.16, z + 0.16, G, 0.002), bx(x - 0.10, x + 0.10, h - 0.014, h, z - 0.09, z + 0.09, G, 0.001)]
            for a in (-0.125, 0.125):
                for b in (-0.125, 0.125): o += nut(x + a, PAD + 0.018, z + b, 'y', 1, 0.014)
            for s in (-1, 1): o.append(front([(x + s * 0.076, PAD + 0.018), (x + s * 0.150, PAD + 0.018), (x + s * 0.076, PAD + 0.13)], z - 0.005, z + 0.005, G, 1))
            for s in (-1, 1):
                if abs(x + s * 0.6) > PX: continue
                b = box((0, 0, 0), (0.055, 0.92, 0.055), G); bevel(b, 0.004); o += put(b if isinstance(b, list) else [b], (x + s * 0.37, h - 0.33, z), (0, 0, -s * 45))
                for q in ((x + s * 0.09, h - 0.62), (x + s * 0.66, h - 0.05)): o.append(front([(q[0] - 0.08, q[1] - 0.05), (q[0] + 0.08, q[1] - 0.05), (q[0] + 0.08, q[1] + 0.05), (q[0] - 0.08, q[1] + 0.05)], z - 0.034, z - 0.028, G, 1)); o += nut(q[0], q[1], z - 0.034, 'z', -1, 0.010)
    # Contreventement en câble, rives, gouttière et descentes.
    for x0, x1 in ((-PX, -PX / 2), (PX / 2, PX)):
        for a, b in ((x0, x1), (x1, x0)): o.append(tube([(a, roof(PF) - 0.12, PF), (b, roof(PB) - 0.12, PB)], 0.007, G, 5))
    for s in (-1, 1): o.append(side([(RB, roof(RB) - 0.085), (RF, roof(RF) - 0.085), (RF, roof(RF) + 0.045), (RB, roof(RB) + 0.045)], min(s * RX, s * (RX + 0.012)), max(s * RX, s * (RX + 0.012)), G, 1))
    o.append(bx(-RX - 0.012, RX + 0.012, FY - 0.125, FY + 0.040, RF, RF + 0.010, G, 0)); o.append(bx(-RX - 0.012, RX + 0.012, FY + 0.030, FY + 0.042, RF - 0.10, RF + 0.012, G, 0))
    g = [(RB - 0.005, BY - 0.02), (RB - 0.005, BY - 0.13, 0.03), (RB - 0.125, BY - 0.13, 0.05), (RB - 0.125, BY - 0.035), (RB - 0.133, BY - 0.035), (RB - 0.133, BY - 0.138, 0.055), (RB + 0.003, BY - 0.138, 0.032), (RB + 0.003, BY - 0.02)]
    o.append(side(g, -RX - 0.02, RX + 0.02, G, 4))
    for i in range(17): x = -RX + 0.3 + i * 1.206; o.append(bx(x - 0.012, x + 0.012, BY - 0.036, BY - 0.030, RB - 0.13, RB + 0.0, G, 0))
    for x in (-PX, PX):
        o.append(tube([(x, BY - 0.13, RB - 0.065), (x, BY - 0.24, RB - 0.065), (x, BY - 0.36, PB - 0.13), (x, 0.24, PB - 0.13), (x, 0.13, PB - 0.17), (x, 0.09, PB - 0.27)], 0.038, G, 10))
        for y in (0.6, 1.6, 2.35): o.append(bx(x - 0.046, x + 0.046, y - 0.014, y + 0.014, PB - 0.175, PB - 0.07, G, 0.003))
    # Chemin de câbles et boîte de dérivation qui vont aux projecteurs.
    o.append(tube([(-PX + 0.05, 2.0, PF + 0.10), (-PX + 0.05, roof(0.9) - 0.26, PF + 0.10), (-PX + 0.05, roof(0.9) - 0.10, 0.95), (-6, roof(0.9) - 0.10, 0.93), (6.9, roof(0.9) - 0.10, 0.93)], 0.011, G, 7))
    return o


# ---------- Magasin ----------
W, D, H, DOOR = 9.0, 7.0, 3.0, 3.4
X, Z = W / 2, D / 2
ORDER = ['Vert', 'Bois', 'Noir', 'Tube', 'Beton', 'Brique', 'Enduit']


def flaking(length, height, seed, more, place, t=0.011, step=0.055):
    """Enduit usé sur un mur de brique : il reste surtout en haut, tombe par plaques vers le bas. place(u, y, d) : point du mur, d vers la pièce.
    more : 0 presque nu, 1 presque entier."""
    us = [-0.001] + [length * i / round(length / step) for i in range(round(length / step) + 1)] + [length + 0.001]
    ys = [-0.001] + [height * i / round(height / step) for i in range(round(height / step) + 1)] + [height + 0.001]
    def field(i, j):
        if i in (0, len(us) - 1) or j in (0, len(ys) - 1): return -1.0
        u, y = us[i], ys[j]; q = lambda k, o: mathutils.noise.noise(Vector((u * k + seed * 7.3, y * k + o, seed * 1.7)))
        return 1.5 * q(0.95, 0) + 0.55 * q(3.1, 9) + 0.22 * q(9.0, 4) + 0.075 * q(27, 2) + (more - 0.5) * 1.6 + 0.75 * min(1.0, y / 1.5) - 0.35
    f = [[field(i, j) for j in range(len(ys))] for i in range(len(us))]; nxt = {}
    def cross(a, b):
        (i, j), (k, l) = sorted((a, b)); p, q = f[i][j], f[k][l]; w = p / (p - q)
        return (round(us[i] + (us[k] - us[i]) * w, 5), round(ys[j] + (ys[l] - ys[j]) * w, 5))
    for i in range(len(us) - 1):
        for j in range(len(ys) - 1):
            c = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; up = [f[x][y] > 0 for x, y in c]
            # Enduit à gauche du trait ; deux coins opposés : deux morceaux séparés.
            for k in range(4):
                if up[k] and not up[(k + 1) % 4]:
                    m = k
                    while up[m] and up[(m - 1) % 4]: m = (m - 1) % 4
                    nxt.setdefault(cross(c[k], c[(k + 1) % 4]), []).append(cross(c[(m - 1) % 4], c[m]))
    loops = []
    while nxt:
        at = start = next(iter(nxt)); run = []
        while at in nxt:
            run.append(at); to = nxt[at].pop()
            if not nxt[at]: del nxt[at]
            at = to
            if at == start: break
        area = sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(run, run[1:] + run[:1])) / 2
        if len(run) > 2 and abs(area) > 0.006: loops.append(run)
    cu = bpy.data.curves.new('enduit', 'CURVE'); cu.dimensions, cu.fill_mode, cu.extrude = '2D', 'BOTH', t / 2
    for run in loops:
        sp = cu.splines.new('POLY'); sp.points.add(len(run) - 1); sp.use_cyclic_u = True
        for q, (u, y) in zip(sp.points, run): q.co = (u, y, 0, 1)
    c = bpy.data.objects.new('enduit', cu); bpy.context.scene.collection.objects.link(c); bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(c.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(c)
    return atelier._obj('enduit', [place(v.co.x, v.co.y, v.co.z + t / 2) for v in me.vertices], [tuple(q.vertices) for q in me.polygons if min(me.vertices[k].co.z for k in q.vertices) > -t / 2 + 1e-6 or max(me.vertices[k].co.z for k in q.vertices) > 0], 'Enduit')


def shop():
    """La pièce : quatre murs de brique sous un enduit usé, comme la planque et la ville ; charpente et toit d'acier."""
    G, N, K, T = 'Vert', 'Noir', 'Brique', 0.12
    o = [bx(-W / 2 - 0.15, W / 2 + 0.15, PAD - 0.2, PAD, 0.75 - (D + 1.5) / 2, 0.75 + (D + 1.5) / 2, 'Beton', 0.012)]
    o += [bx(-X - T / 2, X + T / 2, 0, H, -Z - T / 2, -Z + T / 2, K, 0)]
    w = (W - DOOR) / 2; xi, zi = X - T / 2, Z - T / 2
    for s in (-1, 1):
        o += [bx(*sorted((s * xi, s * (X + T / 2))), 0, H, -zi, zi, K, 0)]
        a, b = sorted((s * DOOR / 2, s * (X + T / 2))); o += [bx(a, b, 0, H, zi, Z + T / 2, K, 0)]
        # montant de porte en U et ses boulons
        x = s * (DOOR / 2 - 0.02); o.append(bx(x - 0.045, x + 0.045, 0, H * 0.84, Z - 0.085, Z + 0.085, N, 0.006, seg=2))
        for y in (0.25, 0.9, 1.55, 2.2): o += nut(x - s * 0.045, y, Z + 0.04, 'x', -s, 0.009, N) + nut(x - s * 0.045, y, Z - 0.04, 'x', -s, 0.009, N)
        o.append(bx(x - 0.09, x + 0.09, PAD, PAD + 0.012, Z - 0.12, Z + 0.12, N, 0.002))
    y0 = PAD + 0.002; high = H - y0
    o += [flaking(2 * zi, high, 11, 0.62, lambda u, y, d: (xi - d, y0 + y, -zi + u)), flaking(2 * zi, high, 37, 0.55, lambda u, y, d: (-xi + d, y0 + y, -zi + u)), flaking(2 * xi, high, 41, 0.45, lambda u, y, d: (-xi + u, y0 + y, -zi + d))]
    for s, seed in ((-1, 23), (1, 29)):
        a = DOOR / 2 + 0.03 if s > 0 else -xi
        o += [flaking(xi - DOOR / 2 - 0.03, high, seed, 0.50, lambda u, y, d: (a + u, y0 + y, zi - d)), flaking(xi - DOOR / 2 - 0.03, high, seed + 30, 0.55, lambda u, y, d: (a + u, y0 + y, Z + T / 2 + d))]
    # bandeau de l'enseigne, linteau, toit, fermes
    o += [bx(-DOOR / 2, DOOR / 2, H * 0.84, H, Z - T / 2, Z + T / 2, K, 0), bx(-DOOR / 2, DOOR / 2, H * 0.84 - 0.06, H * 0.84, Z - 0.085, Z + 0.085, N, 0.005)]
    for y in (H * 0.84 + 0.022, H - 0.022): o.append(bx(-DOOR / 2 + 0.03, DOOR / 2 - 0.03, y - 0.008, y + 0.008, Z + T / 2 - 0.001, Z + T / 2 + 0.010, N, 0.002))
    hw, z0, z1 = W / 2 + 0.25, 0.15 - (D + 0.8) / 2, 0.15 + (D + 0.8) / 2
    o += [bx(-hw, hw, H, H + 0.03, z0, z1, G, 0)] + sheeting(-hw, hw, z0 - 0.02, z1 + 0.02, lambda z: H + 0.085, G, 0.2, 0.018, 0.0014, 1.2)
    o += [bx(-hw - 0.012, hw + 0.012, H - 0.01, H + 0.115, z - 0.006, z + 0.006, G, 0.002) for z in (z0 - 0.02, z1 + 0.02)] + [bx(x - 0.006, x + 0.006, H - 0.01, H + 0.115, z0 - 0.02, z1 + 0.02, G, 0.002) for x in (-hw - 0.006, hw + 0.006)]
    z = -Z + 1.0
    while z < Z:
        o += ibeam((0, H - 0.075, z), W - 0.12, 0.14, 0.08, (0, 90, 0), N, (-X + 0.3, 0, X - 0.3))
        for s in (-1, 1):
            o.append(front([(s * (X - 0.06), H - 0.14), (s * (X - 0.06), H - 0.42), (s * (X - 0.09), H - 0.42), (s * (X - 0.36), H - 0.14)], z - 0.004, z + 0.004, N, 1)); o.append(bx(min(s * (X - 0.06), s * (X - 0.070)), max(s * (X - 0.06), s * (X - 0.070)), H - 0.46, H - 0.14, z - 0.05, z + 0.05, N, 0.001))
        z += 1.67
    for x in (-3.2, 0, 3.2): o.append(bx(x - 0.02, x + 0.02, H - 0.012, H - 0.001, -Z, Z, N, 0))
    # réglettes à deux tubes, sous leur réflecteur
    for s in (-1, 1):
        x = s * 2.2; o.append(front([(x - 0.13, H - 0.225), (x - 0.125, H - 0.225), (x - 0.055, H - 0.175), (x + 0.055, H - 0.175), (x + 0.125, H - 0.225), (x + 0.13, H - 0.225), (x + 0.06, H - 0.168), (x + 0.06, H - 0.150), (x - 0.06, H - 0.150), (x - 0.06, H - 0.168)], -1.62, 0.82, N, 1))
        for d in (-0.045, 0.045):
            o.append(lathe([(-1.565, 0), (-1.565, 0.0130), (0.765, 0.0130), (0.765, 0)], (x + d, H - 0.205, 0), 'z', 12, 'Tube'))
            for zz in (-1.585, 0.785): o.append(bx(x + d - 0.017, x + d + 0.017, H - 0.225, H - 0.175, zz - 0.012, zz + 0.012, N, 0.003))
        for zz in (-1.3, 0.5): o.append(tube([(x, H - 0.15, zz), (x, H - 0.005, zz)], 0.004, N, 5))
        o.append(tube([(x, H - 0.155, -0.4), (x + s * 0.03, H - 0.05, -0.38), (x + s * 0.04, H - 0.016, -0.36), (s * (X - 0.09), H - 0.016, -0.36), (s * (X - 0.075), H - 0.05, -0.36), (s * (X - 0.075), 1.45, -0.36)], 0.007, N, 6))
        o.append(bx(min(s * (X - 0.06), s * (X - 0.095)), max(s * (X - 0.06), s * (X - 0.095)), 1.36, 1.46, -0.405, -0.315, N, 0.006))
    return o


def shelves():
    """Meubles et marchandises du magasin."""
    o, rng = [], random.Random(21)
    z = -Z
    # Comptoir : lames, plateau épais, plinthe, tapis de tir posé dessus, caisse et balance.
    o += [plank(-1.70, 1.70, 0.955, 1.005, z + 0.44 + i * 0.1035, z + 0.44 + i * 0.1035 + 0.1015, 'chene.x', i) for i in range(6)]
    o += [bx(-1.65 + i * 0.1100, -1.65 + (i + 1) * 0.1100 - 0.002, 0.08, 0.955, z + 0.955, z + 0.972, 'chene.y', 0.003) for i in range(30)] + [bx(-1.65, 1.65, 0.08, 0.955, z + 0.47, z + 0.955, 'dark', 0), bx(-1.66, 1.66, PAD, 0.085, z + 0.46, z + 0.955, 'tole', 0.003)]
    o += [bx(s * 1.655 - 0.022, s * 1.655 + 0.022, PAD, 0.955, z + 0.945, z + 0.985, 'tole', 0.003) for s in (-1, 1)] + [bx(-1.67, 1.67, 0.930, 0.956, z + 0.955, z + 0.992, 'chene.x', 0.004)]
    o += [bx(-0.55, 0.55, 1.005, 1.0095, z + 0.52, z + 0.94, 'caoutchouc', 0.001)]
    reg = [bx(-0.18, 0.18, 0, 0.11, -0.17, 0.17, 'plastique', 0.010, seg=2), side([(-0.12, 0.11), (0.10, 0.11), (0.03, 0.24, 0.01), (-0.12, 0.24, 0.01)], -0.17, 0.17, 'plastique', 3), bx(-0.15, 0.15, 0.03, 0.085, 0.165, 0.176, 'tole', 0.003), bx(-0.03, 0.03, 0.053, 0.062, 0.174, 0.184, 'zinc', 0.002)]
    for i in range(4):
        for j in range(5): k = bevel(box((0, 0, 0), (0.032, 0.022, 0.010), 'laque.creme' if j < 4 else 'laque.rouge'), 0.003); reg += put([k], (-0.10 + j * 0.044, 0.130 + i * 0.026, 0.092 - i * 0.0148), (28, 0, 0))
    o += put(reg, (1.18, 1.005, z + 0.70), (0, 8, 0))
    o += put([bx(-0.11, 0.11, 0, 0.006, -0.15, 0.15, 'papier', 0.001), bx(-0.115, 0.115, 0.006, 0.010, -0.155, 0.155, 'laque.noir', 0.001), rotate(bx(-0.11, 0.11, 0.010, 0.012, -0.15, 0.15, 'papier', 0), (0, 0, 0), (0, 2, 0))], (-1.15, 1.005, z + 0.72), (0, -14, 0))
    # Établi de peinture (+x).
    bxx, bz = X - 0.42, -0.2
    o += [bevel(bx(bxx - 0.35 + i * 0.1168, bxx - 0.35 + (i + 1) * 0.1168 - 0.002, 0.865, 0.910, bz - 1.15, bz + 1.15, 'brut.z', 0), 0.004, 2) for i in range(6)]
    for lz in (-1.25, 0.85):
        for s in (-1, 1): o.append(bx(bxx + s * 0.28 - 0.025, bxx + s * 0.28 + 0.025, PAD, 0.865, lz - 0.025, lz + 0.025, 'tole', 0.005, seg=2)); o += bolt((bxx + s * 0.28 - 0.0255, 0.80, lz), 0.007, 'x', -1)
        o += [bx(bxx - 0.28, bxx + 0.28, 0.825, 0.865, lz - 0.02, lz + 0.02, 'tole', 0.003), bx(bxx - 0.28, bxx + 0.28, 0.20, 0.235, lz - 0.018, lz + 0.018, 'tole', 0.003)]
    o += [bx(bxx - 0.27, bxx + 0.27, 0.235, 0.255, -1.24, 0.84, 'brut.z', 0.003)]
    tz = -0.2; o.append(lathe([(0.910, 0), (0.910, 0.10), (0.918, 0.10), (0.922, 0.045), (0.924, 0.168), (0.930, 0.172), (0.936, 0.170), (0.937, 0.160), (0.9352, 0.155), (0.9352, 0)], (X - 0.52, 0, tz), 'y', 48, 'zinc'))
    for r in (0.05, 0.10): o.append(tube([(X - 0.52 + r * math.cos(R(a)), 0.9354, tz + r * math.sin(R(a))) for a in range(0, 360, 15)], 0.0007, 'noir', 3, True))
    def can(x, zz, c, y=0.910):
        q = [lathe([(0, 0), (0, 0.0305), (0.003, 0.0330), (0.006, 0.0325), (0.150, 0.0325), (0.153, 0.0335), (0.156, 0.0325), (0.170, 0.0230), (0.173, 0.0170), (0.174, 0)], (0, 0, 0), 'y', 22, 'zinc'), lathe([(0.012, 0.0327), (0.012, 0.0330), (0.146, 0.0330), (0.146, 0.0327), (0.012, 0.0327)], (0, 0, 0), 'y', 22, c),
             lathe([(0.156, 0.0300), (0.156, 0.0315), (0.200, 0.0300), (0.204, 0.0270), (0.204, 0), ], (0, 0, 0), 'y', 22, c)]
        return put(q, (x, y, zz), (0, rng.uniform(0, 360), 0))
    for i, c in enumerate(('laque.vert', 'laque.noir', 'laque.jaune', 'laque.gris', 'laque.creme')): o += can(X - 0.22 + rng.uniform(-0.01, 0.01), -1.2 + (1.72 if i > 2 else 0) + i * 0.11, c)
    for i, c in enumerate(('laque.rouge', 'laque.bleu', 'laque.vert', 'laque.noir')): o += can(X - 0.30 + 0.02 * (i % 2), -1.18 + i * 0.085, c, 0.255) if i < 3 else []
    # chiffon, pinceaux dans un pot, ruban, cale à poncer
    rag = cushion(-0.10, 0.10, 0, 0.022, -0.08, 0.08, 'tissu.rouge', 0.010, 0.006, 7, crease=0.012, seed=9); o += put([rag], (X - 0.60, 0.909, -0.95), (0, 24, 0))
    o += [lathe([(0.910, 0), (0.910, 0.036), (1.005, 0.038), (1.005, 0.035), (0.916, 0.033), (0.916, 0)], (X - 0.24, 0, 0.18), 'y', 20, 'zinc')]
    for i in range(4): a = i * 1.7; q = [lathe([(0, 0), (0, 0.004), (0.12, 0.006), (0.15, 0.0045), (0.152, 0.006), (0.170, 0.006), (0.171, 0)], (0, 0, 0), 'y', 8, 'chene.y'), lathe([(0.170, 0), (0.170, 0.0055), (0.195, 0.0068), (0.212, 0.001), (0.212, 0)], (0, 0, 0), 'y', 8, 'ecorce')]; o += put(q, (X - 0.24 + 0.012 * math.cos(a), 0.92, 0.18 + 0.012 * math.sin(a)), (10 * math.cos(a), 0, 10 * math.sin(a)))
    o += [lathe([(0.910, 0.024), (0.910, 0.050), (0.935, 0.050), (0.935, 0.024), (0.910, 0.024)], (X - 0.34, 0, 0.62), 'y', 28, 'ruban'), lathe([(0.935, 0.024), (0.935, 0.042), (0.955, 0.042), (0.955, 0.024), (0.935, 0.024)], (X - 0.335, 0, 0.625), 'y', 28, 'laque.bleu')]
    # panneau perforé et outils
    px = X - 0.068
    o.append(bx(px - 0.006, px, 1.10, 1.66, -1.30, 0.90, 'clair', 0.002))
    for i in range(27):
        for j in range(6): o.append(cyl((px - 0.0064, 1.14 + j * 0.095, -1.26 + i * 0.081), 0.0045, 0.0012, 'x', 6, 'dark'))
    def hook(y, zz): return tube([(px, y + 0.012, zz), (px - 0.030, y + 0.010, zz), (px - 0.036, y + 0.020, zz)], 0.0022, 'zinc', 5)
    for i, zz in enumerate((-1.18, -1.05, -0.92, -0.79)):
        L = 0.16 + 0.03 * i; o += [hook(1.60, zz), lathe([(1.59 - L, 0), (1.59 - L, 0.0035), (1.50, 0.0035), (1.50, 0)], (px - 0.024, 0, zz), 'y', 8, 'chrome'), lathe([(1.50, 0), (1.50, 0.010), (1.51, 0.0135), (1.58, 0.0135), (1.596, 0.009), (1.596, 0)], (px - 0.024, 0, zz), 'y', 12, ['laque.rouge', 'laque.jaune', 'laque.noir', 'laque.bleu'][i])]
    for i, zz in enumerate((-0.62, -0.50, -0.38, -0.27)):  # clés plates
        L = 0.24 - 0.035 * i; r = 0.020 - 0.0025 * i; w = side([(zz - r * 0.45, 1.60 - L), (zz + r * 0.45, 1.60 - L), (zz + r * 0.40, 1.60), (zz - r * 0.40, 1.60)], px - 0.026, px - 0.020, 'chrome', 1); o += [hook(1.60, zz), w, cut(cyl((px - 0.023, 1.60, zz), r, 0.008, 'x', 20, 'chrome'), cyl((px - 0.023, 1.60, zz), r * 0.6, 0.02, 'x', 6, 'dark')), cut(cyl((px - 0.023, 1.60 - L, zz), r * 1.1, 0.007, 'x', 20, 'chrome'), box((px - 0.023, 1.60 - L - r * 0.8, zz), (0.02, r * 1.8, r * 1.0), 'dark'))]
    h = [lathe([(1.30, 0), (1.30, 0.013), (1.42, 0.011), (1.55, 0.010), (1.60, 0.012), (1.60, 0)], (px - 0.030, 0, -0.08), 'y', 12, 'chene.y'), bevel(box((px - 0.030, 1.59, -0.08), (0.026, 0.030, 0.10), 'fonte'), 0.004, 2), hook(1.56, -0.055), hook(1.56, -0.105)]; o += h
    s = side([(0.08, 1.48), (0.52, 1.56), (0.52, 1.585), (0.08, 1.62)], px - 0.020, px - 0.0185, 'chrome', 1); o += [s, bevel(cut(side([(0.50, 1.54, 0.01), (0.64, 1.52, 0.02), (0.65, 1.63, 0.02), (0.50, 1.62, 0.01)], px - 0.030, px - 0.010, 'chene.z', 3), side([(0.54, 1.555, 0.012), (0.62, 1.545, 0.012), (0.625, 1.605, 0.012), (0.54, 1.60, 0.012)], px - 0.05, px + 0.01, 'dark', 3)), 0.003), hook(1.60, 0.36)]
    # Rayonnages : montants perforés, tablettes, caisses, cartons, boîtes de cartouches.
    for s in (-1, 1):
        cx = s * (X - 1.15); zc = z + 0.32
        for a in (-0.74, 0.74):
            for b in (-0.19, 0.19):
                o += [bx(cx + a - 0.018, cx + a + 0.018, PAD, 2.02, zc + b - 0.0015, zc + b + 0.0015, 'tole', 0), bx(cx + a - 0.0015 - 0.0165 * (a > 0) * -1, cx + a + 0.0015 + 0.0165 * (a > 0), PAD, 2.02, zc + b - 0.018, zc + b + 0.018, 'tole', 0)]
                for k in range(16): o.append(cyl((cx + a, 0.12 + k * 0.12, zc + b + 0.0017), 0.0045, 0.0010, 'z', 6, 'dark'))
        for f_ in range(3):
            y = 0.55 + f_ * 0.62
            o += [bx(cx - 0.75, cx + 0.75, y + 0.010, y + 0.0135, zc - 0.21, zc + 0.21, 'tole', 0), *[bx(cx - 0.75, cx + 0.75, y - 0.024, y + 0.012, zc + e * 0.21 - 0.0015, zc + e * 0.21 + 0.0015, 'tole', 0) for e in (-1, 1)]]
            for b in range(3):
                high = 0.20 + 0.07 * ((b + f_ + (1 if s > 0 else 0)) % 3); xx = cx + (b - 1) * 0.46; y0 = y + 0.0145; zz = z + 0.30; k = (b + 2 * f_ + (s > 0)) % 4
                yaw = rng.uniform(-4, 4)
                if k == 0:
                    q = [bevel(bx(-0.18, 0.18, 0, high - 0.03, -0.14, 0.14, 'tole', 0), 0.005, 2), bevel(bx(-0.185, 0.185, high - 0.045, high, -0.145, 0.145, 'tole', 0), 0.005, 2), *[bevel(box((e * 0.10, high - 0.045, 0.147), (0.030, 0.045, 0.007), 'zinc'), 0.002) for e in (-1, 1)], tube([(-0.05, high * 0.45, 0.14), (-0.05, high * 0.45, 0.156), (0.05, high * 0.45, 0.156), (0.05, high * 0.45, 0.14)], 0.004, 'zinc', 6)]
                    t = text(rng.choice(['9 × 19', '5,56', '7,62', 'CAL. 12']), (0.0, high * 0.62, 0.1405), 0.034, 'laque.jaune', 0.0006); q.append(t)
                elif k == 1: q = carton(-0.18, 0.18, 0, high, -0.14, 0.14)
                elif k == 2:
                    q = []; cols = ['laque.rouge', 'laque.bleu', 'laque.vert', 'laque.creme', 'laque.noir']; n = int(high / 0.055)
                    for i in range(n):
                        for j in range(3):
                            for d in range(2):
                                if i == n - 1 and rng.random() < 0.35: continue
                                c = cols[(j + b + f_) % 5]; w = bx(-0.18 + j * 0.121, -0.18 + j * 0.121 + 0.118, i * 0.055, i * 0.055 + 0.0535, -0.138 + d * 0.141, -0.138 + d * 0.141 + 0.137, c, 0.0012, (0, rng.uniform(-1.5, 1.5), 0)); q.append(w)
                                if d == 1: q += [bx(-0.165 + j * 0.121, -0.165 + j * 0.121 + 0.070, i * 0.055 + 0.012, i * 0.055 + 0.040, 0.138, 0.1405, 'papier', 0)]
                else:
                    q = [bx(-0.18, 0.18, 0, 0.014, -0.14, 0.14, 'brut.x', 0.002), *[bx(-0.18, 0.18, 0.014 + i * high / 3.2, 0.014 + (i + 1) * high / 3.2 - 0.006, e * 0.133 - 0.007, e * 0.133 + 0.007, 'brut.x', 0.002) for i in range(3) for e in (-1, 1)], *[bx(e * 0.173 - 0.007, e * 0.173 + 0.007, 0.014 + i * high / 3.2, 0.014 + (i + 1) * high / 3.2 - 0.006, -0.126, 0.126, 'brut.z', 0.002) for i in range(3) for e in (-1, 1)]]
                    for i in range(7): q.append(put([lathe([(0, 0), (0, 0.020), (0.16, 0.022), (0.162, 0)], (0, 0, 0), 'y', 12, ['plastique', 'tole', 'laque.jaune'][i % 3])], (-0.13 + i * 0.043, 0.016, rng.uniform(-0.07, 0.07)), (rng.uniform(-14, 14), 0, rng.uniform(-10, 10)))[0])
                o += put(q, (xx, y0, zz), (0, yaw, 0))
    # Cadre de la glace, extincteur, cible en papier, corbeille.
    gw, gh, gy, gz = 1.2, 2.05, 1.14, 0.55; gx = -X + 0.06 + 0.05
    for s in (-1, 1):
        o += [bx(gx - 0.04, gx + 0.04, gy - gh / 2 - 0.08, gy + gh / 2 + 0.08, gz + s * (gw / 2 + 0.04) - 0.04, gz + s * (gw / 2 + 0.04) + 0.04, 'noir', 0.008, seg=2), bx(gx - 0.04, gx + 0.04, gy + s * (gh / 2 + 0.04) - 0.04, gy + s * (gh / 2 + 0.04) + 0.04, gz - gw / 2, gz + gw / 2, 'noir', 0.008, seg=2)]
        for y in (0.15, 1.14, 2.13): o += bolt((gx + 0.041, y, gz + s * (gw / 2 + 0.04)), 0.006, 'x', 1)
    e = [lathe([(0.02, 0), (0.02, 0.060), (0.04, 0.072), (0.40, 0.072), (0.45, 0.050), (0.47, 0.022), (0.50, 0.020), (0.50, 0)], (0, 0, 0), 'y', 28, 'laque.rouge'), lathe([(0.17, 0.0722), (0.17, 0.0728), (0.32, 0.0728), (0.32, 0.0722), (0.17, 0.0722)], (0, 0, 0), 'y', 28, 'papier'), bevel(box((0, 0.515, 0), (0.030, 0.040, 0.040), 'zinc'), 0.004), rotate(bevel(box((0, 0.548, 0.045), (0.020, 0.008, 0.13), 'laque.noir'), 0.003), (0, 0.54, 0), (-14, 0, 0)), bevel(box((0, 0.520, 0.045), (0.018, 0.007, 0.11), 'laque.noir'), 0.003), tube([(0.016, 0.505, 0), (0.060, 0.500, 0.01), (0.095, 0.42, 0.02), (0.088, 0.25, 0.02), (0.080, 0.17, 0.01)], 0.0085, 'caoutchouc', 8), lathe([(0.09, 0), (0.09, 0.020), (0.17, 0.010), (0.17, 0)], (0.080, 0, 0.01), 'y', 14, 'laque.noir')]
    o += put(e, (-X + 0.15, 0.85, -1.35), (0, 90, 0)); o += [bx(-X + 0.06, -X + 0.075, 1.0, 1.35, -1.40, -1.30, 'laque.rouge', 0.002)]
    # affiche : silhouette de tir, sur le mur de gauche
    ax = -X + 0.062; o.append(bx(ax - 0.001, ax + 0.0012, 1.20, 2.02, -2.75, -2.15, 'papier', 0))
    sil = [(-2.45 + p[0], 1.20 + p[1]) for p in ((-0.20, 0.10), (0.20, 0.10), (0.20, 0.42, 0.05), (0.13, 0.50, 0.03), (0.06, 0.53, 0.02), (0.075, 0.62, 0.05), (0.045, 0.70, 0.04), (-0.045, 0.70, 0.04), (-0.075, 0.62, 0.05), (-0.06, 0.53, 0.02), (-0.13, 0.50, 0.03), (-0.20, 0.42, 0.05))] if False else None
    pts = [(-0.20, 0.10), (0.20, 0.10), (0.20, 0.42, 0.05), (0.13, 0.50, 0.03), (0.06, 0.53, 0.02), (0.075, 0.62, 0.05), (0.045, 0.70, 0.04), (-0.045, 0.70, 0.04), (-0.075, 0.62, 0.05), (-0.06, 0.53, 0.02), (-0.13, 0.50, 0.03), (-0.20, 0.42, 0.05)]
    o.append(side([(-2.45 + p[0], 1.20 + p[1], *p[2:]) for p in pts], ax + 0.001, ax + 0.0018, 'noir', 4))
    for r in (0.05, 0.10): o.append(tube([(ax + 0.0019, 1.52 + r * math.sin(R(a)), -2.45 + r * math.cos(R(a))) for a in range(0, 360, 12)], 0.0011, 'papier', 3, True))
    return o


# ---------- Écran, pupitre, séparateur, projecteur ----------

def screen():
    w, h, foot = 7.2, 2.5, -3.8; x = w / 2 + 0.16; o = []
    o.append(bx(-w / 2 - 0.05, w / 2 + 0.05, -h / 2 - 0.05, h / 2 + 0.05, 0.012, 0.13, 'noir', 0.012))
    for s in (-1, 1):
        o += [bx(-w / 2 - 0.12, w / 2 + 0.12, s * (h / 2 + 0.06) - 0.05, s * (h / 2 + 0.06) + 0.05, -0.04, 0.16, 'tole', 0.010, seg=2), bx(s * (w / 2 + 0.06) - 0.05, s * (w / 2 + 0.06) + 0.05, -h / 2 - 0.11, h / 2 + 0.11, -0.04, 0.16, 'tole', 0.010, seg=2)]
        for i in range(10):
            o += bolt((-w / 2 + 0.2 + i * (w - 0.4) / 9, s * (h / 2 + 0.06), -0.040), 0.009)
            if i < 4: o += bolt((s * (w / 2 + 0.06), -h / 2 + 0.25 + i * (h - 0.5) / 3, -0.040), 0.009)
        o += ibeam((s * x, (foot + h / 2) / 2, 0.22), h / 2 - foot, 0.16, 0.16, (90, 0, 0), 'tole')
        o += [bx(s * x - 0.21, s * x + 0.21, foot, foot + 0.03, 0.01, 0.43, 'tole', 0.003)]
        for a in (-0.16, 0.16):
            for b in (0.06, 0.38): o += nut(s * x + a, foot + 0.03, b, 'y', 1, 0.016, 'zinc')
        leg = bevel(box((0, 0, 0), (0.075, 3.1, 0.075), 'tole'), 0.005, 2); o += put([leg], (s * x, foot + 1.45, 0.72), (-16, 0, 0)); o.append(bx(s * x - 0.12, s * x + 0.12, foot, foot + 0.02, 1.03, 1.29, 'tole', 0.003))
    for y in (-0.6, 0.6): o += ibeam((0, y, 0.21), w + 0.3, 0.12, 0.09, (0, 90, 0), 'tole', (-2.4, 0, 2.4))
    for i in range(6): o.append(bx(-3.0 + i * 1.2 - 0.28, -3.0 + i * 1.2 + 0.28, -1.05, -0.75, 0.125, 0.145, 'clair', 0.004)); o += [bx(-3.0 + i * 1.2 - 0.24, -3.0 + i * 1.2 + 0.24, -1.02 + k * 0.045, -1.00 + k * 0.045, 0.142, 0.150, 'dark', 0) for k in range(6)]
    o.append(tube([(x - 0.4, -1.2, 0.17), (x - 0.15, -1.45, 0.20), (x - 0.09, -1.7, 0.26), (x - 0.09, foot + 0.3, 0.26), (x - 0.05, foot + 0.02, 0.32)], 0.016, 'caoutchouc', 7))
    Piece('Range/LobbyWall', *o)
    # Séparateur : voile de béton préfabriqué, coiffe et socle en tôle, trous de levage.
    o = [bx(-0.04, 0.04, 0.0, 1.555, -2.5, 2.5, 'beton', 0.008, seg=2)]
    for z in (-1.25, 0, 1.25): o += [bx(s * 0.0402 - 0.0012, s * 0.0402 + 0.0012, 0.08, 1.55, z - 0.006, z + 0.006, 'dark', 0) for s in (-1, 1)]
    for z in (-1.9, -0.6, 0.6, 1.9):
        for y in (0.45, 1.15): o += [lathe([(s * 0.0395, 0), (s * 0.0395, 0.022), (s * 0.0415, 0.024), (s * 0.0415, 0.016), (s * 0.0400, 0.014), (s * 0.0400, 0)], (0, y, z), 'x', 14, 'zinc') for s in (-1, 1)]
    cap = front([(-0.05, 1.535), (-0.05, 1.592, 0.008), (0.05, 1.592, 0.008), (0.05, 1.535), (0.046, 1.535), (0.046, 1.575), (-0.046, 1.575), (-0.046, 1.535)], -2.51, 2.51, 'tole', 3); o.append(cap)
    o += [front([(-0.07, 0), (-0.07, 0.012), (-0.045, 0.016), (-0.045, 0.080), (-0.040, 0.080), (-0.040, 0)], -2.51, 2.51, 'tole', 1), front([(0.07, 0), (0.07, 0.012), (0.045, 0.016), (0.045, 0.080), (0.040, 0.080), (0.040, 0)], -2.51, 2.51, 'tole', 1)]
    for z in (-2.2, -1.1, 0, 1.1, 2.2):
        for s in (-1, 1): o += bolt((s * 0.045, 0.055, z), 0.007, 'x', s) + bolt((s * 0.05, 1.555, z), 0.006, 'x', s)
    Piece('Range/Divider', *o, at=(6, 0, 0))
    # Projecteur : corps à ailettes, étrier, verre.
    c = zcase(0.22, 0.16, -0.085, 0.004, 0, 'noir', 0.012, 0.004); cut(c, front([(-0.092, -0.062, 0.006), (0.092, -0.062, 0.006), (0.092, 0.062, 0.006), (-0.092, 0.062, 0.006)], -0.030, 0.02, 'clair', 2))
    o = [c, bx(-0.090, 0.090, -0.060, 0.060, 0.000, 0.0035, 'vitre', 0.001)] + [bx(-0.085, 0.085, -0.066 + i * 0.0147, -0.0635 + i * 0.0147, -0.108, -0.083, 'noir', 0) for i in range(10)]
    o += [bx(s * 0.115 - 0.0025, s * 0.115 + 0.0025, -0.014, 0.014, -0.13, -0.02, 'zinc', 0.001) for s in (-1, 1)] + [bx(-0.1175, 0.1175, -0.014, 0.014, -0.133, -0.128, 'zinc', 0.001)] + [lathe([(s * 0.117, 0), (s * 0.117, 0.013), (s * 0.128, 0.011), (s * 0.128, 0)], (0, 0, -0.040), 'x', 12, 'noir') for s in (-1, 1)]
    o += [screwz(s * 0.102, u * 0.072, -0.0, 0.004) for s in (-1, 1) for u in (-1, 1)]
    for q in o[-4:]: bend(q, lambda x, y, z: (x, y, -z + 0.004))
    Piece('Range/Lamp', *o, at=(0, 3.4, 0))


def tablet():
    """Tablette de terrain sur sa béquille, inclinée de TILT sur l'établi ; origine au centre de l'écran, face vers −z."""
    w, h, tilt = 0.72, 0.45, 18.8; W, H = w + 0.060, h + 0.050; o = []
    shell = zcase(W, H, 0.004, 0.040, 0, 'plastique', 0.034, 0.005)
    cut(shell, front([(-w / 2 - 0.004, -h / 2 - 0.004, 0.010), (w / 2 + 0.004, -h / 2 - 0.004, 0.010), (w / 2 + 0.004, h / 2 + 0.004, 0.010), (-w / 2 - 0.004, h / 2 + 0.004, 0.010)], -0.01, 0.0075, 'plastique', 4)); o.append(shell)
    o.append(bx(-w / 2 - 0.0035, w / 2 + 0.0035, -h / 2 - 0.0035, h / 2 + 0.0035, 0.006, 0.010, 'ecran', 0))
    # Protections de caoutchouc aux quatre coins, à deux crans ; vis de la façade.
    for s in (-1, 1):
        for u in (-1, 1):
            c = [(s * (W / 2 - 0.085), u * (H / 2 - 0.004)), (s * (W / 2 + 0.006), u * (H / 2 - 0.004)), (s * (W / 2 + 0.006), u * (H / 2 - 0.085)), (s * (W / 2 - 0.004), u * (H / 2 - 0.085)), (s * (W / 2 - 0.004), u * (H / 2 + 0.007) - u * 0.030), (s * (W / 2 - 0.085), u * (H / 2 + 0.007))]
            for z0, z1, g in ((-0.001, 0.045, 0.0), (0.012, 0.032, 0.003)):
                o += [bx(*sorted((s * (W / 2 - 0.080 + g), s * (W / 2 + 0.007 + g))), *sorted((u * (H / 2 - 0.006), u * (H / 2 + 0.007 + g))), z0, z1, 'caoutchouc', 0.004, seg=2), bx(*sorted((s * (W / 2 - 0.006), s * (W / 2 + 0.007 + g))), *sorted((u * (H / 2 - 0.080 + g), u * (H / 2 + 0.007 + g))), z0, z1, 'caoutchouc', 0.004, seg=2)]
            o.append(screwz(s * (W / 2 - 0.0125), u * (H / 2 - 0.105), 0.0035, 0.0045))
        o.append(screwz(s * 0.17, H / 2 - 0.0115, 0.0035, 0.0040)); o.append(screwz(s * 0.17, -H / 2 + 0.0115, 0.0035, 0.0040))
    # Façade : objectif et voyant en haut, trois touches à droite, marque en bas.
    o += [lathe([(0.0035, 0.0052), (0.0022, 0.0050), (0.0022, 0.0038), (0.0050, 0.0030), (0.0050, 0), (0.0060, 0), (0.0060, 0.0052), (0.0035, 0.0052)], (0, H / 2 - 0.0120, 0), 'z', 20, 'noir'), bx(0.022, 0.026, H / 2 - 0.0135, H / 2 - 0.0105, 0.0030, 0.0045, 'clair', 0.0005)]
    for i in range(3): o += [bx(W / 2 - 0.019, W / 2 - 0.009, -0.052 + i * 0.040, -0.024 + i * 0.040, 0.0010, 0.0060, 'caoutchouc', 0.002, seg=2), bx(W / 2 - 0.0152, W / 2 - 0.0128, -0.040 + i * 0.040, -0.036 + i * 0.040, 0.0004, 0.0020, 'blancmarque', 0)]
    o.append(label('PHX  T-10', -0.030, -H / 2 + 0.0075, 0.0038, 0.0075))
    # Dos : trappe de batterie, nervures, prise sous son capuchon, dragonne.
    o += [bx(-0.15, 0.15, -0.115, 0.100, 0.038, 0.050, 'plastique', 0.005, seg=2)] + [bx(-0.13, 0.13, -0.092 + i * 0.018, -0.086 + i * 0.018, 0.048, 0.0525, 'plastique', 0.0015) for i in range(9)] + [bx(s * 0.115 - 0.016, s * 0.115 + 0.016, 0.078, 0.092, 0.048, 0.0545, 'zinc', 0.002) for s in (-1, 1)]
    o += [bx(-W / 2 - 0.0035, -W / 2 + 0.004, -0.030, 0.030, 0.012, 0.030, 'caoutchouc', 0.002, seg=2)]
    # Béquille d'acier rabattable : l'arceau part du dos et se pose à plat sur l'établi, dans l'inclinaison de la tablette.
    st, ct = math.sin(R(tilt)), math.cos(R(tilt)); low = -H / 2 - 0.0075
    foot = lambda x, d, up=0.0: (x, low + d * st + up * ct, 0.022 + d * ct - up * st)
    o += [tube([(s * 0.205, 0.045, 0.047), foot(s * 0.205, 0.185, 0.010), foot(s * 0.190, 0.196, 0.0065), foot(s * 0.02, 0.196, 0.0065)], 0.0052, 'zinc', 10) for s in (-1, 1)]
    o += [tube([foot(-0.03, 0.196, 0.0065), foot(0.03, 0.196, 0.0065)], 0.0052, 'zinc', 10), tube([foot(-0.13, 0.196, 0.0070), foot(0.13, 0.196, 0.0070)], 0.0072, 'caoutchouc', 10)]
    for s in (-1, 1): o += [bx(s * 0.205 - 0.016, s * 0.205 + 0.016, 0.030, 0.060, 0.038, 0.0535, 'zinc', 0.002, seg=2), lathe([(s * 0.205 - 0.019, 0), (s * 0.205 - 0.019, 0.006), (s * 0.205 + 0.019, 0.006), (s * 0.205 + 0.019, 0)], (0, 0.045, 0.047), 'x', 14, 'zinc')]
    Piece('Range/LobbyDesk', *o)


def signs():
    o = []
    def board(foot, s, ph):
        sx, sy, st = 0.5 * s, 0.28 * s, 0.012 * s; c = (foot[0], foot[1] + ph + sy * 0.35, foot[2])
        q = front([(-sx / 2, -sy / 2, 0.018 * s), (sx / 2, -sy / 2, 0.018 * s), (sx / 2, sy / 2, 0.018 * s), (-sx / 2, sy / 2, 0.018 * s)], -st / 2, st / 2, 'blanc', 3); bevel(q, 0.0025 * s)
        rim = [tube([(p.x, p.y, -st / 2 + 0.001 * s) for p in fillet([(-sx / 2 + 0.012 * s, -sy / 2 + 0.012 * s, 0.012 * s), (sx / 2 - 0.012 * s, -sy / 2 + 0.012 * s, 0.012 * s), (sx / 2 - 0.012 * s, sy / 2 - 0.012 * s, 0.012 * s), (-sx / 2 + 0.012 * s, sy / 2 - 0.012 * s, 0.012 * s)], 3)], 0.0022 * s, 'noir', 4, True)]
        b = [lathe([(-st / 2, 0), (-st / 2, 0.009 * s), (-st / 2 - 0.004 * s, 0.008 * s), (-st / 2 - 0.005 * s, 0)], (0, u * sy * 0.36, 0), 'z', 8, 'zinc') for u in (-1, 1)]
        put([q] + rim + b, c, (20, 0, 0))
        p = bx(foot[0] - 0.02 * s, foot[0] + 0.02 * s, 0, ph + sy * 0.55, foot[2] + 0.012 * s, foot[2] + 0.052 * s, 'brut.y', 0.004 * s)
        return [q, *rim, *b, p, chunkfoot(foot, s)]
    def chunkfoot(f, s): return lathe([(0, 0), (0, 0.075 * s), (0.010 * s, 0.060 * s), (0.028 * s, 0.030 * s), (0.030 * s, 0)], (f[0], 0, f[2] + 0.032 * s), 'y', 9, 'terre')
    for i, d in enumerate((10, 25, 50, 100, 200)):
        lx = (i - 2) * 3.0; s = min(2.2, max(0.35, d / 30)); o += board((lx - 1.05, 0, 6.5), 1.0, 0.48) + board((lx + 0.45 + 0.28 * s, 0, d - 0.6), s, 0.12 + 0.05 * s)
    Piece('Range/SignBoards', *o)


def main():
    args = sys.argv[sys.argv.index('--') + 1:]; trial = 'essai' in args; todo = [a for a in args if a != 'essai'] or ['Auvent', 'Magasin', 'Rayons', 'Ecran', 'Tablette', 'Panneaux']
    BASE = dict(zoom=0.05, edge=0.003, round=0.002, ao=0.05, dust=(0.09, 0.075, 0.058)); wide = (1200, 750)
    if 'Auvent' in todo:
        clean(); ATELIER.update(BASE); o = canopy(); write_tiled('Range/Canopy', o, ORDER); Piece('c', o[0]); photo('Auvent', baked=False, views=[dict(yaw=205, pitch=-6, at=(6, 2.2, -1), dist=8, lens=28), dict(yaw=-30, pitch=12, at=(0, 2, -1), dist=16, lens=28)], res=wide)
    if 'Magasin' in todo:
        clean(); ATELIER.update(BASE); o = shop(); write_tiled('Range/ShopRoom', o, ORDER); Piece('m', o[0]); photo('Magasin', baked=False, views=[dict(yaw=0, pitch=4, at=(0, 1.5, 0), dist=7.5, lens=24), dict(yaw=160, pitch=2, at=(1, 1.5, 0), dist=3.1, lens=20)], res=wide)
    if 'Rayons' in todo:
        clean(); ATELIER.update(BASE); Piece('Range/ShopProps', *shelves()); make('Stand_Rayons', 4096, bake_it=not trial, views=[dict(yaw=0, pitch=12, at=(2.3, 1.1, -3.1), dist=4.2, lens=32), dict(yaw=-70, pitch=16, at=(4.1, 1.1, -0.2), dist=2.6, lens=32), dict(yaw=20, pitch=20, at=(0.6, 1.05, -2.8), dist=1.8, lens=32)], res=wide)
    if 'Ecran' in todo:
        clean(); ATELIER.update(BASE); screen(); make('Stand_Ecran', 2048, bake_it=not trial, views=[dict(yaw=200, pitch=6, at=(1, -0.8, 0), dist=12, lens=32), dict(yaw=30, pitch=10, at=(0, 3, 0), dist=2.6, lens=40), dict(yaw=60, pitch=20, at=(6, 0.9, 1), dist=4, lens=32)], res=wide)
    if 'Tablette' in todo:
        clean(); ATELIER.update(BASE); tablet(); make('Stand_Tablette', 1024, bake_it=not trial, views=[dict(yaw=200, pitch=14, at=(0, 0, 0), dist=1.5, lens=40), dict(yaw=35, pitch=16, at=(0, 0, 0), dist=1.5, lens=40)], res=wide)
    if 'Panneaux' in todo:
        clean(); ATELIER.update(BASE); signs(); make('Stand_Panneaux', 1024, bake_it=not trial, views=[dict(yaw=190, pitch=12, at=(-4, 0.4, 7), dist=4, lens=32)], res=wide)


if __name__ == '__main__': main()
