"""Remplit le vide entre les morceaux des textures cuites avec la couleur des morceaux voisins : de loin, plus de liseré noir ou brillant.
Python du système (numpy, Pillow) ou module chargé par atelier.py.  python tools/blender/remplir.py [noms…]"""
import glob, os, sys
import numpy as np


def fill(a, known):
    """Pyramide : moyenne des points connus en montant, puis redescente dans les trous. a : (n, n, c) flottant."""
    levels = [(a * known[..., None], known.astype(np.float32))]
    while levels[-1][0].shape[0] > 1:
        c, w = levels[-1]; h = lambda x: x[0::2, 0::2] + x[1::2, 0::2] + x[0::2, 1::2] + x[1::2, 1::2]
        s, k = h(c), h(w); q = np.where(k > 0, 1 / np.maximum(k, 1e-6), 0); levels.append((s * q[..., None], (k > 0).astype(np.float32)))
    out = levels[-1][0]
    for c, w in levels[-2::-1]: up = out.repeat(2, 0).repeat(2, 1); out = np.where(w[..., None] > 0, c, up)
    return out


def main():
    from PIL import Image
    root = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'Assets', 'VRFPS', 'Textures', 'Cuites')
    n = 0
    for path in sorted(glob.glob(os.path.join(root, '*_masque.png'))):
        name = path[:-len('_masque.png')]
        if os.path.basename(name).startswith('Matiere_') or (sys.argv[1:] and os.path.basename(name) not in sys.argv[1:]): continue
        k = np.array(Image.open(path)); void = (k[..., 0] == 0) & (k[..., 1] == 0) & (k[..., 3] == 255)
        for f in [path, name + '_relief.png'] + [g for g in glob.glob(name + '*_couleur.png') if g == name + '_couleur.png' or not os.path.exists(g.replace('_couleur', '_masque'))]:
            a = np.array(Image.open(f)).astype(np.float32); v = void
            if v.shape != a.shape[:2] or v.mean() < 0.01: continue
            if f.endswith('_couleur.png'): v = v & (a[..., :3].sum(-1) < 3)
            Image.fromarray(np.clip(fill(a, ~v) + 0.5, 0, 255).astype(np.uint8)).save(f); n += 1
    print(n, 'images remplies')


if __name__ == '__main__': main()
