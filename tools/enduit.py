"""Enduit tombé jusqu'à la brique (choix 12A et 13A du joueur) : planche de quatre plaques de 2,50 m, transparentes tout autour.
Brique du jeu à sa vraie taille, reste de sous-enduit gris, tranche cassée. Écrit Assets/VRFPS/Textures/Ville/Enduit_{A,N,M}.png.
uv run --no-project --with pillow --with numpy python tools/enduit.py"""
import os
import numpy as np
from PIL import Image, ImageFilter

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'VRFPS', 'Textures'); C = 1024; rng = np.random.default_rng(34)


def blur(a, s):
    f = np.fft.rfft2(a); y = np.fft.fftfreq(a.shape[0])[:, None]; x = np.fft.rfftfreq(a.shape[1])[None]
    return np.fft.irfft2(f * np.exp(-2 * (np.pi * s) ** 2 * (x * x + y * y)), a.shape)


def noise(s): n = blur(rng.normal(0, 1, (C, C)), s); return (n - n.mean()) / n.std()


def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def tile(name, mode):
    a = np.asarray(Image.open(f'{R}/{name}.png').convert(mode).resize((C // 2, C // 2), Image.LANCZOS)).astype(float) / 255
    return np.tile(a, (2, 2, 1))


brick, bump, mask = tile('Brick_A', 'RGB'), tile('Brick_N', 'RGB'), tile('Brick_M', 'RGBA')
Y, X = np.mgrid[0:C, 0:C] / (C - 1) * 2 - 1  # Y : +1 en bas de l'image
grow = [  # où la plaque prend : large, en coulée, en archipel, au pied du mur
    1.05 - 1.25 * np.hypot(X / 0.95, (Y + 0.05) / 0.72) ** 1.6,
    1.00 - 1.25 * np.hypot((X - 0.12 * np.sin(Y * 3)) / 0.50, Y / 0.98) ** 2.0,
    0.62 - 0.95 * np.hypot(X / 0.98, Y / 0.95) ** 3.0,
    0.95 - 1.15 * np.hypot(X / 0.98, np.clip(0.98 - Y, 0, 9) / 1.05) ** 1.7]
A, N, M = np.zeros((2 * C, 2 * C, 4)), np.zeros((2 * C, 2 * C, 3)), np.zeros((2 * C, 2 * C, 4))
for k, g in enumerate(grow):
    f = g + 0.40 * noise(70) + 0.26 * noise(26) + 0.10 * noise(9) + 0.045 * noise(3.2) + 0.02 * noise(1.3) - 0.35
    edge = np.minimum(1 - np.abs(X), 1 - np.abs(Y)) if k != 3 else np.minimum(1 - np.abs(X), 1 + Y)
    f -= 3 * (1 - smooth(0.0, 0.16, edge))
    under = smooth(-0.3, 0.5, noise(20)) * 0.16  # largeur du sous-enduit, très inégale
    bare, coat = smooth(-0.012, 0.012, f - under), smooth(-0.010, 0.010, f)
    rim = smooth(-0.05, -0.012, f) * (1 - coat)
    grit = noise(1.1)[..., None]
    grey = np.array([0.52, 0.50, 0.46]) * (1 + 0.10 * noise(12)[..., None] + 0.07 * grit)
    # La tranche fait de l'ombre au creux, juste sous le bord d'en haut.
    deep = np.clip(blur(coat, 5) - np.roll(blur(coat, 5), 9, axis=0), 0, 1)
    shade = 1 - 0.75 * np.clip(blur(coat - np.roll(coat, 10, axis=0), 3), 0, 1) - 0.30 * (1 - blur(coat, 8)) * coat
    dirty = 0.86 + 0.10 * noise(30)[..., None]
    rgb = (grey * (1 - bare[..., None]) + brick * dirty * bare[..., None]) * shade[..., None]
    rgb = rgb * coat[..., None] + (1 - coat[..., None]) * (np.array([0.86, 0.83, 0.75]) * (1 + 0.06 * grit) * rim[..., None] + np.array([0.34, 0.31, 0.27]) * (1 - rim[..., None]))
    alpha = np.maximum(coat, np.maximum(rim * 0.85, 0.20 * smooth(-0.55, 0.0, f)))
    alpha = np.where(edge < 0.01, 0, alpha)
    height = blur(-(coat * 5.0 + bare * 4.0), 1.2) + 0.5 * noise(1.4) * coat * (1 - bare)
    gy, gx = np.gradient(height); n = np.dstack([-gx, gy, np.ones_like(gx)])
    b = bump * 2 - 1; n[..., :2] += b[..., :2] / np.maximum(b[..., 2:], 0.3) * bare[..., None]
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    y, x = (k // 2) * C, (k % 2) * C
    A[y:y + C, x:x + C] = np.dstack([rgb, alpha]); N[y:y + C, x:x + C] = n * 0.5 + 0.5
    m = mask * bare[..., None] + np.array([0, 1, 0, 0.10]) * (1 - bare[..., None]); m[..., 0] = 0; M[y:y + C, x:x + C] = m
# Sous le transparent, la couleur du voisin : pas de liseré quand l'image rapetisse.
os.makedirs(f'{R}/Ville', exist_ok=True)
for a, n in ((A, 'A'), (N, 'N'), (M, 'M')): Image.fromarray((a.clip(0, 1) * 255).round().astype(np.uint8)).save(f'{R}/Ville/Enduit_{n}.png')
prev = Image.new('RGB', (2 * C, 2 * C), (176, 166, 140)); im = Image.open(f'{R}/Ville/Enduit_A.png'); prev.paste(im, (0, 0), im); prev.resize((1100, 1100)).save(os.path.join(R, '..', '..', '..', '.superpowers', 'shots', 'enduit.jpg'))
