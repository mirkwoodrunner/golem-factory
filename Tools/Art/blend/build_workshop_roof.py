"""workshop_roof.png in 3D: four roof bays, two pieces of the front wall and the stack, on the pixels
of generate_city_art.py. Bays and fronts are laid side by side, so what crosses their edges is plain."""
import functools
import math

from sheet_kit import INK, IRON, LEAD, WALLS, mix

SHEET = "workshop_roof"
on = functools.partial
BRASS = ("#775039", "#c49544", "#ffe08a")
LIT = {(0, 1), (0, 2), (1, 0), (1, 2), (3, 1)}                               # bay, pane: as today's sheet


def bay(q, kind):
    slates = 120
    q.part = "slates"
    q.slates(0, 0, 127, slates - 1, LEAD, 2, seed=700 + kind, seam=128, spill=24)
    q.box(LEAD[3], -20, 0, 147, 5, 7, 8, 1.6)
    q.part = "glass"
    q.box(INK, -20, slates, 147, q.h, -2, 4, 0)
    q.box(IRON[3], -20, slates, 147, slates + 5, 8, 10, 1.3)
    for pane in range(3):
        left, top, right, foot = 3 + pane * 43, slates + 9, 38 + pane * 43, q.h - 9
        q.glass(left, top, right, foot, bars=(left + 17,), rails=(top + 26,), lit=(kind, pane) in LIT, f=-1, glow="pane_low")
    q.box(IRON[1], -20, q.h - 5, 147, q.h + 4, 5, 8, 1.1)


def front(q, gear):
    ramp, h, wall = WALLS[3], q.h, q.h - 34
    q.part = "wall"
    q.wall(0, 16, 127, wall - 1, ramp, 7, 16, 0, seed=8, seam=128)
    for a, b in ((-16, 15), (112, 143)):
        q.box(ramp[3], a, 16, b, wall - 1, 6, 9, 1.2)
        q.box(mix(ramp[3], ramp[2], .5), a + 5, 24, b - 5, wall - 10, 6.8, 2, .8)
    q.box(INK, -20, 12, 147, 16, 5, 8, 0)
    q.box(IRON[3], -20, 0, 147, 11, 12, 16, 2)
    if not gear:
        q.part = "window"
        left, right, spring, foot = 30, 97, 66, 132
        half = (right - left) // 2
        q.poly(INK, q.arch(left, spring - half, right, foot, 4), 2, 4, .8)
        q.poly("pane", q.arch(left, spring - half, right, foot), 2.6, 2, 0)
        for n in (1, 2, 3):
            q.box(INK, left + n * 17 - 1, spring - half + (2 if n == 2 else 6), left + n * 17, foot, 4, 2, .4)
        for y in (spring - 2, spring + 22, spring + 46):
            q.box(INK, left, y, right, y + 1, 4, 2, .4)
        q.box(IRON[3], left - 8, foot + 5, right + 8, foot + 11, 8, 11, 1.5)
    else:
        q.part = "gear"
        cx, cy = 64, 84
        rim = []
        for step in range(48):
            turn, reach = math.tau * (step - .5) / 48, 51 if step % 4 < 2 else 41
            rim.append((cx + reach * math.cos(turn), cy + reach * math.sin(turn)))
        q.poly(q.brass(BRASS[1]), rim, 12, 7, 1.4)
        q.ring(BRASS[1], cx, cy, 36, 2.6, 12, True)
        for dx, dy in ((0, -23), (22, -7), (14, 19), (-14, 19), (-22, -7)):
            q.disc(mix(BRASS[0], INK, .45), cx + dx, cy + dy, 7.4, 12.4, 1, 0)
            q.ring(BRASS[1], cx + dx, cy + dy, 8, 1.1, 12.4, True)
        q.disc(BRASS[1], cx, cy, 10, 17, 6, 1.6, True)
        q.disc(INK, cx, cy, 4, 17.6, 2, .4)
    q.part = "girder"
    q.box(mix(IRON[0], INK, .4), -20, wall, 147, h + 4, 2, 4, 0)
    for x in range(-32, 160, 32):
        q.line(IRON[2], (x, wall + 7), (x + 15.5, h - 8), 1.9, 6)
        q.line(IRON[2], (x + 16.5, h - 8), (x + 32, wall + 7), 1.9, 6)
    q.box(IRON[3], -20, wall, 147, wall + 5, 10, 10, 1.3)
    q.box(IRON[2], -20, h - 7, 147, h - 1, 10, 10, 1.3)
    for x in range(-8, 144, 16):
        q.ball(IRON[4], x + 1, h - 4, 1.4, 10)


def stack(q):
    ramp, w, h = WALLS[3], q.w, q.h
    mid = w / 2
    q.part = "brick"
    for n in range(26):                                                      # tapering, course by course
        y0, y1 = 24 + n * 9, 33 + n * 9
        half = 44 + 14 * (y0 + 4) / h
        across = 7 if n % 2 else 6
        wide = 2 * half / across
        for t in range(3):
            q.batch((ramp[2], mix(ramp[2], ramp[3], .6), mix(ramp[2], ramp[1], .45))[t],
                    [(mid - half + i * wide + .4, mid - half + (i + 1) * wide - .4, y0 + .4, y1 - .4) for i in range(across) if (i * 5 + n * 7) % 11 % 3 == t], 0, 20)
        q.box(ramp[1], mid - half + 1, y0, mid + half - 2, y1 - 1, -1.2, 18, 0)
    q.part = "band"
    for y in (66, 150, 234):
        half = 47 + 14 * y / h
        q.box(IRON[2], mid - half, y, mid + half - 1, y + 9, 5, 28, 1.6)
        for s in (-1, 0, 1):
            q.ball(IRON[4], mid + s * (half - 9), y + 5, 1.9, 5)
    q.part = "crown"
    q.box(mix(INK, "#000000", .3), mid - 45, 1, mid + 44, 14, -8, 14, 1)
    q.box(ramp[3], mid - 55, 9, mid + 54, 37, 9, 34, 2.6)
    q.box(ramp[2], mid - 50, 16, mid + 49, 30, 10, 4, 1.6)
    q.part = "foot"
    q.box(ramp[3], 5, h - 35, w - 6, h - 1, 9, 34, 2.4)
    q.box(ramp[2], 12, h - 27, w - 13, h - 8, 10, 4, 1.6)


REGIONS = {
    **{f"bay_{n}": (n * 128, 0, 128, 192, on(bay, kind=n)) for n in range(4)},
    "front": (0, 192, 128, 190, on(front, gear=False)), "front_gear": (128, 192, 128, 190, on(front, gear=True)),
    "stack": (512, 0, 148, 280, stack),
}
