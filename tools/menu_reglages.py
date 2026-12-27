"""Mots gravés du tableau des réglages : peinture claire usée, en transparence. La liste et l'ordre viennent de Assets/VRFPS/Core/BoardPanel.cs.
Planche de 3 colonnes sur 16 rangs ; les grands mots prennent deux rangs, à partir du dixième ; la dernière case est pleine (graduations).
uv run --no-project --with pillow --with numpy python tools/menu_reglages.py"""
import os, re
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); FONT = os.path.join(R, 'Assets/TextMesh Pro/Fonts/LiberationSans.ttf')
W, H, K = 2048, 1024, 2.2; CW, CH = W / 3, H / 16; rng = np.random.default_rng(6)
src = open(f'{R}/Assets/VRFPS/Core/BoardPanel.cs', encoding='utf-8').read()
words = re.findall(r'"([^"]+)"', src.split('string[] Words =')[1].split('};')[0]); large = int(re.search(r'Large = (\d+)', src)[1])
ink = Image.new('L', (W, H)); d = ImageDraw.Draw(ink)
for i, w in enumerate(words):
    j = i - large; col, row, high, size = (i % 3, i // 3, 1, 21) if j < 0 else (j % 3, 10 + j // 3 * 2, 2, 36)
    f = ImageFont.truetype(FONT, size * K); x, y = (col + .5) * CW, (row + high / 2) * CH
    if w == 'RÉGLAGES': w = ' '.join(w)
    assert d.textlength(w, font=f) < CW - 20, w
    d.text((x, y), w, 255, font=f, anchor='mm', stroke_width=2 if j >= 0 else 1)


def noise(*scales):
    o = np.zeros((H, W))
    for s, k in scales: n = np.asarray(Image.fromarray((128 + 42 * rng.normal(0, 1, (H, W))).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s))).astype(float); o += (n - n.mean()) / n.std() * k
    return o


wear = np.clip(1.22 - 0.35 * np.clip(noise((1.3, .5), (5.5, .5), (33, .35)), 0, 3), .25, 1)
a = np.asarray(ink).astype(float) / 255 * wear; a[int(15 * CH) + 8:, int(2 * CW) + 8:] = 0.8
out = np.zeros((H, W, 4), np.uint8); out[..., :3] = (196, 188, 168); out[..., 3] = (a * 255).round()
Image.fromarray(out).save(f'{R}/Assets/VRFPS/Textures/Menu/LettresTableau.png')
