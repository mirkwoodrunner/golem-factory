"""city_places.png in 3D: three shop fronts and four landmarks, on the pixels of generate_city_places.py."""
import math

from sheet_kit import (ASHLAR, BONE, BRASS, BRICK, CLAY, CLOTH, EARTH, INK, INK_SOFT, IRON, LEAD, OXBLOOD, PLASTER, SHINGLE, SLATE, TEAL, WOOD, mix)

SHEET = "city_places"
W, GABLE, FOOT, FASCIA = 320, 48, 319, 193


def shop_frame(q, ramp):
    q.part = "front"
    q.box(ramp[0], 0, FASCIA, W - 1, FOOT, 0, 6, 0)
    for x in (0, W - 14):
        q.box(ramp[2], x, GABLE + 8, x + 13, FOOT, 6, 8, 1.4)
        q.box(ramp[1], x + 4, GABLE + 14, x + 9, FASCIA - 6, 6.8, 2, .8)
        q.box(ramp[1], x, FOOT - 12, x + 13, FOOT, 8, 8, 1.2)
    q.box(ramp[1], 0, FASCIA, W - 1, FASCIA + 24, 5, 8, 1)
    q.box(ramp[3], 0, FASCIA, W - 1, FASCIA + 4, 9, 10, 1.2)
    q.box(ramp[0], 14, FASCIA + 8, W - 15, FASCIA + 21, 5.8, 2, .6)
    q.box(ramp[1], 14, FOOT - 14, W - 15, FOOT, 4, 6, .8)
    for x in range(22, W - 30, 32):
        q.box(ramp[0], x, FOOT - 10, x + 24, FOOT - 4, 4.9, 2, .8)


def flourish(q, colour):
    q.part = "sign"
    y = FASCIA + 14
    for s in (-1, 1):
        q.line(colour, (160 + s * 22, y), (160 + s * 66, y), 1.1, 6.6, True)
        q.ball(colour, 160 + s * 70, y, 2.6, 6.6)
    return y


def awning(q, x0, x1, top, drop, light, dark, stripe):
    q.part = "awning"
    q.box(INK, x0, top - 1, x1, top + 1, 6, 6, .5)
    for k, x in enumerate(range(x0, x1, stripe)):
        cloth, right = light if k % 2 else dark, min(x + stripe, x1 + 1)
        q.batch(cloth[1], [(x, right, top, top + drop)], 6, 1.6, 12, 0)
        r = (right - x) / 2
        q.poly(cloth[0], [(x + r + r * math.cos(math.radians(a)), top + drop - 1 + min(r, 7.5) * math.sin(math.radians(a))) for a in range(0, 181, 15)], 18.4, 1.4, 0)
    q.box(cloth[0], x0, top + drop - 1, x1, top + drop, 18.8, 1.4, .3)


def grocer(q):
    shop_frame(q, OXBLOOD)
    y = flourish(q, BRASS[2])
    q.ball(WOOD[3], 160, y, 6, 7, (2.1, .7, 1), False)
    for dx in (-6, 0, 6):
        q.line(BRASS[3], (160 + dx - 1, y + 2.4), (160 + dx + 2, y - 3), .8, 11)
    for x in (20, 206):
        q.part = "window"
        q.glass(x, FOOT - 84, x + 93, FOOT - 18, bars=(x + 30, x + 62))
        q.box(WOOD[2], x, FOOT - 42, x + 93, FOOT - 40, 3, 3, .5)
        for k in range(6):
            q.ball((WOOD[2], CLAY[1])[k % 2], x + 8.5 + k * 15, FOOT - 46.6, 4, 2, (1.45, .7, 1), False)
            q.box((BRASS[1], OXBLOOD[2], CLOTH[1])[k % 3], x + 4 + k * 15, FOOT - 28, x + 13 + k * 15, FOOT - 19, 3, 3, 1.2)
            q.box(BONE[0], x + 5 + k * 15, FOOT - 30, x + 12 + k * 15, FOOT - 29, 3, 3, .4)
    q.part = "door"
    q.door(136, FOOT, 48, 98, OXBLOOD, lit=True)
    awning(q, 12, W - 13, FASCIA + 24, 26, BONE, OXBLOOD[1:], 16)
    q.part = "gable"
    for step, half in enumerate((132, 92, 52)):
        top, inner = GABLE + 4 - (step + 1) * 16, (92, 52, 0)[step]
        q.wall(160 - half, top, 159 + half, (GABLE + 8 if step == 0 else top + 15), BRICK, 6, seed=step)
        for a, b in ((160 - half - 2, 160 - inner), (159 + inner, 159 + half + 2)):
            q.box(IRON[3], a, top - 1, b, top + 3, 4, 8, 1)
    q.glass(148, 15, 171, 46, bars=(159,), lit=False)


def clock_face(q, x, y, r, hands, f, rim=BRASS[2]):
    q.disc(rim, x, y, r, f, 3, .8, True)
    q.disc(BONE[2], x, y, r - 2, f + .6, 1.4, .2)
    for a, long, thick in hands:
        q.line(INK, (x, y), (x + long * math.sin(a), y - long * math.cos(a)), thick, f + 1.4)


def clockmaker(q):
    shop_frame(q, SLATE)
    y = flourish(q, BRASS[2])
    q.k.cog(q.name(), q.brass(), q.at(160, y, 6), 9, 3, q.root, hub=q.mat(INK))
    q.part = "window"
    q.glass(86, FOOT - 84, 303, FOOT - 18, bars=(139, 194, 249))
    for k in range(7):
        x, y, r = 102 + k * 30, FOOT - 38 - (k % 2) * 4, 9 + k % 3
        q.box(WOOD[1 + k % 2], x - r + 2, y, x + r - 2, FOOT - 19, 3, 3, 1)
        clock_face(q, x + .5, y + .5, r, ((k * 1.3 + 1.57, r - 4, .8), (0, r - 4, .6)), 5)
    q.part = "door"
    q.door(26, FOOT, 46, 98, (SLATE[0], TEAL[0], TEAL[1], TEAL[1]), lit=True)
    awning(q, 78, W - 13, FASCIA + 24, 26, IRON[2:], (TEAL[0], TEAL[0], TEAL[1]), 19)
    q.part = "gable"
    for r, tall, colour, f in ((81, 54, IRON[3], 2), (75, 49, PLASTER[2], 4)):
        q.poly(colour, [(160 + r * math.cos(math.radians(a)), 54 - tall * math.sin(math.radians(a))) for a in range(0, 181, 6)], f, 6, .9)
    q.box(PLASTER[2], 40, GABLE - 2, 279, GABLE + 8, 4, 8, .8)
    q.box(IRON[3], 36, GABLE - 6, 283, GABLE, 8, 12, 1.4)
    clock_face(q, 160, 30, 21.5, ((0, 12, 1.1), (2.0, 9, 1.1)), 9)
    for hour in range(12):
        q.disc(INK, 160 + 15 * math.cos(hour * math.pi / 6), 30 + 15 * math.sin(hour * math.pi / 6), .9, 10, .8, 0)


def tavern(q):
    shop_frame(q, WOOD)
    y = flourish(q, BONE[0])
    q.k.tube(q.name(), q.brass(BRASS[1]), q.at(160, y + .5, 8), 5.6, 12, q.root, bevel=.6)
    q.k.lump(q.name(), q.mat(BONE[2]), q.at(160, y - 6, 8), 6, q.root, 3, (1.1, 1, .5))
    q.ring(BRASS[1], 167, y, 3.6, 1, 8, True)
    for x in (22, 196):
        q.part = "bow_window"
        q.box(WOOD[3], x - 6, FOOT - 92, x + 107, FOOT - 16, 3, 6, 1.2)
        q.glass(x, FOOT - 84, x + 101, FOOT - 22, bars=range(x + 16, x + 100, 17), rails=(FOOT - 64, FOOT - 43), f=3)
        q.box(WOOD[2], x - 8, FOOT - 20, x + 109, FOOT - 15, 9, 9, 1.2)
    for k, (x, colour) in enumerate(((30, TEAL[1]), (47, OXBLOOD[2]), (64, CLOTH[2]), (98, BRASS[1]), (204, CLOTH[1]), (238, TEAL[1]), (272, OXBLOOD[2]))):
        top = FOOT - 35 - k % 2 * 3
        glass = q.mat(colour, .2, .1)
        q.k.tube(q.name(), glass, q.at(x + 3.5, (top + FOOT - 22) / 2, 8), 3.4, FOOT - 22 - top, q.root, bevel=.9)
        q.k.tube(q.name(), glass, q.at(x + 3.5, top - 2, 8), 1.3, 6, q.root, bevel=.3)
    q.part = "door"
    q.door(137, FOOT, 46, 98, (WOOD[0], CLOTH[0], CLOTH[1], CLOTH[1]), lit=True)
    for x0, x1 in ((12, 124), (195, W - 13)):
        awning(q, x0, x1, FASCIA + 24, 22, BRASS, CLOTH, 14)
    q.part = "lantern"
    for x in (122, 187):
        q.lamp(x + 2, FASCIA + 37, x + 9, FASCIA + 49, 16)
    q.part = "gable"
    q.poly(PLASTER[2], [(44, GABLE + 8), (159.5, 5), (275, GABLE + 8)], 0, 5)
    for x in (96, 126, 190, 220):
        q.box(WOOD[0], x, GABLE + 10 - (115 - abs(x + 2 - 159)) * 52 // 115, x + 4, GABLE + 6, 1.6, 3, .6)
    for s in (-1, 1):
        q.line(WOOD[2], (159.5 + s * 119, GABLE + 7), (159.5, 5.4), 3.6, 2)
    q.box(WOOD[2], 38, GABLE + 4, 281, GABLE + 10, 6, 8, 1.2)
    q.k.barrel(q.name(), q.at(160, 51, 4), 13, 28, q.root)


# --- landmarks ---------------------------------------------------------------------------------

def gasholder(q, cx, foot, half, tall, full):
    """The bell in its frame of columns, leaned so its crown shows as today's does."""
    flat = half / 4
    lean = math.degrees(math.asin(.25))
    g, stretch = q.turned(cx, foot - flat, -half - 20, lean), 1 / math.cos(math.radians(lean))
    k, tall = q.k, tall * stretch
    q.shade(cx + 16, foot - flat + 6, half * 1.06, flat * 1.1, mix(EARTH[2], INK, .6))
    k.tube(q.name(), q.mat(BRICK[1]), (0, 0, -1), half - 3, 7, g, bevel=1.4, sides=72)
    k.tube(q.name(), q.mat(INK), (0, 0, 2), half - 8, 3, g, sides=72)
    bell, top = half - 14, full * tall
    iron = q.mat(mix(LEAD[2], LEAD[3], .35), .5, .25)
    k.tube(q.name(), iron, (0, 0, top / 2), bell, top, g, bevel=2, sides=72)
    k.lathe(q.name(), iron, (0, 0, top - .6), [(bell - 1, 0), (bell * .6, 3.4), (bell * .2, 5.4), (0, 5.8)], g, sides=72)
    seam = q.mat(LEAD[1], .6, .2)
    for i in range(1, int(top // 28) + 1):
        if top - i * 28 > 6:
            k.ring(q.name(), seam, (0, 0, top - i * 28), bell, .9, g)
    for i in range(24):
        a = math.radians(15 * i + 7)
        x, f = bell * math.sin(a), bell * math.cos(a)
        if f > -10:
            k.rod(q.name(), seam, (x, f, 2), (x, f, top - 1), .8, g)
        k.rod(q.name(), seam, (x * .97, f * .97, top + .4), (x * .1, f * .1, top + 5.4), .6, g)
    k.tube(q.name(), q.mat(IRON[3]), (0, 0, top + 6), 8, 4, g, bevel=1)
    for i in range(8):
        a = math.radians(45 * i + 30 - 30)
        a = math.radians((90, 30, -30, -90, 136, 165, -165, -136)[i])
        x, f, near = half * math.sin(a), half * math.cos(a), i < 4
        k.tube(q.name(), q.mat(mix(IRON[1], IRON[2], .5) if near else IRON[0], .6, .2), (x, f, tall / 2), 4.6 if near else 3, tall, g)
        if near:
            k.box(q.name(), q.mat(IRON[3]), (x, f, tall + 3), (15, 13, 10), g, 1.4)
            k.box(q.name(), q.mat(IRON[2]), (x, f, 1), (15, 13, 9), g, 1.4)
    for z in (tall, tall / 2):
        k.ring(q.name(), q.mat(IRON[2], .5, .3), (0, 0, z), half, 2.4, g)


def gasworks(q):
    q.lot(False, 40)
    foot = q.h - 1
    q.part = "holder_low"
    gasholder(q, 486, foot - 128, 130, 214, .40)
    q.part = "holder"
    gasholder(q, 170, foot - 34, 150, 300, .72)
    x0, x1, top = 386, 616, foot - 128
    q.part = "main"
    q.k.tube(q.name(), q.mat(IRON[2], .5, .3), q.at(x0 / 2, foot - 17, 6), 7, x0 + 8, q.root, turn=(0, 90, 0))
    for x in range(40, x0 - 10, 64):
        q.k.tube(q.name(), q.mat(IRON[3], .5, .3), q.at(x + 4.5, foot - 17, 6), 10.6, 9, q.root, bevel=1.2, turn=(0, 90, 0))
    q.part = "valve_house"
    q.wall(x0, top, x1, foot, BRICK, 6, f=30, seed=41)
    q.wall(x0 + 178, top - 92, x0 + 206, top - 20, BRICK, 6, f=26, seed=42)
    q.box(IRON[3], x0 + 173, top - 98, x0 + 211, top - 88, 30, 10, 1.2)
    q.slates(x0 - 8, top - 48, x1 + 8, top + 7, SHINGLE, 34, seed=43)
    q.box(SHINGLE[3], x0 - 8, top - 52, x1 + 8, top - 45, 38, 8, 1.4)
    q.box(INK, x0 - 8, top + 6, x1 + 8, top + 9, 37, 8, .6)
    q.door(x0 + 94, foot, 44, 98, WOOD, f=30)
    for x in (x0 + 22, x0 + 166):
        q.glass(x, foot - 98, x + 43, foot - 36, bars=(x + 21,), rails=(foot - 62,), arched=True, f=30)
        q.sill(x - 5, foot - 33, x + 48, foot - 29, 30)
    q.disc(BRASS[1], x0 + 116.5, top - 20.5, 15.5, 41, 4, 1.2, True)
    q.poly("hot", [(x0 + 116.5, top - 33), (x0 + 124, top - 18), (x0 + 116.5, top - 9), (x0 + 109, top - 18)], 42, 1.4, 0)


def church(q):
    q.lot(True, 50)
    foot = q.h - 1
    q.part = "tree"
    for x, low, size, seed in ((372, 130, 58, 4), (292, 168, 70, 3), (410, 226, 72, 2), (230, 236, 60, 6), (330, 250, 64, 7)):
        q.tree(x, low, size, seed, -140 + low // 3)
    x0, x1, base = 150, 430, foot - 14
    wall = base - 150
    q.part = "nave"
    q.wall(x0, wall, x1, base, ASHLAR, 10, seed=51)
    q.slates(x0, wall - 128, x1 + 6, wall - 89, LEAD, 0, seed=52)
    q.slates(x0, wall - 88, x1 + 6, wall + 7, LEAD, 6, shaded=True, seed=53)
    q.box(LEAD[3], x0, wall - 94, x1 + 6, wall - 88, 10, 8, 1.4)
    q.box(INK, x0, wall + 6, x1 + 6, wall + 9, 9, 8, .6)
    for x in (x0 + 30, x0 + 108, x0 + 186, x1 - 16):
        q.box(ASHLAR[3], x - 7, wall + 34, x + 7, base, 9, 12, 1.2)
        q.poly(IRON[3], [(x - 8.5, wall + 36), (x + .5, wall + 20), (x + 9.5, wall + 36)], 10, 12, .8)
    for x in (x0 + 49, x0 + 127, x0 + 205):
        q.glass(x, wall + 30, x + 39, base - 34, arched=True)
        for k, colour in enumerate((TEAL[1], OXBLOOD[2], BRASS[2], CLOTH[2], OXBLOOD[2], TEAL[1])):
            q.box(colour, x + 5 + k % 2 * 21, wall + 54 + k // 2 * 20, x + 13 + k % 2 * 21, wall + 64 + k // 2 * 20, 2, 1, .4)
        q.box(INK, x + 19, wall + 31, x + 20, base - 34, 2.2, 1.6, .3)
        for y in (wall + 49, wall + 69, wall + 89):
            q.box(INK, x, y, x + 39, y + 1, 2.2, 1.6, .3)
        q.sill(x - 5, base - 31, x + 44, base - 27)
    left, right, crown = 34, 162, base - 290
    middle, F = (left + right) / 2 + .5, 22
    q.part = "tower"
    q.wall(left, crown, right, base, ASHLAR, 10, f=F, seed=54)
    for x in (left, right - 13):
        for i, y in enumerate(range(base, crown + 18, -22)):
            q.box(ASHLAR[3], x - i % 2, y - 21, x + 13 + i % 2, y, F + 3, 6, 1.4)
    for y in (crown + 96, base - 124):
        q.box(IRON[3], left - 4, y, right + 4, y + 7, F + 6, 9, 1.4)
    for x in (left + 32, left + 72):
        q.glass(x, crown + 24, x + 25, crown + 86, arched=True, lit=False, f=F)
        q.batch(IRON[2], [(x + .5, x + 25.5, y, y + 3.4) for y in range(crown + 41, crown + 86, 8)], F + 1.4, 2, 2.4, .3)
    face = crown + 134.5
    q.disc(IRON[3], middle, face, 25, F + 4, 6, 1.6)
    q.disc(INK, middle, face, 21, F + 4.6, 2, .3)
    q.disc("pane", middle, face, 20, F + 5, 1, 0)
    for k, colour in enumerate((TEAL[1], OXBLOOD[2], BRASS[2], TEAL[1], OXBLOOD[2], BRASS[2])):
        a, b = (k + .5) * math.pi / 3, k * math.pi / 3
        q.disc(colour, middle + 12 * math.cos(a), face + 12 * math.sin(a), 3.6, F + 5.8, 1, .2)
        q.line(INK, (middle, face), (middle + 20 * math.cos(b), face + 20 * math.sin(b)), 1, F + 5.6)
    q.disc("hot", middle, face, 5, F + 7, 1.4, 0)
    q.part = "porch"
    q.box(ASHLAR[3], middle - 30, base - 108, middle + 29, base, F + 6, 8, 1.6)
    q.poly(INK, q.arch(middle - 26, base - 104, middle + 25, base), F + 6.8, 2, .3)
    q.poly(WOOD[1], q.arch(middle - 23, base - 101, middle + 22, base - 3), F + 7.8, 2, .5)
    q.box(INK, middle - 1, base - 100, middle, base - 3, F + 8.4, 1.2, .3)
    for y in (base - 70, base - 24):
        q.box(IRON[2], middle - 22, y, middle + 21, y + 3, F + 9.4, 2, .6)
    for s in (-1, 1):
        q.ball(BRASS[2], middle + s * 4, base - 46, 1.8, F + 9)
    q.part = "spire"
    tip, hem = 20, crown + 4
    k, half = q.k, (right - left + 14) / 2
    lead = [q.mat(mix(LEAD[2], LEAD[3], .4)), q.mat(LEAD[1])]
    rows = (hem - tip) // 8
    for i in range(rows):                                                    # an eight-sided spire, course over course
        a, b = i / rows, (i + 1) / rows
        o = k.tube(q.name(), lead[0], q.at(middle, tip + (hem - tip) * (a + b) / 2, F - 40), half * b * 1.03 + .6, (hem - tip) / rows + .4, q.root, top=max(half * a, .4), sides=8)
        o.scale[1] = .5
        o.data.transform(__import__("mathutils").Matrix.Rotation(math.radians(22.5), 4, "Z"))
    q.box(IRON[3], left - 8, hem, right + 8, hem + 8, F + 8, 14, 1.6)
    q.box(q.brass(), middle - 1.5, 1, middle + .5, tip + 14, F - 30, 2, .5)
    q.poly(q.brass(), [(middle - 18, 11.5), (middle - 4, 5), (middle - 4, 18)], F - 28, 2, .4)
    q.box(q.brass(), middle + 2, 10, middle + 17, 13, F - 28, 2, .5)
    q.part = "yard"
    q.box(IRON[1], middle - 26, base + 1, middle + 26, foot, F + 10, 12, .8)
    for i, (x, low) in enumerate(((196, foot - 1), (240, foot - 3), (286, foot - 1), (334, foot - 3), (384, foot - 1))):
        q.poly(IRON[2], q.arch(x, low - 24, x + 17, low) if i % 2 else [(x, low + 1), (x, low - 21), (x + 3, low - 24), (x + 15, low - 24), (x + 18, low - 21), (x + 18, low + 1)], 24, 5, 1)
        for j, wide in enumerate((9, 7)):
            q.box(IRON[0], x + 4, low - 16 + j * 5, x + 4 + wide, low - 16 + j * 5, 24.4, 1, 0)


def tram_nose(q, cx, foot):
    q.part = "tram"
    q.box(OXBLOOD[2], cx - 56, foot - 104, cx + 56, foot - 12, 0, 10, 3)
    q.box(BONE[0], cx - 60, foot - 110, cx + 60, foot - 101, 4, 14, 2.4)
    q.box(q.brass(), cx - 56, foot - 56, cx + 56, foot - 52, 1.6, 3, .7)
    for x in (cx - 50, cx - 15, cx + 20):
        q.glass(x, foot - 96, x + 30, foot - 64)
    q.box(OXBLOOD[0], cx - 55, foot - 24, cx + 55, foot - 12, 2.4, 4, 1)
    q.box(IRON[0], cx - 44, foot - 12, cx + 44, foot - 4, 0, 6, 1)
    q.disc(BRASS[2], cx + .5, foot - 36.5, 10, 4, 5, 1, True)
    q.disc("hot", cx + .5, foot - 36.5, 7.6, 4.6, 1.4, 0)


def tram_shed(q):
    foot, wide = q.h - 1, q.w - 1
    wall = foot - 168
    q.part = "roof"
    q.slates(0, 0, wide, 47, LEAD, 0, seed=61, spill=16)
    q.box(INK, -8, 48, wide + 8, 100, -1, 4, 0)
    for pane in range(14):
        x = 6 + pane * 45
        q.glass(x, 54, x + 40, 94, bars=(x + 20,), lit=pane in LIT, f=-1)
    q.slates(0, 101, wide, wall + 6, LEAD, 4, shaded=True, seed=62, spill=16)
    q.box(LEAD[3], -8, 0, wide + 8, 5, 5, 8, 1.4)
    q.box(LEAD[2], -8, 97, wide + 8, 101, 5, 6, 1)
    q.box(INK, -8, wall + 5, wide + 8, wall + 9, 9, 8, .7)
    q.part = "wall"
    blind = lambda x, y: any(abs(x - (124 + n * 196)) < 88 and y > foot - 150 for n in range(3))
    for a, b in ((0, 35), (212, 231), (408, 427), (604, wide)):
        q.wall(a, wall + 9, b, foot, BRICK, 7, f=0, seed=a)
    q.wall(0, wall + 9, wide, foot - 100, BRICK, 7, f=-.4, seed=63)
    for n in range(3):
        x0, head = 44 + n * 196, foot - 132
        x1 = x0 + 159
        middle = (x0 + x1 + 1) / 2
        curve = lambda grow, top: [(middle + (80 + grow) * math.cos(math.radians(a)), head + 30 - (top + grow) * math.sin(math.radians(a))) for a in range(0, 181, 9)] + [(x0 - grow, foot + 1), (x1 + 1 + grow, foot + 1)]
        q.part = f"arch_{n}"
        q.poly(IRON[2], curve(8, 42), 5, 6, 1.4)
        q.poly(mix(INK, "#000000", .3), curve(0, 42), 5.4, 2, 0)
        if n == 1:
            tram_nose_at(q, int(middle), foot - 4, 8)
        else:
            q.part = f"doors_{n}"
            for a, b in ((x0 + 4, int(middle) - 2), (int(middle) + 1, x1 - 4)):
                q.batch(CLOTH[0], [(x + .4, min(x + 13, b + 1) - .4, head + 34, foot - 2) for x in range(a, b, 13)], 8, 3)
            for x in (x0 + 18, int(middle) + 14):
                q.glass(x, head + 44, x + 48, head + 72, bars=(x + 16, x + 32), lit=n == 0, f=8)
            for y in (head + 84, foot - 18):
                q.box(CLOTH[1], x0 + 4, y, x1 - 4, y + 4, 10, 3, .8)
        for rail in (int(middle) - 30, int(middle) + 28):
            q.box(IRON[4], rail, foot - 3, rail + 3, foot, 14, 8, .6)
    q.part = "lamp"
    for x in (4, 213, 409, 619):
        q.lamp(x + 3, foot - 96, x + 13, foot - 78, 6)
    q.part = "gable"
    q.poly(BRICK[2], [(206, wall + 11), (320.5, wall - 60), (435, wall + 11)], 14, 8)
    for s in (-1, 1):
        q.line(IRON[3], (320.5 + s * 119, wall + 11), (320.5, wall - 61), 4.4, 15)
    q.ring(BRASS[1], 320.5, wall - 15.5, 23, 4.4, 16, True)
    for n in range(3):
        a = n * math.pi / 3
        q.line(BRASS[1], (320.5 - 21 * math.cos(a), wall - 15.5 - 21 * math.sin(a)), (320.5 + 21 * math.cos(a), wall - 15.5 + 21 * math.sin(a)), 1.8, 16, True)
    q.disc(BRASS[2], 320.5, wall - 15.5, 7, 20, 5, 1, True)


LIT = (1, 2, 4, 5, 8, 9)                                                     # as today's sheet; pack_sheets.py checks it


def tram_nose_at(q, cx, foot, f):
    old, root = q.root, q.k.empty("tram_root", (0, f, 0), q.root)
    q.root = root
    tram_nose(q, cx, foot)
    q.root = old


def water_tower(q):
    foot, cx = q.h - 1, q.w // 2
    q.lot(False, 60)
    low, half = 224, 104
    k = q.k
    q.part = "legs"
    q.shade(cx + 10, foot - 16, 112, 13, mix(EARTH[2], INK, .55))
    k.tube(q.name(), q.mat(IRON[1], .5, .3), q.at(cx + .5, (low + foot - 60) / 2, -60), 12, foot - 60 - low, q.root)
    for inset, tone, toe_y, f in ((46, IRON[0], foot - 34, -110), (0, IRON[2], foot - 5, -10)):
        for y0, y1 in ((low + 12, low + 92), (low + 92, toe_y - 16)):
            reach = [84 - inset + 28 * (y - low) / (toe_y - low) for y in (y0, y1)]
            for s in (-1, 1):
                q.line(tone, (cx - s * reach[0], y0), (cx + s * reach[1], y1), 1.8, f)
            q.line(tone, (cx - reach[1], y1), (cx + reach[1], y1), 2.6, f + 2)
        for s in (-1, 1):
            head, toe = cx + s * (84 - inset), cx + s * (112 - inset)
            q.poly(tone, [(head - 6, low - 6), (head + 7, low - 6), (toe + 7, toe_y), (toe - 7, toe_y)], f + 4, 9, 1.2)
            q.box(ASHLAR[2], toe - 12, toe_y - 5, toe + 12, toe_y + 4, f + 8, 16, 1.2)
    q.part = "tank"
    lean = math.degrees(math.asin(22 / 104))
    g, tall = q.turned(cx + .5, low, -60, lean), 128 / math.cos(math.radians(lean))
    for i in range(48):
        a = 7.5 * i
        k.lathe(q.name(), q.mat((WOOD[2], mix(WOOD[2], WOOD[3], .7), mix(WOOD[1], WOOD[2], .5))[int(97 * math.sin(i * 7.7)) % 3], .7), (0, 0, 0), [(half - 8, 0), (half, 0), (half, tall), (half - 8, tall)], g, (a + .3, a + 7.2), 48)
    k.tube(q.name(), q.mat(INK), (0, 0, 3), half - 5, 3, g, sides=48)
    for z in (18, 62, 106):
        k.ring(q.name(), q.mat(IRON[3], .5, .4), (0, 0, z / math.cos(math.radians(lean))), half + .6, 2, g)
    q.part = "cap"
    lead = q.mat(mix(LEAD[2], LEAD[3], .35))
    rows, over, high = 10, half + 11, 82 / math.cos(math.radians(lean))
    for i in range(rows):
        a, b = i / rows, (i + 1) / rows
        k.lathe(q.name(), lead, (0, 0, tall - 7), [(over * b + .8, high * (1 - b)), (over * b + .8, high * (1 - b) + 1.4), (over * a, high * (1 - a) + 1), (over * a, high * (1 - a) - 2)], g, sides=64)
    k.tube(q.name(), q.brass(BRASS[1]), (0, 0, tall + high - 2), 5, 16, g, bevel=1)
    q.part = "ladder"
    for x in (cx + 59, cx + 75):
        q.line(IRON[4], (x, low + 14), (x, foot - 6), 1.3, 8)
    for y in range(low + 20, foot - 8, 12):
        q.line(IRON[4], (cx + 59, y), (cx + 75, y), .9, 8)
    q.part = "pump_house"
    x0, x1 = cx - 72, cx + 44
    q.wall(x0, foot - 112, x1, foot, BRICK, 6, f=14, seed=64)
    q.slates(x0 - 6, foot - 144, x1 + 6, foot - 105, SLATE, 18, seed=65)
    q.box(SLATE[3], x0 - 6, foot - 148, x1 + 6, foot - 142, 21, 8, 1.3)
    q.box(INK, x0 - 6, foot - 106, x1 + 6, foot - 103, 21, 8, .6)
    q.door(x0 + 10, foot, 42, 94, WOOD, f=14)
    q.glass(x0 + 68, foot - 88, x0 + 101, foot - 40, bars=(x0 + 84,), rails=(foot - 66,), f=14)
    q.sill(x0 + 63, foot - 37, x0 + 106, foot - 33, 14)


REGIONS = {
    "shop_0": (0, 0, 320, 320, grocer), "shop_1": (320, 0, 320, 320, clockmaker), "shop_2": (640, 0, 320, 320, tavern),
    "gasworks": (0, 320, 640, 448, gasworks), "church": (640, 320, 448, 576, church),
    "tram_shed": (0, 896, 640, 320, tram_shed), "water_tower": (640, 896, 256, 448, water_tower),
}
COPY = 1344                                                                  # the lit glass alone, this far down
