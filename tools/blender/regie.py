"""Poste de l'opérateur : le menu du casque pendant une partie (choix 8 B du joueur). Un grand écran au mur, un plus petit sur les bureaux, une lampe.
La lumière est calculée ici et cuite dans les images : dans le jeu, la pièce ne coûte aucune lampe et ne dépend pas de l'heure de la ville.
Repère : mur des écrans en z = 0, le joueur en z = 2,15, tourné vers lui ; cotes reprises par RegieBuilder.cs.
  bl.sh regie.py [essai | Mur | Piece | Objets]
"""
import os, sys, struct
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
from auvent import flaking
import atelier
import numpy as np
SHOW = os.path.join(TEX, '..')
EYE = (0.0, 1.50, 2.15)
BIG, LOW = (1.42, (0, 0.7184, -0.02)), (0.80, (0, 0.386, 0.30))              # télévision : échelle, place
W, D, H = 2.7, 3.6, 2.75


def picture(path, data=False):
    i = bpy.data.images.load(path, check_existing=True); i.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; i.alpha_mode = 'CHANNEL_PACKED'; return i


def cooked(name, path, box=None, gain=1.0, bump=0.006):
    """Matière du jeu. box : mètres par répétition, images posées à plat selon la face ; sinon, celles du modèle."""
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; N, K = t.nodes.new, t.links.new; p = t.nodes['Principled BSDF']
    ends = ('_A.png', '_M.png', '_N.png') if box else ('_couleur.png', '_masque.png', '_relief.png'); out = []
    for i, e in enumerate(ends):
        n = N('ShaderNodeTexImage'); n.image = picture(path + e, i > 0)
        if box:
            g = N('ShaderNodeNewGeometry'); mp = N('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1 / box,) * 3; K(g.outputs['Position'], mp.inputs['Vector']); K(mp.outputs[0], n.inputs['Vector']); n.projection = 'BOX'; n.projection_blend = 0.02
        out.append(n)
    c, k, r = out; hs = N('ShaderNodeHueSaturation'); hs.inputs['Value'].default_value = gain; K(c.outputs[0], hs.inputs['Color'])
    s = N('ShaderNodeSeparateColor'); K(k.outputs[0], s.inputs[0]); ao = N('ShaderNodeMix'); ao.data_type = 'RGBA'; ao.blend_type = 'MULTIPLY'; ao.inputs[0].default_value = 0.6; K(hs.outputs[0], ao.inputs[6]); cb = N('ShaderNodeCombineColor'); [K(s.outputs[1], cb.inputs[j]) for j in range(3)]; K(cb.outputs[0], ao.inputs[7]); K(ao.outputs[2], p.inputs['Base Color'])
    inv = N('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; K(k.outputs[1], inv.inputs[1]); K(inv.outputs[0], p.inputs['Roughness'])
    if box: b = N('ShaderNodeBump'); b.inputs['Distance'].default_value = bump; bw = N('ShaderNodeRGBToBW'); K(c.outputs[0], bw.inputs[0]); K(bw.outputs[0], b.inputs['Height']); K(b.outputs[0], p.inputs['Normal'])
    else: nm = N('ShaderNodeNormalMap'); nm.uv_map = 'jeu'; K(r.outputs[0], nm.inputs['Color']); K(nm.outputs[0], p.inputs['Normal'])
    for n in out if not box else (): u = N('ShaderNodeUVMap'); u.uv_map = 'jeu'; K(u.outputs[0], n.inputs['Vector'])
    return m


def model(name, scale=1.0, yaw=0.0, at=(0, 0, 0), tilt=0.0):
    """Un modèle du jeu, avec ses images."""
    with open(os.path.join(OUT, name + '.vm'), 'rb') as f: d = f.read()
    n = struct.unpack_from('<i', d, 4)[0]; look = d[8:8 + n].decode(); nv, ni = struct.unpack_from('<ii', d, 8 + n); o = 16 + n
    v = np.frombuffer(d, '<f4', nv * 8, o).reshape(-1, 8); f = np.frombuffer(d, '<i4', ni, o + nv * 32).reshape(-1, 3); q = unity_rot((tilt, yaw, 0))
    me = bpy.data.meshes.new(name); me.from_pydata([B(tuple(q @ Vector([float(c) * scale for c in p[:3]]) + Vector(at))) for p in v], [], [tuple(int(i) for i in t) for t in f])
    uv = me.uv_layers.new(name='jeu').data; idx = f.ravel(); [setattr(uv[l], 'uv', (float(v[i, 6]), float(v[i, 7]))) for l, i in enumerate(idx)]
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); me.materials.append(MATS.setdefault(look, cooked(look, os.path.join(TEX, look))) if look not in MATS else MATS[look])
    me.shade_smooth(); return ob


MATS = {}
def plain(name, c, rough=0.5, metal=0.0, glow=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; p = m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value = (*c, 1); p.inputs['Roughness'].default_value = rough; p.inputs['Metallic'].default_value = metal
    if glow: p.inputs['Emission Color'].default_value = (*glow[0], 1); p.inputs['Emission Strength'].default_value = glow[1]
    return m
def dress(o, m): o.data.materials.clear(); o.data.materials.append(m); return o


def scene():
    T = lambda n: os.path.join(SHOW, n); brick = cooked('brique', T('Brick'), 1.0, 0.95); plaster = cooked('enduit', T('Plaster') if os.path.exists(T('Plaster_A.png')) else T('Concrete'), 1.6, 1.10, 0.0022); floor = cooked('sol', T('Concrete'), 1.4, 0.8)
    wall = [dress(bx(-W, W, 0, H, -0.10, 0, 'dark', 0), brick), dress(flaking(2 * W, H, 63, 0.27, lambda u, y, q: (-W + u, y, q)), plaster)]
    room = [dress(o, plaster) for o in (bx(-W - 0.1, -W, 0, H, 0, D, 'dark', 0), bx(W, W + 0.1, 0, H, 0, D, 'dark', 0), bx(-W, W, 0, H, D, D + 0.1, 'dark', 0))] + [dress(bx(-W, W, H, H + 0.1, 0, D, 'dark', 0), plain('plafond', (0.045, 0.045, 0.047), 0.9))] + [dress(bx(-W, W, -0.1, 0, 0, D, 'dark', 0), floor)]
    black, zinc, green = plain('noir', (0.02, 0.021, 0.022), 0.5), plain('zinc', (0.25, 0.26, 0.26), 0.4, 0.5), plain('vert', (0.045, 0.070, 0.050), 0.45)
    wood = LOOKS['chene.x']['color']; board = plain('planche', tuple(c * 0.55 for c in wood), 0.7)
    o = [model('Furniture/Television_objet0', BIG[0], 0, BIG[1]), model('Furniture/Television_objet0', LOW[0], 0, LOW[1]), model('Furniture/Desk', 1, 0, (-0.62, 0, 0.12)), model('Furniture/Desk', 1, 0, (0.80, 0, 0.12)), model('Furniture/OfficeChair', 1, 205, (-1.10, 0, 1.40)),
         model('Range/AmmoCrate', 1.25, -14, (1.05, 0.75, 0.46)), model('Held/Grenade', 1, 30, (-0.72, 0.785, 0.62), 90)]
    o += [dress(bevel(bx(-0.53, 0.53, 1.36, 1.395, 0, 0.29, 'dark', 0), 0.003, 1), board)] + [dress(bx(x - 0.015, x + 0.015, 1.22, 1.36, 0, 0.20, 'dark', 0.002), black) for x in (-0.36, 0.36)]
    # lampe de bureau fixée au mur
    c = Vector((-1.24, 1.66, 0.55)); d = Vector((0.34, -0.90, -0.10)).normalized(); f = Vector((0, 0, 1)); x = f.cross(d).normalized(); y = d.cross(x)
    shade = lathe([(-0.02, 0), (-0.02, 0.040), (0.02, 0.055), (0.05, 0.10), (0.10, 0.145), (0.112, 0.150), (0.108, 0.143), (0.055, 0.095), (0.022, 0.048), (0.005, 0)], (0, 0, 0), 'z', 32, 'dark'); bulb = ball((0, 0, 0.055), 0.034, 'dark', 16)
    for q in (shade, bulb): bend(q, lambda a, b, e: tuple(c + x * a + y * b + d * e))
    s = c - d * 0.02; o += [dress(shade, green), dress(tube([tuple(s), tuple(s - d * 0.10), (-1.36, 2.02, 0.36), (-1.36, 2.13, 0.10), (-1.36, 2.13, 0.0)], 0.010, 'dark', 9), black), dress(lathe([(-0.0, 0), (0, 0.045), (0.012, 0.045), (0.016, 0.030), (0.016, 0)], (-1.36, 2.13, 0), 'z', 20, 'dark'), black)]
    glow = dress(bulb, plain('ampoule', (1, 0.8, 0.5), 0.5, 0, ((1, 0.80, 0.52), 14))); o.append(glow)
    o.append(dress(tube([(0.10, 0.93, 0.32), (0.16, 0.80, 0.22), (0.30, 0.765, 0.16), (0.42, 0.74, 0.115), (0.44, 0.40, 0.112), (0.40, 0.02, 0.15)], 0.0045, 'dark', 6), black))
    o.append(dress(tube([(0.30, 1.42, 0.10), (0.42, 1.30, 0.012), (0.50, 0.90, 0.010), (0.52, 0.60, 0.010)], 0.0045, 'dark', 6), black))
    # lumières
    col = bpy.context.scene.collection
    def light(kind, at, to, power, color, size=0.05, angle=70):
        l = bpy.data.lights.new('l', kind); l.energy = power; l.color = color; e = bpy.data.objects.new('l', l); col.objects.link(e); e.location = B(at); e.rotation_euler = (B(to) - B(at)).to_track_quat('-Z', 'Y').to_euler(); return l
    l = light('SPOT', tuple(c + d * 0.10), tuple(c + d), 48, (1, 0.80, 0.55)); l.spot_size = R(132); l.spot_blend = 0.7; l.shadow_soft_size = 0.05
    for k, (px, py, pz) in (BIG, LOW):                                    # la lueur des deux écrans
        l = light('AREA', (px, py + 0.873 * k, pz + 0.24 * k), (px, py + 0.873 * k - 0.15, 3), 7 * k * k, (0.72, 0.84, 1.0)); l.shape = 'RECTANGLE'; l.size, l.size_y = 1.02 * k, 0.55 * k
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True; bg = w.node_tree.nodes['Background']; bg.inputs[0].default_value = (0.42, 0.50, 0.62, 1); bg.inputs[1].default_value = 0.0
    l = light('AREA', (0, H - 0.1, 2.2), (0, 0, 1.4), 9, (0.62, 0.74, 1.0)); l.size = 2.4   # un peu de clair dans la pièce, pour qu'elle ne soit jamais noire
    return wall, room, o


def flat(o, fn):
    me = o.data; lay = me.uv_layers.new(name='cuit'); lay.active = True
    for p in me.polygons:
        for li in p.loop_indices: c = me.vertices[me.loops[li].vertex_index].co; lay.data[li].uv = fn(c.x, c.z, c.y)


def bake_light(o, name, size, samples, frontal=None, margin=6):
    s = bpy.context.scene; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    if frontal: flat(o, frontal)
    else:
        lay = o.data.uv_layers.new(name='cuit'); lay.active = True
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=R(62), island_margin=3 / size[0]); bpy.ops.object.mode_set(mode='OBJECT')
    o.data.uv_layers['cuit'].active_render = True
    img = bpy.data.images.new(name, *size, alpha=False, float_buffer=True, is_data=True)
    for m in o.data.materials: tx = m.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = img; u = m.node_tree.nodes.new('ShaderNodeUVMap'); u.uv_map = 'cuit'; m.node_tree.links.new(u.outputs[0], tx.inputs[0]); [setattr(k, 'select', False) for k in m.node_tree.nodes]; tx.select = True; m.node_tree.nodes.active = tx
    s.cycles.samples = samples; b = s.render.bake; b.use_pass_direct = b.use_pass_indirect = b.use_pass_diffuse = b.use_pass_emit = True; b.use_pass_glossy = b.use_pass_transmission = False
    bpy.ops.object.bake(type='COMBINED', use_clear=True, margin=margin)
    a = np.empty(size[0] * size[1] * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(size[1], size[0], 4); return a


def store(a, name, gain):
    """Tons serrés dans les clairs (l'ampoule), enregistrés en sRGB."""
    c = np.clip(a[..., :3] * gain, 0, None); c = c * (1 + c / 6.0) / (1 + c); c = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1 / 2.4) - 0.055)
    o = np.ones_like(a); o[..., :3] = np.clip(c, 0, 1); h, w = a.shape[:2]; i = bpy.data.images.new('out', w, h, alpha=False, is_data=True); i.pixels.foreach_set(o.astype(np.float32).ravel()); i.filepath_raw = os.path.join(TEX, name + '_couleur.png'); i.file_format = 'PNG'; i.save()


def write(o, name, look):
    me = o.data; me.calc_loop_triangles(); uv = me.uv_layers['cuit'].data; seen, V, I = {}, [], []; cn = me.corner_normals
    for t in me.loop_triangles:
        for li in t.loops:
            vi = me.loops[li].vertex_index; q = uv[li].uv; k = (vi, round(q.x, 5), round(q.y, 5))
            if k not in seen: seen[k] = len(V); c = me.vertices[vi].co; n = cn[li].vector; V.append((c.x, c.z, c.y, n.x, n.z, n.y, q.x, q.y))
            I.append(seen[k])
    p = os.path.join(OUT, name + '.vm'); os.makedirs(os.path.dirname(p), exist_ok=True); l = look.encode()
    with open(p, 'wb') as f: f.write(b'VM1\0' + struct.pack('<i', len(l)) + l + struct.pack('<ii', len(V), len(I))); [f.write(struct.pack('<8f', *v)) for v in V]; f.write(struct.pack(f'<{len(I)}I', *I))
    print(f'  {name} : {len(I) // 3} triangles, {len(V)} sommets')


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; trial = 'essai' in args
    clean(); wall, room, things = scene(); s = bpy.context.scene; s.cycles.max_bounces = 5; s.cycles.use_denoising = True
    cam = bpy.data.cameras.new('c'); cam.angle = R(80); co = bpy.data.objects.new('c', cam); s.collection.objects.link(co); co.location = B(EYE); co.rotation_euler = (B((0, 1.45, 0)) - B(EYE)).to_track_quat('-Z', 'Y').to_euler(); s.camera = co
    s.render.resolution_x, s.render.resolution_y = 1400, 900; s.cycles.samples = 96; s.view_settings.view_transform = 'Standard'; s.view_settings.exposure = 0.0; os.makedirs(SHOTS, exist_ok=True); s.render.filepath = os.path.join(SHOTS, 'bl_Regie.png'); bpy.ops.render.render(write_still=True)
    if trial: return
    n = 512
    for name, parts, size, fr in (('Mur', wall, (4096, 2048), lambda x, y, z: ((x + W) / (2 * W), y / H)), ('Piece', room, (1024, 1024), None), ('Objets', things, (4096, 4096), None)):
        if args and name not in args: continue
        for q in parts:
            if q.data.uv_layers.get('jeu') is None: q.data.uv_layers.new(name='jeu')
        o = join(*parts); store(bake_light(o, name, size, n, fr), 'Regie_' + name, 1.0); write(o, 'Range/Regie' + name, 'Regie_' + name)


if __name__ == '__main__': main()
