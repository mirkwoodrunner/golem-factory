"""The city's shop fronts and landmarks (docs/city-backdrop-design.md §1): placeholders.

    city_places.png   three shop fronts, a gasworks, a church, a water tower and a tram shed

The sheet is drawn twice, one copy over the other: the pictures, and below them only their lit
windows. CityLayer darkens the first as it does every house (LightingRules.City) and lays the second
over it at a lit window's own tint, so the glow stays when the city is dimmed. PLACES below is where each
picture sits; Scripts/World/CityArt.cs reads the same numbers, and the `city` scenario compares the two.

A shop front lies over an ordinary house five cells wide and three storeys tall: the upstairs is the
house's own wall and windows, and the front adds the shop on the ground floor, two pilasters and a gable
over the eave. A landmark fills its whole lot (CityBackdrop.Landmarks), so nothing stands behind it.

Built to the player, who stands 88 px, and from palette.json's ramps, as generate_city_art.py is.
Deterministic, no randomness, so verify_art.py can regenerate it byte for byte.

    python Tools/Art/generate_city_places.py --out-root <dir>
"""
import math
import os

from PIL import Image, ImageDraw

from art_paths import art_dir
from generate_city_art import (CELL, CLAY, CLOTH, COURSE, DARK_PANE, EARTH, GLOW, GLOW_HOT, GLOW_LOW, INK, INK_SOFT,
                               IRON, PANE_GLINT, ROOFS, WALL, WALLS, WOOD, _courses, _hash, _ramp)

OUT_DIR = art_dir()

SHOP_W, GABLE = 5 * CELL, 48
SHOP_H = WALL + GABLE
PLACES = {  # x, y, width, height
    "shop_0": (0, 0, SHOP_W, SHOP_H),
    "shop_1": (SHOP_W, 0, SHOP_W, SHOP_H),
    "shop_2": (2 * SHOP_W, 0, SHOP_W, SHOP_H),
    "gasworks": (0, SHOP_H, 10 * CELL, 7 * CELL),
    "church": (10 * CELL, SHOP_H, 7 * CELL, 9 * CELL),
    "tram_shed": (0, SHOP_H + 9 * CELL, 10 * CELL, 5 * CELL),
    "water_tower": (10 * CELL, SHOP_H + 9 * CELL, 4 * CELL, 7 * CELL),
}
COPY_H = SHOP_H + 16 * CELL  # the second copy starts this far down
SHEET = (17 * CELL, 2 * COPY_H)

BONE = _ramp("#bda694", "#c1ab98", "#d0bfaa")
BRASS = _ramp("#7d7153", "#967850", "#c49544", "#e2c27a")
TEAL = _ramp("#296b6a", "#326f69", "#5ed6c8")
OXBLOOD = _ramp("#4d1a17", "#612d24", "#7e3a31", "#9a5040")
ASHLAR = IRON[1:]  # the church's stone, lighter than any house's
NIGHT = ROOFS[0]
SLATE, LEAD, SHINGLE = ROOFS[0], ROOFS[4], ROOFS[2]
BRICK, STONE, PLASTER = WALLS[3], WALLS[1], WALLS[2]


class Pen:
    """Draws in one picture's own pixels, and remembers which of them are lit glass."""

    def __init__(self, width, height):
        self.image = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.image)
        self.w, self.h = width, height
        self.glows = []

    def box(self, x0, y0, x1, y1, fill, outline=None):
        self.d.rectangle((x0, y0, x1, y1), fill=fill, outline=outline)

    def line(self, points, fill, width=1):
        self.d.line(points, fill=fill, width=width)

    def poly(self, points, fill, outline=None):
        self.d.polygon(points, fill=fill, outline=outline)

    def oval(self, x0, y0, x1, y1, fill=None, outline=None):
        self.d.ellipse((x0, y0, x1, y1), fill=fill, outline=outline)

    def arc(self, x0, y0, x1, y1, start, end, fill, width=1):
        self.d.arc((x0, y0, x1, y1), start, end, fill=fill, width=width)

    def dome(self, x0, y0, x1, y1, fill, outline=None):
        """The top half of the oval in a box."""
        self.d.pieslice((x0, y0, x1, y1), 180, 360, fill=fill, outline=outline)

    def glow(self, x0, y0, x1, y1):
        self.glows.append((x0, y0, x1, y1))

    def wall(self, x0, y0, x1, y1, ramp, high=7, brick=16):
        """Brick or stone, its courses counted from the foot, lit down its west edge."""
        self.box(x0, y0, x1, y1, ramp[2])
        for row, y in enumerate(range(y1, y0, -high)):
            self.line([(x0, y), (x1, y)], ramp[1])
            for joint in range(x0 + (brick // 2 if row % 2 else 0), x1 + 1, brick):
                self.line([(joint, max(y - high + 1, y0)), (joint, y)], ramp[1])
        self.line([(x0, y0), (x0, y1)], ramp[3])
        self.line([(x1, y0), (x1, y1)], INK)

    def slates(self, x0, y0, x1, y1, ramp, seed, shaded=False):
        _courses(self.d, x0, y0, y1, x1 - x0 + 1, ramp, seed, shaded)

    def glass(self, x0, y0, x1, y1, bars=(), rails=(), arched=False, lit=True):
        """A window in an iron frame: warm at the head, redder at the sill, as every window of the city."""
        half = (x1 - x0) // 2 if arched else 0
        self.box(x0 - 2, y0 - 2 + half, x1 + 2, y1 + 2, INK)
        if arched:
            self.dome(x0 - 2, y0 - 2, x1 + 2, y0 + 2 * half + 2, INK)
            self.dome(x0, y0, x1, y0 + 2 * half, GLOW if lit else DARK_PANE)
        self.box(x0, y0 + half, x1, y1, GLOW if lit else DARK_PANE)
        if lit:
            low = y1 - (y1 - y0) // 3
            self.box(x0, low, x1, y1, GLOW_LOW)
            self.box(x0, (low + y1) // 2, x1, y1, CLAY[1])
            self.glow(x0, y0, x1, y1)
        else:
            self.line([(x0 + 2, y0 + half + 9), (x0 + 8, y0 + half + 3)], PANE_GLINT)
        for bar in bars:
            self.box(bar, y0, bar + 1, y1, INK)
        for rail in rails:
            self.box(x0, rail, x1, rail + 1, INK)

    def door(self, x, foot, width, height, ramp=WOOD, lit=False):
        self.box(x - 3, foot - height - 3, x + width + 2, foot, INK)
        self.box(x, foot - height, x + width - 1, foot - 3, ramp[1])
        self.line([(x, foot - height), (x, foot - 3)], ramp[2])
        half = (height - 8) // 2
        if lit:
            self.glass(x + 7, foot - height + 8, x + width - 8, foot - height + half)
        else:
            self.box(x + 5, foot - height + 5, x + width - 6, foot - height + half, ramp[0], INK_SOFT)
        self.box(x + 5, foot - half + 4, x + width - 6, foot - 8, ramp[0], INK_SOFT)
        self.box(x + width - 5, foot - half - 4, x + width - 4, foot - half - 1, GLOW_LOW)
        self.box(x - 5, foot - 2, x + width + 4, foot, IRON[1])


# --- Shop fronts: 0 is the gable's top, GABLE the house's eave, FOOT the pavement ---------------------

FOOT = SHOP_H - 1
FASCIA = FOOT - 126  # just under the upstairs windows' sills


def _shop_frame(p, ramp):
    """What every shop has: the panelled ground floor, pilasters at its ends and the board its sign is on."""
    p.box(0, FASCIA, SHOP_W - 1, FOOT, ramp[0])
    for x in (0, SHOP_W - 14):
        p.box(x, GABLE + 8, x + 13, FOOT, ramp[2], INK)
        p.line([(x + 1, GABLE + 9), (x + 1, FOOT - 1)], ramp[3])
        p.line([(x + 11, GABLE + 9), (x + 11, FOOT - 1)], ramp[1])
        p.box(x, FOOT - 12, x + 13, FOOT, ramp[1], INK)
    p.box(0, FASCIA, SHOP_W - 1, FASCIA + 24, ramp[1], INK)
    p.box(0, FASCIA, SHOP_W - 1, FASCIA + 4, ramp[3], INK)
    p.box(14, FASCIA + 8, SHOP_W - 15, FASCIA + 21, ramp[0])
    p.box(14, FOOT - 14, SHOP_W - 15, FOOT, ramp[1], INK)  # the panels under the windows
    for x in range(22, SHOP_W - 30, 32):
        p.box(x, FOOT - 10, x + 24, FOOT - 4, ramp[0])


def _sign(p, middle, ramp, icon):
    """A picture for a sign, never letters: there's nothing to translate."""
    y = FASCIA + 14
    for side in (-1, 1):  # a painted flourish each side of it
        p.line([(middle + side * 22, y), (middle + side * 66, y)], ramp, 2)
        p.box(middle + side * 70 - 2, y - 2, middle + side * 70 + 2, y + 2, ramp)
    icon(middle, y)


def _awning(p, x0, x1, top, drop, light, dark, stripe):
    """A canvas awning on its way down and out, scalloped, with its shadow on the glass under it."""
    p.box(x0 + 2, top + drop, x1 - 2, top + drop + 10, INK)
    for k, x in enumerate(range(x0, x1, stripe)):
        cloth, right = light if k % 2 else dark, min(x + stripe - 1, x1)
        p.d.pieslice((x, top + drop - 8, right, top + drop + 7), 0, 180, fill=cloth[0])
        p.box(x, top, right, top + drop - 1, cloth[1])
        p.box(x, top, right, top + 3, cloth[2])
        p.line([(x, top), (x, top + drop)], INK_SOFT)
    p.line([(x0, top), (x1, top)], INK)
    p.line([(x0, top), (x0, top + drop)], INK)
    p.line([(x1, top), (x1, top + drop)], INK)


def _grocer(p):
    _shop_frame(p, OXBLOOD)

    def loaf(x, y):
        p.oval(x - 13, y - 6, x + 13, y + 6, WOOD[3], INK)
        for dx in (-6, 0, 6):
            p.line([(x + dx - 1, y + 2), (x + dx + 2, y - 3)], BRASS[3])

    _sign(p, 160, BRASS[2], loaf)
    for x in (20, 206):
        p.glass(x, FOOT - 84, x + 93, FOOT - 18, bars=(x + 30, x + 62))
        p.box(x, FOOT - 42, x + 93, FOOT - 40, WOOD[2])
        for k in range(6):  # loaves on the shelf, and jars under it
            p.oval(x + 3 + k * 15, FOOT - 51, x + 14 + k * 15, FOOT - 43, WOOD[2 + k % 2], INK_SOFT)
            p.box(x + 4 + k * 15, FOOT - 29, x + 13 + k * 15, FOOT - 19, (BRASS[1], OXBLOOD[2], CLOTH[1])[k % 3], INK_SOFT)
    p.door(136, FOOT, 48, 98, OXBLOOD, lit=True)
    _awning(p, 12, SHOP_W - 13, FASCIA + 24, 26, BONE, OXBLOOD[1:], 16)
    # A stepped gable, with a loft window in it.
    for step, half in enumerate((132, 92, 52)):
        top, inner = GABLE + 4 - (step + 1) * 16, (92, 52, 0)[step]
        p.wall(160 - half, top, 159 + half, GABLE + 8, BRICK, 6)
        for x0, x1 in ((160 - half - 3, 160 - inner), (159 + inner, 159 + half + 3)):
            p.box(x0, top - 1, x1, top + 3, IRON[3], INK)
    p.glass(148, 15, 171, 46, bars=(159,), lit=False)


def _clockmaker(p):
    _shop_frame(p, NIGHT)

    def gear(x, y):
        for turn in range(8):
            dx, dy = round(8 * math.cos(turn * math.pi / 4)), round(7 * math.sin(turn * math.pi / 4))
            p.box(x + dx - 1, y + dy - 1, x + dx + 1, y + dy + 1, BRASS[2])
        p.oval(x - 7, y - 6, x + 7, y + 6, BRASS[2], INK)
        p.oval(x - 2, y - 2, x + 2, y + 2, INK)

    _sign(p, 160, BRASS[2], gear)
    p.glass(86, FOOT - 84, 303, FOOT - 18, bars=(139, 194, 249))
    for k in range(7):  # clocks in the window, no two at the same hour
        x, y, r = 102 + k * 30, FOOT - 38 - (k % 2) * 4, 9 + k % 3
        p.box(x - r + 2, y, x + r - 2, FOOT - 19, WOOD[1 + k % 2], INK_SOFT)
        p.oval(x - r, y - r, x + r, y + r, BONE[2], INK)
        p.line([(x, y), (x + round((r - 3) * math.cos(k * 1.3)), y + round((r - 3) * math.sin(k * 1.3)))], INK, 2)
        p.line([(x, y), (x, y - r + 4)], INK)
    p.door(26, FOOT, 46, 98, [NIGHT[0], TEAL[0], TEAL[1], TEAL[1]], lit=True)
    _awning(p, 78, SHOP_W - 13, FASCIA + 24, 26, IRON[2:], [TEAL[0], TEAL[0], TEAL[1]], 19)
    # A round gable with the maker's own clock in it.
    p.dome(78, -2, 241, 110, IRON[3], INK)
    p.dome(84, 4, 235, 104, PLASTER[2], INK)
    p.box(40, GABLE - 2, 279, GABLE + 8, PLASTER[2], INK)
    p.box(36, GABLE - 6, 283, GABLE, IRON[3], INK)
    p.oval(138, 8, 181, 51, BRASS[2], INK)
    p.oval(142, 12, 177, 47, BONE[2], INK)
    for hour in range(12):
        x, y = round(159 + 14 * math.cos(hour * math.pi / 6)), round(29 + 14 * math.sin(hour * math.pi / 6))
        p.box(x, y, x + 1, y + 1, INK)
    p.line([(160, 30), (160, 18)], INK, 2)
    p.line([(160, 30), (168, 34)], INK, 2)


def _tavern(p):
    _shop_frame(p, WOOD)

    def mug(x, y):
        p.box(x - 6, y - 6, x + 5, y + 6, BRASS[1], INK)
        p.box(x - 7, y - 7, x + 6, y - 4, BONE[2])
        p.arc(x + 3, y - 4, x + 11, y + 4, 270, 90, BRASS[1], 2)

    _sign(p, 160, BONE[0], mug)
    for x in (22, 196):  # bow windows of small panes
        p.box(x - 6, FOOT - 92, x + 107, FOOT - 16, WOOD[3], INK)
        p.glass(x, FOOT - 84, x + 101, FOOT - 22, bars=range(x + 16, x + 100, 17), rails=(FOOT - 64, FOOT - 43))
        p.box(x - 8, FOOT - 20, x + 109, FOOT - 15, WOOD[2], INK)
    for k, (x, colour) in enumerate(((30, TEAL[1]), (47, OXBLOOD[2]), (64, CLOTH[2]), (98, BRASS[1]),
                                     (204, CLOTH[1]), (238, TEAL[1]), (272, OXBLOOD[2]))):
        top = FOOT - 35 - k % 2 * 3  # bottles on the sill
        p.box(x, top, x + 6, FOOT - 23, colour, INK_SOFT)
        p.box(x + 2, top - 5, x + 4, top, colour)
    p.door(137, FOOT, 46, 98, [WOOD[0], CLOTH[0], CLOTH[1], CLOTH[1]], lit=True)
    for x0, x1 in ((12, 124), (195, SHOP_W - 13)):
        _awning(p, x0, x1, FASCIA + 24, 22, BRASS, CLOTH, 14)
    for x in (122, 187):  # a lantern each side of the door
        p.line([(x + 5, FASCIA + 26), (x + 5, FASCIA + 34)], INK, 2)
        p.box(x, FASCIA + 34, x + 11, FASCIA + 52, INK)
        p.box(x + 2, FASCIA + 37, x + 9, FASCIA + 49, GLOW_HOT)
        p.glow(x + 2, FASCIA + 37, x + 9, FASCIA + 49)
    # A pointed gable, half-timbered, with a barrel on it.
    p.poly([(44, GABLE + 8), (159, 4), (275, GABLE + 8)], PLASTER[2], INK)
    for x in (96, 126, 190, 220):
        p.box(x, GABLE + 8 - (115 - abs(x + 2 - 159)) * 52 // 115, x + 4, GABLE + 8, WOOD[0])
    p.line([(40, GABLE + 8), (159, 4)], WOOD[2], 7)
    p.line([(159, 4), (279, GABLE + 8)], WOOD[1], 7)
    p.box(38, GABLE + 4, 281, GABLE + 10, WOOD[2], INK)
    p.oval(143, 20, 176, 51, WOOD[3], INK)
    p.oval(148, 25, 171, 46, WOOD[1], INK_SOFT)
    p.box(158, 34, 161, 37, BRASS[2])


# --- Landmarks ----------------------------------------------------------------------------------------

def _lot(p, seed, grass):
    """The ground a landmark stands on: earth or grass, with a low kerb round it."""
    base, scuff = (CLOTH[0], CLOTH[1]) if grass else (EARTH[2], EARTH[3])
    p.box(0, 0, p.w - 1, p.h - 1, base, INK)
    for k in range(p.w * p.h // 1500):
        x, y = 6 + _hash(seed, k) % (p.w - 24), 8 + _hash(seed + 1, k) % (p.h - 14)
        if grass:
            for blade in (-3, 0, 3):
                p.line([(x + blade, y - 4), (x, y)], scuff)
        else:
            p.line([(x, y), (x + 4 + k % 6, y)], scuff if k % 3 else EARTH[1])


def _tree(p, x, foot, size, seed):
    p.box(x - 4, foot - 26, x + 4, foot, WOOD[0], INK)
    middle = foot - 22 - round(size * 0.6)
    leaves = [(x, middle, round(size * 0.5))]
    for k in range(6):
        turn = k * math.pi / 3
        leaves.append((x + round(size * 0.4 * math.cos(turn)), middle + round(size * 0.34 * math.sin(turn)),
                       round(size * 0.27) + _hash(seed, k) % 5))
    for grow, colour in ((2, INK), (0, CLOTH[0])):
        for cx, cy, r in leaves:
            p.oval(cx - r - grow, cy - r - grow, cx + r + grow, cy + r + grow, colour)
    for k in range(size // 4):  # leaves that catch the light, on the upper left
        cx = x - round(size * 0.55) + _hash(seed, k, 1) % round(size * 0.8)
        cy = middle - round(size * 0.5) + _hash(seed, k, 2) % round(size * 0.7)
        p.line([(cx, cy), (cx + 5, cy)], CLOTH[1], 2)


def _gasholder(p, cx, foot, half, tall, full):
    """An iron bell that rises in its frame of columns as it fills: ``full`` is how far up it is."""
    flat = half // 4
    rings = [foot - flat - tall, foot - flat - tall // 2]
    for dx, dy in ((-0.72, -0.69), (-0.26, -0.96), (0.26, -0.96), (0.72, -0.69)):  # the far columns
        x, low = cx + round(dx * half), foot - flat + round(dy * flat)
        p.box(x - 3, low - tall, x + 3, low, IRON[0], INK)
    for y in rings:  # and the far half of each ring
        p.arc(cx - half, y - flat, cx + half, y + flat, 180, 360, INK, 5)
        p.arc(cx - half + 1, y - flat + 1, cx + half - 1, y + flat - 1, 180, 360, IRON[0], 3)
    p.oval(cx - half, foot - 2 * flat - 4, cx + half, foot + 1, INK)  # the tank it floats in
    p.oval(cx - half + 4, foot - 2 * flat, cx + half - 4, foot - 4, BRICK[1])
    bell, top = half - 14, foot - flat - round(full * tall)
    for x in range(-bell, bell + 1):  # the bell, plate by plate round its side
        low = foot - flat - 6 + round(math.sqrt(1 - (x / (bell + 1)) ** 2) * (flat - 4))
        turn = math.degrees(math.asin(x / (bell + 1)))
        tone = LEAD[3] if turn < -30 else LEAD[2] if turn < 25 else LEAD[1]
        p.line([(cx + x, top), (cx + x, low)], tone)
    for turn in range(-75, 90, 15):
        x = round(bell * math.sin(math.radians(turn)))
        low = foot - flat - 6 + round(math.sqrt(1 - (x / (bell + 1)) ** 2) * (flat - 4))
        p.line([(cx + x, top), (cx + x, low)], LEAD[0])
    for y in range(top + 28, foot - flat - 8, 28):
        p.arc(cx - bell, y - flat + 4, cx + bell, y + flat - 4, 0, 180, LEAD[0], 2)
    p.line([(cx - bell, top), (cx - bell, foot - flat - 6)], INK, 2)
    p.line([(cx + bell, top), (cx + bell, foot - flat - 6)], INK, 2)
    crown = flat - 4
    p.oval(cx - bell, top - crown, cx + bell, top + crown, LEAD[2], INK)
    p.oval(cx - bell + 8, top - crown + 3, cx + bell - 44, top + crown - 12, LEAD[3])
    for turn in range(0, 180, 30):
        dx, dy = (bell - 3) * math.cos(math.radians(turn)), (crown - 2) * math.sin(math.radians(turn))
        p.line([(cx - round(dx), top - round(dy)), (cx + round(dx), top + round(dy))], LEAD[1])
    p.oval(cx - 9, top - 7, cx + 9, top + 4, IRON[2], INK)
    for dx, dy in ((-1.0, 0.0), (-0.5, 0.86), (0.5, 0.86), (1.0, 0.0)):  # the near columns
        x, low = cx + round(dx * half), foot - flat + round(dy * flat)
        p.box(x - 5, low - tall, x + 5, low, IRON[1], INK)
        p.line([(x - 3, low - tall + 1), (x - 3, low)], IRON[3], 2)
    for y in rings:  # the near half of each ring
        p.arc(cx - half - 1, y - flat - 1, cx + half + 1, y + flat + 1, 0, 180, INK, 8)
        p.arc(cx - half, y - flat + 1, cx + half, y + flat - 1, 0, 180, IRON[2], 4)
    for dx, dy in ((-1.0, 0.0), (-0.5, 0.86), (0.5, 0.86), (1.0, 0.0)):
        x, low = cx + round(dx * half), foot - flat + round(dy * flat)
        p.box(x - 8, low - tall - 8, x + 8, low - tall + 2, IRON[3], INK)
        p.box(x - 8, low - 6, x + 8, low + 4, IRON[2], INK)


def _gasworks(p):
    _lot(p, 40, grass=False)
    foot = p.h - 1
    _gasholder(p, 486, foot - 128, 130, 214, 0.40)
    _gasholder(p, 170, foot - 34, 150, 300, 0.72)
    # The valve house, with the main that feeds the city's lamps.
    x0, x1, top = 386, 616, foot - 128
    p.box(1, foot - 24, x0, foot - 10, IRON[1], INK)
    p.line([(2, foot - 20), (x0, foot - 20)], IRON[3], 2)
    for x in range(40, x0 - 10, 64):
        p.box(x, foot - 28, x + 8, foot - 6, IRON[2], INK)
    p.wall(x0, top, x1, foot, BRICK, 6)
    p.box(x0 + 178, top - 92, x0 + 206, top - 20, BRICK[2], INK)
    p.line([(x0 + 180, top - 90), (x0 + 180, top - 21)], BRICK[3], 2)
    p.box(x0 + 173, top - 98, x0 + 211, top - 88, IRON[3], INK)
    p.slates(x0 - 8, top - 48, x1 + 8, top + 8, SHINGLE, 500)
    p.box(x0 - 8, top - 52, x1 + 8, top - 45, SHINGLE[3], INK)
    p.box(x0 - 8, top + 5, x1 + 8, top + 9, INK)
    p.door(x0 + 94, foot, 44, 98, WOOD)
    for x in (x0 + 22, x0 + 166):
        p.glass(x, foot - 98, x + 43, foot - 36, bars=(x + 21,), rails=(foot - 62,), arched=True)
        p.box(x - 5, foot - 33, x + 48, foot - 29, IRON[3], INK)
    p.oval(x0 + 101, top - 36, x0 + 131, top - 6, BRASS[1], INK)  # a lamp's flame, the works' badge
    p.poly([(x0 + 116, top - 33), (x0 + 124, top - 18), (x0 + 116, top - 9), (x0 + 108, top - 18)], GLOW_HOT)


def _church(p):
    _lot(p, 50, grass=True)
    foot = p.h - 1
    for x, low, size, seed in ((372, 130, 58, 4), (292, 168, 70, 3), (410, 226, 72, 2), (230, 236, 60, 6), (330, 250, 64, 7)):
        _tree(p, x, low, size, seed)
    # The nave, its long side to the street.
    x0, x1, base = 150, 430, foot - 14
    wall = base - 150
    p.wall(x0, wall, x1, base, ASHLAR, 10)
    p.slates(x0, wall - 128, x1 + 6, wall - 88, LEAD, 510)
    p.slates(x0, wall - 88, x1 + 6, wall + 8, LEAD, 511, shaded=True)
    p.box(x0, wall - 94, x1 + 6, wall - 88, LEAD[3], INK)
    p.box(x0, wall + 6, x1 + 6, wall + 9, INK)
    p.line([(x1 + 6, wall - 128), (x1 + 6, wall + 8)], INK, 2)
    p.line([(x0, wall - 128), (x1 + 6, wall - 128)], INK)
    for x in (x0 + 30, x0 + 108, x0 + 186, x1 - 16):  # buttresses
        p.box(x - 7, wall + 34, x + 7, base, ASHLAR[3], INK)
        p.poly([(x - 8, wall + 36), (x, wall + 20), (x + 8, wall + 36)], IRON[3], INK)
        p.line([(x + 4, wall + 37), (x + 4, base - 1)], ASHLAR[1], 2)
    for x in (x0 + 49, x0 + 127, x0 + 205):
        p.glass(x, wall + 30, x + 39, base - 34, arched=True)
        for k, colour in enumerate((TEAL[1], OXBLOOD[2], BRASS[2], CLOTH[2], OXBLOOD[2], TEAL[1])):  # stained glass
            p.box(x + 5 + k % 2 * 21, wall + 54 + k // 2 * 20, x + 13 + k % 2 * 21, wall + 64 + k // 2 * 20, colour)
        p.box(x + 19, wall + 30, x + 20, base - 34, INK)
        for y in (wall + 49, wall + 69, wall + 89):
            p.box(x, y, x + 39, y + 1, INK)
        p.box(x - 5, base - 31, x + 44, base - 27, IRON[3], INK)
    # The tower at its west end.
    left, right, crown = 34, 162, base - 290
    middle = (left + right) // 2
    p.wall(left, crown, right, base, ASHLAR, 10)
    for x in (left, right - 13):
        p.box(x, crown, x + 13, base, ASHLAR[3], INK)
        for y in range(crown + 20, base, 22):
            p.line([(x + 1, y), (x + 12, y)], ASHLAR[1], 2)
    for y in (crown + 96, base - 124):
        p.box(left - 4, y, right + 4, y + 7, IRON[3], INK)
    for x in (left + 32, left + 72):  # the belfry's louvres
        p.glass(x, crown + 24, x + 25, crown + 86, arched=True, lit=False)
        for y in range(crown + 42, crown + 86, 8):
            p.line([(x, y), (x + 25, y)], IRON[2], 2)
    face = crown + 134
    # A rose window. Not a clock: the city hasn't one until the player builds its tower.
    p.oval(middle - 25, face - 25, middle + 25, face + 25, IRON[3], INK)
    p.oval(middle - 20, face - 20, middle + 20, face + 20, GLOW, INK)
    for k, colour in enumerate((TEAL[1], OXBLOOD[2], BRASS[2], TEAL[1], OXBLOOD[2], BRASS[2])):
        x, y = round(middle + 12 * math.cos((k + 0.5) * math.pi / 3)), round(face + 12 * math.sin((k + 0.5) * math.pi / 3))
        p.oval(x - 3, y - 3, x + 3, y + 3, colour)
        dx, dy = round(20 * math.cos(k * math.pi / 3)), round(20 * math.sin(k * math.pi / 3))
        p.line([(middle, face), (middle + dx, face + dy)], INK, 2)
    p.oval(middle - 5, face - 5, middle + 5, face + 5, GLOW_HOT, INK)
    p.glow(middle - 14, face - 14, middle + 14, face + 14)
    p.box(middle - 30, base - 108, middle + 30, base, ASHLAR[3], INK)  # the porch
    p.dome(middle - 26, base - 104, middle + 26, base - 52, INK)
    p.box(middle - 26, base - 78, middle + 26, base, INK)
    p.dome(middle - 23, base - 101, middle + 23, base - 55, WOOD[1])
    p.box(middle - 23, base - 78, middle + 23, base - 3, WOOD[1])
    p.line([(middle, base - 101), (middle, base - 3)], INK, 2)
    for y in (base - 70, base - 24):
        p.box(middle - 22, y, middle + 22, y + 3, IRON[2])
    # The spire, and its weathervane.
    tip, hem = 20, crown + 4
    for y in range(tip, hem):
        half = round((y - tip) / (hem - tip) * (right - left + 14) / 2)
        line = (y - tip) % COURSE == COURSE - 1
        p.line([(middle - half, y), (middle + half, y)], LEAD[0] if line else LEAD[2])
        p.line([(middle - half, y), (middle - half // 3, y)], LEAD[0] if line else LEAD[3])
        p.line([(middle + half // 2, y), (middle + half, y)], LEAD[0] if line else LEAD[1])
        p.line([(middle - half, y), (middle - half + 1, y)], INK)
        p.line([(middle + half - 1, y), (middle + half, y)], INK)
    p.box(left - 8, hem, right + 8, hem + 8, IRON[3], INK)
    p.box(middle - 2, 0, middle + 1, tip + 14, BRASS[2], INK)
    p.poly([(middle - 18, 11), (middle - 4, 5), (middle - 4, 17)], BRASS[2], INK)
    p.box(middle + 2, 9, middle + 17, 13, BRASS[2], INK)
    # Gravestones, and the path from the porch to the lane.
    p.box(middle - 26, base + 1, middle + 26, foot, IRON[1], INK)
    for x, low in ((196, foot - 1), (240, foot - 3), (286, foot - 1), (334, foot - 3), (384, foot - 1)):
        p.box(x, low - 24, x + 17, low, IRON[2], INK)
        p.line([(x + 4, low - 16), (x + 13, low - 16)], IRON[0])
        p.line([(x + 4, low - 11), (x + 11, low - 11)], IRON[0])


def _tram(p, cx, foot):
    """A tram's nose in the open door, its lamp on."""
    p.box(cx - 56, foot - 104, cx + 56, foot - 12, OXBLOOD[2], INK)
    p.box(cx - 60, foot - 110, cx + 60, foot - 101, BONE[0], INK)
    p.box(cx - 56, foot - 56, cx + 56, foot - 51, BRASS[2], INK_SOFT)
    for x in (cx - 50, cx - 15, cx + 20):
        p.glass(x, foot - 96, x + 30, foot - 64)
    p.box(cx - 55, foot - 24, cx + 55, foot - 12, OXBLOOD[0])
    p.box(cx - 44, foot - 12, cx + 44, foot - 4, IRON[0], INK)
    p.oval(cx - 10, foot - 47, cx + 10, foot - 27, GLOW_HOT, INK)
    p.glow(cx - 6, foot - 43, cx + 6, foot - 31)


def _tram_shed(p):
    foot, wide = p.h - 1, p.w - 1
    wall = foot - 168
    p.slates(0, 0, wide, 48, LEAD, 520)
    p.box(0, 48, wide, 100, INK)  # a strip of glass along the ridge, as the workshop has
    for pane in range(14):
        x = 6 + pane * 45
        p.glass(x, 54, x + 40, 94, bars=(x + 20,), lit=_hash(52, pane) % 5 < 2)
    p.slates(0, 101, wide, wall + 8, LEAD, 521, shaded=True)
    p.box(0, 0, wide, 5, LEAD[3], INK)
    p.box(0, wall + 5, wide, wall + 9, INK)
    p.wall(0, wall + 9, wide, foot, BRICK, 7)
    for k in range(3):
        x0, head = 44 + k * 196, foot - 132
        x1 = x0 + 159
        middle = (x0 + x1) // 2
        p.dome(x0 - 8, head - 20, x1 + 8, head + 80, IRON[2], INK)
        p.box(x0 - 8, head + 30, x1 + 8, foot, IRON[2], INK)
        p.dome(x0, head - 12, x1, head + 72, INK)
        p.box(x0, head + 30, x1, foot, INK)
        if k == 1:
            _tram(p, middle, foot - 4)
        else:  # shut: two leaves, with glass at the head of each
            p.box(x0 + 4, head + 34, x1 - 4, foot - 3, CLOTH[0])
            for x in range(x0 + 4, x1 - 4, 13):
                p.line([(x, head + 34), (x, foot - 3)], CLOTH[1])
            p.box(middle - 1, head + 34, middle + 1, foot - 3, INK)
            for x in (x0 + 18, middle + 14):
                p.glass(x, head + 44, x + 48, head + 72, bars=(x + 16, x + 32), lit=k == 0)
            for y in (head + 84, foot - 18):
                p.box(x0 + 4, y, x1 - 4, y + 4, CLOTH[1], INK_SOFT)
        for rail in (middle - 30, middle + 28):  # the rails run out to the lane
            p.box(rail, foot - 3, rail + 3, foot, IRON[4])
    for x in (4, 213, 409, 619):  # lamps between the doors
        p.box(x, foot - 100, x + 16, foot - 74, INK)
        p.box(x + 3, foot - 96, x + 13, foot - 78, GLOW_HOT)
        p.glow(x + 3, foot - 96, x + 13, foot - 78)
    # A gable over the middle door, with a wheel in it.
    p.poly([(206, wall + 10), (320, wall - 62), (434, wall + 10)], BRICK[2], INK)
    p.line([(200, wall + 12), (320, wall - 62)], IRON[3], 8)
    p.line([(320, wall - 62), (440, wall + 12)], IRON[2], 8)
    p.oval(292, wall - 44, 348, wall + 12, BRASS[1], INK)
    p.oval(300, wall - 36, 340, wall + 4, BRICK[1], INK)
    for k in range(3):
        dx, dy = round(20 * math.cos(k * math.pi / 3)), round(20 * math.sin(k * math.pi / 3))
        p.line([(320 - dx, wall - 16 - dy), (320 + dx, wall - 16 + dy)], BRASS[1], 4)
    p.oval(313, wall - 23, 327, wall - 9, BRASS[2], INK)


def _water_tower(p):
    foot, cx = p.h - 1, p.w // 2
    _lot(p, 60, grass=False)
    tank_top, tank_low, half = 96, 224, 104
    p.box(cx - 13, tank_low, cx + 13, foot - 60, IRON[1], INK)  # the main, up the middle
    p.line([(cx - 9, tank_low), (cx - 9, foot - 60)], IRON[3], 3)
    for inset, tone, low in ((46, IRON[0], foot - 34), (0, IRON[2], foot - 5)):  # the far legs, then the near
        for y0, y1 in ((tank_low + 12, tank_low + 92), (tank_low + 92, low - 16)):
            reach = [84 - inset + 28 * (y - tank_low) // (low - tank_low) for y in (y0, y1)]
            for colour, width in ((INK, 6), (tone, 3)):
                p.line([(cx - reach[0], y0), (cx + reach[1], y1)], colour, width)
                p.line([(cx + reach[0], y0), (cx - reach[1], y1)], colour, width)
            p.box(cx - reach[1], y1 - 3, cx + reach[1], y1 + 3, tone, INK)
        for side in (-1, 1):
            head, toe = cx + side * (84 - inset), cx + side * (112 - inset)
            p.poly([(head - 6, tank_low), (head + 6, tank_low), (toe + 7, low), (toe - 7, low)], tone, INK)
            p.box(toe - 12, low - 5, toe + 12, low + 4, STONE[3], INK)
    flat = 22
    for k in range(-half, half + 1):  # the tank, stave by stave
        low = tank_low + round(math.sqrt(1 - (k / (half + 1)) ** 2) * (flat - 4))
        turn = math.degrees(math.asin(k / (half + 1)))
        stave = math.floor(turn / 7.5)
        tone = WOOD[3] if turn < -25 else WOOD[2] if turn < 30 else WOOD[1]
        p.line([(cx + k, tank_top), (cx + k, low)], tone)
        if math.floor(math.degrees(math.asin((k - 1) / (half + 1))) / 7.5) != stave and k > -half:
            p.line([(cx + k, tank_top), (cx + k, low)], WOOD[0])
        p.line([(cx + k, low), (cx + k, low + 3)], INK)
    for y in (tank_top + 22, tank_top + 66, tank_low - 18):  # iron hoops
        p.arc(cx - half, y - flat, cx + half, y + flat, 0, 180, INK, 8)
        p.arc(cx - half + 1, y - flat + 2, cx + half - 1, y + flat - 2, 0, 180, IRON[3], 4)
    p.line([(cx - half, tank_top), (cx - half, tank_low)], INK, 2)
    p.line([(cx + half, tank_top), (cx + half, tank_low)], INK, 2)
    tip, hem, over = 22, tank_top + 8, half + 12
    for y in range(tip, hem + flat):  # the cone of its roof
        if y < hem:
            reach = round((y - tip) / (hem - tip) * over)
        else:
            reach = round(over * math.sqrt(1 - ((y - hem) / flat) ** 2))
        line = (y - tip) % COURSE == COURSE - 1
        p.line([(cx - reach, y), (cx + reach, y)], LEAD[0] if line else LEAD[2])
        p.line([(cx - reach, y), (cx - reach // 4, y)], LEAD[0] if line else LEAD[3])
        p.line([(cx + reach // 2, y), (cx + reach, y)], LEAD[0] if line else LEAD[1])
        p.line([(cx - reach, y), (cx - reach + 1, y)], INK)
        p.line([(cx + reach - 1, y), (cx + reach, y)], INK)
    p.arc(cx - over, hem - flat, cx + over, hem + flat, 0, 180, INK, 3)
    p.box(cx - 5, tip - 14, cx + 5, tip + 6, BRASS[1], INK)
    for x in (cx + 58, cx + 74):  # a ladder
        p.box(x, tank_low + 14, x + 2, foot - 6, IRON[4])
    for y in range(tank_low + 20, foot - 8, 12):
        p.line([(cx + 58, y), (cx + 76, y)], IRON[4], 2)
    # The pump house under it.
    x0, x1 = cx - 72, cx + 44
    p.wall(x0, foot - 112, x1, foot, BRICK, 6)
    p.slates(x0 - 6, foot - 144, x1 + 6, foot - 104, SLATE, 530)
    p.box(x0 - 6, foot - 148, x1 + 6, foot - 142, SLATE[3], INK)
    p.box(x0 - 6, foot - 107, x1 + 6, foot - 103, INK)
    p.door(x0 + 10, foot, 42, 94, WOOD)
    p.glass(x0 + 68, foot - 88, x0 + 101, foot - 40, bars=(x0 + 84,), rails=(foot - 66,))
    p.box(x0 + 63, foot - 37, x0 + 106, foot - 33, IRON[3], INK)


DRAW = {"shop_0": _grocer, "shop_1": _clockmaker, "shop_2": _tavern, "gasworks": _gasworks, "church": _church,
        "tram_shed": _tram_shed, "water_tower": _water_tower}


def make_places():
    sheet = Image.new("RGBA", SHEET, (0, 0, 0, 0))
    for name, (x, y, width, height) in PLACES.items():
        p = Pen(width, height)  # a canvas of its own, so nothing spills over a neighbour
        DRAW[name](p)
        sheet.paste(p.image, (x, y))
        for x0, y0, x1, y1 in p.glows:
            lit = p.image.crop((x0, y0, x1 + 1, y1 + 1))
            sheet.paste(lit, (x + x0, COPY_H + y + y0))
    return sheet


PICTURES = {"city_places.png": make_places}


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, make in PICTURES.items():
        make().save(os.path.join(OUT_DIR, name))
        print("wrote", name)
