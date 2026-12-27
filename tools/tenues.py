"""Après tools/combattants_ombre.py : place du pantalon dans la carte du brassard (rouge : brassard, vert : pantalon), pour le teindre à part de la veste.
uv run --no-project --with numpy --with opencv-python-headless python tools/tenues.py"""
import os, sys
import cv2, numpy as np
ICI = os.path.dirname(os.path.abspath(__file__)); sys.argv = sys.argv[:1]
exec(open(os.path.join(ICI, 'combattants_ombre.py'), encoding='utf-8').read().split("\nfor g in ")[0].replace('__file__', repr(os.path.join(ICI, 'combattants_ombre.py'))))
for g, ceinture in (('Man', .985), ('Woman', .955)):
    J, M = meshes(g); V, uv, F = M[0]; f = os.path.join(TX, f'Fighter{g}_B.png'); b = cv2.imread(f, cv2.IMREAD_UNCHANGED); b = b[..., 2] if b.ndim == 3 else b
    P = places(V, uv, F, b.shape[0], 4.0); bras = np.zeros(b.shape, bool)
    for e, c in ((2, 4), (3, 5)):                       # avant-bras et mains : jamais au pantalon
        a = (J[c] - J[e]) / np.linalg.norm(J[c] - J[e]); bras |= (P - J[e]) @ a > .30
    bas = (P[..., 1] < ceinture) & (np.abs(P[..., 0]) < .34) & ~(bras & (np.abs(P[..., 0]) > .24))
    cv2.imwrite(f, np.dstack([np.zeros_like(b), bas.astype(np.uint8) * 255, b])); print(g, b.shape, 'pantalon', bas.mean().round(3), 'x au plus', np.abs(P[..., 0][bas]).max().round(2))
