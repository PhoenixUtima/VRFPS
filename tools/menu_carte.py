"""Images de la page « Créer une partie » : photos des cartes tirées sur papier (bord blanc, coupe irrégulière) en une planche de 3 × 2,
et les deux encres du tampon, venues de docs/preparation/maquettes/src.
uv run --no-project --with pillow --with numpy python tools/menu_carte.py"""
import os
import numpy as np
from PIL import Image, ImageFilter, ImageOps

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); M = os.path.join(R, 'Assets/VRFPS/Textures/Menu'); W, H = 512, 344
rng = np.random.default_rng(7)


def wave(n, step):
    """Bruit doux le long d'un bord."""
    return np.interp(np.arange(n), np.arange(0, n + step, step), rng.normal(0, 1, len(np.arange(0, n + step, step))))


def print_of(path):
    b = 17; photo = ImageOps.fit(Image.open(path).convert('RGB'), (W - 2 * b - 8, H - 2 * b - 8), Image.LANCZOS)
    a = np.asarray(photo).astype(float); a = a * np.array([0.98, 0.95, 0.86]) + np.array([12, 10, 6])          # tirage un peu passé
    out = np.full((H, W, 3), (226, 219, 202), float) + rng.normal(0, 2.0, (H, W, 1)); y0 = x0 = b + 4; out[y0:y0 + a.shape[0], x0:x0 + a.shape[1]] = a
    yy, xx = np.mgrid[0:H, 0:W]
    cut = lambda n: 4 + 1.1 * wave(n, 6) + 0.8 * wave(n, 2)
    inside = (xx > cut(H)[:, None]) & (xx < W - 1 - cut(H)[:, None]) & (yy > cut(W)[None]) & (yy < H - 1 - cut(W)[None])
    alpha = Image.fromarray((inside * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    im = Image.fromarray(out.clip(0, 255).astype(np.uint8)).convert('RGBA'); im.putalpha(alpha); return im


sheet = Image.new('RGBA', (W * 3, H * 2), (226, 219, 202, 0))
for i, n in enumerate(('Range', 'AnyCity', 'Clearing', 'Hamlet', 'Town', 'Dense')): sheet.paste(print_of(f'{M}/Map{n}.jpg'), (i % 3 * W, i // 3 * H))
sheet.save(f'{M}/PhotosCartes.png')
for a, b in (('garde', 'EncreGarde'), ('veilleurs', 'EncreVeilleurs')):
    Image.open(f'{R}/docs/preparation/maquettes/src/encre-{a}.webp').convert('RGBA').resize((768, 640), Image.LANCZOS).save(f'{M}/{b}.png')
