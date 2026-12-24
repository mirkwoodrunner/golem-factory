"""The City Office in the town square (docs/contracts-design.md §1).

    city_office.png         the office: a stone hall of two floors, a mahogany door, a notice board
    city_office_closed.png  the same, roped off in front until contracts open
    city_office_glow.png    its lit glass alone, on the same canvas, to draw over either in a brighter light

Three cells wide and two deep, beside the Clock Tower, so it is drawn 192 px wide with its feet on
row 297, the footprint's south edge (CityOfficeView puts the node there). It is built to the player,
who stands 88 px: a door they could walk through, and floors as tall as the city's houses have
(generate_city_art.py). The rope is the cart spot's mahogany, not red: a closed office is a promise,
not an alarm (red means the player must act, the root CLAUDE.md's settled rules). Every colour comes
from Tools/Art/palette.json's ramps.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_office_art.py --out-root <dir>
"""
import os

from PIL import Image, ImageDraw

from art_paths import art_dir, save_art

OUT_DIR = art_dir()

WIDTH, HEIGHT = 192, 300
FOOT = 297                      # the footprint's south edge

OUTLINE = (0x43, 0x2A, 0x24, 255)
OUTLINE_DARK = (0x2F, 0x21, 0x1C, 255)
STONE_DARK = (0x51, 0x53, 0x4F, 255)
STONE = (0x6A, 0x62, 0x61, 255)
STONE_MID = (0x7D, 0x73, 0x6F, 255)
STONE_LIGHT = (0x9A, 0x8D, 0x85, 255)
ROOF_DARK = (0x43, 0x2E, 0x25, 255)
ROOF = (0x55, 0x3C, 0x30, 255)
ROOF_LIGHT = (0x77, 0x50, 0x39, 255)
WOOD_DARK = (0x34, 0x26, 0x1F, 255)
WOOD = (0x87, 0x4F, 0x33, 255)
WOOD_LIGHT = (0x81, 0x5E, 0x47, 255)
BRASS_DARK = (0x7D, 0x71, 0x53, 255)
BRASS = (0xC4, 0x95, 0x44, 255)
BRASS_LIGHT = (0xE2, 0xC2, 0x7A, 255)
PAPER = (0xD0, 0xBF, 0xAA, 255)
PAPER_SHADE = (0xBD, 0xA6, 0x94, 255)
GLOW = (0xF0, 0xA0, 0x40, 255)
GLOW_DEEP = (0xC4, 0x56, 0x1F, 255)
ROPE = (0x87, 0x4F, 0x33, 255)
ROPE_LIGHT = (0x81, 0x5E, 0x47, 255)
ROPE_DARK = (0x55, 0x3C, 0x30, 255)
TRANSPARENT = (0, 0, 0, 0)

WALL_LEFT, WALL_RIGHT = 14, 177
EAVE, FLOOR, STEP = 79, 159, 271  # the wall's top, the ledge between its floors, and its foot on the steps
PILASTERS = (WALL_LEFT, 62, 123, WALL_RIGHT - 6)  # they part the front into three bays


def _plinth(draw):
    """Two stone steps the hall stands on, across the whole front."""
    draw.rectangle((6, STEP + 12, 185, FOOT), fill=STONE_DARK, outline=OUTLINE)
    draw.line([(7, STEP + 13), (184, STEP + 13)], fill=STONE_MID)
    draw.rectangle((10, STEP, 181, STEP + 12), fill=STONE, outline=OUTLINE)
    draw.line([(11, STEP + 1), (180, STEP + 1)], fill=STONE_LIGHT)


def _walls(draw):
    """Dressed stone: courses every 10 rows, joints staggered, lit along the top of each course."""
    draw.rectangle((WALL_LEFT, EAVE, WALL_RIGHT, STEP), fill=STONE, outline=OUTLINE)
    for i, y in enumerate(range(EAVE + 2, STEP - 4, 10)):
        draw.line([(WALL_LEFT + 1, y), (WALL_RIGHT - 1, y)], fill=STONE_DARK)
        draw.line([(WALL_LEFT + 1, y + 1), (WALL_RIGHT - 1, y + 1)], fill=STONE_MID)
        for x in range(WALL_LEFT + (10 if i % 2 else 24), WALL_RIGHT - 4, 28):
            draw.line([(x, y + 2), (x, min(y + 9, STEP - 1))], fill=STONE_DARK)
    for x0 in PILASTERS:
        draw.rectangle((x0, EAVE, x0 + 6, STEP), fill=STONE_MID, outline=OUTLINE)
        draw.line([(x0 + 2, EAVE + 2), (x0 + 2, STEP - 2)], fill=STONE_LIGHT)
        draw.rectangle((x0 - 1, STEP - 9, x0 + 7, STEP), fill=STONE_MID, outline=OUTLINE)
    draw.rectangle((WALL_LEFT - 2, FLOOR - 4, WALL_RIGHT + 2, FLOOR + 3), fill=STONE_MID, outline=OUTLINE)
    draw.line([(WALL_LEFT - 1, FLOOR - 3), (WALL_RIGHT + 1, FLOOR - 3)], fill=STONE_LIGHT)
    draw.line([(WALL_LEFT + 1, FLOOR + 4), (WALL_RIGHT - 1, FLOOR + 4)], fill=STONE_DARK)


def _roof(draw):
    """A mahogany-shingled roof with a pediment over the door, a brass clock in it and a vane on top."""
    top, foot = 38, EAVE + 2
    draw.polygon([(6, foot), (27, top), (164, top), (185, foot)], fill=ROOF, outline=OUTLINE)
    for i, y in enumerate(range(top + 6, foot - 2, 7)):
        # Inside the roof's sloped ends.
        left = 27 - (y - top) * 21 // (foot - top) + 3
        right = WIDTH - 1 - left
        draw.line([(left, y), (right, y)], fill=ROOF_DARK)
        for x in range(left + 4 + (7 if i % 2 else 0), right - 2, 14):
            draw.line([(x, y + 1), (x, min(y + 6, foot - 1))], fill=ROOF_DARK)
        draw.line([(left + 1, y + 1), (right - 1, y + 1)], fill=ROOF_LIGHT)
    draw.rectangle((4, foot, 187, foot + 6), fill=STONE_MID, outline=OUTLINE)  # the cornice
    draw.line([(5, foot + 1), (186, foot + 1)], fill=STONE_LIGHT)
    draw.line([(WALL_LEFT + 1, foot + 7), (WALL_RIGHT - 1, foot + 7)], fill=STONE_DARK)

    draw.line([(96, 4), (96, 24)], fill=OUTLINE, width=3)  # the vane
    draw.line([(96, 5), (96, 23)], fill=BRASS)
    draw.polygon([(84, 9), (90, 5), (90, 8), (106, 8), (110, 5), (110, 13), (106, 10), (90, 10), (90, 13)], fill=BRASS, outline=OUTLINE)
    for y in range(22, foot + 1):  # the pediment row by row, so its raking edges are clean
        half = 2 + (y - 22) * 43 // (foot - 22)
        draw.line([(96 - half, y), (95 + half, y)], fill=OUTLINE)
        for inset, left_tone, right_tone in ((1, STONE_LIGHT, STONE_MID), (5, OUTLINE, OUTLINE), (6, STONE, STONE)):
            if half > inset:
                draw.line([(96 - half + inset, y), (95, y)], fill=left_tone)
                draw.line([(96, y), (95 + half - inset, y)], fill=right_tone)
    cx, cy = 96, 59
    draw.ellipse((cx - 15, cy - 15, cx + 15, cy + 15), fill=BRASS, outline=OUTLINE)
    draw.arc((cx - 14, cy - 14, cx + 14, cy + 14), 170, 290, fill=BRASS_LIGHT)
    draw.ellipse((cx - 12, cy - 12, cx + 12, cy + 12), fill=PAPER, outline=BRASS_DARK)
    for dx, dy in ((0, -10), (10, 0), (0, 10), (-10, 0)):
        draw.point((cx + dx, cy + dy), fill=OUTLINE_DARK)
    draw.line([(cx, cy), (cx, cy - 8)], fill=OUTLINE_DARK, width=2)
    draw.line([(cx, cy), (cx + 6, cy)], fill=OUTLINE_DARK, width=2)


def _door(draw):
    """A mahogany double door under a fanlight, taller than the player, and the brass plate over it."""
    x0, x1, top = 75, 116, STEP - 104
    draw.rectangle((x0 - 5, top - 4, x1 + 5, STEP), fill=STONE_MID, outline=OUTLINE)
    draw.line([(x0 - 4, top - 3), (x0 - 4, STEP - 1)], fill=STONE_LIGHT)
    draw.rectangle((x0, top, x1, top + 12), fill=GLOW, outline=OUTLINE_DARK)  # the light over the door
    for x in (x0 + 10, 95, 96, x1 - 10):
        draw.line([(x, top + 1), (x, top + 11)], fill=OUTLINE_DARK)
    top += 14
    draw.rectangle((x0, top, x1, STEP), fill=WOOD, outline=OUTLINE)
    draw.line([(95, top + 1), (95, STEP - 1)], fill=WOOD_DARK)
    draw.line([(96, top + 1), (96, STEP - 1)], fill=WOOD_DARK)
    for px in (x0 + 4, 100):
        for y0, y1 in ((top + 6, top + 38), (top + 46, STEP - 8)):
            draw.rectangle((px, y0, px + 12, y1), outline=WOOD_DARK)
            draw.line([(px + 1, y0 + 1), (px + 1, y1 - 1)], fill=WOOD_LIGHT)
    for px in (91, 99):
        draw.rectangle((px, top + 40, px + 1, top + 45), fill=BRASS_LIGHT)
    # The plate: brass, a dark rule where the name would be cut.
    y0 = FLOOR - 13
    draw.rectangle((70, y0, 121, y0 + 17), fill=BRASS, outline=OUTLINE)
    draw.line([(71, y0 + 1), (120, y0 + 1)], fill=BRASS_LIGHT)
    draw.line([(78, y0 + 7), (113, y0 + 7)], fill=BRASS_DARK)
    draw.line([(84, y0 + 11), (107, y0 + 11)], fill=BRASS_DARK)


def _window(draw, x0, top, width, bottom):
    """A tall window with a warm glow, a mullion and a sill."""
    x1, rail = x0 + width, top + (bottom - top) * 2 // 5
    draw.rectangle((x0 - 3, top - 3, x1 + 3, bottom + 3), fill=STONE_MID, outline=OUTLINE)
    draw.rectangle((x0, top, x1, bottom), fill=GLOW_DEEP, outline=OUTLINE_DARK)
    draw.rectangle((x0 + 1, top + 1, x1 - 1, bottom - (bottom - top) // 3), fill=GLOW)
    middle = (x0 + x1) // 2
    draw.rectangle((middle, top + 1, middle + 1, bottom - 1), fill=OUTLINE_DARK)
    draw.rectangle((x0 + 1, rail, x1 - 1, rail + 1), fill=OUTLINE_DARK)
    draw.rectangle((x0 - 4, bottom + 3, x1 + 4, bottom + 6), fill=STONE_LIGHT, outline=OUTLINE)


def _notice_board(draw):
    """The notice the player reads (E), at their eyes' height: a hooded mahogany frame with pinned papers."""
    x0, y0, x1, y1 = 133, 178, 167, 226
    for post in (x0 + 4, x1 - 8):
        draw.rectangle((post, y1, post + 4, STEP), fill=WOOD_DARK, outline=OUTLINE)
    draw.rectangle((x0, y0, x1, y1), fill=WOOD_DARK, outline=OUTLINE)
    draw.rectangle((x0 + 3, y0 + 3, x1 - 3, y1 - 3), fill=WOOD)
    for px, py, w, h in ((x0 + 5, y0 + 7, 12, 17), (x0 + 19, y0 + 10, 10, 25), (x0 + 6, y0 + 28, 11, 14)):
        draw.rectangle((px, py, px + w, py + h), fill=PAPER, outline=OUTLINE)
        draw.line([(px + 1, py + h - 1), (px + w - 1, py + h - 1)], fill=PAPER_SHADE)
        for ly in range(py + 5, py + h - 2, 3):
            draw.line([(px + 2, ly), (px + w - 2, ly)], fill=PAPER_SHADE)
        draw.rectangle((px + w // 2, py + 1, px + w // 2 + 1, py + 2), fill=BRASS)
    draw.polygon([(x0 - 4, y0 + 2), (x0 + 1, y0 - 6), (x1 - 1, y0 - 6), (x1 + 4, y0 + 2)], fill=ROOF_LIGHT, outline=OUTLINE)


def _lantern(draw, x):
    """A brass lantern on its bracket, one each side of the door."""
    y = 196
    draw.line([(x, y - 8), (x, y)], fill=OUTLINE, width=3)
    draw.rectangle((x - 5, y, x + 5, y + 13), fill=GLOW, outline=OUTLINE)
    draw.polygon([(x - 6, y), (x, y - 5), (x + 6, y)], fill=BRASS, outline=OUTLINE)
    draw.rectangle((x - 5, y + 13, x + 5, y + 15), fill=BRASS_DARK, outline=OUTLINE)
    draw.line([(x, y + 1), (x, y + 12)], fill=BRASS_DARK)


def _post(draw, x, base, height=34):
    draw.rectangle((x - 2, base - height, x + 2, base), fill=BRASS, outline=OUTLINE)
    draw.line([(x - 1, base - height + 1), (x - 1, base - 1)], fill=BRASS_LIGHT)
    draw.ellipse((x - 4, base - height - 5, x + 4, base - height + 2), fill=BRASS_LIGHT, outline=OUTLINE)
    draw.rectangle((x - 4, base - 2, x + 4, base), fill=BRASS_DARK, outline=OUTLINE)


def _rope(draw, a, b, sag):
    (x0, y0), (x1, y1) = a, b
    steps = max(abs(x1 - x0), abs(y1 - y0), 1)
    points = [(round(x0 + (x1 - x0) * i / steps), round(y0 + (y1 - y0) * i / steps + sag * 4 * (i / steps) * (1 - i / steps)))
              for i in range(steps + 1)]
    draw.line(points, fill=OUTLINE, width=4)
    draw.line(points, fill=ROPE, width=2)
    draw.line([(px, py + 1) for px, py in points[1::3]], fill=ROPE_DARK)
    draw.line([(px, py - 1) for px, py in points[::4]], fill=ROPE_LIGHT)


# Each material's tones, darkest first: the edge pass steps one tone up on the lit (left) edge
# and one down on the shaded (right) edge, as the style bible's light from the upper left asks.
RAMPS = [
    [STONE_DARK, STONE, STONE_MID, STONE_LIGHT],
    [ROOF_DARK, ROOF, ROOF_LIGHT],
    [WOOD_DARK, WOOD_LIGHT, WOOD],
    [BRASS_DARK, BRASS, BRASS_LIGHT],
]


def _step(colour, by):
    for ramp in RAMPS:
        if colour in ramp:
            i = max(0, min(len(ramp) - 1, ramp.index(colour) + by))
            return ramp[i]
    return colour


def _edge_light(image):
    """Lights the first pixel inside the outline on each row's left and shades the last on its right."""
    px = image.load()
    outline = {OUTLINE, OUTLINE_DARK}
    for y in range(HEIGHT):
        xs = [x for x in range(WIDTH) if px[x, y][3] == 255]
        if len(xs) < 3:
            continue
        for start, end, step, by in ((xs[0], xs[-1], 1, 1), (xs[-1], xs[0], -1, -1)):
            x = start
            while x != end and px[x, y] in outline:
                x += step
            if px[x, y] not in outline:
                px[x, y] = _step(px[x, y], by)
    return image


def make_office() -> Image.Image:
    image = Image.new("RGBA", (WIDTH, HEIGHT), TRANSPARENT)
    draw = ImageDraw.Draw(image)
    _plinth(draw)
    _walls(draw)
    _roof(draw)
    for x in (28, 84, 136):  # upstairs
        _window(draw, x, 98, 26 if x != 84 else 23, 138)
    _window(draw, 28, 184, 26, 244)
    _door(draw)
    _notice_board(draw)
    for x in (PILASTERS[1] + 3, PILASTERS[2] + 3):
        _lantern(draw, x)
    return image


def make_open() -> Image.Image:
    return _edge_light(make_office())


def make_closed() -> Image.Image:
    image = make_office()
    draw = ImageDraw.Draw(image)
    # A rope across the steps, three posts, the middle one in front of the door.
    for x in (10, 96, 181):
        _post(draw, x, FOOT)
    _rope(draw, (10, FOOT - 34), (96, FOOT - 34), 9)
    _rope(draw, (96, FOOT - 34), (181, FOOT - 34), 9)
    return _edge_light(image)


def make_glow() -> Image.Image:
    """The windows, the light over the door and the two lanterns: every pixel in the glass's own colours."""
    image = make_open()
    px = image.load()
    for y in range(HEIGHT):
        for x in range(WIDTH):
            if px[x, y] not in (GLOW, GLOW_DEEP):
                px[x, y] = TRANSPARENT
    return image


PICTURES = {"city_office.png": make_open, "city_office_closed.png": make_closed, "city_office_glow.png": make_glow}


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, make in PICTURES.items():
        path = os.path.join(OUT_DIR, name)
        if save_art(make(), path):
            print(f"wrote {path} ({WIDTH}x{HEIGHT})")


if __name__ == "__main__":
    main()
