"""Dessine les marquages d'un flanc (appelé par atelier.marks ; Pillow, police libre livrée avec Windows non redistribuée : seul le dessin l'est)."""
import json, sys
from PIL import Image, ImageDraw, ImageFont
j = json.loads(sys.stdin.buffer.read())
ch = [Image.new('L', (j['w'], j['h']), 0) for _ in range(3)]
for text, z, y, h, c in j['items']:
    d = ImageDraw.Draw(ch[c]); px = h * j['ppm']
    x = (z - j['z0'] if j['sign'] > 0 else j['z1'] - z) * j['ppm']; v = (j['y1'] - y) * j['ppm']
    if text.startswith('<'):
        k = text.strip('<>')
        if k == 'O': d.ellipse([x - px / 2, v - px / 2, x + px / 2, v + px / 2], fill=255)
        elif k == '|': d.rectangle([x - px / 10, v - px / 2, x + px / 10, v + px / 2], fill=255)
        elif k == '-': d.rectangle([x - px / 2, v - px / 10, x + px / 2, v + px / 10], fill=255)
        elif k == 'cadre': d.rounded_rectangle([x - px, v - px / 2, x + px, v + px / 2], px / 6, outline=255, width=max(1, int(px / 14)))
        elif k == 'balle': d.rounded_rectangle([x - px * .18, v - px * .3, x + px * .18, v + px / 2], 2, fill=255); d.pieslice([x - px * .18, v - px / 2, x + px * .18, v - px * .05], 180, 360, fill=255)
        continue
    f = ImageFont.truetype('bahnschrift.ttf', max(6, int(px * 1.35)))
    d.text((x, v), text, font=f, fill=255, anchor='mm')
Image.merge('RGB', ch).save(j['path'])
