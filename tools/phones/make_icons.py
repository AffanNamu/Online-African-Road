#!/usr/bin/env python3
"""The app icon and the opening picture of the phone apps, drawn from the game's own mark (Assets/_Project/Resources/UI/logo_mark.png): gold on near-black.

Written into the git-ignored Assets/_Project/Generated/AppIcon by the build (docs/PHONE_APPS.md), so no picture is kept twice in the repository.
  icon.png        the whole icon, square and without see-through parts (Apple refuses those); each phone rounds the corners itself
  icon_back.png, icon_front.png   the two layers of an Android 8 icon: a phone cuts a circle, a drop or a square out of them, so the mark stays inside the middle 66 of 108 parts
  splash.png      the mark alone, for the opening picture
Usage: python3 tools/phones/make_icons.py [out-folder]      (needs Pillow)
"""
import os, sys
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets/_Project/Generated/AppIcon")
N = 1024


def ground():
    """Near-black, a little lighter in the upper middle, like the game's own panels."""
    small = Image.new("RGB", (64, 64))
    for y in range(64):
        for x in range(64):
            d = min(1.0, (((x - 31.5) / 40) ** 2 + ((y - 22) / 46) ** 2) ** 0.5)
            small.putpixel((x, y), tuple(round(a + (b - a) * d) for a, b in zip((38, 42, 54), (8, 10, 14))))
    return small.resize((N, N), Image.BICUBIC).filter(ImageFilter.GaussianBlur(8))


def mark(size):
    m = Image.open(os.path.join(ROOT, "Assets/_Project/Resources/UI/logo_mark.png")).convert("RGBA"); m = m.crop(m.getbbox())
    s = size / max(m.size); return m.resize((round(m.width * s), round(m.height * s)), Image.LANCZOS)


def centred(base, m):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0)); layer.alpha_composite(m, ((base.width - m.width) // 2, (base.height - m.height) // 2)); return layer


def main():
    os.makedirs(OUT, exist_ok=True); g = ground().convert("RGBA")
    whole = g.copy(); m = centred(g, mark(int(N * 0.66)))
    glow = m.filter(ImageFilter.GaussianBlur(36)); glow.putalpha(glow.getchannel("A").point(lambda a: a * 45 // 100)); whole.alpha_composite(glow); whole.alpha_composite(m)
    whole.convert("RGB").save(os.path.join(OUT, "icon.png"))
    g.convert("RGB").save(os.path.join(OUT, "icon_back.png"))
    centred(g, mark(int(N * 0.41))).save(os.path.join(OUT, "icon_front.png"))
    s = Image.new("RGBA", (512, 512), (0, 0, 0, 0)); s.alpha_composite(mark(420), ((512 - mark(420).width) // 2, (512 - mark(420).height) // 2)); s.save(os.path.join(OUT, "splash.png"))
    print("app icon and opening picture written to", OUT)


if __name__ == "__main__":
    main()
