"""What vouchers put up in the city (docs/city-dressing-design.md §2): placeholders.

    dressing_lamp_gas.png, dressing_lamp_twin.png                 64x128
    dressing_lamp_gas_out.png, dressing_lamp_twin_out.png         64x128, by day
    dressing_bench_iron.png, dressing_bench_timber.png            64x64
    dressing_planter_lavender.png, dressing_planter_marigolds.png 64x64
    dressing_banner_cog.png, dressing_banner_clock.png            64x128
    dressing_fountain.png, dressing_golem_statue.png, dressing_bandstand.png   192x192
    dressing_plot.png   an empty plot's chalk corners, shown while the panel is open   64x64

The user keeps or redraws each in ComfyUI later. Every piece stands on the last row of its
canvas, so its feet go on its node's origin. Everything is still. Every colour is from
Tools/Art/palette.json's ramps, and none is the alarm's red.

Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_dressing_art.py --out-root <dir>
"""
import math
import os

from PIL import Image, ImageDraw

from art_paths import art_dir, save_art

OUT_DIR = art_dir()


def _hex(text):
    return tuple(int(text[i:i + 2], 16) for i in (1, 3, 5)) + (255,)


INK, INK_SOFT = _hex("#2f211c"), _hex("#432a24")
IRON = [_hex(c) for c in ("#474242", "#51534f", "#6a6261", "#7d736f", "#9a8d85")]
BRASS = [_hex(c) for c in ("#7d7153", "#967850", "#c49544", "#e2c27a")]
WOOD = [_hex(c) for c in ("#432e25", "#553c30", "#775039", "#815e47")]
COPPER = [_hex(c) for c in ("#874f33", "#b87d5f", "#c08564")]
BONE = [_hex(c) for c in ("#bda694", "#c1ab98", "#d0bfaa")]
LEAF = [_hex(c) for c in ("#3e4236", "#505548", "#7a8264", "#a3ab88")]
PLUM = [_hex(c) for c in ("#441e33", "#532937", "#623842", "#7a4a55")]
SLATE = [_hex(c) for c in ("#241e30", "#312b3a", "#45405a")]
TEAL = [_hex(c) for c in ("#296b6a", "#326f69", "#5ed6c8")]
STEAM = [_hex(c) for c in ("#b0a096", "#ded6cc", "#faf6ee")]
FLAME = [_hex(c) for c in ("#c4561f", "#f0a040", "#ffe08a")]


def _canvas(width, height):
    image = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    return image, ImageDraw.Draw(image)


def _box(d, x0, y0, x1, y1, ramp, ink=INK_SOFT):
    """A block lit from the upper left: outline, base tone, a light top and left, a dark right and foot."""
    d.rectangle((x0, y0, x1, y1), fill=ramp[len(ramp) // 2], outline=ink)
    if x1 - x0 < 3 or y1 - y0 < 3:
        return
    d.line([(x1 - 1, y0 + 1), (x1 - 1, y1 - 1)], fill=ramp[0])
    d.line([(x0 + 1, y1 - 1), (x1 - 1, y1 - 1)], fill=ramp[0])
    d.line([(x0 + 1, y0 + 1), (x1 - 2, y0 + 1)], fill=ramp[-1])
    d.line([(x0 + 1, y0 + 1), (x0 + 1, y1 - 2)], fill=ramp[-1])


def _rod(d, x0, y0, x1, y1, ramp, ink=INK_SOFT):
    """An upright round post: light on the left third, dark on the right."""
    d.rectangle((x0, y0, x1, y1), fill=ramp[len(ramp) // 2], outline=ink)
    d.line([(x0 + 1, y0 + 1), (x0 + 1, y1 - 1)], fill=ramp[-1])
    if x1 - x0 > 3:
        d.line([(x1 - 1, y0 + 1), (x1 - 1, y1 - 1)], fill=ramp[0])


def _ball(d, cx, cy, r, ramp, ink=INK_SOFT):
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=ramp[len(ramp) // 2], outline=ink)
    if r >= 3:
        d.arc((cx - r + 1, cy - r + 1, cx + r - 1, cy + r - 1), 20, 110, fill=ramp[0])
    d.point((cx - r // 2, cy - r // 2), fill=ramp[-1])
    d.point((cx - r // 2 + 1, cy - r // 2), fill=ramp[-1])


# --- Lamps -------------------------------------------------------------------------------------


def _lantern(d, cx, top, half, height, lit):
    """A glazed lantern: a copper cap, four panes with a flame, a brass foot. By day the flame is out."""
    glass, glint, mantle = (FLAME[1], FLAME[2], STEAM[2]) if lit else (SLATE[2], STEAM[0], IRON[4])
    bottom = top + height
    low = half - 3
    d.polygon([(cx - half, top), (cx + half, top), (cx + low, bottom), (cx - low, bottom)], fill=glass, outline=INK_SOFT)
    d.polygon([(cx - half + 3, top + 2), (cx - 2, top + 2), (cx - 2, bottom - 2), (cx - low + 2, bottom - 2)], fill=glint)
    d.line([(cx, top), (cx, bottom)], fill=INK_SOFT)
    d.rectangle((cx - 2, bottom - 8, cx + 1, bottom - 3), fill=mantle)
    d.point((cx - 1, bottom - 9), fill=mantle)
    d.polygon([(cx - half - 2, top), (cx + half + 2, top), (cx + 4, top - 8), (cx - 4, top - 8)], fill=COPPER[1], outline=INK_SOFT)
    d.line([(cx - half, top - 1), (cx - 4, top - 7)], fill=COPPER[2])
    d.line([(cx + half, top - 1), (cx + 4, top - 7)], fill=COPPER[0])
    d.rectangle((cx - low - 1, bottom, cx + low + 1, bottom + 2), fill=BRASS[2], outline=INK_SOFT)


def _post(d, top):
    """The cast-iron post both lamps share, its foot on the canvas's last row."""
    _rod(d, 29, top, 34, 112, IRON)
    _box(d, 26, 108, 37, 119, IRON)
    _box(d, 22, 119, 41, 127, IRON)
    for y in (70, 104):
        d.rectangle((27, y, 36, y + 3), fill=BRASS[2], outline=INK_SOFT)
        d.line([(28, y + 1), (31, y + 1)], fill=BRASS[3])


def lamp_gas(lit=True):
    image, d = _canvas(64, 128)
    _post(d, 44)
    d.rectangle((20, 50, 43, 52), fill=IRON[3], outline=INK_SOFT)  # the lamplighter's ladder bar
    _ball(d, 20, 51, 2, BRASS)
    _ball(d, 43, 51, 2, BRASS)
    _lantern(d, 32, 18, 11, 22, lit)
    _ball(d, 32, 7, 3, BRASS)
    return image


def lamp_twin(lit=True):
    image, d = _canvas(64, 128)
    _post(d, 20)
    _ball(d, 32, 15, 4, BRASS)
    d.line([(12, 27), (51, 27)], fill=IRON[4])
    d.rectangle((11, 28, 52, 30), fill=IRON[2], outline=INK_SOFT)
    for side in (-1, 1):  # scrolls under the arm
        x = 32 + side * 10
        d.arc((x - 7, 24, x + 7, 42), 20 if side > 0 else 90, 90 if side > 0 else 160, fill=IRON[3])
        cx = 32 + side * 19
        d.line([(cx, 31), (cx, 33)], fill=INK_SOFT)
        _lantern(d, cx, 42, 8, 17, lit)
    return image


# --- Benches -----------------------------------------------------------------------------------


def bench_iron():
    image, d = _canvas(64, 64)
    for x in (7, 53):
        _rod(d, x, 24, x + 4, 63, IRON)
        _ball(d, x + 2, 23, 3, IRON)
    d.rectangle((9, 27, 55, 30), fill=IRON[3], outline=INK_SOFT)
    d.line([(10, 28), (54, 28)], fill=IRON[4])
    for x in range(14, 52, 6):  # the back's uprights
        d.line([(x, 31), (x, 44)], fill=IRON[2])
        d.line([(x + 1, 31), (x + 1, 44)], fill=INK_SOFT)
    d.ellipse((26, 31, 38, 43), fill=IRON[1], outline=INK_SOFT)  # a cog in the back
    d.ellipse((29, 34, 35, 40), fill=BRASS[2], outline=INK_SOFT)
    d.polygon([(6, 52), (10, 44), (54, 44), (58, 52)], fill=IRON[3], outline=INK_SOFT)
    d.line([(11, 45), (53, 45)], fill=IRON[4])
    for x in range(14, 54, 5):
        d.line([(x, 46), (x - (32 - x) // 12, 51)], fill=IRON[1])
    d.rectangle((6, 52, 58, 54), fill=IRON[1], outline=INK_SOFT)
    for x in (7, 53):
        _rod(d, x, 54, x + 4, 63, IRON)
    return image


def bench_timber():
    image, d = _canvas(64, 64)
    for x in (9, 50):
        _rod(d, x, 26, x + 5, 60, WOOD)
    for y in (27, 35):
        _box(d, 5, y, 59, y + 6, WOOD)
        for x in (18, 37):
            d.line([(x, y + 3), (x + 8, y + 3)], fill=WOOD[1])
    d.polygon([(4, 53), (8, 44), (56, 44), (60, 53)], fill=WOOD[2], outline=INK_SOFT)
    d.line([(9, 45), (55, 45)], fill=WOOD[3])
    d.line([(7, 48), (57, 48)], fill=WOOD[0])
    _box(d, 4, 52, 60, 56, WOOD)
    for x in (7, 51):
        _box(d, x, 56, x + 6, 63, WOOD)
    for x in (11, 53):
        d.point((x, 54), fill=BRASS[3])
        d.point((x + 1, 54), fill=BRASS[2])
    return image


# --- Planters ----------------------------------------------------------------------------------


def planter_lavender():
    image, d = _canvas(64, 64)
    d.ellipse((8, 34, 56, 54), fill=LEAF[1], outline=LEAF[0])
    for x in range(11, 55, 4):
        d.line([(x, 47), (x + (2 if x % 8 == 3 else -2), 37)], fill=LEAF[3] if x % 8 == 3 else LEAF[2])
    # Three ranks of flower spikes, each a solid plume with its lit side picked out.
    for first, step, tops, height in ((14, 7, (17, 21, 15, 20, 16, 22), 15), (10, 8, (25, 22, 26, 23, 25, 24), 14), (15, 9, (31, 29, 32, 30), 12)):
        for i, top in enumerate(tops):
            x = first + i * step
            d.line([(x, top + height), (x, 46)], fill=LEAF[2])
            d.rectangle((x - 2, top + 2, x + 2, top + height), fill=PLUM[3], outline=PLUM[1])
            d.line([(x, top), (x, top + 2)], fill=PLUM[3])
            for y in range(top + 3, top + height, 3):
                d.line([(x - 1, y), (x, y)], fill=BONE[0])
                d.point((x + 1, y + 1), fill=PLUM[2])
    _box(d, 7, 45, 56, 60, IRON)
    d.rectangle((5, 43, 58, 47), fill=IRON[3], outline=INK_SOFT)
    d.line([(6, 44), (57, 44)], fill=IRON[4])
    d.line([(24, 49), (24, 58)], fill=IRON[1])
    d.line([(40, 49), (40, 58)], fill=IRON[1])
    for x in (9, 47):
        d.rectangle((x, 60, x + 7, 63), fill=IRON[1], outline=INK_SOFT)
    return image


def planter_marigolds():
    image, d = _canvas(64, 64)
    d.ellipse((9, 26, 55, 54), fill=LEAF[1], outline=LEAF[0])
    for x, y in ((14, 34), (22, 29), (34, 27), (45, 31), (50, 38), (28, 37), (40, 39), (18, 42)):
        d.line([(x - 3, y + 4), (x + 2, y + 1)], fill=LEAF[3])
        d.line([(x, y + 5), (x + 4, y + 3)], fill=LEAF[2])
    for i, (x, y) in enumerate(((15, 35), (24, 28), (33, 33), (41, 27), (50, 34), (21, 41), (32, 42), (44, 41))):
        tone = FLAME[1] if i % 3 else BRASS[2]
        d.ellipse((x - 4, y - 3, x + 4, y + 3), fill=tone, outline=COPPER[0])
        d.line([(x - 2, y - 1), (x + 1, y - 1)], fill=FLAME[2])
        d.point((x, y + 1), fill=COPPER[0])
    d.polygon([(8, 46), (55, 46), (51, 61), (12, 61)], fill=COPPER[1], outline=INK_SOFT)
    d.polygon([(10, 48), (15, 48), (18, 60), (13, 60)], fill=COPPER[2])
    d.polygon([(47, 48), (53, 48), (50, 60), (45, 60)], fill=COPPER[0])
    d.line([(13, 60), (50, 60)], fill=COPPER[0])
    d.rectangle((6, 44, 57, 48), fill=COPPER[1], outline=INK_SOFT)
    d.line([(7, 45), (50, 45)], fill=COPPER[2])
    d.line([(7, 45), (7, 47)], fill=COPPER[2])
    d.line([(56, 45), (56, 47)], fill=COPPER[0])
    d.arc((10, 27, 54, 53), 170, 250, fill=LEAF[3])
    for x in (21, 32, 43):
        d.point((x, 53), fill=BRASS[3])
    d.rectangle((13, 61, 50, 63), fill=WOOD[1], outline=INK_SOFT)
    return image


# --- Banners -----------------------------------------------------------------------------------


def _banner(cloth):
    image, d = _canvas(64, 128)
    _rod(d, 30, 10, 34, 119, WOOD)
    _box(d, 20, 118, 44, 127, IRON)
    _box(d, 26, 112, 38, 118, IRON)
    _ball(d, 32, 7, 4, BRASS)
    _rod(d, 10, 15, 54, 18, BRASS)
    for x in (10, 54):
        _ball(d, x, 17, 3, BRASS)
    d.polygon([(14, 20), (50, 20), (50, 96), (32, 86), (14, 96)], fill=cloth[1], outline=INK)
    d.line([(15, 21), (15, 93)], fill=cloth[2])
    d.line([(48, 21), (48, 93)], fill=cloth[0])
    d.line([(49, 21), (49, 94)], fill=cloth[0])
    for y in (24, 80):  # a brass braid, top and foot
        d.line([(16, y), (47, y)], fill=BRASS[2])
        d.line([(16, y + 1), (47, y + 1)], fill=BRASS[0])
    return image, d


def banner_cog():
    image, d = _banner(SLATE)
    cx, cy = 32, 52
    for i in range(8):
        a = math.pi * i / 4
        x, y = round(cx + 12 * math.cos(a)), round(cy + 12 * math.sin(a))
        d.rectangle((x - 2, y - 2, x + 2, y + 2), fill=BRASS[2], outline=INK)
    d.ellipse((cx - 11, cy - 11, cx + 11, cy + 11), fill=BRASS[2], outline=INK)
    d.arc((cx - 9, cy - 9, cx + 9, cy + 9), 160, 290, fill=BRASS[3])
    d.ellipse((cx - 4, cy - 4, cx + 4, cy + 4), fill=SLATE[1], outline=INK)
    return image


def banner_clock():
    image, d = _banner(LEAF)
    cx, cy = 32, 52
    d.ellipse((cx - 13, cy - 13, cx + 13, cy + 13), fill=BRASS[2], outline=INK)
    d.arc((cx - 12, cy - 12, cx + 12, cy + 12), 160, 290, fill=BRASS[3])
    d.ellipse((cx - 9, cy - 9, cx + 9, cy + 9), fill=BONE[2], outline=INK_SOFT)
    for i in range(12):
        a = math.pi * i / 6
        d.point((round(cx + 7 * math.cos(a)), round(cy + 7 * math.sin(a))), fill=INK_SOFT)
    d.line([(cx, cy), (cx, cy - 6)], fill=INK)
    d.line([(cx, cy), (cx + 4, cy + 2)], fill=INK)
    return image


# --- The centrepiece ---------------------------------------------------------------------------


def _drum(d, cx, half, top, bottom, rise, ramp):
    """A round stone drum seen from a little above: its side, then its top."""
    d.ellipse((cx - half, bottom - 2 * rise, cx + half, bottom), fill=ramp[1], outline=INK_SOFT)
    d.rectangle((cx - half, top + rise, cx + half, bottom - rise), fill=ramp[1])
    d.rectangle((cx - half + 1, top + rise, cx - half // 3, bottom - rise), fill=ramp[2])
    d.line([(cx - half, top + rise), (cx - half, bottom - rise)], fill=INK_SOFT)
    d.line([(cx + half, top + rise), (cx + half, bottom - rise)], fill=INK_SOFT)
    d.ellipse((cx - half, top, cx + half, top + 2 * rise), fill=ramp[3], outline=INK_SOFT)
    d.arc((cx - half + 1, top + 1, cx + half - 1, top + 2 * rise - 1), 150, 300, fill=ramp[4])


def _joints(d, cx, half, top, bottom, rise, count):
    """The drum's upright joints, following its curve."""
    for i in range(1, count):
        a = math.pi * i / count
        x = round(cx - half * math.cos(a))
        dip = round(rise * math.sin(a))
        d.line([(x, top + rise + dip + 2), (x, bottom - rise + dip - 2)], fill=IRON[0])


def fountain():
    image, d = _canvas(192, 192)
    _drum(d, 96, 92, 112, 191, 28, IRON)
    _joints(d, 96, 92, 112, 191, 28, 9)
    d.ellipse((14, 118, 178, 162), fill=TEAL[0], outline=INK_SOFT)
    d.ellipse((20, 121, 172, 159), fill=TEAL[1])
    for x0, y0, x1, y1 in ((40, 126, 152, 154), (62, 131, 130, 149)):
        d.arc((x0, y0, x1, y1), 0, 360, fill=TEAL[2])
    for x, y in ((34, 138), (48, 150), (140, 151), (158, 139), (120, 127), (70, 127)):
        d.line([(x, y), (x + 5, y)], fill=STEAM[2])
    # The stem and the upper bowl.
    _drum(d, 96, 16, 126, 152, 6, IRON)
    _rod(d, 88, 84, 104, 134, IRON)
    d.rectangle((85, 104, 107, 109), fill=BRASS[2], outline=INK_SOFT)
    d.line([(86, 105), (97, 105)], fill=BRASS[3])
    d.polygon([(54, 76), (138, 76), (112, 96), (80, 96)], fill=IRON[2], outline=INK_SOFT)
    d.polygon([(58, 79), (84, 79), (88, 94), (81, 94)], fill=IRON[3])
    d.ellipse((52, 66, 140, 86), fill=IRON[3], outline=INK_SOFT)
    d.ellipse((58, 69, 134, 83), fill=TEAL[1], outline=INK_SOFT)
    # The finial, a brass cog, and the water falling either side.
    _rod(d, 92, 42, 100, 76, BRASS)
    for i in range(8):
        a = math.pi * i / 4 + math.pi / 8
        x, y = round(96 + 13 * math.cos(a)), round(32 + 13 * math.sin(a))
        d.rectangle((x - 3, y - 3, x + 3, y + 3), fill=BRASS[2], outline=INK_SOFT)
    d.ellipse((84, 20, 108, 44), fill=BRASS[2], outline=INK_SOFT)
    d.arc((86, 22, 106, 42), 150, 290, fill=BRASS[3])
    d.ellipse((91, 27, 101, 37), fill=BRASS[0], outline=INK_SOFT)
    for side in (-1, 1):
        for k, reach in enumerate((34, 40)):
            points = []
            for t in range(0, 21):
                u = t / 20
                points.append((round(96 + side * (8 + (reach - 8) * u)), round(56 - 14 * math.sin(math.pi * u * 0.7) + 18 * u * u)))
            d.line(points, fill=STEAM[1] if k else TEAL[2])
        x = 96 + side * 40
        for off, tone in ((-3, TEAL[2]), (0, STEAM[2]), (3, TEAL[2])):
            d.line([(x + off, 80 + abs(off)), (x + off, 138 + abs(off))], fill=tone)
        d.arc((x - 9, 134, x + 9, 144), 0, 360, fill=STEAM[2])
    return image


def golem_statue():
    image, d = _canvas(192, 192)
    # Two steps and a plinth with a plate.
    _box(d, 8, 172, 183, 191, IRON)
    d.polygon([(8, 172), (24, 160), (167, 160), (183, 172)], fill=IRON[3], outline=INK_SOFT)
    d.line([(25, 161), (166, 161)], fill=IRON[4])
    for x in range(36, 180, 28):
        d.line([(x, 174), (x, 189)], fill=IRON[0])
    _box(d, 38, 120, 153, 166, IRON)
    d.polygon([(32, 122), (44, 110), (147, 110), (159, 122)], fill=IRON[3], outline=INK_SOFT)
    d.line([(45, 111), (146, 111)], fill=IRON[4])
    _box(d, 64, 132, 127, 154, BRASS)
    for y, x0, x1 in ((139, 74, 117), (143, 80, 111), (147, 84, 107)):
        d.line([(x0, y), (x1, y)], fill=BRASS[0])
    # The golem: legs, barrel body, arms, domed head, a cog held up.
    for x in (70, 104):
        _rod(d, x, 92, x + 18, 112, BRASS)
        _box(d, x - 4, 108, x + 22, 116, BRASS)
    d.rounded_rectangle((60, 44, 132, 98), 12, fill=BRASS[2], outline=INK_SOFT)
    d.rounded_rectangle((62, 46, 80, 96), 8, fill=BRASS[3])
    d.rounded_rectangle((76, 46, 116, 96), 6, fill=BRASS[2])
    d.rounded_rectangle((116, 46, 130, 96), 8, fill=BRASS[1])
    for y in (54, 88):
        d.line([(62, y), (130, y)], fill=BRASS[0])
        for x in range(68, 128, 10):
            d.point((x, y + 2), fill=BRASS[0])
    d.ellipse((84, 60, 108, 84), fill=BRASS[1], outline=INK_SOFT)
    d.ellipse((88, 64, 104, 80), fill=IRON[1], outline=INK_SOFT)
    d.line([(96, 72), (96, 66)], fill=BONE[2])
    d.line([(96, 72), (101, 74)], fill=BONE[2])
    d.rectangle((84, 38, 108, 45), fill=BRASS[1], outline=INK_SOFT)
    d.pieslice((76, 12, 116, 60), 180, 360, fill=BRASS[2], outline=INK_SOFT)
    d.arc((79, 15, 113, 57), 190, 270, fill=BRASS[3])
    d.rectangle((76, 34, 116, 39), fill=BRASS[1], outline=INK_SOFT)
    for x in (88, 104):
        d.ellipse((x - 4, 24, x + 4, 32), fill=TEAL[1], outline=INK_SOFT)
        d.point((x - 1, 27), fill=TEAL[2])
    # The near arm rests on the hip; the other lifts a cog.
    d.line([(62, 56), (46, 74)], fill=INK_SOFT, width=13)
    d.line([(62, 56), (46, 74)], fill=BRASS[2], width=11)
    d.line([(46, 74), (60, 90)], fill=INK_SOFT, width=11)
    d.line([(46, 74), (60, 90)], fill=BRASS[1], width=9)
    _ball(d, 46, 74, 7, BRASS)
    _ball(d, 62, 56, 8, BRASS)
    d.line([(130, 56), (148, 50)], fill=INK_SOFT, width=13)
    d.line([(130, 56), (148, 50)], fill=BRASS[1], width=11)
    d.line([(148, 50), (150, 28)], fill=INK_SOFT, width=11)
    d.line([(148, 50), (150, 28)], fill=BRASS[2], width=9)
    _ball(d, 148, 50, 7, BRASS)
    _ball(d, 130, 56, 8, BRASS)
    for i in range(8):
        a = math.pi * i / 4
        x, y = round(150 + 12 * math.cos(a)), round(16 + 12 * math.sin(a))
        d.rectangle((x - 2, y - 2, x + 2, y + 2), fill=COPPER[1], outline=INK_SOFT)
    d.ellipse((139, 5, 161, 27), fill=COPPER[1], outline=INK_SOFT)
    d.arc((141, 7, 159, 25), 150, 290, fill=COPPER[2])
    d.ellipse((146, 12, 154, 20), fill=IRON[0], outline=INK_SOFT)
    return image


def bandstand():
    image, d = _canvas(192, 192)
    # The stone base and its steps.
    _drum(d, 96, 90, 118, 191, 22, IRON)
    _joints(d, 96, 90, 118, 191, 22, 9)
    d.ellipse((16, 120, 176, 158), fill=WOOD[2], outline=INK_SOFT)
    for y in range(125, 156, 5):
        half = int(79 * math.sqrt(max(0.0, 1 - ((y - 139) / 19) ** 2)))
        d.line([(96 - half, y), (96 + half, y)], fill=WOOD[1])
    for k in range(3):
        _box(d, 76 - 3 * k, 160 + 10 * k, 116 + 3 * k, 171 + 10 * k, IRON)
    # Back posts and rail, then the front's.
    for x in (46, 78, 113, 145):
        _rod(d, x - 1, 62, x + 2, 128, WOOD)
    d.rectangle((46, 108, 146, 110), fill=BRASS[1], outline=INK_SOFT)
    d.rectangle((90, 112, 102, 140), fill=WOOD[1], outline=INK_SOFT)  # a music stand
    d.polygon([(82, 104), (110, 104), (106, 116), (86, 116)], fill=BONE[2], outline=INK_SOFT)
    for y in (108, 111):
        d.line([(88, y), (104, y)], fill=INK_SOFT)
    for x in (20, 58, 134, 172):
        base = 146 if x in (20, 172) else 157
        _rod(d, x - 3, 60, x + 2, base, WOOD)
        d.rectangle((x - 5, base - 3, x + 4, base), fill=BRASS[2], outline=INK_SOFT)
    for a, b, ya, yb in ((20, 58, 126, 136), (134, 172, 136, 126)):
        for drop in (0, 12):
            d.line([(a, ya + drop - 2), (b, yb + drop - 2)], fill=INK_SOFT)
            d.line([(a, ya + drop - 1), (b, yb + drop - 1)], fill=BRASS[2])
            d.line([(a, ya + drop), (b, yb + drop)], fill=INK_SOFT)
    # The copper roof in eight falls, its valance and finial.
    ridge = (96, 16)
    eaves = [(6, 58), (36, 66), (70, 70), (122, 70), (156, 66), (186, 58)]
    tones = [COPPER[2], COPPER[1], COPPER[2], COPPER[1], COPPER[0]]
    for i in range(5):
        d.polygon([ridge, eaves[i], eaves[i + 1]], fill=tones[i], outline=INK_SOFT)
    for i in range(5):
        (x0, y0), (x1, y1) = eaves[i], eaves[i + 1]
        n = max(2, (x1 - x0) // 10)
        for k in range(n):
            ax, ay = x0 + (x1 - x0) * k // n, y0 + (y1 - y0) * k // n
            bx, by = x0 + (x1 - x0) * (k + 1) // n, y0 + (y1 - y0) * (k + 1) // n
            d.polygon([(ax, ay), (bx, by), ((ax + bx) // 2, (ay + by) // 2 + 7)], fill=BONE[2] if k % 2 else LEAF[2], outline=INK_SOFT)
    _rod(d, 94, 6, 98, 18, BRASS)
    _ball(d, 96, 5, 4, BRASS)
    return image


# --- An empty plot -----------------------------------------------------------------------------


def plot():
    """Chalk corners, drawn as a nine-patch so one picture marks one cell or nine."""
    image, d = _canvas(64, 64)
    for x, sx in ((3, 1), (60, -1)):
        for y, sy in ((3, 1), (60, -1)):
            for k, tone in ((0, BONE[2]), (1, BONE[2]), (2, BONE[0])):
                d.line([(x, y + sy * k), (x + sx * 14, y + sy * k)], fill=tone)
                d.line([(x + sx * k, y), (x + sx * k, y + sy * 14)], fill=tone)
    return image


PICTURES = {
    "dressing_lamp_gas.png": lamp_gas,
    "dressing_lamp_twin.png": lamp_twin,
    "dressing_lamp_gas_out.png": lambda: lamp_gas(lit=False),
    "dressing_lamp_twin_out.png": lambda: lamp_twin(lit=False),
    "dressing_bench_iron.png": bench_iron,
    "dressing_bench_timber.png": bench_timber,
    "dressing_planter_lavender.png": planter_lavender,
    "dressing_planter_marigolds.png": planter_marigolds,
    "dressing_banner_cog.png": banner_cog,
    "dressing_banner_clock.png": banner_clock,
    "dressing_fountain.png": fountain,
    "dressing_golem_statue.png": golem_statue,
    "dressing_bandstand.png": bandstand,
    "dressing_plot.png": plot,
}


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, make in PICTURES.items():
        path = os.path.join(OUT_DIR, name)
        image = make()
        if save_art(image, path):
            print(f"wrote {path} ({image.width}x{image.height})")


if __name__ == "__main__":
    main()
