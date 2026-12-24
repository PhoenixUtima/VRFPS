"""Logo VRFPS, dessiné ici (aucune police) : le V est un cran de mire, le point orange est le guidon. Écrit les SVG à côté de ce fichier."""
import os
here = os.path.dirname(os.path.abspath(__file__))
OS, AMBRE, NUIT = "#E9E4D8", "#F08A24", "#14171A"
def poly(pts, c): return f'<polygon points="{" ".join(f"{x:g},{y:g}" for x, y in pts)}" fill="{c}"/>'
def holed(outer, inner, c):
    d = lambda p: "M" + " L".join(f"{x:g} {y:g}" for x, y in p) + " Z"
    return f'<path d="{d(outer)} {d(inner)}" fill-rule="evenodd" fill="{c}"/>'
def shift(pts, dx): return [(x + dx, y) for x, y in pts]
def v(x, ink=OS, dot=AMBRE):
    left = [(0, 0), (27, 0), (55, 72), (55, 100), (39, 100)]
    right = [(118 - a, b) for a, b in left]
    post = [(54, 26), (64, 26), (64, 60), (59, 73), (54, 60)]
    return poly(shift(left, x), ink) + poly(shift(right, x), ink) + poly(shift(post, x), ink) + f'<circle cx="{x+59}" cy="11" r="8.5" fill="{dot}"/>'
def r(x, c=OS):
    return (poly(shift([(0, 0), (22, 0), (22, 100), (0, 100)], x), c)
        + holed(shift([(27, 0), (66, 0), (78, 12), (78, 50), (66, 62), (27, 62)], x), shift([(27, 20), (56, 20), (56, 42), (27, 42)], x), c)
        + poly(shift([(35, 67), (58, 67), (80, 100), (55, 100)], x), c))
def f(x, c=OS):
    return (poly(shift([(0, 0), (22, 0), (22, 100), (0, 100)], x), c) + poly(shift([(27, 0), (74, 0), (66, 20), (27, 20)], x), c)
        + poly(shift([(27, 41), (62, 41), (54, 61), (27, 61)], x), c))
def p(x, c=OS):
    return (poly(shift([(0, 0), (22, 0), (22, 100), (0, 100)], x), c)
        + holed(shift([(27, 0), (66, 0), (78, 12), (78, 52), (66, 64), (27, 64)], x), shift([(27, 20), (56, 20), (56, 44), (27, 44)], x), c))
def s(x, c=OS):
    return (poly(shift([(12, 0), (78, 0), (70, 20), (22, 20), (22, 38), (48, 38), (48, 60), (12, 60), (0, 48), (0, 12)], x), c)
        + poly(shift([(53, 38), (66, 38), (78, 50), (78, 88), (66, 100), (0, 100), (8, 80), (56, 80), (56, 60), (53, 60)], x), c))
def svg(w, h, body, back=None):
    bg = f'<rect width="{w}" height="{h}" fill="{back}"/>' if back else ""
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w*2}" height="{h*2}">{bg}{body}</svg>'
word = lambda c=OS: v(0, c) + r(132, c) + f(226, c) + p(312, c) + s(404, c)
W = 482
open(f"{here}/logo.svg", "w").write(svg(W, 100, word()))
open(f"{here}/logo-fond.svg", "w").write(svg(W + 120, 220, f'<g transform="translate(60 60)">{word()}</g>', NUIT))
# Icône : le V seul ; tout tient dans le rond du milieu (Android rogne les coins).
open(f"{here}/icone.svg", "w").write(svg(256, 256, f'<g transform="translate(54 66) scale(1.255)">{v(0)}</g>', NUIT))
open(f"{here}/icone-devant.svg", "w").write(svg(256, 256, f'<g transform="translate(72 80) scale(0.95)">{v(0)}</g>'))
