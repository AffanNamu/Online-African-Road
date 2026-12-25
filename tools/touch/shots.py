"""Puts the drawings of tools/touch/preview over photos of the real game. Test drawings, not pictures from the game.
Usage: python3 tools/touch/shots.py <drawings-dir> <outside.png> <inside.png> <out-dir>      (needs Pillow)"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
src, outside, inside, out = sys.argv[1:5]; os.makedirs(out, exist_ok=True)
FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Project/Resources/UI/Fonts/Montserrat-%s.ttf')
photos = {'outside': Image.open(outside).convert('RGB'), 'inside': Image.open(inside).convert('RGB')}


def cover(im, w, h):
    """The game keeps its height of view: a wider screen shows more at the sides. A 16:9 photo cannot show that, so it is cut at the top and bottom."""
    k = max(w / im.width, h / im.height); im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS); x, y = (im.width - w) // 2, (im.height - h) // 2; return im.crop((x, y, x + w, y + h))


for line in open(os.path.join(src, 'index.tsv')):
    name, w, h, dpr, kind = line.rstrip('\n').split('\t'); w, h, dpr = int(w), int(h), float(dpr); im = cover(photos[kind], w, h).convert('RGBA')
    lay = Image.frombytes('RGBA', (w, h), open(os.path.join(src, name + '.rgba'), 'rb').read()); r, g, b, a = lay.split(); base = Image.composite(Image.new('RGBA', (w, h), (0, 0, 0, 255)), im, a); px = Image.merge('RGB', (r, g, b))
    from PIL import ImageChops
    im = ImageChops.add(base.convert('RGB'), px).convert('RGBA'); text = Image.new('RGBA', (w, h)); d = ImageDraw.Draw(text)
    for t in open(os.path.join(src, name + '.words')):
        s, x, y, tw, size, bold, align, cr, cg, cb, ca = t.rstrip('\n').split('\t'); x, y, tw, size, align = float(x), float(y), float(tw), float(size), int(align); f = ImageFont.truetype(FONTS % ('Bold' if bold == '1' else 'SemiBold'), max(6, round(size * dpr)))
        ax = x + align * tw / 2; d.text((ax * dpr, h - y * dpr), s, font=f, fill=tuple(round(float(c) * 255) for c in (cr, cg, cb, ca)), anchor={-1: 'lm', 0: 'mm', 1: 'rm'}[align])
    Image.alpha_composite(im, text).convert('RGB').save(os.path.join(out, name + '.png'))
