"""Haut-parleurs des rues : un collier serré autour du lampadaire, et le pavillon (la ville en met deux, dos à dos).
Repère : +z devant, y vers le haut. Support : le fût passe en zéro, les pavillons se posent en (0, 0, ±0,20). Pavillon : son étrier en zéro, la bouche vers +z.
  bl.sh hautparleur.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

look('tole', (0.36, 0.38, 0.34), 0.48, wear=0.75, worn=(0.24, 0.12, 0.07), grain=0.00010, scale=700, var=0.30)
look('gorge', (0.10, 0.10, 0.095), 0.70, wear=0.3, worn=(0.20, 0.11, 0.07), grain=0.00010, scale=700, var=0.30)


def support():
    o = [turn([(-0.050, 0.050), (-0.050, 0.066), (0.050, 0.066), (0.050, 0.050), (-0.050, 0.050)], 0, 0, 'zinc', 28)]
    for y in (-0.034, 0.034):
        for s in (-1, 1): o.append(cyl((s * 0.066, y, 0), 0.007, 0.030, 'x', 8, 'zinc'))
    for s in (-1, 1):
        o += [bx(-0.030, 0.030, -0.040, 0.040, *sorted((s * 0.058, s * 0.070)), 'zinc', 0.002), tube([(0, 0, s * 0.064), (0, 0, s * 0.200)], 0.014, 'zinc', 12)]
    # Boîte de raccord, et le câble qui file vers chaque pavillon.
    o += [bx(0.062, 0.120, -0.045, 0.045, -0.040, 0.040, 'tole', 0.005, seg=2), cyl((0.122, 0.028, 0.025), 0.004, 0.004, 'x', 8, 'zinc'), cyl((0.122, -0.028, -0.025), 0.004, 0.004, 'x', 8, 'zinc')]
    for s in (-1, 1): o.append(tube([(0.090, -0.040, s * 0.020), (0.088, -0.090, s * 0.050), (0.055, -0.105, s * 0.120), (0.020, -0.075, s * 0.185)], 0.0045, 'caoutchouc', 8))
    return o


def pavillon():
    # Cloche à double paroi : dehors, lèvre roulée, dedans.
    out = [(0.055, 0.050), (0.085, 0.058), (0.130, 0.076), (0.180, 0.103), (0.225, 0.135), (0.262, 0.166), (0.280, 0.182)]
    lip = [(0.288, 0.187), (0.293, 0.184), (0.290, 0.178)]
    ins = [(0.262, 0.160), (0.225, 0.129), (0.180, 0.097), (0.130, 0.070), (0.100, 0.058), (0.100, 0)]
    o = [turned_z([(0.055, 0)] + out + lip, 0, 0, 'tole', 36), turned_z(lip[-1:] + ins, 0, 0, 'gorge', 36),
         # Pavillon replié : le cône du milieu, tenu par trois pattes.
         turned_z([(0.100, 0.030), (0.185, 0.040), (0.215, 0.056), (0.222, 0.056), (0.226, 0.048), (0.240, 0.026), (0.244, 0)], 0, 0, 'tole', 28)]
    for k in range(3):
        a = math.radians(90 + 120 * k); c, s = math.cos(a), math.sin(a)
        o.append(tube([(0.040 * c, 0.040 * s, 0.185), (0.098 * c, 0.098 * s, 0.185)], 0.0045, 'zinc', 8))
    # Moteur derrière, ailettes, presse-étoupe.
    o += [turned_z([(-0.062, 0), (-0.062, 0.040), (-0.054, 0.050), (0.030, 0.050), (0.040, 0.057), (0.056, 0.057), (0.060, 0.050), (0.060, 0)], 0, 0, 'tole', 28)]
    for z in (-0.036, -0.018, 0.0, 0.018): o.append(turned_z([(z - 0.003, 0.049), (z - 0.003, 0.054), (z + 0.003, 0.054), (z + 0.003, 0.049)], 0, 0, 'tole', 28))
    o += [turn([(-0.078, 0), (-0.078, 0.009), (-0.044, 0.012), (-0.044, 0)], 0, 0, 'zinc', 12)]
    # Étrier en U, deux molettes.
    for s in (-1, 1): o += [bx(*sorted((s * 0.056, s * 0.061)), -0.014, 0.014, -0.100, 0.030, 'zinc', 0.001), cyl((s * 0.066, 0, 0.012), 0.011, 0.010, 'x', 10, 'zinc')]
    o += [bx(-0.061, 0.061, -0.014, 0.014, -0.105, -0.099, 'zinc', 0.001)]
    return o


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.8, edge=0.0016, round=0.0009, ao=0.06)
    Piece('Range/HautParleurSupport', *support(), at=(0, 0, 0)); Piece('Range/HautParleur', *pavillon(), at=(0.6, 0, 0))
    make('Rue_HautParleur', 512, bake_it=not trial, views=[dict(yaw=35, pitch=6, at=(.6, 0, .12), dist=1.1, lens=45), dict(yaw=215, pitch=14, at=(.3, 0, .05), dist=1.6, lens=45)], res=(900, 640))
