"""Caméra de surveillance des rues : le bras serré autour du lampadaire, et la tête qui tourne dessus.
Repère : +z devant, y vers le haut. Bras : le fût passe en zéro ; la tête se pose en (0, 0, 0,36). Tête : son pivot en zéro.
  bl.sh surveillance.py [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

look('capot', (0.50, 0.49, 0.45), 0.42, wear=0.55, worn=(0.20, 0.15, 0.11), grain=0.00006, scale=900, var=0.22)
look('temoin', (0.16, 0.006, 0.004), 0.12, wear=0.0, grain=0.0)
Z = 0.36


def mount():
    o = [turn([(-0.055, 0.050), (-0.055, 0.068), (0.055, 0.068), (0.055, 0.050), (-0.055, 0.050)], 0, 0, 'zinc', 28)]
    for y in (-0.040, 0.040):
        for s in (-1, 1): o.append(cyl((s * 0.062, y, 0.048), 0.007, 0.030, 'z', 8, 'zinc'))
    o += [bx(-0.045, 0.045, -0.050, 0.050, 0.060, 0.074, 'zinc', 0.003), tube([(0, -0.01, 0.07), (0, -0.01, 0.20), (0, -0.015, 0.31), (0, -0.045, Z), (0, -0.068, Z)], 0.017, 'zinc', 14),
          turn([(-0.085, 0), (-0.085, 0.036), (-0.070, 0.036), (-0.064, 0.022), (-0.064, 0)], 0, Z, 'zinc', 20),
          tube([(0.030, -0.045, 0.06), (0.034, -0.075, 0.13), (0.030, -0.070, 0.24), (0.018, -0.105, 0.33)], 0.0045, 'caoutchouc', 8)]
    return o


def head():
    T = -0.082                                         # dessous de la platine
    o = [turn([(T - 0.030, 0), (T - 0.030, 0.022), (T, 0.030), (T, 0)], 0, 0, 'zinc', 20)]
    y1, y0 = T - 0.028, T - 0.138
    # Corps, pare-soleil qui déborde devant, joues.
    o += [bx(-0.052, 0.052, y0, y1 - 0.010, -0.150, 0.150, 'capot', 0.010, seg=3), bx(-0.064, 0.064, y1 - 0.008, y1, -0.140, 0.215, 'capot', 0.004, seg=2)]
    for s in (-1, 1): o.append(bx(s * 0.058, s * 0.064, y1 - 0.055, y1 - 0.004, -0.130, 0.205, 'capot', 0.002))
    c = (y0 + y1 - 0.010) / 2
    # Face : cadre noir, objectif à bagues, vitre ; témoin rouge.
    o += [bx(-0.046, 0.046, y0 + 0.006, y1 - 0.016, 0.146, 0.156, 'plastique', 0.003), turned_z([(0.150, 0), (0.150, 0.036), (0.176, 0.036), (0.179, 0.033), (0.179, 0.028), (0.166, 0.025), (0.164, 0)], 0, c, 'plastique', 30),
          turned_z([(0.160, 0.0255), (0.170, 0.021), (0.175, 0.012), (0.1765, 0)], 0, c, 'ecran', 26), ball((0.038, y0 + 0.016, 0.156), 0.0042, 'temoin', 10)]
    # Derrière : presse-étoupe, câble en boucle qui remonte, plaque et vis.
    o += [turned_z([(-0.150, 0), (-0.150, 0.014), (-0.172, 0.012), (-0.172, 0)], 0, c - 0.01, 'zinc', 12), tube([(0, c - 0.01, -0.168), (0, c - 0.030, -0.215), (0.012, c + 0.015, -0.225), (0.016, y1 + 0.02, -0.150), (0.014, y1 + 0.022, -0.045)], 0.0045, 'caoutchouc', 8),
          bx(0.0515, 0.0530, c - 0.022, c + 0.018, -0.080, 0.010, 'zinc', 0)]
    for s in (-1, 1):
        for z in (-0.120, 0.110): o.append(cyl((s * 0.053, y0 + 0.020, z), 0.0045, 0.004, 'x', 8, 'zinc'))
    return o


if __name__ == '__main__':
    trial = 'essai' in sys.argv; clean(); ATELIER.update(zoom=0.8, edge=0.0016, round=0.0009, ao=0.06)
    Piece('Range/CamMount', *mount(), at=(0, 0, 0)); Piece('Range/CamHead', *head(), at=(0.5, 0, 0))
    make('Stand_Camera', 512, bake_it=not trial, views=[dict(yaw=35, pitch=4, at=(.5, -.09, 0), dist=.85, lens=45), dict(yaw=215, pitch=14, at=(0, -.03, .18), dist=1.0, lens=45)], res=(900, 640))
