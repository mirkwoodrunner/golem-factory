"""The city around the workshop (docs/city-backdrop-design.md §1): placeholders.

    city_pieces.png   one sheet of house pieces, which CityLayer puts together into every house
    city_yard.png     a 64x64 tile of beaten earth, the ground kept for Floor Expansion
    workshop_roof.png the workshop from the street: its saw-tooth roof, its brick front and a stack
    workshop_roof_glow.png  its lit glass alone, on the same sheet, to draw over it in a brighter light

A house is a run of 64 px columns: a back slope, the bottom of a front slope (as much of it as the
house is deep) and a wall of one storey or two, with a cap over each end. One sheet, so a screenful of city is a few draw
calls. SHEET below is where each piece sits; Scripts/World/CityArt.cs reads the same numbers, and
the `city` scenario compares the two sizes.

Seen as everything in the game is: the roof from above and a wall facing south, lit from the
upper left. Every colour is from Tools/Art/palette.json's ramps. CityLayer darkens the sheet when it
draws it (LightingRules.City), so these are the colours of a house by day. The windows are drawn
dark; a lit one is a piece of its own, laid over.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_city_art.py --out-root <dir>
"""
import math
import os

from PIL import Image, ImageDraw

from art_paths import art_dir, save_art

OUT_DIR = art_dir()

CELL = 64
BACK = 40          # a back slope, ridge included
FRONT = 96         # the longest front slope; a shallower house takes the bottom of it
GROUND = 112       # the ground floor's height: a door the player could walk through (they stand 88 px)
STOREY = 80        # each floor over it
WALL = GROUND + 2 * STOREY  # three storeys; a house of fewer takes the bottom of it
CAP = 8            # an end cap: 5 px hang past the house, 3 lie over it
COURSE = 8         # one row of slates; CELL is a whole number of them, so any depth starts on a row
COLOUR_PITCH = 2 * CELL + 2 * CAP
WALL_PITCH = 3 * CELL
WALL_TOP = BACK + FRONT + 8
SMALL_TOP = WALL_TOP + WALL + 8
SHEET = (6 * COLOUR_PITCH, SMALL_TOP + 268)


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

# The windows' and the door's sizes, and the windows' top left corners in a column: one on each storey.
# CityArt.cs repeats the corners to light them.
WINDOW_W, WINDOW_H = 28, 42
WINDOW_X = (CELL - WINDOW_W) // 2
WINDOW_YS = (18, STOREY + 18, 2 * STOREY + 26)
DOOR_W, DOOR_H = 42, 100

# Where the small pieces sit: x, y, width, height. CityArt.cs has the same table.
SMALL = {
    "window_lit": (0, 0, WINDOW_W, WINDOW_H),
    "skylight": (36, 0, 36, 26),
    "skylight_lit": (36, 30, 36, 26),
    "ink": (74, 0, 4, 4),
    "chimney_brick": (80, 0, 34, 64),
    "chimney_stone": (116, 0, 34, 64),
    "fence": (152, 0, 64, 36),
    "fence_side": (220, 0, 10, 64),
    "bank": (236, 0, 64, 14),
    "bank_side": (304, 0, 12, 64),
    "timber": (320, 0, 120, 56),
    "heap": (444, 0, 100, 60),
    "barge": (0, 78, 448, 190),
}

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
    right, foot = x + WINDOW_W - 1, y + WINDOW_H - 1
    d.rectangle((x - 2, y - 2, right + 2, foot + 2), fill=INK)
    d.rectangle((x, y, right, foot), fill=DARK_PANE)
    for k in range(2):
        d.line([(x + 2 + k, y + 11), (x + 9 + k, y + 3)], fill=PANE_GLINT)
    _bars(d, x, y)
    d.rectangle((x - 4, foot + 2, right + 4, foot + 4), fill=IRON[2])
    d.line([(x - 4, foot + 5), (right + 4, foot + 5)], fill=INK)


def _bars(d, x, y):
    """The frame's two uprights and its crossbar, over a dark window and a lit one alike."""
    middle, rail = x + WINDOW_W // 2, y + WINDOW_H * 2 // 5
    d.rectangle((middle - 1, y, middle, y + WINDOW_H - 1), fill=INK)
    d.rectangle((x, rail, x + WINDOW_W - 1, rail + 1), fill=INK)


def _door(d, x, y):
    """A street door, its foot on the wall's, with a stone lintel and a step."""
    foot = y + DOOR_H - 1
    d.rectangle((x - 4, y - 5, x + DOOR_W + 3, y - 1), fill=IRON[2])
    d.line([(x - 4, y - 5), (x + DOOR_W + 3, y - 5)], fill=IRON[3])
    d.rectangle((x - 2, y, x + DOOR_W + 1, foot), fill=INK)
    d.rectangle((x, y + 2, x + DOOR_W - 1, foot - 3), fill=WOOD[1])
    d.line([(x, y + 2), (x, foot - 3)], fill=WOOD[2])
    half = (DOOR_H - 8) // 2
    for top in (y + 7, y + 7 + half):  # two panels, one over the other
        d.rectangle((x + 5, top, x + DOOR_W - 6, top + half - 8), fill=WOOD[0], outline=INK_SOFT)
    d.rectangle((x + DOOR_W - 4, y + DOOR_H // 2, x + DOOR_W - 3, y + DOOR_H // 2 + 2), fill=GLOW_LOW)
    d.rectangle((x - 4, foot - 2, x + DOOR_W + 3, foot), fill=IRON[1])


def _wall(d, colour, ramp):
    """Three columns of one wall, two storeys tall: a window on each, a door with a window over it, and
    one window on the ground floor. A one-storey house takes the bottom of it."""
    line, shade, base, light = ramp
    for variant in range(3):
        x, y = colour * WALL_PITCH + variant * CELL, WALL_TOP
        foot = y + WALL - 1
        d.rectangle((x, y, x + CELL - 1, foot), fill=base)
        if colour in (1, 3):  # stone and brick: courses, counted from the foot
            high = 10 if colour == 1 else 6
            for row, yy in enumerate(range(foot, y, -high)):
                top = max(yy - high + 1, y)
                d.line([(x, yy), (x + CELL - 1, yy)], fill=shade)
                for joint in range(x + (8 if row % 2 else 0), x + CELL, 16):
                    d.line([(joint, top), (joint, yy)], fill=shade)
        elif colour == 0:  # timber: boards
            for xx in range(x, x + CELL, 8):
                d.line([(xx, y), (xx, foot)], fill=shade)
        else:  # plaster between beams
            d.rectangle((x, y, x + 4, foot), fill=shade)
            d.line([(x + 4, y), (x + 4, foot)], fill=line)
        # The floor between the storeys: a ledge with its shadow under it.
        for band in (foot + 1 - GROUND, foot + 1 - GROUND - STOREY):
            d.rectangle((x, band - 5, x + CELL - 1, band - 2), fill=shade)
            d.line([(x, band - 6), (x + CELL - 1, band - 6)], fill=light)
            d.line([(x, band - 1), (x + CELL - 1, band - 1)], fill=line)
        d.rectangle((x, foot - 7, x + CELL - 1, foot - 1), fill=shade)
        d.line([(x, foot), (x + CELL - 1, foot)], fill=INK)
        if variant != 2:
            for upper in WINDOW_YS[:2]:
                _window(d, x + WINDOW_X, y + upper)
        if variant != 1:
            _window(d, x + WINDOW_X, y + WINDOW_YS[2])
        else:
            _door(d, x + (CELL - DOOR_W) // 2, y + WALL - DOOR_H)


def _at(name):
    x, y, width, height = SMALL[name]
    return x, SMALL_TOP + y, width, height


def _small(sheet, d):
    x, y, w, h = _at("window_lit")
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=GLOW)
    d.rectangle((x, y + h * 2 // 3, x + w - 1, y + h - 1), fill=CLAY[1])  # the sill's shade, as the City Office's
    d.rectangle((x + 2, y + 2, x + 8, y + 9), fill=GLOW_HOT)
    _bars(d, x, y)

    for name, lit in (("skylight", False), ("skylight_lit", True)):
        x, y, w, h = _at(name)
        d.rectangle((x, y, x + w - 1, y + h - 1), fill=INK)
        d.rectangle((x + 2, y + 2, x + w - 3, y + h - 4), fill=GLOW if lit else DARK_PANE)
        d.line([(x + 1, y + h - 1), (x + w - 2, y + h - 1)], fill=IRON[2])
        if not lit:
            d.line([(x + 3, y + 12), (x + 10, y + 4)], fill=PANE_GLINT)
        for bar in (12, 23):
            d.line([(x + bar, y + 2), (x + bar, y + h - 4)], fill=INK)

    x, y, w, h = _at("ink")
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=INK)

    for name, ramp in (("chimney_brick", CLAY), ("chimney_stone", IRON)):
        x, y, w, h = _at(name)
        d.rectangle((x + 4, y + 18, x + w - 5, y + h - 1), fill=ramp[1], outline=INK)
        d.line([(x + 5, y + 19), (x + 5, y + h - 2)], fill=ramp[2])
        d.rectangle((x + w - 10, y + 19, x + w - 6, y + h - 2), fill=ramp[0])
        for yy in range(y + 26, y + h - 1, 7):
            d.line([(x + 5, yy), (x + w - 6, yy)], fill=ramp[0])
        d.rectangle((x + 1, y + 12, x + w - 2, y + 18), fill=IRON[3], outline=INK)
        for pot in (5, 19):
            d.rectangle((x + pot, y, x + pot + 9, y + 12), fill=CLAY[2], outline=INK)
            d.line([(x + pot + 2, y + 1), (x + pot + 7, y + 1)], fill=INK)
            d.line([(x + pot + 7, y + 3), (x + pot + 7, y + 11)], fill=CLAY[1])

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

    _barge(d)


def _barge(d):
    """A steam barge, built to the player as the houses are: a cabin door they could walk through."""
    x, y, w, h = _at("barge")
    deck = y + 130
    foot = y + h - 1
    d.polygon([(x, deck), (x + w - 1, deck), (x + w - 34, foot), (x + 40, foot)], fill=WOOD[1], outline=INK)
    d.polygon([(x + 24, deck + 34), (x + w - 21, deck + 34), (x + w - 35, foot - 1), (x + 41, foot - 1)], fill=WOOD[0])
    for strake in (14, 24):
        d.line([(x + strake * 2 // 3, deck + strake), (x + w - 1 - strake * 2 // 3, deck + strake)], fill=WOOD[0])

    for left, top, width in ((44, 84, 58), (104, 78, 62), (168, 86, 54), (72, 36, 60)):  # crates, as tall as a golem's
        low = 84 if top == 36 else 130
        d.rectangle((x + left, y + top, x + left + width, y + low), fill=WOOD[1], outline=INK)
        d.rectangle((x + left + 5, y + top + 5, x + left + width - 5, y + low - 5), fill=WOOD[0], outline=INK_SOFT)
        d.line([(x + left + 1, y + top + 1), (x + left + width - 1, y + top + 1)], fill=WOOD[3])
        for board in range(left + 18, left + width - 8, 13):
            d.line([(x + board, y + top + 6), (x + board, y + low - 6)], fill=WOOD[1])

    d.rectangle((x + 392, y, x + 416, deck), fill=IRON[0], outline=INK)  # the funnel
    d.rectangle((x + 394, y + 1, x + 398, deck - 1), fill=IRON[2])
    d.rectangle((x + 390, y + 12, x + 418, y + 24), fill=CLAY[1], outline=INK)
    d.rectangle((x + 250, y + 32, x + 378, deck), fill=WOOD[2], outline=INK)  # the cabin
    for board in range(262, 378, 12):
        d.line([(x + board, y + 40), (x + board, deck - 1)], fill=WOOD[1])
    d.rectangle((x + 242, y + 22, x + 386, y + 33), fill=CLAY[0], outline=INK)
    d.line([(x + 243, y + 23), (x + 385, y + 23)], fill=CLAY[1])
    d.rectangle((x + 260, y + 42, x + 298, deck), fill=INK)
    d.rectangle((x + 262, y + 44, x + 296, deck), fill=WOOD[1])
    for top, low in ((49, 82), (90, 124)):
        d.rectangle((x + 267, y + top, x + 291, y + low), fill=WOOD[0], outline=INK_SOFT)
    d.rectangle((x + 292, y + 86, x + 293, y + 88), fill=GLOW_LOW)
    for left in (308, 344):
        d.rectangle((x + left - 2, y + 50, x + left + 25, y + 87), fill=INK)
        d.rectangle((x + left, y + 52, x + left + 23, y + 85), fill=GLOW)
        d.rectangle((x + left, y + 74, x + left + 23, y + 85), fill=CLAY[1])
        d.rectangle((x + left + 11, y + 52, x + left + 12, y + 85), fill=INK)
        d.rectangle((x + left - 4, y + 88, x + left + 27, y + 91), fill=WOOD[3], outline=INK)

    d.rectangle((x + 18, y + 48, x + 22, deck), fill=WOOD[2], outline=INK)  # the bow's lantern
    d.rectangle((x + 14, y + 36, x + 26, y + 48), fill=GLOW, outline=INK)
    d.rectangle((x + 12, y + 32, x + 28, y + 36), fill=IRON[2], outline=INK)
    d.rectangle((x, deck - 4, x + w - 1, deck + 6), fill=WOOD[2], outline=INK)  # the gunwale
    d.line([(x + 1, deck - 3), (x + w - 2, deck - 3)], fill=WOOD[3])
    for left in (90, 220, 350):  # fenders
        d.ellipse((x + left, deck + 8, x + left + 18, deck + 30), fill=IRON[0], outline=INK)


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


# The workshop's roof (§2a). ROOF_PIECES is where each piece sits; Scripts/World/WorkshopRoofLayer.cs has the
# same table. A bay is two cells wide and runs north: slates, then a strip of glass that faces the street.
BAY_W, BAY_H, GLASS = 2 * CELL, 3 * CELL, 72
BAY_KINDS = 4
FRONT_H, GIRDER = 190, 34
ROOF_PIECES = {
    "bay": (0, 0, BAY_W, BAY_H),  # the first of BAY_KINDS, side by side
    "front": (0, BAY_H, BAY_W, FRONT_H),
    "front_gear": (BAY_W, BAY_H, BAY_W, FRONT_H),
    "stack": (BAY_KINDS * BAY_W, 0, 148, 280),
}
BRASS = _ramp("#775039", "#c49544", "#ffe08a")


def _bay(d, kind, glass):
    x, y = kind * BAY_W, 0
    slates = BAY_H - GLASS
    _courses(d, x, y, y + slates, BAY_W, ROOFS[4], 700 + kind, shaded=False)
    d.rectangle((x, y, x + BAY_W - 1, y + 5), fill=ROOFS[4][3])  # the ridge
    d.line([(x, y + 6), (x + BAY_W - 1, y + 6)], fill=INK)
    d.rectangle((x, y + slates, x + BAY_W - 1, y + BAY_H - 1), fill=INK)
    d.rectangle((x, y + slates, x + BAY_W - 1, y + slates + 5), fill=IRON[3])
    for pane in range(3):
        left, top, right, foot = x + 3 + pane * 43, y + slates + 9, x + 38 + pane * 43, y + BAY_H - 9
        lit = glass and _hash(kind, pane, 9) % 5 < 2
        d.rectangle((left, top, right, foot), fill=CLAY[1] if lit else DARK_PANE)
        if lit:
            d.rectangle((left, top, right, top + 17), fill=GLOW_LOW)
        else:
            d.line([(left + 3, top + 14), (left + 12, top + 4)], fill=PANE_GLINT)
        d.rectangle((left + 17, top, left + 18, foot), fill=INK)
        d.rectangle((left, top + 26, right, top + 27), fill=INK)
    d.rectangle((x, y + BAY_H - 5, x + BAY_W - 1, y + BAY_H - 1), fill=IRON[1])


def _front(d, name, glass):
    """Two cells of the wall over the open front: brick between piers, on an iron girder."""
    x, y, w, h = ROOF_PIECES[name]
    line, shade, base, light = WALLS[3]
    wall = h - GIRDER
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=base)
    for row, yy in enumerate(range(y + 16, y + wall, 7)):
        d.line([(x, yy + 6), (x + w - 1, yy + 6)], fill=shade)
        for joint in range(x + (8 if row % 2 else 0), x + w, 16):
            d.line([(joint, yy), (joint, yy + 6)], fill=shade)
    for left, right in ((x, x + 15), (x + w - 16, x + w - 1)):
        d.rectangle((left, y + 16, right, y + wall - 1), fill=light)
    d.line([(x + 16, y + 16), (x + 16, y + wall - 1)], fill=INK)
    d.line([(x + w - 17, y + 16), (x + w - 17, y + wall - 1)], fill=INK)
    d.rectangle((x, y, x + w - 1, y + 11), fill=IRON[3])  # the cornice
    d.line([(x, y), (x + w - 1, y)], fill=IRON[4])
    d.rectangle((x, y + 12, x + w - 1, y + 15), fill=INK)

    if name == "front":  # an arched window, as the mills have
        left, right, spring, foot = x + 30, x + w - 31, y + 66, y + 132
        half = (right - left) // 2
        d.pieslice((left - 4, spring - half - 4, right + 4, spring + half + 4), 180, 360, fill=INK)
        d.rectangle((left - 4, spring, right + 4, foot + 4), fill=INK)
        d.pieslice((left, spring - half, right, spring + half), 180, 360, fill=GLOW if glass else DARK_PANE)
        d.rectangle((left, spring, right, foot), fill=GLOW if glass else DARK_PANE)
        d.rectangle((left, foot - 28, right, foot), fill=CLAY[1] if glass else DARK_PANE)
        d.rectangle((left, foot - 46, right, foot - 29), fill=GLOW_LOW if glass else DARK_PANE)
        for bar in (1, 2, 3):
            d.rectangle((left + bar * 17 - 1, spring - half + 2, left + bar * 17, foot), fill=INK)
        for bar in (spring - 2, spring + 22, spring + 46):
            d.rectangle((left, bar, right, bar + 1), fill=INK)
        d.rectangle((left - 8, foot + 5, right + 8, foot + 10), fill=IRON[3])
        d.line([(left - 8, foot + 11), (right + 8, foot + 11)], fill=INK)
    else:  # the works' sign: a brass gear
        cx, cy = x + w // 2, y + 84
        rim = []
        for step in range(48):  # twelve teeth, each two steps out and two in
            turn, reach = math.tau * (step - 0.5) / 48, 52 if step % 4 < 2 else 41
            rim.append((cx + round(reach * math.cos(turn)), cy + round(reach * math.sin(turn))))
        d.polygon(rim, fill=BRASS[1], outline=INK)
        d.arc((cx - 38, cy - 38, cx + 37, cy + 37), 170, 290, fill=BRASS[2], width=2)
        for dx, dy in ((0, -23), (22, -7), (14, 19), (-14, 19), (-22, -7)):
            d.ellipse((cx + dx - 8, cy + dy - 8, cx + dx + 7, cy + dy + 7), fill=BRASS[0], outline=INK)
        d.ellipse((cx - 9, cy - 9, cx + 8, cy + 8), fill=BRASS[0], outline=INK)
        d.ellipse((cx - 4, cy - 4, cx + 3, cy + 3), fill=INK)

    top = y + wall
    d.rectangle((x, top, x + w - 1, y + h - 1), fill=IRON[0])
    d.rectangle((x, top, x + w - 1, top + 5), fill=IRON[3])
    d.line([(x, top), (x + w - 1, top)], fill=INK)
    for left in range(x, x + w, 32):  # the girder's lattice, whole in two cells so it runs on
        d.line([(left, top + 7), (left + 15, y + h - 8)], fill=IRON[2], width=3)
        d.line([(left + 16, y + h - 8), (left + 31, top + 7)], fill=IRON[2], width=3)
    d.rectangle((x, y + h - 7, x + w - 1, y + h - 2), fill=IRON[2])
    for rivet in range(x + 8, x + w, 16):
        d.rectangle((rivet, y + h - 5, rivet + 1, y + h - 4), fill=IRON[4])
    d.line([(x, y + h - 1), (x + w - 1, y + h - 1)], fill=INK)


def _stack(d):
    x, y, w, h = ROOF_PIECES["stack"]
    line, shade, base, light = WALLS[3]
    middle = x + w // 2
    for yy in range(y + 24, y + h - 30):  # it tapers: 88 px across at the top, 116 at the foot
        half = 44 + 14 * (yy - y) // h
        d.line([(middle - half, yy), (middle + half - 1, yy)], fill=shade if (yy - y) % 9 == 0 else base)
        d.line([(middle - half + 2, yy), (middle - half + 7, yy)], fill=light)
        d.line([(middle + half - 24, yy), (middle + half - 1, yy)], fill=shade)
        d.point([(middle - half, yy), (middle + half - 1, yy)], fill=INK)
    for yy in (y + 66, y + 150, y + 234):  # iron bands
        half = 47 + 14 * (yy - y) // h
        d.rectangle((middle - half, yy, middle + half - 1, yy + 9), fill=IRON[2], outline=INK)
        d.line([(middle - half + 1, yy + 1), (middle + half - 2, yy + 1)], fill=IRON[3])
    d.rectangle((middle - 46, y, middle + 45, y + 12), fill=INK)  # the mouth
    d.rectangle((middle - 56, y + 8, middle + 55, y + 38), fill=light, outline=INK)
    d.rectangle((middle + 32, y + 9, middle + 54, y + 37), fill=base)
    d.rectangle((x + 4, y + h - 36, x + w - 5, y + h - 1), fill=light, outline=INK)
    d.rectangle((x + w - 34, y + h - 35, x + w - 6, y + h - 2), fill=base)


def make_workshop_roof(glass=True):
    stack = ROOF_PIECES["stack"]
    sheet = Image.new("RGBA", (stack[0] + stack[2], BAY_H + FRONT_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(sheet)
    for kind in range(BAY_KINDS):
        _bay(d, kind, glass)
    _front(d, "front", glass)
    _front(d, "front_gear", glass)
    _stack(d)
    return sheet


def make_workshop_roof_glow():
    """What is lit: every pixel that the roof with its lights out has another colour for."""
    lit, out = make_workshop_roof(), make_workshop_roof(glass=False)
    glow = Image.new("RGBA", lit.size, (0, 0, 0, 0))
    for y in range(lit.height):
        for x in range(lit.width):
            if lit.getpixel((x, y)) != out.getpixel((x, y)):
                glow.putpixel((x, y), lit.getpixel((x, y)))
    return glow


PICTURES = {"city_pieces.png": make_pieces, "city_yard.png": make_yard, "workshop_roof.png": make_workshop_roof,
            "workshop_roof_glow.png": make_workshop_roof_glow}


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, make in PICTURES.items():
        if save_art(make(), os.path.join(OUT_DIR, name)):
            print("wrote", name)
