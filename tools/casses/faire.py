"""Vitres cassées du jeu : python faire.py <dossier> [genre...]. Deux images par casse : -1 fendue mais entière, -2 cassée, trous compris.
R, V : de combien l'image est déviée (0,5 : pas du tout) ; B : éclat des tranches ; A : verre blanchi (tranches et morceaux broyés)."""
import os, sys
from concurrent.futures import ProcessPoolExecutor
import cv2, numpy as np
from verre import morceaux, tiennent
GENRES = ("impact", "coin", "toile", "tombee", "double", "felure", "miettes", "deboite")
W, H = 1024, 576
def image(genre, entier):
    l, tb, br = morceaux("double1" if entier and genre == "double" else genre) if not (entier and genre == "double") else __import__("verre").etoile("double1")
    tb, br = (set(), set()) if entier else (tiennent(l, tb), br); r = np.random.default_rng(3); n = int(l.max()) + 1
    trou = np.isin(l, list(tb)); blanc = np.isin(l, list(br)) & ~trou
    pente = r.normal(0, 1, (n, 2)).astype(np.float32)[l]                    # chaque morceau penche un peu à sa façon
    # Distance au bord du morceau, et direction de ce bord : la tranche dévie l'image et accroche la lumière.
    bord = np.zeros(l.shape, bool); bord[1:] |= l[1:] != l[:-1]; bord[:-1] |= l[1:] != l[:-1]; bord[:, 1:] |= l[:, 1:] != l[:, :-1]; bord[:, :-1] |= l[:, 1:] != l[:, :-1]
    if not entier: b0 = bord.copy(); plein = cv2.dilate((~trou).astype(np.uint8), np.ones((3, 3))) > 0; bord = b0 & plein    # rien entre deux trous
    d = cv2.distanceTransform((~bord).astype(np.uint8), cv2.DIST_L2, 5); f = cv2.GaussianBlur(d, (0, 0), 1.2); gy, gx = np.gradient(f); m = np.hypot(gx, gy) + 1e-3; gx, gy = gx / m, gy / m
    yy, xx = np.mgrid[0:900, 0:1600].astype(np.float32); fin = genre == "miettes"
    large = (1.9 if fin else 1.5) + (1.5 if fin else 2.6) * (.5 + .5 * np.sin(xx / 57 + yy / 83 + r.uniform(0, 6, n).astype(np.float32)[l])) ** 2    # tranches inégales, comme du vrai verre
    e = np.clip(1.4 - d / large, 0, 1)
    lum = np.abs(gx * .80 - gy * .60) ** 5; part = r.random(n).astype(np.float32)[l]; eclat = e * lum * (.25 + .75 * part ** 1.5) * (.35 + .65 * np.clip((xx - 300) / 900, 0, 1))   # la lumière vient d'en haut à droite
    voile = np.clip(e * .55 + blanc * .62, 0, 1)
    ox = pente[..., 0] * (.10 if not fin else .20) + gx * e * .8; oy = pente[..., 1] * (.10 if not fin else .20) + gy * e * .8
    vide = trou & (e <= 0); garde = (~trou).astype(np.float32); ox, oy, voile, eclat = ox * garde, oy * garde, voile * np.maximum(garde, .0), eclat * np.maximum(garde, .0)
    o = np.dstack([.5 + ox * .5, .5 - oy * .5, eclat, voile]).astype(np.float32); o = cv2.resize(o, (W, H), interpolation=cv2.INTER_AREA)
    return (np.clip(o, 0, 1) * 255 + .5).astype(np.uint8), float(trou.mean())
def un(a):
    dossier, g = a; t = 0
    for k in (1, 2): o, t = image(g, k == 1); cv2.imwrite(os.path.join(dossier, f"Casse-{g}-{k}.png"), o[..., [2, 1, 0, 3]])
    return g, round(t, 3)
if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    with ProcessPoolExecutor(4) as p:
        for q in p.map(un, [(sys.argv[1], g) for g in (sys.argv[2:] or GENRES)]): print(*q, flush=True)
