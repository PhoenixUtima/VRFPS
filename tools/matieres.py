"""Matières photographiées (CC0) -> textures du jeu, sous les noms qu'attendent les matériaux : _A couleur, _N relief, _M (métal, occlusion, 0, lissé).
Usage : python tools/matieres.py <dossier des sources, un sous-dossier par matière> [matières à refaire ; toutes sinon]. La luminosité moyenne de chaque jeu est imposée ici : les teintes
des matériaux multiplient la couleur, elles gardent donc leur sens. Sources et licences : docs/da/sources.md."""
import glob, os, sys
import numpy as np
from PIL import Image

SRC, OUT, ONLY = sys.argv[1], os.environ.get("SORTIE", "Assets/VRFPS/Textures"), sys.argv[2:]

def load(name, kind, size, gray=False):
    f = glob.glob(f"{SRC}/{name}/*_{kind}.jpg")
    if not f: return None
    im = Image.open(f[0]).convert("L" if gray else "RGB").resize((size, size), Image.LANCZOS)
    return np.asarray(im, np.float32) / 255

def save(a, path): Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)
def lum(a): return a @ np.array([0.3, 0.59, 0.11], np.float32)

def turned(n):  # quart de tour de l'image : le relief tourne avec elle
    r = np.rot90(n)
    out = r.copy()
    out[..., 0], out[..., 1] = 1 - r[..., 1], r[..., 0]
    return out

def make(name, src, mean, size=1024, hue=1.0, contrast=1.0, relief=1.0, smooth=(0.0, 1.0), metal=None, turn=False, repeat=1, paint=None, scratches=None, sat=1.0, used=0.0):
    """mean : couleur moyenne voulue (0-255). hue : 1 = teinte ramenée à cette moyenne, 0 = seulement la luminosité.
    smooth : (ajout, facteur) sur 1 - rugosité. repeat : la source se répète n fois dans une tuile."""
    if ONLY and name not in ONLY: return
    s = size // repeat
    c, n = load(src, "Color", s), load(src, "NormalGL", s)
    rough, ao, met = (load(src, k, s, True) for k in ("Roughness", "AmbientOcclusion", "Metalness"))
    rough = np.full((s, s), 0.7, np.float32) if rough is None else rough
    ao = np.ones((s, s), np.float32) if ao is None else ao
    met = np.zeros((s, s), np.float32) if metal is None and met is None else met if metal is None else np.full((s, s), metal, np.float32)
    if turn: c, n, rough, ao, met = np.rot90(c), turned(n), np.rot90(rough), np.rot90(ao), np.rot90(met)
    if repeat > 1: c, n = (np.tile(x, (repeat, repeat, 1)) for x in (c, n)); rough, ao, met = (np.tile(x, (repeat, repeat)) for x in (rough, ao, met))
    want = np.array(mean, np.float32) / 255
    have = c.mean((0, 1))
    gain = (want / have) * hue + (lum(want) / lum(have)) * (1 - hue)
    c = c * gain
    c = c.mean((0, 1)) + (c - c.mean((0, 1))) * contrast
    c = lum(c)[..., None] * (1 - sat) + c * sat
    sm = np.clip(smooth[0] + (1 - rough) * smooth[1], 0, 1)
    if scratches is not None:  # rayures fines : métal nu, plus clair et plus lisse
        k = scratches[..., None]
        c = c * (1 - k) + np.array([0.42, 0.41, 0.40]) * k
        sm = sm * (1 - scratches) + 0.62 * scratches
        met = np.maximum(met, scratches)
    if used: c, sm, met = handled(c, sm, met, used)
    xy = (n[..., :2] * 2 - 1) * relief
    z = np.sqrt(np.clip(1 - (xy ** 2).sum(-1, keepdims=True), 0.05, 1))
    save(np.concatenate([xy, z], -1) * 0.5 + 0.5, f"{OUT}/{name}_N.png")
    save(np.stack([met, ao, np.zeros_like(ao), sm], -1), f"{OUT}/{name}_M.png")
    if paint is None: save(c, f"{OUT}/{name}_A.png")
    else:  # peinture : les éclats gardent leur couleur, le reste prend celle de la variante
        light = lum(c); sat = c.max(-1) - c.min(-1)
        coat = np.clip((light - 0.56) / 0.12, 0, 1) * np.clip((0.16 - sat) / 0.06, 0, 1)
        coat = 1 - 0.6 * (1 - coat)  # éclats en partie repeints : on n'en voit pas la répétition de loin
        for v, rgb in paint.items():
            if v == "Green": coat = 1 - 0.5 * (1 - coat)  # charpente du stand : entretenue
            save(c * (1 - coat[..., None]) + c / lum(want) * np.array(rgb) / 255 * coat[..., None], f"{OUT}/{name}{v}_A.png")
    print(name, "<-", src)

def clouds(size, seed, low, high):
    """Nuages raccordés, moyenne 0, écart 1 ; low et high : nombre de motifs par tuile."""
    f = np.hypot(*np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size, indexing="ij"))
    k = np.where((f >= low) & (f <= high), 1 / np.maximum(f, 1) ** 1.3, 0)
    x = np.fft.ifft2(np.fft.fft2(np.random.default_rng(seed).normal(size=(size, size))) * k).real
    return (x / x.std()).astype(np.float32)

def nicks(size, seed, count):
    """Fines rayures raccordées (0 à 1), de longueur et de force variées, plutôt dans un sens."""
    rng = np.random.default_rng(seed); out = np.zeros((size, size), np.float32)
    for _ in range(count):
        x, y = rng.uniform(0, size, 2); a = rng.normal(0.25, 0.55); n = int(min(rng.exponential(16) + 4, 90)); bend = rng.normal(0, 0.004); force = rng.uniform(0.15, 1) ** 2
        for i in range(n * 2):
            fade = force * np.sin(np.pi * (i + 0.5) / (n * 2)); px, py = int(x) % size, int(y) % size
            out[py, px] = max(out[py, px], fade)
            x += np.cos(a) * 0.5; y += np.sin(a) * 0.5; a += bend
    return out

def handled(c, sm, met, k):
    """Métal qui a servi : huile et doigts (plus lisse), poussière (plus mat et plus clair), teinte passée par endroits, rayures à nu."""
    size = c.shape[0]
    oil = np.clip(clouds(size, 11, 2, 14) * 0.6 + clouds(size, 12, 10, 60) * 0.35 - 0.35, 0, 1.5) / 1.5
    dust = np.clip(clouds(size, 13, 3, 40) * 0.7 - 0.5, 0, 1.5) / 1.5 * (1 - oil)
    fade = clouds(size, 14, 2, 30)
    c = c * (1 + 0.035 * k * fade)[..., None] * (1 - 0.07 * k * oil)[..., None]
    c = c * (1 - 0.07 * k * dust)[..., None] + np.array([0.36, 0.33, 0.28]) * (0.07 * k * dust)[..., None]
    sm = sm + 0.18 * k * oil - 0.14 * k * dust + 0.02 * clouds(size, 15, 60, 200)
    met = met * (1 - 0.25 * k * dust)
    nick = np.clip(nicks(size, 16, int(170 * k)), 0, 1)
    c = c * (1 - 0.7 * nick)[..., None] + np.array([0.46, 0.45, 0.44]) * (0.7 * nick)[..., None]
    return c, np.clip(sm, 0, 1), np.maximum(met, 0.9 * nick)

def scratch(amount, size=512):
    c = load("PaintedMetal004", "Color", size)
    return np.clip((c[..., 1] - 0.35) / 0.4, 0, 1) * amount

make("Asphalt", "Road012A", (66, 65, 63), contrast=1.5, relief=1.2, smooth=(0, 0.8))
make("Brick", "Bricks097", (134, 84, 64), hue=0.4)
make("Concrete", "Concrete034", (150, 147, 139), contrast=1.25, smooth=(0, 0.8))
make("Plaster", "Plaster003", (208, 205, 199), contrast=1.6, relief=1.1, smooth=(0, 0.5))
make("PlasterWorn", "worn_plaster_wall", (196, 192, 184), hue=0.8, contrast=0.5, smooth=(0, 0.4))
make("Tiles", "RoofingTiles014B", (122, 68, 47), hue=0.5, smooth=(0, 0.6))
make("Wood", "weathered_brown_planks", (118, 97, 74), hue=0.8, smooth=(0, 0.8))
make("GrassDry", "Ground037", (110, 108, 68), contrast=1.0, sat=0.72, smooth=(0, 0.4))
make("Dirt", "Ground103", (109, 88, 66), hue=0.5, smooth=(0, 0.5))
make("Gravel", "Ground110", (122, 113, 100), hue=0.3, smooth=(0, 0.6))
make("Rock", "Rock030", (128, 122, 113), hue=0.6, contrast=1.1, smooth=(0, 0.5))
make("Bark", "Bark014", (90, 78, 66), sat=0.55, smooth=(0, 0.5))
make("FloorTile", "Tiles141", (150, 143, 132), hue=0.5)
make("PaintedSteel", "PaintedMetal012", (206, 204, 196), smooth=(-0.12, 0.8), relief=0.8,
     paint={"White": (210, 208, 200), "Orange": (212, 100, 28), "Green": (82, 92, 72)})
make("Burlap", "hessian_230", (136, 121, 90), size=512, smooth=(0, 0.4))
make("Anodized", "Metal038", (50, 50, 51), size=512, metal=0.35, smooth=(0.02, 0.75), relief=0.6, scratches=scratch(0.05), used=1.0)
make("GunWorn", "Metal038", (84, 83, 82), size=512, metal=0.85, smooth=(0.05, 0.8), relief=0.6, scratches=scratch(0.55), used=0.8)
make("BarrelSteel", "Metal038", (62, 61, 60), size=512, metal=0.85, smooth=(0.0, 0.8), relief=0.5, scratches=scratch(0.14), used=0.8)
make("Rubber", "Rubber004", (22, 22, 22), size=512, smooth=(0, 0.7), metal=0)

if ONLY: sys.exit()  # la suite refait camouflage et salissures

def camo(size=1024, seed=5):
    """Taches de camouflage en gris (le joueur choisit la couleur) : quatre tons, bords nets, raccord parfait."""
    rng = np.random.default_rng(seed)
    fy, fx = np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size, indexing="ij")
    def field(scale):
        f = np.exp(-((fx * 0.75) ** 2 + (fy * 1.25) ** 2) / (2 * scale ** 2)) - np.exp(-(fx ** 2 + fy ** 2) / (2 * (scale * 0.35) ** 2))
        a = np.fft.ifft2(np.fft.fft2(rng.standard_normal((size, size))) * np.maximum(f, 0)).real
        return a / a.std()
    tone = np.full((size, size), 0.67)
    for value, scale, level in ((0.52, 9, 0.35), (0.80, 11, 0.75), (0.38, 13, 1.0)):
        tone = np.where(field(scale) + 0.18 * field(60) > level, value, tone)
    return tone.astype(np.float32)

make("Camo", "denmin_fabric_02", (190, 190, 190), hue=1.0, sat=0.0, repeat=4, contrast=0.55, smooth=(0, 0.25), metal=0)
a = np.asarray(Image.open(f"{OUT}/Camo_A.png"), np.float32) / 255
save(a / a.mean() * camo()[..., None], f"{OUT}/Camo_A.png")
make("Cordura", "denmin_fabric_02", (128, 128, 128), sat=0.0, size=512, contrast=0.7, smooth=(0, 0.45), metal=0)

def grime(w=1024, h=256, seed=8):
    """Voile de crasse à multiplier : sale en bas de l'image, propre en haut ; coulures verticales, raccord parfait en largeur."""
    rng = np.random.default_rng(seed)
    f = np.abs(np.fft.fftfreq(w) * w)
    def line(scale):
        a = np.fft.ifft(np.fft.fft(rng.standard_normal(w)) * np.exp(-f ** 2 / (2 * scale ** 2))).real
        return a / a.std()
    up = np.linspace(1, 0, h)[:, None]  # 0 en bas de l'image
    reach = np.clip(0.52 + 0.13 * line(6) + 0.10 * line(28) + 0.09 * line(110), 0.12, 0.95)[None]
    dirt = np.clip(1 - up / reach, 0, 1) ** 1.25 * np.clip(0.62 + 0.10 * line(60) + 0.06 * line(200), 0.3, 0.85)[None]
    dirt *= np.clip((1 - up) * 8, 0, 1)
    left = 1 - dirt[..., None] * (1 - np.array([0.30, 0.25, 0.19]))
    save(np.where(left > 0, left, 0), f"{OUT}/Grime_A.png")

grime()
