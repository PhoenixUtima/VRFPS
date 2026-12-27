"""Cassette audio à trouver en ville. Repère : posée à plat, y = 0 dessous, étiquette dessus, bord de la bande vers −z.
  bl.sh cassette.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

look('coque', (0.055, 0.052, 0.050), 0.38, wear=0.35, worn=(0.20, 0.19, 0.17), grain=0.00004, scale=1500, var=0.12)
look('papier_k7', (0.72, 0.66, 0.50), 0.85, wear=0.35, worn=(0.42, 0.34, 0.22), grain=0.00003, scale=900, var=0.20)
look('trait_k7', (0.42, 0.07, 0.05), 0.80, wear=0.2, grain=0.0, var=0.15)
look('bobine', (0.80, 0.78, 0.72), 0.45, wear=0.2, worn=(0.5, 0.45, 0.38), grain=0.0, var=0.08)
look('bande', (0.085, 0.045, 0.028), 0.25, wear=0.0, grain=0.0, var=0.05)
trial = 'essai' in sys.argv; clean()
ATELIER.update(zoom=0.12, edge=0.0004, round=0.00025, ao=0.008)
W, D, H = 0.0502, 0.0319, 0.0118

shell = bevel(top([(-W, -D + 0.002, 0.002), (-W, D, 0.003), (W, D, 0.003), (W, -D + 0.002, 0.002), (W - 0.004, -D, 0.002), (-W + 0.004, -D, 0.002)], 0.0016, H - 0.0016, 'coque', 4), 0.0005, 2)
# Partie épaisse du côté de la bande.
thick = bevel(top([(-0.034, -D, 0.001), (-0.030, -D + 0.0155, 0.001), (0.030, -D + 0.0155, 0.001), (0.034, -D, 0.001)], 0.0, H, 'coque', 3), 0.0005, 2)
hubs = [(-0.0213, 0.0035), (0.0213, 0.0035)]
for x, z in hubs: cut(shell, cyl((x, H / 2, z), 0.0056, 0.03, 'y', 24, 'coque'))
cut(shell, bx(-0.0115, 0.0115, H - 0.0036, 0.02, -0.0030, 0.0100, 'coque', 0))
for x in (-0.020, 0.020, -0.0075, 0.0075): cut(thick, cyl((x, H / 2, -D + 0.0065), 0.0022 if abs(x) > 0.01 else 0.0016, 0.03, 'y', 12, 'coque'))
o = [shell, thick]
# Étiquette collée, deux filets rouges, une ligne écrite à la main.
label = bevel(top([(-0.0455, -0.0125, 0.0015), (-0.0455, 0.0270, 0.0015), (0.0455, 0.0270, 0.0015), (0.0455, -0.0125, 0.0015)], H - 0.0017, H - 0.0012, 'papier_k7', 4), 0.0001, 1)
cut(label, bx(-0.0330, 0.0330, 0, 0.02, -0.0055, 0.0125, 'papier_k7', 0.004, seg=3))
o += [label] + [bx(-0.0455, 0.0455, H - 0.0013, H - 0.00115, z, z + 0.0011, 'trait_k7', 0) for z in (0.0140, 0.0157)]
name = text('KARSTEN', (-0.0260, -0.0213, H - 0.00112), 0.0068, 'coque', 0.0); rotate(name, (0, 0, 0), (-90, 0, 0)); o.append(name)
# Bobines dentées, bande enroulée (une pleine, une presque vide), vitre.
for k, (x, z) in enumerate(hubs):
    ring = lathe([(-0.0040, 0.0036), (-0.0040, 0.0052), (0.0040, 0.0052), (0.0040, 0.0036), (-0.0040, 0.0036)], (x, H / 2, z), 'y', 24, 'bobine'); o.append(ring)
    for t in range(6):
        a = math.radians(60 * t + 13 * k); o.append(box((x + 0.0031 * math.cos(a), H / 2, z + 0.0031 * math.sin(a)), (0.0016, 0.0072, 0.0009), 'bobine', (0, -60 * t - 13 * k, 0)))
o += [bx(-0.0115, 0.0115, H - 0.0038, H - 0.0034, -0.0030, 0.0100, 'bande', 0), bx(-0.0002, 0.0115, H - 0.0035, H - 0.0031, -0.0030, 0.0100, 'papier_k7', 0)]
for x, z in ((-0.0465, -D + 0.0055), (0.0465, -D + 0.0055), (-0.0465, D - 0.0035), (0.0465, D - 0.0035), (0, -D + 0.0115)): o.append(cyl((x, (H if z == -D + 0.0115 else H - 0.0016), z), 0.0016, 0.0006, 'y', 10, 'zinc'))
Piece('Range/Cassette', *o)
make('Equip_Cassette', 512, bake_it=not trial, views=[dict(yaw=25, pitch=50, dist=.26, lens=60), dict(yaw=-150, pitch=28, dist=.26, lens=60)], res=(900, 640))
