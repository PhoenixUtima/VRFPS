"""Lettres peintes des touches de la radio (page « Rejoindre »), usées comme sur la maquette : blanc cassé, la peinture en transparence.
La planche couvre les pixels (305, 320) à (1236, 785) de docs/preparation/maquettes ; les places viennent de tools/blender/poste.py.
uv run --no-project --with pillow --with numpy python tools/menu_radio.py"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); FONT = os.path.join(R, 'Assets/TextMesh Pro/Fonts/LiberationSans.ttf')
W, H, K, X0, Y0 = 2048, 1024, 2.2, 305, 320; rng = np.random.default_rng(4)
keys = [(334 + i % 10 * 90.9, 325 + i // 10 * 80, 79, 65, c, 36, 0) for i, c in enumerate('1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZ')]
keys += [(879.4, 565, 351.7, 65, 'EFFACER', 27, 1), (309, 689, 254, 66, 'RETOUR', 31, 1), (598, 689, 254, 66, 'COLLER', 31, 1), (887, 684, 340, 76, 'REJOINDRE', 36, 1)]
ink = Image.new('L', (W, H)); d = ImageDraw.Draw(ink)
for x, y, w, h, s, size, bold in keys:
    d.text(((x + w / 2 - X0) * K, (y + h / 2 - Y0) * K), s, 255, font=ImageFont.truetype(FONT, size * K), anchor='mm', stroke_width=2 if bold else 0)


def noise(*scales):
    o = np.zeros((H, W))
    for s, k in scales:
        n = np.asarray(Image.fromarray((128 + 42 * rng.normal(0, 1, (H, W))).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s))).astype(float)
        o += (n - n.mean()) / n.std() * k
    return o


wear = np.clip(1.22 - 0.35 * np.clip(noise((1.3, .5), (5.5, .5), (33, .35)), 0, 3), .25, 1)
a = np.asarray(ink).astype(float) / 255 * wear
out = np.zeros((H, W, 4), np.uint8); out[..., :3] = (160, 152, 133); out[..., 3] = (a * 255).round()
Image.fromarray(out).save(f'{R}/Assets/VRFPS/Textures/Menu/LettresRadio.png')
