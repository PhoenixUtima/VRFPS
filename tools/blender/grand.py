"""Outillage commun aux grands objets (meubles, rue, voitures) : matières à l'échelle du mètre, coussins, poignées, pieds, lettres."""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from atelier import *
import atelier
from mathutils import Vector, noise as mnoise

ATELIER.update(zoom=0.06, edge=0.0045, round=0.0030, ao=0.10, dust=(0.020, 0.017, 0.013))
R = math.radians


def look(name, color, rough, metal=0.0, worn=None, wear=0.35, grain=0.0002, scale=1500, var=0.18, **k):
    LOOKS[name] = dict(color=color, rough=rough, metal=metal, worn=worn or tuple(min(0.8, c * 1.7 + 0.03) for c in color), wear=wear, grain=grain, scale=scale, var=var, scratch=k.pop('scratch', 0.25), **k)


# Bois : le nom finit par le sens du fil. Aspects : chêne, noyer, bois peint en blanc usé.
WOODS = dict(chene=((0.30, 0.165, 0.072), 0.55), noyer=((0.105, 0.050, 0.024), 0.42), peint=((0.50, 0.475, 0.42), 0.50), brut=((0.26, 0.175, 0.095), 0.78), gris=((0.20, 0.165, 0.125), 0.82))
for n, (c, r) in WOODS.items():
    for a in 'xyz':
        look(f'{n}.{a}', c, r, wood=a, grain=0.00022, wear=0.5 if n == 'peint' else 0.3, worn=(0.24, 0.14, 0.07) if n == 'peint' else None, grainy=0.86 if n == 'peint' else 0.50, var=0.14)
for n, c in dict(bleu=(0.040, 0.070, 0.125), beige=(0.30, 0.26, 0.205), rouge=(0.20, 0.045, 0.035), draps=(0.56, 0.54, 0.49), jaune=(0.42, 0.25, 0.055), vert=(0.045, 0.085, 0.050), jute=(0.27, 0.215, 0.135), anthracite=(0.035, 0.036, 0.040)).items():
    look('tissu.' + n, c, 0.92, cloth=1, grain=0.00050, scale=2200, wear=0.12, var=0.16)
look('email', (0.58, 0.57, 0.53), 0.26, wear=0.35, worn=(0.16, 0.13, 0.11), grain=0.00002)
look('ceramique', (0.64, 0.63, 0.60), 0.13, wear=0.0, grain=0.00001, var=0.06)
look('zinc', (0.36, 0.37, 0.38), 0.42, 0.95, wear=0.4, grain=0.00006, scale=2400, var=0.28)
look('laiton', (0.50, 0.33, 0.12), 0.32, 1.0, wear=0.2, grain=0.00002)
look('chrome', (0.58, 0.58, 0.59), 0.15, 1.0, wear=0.0, grain=0.0, var=0.06)
look('fonte', (0.045, 0.046, 0.048), 0.62, 0.35, wear=0.7, worn=(0.20, 0.20, 0.20), grain=0.00025, scale=2600)
look('plastique', (0.028, 0.028, 0.030), 0.48, wear=0.3, grain=0.00010, scale=2600)
look('caoutchouc', (0.018, 0.018, 0.018), 0.86, wear=0.3, grain=0.0002)
look('ecran', (0.008, 0.009, 0.012), 0.07, wear=0.0, grain=0.0, var=0.05)
look('vitre', (0.030, 0.040, 0.046), 0.06, wear=0.0, grain=0.0, var=0.05)
look('miroir', (0.72, 0.74, 0.75), 0.05, 1.0, wear=0.0, grain=0.0, var=0.03)
look('carton', (0.31, 0.195, 0.105), 0.85, wear=0.35, grain=0.00025, scale=900, var=0.14)
look('ruban', (0.40, 0.30, 0.17), 0.35, wear=0.0, grain=0.0)
look('papier', (0.58, 0.55, 0.47), 0.80, wear=0.05, grain=0.00006, var=0.10)
look('beton', (0.30, 0.285, 0.26), 0.88, wear=0.35, grain=0.00080, scale=1300, var=0.22)
look('brique', (0.27, 0.095, 0.055), 0.88, wear=0.4, grain=0.00090, scale=1300, var=0.28)
look('terre', (0.135, 0.092, 0.060), 0.95, wear=0.0, grain=0.0030, scale=900, var=0.35)
look('terrecuite', (0.36, 0.13, 0.065), 0.78, wear=0.35, grain=0.0002, var=0.18)
look('ecorce', (0.115, 0.075, 0.045), 0.95, wear=0.3, grain=0.0030, scale=700, var=0.35)
look('aubier', (0.42, 0.28, 0.15), 0.85, wear=0.1, grain=0.0005, scale=900, var=0.18)
look('sac', (0.014, 0.014, 0.016), 0.30, wear=0.0, grain=0.0005, scale=300, var=0.15)
look('feuille', (0.040, 0.100, 0.022), 0.55, wear=0.1, worn=(0.10, 0.17, 0.05), grain=0.0002, var=0.30)
look('seche', (0.24, 0.165, 0.060), 0.80, wear=0.1, grain=0.0002, var=0.30)
look('solaire', (0.008, 0.014, 0.045), 0.12, wear=0.0, grain=0.0, var=0.10)
for n, c in dict(vert=(0.040, 0.115, 0.060), bleu=(0.030, 0.085, 0.190), rouge=(0.36, 0.030, 0.022), jaune=(0.56, 0.33, 0.030), blanc=(0.52, 0.52, 0.49), noir=(0.022, 0.022, 0.024), gris=(0.20, 0.21, 0.215), creme=(0.46, 0.41, 0.31)).items():
    look('laque.' + n, c, 0.34, wear=0.35, worn=(0.13, 0.12, 0.11), grain=0.00003)
    look('peint.' + n, c, 0.50, wear=0.75, worn=(0.16, 0.10, 0.07), grain=0.00012, spots=-0.15)
look('rouille', (0.17, 0.10, 0.065), 0.80, 0.15, wear=0.5, worn=(0.30, 0.17, 0.09), grain=0.0006, scale=1100, spots=1.0, var=0.3)


def bx(x0, x1, y0, y1, z0, z1, mat, b=0.003, rot=(0, 0, 0), seg=1):
    o = box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)), mat, rot)
    return bevel(o, b, seg) if b else o


def rod(x, z, r, y0, y1, mat, seg=16, b=0.0):
    p = [(y0, 0), (y0, r - b), (y0 + b, r), (y1 - b, r), (y1, r - b), (y1, 0)] if b else [(y0, 0), (y0, r), (y1, r), (y1, 0)]
    return lathe(p, (x, 0, z), 'y', seg, mat)


def turn(profile, x, z, mat, seg=24):
    """Tour debout : (hauteur, rayon)."""
    return lathe(profile, (x, 0, z), 'y', seg, mat)


def turned_z(profile, x, y, mat, seg=24):
    """Tour couché, axe vers l'avant : (z, rayon)."""
    return lathe(profile, (x, y, 0), 'z', seg, mat)


def cushion(x0, x1, y0, y1, z0, z1, mat, r=0.05, puff=0.03, cuts=5, rot=(0, 0, 0), crease=0.004, seed=0, piping=None):
    """Coussin : volume arrondi, bombé sur ses grandes faces, un peu froissé."""
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    h = Vector((abs(x1 - x0) / 2, abs(y1 - y0) / 2, abs(z1 - z0) / 2))
    r = min(r, min(h) * 0.96)
    o = bevel(box((0, 0, 0), tuple(2 * v for v in h), mat), r, 3)
    for i, a in enumerate('xyz'):
        n = max(1, round(cuts * h[i] / max(h)))
        slice_z(o, *[-h[i] + r + (2 * h[i] - 2 * r) * (k + 1) / (n + 1) for k in range(n)], axis=a)
    q = unity_rot(rot)
    def f(x, y, z):
        p = Vector((x, y, z))
        u = [max(0.0, 1 - (p[i] / h[i]) ** 2) for i in range(3)]
        g = Vector((p.x / h.x * u[1] * u[2], p.y / h.y * u[0] * u[2], p.z / h.z * u[0] * u[1]))
        w = mnoise.noise(Vector((x * 7 + seed * 3.1, y * 7, z * 7 + seed))) * crease
        p += g * puff + p.normalized() * w
        return tuple(c + q @ p)
    return bend(o, f)


def bar_handle(x, y, z, length, upright=True, mat='zinc', r=0.005, out=0.028):
    """Poignée à deux pattes posée en z."""
    h = length / 2
    pts = [(x, y - h, z - 0.002), (x, y - h, z + out - 0.006), (x, y - h + 0.006, z + out), (x, y + h - 0.006, z + out), (x, y + h, z + out - 0.006), (x, y + h, z - 0.002)] if upright else \
          [(x - h, y, z - 0.002), (x - h, y, z + out - 0.006), (x - h + 0.006, y, z + out), (x + h - 0.006, y, z + out), (x + h, y, z + out - 0.006), (x + h, y, z - 0.002)]
    return tube(pts, r, mat, 8)


def knob(x, y, z, mat='laiton', r=0.014):
    return turned_z([(z - 0.002, 0), (z - 0.002, r * 0.45), (z + 0.010, r * 0.40), (z + 0.014, r * 0.85), (z + 0.020, r), (z + 0.026, r * 0.75), (z + 0.028, 0)], x, y, mat, 14)


def panel(x0, x1, y0, y1, z, mat, handle='bar', side_=1, molded=True, t=0.018, metal='zinc'):
    """Porte ou tiroir : battue, moulure creusée, poignée. handle : bar, knob, top (tiroir), None."""
    g = 0.0025
    o = bx(x0 + g, x1 - g, y0 + g, y1 - g, z, z + t, mat, 0)
    m = min(0.055, (y1 - y0) * 0.22, (x1 - x0) * 0.22)
    if molded:
        i = box(((x0 + x1) / 2, (y0 + y1) / 2, z + t), (x1 - x0 - 2 * m, y1 - y0 - 2 * m, 0.012), mat)
        bend(i, lambda x, y, zz: (x if zz > z + t else (x0 + x1) / 2 + (x - (x0 + x1) / 2) * 0.965, y if zz > z + t else (y0 + y1) / 2 + (y - (y0 + y1) / 2) * 0.955, zz))
        cut(o, i)
    out = [bevel(o, 0.0022)]
    if handle == 'bar': out.append(bar_handle(x1 - 0.035 if side_ > 0 else x0 + 0.035, (y0 + y1) / 2, z + t, 0.14, True, metal))
    elif handle == 'top': out.append(bar_handle((x0 + x1) / 2, (y0 + y1) / 2 if molded else y1 - 0.055, z + t, min(0.14, (x1 - x0) * 0.4), False, metal))
    elif handle == 'knob': out.append(knob(x1 - 0.035 if side_ > 0 else x0 + 0.035, (y0 + y1) / 2, z + t, metal))
    elif handle == 'mid': out.append(knob((x0 + x1) / 2, (y0 + y1) / 2, z + t, metal))
    return out


def legs(x0, x1, z0, z1, top_, w, mat, taper=0.65):
    out = []
    for x in (x0, x1 - w):
        for z in (z0, z1 - w):
            o = box((x + w / 2, top_ / 2, z + w / 2), (w, top_, w), mat)
            bend(o, lambda a, y, b, cx=x + w / 2, cz=z + w / 2: (cx + (a - cx) * (taper if y < top_ / 2 else 1), y, cz + (b - cz) * (taper if y < top_ / 2 else 1)))
            out.append(bevel(o, 0.004))
    return out


def text(s, at, size, mat, depth=0.0012, axis='z', bold=True):
    """Lettres en relief, centrées, lues de face (vers +z)."""
    cu = bpy.data.curves.new('t', 'FONT')
    cu.body, cu.size, cu.align_x, cu.align_y, cu.resolution_u, cu.extrude = s, size, 'CENTER', 'CENTER', 1, 0
    f = 'C:/Windows/Fonts/' + ('bahnschrift.ttf')
    if os.path.exists(f): cu.font = bpy.data.fonts.load(f, check_existing=True)
    t = bpy.data.objects.new('t', cu)
    bpy.context.scene.collection.objects.link(t)
    me = bpy.data.meshes.new_from_object(t.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(t)
    o = bpy.data.objects.new('lettres', me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.clear(); me.materials.append(material(mat))
    # Vu de face, la droite du lecteur est vers −x (on regarde vers −z).
    for v in me.vertices:
        x, y = v.co.x, v.co.y
        v.co = B((at[0] - x, at[1] + y, at[2] + depth))
    me.update()
    me.flip_normals()
    if me.polygons and sum(p.normal.y for p in me.polygons) < 0: me.flip_normals()  # Blender : +y = avant
    return o


def leaf(base, yaw, lean, length, width, mat, bow=0.25, n=5):
    """Feuille pliée en gouttière et courbée, vue des deux côtés."""
    q = unity_rot((0, yaw, 0)) @ unity_rot((lean, 0, 0))
    v = []
    for i in range(n + 1):
        t = i / n
        w = width * math.sin(math.pi * min(1.0, 0.12 + t * 0.88)) ** 0.8 * 0.5
        c = Vector((0, length * (t - 0.10 * bow * t * t), length * bow * t * t))
        v += [c + Vector((-w, 0, w * 0.35)), c, c + Vector((w, 0, w * 0.35))]
    f = []
    for i in range(n):
        for k in (0, 1):
            a = i * 3 + k
            f.append((a, a + 1, a + 4, a + 3))
    m = len(v)
    off = Vector((0, 0, -0.0012))
    v2 = v + [p + off for p in v]
    f2 = f + [tuple(m + i for i in reversed(q_)) for q_ in f]
    b = Vector(base)
    me = bpy.data.meshes.new('feuille')
    me.from_pydata([B(b + q @ p) for p in v2], [], f2)
    o = bpy.data.objects.new('feuille', me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(material(mat))
    # Dessus vers le haut : on vérifie la première face.
    me.update()
    return o


def rotate(o, at, rot):
    q, c = unity_rot(rot), Vector(at)
    return bend(o, lambda x, y, z: tuple(c + q @ (Vector((x, y, z)) - c)))


def books(x0, x1, y, z1, rng, fill=0.85, tall=(0.17, 0.26)):
    out, x = [], x0
    tones = ['laque.rouge', 'laque.bleu', 'laque.vert', 'laque.noir', 'laque.creme', 'tissu.rouge', 'tissu.beige', 'laque.jaune']
    while x < x1 - 0.05:
        w = rng.uniform(0.020, 0.052)
        if rng.random() > fill: x += rng.uniform(0.05, 0.12); continue
        h, d = rng.uniform(*tall), rng.uniform(0.13, 0.19)
        m = rng.choice(tones)
        tilt = rng.choice([0, 0, 0, 0, 7])
        b = bx(x, x + w, y, y + h, z1 - d, z1 - rng.uniform(0, 0.02), m, 0.0015)
        p = bx(x + 0.003, x + w - 0.003, y + h - 0.003, y + h + 0.0008, z1 - d + 0.002, z1 - 0.024, 'papier', 0)
        if tilt: b, p = rotate(b, (x, y, z1), (0, 0, -tilt)), rotate(p, (x, y, z1), (0, 0, -tilt)); x += h * 0.12
        out += [b, p]
        x += w + 0.001
    return out


def carton(x0, x1, y0, y1, z0, z1, yaw=0, open_=False):
    """Carton : rabats, ruban, un peu écrasé."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    o = bx(x0, x1, y0, y1, z0, z1, 'carton', 0.004)
    slit = box((c[0], y1, c[2]), (x1 - x0 - 0.01, 0.003, 0.003), 'carton')
    cut(o, slit)
    w = (z1 - z0)
    out = [o, bx(c[0] - (x1 - x0) / 2 - 0.0006, c[0] + (x1 - x0) / 2 + 0.0006, y1 - 0.055, y1 + 0.0008, c[2] - 0.024, c[2] + 0.024, 'ruban', 0),
           bx(x0 + (x1 - x0) * 0.60, x0 + (x1 - x0) * 0.86, y0 + (y1 - y0) * 0.45, y0 + (y1 - y0) * 0.70, z1 - 0.001, z1 + 0.0008, 'papier', 0)]
    return [rotate(p, c, (0, yaw, 0)) for p in out]
