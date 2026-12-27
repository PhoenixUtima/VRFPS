"""Après tools/combattants.py, une seule fois : le visage dans l'ombre (aucun trait, casque ou pas) et la place du brassard au bras droit.
Même calcul que la maquette acceptée (docs/preparation/maquettes/penderie.py). Usage : python tools/combattants_ombre.py [dossier de sortie]"""
import os, sys
import cv2, numpy as np
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); TX = os.path.join(R, 'Assets/VRFPS/Textures'); OUT = sys.argv[1] if len(sys.argv) > 1 else TX
def meshes(g):
    d = open(os.path.join(R, 'Assets/VRFPS/Editor/Fighters', g + '.bytes'), 'rb').read(); p = 0
    def lit(t, n):
        nonlocal p
        a = np.frombuffer(d, t, n, p); p += a.nbytes; return a
    nb, nm = lit('<i4', 2); B = lit('<f4', nb * 16).reshape(nb, 4, 4).astype(float); out = []
    for m in range(nm):
        nv, nt = lit('<i4', 2); V = lit('<f4', nv * 3).reshape(-1, 3); lit('<f4', nv * 3); uv = lit('<f4', nv * 2).reshape(-1, 2); i = lit('<i4', nv * 4).reshape(-1, 4); w = lit('<f4', nv * 4).reshape(-1, 4); out.append((V, uv, lit('<i4', nt * 3).reshape(-1, 3)))
    return np.linalg.inv(B)[:, :3, 3], out
def places(V, uv, F, C, margin):
    """Place dans l'espace de chaque point de la texture ; margin : déborde un peu des triangles, pour les bords des morceaux."""
    P = np.full((C, C, 3), np.nan, np.float32); U = uv * [C, -C] + [0, C]
    for grow in (margin, 0.0):  # d'abord les bords, puis l'intérieur par-dessus
        for t in F:
            u, v = U[t], V[t]; a1, a2 = u[1] - u[0], u[2] - u[0]; d = a1[0] * a2[1] - a2[0] * a1[1]
            if abs(d) < 1e-6: continue
            x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - 2, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 3, C)
            if x1 <= x0 or y1 <= y0: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5 - u[0, 0], np.arange(y0, y1) + .5 - u[0, 1])
            a = (X * a2[1] - a2[0] * Y) / d; b = (a1[0] * Y - X * a1[1]) / d; e = 1e-3 + grow / max(np.sqrt(abs(d)), 1.0); k = (a >= -e) & (b >= -e) & (a + b <= 1 + e)
            P[y0:y1, x0:x1][k] = (v[0] + a[k][:, None] * (v[1] - v[0]) + b[k][:, None] * (v[2] - v[0]))
    if margin:  # autour des morceaux : la place du point le plus proche, sinon la peau claire du bord bave de loin
        vide = np.isnan(P[..., 0]).astype(np.uint8); d, lab = cv2.distanceTransformWithLabels(vide, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); ou = np.zeros((lab.max() + 1, 2), np.int64); yy, xx = np.nonzero(vide == 0); ou[lab[yy, xx]] = np.c_[yy, xx]; q = ou[lab]; k = (vide > 0) & (d < 32); P[k] = P[q[k][:, 0], q[k][:, 1]]
    return P
lire = lambda f: cv2.imread(os.path.join(TX, f + '.jpg'))[..., ::-1].astype(np.float32) / 255
def ecrire(f, a): cv2.imwrite(os.path.join(OUT, f + '.jpg'), (np.clip(a, 0, 1)[..., ::-1] * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 94])
def ss(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
flou = lambda a, s: cv2.GaussianBlur(a, (0, 0), s)
for g in ('Man', 'Woman'):
    J, M = meshes(g)
    V, uv, F = M[0]; C = 1024; P = places(V, uv, F, C, 2.0); e, c = J[3], J[5]; ax = (c - e) / np.linalg.norm(c - e); D = np.nan_to_num(P, nan=9.0) - e; t = D @ ax / np.linalg.norm(c - e); r = np.linalg.norm(D - (D @ ax)[..., None] * ax, axis=-1)
    b = ((t > .40) & (t < .74) & (D[..., 0] > -.02) & (r < .14)).astype(np.uint8) * 255; cv2.imwrite(os.path.join(OUT, f'Fighter{g}_B.png'), b); print(g, 'brassard', (b > 0).mean().round(4))
    V, uv, F = M[1]; n = f'Fighter{g}Head'; A, N, K = lire(n + '_A'), lire(n + '_N'), lire(n + '_M'); C = A.shape[0]; P = np.nan_to_num(places(V, uv, F, C, 5.0), nan=-9.0); y, z = P[..., 1], P[..., 2]
    tis = np.clip(K[..., 2] * 1.3 - .15, 0, 1); ba, bz, hat = (1.475, .035, 1.715) if g == 'Man' else (1.365, .0, 1.60); mod = (1 - tis) * (y > hat) * (z > .05); vis = np.clip(1 - tis - mod, 0, 1) * (y > -5); lin = A ** 2.2
    peau = flou(lin * vis[..., None], 28) / np.maximum(flou(vis, 28), .05)[..., None]; noir = ss(ba, ba + .10, y) ** .8 * ss(bz - .05, bz + .03, z); lisse = (vis * ss(ba - .02, ba + .04, y) * (z > bz - .05))[..., None]
    lin = lin * (1 - lisse) + peau * lisse; k = (vis * noir)[..., None]; lin = lin * (1 - k * .997); ecrire(n + '_A', np.clip(lin, 0, 1) ** (1 / 2.2))
    ecrire(n + '_N', N * (1 - lisse) + np.array([.5, .5, 1.], np.float32) * lisse); s = ss(.75, .95, k[..., 0]); K[..., 0] = K[..., 0] * (1 - s) + s; K[..., 1] = K[..., 1] * (1 - k[..., 0]) + k[..., 0]; ecrire(n + '_M', K)
    print(g, 'visage noir', (k > .9).mean().round(3))
