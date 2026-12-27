"""Mots au pochoir de l'écriteau de la porte (page « Quitter ») : même peinture que docs/preparation/maquettes/peints.py, en transparence.
La police libre Saira Stencil One (licence OFL) n'est pas dans le jeu : seul le dessin y est.
uv run --no-project --with pillow --with numpy python tools/menu_porte.py chemin/SairaStencilOne-Regular.ttf"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); W, H, K = 2048, 1024, 2; rng = np.random.default_rng(3)
# mot, milieu (pixels de la planche), corps : les cases sont celles de HideoutBuilder.Door
WORDS = [('QUITTER LE JEU ?', 760, 62, 48), ('QUITTER', 700, 360, 142), ('RESTER', 700, 700, 142)]
ink = Image.new('L', (W, H)); d = ImageDraw.Draw(ink)
for w, x, y, size in WORDS: d.text((x, y), w, 255, font=ImageFont.truetype(sys.argv[1], size * K), anchor='mm')
d.rectangle([760 - 736, 162, 760 + 736, 170], fill=255)


def blur(a, s): return np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s))).astype(float)


def noise(*scales):
    o = np.zeros((H, W))
    for s, k in scales: n = blur(128 + 42 * rng.normal(0, 1, (H, W)), s); o += (n - n.mean()) / n.std() * k
    return o


m = np.asarray(ink).astype(float); g = noise((2.2, .6), (8, .5), (40, .5))
sharp, mist = blur(m, 1.2) / 255, blur(m, 12) / 255 * .16 * np.clip(.6 + .5 * noise((1.8, 1)), 0, 1.6)
a = np.maximum(sharp * np.clip(1.32 - .30 * np.clip(g, 0, 3) - .55 * np.clip(g - 1.4, 0, 1), .18, .97), mist)
rgb = np.array([203, 195, 176]) * (1 + .04 * noise((2, 1)))[..., None]
Image.fromarray(np.dstack([rgb, a.clip(0, 1) * 255]).clip(0, 255).round().astype(np.uint8)).save(f'{R}/Assets/VRFPS/Textures/Menu/LettresPorte.png')
