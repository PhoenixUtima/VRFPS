"""Meubles et mobilier de rue (tailles de Core/City/Furniture.cs). Repère : dos au mur en z = 0, devant vers +z, pied en y = 0.
Usage : blender --background --factory-startup --python meubles.py -- Bed Sofa … [essai]"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

BOIS = [{f'chene.{a}': f'noyer.{a}' for a in 'xyz'}, {f'chene.{a}': f'peint.{a}' for a in 'xyz'}]
TISSU = [{'tissu.bleu': 'tissu.beige'}, {'tissu.bleu': 'tissu.rouge'}]


def coats(*names, base='teinte', wood=False, cloth=False):
    """Habillages 1 et 2 ; « teinte » : matière qui change selon l'aspect (le premier nom est l'aspect 0)."""
    out = {}
    if names: LOOKS[base] = LOOKS[names[0]]
    for i in (0, 1):
        d = {}
        if names: d[base] = names[(i + 1) % len(names)]
        if wood: d.update(BOIS[i])
        if cloth: d.update(TISSU[i])
        out[f'_{i + 1}'] = d
    return out


def V(*a): return a


# ---------- Chez les gens ----------

def bed():
    c = coats(wood=True, cloth=True); hx = 1.01; d = 0.96
    o = [bx(-hx, -hx + 0.04, 0.10, 0.85, 0.01, d, 'chene.z', 0.008, seg=2), bx(hx - 0.04, hx, 0.10, 0.55, 0.01, d, 'chene.z', 0.008, seg=2),
         bx(-hx + 0.04, hx - 0.04, 0.17, 0.32, 0.015, 0.04, 'chene.x'), bx(-hx + 0.04, hx - 0.04, 0.17, 0.32, d - 0.03, d - 0.005, 'chene.x')]
    for x in (-hx, hx - 0.055):
        for z in (0.005, d - 0.06): o.append(bx(x, x + 0.055, 0, 0.87 if x < 0 else 0.57, z, z + 0.055, 'chene.y', 0.006, seg=2))
    o.append(bx(-hx + 0.045, -hx + 0.052, 0.42, 0.78, 0.12, d - 0.12, 'chene.z', 0.003))
    o.append(cushion(-hx + 0.05, hx - 0.05, 0.28, 0.47, 0.04, d - 0.035, 'tissu.draps', 0.05, 0.012, 6, crease=0.003))
    o.append(cushion(-hx + 0.60, hx - 0.052, 0.40, 0.52, 0.015, d + 0.012, 'tissu.bleu', 0.055, 0.012, 9, crease=0.020, seed=4))
    o.append(cushion(-hx + 0.60, -hx + 0.84, 0.49, 0.548, 0.018, d + 0.010, 'tissu.draps', 0.026, 0.006, 8, crease=0.010, rot=(0, 2, 0), seed=7))
    o.append(cushion(-hx + 0.09, -hx + 0.47, 0.455, 0.575, 0.18, 0.78, 'tissu.draps', 0.055, 0.030, 6, rot=(0, 5, 4), crease=0.012, seed=2))
    return o, c


def double_bed():
    c = coats(wood=True, cloth=True); hx = 0.83; d = 2.08
    o = [bx(-hx - 0.01, hx + 0.01, 0.10, 1.05, 0.0, 0.045, 'chene.x', 0.012, seg=2)]
    for i in range(3): o.append(bx(-hx + 0.06 + i * 0.515, -hx + 0.55 + i * 0.515, 0.60, 0.97, 0.044, 0.056, 'chene.y', 0.006))
    o += [bx(-hx, -hx + 0.035, 0.14, 0.31, 0.04, d - 0.02, 'chene.z', 0.005), bx(hx - 0.035, hx, 0.14, 0.31, 0.04, d - 0.02, 'chene.z', 0.005), bx(-hx, hx, 0.14, 0.31, d - 0.055, d - 0.02, 'chene.x', 0.005)]
    o += legs(-hx, hx, 0.04, d - 0.02, 0.15, 0.07, 'chene.y')
    o.append(cushion(-hx + 0.03, hx - 0.03, 0.28, 0.51, 0.05, d - 0.05, 'tissu.draps', 0.06, 0.012, 6, crease=0.003))
    o.append(cushion(-hx - 0.012, hx + 0.012, 0.30, 0.565, 0.72, d - 0.008, 'tissu.bleu', 0.08, 0.016, 10, crease=0.024, seed=3))
    o.append(cushion(-hx - 0.008, hx + 0.008, 0.44, 0.595, 0.62, 0.90, 'tissu.draps', 0.04, 0.010, 10, crease=0.014, seed=6))
    for e in (-1, 1): o.append(cushion(e * 0.4 - 0.33, e * 0.4 + 0.33, 0.50, 0.635, 0.11, 0.53, 'tissu.draps', 0.06, 0.035, 6, rot=(-8, e * 5, 0), crease=0.014, seed=e + 9))
    o.append(cushion(-0.24, 0.20, 0.57, 0.69, 0.42, 0.70, 'tissu.bleu', 0.055, 0.03, 5, rot=(-22, 7, 0), crease=0.010, seed=1))
    return o, c


def wardrobe():
    c = coats(wood=True); hx, h, d = 0.6, 2.0, 0.58
    o = [bx(-hx, hx, 0.06, h - 0.05, 0, d - 0.03, 'chene.y'), bx(-hx - 0.02, hx + 0.02, 0.05, 0.075, 0, d - 0.01, 'chene.x', 0.005), bx(-hx + 0.03, hx - 0.03, 0, 0.055, 0.03, d - 0.06, 'plastique', 0)]
    k = side([(0, h - 0.055), (d - 0.018, h - 0.055), (d - 0.012, h - 0.030, 0.008), (d + 0.010, h - 0.018, 0.004), (d + 0.010, h, 0.003), (0, h)], -hx - 0.028, hx + 0.028, 'chene.x', 3)
    o.append(bevel(k, 0.002))
    o += panel(-hx, 0, 0.45, h - 0.06, d - 0.03, 'chene.y', 'bar', 1, metal='laiton') + panel(0, hx, 0.45, h - 0.06, d - 0.03, 'chene.y', 'bar', -1, metal='laiton') + panel(-hx, hx, 0.08, 0.44, d - 0.03, 'chene.x', None)
    for x in (-0.3, 0.3): o.append(knob(x, 0.26, d - 0.012, 'laiton'))
    for y in (0.62, 1.22, 1.80):
        for x in (-hx + 0.004, hx - 0.004): o.append(cyl((x, y, d - 0.020), 0.006, 0.055, 'y', 10, 'laiton'))
    o += carton(-hx + 0.10, -0.05, h, h + 0.26, 0.08, 0.48, 5)
    return o, c


def nightstand():
    c = coats('laque.rouge', 'laque.bleu', 'papier', wood=True); hx, h, d = 0.225, 0.5, 0.40
    o = [bx(-hx, hx, 0.10, h - 0.025, 0, d - 0.02, 'chene.x'), bx(-hx - 0.012, hx + 0.012, h - 0.025, h, 0, d + 0.004, 'chene.x', 0.006, seg=2), *legs(-hx + 0.005, hx - 0.005, 0.005, d - 0.025, 0.11, 0.035, 'chene.y')]
    o += panel(-hx, hx, 0.29, h - 0.03, d - 0.02, 'chene.x', 'mid', metal='laiton') + panel(-hx, hx, 0.11, 0.285, d - 0.02, 'chene.x', 'mid', metal='laiton')
    o += [turn([(h, 0), (h, 0.062), (h + 0.008, 0.064), (h + 0.014, 0.045), (h + 0.022, 0.012), (h + 0.05, 0.010), (h + 0.075, 0.024), (h + 0.11, 0.028), (h + 0.14, 0.014), (h + 0.20, 0.009), (h + 0.23, 0.009), (h + 0.23, 0)], -0.05, 0.17, 'ceramique', 20),
          turn([(h + 0.19, 0.115), (h + 0.35, 0.070), (h + 0.35, 0.067), (h + 0.19, 0.112), (h + 0.19, 0.115)], -0.05, 0.17, 'tissu.draps', 24), ball((-0.05, h + 0.262, 0.17), 0.026, 'papier', 12)]
    o += [bx(0.06, 0.185, h, h + 0.026, 0.16, 0.345, 'teinte', 0.002, (0, 12, 0)), bx(0.066, 0.187, h + 0.003, h + 0.023, 0.162, 0.343, 'papier', 0, (0, 12, 0))]
    o += [turn([(h, 0), (h, 0.026), (h + 0.085, 0.030), (h + 0.085, 0.027), (h + 0.010, 0.023), (h + 0.010, 0)], 0.10, 0.09, 'vitre', 16)]
    return o, c


def sofa(n):
    c = coats(cloth=True); w = 1.95 if n == 2 else 0.88; hx, h, d = w / 2, 0.82, 0.88 if n == 2 else 0.86
    T = 'tissu.bleu'
    o = [cushion(-hx + 0.02, hx - 0.02, 0.10, 0.31, 0.02, d - 0.035, T, 0.03, 0.004, 5, crease=0.003), cushion(-hx + 0.02, hx - 0.02, 0.26, h - 0.05, 0.015, 0.23, T, 0.07, 0.012, 7, crease=0.008, seed=5)]
    for x in (-hx + 0.09, hx - 0.09):
        for z in (0.09, d - 0.10): o.append(turn([(0, 0), (0, 0.016), (0.10, 0.026), (0.115, 0.026), (0.115, 0)], x, z, 'noyer.y', 14))
    for e in (-1, 1):
        a = cushion(min(e * hx, e * (hx - 0.19)), max(e * hx, e * (hx - 0.19)), 0.11, 0.60, 0.03, d - 0.005, T, 0.075, 0.012, 7, crease=0.007, seed=e + 20)
        o.append(a)
    wide = (w - 0.40) / n
    for i in range(n):
        x = -hx + 0.20 + i * wide
        o.append(cushion(x + 0.004, x + wide - 0.004, 0.28, 0.465, 0.21, d + 0.005, T, 0.055, 0.020, 7, crease=0.010, seed=i + 30))
        o.append(cushion(x + 0.008, x + wide - 0.008, 0.45, h + 0.01, 0.17, 0.35, T, 0.065, 0.030, 7, rot=(-9, 0, 0), crease=0.016, seed=i + 40))
        for z in (d - 0.012,):  # passepoil
            o.append(tube([(x + 0.05, 0.452, z), (x + wide / 2, 0.462, z + 0.010), (x + wide - 0.05, 0.452, z)], 0.0035, T, 6))
    if n == 2:
        o.append(cushion(-hx + 0.22, -hx + 0.61, 0.46, 0.83, 0.37, 0.49, 'tissu.jaune', 0.05, 0.035, 6, rot=(-18, 14, 6), crease=0.014, seed=50))
        o.append(cushion(hx - 0.62, hx - 0.23, 0.45, 0.80, 0.38, 0.50, 'tissu.rouge', 0.05, 0.035, 6, rot=(-20, -10, -5), crease=0.014, seed=51))
        # plaid jeté sur l'accoudoir
        o.append(cushion(hx - 0.235, hx + 0.012, 0.22, 0.622, 0.22, 0.60, 'tissu.draps', 0.05, 0.010, 8, crease=0.020, seed=60))
    return o, c


def coffee_table():
    c = coats('laque.bleu', 'laque.rouge', 'laque.vert', wood=True); hx, h, d = 0.525, 0.42, 0.56
    o = [bx(-hx, hx, h - 0.032, h, 0, d, 'chene.x', 0.008, seg=2), bx(-hx + 0.05, hx - 0.05, h - 0.085, h - 0.03, 0.05, 0.07, 'chene.x'), bx(-hx + 0.05, hx - 0.05, h - 0.085, h - 0.03, d - 0.07, d - 0.05, 'chene.x'),
         *legs(-hx + 0.03, hx - 0.03, 0.03, d - 0.03, h - 0.03, 0.05, 'chene.y'), *[bx(-hx + 0.06, hx - 0.06, 0.125, 0.14, 0.07 + i * 0.075, 0.125 + i * 0.075, 'chene.x', 0.002) for i in range(6)]]
    o += [bx(-0.30, -0.08, h, h + 0.007, 0.13, 0.42, 'papier', 0.001, (0, 16, 0)), bx(-0.32, -0.12, h + 0.007, h + 0.013, 0.12, 0.40, 'teinte', 0.001, (0, -8, 0)), bx(-0.29, -0.15, h + 0.013, h + 0.0136, 0.24, 0.37, 'papier', 0, (0, -8, 0))]
    o += [turn([(h, 0), (h, 0.034), (h + 0.005, 0.038), (h + 0.090, 0.041), (h + 0.090, 0.037), (h + 0.070, 0.036), (h + 0.070, 0)], 0.18, 0.2, 'ceramique', 20), tube([(0.219, h + 0.072, 0.2), (0.243, h + 0.070, 0.2), (0.250, h + 0.048, 0.2), (0.240, h + 0.026, 0.2), (0.218, h + 0.022, 0.2)], 0.0045, 'ceramique', 8),
          turn([(h, 0), (h, 0.036), (h + 0.13, 0.036), (h + 0.16, 0.016), (h + 0.205, 0.014), (h + 0.215, 0.016), (h + 0.215, 0)], 0.36, 0.36, 'vitre', 18), bx(-0.02, 0.03, h, h + 0.018, 0.34, 0.50, 'plastique', 0.004, (0, 24, 0))]
    return o, c


def television():
    c = coats(wood=True); hx, h, d = 0.70, 1.18, 0.42
    o = [bx(-hx, hx, 0.07, 0.10, 0, d - 0.02, 'chene.x'), bx(-hx - 0.01, hx + 0.01, 0.45, 0.48, 0, d, 'chene.x', 0.005, seg=2), bx(-hx, hx, 0.10, 0.45, 0, 0.015, 'chene.x', 0)]
    for x in (-hx, -0.345, 0.33, hx - 0.015): o.append(bx(x, x + 0.015, 0.10, 0.45, 0, d - 0.02, 'chene.y', 0))
    o += [bx(-0.33, 0.33, 0.27, 0.285, 0.015, d - 0.03, 'chene.x', 0), *legs(-hx + 0.04, hx - 0.04, 0.03, d - 0.05, 0.075, 0.04, 'chene.y')]
    o += panel(-hx, -0.34, 0.075, 0.45, d - 0.02, 'chene.y', 'knob', 1, metal='laiton') + panel(0.34, hx, 0.075, 0.45, d - 0.02, 'chene.y', 'knob', -1, metal='laiton')
    o += [bx(-0.24, 0.20, 0.285, 0.335, 0.08, d - 0.06, 'plastique', 0.004), bx(-0.22, -0.04, 0.300, 0.318, d - 0.061, d - 0.058, 'ecran', 0), bx(-0.18, 0.12, 0.10, 0.155, 0.08, d - 0.08, 'laque.noir', 0.006)]
    for i in range(7): o.append(bx(0.215 + i * 0.014, 0.227 + i * 0.014, 0.285, 0.420, 0.14, d - 0.07, ['laque.rouge', 'laque.bleu', 'papier', 'laque.noir'][i % 4], 0.001))
    # Écran : cadre fin, dalle, dos bombé, pied.
    f = bx(-0.545, 0.545, 0.555, h, 0.175, 0.215, 'plastique', 0.004); cut(f, box((0, 0.873, 0.216), (1.066, 0.590, 0.010), 'plastique'))
    o += [f, bx(-0.5335, 0.5335, 0.578, 1.168, 0.205, 0.2135, 'ecran', 0), cushion(-0.36, 0.36, 0.62, 1.05, 0.125, 0.19, 'plastique', 0.03, 0.0, 1, crease=0), bx(-0.16, 0.16, 0.48, 0.492, 0.09, 0.31, 'plastique', 0.004), bx(-0.035, 0.035, 0.485, 0.64, 0.155, 0.178, 'plastique', 0.004),
          bx(-0.02, 0.02, 0.561, 0.566, 0.214, 0.2155, 'chrome', 0), bx(-0.24, 0.24, 0.48, 0.530, 0.325, 0.385, 'plastique', 0.010, seg=2), tube([(0.10, 0.60, 0.13), (0.14, 0.52, 0.09), (0.20, 0.49, 0.03), (0.24, 0.47, 0.012)], 0.004, 'caoutchouc', 6)]
    return o, c


def bookcase():
    c = coats(wood=True); hx, h, d = 0.46, 1.95, 0.32; rng = random.Random(4)
    o = [bx(-hx, -hx + 0.025, 0, h, 0, d, 'chene.y'), bx(hx - 0.025, hx, 0, h, 0, d, 'chene.y'), bx(-hx + 0.02, hx - 0.02, 0, h - 0.01, 0, 0.010, 'chene.y', 0), bx(-hx + 0.02, hx - 0.02, 0, 0.05, 0.02, d - 0.03, 'chene.x', 0), bx(-hx - 0.012, hx + 0.012, h - 0.028, h, 0, d + 0.012, 'chene.x', 0.005, seg=2)]
    for i in range(5):
        y = 0.05 + i * 0.375
        o.append(bx(-hx + 0.02, hx - 0.02, y, y + 0.022, 0.005, d - 0.004, 'chene.x', 0.0015))
        s = -hx + 0.035
        if i == 2: o += books(s, 0.06, y + 0.022, d - 0.04, rng); o += [turn([(y + 0.022, 0), (y + 0.022, 0.05), (y + 0.09, 0.075), (y + 0.15, 0.055), (y + 0.20, 0.028), (y + 0.22, 0.036), (y + 0.22, 0)], 0.26, 0.16, 'laque.bleu', 20)]
        elif i == 4: o += books(-0.10, hx - 0.04, y + 0.022, d - 0.04, rng); o += [bx(-0.38, -0.16, y + 0.022, y + 0.20, 0.10, 0.125, 'chene.y', 0.003, (-10, 0, 0)), bx(-0.365, -0.175, y + 0.037, y + 0.185, 0.1235, 0.1260, 'papier', 0, (-10, 0, 0))]
        elif i == 0:
            for k in range(2):
                b = bx(-hx + 0.04 + k * 0.42, -hx + 0.42 + k * 0.42, y + 0.022, y + 0.26, 0.04, d - 0.03, 'tissu.jute', 0.012, seg=2)
                cut(b, box((-hx + 0.23 + k * 0.42, y + 0.262, 0.165), (0.34, 0.06, 0.20), 'tissu.jute')); o += [b, bar_handle(-hx + 0.23 + k * 0.42, y + 0.17, d - 0.03, 0.10, False, 'laiton', 0.004, 0.018)]
        else: o += books(s, hx - 0.04, y + 0.022, d - 0.04, rng, 0.90)
    return o, c


def dining_table():
    c = coats(wood=True); hx, h, d = 0.75, 0.76, 0.86
    o = [bx(-hx + 0.03, hx - 0.03, h - 0.12, h - 0.03, 0.06, 0.082, 'chene.x'), bx(-hx + 0.03, hx - 0.03, h - 0.12, h - 0.03, d - 0.082, d - 0.06, 'chene.x'), bx(-hx + 0.06, -hx + 0.082, h - 0.12, h - 0.03, 0.06, d - 0.06, 'chene.z'), bx(hx - 0.082, hx - 0.06, h - 0.12, h - 0.03, 0.06, d - 0.06, 'chene.z'), *legs(-hx + 0.05, hx - 0.05, 0.05, d - 0.05, h - 0.03, 0.068, 'chene.y')]
    for i in range(5): o.append(bx(-hx, hx, h - 0.03, h, i * d / 5 + 0.0006, (i + 1) * d / 5 - 0.0006, 'chene.x', 0.003, seg=1))
    for e in (-1, 1):
        x = e * 0.36
        o += [turn([(h, 0), (h, 0.070), (h + 0.004, 0.078), (h + 0.018, 0.125), (h + 0.021, 0.125), (h + 0.009, 0.080), (h + 0.008, 0)], x, 0.2, 'ceramique', 28),
              turn([(h, 0), (h, 0.030), (h + 0.004, 0.032), (h + 0.105, 0.036), (h + 0.105, 0.033), (h + 0.012, 0.028), (h + 0.012, 0)], x + 0.18, 0.28, 'vitre', 18), bx(x + 0.145, x + 0.155, h, h + 0.004, 0.11, 0.30, 'chrome', 0.001), bx(x - 0.157, x - 0.145, h, h + 0.004, 0.12, 0.29, 'chrome', 0.001)]
    o += [turn([(h, 0), (h, 0.050), (h + 0.012, 0.055), (h + 0.080, 0.112), (h + 0.090, 0.115), (h + 0.088, 0.108), (h + 0.030, 0.060), (h + 0.030, 0)], 0, 0.46, 'laque.creme', 28)]
    for i, (x, z, y) in enumerate(((0.03, 0.44, 0.062), (-0.045, 0.49, 0.062), (0.02, 0.50, 0.075), (-0.02, 0.42, 0.072))): o.append(cushion(x - 0.036, x + 0.036, h + y - 0.03, h + y + 0.036, z - 0.036, z + 0.036, ['laque.rouge', 'laque.jaune', 'laque.vert', 'laque.rouge'][i], 0.034, 0.0, 1, crease=0.003, seed=i))
    o.append(turn([(h, 0), (h, 0.036), (h + 0.004, 0.0375), (h + 0.19, 0.0375), (h + 0.225, 0.022), (h + 0.245, 0.0145), (h + 0.295, 0.0140), (h + 0.297, 0.016), (h + 0.306, 0.016), (h + 0.306, 0)], -0.45, 0.62, 'laque.vert', 20))
    o.append(turn([(h + 0.06, 0.0380), (h + 0.15, 0.0380), (h + 0.15, 0.0370), (h + 0.06, 0.0370), (h + 0.06, 0.0380)], -0.45, 0.62, 'papier', 20))
    return o, c


def chair():
    c = coats(wood=True, cloth=True); hx, h, d = 0.22, 0.9, 0.46; W = 'chene.'
    o = []
    for x in (-hx, hx - 0.032):
        o.append(bevel(box((x + 0.016, 0.225, d - 0.018), (0.032, 0.45, 0.032), W + 'y'), 0.004))
        b = side([(0.018, 0), (0.046, 0), (0.052, 0.44), (0.012, h, 0.010), (-0.012, h - 0.004, 0.010), (0.020, 0.44)], x, x + 0.032, W + 'y', 3)
        o += [bevel(b, 0.004), bx(x + 0.006, x + 0.026, 0.20, 0.225, 0.04, d - 0.03, W + 'z', 0.004)]
    o += [bx(-hx + 0.02, hx - 0.02, 0.395, 0.445, 0.035, 0.052, W + 'x'), bx(-hx + 0.02, hx - 0.02, 0.395, 0.445, d - 0.032, d - 0.015, W + 'x'), bx(-hx + 0.02, hx - 0.02, 0.255, 0.28, 0.20, 0.22, W + 'x', 0.004), bx(-hx - 0.004, hx + 0.004, 0.442, 0.468, 0.03, d, W + 'z', 0.008, seg=2)]
    for y, z in ((0.60, 0.022), (0.72, 0.012), (0.85, 0.000)):
        s = bx(-hx + 0.02, hx - 0.02, y - 0.030, y + 0.030, z - 0.004, z + 0.014, W + 'x', 0); slice_z(s, -0.12, -0.06, 0, 0.06, 0.12, axis='x')
        bend(s, lambda x, yy, zz: (x, yy + (0.010 * (1 - (x / 0.2) ** 2) if yy > y else 0), zz - 0.018 * (1 - (x / 0.2) ** 2))); o.append(bevel(s, 0.004))
    o.append(cushion(-hx + 0.012, hx - 0.012, 0.462, 0.502, 0.052, d - 0.012, 'tissu.bleu', 0.019, 0.010, 4, crease=0.005))
    return o, c


def base_unit(w, h, d, two, holes=()):
    hx = w / 2
    o = [bx(-hx, hx, 0, 0.10, 0, d - 0.08, 'plastique', 0), bx(-hx, hx, 0.10, h - 0.038, 0, d - 0.03, 'teinte', 0.001)]
    if two: o += panel(-hx, 0, 0.11, h - 0.05, d - 0.03, 'teinte', 'bar', 1) + panel(0, hx, 0.11, h - 0.05, d - 0.03, 'teinte', 'bar', -1)
    else: o += panel(-hx, hx, h - 0.215, h - 0.05, d - 0.03, 'teinte', 'top') + panel(-hx, hx, 0.11, h - 0.22, d - 0.03, 'teinte', 'bar', 1)
    top_ = bx(-hx, hx, h - 0.038, h, 0, d + 0.006, 'chene.x', 0.006, seg=2)
    return o, top_


def counter():
    c = coats('laque.blanc', 'chene.y', 'laque.vert', wood=True); c['_1']['teinte'] = 'noyer.y'; h = 0.92
    o, t = base_unit(0.6, h, 0.62, False)
    o += [t, bx(-0.3, 0.3, 1.45, 2.05, 0, 0.32, 'teinte', 0.001), *panel(-0.3, 0.3, 1.45, 2.05, 0.32, 'teinte', None)]
    o.append(bar_handle(0.255, 1.57, 0.338, 0.14))
    # Grille-pain, planche, pots.
    tp = cushion(-0.19, 0.09, h + 0.012, h + 0.195, 0.10, 0.27, 'chrome', 0.030, 0.004, 3, crease=0); cut(tp, box((-0.05, h + 0.19, 0.155), (0.17, 0.05, 0.026), 'plastique'), box((-0.05, h + 0.19, 0.215), (0.17, 0.05, 0.026), 'plastique'))
    o += [tp, bx(-0.19, 0.09, h, h + 0.022, 0.10, 0.27, 'plastique', 0.006), bx(0.088, 0.106, h + 0.11, h + 0.125, 0.165, 0.205, 'plastique', 0.003), bx(-0.25, 0.02, h, h + 0.016, 0.34, 0.54, 'brut.x', 0.005, (0, 8, 0))]
    o += [bx(-0.16, 0.10, h + 0.016, h + 0.018, 0.425, 0.445, 'chrome', 0, (0, 20, 0)), bx(0.02, 0.13, h + 0.016, h + 0.030, 0.39, 0.412, 'plastique', 0.004, (0, 20, 0))]
    for i, (x, r, q) in enumerate(((0.165, 0.045, 0.16), (0.245, 0.036, 0.12))): o += [turn([(h, 0), (h, r - 0.003), (h + 0.003, r), (h + q, r), (h + q, 0)], x, 0.12, 'ceramique', 20), turn([(h + q, 0), (h + q, r + 0.002), (h + q + 0.014, r + 0.002), (h + q + 0.018, 0.010), (h + q + 0.032, 0.012), (h + q + 0.034, 0)], x, 0.12, 'chene.y', 20)]
    return o, c


def sink():
    c = coats('laque.blanc', 'chene.y', 'laque.vert', wood=True); c['_1']['teinte'] = 'noyer.y'; h = 0.92
    o, t = base_unit(0.9, h, 0.62, True)
    cut(t, box((-0.09, h, 0.31), (0.40, 0.2, 0.36), 'zinc'))
    rim = bx(-0.36, 0.40, h - 0.002, h + 0.006, 0.075, 0.545, 'chrome', 0.003); cut(rim, box((-0.09, h, 0.31), (0.38, 0.1, 0.34), 'chrome'))
    bowl = bx(-0.285, 0.105, h - 0.17, h + 0.002, 0.135, 0.485, 'chrome', 0.02, seg=2); cut(bowl, bevel(box((-0.09, h - 0.05, 0.31), (0.375, 0.22, 0.335), 'chrome'), 0.03, 3))
    o += [t, rim, bowl, turn([(h - 0.161, 0), (h - 0.161, 0.03), (h - 0.156, 0.03), (h - 0.156, 0.022), (h - 0.159, 0)], -0.09, 0.31, 'zinc', 16)]
    o += [bx(0.145 + i * 0.030, 0.153 + i * 0.030, h + 0.005, h + 0.0085, 0.14, 0.49, 'chrome', 0.001) for i in range(8)]
    o += [turn([(h, 0), (h, 0.026), (h + 0.012, 0.026), (h + 0.018, 0.016), (h + 0.05, 0.015), (h + 0.05, 0)], -0.09, 0.105, 'chrome', 18), tube([(-0.09, h + 0.04, 0.105), (-0.09, h + 0.22, 0.105), (-0.09, h + 0.262, 0.125), (-0.09, h + 0.280, 0.165), (-0.09, h + 0.270, 0.215), (-0.09, h + 0.235, 0.245), (-0.09, h + 0.205, 0.250)], 0.0095, 'chrome', 12), tube([(-0.065, h + 0.035, 0.105), (-0.035, h + 0.050, 0.112), (0.015, h + 0.075, 0.120)], [0.007, 0.006, 0.005], 'chrome', 8)]
    for i in range(4): o.append(turned_z([(0.17 + i * 0.045, 0), (0.17 + i * 0.045, 0.06), (0.180 + i * 0.045, 0.112), (0.184 + i * 0.045, 0.112), (0.176 + i * 0.045, 0.06), (0.176 + i * 0.045, 0)], 0.27, h + 0.118, 'ceramique', 26))
    o += [bx(-0.32, -0.30, h + 0.006, h + 0.15, 0.09, 0.145, 'laque.vert', 0.006), cyl((-0.31, h + 0.165, 0.117), 0.008, 0.04, 'y', 10, 'papier'), cushion(-0.34, -0.25, h + 0.006, h + 0.036, 0.44, 0.53, 'tissu.jaune', 0.008, 0.002, 1)]
    return o, c


def stove():
    c = coats('laque.rouge', 'zinc', 'laque.bleu'); hx, h, d = 0.3, 0.92, 0.62
    o = [bx(-hx, hx, 0.05, h - 0.02, 0, d - 0.03, 'email', 0.004), bx(-hx, hx, h - 0.022, h, 0, d, 'fonte', 0.005), bx(-hx + 0.02, hx - 0.02, 0, 0.05, 0.03, d - 0.07, 'plastique', 0)]
    dr = bx(-hx + 0.01, hx - 0.01, 0.20, 0.70, d - 0.03, d - 0.008, 'email', 0.005); cut(dr, box((0, 0.42, d - 0.008), (0.42, 0.30, 0.012), 'plastique'))
    o += [dr, bx(-0.208, 0.208, 0.272, 0.568, d - 0.020, d - 0.010, 'vitre', 0.002), bar_handle(0, 0.655, d - 0.008, 0.46, False, 'chrome', 0.008, 0.040), bx(-hx + 0.01, hx - 0.01, 0.065, 0.19, d - 0.03, d - 0.010, 'email', 0.005), bar_handle(0, 0.155, d - 0.010, 0.20, False, 'chrome', 0.006, 0.028), bx(-hx + 0.005, hx - 0.005, 0.715, 0.885, d - 0.03, d - 0.006, 'zinc', 0.004)]
    for i in range(5):
        k = turned_z([(d - 0.008, 0), (d - 0.008, 0.026), (d - 0.002, 0.026), (d, 0.020), (d + 0.020, 0.018), (d + 0.022, 0.016), (d + 0.022, 0)], -0.22 + i * 0.11, 0.80, 'plastique', 18)
        o += [k, bx(-0.2215 + i * 0.11, -0.2185 + i * 0.11, 0.80, 0.816, d + 0.021, d + 0.0228, 'papier', 0)]
    for i in range(4):
        x, z, r = (i % 2 - 0.5) * 0.28, 0.17 + i // 2 * 0.28, 0.052 if i == 1 else 0.040
        o += [turn([(h, 0), (h, r + 0.012), (h + 0.006, r + 0.010), (h + 0.010, r), (h + 0.018, r), (h + 0.020, r - 0.004), (h + 0.020, 0)], x, z, 'fonte', 20)]
        for a in range(4):
            g = bx(0.022, 0.115, h + 0.024, h + 0.034, -0.005, 0.005, 'fonte', 0.002); bend(g, lambda X, Y, Z, a=a, x=x, z=z: (x + X * math.cos(a * math.pi / 2) - Z * math.sin(a * math.pi / 2), Y, z + X * math.sin(a * math.pi / 2) + Z * math.cos(a * math.pi / 2)))
            o.append(g)
        for q in (-1, 1): o += [bx(x - 0.12, x + 0.12, h + 0.001, h + 0.034, z + q * 0.120 - 0.004, z + q * 0.120 + 0.004, 'fonte', 0.002)]
    y = h + 0.034
    o += [turn([(y, 0), (y, 0.092), (y + 0.006, 0.100), (y + 0.125, 0.100), (y + 0.130, 0.105), (y + 0.134, 0.103), (y + 0.150, 0.060), (y + 0.156, 0.012), (y + 0.170, 0.010), (y + 0.175, 0.018), (y + 0.186, 0.016), (y + 0.188, 0)], -0.14, 0.45, 'teinte', 28)]
    for s in (-1, 1): o.append(tube([(-0.14 + s * 0.098, y + 0.095, 0.42), (-0.14 + s * 0.128, y + 0.100, 0.425), (-0.14 + s * 0.128, y + 0.100, 0.475), (-0.14 + s * 0.098, y + 0.095, 0.48)], 0.006, 'plastique', 8))
    hd = front([(-hx, 1.50), (hx, 1.50), (hx, 1.545), (0.15, 1.66), (-0.15, 1.66), (-hx, 1.545)], 0, 0.46, 'zinc')
    bend(hd, lambda x, yy, z: (x, yy, z if yy < 1.6 else z * 0.56)); cut(hd, box((0, 1.50, 0.23), (0.54, 0.03, 0.40), 'plastique'))
    o += [bevel(hd, 0.003), bx(-0.13, 0.13, 1.655, 2.30, 0, 0.24, 'zinc', 0.004), *[bx(-0.06 + i * 0.03, -0.04 + i * 0.03, 1.515, 1.53, 0.459, 0.4625, 'plastique', 0.001) for i in range(5)]]
    return o, c


def fridge():
    c = coats('laque.blanc', 'zinc', 'laque.vert'); hx, h, d = 0.31, 1.8, 0.64
    o = [bx(-hx, hx, 0.05, h, 0, d - 0.065, 'teinte', 0.014, seg=2), bx(-hx + 0.02, hx - 0.02, 0, 0.05, 0.03, d - 0.10, 'plastique', 0), bx(-hx + 0.006, hx - 0.006, 0.07, h - 0.01, d - 0.066, d - 0.052, 'caoutchouc', 0)]
    for y0, y1 in ((0.075, 1.185), (1.20, h - 0.004)): o.append(bx(-hx, hx, y0, y1, d - 0.053, d, 'teinte', 0.014, seg=3))
    for y, l in ((0.95, 0.34), (1.38, 0.22)): o.append(bar_handle(-hx + 0.055, y, d, l, True, 'chrome', 0.009, 0.042))
    o += [bx(0.02, 0.16, 0.90, 1.08, d, d + 0.0012, 'papier', 0, (0, 0, 4)), bx(0.085, 0.10, 1.065, 1.08, d + 0.001, d + 0.007, 'laque.rouge', 0.002), bx(-0.06, 0.02, 1.52, 1.60, d, d + 0.0012, 'laque.jaune', 0, (0, 0, -6)), bx(-0.03, -0.012, 1.585, 1.60, d + 0.001, d + 0.007, 'laque.bleu', 0.002), bx(0.12, 0.24, 1.70, 1.725, d, d + 0.003, 'chrome', 0.001),
          bx(-0.02, 0.10, 0.62, 0.78, d, d + 0.0012, 'papier', 0, (0, 0, -3))]
    for y in (0.066, 1.192, h - 0.002): o.append(bx(hx - 0.07, hx - 0.01, y - 0.006, y + 0.008, d - 0.06, d - 0.01, 'zinc', 0.002))
    o += carton(-0.24, 0.10, h, h + 0.16, 0.10, 0.40, -6)
    return o, c


def bath():
    c = coats(cloth=True); hx, h, d = 0.8, 0.58, 0.72
    tub = bx(-hx, hx, 0.0, h, 0, d, 'ceramique', 0.016, seg=3)
    hole = cushion(-hx + 0.085, hx - 0.085, 0.13, h + 0.25, 0.075, d - 0.075, 'ceramique', 0.14, 0, 1, crease=0)
    bend(hole, lambda x, y, z: (x * (0.86 + 0.14 * min(1, y / h)), y, d / 2 + (z - d / 2) * (0.84 + 0.16 * min(1, y / h))))
    cut(tub, hole)
    ap = bx(-hx + 0.03, hx - 0.03, 0.06, h - 0.09, d - 0.002, d + 0.006, 'ceramique', 0.004)
    o = [tub, ap, turn([(0.131, 0), (0.131, 0.030), (0.137, 0.030), (0.139, 0.012), (0.139, 0)], -hx + 0.26, d / 2, 'chrome', 18), turned_z([(0.055, 0), (0.055, 0.02), (0.06, 0.02), (0.06, 0)], 0, 0, 'chrome', 6)]
    o.pop()
    x = -hx + 0.17
    o += [bx(x - 0.09, x + 0.09, h + 0.045, h + 0.075, 0.020, 0.055, 'chrome', 0.010, seg=2), tube([(x, h + 0.055, 0.045), (x, h + 0.060, 0.12), (x, h + 0.045, 0.165), (x, h + 0.015, 0.175)], 0.013, 'chrome', 12)]
    for s in (-1, 1): o += [cyl((x + s * 0.075, h + 0.02, 0.037), 0.010, 0.05, 'y', 12, 'chrome'), lathe([(0, 0), (0, 0.020), (0.022, 0.022), (0.026, 0.016), (0.026, 0)], (x + s * 0.09, h + 0.06, 0.037), 'x', 12, 'chrome', rot=(0, 90 * s, 0))]
    o += [tube([(x, h + 0.07, 0.03), (x, 1.92, 0.03), (x, 1.99, 0.07), (x, 1.985, 0.22)], 0.009, 'chrome', 10), turn([(1.945, 0), (1.945, 0.085), (1.952, 0.088), (1.962, 0.055), (1.985, 0.012), (1.985, 0)], x, 0.22, 'chrome', 24)]
    o.append(cyl((0, 1.99, d - 0.01), 0.011, 1.62, 'x', 12, 'chrome'))
    # Rideau : plis réguliers, ourlets, anneaux.
    n = 34; x0, x1 = -hx + 0.02, -hx + 0.60; v, f = [], []
    for j, y in enumerate((0.30, 0.8, 1.4, 1.95)):
        for i in range(n + 1):
            t = i / n; a = t * math.pi * 2 * 6.5
            v.append((x0 + (x1 - x0) * t + 0.006 * math.sin(a * 0.5 + j), y, d - 0.010 + math.sin(a) * (0.030 - 0.005 * j) + 0.006 * math.sin(j * 2.1 + t * 5)))
    for j in range(3):
        for i in range(n): f.append((j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i))
    cu = atelier._obj('rideau', v, f, 'tissu.bleu'); m = cu.modifiers.new('e', 'SOLIDIFY'); m.thickness = 0.003; o.append(apply(cu))
    for i in range(7): o.append(turn([], 0, 0, 'chrome') if False else lathe([(-0.003, 0.012), (-0.003, 0.017), (0.003, 0.017), (0.003, 0.012), (-0.003, 0.012)], (x0 + 0.02 + i * 0.09, 1.985, d - 0.01), 'x', 12, 'chrome'))
    o += [cushion(0.40, 0.52, h, h + 0.035, 0.012, 0.062, 'papier', 0.014, 0.002, 1), turn([(h, 0), (h, 0.026), (h + 0.14, 0.026), (h + 0.15, 0.012), (h + 0.175, 0.012), (h + 0.175, 0)], 0.62, 0.037, 'laque.bleu', 14)]
    return o, c


def basin():
    c = coats(wood=True); hx, d = 0.28, 0.44
    o = [turn([(0, 0), (0, 0.105), (0.03, 0.10), (0.10, 0.072), (0.45, 0.066), (0.66, 0.092), (0.71, 0.12), (0.71, 0)], 0, 0.15, 'ceramique', 24)]
    b = cushion(-hx, hx, 0.67, 0.845, 0, d, 'ceramique', 0.06, 0.0, 3, crease=0)
    bend(b, lambda x, y, z: (x * (0.72 + 0.28 * min(1, max(0, (y - 0.67) / 0.12))), y, z * (0.80 + 0.20 * min(1, max(0, (y - 0.67) / 0.12)))))
    h_ = ball((0, 0, 0), 1, 'ceramique', 24); bend(h_, lambda x, y, z: (x * 0.195, 0.862 + y * 0.125, 0.26 + z * 0.142)); cut(b, h_)
    o += [b, turn([(0.739, 0), (0.739, 0.018), (0.744, 0.018), (0.744, 0)], 0, 0.26, 'chrome', 14), turn([(0.83, 0), (0.83, 0.022), (0.852, 0.020), (0.90, 0.016), (0.93, 0.016), (0.935, 0)], 0, 0.065, 'chrome', 16), tube([(0, 0.895, 0.07), (0, 0.915, 0.12), (0, 0.905, 0.175), (0, 0.888, 0.182)], 0.0095, 'chrome', 10), tube([(0, 0.93, 0.065), (0, 0.955, 0.075), (0, 0.968, 0.115)], [0.009, 0.007, 0.005], 'chrome', 8)]
    fr = bx(-0.30, 0.30, 1.20, 1.86, 0, 0.022, 'chene.y', 0.004); cut(fr, box((0, 1.53, 0.022), (0.53, 0.59, 0.014), 'chene.y'))
    o += [fr, bx(-0.265, 0.265, 1.235, 1.825, 0.008, 0.016, 'miroir', 0), bx(-0.22, 0.22, 1.915, 1.935, 0, 0.05, 'chrome', 0.004), cyl((0, 1.925, 0.07), 0.028, 0.38, 'x', 18, 'papier'), bx(-0.24, 0.24, 1.10, 1.112, 0, 0.11, 'vitre', 0.002)]
    o += [turn([(1.112, 0), (1.112, 0.032), (1.20, 0.035), (1.20, 0.032), (1.125, 0.029), (1.125, 0)], -0.15, 0.06, 'ceramique', 16), bx(-0.155, -0.147, 1.13, 1.29, 0.055, 0.063, 'laque.rouge', 0.002, (0, 0, 10)), bx(-0.150, -0.142, 1.13, 1.28, 0.070, 0.078, 'laque.bleu', 0.002, (8, 0, -9)), turn([(1.112, 0), (1.112, 0.022), (1.22, 0.022), (1.228, 0.010), (1.25, 0.010), (1.25, 0)], 0.12, 0.055, 'laque.vert', 14)]
    o += [cushion(0.155, 0.225, 0.846, 0.872, 0.08, 0.13, 'papier', 0.012, 0.002, 1), tube([(-0.03, 0.55, 0.05), (-0.03, 0.30, 0.03), (-0.03, 0.25, 0.0)], 0.008, 'chrome', 8)]
    return o, c


def toilet():
    c = coats('laque.blanc', 'chene.z', 'laque.noir'); h, d = 0.78, 0.66
    o = [cushion(-0.19, 0.19, 0.38, h - 0.03, 0, 0.175, 'ceramique', 0.028, 0.004, 2, crease=0), bx(-0.196, 0.196, h - 0.035, h, -0.0, 0.183, 'ceramique', 0.010, seg=2), turn([(h - 0.002, 0), (h - 0.002, 0.024), (h + 0.005, 0.024), (h + 0.005, 0.021), (h + 0.002, 0.020), (h + 0.002, 0)], 0, 0.09, 'chrome', 20)]
    body = lathe([(0, 0), (0, 0.118), (0.02, 0.122), (0.06, 0.112), (0.16, 0.105), (0.24, 0.135), (0.33, 0.180), (0.385, 0.190), (0.400, 0.186), (0.400, 0.140), (0.36, 0.125), (0.25, 0.070), (0.22, 0)], (0, 0, 0), 'y', 28, 'ceramique')
    bend(body, lambda x, y, z: (x, y, 0.40 + z * (1.32 if z > 0 else 1.25) - (0.05 * (1 - min(1, y / 0.3)))))
    o += [body, bx(-0.10, 0.10, 0.10, 0.40, 0.04, 0.26, 'ceramique', 0.03, seg=2)]
    def oval(y0, y1, r0, r1, m):
        l = lathe([(y0, r1), (y0, r0), (y1 - 0.004, r0), (y1, r0 - 0.006), (y1, r1), (y0, r1)] if r1 else [(y0, 0), (y0, r0), (y1 - 0.006, r0), (y1, r0 - 0.012), (y1 + 0.004, r0 * 0.5), (y1 + 0.005, 0)], (0, 0, 0), 'y', 28, m)
        return bend(l, lambda x, y, z: (x, y, 0.40 + z * (1.32 if z > 0 else 1.12)))
    o += [oval(0.402, 0.418, 0.188, 0.125, 'teinte'), oval(0.419, 0.434, 0.190, 0, 'teinte')]
    for s in (-1, 1): o.append(cyl((s * 0.07, 0.425, 0.195), 0.012, 0.035, 'x', 12, 'chrome'))
    o += [turned_z([(0.03, 0.022), (0.03, 0.055), (0.125, 0.055), (0.125, 0.022), (0.03, 0.022)], 0.32, 0.70, 'papier', 24), tube([(0.32, 0.70, 0.0), (0.32, 0.70, 0.14)], 0.006, 'chrome', 8), turned_z([(0, 0), (0, 0.022), (0.006, 0.022), (0.006, 0)], 0.32, 0.70, 'chrome', 14), bx(0.266, 0.268, 0.60, 0.70, 0.032, 0.123, 'papier', 0)]
    o += [tube([(-0.15, 0.42, 0.06), (-0.22, 0.36, 0.04), (-0.23, 0.22, 0.02), (-0.23, 0.18, 0.0)], 0.006, 'chrome', 8), turn([(0, 0), (0, 0.045), (0.09, 0.042), (0.11, 0.030), (0.11, 0)], 0.27, 0.13, 'ceramique', 16), cyl((0.27, 0.24, 0.13), 0.008, 0.28, 'y', 10, 'ceramique')]
    return o, c


def washer():
    c = coats(cloth=True); hx, h, d = 0.3, 0.86, 0.58
    o = [bx(-hx, hx, 0.02, h, 0, d - 0.02, 'email', 0.012, seg=2), bx(-hx + 0.004, hx - 0.004, 0.70, h - 0.02, d - 0.021, d - 0.008, 'email', 0.006, seg=2)]
    for x in (-0.24, 0.24):
        for z in (0.06, d - 0.10): o.append(cyl((x, 0.012, z), 0.02, 0.024, 'y', 12, 'caoutchouc'))
    o += [turned_z([(d - 0.022, 0.150), (d - 0.022, 0.215), (d - 0.004, 0.212), (d + 0.012, 0.192), (d + 0.014, 0.165), (d + 0.004, 0.150), (d - 0.022, 0.150)], 0, 0.40, 'chrome', 40), turned_z([(d - 0.018, 0), (d - 0.018, 0.153), (d + 0.004, 0.152), (d - 0.004, 0.120), (d - 0.010, 0.06), (d - 0.012, 0)], 0, 0.40, 'vitre', 32), bx(0.185, 0.215, 0.36, 0.44, d + 0.004, d + 0.016, 'plastique', 0.004)]
    o += [turned_z([(d - 0.010, 0), (d - 0.010, 0.034), (d + 0.012, 0.030), (d + 0.014, 0.026), (d + 0.014, 0)], -0.06, 0.77, 'chrome', 24), bx(0.03, 0.17, 0.745, 0.80, d - 0.010, d - 0.0065, 'ecran', 0.001), bx(-0.28, -0.115, 0.725, 0.815, d - 0.010, d - 0.004, 'email', 0.004), bx(0.02, 0.09, 0.06, 0.12, d - 0.021, d - 0.016, 'email', 0.003)]
    o += [turned_z([(d - 0.010, 0), (d - 0.010, 0.008), (d - 0.004, 0.007), (d - 0.004, 0)], 0.195 + i * 0.026, 0.772, 'plastique', 10) for i in range(3)]
    o += [cushion(-0.22, 0.18, h, h + 0.07, 0.10, 0.44, 'tissu.bleu', 0.034, 0.01, 5, rot=(0, 9, 0), crease=0.018), cushion(-0.19, 0.14, h + 0.06, h + 0.12, 0.13, 0.40, 'tissu.draps', 0.028, 0.01, 5, rot=(0, 2, 0), crease=0.016, seed=3), turn([(h, 0), (h, 0.045), (h + 0.18, 0.045), (h + 0.21, 0.022), (h + 0.24, 0.022), (h + 0.24, 0)], 0.235, 0.14, 'laque.bleu', 16)]
    return o, c


def plant():
    c = coats('terrecuite', 'ceramique', 'laque.bleu'); c['_2']['feuille'] = 'seche'
    z = 0.3
    o = [turn([(0, 0), (0, 0.095), (0.004, 0.100), (0.255, 0.132), (0.260, 0.145), (0.310, 0.150), (0.318, 0.146), (0.318, 0.130), (0.290, 0.126), (0.290, 0)], 0, z, 'teinte', 28), turn([(0.289, 0), (0.289, 0.126), (0.298, 0.10), (0.302, 0)], 0, z, 'terre', 18), turn([(0, 0), (0, 0.15), (0.022, 0.165), (0.022, 0.158), (0.008, 0.14), (0.008, 0)], 0, z, 'teinte', 24)]
    rng = random.Random(3)
    for i in range(17):
        a, l = i * 137.5, 14 + i * 3.6
        n = 0.78 - i * 0.026
        o.append(leaf((math.sin(R(a)) * 0.03, 0.29, z + math.cos(R(a)) * 0.03), a, l * 0.55, n, 0.085 - i * 0.001, 'feuille', 0.40 + rng.random() * 0.30, 6))
    for i in range(3): o.append(tube([(0, 0.29, z), (0.02 * i - 0.02, 0.42, z + 0.02 * (1 - i))], 0.008, 'feuille', 6))
    return o, c


# ---------- Bureaux, boutiques, ateliers ----------

def desk():
    c = coats('laque.rouge', 'ceramique', 'laque.bleu', wood=True); hx, h, d = 0.7, 0.75, 0.70
    o = [bx(-hx, hx, h - 0.03, h, 0, d, 'chene.x', 0.004, seg=2)]
    for z in (0.05, d - 0.09): o.append(bx(-hx + 0.03, -hx + 0.07, 0, h - 0.03, z, z + 0.04, 'zinc', 0.003))
    o += [bx(-hx + 0.03, -hx + 0.07, h - 0.075, h - 0.03, 0.05, d - 0.05, 'zinc', 0.003), bx(-hx + 0.05, hx - 0.42, 0.30, h - 0.03, 0.05, 0.065, 'chene.x', 0.002), bx(hx - 0.42, hx - 0.02, 0.03, h - 0.03, 0.02, d - 0.04, 'chene.y', 0.002), bx(hx - 0.40, hx - 0.04, 0, 0.03, 0.05, d - 0.08, 'plastique', 0)]
    for i in range(3): o += panel(hx - 0.42, hx - 0.02, 0.05 + i * 0.215, 0.255 + i * 0.215, d - 0.04, 'chene.x', 'top', molded=False)
    fr = bx(-0.365, 0.205, h + 0.095, h + 0.445, 0.155, 0.185, 'plastique', 0.004); cut(fr, box((-0.08, h + 0.273, 0.186), (0.553, 0.316, 0.006), 'plastique'))
    o += [fr, bx(-0.3565, 0.1965, h + 0.115, h + 0.431, 0.178, 0.1842, 'ecran', 0), bx(-0.105, -0.055, h + 0.01, h + 0.20, 0.13, 0.156, 'plastique', 0.005), turn([(h, 0), (h, 0.10), (h + 0.008, 0.10), (h + 0.012, 0.09), (h + 0.012, 0)], -0.08, 0.17, 'plastique', 28)]
    kb = bx(-0.30, 0.12, h, h + 0.014, 0.40, 0.535, 'plastique', 0.003); o.append(kb)
    for r in range(5):
        for k in range(15): o.append(box((-0.281 + k * 0.0275, h + 0.0165, 0.418 + r * 0.0245), (0.0225, 0.006, 0.0195), 'laque.noir'))
    o += [cushion(0.165, 0.225, h, h + 0.034, 0.43, 0.54, 'plastique', 0.016, 0.004, 1, crease=0), *[bx(0.31 + i * 0.002, 0.515 + i * 0.002, h + i * 0.006, h + 0.0055 + i * 0.006, 0.29, 0.585, 'papier', 0.0006, (0, -9 + i * 3, 0)) for i in range(5)], bx(0.36, 0.50, h + 0.031, h + 0.039, 0.42, 0.428, 'laque.bleu', 0.002, (0, 30, 0))]
    o += [turn([(h, 0), (h, 0.036), (h + 0.095, 0.040), (h + 0.095, 0.036), (h + 0.07, 0.035), (h + 0.07, 0)], 0.57, 0.17, 'teinte', 20), turn([(h, 0), (h, 0.035), (h + 0.10, 0.035), (h + 0.10, 0.032), (h + 0.01, 0.032), (h + 0.01, 0)], 0.36, 0.13, 'zinc', 16)]
    for i in range(4): o.append(rotate(cyl((0.36, h + 0.10, 0.13), 0.004, 0.17, 'y', 6, ['laque.jaune', 'laque.rouge', 'laque.bleu', 'laque.noir'][i]), (0.36, h + 0.02, 0.13), (10 * math.cos(i * 1.6), 0, 10 * math.sin(i * 1.6))))
    o.append(tube([(0.0, h + 0.02, 0.15), (-0.03, h + 0.01, 0.06), (0.05, h - 0.01, 0.01), (0.06, 0.40, 0.02), (0.02, 0.05, 0.02)], 0.004, 'caoutchouc', 6))
    return o, c


def office_chair():
    c = coats(cloth=True); z = 0.28; h = 0.98
    o = [turn([(0.055, 0), (0.055, 0.045), (0.10, 0.034), (0.115, 0.030), (0.24, 0.028), (0.24, 0.017), (0.42, 0.017), (0.42, 0)], 0, z, 'plastique', 18)]
    for i in range(5):
        a = R(i * 72 + 10); s, k = math.sin(a), math.cos(a)
        arm = tube([(0, 0.088, 0), (0, 0.083, 0.12), (0, 0.062, 0.235)], [0.021, 0.018, 0.013], 'plastique', 8)
        parts = [arm, cyl((0, 0.050, 0.235), 0.008, 0.03, 'y', 8, 'zinc')] + [lathe([(q - 0.009, 0), (q - 0.009, 0.020), (q - 0.006, 0.025), (q + 0.006, 0.025), (q + 0.009, 0.020), (q + 0.009, 0)], (0, 0.025, 0.225), 'x', 14, 'caoutchouc') for q in (-0.013, 0.013)]
        for p in parts: o.append(bend(p, lambda X, Y, Z: (X * k + Z * s, Y, z - X * s + Z * k)))
    o += [bx(-0.09, 0.09, 0.41, 0.435, 0.18, 0.40, 'zinc', 0.004), cushion(-0.245, 0.245, 0.43, 0.515, 0.055, 0.535, 'tissu.bleu', 0.040, 0.016, 6, crease=0.006), cushion(-0.235, 0.235, 0.415, 0.450, 0.065, 0.525, 'plastique', 0.017, 0, 2, crease=0), tube([(0, 0.42, 0.18), (0, 0.42, 0.06), (0, 0.46, 0.018), (0, 0.62, 0.012), (0, 0.78, 0.018)], 0.016, 'plastique', 10)]
    bk = cushion(-0.215, 0.215, 0.58, h + 0.005, 0.03, 0.105, 'tissu.bleu', 0.035, 0.014, 6, crease=0.005, rot=(-5, 0, 0)); bend(bk, lambda x, y, zz: (x, y, zz + 0.9 * x * x)); o.append(bk)
    sh = cushion(-0.205, 0.205, 0.59, h - 0.005, 0.016, 0.055, 'plastique', 0.018, 0, 3, crease=0, rot=(-5, 0, 0)); bend(sh, lambda x, y, zz: (x, y, zz + 0.9 * x * x)); o.append(sh)
    for s in (-1, 1): o += [tube([(s * 0.13, 0.43, 0.29), (s * 0.255, 0.44, 0.29), (s * 0.268, 0.48, 0.285), (s * 0.268, 0.66, 0.27)], 0.012, 'plastique', 8), cushion(s * 0.268 - 0.034, s * 0.268 + 0.034, 0.655, 0.690, 0.15, 0.41, 'plastique', 0.016, 0.003, 2, crease=0)]
    o.append(tube([(0.09, 0.43, 0.24), (0.20, 0.425, 0.24), (0.245, 0.42, 0.24)], [0.004, 0.004, 0.009], 'plastique', 8))
    return o, c


def filing_cabinet():
    c = coats('zinc', 'peint.vert', 'peint.gris'); hx, h, d = 0.24, 1.32, 0.60
    o = [bx(-hx, hx, 0.02, h, 0, d - 0.02, 'teinte', 0.006, seg=2), bx(-hx + 0.02, hx - 0.02, 0, 0.022, 0.03, d - 0.06, 'plastique', 0)]
    for i in range(4):
        y0, y1 = 0.045 + i * 0.317, 0.355 + i * 0.317
        o += [bx(-hx + 0.012, hx - 0.012, y0, y1, d - 0.02, d, 'teinte', 0.006, seg=2), bx(-0.065, 0.065, y1 - 0.072, y1 - 0.032, d - 0.001, d + 0.004, 'chrome', 0.002), bx(-0.057, 0.057, y1 - 0.068, y1 - 0.036, d + 0.003, d + 0.0048, 'papier', 0), bar_handle(0, y0 + 0.165, d, 0.13, False, 'chrome', 0.006, 0.030)]
    o += [turned_z([(d, 0), (d, 0.010), (d + 0.005, 0.009), (d + 0.005, 0)], hx - 0.05, h - 0.055, 'chrome', 12), *carton(-0.20, 0.16, h, h + 0.24, 0.08, 0.44, 7)]
    return o, c


def goods(x0, x1, y, front_, deep, rng, tall=(0.12, 0.27)):
    out, x = [], x0
    tones = ['laque.rouge', 'laque.jaune', 'laque.bleu', 'carton', 'laque.vert', 'ceramique', 'laque.creme']
    while x < x1 - 0.10:
        w, m, t = rng.uniform(0.07, 0.13), rng.choice(tones), rng.uniform(*tall)
        n = min(rng.randint(1, 4), int((x1 - x) / w))
        if rng.random() < 0.22: x += w; continue
        kind = rng.random()
        for i in range(n):
            for row in range(2 if deep > 0.3 else 1):
                cx, z1 = x + w * (i + 0.5), front_ - 0.03 - row * w * 1.05
                if kind < 0.40:
                    r = w * 0.46; tt = min(t, 0.17)
                    out += [turn([(y, 0), (y, r - 0.002), (y + 0.003, r), (y + tt - 0.003, r), (y + tt, r - 0.002), (y + tt, r - 0.006), (y + tt - 0.003, r - 0.007), (y + tt - 0.003, 0)], cx, z1 - r, 'zinc', 14), turn([(y + 0.012, 0.0), (y + 0.012, r + 0.0006), (y + tt - 0.012, r + 0.0006), (y + tt - 0.012, 0)], cx, z1 - r, m, 14)]
                elif kind < 0.62:
                    r = w * 0.36
                    out += [turn([(y, 0), (y, r), (y + t * 0.62, r), (y + t * 0.80, r * 0.42), (y + t * 0.92, r * 0.38), (y + t * 0.92, r * 0.46), (y + t, r * 0.46), (y + t, 0)], cx, z1 - r, m, 12), turn([(y + t * 0.16, 0), (y + t * 0.16, r + 0.0006), (y + t * 0.50, r + 0.0006), (y + t * 0.50, 0)], cx, z1 - r, 'papier', 12)]
                else:
                    out += [bx(cx - w * 0.47, cx + w * 0.47, y, y + t, z1 - w * 0.95, z1, m, 0.0015)]
                    if row == 0: out.append(bx(cx - w * 0.36, cx + w * 0.36, y + t * 0.46, y + t * 0.80, z1 - 0.001, z1 + 0.0006, 'papier', 0))
        x += w * n + 0.012
    return out


def rack():
    c = coats('laque.rouge', 'laque.bleu', 'laque.vert'); hx, h, d = 0.65, 1.55, 0.5; rng = random.Random(11)
    o = [bx(-hx, hx, 0, 0.12, 0, d, 'laque.blanc', 0.003), bx(-hx + 0.02, hx - 0.02, 0.10, h, 0.006, 0.016, 'laque.blanc', 0)]
    for x in (-hx, hx - 0.03):
        p = bx(x, x + 0.03, 0, h, 0, 0.055, 'zinc', 0.002); o.append(p)
        o += [box((x + 0.015, 0.20 + i * 0.05, 0.0552), (0.006, 0.022, 0.001), 'plastique') for i in range(26)]
    for r in range(4):
        y, dp = 0.12 + r * 0.36, d if r == 0 else 0.40
        o += [bx(-hx, hx, y, y + 0.018, 0.01, dp, 'laque.blanc', 0.002), bx(-hx, hx, y - 0.018, y + 0.024, dp - 0.001, dp + 0.008, 'teinte', 0.002)]
        for i in range(4): o.append(bx(-0.50 + i * 0.30, -0.43 + i * 0.30, y - 0.014, y + 0.020, dp + 0.007, dp + 0.0095, 'papier', 0))
        for s in (-1, 1):
            if r: o.append(bevel(side([(0.05, y), (dp - 0.02, y), (0.05, y - 0.09)], s * (hx - 0.016) - 0.0015, s * (hx - 0.016) + 0.0015, 'zinc'), 0.0006))
        sold = goods(-hx + 0.05, hx - 0.05, y + 0.018, dp, dp - 0.05, rng)
        for q in sold: q['objet'] = 1
        o += sold
    return o, c


def till():
    c = coats('laque.rouge', 'laque.bleu', 'laque.vert', wood=True); hx, h, d = 0.8, 0.98, 0.6
    o = [bx(-hx, hx, 0.08, h - 0.04, 0.04, d - 0.04, 'chene.y'), bx(-hx + 0.02, hx - 0.02, 0, 0.08, 0.06, d - 0.07, 'plastique', 0), bx(-hx - 0.02, hx + 0.02, h - 0.04, h, 0, d + 0.01, 'laque.creme', 0.006, seg=2), bx(-hx - 0.002, hx + 0.002, 0.50, 0.62, d - 0.041, d - 0.030, 'teinte', 0.003), bx(-hx - 0.002, hx + 0.002, 0.08, 0.10, d - 0.041, d - 0.030, 'zinc', 0.002)]
    o += [bx(-0.80 + i * 0.32 - 0.003, -0.80 + i * 0.32 + 0.003, 0.10, h - 0.04, d - 0.042, d - 0.036, 'chene.y', 0) for i in range(1, 5)]
    b = side([(0.10, h), (0.46, h), (0.46, h + 0.05, 0.008), (0.30, h + 0.115, 0.02), (0.10, h + 0.115, 0.01)], 0.25, 0.62, 'plastique', 3); o.append(bevel(b, 0.004))
    for r in range(4):
        for k in range(6): o.append(bx(0.285 + k * 0.036, 0.315 + k * 0.036, h + 0.066 + (3 - r) * 0.0128, h + 0.076 + (3 - r) * 0.0128, 0.335 + r * 0.027 - 0.0, 0.357 + r * 0.027, 'laque.creme' if k < 4 else 'laque.rouge' if r == 0 else 'laque.vert', 0.002, (22, 0, 0)) if False else rotate(box((0.300 + k * 0.036, h + 0.098 - r * 0.0112, 0.335 + r * 0.027), (0.028, 0.012, 0.021), 'laque.creme' if k < 4 else 'laque.rouge'), (0.3 + k * 0.036, h + 0.098 - r * 0.0112, 0.335 + r * 0.027), (22, 0, 0)))
    o += [bx(0.29, 0.58, h + 0.15, h + 0.35, 0.16, 0.185, 'plastique', 0.005, (-14, 0, 0)), bx(0.302, 0.568, h + 0.162, h + 0.338, 0.1840, 0.1862, 'ecran', 0, (-14, 0, 0)), cyl((0.435, h + 0.14, 0.165), 0.014, 0.10, 'y', 12, 'plastique')]
    o += [bx(-0.50, -0.20, h, h + 0.018, 0.16, 0.44, 'plastique', 0.004), bx(-0.03, 0.12, h, h + 0.025, 0.30, 0.42, 'plastique', 0.006), bx(-0.02, 0.05, h + 0.025, h + 0.027, 0.315, 0.38, 'ecran', 0)]
    tray = bx(-0.49, -0.21, h + 0.018, h + 0.16, 0.18, 0.42, 'laque.jaune', 0.004); cut(tray, box((-0.35, h + 0.12, 0.30), (0.262, 0.16, 0.222), 'laque.jaune')); o.append(tray)
    rng = random.Random(2)
    for i in range(12): o.append(bx(-0.46 + (i % 4) * 0.062, -0.41 + (i % 4) * 0.062, h + 0.05 + (i // 4) * 0.02, h + 0.145 + (i // 4) * 0.012, 0.215 + (i // 4) * 0.062, 0.235 + (i // 4) * 0.062, rng.choice(['laque.rouge', 'laque.bleu', 'laque.vert', 'laque.creme']), 0.002, (rng.uniform(-10, 10), 0, rng.uniform(-6, 6))))
    return o, c


def workbench():
    c = {'_1': {'laque.rouge': 'laque.bleu'}, '_2': {'laque.rouge': 'laque.vert'}}; hx, h, d = 1.0, 0.92, 0.72
    o = [bx(-hx, hx, h - 0.065, h, i * d / 4 + 0.001, (i + 1) * d / 4 - 0.001, 'brut.x', 0.004) for i in range(4)]
    for x in (-hx + 0.05, hx - 0.14):
        for z in (0.04, d - 0.13): o.append(bx(x, x + 0.09, 0, h - 0.065, z, z + 0.09, 'brut.y', 0.005))
    o += [bx(-hx + 0.05, hx - 0.05, h - 0.16, h - 0.065, 0.05, 0.08, 'brut.x'), bx(-hx + 0.05, hx - 0.05, h - 0.16, h - 0.065, d - 0.08, d - 0.05, 'brut.x'), *[bx(-hx + 0.08, hx - 0.08, 0.20, 0.222, 0.06 + i * 0.152, 0.20 + i * 0.152, 'brut.x', 0.003) for i in range(4)]]
    for x in (-hx + 0.095, hx - 0.095): o += [screw((x, 0.80, d - 0.04), 0.012, 'z', 1, h=0.006), screw((x, h - 0.11, d - 0.05), 0.010, 'z', 1, h=0.005)]
    # Étau
    o += [bx(-0.90, -0.70, h, h + 0.03, 0.40, 0.60, 'peint.vert', 0.006), bx(-0.88, -0.72, h + 0.03, h + 0.15, 0.44, 0.52, 'peint.vert', 0.012, seg=2), bx(-0.885, -0.715, h + 0.10, h + 0.17, 0.515, 0.530, 'zinc', 0.003), bx(-0.88, -0.72, h + 0.05, h + 0.16, 0.565, 0.62, 'peint.vert', 0.012, seg=2), bx(-0.885, -0.715, h + 0.10, h + 0.17, 0.552, 0.567, 'zinc', 0.003), cyl((-0.80, h + 0.075, 0.62), 0.014, 0.16, 'z', 14, 'zinc'), cyl((-0.80, h + 0.075, 0.70), 0.007, 0.22, 'x', 10, 'chrome')]
    for s in (-1, 1): o.append(ball((-0.80 + s * 0.11, h + 0.075, 0.70), 0.012, 'chrome', 10))
    # Caisse à outils, marteau, vis, bidon
    tb = front([(-0.20, h, 0.004), (0.28, h, 0.004), (0.28, h + 0.13, 0.004), (0.20, h + 0.19, 0.01), (-0.12, h + 0.19, 0.01), (-0.20, h + 0.13, 0.004)], 0.17, 0.41, 'laque.rouge', 2); o += [bevel(tb, 0.003), bx(-0.202, 0.282, h + 0.120, h + 0.128, 0.168, 0.412, 'plastique', 0.001), tube([(-0.06, h + 0.185, 0.29), (-0.06, h + 0.225, 0.29), (-0.04, h + 0.238, 0.29), (0.12, h + 0.238, 0.29), (0.14, h + 0.225, 0.29), (0.14, h + 0.185, 0.29)], 0.008, 'chrome', 8), bx(-0.11, -0.08, h + 0.10, h + 0.15, 0.41, 0.417, 'chrome', 0.002), bx(0.16, 0.19, h + 0.10, h + 0.15, 0.41, 0.417, 'chrome', 0.002)]
    o += [rotate(cyl((0.50, h + 0.013, 0.48), 0.012, 0.28, 'x', 10, 'chene.x'), (0.5, h, 0.48), (0, 25, 0)), rotate(bx(0.355, 0.385, h, h + 0.028, 0.43, 0.54, 'zinc', 0.005), (0.5, h, 0.48), (0, 25, 0)), turn([(h, 0), (h, 0.045), (h + 0.09, 0.045), (h + 0.09, 0.042), (h + 0.03, 0.042), (h + 0.03, 0)], 0.78, 0.22, 'zinc', 18), turn([(h, 0), (h, 0.052), (h + 0.15, 0.052), (h + 0.17, 0.02), (h + 0.20, 0.018), (h + 0.20, 0)], 0.62, 0.17, 'peint.jaune', 18)]
    bn = bx(0.52, 0.88, 0.224, 0.45, 0.15, 0.55, 'rouille', 0.004); cut(bn, box((0.70, 0.40, 0.35), (0.34, 0.30, 0.38), 'rouille')); o += [bn, *[cyl((0.58 + i * 0.06, 0.40, 0.30 + (i % 2) * 0.10), 0.018, 0.30, 'z', 8, ['zinc', 'fonte'][i % 2]) for i in range(5)], bx(-0.60, -0.15, 0.224, 0.38, 0.18, 0.52, 'peint.gris', 0.006)]
    # Panneau à outils
    o.append(bx(-hx + 0.1, hx - 0.1, 1.10, 1.85, 0, 0.018, 'brut.x', 0.002))
    for i in range(6):
        x = -0.78 + i * 0.13; l = 0.17 + i * 0.022
        w = side([(0, 0), (0, 0)], 0, 0, 'chrome') if False else bx(x - 0.008, x + 0.008, 1.62 - l, 1.62, 0.022, 0.028, 'chrome', 0.002)
        o += [w, turned_z([(0.020, 0.010), (0.020, 0.020), (0.030, 0.020), (0.030, 0.010), (0.020, 0.010)], x, 1.63, 'chrome', 12), turned_z([(0.020, 0.008), (0.020, 0.017), (0.030, 0.017), (0.030, 0.008), (0.020, 0.008)], x, 1.61 - l, 'chrome', 12)]
    for i in range(4): o += [cyl((0.08 + i * 0.075, 1.60, 0.034), 0.013 - i * 0.001, 0.10, 'y', 10, ['laque.rouge', 'laque.jaune'][i % 2]), cyl((0.08 + i * 0.075, 1.47, 0.034), 0.0035, 0.16, 'y', 8, 'chrome')]
    sw = side([(0, 0), (0, 0)], 0, 0, 'zinc') if False else front([(0.42, 1.32), (0.46, 1.30), (0.82, 1.42), (0.82, 1.52), (0.42, 1.44)], 0.022, 0.0245, 'zinc'); o += [sw, bx(0.80, 0.90, 1.38, 1.56, 0.018, 0.036, 'chene.y', 0.006), tube([(0.50 + 0.09 * math.sin(R(a)), 1.70 + 0.06 * math.cos(R(a)), 0.03 + a * 0.00003) for a in range(0, 1080, 30)], 0.006, 'laque.jaune', 6)]
    return o, c


def drum():
    c = coats('peint.bleu', 'rouille', 'peint.vert'); h, z = 0.9, 0.3; r = 0.285
    p = [(0.012, 0), (0.012, r - 0.012), (0, r - 0.008), (0, r + 0.004), (0.010, r + 0.008), (0.022, r)]
    for y in (0.30, 0.60): p += [(y - 0.022, r), (y - 0.008, r + 0.013), (y + 0.008, r + 0.013), (y + 0.022, r)]
    p += [(h - 0.022, r), (h - 0.010, r + 0.008), (h, r + 0.004), (h, r - 0.008), (h - 0.014, r - 0.012), (h - 0.014, 0)]
    o = [turn(p, 0, z, 'teinte', 40)]
    for x, zz, q in ((0.15, 0.20, 0.034), (-0.16, 0.40, 0.020)): o += [turn([(h - 0.015, 0), (h - 0.015, q + 0.006), (h - 0.008, q + 0.004), (h - 0.006, q), (h + 0.002, q), (h + 0.002, q - 0.006), (h - 0.002, q - 0.008), (h - 0.002, 0)], x, zz, 'zinc', 16), bx(x - q * 0.7, x + q * 0.7, h - 0.003, h + 0.001, zz - 0.004, zz + 0.004, 'zinc', 0)]
    l = turn([(0.36, r + 0.0010), (0.54, r + 0.0010), (0.54, r - 0.002), (0.36, r - 0.002), (0.36, r + 0.0010)], 0, z, 'papier', 40); cut(l, box((0, 0.45, z - 0.06), (0.7, 0.3, 0.60), 'papier')); o.append(l)
    return o, c


def pallet(l):
    hx, d = 0.6, 1.0; rng = random.Random(l)
    o = []
    for i in range(7): o.append(bx(-hx + i * 0.1835, -hx + i * 0.1835 + 0.098, 0.108, 0.130, 0, d, 'brut.z', 0.003, (0, rng.uniform(-0.6, 0.6), 0)))
    for z in (0.0, 0.45, 0.90):
        o += [bx(-hx, hx, 0.086, 0.108, z, z + 0.10, 'brut.x', 0.003), bx(-hx, hx, 0, 0.018, z, z + 0.10, 'brut.x', 0.003)]
        for x in (-hx, -0.05, hx - 0.10): o.append(bx(x, x + 0.10, 0.018, 0.086, z, z + 0.10, 'brut.y', 0.003))
    if l == 0:
        for i in range(9):
            r = i // 3; x = -0.39 + i % 3 * 0.39
            b = cushion(x - 0.195, x + 0.195, 0.125 + r * 0.235, 0.375 + r * 0.235, 0.05, 0.95, 'tissu.jute', 0.09, 0.022, 7, crease=0.024, rot=(0, rng.uniform(-3, 3), 0), seed=i); o.append(b)
    elif l == 1:
        for i in range(4):
            x, y = -0.29 + i % 2 * 0.58, 0.13 + i // 2 * 0.39
            for q in (0, 1): o += carton(x - 0.285, x + 0.285, y, y + 0.385, 0.03 + q * 0.475, 0.50 + q * 0.475)
        for x in (-0.3, 0.3): o += [bx(x - 0.008, x + 0.008, 0.10, 0.914, 0.978, 0.980, 'plastique', 0), bx(x - 0.008, x + 0.008, 0.9135, 0.9155, 0.03, 0.98, 'plastique', 0)]
    else:
        for r in range(6):
            for i in range(5):
                for q in range(4): 
                    x0 = -0.56 + i * 0.225; z0 = 0.05 + q * 0.226; j = rng.uniform(-0.004, 0.004)
                    if r == 5 and rng.random() < 0.4: continue
                    if 0 < i < 4 and 0 < q < 3 and r < 4: continue
                    o.append(bx(x0 + j, x0 + 0.218 + j, 0.131 + r * 0.128, 0.255 + r * 0.128, z0, z0 + 0.218, 'brique', 0))
    return o, None


def boxes(l):
    rng = random.Random(l + 5); s = 1 if l != 1 else -1
    o = carton(*sorted((s * -0.5, s * 0.02)), 0, 0.42, 0.04, 0.56, 3 - l * 3) + carton(*sorted((s * 0.06, s * 0.5)), 0, 0.36, 0.06, 0.50, -5) + carton(*sorted((s * -0.42, s * 0.06)), 0.42, 0.76, 0.06, 0.50, -4 + l * 4)
    if l != 2: o += carton(*sorted((s * -0.30, s * 0.04)), 0.76, 1.02, 0.10, 0.44, 11)
    if l == 1: o += carton(-0.46, -0.12, 0.36, 0.62, 0.12, 0.44, 8)
    if l == 2:
        x0, x1 = 0.10, 0.46  # carton ouvert
        b = bx(x0, x1, 0.36, 0.64, 0.10, 0.44, 'carton', 0.003); cut(b, box(((x0 + x1) / 2, 0.55, 0.27), (0.348, 0.36, 0.328), 'carton')); o.append(b)
        for q, (x, r) in enumerate(((x0, 128), (x1, -128))): o.append(rotate(bx(x - (0.17 if q == 0 else 0), x + (0 if q == 0 else 0.17), 0.637, 0.641, 0.105, 0.435, 'carton', 0), (x, 0.64, 0.27), (0, 0, 40 if q == 0 else -40)))
        o += books(0.13, 0.40, 0.375, 0.42, rng, 1.0)
    return o, None


def shelving():
    hx, h, d = 1.1, 2.3, 0.62; rng = random.Random(8); c = {'_1': {'peint.bleu': 'peint.vert', 'peint.rouge': 'peint.jaune'}, '_2': {'peint.bleu': 'zinc', 'peint.rouge': 'peint.bleu'}}
    o = []
    for x in (-hx, -0.025, hx - 0.05):
        for z in (0, d - 0.05):
            o += [bx(x, x + 0.05, 0, h, z, z + 0.05, 'peint.bleu', 0.003), bx(x - 0.015, x + 0.065, 0, 0.008, z - 0.0, z + 0.06, 'zinc', 0)]
            if z: o += [box((x + 0.025, 0.12 + i * 0.10, d + 0.0002), (0.012, 0.030, 0.0012), 'plastique') for i in range(22)]
        for i in range(3): o.append(rotate(bx(x + 0.018, x + 0.032, 0.1 + i * 0.7, 0.13 + i * 0.7, 0.03, d - 0.03, 'zinc', 0.001), (x, 0.12 + i * 0.7, d / 2), (0, 0, 0)) if False else tube([(x + 0.025, 0.12 + i * 0.7, 0.04), (x + 0.025, 0.72 + i * 0.7, d - 0.04)], 0.009, 'zinc', 6))
    for r in range(4):
        y = 0.1 + r * 0.68
        for z in (0.004, d - 0.034): o.append(bx(-hx + 0.05, hx - 0.05, y - 0.075, y, z, z + 0.030, 'peint.rouge', 0.004))
        o += [bx(-hx + 0.02, hx - 0.02, y, y + 0.018, 0.03 + i * 0.187, 0.21 + i * 0.187, 'brut.x', 0.002) for i in range(3)]
        x = -hx + 0.08
        while x < hx - 0.40:
            w = rng.uniform(0.28, 0.48)
            if rng.random() < 0.80:
                k, t = rng.random(), rng.uniform(0.24, 0.46)
                if k < 0.62: o += carton(x, x + w - 0.04, y + 0.018, y + 0.018 + t, 0.08, d - 0.07, rng.uniform(-3, 3))
                elif k < 0.82:
                    b = bx(x, x + w - 0.04, y + 0.018, y + 0.24, 0.08, d - 0.07, rng.choice(['laque.rouge', 'laque.bleu', 'peint.gris']), 0.010, seg=2); cut(b, box((x + (w - 0.04) / 2, y + 0.22, d / 2), (w - 0.075, 0.30, d - 0.19), 'plastique')); o += [b, bx(x + 0.05, x + w - 0.09, y + 0.19, y + 0.215, d - 0.071, d - 0.062, 'plastique', 0.003)]
                else:
                    for q in range(2): o += [turn([(y + 0.018, 0), (y + 0.018, 0.085), (y + 0.024, 0.09), (y + 0.21, 0.09), (y + 0.216, 0.095), (y + 0.226, 0.093), (y + 0.226, 0)], x + 0.10 + q * 0.19, d - 0.20, rng.choice(['laque.blanc', 'zinc']), 20), turn([(y + 0.05, 0), (y + 0.05, 0.0906), (y + 0.17, 0.0906), (y + 0.17, 0)], x + 0.10 + q * 0.19, d - 0.20, rng.choice(['laque.rouge', 'laque.bleu', 'laque.jaune']), 20)]
            x += w
    return o, c


# ---------- Rue ----------

def bench():
    c = {'_1': {}, '_2': {'brut.x': 'peint.vert'}}; hx, h = 0.85, 0.82
    o = []
    for x in (-hx + 0.17, hx - 0.21):
        f = tube([(x, 0.0, 0.52), (x, 0.20, 0.50), (x, 0.405, 0.555), (x, 0.425, 0.50), (x, 0.418, 0.30), (x, 0.425, 0.17), (x, 0.60, 0.115), (x, h, 0.045)], 0.020, 'fonte', 10)
        g = tube([(x, 0.0, 0.10), (x, 0.18, 0.145), (x, 0.40, 0.26)], 0.018, 'fonte', 10)
        o += [f, g, tube([(x, 0.18, 0.14), (x, 0.25, 0.32), (x, 0.20, 0.50)], 0.012, 'fonte', 8), bx(x - 0.045, x + 0.045, 0, 0.012, 0.06, 0.15, 'fonte', 0.003), bx(x - 0.045, x + 0.045, 0, 0.012, 0.47, 0.57, 'fonte', 0.003)]
        o += [tube([(x, 0.58, 0.12), (x, 0.655, 0.22), (x, 0.665, 0.40), (x, 0.62, 0.50), (x, 0.42, 0.54)], 0.013, 'fonte', 8)]
    for i in range(5): o.append(bx(-hx, hx, 0.438, 0.470, 0.150 + i * 0.086, 0.226 + i * 0.086, 'brut.x', 0.007, seg=2))
    for i in range(3):
        y = 0.56 + i * 0.098; z = 0.135 - (y - 0.55) * 0.31
        o.append(bx(-hx, hx, y - 0.040, y + 0.040, z, z + 0.028, 'brut.x', 0.007, (-17, 0, 0), 2))
    for x in (-hx + 0.17, hx - 0.21):
        for i in range(5): o.append(lathe([(0, 0), (0, 0.009), (0.003, 0.007), (0.004, 0)], (x, 0.470, 0.188 + i * 0.086), 'y', 10, 'zinc', rot=(-90, 0, 0)))
    return o, c


def bin_():
    c = coats('peint.vert', 'zinc', 'peint.noir'); h, z = 0.95, 0.22
    o = [turn([(0, 0), (0, 0.08), (0.012, 0.085), (0.02, 0.05), (0.07, 0.05), (0.07, 0)], 0, z, 'fonte', 20), turn([(0.06, 0), (0.06, 0.175), (0.78, 0.195), (0.78, 0.182), (0.10, 0.165), (0.10, 0)], 0, z, 'plastique', 28)]
    for i in range(24):
        a = R(i * 15); s = bevel(box((0, 0.43, 0.193), (0.030, 0.72, 0.006), 'teinte'), 0.002); bend(s, lambda x, y, zz: (x * math.cos(a) + (zz + (y - 0.43) * 0.027) * math.sin(a), y, z - x * math.sin(a) + (zz + (y - 0.43) * 0.027) * math.cos(a))); o.append(s)
    for y, r in ((0.09, 0.190), (0.43, 0.199), (0.77, 0.208)): o.append(turn([(y - 0.012, r), (y - 0.012, r + 0.006), (y + 0.012, r + 0.0064), (y + 0.012, r), (y - 0.012, r)], 0, z, 'teinte', 32))
    o += [turn([(0.785, 0.120), (0.785, 0.215), (0.80, 0.219), (0.83, 0.212), (0.842, 0.17), (0.835, 0.125), (0.785, 0.120)], 0, z, 'teinte', 32)]
    for i in range(3): a = R(i * 120 + 30); o.append(tube([(math.sin(a) * 0.17, 0.83, z + math.cos(a) * 0.17), (math.sin(a) * 0.18, 0.90, z + math.cos(a) * 0.18)], 0.008, 'teinte', 8))
    o += [turn([(0.895, 0), (0.895, 0.21), (0.905, 0.215), (0.93, 0.15), (h, 0.03), (h, 0)], 0, z, 'teinte', 32), turn([(0.70, 0), (0.70, 0.16), (0.74, 0.10), (0.75, 0)], 0, z, 'sac', 16), bx(0.02, 0.12, 0.72, 0.80, 0.18, 0.24, 'papier', 0.004, (10, 20, 30)), cyl((-0.06, 0.77, 0.24), 0.033, 0.10, 'x', 14, 'laque.rouge')]
    return o, c


def dumpster():
    c = coats('peint.vert', 'peint.bleu', 'rouille'); hx, h, d = 0.675, 1.3, 0.85
    t = side([(0.09, 0.18, 0.02), (d - 0.10, 0.18, 0.02), (d - 0.015, 1.08), (0.02, 1.08)], -hx + 0.01, hx - 0.01, 'teinte', 3); bend(t, lambda x, y, z: (x * (0.93 + 0.07 * (y - 0.18) / 0.9), y, z)); o = [bevel(t, 0.012, 2)]
    for x in (-0.45, -0.15, 0.15, 0.45): o.append(bevel(side([(d - 0.095, 0.24), (d - 0.070, 0.24, 0.004), (d + 0.008, 1.03, 0.004), (d - 0.020, 1.03)], x - 0.022, x + 0.022, 'teinte'), 0.004))
    o += [bx(-hx - 0.012, hx + 0.012, 1.065, 1.115, -0.0, 0.05, 'teinte', 0.010, seg=2), bx(-hx - 0.012, hx + 0.012, 1.065, 1.115, d - 0.045, d + 0.012, 'teinte', 0.010, seg=2)]
    for s in (-1, 1): o += [bx(*sorted((s * (hx + 0.012), s * (hx - 0.04))), 1.065, 1.115, 0, d, 'teinte', 0.010, seg=2), cyl((s * (hx + 0.03), 0.95, d / 2), 0.022, 0.09, 'x', 16, 'zinc'), bx(*sorted((s * (hx - 0.02), s * (hx + 0.012))), 0.87, 1.03, d / 2 - 0.07, d / 2 + 0.07, 'teinte', 0.006)]
    for s in (-1, 1):
        l = side([(0.0, 1.20, 0.01), (0.25, 1.29, 0.10), (d * 0.6, 1.24, 0.10), (d + 0.02, 1.13, 0.005), (d + 0.02, 1.115), (0.0, 1.115)], *sorted((s * 0.004, s * (hx + 0.012))), 'plastique', 4); o.append(bevel(l, 0.006))
        o += [bx(*sorted((s * 0.12, s * 0.17))[:2], 1.2, 1.262, 0.30, 0.80, 'plastique', 0.006, (11, 0, 0)), bx(*sorted((s * 0.50, s * 0.55))[:2], 1.2, 1.262, 0.30, 0.80, 'plastique', 0.006, (11, 0, 0))]
        o.append(bar_handle(s * 0.34, 1.125, d + 0.018, 0.20, False, 'plastique', 0.010, 0.030))
        for z in (0.15, d - 0.14): o += [lathe([(-0.030, 0), (-0.030, 0.070), (-0.022, 0.088), (0.022, 0.088), (0.030, 0.070), (0.030, 0)], (s * 0.50, 0.088, z), 'x', 22, 'caoutchouc'), lathe([(-0.034, 0), (-0.034, 0.035), (0.034, 0.035), (0.034, 0)], (s * 0.50, 0.088, z), 'x', 14, 'zinc'), bx(s * 0.50 - 0.050, s * 0.50 - 0.036, 0.07, 0.19, z - 0.03, z + 0.03, 'zinc', 0.003), bx(s * 0.50 + 0.036, s * 0.50 + 0.050, 0.07, 0.19, z - 0.03, z + 0.03, 'zinc', 0.003)]
    lb = bx(-0.13, 0.13, 0.55, 0.75, d - 0.052, d - 0.044, 'laque.jaune', 0.002); bend(lb, lambda x, y, z: (x, y, z + (y - 0.55) * 0.094)); o.append(lb)
    return o, c


def hydrant():
    c = coats('peint.rouge', 'peint.jaune', 'peint.rouge'); z = 0.18
    o = [turn([(0, 0), (0, 0.155), (0.022, 0.155), (0.030, 0.145), (0.030, 0.115), (0.06, 0.098), (0.58, 0.092), (0.60, 0.120), (0.632, 0.122), (0.640, 0.105), (0.700, 0.096), (0.755, 0.062), (0.775, 0.036), (0.785, 0.030), (0.785, 0)], 0, z, 'teinte', 28), turn([(0.782, 0), (0.782, 0.030), (0.83, 0.026), (0.835, 0)], 0, z, 'zinc', 5)]
    for i in range(8): a = R(i * 45); o += [turn([(0.020, 0), (0.020, 0.013), (0.036, 0.013), (0.036, 0)], math.sin(a) * 0.134, z + math.cos(a) * 0.134, 'zinc', 6), turn([(0.628, 0), (0.628, 0.009), (0.644, 0.009), (0.644, 0)], math.sin(a) * 0.110, z + math.cos(a) * 0.110, 'zinc', 6)]
    o += [turned_z([(z, 0), (z, 0.066), (z + 0.115, 0.066), (z + 0.118, 0.080), (z + 0.135, 0.080), (z + 0.138, 0.070), (z + 0.165, 0.066), (z + 0.170, 0.050), (z + 0.170, 0)], 0, 0.44, 'teinte', 24), turned_z([(z + 0.168, 0), (z + 0.168, 0.020), (z + 0.190, 0.018), (z + 0.190, 0)], 0, 0.44, 'zinc', 5)]
    for s in (-1, 1): o += [lathe([(0, 0), (0, 0.048), (0.115, 0.048), (0.118, 0.058), (0.130, 0.058), (0.150, 0.050), (0.152, 0.036), (0.152, 0)], (0, 0.47, z), 'x', 20, 'teinte', rot=(0, 90 * s, 0)), lathe([(0.150, 0), (0.150, 0.016), (0.168, 0.014), (0.168, 0)], (0, 0.47, z), 'x', 5, 'zinc', rot=(0, 90 * s, 0)), tube([(s * 0.12, 0.43, z), (s * 0.115, 0.39, z + 0.03), (s * 0.08, 0.37, z + 0.075), (0.02 * s, 0.385, z + 0.115)], 0.005, 'zinc', 6)]
    return o, c


def pole(h, mat='zinc'):
    return [turn([(0, 0), (0, 0.055), (0.012, 0.055), (0.016, 0.034), (0.05, 0.030), (h - 0.012, 0.030), (h, 0.022), (h, 0)], 0, 0.045, mat, 18)]


def clips(ys): return [p for y in ys for p in (turn([(y - 0.014, 0.030), (y - 0.014, 0.0345), (y + 0.014, 0.0345), (y + 0.014, 0.030), (y - 0.014, 0.030)], 0, 0.045, 'zinc', 18), bx(-0.045, 0.045, y - 0.014, y + 0.014, 0.072, 0.088, 'zinc', 0.002))]


def street_sign(l):
    o = pole(2.7) + clips((2.20, 2.50))
    if l == 0: o += [turned_z([(0.088, 0), (0.088, 0.300), (0.092, 0.303), (0.098, 0.303), (0.098, 0)], 0, 2.35, 'zinc', 48), turned_z([(0.097, 0), (0.097, 0.298), (0.0986, 0.298), (0.0986, 0)], 0, 2.35, 'laque.rouge', 48), turned_z([(0.098, 0), (0.098, 0.232), (0.0994, 0.232), (0.0994, 0)], 0, 2.35, 'laque.blanc', 48), text('30', (0, 2.35, 0.0990), 0.26, 'laque.noir')]
    elif l == 1: o += [bevel(front([(-0.29, 2.06, 0.03), (0.29, 2.06, 0.03), (0.29, 2.64, 0.03), (-0.29, 2.64, 0.03)], 0.088, 0.098, 'laque.blanc', 5), 0.002), front([(-0.275, 2.075, 0.022), (0.275, 2.075, 0.022), (0.275, 2.625, 0.022), (-0.275, 2.625, 0.022)], 0.0975, 0.0992, 'laque.bleu', 5), text('P', (0, 2.36, 0.0990), 0.46, 'laque.blanc')]
    else:
        q = 0.40; o += [bevel(front([(0, 2.35 - q, 0.03), (q, 2.35, 0.03), (0, 2.35 + q, 0.03), (-q, 2.35, 0.03)], 0.088, 0.098, 'laque.blanc', 5), 0.002), front([(0, 2.35 - q * 0.86, 0.025), (q * 0.86, 2.35, 0.025), (0, 2.35 + q * 0.86, 0.025), (-q * 0.86, 2.35, 0.025)], 0.0975, 0.0992, 'laque.jaune', 5)]
    return o, None


def road_sign(l):
    """Passage piéton, cédez-le-passage, danger."""
    o = pole(2.6) + clips((2.15, 2.45))
    if l == 0:
        sq = lambda r: [(-r, 2.3 - r, 0.03), (r, 2.3 - r, 0.03), (r, 2.3 + r, 0.03), (-r, 2.3 + r, 0.03)]
        o += [bevel(front(sq(0.29), 0.088, 0.098, 'laque.blanc', 5), 0.002), front(sq(0.275), 0.0975, 0.0992, 'laque.bleu', 5), front([(-0.22, 2.10), (0.22, 2.10), (0, 2.50)], 0.0990, 0.0998, 'laque.blanc')]
        # bonhomme qui marche, et les bandes sous ses pieds
        o += [turned_z([(0.0996, 0), (0.0996, 0.026), (0.1004, 0.026), (0.1004, 0)], 0.004, 2.392, 'laque.noir', 20)]
        o += [front(q, 0.0996, 0.1004, 'laque.noir') for q in ([(-0.022, 2.245), (0.026, 2.245), (0.030, 2.360), (-0.018, 2.360)], [(-0.022, 2.25), (0.004, 2.25), (-0.040, 2.150), (-0.066, 2.150)], [(0.000, 2.25), (0.026, 2.25), (0.066, 2.150), (0.040, 2.150)], [(-0.018, 2.35), (-0.012, 2.325), (-0.062, 2.262), (-0.076, 2.274)], [(0.024, 2.35), (0.030, 2.325), (0.076, 2.282), (0.066, 2.268)])]
        return o + [front([(x, 2.118), (x + 0.036, 2.118), (x + 0.036, 2.138), (x, 2.138)], 0.0996, 0.1004, 'laque.noir') for x in (-0.155, -0.085, -0.018, 0.049, 0.119)], None
    s = -1 if l == 1 else 1
    tri = lambda r: [(-r * 0.866, 2.3 - s * r * 0.5, 0.03), (r * 0.866, 2.3 - s * r * 0.5, 0.03), (0, 2.3 + s * r, 0.03)][::s]
    o += [bevel(front(tri(0.37), 0.088, 0.098, 'laque.blanc', 5), 0.002), front(tri(0.35), 0.0975, 0.0992, 'laque.rouge', 5), front(tri(0.225), 0.0990, 0.0998, 'laque.blanc', 5)]
    return o + ([text('!', (0, 2.30, 0.0996), 0.24, 'laque.noir')] if l == 2 else []), None


def closed_sign(l):
    """Route barrée, sens interdit, déviation."""
    o = pole(2.6) + clips((2.15, 2.45)); rect = lambda x, y0, y1: [(-x, y0, 0.02), (x, y0, 0.02), (x, y1, 0.02), (-x, y1, 0.02)]
    if l == 1: return o + [turned_z([(0.088, 0), (0.088, 0.300), (0.092, 0.303), (0.098, 0.303), (0.098, 0)], 0, 2.3, 'zinc', 48), turned_z([(0.097, 0), (0.097, 0.298), (0.0986, 0.298), (0.0986, 0)], 0, 2.3, 'laque.rouge', 48), front([(-0.21, 2.255), (0.21, 2.255), (0.21, 2.345), (-0.21, 2.345)], 0.0985, 0.0994, 'laque.blanc')], None
    if l == 0: return o + [bevel(front(rect(0.36, 2.10, 2.50), 0.088, 0.098, 'laque.rouge', 5), 0.002), front(rect(0.335, 2.125, 2.475), 0.0975, 0.0992, 'laque.blanc', 5), text('ROUTE', (0, 2.385, 0.0990), 0.15, 'laque.noir'), text('BARREE', (0, 2.215, 0.0990), 0.15, 'laque.noir')], None
    return o + [bevel(front(rect(0.42, 2.16, 2.46), 0.088, 0.098, 'laque.noir', 5), 0.002), front(rect(0.40, 2.18, 2.44), 0.0975, 0.0992, 'laque.jaune', 5), text('DEVIATION', (-0.065, 2.31, 0.0990), 0.10, 'laque.noir'), front([(0.24, 2.265), (0.24, 2.355), (0.355, 2.31)], 0.0990, 0.0998, 'laque.noir')], None


def name_sign(names):
    def made(l):
        rect = lambda x, y0, y1: [(-x, y0, 0.02), (x, y0, 0.02), (x, y1, 0.02), (-x, y1, 0.02)]; a, b = names[l]
        return pole(2.7) + clips((2.46, 2.58)) + [bevel(front(rect(0.45, 2.38, 2.66), 0.088, 0.098, 'laque.blanc', 5), 0.002), front(rect(0.435, 2.395, 2.645), 0.0975, 0.0992, 'laque.bleu', 5), text(a, (0, 2.592, 0.0990), 0.065, 'laque.blanc'), text(b, (0, 2.485, 0.0990), 0.115, 'laque.blanc')], None
    return made


def stop_sign():
    o = pole(2.6) + clips((2.15, 2.45)); oc = lambda r: [(r * math.sin(R(22.5 + 45 * i)), 2.3 + r * math.cos(R(22.5 + 45 * i))) for i in range(8)]
    return o + [bevel(front(oc(0.325), 0.088, 0.098, 'laque.blanc'), 0.002), front(oc(0.298), 0.0975, 0.0992, 'laque.rouge'), text('STOP', (0, 2.30, 0.0990), 0.225, 'laque.blanc')], None


def bus_shelter():
    hx, h, d = 1.5, 2.45, 1.25; o = []
    for x in (-hx + 0.04, hx - 0.04):
        for z in (0.04, 0.93): o += [bx(x - 0.035, x + 0.035, 0, 2.34, z - 0.035, z + 0.035, 'peint.noir', 0.006, seg=2), bx(x - 0.07, x + 0.07, 0, 0.014, z - 0.07, z + 0.07, 'zinc', 0.003)]
    rf = side([(-0.03, 2.33), (d, 2.37, 0.02), (d, 2.42, 0.02), (d * 0.5, h, 0.4), (-0.03, 2.40, 0.02)], -hx - 0.05, hx + 0.05, 'peint.noir', 5); o.append(bevel(rf, 0.006))
    for y in (0.24, 2.20): o.append(bx(-hx + 0.07, hx - 0.07, y, y + 0.06, 0.018, 0.060, 'peint.noir', 0.004))
    o += [bx(x - 0.018, x + 0.018, 0.30, 2.20, 0.022, 0.056, 'peint.noir', 0.003) for x in (-0.5, 0.5)]
    for y in (0.24, 2.20): o.append(bx(hx - 0.060, hx - 0.022, y, y + 0.05, 0.07, 0.90, 'peint.noir', 0.004))
    o += [bx(-hx + 0.30, hx - 0.80, 0.450, 0.478, 0.10 + i * 0.082, 0.172 + i * 0.082, 'brut.x', 0.006, seg=2) for i in range(4)]
    for x in (-hx + 0.55, hx - 1.05): o += [bx(x - 0.025, x + 0.025, 0, 0.45, 0.22, 0.30, 'peint.noir', 0.005), bx(x - 0.025, x + 0.025, 0.42, 0.45, 0.10, 0.42, 'peint.noir', 0.004), bx(x - 0.06, x + 0.06, 0, 0.010, 0.18, 0.34, 'zinc', 0.002)]
    o += [bx(hx - 0.64, hx - 0.18, 1.12, 1.78, 0.044, 0.066, 'zinc', 0.005), bx(hx - 0.61, hx - 0.21, 1.15, 1.75, 0.0655, 0.0675, 'papier', 0), bx(hx - 0.61, hx - 0.21, 1.66, 1.75, 0.0672, 0.0685, 'laque.bleu', 0), text('BUS', (hx - 0.41, 1.705, 0.0682), 0.07, 'laque.blanc')]
    for r in range(9): o.append(bx(hx - 0.58, hx - 0.24 - (r % 3) * 0.04, 1.60 - r * 0.048, 1.612 - r * 0.048, 0.0672, 0.0682, 'laque.noir', 0))
    o += [bx(-hx, hx, 2.205, 2.33, d - 0.05, d - 0.02, 'laque.bleu', 0.004), text('ARRET  GARE', (0, 2.268, d - 0.0205), 0.085, 'laque.blanc'), cyl((0, 2.36, 0.6), 0.016, 2.2, 'x', 12, 'papier')]
    return o, None


def bollard():
    c = coats('peint.noir', 'zinc', 'beton'); h = 0.9
    return [turn([(0, 0), (0, 0.085), (0.014, 0.085), (0.020, 0.066), (0.06, 0.060), (0.67, 0.058), (0.80, 0.058), (0.815, 0.066), (0.83, 0.066), (0.84, 0.056), (0.855, 0.056), (0.865, 0.070), (0.885, 0.070), (h, 0.045), (h + 0.004, 0)], 0, 0.1, 'teinte', 24), turn([(0.70, 0.0585), (0.70, 0.0596), (0.78, 0.0596), (0.78, 0.0585), (0.70, 0.0585)], 0, 0.1, 'laque.blanc', 24)], c


def cabinet():
    c = coats('zinc', 'peint.vert', 'peint.creme'); hx, h, d = 0.475, 1.2, 0.4
    o = [bx(-hx - 0.03, hx + 0.03, 0, 0.12, 0, d + 0.02, 'beton', 0.010, seg=2), bx(-hx, hx, 0.12, h - 0.05, 0.02, d - 0.02, 'teinte', 0.004), bevel(side([(0, h - 0.05), (d + 0.02, h - 0.05), (d + 0.02, h - 0.035), (d * 0.5, h), (0, h - 0.035)], -hx - 0.03, hx + 0.03, 'teinte'), 0.004)]
    for s in (-1, 1):
        x0, x1 = sorted((0.002 * s, s * (hx - 0.004)))
        o += [bx(x0, x1, 0.15, h - 0.08, d - 0.021, d - 0.004, 'teinte', 0.005, seg=2)]
        o += [bx(x0 + 0.10, x1 - 0.10, 0.22 + i * 0.022, 0.231 + i * 0.022, d - 0.0045, d + 0.004, 'teinte', 0.002, (-25, 0, 0)) for i in range(7)] + [bx(x0 + 0.10, x1 - 0.10, 0.96 + i * 0.022, 0.971 + i * 0.022, d - 0.0045, d + 0.004, 'teinte', 0.002, (-25, 0, 0)) for i in range(5)]
        o += [cyl((s * (hx - 0.001), y, d - 0.010), 0.008, 0.07, 'y', 10, 'zinc') for y in (0.30, 0.95)]
    o += [turned_z([(d - 0.006, 0), (d - 0.006, 0.022), (d + 0.002, 0.022), (d + 0.002, 0)], 0.05, 0.66, 'zinc', 16), bx(0.043, 0.057, 0.58, 0.675, d, d + 0.016, 'zinc', 0.004), bevel(front([(-0.33, 0.78), (-0.15, 0.78), (-0.24, 0.94)], d - 0.0045, d - 0.0025, 'laque.jaune'), 0.0004), front([(-0.232, 0.90), (-0.252, 0.855), (-0.238, 0.858), (-0.250, 0.80), (-0.226, 0.866), (-0.240, 0.863)], d - 0.0026, d - 0.0018, 'laque.noir')]
    return o, c


def planter():
    c = coats('beton', 'brut.x', 'beton'); c['_1']['laque.rouge'] = 'laque.jaune'; c['_2']['laque.rouge'] = 'laque.blanc'; hx, d = 0.65, 0.55; rng = random.Random(9)
    b = bx(-hx, hx, 0.03, 0.50, 0, d, 'teinte', 0.016, seg=2); cut(b, box((0, 0.50, d / 2), (1.3 - 0.13, 0.20, d - 0.13), 'teinte')); bend(b, lambda x, y, z: (x * (0.94 + 0.12 * y), y, d / 2 + (z - d / 2) * (0.92 + 0.16 * y)))
    o = [b, bx(-0.5, -0.35, 0, 0.04, 0.06, d - 0.06, 'teinte', 0.004), bx(0.35, 0.5, 0, 0.04, 0.06, d - 0.06, 'teinte', 0.004)]
    s = cushion(-hx + 0.055, hx - 0.055, 0.38, 0.47, 0.055, d - 0.055, 'terre', 0.02, 0.01, 7, crease=0.03); o.append(s)
    for i in range(46):
        a, x, z = i * 137.5, rng.uniform(-0.54, 0.54), rng.uniform(0.13, d - 0.13)
        o.append(leaf((x, 0.45, z), a, rng.uniform(4, 30), rng.uniform(0.24, 0.46), rng.uniform(0.045, 0.075), 'feuille', rng.uniform(0.3, 0.8), 3))
    for i in range(11):
        x, z, y = rng.uniform(-0.52, 0.52), rng.uniform(0.14, d - 0.14), rng.uniform(0.66, 0.86); o.append(tube([(x, 0.45, z), (x + 0.02, y, z + 0.01)], 0.003, 'feuille', 4))
        for k in range(6): o.append(leaf((x + 0.02, y, z + 0.01), k * 60, 62, 0.040, 0.030, 'laque.rouge', 0.5, 2))
        o.append(ball((x + 0.02, y + 0.004, z + 0.01), 0.009, 'laque.jaune', 8))
    return o, c


def bin_bags():
    o = []
    for i, (x, z, w, h, y, yaw) in enumerate(((-0.26, 0.34, 0.27, 0.44, 0, 14), (0.26, 0.38, 0.25, 0.40, 0, -20), (-0.01, 0.23, 0.24, 0.36, 0.26, 30))):
        b = ball((0, 0, 0), 1.0, 'sac', 26)
        def f(px, py, pz, x=x, z=z, w=w, h=h, y=y, i=i):
            a = math.atan2(px, pz); fold = 0.06 * math.sin(a * 9 + i) * max(0, py) + mnoise.noise(Vector((px * 2.6 + i * 5, py * 2.6, pz * 2.6))) * 0.16 + mnoise.noise(Vector((px * 7, py * 7 + i, pz * 7))) * 0.05
            k = 1 + fold; up = (py * 0.5 + 0.5)
            pinch = 1 - 0.55 * max(0, py) ** 3
            return (x + px * w * k * pinch, y + max(0.002, up ** 0.85 * h * (1 + fold * 0.4)), z + pz * w * 0.95 * k * pinch)
        bend(b, f); o.append(b)
        o += [tube([(x, y + h * 0.96, z), (x + 0.005, y + h * 1.05, z), (x + 0.02, y + h * 1.13, z + 0.01)], [0.045, 0.018, 0.035], 'sac', 10), lathe([(-0.006, 0.014), (-0.006, 0.022), (0.006, 0.022), (0.006, 0.014), (-0.006, 0.014)], (x + 0.005, y + h * 1.05, z), 'y', 12, 'laque.jaune')]
    return o + carton(0.30, 0.55, 0, 0.30, 0.02, 0.30, 8), None


def mailbox():
    c = coats('laque.jaune', 'laque.bleu', 'laque.rouge'); hx, h, d = 0.225, 1.2, 0.4
    b = front([(-hx + 0.02, 0.55, 0.01), (hx - 0.02, 0.55, 0.01), (hx - 0.02, h, 0.12), (-hx + 0.02, h, 0.12)], 0.05, d - 0.03, 'teinte', 8)
    o = [bevel(b, 0.010, 2), turn([(0, 0), (0, 0.10), (0.014, 0.10), (0.02, 0.045), (0.56, 0.042), (0.56, 0)], 0, 0.2, 'fonte', 20)]
    cut(o[0], box((0, 1.022, d - 0.03), (0.28, 0.030, 0.03), 'plastique'))
    o += [bevel(side([(d - 0.031, 1.045), (d - 0.012, 1.036), (d - 0.012, 1.044), (d - 0.031, 1.062)], -0.15, 0.15, 'teinte'), 0.001), bx(-0.145, 0.145, 0.60, 0.97, d - 0.031, d - 0.024, 'teinte', 0.004, seg=2), bx(-0.10, 0.10, 0.78, 0.92, d - 0.0245, d - 0.0225, 'papier', 0), text('POSTE', (0, 1.10, d - 0.0302), 0.075, 'laque.noir'), turned_z([(d - 0.025, 0), (d - 0.025, 0.012), (d - 0.019, 0.011), (d - 0.019, 0)], 0.115, 0.68, 'chrome', 12)]
    o += [bx(-0.085, 0.085 - (r % 2) * 0.03, 0.895 - r * 0.024, 0.902 - r * 0.024, d - 0.0228, d - 0.0218, 'laque.noir', 0) for r in range(5)]
    return o, c


def cone():
    z = 0.18; h = 0.7
    P = [(0.030, 0.135), (h, 0.026)]
    rr = lambda y: 0.135 + (0.026 - 0.135) * (y - 0.03) / (h - 0.03)
    LOOKS['orange'] = dict(LOOKS['laque.rouge'], color=(0.62, 0.115, 0.015), rough=0.5)
    o = [bevel(top([(-0.18, 0, 0.05), (0.18, 0, 0.05), (0.18, 0.36, 0.05), (-0.18, 0.36, 0.05)], 0, 0.032, 'caoutchouc', 4), 0.006), turn([(0.030, 0), (0.030, 0.150), (0.040, 0.140), (0.055, rr(0.055)), (0.26, rr(0.26)), (0.26, 0)], 0, z, 'orange', 28)]
    for y0, y1, m in ((0.26, 0.38, 'laque.blanc'), (0.38, 0.47, 'orange'), (0.47, 0.57, 'laque.blanc'), (0.57, h, 'orange')): o.append(turn([(y0, 0), (y0, rr(y0) + (0.001 if m != 'orange' else 0)), (y1 - (0.006 if y1 == h else 0), rr(y1) + (0.001 if m != 'orange' else 0)), (y1, rr(y1) - 0.006 if y1 == h else 0), (y1, 0)], 0, z, m, 28))
    return o, None


def bicycle():
    c = coats('laque.rouge', 'laque.bleu', 'laque.vert'); z = 0.18; o = []
    A, C, S, H = (-0.52, 0.34), (-0.06, 0.29), (-0.215, 0.80), (0.345, 0.80); F = (0.52, 0.34)
    p = lambda q, dz=0: (q[0], q[1], z + dz)
    for x in (-0.52, 0.52):
        n = 40
        o.append(tube([(x + math.cos(2 * math.pi * i / n) * 0.325, 0.34 + math.sin(2 * math.pi * i / n) * 0.325, z) for i in range(n)], 0.0165, 'caoutchouc', 8, True))
        o.append(tube([(x + math.cos(2 * math.pi * i / n) * 0.302, 0.34 + math.sin(2 * math.pi * i / n) * 0.302, z) for i in range(n)], 0.010, 'chrome', 6, True))
        o.append(turned_z([(z - 0.045, 0), (z - 0.045, 0.012), (z - 0.028, 0.026), (z - 0.022, 0.016), (z + 0.022, 0.016), (z + 0.028, 0.026), (z + 0.045, 0.012), (z + 0.045, 0)], x, 0.34, 'chrome', 14))
        for i in range(20):
            a, s = 2 * math.pi * i / 20, 0.024 if i % 2 else -0.024
            o.append(tube([(x + math.cos(a + 0.5 * (1 if i % 4 < 2 else -1)) * 0.022, 0.34 + math.sin(a + 0.5 * (1 if i % 4 < 2 else -1)) * 0.022, z + s), (x + math.cos(a) * 0.298, 0.34 + math.sin(a) * 0.298, z)], 0.0012, 'chrome', 3))
    T = 'teinte'
    o += [tube([p(C), p(S)], 0.015, T, 12), tube([p(C), p((0.365, 0.72))], 0.018, T, 12), tube([p((-0.20, 0.755)), p((0.345, 0.79))], 0.0145, T, 12), tube([p((0.325, 0.86)), p((0.372, 0.70))], 0.021, T, 14)]
    for s in (-1, 1):
        o += [tube([p(C, s * 0.012), p((-0.25, 0.312), s * 0.040), p(A, s * 0.058)], 0.009, T, 8), tube([p((-0.198, 0.75), s * 0.012), p((-0.32, 0.61), s * 0.040), p(A, s * 0.058)], 0.0075, T, 8), tube([p((0.378, 0.68), s * 0.028), p((0.415, 0.56), s * 0.044), p((0.47, 0.42), s * 0.050), p(F, s * 0.052)], 0.0115, T, 10)]
        o += [tube([(0.31, 0.945, z + s * 0.03), (0.315, 0.965, z + s * 0.12), (0.285, 0.985, z + s * 0.20), (0.18, 0.985, z + s * 0.235)], 0.011, 'chrome', 10), tube([(0.225, 0.985, z + s * 0.222), (0.13, 0.985, z + s * 0.250)], 0.016, 'caoutchouc', 10), tube([(0.255, 0.975, z + s * 0.205), (0.22, 0.952, z + s * 0.215), (0.16, 0.945, z + s * 0.232)], 0.005, 'chrome', 6)]
        o += [tube([p(C, s * 0.045), p((C[0] + s * 0.165 * 0.5, C[1] - s * 0.14), s * 0.065)], 0.009, 'chrome', 8), bx(C[0] + s * 0.083 - 0.045, C[0] + s * 0.083 + 0.045, C[1] - s * 0.14 - 0.011, C[1] - s * 0.14 + 0.011, z + s * 0.110 - 0.040, z + s * 0.110 + 0.040, 'plastique', 0.005)]
    o += [bx(0.36, 0.396, 0.665, 0.70, z - 0.04, z + 0.04, T, 0.008), tube([p((0.325, 0.86)), p((0.31, 0.945))], 0.013, 'chrome', 10), cyl((0.31, 0.945, z), 0.013, 0.08, 'z', 12, 'chrome'), tube([p(S), p((-0.245, 0.905))], 0.012, 'chrome', 10)]
    sd = cushion(-0.375, -0.115, 0.895, 0.945, z - 0.078, z + 0.078, 'caoutchouc', 0.022, 0.004, 5, crease=0); bend(sd, lambda x, y, zz: (x, y + 0.010 * math.cos((x + 0.245) * 14), z + (zz - z) * (1.0 if x < -0.30 else max(0.28, 1 - (x + 0.30) * 4.6)))); o.append(sd)
    o += [turned_z([(z + 0.034, 0.060), (z + 0.034, 0.088), (z + 0.038, 0.088), (z + 0.038, 0.060), (z + 0.034, 0.060)], C[0], C[1], 'chrome', 36), *[tube([(C[0], C[1], z + 0.036), (C[0] + math.cos(i * 1.2566) * 0.075, C[1] + math.sin(i * 1.2566) * 0.075, z + 0.036)], 0.006, 'chrome', 6) for i in range(5)], turned_z([(z + 0.034, 0), (z + 0.034, 0.034), (z + 0.040, 0.034), (z + 0.040, 0)], A[0], A[1], 'zinc', 18), turned_z([(z - 0.05, 0), (z - 0.05, 0.022), (z + 0.05, 0.022), (z + 0.05, 0)], C[0], C[1], T, 16)]
    o += [tube([(C[0], C[1] + 0.087, z + 0.037), (A[0], A[1] + 0.034, z + 0.037)], 0.0035, 'fonte', 5), tube([(C[0], C[1] - 0.087, z + 0.037), (A[0], A[1] - 0.034, z + 0.037)], 0.0035, 'fonte', 5)]
    for x, a0, a1 in ((-0.52, 20, 190), (0.52, 10, 130)):
        q = [(x + math.cos(R(a0 + (a1 - a0) * i / 14)) * 0.355, 0.34 + math.sin(R(a0 + (a1 - a0) * i / 14)) * 0.355, z) for i in range(15)]; g = tube(q, 0.022, 'chrome', 8); o.append(g)
    o += [turned_z([(0, 0)] * 2, 0, 0, 'chrome', 4)] if False else [lathe([(0, 0), (0, 0.022), (0.030, 0.030), (0.036, 0.028), (0.034, 0)], (0.385, 0.84, z), 'x', 16, 'chrome'), tube([(-0.30, 0.30, z - 0.05), (-0.30, 0.02, z - 0.17)], 0.008, 'chrome', 8)]
    return o, c


def woodpile():
    hx, d = 0.9, 0.5; rng = random.Random(6); o = []
    for r in range(5):
        for i in range(9 - r % 2):
            rad = rng.uniform(0.086, 0.100); x, y = -0.8 + r % 2 * 0.1 + i * 0.2, 0.098 + r * 0.176; l = rng.uniform(0.42, 0.50)
            split = rng.random() < 0.45; seg = 14
            pr = [(rad * (1 + rng.uniform(-0.09, 0.06)) * math.cos(2 * math.pi * k / seg), rad * (1 + rng.uniform(-0.09, 0.06)) * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
            a = rng.uniform(0, 6.28)
            if split: pr = [q if q[0] * math.cos(a) + q[1] * math.sin(a) < rad * 0.25 else (q[0] - math.cos(a) * (q[0] * math.cos(a) + q[1] * math.sin(a) - rad * 0.25), q[1] - math.sin(a) * (q[0] * math.cos(a) + q[1] * math.sin(a) - rad * 0.25)) for q in pr]
            z0 = 0.25 - l / 2
            o.append(front([(x + q[0], y + q[1]) for q in pr], z0, z0 + l, 'aubier' if split else 'ecorce'))
            if not split:
                for zz, s in ((z0 + l, 1), (z0, -1)): o.append(front([(x + q[0] * 0.90, y + q[1] * 0.90) for q in pr], *sorted((zz - s * 0.002, zz + s * 0.0025)), 'aubier'))
    n = 36; v, f = [], []
    for j, z in enumerate((-0.02, d + 0.08)):
        for i in range(n + 1): v.append((-hx + 2 * hx * i / n, 1.005 - 0.035 * j + 0.013 * math.sin(i / n * math.pi * 2 * 11), z))
    for i in range(n): f.append((i, i + 1, n + 2 + i, n + 1 + i))
    t = atelier._obj('tole', v, f, 'rouille'); m = t.modifiers.new('e', 'SOLIDIFY'); m.thickness = 0.003; o.append(apply(t)); o += [bx(-0.55, -0.35, 1.0, 1.09, 0.15, 0.36, 'brique', 0.004, (3, 12, 0)), bx(0.42, 0.64, 1.0, 1.09, 0.20, 0.32, 'brique', 0.004, (3, -20, 0))]
    return o, None


def gas_bottles():
    o = []
    for e, m in ((-1, 'peint.bleu'), (1, 'zinc')):
        x, z = e * 0.19, 0.2
        o += [turn([(0, 0), (0, 0.150), (0.03, 0.150), (0.035, 0.158), (0.05, 0.160), (0.47, 0.160), (0.475, 0.163), (0.485, 0.163), (0.49, 0.160), (0.94, 0.160), (1.00, 0.140), (1.045, 0.085), (1.06, 0.040), (1.06, 0)], x, z, m, 28), turn([(1.055, 0), (1.055, 0.026), (1.09, 0.024), (1.10, 0.014), (1.155, 0.012), (1.155, 0)], x, z, 'laiton', 14), turn([(1.15, 0), (1.15, 0.032), (1.165, 0.034), (1.175, 0.028), (1.175, 0)], x, z, 'laque.noir', 12), cyl((x, 1.115, z + 0.028), 0.011, 0.045, 'z', 10, 'laiton')]
        col = turn([(1.02, 0.108), (1.02, 0.114), (1.20, 0.114), (1.20, 0.108), (1.02, 0.108)], x, z, m, 28); cut(col, box((x, 1.13, z + 0.12), (0.12, 0.14, 0.10), m)); o.append(col)
        o.append(bx(x - 0.05, x + 0.05, 0.70, 0.80, z + 0.155, z + 0.1615, 'laque.jaune', 0.001))
    o += [tube([(-0.36, 0.62, 0.0), (-0.36, 0.62, 0.20), (-0.30, 0.62, 0.345), (-0.19, 0.62, 0.375), (0, 0.615, 0.36), (0.19, 0.62, 0.375), (0.30, 0.62, 0.345), (0.36, 0.62, 0.20), (0.36, 0.62, 0.0)], 0.006, 'zinc', 6), tube([(-0.19, 1.115, 0.25), (-0.10, 1.10, 0.31), (0.02, 1.02, 0.30), (0.05, 0.9, 0.12), (0.04, 0.8, 0.0)], 0.009, 'caoutchouc', 8)]
    return o, None


def litter(l):
    rng = random.Random(l * 13 + 1); o = []
    for i in range(12):
        x, z, yaw = rng.uniform(-0.6, 0.6), rng.uniform(0.1, 0.9), rng.uniform(0, 180); k = i % 4
        if k == 0:
            m = rng.choice(['laque.rouge', 'laque.bleu', 'laque.vert']); c_ = [lathe([(-0.06, 0), (-0.06, 0.026), (-0.052, 0.033), (0.052, 0.033), (0.060, 0.027), (0.060, 0.024), (0.057, 0.023), (0.057, 0)], (x, 0.033, z), 'x', 16, 'zinc'), lathe([(-0.050, 0), (-0.050, 0.0335), (0.050, 0.0335), (0.050, 0)], (x, 0.033, z), 'x', 16, m)]
            o += [rotate(p, (x, 0.033, z), (0, yaw, 0)) for p in c_]
        elif k == 1:
            b = ball((0, 0, 0), 1, 'papier', 10); s = rng.uniform(0.025, 0.045); bend(b, lambda a, y, c, s=s: (x + a * s * (1 + mnoise.noise(Vector((a * 3 + i, y * 3, c * 3))) * 0.7), max(0.002, s * 0.85 + y * s * 0.85 * (1 + mnoise.noise(Vector((a * 4, y * 4 + i, c * 4))) * 0.7)), z + c * s)); o.append(b)
        else:
            m = rng.choice(['papier', 'papier', 'carton']); w, d = rng.uniform(0.10, 0.21), rng.uniform(0.14, 0.29)
            p = box((0, 0, 0), (w, 0.0012, d), m); slice_z(p, -w * 0.25, 0, w * 0.25, axis='x'); slice_z(p, -d * 0.25, 0, d * 0.25)
            t = R(yaw); bend(p, lambda a, y, c: (x + a * math.cos(t) + c * math.sin(t), 0.006 + y + 0.022 * max(0, mnoise.noise(Vector((a * 14 + i, c * 14, i * 2.0)))) + 0.10 * abs(a / w) ** 4, z - a * math.sin(t) + c * math.cos(t))); o.append(p)
    return o, None


def manhole():
    o = [turn([(-0.02, 0), (-0.02, 0.35), (0.006, 0.35), (0.010, 0.345), (0.010, 0.315), (0.004, 0.312), (0.004, 0.305), (0.009, 0.302), (0.009, 0)], 0, 0.35, 'fonte', 48)]
    for i in range(-5, 6):
        for k in range(-5, 6):
            x, z = i * 0.050, k * 0.050
            if x * x + z * z < 0.076: o.append(bx(x - 0.017, x + 0.017, 0.008, 0.0125, 0.35 + z - 0.008, 0.35 + z + 0.008, 'fonte', 0.0015, (0, 45 if (i + k) % 2 else -45, 0)))
    for s in (-1, 1): o.append(bx(s * 0.255 - 0.018, s * 0.255 + 0.018, 0.0085, 0.0098, 0.342, 0.358, 'plastique', 0))
    return o, None


# ---------- Toits ----------

def roof_unit():
    hx, h, d = 0.8, 1.05, 1.0
    o = [bx(-hx, hx, 0, 0.10, 0, d, 'beton', 0.010), bx(-hx + 0.05, hx - 0.05, 0.10, h - 0.06, 0.05, d - 0.05, 'peint.gris', 0.008, seg=2), bx(-hx + 0.04, hx - 0.04, h - 0.075, h - 0.05, 0.04, d - 0.04, 'peint.gris', 0.004)]
    for e in (-1, 1):
        x = e * 0.38; o += [turn([(h - 0.06, 0.30), (h - 0.06, 0.32), (h - 0.005, 0.315), (h, 0.305), (h - 0.03, 0.295), (h - 0.06, 0.30)], x, d / 2, 'peint.gris', 36), turn([(h - 0.055, 0), (h - 0.055, 0.297), (h - 0.052, 0.297), (h - 0.052, 0)], x, d / 2, 'plastique', 30), turn([(h - 0.05, 0), (h - 0.05, 0.05), (h - 0.012, 0.045), (h - 0.012, 0)], x, d / 2, 'zinc', 18)]
        for i in range(4): o.append(bend(box((0, 0, 0), (0.10, 0.004, 0.235), 'zinc', (0, 0, 22)), lambda a, y, c, i=i: (x + a * math.cos(i * math.pi / 2) + (c + 0.16) * math.sin(i * math.pi / 2), h - 0.032 + y, d / 2 - a * math.sin(i * math.pi / 2) + (c + 0.16) * math.cos(i * math.pi / 2))))
        for q in (0.10, 0.17, 0.24, 0.30): o.append(tube([(x + math.cos(2 * math.pi * i / 28) * q, h + 0.004, d / 2 + math.sin(2 * math.pi * i / 28) * q) for i in range(28)], 0.003, 'zinc', 4, True))
        for a in (0, math.pi / 2): o.append(tube([(x - math.cos(a) * 0.31, h + 0.004, d / 2 - math.sin(a) * 0.31), (x + math.cos(a) * 0.31, h + 0.004, d / 2 + math.sin(a) * 0.31)], 0.004, 'zinc', 5))
    for i in range(14): o.append(bx(-hx + 0.12, -0.06, 0.19 + i * 0.053, 0.225 + i * 0.053, d - 0.052, d - 0.040, 'peint.gris', 0.002, (-32, 0, 0)))
    o += [bx(0.02, hx - 0.10, 0.18, 0.90, d - 0.051, d - 0.042, 'peint.gris', 0.004), *[screw((x, y, d - 0.042), 0.008, 'z', 1, h=0.004) for x in (0.05, hx - 0.13) for y in (0.21, 0.87)], bx(0.50, 0.63, 0.66, 0.80, d - 0.043, d - 0.0405, 'laque.jaune', 0), bx(hx - 0.06, hx + 0.12, 0.10, 0.34, 0.30, 0.54, 'zinc', 0.006), tube([(hx - 0.06, 0.62, 0.72), (hx + 0.05, 0.62, 0.72), (hx + 0.08, 0.58, 0.72), (hx + 0.08, 0.0, 0.72)], 0.022, 'caoutchouc', 10), tube([(hx - 0.06, 0.70, 0.80), (hx + 0.03, 0.70, 0.80), (hx + 0.05, 0.66, 0.80), (hx + 0.05, 0.0, 0.80)], 0.010, 'cuivre' if 'cuivre' in LOOKS else 'copper', 8)]
    return o, None


def water_tank():
    c = coats('peint.bleu', 'zinc', 'peint.noir'); z = 0.75; o = legs(-0.62, 0.62, 0.13, 1.37, 0.47, 0.08, 'rouille', 1.0)
    o += [bx(-0.68, 0.68, 0.46, 0.52, 0.07 + i * 0.195, 0.24 + i * 0.195, 'brut.x', 0.005) for i in range(7)]
    for q in ((-0.58, 0.17, 0.58, 0.17), (-0.58, 1.33, 0.58, 1.33)): o += [tube([(q[0], 0.05, q[1]), (q[2], 0.43, q[3])], 0.012, 'rouille', 6), tube([(q[0], 0.43, q[1]), (q[2], 0.05, q[3])], 0.012, 'rouille', 6)]
    p = [(0.52, 0), (0.52, 0.65), (0.54, 0.66)]
    for y in (0.80, 1.08, 1.36, 1.64): p += [(y - 0.03, 0.66), (y - 0.012, 0.672), (y + 0.012, 0.672), (y + 0.03, 0.66)]
    p += [(1.76, 0.66), (1.80, 0.64), (1.885, 0.36), (1.895, 0.22), (1.93, 0.22), (1.94, 0.21), (1.95, 0.10), (1.95, 0)]
    o += [turn(p, 0, z, 'teinte', 44), tube([(0.30, 0.60, z + 0.58), (0.30, 0.60, z + 0.70), (0.30, 0.54, z + 0.715), (0.30, 0.0, z + 0.715)], 0.022, 'zinc', 10), turned_z([(z + 0.70, 0), (z + 0.70, 0.03), (z + 0.735, 0.03), (z + 0.735, 0)], 0.30, 0.60, 'laiton', 12), tube([(-0.25, 1.80, z - 0.50), (-0.25, 1.92, z - 0.55), (-0.25, 1.86, z - 0.70), (-0.25, 0, z - 0.72)], 0.016, 'zinc', 8)]
    for s in (-1, 1): o.append(tube([(s * 0.17 - 0.35, 0.0, z + 0.71), (s * 0.17 - 0.35, 1.80, z + 0.71)], 0.012, 'zinc', 8))
    o += [cyl((-0.35, 0.25 + i * 0.28, z + 0.71), 0.010, 0.34, 'x', 8, 'zinc') for i in range(6)]
    return o, c


def vent():
    z = 0.25; o = []
    for r in range(7):
        for sx, sz, w, d in ((0, 0, 1, 0), (0, 1, 1, 0), (0, 0, 0, 1), (1, 0, 0, 1)):
            for i in range(2):
                j = 0.215 * i + (0.0 if (r + d) % 2 else 0.0)
                off = 0.10 if (r % 2 == 0) == bool(w) else 0.0
                if w: o.append(bx(-0.22 + off * (1 - i) * 0 + i * 0.222, -0.004 + i * 0.222, 0.002 + r * 0.071, 0.068 + r * 0.071, 0.03 + sz * 0.33, 0.14 + sz * 0.33, 'brique', 0.003))
                elif i == 0: o.append(bx(-0.22 + sx * 0.33, -0.11 + sx * 0.33, 0.002 + r * 0.071, 0.068 + r * 0.071, 0.143, 0.357, 'brique', 0.003))
    o += [bx(-0.214, 0.214, 0, 0.495, 0.036, 0.464, 'beton', 0), bevel(front([(-0.25, 0.50), (0.25, 0.50), (0.25, 0.535), (0.10, 0.565), (-0.10, 0.565), (-0.25, 0.535)], 0, 0.5, 'beton'), 0.006), turn([(0.55, 0), (0.55, 0.115), (0.57, 0.105), (0.72, 0.100), (0.72, 0.094), (0.60, 0.092), (0.60, 0)], 0, z, 'zinc', 24)]
    for i in range(3): a = R(120 * i); o.append(tube([(math.sin(a) * 0.098, 0.66, z + math.cos(a) * 0.098), (math.sin(a) * 0.13, 0.75, z + math.cos(a) * 0.13)], 0.006, 'zinc', 6))
    o.append(turn([(0.735, 0.0), (0.735, 0.165), (0.742, 0.168), (0.79, 0.05), (0.80, 0)], 0, z, 'zinc', 24))
    return o, None


def solar():
    hx = 1.05; o = []
    pane = [bx(-hx, hx, -0.018, 0.018, -0.62, 0.62, 'zinc', 0.003)]
    for i in range(12):
        for k in range(6): pane.append(box((-hx + 0.030 + 0.085 + i * 0.1700, 0.0185, -0.50 + k * 0.198), (0.164, 0.0016, 0.192), 'solaire'))
    for i in range(12):
        for q in (-0.04, 0.04): pane.append(box((-hx + 0.115 + i * 0.17 + q, 0.0197, 0), (0.0018, 0.0006, 1.18), 'zinc'))
    for p in pane: o.append(rotate(bend(p, lambda x, y, z: (x, y + 0.52, z + 0.57)), (0, 0.52, 0.57), (36, 0, 0)))
    for x in (-hx + 0.22, hx - 0.22): o += [bx(x - 0.02, x + 0.02, 0, 0.84, 0.10, 0.14, 'zinc', 0.002), bx(x - 0.02, x + 0.02, 0, 0.17, 1.02, 1.06, 'zinc', 0.002), bx(x - 0.02, x + 0.02, 0.015, 0.05, 0.05, 1.10, 'zinc', 0.002), tube([(x, 0.04, 0.60), (x, 0.70, 0.13)], 0.012, 'zinc', 6), bx(x - 0.12, x + 0.12, 0, 0.06, 0.02, 0.22, 'beton', 0.008), bx(x - 0.12, x + 0.12, 0, 0.06, 0.94, 1.12, 'beton', 0.008)]
    return o, None


def clothesline(l):
    hx, h = 1.2, 1.8; rng = random.Random(l + 21); o = []
    for x in (-hx + 0.025, hx - 0.025): o += [turn([(0, 0), (0, 0.025), (h, 0.022), (h, 0)], x, 0.105, 'zinc', 14), bx(x - 0.09, x + 0.09, 0, 0.03, 0.015, 0.195, 'beton', 0.006), bx(x - 0.012, x + 0.012, h - 0.05, h - 0.03, -0.02, 0.23, 'zinc', 0.003)]
    for z in (0.02, 0.19): o.append(tube([(-hx + 0.025 + 2.35 * i / 8, h - 0.04 - 0.05 * math.sin(math.pi * i / 8), z) for i in range(9)], 0.0025, 'papier', 4))
    x = -hx + 0.18
    while x < hx - 0.55:
        w, t, m = rng.uniform(0.34, 0.66), rng.uniform(0.55, 1.05), rng.choice(['tissu.draps', 'tissu.bleu', 'tissu.rouge', 'tissu.beige', 'tissu.vert'])
        y0 = h - 0.04 - 0.05 * math.sin(math.pi * (x + w / 2 + hx) / 2.4); nx, ny = 14, 8; v, f = [], []; ph = rng.uniform(0, 6)
        for j in range(ny + 1):
            for i in range(nx + 1):
                a, b = i / nx, j / ny
                v.append((x + a * (w - 0.06) + 0.01 * math.sin(b * 5 + ph), y0 - b * t - 0.012 * math.sin(math.pi * 3 * a) * (1 - b), 0.19 + (0.012 + 0.030 * b) * math.sin(a * 14 + ph + b * 1.5) + 0.03 * b * math.sin(ph)))
        for j in range(ny):
            for i in range(nx): q = j * (nx + 1) + i; f.append((q, q + 1, q + nx + 2, q + nx + 1))
        s = atelier._obj('linge', v, f, m); k = s.modifiers.new('e', 'SOLIDIFY'); k.thickness = 0.003; o.append(apply(s))
        for q in (0.12, 0.88): o.append(bx(x + q * (w - 0.06) - 0.005, x + q * (w - 0.06) + 0.005, y0 - 0.035, y0 + 0.025, 0.180, 0.200, 'brut.y', 0.002))
        x += w
    return o, None


# Nom : (dessin, taille de texture, formes différentes selon l'aspect)
K = dict(Bed=(bed, 1024), DoubleBed=(double_bed, 1024), Wardrobe=(wardrobe, 1024), Nightstand=(nightstand, 512), Sofa=(lambda: sofa(2), 1024), Armchair=(lambda: sofa(1), 1024), CoffeeTable=(coffee_table, 512), Television=(television, 1024), Bookcase=(bookcase, 1024),
         DiningTable=(dining_table, 1024), Chair=(chair, 512), Counter=(counter, 1024), Sink=(sink, 1024), Stove=(stove, 1024), Fridge=(fridge, 512), Bath=(bath, 1024), Basin=(basin, 512), Toilet=(toilet, 512), Washer=(washer, 512), Plant=(plant, 512),
         Desk=(desk, 1024), OfficeChair=(office_chair, 512), FilingCabinet=(filing_cabinet, 512), Rack=(rack, 1024), Till=(till, 1024), Workbench=(workbench, 1024), Drum=(drum, 512), Pallet=(pallet, 1024, 3), Boxes=(boxes, 512, 3), Shelving=(shelving, 1024),
         Bench=(bench, 512), Bin=(bin_, 512), Dumpster=(dumpster, 1024), Hydrant=(hydrant, 512), StreetSign=(street_sign, 512, 3), StopSign=(stop_sign, 512), BusShelter=(bus_shelter, 1024), Bollard=(bollard, 256), Cabinet=(cabinet, 512), Planter=(planter, 1024), BinBags=(bin_bags, 512),
         Mailbox=(mailbox, 512), Cone=(cone, 256), Bicycle=(bicycle, 512), Woodpile=(woodpile, 1024), GasBottles=(gas_bottles, 512), Litter=(litter, 256, 3), Manhole=(manhole, 512), RoofUnit=(roof_unit, 1024), WaterTank=(water_tank, 1024), Vent=(vent, 512), SolarPanel=(solar, 512), Clothesline=(clothesline, 512, 3), RoadSign=(road_sign, 512, 3), ClosedSign=(closed_sign, 512, 3),
         NameSign=(name_sign((('RUE DU', 'MOULIN'), ('RUE DES', 'TANNEURS'), ('RUE DE LA', 'GARE'))), 512, 3), NameSign2=(name_sign((('RUE DU', 'PONT VIEUX'), ('RUE DES', 'TILLEULS'), ('RUE DU', 'MARCHE'))), 512, 3))


# Ce qui est posé dessus tombe quand on pousse ou renverse le meuble (FurnitureMover) : maillages à part, même texture.
TABLES = dict(Nightstand=0.5, CoffeeTable=0.42, DiningTable=0.76, Desk=0.75, Television=0.48, Bookcase=None, Rack='objet')  # hauteur du plateau ; None : ce qui a la taille d'un livre ; 'objet' : marqué par le dessin


def split(kind, parts):
    """Sépare le meuble de chaque objet posé dessus : des pièces qui se touchent font un objet."""
    top_ = TABLES[kind]
    def span(o):
        c = [v.co for v in o.data.vertices]
        return [min(v[i] for v in c) for i in range(3)], [max(v[i] for v in c) for i in range(3)]
    bare, loose = [], []
    for o in parts:
        lo, hi = span(o)
        if top_ == 'objet': on = 'objet' in o
        elif top_ is not None: on = lo[2] > top_ - 0.006 and o['mat'].split('.')[0] != 'chene'
        else: on = hi[0] - lo[0] < 0.30 and hi[2] - lo[2] < 0.32 and hi[1] - lo[1] < 0.27 and lo[1] > 0.03
        (loose if on else bare).append((o, lo, hi))
    things = []
    while loose:
        one = [loose.pop(0)]; more = True
        while more:
            more = False
            for l in loose[:]:
                if any(all(l[1][i] < q[2][i] + 0.003 * (1 if i == 2 else -0.3) and q[1][i] < l[2][i] + 0.003 * (1 if i == 2 else -0.3) for i in range(3)) for q in one): one.append(l); loose.remove(l); more = True
        things.append([q[0] for q in one])
    return [b[0] for b in bare], things


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    names = [a for a in args if a != 'essai'] or list(K)
    if names == ['tout']: names = list(K)
    if names[0].startswith('part'): i, n = map(int, names[0][4:].split('/')); names = list(K)[i::n]
    for a in names:
        fn, size, *var = K[a]
        for l in range(var[0] if var else 1):
            clean()
            try:
                o, c = fn(l) if var else fn()
                n = f'Meuble_{a}' + (f'{l}' if var else '')
                if a in TABLES:
                    bare, things = split(a, o)
                    Piece('Furniture/' + a, *bare)
                    for i, t in enumerate(things): Piece(f'Furniture/{a}_objet{i}', *t)
                    print(a, len(things), 'objets posés')
                else: Piece(f'Furniture/{a}' + (f'_{l}' if var else ''), *o)
                make(n, size, bake_it=not trial, coats=c, samples=16, views=[dict(yaw=28, pitch=16)], res=(960, 720))
            except Exception as e:
                import traceback; print('ERREUR', a, l); traceback.print_exc()


if __name__ == '__main__': main()
