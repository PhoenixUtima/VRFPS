"""Matières répétées faites dans l'atelier : une plaque cuite, puis ses bords fondus pour qu'elle se raccorde.  bl.sh matiere.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *
import numpy as np

look('ToleVerte', (0.080, 0.098, 0.064), 0.50, 0.10, wear=0.35, worn=(0.20, 0.19, 0.16), grain=0.00016, scale=1200, var=0.26, spots=-0.55, scratch=0.5)
look('Tole', (0.72, 0.72, 0.70), 0.46, 0.0, wear=0.35, worn=(0.30, 0.28, 0.25), grain=0.00016, scale=1200, var=0.20, spots=-0.50, scratch=0.45)
SIDE = 2.6


def seamless(name, kind, size=2048, cut_=0.10):
    path = os.path.join(atelier.TEX, f'{name}_{kind}.png'); im = bpy.data.images.load(path); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    n = im.size[0]; a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(n, n, 4); m = int(n * 0.03); a = a[m:n - m, m:n - m]
    k = int(a.shape[0] * cut_); w = np.linspace(0, 1, k, dtype=np.float32); w = w * w * (3 - 2 * w)
    a[:k] = a[:k] * w[:, None, None] + a[-k:] * (1 - w[:, None, None]); a = a[:-k]
    a[:, :k] = a[:, :k] * w[None, :, None] + a[:, -k:] * (1 - w[None, :, None]); a = a[:, :-k]
    s = a.shape[0]; out = bpy.data.images.new('t', s, s, alpha=True); out.alpha_mode = 'CHANNEL_PACKED'; out.colorspace_settings.name = 'Non-Color'; out.pixels.foreach_set(a.ravel()); out.scale(size, size); out.filepath_raw = path; out.file_format = 'PNG'; out.save()
    return SIDE * s / n


for name in ('ToleVerte', 'Tole'):
    clean(); ATELIER.update(zoom=0.05, edge=0.003, round=0.002, ao=0.02, dust=(0.09, 0.075, 0.058))
    Piece('_essai/Plaque', atelier._obj('p', [(0, 0, 0), (SIDE, 0, 0), (SIDE, SIDE, 0), (0, SIDE, 0)], [(0, 3, 2, 1)], name))
    make('Matiere_' + name, 2048, shots=False)
    print('côté :', [round(seamless('Matiere_' + name, k), 3) for k in ('couleur', 'relief', 'masque')])
p = os.path.join(atelier.OUT, '_essai', 'Plaque.vm'); os.remove(p); os.rmdir(os.path.dirname(p))
