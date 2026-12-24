"""city_pieces.png in 3D: the kit the city's houses are put together from, on the pixels of
generate_city_art.py. A roof's and a wall's cells are laid side by side in any order, so what crosses
a cell's edge is plain and everything runs on past the picture."""
import functools

from sheet_kit import BONE, BRASS, CLAY, CLOTH, INK, IRON, ROOFS, WALLS, WOOD, chance, mix

SHEET = "city_pieces"
on = functools.partial
CELL, BACK, FRONT, GROUND, STOREY = 64, 40, 96, 112, 80
WALL = GROUND + 2 * STOREY
SMALL = BACK + FRONT + 8 + WALL + 8


def roof(q, colour):
    ramp = ROOFS[colour]
    q.part = "slates"
    q.slates(0, 0, q.w - 1, BACK - 9, ramp, 0, seed=100 + colour, seam=CELL, spill=24)
    q.slates(0, BACK, q.w - 1, BACK + FRONT - 5, ramp, 3, shaded=True, seed=150 + colour, seam=CELL, spill=24)
    q.part = "ridge"
    q.box(ramp[0], -20, BACK - 9, q.w + 20, BACK, 1, 4, 0)
    q.batch(ramp[3], [(x + .4, x + 15.6, BACK - 7.6, BACK - 3) for x in range(-32, q.w + 32, 16)], 6, 6, bevel=1.4)
    q.part = "eave"
    q.box(ramp[2], -20, BACK + FRONT - 5, q.w + 20, BACK + FRONT - 4, 8, 6, .5)
    q.box(ramp[0], -20, BACK + FRONT - 3, q.w + 20, BACK + FRONT - 1, 7, 6, .4)


def caps(q, colour):
    """The two end caps, west then east."""
    ramp = ROOFS[colour]
    q.part = "cap"
    q.box(ramp[0], 0, -8, q.w - 1, BACK + FRONT + 8, 0, 3, 0)
    for side in range(2):
        q.batch(ramp[3] if side == 0 else mix(ramp[1], ramp[2], .4), [(side * 8 + 1, side * 8 + 7, y + .6, y + 15.6) for y in range(-8, BACK + FRONT, 16)], 2, 3, bevel=1.2)


def window(q, x, y):
    q.glass(x, y, x + 27, y + 41, bars=(x + 13,), rails=(y + 16,), lit=False)
    q.box(IRON[2], x - 4, y + 43, x + 31, y + 46, 4, 6, .9)


def wall(q, colour):
    ramp = WALLS[colour]
    foot = q.h - 1
    q.part = "wall"
    if colour in (1, 3):
        q.wall(0, 0, q.w - 1, foot, ramp, 10 if colour == 1 else 6, 16, 0, seed=200 + colour, seam=CELL, spill=24, gap=.6)
    elif colour == 0:
        q.box(ramp[0], -20, -4, q.w + 20, foot + 4, -1, 3, 0)
        for t in range(3):
            q.batch((ramp[2], mix(ramp[2], ramp[3], .3), mix(ramp[2], ramp[1], .5))[t], [(x + .35, x + 7.65, -4, foot + 4) for x in range(-24, q.w + 24, 8) if int(3 * chance(7, x % CELL)) == t], 0, 3)
    else:
        q.box(ramp[2], -20, -4, q.w + 20, foot + 4, -1, 3, 0)
        for x in range(0, q.w + CELL, CELL):
            q.box(ramp[1], x, -4, x + 4, foot + 4, 1.6, 4, .8)
    q.part = "ledge"
    for band in (foot + 1 - GROUND, foot + 1 - GROUND - STOREY):
        q.box(ramp[3], -20, band - 6, q.w + 20, band - 5, 4, 6, .6)
        q.box(ramp[1], -20, band - 4, q.w + 20, band - 1, 3, 6, .6)
    q.box(ramp[1], -20, foot - 7, q.w + 20, foot, 3, 6, .7)
    for variant in range(3):
        x = variant * CELL
        q.part = f"windows_{variant}"
        if variant != 2:
            for y in (18, STOREY + 18):
                window(q, x + 18, y)
        if variant != 1:
            window(q, x + 18, 2 * STOREY + 26)
        else:
            q.part = "door"
            q.door(x + 11, foot, 42, 98, WOOD)
            q.box(IRON[2], x + 7, foot - 105, x + 56, foot - 101, 5, 8, 1.1)


def window_lit(q):
    q.part = "window"
    q.box("pane", 0, 0, q.w - 1, q.h - 1, 0, 1, 0)
    q.box("hot", 2, 2, 8, 9, .6, .5, 0)
    q.box(INK, 13, -2, 14, q.h + 1, 1.4, 1.6, .3)
    q.box(INK, -2, 16, q.w + 1, 17, 1.4, 1.6, .3)


def skylight(q, lit):
    q.part = "skylight"
    q.box(INK, 0, 0, q.w - 1, q.h - 1, 0, 4, 1)
    q.box("pane" if lit else q.mat("#241a40", .25), 2, 2, q.w - 3, q.h - 4, .6, 1, 0)
    if not lit:
        q.line("#5a5478", (4, 12), (10, 4), .5, .8)
    for x in (12, 23):
        q.box(INK, x, 1, x, q.h - 4, 1.6, 1.4, .2)
    q.box(IRON[2], 0, q.h - 2, q.w - 1, q.h - 1, 3, 5, .7)


def chimney(q, ramp):
    q.part = "chimney"
    q.wall(5, 19, q.w - 6, q.h - 1, (mix(ramp[0], INK, .5), ramp[0], ramp[1], ramp[2]), 7, 12, 0, seed=9)
    q.box(IRON[3], 1, 12, q.w - 2, 18, 5, 14, 1.4)
    for x in (10, 24):
        q.k.tube(q.name(), q.mat(CLAY[2]), q.at(x, 7, 0), 4.4, 12, q.root, top=3.8, bevel=.6)
        q.k.ring(q.name(), q.mat(CLAY[2]), q.at(x, 2.2, 0), 4, 1, q.root)


def fence(q):
    q.part = "fence"
    for y in (10, 24):
        q.box(WOOD[1], -20, y, q.w + 20, y + 3, 0, 3, .6)
    for t in range(3):
        q.batch((WOOD[1], mix(WOOD[1], WOOD[2], .5), mix(WOOD[1], WOOD[0], .4))[t], [(x + .4, x + 6.8, 3.4 + 3 * chance(7, x), 36) for x in range(2, q.w, 10) if (x // 10) % 3 == t], 3, 3, bevel=.9)


def fence_side(q):
    q.part = "fence"
    q.box(WOOD[1], 2, -8, 7, q.h + 8, 0, 4, .8)
    q.batch(WOOD[2], [(1, 9, y, y + 6) for y in range(-16, q.h + 16, 16)], 3, 4, bevel=1)


def bank(q):
    q.part = "bank"
    q.batch(IRON[1], [(x + .4, x + 15.6, 5, 14) for x in range(-32, q.w + 32, 16)], 0, 3)
    q.batch(IRON[2], [(x + .4, x + 15.6, 0, 6) for x in range(-32, q.w + 32, 16)], 4, 7, bevel=1.1)
    q.box(INK, -20, 0, q.w + 20, q.h - 1, -2, 2, 0)


def bank_side(q):
    q.part = "bank"
    q.box(INK, 0, -8, q.w - 1, q.h + 8, -1, 2, 0)
    q.batch(IRON[2], [(0, 9.4, y + .4, y + 15.6) for y in range(-16, q.h + 16, 16)], 3, 5, bevel=1.1)


def stack_of_timber(q):
    q.part = "bearer"
    for x in (14, 96):
        q.box(WOOD[0], x, 48, x + 10, q.h - 1, -2, 8, 1)
    for row in range(4):
        q.part = f"plank_{row}"
        inset, top = (1, 4, 2, 8)[row], 38 - row * 11
        cuts = [inset] + [x for x in range(inset + 22 + 9 * (row % 2), q.w - inset - 12, 44)] + [q.w - inset]
        for n, (a, b) in enumerate(zip(cuts, cuts[1:])):
            q.box(mix(WOOD[1], WOOD[2], .15 + .7 * chance(row, n)), a, top + 1, b - 1, top + 10, 1 + 3 * chance(n, row, 2), 12, 1.6)


def heap(q):
    q.part = "heap"
    q.poly(CLOTH[1], [(1, 59), (10, 27), (34, 8), (62, 4), (86, 23), (99, 59)], 0, 8, 3)
    for i, (x, y, r, wide) in enumerate(((34, 33, 24, 1.05), (62, 31, 26, 1.0), (24, 47, 18, 1.2), (78, 46, 18, 1.1), (50, 46, 20, 1.6))):
        fold = q.k.lump(q.name(), q.mat(mix(CLOTH[0], CLOTH[1], .55 + .4 * chance(i))), q.at(x, y, 2), r, q.root, 90 + i, (wide, .45, .8), .06)
        for polygon in fold.data.polygons:
            polygon.use_smooth = True
    q.part = "cord"
    q.k.rope(q.name(), q.mat(WOOD[3]), q.at(6, 45, 12), q.at(94, 46, 12), -9, .8, q.root, 10)
    q.k.rope(q.name(), q.mat(WOOD[3]), q.at(46, 6, 10), q.at(42, 58, 13), 0, .8, q.root, 6)


def barge(q):
    w, h, deck = q.w, q.h, 130
    foot = h - 1
    q.part = "hull"
    edge = lambda y: (y - deck) / (h - deck)
    for n, (y0, y1) in enumerate(((deck, deck + 14), (deck + 14, deck + 26), (deck + 26, deck + 38), (deck + 38, h))):
        a, b = edge(y0), edge(y1)
        q.poly(mix(WOOD[1], WOOD[0], n / 3.4), [(1 + 39 * a, y0), (w - 1 - 33 * a, y0), (w - 1 - 33 * b, y1 - .6), (1 + 39 * b, y1 - .6)], 14 - 3 * n, 20, 1)
    q.box(WOOD[2], 1, deck - 4, w - 2, deck + 6, 20, 26, 2)
    for x in (99, 229, 359):
        q.ball(IRON[0], x, deck + 19, 9, 20, (1, .7, 1.2), False)
        q.line(BONE[0], (x, deck + 1), (x, deck + 9), .7, 22)
    q.part = "crate"
    for left, top, wide in ((44, 84, 58), (104, 78, 62), (168, 86, 54), (72, 36, 60)):
        low = 83 if top == 36 else 126
        q.box(WOOD[1], left, top, left + wide, low, 0, 22, .6)
        q.batch(mix(WOOD[0], WOOD[1], .55), [(x + .4, min(x + 13, left + wide - 4) - .4, top + 5, low - 4) for x in range(left + 5, left + wide - 6, 13)], .8, 2)
        for a in ((left, top, left + wide, top + 5), (left, low - 5, left + wide, low), (left, top + 5, left + 5, low - 5), (left + wide - 5, top + 5, left + wide, low - 5)):
            q.box(WOOD[2], *a, 3, 4, 1)
    q.part = "funnel"
    q.k.tube(q.name(), q.mat(IRON[0], .5, .3), q.at(404.5, 65, -4), 12, 126, q.root, bevel=1)
    q.k.tube(q.name(), q.mat(CLAY[1]), q.at(404.5, 18, -4), 13.6, 12, q.root, bevel=1.2)
    q.k.ring(q.name(), q.mat(IRON[2], .5, .3), q.at(404.5, 3, -4), 12, 1.6, q.root)
    q.part = "cabin"
    q.batch(WOOD[2], [(x + .35, min(x + 12, 379) - .35, 32, 127) for x in range(250, 378, 12)], 2, 6)
    q.box(WOOD[0], 251, 32, 378, 127, 1, 4, 0)
    q.box(CLAY[0], 242, 22, 386, 33, 10, 26, 2.4)
    q.box(CLAY[1], 242, 31, 386, 33, 11, 6, .8)
    q.door(262, 126, 35, 82, WOOD, f=2)
    for x in (308, 344):
        q.glass(x, 52, x + 23, 85, bars=(x + 11,), f=2)
        q.box(WOOD[3], x - 4, 88, x + 27, 91, 7, 6, 1)
    q.part = "lantern"
    q.box(WOOD[2], 18, 48, 22, 126, 0, 5, .8)
    q.box("hot", 15, 37, 25, 47, 2, 9, 0)
    for x in (14, 25):
        q.box(INK, x, 36, x + 1, 48, 3, 11, .4)
    q.box(INK, 14, 47, 26, 48, 3, 11, .4)
    q.box(IRON[2], 12, 32, 28, 36, 5, 14, 1.2)


def small(x, y, w, h, make):
    return x, SMALL + y, w, h, make


REGIONS = {}
for _n in range(6):
    REGIONS[f"roof_{_n}"] = (_n * 144, 0, 128, 136, on(roof, colour=_n))
    REGIONS[f"caps_{_n}"] = (_n * 144 + 128, 0, 16, 136, on(caps, colour=_n))
for _n in range(4):
    REGIONS[f"wall_{_n}"] = (_n * 192, 144, 192, 272, on(wall, colour=_n))
REGIONS.update({
    "window_lit": small(0, 0, 28, 42, window_lit), "skylight": small(36, 0, 36, 26, on(skylight, lit=False)),
    "skylight_lit": small(36, 30, 36, 26, on(skylight, lit=True)), "chimney_brick": small(80, 0, 34, 64, on(chimney, ramp=CLAY)),
    "chimney_stone": small(116, 0, 34, 64, on(chimney, ramp=IRON)), "fence": small(152, 0, 64, 36, fence),
    "fence_side": small(220, 0, 10, 64, fence_side), "bank": small(236, 0, 64, 14, bank), "bank_side": small(304, 0, 12, 64, bank_side),
    "timber": small(320, 0, 120, 56, stack_of_timber), "heap": small(444, 0, 100, 60, heap), "barge": small(0, 78, 448, 190, barge),
})
