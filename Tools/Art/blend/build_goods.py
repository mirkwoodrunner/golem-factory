"""The 24 goods in 3D, after today's 32 x 32 sprites: each keeps its shape and its colour, which is
how the player tells them apart on a belt. Built and rendered by thing_kit.py."""
import math

import build_brass_presser as kit


def tones(m):
    """The room's light is warm: steel, glass and coal are painted bluer here to come out as they are today."""
    for name, colour, dark, rough, shine in (("iron", "#a3b4d2", "#343c4e", .38, .4), ("steel", "#74839f", "#232a38", .42, .4), ("ice", "#8fd3f2", "#3f7fa0", .15, .1),
                                             ("dial", "#dcebff", "#8c9cb4", .5, 0), ("zinc", "#c9d9ee", "#55667a", .35, .3), ("coal", "#2c2d3c", "#0b0b12", .32, .1),
                                             ("coke", "#54566a", "#1f202c", .8, .1), ("violet", "#74608a", "#291f38", .4, .1)):
        m[name] = kit.metal("goods_" + name, colour, dark, rough, shine)


def aether(k, root):
    k.crystal("crystal", "aether", (0, 0, 0), 7, 31, root, (0, 2, 12))
    k.crystal("shard", "aether", (4.6, 4, 0), 3, 12, root, (0, 9, 30))
    k.crystal("shard_b", "aether", (-4.4, 4, 0), 2.6, 8, root, (0, -9, 5))


def aether_cell(k, root):
    k.tube("glass", "aether", (0, 0, 9.4), 5.4, 17, root)
    k.tube("foot", "brass", (0, 0, 1.2), 6.4, 2.6, root, bevel=.6)
    k.tube("cap", "brass", (0, 0, 20), 8.4, 5, root, bevel=1)
    k.tube("cap_ring", "copper", (0, 0, 17), 6.6, 1.6, root, bevel=.4)
    for i in range(4):
        a = math.radians(90 * i + 45)
        k.rod(f"cage_{i}", "brass", (6 * math.sin(a), 6 * math.cos(a), 1), (6 * math.sin(a), 6 * math.cos(a), 18), .6, root)
    k.box("shine", "dial", (-3, 4.6, 10), (.9, .6, 10), root, .3)


def aether_conduit(k, root):
    k.tube("glass", "aether", (0, 0, 9), 4.2, 30, root, turn=(0, 90, 0))
    for x in (-9, 9):
        k.tube(f"flange_{x}", "brass", (x, 0, 9), 8.4, 3.4, root, bevel=.8, turn=(0, 90, 0))
        k.tube(f"sleeve_{x}", "copper", (x * 1.3, 0, 9), 5.8, 4, root, bevel=.5, turn=(0, 90, 0))
    for i in range(4):
        a = math.radians(90 * i + 45)
        k.rod(f"stay_{i}", "brass", (-9, 6.4 * math.sin(a), 9 + 6.4 * math.cos(a)), (9, 6.4 * math.sin(a), 9 + 6.4 * math.cos(a)), .8, root)


def brass(k, root):
    for i, (x, f, z) in enumerate(((-8, 0, 0), (8, 0, 0), (0, 0, 9.4))):
        k.wedge(f"ingot_{i}", "brass", (x, f, z), (15, 18, 9), root, .66, 1)


def casing(k, root):
    k.lathe("can", "steel", (0, 0, 0), [(0, 0), (8, 0), (9, 1.4), (9, 21), (6.4, 21), (6.4, 3), (0, 3)], root)
    k.lathe("lip", "iron", (0, 0, 20), [(6.4, 0), (11, 0), (11.4, 1), (11, 2.6), (6.4, 2.6), (6.4, 0)], root)
    k.tube("well", "soot", (0, 0, 15), 6.6, .6, root)
    for z in (5, 12.6):
        k.ring(f"band_{z}", "iron", (0, 0, z), 9, .8, root)
    for i in range(8):
        a = math.radians(45 * i)
        k.ball(f"bolt_{i}", "brass", (9 * math.sin(a), 9 * math.cos(a), 22.8), .9, root)


def chronometer_core(k, root):
    k.tube("case", "brass", (0, 0, 14), 14, 5, root, bevel=1.2, turn=(90, 0, 0))
    k.ring("rim", "brass", (0, 2.6, 14), 12.4, 1.8, root, (90, 0, 0))
    k.tube("face", "dial", (0, 2.7, 14), 11.6, .8, root, turn=(90, 0, 0))
    for i in range(12):
        a = math.radians(30 * i)
        r = 1.1 if i % 3 == 0 else .6
        k.box(f"hour_{i}", "dark", (9.4 * math.sin(a), 3.4, 14 + 9.4 * math.cos(a)), (r, .5, 2.4), root, 0, (0, 30 * i, 0))
    k.rod("hand_long", "dark", (0, 3.9, 14), (0, 3.9, 22), .8, root)
    k.rod("hand_short", "dark", (0, 3.9, 14), (5.4, 3.9, 11), .8, root)
    k.ball("pin", "copper", (0, 4, 14), 1.4, root)


def coal(k, root):
    k.lump("a", "coal", (-6.4, 0, 6), 8, root, 3, (1, .9, .86), .2)
    k.lump("b", "coal", (6.8, 1, 5.6), 7.8, root, 5, (1, .9, .9), .2)
    k.lump("c", "coal", (-.4, -1, 15.4), 6.6, root, 8, (1, .9, .9), .2)


def coke(k, root):
    import random
    rnd = random.Random(2)
    for i, (x, r) in enumerate(((-5.6, 7.6), (6.8, 6.4))):
        k.lump(f"lump_{i}", "coke", (x, 0, r * .85), r, root, 14 + i, (1, .9, 1), .1)
        for j in range(9):                                                   # its pores
            a, b = rnd.uniform(-1.1, 1.1), rnd.uniform(-.4, 1)
            k.ball(f"pore_{i}_{j}", "soot", (x + r * .96 * math.sin(a) * math.cos(b), r * .88 * math.cos(a) * math.cos(b), r * .85 + r * .96 * math.sin(b)), rnd.uniform(.8, 1.4), root)


def copper_ingot(k, root):
    k.wedge("ingot", "copper", (0, 0, 0), (18, 20, 17), root, .62, 1.2)
    k.box("stamp", "deep", (0, 9.4, 8), (7, 1, 5), root, .4, (-20, 0, 0))


def copper_ore(k, root):
    k.lump("rock", "earth", (0, 0, 9), 11.6, root, 12, (1.14, .9, .92), .13)
    for i, (x, f, z, r) in enumerate(((-6, 7, 13, 4.2), (1, 6, 16.6, 4.4), (7.4, 6, 12, 3.8), (0, 9.4, 7.4, 3.4), (-7.6, 7, 6, 2.6), (5.6, 8, 5, 2.4))):
        k.lump(f"vein_{i}", "malachite", (x, f, z), r, root, 50 + i, (1.2, .8, .8), .2)


def copper_wire(k, root):
    for i, r in enumerate((3.6, 5.8, 8, 10)):
        k.ring(f"turn_{i}", "copper", (0, 1.4 - i * .3, 10.6), r, 1.25, root, (90, 0, 0))
    k.tube("spool", "deep", (0, -1, 10.6), 10.6, 3, root, turn=(90, 0, 0))
    k.tube("hole", "soot", (0, .8, 10.6), 2.5, 2, root, turn=(90, 0, 0))
    k.pipe("tail", "copper", [(6.6, 1, 18), (9, 1, 22.4), (12.4, 1, 20.6), (14.4, 1, 26)], 1.1, root)


def frame_section(k, root):
    g = k.empty("girder", (0, 0, 13), root)
    g.rotation_euler[1] = math.radians(-42)
    k.box("web", "steel", (0, 0, 0), (34, 1.6, 7), g, .3)
    for s in (1, -1):
        k.box(f"flange_{s}", "iron", (0, 0, s * 3.8), (34, 7, 1.6), g, .4)
    for i in range(5):
        k.tube(f"hole_{i}", "soot", (-12.4 + i * 6.2, .6, 0), 1.4, 1, g, turn=(90, 0, 0))


def gear(k, root):
    k.cog("gear", "brass", (0, 0, 13.4), 13.4, 5, root, teeth=8, hub="soot", bite=4.4)
    k.ring("gear_step", "brass", (0, 2.6, 13.4), 6.6, 1, root, (90, 0, 0))
    k.ring("gear_bore", "copper", (0, 2.8, 13.4), 4.4, .8, root, (90, 0, 0))


def glass(k, root):
    g = k.empty("pane", (0, 0, 11.4), root)
    g.rotation_euler = [math.radians(-8), math.radians(6), math.radians(-14)]
    k.box("sheet", "ice", (0, 0, 0), (17, 2.4, 21), g, .5)
    for i, (x, w) in enumerate(((-3, 3.4), (2, 1.2))):
        k.box(f"shine_{i}", "dial", (x, 1.3, 0), (w, .2, 19), g, 0, (0, 24, 0))


def great_cog(k, root):
    k.ring("rim", "brass", (0, 0, 15), 11, 2.4, root, (90, 0, 0))
    k.ring("rim_line", "copper", (0, 2.2, 15), 11, .7, root, (90, 0, 0))
    for i in range(10):
        a = math.radians(36 * i)
        k.box(f"tooth_{i}", "brass", (14 * math.sin(a), 0, 15 + 14 * math.cos(a)), (4, 4.4, 3.6), root, .6, (0, 36 * i, 0))
    for i in range(4):
        a = math.radians(90 * i)
        k.rod(f"spoke_{i}", "brass", (0, 0, 15), (11 * math.sin(a), 0, 15 + 11 * math.cos(a)), 1.5, root)
    k.tube("hub", "brass", (0, 0, 15), 4.4, 6, root, bevel=1, turn=(90, 0, 0))
    k.tube("hub_bore", "copper", (0, 3, 15), 2, .8, root, bevel=.2, turn=(90, 0, 0))


def iron_plate(k, root):
    g = k.empty("plate", (0, 0, 5), root)
    g.rotation_euler = [0, math.radians(-7), math.radians(-14)]
    k.box("sheet", "iron", (0, 0, 0), (27, 17, 2.6), g, .6)
    for sx in (1, -1):
        for sy in (1, -1):
            k.ball(f"rivet_{sx}_{sy}", "dark", (sx * 11, sy * 6, 1.4), 1.2, g)
    k.box("sheet_b", "steel", (1.4, 1, -3), (26, 16, 2.4), g, .6)


def lens(k, root):
    k.ring("rim", "brass", (0, 0, 11), 10.6, 1.9, root, (90, 0, 0))
    k.ball("glass", "ice", (0, 0, 11), 9.6, root, (1, .34, 1))
    k.ball("shine", "dial", (-3.6, 2.9, 14.6), 2, root, (1.3, .3, .8))


def mainspring(k, root):
    turns, n = 3.1, 84
    line = [(math.radians(360 * turns * i / n + 200), 2.4 + 9 * i / n) for i in range(n + 1)]
    k.tube("back", "deep", (0, -2.4, 12), 12, 1.6, root, bevel=.4, turn=(90, 0, 0))
    for i, ((a, r), (b, q)) in enumerate(zip(line, line[1:])):
        s = ((r * math.cos(a) + q * math.cos(b)) / 2, (r * math.sin(a) + q * math.sin(b)) / 2)
        long = math.hypot(r * math.cos(a) - q * math.cos(b), r * math.sin(a) - q * math.sin(b)) + .5
        k.box(f"coil_{i}", "brass", (s[0], 0, 12 + s[1]), (long, 5.4, 1.5), root, 0, (0, -math.degrees((a + b) / 2) - 90, 0))
    a = line[-1][0]
    k.box("tail", "brass", (11.4 * math.cos(a) - 5, 0, 12 + 11.4 * math.sin(a) + 1.6), (11, 5.4, 1.6), root, .3, (0, 18, 0))
    k.tube("arbor", "steel", (0, .6, 12), 2.2, 6.6, root, bevel=.4, turn=(90, 0, 0))


def mechanism(k, root):
    k.box("base", "steel", (0, 0, 3.6), (28, 14, 7.2), root, 1.2)
    k.cog("cog", "brass", (-5, 3, 14.4), 8.6, 3.6, root, teeth=8, bite=3)
    k.cog("cog_small", "copper", (5.6, 2, 10.6), 4.4, 3, root, teeth=7)
    k.rod("post", "iron", (9, 0, 6), (9, 0, 15), 1.5, root)
    k.rod("lever", "iron", (3.6, 0, 14), (12, 0, 20), 1.3, root)
    k.ball("knob", "copper", (12, 0, 21.4), 3.8, root)
    for s in (1, -1):
        k.ball(f"bolt_{s}", "brass", (s * 11, 7, 3.6), 1.2, root)


def regulator(k, root):
    k.box("base", "steel", (0, 0, 2.4), (13, 11, 4.8), root, 1)
    k.tube("column", "iron", (0, 0, 13), 2.2, 20, root)
    k.tube("cap", "brass", (0, 0, 24.4), 3.8, 4.2, root, bevel=.9)
    k.tube("slider", "brass", (0, 0, 8.6), 3, 2.4, root, bevel=.5)
    for s in (1, -1):
        k.rod(f"arm_{s}", "brass", (s * 1.6, 0, 20.6), (s * 9.6, 0, 11.6), 1.3, root)
        k.rod(f"stay_{s}", "brass", (s * 2, 0, 8.6), (s * 7, 0, 13.6), .9, root)
        k.ball(f"ball_{s}", "brass", (s * 10.6, 0, 10.4), 4.4, root)


def scrap(k, root):
    k.box("plate_a", "rust", (-3, 2, 7), (18, 3, 14), root, .6, (-10, 5, 8))
    k.box("plate_b", "darkrust", (6.4, -3, 14), (14, 3, 11), root, .6, (-8, -12, -10))
    k.box("fold", "rust", (-3, 5, 1.6), (18, 7, 2.6), root, .6, (0, 0, 8))
    for x in (-7, 1):
        for z in (5, 10):
            k.ball(f"rivet_{x}_{z}", "dark", (x, 4.4 - (z - 7) * .2, z), 1, root)
    k.cog("cog", "iron", (8, 6, 4.4), 5, 2.4, root, teeth=7, turn=(76, 0, -12))


def slag(k, root):
    k.lump("lump", "violet", (0, 0, 7.4), 10, root, 4, (1.24, .95, .86), .15)
    k.lump("lump_b", "violet", (7, 4, 4), 5, root, 9, (1.1, 1, .8), .15)
    k.lump("glint", "fire", (-3, 9, 5), 1.7, root, 12)


def zinc_ingot(k, root):
    k.wedge("ingot", "zinc", (0, 0, 0), (28, 17, 9), root, .5, 1.1)
    k.box("stamp", "steel", (0, 6.6, 4.4), (9, .8, 2.4), root, .3, (-22, 0, 0))


def zinc_ore(k, root):
    k.lump("rock", "earth", (0, 0, 3), 10, root, 15, (1.36, .9, .4), .14)
    for i, (x, f, r, h, t) in enumerate(((-6, 1, 3.8, 18, -6), (6.4, 2, 3.2, 12, 12), (0, 4, 2.4, 9, 2), (-11, 2, 2, 8, -22))):
        k.crystal(f"shard_{i}", "zinc", (x, f, 3), r, h, root, (0, t, i * 37))


PITCH = {"casing": 34, "coal": 14, "iron_plate": 38, "brass": 22, "copper_ingot": 20, "zinc_ingot": 26, "aether_cell": 8, "chronometer_core": 0, "gear": 0, "great_cog": 0, "lens": 4}
THINGS = {"item_" + f.__name__: (f, PITCH.get(f.__name__, 10), ("base",)) for f in (
    aether, aether_cell, aether_conduit, brass, casing, chronometer_core, coal, coke, copper_ingot, copper_ore, copper_wire, frame_section,
    gear, glass, great_cog, iron_plate, lens, mainspring, mechanism, regulator, scrap, slag, zinc_ingot, zinc_ore)}
