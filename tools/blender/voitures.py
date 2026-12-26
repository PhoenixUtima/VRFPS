"""Voitures et fourgons garés : dessins à nous, sans marque. Nez vers +z, tournés à la fin (en ville, l'avant est +x).

Chaque voiture : Cars/<Nom> (tôle, grise : le jeu la teinte), Cars/<Nom>_reste (tout le reste), Cars/<Nom>_vitre0…3 (devant, derrière, gauche, droite).
Les places des vitres, sièges, montants et roues sont celles de CarShape.cs.
  bl.sh voitures.py Berline Ancienne Compacte Fourgon Minibus [essai]
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from grand import *

ATELIER.update(zoom=0.035, edge=0.0040, round=0.0035, ao=0.16, dust=(0.040, 0.034, 0.026))
look('tole', (0.80, 0.80, 0.80), 0.24, wear=0.30, worn=(0.30, 0.27, 0.24), grain=0.0, var=0.05, scratch=0.10)
look('brule', (0.085, 0.058, 0.044), 0.90, wear=0.6, worn=(0.20, 0.16, 0.13), grain=0.0009, scale=900, spots=0.9, var=0.45)
look('cendre', (0.040, 0.037, 0.035), 0.95, wear=0.4, worn=(0.13, 0.11, 0.10), grain=0.0012, scale=700, var=0.5)
look('noirmat', (0.024, 0.024, 0.026), 0.62, wear=0.25, worn=(0.10, 0.10, 0.10), grain=0.00022, scale=2200, var=0.2)
look('pneu', (0.020, 0.020, 0.021), 0.85, wear=0.35, worn=(0.075, 0.068, 0.060), grain=0.0003, scale=1500, var=0.25)
look('jante', (0.42, 0.43, 0.45), 0.36, 0.85, wear=0.3, worn=(0.6, 0.6, 0.6), grain=0.00004, var=0.18)
look('phare', (0.62, 0.65, 0.67), 0.07, 0.25, wear=0.0, grain=0.0, var=0.06)
look('feu', (0.36, 0.012, 0.010), 0.10, wear=0.0, grain=0.0, var=0.08)
look('orange', (0.62, 0.19, 0.012), 0.12, wear=0.0, grain=0.0, var=0.08)
look('plaque', (0.72, 0.72, 0.68), 0.45, wear=0.1, grain=0.0, var=0.05)
look('siege', (0.075, 0.073, 0.072), 0.92, cloth=1, wear=0.15, grain=0.0005, scale=2200, var=0.16)
look('moquette', (0.030, 0.029, 0.028), 0.97, wear=0.1, grain=0.0012, scale=2400, var=0.25)
look('ciel', (0.33, 0.31, 0.28), 0.95, cloth=1, wear=0.0, grain=0.0003, scale=2400, var=0.10)
look('vitreclaire', (0.10, 0.13, 0.135), 0.04, wear=0.0, grain=0.0, var=0.02)
BURNT = {n: ('brule' if n in ('tole', 'jante', 'chrome', 'zinc', 'laiton') else 'cendre') for n in LOOKS}


_cushion = cushion


def cushion(*a, **k):
    """Coussin allégé : il y en a beaucoup dans une voiture."""
    o = _cushion(*a, **k)
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = 0.42
    return atelier.apply(o)


def lerp(a, b, t): return a + (b - a) * t


def graph(pts, z):
    """Hauteur d'une ligne brisée (z décroissant ou croissant) à cette place."""
    p = sorted(pts, key=lambda q: q[0])
    if z <= p[0][0]: return p[0][1]
    for a, b in zip(p, p[1:]):
        if z <= b[0]: return lerp(a[1], b[1], (z - a[0]) / max(1e-9, b[0] - a[0]))
    return p[-1][1]


def soften(pts, r=0.10, seg=5):
    """La même ligne, coudes arrondis (bouts gardés)."""
    p = [tuple(q) for q in pts]
    ring = [p[0]] + [(q[0], q[1], q[2] if len(q) > 2 else r) for q in p[1:-1]] + [p[-1], (p[-1][0], -9), (p[0][0], -9)]
    return [(v.x, v.y) for v in fillet(ring, seg) if v.y > -8]


def loft(stations, mat):
    """Peau tendue entre des contours (même nombre de points) : [(z, [(x, y)…])…] ; seule la moitié droite est donnée, du bas au haut."""
    v, f, n = [], [], None
    for z, half in stations:
        ring = [(x, y) for x, y in half] + [(-x, y) for x, y in reversed(half) if x > 1e-6]
        n = n or len(ring)
        assert len(ring) == n, (len(ring), n)
        v += [(x, y, z) for x, y in ring]
    for i in range(len(stations) - 1):
        for k in range(n):
            a, b = i * n + k, i * n + (k + 1) % n
            f.append((a, b, b + n, a + n))
    f += [tuple(range(n))[::-1], tuple(range((len(stations) - 1) * n, len(stations) * n))]
    return _obj_(v, f, mat)


_obj_ = lambda v, f, mat: atelier._obj('peau', v, f, mat)


class Car:
    """length : (avant, arrière) ; w : demi-largeur ; deck : ligne du dessus de la caisse ; sill : bas de caisse ; belt : ceinture."""
    def __init__(s, **k):
        s.__dict__.update(k)
        s.deckline = soften(s.deck, s.soft)
        s.roofline = soften(s.roof, s.soft * 1.1, 6)

    # ----- Caisse -----
    def body(s, grow=0.0, mat='tole'):
        f, b = s.length
        rf, rb = s.rnose, s.rtail
        zs = {f, b}
        for i in range(9):
            a = math.pi / 2 * i / 8
            zs.add(f - rf * (1 - math.sin(a))); zs.add(b + rb * (1 - math.sin(a)))
        n = 26
        zs |= {lerp(f - rf, b + rb, i / n) for i in range(1, n)}
        zs |= {q[0] for q in s.deckline if b + rb < q[0] < f - rf}
        zs = sorted(zs)
        keep = [zs[0]]
        for z in zs[1:]:
            if z - keep[-1] > 0.012 or z == zs[-1]: keep.append(z)
        out = []
        for z in keep:
            ef = min(1.0, max(0.0, (f - z) / rf)); eb = min(1.0, max(0.0, (z - b) / rb))
            cf, cb = 1 - math.sqrt(max(0, 1 - (1 - ef) ** 2)), 1 - math.sqrt(max(0, 1 - (1 - eb) ** 2))
            taper = max(0, z - (f - s.taperf[0])) / s.taperf[0] * s.taperf[1] + max(0, (b + s.taperb[0]) - z) / s.taperb[0] * s.taperb[1]
            w = s.w - taper - cf * s.shrink[0] - cb * s.shrink[0] + grow
            top_ = graph(s.deckline, z) - cf * s.shrink[1] - cb * s.shrink[1] + grow
            low = s.sill + cf * s.shrink[2] + cb * s.shrink[2] - grow
            h = top_ - low
            sh = top_ - s.shoulder
            r = s.round
            half = [(0, low), (w - 0.14, low), (w - 0.075, low + 0.008), (w - 0.040, low + 0.045), (w - 0.018, low + 0.13 * min(1, h / 0.6)),
                    (w - 0.004, low + h * 0.42), (w, low + h * 0.60), (w - 0.006, sh - 0.10 * min(1, h / 0.6)), (w - 0.016, sh - 0.025), (w - 0.016 - r * 0.20, sh + (top_ - sh) * 0.25),
                    (w - 0.016 - r * 0.55, sh + (top_ - sh) * 0.55), (w - 0.016 - r, sh + (top_ - sh) * 0.78), (w * 0.62, top_ - 0.012 * s.crown), (w * 0.32, top_ - 0.003 * s.crown), (0, top_)]
            out.append((z, half))
        return loft(out, mat)

    # ----- Habitacle -----
    def wide(s, y):
        t = (y - s.cab[0]) / (s.cab[1] - s.cab[0])
        return lerp(s.cab[2], s.cab[3], max(-0.2, t)) + s.belly * 4 * t * (1 - t) * (1 if 0 < t < 1 else 0)

    def cabin(s, grow=0.0, mat='tole', low=None):
        f, b = s.roof[0][0], s.roof[-1][0]
        zs = sorted({q[0] for q in s.roofline} | {lerp(b, f, i / 30) for i in range(31)})
        keep = [zs[0]]
        for z in zs[1:]:
            if z - keep[-1] > 0.010: keep.append(z)
        keep[0] -= grow; keep[-1] += grow
        out = []
        L = (low if low is not None else s.cab[0] - 0.10) - grow
        for z in keep:
            Y = graph(s.roofline, min(max(z, b), f)) + grow
            # Pentes : la tôle garde son épaisseur en travers, pas en hauteur.
            e = 0.02
            slope = abs(graph(s.roofline, min(f, z + e)) - graph(s.roofline, max(b, z - e))) / (2 * e)
            Y += grow * (math.sqrt(1 + slope * slope) - 1)
            Y = max(Y, L + 0.03)
            r = min(s.roofround, (Y - L) * 0.4)
            half = [(0, L), (s.wide(L) + grow, L)]
            for i in range(1, 6): y = lerp(L, Y - r, i / 5); half.append((s.wide(y) + grow, y))
            w = s.wide(Y - r) + grow
            for i in range(1, 6):
                a = math.pi / 2 * i / 5
                half.append((w - r * 1.5 * (1 - math.cos(a)), Y - r + r * math.sin(a) - s.roofcrown * 0.35 * (i / 5)))
            half += [(w * 0.5, Y - s.roofcrown * 0.12), (0, Y)]
            half[-3] = (half[-3][0], half[-3][1])
            out.append((z, half))
        o = loft(out, mat)
        return bend(o, s.bow)

    def bow(s, x, y, z):
        """Pare-brise et lunette bombés, vus de dessus."""
        c = (x / s.cab[2]) ** 2
        m = (s.roof[0][0] + s.roof[-1][0]) / 2
        return (x, y, z - s.bowed * c * max(0, (z - m) / (s.roof[0][0] - m)) + s.bowed * 0.7 * c * max(0, (m - z) / (m - s.roof[-1][0])))

    # ----- Vitres -----
    def holes(s, grow=0.0, r=0.045):
        """Outils des vitres : [(numéro, objet)]."""
        def fat(p):
            c = Vector((sum(q[0] for q in p) / len(p), sum(q[1] for q in p) / len(p)))
            n, out = len(p), []
            for i in range(n):  # chaque coin s'écarte de ses deux bords
                a, v, d = Vector(p[i - 1][:2]), Vector(p[i][:2]), Vector(p[(i + 1) % n][:2])
                e1, e2 = (v - a).normalized(), (d - v).normalized()
                n1, n2 = Vector((e1.y, -e1.x)), Vector((e2.y, -e2.x))
                if n1.dot(v - c) < 0: n1 = -n1
                if n2.dot(v - c) < 0: n2 = -n2
                k = n1 + n2
                out.append((*(v + k * (grow / max(0.3, k.dot(n1)))), r + grow))
            return out
        out = []
        for p in s.panes:
            q = fat(p)
            out.append((3, side(q, 0.35, 1.4, 'caoutchouc', 4))); out.append((2, side(q, -1.4, -0.35, 'caoutchouc', 4)))
        zf, zm, zb = s.roof[0][0] + 0.3, s.middle, s.roof[-1][0] - 0.3
        for i, p, a, b in ((0, s.shield, zm, zf), (1, s.rear, zb, s.middleb)):
            if p: out.append((i, front(fat([(-x, y) for x, y in p] + [(x, y) for x, y in reversed(p)]), a, b, 'caoutchouc', 4)))
        return out

    def ring(s, objs):
        """Joint noir autour des vitres."""
        out = []
        for (i, big), (_, small) in zip(s.holes(0.016, 0.05), s.holes(-0.004)):
            cut(big, small)
            skin = s.cabin(0.0035); cut(skin, s.cabin(-0.030))
            out.append(intersect(big, skin)); repaint(out[-1], 'caoutchouc')
        return out


def repaint(o, mat):
    o.data.materials.clear(); o.data.materials.append(material(mat)); o['mat'] = mat
    return o


def groove(outline, x0, x1, t=0.006, both=True, seg=4):
    """Joint de portière : contour (z, y[, rayon]) fermé."""
    c = Vector((sum(p[0] for p in outline) / len(outline), sum(p[1] for p in outline) / len(outline)))
    def fat(d):
        out = []
        for p in outline:
            v = Vector(p[:2]) - c
            out.append((p[0] + d * (1 if v.x > 0 else -1), p[1] + d * (1 if v.y > 0 else -1), (p[2] if len(p) > 2 else 0.03) + d))
        return out
    a = side(fat(t / 2), x0, x1, 'dark', seg); cut(a, side(fat(-t / 2), x0 - 0.1, x1 + 0.1, 'dark', seg))
    return [a, mirror_x(a)] if both else [a]


def groove_top(outline, y0, y1, t=0.006, seg=4):
    c = Vector((sum(p[0] for p in outline) / len(outline), sum(p[1] for p in outline) / len(outline)))
    f = lambda d: [(p[0] + d * (1 if p[0] > c.x else -1), p[1] + d * (1 if p[1] > c.y else -1), 0.05) for p in outline]
    a = top(f(t / 2), y0, y1, 'dark', seg); return cut(a, top(f(-t / 2), y0 - 0.1, y1 + 0.1, 'dark', seg))


def wheel(x, z, r, wide, kind):
    s = 1 if x > 0 else -1
    h = wide / 2
    g = [(-h * 0.82, r * 0.62), (-h, r * 0.70), (-h * 1.03, r * 0.82), (-h * 0.93, r * 0.945), (-h * 0.78, r * 0.985)]
    for k in (-0.5, 0.0, 0.5): g += [(k * h - 0.004, r), (k * h - 0.004, r * 0.965), (k * h + 0.004, r * 0.965), (k * h + 0.004, r)]
    tyre = lathe(g + [(h * 0.78, r * 0.985), (h * 0.93, r * 0.945), (h * 1.03, r * 0.82), (h, r * 0.70), (h * 0.82, r * 0.62), (-h * 0.82, r * 0.62)], (0, 0, 0), 'z', 30, 'pneu')
    out = [tyre]
    # Jante : bord roulé, gorge, voile.
    out.append(lathe([(h * 0.80, r * 0.635), (h * 0.90, r * 0.645), (h * 0.92, r * 0.620), (h * 0.80, r * 0.590), (h * 0.35, r * 0.565), (-h * 0.8, r * 0.575), (-h * 0.8, r * 0.635), (h * 0.80, r * 0.635)], (0, 0, 0), 'z', 26, 'jante'))
    if kind == 'alu':
        out.append(lathe([(h * 0.10, 0), (h * 0.10, r * 0.40), (h * 0.02, r * 0.42), (h * 0.02, 0)], (0, 0, 0), 'z', 32, 'zinc'))  # disque de frein
        hub = lathe([(h * 0.30, 0), (h * 0.30, r * 0.19), (h * 0.74, r * 0.175), (h * 0.80, r * 0.15), (h * 0.80, r * 0.085), (h * 0.84, r * 0.075), (h * 0.84, 0)], (0, 0, 0), 'z', 30, 'jante')
        spokes = []
        for i in range(5):
            for d in (-1, 1):
                a = 72 * i + d * 11
                b = box((0, r * 0.38, h * 0.62), (r * 0.085, r * 0.46, h * 0.36), 'jante')
                bend(b, lambda x_, y_, z_: (x_ * (1.25 if y_ > r * 0.38 else 0.95), y_, z_ + (h * 0.16 if y_ > r * 0.38 else 0)))
                spokes.append(rotate(b, (0, 0, 0), (0, 0, a)))
        out += [hub] + spokes + [cyl((math.cos(R(72 * i + 36)) * r * 0.125, math.sin(R(72 * i + 36)) * r * 0.125, h * 0.80), 0.010, 0.02, 'z', 6, 'zinc') for i in range(5)]
    else:
        cap = kind == 'cap'
        disc = lathe([(h * 0.45, 0), (h * 0.45, r * 0.575), (h * 0.60, r * 0.575), (h * 0.86, r * 0.50), (h * 0.80, r * 0.36), (h * 0.60, r * 0.30), (h * 0.62, r * 0.17), (h * 1.0, r * 0.155), (h * 1.05, r * 0.12), (h * 1.05, 0)], (0, 0, 0), 'z', 40, 'jante' if cap else 'zinc')
        n = 14 if cap else 8
        for i in range(n):
            a = 2 * math.pi * i / n
            cut(disc, rotate(bevel(box((0, r * 0.45, h * 0.7), (r * (0.045 if cap else 0.11), r * 0.13, h * 1.2), 'dark'), 0.006), (0, 0, 0), (0, 0, math.degrees(a))))
        out.append(disc)
        if not cap: out += [cyl((math.cos(R(72 * i)) * r * 0.225, math.sin(R(72 * i)) * r * 0.225, h * 0.62), 0.011, 0.03, 'z', 6, 'zinc') for i in range(5)]
    out.append(tube([(r * 0.5, 0, h * 0.9), (r * 0.5, 0.0, h * 1.02)], 0.004, 'caoutchouc', 6))
    q = unity_rot((0, 90 * s, 0))
    c = Vector((x, r, z))
    return [bend(o, lambda a, b, d: tuple(c + q @ Vector((a, b, d)))) for o in out]


def plate(y, z, back=False, tilt=0):
    o = [bx(-0.262, 0.262, y - 0.058, y + 0.058, z - 0.006, z, 'noirmat', 0.003), bx(-0.255, 0.255, y - 0.052, y + 0.052, z, z + 0.004, 'plaque', 0.002), bx(-0.254, -0.222, y - 0.050, y + 0.050, z + 0.002, z + 0.0048, 'laque.bleu', 0)]
    t = text('VR·' + ('407' if back else '407') + '·FP', (0.012, y, z), 0.085, 'noirmat', 0.0050); o.append(t)
    if back: o = [rotate(p, (0, y, 0), (0, 180, 0)) for p in o]; o = [bend(p, lambda a, b, d, zz=z: (a, b, d + 2 * zz)) for p in o]
    return o


def wiper(p, q, out, mat='noirmat'):
    a, b, n = Vector(p), Vector(q), Vector(out).normalized()
    m = a.lerp(b, 0.5)
    return [tube([a + n * 0.012, a.lerp(b, 0.3) + n * 0.024, m + n * 0.020], [0.008, 0.006, 0.004], mat, 6), tube([a.lerp(b, 0.06) + n * 0.008, b + n * 0.008], 0.0055, mat, 5)]


def seat(x, z, wide, y, back, heads=True, lean=9):
    """Siège : assise à bourrelets, dossier, appuie-tête sur deux tiges."""
    h = wide / 2
    o = [cushion(x - h + 0.06, x + h - 0.06, y - 0.13, y, z + 0.03, z + 0.50, 'siege', 0.05, 0.02, 4), bx(x - h + 0.03, x + h - 0.03, y - 0.24, y - 0.11, z + 0.02, z + 0.44, 'noirmat', 0.02)]
    for s in (-1, 1): o.append(cushion(x + s * (h - 0.045) - 0.045, x + s * (h - 0.045) + 0.045, y - 0.13, y + 0.030, z + 0.05, z + 0.48, 'siege', 0.045, 0.004, 3))
    b = [cushion(x - h + 0.07, x + h - 0.07, y - 0.03, back, z - 0.07, z + 0.05, 'siege', 0.045, 0.018, 4)]
    for s in (-1, 1): b.append(cushion(x + s * (h - 0.05) - 0.05, x + s * (h - 0.05) + 0.05, y - 0.02, back - 0.07, z - 0.07, z + 0.095, 'siege', 0.045, 0.004, 3))
    if heads:
        n = max(1, round(wide / 0.55))
        for i in range(n):
            c = x - h + wide * (i + 0.5) / n
            b.append(cushion(c - 0.125, c + 0.125, back + 0.045, back + 0.185, z - 0.055, z + 0.045, 'siege', 0.04, 0.008, 3))
            for s in (-1, 1): b.append(tube([(c + s * 0.05, back - 0.03, z - 0.005), (c + s * 0.05, back + 0.08, z - 0.005)], 0.006, 'chrome', 6))
    return o + [rotate(p, (x, y - 0.03, z), (-lean, 0, 0)) for p in b]


def steering(x, y, z, tilt, r=0.18):
    ring = [(r * math.cos(2 * math.pi * i / 28), r * math.sin(2 * math.pi * i / 28), 0) for i in range(28)]
    o = [tube(ring, 0.0135, 'noirmat', 8, True), bevel(front([(-0.075, -0.05, 0.03), (0.075, -0.05, 0.03), (0.085, 0.045, 0.02), (-0.085, 0.045, 0.02)], -0.035, 0.012, 'noirmat', 3), 0.008, 2)]
    for a in (90, -90, 180): o.append(rotate(bx(-0.020, 0.020, 0.03, r, -0.012, 0.006, 'noirmat', 0.004), (0, 0, 0), (0, 0, a)))
    o.append(tube([(0, 0, 0), (0, 0, 0.32)], 0.030, 'noirmat', 10))
    q, c = unity_rot((tilt, 0, 0)), Vector((x, y, z))
    return [bend(p, lambda a, b, d: tuple(c + q @ Vector((a, b, d)))) for p in o]


def dash(half, y, z, deep=0.34, wheel_x=-0.38, van=False):
    """Planche de bord : casquette, compteurs, aérateurs, console, boîte à gants. z : bord côté passagers."""
    pts = [(z, y - 0.30, 0.03), (z - 0.005, y - 0.06, 0.03), (z + 0.05, y + 0.005, 0.04), (z + deep, y - 0.01, 0.02), (z + deep, y - 0.32, 0.02)]
    d = side(pts, -half, half, 'noirmat', 4)
    for x in (-half + 0.09, -0.12, 0.12, half - 0.09): cut(d, bx(x - 0.06, x + 0.06, y - 0.115, y - 0.055, z - 0.05, z + 0.02, 'dark', 0))
    cut(d, bx(0.18, half - 0.10, y - 0.265, y - 0.150, z - 0.05, z + 0.004, 'noirmat', 0))
    o = [bevel(d, 0.004)]
    for x in (-half + 0.09, -0.12, 0.12, half - 0.09): o += [bx(x - 0.058, x + 0.058, y - 0.108 + i * 0.013, y - 0.105 + i * 0.013, z - 0.002, z + 0.012, 'noirmat', 0) for i in range(4)]
    hood = side([(z - 0.03, y - 0.05, 0.01), (z - 0.045, y + 0.045, 0.02), (z + 0.03, y + 0.075, 0.03), (z + 0.20, y + 0.0, 0.02), (z + 0.20, y - 0.05, 0.01)], wheel_x - 0.19, wheel_x + 0.19, 'noirmat', 4)
    cut(hood, bx(wheel_x - 0.165, wheel_x + 0.165, y - 0.045, y + 0.040, z - 0.08, z + 0.005, 'dark', 0))
    o.append(bevel(hood, 0.005, 2))
    for dx in (-0.08, 0.08): o += [turned_z([(z - 0.004, 0.050), (z - 0.006, 0.044), (z + 0.004, 0.042), (z + 0.004, 0)], wheel_x + dx, y - 0.003, 'chrome', 20), turned_z([(z - 0.001, 0), (z - 0.001, 0.040), (z + 0.004, 0.040), (z + 0.004, 0)], wheel_x + dx, y - 0.003, 'ecran', 20)]
    con = side([(z - 0.03, y - 0.34, 0.02), (z - 0.035, y - 0.13, 0.02), (z + 0.05, y - 0.12, 0.01), (z + 0.05, y - 0.52, 0.01), (z - 0.03, y - 0.52, 0.03)], -0.115, 0.115, 'noirmat', 3)
    o += [bevel(con, 0.004), bx(-0.09, 0.09, y - 0.195, y - 0.145, z - 0.040, z - 0.02, 'ecran', 0.002)]
    o += [turned_z([(z - 0.055, 0), (z - 0.055, 0.017), (z - 0.03, 0.020), (z - 0.03, 0)], x, y - 0.235, 'zinc', 12) for x in (-0.06, 0, 0.06)]
    return o


def details(c, *a):
    return [o for x in a for o in (x if isinstance(x, (list, tuple)) else [x])]


def build(c, name):
    """Assemble : tôle percée, creusée, rainurée ; vitres ; garnitures. Rend (tôle, reste, vitres)."""
    paint = union(c.body(), c.cabin())
    # Creux de l'habitacle, sous une caisse qui garde ses flancs.
    inner = c.cabin(-0.030, 'ciel', c.cab[0] - 0.09)
    z0, z1 = c.tub
    tub = loft([(z, [(0, c.floor), (c.tubw - 0.04, c.floor), (c.tubw, c.floor + 0.05), (c.tubw, c.cab[0] - 0.14), (c.cab[2] - 0.05, c.cab[0] - 0.055), (0, c.cab[0] - 0.055)]) for z in (z0, z1)], 'moquette')
    cut(paint, tub, inner)
    for i, h in c.holes(): cut(paint, h)
    for z in c.axles:
        for s in (-1, 1): cut(paint, cyl((s * (c.w - 0.12), c.hub, z), c.arch, 0.52, 'x', 40, 'dark'))
    skin = c.body(0.02); cut(skin, c.body(-0.009))
    for g in c.seams: cut(paint, *g)
    paint = c.press(paint) if hasattr(c, 'press') else paint
    # La tôle et le reste : par matière.
    paint = bevel(paint, 0.004, 2, 38)
    glass = {}
    for (i, h) in c.holes(0.010):
        shell = c.cabin(-0.0075, 'vitreclaire'); cut(shell, c.cabin(-0.0120, 'vitreclaire'))
        glass.setdefault(i, []).append(repaint(intersect(repaint(h, 'vitreclaire'), shell), 'vitreclaire'))
    rest = c.ring(None) + c.fit()
    if '--poids' in sys.argv: print(sorted(((tris(o), o.data.materials[0].name, len(o.data.vertices)) for q in rest for o in (q if isinstance(q, list) else [q])), reverse=True)[:25])
    for z in c.axles:
        for s in (-1, 1): rest += wheel(s * (c.w - c.tyre / 2 - 0.022), z, c.hub, c.tyre, c.rim)
        rest.append(tube([(-c.w + 0.2, c.hub, z), (c.w - 0.2, c.hub, z)], 0.035, 'dark', 8))
    skin and bpy.data.objects.remove(skin)
    return paint, rest, glass


def split_mat(o, mat):
    """Sépare les faces d'une matière : (celles-là, les autres)."""
    k = [i for i, m in enumerate(o.data.materials) if m and m.name == mat]
    other = copy(o)
    for t, keep in ((o, True), (other, False)):
        bm = bmesh.new(); bm.from_mesh(t.data)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f.material_index in k) != keep], context='FACES')
        bm.to_mesh(t.data); bm.free()
    return o, other


def turn_all(objs):
    for o in objs: bend(o, lambda x, y, z: (z, y, -x))


# ---------- Pièces de carrosserie ----------

def lamp(x, y, z, w, h, d, yaw, mat='phare', tilt=0, r=0.03, slats=True):
    """Optique : bol sombre, réflecteur, glace. Renvoie (creux, pièces)."""
    pts = lambda g: [(-w / 2 - g, -h / 2 - g, r), (w / 2 + g, -h / 2 - g, r), (w / 2 + g, h / 2 + g, r), (-w / 2 - g, h / 2 + g, r)]
    place = lambda o: bend(o, lambda a, b, q: tuple(Vector((x, y, z)) + unity_rot((tilt, yaw, 0)) @ Vector((a, b, q))))
    hole = place(front(pts(0.004), -d, 0.2, 'dark', 3))
    glass = bevel(front(pts(0.0), -d + 0.01, -0.012, mat, 3), 0.006, 2)
    if slats:
        for i in range(int(w / 0.03)): cut(glass, box((-w / 2 + 0.03 * (i + 0.7), 0, -0.010), (0.003, h * 0.8, 0.006), mat))
    return hole, [place(glass)]


def mirrors(c, y, z, mat, x=None, big=1.0):
    out = []
    for s in (-1, 1):
        a = x or c.w - 0.02
        shell = cushion(a + 0.01, a + 0.01 + 0.17 * big, y - 0.055 * big, y + 0.065 * big, z - 0.045, z + 0.06, mat, 0.04, 0.006, 4)
        cut(shell, bx(a + 0.025, a - 0.005 + 0.17 * big, y - 0.042 * big, y + 0.052 * big, z - 0.10, z - 0.035, 'dark', 0))
        p = [shell, bx(a + 0.027, a - 0.007 + 0.17 * big, y - 0.040 * big, y + 0.050 * big, z - 0.040, z - 0.034, 'miroir', 0), tube([(a - 0.07, y - 0.05, z + 0.02), (a + 0.05, y - 0.02, z + 0.02)], 0.016, 'noirmat', 8)]
        if s < 0:
            q = [mirror_x(m) for m in p]
            for m in p: bpy.data.objects.remove(m)
            p = q
        out += p
    if x is None: pass
    return out


def handles(c, places, mat='noirmat'):
    out = []
    for z, y in places:
        for s in (-1, 1):
            x = s * (c.w - 0.005)
            out.append(tube([(x - s * 0.01, y, z + 0.075), (x + s * 0.024, y, z + 0.062), (x + s * 0.028, y, z), (x + s * 0.024, y, z - 0.062), (x - s * 0.01, y, z - 0.075)], [0.009, 0.010, 0.0095, 0.010, 0.009], mat, 8))
    return out


def grille(x, y0, y1, z, n, mat='noirmat', bar='noirmat', upright=0):
    o = [bx(-x, x, y0, y1, z - 0.05, z - 0.045, 'dark', 0)]
    o += [bx(-x, x, lerp(y0, y1, (i + 0.5) / n) - 0.006, lerp(y0, y1, (i + 0.5) / n) + 0.006, z - 0.045, z, bar, 0.002) for i in range(n)]
    o += [bx(lerp(-x, x, (i + 1) / (upright + 1)) - 0.005, lerp(-x, x, (i + 1) / (upright + 1)) + 0.005, y0, y1, z - 0.045, z - 0.006, mat, 0.001) for i in range(upright)]
    return o


def under(c, f, b):
    """Dessous : planche sombre, échappement, bavettes."""
    o = [bx(-c.w + 0.26, c.w - 0.26, c.sill - 0.02, c.sill + 0.12, b + 0.35, f - 0.35, 'dark', 0.02), tube([(-0.35, c.sill - 0.03, 0.4), (-0.35, c.sill - 0.03, b + 0.5), (-0.52, c.sill - 0.01, b + 0.35), (-0.52, c.sill - 0.005, b + 0.02)], 0.026, 'rouille', 10)]
    p = lathe([(b - 0.03, 0.020), (b - 0.03, 0.030), (b + 0.12, 0.030), (b + 0.12, 0.020), (b - 0.03, 0.020)], (-0.52, c.sill - 0.005, 0), 'z', 14, 'zinc')
    for z in c.axles:
        for s in (-1, 1): o.append(bx(s * (c.w - 0.22), s * (c.w - 0.03), 0.11, c.hub, z - c.arch - 0.012, z - c.arch - 0.004, 'caoutchouc', 0))
    return o + [p]


def car_inside(c, dy, dz, seatx=0.38, z=-0.28, back=-1.2):
    o = dash(c.tubw - 0.12, dy - 0.02, dz, 0.24) + steering(-seatx, dy - 0.01, dz - 0.17, -24)
    for s in (-1, 1): o += seat(s * seatx, z, 0.50, 0.60, 1.10)
    o += seat(0, back, 1.34, 0.62, 1.05, False, 12)
    # Console, levier, frein à main, contre-portes, pédales.
    o += [bx(-0.10, 0.10, c.floor, c.floor + 0.17, -0.45, dz - 0.05, 'noirmat', 0.02, seg=2), tube([(0, c.floor + 0.16, 0.22), (0.005, c.floor + 0.33, 0.17)], 0.007, 'chrome', 6), ball((0.005, c.floor + 0.345, 0.165), 0.024, 'noirmat', 12),
          turn([(c.floor + 0.165, 0.055), (c.floor + 0.21, 0.02), (c.floor + 0.22, 0.0)], 0, 0.22, 'siege', 12), tube([(0.05, c.floor + 0.18, -0.12), (0.05, c.floor + 0.25, 0.08)], 0.014, 'noirmat', 8)]
    for s in (-1, 1):
        x = s * (c.tubw - 0.006)
        for a, b in ((z - 0.0, dz + 0.02), (-1.0, z - 0.09)):
            o += [bx(x - s * 0.03, x, c.floor + 0.10, c.cab[0] - 0.02, a, b, 'noirmat', 0.008, seg=2), bx(x - s * 0.075, x - s * 0.02, 0.70, 0.745, a + 0.08, b - 0.16, 'noirmat', 0.012, seg=2),
                  tube([(x - s * 0.036, 0.80, b - 0.16), (x - s * 0.060, 0.80, b - 0.13), (x - s * 0.036, 0.80, b - 0.08)], 0.006, 'chrome', 6), cyl((x - s * 0.034, 0.56, b - 0.20), 0.07, 0.012, 'x', 20, 'dark')]
    m = c.roof[0][0]
    zr = [q for q in c.roofline if q[1] > c.cab[1] - 0.06][0]
    o += [cushion(-0.115, 0.115, zr[1] - 0.12, zr[1] - 0.055, zr[0] - 0.05, zr[0] - 0.02, 'noirmat', 0.012, 0.002, 2), bx(-0.105, 0.105, zr[1] - 0.112, zr[1] - 0.062, zr[0] - 0.052, zr[0] - 0.048, 'miroir', 0)]
    for s in (-1, 1): o.append(bx(s * 0.38 - 0.17, s * 0.38 + 0.17, zr[1] - 0.060, zr[1] - 0.045, zr[0] - 0.20, zr[0] - 0.05, 'ciel', 0.006))
    # Plage arrière.
    o.append(bx(-c.tubw + 0.05, c.tubw - 0.05, c.cab[0] - 0.02, c.cab[0] + 0.004, c.tub[0] - 0.02, c.tub[0] + 0.24, 'moquette', 0.004))
    return o


# ---------- Modèles ----------

def berline():
    c = Car(length=(2.13, -2.13), w=0.90, sill=0.215, soft=0.18, deck=[(2.13, 0.72), (1.95, 0.80), (0.95, 0.945), (-1.45, 0.985), (-2.0, 0.965), (-2.13, 0.94)], rnose=0.30, rtail=0.20, shrink=(0.20, 0.09, 0.06), taperf=(0.75, 0.05), taperb=(0.6, 0.035),
            shoulder=0.10, round=0.16, crown=1.0, cab=(0.94, 1.425, 0.80, 0.615), roof=[(1.02, 0.90), (0.17, 1.375), (-0.05, 1.41), (-0.45, 1.425), (-0.88, 1.375), (-1.66, 0.93)], roofround=0.07, roofcrown=0.05, belly=0.012, bowed=0.12,
            panes=[[(0.64, 0.995), (0.13, 1.300), (-0.27, 1.345), (-0.27, 0.995)], [(-0.345, 0.995), (-0.345, 1.345), (-0.80, 1.310), (-1.14, 1.13), (-1.12, 0.995)]], shield=[(0.70, 0.975), (0.535, 1.355)], rear=[(0.66, 1.01), (0.52, 1.345)], middle=0.05, middleb=-0.85,
            floor=0.40, tub=(-1.40, 0.78), tubw=0.80, axles=(1.33, -1.33), hub=0.32, arch=0.365, tyre=0.205, rim='alu')
    c.seams = [groove([(0.80, 0.30, 0.10), (0.78, 0.955, 0.02), (-0.305, 0.965, 0.02), (-0.305, 0.30, 0.05)], c.w - 0.035, 1.1), groove([(-0.305, 0.30, 0.05), (-0.305, 0.965, 0.02), (-1.16, 0.965, 0.03), (-1.12, 0.72, 0.10), (-0.96, 0.52, 0.1), (-0.94, 0.30, 0.03)], c.w - 0.035, 1.1),
               [groove_top([(-0.70, 0.99), (0.70, 0.99), (0.62, 1.93), (-0.62, 1.93)], 0.77, 1.2)], [groove_top([(-0.66, -1.72), (0.66, -1.72), (0.62, -2.08), (-0.62, -2.08)], 0.95, 1.2)],
               [cut(cyl((0.88, 0.80, -1.62), 0.075, 0.06, 'x', 24, 'dark'), cyl((0.86, 0.80, -1.62), 0.070, 0.12, 'x', 24, 'dark'))]]
    lamps = []
    for s in (-1, 1): lamps += [lamp(s * 0.60, 0.655, 2.085, 0.40, 0.125, 0.16, s * 24, tilt=-14), lamp(s * 0.62, 0.79, -2.095, 0.36, 0.13, 0.13, 180 + s * -16, 'feu', tilt=0, slats=False), lamp(s * 0.60, 0.40, 2.085, 0.12, 0.09, 0.10, s * 18, slats=False)]
    c.seams += [[l[0]] for l in lamps] + [[bx(-0.36, 0.36, 0.60, 0.70, 2.05, 2.3, 'dark', 0)], [bx(-0.42, 0.42, 0.325, 0.445, 2.03, 2.3, 'dark', 0)], [bx(-0.30, 0.30, 0.69, 0.83, -2.4, -2.095, 'tole', 0)]]
    c.fit = lambda: details(c, [l[1] for l in lamps], grille(0.355, 0.603, 0.697, 2.105, 4, bar='chrome'), grille(0.41, 0.33, 0.44, 2.075, 3, upright=5), plate(0.515, 2.134), plate(0.757, -2.100, True), mirrors(c, 1.02, 0.60, 'tole', 0.83), handles(c, [(-0.20, 0.835), (-1.0, 0.835)], 'tole'),
        [bevel(front([(-0.62, 0.30, 0.03), (0.62, 0.30, 0.03), (0.58, 0.40, 0.03), (-0.58, 0.40, 0.03)], -2.145, -2.05, 'noirmat', 3), 0.008)], under(c, 2.13, -2.13), car_inside(c, 0.93, 0.62), wiper((-0.10, 0.985, 0.93), (-0.62, 0.995, 0.80), (0, 0.8, 0.6)), wiper((0.45, 0.985, 0.90), (-0.04, 1.00, 0.93), (0, 0.8, 0.6)),
        [tube([(0.0, 1.415, -0.80), (0.0, 1.55, -0.98)], [0.005, 0.002], 'noirmat', 6)], [bx(s * (c.w - 0.02), s * (c.w + 0.006), 0.275, 0.325, -0.90, 0.92, 'noirmat', 0.006) for s in (-1, 1)])
    return c


def ancienne():
    c = Car(length=(2.09, -2.09), w=0.88, sill=0.245, soft=0.05, deck=[(2.09, 0.84), (2.0, 0.855), (0.85, 0.905), (-1.35, 0.93), (-2.0, 0.905), (-2.09, 0.89)], rnose=0.05, rtail=0.05, shrink=(0.035, 0.03, 0.05), taperf=(0.5, 0.02), taperb=(0.5, 0.02),
            shoulder=0.065, round=0.07, crown=0.6, cab=(0.91, 1.415, 0.82, 0.675), roof=[(0.86, 0.87), (0.36, 1.350), (0.18, 1.395), (-0.35, 1.415), (-0.95, 1.40), (-1.08, 1.355), (-1.42, 0.89)], roofround=0.045, roofcrown=0.03, belly=0.004, bowed=0.035,
            panes=[[(0.60, 0.965), (0.265, 1.320), (-0.22, 1.340), (-0.22, 0.965)], [(-0.295, 0.965), (-0.295, 1.340), (-0.90, 1.335), (-1.06, 0.965)]], shield=[(0.735, 0.950), (0.605, 1.340)], rear=[(0.715, 0.965), (0.605, 1.340)], middle=0.25, middleb=-0.98,
            floor=0.40, tub=(-1.28, 0.70), tubw=0.80, axles=(1.30, -1.30), hub=0.31, arch=0.350, tyre=0.175, rim='cap')
    c.seams = [groove([(0.72, 0.31, 0.03), (0.72, 0.925, 0.02), (-0.258, 0.935, 0.02), (-0.258, 0.31, 0.02)], c.w - 0.03, 1.1), groove([(-0.258, 0.31, 0.02), (-0.258, 0.935, 0.02), (-1.09, 0.935, 0.02), (-1.05, 0.66, 0.06), (-0.92, 0.50, 0.06), (-0.92, 0.31, 0.02)], c.w - 0.03, 1.1),
               [groove_top([(-0.78, 0.84), (0.78, 0.84), (0.78, 2.03), (-0.78, 2.03)], 0.82, 1.2)], [groove_top([(-0.76, -1.50), (0.76, -1.50), (0.76, -2.03), (-0.76, -2.03)], 0.875, 1.2)]]
    lamps = []
    for s in (-1, 1): lamps += [lamp(s * 0.60, 0.695, 2.088, 0.34, 0.165, 0.10, 0, r=0.012), lamp(s * 0.815, 0.695, 2.083, 0.075, 0.165, 0.08, 0, 'orange', r=0.008), lamp(s * 0.62, 0.715, -2.087, 0.30, 0.145, 0.08, 180, 'feu', r=0.010), lamp(s * 0.815, 0.715, -2.082, 0.070, 0.145, 0.07, 180, 'orange', r=0.008)]
    c.seams += [[l[0]] for l in lamps] + [[bx(-0.41, 0.41, 0.615, 0.775, 2.04, 2.3, 'dark', 0)]]
    def bumper(z, s):
        b = bevel(top([(-0.90, z - s * 0.28), (-0.89, z + s * 0.01, 0.05), (-0.62, z + s * 0.045, 0.10), (0.62, z + s * 0.045, 0.10), (0.89, z + s * 0.01, 0.05), (0.90, z - s * 0.28), (0.84, z - s * 0.28), (0.82, z - s * 0.05), (-0.82, z - s * 0.05), (-0.84, z - s * 0.28)], 0.375, 0.525, 'noirmat', 5), 0.012, 2)
        return [b, bx(-0.60, 0.60, 0.462, 0.482, z + s * 0.040, z + s * 0.052, 'chrome', 0.003)]
    c.fit = lambda: details(c, [l[1] for l in lamps], grille(0.405, 0.62, 0.77, 2.086, 6, bar='chrome'), bumper(2.09, 1), bumper(-2.09, -1), plate(0.575, 2.100), plate(0.700, -2.096, True), mirrors(c, 0.995, 0.56, 'noirmat', 0.82, 0.9), handles(c, [(-0.16, 0.80), (-0.98, 0.80)], 'chrome'),
        [bx(s * (c.w - 0.008), s * (c.w + 0.010), 0.575, 0.625, a, b, 'noirmat', 0.005) for s in (-1, 1) for a, b in ((-0.915, -0.262), (-0.254, 0.716), (-2.02, -1.68), (1.68, 2.02))], under(c, 2.09, -2.09), car_inside(c, 0.90, 0.53, back=-1.16),
        wiper((-0.12, 0.925, 0.80), (-0.62, 0.945, 0.755), (0, 0.7, 0.7)), wiper((0.42, 0.925, 0.80), (-0.06, 0.945, 0.785), (0, 0.7, 0.7)), [tube([(0.74, 0.87, 0.95), (0.75, 1.55, 0.72)], [0.004, 0.0015], 'chrome', 6)])
    return c


def compacte():
    c = Car(length=(2.05, -2.05), w=0.88, sill=0.225, soft=0.18, deck=[(2.05, 0.74), (1.85, 0.84), (1.02, 0.975), (-1.4, 1.02), (-1.95, 0.99), (-2.05, 0.96)], rnose=0.32, rtail=0.14, shrink=(0.21, 0.10, 0.07), taperf=(0.7, 0.05), taperb=(0.5, 0.03),
            shoulder=0.11, round=0.14, crown=1.0, cab=(0.96, 1.445, 0.80, 0.645), roof=[(1.12, 0.93), (0.40, 1.375), (0.18, 1.420), (-0.55, 1.445), (-1.40, 1.390), (-1.52, 1.345), (-1.96, 0.94)], roofround=0.075, roofcrown=0.05, belly=0.012, bowed=0.12,
            panes=[[(0.75, 1.025), (0.315, 1.325), (-0.20, 1.370), (-0.20, 1.025)], [(-0.275, 1.025), (-0.275, 1.370), (-0.95, 1.352), (-0.95, 1.025)], [(-1.035, 1.045), (-1.035, 1.345), (-1.27, 1.325), (-1.46, 1.10)]], shield=[(0.70, 1.005), (0.56, 1.365)], rear=[(0.66, 1.05), (0.57, 1.335)], middle=0.30, middleb=-1.35,
            floor=0.40, tub=(-1.38, 0.86), tubw=0.785, axles=(1.30, -1.32), hub=0.31, arch=0.355, tyre=0.190, rim='steel')
    c.seams = [groove([(0.84, 0.31, 0.10), (0.83, 0.985, 0.02), (-0.238, 0.995, 0.02), (-0.238, 0.31, 0.05)], c.w - 0.035, 1.1), groove([(-0.238, 0.31, 0.05), (-0.238, 0.995, 0.02), (-0.99, 1.0, 0.03), (-1.02, 0.72, 0.1), (-0.93, 0.52, 0.1), (-0.92, 0.31, 0.03)], c.w - 0.035, 1.1),
               [groove_top([(-0.70, 1.06), (0.70, 1.06), (0.60, 1.82), (-0.60, 1.82)], 0.80, 1.2)], [cut(front([(-0.72, 0.52, 0.06), (0.72, 0.52, 0.06), (0.70, 1.02, 0.03), (-0.70, 1.02, 0.03)], -2.3, -1.99, 'dark'), front([(-0.714, 0.526, 0.055), (0.714, 0.526, 0.055), (0.694, 1.014, 0.025), (-0.694, 1.014, 0.025)], -2.4, -1.9, 'dark'))]]
    lamps = []
    for s in (-1, 1): lamps += [lamp(s * 0.57, 0.70, 1.985, 0.36, 0.165, 0.18, s * 28, tilt=-22, r=0.05), lamp(s * 0.745, 0.83, -2.015, 0.20, 0.24, 0.12, 180 + s * -22, 'feu', r=0.04, slats=False), lamp(s * 0.58, 0.42, 2.000, 0.13, 0.09, 0.10, s * 18, slats=False)]
    c.seams += [[l[0]] for l in lamps] + [[bx(-0.33, 0.33, 0.60, 0.665, 1.96, 2.3, 'dark', 0)], [bx(-0.42, 0.42, 0.33, 0.46, 1.96, 2.3, 'dark', 0)]]
    c.fit = lambda: details(c, [l[1] for l in lamps], grille(0.325, 0.603, 0.662, 2.02, 2, bar='chrome'), grille(0.41, 0.335, 0.455, 2.00, 4, upright=4), plate(0.535, 2.056), plate(0.665, -2.054, True), mirrors(c, 1.055, 0.72, 'tole', 0.82), handles(c, [(-0.14, 0.865), (-0.86, 0.865)], 'noirmat'),
        [bevel(front([(-0.80, 0.31, 0.05), (0.80, 0.31, 0.05), (0.80, 0.475, 0.03), (-0.80, 0.475, 0.03)], -2.085, -1.99, 'noirmat'), 0.012, 2)], under(c, 2.05, -2.05), car_inside(c, 0.96, 0.70), wiper((-0.10, 1.015, 1.04), (-0.62, 1.02, 0.91), (0, 0.8, 0.6)), wiper((0.45, 1.015, 1.0), (-0.04, 1.03, 1.035), (0, 0.8, 0.6)),
        wiper((0.0, 1.035, -1.955), (0.38, 1.06, -1.92), (0, 0.6, -0.8)), [tube([(0.0, 1.425, -1.15), (0.0, 1.56, -1.34)], [0.005, 0.002], 'noirmat', 6)], [bx(s * (c.w - 0.008), s * (c.w + 0.008), 0.40, 0.445, a, b, 'noirmat', 0.005) for s in (-1, 1) for a, b in ((-0.90, -0.242), (-0.234, 0.835))])
    return c


def van(windows):
    c = Car(length=(2.94, -2.99), w=1.06, sill=0.27, soft=0.14, deck=[(2.94, 0.92), (2.80, 1.06), (1.90, 1.330), (1.70, 1.385), (-2.9, 1.385), (-2.99, 1.38)], rnose=0.26, rtail=0.06, shrink=(0.17, 0.08, 0.08), taperf=(0.8, 0.05), taperb=(0.3, 0.012),
            shoulder=0.13, round=0.03, crown=0.5, cab=(1.34, 2.365, 1.045, 0.945), roof=[(1.90, 1.30), (1.02, 2.215), (0.74, 2.335), (-0.8, 2.365), (-2.78, 2.355), (-2.93, 2.29), (-2.985, 1.30)], roofround=0.09, roofcrown=0.05, belly=0.016, bowed=0.10,
            panes=[[(1.60, 1.43), (1.05, 2.045), (0.63, 2.09), (0.63, 1.43)]] + ([[(z, 1.43), (z, 2.075), (z - 1.02, 2.075), (z - 1.02, 1.43)] for z in (0.49, -0.63, -1.75)] if windows else []), shield=[(0.93, 1.42), (0.82, 2.17)], rear=[(0.82, 1.45), (0.77, 2.12)] if windows else None, middle=0.80, middleb=-2.80,
            floor=0.50, tub=(-2.90, 1.72), tubw=0.985, axles=(2.0, -1.95), hub=0.36, arch=0.425, tyre=0.225, rim='steel')
    c.seams = [groove([(1.66, 0.42, 0.10), (1.64, 1.335, 0.02), (0.57, 1.345, 0.02), (0.57, 0.42, 0.04)], c.w - 0.035, 1.2), groove([(0.555, 0.42, 0.04), (0.555, 1.355, 0.02), (-0.61, 1.355, 0.02), (-0.61, 0.42, 0.04)], c.w - 0.035, 1.2),
               [groove_top([(-0.86, 1.95), (0.86, 1.95), (0.76, 2.76), (-0.76, 2.76)], 1.0, 1.5)], [bx(-0.004, 0.004, 0.45, 2.30, -3.2, -2.965, 'dark', 0)]]
    # Nervures des flancs tôlés, rail de porte.
    for s in (-1, 1):
        c.seams.append([bx(s * (c.w - 0.012), s * 1.3, 1.265, 1.300, -2.35, -0.62, 'dark', 0)])
        if not windows:
            for a, b in ((-0.52, 0.45), (-1.66, -0.70), (-2.80, -1.84)): c.seams.append([side([(b, 1.47, 0.06), (b, 2.10, 0.06), (a, 2.10, 0.06), (a, 1.47, 0.06)], s * 1.012, s * 1.3, 'tole', 4)] if False else [])
    c.seams = [g for g in c.seams if g]
    lamps = []
    for s in (-1, 1): lamps += [lamp(s * 0.74, 0.86, 2.870, 0.38, 0.23, 0.18, s * 24, tilt=-14, r=0.04), lamp(s * 0.965, 1.05, -2.990, 0.115, 0.46, 0.10, 180, 'feu', r=0.02, slats=False), lamp(s * 0.965, 1.36, -2.988, 0.115, 0.13, 0.10, 180, 'orange', r=0.02, slats=False)]
    c.seams += [[l[0]] for l in lamps] + [[bx(-0.46, 0.46, 0.76, 0.93, 2.80, 3.2, 'dark', 0)]]
    def inside():
        o = dash(c.tubw - 0.10, 1.33, 1.42, 0.24, -0.42) + steering(-0.42, 1.37, 1.30, -52, 0.20)
        o += seat(-0.44, 0.76, 0.56, 0.95, 1.58) + seat(0.42, 0.76, 0.94, 0.95, 1.58)
        o += [bx(-0.7, 0.7, c.floor, 0.72, 0.74, 1.15, 'noirmat', 0.02)]
        if windows:
            for z in (-0.6, -1.7): o += seat(-0.02, z, 1.70, 0.95, 1.52) + [bx(-0.7, 0.66, c.floor, 0.74, z + 0.05, z + 0.4, 'noirmat', 0.02)]
        else: o += [bevel(front([(-0.975, c.floor), (0.975, c.floor), (0.985, 1.4), (0.90, 2.24, 0.05), (-0.90, 2.24, 0.05), (-0.985, 1.4)], 0.50, 0.545, 'zinc'), 0.004)]
        for s in (-1, 1): o += [bx(s * (c.tubw - 0.036), s * (c.tubw - 0.004), 0.62, 1.34, 0.66, 1.56, 'noirmat', 0.01), bx(s * (c.tubw - 0.09), s * (c.tubw - 0.03), 1.13, 1.18, 0.80, 1.35, 'noirmat', 0.015)]
        o += [bx(s * 0.42 - 0.22, s * 0.42 + 0.22, 2.175, 2.195, 0.72, 0.92, 'ciel', 0.006) for s in (-1, 1)]
        return o
    def bumper(z, s, y0, y1):
        return bevel(top([(-1.05, z - s * 0.42), (-1.03, z - s * 0.10, 0.08), (-0.78, z + s * 0.035, 0.16), (0.78, z + s * 0.035, 0.16), (1.03, z - s * 0.10, 0.08), (1.05, z - s * 0.42), (0.95, z - s * 0.42), (0.92, z - s * 0.12), (-0.92, z - s * 0.12), (-0.95, z - s * 0.42)], y0, y1, 'noirmat', 5), 0.02, 2)
    c.fit = lambda: details(c, [l[1] for l in lamps], grille(0.45, 0.765, 0.925, 2.885, 5, bar='noirmat'), bumper(2.95, 1, 0.34, 0.62), [bevel(top([(-1.04, -2.90), (-1.04, -3.0, 0.04), (-0.98, -3.045, 0.04), (0.98, -3.045, 0.04), (1.04, -3.0, 0.04), (1.04, -2.90)], 0.36, 0.53, 'noirmat', 3), 0.012, 2)],
        plate(0.50, 2.990), plate(0.70, -3.000, True), mirrors(c, 1.56, 1.58, 'noirmat', 1.03, 1.25), handles(c, [(0.68, 1.16), (0.44, 1.16)]), [bx(s * (c.w - 0.008), s * (c.w + 0.016), 0.52, 0.64, a, b, 'noirmat', 0.008) for s in (-1, 1) for a, b in ((-1.50, -0.614), (-0.606, 0.553), (0.572, 1.55), (-2.92, -2.40))],
        [cyl((s * 0.885, y, -2.992), 0.016, 0.13, 'y', 10, 'noirmat') for s in (-1, 1) for y in (0.72, 1.62, 2.02)], bar_handles_van(), under(c, 2.94, -2.99), inside(),
        wiper((-0.10, 1.40, 1.80), (-0.78, 1.44, 1.64), (0, 0.6, 0.8)), wiper((0.62, 1.40, 1.74), (-0.02, 1.44, 1.76), (0, 0.6, 0.8)), [tube([(0.5, 2.34, 0.55), (0.5, 2.55, 0.35)], [0.006, 0.002], 'noirmat', 6)],
        [] if windows else [bx(s * 1.028, s * 1.045, 1.62, 1.655, -2.86, 0.48, 'tole', 0.006, rot=(0, 0, s * 5.6)) for s in (-1, 1)] + [bx(x - 0.03, x + 0.03, 2.335, 2.365, -2.6, 0.4, 'tole', 0.008) for x in (-0.6, -0.2, 0.2, 0.6)])
    return c


def bar_handles_van():
    return [tube([(0.07, 1.02, -2.985), (0.07, 1.02, -3.025), (0.07, 1.22, -3.025), (0.07, 1.22, -2.985)], 0.009, 'noirmat', 8)]


CARS = dict(Berline=berline, Ancienne=ancienne, Compacte=compacte, Fourgon=lambda: van(False), Minibus=lambda: van(True))


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    trial = 'essai' in args
    for a in [a for a in args if a != 'essai' and a[0] != '-'] or list(CARS):
        clean()
        c = CARS[a]()
        paint, rest, glass = build(c, a)
        # Rétroviseurs, poignées : peints aussi.
        painted, other = split_mat(join(paint, *rest), 'tole')
        for g in glass.values(): turn_all(g)
        turn_all([painted, other])
        Piece('Cars/' + a, painted); Piece(f'Cars/{a}_reste', other)
        for i, g in sorted(glass.items()): Piece(f'Cars/{a}_vitre{i}', *g, clear=True)
        make('Voiture_' + a, 2048, bake_it=not trial, coats={'_brule': BURNT}, samples=16, views=[dict(yaw=55, pitch=16), dict(yaw=-125, pitch=20), dict(yaw=90, pitch=4), dict(yaw=20, pitch=38, lens=90)], res=(1400, 800))


if __name__ == '__main__': main()
