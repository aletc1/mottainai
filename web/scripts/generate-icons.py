#!/usr/bin/env python3
"""
Draws the app icons from the same mark as public/favicon.svg (a white "M" on dark navy), so they can be regenerated without a design tool:

    python3 scripts/generate-icons.py

pwa-192.png and pwa-512.png keep the rounded corners ("any"); pwa-maskable-512.png and apple-touch-icon.png are full-bleed with the mark inside the
central 80 % so a launcher's mask (a circle, a squircle) never cuts it. Needs Pillow.
"""
from pathlib import Path

from PIL import Image, ImageDraw

NAVY = (15, 23, 42, 255)
WHITE = (248, 250, 252, 255)
POINTS = [(16, 46), (16, 20), (32, 38), (48, 20), (48, 46)]  # in the favicon's 64 x 64 box
STROKE = 6
SCALE = 8  # draw large, then shrink: smooth edges without a vector library

out = Path(__file__).resolve().parent.parent / "public"


def draw(size: int, rounded: bool, inner: float) -> Image.Image:
    big = size * SCALE
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    canvas = ImageDraw.Draw(image)
    if rounded:
        canvas.rounded_rectangle((0, 0, big - 1, big - 1), radius=big * 14 / 64, fill=NAVY)
    else:
        canvas.rectangle((0, 0, big, big), fill=NAVY)

    # The mark fills `inner` of the icon, centred (the favicon's mark sits in 16..48 of 64, so 32 units wide).
    unit = big * inner / 32
    offset = big / 2 - 32 * unit / 2
    pts = [(offset + (x - 16) * unit, big / 2 + (y - 33) * unit) for x, y in POINTS]
    width = STROKE * unit
    canvas.line(pts, fill=WHITE, width=round(width), joint="curve")
    for x, y in (pts[0], pts[-1]):  # round caps
        canvas.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=WHITE)
    return image.resize((size, size), Image.LANCZOS)


# `inner` is how much of the icon the 32-unit-wide mark spans: 0.5 of the box for "any" icons, 0.4 for the maskable ones (inside the safe zone).
draw(192, True, 0.5).save(out / "pwa-192.png")
draw(512, True, 0.5).save(out / "pwa-512.png")
draw(512, False, 0.4).save(out / "pwa-maskable-512.png")
draw(180, False, 0.4).save(out / "apple-touch-icon.png")
print("icons written to", out)
