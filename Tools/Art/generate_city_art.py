"""The city around the workshop (docs/city-backdrop-design.md §1): placeholders.

    city_pieces.png   one sheet of house pieces, which CityLayer puts together into every house
    city_yard.png     a 64x64 tile of beaten earth, the ground kept for Floor Expansion

A house is a run of 64 px columns: a back slope, the bottom of a front slope (as much of it as the
house is deep) and a wall, with a cap over each end. One sheet, so a screenful of city is a few draw
calls. SHEET below is where each piece sits; Scripts/World/CityArt.cs reads the same numbers, and
the `city` scenario compares the two sizes.

Seen as everything in the game is: the roof from above and a low wall facing south, lit from the
upper left. Every colour is from Tools/Art/palette.json's ramps. CityLayer darkens the sheet when it
draws it (LightingRules.City), so these are the colours of a house by day. The windows are drawn
dark; a lit one is a piece of its own, laid over.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_city_art.py --out-root <dir>
"""
import os

from PIL import Image, ImageDraw

from art_paths import art_dir

OUT_DIR = art_dir()

CELL = 64
BACK = 40          # a back slope, ridge included
FRONT = 208        # the longest front slope; a shallower house takes the bottom of it
WALL = 72
CAP = 8            # an end cap: 5 px hang past the house, 3 lie over it
COURSE = 8         # one row of slates; CELL is a whole number of them, so any depth starts on a row
COLOUR_PITCH = 2 * CELL + 2 * CAP
WALL_PITCH = 3 * CELL
WALL_TOP = BACK + FRONT + 8
SMALL_TOP = WALL_TOP + WALL + 8
SHEET = (6 * COLOUR_PITCH, SMALL_TOP + 144)


def _hex(text):
    return tuple(int(text[i:i + 2], 16) for i in (1, 3, 5)) + (255,)


def _ramp(*colours):
    return [_hex(c) for c in colours]


INK, INK_SOFT = _hex("#2f211c"), _hex("#3c2620")
# line, shade, base, light
ROOFS = [
    _ramp("#1f1a2a", "#241e30", "#312b3a", "#45405a"),  # slate
    _ramp("#2f211c", "#3e4236", "#505548", "#7a8264"),  # mossy
    _ramp("#34261f", "#432e25", "#553c30", "#775039"),  # shingle
    _ramp("#432a24", "#775039", "#874f33", "#b87d5f"),  # clay: browner than the alarm's red
    _ramp("#3c2620", "#474242", "#51534f", "#6a6261"),  # lead
    _ramp("#231710", "#36251c", "#413027", "#574430"),  # umber
]
WALLS = [
    _ramp("#34261f", "#432e25", "#553c30", "#775039"),  # timber
    _ramp("#3c2620", "#474242", "#51534f", "#6a6261"),  # stone
    _ramp("#432a24", "#574430", "#6e584e", "#7d736f"),  # plaster
    _ramp("#432a24", "#612d24", "#775039", "#815e47"),  # brick
]
DARK_PANE, PANE_GLINT = _hex("#241e30"), _hex("#45405a")
GLOW, GLOW_LOW, GLOW_HOT = _hex("#f0a040"), _hex("#c49544"), _hex("#ffe08a")
IRON = _ramp("#474242", "#51534f", "#6a6261", "#7d736f", "#9a8d85")
WOOD = _ramp("#432e25", "#553c30", "#775039", "#815e47")
EARTH = _ramp("#231710", "#36251c", "#413027", "#574430")
CLOTH = _ramp("#3e4236", "#505548", "#7a8264")
CLAY = _ramp("#553c30", "#874f33", "#b87d5f")

# Where the small pieces sit: x, y, width, height. CityArt.cs has the same table.
SMALL = {
    "window_lit": (0, 0, 14, 20),
    "skylight": (16, 0, 28, 20),
    "skylight_lit": (46, 0, 28, 20),
    "ink": (76, 0, 4, 4),
    "chimney_brick": (96, 0, 24, 44),
    "chimney_stone": (122, 0, 24, 44),
    "fence": (152, 0, 64, 36),
    "fence_side": (220, 0, 10, 64),
    "bank": (236, 0, 64, 14),
    "bank_side": (304, 0, 12, 64),
    "timber": (320, 0, 120, 56),
    "heap": (444, 0, 100, 60),
    "barge": (0, 68, 300, 76),
}

# The wall windows' top left corners in a column, which CityArt.cs repeats to light them.
WINDOW_X = (9, 41)
WINDOW_Y = 24
DOOR_X = 8


def _hash(*parts):
    """A small integer hash, the same on every machine."""
    value = 2166136261
    for part in parts:
        value = ((value ^ (part & 0xFFFFFFFF)) * 16777619) & 0xFFFFFFFF
        value ^= value >> 13
    return value


def _courses(d, x, y0, y1, width, ramp, seed, shaded):
    """Rows of slates from y0 to y1, each row's joints half a slate along from the last."""
    line, shade, base, light = ramp
    for row, y in enumerate(range(y0, y1, COURSE)):
        d.rectangle((x, y, x + width - 1, y + COURSE - 2), fill=shade if shaded else base)
        d.line([(x, y + COURSE - 1), (x + width - 1, y + COURSE - 1)], fill=line)
        for column, joint in enumerate(range(x + (8 if row % 2 else 0), x + width, 16)):
            d.line([(joint, y), (joint, y + COURSE - 2)], fill=line if not shaded else ramp[0])
            # A slate here and there has weathered: one tone up or down, never on the sheet's seams.
            odd = _hash(seed, row, column) % 23
            if odd < 2 and joint + 15 < x + width:
                tone = (light if odd == 0 else shade) if not shaded else base
                d.rectangle((joint + 1, y, joint + 15, y + COURSE - 2), fill=tone)


def _roof(sheet, d, colour, ramp):
    left = colour * COLOUR_PITCH
    for variant in range(2):
        x = left + variant * CELL
        _courses(d, x, 0, BACK - 8, CELL, ramp, 100 * colour + variant, shaded=False)
        # The ridge: a lit top and its own shadow under it.
        d.rectangle((x, BACK - 8, x + CELL - 1, BACK - 4), fill=ramp[3])
        d.line([(x, BACK - 8), (x + CELL - 1, BACK - 8)], fill=ramp[0])
        d.rectangle((x, BACK - 3, x + CELL - 1, BACK - 1), fill=ramp[0])
        for joint in range(x + 10, x + CELL, 16):
            d.line([(joint, BACK - 7), (joint, BACK - 4)], fill=ramp[2])
        _courses(d, x, BACK, BACK + FRONT, CELL, ramp, 100 * colour + 50 + variant, shaded=True)
        # The eave: the last row's lit lip over a dark gutter.
        foot = BACK + FRONT
        d.line([(x, foot - 4), (x + CELL - 1, foot - 4)], fill=ramp[2])
        d.rectangle((x, foot - 3, x + CELL - 1, foot - 1), fill=ramp[0])
    for side in range(2):
        x = left + 2 * CELL + side * CAP
        d.rectangle((x, 0, x + CAP - 1, BACK + FRONT - 1), fill=ramp[3] if side == 0 else ramp[1])
        d.line([(x if side == 0 else x + CAP - 1, 0), (x if side == 0 else x + CAP - 1, BACK + FRONT - 1)], fill=ramp[0])
        inner = x + CAP - 1 if side == 0 else x
        d.line([(inner, 0), (inner, BACK + FRONT - 1)], fill=ramp[0])
        for y in range(COURSE - 1, BACK + FRONT, COURSE * 2):
            d.line([(x, y), (x + CAP - 1, y)], fill=ramp[0])
        d.line([(x, 0), (x + CAP - 1, 0)], fill=ramp[0])


def _window(d, x, y):
    d.rectangle((x - 2, y - 2, x + 15, y + 21), fill=INK)
    d.rectangle((x, y, x + 13, y + 19), fill=DARK_PANE)
    d.line([(x + 1, y + 6), (x + 5, y + 1)], fill=PANE_GLINT)
    _bars(d, x, y)
    d.rectangle((x - 3, y + 22, x + 16, y + 23), fill=IRON[2])


def _bars(d, x, y):
    d.line([(x + 6, y), (x + 6, y + 19)], fill=INK)
    d.line([(x, y + 9), (x + 13, y + 9)], fill=INK)


def _wall(d, colour, ramp):
    """Three columns of one wall: two windows, a door and a window, and one window."""
    line, shade, base, light = ramp
    for variant in range(3):
        x, y = colour * WALL_PITCH + variant * CELL, WALL_TOP
        d.rectangle((x, y, x + CELL - 1, y + WALL - 1), fill=base)
        if colour in (1, 3):  # stone and brick: courses
            high = 8 if colour == 1 else 6
            for row, yy in enumerate(range(y, y + WALL, high)):
                d.line([(x, yy + high - 1), (x + CELL - 1, min(yy + high - 1, y + WALL - 1))], fill=shade)
                for joint in range(x + (8 if row % 2 else 0), x + CELL, 16):
                    d.line([(joint, yy), (joint, min(yy + high - 1, y + WALL - 1))], fill=shade)
        elif colour == 0:  # timber: boards
            for xx in range(x, x + CELL, 8):
                d.line([(xx, y), (xx, y + WALL - 1)], fill=shade)
        else:  # plaster between beams
            d.rectangle((x, y, x + 3, y + WALL - 1), fill=shade)
            d.rectangle((x, y + 52, x + CELL - 1, y + 55), fill=shade)
        d.rectangle((x, y, x + CELL - 1, y + 9), fill=line)  # the eave's shadow
        d.rectangle((x, y + WALL - 5, x + CELL - 1, y + WALL - 2), fill=shade)
        d.line([(x, y + WALL - 1), (x + CELL - 1, y + WALL - 1)], fill=INK)
        if variant != 1:
            for wx in (WINDOW_X if variant == 0 else WINDOW_X[:1]):
                _window(d, x + wx, y + WINDOW_Y)
        else:
            _window(d, x + WINDOW_X[1], y + WINDOW_Y)
            d.rectangle((x + DOOR_X, y + 26, x + DOOR_X + 19, y + WALL - 1), fill=INK)
            d.rectangle((x + DOOR_X + 2, y + 28, x + DOOR_X + 17, y + WALL - 2), fill=WOOD[1])
            d.line([(x + DOOR_X + 9, y + 28), (x + DOOR_X + 9, y + WALL - 2)], fill=WOOD[0])
            d.line([(x + DOOR_X + 2, y + 28), (x + DOOR_X + 2, y + WALL - 2)], fill=WOOD[2])
            d.rectangle((x + DOOR_X + 13, y + 48, x + DOOR_X + 14, y + 49), fill=GLOW_LOW)


def _at(name):
    x, y, width, height = SMALL[name]
    return x, SMALL_TOP + y, width, height


def _small(sheet, d):
    x, y, w, h = _at("window_lit")
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=GLOW)
    d.rectangle((x, y + 10, x + w - 1, y + h - 1), fill=GLOW_LOW)
    d.rectangle((x + 1, y + 1, x + 4, y + 6), fill=GLOW_HOT)
    _bars(d, x, y)

    for name, lit in (("skylight", False), ("skylight_lit", True)):
        x, y, w, h = _at(name)
        d.rectangle((x, y, x + w - 1, y + h - 1), fill=INK)
        d.rectangle((x + 2, y + 2, x + w - 3, y + h - 3), fill=GLOW if lit else DARK_PANE)
        d.line([(x + 1, y + h - 1), (x + w - 2, y + h - 1)], fill=IRON[2])
        if not lit:
            d.line([(x + 3, y + 9), (x + 8, y + 3)], fill=PANE_GLINT)
        for bar in (9, 18):
            d.line([(x + bar, y + 2), (x + bar, y + h - 3)], fill=INK)

    x, y, w, h = _at("ink")
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=INK)

    for name, ramp in (("chimney_brick", CLAY), ("chimney_stone", IRON)):
        x, y, w, h = _at(name)
        d.rectangle((x + 3, y + 12, x + w - 4, y + h - 1), fill=ramp[1], outline=INK)
        d.line([(x + 4, y + 13), (x + 4, y + h - 2)], fill=ramp[2])
        d.rectangle((x + w - 7, y + 13, x + w - 5, y + h - 2), fill=ramp[0])
        for yy in range(y + 18, y + h - 1, 6):
            d.line([(x + 4, yy), (x + w - 5, yy)], fill=ramp[0])
        d.rectangle((x + 1, y + 8, x + w - 2, y + 12), fill=IRON[3], outline=INK)
        for pot in (4, 13):
            d.rectangle((x + pot, y, x + pot + 6, y + 8), fill=CLAY[2], outline=INK)
            d.line([(x + pot + 2, y), (x + pot + 4, y)], fill=INK)

    x, y, w, h = _at("fence")
    for yy in (10, 24):
        d.rectangle((x, y + yy, x + w - 1, y + yy + 3), fill=WOOD[1])
        d.line([(x, y + yy), (x + w - 1, y + yy)], fill=WOOD[2])
    for xx in range(2, w, 10):
        top = 3 + _hash(7, xx) % 3
        d.rectangle((x + xx, y + top, x + xx + 6, y + h - 1), fill=WOOD[1], outline=INK_SOFT)
        d.line([(x + xx + 1, y + top + 1), (x + xx + 1, y + h - 2)], fill=WOOD[2])

    x, y, w, h = _at("fence_side")
    d.rectangle((x + 2, y, x + 7, y + h - 1), fill=WOOD[1])
    d.line([(x + 2, y), (x + 2, y + h - 1)], fill=WOOD[2])
    d.line([(x + 7, y), (x + 7, y + h - 1)], fill=INK_SOFT)
    for yy in range(0, h, 16):
        d.rectangle((x + 1, y + yy, x + 8, y + yy + 5), fill=WOOD[2], outline=INK_SOFT)

    x, y, w, h = _at("bank")  # a quay wall's coping and face
    d.rectangle((x, y, x + w - 1, y + 5), fill=IRON[2])
    d.line([(x, y), (x + w - 1, y)], fill=IRON[3])
    d.rectangle((x, y + 6, x + w - 1, y + h - 1), fill=IRON[0])
    d.line([(x, y + h - 1), (x + w - 1, y + h - 1)], fill=INK)
    for xx in range(0, w, 16):
        d.line([(x + xx, y), (x + xx, y + h - 1)], fill=INK_SOFT)

    x, y, w, h = _at("bank_side")
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=IRON[2])
    d.line([(x, y), (x, y + h - 1)], fill=IRON[3])
    d.rectangle((x + w - 3, y, x + w - 1, y + h - 1), fill=INK)
    for yy in range(0, h, 16):
        d.line([(x, y + yy), (x + w - 1, y + yy)], fill=INK_SOFT)

    x, y, w, h = _at("timber")  # planks stacked on two bearers
    for xx in (14, 96):
        d.rectangle((x + xx, y + 48, x + xx + 10, y + h - 1), fill=WOOD[0], outline=INK)
    for row in range(4):
        inset = (0, 4, 2, 8)[row]
        top = y + 38 - row * 11
        d.rectangle((x + inset, top, x + w - 1 - inset, top + 10), fill=WOOD[1], outline=INK)
        d.line([(x + inset + 1, top + 1), (x + w - 2 - inset, top + 1)], fill=WOOD[2])
        for end in range(inset + 22 + 9 * (row % 2), w - inset - 4, 30):
            d.line([(x + end, top + 1), (x + end, top + 9)], fill=WOOD[0])

    x, y, w, h = _at("heap")  # something under a tied cloth
    d.polygon([(x, y + h - 1), (x + 10, y + 26), (x + 34, y + 6), (x + 62, y + 2), (x + 86, y + 22), (x + w - 1, y + h - 1)],
              fill=CLOTH[1], outline=INK)
    d.polygon([(x + 62, y + 4), (x + 84, y + 23), (x + w - 4, y + h - 3), (x + 70, y + h - 3)], fill=CLOTH[0])
    d.line([(x + 11, y + 27), (x + 35, y + 8), (x + 60, y + 4)], fill=CLOTH[2])
    d.line([(x + 6, y + 44), (x + 40, y + 34), (x + 70, y + 36), (x + 94, y + 46)], fill=WOOD[3])
    d.line([(x + 46, y + 5), (x + 42, y + h - 2)], fill=WOOD[3])

    x, y, w, h = _at("barge")
    d.polygon([(x, y + 36), (x + w - 1, y + 36), (x + w - 22, y + h - 1), (x + 24, y + h - 1)], fill=WOOD[1], outline=INK)
    d.polygon([(x + 12, y + 58), (x + w - 14, y + 58), (x + w - 22, y + h - 2), (x + 24, y + h - 2)], fill=WOOD[0])
    d.rectangle((x, y + 32, x + w - 1, y + 37), fill=WOOD[2], outline=INK)
    d.line([(x + 1, y + 33), (x + w - 2, y + 33)], fill=WOOD[3])
    for left, width, top in ((26, 40, 12), (70, 46, 8), (120, 38, 14)):
        d.rectangle((x + left, y + top, x + left + width, y + 32), fill=WOOD[1], outline=INK)
        d.line([(x + left + 1, y + top + 1), (x + left + width - 1, y + top + 1)], fill=WOOD[3])
        d.line([(x + left + width // 2, y + top + 1), (x + left + width // 2, y + 31)], fill=WOOD[0])
    d.rectangle((x + 196, y + 6, x + 252, y + 32), fill=WOOD[2], outline=INK)
    d.rectangle((x + 192, y + 2, x + 256, y + 6), fill=CLAY[0], outline=INK)
    for wx in (204, 230):
        d.rectangle((x + wx, y + 13, x + wx + 12, y + 24), fill=GLOW, outline=INK)
    d.rectangle((x + 264, y, x + 274, y + 32), fill=IRON[0], outline=INK)
    d.line([(x + 265, y + 1), (x + 265, y + 31)], fill=IRON[2])


def make_pieces():
    sheet = Image.new("RGBA", SHEET, (0, 0, 0, 0))
    d = ImageDraw.Draw(sheet)
    for colour, ramp in enumerate(ROOFS):
        _roof(sheet, d, colour, ramp)
    for colour, ramp in enumerate(WALLS):
        _wall(d, colour, ramp)
    _small(sheet, d)
    return sheet


def make_yard():
    tile = Image.new("RGBA", (CELL, CELL), EARTH[2])
    d = ImageDraw.Draw(tile)
    for k in range(34):  # scuffs and stones, clear of the edges so the tile repeats
        x, y = 3 + _hash(1, k) % 50, 3 + _hash(2, k) % 57
        long = 3 + _hash(3, k) % 7
        d.line([(x, y), (x + long, y)], fill=EARTH[1] if k % 2 else EARTH[3])
        d.line([(x + 1, y + 1), (x + long - 1, y + 1)], fill=EARTH[1] if k % 2 else EARTH[2])
    for k in range(4):  # tufts of grass
        x, y = 8 + _hash(4, k) % 46, 10 + _hash(5, k) % 48
        for blade in range(-3, 4, 2):
            d.line([(x + blade, y - 3 - _hash(6, k, blade) % 3), (x, y)], fill=CLOTH[1] if blade < 1 else CLOTH[0])
    return tile


PICTURES = {"city_pieces.png": make_pieces, "city_yard.png": make_yard}


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, make in PICTURES.items():
        make().save(os.path.join(OUT_DIR, name))
        print("wrote", name)
