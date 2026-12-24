"""city_civic.png in 3D: the observatory and belfry in three looks each, the tram and its line, on
the pixels of generate_city_places.py's CIVIC."""
import functools
import math

from sheet_kit import ASHLAR, BONE, BRASS, CLOTH, EARTH, GRASS, INK, IRON, LEAD, OXBLOOD, STONE, WOOD, chance, mix

SHEET = "city_civic"
on = functools.partial


def hoarding(q, seed):
    q.part = "hoarding"
    foot, gate = q.h - 1, q.w // 2 - 24
    for a, b in ((4, gate - 1), (gate + 49, q.w - 5)):
        tones = (WOOD[1], mix(WOOD[1], WOOD[0], .5), mix(WOOD[1], WOOD[2], .4))
        for t, tone in enumerate(tones):
            q.batch(tone, [(x + .5, min(x + 12, b + 1) - .5, foot - 45 - 2 * chance(seed, x), foot - 1) for x in range(a, b - 3, 12) if int(3 * chance(seed, x, 1)) == t], 0, 3)
        for y in (foot - 38, foot - 14):
            q.box(WOOD[2], a, y, b, y + 4, 2.6, 3, .8)
    q.box(mix(EARTH[1], INK, .3), gate, foot - 46, gate + 48, foot - 2, -40, 2, 0)
    for x in (gate - 3, gate + 47):
        q.box(WOOD[2], x, foot - 50, x + 4, foot - 1, 5, 6, 1)


def blocks(q, x, foot, rows, seed):
    q.part = "blocks"
    q.shade(x + rows * 15 + 6, foot, rows * 17, 5, mix(EARTH[2], INK, .55))
    for row in range(rows):
        for n in range(rows - row):
            x0, y1 = x + n * 30 + row * 15, foot - row * 18
            q.box(mix(ASHLAR[1], ASHLAR[2], .3 + .7 * chance(seed, row, n)), x0, y1 - 17, x0 + 28, y1, -20 + 2 * chance(seed, n, row, 1), 22, 2)


def timber(q, x, foot, length):
    q.part = "timber"
    q.shade(x + length / 2 + 8, foot, length * .56, 4, mix(EARTH[2], INK, .55))
    for n in range(3):
        y, a = foot - n * 9 - 4, x + n * 6
        q.k.tube(q.name(), q.mat(WOOD[2] if n % 2 else mix(WOOD[1], WOOD[2], .4)), q.at(a + length / 2, y, -20), 4.4, length, q.root, bevel=.6, turn=(0, 90, 0))
        q.disc(WOOD[3], a + length - 4, y, 4, -14, 2, .5)
        q.ring(WOOD[1], a + length - 4, y, 2, .5, -13.6)


def observatory_site(q):
    q.lot(False, 70)
    cx, foot = q.w // 2, q.h - 1
    q.part = "footing"
    g = q.turned(cx, foot - 141, -200, math.degrees(math.asin(47 / 120)))
    k = q.k
    k.ring(q.name(), q.mat(mix(EARTH[1], INK, .3)), (0, 0, -1), 120, 5, g)
    for i in range(40):                                                      # one course laid round the back, the rest only marked out
        a = math.radians(9 * i)
        back = math.cos(a) < .12
        o = k.box(q.name(), q.mat(mix(ASHLAR[2], ASHLAR[3], chance(70, i))), (120 * math.sin(a), 120 * math.cos(a), 6 if back else .6), (17.6, 9 if back else 3, 13 if back else 1.4), g, 1.4 if back else .3)
        o.rotation_euler[2] = a
    blocks(q, 34, foot - 60, 3, 71)
    timber(q, 250, foot - 66, 96)
    q.part = "string"
    k.tube(q.name(), q.mat(WOOD[2]), q.at(cx, foot - 201, -200), 3, 122, q.root, top=2.2)
    k.ball(q.name(), q.brass(), q.at(cx, foot - 262, -200), 4, q.root)
    for s in (-1, 1):
        q.line(CLOTH[2], (cx, foot - 258), (cx + s * 110, foot - 140), .7, -190)
    hoarding(q, 73)


def observatory(q, fitted):
    q.lot(True, 74)
    cx, foot = q.w // 2, q.h - 1
    q.part = "tree"
    for x, low, size, seed in ((44, foot - 120, 46, 75), (340, foot - 140, 50, 76)):
        q.tree(x, low, size, seed, -260)
    base = foot - 14
    top, rise = base - 150, 118
    q.part = "drum"
    q.shade(cx + 10, base - 2, 136, 9, mix(GRASS[0], INK, .5))
    q.wall(cx - 120, top, cx + 120, base, STONE, 10, seed=77)
    q.box(IRON[3], cx - 126, top - 8, cx + 126, top, 9, 14, 2)
    q.box(IRON[2], cx - 126, base - 6, cx + 126, base, 6, 10, 1.4)
    for x in (cx - 120, cx + 108):
        for i, y in enumerate(range(base - 7, top + 12, -20)):
            q.box(STONE[3], x - i % 2, y - 19, x + 12 + i % 2, y, 2.6, 5, 1.4)
    q.door(cx - 22, base - 2, 44, 92, WOOD)
    for x in (cx - 96, cx + 58):
        q.glass(x, top + 36, x + 38, top + 86, bars=(x + 19,), arched=True)
        q.sill(x - 5, top + 89, x + 43, top + 93)
    q.part = "dome"
    k, mid = q.k, cx + .5
    shell = k.dome(q.name(), q.mat(mix(LEAD[2], LEAD[3], .3), .5, .3), q.at(mid, top - 4, 0), rise - 1, q.root)
    shell.visible_shadow = False                                             # it would black out the drum, which is flat
    for i in range(9):
        a = math.radians(-80 + 20 * i)
        if i == 4:
            continue
        arc = [(mid - q.w / 2 + rise * math.cos(b) * math.sin(a), rise * math.cos(b) * math.cos(a), q.h - top + 4 + rise * math.sin(b)) for b in (math.radians(6 * n) for n in range(15))]
        k.pipe(q.name(), q.brass(BRASS[1]), arc, 1.4, q.root)
    k.ring(q.name(), q.mat(IRON[2], .5, .3), q.at(mid, top - 5, 0), rise + 1, 2.4, q.root)
    slit = 16
    q.part = "shutter"
    for s in (-1, 1):
        q.dome_patch(IRON[3], mid, top - 4, rise, s * slit - 1.8, s * slit + 1.8, 0, rise - 11, 2.6)
    if fitted:
        q.dome_patch(mix(INK, "#000000", .3), mid, top - 4, rise, -slit + 1.8, slit - 1.8, 0, rise - 11, .6)
        q.dome_patch("pane", mid, top - 4, rise, -slit + 4, slit - 4, 2, rise - 40, 1.6)
        q.part = "great_lens"
        a, b = q.at(cx - 2, top - 34, rise + 14), q.at(cx + 47, top - rise - 24, rise + 34)
        k.rod(q.name(), q.brass(), a, b, 5.4, q.root, 7.4)
        for t in (.12, .45, .8):
            p = tuple(u + (v - u) * t for u, v in zip(a, b))
            p2 = tuple(u + (v - u) * (t + .05) for u, v in zip(a, b))
            k.rod(q.name(), q.brass(BRASS[1]), p, p2, 7.4 + t, q.root)
        k.ball(q.name(), q.brass(BRASS[3]), b, 10.4, q.root)
        k.ball(q.name(), q.mat("#7fb8b4", .1, .1), (b[0] + 1, b[1] + 5, b[2] + 2), 7.6, q.root)
    else:
        for n in range(6):
            q.dome_patch(LEAD[1] if n % 2 else mix(LEAD[1], LEAD[2], .5), mid, top - 4, rise, -slit + 1.8, slit - 1.8, n * 17.6 + .6, n * 17.6 + 17, .8)
    q.box(q.brass(), cx - 4, top - rise - 10, cx + 4, top - rise + 6, 4, 8, 1.6)


def belfry_site(q):
    q.lot(False, 80)
    cx, foot = q.w // 2, q.h - 1
    blocks(q, 18, foot - 60, 2, 81)
    timber(q, 150, foot - 62, 70)
    q.part = "footing"
    q.shade(cx + 6, foot - 95, 74, 6, mix(EARTH[2], INK, .55))
    q.wall(cx - 64, foot - 120, cx + 64, foot - 96, ASHLAR, 12, 26, f=-60, seed=82)
    q.box(ASHLAR[2], cx - 66, foot - 123, cx + 66, foot - 119, -52, 26, 1.2)
    q.part = "sheerlegs"
    for s in (-1, 1):
        q.line(WOOD[2], (cx + s * 70, foot - 98), (cx + s * 4, foot - 300), 4, -30)
        for t in (.3, .62):
            q.line(BONE[0], (cx + s * (70 - 66 * t) - 4.6, foot - 98 - 202 * t), (cx + s * (70 - 66 * t) + 4.6, foot - 99 - 202 * t), 1.4, -25)
    q.line(WOOD[1], (cx - 46, foot - 172), (cx + 46, foot - 172), 2.6, -32)
    q.box(IRON[3], cx - 9, foot - 306, cx + 9, foot - 292, -22, 14, 1.6)
    q.line(CLOTH[2], (cx, foot - 292), (cx, foot - 150), .9, -22)
    q.box(IRON[2], cx - 7, foot - 152, cx + 7, foot - 140, -18, 12, 1.6)
    q.ring(IRON[3], cx, foot - 136, 3.4, 1, -18)
    hoarding(q, 83)


def belfry(q, fitted):
    q.lot(True, 84)
    cx, foot = q.w // 2, q.h - 1
    base, stage = foot - 14, 160
    left, right = cx - 62, cx + 62
    q.part = "shaft"
    q.shade(cx + 8, base - 1, 74, 8, mix(GRASS[0], INK, .5))
    q.wall(left, stage, right, base, STONE, 10, seed=85)
    for x in (left, right - 12):
        for i, y in enumerate(range(base, stage + 14, -22)):
            q.box(STONE[3], x - i % 2, y - 21, x + 12 + i % 2, y, 3, 6, 1.4)
    for y in (stage + 34, base - 100):
        q.box(IRON[3], left - 4, y, right + 4, y + 7, 6, 9, 1.4)
    q.door(cx - 20, base - 2, 40, 86, WOOD)
    q.glass(cx - 12, stage + 50, cx + 12, stage + 100, arched=True)
    q.part = "belfry"
    arch0, arch1, sill = cx - 40, cx + 40, stage - 8
    head = sill - 100
    eave = head - 4
    inside = q.arch(arch0, head + 4, arch1, sill - 4)
    q.wall(left, eave, right, stage, STONE, 10, seed=86)
    q.poly(IRON[2], q.arch(arch0 - 4, head, arch1 + 4, sill - 3, 1), 4, 5, 1.2)
    q.poly("#1c1728", inside, 4.6, 1.4, 0)
    for x in (arch0 + 4, arch1 - 5):
        q.line("#312a42", (x, head + 44), (x, sill - 5), 1.6, 5)
    q.box(IRON[3], arch0 - 8, sill - 4, arch1 + 8, sill + 2, 11, 10, 1.4)
    q.box(IRON[3], left - 6, stage - 4, right + 6, stage + 4, 8, 12, 1.6)
    q.box(mix(WOOD[1], WOOD[2], .4), arch0, head + 40, arch1, head + 46, 9, 5, 1)
    if fitted:
        q.part = "great_bell"
        tall = sill - 10 - (head + 53)
        q.box(IRON[2], cx - 4, head + 45, cx + 4, head + 55, 12, 8, 1.4)
        q.k.lathe(q.name(), q.brass(), q.at(cx + .5, sill - 10, 14), [(31, 0), (31, 3), (27, 7), (22, tall * .4), (18, tall * .75), (13, tall * .95), (0, tall)], q.root, sides=56)
        for z, r in ((5, 28.6), (tall * .72, 18.6)):
            q.k.ring(q.name(), q.brass(BRASS[1]), q.at(cx + .5, sill - 10 - z, 14), r, 1, q.root)
        q.k.ball(q.name(), q.mat(IRON[2], .5, .3), q.at(cx + .5, sill - 9, 24), 4, q.root)
    q.part = "roof"
    q.box(IRON[3], left - 8, eave - 6, right + 8, eave, 12, 16, 1.8)
    rows, tip, half = 7, 15, 70
    for i in range(rows):
        a, b = i / rows, (i + 1) / rows
        o = q.k.tube(q.name(), q.mat(mix(LEAD[2], LEAD[3], .35)), q.at(cx + .5, tip + (eave - 6 - tip) * (a + b) / 2, -20), half * b * 1.4142 + .8, (eave - 6 - tip) / rows + .4, q.root, top=max(half * a * 1.4142, .4), sides=4)
        for v in o.data.vertices:                                            # a pyramid turned a little, to show its lit west face
            x, y = v.co.x, v.co.y
            v.co.x, v.co.y = (x - y) * .7071, (x + y) * .7071 * .45
    q.box(q.brass(), cx - 3, 1, cx + 3, 18, -16, 6, 1.4)
    q.ball(BRASS[2], cx + .5, 5, 4.4, -16)


def tram(q):
    foot, k = q.h - 1, q.k
    q.part = "saloon"
    q.box(OXBLOOD[2], 11, foot - 107, q.w - 12, foot - 22, 0, 40, 3)
    q.box(BONE[0], 7, foot - 115, q.w - 8, foot - 104, 5, 50, 3.6)
    q.box(BONE[1], 41, foot - 123, q.w - 42, foot - 114, -6, 26, 3)
    for n in range(5):
        x = 26 + n * 34
        q.glass(x, foot - 96, x + 24, foot - 66, bars=(x + 12,))
    q.box(q.brass(), 10, foot - 56, q.w - 11, foot - 52, 1.6, 3, .8)
    for n in range(5):
        q.box(mix(OXBLOOD[2], OXBLOOD[3], .4), 24 + n * 34, foot - 49, 52 + n * 34, foot - 37, 1, 2, 1)
    q.box(OXBLOOD[0], 11, foot - 34, q.w - 12, foot - 22, 2, 6, 1.4)
    q.part = "truck"
    q.box(IRON[1], 22, foot - 22, q.w - 23, foot - 12, -4, 20, 1.4)
    for x in (34, 70, q.w - 71, q.w - 35):
        q.disc(IRON[2], x + .5, foot - 10.5, 10.4, 2, 6, 1.2, True)
        q.disc(INK, x + .5, foot - 10.5, 7.4, 2.4, 2, .3)
        for n in range(3):
            a = n * math.pi / 3 + .3
            q.line(IRON[3], (x + .5 - 8 * math.cos(a), foot - 10.5 - 8 * math.sin(a)), (x + .5 + 8 * math.cos(a), foot - 10.5 + 8 * math.sin(a)), .9, 3)
        q.disc(IRON[4], x + .5, foot - 10.5, 3.6, 5, 4, .8, True)
    q.part = "lamp"
    for x in (4, q.w - 13):
        q.lamp(x + 2, foot - 46, x + 6, foot - 38, 2)


def rail(q):
    q.part = "sleeper"
    q.batch(WOOD[1], [(x, x + 8, 30, 50) for x in range(-30, q.w + 32, 16)], 0, 3, bevel=.9)
    q.part = "rail"
    for y in (33, 44):
        q.box(INK, -30, y + 1, q.w + 30, y + 3, 1.4, 2, 0)
        q.box(IRON[4], -30, y, q.w + 30, y + 2, 3, 3, .7)


def spur(q):
    q.part = "sleeper"
    q.batch(WOOD[1], [(0, q.w, y, y + 6) for y in range(-28, q.h + 32, 16)], 0, 3, bevel=.9)
    q.part = "rail"
    for x in (2, 60):
        q.box(INK, x + 1, -30, x + 3, q.h + 30, 1.4, 2, 0)
        q.box(IRON[4], x, -30, x + 2, q.h + 30, 3, 3, .7)


def buffer(q):
    foot = q.h - 1
    q.part = "buffer"
    q.poly(IRON[2], [(30, foot - 4), (61, foot - 4), (61, foot - 41)], -2, 8, 1)
    q.box(WOOD[2], 21, foot - 46, 46, foot - 30, 6, 16, 1.6)
    for x in (24, 42):
        q.box(IRON[3], x, foot - 46, x + 2, foot - 30, 6.8, 3, .5)
    for y in (foot - 41, foot - 33):
        q.k.tube(q.name(), q.brass(), q.at(14, y, 4), 2.8, 14, q.root, turn=(0, 90, 0))
        q.k.tube(q.name(), q.brass(BRASS[3]), q.at(7, y, 4), 3.7, 4.6, q.root, bevel=1, turn=(0, 90, 0))
    q.box(IRON[1], 14, foot - 6, 62, foot, 8, 18, 1.2)


def stop(q):
    foot, cx = q.h - 1, q.w / 2
    q.part = "stop"
    q.k.tube(q.name(), q.mat(IRON[2], .5, .3), q.at(cx, foot - 48, 0), 2.6, 96, q.root)
    q.k.tube(q.name(), q.mat(IRON[1]), q.at(cx, foot - 1.6, 0), 6.6, 5, q.root, top=5, bevel=1)
    q.disc(BRASS[2], cx, foot - 91, 13, 5, 4, 1, True)
    q.ring(BRASS[1], cx, foot - 91, 6.6, 1.4, 5.4, True)
    for n in range(3):
        a = n * math.pi / 3
        q.line(BRASS[1], (cx - 6 * math.cos(a), foot - 91 - 6 * math.sin(a)), (cx + 6 * math.cos(a), foot - 91 + 6 * math.sin(a)), .8, 5.4, True)
    q.disc(INK, cx, foot - 91, 2.2, 7, 2, .4)
    q.lamp(int(cx) - 4, foot - 122, int(cx) + 4, foot - 108, 3)


REGIONS = {
    "observatory_0": (0, 0, 384, 384, observatory_site), "observatory_1": (384, 0, 384, 384, on(observatory, fitted=False)),
    "observatory_2": (768, 0, 384, 384, on(observatory, fitted=True)),
    "belfry_0": (0, 384, 256, 384, belfry_site), "belfry_1": (256, 384, 256, 384, on(belfry, fitted=False)),
    "belfry_2": (512, 384, 256, 384, on(belfry, fitted=True)),
    "tram": (768, 384, 208, 128, tram), "rail": (976, 384, 64, 64, rail), "spur": (1040, 384, 64, 64, spur),
    "buffer": (976, 448, 64, 64, buffer), "stop": (1040, 448, 32, 128, stop),
}
COPY = 768
