"""Petite poignée à l'avant, serrée sous le garde-main (magasin). Repère : y = 0 sous le garde-main, elle descend ; z vers la bouche.
  bl.sh poignee.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

args = sys.argv[sys.argv.index('--') + 1:]
clean()
atelier.PAINTED = {'poly', 'grip', 'metal2'}
ATELIER.update(edge=0.0008, round=0.0005, ao=0.010)

# Embase : deux mâchoires sur le rail du dessous, une vis à fente de chaque côté.
base = bevel(front([(-0.0140, 0.0050, 0.0015), (-0.0110, 0.0050), (-0.0095, 0.0010), (0.0095, 0.0010), (0.0110, 0.0050), (0.0140, 0.0050, 0.0015), (0.0150, -0.0040, 0.003), (0.0115, -0.0095, 0.004), (-0.0115, -0.0095, 0.004), (-0.0150, -0.0040, 0.003)], -0.0190, 0.0190, 'metal2', 4), 0.0008, 2)
cut(base, [box((s * 0.0150, -0.0010, 0), (0.0050, 0.0200, 0.0110), 'metal2') for s in (-1, 1)])
screws = [screw((s * 0.0124, -0.0010, 0), 0.0036, 'x', s) for s in (-1, 1)]

# Corps court, un peu penché en avant, trois gorges pour les doigts devant, talon évasé.
rows = [(-0.0060, 0.0118, 0.0150), (-0.0100, 0.0122, 0.0150), (-0.0150, 0.0130, 0.0160), (-0.0200, 0.0134, 0.0166), (-0.0250, 0.0132, 0.0160), (-0.0300, 0.0134, 0.0166), (-0.0350, 0.0134, 0.0168),
        (-0.0400, 0.0131, 0.0162), (-0.0450, 0.0134, 0.0168), (-0.0500, 0.0138, 0.0174), (-0.0545, 0.0146, 0.0184), (-0.0580, 0.0146, 0.0184), (-0.0600, 0.0130, 0.0168)]
n, v, f = 28, [], []
for y, rx, rz in rows:
    lean = (-y) * 0.10
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a)
        k = (abs(c) ** 2.6 + abs(s) ** 2.6) ** (-1 / 2.6)
        v.append((rx * k * c, y, rz * k * s + lean))
for r in range(len(rows) - 1):
    for i in range(n): f.append((r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i))
f += [tuple(range(n))[::-1], tuple(range((len(rows) - 1) * n, len(rows) * n))]
body = atelier._obj('corps', v, f, 'poly')
cut(body, lathe([(-0.0640, 0), (-0.0640, 0.0085), (-0.0570, 0.0085), (-0.0570, 0)], (0, 0, 0.0060), 'y', 24, 'dark'))
bevel(body, 0.0006, 2, 40)
# Bagues grenues, en léger relief.
rings = []
for y0, y1 in ((-0.0172, -0.0118), (-0.0282, -0.0228), (-0.0392, -0.0338), (-0.0502, -0.0448)):
    w, g = [], []
    for y in (y0, y1):
        t = next(j for j in range(len(rows) - 1) if rows[j + 1][0] <= y <= rows[j][0]); k0 = (rows[t][0] - y) / (rows[t][0] - rows[t + 1][0])
        rx, rz = (rows[t][q] + (rows[t + 1][q] - rows[t][q]) * k0 + 0.0006 for q in (1, 2))
        for i in range(n):
            a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); k = (abs(c) ** 2.6 + abs(s) ** 2.6) ** (-1 / 2.6)
            w.append((rx * k * c, y, rz * k * s - y * 0.10))
    g = [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))[::-1]]
    rings.append(bevel(atelier._obj('bague', w, g, 'grip'), 0.0005, 2, 40))
Piece('Held/PoigneeAvant', base, *screws, body, *rings)
make('PoigneeAvant', 512, bake_it='essai' not in args, views=[dict(yaw=60, pitch=8), dict(yaw=-120, pitch=-20)], res=(900, 800))
