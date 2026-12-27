"""Oiseaux des rues : pigeon et corbeau, posés, puis quatre temps du battement d'ailes. Repère : pattes en y = 0, bec vers +z.
  bl.sh oiseaux.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

look('pigeon', (0.30, 0.32, 0.36), 0.75, wear=0.15, grain=0.0001, scale=420, var=0.22)
look('pigeon_cou', (0.075, 0.105, 0.100), 0.45, wear=0.1, grain=0.0, var=0.25)
look('pigeon_aile', (0.42, 0.44, 0.48), 0.80, wear=0.15, grain=0.0001, scale=420, var=0.18)
look('pigeon_bout', (0.075, 0.078, 0.088), 0.80, wear=0.1, grain=0.0, var=0.15)
look('corbeau', (0.028, 0.029, 0.034), 0.45, wear=0.15, grain=0.0001, scale=420, var=0.25)
look('patte', (0.42, 0.17, 0.13), 0.8, wear=0.1, grain=0.0, var=0.1)
look('bec', (0.10, 0.095, 0.09), 0.5, wear=0.1, grain=0.0, var=0.1)
trial = 'essai' in sys.argv; clean()
ATELIER.update(zoom=0.5, edge=0.001, round=0.0005, ao=0.03)
BEATS = (62, 22, -14, -46)  # ailes levées, puis de plus en plus basses (degrés)


def feather(points, thick, mat, place):
    """Surface mince fermée : contour (x, z) vu de dessus, posé par place(x, y, z)."""
    n = len(points); v = [place(x, thick / 2, z) for x, z in points] + [place(x, -thick / 2, z) for x, z in points]
    return M_obj('plume', v, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)], mat)


from atelier import _obj as M_obj


def bird(kind, beat):
    crow = kind == 'corbeau'; s = 1.35 if crow else 1.0
    body, neck, wing, tip, leg = ('corbeau',) * 4 + ('bec',) if crow else ('pigeon', 'pigeon_cou', 'pigeon_aile', 'pigeon_bout', 'patte')
    flying = beat is not None; y = 0.095 * s; o = []
    trunk = [(-0.130, 0.0), (-0.115, 0.018), (-0.070, 0.042), (-0.015, 0.056), (0.040, 0.054), (0.082, 0.036), (0.100, 0.024), (0.106, 0.0)]
    o.append(lathe([(z * s, r * s) for z, r in trunk], (0, y, 0), 'z', 12, body))
    if not flying: rotate(o[-1], (0, y, 0), (-22, 0, 0))  # posé : la poitrine haute
    # Cou et tête : haute quand il est posé, tendue en vol.
    a, h = ((0, y + 0.030 * s, 0.070 * s), (0, y + 0.092 * s, 0.098 * s)) if not flying else ((0, y + 0.004 * s, 0.085 * s), (0, y + 0.020 * s, 0.150 * s))
    o.append(tube([a, tuple((p + q) / 2 + (0.006 * s if i == 2 else 0) for i, (p, q) in enumerate(zip(a, h))), h], 0.024 * s, neck, 10)); o.append(ball(h, 0.0245 * s, neck, 12))
    o.append(lathe([(0.0, 0.0085 * s), (0.024 * s * (1.5 if crow else 1), 0.0035 * s), (0.030 * s * (1.5 if crow else 1), 0.0)], (0, h[1] - 0.004 * s, h[2] + 0.020 * s), 'z', 8, 'bec'))
    # Queue : fermée posé, en éventail en vol.
    w = 0.062 if flying else 0.030; tilt = 0.0 if flying else -0.34
    o.append(feather([(-0.016 * s, -0.085 * s), (0.016 * s, -0.085 * s), (w * s, -0.215 * s), (0, -0.228 * s), (-w * s, -0.215 * s)], 0.006 * s, tip, lambda x, yy, z: (x, y + yy + tilt * (-0.085 * s - z) - (0.0 if flying else 0.030 * s), z)))
    for k in (-1, 1):
        if flying:
            t = math.radians(beat); e = math.radians(beat * 0.45 - (16 if beat > 0 else -6))  # le bout de l'aile suit avec retard
            elbow = 0.135 * s
            def place(x, yy, z, k=k):
                u = min(x, elbow); v = max(0.0, x - elbow)
                return (k * (0.030 * s + u * math.cos(t) + v * math.cos(e)), y + 0.026 * s + u * math.sin(t) + v * math.sin(e) + yy, z)
            o.append(feather([(0, 0.060 * s), (elbow, 0.078 * s), (elbow, -0.062 * s), (0.06 * s, -0.070 * s), (0, -0.055 * s)][::k], 0.007 * s, wing, place))
            o.append(feather([(elbow, 0.078 * s), (0.225 * s, 0.050 * s), (0.330 * s, -0.030 * s), (0.300 * s, -0.052 * s), (0.215 * s, -0.060 * s), (elbow, -0.062 * s)][::k], 0.006 * s, tip, place))
        else:
            # Aile repliée contre le flanc, son bout noir vers la queue.
            fold = lathe([(-0.150 * s, 0.0), (-0.100 * s, 0.016 * s), (-0.020 * s, 0.032 * s), (0.040 * s, 0.028 * s), (0.066 * s, 0.0)], (0, 0, 0), 'z', 8, wing)
            bend(fold, lambda x, yy, z, k=k: (k * 0.040 * s + x * 0.42, y + 0.012 * s + yy + z * 0.36, z)); o.append(fold)
            for z in (-0.045, -0.080) if not crow else (): o.append(box((k * 0.0535 * s, y + 0.012 * s + z * 0.36 * s, z * s), (0.003, 0.030 * s, 0.010 * s), tip, (-20, 0, 0)))
            o.append(tube([(k * 0.018 * s, y - 0.045 * s, 0.012 * s), (k * 0.019 * s, 0.010 * s, 0.004 * s), (k * 0.020 * s, 0.003, 0.036 * s)], 0.0036 * s, leg, 5)); o.append(tube([(k * 0.020 * s, 0.003, 0.010 * s), (k * 0.034 * s, 0.002, 0.028 * s)], 0.0028 * s, leg, 4))
    return o


for kind, name, row in (('pigeon', 'Pigeon', 0.45), ('corbeau', 'Corbeau', -0.45)):
    Piece(f'Range/{name}Pose', *bird(kind, None), at=(-1.3, 0, row))
    for i, b in enumerate(BEATS): Piece(f'Range/{name}Vol{i}', *bird(kind, b), at=(-0.65 + 0.8 * i, 0, row))
make('Equip_Oiseaux', 512, bake_it=not trial, views=[dict(yaw=8, pitch=38, dist=5.4, lens=62), dict(yaw=60, pitch=20, dist=0.95, lens=60, at=(-1.3, 0.12, 0.45))], res=(1400, 640))
