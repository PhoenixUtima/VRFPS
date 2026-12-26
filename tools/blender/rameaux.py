"""Rameaux de feuilles et touffe d'herbe, modelés feuille par feuille puis photographiés d'au-dessus : couleur + découpe (LeavesX.png) et relief (RameauX_N.png).
Même cadre que TreeAssets.cs : la tige part du milieu du bas et monte jusqu'à 0,86.
  bl.sh rameaux.py [Pine Oak Birch Grass]
"""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Vector, noise as mn

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Assets', 'VRFPS', 'Textures')
SIZE = 1024


class Mesh:
    def __init__(self): self.v, self.f, self.uv, self.c = [], [], [], []

    def grid(self, pts, uvs, cols, nu):
        b = len(self.v); self.v += pts; self.uv += uvs; self.c += cols; rows = len(pts) // nu
        for i in range(rows - 1):
            for k in range(nu - 1): a = b + i * nu + k; self.f.append((a, a + 1, a + nu + 1, a + nu))

    def make(self, mat):
        me = bpy.data.meshes.new('m'); me.from_pydata(self.v, [], self.f)
        u = me.uv_layers.new(name='UV'); c = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
        for l in me.loops: u.data[l.index].uv = self.uv[l.vertex_index]
        for i, q in enumerate(self.c): c.data[i].color = (*q, 1)
        for p in me.polygons: p.use_smooth = True
        o = bpy.data.objects.new('m', me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat); return o


def leaf(M, base, dir_, L, W, kind, rng, dark, light, z=0.0, droop=0.25):
    """Limbe : plié le long de la nervure, bord lobé ou dentelé, bout qui retombe."""
    d = Vector((dir_[0], dir_[1], 0)).normalized(); s = Vector((-d.y, d.x, 0)); roll = rng.uniform(-0.75, 0.75); up = Vector((0, 0, 1))
    sr = s * math.cos(roll) + up * math.sin(roll); n = d.cross(sr) * 1; n = n if n.z > 0 else -n
    lift = rng.uniform(-0.05, 0.45); nu, nv = 13, 40 if kind == 'Oak' else 26
    shade = rng.random(); tone = [a + (b - a) * shade for a, b in zip(dark, light)]
    if rng.random() < 0.10: tone = [tone[0] * 1.5, tone[1] * 1.15, tone[2] * 0.75]  # feuille qui jaunit
    pts, uvs, cols = [], [], []; sd = rng.uniform(0, 99)
    for i in range(nv):
        t = i / (nv - 1); c = Vector(base) + d * (L * t)
        c.z += z + L * (lift * t - droop * 2.2 * t * t)
        if kind == 'Oak':
            half = W * max(0.0, math.sin(math.pi * min(1, t ** 1.35 * 1.0))) ** 0.55 if 0 < t < 1 else 0
            half *= (0.70 + 0.34 * abs(math.cos(t * 4.6 * math.pi))) if t > 0.08 else 0.35
            if t < 0.10: half = W * 0.05
        else:
            half = W * (math.sin(math.pi * t ** 0.72) ** 0.9 if 0 < t < 1 else 0) * (1 + 0.05 * ((i * 3) % 2 * 2 - 1))
            if t < 0.10: half = W * 0.05
        for k in range(nu):
            u = k / (nu - 1) * 2 - 1; a = abs(u)
            wob = 0.05 * L * mn.noise(Vector((t * 4 + sd, u * 2, 1)))
            p = c + sr * (half * u) + n * (half * (0.32 * a - 0.18 * a * a) + wob)
            vein = 1.0 if a < 0.07 else 0.0
            pts.append(tuple(p)); uvs.append((u * 0.5 + 0.5, t))
            m = 0.88 + 0.24 * mn.noise(Vector((t * 5 + sd, u * 3, 4))); e = 1 - 0.25 * a ** 5
            cols.append(tuple(min(1, max(0, q * m * e * (0.9 + 0.2 * t) + vein * 0.03)) for q in tone))
    M.grid(pts, uvs, cols, nu)


def twig(M, a, b, r0, r1, col, bend=0.0, seg=10, z0=0.0, z1=0.0):
    a, b = Vector((*a, z0)), Vector((*b, z1)); d = (b - a); s = Vector((-d.y, d.x, 0)).normalized(); path = []
    pts, uvs, cols = [], [], []
    for i in range(seg + 1):
        t = i / seg; c = a + d * t + s * (bend * d.length * math.sin(math.pi * t)); path.append(c); r = r0 + (r1 - r0) * t
        for k in range(8):
            w = 2 * math.pi * k / 7; pts.append(tuple(c + s * (r * math.cos(w)) + Vector((0, 0, r * math.sin(w))))); uvs.append((-1, t)); m = 0.8 + 0.4 * mn.noise(Vector((t * 30, k, 3))); cols.append(tuple(q * m for q in col))
    M.grid(pts, uvs, cols, 8); return path


def needle(M, base, d, L, w, col, curve):
    d = Vector(d).normalized(); s = d.cross(Vector((0, 0, 1))).normalized(); u = s.cross(d); pts, uvs, cols = [], [], []
    for i in range(6):
        t = i / 5; c = Vector(base) + d * (L * t) + s * (curve * L * t * t) ; r = w * (1 - t ** 3) * (0.6 + 0.4 * min(1, t * 8))
        for k in range(4): a = 2 * math.pi * k / 3; pts.append(tuple(c + s * (r * math.cos(a)) + u * (r * math.sin(a)))); uvs.append((-1, t)); cols.append(tuple(q * (0.75 + 0.45 * t) for q in col))
    M.grid(pts, uvs, cols, 4)


def turn(v, deg): a = math.radians(deg); return Vector((v[0] * math.cos(a) - v[1] * math.sin(a), v[0] * math.sin(a) + v[1] * math.cos(a)))


def build(kind):
    M = Mesh(); rng = random.Random({'Pine': 5, 'Oak': 11, 'Birch': 23, 'Grass': 31}[kind]); R = rng.uniform
    if kind == 'Grass':
        for i in range(150):
            x = 0.5 + rng.gauss(0, 0.13); x = min(0.80, max(0.20, x)); z = R(-0.15, 0.15); L = R(0.35, 0.98) * (1 - 0.5 * abs(x - 0.5)); lean = (x - 0.5) * 36 + R(-12, 12)
            dry = rng.random() < 0.30; g = (R(0.20, 0.30), R(0.26, 0.36), R(0.075, 0.13)) if not dry else (R(0.42, 0.55), R(0.36, 0.44), R(0.18, 0.24))
            pts, uvs, cols = [], [], []; w = R(0.0035, 0.0078); kink = R(-0.16, 0.16); s0 = R(-0.8, 0.8)
            for k in range(18):
                t = k / 17; a = math.radians(lean + math.degrees(kink) * t * t * 1.6); c = Vector((x + math.sin(a) * L * t, -0.02 + math.cos(a) * L * t, z + 0.1 * t)); sd = Vector((math.cos(a), -math.sin(a), s0))
                half = w * (1 - t ** 2.2)
                for u in (-1, 0, 1): pts.append(tuple(c + sd * half * u + Vector((0, 0, -0.35 * half * (u == 0))))); uvs.append((-1, t)); f = 0.55 + 0.60 * t ** 0.7; q = [g[j] * f for j in range(3)]; q[0] += 0.10 * max(0, t - 0.75); cols.append(tuple(q))
            M.grid(pts, uvs, cols, 3)
            if dry and rng.random() < 0.5 and L > 0.6:  # épi
                for j in range(16): e = Vector(pts[-2]) - Vector((math.sin(a), math.cos(a), 0)) * (j * 0.0085); needle(M, e, (math.sin(a) + (0.55 if j % 2 else -0.55), math.cos(a), 0.2), 0.026, 0.0028, (0.50, 0.42, 0.24), 0)
        return M
    pine, oak = kind == 'Pine', kind == 'Oak'; wood = (0.115, 0.075, 0.045) if not pine else (0.15, 0.085, 0.045)
    dark, light = ((0.028, 0.068, 0.012), (0.120, 0.205, 0.040)) if oak else ((0.055, 0.110, 0.018), (0.185, 0.270, 0.060))
    stems = [((0.5, -0.02), (0.5 + R(-0.02, 0.02), 0.84), 0.0075, 0.0025)]
    n = 13 if pine else 9
    for i in range(n):
        t = min(0.97, max(0.05, 0.05 + 0.80 * i / (n - 1) + R(-0.03, 0.03))); a = Vector((0.5, t * 0.84)); reach = 0.40 * (1 - 0.55 * t) * R(0.70, 1.12)
        d = turn((0, 1), (1 if i % 2 else -1) * R(34, 66)); stems.append((tuple(a), tuple(a + d * reach), 0.0042, 0.0014))
    for si, (a, b, r0, r1) in enumerate(stems):
        z1 = R(-0.03, 0.03); path = twig(M, a, b, r0, r1, wood, R(-0.06, 0.06), 10, 0, z1); ln = (Vector(b) - Vector(a)).length
        at = lambda s: (lambda f: path[int(f)].lerp(path[min(10, int(f) + 1)], f - int(f)))(min(9.999, max(0, s / ln * 10)))
        d = (Vector(b) - Vector(a)).normalized()
        if pine:
            s = 0.012
            while s < ln:
                p = at(s)
                for k in range(5):
                    side = R(-1, 1); a_ = R(26, 62) * (1 if side > 0 else -1); q = turn(d, a_); g = R(0, 1); col = (0.026 + 0.050 * g, 0.075 + 0.075 * g, 0.018 + 0.022 * g); needle(M, tuple(p), (q.x, q.y, R(-0.55, 0.75)), R(0.055, 0.092) * (1 - 0.3 * s / ln), 0.0019, col, R(-0.12, 0.12))
                s += 0.0048
            for k in range(26): q = turn(d, R(-38, 38)); needle(M, tuple(path[-1]), (q.x, q.y, R(-0.4, 0.6)), R(0.05, 0.08), 0.0019, (0.075, 0.16, 0.035), 0)
        else:
            s, k = 0.045, 0; every = 0.034 if oak else 0.026
            while s <= ln:
                p = at(s); side = 1 if k % 2 else -1; q = turn(d, side * R(32, 72)); L = R(0.095, 0.150) if oak else R(0.062, 0.098); W = L * (R(0.27, 0.34) if oak else R(0.31, 0.40)); e = p + Vector((q.x, q.y, 0)) * 0.012
                tip = e + Vector((q.x, q.y, 0)) * L
                if 0.012 < tip.x < 0.988 and 0.01 < tip.y < 0.985 and 0.02 < tip.x + W * abs(q.y) * 0: twig(M, (p.x, p.y), (e.x, e.y), 0.0014, 0.0011, (0.20, 0.17, 0.05), 0, 3, p.z, p.z); leaf(M, (e.x, e.y, 0), q, L, W, kind, rng, dark, light, p.z + R(-0.02, 0.05))
                s += every * R(0.7, 1.2); k += 1
            for j in (-24, 0, 26): q = turn(d, j + R(-6, 6)); L = R(0.09, 0.13) * (1 if oak else 0.72); tip = path[-1] + Vector((q.x, q.y, 0)) * L; leaf(M, tuple(path[-1]), q, L, L * 0.31, kind, rng, dark, light, R(0, 0.03)) if 0.012 < tip.x < 0.988 and tip.y < 0.985 else None
    return M


def material(kind, mode):
    m = bpy.data.materials.new(mode); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); N, K = t.nodes.new, t.links.new
    def ma(op, *v):
        n = N('ShaderNodeMath'); n.operation = op
        for i, x in enumerate(v): K(x, n.inputs[i]) if not isinstance(x, (int, float)) else setattr(n.inputs[i], 'default_value', x)
        return n.outputs[0]
    uv = N('ShaderNodeUVMap'); uv.uv_map = 'UV'; sp = N('ShaderNodeSeparateXYZ'); K(uv.outputs[0], sp.inputs[0])
    u = ma('SUBTRACT', ma('MULTIPLY', sp.outputs[0], 2), 1); au = ma('ABSOLUTE', u); isleaf = ma('GREATER_THAN', sp.outputs[0], -0.5)
    # Nervures : la principale, puis les obliques qui partent vers le bord.
    w = ma('FRACT', ma('SUBTRACT', ma('MULTIPLY', sp.outputs[1], 8.0), ma('MULTIPLY', au, 2.4))); lat = ma('SUBTRACT', 1, ma('MINIMUM', ma('MULTIPLY', ma('ABSOLUTE', ma('SUBTRACT', w, 0.5)), 9), 1)); mid = ma('SUBTRACT', 1, ma('MINIMUM', ma('MULTIPLY', au, 14), 1))
    vein = ma('MULTIPLY', ma('MAXIMUM', ma('MULTIPLY', lat, 0.55), mid), isleaf)
    e = N('ShaderNodeEmission'); out = N('ShaderNodeOutputMaterial'); K(e.outputs[0], out.inputs[0])
    if mode == 'couleur':
        c = N('ShaderNodeVertexColor'); c.layer_name = 'Col'; mx = N('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'ADD'; mx.inputs[0].default_value = 1
        K(c.outputs[0], mx.inputs[6]); vc = N('ShaderNodeCombineColor'); K(ma('MULTIPLY', vein, 0.055), vc.inputs[0]); K(ma('MULTIPLY', vein, 0.065), vc.inputs[1]); K(ma('MULTIPLY', vein, 0.018), vc.inputs[2]); K(vc.outputs[0], mx.inputs[7])
        ao = N('ShaderNodeAmbientOcclusion'); ao.samples = 8; ao.inputs['Distance'].default_value = 0.10; g = ma('ADD', ma('MULTIPLY', ao.outputs['AO'], 0.62), 0.38)
        mu = N('ShaderNodeMix'); mu.data_type = 'RGBA'; mu.blend_type = 'MULTIPLY'; mu.inputs[0].default_value = 1; K(mx.outputs[2], mu.inputs[6]); gc = N('ShaderNodeCombineColor'); [K(g, gc.inputs[i]) for i in range(3)]; K(gc.outputs[0], mu.inputs[7]); K(mu.outputs[2], e.inputs[0])
    else:
        b = N('ShaderNodeBump'); b.inputs['Strength'].default_value = 0.6; b.inputs['Distance'].default_value = 0.002; K(vein, b.inputs['Height'])
        s = N('ShaderNodeSeparateXYZ'); K(b.outputs[0], s.inputs[0]); sg = ma('SIGN', s.outputs[2]); cc = N('ShaderNodeCombineColor')
        K(ma('ADD', ma('MULTIPLY', ma('MULTIPLY', s.outputs[0], sg), 0.5), 0.5), cc.inputs[0]); K(ma('ADD', ma('MULTIPLY', ma('MULTIPLY', s.outputs[1], sg), 0.5), 0.5), cc.inputs[1]); K(ma('ADD', ma('MULTIPLY', ma('ABSOLUTE', s.outputs[2]), 0.5), 0.5), cc.inputs[2]); K(cc.outputs[0], e.inputs[0])
    return m


def spread(a):
    """Étale la couleur sous le vide : pas de liseré sombre de loin."""
    rgb, al = a[..., :3].copy(), a[..., 3]; known = al > 0.35; mean = rgb[known].mean(0) if known.any() else np.zeros(3); acc = np.where(known[..., None], rgb, 0); w = known.astype(float)
    for r in (1, 2, 4, 8, 16, 32):
        s, k = acc.copy(), w.copy()
        for ax in (0, 1):
            for d in (-r, r): s += np.roll(acc, d, ax); k += np.roll(w, d, ax)
        fill = (w == 0) & (k > 0); acc[fill] = s[fill] / k[fill][:, None]; w[fill] = 1
    return np.where(w[..., None] > 0, acc, mean)


def main():
    names = [a for a in sys.argv[sys.argv.index('--') + 1:]] or ['Pine', 'Oak', 'Birch', 'Grass']
    for kind in names:
        bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
        o = build(kind).make(material(kind, 'couleur'))
        cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 1; c = bpy.data.objects.new('c', cam); s.collection.objects.link(c); c.location = (0.5, 0.5, 3); s.camera = c
        s.render.engine = 'CYCLES'; s.cycles.samples = 48; s.cycles.use_denoising = False; s.cycles.max_bounces = 1; s.render.film_transparent = True; s.render.resolution_x = s.render.resolution_y = SIZE
        pr = bpy.context.preferences.addons['cycles'].preferences if 'cycles' in bpy.context.preferences.addons else None
        if pr:
            pr.compute_device_type = 'OPTIX'; pr.get_devices()
            for d in pr.devices: d.use = d.type == 'OPTIX'
            s.cycles.device = 'GPU'
        s.view_settings.view_transform = 'Raw'; s.render.image_settings.file_format = 'OPEN_EXR'; s.render.image_settings.color_depth = '32'
        got = {}
        for mode in ('couleur', 'relief'):
            if mode == 'relief': o.data.materials[0] = material(kind, 'relief')
            path = os.path.join(ROOT, '.superpowers', f'rameau_{mode}.exr'); s.render.filepath = path; bpy.ops.render.render(write_still=True)
            im = bpy.data.images.load(path, check_existing=False); a = np.empty(SIZE * SIZE * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(SIZE, SIZE, 4); al = np.clip(a[..., 3:4], 1e-4, 1); got[mode] = np.concatenate([a[..., :3] / al, a[..., 3:4]], -1); bpy.data.images.remove(im); os.remove(path)
        col = spread(got['couleur']); srgb = np.where(col <= 0.0031308, col * 12.92, 1.055 * np.clip(col, 0, 1) ** (1 / 2.4) - 0.055)
        nor = spread(np.concatenate([got['relief'][..., :3], got['couleur'][..., 3:4]], -1))
        for name, rgb, alpha in ((f'Leaves{kind}.png', srgb, got['couleur'][..., 3:4]), (f'Rameau{kind}_N.png', nor, np.ones((SIZE, SIZE, 1)))):
            im = bpy.data.images.new(name, SIZE, SIZE, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.colorspace_settings.name = 'Non-Color'
            im.pixels.foreach_set(np.concatenate([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)], -1).astype(np.float32).ravel()); im.filepath_raw = os.path.join(OUT, name); im.file_format = 'PNG'; im.save()
        print(f'{kind} : {len(o.data.polygons)} faces, couverture {float((got["couleur"][..., 3] > 0.4).mean()):.2f}')


if __name__ == '__main__': main()
