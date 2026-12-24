"""The finished Clock Tower's lit glass (docs/finale-design.md §6).

    clock_tower_glow.png    its clock's face and the lantern in its arch, alone, on the tower's own canvas

TowerClock draws it over the tower as night falls, in the light the city's windows have. It is read off
clock_tower_stage4.png, which was redrawn by hand, so it always fits: change that picture and run this again. The
face's numerals are left out, and stay dark. Every colour comes from Tools/Art/palette.json's fire ramp.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_tower_glow_art.py --out-root <dir>
"""
import os

from PIL import Image

from art_paths import DEFAULT_ROOT, art_dir, scale_of

OUT_DIR = art_dir()

BRIGHT = (0xFF, 0xE0, 0x8A, 255)
WARM = (0xF0, 0xA0, 0x40, 255)

FACE = (96, 144)                # its middle, the corner of four pixels: ClockTowerArt.FaceColumn and FaceRow
FACE_RADIUS = 26.5
LANTERN = (90, 352, 103, 368)   # its glass, in the arch


def _lit(colour):
    """The glass's own light for one of its pixels, or None for a numeral, the rim or the lantern's iron."""
    r, g, b, a = colour
    if a == 0 or r - b > 60 or g < 165:
        return None
    return BRIGHT if g > 215 else WARM


def make_glow() -> Image.Image:
    tower = Image.open(os.path.join(DEFAULT_ROOT, "clock_tower_stage4.png")).convert("RGBA")
    image = Image.new("RGBA", tower.size, (0, 0, 0, 0))
    src, px = tower.load(), image.load()
    scale = scale_of("clock_tower_stage4.png")  # its pixels to one of the game's
    for y in range(tower.height):
        for x in range(tower.width):
            u, v = (x + 0.5) / scale, (y + 0.5) / scale
            on_face = (u - FACE[0]) ** 2 + (v - FACE[1]) ** 2 <= FACE_RADIUS ** 2
            in_lantern = LANTERN[0] <= u < LANTERN[2] and LANTERN[1] <= v < LANTERN[3]
            light = _lit(src[x, y]) if on_face or in_lantern else None
            if light:
                px[x, y] = light
    return image


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, "clock_tower_glow.png")
    make_glow().save(path)
    print(f"wrote {path}")


if __name__ == "__main__":
    main()
