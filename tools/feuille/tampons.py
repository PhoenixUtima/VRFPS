"""Tampons de la feuille d'affectation (police libre Saira Stencil One) : blancs, le jeu les met en rouge.
uv run --no-project --with numpy --with pillow --with opencv-python-headless python tools/feuille/tampons.py"""
import os, numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont
ici = os.path.dirname(os.path.abspath(__file__)); racine = os.path.join(ici, "..", "..")
police = os.path.join(racine, "docs", "preparation", "affiches", "polices", "SairaStencilOne-Regular.ttf")

def bruit(h, w, pas, g):
    g = np.random.default_rng(g); a = cv2.resize(g.standard_normal((h // pas + 3, w // pas + 3)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC); return a / a.std()

for nom, mots in (("EncrePret", "PRÊT"), ("EncreLancer", "LANCER LA PARTIE")):
    f = ImageFont.truetype(police, 216); x0, y0, x1, y1 = f.getbbox(mots); w, h = x1 - x0 + 240 + 40, 432
    im = Image.new("L", (w, h), 0); d = ImageDraw.Draw(im); d.rectangle((20, 20, w - 21, h - 21), outline=255, width=24)
    d.text((w / 2 - (x0 + x1) / 2, h / 2 + 8 - (y0 + y1) / 2), mots, fill=255, font=f)
    a = cv2.GaussianBlur(np.asarray(im, np.float32) / 255, (0, 0), 1.6)
    k = np.clip(1.15 - .30 * np.clip(bruit(h, w, 5, 1), 0, 3) - .22 * np.clip(bruit(h, w, 46, 2), 0, 3), .12, 1)   # l'encre n'a pas pris partout
    a = np.clip(a * k, 0, 1); Image.fromarray(np.dstack([np.full((h, w, 3), 255, np.uint8), (a * 255).astype(np.uint8)]), "RGBA").save(os.path.join(racine, "Assets", "VRFPS", "Textures", "Menu", nom + ".png")); print(nom, w, h)
