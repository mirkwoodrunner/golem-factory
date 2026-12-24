"""The floor, the street, the yard, the water and the side walls in 3D, seen from straight above.
Every tile repeats: what crosses a tile's edge is drawn again a tile away, and the boards and stones
on that edge are the same in every variant, so any two lie side by side. Kept dark and even, because
everything else in the game stands on it. Built and rendered by thing_kit.py."""
import functools
import random

on = functools.partial
ABOVE = {"centre": (0, 0), "above": True}


def boards(k, root, variant=0, knot=None):
    k.box("under", "gap", (0, 0, 0), (130, 130, 2), root)
    shared, own = random.Random(3), random.Random(40 + variant)
    for row in range(8):
        edge = shared.randrange(3)
        cuts = [own.randrange(-22, -4), own.randrange(6, 24)] if row % 2 else [own.randrange(-18, 19)]
        spans = [(cuts[-1] - 64, cuts[0], edge)] + [(a, b, own.randrange(3)) for a, b in zip(cuts, cuts[1:])] + [(cuts[-1], cuts[0] + 64, edge)]
        for up in (-64, 0, 64):
            f = -28 + row * 8 + up
            if abs(f) > 42:
                continue
            for i, (a, b, tone) in enumerate(spans):
                k.box(f"board_{row}_{up}_{i}", f"board{tone}", ((a + b) / 2, f, 2.2), (b - a - .8, 7.3, 3), root, .7)
    for i in range(9):                                                       # grain, kept off the edges
        row, w = own.randrange(8), own.uniform(8, 20)
        x = own.uniform(-29 + w / 2, 29 - w / 2)
        k.box(f"grain_{i}", "gap" if i % 3 else "worn", (x, -28 + row * 8 + own.uniform(-2, 2), 3.5), (w, .55, .6), root)
    if knot:
        k.tube("knot", "gap", (*knot, 3.5), 1.7, .7, root)
        k.ring("knot_ring", "gap", (*knot, 3.7), 2.8, .35, root)


def plate(k, root):
    k.box("under", "gap", (0, 0, 0), (130, 130, 2), root)
    k.box("rim", "plate_dark", (0, 0, 2), (63, 63, 3), root, 1)
    k.box("plate", "plate", (0, 0, 3.6), (54, 54, 2.4), root, 1.1)
    for i in range(5):
        for j in range(5):
            if (i + j) % 2 == 0 and (i, j) not in ((0, 0), (0, 4), (4, 0), (4, 4)):
                k.box(f"tread_{i}_{j}", "plate_worn", (-18 + i * 9, -18 + j * 9, 4.8), (5.6, 1.7, .9), root, .4, (0, 0, 45 if i % 2 else -45))
    for sx in (1, -1):
        for sy in (1, -1):
            k.ball(f"rivet_{sx}_{sy}", "plate_rivet", (sx * 22.4, sy * 22.4, 4.8), 1.8, root, (1, 1, .6))


def grate(k, root):
    k.box("under", "pit", (0, 0, -12), (130, 130, 2), root)
    for i in range(-3, 3):
        k.box(f"bar_{i}", "bar", (0, i * 16 + 8, 2), (130, 5, 5), root, .9)
        k.box(f"cross_{i}", "bar_dark", (i * 16 + 8, 0, 0), (3, 130, 4), root, .7)
        for j in range(-3, 3):
            k.ball(f"rivet_{i}_{j}", "bar_worn", (i * 16 + 8, j * 16 + 8, 4.5), .9, root, (1, 1, .5))


HEIGHTS = (9, 8, 7, 9, 8, 7, 8, 8)


def cobbles(k, root, variant=0):
    k.box("under", "mortar", (0, 0, 0), (130, 130, 2), root)
    shared, own = random.Random(8), random.Random(70 + variant)
    f = -32
    for row, h in enumerate(HEIGHTS):
        first, last, tone = shared.uniform(-27, -20), shared.uniform(20, 27), shared.randrange(3)
        cuts = [first]
        while last - cuts[-1] > 17:
            cuts.append(cuts[-1] + own.uniform(9.5, min(17, last - cuts[-1] - 8)))
        stones = [(a, b, own.randrange(3), own.uniform(-.7, .8)) for a, b in zip(cuts, cuts[1:] + [last])] + [(last, first + 64, tone, 0), (last - 64, first, tone, 0)]
        for up in (-64, 0, 64):
            if abs(f + h / 2 + up) > 42:
                continue
            for i, (a, b, t, z) in enumerate(stones):
                k.box(f"stone_{row}_{up}_{i}", f"cobble{t}", ((a + b) / 2, f + h / 2 + up, 1.6 + z), (b - a - .7, h - .6, 5), root, 1.5)
        f += h


def water(k, root):
    k.box("under", "sea", (0, 0, 0), (130, 130, 2), root)
    for i, (x, y, w) in enumerate(((-23, -22, 7), (21, -26, 7), (1, -14, 6), (-15, 6, 7), (11, 14, 7), (-7, 24, 6), (24, 2, 6))):
        k.rod(f"glint_{i}", "glint", (x - w / 2, y, 1.4), (x + w / 2, y, 1.4), .7, root)
    for i in range(8):
        k.box(f"swell_{i}", "sea_deep", (0, -28 + i * 8, 1), (130, .7, .3), root)


def yard(k, root):
    rnd = random.Random(5)
    k.box("under", "soil", (0, 0, 0), (130, 130, 2), root)
    for i in range(26):
        k.lump(f"clod_{i}", ("soil_dark", "soil_worn")[i % 2], (rnd.uniform(-28, 28), rnd.uniform(-28, 28), .8), rnd.uniform(.8, 2), root, 500 + i, (1.8, 1, .5))
    for i, (x, y) in enumerate(((-20, -20), (16, -20), (-24, 0), (2, 20))):
        for j in range(5):
            k.rod(f"tuft_{i}_{j}", "tuft", (x, y, 1), (x + (j - 2) * 1.7, y - 4 + abs(j - 2) * .9, 3), .5, root, .15)


def floor_edge(k, root):
    for i in range(-1, 5):
        k.box(f"end_{i}", f"board{i % 3}", (-24 + i * 16, -3.4, 0), (15.2, 15, 4), root, .7)
    k.box("under", "gap", (0, -4, -2), (130, 16, 2), root)
    k.box("lip", "worn", (0, -11.2, 2), (130, 1.8, 2), root, .5)


def street_edge(k, root):
    k.box("under", "mortar", (0, -4, -2), (130, 16, 2), root)
    for i in range(-1, 5):
        k.box(f"kerb_{i}", "kerb", (-24 + i * 16, -3, 0), (15.2, 14, 4), root, .9)
        k.box(f"kerb_{i}_top", "kerb_top", (-24 + i * 16, -10.7, 1), (15.4, 2.8, 4), root, .8)


def wall_side(k, root, s=1):
    k.box("under", "gap", (s * 1.5, 0, 0), (37, 130, 2), root)
    k.box("skirt", "side_dark", (s * -11.6, 0, 1.6), (9.4, 130, 3), root, .6)
    k.rod("rail", "side_rail", (s * -14, -65, 3), (s * -14, 65, 3), 1.1, root)
    for i in range(3):
        k.box(f"panel_{i}", "side_panel", (s * (-5 + i * 9), 0, 2.4), (8.4, 130, 3.4), root, .8)
    k.box("edge", "side_dark", (s * 18.4, 0, 1.6), (3.2, 130, 3), root, .6)


def tones(m):
    import build_brass_presser as kit
    for name, colour, dark, rough in (
            ("gap", "#231710", "#120b08", .9), ("board0", "#4f3828", "#241810", .85), ("board1", "#46311f", "#20150d", .85), ("board2", "#563e2c", "#281b12", .85), ("worn", "#694d37", "#33241a", .85),
            ("plate", "#4c3b17", "#20180a", .7), ("plate_dark", "#33270f", "#171107", .8), ("plate_worn", "#66501f", "#2a200c", .65), ("plate_rivet", "#8a6c38", "#3a2c14", .5),
            ("pit", "#120e0b", "#0a0706", .95), ("bar", "#6d5a48", "#2f261d", .7), ("bar_dark", "#54463a", "#241d17", .8), ("bar_worn", "#87715a", "#3b3026", .6),
            ("mortar", "#23232c", "#15151b", .95), ("cobble0", "#4a4d63", "#22232e", .85), ("cobble1", "#3f4156", "#1d1e28", .85), ("cobble2", "#54576d", "#272835", .85),
            ("kerb", "#4b4e63", "#21222d", .85), ("kerb_top", "#6c6f86", "#30313d", .8), ("sea", "#177c86", "#0f4c54", .55), ("sea_deep", "#136c76", "#0c4048", .55), ("glint", "#5fe6dd", "#2f98a0", .4),
            ("soil", "#48352b", "#261b15", .95), ("soil_dark", "#36271f", "#1d1410", .95), ("soil_worn", "#5a4537", "#2f231b", .95), ("tuft", "#4c6048", "#243022", .9),
            ("side_dark", "#271814", "#130b09", .85), ("side_panel", "#493128", "#22150f", .8), ("side_rail", "#66512f", "#2c2212", .6)):
        m[name] = kit.metal("ground_" + name, colour, dark, rough, 0)


THINGS = {
    "floor_tile": (on(boards, knot=(-7, 20)), 90, ("base",), ABOVE),
    "floor_tile_wood_b": (on(boards, variant=1), 90, ("base",), ABOVE),
    "floor_tile_wood_c": (on(boards, variant=2), 90, ("base",), ABOVE),
    "floor_tile_wood_d": (on(boards, variant=3, knot=(6, -4)), 90, ("base",), ABOVE),
    "floor_tile_accent": (plate, 90, ("base",), ABOVE),
    "floor_tile_grate": (grate, 90, ("base",), ABOVE),
    "street_cobble": (cobbles, 90, ("base",), ABOVE),
    "street_cobble_b": (on(cobbles, variant=1), 90, ("base",), ABOVE),
    "docks_water": (water, 90, ("base",), ABOVE),
    "city_yard": (yard, 90, ("base",), ABOVE),
    "floor_edge_sw": (floor_edge, 90, ("base",), ABOVE),
    "street_edge": (street_edge, 90, ("base",), ABOVE),
    "wall_side_e": (wall_side, 90, ("base",), ABOVE),
    "wall_side_w": (on(wall_side, s=-1), 90, ("base",), ABOVE),
}
