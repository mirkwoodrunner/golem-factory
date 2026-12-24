"""The finale's paper lantern (docs/finale-design.md §1).

    paper_lantern.png    a paper bag over a flame, lit: 40x48, its light drawn round it by paper_lantern.gdshader

LanternLayer draws one for each golem, rising over the city. Colours from Tools/Art/palette.json's fire and outline ramps.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_finale_art.py --out-root <dir>
"""
import os

from PIL import Image, ImageDraw

from art_paths import art_dir, save_art

OUT_DIR = art_dir()

OUTLINE = (0x7A, 0x2E, 0x14, 255)   # the fire ramp's darkest: a black line would put the light out
SHADE = (0xC4, 0x56, 0x1F, 255)
PAPER = (0xF0, 0xA0, 0x40, 255)
BRIGHT = (0xFF, 0xE0, 0x8A, 255)
FRAME = (0x2F, 0x21, 0x1C, 255)
WHITE = (0xFA, 0xF6, 0xEE, 255)

WIDTH, HEIGHT = 40, 48


def _half(y):
    """Half the bag's width on a row: a domed top, widest at the shoulder, drawn in to the mouth."""
    if y < 12:
        return round(17 * (1 - ((12 - y) / 11) ** 2) ** 0.5) if y > 1 else 0
    return round(17 - 6 * ((y - 12) / 28) ** 1.4)


def make_lantern() -> Image.Image:
    image = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
    px = image.load()
    mid = WIDTH // 2
    for y in range(2, 41):
        half = _half(y)
        for x in range(mid - half, mid + half):
            off = abs(x + 0.5 - mid)
            edge = off > half - 1 or y == 2 or off > _half(y - 1) or off > _half(y + 1)
            # Brightest low down, over the flame, and darker up the sides.
            glow = (off / 13) ** 2 + ((y - 33) / 17) ** 2
            px[x, y] = OUTLINE if edge else BRIGHT if glow < 1 else PAPER if off < half - 3 and y > 5 else SHADE
    for seam in (mid - 7, mid + 6):  # the paper's folds
        for y in range(8, 24, 2):
            px[seam, y] = SHADE
    d = ImageDraw.Draw(image)
    d.rectangle((mid - 11, 40, mid + 10, 41), fill=FRAME)  # the wire ring at its mouth
    d.rectangle((mid - 3, 42, mid + 2, 45), fill=BRIGHT)   # the flame under it
    d.rectangle((mid - 1, 43, mid, 45), fill=WHITE)
    return image


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, "paper_lantern.png")
    if save_art(make_lantern(), path):
        print(f"wrote {path} ({WIDTH}x{HEIGHT})")


if __name__ == "__main__":
    main()
