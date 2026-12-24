"""The market street's carts in 3D, after today's sprites. Built and rendered by thing_kit.py."""
import math
import random


def wheel(k, name, at, r, root):
    w = k.empty(name, at, root)
    k.ring(name + "_rim", "wood", (0, 0, 0), r - 1.6, 1.6, w, (90, 0, 0))
    k.ring(name + "_tyre", "steel", (0, 0, 0), r - .5, .9, w, (90, 0, 0))
    k.tube(name + "_hub", "brass", (0, 0, 0), 2.8, 4.6, w, bevel=.6, turn=(90, 0, 0))
    for i in range(8):
        a = math.radians(45 * i + 10)
        k.rod(f"{name}_spoke_{i}", "pine", (0, 0, 0), ((r - 2) * math.sin(a), 0, (r - 2) * math.cos(a)), .9, w)


def cart(k, root, cloth):
    for s in (1, -1):
        wheel(k, f"wheel_{s}", (s * 31, 17, 13), 13, root)
        wheel(k, f"wheel_back_{s}", (s * 31, -15, 13), 13, root)
    k.rod("axle", "steel", (-31, 15, 13), (31, 15, 13), 1.2, root)
    k.planks("bed", ("wood", "wood2"), (0, 0, 24.5), (84, 28, 15), 3, root)
    k.box("bed_under", "wood3", (0, 0, 16), (76, 24, 3), root, .6)
    k.box("counter", "pine", (0, 1, 36), (92, 34, 7), root, 1.4)
    k.box("counter_edge", "wood", (0, 18, 35), (92.6, 1.6, 3), root, .5)
    for s in (1, -1):
        for f in (13, -13):
            k.box(f"post_{s}_{f}", "wood2", (s * 38, f, 60), (4.4, 4.4, 44), root, .8)
        k.box(f"handle_{s}", "wood", (s * 38, 0, 77), (4.4, 30, 3), root, .6)
    n = 13
    for i in range(n):                                                       # the awning: striped, sloping to a scalloped edge
        mat, x, w = (cloth if i % 2 == 0 else "cloth_cream"), -45.4 + (i + .5) * 90.8 / n, 90.8 / n
        k.box(f"awning_{i}", mat, (x, 1, 91), (w + .1, 40, 1.8), root, .3, (12, 0, 0))
        k.box(f"valance_{i}", mat, (x, 20.4, 83.6), (w + .1, 1.6, 6), root, .3)
        k.tube(f"scallop_{i}", mat, (x, 20.4, 80.8), w / 2, 1.6, root, bevel=.2, turn=(90, 0, 0))
    k.rod("awning_rod", "wood", (-46, 20, 87), (46, 20, 87), 1.5, root)
    k.rod("ridge", "wood", (-46.4, -17.6, 95.4), (46.4, -17.6, 95.4), 1.7, root)


def heap(k, name, mats, x, f, z, wide, deep, n, r, root, seed):
    rnd = random.Random(seed)
    for i in range(n):
        u, v = rnd.uniform(-1, 1), rnd.uniform(-1, 1)
        k.lump(f"{name}_{i}", mats[i % len(mats)], (x + u * wide, f + v * deep, z + (1 - max(abs(u), abs(v))) * r * 1.5), r * rnd.uniform(.75, 1.15), root, seed * 50 + i)


def stall_scrap(k, root):
    cart(k, root, "cloth_red")
    T = 39.6
    k.box("trough", "wood3", (0, 3, T + 3), (72, 22, 6), root, .8)
    k.cog("cog", "iron", (3, 6, T + 17), 14, 3.4, root, teeth=10, turn=(82, 0, 10))
    heap(k, "rust", ("rust", "deep", "iron"), 0, 7, T + 5, 32, 6, 16, 5.4, root, 3)
    k.lump("lump", "rust", (-24, 6, T + 11), 9.6, root, 7, (1, .8, 1))
    k.pipe("pipe", "copper", [(24, 2, T + 4), (24, 2, T + 28), (33, 2, T + 28)], 2.6, root)
    k.box("plate", "iron", (18, 9, T + 10), (12, 1.6, 14), root, .4, (-14, 22, 0))
    k.cog("cog_small", "brass", (-11, 13, T + 7), 5.6, 2.2, root, turn=(70, 0, 0))
    k.box("chest", "deep", (0, 17, 9), (18, 12, 14), root, 1.2)
    k.box("chest_band", "steel", (0, 17, 10.4), (18.8, 12.8, 2.4), root, .4)
    k.cog("chest_badge", "brass", (0, 24, 9.6), 4, 1.2, root)


def stall_coal(k, root):
    cart(k, root, "cloth_coal")
    for i in range(3):
        x = -25 + i * 25
        k.barrel(f"barrel_{i}", (x, 5, 39.6), 11.6, 21, root, mats=("pine", "wood"), lid=None, staves=14)
        k.rock(f"heap_{i}", "coal", (x, 5, 59), 9.4, 10, root, 5 + i, rough=.3)
        heap(k, f"lumps_{i}", ("coal",), x, 5, 60, 6.6, 6, 9, 3, root, 11 + i)
    k.tube("tub", "steel", (0, 17, 8), 9.6, 13, root, top=11, bevel=.8)
    k.ring("tub_rim", "iron", (0, 17, 14.6), 11, .9, root)
    heap(k, "tub_coal", ("coal",), 0, 17, 14.6, 7, 6, 10, 3.2, root, 21)


def stall_copper_ore(k, root):
    cart(k, root, "cloth_green")
    k.planks("trough", ("wood2", "wood"), (0, 4, 46), (70, 24, 13), 2, root)
    rnd = random.Random(4)
    for i, (x, z, r) in enumerate(((-27, 55, 7), (-12, 58, 9), (4, 60, 10), (19, 57, 8.4), (29, 54, 6), (-20, 52, 5.6), (-3, 54, 6.4), (12, 53, 6))):
        k.lump(f"ore_{i}", "earth", (x, 5, z), r, root, 30 + i)
        for j in range(4):
            a, b = rnd.uniform(-1.2, 1.2), rnd.uniform(-.1, 1.1)
            k.lump(f"ore_{i}_vein_{j}", "malachite", (x + r * .72 * math.sin(a), 5 + r * .72 * math.cos(a) * math.cos(b), z + r * .66 * math.sin(b)), r * .42, root, 100 + i * 9 + j)
    k.pipe("bracket", "steel", [(38, 14, 66), (45, 18, 66), (45, 18, 63)], 1, root)
    k.lump("sample", "malachite", (45, 18, 60), 3.6, root, 66)
    k.barrel("tub", (0, 17, 1), 10, 14, root, mats=("pine", "wood"), lid=None, staves=12)
    heap(k, "tub_ore", ("malachite", "earth"), 0, 17, 14.6, 6, 5, 8, 3.4, root, 31)


def stall_zinc_ore(k, root):
    cart(k, root, "cloth_zinc")
    k.planks("step_low", ("wood2", "wood"), (-12, 9, 46), (46, 12, 13), 2, root)
    k.planks("step_high", ("wood2", "wood"), (0, -4, 53), (50, 12, 27), 4, root)
    rnd = random.Random(9)
    for row, (x0, n, f, z) in enumerate(((-30, 5, 9, 52), (-19, 5, -3, 66))):
        for i in range(n):
            x = x0 + i * 9
            k.lump(f"rock_{row}_{i}", "earth", (x, f, z + 1.4), 3.8, root, 70 + row * 9 + i, (1, 1, .7))
            for j in range(2):
                k.crystal(f"shard_{row}_{i}_{j}", "zinc", (x - 1.4 + j * 3, f + .6, z + 1.6), 1.5, rnd.uniform(6, 10), root, (rnd.uniform(-8, 8), rnd.uniform(-20, 20), i * 31))
    k.tube("scale_foot", "brass", (27, 12, 41.4), 5, 3.4, root, top=3.4, bevel=.6)
    k.rod("scale_post", "brass", (27, 12, 42), (27, 12, 60), 1.1, root)
    k.rod("scale_beam", "brass", (17, 12, 58.6), (37, 12, 60), 1, root)
    for x, z in ((17, 51), (37, 52.4)):
        k.tube(f"scale_pan_{x}", "copper", (x, 12, z), 2.6, 1.8, root, top=5, bevel=.3)
        for s in (1, -1):
            k.rod(f"scale_cord_{x}_{s}", "cream", (x, 12, z + 7.4), (x + s * 4.4, 12, z + .8), .35, root)
    k.crate("box", (0, 17, 1), (20, 13, 14), root, n=2)
    for i in range(3):
        k.crystal(f"box_shard_{i}", "zinc", (-5 + i * 5, 17, 13), 2, 8 + i % 2 * 3, root, (0, -12 + i * 12, i * 25))


def stall_aether(k, root):
    k.box("base", "wood2", (0, 0, 7), (80, 30, 14), root, 1.6)
    k.box("base_foot", "wood3", (0, 0, 2), (82, 32, 4), root, .8)
    k.box("base_trim", "brass", (0, 0, 14.4), (77, 28, 2), root, .6)
    for s in (1, -1):
        k.box(f"jamb_{s}", "wood", (s * 32, 0, 46), (9, 24, 62), root, 1.2)
        k.box(f"jamb_{s}_band", "brass", (s * 32, 0, 62), (10, 25, 2.4), root, .5)
        k.box(f"roof_{s}", "wood", (s * 19.4, 0, 86.4), (45, 31, 4), root, .9, (0, s * 27, 0))
        for i in range(4):
            k.box(f"roof_{s}_batten_{i}", "copper", (s * (5 + i * 10.4), 0, 95.6 - i * 5.3), (2, 32, 2), root, .5, (0, s * 27, 0))
        k.rod(f"arm_{s}", "steel", (s * 34, 6, 83), (s * 43, 6, 83), 1.1, root)
        k.rod(f"chain_{s}", "steel", (s * 42, 6, 83), (s * 42, 6, 76), .6, root)
        k.tube(f"lantern_{s}_cap", "brass", (s * 42, 6, 75.4), 3.6, 2.4, root, top=1.4, bevel=.4)
        k.ball(f"lantern_{s}", "aether", (s * 42, 6, 70), 4.6, root, (1, 1, 1.2))
        k.tube(f"lantern_{s}_foot", "brass", (s * 42, 6, 64.8), 2.4, 1.8, root, bevel=.4)
    k.box("gable", "wood2", (0, -2, 79), (58, 22, 12), root, .6)
    k.box("gable_top", "wood2", (0, -2, 87), (32, 22, 12), root, .6)
    k.cog("gable_cog", "brass", (0, 10, 84), 6, 2, root)
    k.box("lintel", "wood", (0, 1, 74), (72, 25, 5), root, .9)
    k.box("case_back", "teal_dark", (0, -9, 45), (56, 2, 56), root)
    k.box("case_floor", "wood3", (0, 0, 17), (56, 22, 3), root, .4)
    for x in (-12, 12):
        k.rod(f"case_bar_{x}", "brass", (x, 10, 18), (x, 10, 72), .8, root)
    k.lump("bed", "earth", (0, 1, 21), 9, root, 6, (1.5, 1, .55))
    k.crystal("crystal", "aether", (0, 1, 21), 8, 47, root, (0, 4, 10))
    for i, (x, h, t) in enumerate(((-13, 20, -14), (12, 24, 12), (-7, 15, -24), (19, 13, 22), (-19, 11, -20))):
        k.crystal(f"crystal_{i}", "aether", (x, 3, 20), 3.4, h, root, (4, t, i * 21))


def cart_spot(k, root):
    for f in (36, -36):
        ends = []
        for s in (1, -1):
            k.tube(f"post_{s}_{f}", "brass", (s * 36, f, 12), 2, 22, root, bevel=.3)
            k.tube(f"post_{s}_{f}_foot", "brass", (s * 36, f, 1.6), 5, 3, root, top=3, bevel=.6)
            k.ball(f"post_{s}_{f}_knob", "brass", (s * 36, f, 25), 3.6, root)
        for i in range(12):
            a, b = i / 12, (i + 1) / 12
            sag = lambda t: 20 - 7 * (1 - (2 * t - 1) ** 2)
            k.rod(f"rope_{f}_{i}", "cloth_red", (-36 + 72 * a, f, sag(a)), (-36 + 72 * b, f, sag(b)), 1.4, root)
    k.box("sign", "cream", (0, 37, 9), (20, 2.4, 15), root, .8, (-8, 0, 0))
    k.box("sign_frame", "wood", (0, 36, 9), (23, 2.4, 18), root, 1, (-8, 0, 0))
    k.ring("sign_wheel", "wood3", (0, 38.6, 9), 5, .7, root, (82, 0, 0))
    for i in range(4):
        a = math.radians(45 * i)
        k.rod(f"sign_spoke_{i}", "wood3", (5 * math.sin(a), 38.5, 9 + 5 * math.cos(a)), (-5 * math.sin(a), 38.7, 9 - 5 * math.cos(a)), .45, root)


def lantern(k, root, lit=True):
    k.box("foot", "brass", (0, 0, 1), (10, 10, 2), root, .5)
    k.tube("glass", "embers" if lit else "dim", (0, 0, 7.4), 3.4, 11, root)
    if lit:
        k.ball("flame", "dial", (0, 3, 6), 1.5, root, (1, .6, 1.8))
    for sx in (1, -1):
        for sy in (1, -1):
            k.box(f"bar_{sx}_{sy}", "dark", (sx * 3.6, sy * 3.6, 7.4), (1, 1, 11), root, .2)
    k.box("top", "dark", (0, 0, 13.4), (10, 10, 1.4), root, .3)
    k.tube("cap", "brass", (0, 0, 15.6), 4.2, 3.4, root, top=1.4, bevel=.4)
    k.rod("hook", "dark", (0, 0, 17), (0, 0, 24.4), .6, root)


def lantern_out(k, root):
    lantern(k, root, False)


def paper_lantern(k, root):
    shape = [(8, 0), (9.2, 3), (10.6, 7), (11.8, 11), (12.9, 15), (13.9, 20), (15, 25), (15.4, 31), (13.4, 36), (8, 38.4), (0, 39)]
    for i in range(6):                                                       # brightest just over the flame
        k.lathe(f"paper_{i}", f"paper{i}", (0, 0, 0), shape[i:i + 2] if i < 5 else shape[5:], root)
    for i in range(8):
        a = math.radians(45 * i + 22)
        k.rod(f"rib_{i}", "cloth_red", (8.2 * math.sin(a), 8.2 * math.cos(a), 1), (15.2 * math.sin(a), 15.2 * math.cos(a), 26), .4, root)
    k.ring("hoop", "wood3", (0, 0, 0), 8, .9, root)
    k.tube("burner", "embers", (0, 0, -2.4), 2, 3.4, root, bevel=.5)


def tones(m):
    import build_brass_presser as kit
    for i, colour in enumerate(("#ffe08a", "#ffd878", "#ffcc68", "#ffbf58", "#ffb04a", "#ff9d3c")):
        m[f"paper{i}"] = kit.glow(f"thing_paper_{i}", colour, .8)


CART = 12
THINGS = {
    "stall_scrap": (stall_scrap, CART, ("base",)),
    "stall_coal": (stall_coal, CART, ("base",)),
    "stall_copper_ore": (stall_copper_ore, CART, ("base",)),
    "stall_zinc_ore": (stall_zinc_ore, CART, ("base",)),
    "stall_aether": (stall_aether, CART, ("base",)),
    "cart_spot": (cart_spot, 40, ("base",)),
    "cart_lantern": (lantern, 10, ("base",)),
    "cart_lantern_out": (lantern_out, 10, ("base",)),
    "paper_lantern": (paper_lantern, 4, ("base",)),
}
