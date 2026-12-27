"""Mots au pochoir des caisses à trouver en ville : une ligne par mot, dans l'ordre de CrateKit.WordOf.
La police libre Saira Stencil One (licence OFL) n'est pas dans le jeu : seul le dessin y est.
uv run --no-project --with pillow --with numpy python tools/caisses_mots.py chemin/SairaStencilOne-Regular.ttf"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); W, H, ROWS = 512, 1024, 14; rng = np.random.default_rng(8)
WORDS = ['PHENIX 1911', 'PHX-15', 'PHX-12', 'PHX-762', 'PHX-9 K', 'PHX-14 T', 'PHX-5 K', 'ACCESSOIRES', 'CHARGEURS', 'CALIBRE 12', 'CARTOUCHES', 'GRENADES', 'SOINS', 'PLANCHES']
assert len(WORDS) == ROWS
ink = Image.new('L', (W, H)); d = ImageDraw.Draw(ink); f = ImageFont.truetype(sys.argv[1], 62)
for i, w in enumerate(WORDS): d.text((W / 2, (i + .5) * H / ROWS), w, 255, font=f, anchor='mm')
def blur(a, s): return np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s))).astype(float)
def noise(s): n = blur(128 + 42 * rng.normal(0, 1, (H, W)), s); return (n - n.mean()) / n.std()
a = blur(np.asarray(ink).astype(float), .7) / 255 * np.clip(1.25 - .28 * np.clip(noise(1.6), 0, 3) - .6 * np.clip(noise(5) - .9, 0, 1), .1, .95)
rgb = np.array([186, 178, 152]) * (1 + .05 * noise(2))[..., None]
os.makedirs(f'{R}/Assets/VRFPS/Textures/Ville', exist_ok=True)
Image.fromarray(np.dstack([rgb, a.clip(0, 1) * 255]).clip(0, 255).round().astype(np.uint8)).save(f'{R}/Assets/VRFPS/Textures/Ville/MotsCaisses.png')
