"""Soldats CC0 (docs/da/sources.md) -> combattants du jeu : maillages allégés, raccordés aux pièces de PlayerBody, et leurs textures.
Usage : MESHOPT=<dossier où « npm i meshoptimizer » a été fait> python tools/combattants.py <homme articulé.glb> <homme complet.glb> <femme articulée.glb> <femme complète.glb>
Le corps vient du modèle articulé ; la tête et le casque, du modèle complet (textures 4096), avec leur propre texture.
Sorties : Assets/VRFPS/Editor/Fighters/*.bytes (lus par FighterMeshes.cs) et Assets/VRFPS/Textures/Fighter*.jpg."""
import io, json, os, struct, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageFilter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

TYPES = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
SIZE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
# Ordre des os : celui de FighterMeshes.Bones.
BONES = ['Torso', 'Pelvis', 'UpperArmL', 'UpperArmR', 'ForearmL', 'ForearmR', 'ThighL', 'ThighR', 'ShinL', 'ShinR', 'BootL', 'BootR', 'Neck', 'Head']
RIG = {'Hips': 'Pelvis', 'Spine02': 'Torso', 'Spine01': 'Torso', 'Spine': 'Torso', 'neck': 'Neck', 'Head': 'Head', 'head_end': 'Head', 'headfront': 'Head'}
for s, c in (('Left', 'L'), ('Right', 'R')):
    RIG.update({s + 'Shoulder': 'Torso', s + 'Arm': 'UpperArm' + c, s + 'ForeArm': 'Forearm' + c, s + 'Hand': 'Hand' + c,
                s + 'UpLeg': 'Thigh' + c, s + 'Leg': 'Shin' + c, s + 'Foot': 'Boot' + c, s + 'ToeBase': 'Boot' + c})
# Articulations relevées sur chaque modèle (m, repère du fichier : sa gauche en +x). neck : base du cou ; mid : milieu du buste en z.
MODELS = {
    'Man': dict(eyes=(0, 1.653, 0.125), neck=1.450, waist=1.010, hip=(0.100, 0.930), ankle=0.085, mid=0.000, front=0.108, back=0.112, side=0.190),
    'Woman': dict(eyes=(0, 1.612, 0.068), neck=1.366, waist=1.000, hip=(0.090, 0.920), ankle=0.085, mid=-0.025, front=0.108, back=0.112, side=0.180),
}
TARGETS = (34000, 9000)  # triangles : de près, de loin
HEADS = (18000, 2400)   # tête et casque
ATLAS = 2048             # texture de la tête
CLOTH = 0.70             # luminosité moyenne du tissu, à multiplier par la couleur de la tenue


class Glb:
    def __init__(s, f):
        b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
        s.j, s.bin = json.loads(b[20:20 + n]), b[28 + n:]
    def acc(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = np.dtype(TYPES[a['componentType']]); c = SIZE[a['type']]
        return np.ndarray((a['count'], c), t, s.bin, v.get('byteOffset', 0) + a.get('byteOffset', 0), (v.get('byteStride', t.itemsize * c), t.itemsize)).copy()
    def image(s, tex):
        v = s.j['bufferViews'][s.j['images'][s.j['textures'][tex['index']]['source']]['bufferView']]
        o = v.get('byteOffset', 0); return np.asarray(Image.open(io.BytesIO(s.bin[o:o + v['byteLength']])).convert('RGB'), np.float32) / 255


def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def unit(v): return v / np.linalg.norm(v)


def frame(origin, down, forward=(0, 0, 1), ratio=1.0):
    """Matrice de liaison d'une pièce : origine à l'articulation, -y vers la suivante, +z devant ; ratio : longueur voulue / longueur d'origine."""
    y = -unit(np.array(down, float)); z = np.array(forward, float); z = unit(z - y * (z @ y)); x = np.cross(y, z)
    m = np.eye(4); m[:3, :3] = np.stack([x, y, z], 1); m[:3, 3] = origin
    return np.diag([1, ratio, 1, 1]) @ np.linalg.inv(m)


def binds(joint, c):
    """Repères de liaison (repère Unity : sa gauche en -x). Longueurs de référence : BodyDims.cs."""
    flip = np.array([-1, 1, 1.0]); J = {k: v * flip for k, v in joint.items()}
    eyes = np.array(c['eyes'], float); mid = c['mid']
    down = (0, -1, 0); top = eyes + (0, -0.10, -0.07); base = np.array([0, c['neck'], top[2] - 0.02])
    out = {'Head': frame(eyes, down), 'Neck': frame(top, down, ratio=0.10 / (top[1] - base[1])),
           'Torso': frame((0, c['neck'], mid), down, ratio=0.40 / (c['neck'] - c['waist'])), 'Pelvis': frame((0, c['waist'], mid), down, ratio=0.08 / (c['waist'] - c['hip'][1]))}
    for s, r, k in (('Left', 'L', -1), ('Right', 'R', 1)):
        sh, el, wr = J[s + 'Arm'], J[s + 'ForeArm'], J[s + 'Hand']
        out['UpperArm' + r] = frame(sh, el - sh, ratio=0.30 / np.linalg.norm(el - sh))
        out['Forearm' + r] = frame(el, wr - el, ratio=0.27 / np.linalg.norm(wr - el))
        hip = np.array([k * c['hip'][0], c['hip'][1], mid]); knee = J[s + 'Leg'].copy(); ank = J[s + 'Foot'].copy(); ank[1] = c['ankle']
        knee[2] -= 0.02
        out['Thigh' + r] = frame(hip, knee - hip, ratio=0.45 / np.linalg.norm(knee - hip))
        out['Shin' + r] = frame(knee, ank - knee, ratio=0.44 / np.linalg.norm(ank - knee))
        toe = J[s + 'ToeBase'] - J[s + 'Foot']; toe[1] = 0
        out['Boot' + r] = frame(ank, down, toe, ratio=0.08 / c['ankle'])
    return np.stack([out[b] for b in BONES])


def scatter(values, UV, I, size, n=48):
    """Valeur par sommet -> image dans les coordonnées de texture, trous et marges bouchés."""
    acc = np.zeros((size, size)); cnt = np.zeros((size, size)); rng = np.random.default_rng(1)
    for _ in range(n):
        b = rng.dirichlet((1, 1, 1), len(I)); uv = (UV[I] * b[..., None]).sum(1); v = (values[I] * b).sum(1)
        x = np.clip((uv[:, 0] % 1 * size).astype(int), 0, size - 1); y = np.clip((uv[:, 1] % 1 * size).astype(int), 0, size - 1)
        np.add.at(acc, (y, x), v); np.add.at(cnt, (y, x), 1)
    hole = cnt == 0; img = np.where(hole, 0, acc / np.maximum(cnt, 1)); have = ~hole
    for _ in range(10):
        a = sum(np.roll(img * have, d, ax) for d in (-1, 1) for ax in (0, 1)); k = sum(np.roll(have, d, ax).astype(float) for d in (-1, 1) for ax in (0, 1))
        new = ~have & (k > 0); img[new] = (a / np.maximum(k, 1))[new]; have = have | new
    return img


def simplify(P, a, I, target):
    with tempfile.TemporaryDirectory() as d:
        open(d + '/i', 'wb').write(np.int32([len(P), len(I)]).tobytes() + P.astype(np.float32).tobytes() + a.astype(np.float32).tobytes() + I.astype(np.uint32).tobytes())
        print(subprocess.run(['node', 'tools/combattants.mjs', d + '/i', d + '/o', str(target), '0.05'], check=True, capture_output=True, text=True).stdout.strip())
        return np.fromfile(d + '/o', np.uint32).reshape(-1, 3)


def write(f, P, N, UV, W, part):
    used, idx = np.unique(part, return_inverse=True); ww = W[used]; o = np.argsort(-ww, 1)[:, :4]; v = np.take_along_axis(ww, o, 1); v /= v.sum(1, keepdims=True)
    f.write(np.int32([len(used), len(part)]).tobytes())
    for arr, t in ((P[used], np.float32), (N[used], np.float32), (UV[used], np.float32), (o, np.int32), (v, np.float32), (idx.reshape(-1), np.int32)): f.write(arr.astype(t).tobytes())
    print('  ', len(used), 'sommets', len(part), 'triangles')


def pack(boxes, size):
    """Rectangles (l, h) rangés par étagères ; None s'ils n'entrent pas."""
    at = np.zeros((len(boxes), 2), int); x = y = shelf = 0
    for i in sorted(range(len(boxes)), key=lambda i: -boxes[i][1]):
        l, h = boxes[i]
        if x + l > size: x, y, shelf = 0, y + shelf, 0
        if y + h > size or l > size: return None
        at[i] = x, y; x += l; shelf = max(shelf, h)
    return at


def make_head(name, path, rig, mean):
    """Tête et casque du modèle complet. rig(P) : positions finales et poids, lus sur le modèle articulé. Rend P, N, UV, poids, triangles."""
    g = Glb(path); p = g.j['meshes'][0]['primitives'][0]; at = p['attributes']; mat = g.j['materials'][0]; pbr = mat['pbrMetallicRoughness']
    P, N, UV = (g.acc(at[k]).astype(np.float32) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')); I = g.acc(p['indices']).reshape(-1, 3).astype(np.int64)
    P2, W = rig(P); hw = W[:, BONES.index('Head')] + W[:, BONES.index('Neck')]
    I = I[hw[I].mean(1) > 0.42]  # recouvre un peu le corps : pas de jour entre les deux
    used, I = np.unique(I, return_inverse=True); I = I.reshape(-1, 3); P, P2, N, UV, W = P[used], P2[used], N[used], UV[used], W[used]
    col, nor, orm = g.image(pbr['baseColorTexture']), g.image(mat['normalTexture']), g.image(pbr['metallicRoughnessTexture']); size = col.shape[0]

    # --- couleur : tissu au gris, équipement éclairci, peau laissée telle quelle ---
    blur = np.asarray(Image.fromarray((col * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
    r, gr, b = blur.transpose(2, 0, 1); lum = blur @ np.array([0.3, 0.59, 0.11], np.float32); rg = r / np.maximum(gr, 1e-3)
    raw = col @ np.array([0.3, 0.59, 0.11], np.float32)
    # Peau : rougeâtre, et sur la tête elle-même (ni sangles ni casque, verts ou gris).
    skin = smooth(1.08, 1.18, rg) * smooth(1.10, 1.30, r / np.maximum(b, 1e-3)) * smooth(0.04, 0.09, lum)
    mask = (smooth(0.90, 0.98, gr / np.maximum(r, 1e-3)) * smooth(0.10, 0.16, lum) if name == 'Man' else smooth(0.80, 0.87, gr / np.maximum(r, 1e-3)) * smooth(0.04, 0.08, lum)) * (1 - skin)
    mask = np.asarray(Image.fromarray((np.clip(mask, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(9)).filter(ImageFilter.GaussianBlur(2)), np.float32) / 255
    gray = np.clip(CLOTH * (raw / mean) ** (0.70 if name == 'Man' else 1.0), 0, 1); m = mask[..., None]; lift = 1.35 if name == 'Man' else 1.0
    out = gray[..., None] * m + np.clip(col * (lift * (1 - skin[..., None]) + skin[..., None]), 0, 1) * (1 - m)
    rough = orm[..., 1] * (1 - skin) + np.clip(orm[..., 1], 0.50, 0.72) * skin  # peau : ni mouillée ni poudreuse
    mro = np.stack([orm[..., 2] * (1 - mask) * (1 - skin) * 0.6, rough, mask], -1)

    # --- texture à elle : morceaux regroupés sans les tourner (le relief reste juste), la peau en plus grand ---
    n, lab = connected_components(coo_matrix((np.ones(len(I) * 2), (np.r_[I[:, 0], I[:, 1]], np.r_[I[:, 1], I[:, 2]])), (len(P), len(P))))
    lo = np.full((n, 2), 9.0); hi = np.full((n, 2), -9.0); np.minimum.at(lo, lab, UV); np.maximum.at(hi, lab, UV); lo *= size; hi *= size
    px = np.clip((UV * size).astype(int), 0, size - 1); share = np.bincount(lab, skin[px[:, 1], px[:, 0]], n) / np.bincount(lab, minlength=n); big = np.where(share > 0.35, 1.7, 1.0)
    pad = 5
    for k in np.arange(3.0, 0.1, -0.02):
        s = np.maximum(k * big, 0.05); box = np.ceil((hi - lo) * s[:, None]).astype(int) + 2 * pad; spot = pack([tuple(v) for v in box], ATLAS)
        if spot is not None: break
    print(name, 'tête :', n, 'morceaux, échelle peau', round(k * 1.7, 2), 'reste', round(k, 2))
    P = P2; new = ((UV * size - lo[lab]) * s[lab, None] + spot[lab] + pad) / ATLAS
    atlas = []
    for a in (out, nor, mro):
        im = Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)); page = Image.new('RGB', (ATLAS, ATLAS), tuple(int(v) for v in np.asarray(im).reshape(-1, 3)[::997].mean(0)))
        for i in range(n):
            l, h = box[i]; x0, y0 = lo[i] - pad / s[i]
            page.paste(im.resize((int(l), int(h)), Image.LANCZOS if s[i] < 1 else Image.BICUBIC, box=tuple(np.clip((x0, y0, x0 + l / s[i], y0 + h / s[i]), 0, size))), tuple(int(v) for v in spot[i]))
        atlas.append(page)
    T = 'Assets/VRFPS/Textures/Fighter' + name + 'Head'
    for im, e in zip(atlas, 'ANM'): im.save(f'{T}_{e}.jpg', quality=93, subsampling=0)
    print(name, 'tête : part de peau', (skin[px[:, 1], px[:, 0]] > .5).mean().round(3))
    return P, N, new, W, I


def make(name, path, full):
    c = MODELS[name]; g = Glb(path); p = g.j['meshes'][0]['primitives'][0]; at = p['attributes']; mat = g.j['materials'][0]; pbr = mat['pbrMetallicRoughness']
    P, N, UV = (g.acc(at[k]).astype(np.float32) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0'))
    I = g.acc(p['indices']).reshape(-1, 3).astype(np.uint32); sk = g.j['skins'][0]; names = [g.j['nodes'][n]['name'] for n in sk['joints']]
    ib = g.acc(sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); joint = {n: np.linalg.inv(m)[:3, 3] for n, m in zip(names, ib)}
    J0, W0 = g.acc(at['JOINTS_0']), g.acc(at['WEIGHTS_0']).astype(np.float32)
    allb = BONES + ['HandL', 'HandR']; W = np.zeros((len(P), len(allb)), np.float32)
    for k in range(4): np.add.at(W, (np.arange(len(P)), np.array([allb.index(RIG[n]) for n in names])[J0[:, k]]), W0[:, k])
    W /= W.sum(1, keepdims=True); w = {b: W[:, i] for i, b in enumerate(allb)}

    # --- textures : tissu ramené au gris (la couleur du joueur le teinte), reste tel quel ---
    col, nor, orm = g.image(pbr['baseColorTexture']), g.image(mat['normalTexture']), g.image(pbr['metallicRoughnessTexture']); size = col.shape[0]
    x, y, z = P.T; torso = w['Torso'] + w['Pelvis']; arms = sum(w[b] for b in allb if 'arm' in b.lower()); head = w['Head'] + w['Neck'] * 0.5
    r, gr, b = (np.asarray(Image.fromarray((col[..., i] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), np.float32) / 255 for i in range(3))
    lum = 0.3 * r + 0.59 * gr + 0.11 * b
    cloth = smooth(0.185, 0.215, y)
    if name == 'Man':
        vest = smooth(0.35, 0.65, torso) * smooth(0.975, 0.99, y) * (1 - smooth(1.46, 1.48, y))
        knee = np.zeros(len(P))
        for s in ('Left', 'Right'):
            k = joint[s + 'Leg']; knee = np.maximum(knee, (1 - smooth(0.9, 1.1, np.hypot((x - k[0]) / 0.066, (y - k[1] - 0.005) / 0.105))) * smooth(0.0, 0.25, N[:, 2]))
        region = scatter(cloth * (1 - vest) * (1 - knee), UV, I, size)
        inhead = scatter((head > 0.5).astype(float), UV, I, size)
        green = smooth(0.90, 0.98, gr / np.maximum(r, 1e-3)) * smooth(0.10, 0.16, lum)
        throat = scatter(smooth(0.02, 0.10, w['Neck'] + w['Head']) * smooth(1.40, 1.43, y), UV, I, size)  # le cou est de la peau, pas du tissu
        mask = (region * (1 - inhead) + region * inhead * green) * (1 - throat * smooth(1.08, 1.18, r / np.maximum(gr, 1e-3)) * smooth(1.10, 1.30, r / np.maximum(b, 1e-3)))
    else:
        region = scatter(cloth, UV, I, size)
        mask = region * smooth(0.84, 0.91, gr / np.maximum(r, 1e-3)) * smooth(0.05, 0.10, lum)
    mask = np.asarray(Image.fromarray((np.clip(mask, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(7)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255
    raw = col @ np.array([0.3, 0.59, 0.11], np.float32); mean = raw[mask > 0.8].mean(); print(name, 'tissu : part', (mask > .5).mean().round(3), 'luminosité', mean.round(3))
    gray = np.clip(CLOTH * (raw / mean) ** (0.70 if name == "Man" else 1.0), 0, 1)
    lift = 1.35 if name == 'Man' else 1.0  # équipement de l'homme : trop sombre pour nos lumières
    m = mask[..., None]; skin = smooth(1.12, 1.3, r / np.maximum(gr, 1e-3))[..., None]
    out = gray[..., None] * m + np.clip(col * (lift * (1 - skin) + skin), 0, 1) * (1 - m)
    T = 'Assets/VRFPS/Textures/Fighter' + name
    def save(a, f): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f, quality=93, subsampling=0)
    save(out, T + '_A.jpg'); save(nor, T + '_N.jpg'); save(np.stack([orm[..., 2] * (1 - mask) * 0.6, orm[..., 1], mask], -1), T + '_M.jpg')  # métal, rugosité, tissu

    # --- formes : buste aplati là où le jeu pose plastron, sac et armes du dos ---
    P = P.copy(); band = torso * smooth(c['waist'] - 0.05, c['waist'] + 0.02, y) * (1 - smooth(c['neck'] - 0.06, c['neck'] - 0.01, y)); inner = 1 - smooth(0.150, 0.185, np.abs(x)); keep = 0.10 * inner + 0.40 * (1 - inner)
    zz = z - c['mid']
    zc = np.where(zz > c['front'] - .004, c['front'] - .004 + (zz - c['front'] + .004) * keep, np.where(zz < -c['back'], -c['back'] + (zz + c['back']) * keep, zz))
    P[:, 2] = c['mid'] + zz + (zc - zz) * band
    low = (torso + w['ThighL'] + w['ThighR']) * smooth(0.80, 0.86, y) * (1 - smooth(c['waist'], c['waist'] + 0.03, y)) * (1 - smooth(0.16, 0.19, np.abs(x)))  # ceinturon, sous le bas du plastron
    zz = P[:, 2] - c['mid']; P[:, 2] -= np.maximum(zz - 0.100, 0) * 0.9 * low
    xc = np.where(np.abs(x) > c['side'], np.sign(x) * (c['side'] + (np.abs(x) - c['side']) * 0.35), x); P[:, 0] = x + (xc - x) * band * smooth(0.5, 0.9, torso) * (1 - smooth(1.28, 1.36, y))

    # --- mains ôtées : le jeu a ses gants ---
    hand = (w['HandL'] + w['HandR'])[I].mean(1); I = I[hand < 0.5]
    for s in 'LR': W[:, allb.index('Forearm' + s)] += W[:, allb.index('Hand' + s)]
    W = W[:, :len(BONES)]
    P[:, 0] *= -1; N = N.copy(); N[:, 0] *= -1; I = I[:, ::-1]; UV = UV * [1, -1] + [0, 1]
    M = binds(joint, c); H = [BONES.index('Head'), BONES.index('Neck')]
    turn = P.copy()  # déjà en repère Unity
    tree = cKDTree(g.acc(at['POSITION']).astype(np.float32)); source = g.acc(at['POSITION']).astype(np.float32) * [-1, 1, 1]
    def rig(Q):
        _, i = tree.query(Q, workers=4); return (Q * [-1, 1, 1] + (turn - source)[i]).astype(np.float32), W[i]
    hP, hN, hUV, hW, hI = make_head(name, full, rig, mean); hN = hN * [-1, 1, 1]; hUV = hUV * [1, -1] + [0, 1]; hI = hI[:, ::-1]
    def groups(w): return np.stack([w[:, 0], w[:, 1], w[:, 2:4].sum(1), w[:, 4:6].sum(1), w[:, 6:8].sum(1), w[:, 8:10].sum(1), w[:, H].sum(1)], 1)
    os.makedirs('Assets/VRFPS/Editor/Fighters', exist_ok=True)
    with open(f'Assets/VRFPS/Editor/Fighters/{name}.bytes', 'wb') as f:
        f.write(np.int32([len(BONES), len(TARGETS) * 2]).tobytes()); f.write(M.astype(np.float32).tobytes())
        for target, small in zip(TARGETS, HEADS):  # corps, puis tête et casque
            low = simplify(P, np.concatenate([N, UV, groups(W)], 1), I, target); write(f, P, N, UV, W, low[W[:, H].sum(1)[low].mean(1) <= 0.5])
            write(f, hP, hN, hUV, hW, simplify(hP, np.concatenate([hN, hUV, groups(hW)], 1), hI, small))


if __name__ == '__main__':
    for n, i in zip(MODELS, (1, 3)):
        if sys.argv[i] != '-': make(n, sys.argv[i], sys.argv[i + 1])
