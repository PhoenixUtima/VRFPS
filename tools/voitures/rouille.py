"""Champs de rouille et de poussière des voitures, partagés par tous les modèles : la recette validée (docs/preparation/visuels/objets2.py, epave_).
Rouge : rouille (0,5 + n / 8). Vert : poussière (0,5 + n / 2). Bleu : grain de la rouille (0,5 + n / 8). Se répète sans couture.
uv run --no-project --with numpy --with pillow --with opencv-python-headless python tools/voitures/rouille.py"""
import os, numpy as np, cv2
from PIL import Image
COTE, REF = 1024, 2048      # la recette compte en points d'une image de 2048

def bruit(pas, graine):
    g = np.random.default_rng(graine); a = 0
    for k in range(5):
        n = max(2, round(REF / max(pas / 2 ** k, 2.5))); n = min(n, COTE)
        q = g.standard_normal((n, n)).astype(np.float32); m = min(4, n); q = np.pad(q, m, mode="wrap"); e = COTE / n
        x = ((np.arange(COTE) + .5) / e - .5 + m).astype(np.float32); X, Y = np.meshgrid(x, x)
        a = a + cv2.remap(q, X, Y, cv2.INTER_CUBIC) / 1.9 ** k
    return a / a.std()

r = .8 * bruit(90, 8) + .55 * bruit(24, 31) + .5 * bruit(7, 9); d = .26 * bruit(190, 3) + .13 * bruit(22, 4); f = bruit(7, 12)
o = np.dstack([.5 + r / 8, .5 + d / 2, .5 + f / 8]); sortie = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "VRFPS", "Textures", "Ville", "Rouille.png")
Image.fromarray((np.clip(o, 0, 1) * 255 + .5).astype(np.uint8)).save(sortie); print("fait")
