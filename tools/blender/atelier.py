"""Atelier Blender du jeu : modéliser, déplier, cuire les textures, écrire le modèle pour Unity.

Tout s'écrit dans le repère d'Unity, en mètres : x à droite, y en haut, z devant. Blender reçoit (x, z, y).
Un objet du jeu = plusieurs pièces (une par partie mobile) qui se partagent les mêmes textures cuites (couleur, relief, métal/ombre/lissé).
Fichiers écrits : tools/blender/modeles/<dossier>/<maillage>.vm (lus par BlenderModels.cs) et Assets/VRFPS/Textures/Cuites/<objet>_*.png.
"""
import bpy, bmesh, math, os, struct, sys, json
from mathutils import Vector, Matrix, Quaternion, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'tools', 'blender', 'modeles')
TEX = os.path.join(ROOT, 'Assets', 'VRFPS', 'Textures', 'Cuites')
SHOTS = os.path.join(ROOT, '.superpowers', 'shots')


def B(p):
    return Vector((p[0], p[2], p[1]))


def clean():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.render.engine = 'CYCLES'
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'OPTIX'
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == 'OPTIX'
    s.cycles.device = 'GPU'
    Piece.all.clear()
    _mats.clear()


# ---------- Formes ----------

def _obj(name, verts, faces, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([B(v) for v in verts], [], faces)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    if mat:
        me.materials.append(material(mat))
        o['mat'] = mat
    return o


def fillet(pts, seg=4):
    """Contour (a, b[, rayon]) aux coins arrondis."""
    out, n = [], len(pts)
    for i, p in enumerate(pts):
        r = p[2] if len(p) > 2 else 0
        v = Vector(p[:2])
        if r <= 0:
            out.append(v)
            continue
        a, b = Vector(pts[i - 1][:2]) - v, Vector(pts[(i + 1) % n][:2]) - v
        la, lb = a.length, b.length
        a.normalize(); b.normalize()
        ang = a.angle(b)
        if ang > math.pi - 0.02:
            out.append(v)
            continue
        t = min(r / math.tan(ang / 2), la * 0.49, lb * 0.49)
        r = t * math.tan(ang / 2)
        c = v + (a + b).normalized() * (r / math.sin(ang / 2))
        s, e = v + a * t - c, v + b * t - c
        turn = math.atan2(s.x * e.y - s.y * e.x, s.dot(e))
        for k in range(seg + 1):
            w = turn * k / seg
            out.append(c + Vector((s.x * math.cos(w) - s.y * math.sin(w), s.x * math.sin(w) + s.y * math.cos(w))))
    return out


def _prism(name, ring, a, b, place, mat, taper=None):
    n = len(ring)
    ends = []
    for k, w in enumerate((a, b)):
        pts = ring if not (taper and k) else [Vector((p.x * taper[0] + taper[2], p.y * taper[1] + taper[3])) for p in ring]
        ends += [place(p, w) for p in pts]
    faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    return _obj(name, ends, faces, mat)


def side(pts, x0, x1, mat='metal', seg=4):
    """Contour vu de côté (z, y), épais de x0 à x1."""
    return _prism('side', fillet(pts, seg), x0, x1, lambda p, w: (w, p.y, p.x), mat)


def front(pts, z0, z1, mat='metal', seg=4, taper=None):
    """Contour vu de face (x, y), long de z0 à z1. taper : (échelle x, échelle y, décalage x, décalage y) au bout z1."""
    return _prism('front', fillet(pts, seg), z0, z1, lambda p, w: (p.x, p.y, w), mat, taper)


def top(pts, y0, y1, mat='metal', seg=4):
    """Contour vu de dessus (x, z), haut de y0 à y1."""
    return _prism('top', fillet(pts, seg), y0, y1, lambda p, w: (p.x, w, p.y), mat)


def box(c, s, mat='metal', rot=(0, 0, 0)):
    h = [v / 2 for v in s]
    pts = [Vector((x * h[0], y * h[1], z * h[2])) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    q = unity_rot(rot)
    c = Vector(c)
    return _obj('box', [c + q @ p for p in pts], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], mat)


def unity_rot(e):
    """Quaternion.Euler d'Unity (degrés, ordre z, x, y), dans le repère d'Unity : mêmes nombres, donc même matrice."""
    x, y, z = (math.radians(v) for v in e)
    return Matrix.Rotation(y, 3, 'Y') @ Matrix.Rotation(x, 3, 'X') @ Matrix.Rotation(z, 3, 'Z')


AXIS = {'x': (0, 90, 0), 'y': (-90, 0, 0), 'z': (0, 0, 0)}


def lathe(profile, at=(0, 0, 0), axis='z', seg=32, mat='steel', rot=None):
    """Tour : profil (position sur l'axe, rayon). Un rayon nul ferme le bout."""
    q = unity_rot(rot or AXIS[axis])
    c = Vector(at)
    v, f, rows = [], [], []
    for z, r in profile:
        if r <= 1e-7:
            rows.append([len(v)])
            v.append(c + q @ Vector((0, 0, z)))
        else:
            rows.append(list(range(len(v), len(v) + seg)))
            v += [c + q @ Vector((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)]
    for a, b in zip(rows, rows[1:]):
        for k in range(seg):
            j = (k + 1) % seg
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                f.append((a[0], b[k], b[j]))
            elif len(b) == 1:
                f.append((a[k], b[0], a[j]))
            else:
                f.append((a[k], b[k], b[j], a[j]))
    return _obj('lathe', v, f, mat)


def cyl(at, r, length, axis='z', seg=24, mat='steel', rot=None):
    """Cylindre plein centré sur « at »."""
    h = length / 2
    return lathe([(-h, 0), (-h, r), (h, r), (h, 0)], at, axis, seg, mat, rot)


def ball(at, r, mat='steel', seg=20):
    n = seg // 2
    return lathe([(-r * math.cos(math.pi * i / n), r * math.sin(math.pi * i / n)) for i in range(n + 1)], at, 'z', seg, mat)


def tube(path, r, mat='steel', seg=10, closed=False):
    """Tube rond le long d'un chemin de points."""
    pts = [Vector(p) for p in path]
    v, f, last = [], [], None
    n = len(pts)
    up = None
    for i, p in enumerate(pts):
        d = (pts[(i + 1) % n] - pts[i - 1]) if closed or 0 < i < n - 1 else (pts[1] - pts[0] if i == 0 else pts[-1] - pts[-2])
        d.normalize()
        if up is None:
            up = d.orthogonal().normalized()
        up = (up - d * up.dot(d)).normalized()
        s = d.cross(up)
        rr = r[i] if isinstance(r, (list, tuple)) else r
        v += [p + (up * math.cos(2 * math.pi * k / seg) + s * math.sin(2 * math.pi * k / seg)) * rr for k in range(seg)]
    for i in range(n if closed else n - 1):
        a, b = i * seg, ((i + 1) % n) * seg
        f += [(a + k, a + (k + 1) % seg, b + (k + 1) % seg, b + k) for k in range(seg)]
    if not closed:
        f += [tuple(range(seg))[::-1], tuple(range((n - 1) * seg, n * seg))]
    return _obj('tube', v, f, mat)


# ---------- Opérations ----------

def apply(o):
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps)
    o.modifiers.clear()
    o.data = me
    return o


def bevel(o, width, seg=1, angle=30):
    m = o.modifiers.new('b', 'BEVEL')
    m.width, m.segments, m.limit_method, m.angle_limit = width, seg, 'ANGLE', math.radians(angle)
    m.use_clamp_overlap = True
    return apply(o)


def join(*objs):
    objs = [x for o in objs for x in (o if isinstance(o, (list, tuple)) else [o])]
    if len(objs) == 1:
        return objs[0]
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    return objs[0]


def _bool(o, others, op, solvers=('MANIFOLD', 'EXACT')):
    """Un outil après l'autre. « MANIFOLD » : rapide, veut des volumes fermés ; s'il ne change rien ou vide la pièce, on reprend en exact."""
    for t in others:
        before = len(o.data.vertices)
        for solver in solvers:
            m = o.modifiers.new('c', 'BOOLEAN')
            m.operation, m.object, m.solver = op, t, solver
            m.material_mode = 'TRANSFER'
            deps = bpy.context.evaluated_depsgraph_get()
            me = bpy.data.meshes.new_from_object(o.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps)
            o.modifiers.clear()
            if len(me.vertices) and (len(me.vertices) != before or solver == 'EXACT'):
                o.data = me
                break
            if solver == 'MANIFOLD': print('  (reprise en exact)', o.name, t.name, flush=True)
        bpy.data.objects.remove(t)
    return o


def cut(o, *others, exact=False):
    """Creuse o ; le creux garde la matière de l'outil."""
    others = [x for t in others for x in (t if isinstance(t, (list, tuple)) else [t])]
    return _bool(o, others, 'DIFFERENCE', ('EXACT',) if exact else ('MANIFOLD', 'EXACT'))


def union(o, *others):
    others = [x for t in others for x in (t if isinstance(t, (list, tuple)) else [t])]
    return _bool(o, others, 'UNION')


def intersect(o, other):
    return _bool(o, [other], 'INTERSECT')


def bend(o, fn):
    """Déplace chaque sommet : fn(x, y, z) → (x, y, z), repère d'Unity."""
    for v in o.data.vertices:
        c = v.co
        v.co = B(fn(c.x, c.z, c.y))
    return o


def slice_z(o, *planes, axis='z'):
    """Ajoute des arêtes en travers (pour plier ensuite)."""
    n = {'x': (1, 0, 0), 'y': (0, 0, 1), 'z': (0, 1, 0)}[axis]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for z in planes:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector(n) * z, plane_no=n)
    bm.to_mesh(o.data)
    bm.free()
    return o


def smooth(o, levels=1):
    m = o.modifiers.new('s', 'SUBSURF')
    m.levels = m.render_levels = levels
    return apply(o)


def mirror_x(o):
    """Copie en miroir gauche-droite."""
    c = o.copy()
    c.data = o.data.copy()
    bpy.context.scene.collection.objects.link(c)
    for v in c.data.vertices:
        v.co.x = -v.co.x
    c.data.flip_normals()
    return c


def copy(o, by=(0, 0, 0)):
    c = o.copy()
    c.data = o.data.copy()
    bpy.context.scene.collection.objects.link(c)
    d = B(by)
    for v in c.data.vertices:
        v.co += d
    return c


def screw(at, r, axis='x', out=1, mat='steel', hexa=True, h=0.0012, seg=16):
    """Vis à tête creuse, posée sur une face ; out : sens où regarde la tête."""
    head = lathe([(-0.002, 0), (-0.002, r), (h * 0.75, r), (h, r * 0.86), (h, 0)] if out > 0 else [(0.002, 0), (0.002, r), (-h * 0.75, r), (-h, r * 0.86), (-h, 0)], at, axis, seg, mat)
    return cut(head, cyl(_off(at, axis, out * h), r * 0.52, h * 1.5, axis, 6 if hexa else 12, 'dark'))


def _off(at, axis, d):
    i = 'xyz'.index(axis)
    return tuple(v + (d if k == i else 0) for k, v in enumerate(at))


# ---------- Matières ----------
# Chacune : couleur, métal, rugosité, usure des arêtes (couleur, force), saleté des creux, grain.

LOOKS = {
    'metal':  dict(color=(0.030, 0.031, 0.034), metal=0.55, rough=0.47, worn=(0.30, 0.30, 0.31), wear=0.75, grain=0.00006, scale=2600, var=0.25),
    'metal2': dict(color=(0.022, 0.0225, 0.025), metal=0.55, rough=0.42, worn=(0.30, 0.30, 0.31), wear=0.8, grain=0.00005, scale=2600, var=0.2),
    'steel':  dict(color=(0.048, 0.047, 0.047), metal=0.9, rough=0.34, worn=(0.42, 0.41, 0.40), wear=0.9, grain=0.00003, scale=1800, var=0.3),
    'bright': dict(color=(0.42, 0.41, 0.40), metal=1.0, rough=0.26, worn=(0.6, 0.59, 0.57), wear=0.5, grain=0.00003, scale=1500, var=0.25, scratch=1.0),
    'poly':   dict(color=(0.0165, 0.0167, 0.0175), metal=0.0, rough=0.60, worn=(0.085, 0.085, 0.088), wear=0.5, grain=0.00011, scale=1500, var=0.18),
    'tan':    dict(color=(0.165, 0.128, 0.084), metal=0.0, rough=0.62, worn=(0.27, 0.22, 0.155), wear=0.5, grain=0.00011, scale=1500, var=0.2),
    'od':     dict(color=(0.050, 0.057, 0.034), metal=0.0, rough=0.62, worn=(0.15, 0.16, 0.11), wear=0.5, grain=0.00011, scale=1500, var=0.2),
    'grip':   dict(color=(0.0145, 0.0147, 0.0155), metal=0.0, rough=0.72, worn=(0.07, 0.07, 0.07), wear=0.35, grain=0.00035, scale=620, var=0.15, checker=0.0021),
    'griptan': dict(color=(0.150, 0.116, 0.076), metal=0.0, rough=0.72, worn=(0.25, 0.20, 0.145), wear=0.35, grain=0.00035, scale=620, var=0.15, checker=0.0021),
    'gripod': dict(color=(0.046, 0.052, 0.031), metal=0.0, rough=0.72, worn=(0.13, 0.14, 0.1), wear=0.35, grain=0.00035, scale=620, var=0.15, checker=0.0021),
    'rubber': dict(color=(0.016, 0.016, 0.0165), metal=0.0, rough=0.82, worn=(0.04, 0.04, 0.04), wear=0.3, grain=0.00015, scale=900, var=0.12),
    'dark':   dict(color=(0.006, 0.006, 0.0065), metal=0.2, rough=0.75, worn=(0.02, 0.02, 0.02), wear=0.0, grain=0.0, scale=900, var=0.1),
    'brass':  dict(color=(0.62, 0.40, 0.15), metal=1.0, rough=0.28, worn=(0.8, 0.58, 0.28), wear=0.4, grain=0.00002, scale=1500, var=0.3, scratch=0.6),
    'copper': dict(color=(0.60, 0.27, 0.14), metal=1.0, rough=0.30, worn=(0.75, 0.42, 0.25), wear=0.4, grain=0.00002, scale=1500, var=0.25, scratch=0.5),
    'glass':  dict(color=(0.012, 0.016, 0.034), metal=0.0, rough=0.05, worn=(0.03, 0.03, 0.05), wear=0.0, grain=0.0, scale=900, var=0.05),
    'glassnv': dict(color=(0.010, 0.034, 0.022), metal=0.0, rough=0.05, worn=(0.03, 0.05, 0.03), wear=0.0, grain=0.0, scale=900, var=0.05),
    'germanium': dict(color=(0.050, 0.034, 0.066), metal=0.0, rough=0.04, worn=(0.06, 0.05, 0.07), wear=0.0, grain=0.0, scale=900, var=0.05),
    'irlens': dict(color=(0.055, 0.003, 0.003), metal=0.0, rough=0.08, worn=(0.06, 0.01, 0.01), wear=0.0, grain=0.0, scale=900, var=0.05),
    'white':  dict(color=(0.62, 0.62, 0.58), metal=0.0, rough=0.6, worn=(0.5, 0.5, 0.48), wear=0.1, grain=0.0, scale=900, var=0.2),
    'red':    dict(color=(0.42, 0.02, 0.015), metal=0.0, rough=0.55, worn=(0.5, 0.1, 0.08), wear=0.2, grain=0.0, scale=900, var=0.2),
}
_mats = {}


def material(name):
    if name in _mats:
        return _mats[name]
    m = bpy.data.materials.new(name)
    _mats[name] = m
    return m


class Look:
    """Construit les nœuds d'une matière : sorties couleur, (métal, ombre, rugosité), relief."""
    def __init__(self, name, mode, engraving=None):
        L = LOOKS[name]
        m = material(name)
        m.use_nodes = True
        t = m.node_tree
        t.nodes.clear()
        N, K = t.nodes.new, t.links.new

        def math_(op, a, b=None, c=None, clamp=False):
            n = N('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
            for i, v in enumerate((a, b, c)):
                if v is None: continue
                if isinstance(v, (int, float)): n.inputs[i].default_value = v
                else: K(v, n.inputs[i])
            return n.outputs[0]

        def mix(f, a, b):
            n = N('ShaderNodeMix'); n.data_type = 'RGBA'
            K(f, n.inputs[0]) if not isinstance(f, (int, float)) else setattr(n.inputs[0], 'default_value', f)
            for i, v in ((6, a), (7, b)):
                if isinstance(v, tuple): n.inputs[i].default_value = (*v, 1)
                else: K(v, n.inputs[i])
            return n.outputs[2]

        def noise(scale, detail=4, rough=0.6, stretch=None):
            n = N('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale * ATELIER['zoom']
            n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough
            src = geo.outputs['Position']
            if stretch:
                mp = N('ShaderNodeMapping'); mp.inputs['Scale'].default_value = stretch; K(src, mp.inputs['Vector']); src = mp.outputs[0]
            K(src, n.inputs['Vector'])
            return n.outputs[0]

        def ramp(v, a, b):
            n = N('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'
            K(v, n.inputs[0]); n.inputs[1].default_value = a; n.inputs[2].default_value = b
            return n.outputs[0]

        geo = N('ShaderNodeNewGeometry')
        big, mid, fine = noise(38, 5), noise(210, 5), noise(900, 3)
        S = ATELIER['edge']  # largeur de l'usure (m)
        # Arête : l'écart entre la normale et la normale arrondie. Vers le creux, pas d'usure.
        bev = N('ShaderNodeBevel'); bev.samples = 12; bev.inputs['Radius'].default_value = S
        dot = N('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'
        K(bev.outputs[0], dot.inputs[0]); K(geo.outputs['True Normal'], dot.inputs[1])
        edge = math_('SUBTRACT', 1.0, dot.outputs['Value'])
        ao = N('ShaderNodeAmbientOcclusion'); ao.samples = 24; ao.inputs['Distance'].default_value = ATELIER['ao']; ao.only_local = True
        out_ao = N('ShaderNodeAmbientOcclusion'); out_ao.samples = 16; out_ao.inside = True; out_ao.inputs['Distance'].default_value = S * 2.2; out_ao.only_local = True
        convex = ramp(out_ao.outputs['AO'], 0.98, 0.62)
        broken = math_('ADD', math_('MULTIPLY', mid, 0.62), math_('MULTIPLY', big, 0.55))
        wear = math_('MULTIPLY', ramp(math_('ADD', math_('MULTIPLY', edge, 2.6), math_('MULTIPLY', math_('SUBTRACT', broken, 0.62), 1.3)), 0.30, 0.62), convex)
        wear = math_('MULTIPLY', wear, L['wear'], clamp=True)
        # Petites rayures : surtout sur les métaux.
        sc = noise(620, 1, 0.5, (1, 0.028, 1)); sc2 = noise(560, 1, 0.5, (0.8, 0.03, -0.55))
        lines = math_('MULTIPLY', math_('MAXIMUM', ramp(sc, 0.74, 0.79), ramp(sc2, 0.745, 0.79)), ramp(mid, 0.50, 0.62))
        scratch = math_('MULTIPLY', lines, 0.35 * L.get('scratch', 1.0 if L['metal'] > 0.3 else 0.35))
        dirt = math_('MULTIPLY', ramp(ao.outputs['AO'], 0.92, 0.30), math_('ADD', 0.45, math_('MULTIPLY', mid, 0.7)), clamp=True)
        v = L['var']
        tone = math_('ADD', 1 - v, math_('MULTIPLY', math_('ADD', math_('MULTIPLY', big, 0.6), math_('MULTIPLY', mid, 0.4)), 2 * v))
        hsv = N('ShaderNodeHueSaturation'); hsv.inputs['Color'].default_value = (*L['color'], 1); K(tone, hsv.inputs['Value'])
        base = hsv.outputs[0]
        veins = None
        if L.get('wood'):  # veinage : bruit très étiré dans le sens du fil, cernes et pores
            a = 'xzy'.index(L['wood']); st = [1.0, 1.0, 1.0]; st[a] = 0.045
            warp = noise(75, 3, 0.55, tuple(st)); st[a] = 0.02; pores = noise(2600, 2, 0.6, tuple(st))
            rings = math_('PINGPONG', math_('MULTIPLY', warp, 9.0), 0.5)
            veins = math_('ADD', math_('MULTIPLY', ramp(rings, 0.04, 0.5), 0.65), math_('MULTIPLY', ramp(pores, 0.38, 0.62), 0.35))
            base = mix(veins, tuple(c * L.get('grainy', 0.52) for c in L['color']), base)
        if L.get('cloth'):  # fils croisés, un peu délavés
            wv = noise(4200, 2, 0.6); lin1 = noise(3000, 1, 0.5, (0.12, 1, 1)); lin2 = noise(3000, 1, 0.5, (1, 1, 0.12))
            veins = math_('MULTIPLY', math_('ADD', math_('ADD', lin1, lin2), wv), 0.333)
            base = mix(ramp(veins, 0.36, 0.64), tuple(c * 0.62 for c in L['color']), base)
        if L.get('spots'):  # rouille ou écaillures par plaques
            sp_ = ramp(math_('ADD', math_('MULTIPLY', big, 0.75), math_('MULTIPLY', mid, 0.35)), 0.60 - 0.12 * L['spots'], 0.70 - 0.10 * L['spots'])
            base = mix(sp_, base, mix(mid, (0.060, 0.026, 0.014), (0.165, 0.070, 0.032)))
        col = mix(math_('MAXIMUM', wear, scratch), base, L['worn'])
        dust = tuple(c * 0.55 + d for c, d in zip(L['color'], ATELIER['dust']))
        col = mix(math_('MULTIPLY', dirt, 0.62), col, dust)
        metal = math_('MULTIPLY', math_('ADD', L['metal'], math_('MULTIPLY', wear, (1 - L['metal']) * (0.9 if L['metal'] > 0.3 else 0))), math_('SUBTRACT', 1.0, math_('MULTIPLY', dirt, 0.7)))
        rough = math_('ADD', L['rough'], math_('MULTIPLY', math_('SUBTRACT', mid, 0.5), 0.34))
        rough = math_('ADD', rough, math_('MULTIPLY', math_('SUBTRACT', big, 0.5), 0.22))
        rough = math_('SUBTRACT', rough, math_('MULTIPLY', wear, 0.12))
        rough = math_('ADD', rough, math_('MULTIPLY', dirt, 0.28), clamp=True)
        height = math_('MULTIPLY', noise(L['scale'], 2, 0.5), L['grain'])
        if veins is not None: height = math_('ADD', height, math_('MULTIPLY', veins, L['grain'] * 2))
        if L.get('checker'):  # quadrillage en pointes de diamant, tracé en biais sur les flancs
            sp = N('ShaderNodeSeparateXYZ'); K(geo.outputs['Position'], sp.inputs[0])
            k = 1 / L['checker']
            tri = lambda a, b: math_('PINGPONG', math_('ADD', math_('MULTIPLY', sp.outputs[1], a * k), math_('ADD', math_('MULTIPLY', sp.outputs[2], b * k), 100.0)), 0.5)
            peak = ramp(math_('MINIMUM', tri(1.0, 0.62), tri(-1.0, 0.62)), 0.03, 0.34)
            height = math_('ADD', height, math_('MULTIPLY', peak, 0.00050))
            dirt = math_('MAXIMUM', dirt, math_('MULTIPLY', math_('SUBTRACT', 1.0, peak), 0.55))
            col = mix(math_('MULTIPLY', math_('SUBTRACT', 1.0, peak), 0.5), col, dust)
        height = math_('SUBTRACT', height, math_('MULTIPLY', wear, 0.00005))
        height = math_('SUBTRACT', height, math_('MULTIPLY', lines, 0.00003))
        kept = math_('MAXIMUM', wear, math_('MULTIPLY', scratch, 0.8))  # l'usure et les marquages restent nus sous une peinture
        # Marquages : images projetées de gauche et de droite (rouge : creux, vert : peinture blanche, bleu : rouge vif).
        for img, sign in (engraving or []):
            sep = N('ShaderNodeSeparateXYZ'); K(geo.outputs['Position'], sep.inputs[0])
            u = math_('DIVIDE', math_('SUBTRACT', sep.outputs[1], img['z0']), img['z1'] - img['z0'])
            w = math_('DIVIDE', math_('SUBTRACT', sep.outputs[2], img['y0']), img['y1'] - img['y0'])
            if sign < 0: u = math_('SUBTRACT', 1.0, u)   # vu de droite, l'avant est à droite ; vu de gauche, à gauche
            cv = N('ShaderNodeCombineXYZ'); K(u, cv.inputs[0]); K(w, cv.inputs[1])
            tx = N('ShaderNodeTexImage'); tx.image = bpy.data.images.load(img['path'], check_existing=True); tx.extension = 'CLIP'
            tx.image.colorspace_settings.name = 'Non-Color'; K(cv.outputs[0], tx.inputs[0])
            nx = N('ShaderNodeSeparateXYZ'); K(geo.outputs['True Normal'], nx.inputs[0])
            on = ramp(math_('MULTIPLY', nx.outputs[0], float(sign)), 0.80, 0.92)
            rgb = N('ShaderNodeSeparateColor'); K(tx.outputs[0], rgb.inputs[0])
            r, g, b = (math_('MULTIPLY', rgb.outputs[i], on) for i in range(3))
            height = math_('SUBTRACT', height, math_('MULTIPLY', r, 0.00022))
            col = mix(math_('MULTIPLY', r, 0.55), col, (0.008, 0.008, 0.008))
            worn_paint = ramp(mid, 0.30, 0.42)
            col = mix(math_('MULTIPLY', g, worn_paint), col, (0.55, 0.55, 0.52))
            col = mix(math_('MULTIPLY', b, worn_paint), col, (0.5, 0.03, 0.02))
            metal = math_('MULTIPLY', metal, math_('SUBTRACT', 1.0, math_('MAXIMUM', g, b)))
            kept = math_('MAXIMUM', kept, math_('MAXIMUM', math_('MULTIPLY', r, 0.8), math_('MULTIPLY', math_('MAXIMUM', g, b), worn_paint)))
        if L.get('panel'):  # tôles d'avion : joints en creux et rangs de rivets, tous les tant de mètres
            pos = N('ShaderNodeSeparateXYZ'); K(geo.outputs['Position'], pos.inputs[0]); nn = N('ShaderNodeSeparateXYZ'); K(geo.outputs['True Normal'], nn.inputs[0])
            flat = math_('GREATER_THAN', math_('ABSOLUTE', nn.outputs[2]), 0.7)
            girth = math_('ADD', math_('MULTIPLY', pos.outputs[0], flat), math_('MULTIPLY', pos.outputs[2], math_('SUBTRACT', 1.0, flat)))
            near = lambda v, s: math_('MULTIPLY', math_('PINGPONG', math_('ADD', math_('DIVIDE', v, s), 400.0), 0.5), s)
            a_, b_ = L['panel']; dz, dg = near(pos.outputs[1], a_), near(girth, b_)
            joint = math_('SUBTRACT', 1.0, ramp(math_('MINIMUM', dz, dg), 0.003, 0.009))
            head = lambda d, along: math_('SUBTRACT', 1.0, ramp(math_('SQRT', math_('ADD', math_('POWER', math_('SUBTRACT', d, 0.032), 2.0), math_('POWER', near(along, 0.065), 2.0))), 0.007, 0.012))
            rivet = math_('MAXIMUM', head(dz, girth), head(dg, pos.outputs[1]))
            col = mix(math_('MULTIPLY', joint, 0.65), col, tuple(c * 0.25 for c in L['color'])); col = mix(math_('MULTIPLY', rivet, 0.30), col, L['worn'])
            height = math_('ADD', math_('SUBTRACT', height, math_('MULTIPLY', joint, 0.004)), math_('MULTIPLY', rivet, 0.003))
        if L.get('burn'):  # passé au feu : suie en traînées, peinture cloquée jusqu'au métal, cendre
            pos = N('ShaderNodeSeparateXYZ'); K(geo.outputs['Position'], pos.inputs[0]); heat = L['burn']
            if L.get('burnz') is not None: heat = math_('ADD', heat, math_('MULTIPLY', math_('SUBTRACT', 1.0, ramp(math_('ABSOLUTE', math_('SUBTRACT', pos.outputs[1], L['burnz'])), 0.2, 3.4)), 0.34))
            soot = ramp(math_('ADD', noise(52, 8, 0.66, (1, 0.28, 1)), heat), 0.60, 0.86)
            flake = math_('MULTIPLY', ramp(math_('ADD', noise(170, 6, 0.62), math_('MULTIPLY', heat, 0.25)), 0.615, 0.650), math_('SUBTRACT', 1.0, math_('MULTIPLY', soot, 0.75)))
            col = mix(ramp(noise(330, 5, 0.6), 0.44, 0.66), col, mix(0.55, col, (0.055, 0.045, 0.038)))
            col = mix(flake, col, mix(mid, (0.20, 0.19, 0.18), (0.40, 0.385, 0.36)))
            col = mix(math_('MULTIPLY', soot, 0.90), col, (0.026, 0.0235, 0.0215))
            col = mix(math_('MULTIPLY', math_('MULTIPLY', ramp(noise(120, 7, 0.7), 0.56, 0.72), soot), 0.55), col, (0.17, 0.16, 0.148))
            metal = math_('ADD', math_('MULTIPLY', metal, math_('SUBTRACT', 1.0, soot)), math_('MULTIPLY', flake, 0.55), clamp=True)
            rough = math_('ADD', math_('SUBTRACT', rough, math_('MULTIPLY', flake, 0.15)), math_('MULTIPLY', soot, 0.25), clamp=True)
            height = math_('ADD', math_('SUBTRACT', height, math_('MULTIPLY', flake, 0.002)), math_('MULTIPLY', math_('MULTIPLY', noise(420, 4, 0.6), math_('SUBTRACT', 1.0, flake)), 0.004))
        if L.get('crater'):  # terre brûlée : cendre au milieu, herbe roussie au bord, cailloux
            r2 = N('ShaderNodeVectorMath'); r2.operation = 'LENGTH'; K(geo.outputs['Position'], r2.inputs[0])
            far = math_('ADD', r2.outputs['Value'], math_('MULTIPLY', math_('SUBTRACT', noise(40, 7, 0.65), 0.5), 5.0))
            clod = noise(330, 6, 0.68); pebble = ramp(noise(560, 2, 0.45), 0.665, 0.70)
            soil = mix(ramp(clod, 0.34, 0.66), tuple(c * 0.42 for c in L['color']), L['color'])
            col = mix(ramp(far, 1.8, 4.6), mix(ramp(clod, 0.4, 0.62), (0.010, 0.009, 0.008), (0.040, 0.034, 0.029)), soil)
            grass = mix(ramp(noise(1500, 3, 0.7), 0.4, 0.6), (0.040, 0.042, 0.016), (0.155, 0.140, 0.058))
            col = mix(ramp(far, 4.2, 5.6), col, grass)
            col = mix(math_('MULTIPLY', pebble, 0.8), col, (0.17, 0.155, 0.135))
            height = math_('ADD', height, math_('ADD', math_('MULTIPLY', clod, 0.10), math_('MULTIPLY', pebble, 0.012)))
        bump = N('ShaderNodeBump'); bump.inputs['Strength'].default_value = 1.0; bump.inputs['Distance'].default_value = 1.0
        K(height, bump.inputs['Height'])
        rnd = N('ShaderNodeBevel'); rnd.samples = 16; rnd.inputs['Radius'].default_value = ATELIER['round']
        K(rnd.outputs[0], bump.inputs['Normal'])
        o = N('ShaderNodeOutputMaterial')
        if mode in ('color', 'mask', 'paint'):
            e = N('ShaderNodeEmission')
            if mode == 'color': K(col, e.inputs[0])
            elif mode == 'paint':
                cover = math_('MULTIPLY', math_('SUBTRACT', 1.0, kept, clamp=True), math_('SUBTRACT', 1.0, math_('MULTIPLY', dirt, 0.45)))
                K(math_('MULTIPLY', cover, 1.0 if name in PAINTED else 0.0), e.inputs[0])
            else:
                cc = N('ShaderNodeCombineColor'); K(metal, cc.inputs[0]); K(ao.outputs['AO'], cc.inputs[1]); K(rough, cc.inputs[2]); K(cc.outputs[0], e.inputs[0])
            K(e.outputs[0], o.inputs[0])
        else:
            p = N('ShaderNodeBsdfPrincipled')
            K(col, p.inputs['Base Color']); K(metal, p.inputs['Metallic']); K(rough, p.inputs['Roughness']); K(bump.outputs[0], p.inputs['Normal'])
            K(p.outputs[0], o.inputs[0])


# edge : largeur d'usure ; round : arrondi vu dans le relief ; ao : portée des creux sales ; dust : teinte ajoutée par la poussière.
# zoom : échelle des taches et des rayures (1 pour une arme, 0,06 pour un meuble).
# Matières que la peinture du magasin peut couvrir (masque bleu) ; vide : objet qui ne se peint pas. Canon, vis, commandes et caoutchouc restent nus ; les plaquettes ont leur zone, « Poignée ».
PAINTED = set()
ATELIER = dict(zoom=1.0, edge=0.0011, round=0.0006, ao=0.012, dust=(0.010, 0.0085, 0.0065))


# ---------- Pièces, dépliage, cuisson, écriture ----------

class Piece:
    all = []

    def __init__(self, name, *objs, at=(0, 0, 0), clear=False, repeat=None):
        """name : chemin du maillage sous Assets/VRFPS/Meshes, sans extension. repeat : copies [(place, rotation)] de la même forme, même texture. clear : vitre, elle ne prend pas de place dans la texture. at : place dans l'objet entier, pour les images de contrôle."""
        self.name, self.o, self.at = name, join(*objs), Vector(at)
        self.o.name, self.clear, self.repeat = name, clear, repeat
        Piece.all.append(self)


def finish(o, sharp=35):
    """Triangles propres, normales lissées par la taille des faces."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-6)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=2e-6)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.6), use_dissolve_boundaries=False, verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
    bm.to_mesh(o.data)
    bm.free()
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(sharp))
    w = o.modifiers.new('w', 'WEIGHTED_NORMAL')
    w.keep_sharp, w.weight, w.mode = True, 60, 'FACE_AREA'
    t = o.modifiers.new('t', 'TRIANGULATE')
    t.min_vertices, t.keep_custom_normals = 4, True
    return apply(o)


def unwrap(objs, size, margin=4, angle=58):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        for l in list(o.data.uv_layers): o.data.uv_layers.remove(l)
        o.data.uv_layers.new(name='UV')
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=0, area_weight=0.6, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode='OBJECT')
    shrink_hidden(objs)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, rotate_method='ANY', scale=True, margin_method='FRACTION', margin=margin / size, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')


def shrink_hidden(objs, factor=0.3):
    """Les faces de matière « dark » (creux, intérieurs) prennent moins de place dans la texture : le reste y gagne."""
    from bpy_extras.mesh_utils import mesh_linked_uv_islands
    for o in objs:
        me = o.data
        dark = {i for i, m in enumerate(me.materials) if m and m.name.split('.')[0] == 'dark'}
        if not dark: continue
        uv = me.uv_layers[0].data
        for isl in mesh_linked_uv_islands(me):
            if sum(me.polygons[f].area for f in isl if me.polygons[f].material_index in dark) < 0.6 * sum(me.polygons[f].area for f in isl): continue
            loops = [l for f in isl for l in me.polygons[f].loop_indices]
            c = sum((uv[l].uv for l in loops), Vector((0, 0))) / len(loops)
            for l in loops: uv[l].uv = c + (uv[l].uv - c) * factor


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def bake(name, size=2048, engraving=None, samples=24, coats=None):
    """coats : autres habillages { suffixe : { matière : aspect } } ; seule la couleur change."""
    objs = [p.o for p in Piece.all if not p.clear]
    unwrap(objs, size)
    # Les pièces s'écartent : une pièce mobile ne salit pas sa voisine.
    for i, o in enumerate(objs): o.location.x = i * 5.0
    imgs = {}
    s = bpy.context.scene
    s.render.bake.margin = 8
    s.render.bake.margin_type = 'EXTEND'
    s.view_settings.view_transform = 'Raw' if 'Raw' in [v.identifier for v in s.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Standard'
    for mode, kind in (('color', 'EMIT'), ('mask', 'EMIT'), ('normal', 'NORMAL')) + ((('paint', 'EMIT'),) if PAINTED else ()):
        img = bpy.data.images.new(f'{name}_{mode}', size, size, alpha=False, float_buffer=mode == 'normal', is_data=mode != 'color')
        imgs[mode] = img
        for n in _mats:
            Look(n, mode, engraving)
            t = _mats[n].node_tree
            tx = t.nodes.new('ShaderNodeTexImage'); tx.image = img; tx.select = True; t.nodes.active = tx
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        s.cycles.samples = samples if mode != 'normal' else samples * 2
        bpy.ops.object.bake(type=kind, use_clear=True, margin=8)
    save_maps(name, imgs, size)
    for coat, swap in (coats or {}).items():
        img = bpy.data.images.new(f'{name}{coat}', size, size, alpha=False)
        for n in _mats:
            keep = LOOKS[n]; LOOKS[n] = LOOKS[swap.get(n, n)]
            Look(n, 'color', engraving); LOOKS[n] = keep
            t = _mats[n].node_tree; tx = t.nodes.new('ShaderNodeTexImage'); tx.image = img; tx.select = True; t.nodes.active = tx
        s.cycles.samples = samples
        bpy.ops.object.bake(type='EMIT', use_clear=True, margin=8)
        save_maps(name + coat, dict(color=img), size)
    for o in objs: o.location.x = 0


def save_maps(name, imgs, size):
    import numpy as np
    os.makedirs(TEX, exist_ok=True)
    def px(i):
        a = np.empty(size * size * 4, np.float32); i.pixels.foreach_get(a); return a.reshape(size, size, 4)
    def write(a, path, srgb=False):
        o = bpy.data.images.new('out', size, size, alpha=True, is_data=True)
        o.alpha_mode = 'CHANNEL_PACKED'
        o.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
        o.filepath_raw = path; o.file_format = 'PNG'; o.save(); bpy.data.images.remove(o)
    from remplir import fill
    c = px(imgs['color'])
    known = px(imgs['mask'])[..., :3].sum(-1) > 0 if 'mask' in imgs else c[..., :3].sum(-1) > 0
    c = fill(c, known); c[..., 3] = 1
    lin = c[..., :3]
    if imgs['color'].is_float: c[..., :3] = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(np.maximum(lin, 1e-6), 1 / 2.4) - 0.055)
    write(c, os.path.join(TEX, name + '_couleur.png'))
    if 'mask' not in imgs: return
    m = fill(px(imgs['mask']), known)
    k = np.zeros_like(m); k[..., 0] = m[..., 0]; k[..., 1] = m[..., 1]; k[..., 3] = 1 - m[..., 2]
    if 'paint' in imgs: k[..., 2] = fill(px(imgs['paint']), known)[..., 0]
    write(k, os.path.join(TEX, name + '_masque.png'))
    n = fill(px(imgs['normal']), known); n[..., 3] = 1
    write(n, os.path.join(TEX, name + '_relief.png'))


def write_vm(name):
    """<pièce>.vm : 'VM1', nom des textures, sommets, indices ; positions, normales, UV ; indices. Repère d'Unity."""
    total = 0
    for p in Piece.all:
        me = p.o.data
        uv = (me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name='UV')).data
        cn = me.corner_normals
        seen, V, I = {}, [], []
        for poly in me.polygons:
            assert len(poly.loop_indices) == 3
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                n = cn[li].vector; t = uv[li].uv
                key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t.x, 5), round(t.y, 5))
                if key not in seen:
                    seen[key] = len(V)
                    c = me.vertices[vi].co
                    V.append((c.x, c.z, c.y, n.x, n.z, n.y, t.x, t.y))
                I.append(seen[key])
        if p.repeat:
            one, V, I = (V, I), [], []
            for at, rot in p.repeat:
                q = unity_rot(rot); base = len(V)
                for x, y, z, nx, ny, nz, u, w in one[0]:
                    a, b = q @ Vector((x, y, z)), q @ Vector((nx, ny, nz))
                    V.append((a.x + at[0], a.y + at[1], a.z + at[2], b.x, b.y, b.z, u, w))
                I += [base + i for i in one[1]]
        path = os.path.join(OUT, p.name + '.vm')
        os.makedirs(os.path.dirname(path), exist_ok=True)
        label = name.encode()
        with open(path, 'wb') as f:
            f.write(b'VM1\0' + struct.pack('<i', len(label)) + label + struct.pack('<ii', len(V), len(I)))
            for v in V: f.write(struct.pack('<8f', *v))
            f.write(struct.pack(f'<{len(I)}I', *I))
        total += len(I) // 3
        print(f'  {p.name} : {len(I)//3} triangles, {len(V)} sommets')
    print(f'{name} : {total} triangles')


def write_tiled(path_name, objs, order, scale=1.0):
    """Grande architecture : textures répétées, UV en mètres sur chaque face ; order : matières, dans l'ordre des matières du jeu.
    Fichier « VM2 » : sommets, puis pour chaque matière son numéro et ses indices."""
    o = join(*objs); finish(o)
    me = o.data; cn = me.corner_normals
    seen, V, subs = {}, [], {}
    for poly in me.polygons:
        n = poly.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        sub = order.index(me.materials[poly.material_index].name)
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index; c = me.vertices[vi].co; m = cn[li].vector
            uv = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)
            if ax == 2 and False: uv = (c.y, c.x)
            key = (vi, ax, round(m.x, 3), round(m.y, 3), round(m.z, 3))
            if key not in seen: seen[key] = len(V); V.append((c.x, c.z, c.y, m.x, m.z, m.y, uv[0] * scale, uv[1] * scale))
            subs.setdefault(sub, []).append(seen[key])
    path = os.path.join(OUT, path_name + '.vm'); os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'wb') as f:
        f.write(b'VM2\0' + struct.pack('<ii', len(V), len(subs)))
        for v in V: f.write(struct.pack('<8f', *v))
        for k in sorted(subs): f.write(struct.pack('<ii', k, len(subs[k])) + struct.pack(f'<{len(subs[k])}I', *subs[k]))
    print(f'  {path_name} : {sum(map(len, subs.values()))//3} triangles, {len(V)} sommets, {len(subs)} matières')


def make(name, size=2048, engraving=None, sharp=35, shots=True, bake_it=True, coats=None, samples=24, **view):
    for p in Piece.all: finish(p.o, sharp)
    for p in Piece.all: print(f'  {p.name} : {tris(p.o)} triangles')
    if bake_it:
        bake(name, size, engraving, samples, coats)
        write_vm(name)
    if shots: photo(name, engraving, baked=bake_it, **view)


# ---------- Images de contrôle ----------

def photo(name, engraving=None, views=None, baked=True, res=(1600, 900), lens=70):
    """Rendu dans Blender ; baked : avec les textures cuites, comme dans le jeu."""
    if baked:
        m = bpy.data.materials.new('cuit'); m.use_nodes = True
        t = m.node_tree; p = t.nodes['Principled BSDF']; N, K = t.nodes.new, t.links.new
        def tex(kind, srgb=False):
            n = N('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(TEX, f'{name}_{kind}.png'))
            n.image.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'; n.image.alpha_mode = 'CHANNEL_PACKED'; return n
        c, k, r = tex('couleur', True), tex('masque'), tex('relief')
        K(c.outputs[0], p.inputs['Base Color'])
        s = N('ShaderNodeSeparateColor'); K(k.outputs[0], s.inputs[0]); K(s.outputs[0], p.inputs['Metallic'])
        inv = N('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; K(k.outputs[1], inv.inputs[1]); K(inv.outputs[0], p.inputs['Roughness'])
        nm = N('ShaderNodeNormalMap'); K(r.outputs[0], nm.inputs['Color']); K(nm.outputs[0], p.inputs['Normal'])
        for q in Piece.all:
            for i in range(len(q.o.data.materials)):
                if q.clear: Look(q.o.data.materials[i].name, 'view'); break
                q.o.data.materials[i] = m
    else:
        for n in _mats: Look(n, 'view', engraving)
    s = bpy.context.scene
    for q in Piece.all: q.o.location = B(q.at)
    lo, hi = Vector((9, 9, 9)), Vector((-9, -9, -9))
    for q in Piece.all:
        for v in q.o.data.vertices:
            for i in range(3): lo[i] = min(lo[i], v.co[i]); hi[i] = max(hi[i], v.co[i])
    mid, size = (lo + hi) / 2, (hi - lo).length
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True
    bg = w.node_tree.nodes['Background']; bg.inputs[0].default_value = (0.32, 0.35, 0.40, 1); bg.inputs[1].default_value = 0.55
    for at, e, sz in (((-1.2, -0.6, 1.6), 42, 0.9), ((1.6, 0.9, 1.0), 30, 0.6), ((0.2, 1.6, 0.4), 16, 0.8), ((0.3, -1.4, -0.6), 6, 1.0)):
        l = bpy.data.lights.new('l', 'AREA'); l.energy = e * size * size; l.size = sz * size
        o = bpy.data.objects.new('l', l); s.collection.objects.link(o); o.location = mid + Vector(at) * size
        o.rotation_euler = (mid - o.location).to_track_quat('-Z', 'Y').to_euler()
    s.view_settings.view_transform = 'AgX'
    s.cycles.samples = 64; s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = res
    os.makedirs(SHOTS, exist_ok=True)
    for i, v in enumerate(views or [dict(), dict(yaw=-50, pitch=12)]):
        cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); s.collection.objects.link(co); s.camera = co
        cam.lens = v.get('lens', lens); cam.clip_start = 0.005
        yaw, pitch = math.radians(v.get('yaw', 60)), math.radians(v.get('pitch', 14))
        d = B((math.sin(yaw) * math.cos(pitch), math.sin(pitch), math.cos(yaw) * math.cos(pitch)))
        target = B(v['at']) if 'at' in v else mid
        co.location = target + d * v.get('dist', size * 1.75)
        co.rotation_euler = (target - co.location).to_track_quat('-Z', 'Y').to_euler()
        s.render.filepath = os.path.join(SHOTS, f'bl_{name}_{i}.png')
        bpy.ops.render.render(write_still=True)


def marks(name, z0, z1, y0, y1, items, ppm=8000):
    """Marquages d'un flanc, dessinés avec Pillow (Python du système). items : [texte, z, y, hauteur, canal] ; canal 0 creusé, 1 peint en blanc, 2 en rouge.
    Un texte « O », « | », « - », « bullet » encadré de < > est une forme. z, y : milieu, en mètres."""
    import subprocess
    d = os.path.join(ROOT, '.superpowers', 'blend'); os.makedirs(d, exist_ok=True)
    out = []
    for sign in (1, -1):
        path = os.path.join(d, f'marques_{name}_{"d" if sign > 0 else "g"}.png')
        job = dict(path=path, w=int((z1 - z0) * ppm), h=int((y1 - y0) * ppm), ppm=ppm, z0=z0, z1=z1, y1=y1, sign=sign, items=[i[:5] for i in items if i[5] in (sign, 0)])
        subprocess.run(['python', os.path.join(ROOT, 'tools', 'blender', 'marques.py')], input=json.dumps(job).encode(), check=True)
        out.append((dict(path=path, z0=z0, z1=z1, y0=y0, y1=y1), sign))
    return out
