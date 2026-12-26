"""Mobilier du pas de tir : établi, caisse de cartouches, râteliers, casiers, cibles, tableau des scores, bouton, sacs de sable.
Mêmes places et mêmes tailles que SceneBuilder.cs et RangeDecor.cs (le joueur regarde vers +z : la face des meubles est en −z).
  bl.sh stand.py [Bench …] [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

ATELIER.update(zoom=0.06, edge=0.0040, round=0.0026)
look('tole', (0.075, 0.088, 0.062), 0.46, 0.10, wear=0.75, worn=(0.26, 0.255, 0.24), grain=0.00012, scale=1400, var=0.16)
look('clair', (0.34, 0.345, 0.315), 0.52, wear=0.5, worn=(0.20, 0.19, 0.17), grain=0.0001, var=0.12)
look('noir', (0.026, 0.027, 0.029), 0.50, 0.45, wear=0.65, worn=(0.26, 0.26, 0.26), grain=0.0001, scale=2200, var=0.2)
look('blanc', (0.56, 0.555, 0.53), 0.46, wear=0.5, worn=(0.22, 0.20, 0.18), grain=0.0001, var=0.10)
look('impact', (0.17, 0.165, 0.16), 0.42, 0.9, wear=0.6, worn=(0.42, 0.42, 0.41), grain=0.0002, var=0.35)
look('rougevif', (0.55, 0.020, 0.014), 0.30, wear=0.2, worn=(0.60, 0.20, 0.16), grain=0.0, var=0.08)
look('orangevif', (0.72, 0.19, 0.014), 0.50, wear=0.3, worn=(0.24, 0.22, 0.20), grain=0.0001, var=0.10)
look('sablebag', (0.300, 0.235, 0.145), 0.96, cloth=1, wear=0.12, grain=0.0012, scale=950, var=0.22)
look('ficelle', (0.42, 0.35, 0.23), 0.9, wear=0.0, grain=0.0003, var=0.15)


def cs(x, y, z, sx, sy, sz, mat, b=0.003, rot=(0, 0, 0), seg=1):
    return bx(x - sx / 2, x + sx / 2, y - sy / 2, y + sy / 2, z - sz / 2, z + sz / 2, mat, b, rot, seg)


def bolt(at, r=0.008, axis='z', out=-1, mat='zinc'):
    d = {'x': (out, 0, 0), 'y': (0, out, 0), 'z': (0, 0, out)}[axis]
    a = tuple(p + 0.002 * q for p, q in zip(at, d))
    return [cyl(a, r * 1.5, 0.0035, axis, 14, mat), cyl(tuple(p + 0.005 * q for p, q in zip(at, d)), r, 0.007, axis, 6, mat)]


def tag(x, y, z, w, h=0.026):
    """Porte-étiquette sombre à rebords, face vers −z."""
    return [cs(x, y, z, w, h, 0.003, 'noir', 0.001), cs(x, y + h / 2, z - 0.002, w, 0.003, 0.004, 'zinc', 0), cs(x, y - h / 2, z - 0.002, w, 0.003, 0.004, 'zinc', 0)]


def plank(x0, x1, y0, y1, z0, z1, mat='brut.x', seed=0):
    """Planche : arêtes mangées, léger gauchissement."""
    o = bx(x0, x1, y0, y1, z0, z1, mat, 0)
    slice_z(o, *[lerp(x0, x1, (i + 1) / 8) for i in range(7)], axis='x')
    bend(o, lambda x, y, z: (x, y + 0.0018 * mnoise.noise(Vector((x * 3, seed * 7.1, z * 9))), z + 0.0022 * mnoise.noise(Vector((x * 2.2, seed * 3.7 + 5, 0)))))
    return bevel(o, 0.0045, 2)


def lerp(a, b, t): return a + (b - a) * t


def bench():
    o = [plank(-1.3, 1.3, 0.85, 0.90, 0.05 + p * 0.1517, 0.05 + p * 0.1517 + 0.146, seed=p) for p in range(4)]
    for p in range(4):
        for x in (-1.18, 0.0, 1.18):
            for d in (-0.035, 0.035): o.append(lathe([(0.8985, 0), (0.8985, 0.0085), (0.9012, 0.0075), (0.9018, 0)], (x, 0, 0.05 + 0.073 + p * 0.1517 + d), 'y', 12, 'zinc'))
    def angle(x0, x1, y, z, s):  # cornière
        return [bx(x0, x1, y - 0.04, y, z - 0.002, z + 0.002, 'tole', 0.001), bx(x0, x1, y - 0.004, y, min(z, z + s * 0.04), max(z, z + s * 0.04), 'tole', 0.001)]
    o += angle(-1.25, 1.25, 0.85, 0.075, 1) + angle(-1.25, 1.25, 0.85, 0.625, -1)
    for x in (-1.18, 1.18):
        for z in (0.11, 0.59):
            leg = bx(x - 0.025, x + 0.025, 0.012, 0.85, z - 0.025, z + 0.025, 'tole', 0.005, seg=2)
            o += [leg, bx(x - 0.055, x + 0.055, 0, 0.012, z - 0.055, z + 0.055, 'tole', 0.002)]
            for a, b in ((-0.04, -0.04), (0.04, 0.04)): o += bolt((x + a, 0.012, z + b), 0.007, 'y', 1)
            for y in (0.80, 0.30): o += bolt((x, y, z - 0.026 if z < 0.3 else z + 0.026), 0.007, 'z', -1 if z < 0.3 else 1)
            g = side([(z, 0.70), (z + (0.13 if z < 0.3 else -0.13), 0.845), (z, 0.845)], x - 0.003, x + 0.003, 'tole'); o.append(g)  # gousset
        o += [bx(x - 0.018, x + 0.018, 0.18, 0.215, 0.13, 0.57, 'tole', 0.003), bx(x - 0.018, x + 0.018, 0.80, 0.835, 0.13, 0.57, 'tole', 0.003)]
    o += [plank(-1.15, 1.15, 0.222, 0.246, 0.125 + i * 0.156, 0.125 + i * 0.156 + 0.150, seed=9 + i) for i in range(3)]
    o += [bx(-1.16, 1.16, 0.185, 0.220, z - 0.016, z + 0.016, 'tole', 0.003) for z in (0.12, 0.58)]
    Piece('Range/Bench', *o)
    return 'Stand_Etabli', 2048


def crate():
    """Bac à cartouches ouvert, couvercle ôté : parois embouties, poignées, charnières, cartouches rangées dans un bloc."""
    w, h, d, t = 0.40, 0.16, 0.26, 0.008
    body = bevel(bx(-w / 2, w / 2, 0, h, -d / 2, d / 2, 'tole', 0), 0.012, 3)
    cut(body, bevel(bx(-w / 2 + t, w / 2 - t, t, h + 0.1, -d / 2 + t, d / 2 - t, 'tole', 0), 0.010, 2))
    for s in (-1, 1):  # nervures embouties, vers l'intérieur
        cut(body, bevel(bx(-0.15, 0.15, 0.022, 0.040, s * (d / 2 - 0.0025), s * (d / 2 + 0.03), 'tole', 0), 0.002))
        cut(body, bevel(bx(s * (w / 2 - 0.0025), s * (w / 2 + 0.03), 0.022, 0.040, -0.09, 0.09, 'tole', 0), 0.002))
    o = [body]
    rim = bevel(bx(-w / 2 - 0.004, w / 2 + 0.004, h - 0.012, h, -d / 2 - 0.004, d / 2 + 0.004, 'tole', 0), 0.003)
    cut(rim, bx(-w / 2 + t, w / 2 - t, h - 0.05, h + 0.05, -d / 2 + t, d / 2 - t, 'tole', 0)); o.append(rim)
    for s in (-1, 1):
        x = s * (w / 2)
        o += [tube([(x, h - 0.045, -0.055), (x + s * 0.020, h - 0.050, -0.050), (x + s * 0.024, h - 0.055, 0), (x + s * 0.020, h - 0.050, 0.050), (x, h - 0.045, 0.055)], 0.0045, 'zinc', 8)]
        for z in (-0.055, 0.055): o += [cs(x + s * 0.003, h - 0.045, z, 0.006, 0.030, 0.026, 'tole', 0.002)]
        o += [cyl((s * 0.12, h - 0.006, d / 2 + 0.008), 0.0055, 0.050, 'x', 10, 'zinc'), cs(s * 0.12, h - 0.030, d / 2 + 0.003, 0.040, 0.044, 0.004, 'tole', 0.001)]
    o += [cs(0, h - 0.030, -d / 2 - 0.004, 0.034, 0.050, 0.006, 'zinc', 0.002), tube([(-0.014, h - 0.012, -d / 2 - 0.009), (-0.014, h - 0.040, -d / 2 - 0.012), (0.014, h - 0.040, -d / 2 - 0.012), (0.014, h - 0.012, -d / 2 - 0.009)], 0.0022, 'zinc', 6)]
    foam = bx(-w / 2 + t, w / 2 - t, t, 0.062, -d / 2 + t, d / 2 - t, 'plastique', 0.002); o.append(foam)
    for ix in range(10):
        for iz in range(6):
            x, z = -w / 2 + 0.035 + ix * 0.0367, -d / 2 + 0.035 + iz * 0.038
            if (ix, iz) in ((9, 0), (8, 0), (9, 1), (4, 0)): continue
            o.append(lathe([(0.055, 0.0064), (0.077, 0.0062), (0.0815, 0.0042), (0.086, 0.0042)], (x, 0, z), 'y', 10, 'brass'))
            o.append(lathe([(0.0855, 0.0040), (0.094, 0.0036), (0.103, 0.0012), (0.104, 0)], (x, 0, z), 'y', 8, 'copper'))
    LOOKS['brass'].update(scale=2400); LOOKS['copper'].update(scale=2400)
    Piece('Range/AmmoCrate', *o)
    return 'Stand_Caisse', 1024


GRIPS = [('Pistol', 0, 0.80, 0.12, 0.022), ('Smg', 0, 0.274, 0.19, 0.029), ('Carbine', 1, 0.314, 0.18, 0.032), ('Rifle', 2, 0.314, 0.30, 0.032), ('Dmr', 3, 0.314, 0.30, 0.032), ('Shotgun', 4, 0.314, 0.60, 0.024), ('Sniper', 5, 0.374, 0.30, 0.032)]


def rack():
    F, PZ, SH, TOP, W = -0.10, 0.24, 0.55, 1.80, 6 * 0.26 + 0.06
    h = W / 2
    o = [bx(-h + 0.03, h - 0.03, 0, 0.08, F + 0.03, PZ + 0.02, 'noir', 0.003), bx(-h, h, 0.08, SH - 0.032, F + 0.012, PZ + 0.03, 'tole', 0.004)]
    o.append(bevel(bx(-h - 0.01, h + 0.01, SH - 0.031, SH - 0.009, F - 0.006, PZ + 0.036, 'noir', 0), 0.005, 2))
    mat = bx(-h + 0.025, h - 0.025, SH - 0.010, SH, F + 0.025, PZ + 0.005, 'caoutchouc', 0.002)
    for i in range(int((W - 0.08) / 0.018)): cut(mat, bx(-h + 0.045 + i * 0.018, -h + 0.050 + i * 0.018, SH - 0.0022, SH + 0.01, F + 0.035, PZ - 0.005, 'caoutchouc', 0)) if i % 1 == 0 else None
    o.append(mat)
    for c in range(3):  # portes à lamelles d'aération, charnières, poignée encastrée
        x = (c - 1) * W / 3
        d = bevel(bx(x - W / 6 + 0.006, x + W / 6 - 0.006, 0.095, SH - 0.045, F - 0.012, F + 0.012, 'tole', 0), 0.003, 2)
        for i in range(5): cut(d, bx(x - 0.09, x + 0.09, 0.155 + i * 0.017, 0.161 + i * 0.017, F - 0.05, F - 0.002, 'dark', 0))
        cut(d, bevel(bx(x + W / 6 - 0.085, x + W / 6 - 0.045, 0.31, 0.42, F - 0.05, F - 0.002, 'noir', 0), 0.004))
        o += [d, bx(x + W / 6 - 0.080, x + W / 6 - 0.050, 0.325, 0.405, F - 0.016, F - 0.008, 'noir', 0.003), cyl((x + W / 6 - 0.065, 0.445, F - 0.014), 0.009, 0.008, 'z', 16, 'zinc')]
        for y in (0.16, 0.44): o.append(cyl((x - W / 6 + 0.012, y, F - 0.012), 0.006, 0.05, 'y', 10, 'zinc'))
    for s in (-1, 1): o.append(bevel(bx(s * h, s * (h - 0.04), SH - 0.01, TOP, PZ - 0.03, PZ + 0.03, 'tole', 0), 0.005, 2))
    # Panneau à trous.
    pan = bx(-h + 0.03, h - 0.03, SH - 0.01, TOP, PZ + 0.004, PZ + 0.020, 'clair', 0.001)
    o.append(pan)
    holes = []
    for i in range(38):
        for k in range(30): holes.append((-h + 0.06 + i * 0.0405, SH + 0.05 + k * 0.0405))
    v, f = [], []
    for (x, y) in holes:
        n = len(v); v += [(x + 0.0052 * math.cos(math.pi * k / 4), y + 0.0052 * math.sin(math.pi * k / 4), PZ + 0.0034) for k in range(8)]; f.append(tuple(range(n, n + 8)))
    dots = atelier._obj('trous', v, f, 'dark')
    if sum(p.normal.y for p in dots.data.polygons) > 0: dots.data.flip_normals()
    o.append(dots)
    o.append(bevel(bx(-h - 0.005, h + 0.005, TOP, TOP + 0.024, PZ - 0.038, PZ + 0.038, 'noir', 0), 0.005, 2))
    for s in (-1, 1):
        for y in (0.62, 1.20, 1.74): o += bolt((s * (h - 0.02), y, PZ - 0.030), 0.007)
    for name, col, back, up, half in GRIPS:
        gx, gy = (col - 2.5) * 0.26, SH + back
        tip = 0.035 if name == 'Pistol' else 0.045
        y = gy + up
        o += [bevel(bx(gx - half - 0.028, gx + half + 0.028, y - 0.028, y + 0.028, PZ - 0.008, PZ + 0.004, 'noir', 0), 0.003)]
        for s in (-1, 1):
            x = gx + s * (half + 0.0075)
            o += [tube([(x, y, PZ), (x, y, tip + 0.05), (x, y, tip + 0.008), (x + s * 0.004, y + 0.006, tip - 0.004), (x + s * 0.006, y + 0.016, tip - 0.006)], 0.0042, 'zinc', 8), tube([(x, y, PZ - 0.05), (x, y, tip + 0.004)], 0.0064, 'caoutchouc', 10)]
            o += bolt((gx + s * (half + 0.018), y - 0.016, PZ - 0.008), 0.004)
        if name == 'Pistol':
            o += [bx(gx - 0.05, gx + 0.05, gy - 0.070, gy - 0.062, 0.015, PZ, 'noir', 0.002), bx(gx - 0.045, gx + 0.045, gy - 0.0620, gy - 0.0590, 0.02, PZ - 0.015, 'caoutchouc', 0.001)]
            for s in (-1, 1): o.append(side([(PZ, gy - 0.07), (PZ, gy - 0.15), (0.10, gy - 0.07)], gx + s * 0.040, gx + s * 0.044, 'noir'))
            o += tag(gx, gy + 0.22, PZ + 0.0035 - 0.001, 0.17, 0.034)
        else: o += [bx(gx - 0.035, gx - 0.028, SH - 0.001, SH + 0.028, F + 0.05, 0.16, 'caoutchouc', 0.002), bx(gx + 0.028, gx + 0.035, SH - 0.001, SH + 0.028, F + 0.05, 0.16, 'caoutchouc', 0.002)]
    Piece('Range/WeaponRack', *o)
    return 'Stand_Ratelier', 2048


def magrack():
    P, LOW, RH, BZ, deep = 0.32, 0.74, 0.345, 0.075, 0.15
    wide, span, TOP = P - 0.03, 2 * P, LOW + 2 * RH + 0.27
    o = [bevel(bx(-span / 2, span / 2, 0, 0.012, BZ - 0.18, BZ + 0.22, 'tole', 0), 0.004), bx(-span / 2 + 0.05, span / 2 - 0.05, 0.012, 0.05, BZ + 0.005, BZ + 0.065, 'tole', 0.004)]
    for s in (-1, 1):
        o += [bevel(bx(s * P / 2 - 0.022, s * P / 2 + 0.022, 0.01, TOP, BZ + 0.015, BZ + 0.055, 'tole', 0), 0.005, 2), side([(BZ + 0.05, 0.012), (BZ + 0.20, 0.012), (BZ + 0.05, 0.22)], s * P / 2 - 0.003, s * P / 2 + 0.003, 'tole'), side([(BZ + 0.02, 0.012), (BZ - 0.16, 0.012), (BZ + 0.02, 0.18)], s * P / 2 - 0.003, s * P / 2 + 0.003, 'tole')]
        o += [cyl((s * (span / 2 - 0.05), 0.006, z), 0.018, 0.012, 'y', 16, 'caoutchouc') for z in (BZ - 0.15, BZ + 0.19)]
        o += [bevel(bx(s * P / 2 - 0.024, s * P / 2 + 0.024, TOP, TOP + 0.008, BZ + 0.013, BZ + 0.057, 'caoutchouc', 0), 0.003)]
    for r in range(3):
        y = LOW + r * RH + 0.14
        o.append(bevel(bx(-span / 2 + 0.02, span / 2 - 0.02, y - 0.018, y + 0.018, BZ + 0.006, BZ + 0.018, 'noir', 0), 0.002))
        for s in (-1, 1): o += bolt((s * P / 2, y, BZ + 0.006), 0.005) if False else []
        for c in (-1, 1):
            x, t = c * P / 2, LOW + r * RH
            tray = bevel(bx(x - wide / 2, x + wide / 2, t - 0.015, t + 0.065, -deep / 2 - 0.004, deep / 2, 'tole', 0), 0.003, 2)
            cut(tray, bx(x - wide / 2 + 0.005, x + wide / 2 - 0.005, t - 0.004, t + 0.2, -deep / 2 + 0.001, deep / 2 + 0.05, 'tole', 0))
            cut(tray, bx(x - wide, x + wide, t + 0.025, t + 0.2, -deep / 2 - 0.05, -deep / 2 + 0.004, 'tole', 0))
            for s in (-1, 1): cut(tray, side([(-deep / 2 - 0.02, t + 0.025), (-deep / 2 - 0.02, t + 0.2), (0.03, t + 0.2)], x + s * (wide / 2 - 0.02), x + s * (wide / 2 + 0.02), 'tole'))
            o += [tray, bx(x - wide / 2 + 0.008, x + wide / 2 - 0.008, t - 0.004, t, -deep / 2 + 0.006, deep / 2 - 0.004, 'caoutchouc', 0.001)]
            back = bevel(bx(x - wide / 2, x + wide / 2, t - 0.015, t + 0.245, BZ - 0.004, BZ + 0.004, 'clair', 0), 0.002)
            for k in range(3): cut(back, bevel(bx(x - 0.10 + k * 0.075, x - 0.05 + k * 0.075, t + 0.205, t + 0.220, BZ - 0.02, BZ + 0.02, 'dark', 0), 0.004, 2))
            o += [back] + tag(x, t + 0.004, -deep / 2 - 0.0035 + 0.001, wide - 0.012, 0.030)
            for s in (-1, 1): o += bolt((x + s * 0.12, t + 0.14, BZ - 0.004), 0.004)
    Piece('Range/MagazineRack', *o)
    return 'Stand_Chargeurs', 2048


def locker(name, columns, rows):
    W, D, LOW, RH, ZC = columns * 0.55 + 0.04, 0.30, 0.80, 0.26, 0.05
    TOP, F, h = LOW + rows * RH, ZC - D / 2, W / 2
    BK = ZC + D / 2
    o = [bx(-h + 0.02, h - 0.02, 0, 0.07, F + 0.03, BK - 0.01, 'noir', 0.002), bx(-h, h, 0.07, LOW, F + 0.014, BK, 'tole', 0.004)]
    n = columns * 1 + (1 if columns == 1 else 1)
    dw = W / (2 if columns > 1 else 1)
    for c in range(2 if columns > 1 else 1):  # tiroirs, puis porte
        x0, x1 = -h + c * dw + 0.006, -h + (c + 1) * dw - 0.006
        for a, b in ((0.085, 0.42), (0.428, 0.60), (0.608, 0.786)):
            d = bevel(bx(x0, x1, a, b, F - 0.006, F + 0.016, 'tole', 0), 0.003, 2)
            y = (a + b) / 2 if b - a < 0.2 else b - 0.06
            cut(d, bevel(bx((x0 + x1) / 2 - 0.065, (x0 + x1) / 2 + 0.065, y - 0.018, y + 0.018, F - 0.05, F + 0.006, 'noir', 0), 0.004))
            o += [d, bevel(bx((x0 + x1) / 2 - 0.060, (x0 + x1) / 2 + 0.060, y + 0.004, y + 0.016, F - 0.010, F + 0.006, 'noir', 0), 0.003), cyl((x1 - 0.035, y, F - 0.008), 0.008, 0.008, 'z', 14, 'zinc')]
    o += [bx(-h, h, LOW, TOP, BK - 0.02, BK, 'tole', 0.002), bx(-h + 0.02, h - 0.02, LOW, TOP - 0.002, BK - 0.0245, BK - 0.018, 'clair', 0), bx(-h + 0.02, h - 0.02, LOW - 0.001, LOW + 0.003, F + 0.015, BK - 0.02, 'caoutchouc', 0)]
    for s in (-1, 1): o.append(bevel(bx(s * h, s * (h - 0.02), LOW - 0.001, TOP, F, BK, 'tole', 0), 0.003, 2))
    o.append(bevel(bx(-h - 0.01, h + 0.01, TOP, TOP + 0.03, F - 0.01, BK + 0.01, 'noir', 0), 0.006, 2))
    for r in range(1, rows):
        y = LOW + r * RH
        o += [bevel(bx(-h + 0.02, h - 0.02, y - 0.01, y + 0.008, F + 0.008, BK - 0.02, 'clair', 0), 0.002), bx(-h + 0.03, h - 0.03, y + 0.007, y + 0.010, F + 0.02, BK - 0.03, 'caoutchouc', 0.0005)]
        o += tag(0, y, F + 0.0025, W - 0.045, 0.024)
    o += tag(0, LOW - 0.010, F + 0.0025, W - 0.045, 0.022) if False else []
    for c in range(1, columns): o.append(bevel(bx((c - columns / 2) * 0.55 - 0.0075, (c - columns / 2) * 0.55 + 0.0075, LOW, TOP, F + 0.01, BK - 0.02, 'noir', 0), 0.002))
    for s in (-1, 1):
        for r in range(rows): o += [cyl((s * (h - 0.0005), LOW + (r + 0.5) * RH, z), 0.006, 0.004, 'x', 12, 'zinc') for z in (F + 0.03, BK - 0.04)]
    Piece('Range/' + name, *o)
    return 'Stand_' + name, 2048 if columns > 1 else 1024


def target():
    """Pied lesté, plaque d'acier criblée d'impacts, mouche : trois pièces."""
    rng = random.Random(3)
    o = [bevel(bx(-0.35, 0.35, 0, 0.012, -0.175, 0.275, 'tole', 0), 0.003), bevel(bx(-0.030, 0.030, 0.01, 0.96, 0.020, 0.080, 'tole', 0), 0.005, 2)]
    for s in (-1, 1):
        o += [side([(0.05, 0.012), (0.26, 0.012), (0.05, 0.34)], s * 0.026 - 0.003, s * 0.026 + 0.003, 'tole'), bevel(bx(s * 0.15 - 0.09, s * 0.15 + 0.09, 0.012, 0.055, 0.10, 0.25, 'fonte', 0), 0.010, 2), tube([(s * 0.15 - 0.03, 0.052, 0.175), (s * 0.15 - 0.03, 0.085, 0.175), (s * 0.15 + 0.03, 0.085, 0.175), (s * 0.15 + 0.03, 0.052, 0.175)], 0.006, 'zinc', 8)]
        o += [y for a in (-0.13, 0.23) for y in bolt((s * 0.30, 0.012, a), 0.008, 'y', 1)]
        o += [cs(s * 0.19, 0.985, 0.03, 0.010, 0.070, 0.045, 'tole', 0.002)]
    o += [bevel(bx(-0.18, 0.18, 0.945, 0.995, -0.010 + 0.012, 0.070, 'tole', 0), 0.004), cyl((0, 1.0, 0.03), 0.0125, 0.42, 'x', 16, 'zinc'), cyl((-0.213, 1.0, 0.03), 0.020, 0.012, 'x', 6, 'zinc'), cyl((0.213, 1.0, 0.03), 0.020, 0.012, 'x', 6, 'zinc')]
    ring = [(0.09 + 0.022 * math.cos(a * 0.7), 1.0 + 0.022 * math.sin(a * 0.7), 0.03) for a in range(1)]
    o.append(tube([(0.06 + i * 0.0022, 1.0 + 0.020 * math.cos(i * 0.9), 0.03 + 0.020 * math.sin(i * 0.9)) for i in range(44)], 0.0026, 'zinc', 5))  # ressort
    Piece('Range/TargetStand', *o)
    p = bevel(front([(-0.30, 0.0, 0.03), (0.30, 0.0, 0.03), (0.30, 0.80, 0.05), (-0.30, 0.80, 0.05)], -0.015, 0.015, 'blanc', 4), 0.003, 2)
    pits = []
    for i in range(64):  # impacts : cratère peu profond à lèvre
        a, r = rng.uniform(0, 6.28), abs(rng.gauss(0, 0.17))
        x, y, s = r * math.cos(a), 0.45 + r * math.sin(a), rng.uniform(0.006, 0.013)
        if abs(x) > 0.27 or not 0.05 < y < 0.77: continue
        cut(p, lathe([(-0.0190, 0), (-0.0190, s * 1.15), (-0.0150, s), (-0.0128, s * 0.55), (-0.0122, 0)], (x, y, 0), 'z', 12, 'impact'))
    q = [p]
    for x in (-0.12, 0.12): q += [bevel(bx(x - 0.025, x + 0.025, -0.012, 0.075, 0.015, 0.024, 'tole', 0), 0.003), lathe([(x - 0.025, 0.0135), (x - 0.025, 0.022), (x + 0.025, 0.022), (x + 0.025, 0.0135), (x - 0.025, 0.0135)], (0, 0.0, 0.030), 'x', 18, 'tole')] + bolt((x, 0.05, 0.024), 0.006, 'z', 1)
    Piece('Range/TargetPlate', *q, at=(0, 1.0, 0))
    b = lathe([(-0.0012, 0), (-0.0012, 0.110), (0.0012, 0.110), (0.0012, 0)], (0, 0, 0), 'z', 40, 'orangevif')
    for i in range(12):
        a, r, s = rng.uniform(0, 6.28), rng.uniform(0, 0.10), rng.uniform(0.006, 0.012)
        cut(b, cyl((r * math.cos(a), r * math.sin(a), -0.0012), s, 0.0010, 'z', 10, 'impact'))
    Piece('Range/TargetBull', b, at=(0, 1.45, -0.017))
    return 'Stand_Cible', 2048


def scoreboard():
    f = bevel(bx(-0.385, 0.385, -0.21, 0.21, 0.008, 0.050, 'tole', 0), 0.010, 3)
    cut(f, bevel(bx(-0.352, 0.352, -0.177, 0.177, -0.05, 0.020, 'noir', 0), 0.004, 2))
    o = [f, bx(-0.350, 0.350, -0.175, 0.175, 0.016, 0.022, 'ecran', 0.001), bevel(bx(-0.30, 0.30, -0.15, 0.15, 0.045, 0.075, 'noir', 0), 0.012, 2)]
    for i in range(9): cut(o[2], bx(-0.22, 0.22, -0.10 + i * 0.024, -0.092 + i * 0.024, 0.068, 0.09, 'dark', 0))
    for s in (-1, 1):
        for u in (-1, 1): o += [cyl((s * 0.369, u * 0.194, 0.008), 0.006, 0.004, 'z', 12, 'zinc')]
    o += [bevel(bx(-0.022, 0.022, -0.345, -0.16, 0.050, 0.075, 'noir', 0), 0.005, 2), bevel(bx(-0.115, 0.115, -0.350, -0.338, -0.010, 0.150, 'noir', 0), 0.005, 2), side([(0.07, -0.338), (0.13, -0.338), (0.07, -0.24)], -0.004, 0.004, 'noir'),
          tube([(0.10, -0.12, 0.075), (0.12, -0.20, 0.100), (0.10, -0.30, 0.10), (0.06, -0.338, 0.13), (0.16, -0.345, 0.17)], 0.004, 'caoutchouc', 7)]
    Piece('Range/Scoreboard', *o)
    return 'Stand_Score', 1024


def button():
    b = bevel(bx(-0.075, 0.075, 0, 0.020, -0.075, 0.075, 'laque.jaune', 0), 0.006, 3)
    o = [b, lathe([(0.019, 0.034), (0.019, 0.056), (0.026, 0.055), (0.031, 0.050), (0.031, 0.043), (0.021, 0.040), (0.021, 0.034), (0.019, 0.034)], (0, 0, 0), 'y', 36, 'noir')]
    for x in (-0.06, 0.06):
        for z in (-0.06, 0.06): o.append(cut(lathe([(0.018, 0), (0.018, 0.0062), (0.0215, 0.0055), (0.0225, 0)], (x, 0, z), 'y', 14, 'zinc'), bx(x - 0.005, x + 0.005, 0.0212, 0.03, z - 0.0008, z + 0.0008, 'dark', 0)))
    o.append(tube([(0, 0.010, 0.074), (0, 0.010, 0.10), (0.01, 0.006, 0.14)], 0.006, 'caoutchouc', 8))
    Piece('Range/ResetBase', *o)
    Piece('Range/ResetCap', lathe([(-0.012, 0), (-0.012, 0.028), (0.004, 0.028), (0.0050, 0.0365), (0.0075, 0.0385), (0.0110, 0.0378), (0.0145, 0.0325), (0.0165, 0.022), (0.0172, 0.010), (0.0175, 0)], (0, 0, 0), 'y', 40, 'rougevif'), at=(0, 0.025, 0))
    return 'Stand_Bouton', 512


def sack(seed, mat='sablebag'):
    """Sac de sable rempli : flancs bombés, plis près de la couture, bouts cousus."""
    rng = random.Random(seed)
    L, H, W = 0.265, 0.075, 0.155
    n, m = 18, 16
    v, f = [], []
    for i in range(n + 1):
        t = -1 + 2 * i / n
        k = max(0.0, 1 - abs(t) ** 5.0)
        w, h = W * (0.80 + 0.20 * k ** 0.6), H * max(0.12, k ** 0.55)
        for j in range(m):
            a = 2 * math.pi * j / m
            c, s = math.cos(a), math.sin(a)
            x, y, z = t * L, math.copysign(abs(s) ** 0.75, s) * h, math.copysign(abs(c) ** 0.62, c) * w
            fold = math.sin(a * 7 + seed) * 0.006 * max(0, abs(t) - 0.55) / 0.45
            g = mnoise.noise(Vector((x * 9 + seed * 3, y * 9, z * 9))) * 0.012 + fold
            v.append((x, max(-H * 0.80, y * (1 + g * 6) - 0.006 * (1 - k)), z * (1 + g * 2)))
    for i in range(n):
        for j in range(m): f.append((i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j))
    f += [tuple(range(m))[::-1], tuple(range(n * m, (n + 1) * m))]
    o = [atelier._obj('sac', v, f, mat)]
    for s in (-1, 1): o.append(bend(bx(s * (L - 0.004), s * (L + 0.020), -0.006, 0.004, -W * 0.80, W * 0.80, mat, 0.002), lambda x, y, z: (x + 0.004 * math.sin(z * 60 + seed), y + 0.005 * math.sin(z * 35 + seed), z)))
    o.append(tube([(-L * 0.9 + 1.8 * L * i / 14, H * 0.10 + 0.004 * math.sin(i * 2.1 + seed), W * 0.985 - 0.012 * (i in (0, 14))) for i in range(15)], 0.0022, 'ficelle', 4))
    return o


def sandbags():
    rng = random.Random(5)
    places = {0: [], 1: [], 2: []}
    k = 0
    for x in (-10.15, 10.15):
        for row in range(3):
            z = -2.4 + (0.26 if row % 2 else 0)
            while z < 1.0:
                places[k % 3].append(((x + rng.uniform(-0.02, 0.02), 0.075 + row * 0.122, z), (rng.uniform(-2, 2), 90 + rng.uniform(-5, 5) + 180 * (k % 2), rng.uniform(-3, 3)))); z += 0.52; k += 1
    for i in range(5): places[i % 3].append((((i - 2) * 3 + (0.2 if i == 2 else 0), 0.96, 0.5), (0, rng.uniform(-5, 5), 0)))
    for s in range(3): Piece(f'Range/Sandbags{s}', *sack(s + 1), at=(0, s * 0.2, 0), repeat=places[s])
    return 'Stand_Sacs', 1024


ALL = dict(Bench=bench, AmmoCrate=crate, WeaponRack=rack, MagazineRack=magrack, OpticLocker=lambda: locker('OpticLocker', 2, 3), AccessoryLocker=lambda: locker('AccessoryLocker', 1, 3), Target=target, Scoreboard=scoreboard, Reset=button, Sandbags=sandbags)


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    for a in [a for a in args if a != 'essai'] or list(ALL):
        clean()
        try:
            name, size = ALL[a]()
            make(name, size, bake_it=not trial, samples=16, views=[dict(yaw=205, pitch=18)], res=(1000, 750))
        except Exception:
            import traceback; print('ERREUR', a); traceback.print_exc()


if __name__ == '__main__': main()
