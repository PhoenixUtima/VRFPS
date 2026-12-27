"""Feuille d'affectation de la salle de préparation, sans ses textes : la recette validée (docs/preparation/visuels/objets3.py, feuille), vue de dessus.
uv run --no-project --with mitsuba --with numpy --with pillow --with opencv-python-headless python tools/feuille/faire.py [brouillon]
Rouge, vert, bleu : la photo. Transparence : où l'encre est usée (plis, grain), pour que le jeu repose un peu de papier par-dessus."""
import math, os, sys
ici = os.path.dirname(os.path.abspath(__file__)); racine = os.path.join(ici, "..", ".."); sys.dont_write_bytecode = True
essai = "brouillon" in sys.argv[1:]; sys.argv = sys.argv[:1]
depart = os.getcwd(); os.chdir(os.path.join(racine, "docs", "preparation", "maquettes")); sys.path.insert(0, os.path.join("..", "visuels"))
import tempfile, numpy as np, cv2
from PIL import Image
import objets3 as O
travail = tempfile.mkdtemp(); O.IM = travail
Image.new("RGB", (1400, 990), "white").save(os.path.join(travail, "texte-feuille.png"))
HAUT, LOIN, TOUR = .235, 4., math.radians(-2.5)     # hauteur vue (m), recul, la feuille est posée un peu de travers

def prend(nom, objets, *_, **__):
    objets = objets + [O.pave((0, -.07, 0), (3, .02, 3), {"type": "diffuse", "reflectance": O.rgb(.012, .010, .008)})]   # le noir entre deux planches
    a = O.photo_(objets, O.capteur((0, LOIN, 0), (0, 0, 0), math.degrees(2 * math.atan(HAUT * 16 / 9 / 2 / LOIN)), haut=(0, 0, -1)), 48 if essai else 320, 7)
    b = np.clip(O.vue((a * .92).astype(np.float32)), 0, 1)[:, 80:1520]
    h, w = b.shape[:2]
    # Usure de l'encre, dans le repère de la feuille (mêmes nombres que la recette), puis tournée avec elle.
    H, W = 1980, 2800; r = lambda p, g: O.bruit_(H, W, p, g); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    us = np.clip(1.02 - .20 * np.clip(r(3, 11), 0, 2) - .16 * np.clip(r(70, 12), 0, 2), .3, 1)
    for p in ((xx - W * .502 - 3 * r(200, 13)), (yy - H * .497 - 3 * r(200, 14))):
        us = us * (1 - .8 * np.clip(np.exp(-(p / 5) ** 2) * np.clip(.55 + .45 * r(24, 15), 0, 1.2), 0, 1))
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32); x = (X + .5 - w / 2) / h * HAUT; z = (Y + .5 - h / 2) / h * HAUT
    c, s = math.cos(TOUR), math.sin(TOUR); u = (x * c + z * s) / .297 + .5; v = (-x * s + z * c) / .210 + .5
    k = cv2.remap(cv2.GaussianBlur(us, (0, 0), 1.2), u.astype(np.float32) * W, v.astype(np.float32) * H, cv2.INTER_LINEAR, borderValue=1.)
    Image.fromarray(np.dstack([(b * 255).astype(np.uint8), ((1 - k) * 255).clip(0, 255).astype(np.uint8)]), "RGBA").save(sortie)

sortie = os.path.join(depart, "Assets", "VRFPS", "Textures", "Menu", "FeuilleCamp.png") if not essai else os.path.join(depart, ".superpowers", "shots", "feuille-essai.png")
O.prend = prend; O.feuille(); print("fait", sortie)
