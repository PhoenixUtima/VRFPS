"""Les huit vitres cassées : découpe en morceaux et règle « rien ne flotte ». Géométrie des images validées."""
import functools
import cv2, numpy as np

def bruit_(h, w, pas, graine):
    g = np.random.default_rng(graine); a = 0
    for k in range(5): n = max(int(pas / 2 ** k), 2); a = a + cv2.resize(g.standard_normal((h // n + 3, w // n + 3)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC) / 1.9 ** k
    return a / a.std()

@functools.lru_cache(8)
def morceaux(genre):
    """Carte des morceaux (1600 x 900) : même numéro = même éclat. Rend la carte, les morceaux tombés et les morceaux broyés (blancs)."""
    if genre == "double":                                                 # deux impacts : les fissures du second s'arrêtent sur celles du premier
        a, ta, ba = etoile("double1"); b, tb, bb = etoile("double2"); yy, xx = np.mgrid[0:900, 0:1600]; n = np.bincount(a.ravel()); px, py = (np.bincount(a.ravel(), q.ravel()) / np.maximum(n, 1) for q in (xx, yy)); pres = (np.hypot(px - 460, py - 610) < np.hypot(px - 1130, py - 270) * 1.0)[a]; l = a + np.where(pres, (b + 1) * 5000, 0); u = np.unique(l); return l, {i for i in u if (i // 5000 - 1 in tb if i >= 5000 else i in ta)}, {i for i in u if (i // 5000 - 1 in bb if i >= 5000 else i in ba)}
    if genre in ("felure", "deboite"):                                    # un seul choc au bord, trois longues fissures qui traversent
        g = dict(felure=5, deboite=9)[genre]; r = np.random.default_rng(g); yy, xx = np.mgrid[0:900, 0:1600].astype(np.float32); on = lambda k: 34 * bruit_(900, 1600, 520, g + k) + 5 * bruit_(900, 1600, 150, g + k + 20); cx, cy, A = dict(felure=(640, -30, (68, 97, 128)), deboite=(1640, 330, (152, 176, 205)))[genre]; X, Y = xx - cx, yy - cy; R = np.hypot(X, Y); s = [(-X * np.sin(np.radians(a)) + Y * np.cos(np.radians(a)) + np.clip(R / 300, 0, 1) * on(i) > 0) for i, a in enumerate(A)]; l = s[0] * 1 + s[1] * 2 + s[2] * 4
        for j, (a, q0) in enumerate(((200, 5), (330, 6), (560, 7), (820, 8))): c = (np.abs(X * np.cos(np.radians(A[j % 3] + 38)) + Y * np.sin(np.radians(A[j % 3] + 38)) - a * .8 + .5 * on(q0)) < 1e9) & (X * np.cos(np.radians(A[j % 3] + 38)) + Y * np.sin(np.radians(A[j % 3] + 38)) - a * .8 + .5 * on(q0) > 0) & (l % 8 == (1, 3, 7, 0)[j]); l = l + c * 8 * (j + 1)
        e = R + 14 * on(9) / 34; l = np.where(e < 210, 100 + (np.degrees(np.arctan2(Y, X)) % 360 // 13).astype(int) * 3 + (e > 95) + (e > 150), l); t = {i for i in np.unique(l) if i >= 100 and ((i - 100) % 3 < 1 or r.random() < .6)}; return l.astype(np.int32), t, set()
    if genre == "miettes":                                                # verre trempé : tout part en petits grains, un trou au milieu
        r = np.random.default_rng(7); n = 1500; S = np.c_[r.uniform(-40, 1640, n), r.uniform(-40, 940, n)]; yy, xx = np.mgrid[0:900, 0:1600].astype(np.float32); xx, yy = xx + 5 * bruit_(900, 1600, 60, 71), yy + 5 * bruit_(900, 1600, 60, 72); f = np.full((900, 1600), 1e9, np.float32); l = np.zeros((900, 1600), np.int32)
        for i, (a, b) in enumerate(S): d = (xx - a) ** 2 + (yy - b) ** 2; k = d < f; f[k] = d[k]; l[k] = i
        e = np.hypot((S[:, 0] - 860) / 1.55, S[:, 1] - 430) + 60 * r.standard_normal(n); return l, {i for i in range(n) if e[i] < 344 or r.random() < .04}, set()
    return etoile(genre)
@functools.lru_cache(8)
def etoile(genre):
    (cx, cy, nr, r0, pas, garde_, g) = dict(impact=(1090, 330, 17, 26, (1.45, 2.5), .55, 4), coin=(60, 800, 30, 60, (1.4, 2.4), .45, 11), toile=(1010, 400, 34, 20, (1.20, 1.50), .92, 7), tombee=(700, 470, 15, 60, (1.5, 2.4), .8, 21), double1=(1130, 270, 13, 24, (1.5, 2.6), .6, 31), double2=(460, 610, 12, 22, (1.5, 2.5), .6, 33))[genre]; r = np.random.default_rng(g); yy, xx = np.mgrid[0:900, 0:1600].astype(np.float32)
    lent = lambda q, s: bruit_(900, 1600, q, s); X, Y = xx - cx, yy - cy; R = np.hypot(X, Y) + 1; am = np.clip(R / 260, .15, 1.5); X, Y = X + am * (13 * lent(620, g + 61) + 1.6 * lent(210, g + 62)), Y + am * (13 * lent(620, g + 63) + 1.6 * lent(210, g + 64)); R = np.hypot(X, Y) + 1; A = np.arctan2(Y, X) % (2 * np.pi)
    an = np.sort((np.arange(nr) + r.uniform(-.34, .34, nr)) / nr * 2 * np.pi % (2 * np.pi)); sec = np.searchsorted(an, A) % nr; l = np.zeros((900, 1600), np.int32); ray = {}
    long_ = r.uniform(.35, 1, nr) < .72                                    # certaines fissures s'arrêtent en route : deux secteurs voisins se rejoignent
    for k in range(nr):
        c = [r0 * r.uniform(.8, 1.3)]
        while c[-1] < 1900: c.append(c[-1] * r.uniform(*pas))
        c = np.array([v for v in c if v < 110 or r.random() < garde_ * np.clip(1.25 - v / 1500, .25, 1)]); dt = (A - an[k - 1]) % (2 * np.pi); la = (an[k] - an[k - 1]) % (2 * np.pi) or .1; pe = r.uniform(-.35, .35, len(c)); m = sec == k; j = sum((R > ci * (1 + p * (dt / la - .5))).astype(int) for ci, p in zip(c, pe)); l[m] = k * 40 + j[m]
        for q in range(len(c) + 1): ray[k * 40 + q] = c[q] if q < len(c) else 2000
    aire = np.bincount(l.ravel(), minlength=nr * 40).astype(float); px = np.bincount(l.ravel(), xx.ravel(), nr * 40) / np.maximum(aire, 1); py = np.bincount(l.ravel(), yy.ravel(), nr * 40) / np.maximum(aire, 1)
    bord = lambda i: min(px[i], 1600 - px[i], py[i], 900 - py[i])
    if genre in ("impact", "double1", "double2"): t = {i for i in ray if ray[i] < 120 and r.random() < .72 or ray[i] < 250 and r.random() < .28}; b = {i for i in ray if ray[i] < 75}
    elif genre == "coin": t = {i for i in ray if ray[i] < 330 and r.random() < .9 or ray[i] < 620 and r.random() < .35}; b = {i for i in ray if ray[i] < 420 and r.random() < .15}
    elif genre == "toile": t = {i for i in ray if ray[i] < 42 or ray[i] < 130 and r.random() < .16}; b = {i for i in ray if ray[i] < 85 or ray[i] < 150 and r.random() < .3}
    else: t = {i for i in ray if aire[i] and (bord(i) > 190 or r.random() < .30)}; b = set()
    return l, t, b - t
def tiennent(l, tb):
    """Un morceau de vitre ne tient que s'il touche le bord, directement ou par ses voisins : les autres sont tombés, rien ne flotte dans le vide."""
    reste = cv2.erode((~np.isin(l, list(tb))).astype(np.uint8), np.ones((7, 7)), borderValue=1); _, c = cv2.connectedComponents(reste, connectivity=4); bord = np.unique(np.r_[c[0], c[-1], c[:, 0], c[:, -1]]); ok = np.unique(l[np.isin(c, bord[bord > 0])]); T_ = set(tb) | set(np.unique(l).tolist()) - set(ok.tolist())
    if len(np.unique(l)) > 1000:                                          # verre en miettes : un grain retenu par moins de la moitié de son contour tombe aussi
        P = np.concatenate([np.c_[a[k], b[k]] for a, b in ((l[1:], l[:-1]), (l[:, 1:], l[:, :-1])) for k in (a != b,)]); P = np.r_[P, P[:, ::-1]]; n = l.max() + 1; tour = np.bincount(P[:, 0], minlength=n); bo = np.unique(np.r_[l[0], l[-1], l[:, 0], l[:, -1]])
        for _ in range(12):
            tient = np.ones(n, bool); tient[list(T_)] = False; q = np.bincount(P[:, 0], tient[P[:, 1]], n) / np.maximum(tour, 1); chute = np.where(tient & (q < .58))[0]; chute = np.setdiff1d(chute, bo)
            if not len(chute): break
            T_ |= set(chute.tolist())
    return T_
