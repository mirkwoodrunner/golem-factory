"""The Clock Tower, the square and the street's dressing in 3D, after today's sprites. Built and
rendered by thing_kit.py. The tower and the City Office are laid out on today's pixel rows, so the
clock's hands and the lit windows still land where the game puts them."""
import functools
import math

on = functools.partial
TIP = math.radians(6)                                                        # the tower's and the office's camera pitch


def levels(foot_row, front):
    """row -> height of a point `f` forward, for a canvas whose lowest row is foot_row and whose
    nearest thing on the ground is `front` forward."""
    return lambda row, f=0: ((foot_row - row) - front * math.sin(TIP) + f * math.sin(TIP)) / math.cos(TIP)


def rope_line(k, root, xs, f, h, sag=6, r=1.5):
    for i, x in enumerate(xs):
        k.tube(f"stand_{i}", "brass", (x, f, h / 2), 2.2, h - 2, root, bevel=.3)
        k.tube(f"stand_{i}_foot", "brass", (x, f, 1.6), 4.6, 3, root, top=3, bevel=.6)
        k.ball(f"stand_{i}_knob", "brass", (x, f, h), 3.6, root)
    for i, (a, b) in enumerate(zip(xs, xs[1:])):
        k.rope(f"rope_{i}", "cloth_red", (a, f, h - 4), (b, f, h - 4), sag, r, root)


# --- the Clock Tower ---------------------------------------------------------------------------

FRONT = 58
Z = levels(638, FRONT)
STAGE_TOP = {1: 510, 2: 296, 3: 186}


def scaffold(k, root, top_row, crane):
    f, low = 27, Z(560, 27)
    top = Z(top_row, f)
    for x, more in ((-66, 26 if crane else 14), (-36, 14), (28, 14), (56, 14)):
        k.tube(f"pole_{x}", "wood2", (x, f, (low + top + more) / 2), 2.5, top + more - low, root)
        k.tube(f"pole_back_{x}", "wood3", (x, -16, (low + top + more) / 2 - 4), 2.2, top + more - low - 8, root)
    z, i = top, 0
    while z > low + 14:
        if i % 2 == 0:
            for j in range(7):
                k.box(f"plank_{i}_{j}", "pine" if j % 2 else "wood", (-59.6 + j * 18.2, f + 1, z), (17.6, 7, 2.2), root, .4)
            s = 1 if i % 4 else -1
            a, b = ((-66, -36) if s < 0 else (28, 56))
            k.rod(f"brace_{i}", "wood3", (a, f + 1, z - (3 if s > 0 else 25)), (b, f + 1, z - (25 if s > 0 else 3)), 1.3, root)
        else:
            k.rod(f"ledger_{i}", "wood2", (-68, f + 1, z), (58, f + 1, z), 1.4, root)
        z, i = z - 26, i + 1
    for s in (1, -1):
        k.rod(f"ladder_{s}", "wood3", (66 + s * 3.6, f, low), (66 + s * 3.6, f - 2, top), 1, root)
    for i in range(int((top - low) / 6)):
        k.rod(f"ladder_rung_{i}", "pine", (62.6, f, low + 4 + i * 6), (69.6, f, low + 4 + i * 6), .6, root)
    if crane:
        k.rod("crane", "wood2", (-66, f, top + 24), (-86, f, top + 24), 2, root)
        k.rod("crane_line", "cream", (-83, f, top + 23), (-83, f, top - 66), .5, root)
        k.crate("crane_load", (-83, f, top - 76), (13, 9, 10), root, n=2)


def barrow_and_boards(k, root):
    g = k.empty("barrow", (-75, 26, 67.4), root)
    k.box("barrow_tub", "copper", (0, 0, 13), (24, 13, 9), g, 2)
    for i in range(5):
        k.lump(f"barrow_rubble_{i}", "brick_lump", (-8 + i * 4, 0, 18), 4, g, 200 + i)
    k.tube("barrow_wheel", "dark", (-8, 0, 4), 5, 3, g, bevel=.6, turn=(90, 0, 0))
    k.rod("barrow_leg", "steel", (7, 3, 9), (9, 3, 0), 1.2, g)
    k.rod("barrow_grip", "wood", (6, 5, 11), (19, 5, 6), 1.3, g)
    for i in range(4):
        k.box(f"boards_{i}", "pine" if i % 2 else "wood", (75, 26, 69.6 + i * 5), (29, 13, 4.4), root, .7, (0, 0, (-3, 2, -1, 3)[i]))


def clock_tower(k, root, stage):
    """stage None is the roped-off site, 0 the blueprint on the ground, 1 to 3 the building works, 4 the finished tower."""
    k.box("ground", "stone", (0, 30, 5), (183, 56, 10), root, 1.2)           # the terrace and its steps
    k.box("back_wall", "ashlar", (0, -26, Z(434, -20) / 2), (183, 12, Z(434, -20)), root, .8)
    k.box("back_cope", "stone", (0, -25, Z(434, -20) - 2), (184, 16, 5), root, 1.2)
    for s in (1, -1):
        k.box(f"wing_{s}", "ashlar", (s * 74, -6, Z(434, 0) / 2 - 3), (34, 32, Z(434, 0) - 6), root, .8)
        k.box(f"wing_{s}_cope", "stone", (s * 74, -6, Z(434, 0) - 5), (36, 35, 5), root, 1.2)
        k.box(f"pier_{s}", "stone2", (s * 72, 22, 32), (28, 26, 64), root, 1.4)
        k.box(f"pier_{s}_cope", "stone", (s * 72, 22, 65), (31, 29, 4), root, 1.1)
    for i in range(7):
        k.box(f"step_{i}", "stone", (0, 48 - i * 5.4, 6 + i * 6), (166 - i * 9 if i < 3 else 122, 11, 12 + i * 12), root, 1)
    k.box("terrace", "stone", (0, 0, 42), (118, 34, 9), root, 1)
    k.box("mat", "deep", (-4, 56.4, 10.6), (96, 9, 1.6), root, .6)
    if stage is None or stage == 0:
        k.box("pit", "stone2", (0, -12, 48), (112, 22, 6), root, .8)
        for i in range(4):
            k.box(f"footing_{i}", "ashlar2", (0, -17, 56 + i * 15), (108 - i * 4, 8, 13), root, .8)
    if stage is None:
        for f in (57, -20):
            z0 = 0 if f > 0 else Z(434, -20)
            g = k.empty(f"ropes_{f}", (0, f, z0), root)
            rope_line(k, g, (-82, 82), 0, 33 if f > 0 else 26, 10)
        k.box("sign", "wood2", (0, 59, 24), (26, 3, 13), root, 1)
        k.box("sign_text", "cream", (0, 60.8, 24), (17, .6, 3), root, .2)
        return
    if stage == 0:
        for i in range(13):                                                  # the plan, pegged out in white cord
            k.box(f"plan_low_{i}", "chalk", (-72 + i * 12, 58, Z(618, 58)), (7, 1, 1.6), root, .2)
            k.box(f"plan_high_{i}", "chalk", (-72 + i * 12, 30, Z(497, 30)), (7, 1, 1.6), root, .2)
        for s in (1, -1):
            for i in range(10):
                k.box(f"plan_side_{s}_{i}", "chalk", (s * 77, 58, Z(612 - i * 12, 58)), (1.6, 1, 7), root, .2)
            for z in (20, 128):
                k.tube(f"peg_{s}_{z}", "wood", (s * 77, 58, z), 1.6, 16, root)
        return

    F = 14                                                                   # the tower's own front
    top = {1: Z(505, F), 2: Z(296, F), 3: Z(186, F), 4: Z(110, F)}[stage]
    ground = Z(556, F)

    def storey(name, z0, z1, w, d=28):
        z1 = min(z1, top)
        if z1 > z0:
            k.box(name, "tower_brick", (0, 0, (z0 + z1) / 2), (w, d, z1 - z0), root, .6)
            for s in (1, -1):
                k.box(f"{name}_corner_{s}", "tower_brick2", (s * (w / 2 - 4), 1, (z0 + z1) / 2), (10, d + 1.6, z1 - z0), root, .8)
    storey("low", ground, Z(304, F), 106)
    storey("mid", Z(304, F), Z(176, F), 110)
    storey("high", Z(176, F), Z(106, F), 96)
    if stage < 4:                                                            # the ragged top of unfinished brickwork
        w = 96 if stage == 3 else 100
        for i in range(9):
            h = (5, 2, 7, 3, 9, 4, 6, 2, 5)[i]
            k.box(f"ragged_{i}", "tower_brick", (-w / 2 + (i + .5) * w / 9, 0, top + h / 2 - 1), (w / 9, 26, h + 2), root, .5)
    # The door, in its stone arch.
    d0, d1 = ground, min(Z(470, F), top)
    k.box("door_well", "soot", (0, F, (d0 + d1) / 2), (40, 1.2, d1 - d0), root)
    for s in (1, -1):
        k.box(f"door_{s}", "wood2", (s * 9.4, F + 1, (d0 + d1) / 2), (18, 1.8, d1 - d0 - 2), root, .7)
        for i in range(3):
            z = d0 + 14 + i * 24
            if z + 8 < d1:
                k.box(f"door_{s}_panel_{i}", "wood3", (s * 9.4, F + 2, z), (11, .8, 17), root, .5)
        k.ball(f"door_{s}_knob", "brass", (s * 2.6, F + 3, d0 + 36), 1.6, root)
        for i in range(9):
            z = d0 + 5 + i * 10
            if z < d1 + 4:
                k.box(f"quoin_{s}_{i}", "stone", (s * (23 + i % 2 * 1.6), F + 1, z), (10 + i % 2 * 3, 5, 9.4), root, 1.2)
    if stage >= 2:
        k.cutout("fanlight", "window", (0, F + .8, d1 + 1), [(17 * math.cos(math.radians(a)), 17 * math.sin(math.radians(a))) for a in range(0, 181, 12)], 1.6, root, 0)
        k.box("fanlight_bar", "wood2", (0, F + 2, d1), (38, 1.6, 3), root, .5)
        for i in range(9):
            a = math.radians(-88 + 22 * i)
            k.box(f"arch_{i}", "stone", (23 * math.sin(a), F + 1.4, d1 + 23 * math.cos(a)), (9, 5.6, 11), root, 1.2, (0, math.degrees(a), 0))
        k.box("keystone", "stone", (0, F + 3, d1 + 25), (10, 7, 15), root, 1.4)
        # The lantern's niche.
        n0, n1 = Z(402, F), Z(326, F)
        k.box("niche", "soot", (0, F + .4, (n0 + n1) / 2), (25, 1.6, n1 - n0), root)
        k.tube("niche_arch", "soot", (0, F + .4, n1), 12.5, 1.6, root, turn=(90, 0, 0))
        for s in (1, -1):
            k.box(f"niche_jamb_{s}", "stone", (s * 15, F + 1, (n0 + n1) / 2), (6, 4, n1 - n0), root, 1)
        for i in range(7):
            a = math.radians(-84 + 28 * i)
            k.box(f"niche_ring_{i}", "stone", (15.4 * math.sin(a), F + 1, n1 + 15.4 * math.cos(a)), (8, 4, 6), root, 1, (0, math.degrees(a), 0))
        k.box("niche_sill", "stone", (0, F + 3, n0 - 2), (40, 9, 5), root, 1.2)
        lamp = Z(367, F)
        k.box("lantern", "window", (0, F + 4, lamp), (9, 7, 15), root, 1)
        k.tube("lantern_cap", "brass", (0, F + 4, lamp + 10), 7, 5, root, top=2, bevel=.6)
        k.box("lantern_foot", "brass", (0, F + 4, lamp - 9), (12, 9, 3), root, .7)
        k.rod("lantern_chain", "steel", (0, F + 4, lamp + 12), (0, F + 4, n1 + 6), .8, root)
        for row in (412, 306):
            k.box(f"course_{row}", "stone", (0, 0, Z(row, F)), (112, 33, 5), root, 1.2)
    if stage >= 3:                                                           # the rose window and the crest
        rose = Z(222, F)
        k.ring("rose_rim", "stone", (0, F + 1, rose), 14, 3, root, (90, 0, 0))
        k.tube("rose_glass", "window", (0, F + .8, rose), 13, 2, root, turn=(90, 0, 0))
        k.cog("rose_cog", "brass", (0, F + 2.4, rose), 11, 2, root, teeth=8, hub="stone")
        k.box("crest", "stone", (0, F + 1, Z(268, F)), (30, 5, 26), root, 1.6)
        k.box("crest_plate", "brass", (0, F + 4, Z(268, F)), (19, 2, 15), root, 1)
        for s in (1, -1):
            k.box(f"slit_{s}", "soot", (s * 34, F + .6, Z(246, F)), (8, 1.4, 34), root)
            k.box(f"slit_{s}_sill", "stone", (s * 34, F + 1.4, Z(265, F)), (14, 5, 4), root, .9)
            k.box(f"slit_{s}_head", "stone", (s * 34, F + 1.4, Z(227, F)), (14, 5, 5), root, .9)
    if stage < 4:
        scaffold(k, root, {1: 500, 2: 289, 3: 175}[stage], stage > 1)
        barrow_and_boards(k, root)
        return

    k.box("clock_course", "stone", (0, 0, Z(178, F)), (112, 34, 6), root, 1.4)
    dial = Z(143, F)
    k.tube("clock_case", "copper", (0, F + .5, dial), 34, 4, root, bevel=1.2, turn=(90, 0, 0))
    k.ring("clock_rim", "brass", (0, F + 3, dial), 30.6, 1.9, root, (90, 0, 0))
    k.tube("clock_dial", "clock", (0, F + 2.6, dial), 29.4, 1, root, turn=(90, 0, 0))      # no hands: the game draws them
    for i in range(12):
        a = math.radians(30 * i)
        for j in range((3 if i % 3 == 0 else 1) + 1):
            b = a + math.radians((j - ((3 if i % 3 == 0 else 1)) / 2) * 5)
            k.box(f"numeral_{i}_{j}", "wood3", (24.6 * math.sin(b), F + 3.3, dial + 24.6 * math.cos(b)), (1.5, .6, 6), root, 0, (0, math.degrees(a), 0))
    k.box("cornice", "stone", (0, 0, Z(104, F)), (108, 42, 7), root, 1.6)
    k.box("cornice_top", "stone2", (0, 0, Z(98, F)), (102, 38, 5), root, 1)
    base, peak = Z(94, 0), Z(16, 0)
    import bpy
    spire = k.tube("spire", "slate", (0, 0, (base + peak) / 2), 70, peak - base, root, top=3, sides=4)
    for v in spire.data.vertices:                                            # four-sided, square to the front
        x, y = v.co.x, v.co.y
        v.co.x, v.co.y = (x - y) * .7071, (x + y) * .7071 * .4
    for i in range(5):
        t = .1 + i * .17
        k.box(f"spire_course_{i}", "steel", (0, 0, base + (peak - base) * t), (99 * (1 - t) + 4, 42 * (1 - t) + 4, 2.4), root, .7)
    k.tube("finial", "steel", (0, 0, Z(12, 0)), 4, 12, root, top=1.6, bevel=.4)
    k.ball("finial_ball", "brass", (0, 0, Z(12, 0)), 3.6, root)
    k.rod("finial_rod", "steel", (0, 0, Z(12, 0)), (0, 0, Z(3, 0)), 1, root)
    for s in (1, -1):                                                        # the braziers at the steps
        k.tube(f"brazier_{s}_foot", "copper", (s * 74, 30, 69), 8, 5, root, top=4, bevel=.8)
        k.tube(f"brazier_{s}_stem", "copper", (s * 74, 30, 83), 2.6, 26, root)
        k.tube(f"brazier_{s}_bowl", "copper", (s * 74, 30, 101), 5, 12, root, top=13, bevel=.8)
        k.ring(f"brazier_{s}_rim", "brass", (s * 74, 30, 107), 12.4, 1.4, root)
        k.fire(f"brazier_{s}_fire", (s * 74, 31, 107), 20, 17, root, 8 + s)


# --- the square --------------------------------------------------------------------------------

def civic_site(k, root, closed=False):
    k.box("plinth", "ashlar", (0, 0, 23), (178, 74, 46), root, 1)
    k.box("plinth_cope", "stone", (0, 0, 46), (181, 77, 4), root, 1.2)
    k.box("wall", "ashlar2", (-1, -20, 74), (104, 12, 54), root, .6)
    for i in range(6):
        h = (8, 4, 11, 5, 3, 7)[i]
        k.box(f"wall_ragged_{i}", "ashlar2", (-44 + i * 17.4, -20, 101 + h / 2), (17, 12, h), root, .4)
    for x in (-62, -19, 21, 61):
        for f in (-6, -32):
            k.box(f"pole_{x}_{f}", "wood", (x, f, 103), (4.8, 4.8, 112), root, .8)
    for z in (72, 113, 153):
        for i in range(9):
            k.box(f"plank_{z}_{i}", ("wood", "pine")[i % 2] if z < 150 else "wood2", (-61 + i * 15.2, -5, z), (15, 9, 3.4), root, .5)
    k.rod("brace_l", "wood3", (-62, -1, 74), (-21, -1, 112), 1.6, root)
    k.rod("brace_r", "wood3", (61, -1, 74), (23, -1, 112), 1.6, root)
    k.rod("bell_line", "dark", (0, -2, 153), (0, -2, 130), .7, root)
    k.lathe("bell", "brass", (0, -2, 116), [(7.6, 0), (6.6, 2.4), (5.4, 7), (4.6, 11), (2.4, 14), (0, 14.6)], root)
    k.ball("bell_clapper", "copper", (0, -2, 116), 2, root)
    for i, (x, f) in enumerate(((-66, 18), (-49, 20))):
        k.box(f"block_{i}", "stone", (x, f, 54), (15, 13, 12), root, 1.2)
    k.box("block_2", "stone", (-58, 18, 66), (15, 13, 12), root, 1.2, (0, 0, 8))
    k.wedge("tarp", "tarp", (64, 14, 48), (44, 32, 22), root, .62, 3)
    k.rope("tarp_cord", "wood3", (50, 28, 66), (78, 28, 66), -1, .7, root, 4)
    k.cog("cog", "copper", (12, 24, 50), 10, 3, root, turn=(0, 0, 10))
    if closed:
        rope_line(k, root, (-84, 0, 84), 42, 20, 6)


O = levels(298, 30)


def city_office(k, root, closed=False):
    F = 16
    for i, (row, w, d) in enumerate(((299, 180, 60), (285, 172, 50))):
        h = 14
        k.box(f"step_{i}", "stone2" if i == 0 else "stone", (0, d / 2 - 30, 7 + i * 13), (w, d, h + i), root, 1.2)
    k.box("walls", "ashlar2", (0, 0, O(178, F)), (163, 32, O(84, F) - O(276, F)), root, .6)
    for i, x in enumerate((-78, -30, 30, 78)):
        k.box(f"column_{i}", "stone", (x, F, O(178, F)), (7.4, 5, O(84, F) - O(272, F)), root, 1.4)
        k.box(f"column_{i}_foot", "stone", (x, F + 1, O(268, F)), (10.6, 8, 10), root, 1.1)
    k.box("belt_course", "stone", (0, 2, O(158, F)), (168, 36, 7), root, 1.2)
    k.box("cornice", "stone", (0, 2, O(84, F)), (184, 44, 7), root, 1.4)
    for i, (x, w) in enumerate(((-54, 26), (0, 23), (53, 26))):
        k.window(f"upper_{i}", (x, F, O(117, F)), w, 40, root)
    k.window("lower", (-54, F, O(213, F)), 26, 60, root)
    k.box("door_frame", "stone", (0, F, O(222, F)), (50, 4, 106), root, 1)
    k.box("door_well", "soot", (0, F + 1.6, O(224, F)), (43, 1, 96), root)
    for s in (1, -1):
        k.box(f"door_{s}", "wood", (s * 10.4, F + 2.4, O(228, F)), (19.6, 2, 88), root, .8)
        for z in (208, 246):
            k.box(f"door_{s}_panel_{z}", "wood2", (s * 10.4, F + 3.6, O(z, F)), (12, .8, 30), root, .7)
        k.box(f"door_{s}_pull", "brass", (s * 3.2, F + 4.4, O(228, F)), (1.8, 1.6, 7), root, .5)
        k.box(f"lamp_{s}_arm", "dark", (s * 30, F + 5, O(191, F)), (2, 8, 2), root, .4)
        k.box(f"lamp_{s}", "window", (s * 30, F + 9, O(203, F)), (8, 7, 13), root, .8)
        k.tube(f"lamp_{s}_cap", "brass", (s * 30, F + 9, O(194, F)), 6.4, 5, root, top=2, bevel=.6)
        k.box(f"lamp_{s}_foot", "brass", (s * 30, F + 9, O(211, F)), (10, 9, 2.4), root, .6)
    for i in range(4):
        k.box(f"transom_{i}", "window", (-15.4 + i * 10.3, F + 2.4, O(173, F)), (9.2, 1.4, 11), root, .3)
    k.box("sign", "brass", (0, F + 5, O(155, F)), (50, 4, 16), root, 1.2)
    for i, w in enumerate((36, 26)):
        k.box(f"sign_line_{i}", "wood3", (0, F + 7.2, O(153 + i * 5, F)), (w, .6, 1.4), root, .1)
    # The mansard roof, its gable and the clock.
    r0, r1 = O(80, 0), O(39, 0)
    roof = k.box("roof", "shingle", (0, 0, (r0 + r1) / 2), (182, 40, r1 - r0), root, .8)
    for v in roof.data.vertices:
        if v.co.z > 0:
            v.co.x *= .755
            v.co.y *= .3
    k.box("ridge", "stone2", (0, 0, r1 + 1), (140, 14, 4), root, 1)
    G = 18
    k.cutout("gable", "ashlar2", (0, G - 3, 0), [(-42, O(80, G)), (42, O(80, G)), (0, O(27, G))], 26, root, .5)
    for s in (1, -1):
        a, b = (s * 45, G + 6, O(82, G)), (0, G + 6, O(24, G))
        k.rod(f"gable_edge_{s}", "stone", a, b, 3, root)
    clock = O(60, G)
    k.tube("clock_case", "brass", (0, G + 10, clock), 15, 4, root, bevel=1, turn=(90, 0, 0))
    k.tube("clock_dial", "dial", (0, G + 12, clock), 12, 1, root, turn=(90, 0, 0))
    for i in range(12):
        a = math.radians(30 * i)
        k.box(f"clock_mark_{i}", "wood3", (10 * math.sin(a), G + 12.8, clock + 10 * math.cos(a)), (1, .5, 2.4), root, 0, (0, 30 * i, 0))
    k.rod("clock_hand_long", "dark", (0, G + 13, clock), (0, G + 13, clock + 8), .8, root)
    k.rod("clock_hand_short", "dark", (0, G + 13, clock), (6, G + 13, clock), .8, root)
    k.rod("vane_rod", "brass", (0, G, O(26, G)), (0, G, O(4, G)), 1.2, root)
    k.rod("vane_arrow", "brass", (-12, G, O(9, G)), (12, G, O(9, G)), 1.2, root)
    k.tube("vane_point", "brass", (-13, G, O(9, G)), 3.4, 5, root, top=.2, turn=(0, -90, 0))
    k.box("vane_tail", "brass", (12.6, G, O(9, G)), (3, 1.4, 8), root, .4)
    k.cog("vane_cog", "copper", (0, G + 1, O(16, G)), 4, 1.4, root)
    # The notice board, on its own posts.
    B = 23
    for s in (1, -1):
        k.box(f"board_post_{s}", "wood3", (54 + s * 11, B, O(246, B)), (4, 4, 62), root, .7)
    k.box("board", "wood", (54, B + 1, O(200, B)), (34, 4, 48), root, 1.2)
    k.box("board_felt", "wood2", (54, B + 3, O(200, B)), (28, 1, 41), root, .4)
    k.box("board_roof", "deep", (54, B + 2, O(174, B)), (42, 12, 5), root, 1.2, (12, 0, 0))
    for i, (x, row, w, h, t) in enumerate(((47, 191, 11, 16, 3), (61, 198, 10, 24, -2), (47, 211, 11, 13, -3))):
        k.box(f"notice_{i}", "cream", (x, B + 4, O(row, B)), (w, .6, h), root, .2, (0, t, 0))
        k.ball(f"notice_{i}_pin", "brass", (x, B + 4.8, O(row, B) + h / 2 - 2), 1, root)
        for j in range(3):
            k.box(f"notice_{i}_line_{j}", "wood2", (x, B + 4.5, O(row, B) + h / 2 - 5 - j * 3), (w - 4, .3, .8), root)
    if closed:
        g = k.empty("ropes", (0, 0, .6), root)
        rope_line(k, g, (-86, 0, 86), 31, 38, 8, 1.7)


def docks_gate(k, root, closed=False):
    for s in (1, -1):
        k.box(f"post_{s}", "wood", (s * 48, 0, 55), (11, 11, 110), root, 1.6)
        k.box(f"post_{s}_foot", "ochre", (s * 48, 0, 4), (16, 16, 8), root, 1.4)
        for z in (30, 70):
            k.box(f"post_{s}_band_{z}", "steel", (s * 48, 0, z), (12, 12, 3), root, .6)
        k.ball(f"post_{s}_ball", "brass", (s * 48, 0, 119), 8, root)
        k.tube(f"post_{s}_neck", "brass", (s * 48, 0, 111), 5, 4, root, bevel=.7)
        k.rod(f"knee_{s}", "wood2", (s * 44, 0, 84), (s * 31, 0, 98), 2.4, root)
    k.box("lintel", "wood", (0, 1, 103), (108, 10, 11), root, 1.4)
    for s in (1, -1):
        k.rod(f"chain_{s}", "steel", (s * 14, 1, 98), (s * 14, 1, 88), .9, root)
    k.box("board_frame", "wood3", (0, 1, 75), (47, 3, 31), root, 1)
    k.box("board", "cream", (0, 2.4, 75), (43, 2, 27), root, .6)
    k.ring("anchor_eye", "dark", (0, 4, 84), 2.6, .9, root, (90, 0, 0))
    k.rod("anchor_shank", "dark", (0, 4, 82), (0, 4, 65), 1.2, root)
    k.rod("anchor_stock", "dark", (-7, 4, 79), (7, 4, 79), 1.1, root)
    arc = [(11 * math.sin(math.radians(a)), 4, 75 - 10.4 * math.cos(math.radians(a))) for a in range(-70, 71, 20)]
    k.pipe("anchor_arms", "dark", arc, 1.2, root)
    if closed:
        for z in (44, 26):
            k.rope(f"rope_{z}", "cloth_red", (-43, 3, z), (43, 3, z), 9, 1.8, root, 16)


# --- the dressing ------------------------------------------------------------------------------

def bandstand(k, root):
    k.tube("base", "ashlar", (0, 0, 12), 89, 24, root, sides=48)
    k.tube("base_cope", "stone", (0, 0, 25), 91, 4, root, bevel=1, sides=48)
    k.tube("deck", "wood2", (0, 0, 27.6), 80, 1.6, root, sides=48)
    for i in range(15):
        x = -77 + i * 11
        half = math.sqrt(max(0, 79 ** 2 - max(abs(x - 5), abs(x + 5)) ** 2))
        if half > 6:
            k.box(f"deck_{i}", "wood2" if i % 2 else "wood", (x, 0, 28.8), (10.4, half * 2, 1.4), root, .3)
    for i in range(3):
        k.box(f"step_{i}", "stone", (0, 95 - i * 6, 4 + i * 4), (50 - i * 5, 14, 8 + i * 8), root, 1.2)
    N, R = 8, 74
    spots = [(R * math.sin(math.radians(45 * i + 22.5)), R * math.cos(math.radians(45 * i + 22.5))) for i in range(N)]
    for i, (x, f) in enumerate(spots):
        k.tube(f"post_{i}", "wood", (x, f, 68), 2.9, 80, root)
        k.tube(f"post_{i}_foot", "brass", (x, f, 31), 4.6, 5, root, bevel=.8)
        k.tube(f"post_{i}_cap", "brass", (x, f, 106), 4.4, 4, root, bevel=.8)
        (x2, f2) = spots[(i + 1) % N]
        if i != 7:                                                           # open at the steps
            for z in (40, 50):
                k.rod(f"rail_{i}_{z}", "brass", (x, f, z), (x2, f2, z), 1.1, root)
        for j in range(5):
            t = (j + .5) / 5
            mat = ("leaf", "cream")[(i + j) % 2]
            k.tube(f"pennant_{i}_{j}", mat, ((x * (1 - t) + x2 * t) * 1.17, (f * (1 - t) + f2 * t) * 1.17, 103.6), .3, 10, root, top=5, sides=4)
    for i in range(N):                                                       # eight copper leaves up to the ball
        a, b = 45 * i - 22.5, 45 * i + 22.5
        k.lathe(f"roof_{i}", "copper" if i % 2 else "deep", (0, 0, 108), [(90, 0), (88, 1.8), (48, 22), (5, 47), (5, 45), (47, 20), (88, 0)], root, (a, b), 48)
        t = math.radians(a)
        k.rod(f"roof_rib_{i}", "brass", (89 * math.sin(t), 89 * math.cos(t), 109.4), (5 * math.sin(t), 5 * math.cos(t), 155.6), 1.1, root)
    k.tube("roof_neck", "brass", (0, 0, 159), 4, 12, root, top=2.6, bevel=.6)
    k.ball("roof_ball", "brass", (0, 0, 168), 5.6, root)
    k.box("stand", "wood3", (0, 8, 43), (9, 7, 28), root, 1)
    k.box("stand_desk", "cream", (0, 10, 60), (26, 3, 14), root, .8, (-24, 0, 0))


def fountain(k, root):
    k.lathe("basin", "stone", (0, 0, 0), [(90, 0), (91, 22), (93, 24), (93, 29), (82, 29), (81, 14), (0, 14)], root, sides=64)
    k.tube("basin_wall", "ashlar", (0, 0, 11), 91.4, 21, root, sides=64)
    k.tube("water", "water", (0, 0, 22), 82, 1, root, sides=64)
    for i, r in enumerate((30, 46, 60)):
        k.ring(f"ripple_{i}", "foam", (0, 0, 22.4), r, .5, root)
    k.tube("foot", "stone", (0, 0, 28), 17, 20, root, top=15, bevel=1.4)
    k.tube("column", "stone2", (0, 0, 54), 8.6, 40, root)
    k.tube("column_band", "brass", (0, 0, 62), 11, 5, root, bevel=1)
    k.lathe("bowl", "stone", (0, 0, 72), [(8, 0), (22, 4), (40, 14), (45, 19), (45, 23), (40, 23), (38, 18), (0, 18)], root, sides=64)
    k.tube("bowl_water", "water", (0, 0, 92.4), 39, 1, root, sides=48)
    k.tube("spout", "brass", (0, 0, 106), 4.4, 28, root, top=3.6, bevel=.6)
    k.cog("cog", "brass", (0, 1, 132), 15.4, 6, root, hub="soot")
    k.ring("cog_rim", "copper", (0, 4.4, 132), 6.6, 1.2, root, (90, 0, 0))
    for s in (1, -1):
        for j, f in enumerate((8, -4)):
            arc = [(s * (6 + 33 * t), f, 112 + 60 * t * (1 - t) - 18 * t) for t in (i / 9 for i in range(10))]
            k.pipe(f"jet_{s}_{j}", "foam", arc, .9, root)
        for j, x in enumerate((38, 43, 47)):
            k.rod(f"fall_{s}_{j}", ("foam", "aether", "foam")[j], (s * x, 18, 92), (s * x, 22, 24), .8, root)
        k.ring(f"splash_{s}", "foam", (s * 43, 22, 23), 9, .8, root)
        k.ring(f"splash_{s}_out", "foam", (s * 43, 22, 22.8), 14, .5, root)


def golem_statue(k, root):
    k.box("step", "ashlar", (0, 0, 10), (174, 80, 20), root, 1.2)
    k.box("step_cope", "stone", (0, 0, 20), (176, 82, 3), root, 1)
    k.box("plinth", "ashlar2", (0, 0, 45), (114, 52, 50), root, 1.2)
    k.box("plinth_cope", "stone", (0, 0, 71), (124, 60, 6), root, 1.6)
    k.box("plaque", "brass", (0, 26.6, 46), (62, 3, 23), root, 1.4)
    for i, w in enumerate((44, 34, 26)):
        k.box(f"plaque_line_{i}", "wood3", (0, 28.4, 52 - i * 5.4), (w, .6, 1.5), root, .1)
    for s in (1, -1):
        k.box(f"boot_{s}", "brass", (s * 17, 3, 78), (26, 30, 9), root, 2.6)
        k.tube(f"leg_{s}", "brass", (s * 17, 0, 87), 8.6, 14, root)
        k.ring(f"leg_{s}_ring", "copper", (s * 17, 0, 86), 8.8, 1.4, root)
        k.ball(f"shoulder_{s}", "brass", (s * 35, 0, 134), 9.4, root)
    k.box("body", "brass", (0, 0, 116), (68, 42, 50), root, 11)
    for z in (102, 132):
        k.box(f"seam_{z}", "copper", (0, 0, z), (69, 43, 1.6), root, .5)
    k.tube("chest", "copper", (0, 20.4, 118), 13, 4, root, bevel=1.2, turn=(90, 0, 0))
    k.tube("chest_dial", "steel", (0, 22.4, 118), 9.6, 1.4, root, turn=(90, 0, 0))
    k.rod("chest_hand", "cream", (0, 23.6, 118), (0, 23.6, 125), .8, root)
    k.rod("chest_hand_b", "cream", (0, 23.6, 118), (5, 23.6, 115), .8, root)
    k.tube("neck", "copper", (0, 0, 144), 12, 7, root, bevel=1)
    k.tube("jaw", "brass", (0, 0, 150), 19.4, 7, root, bevel=1.4)
    k.dome("dome", "brass", (0, 0, 153), 19.4, root, (1, 1, 1.2))
    k.ring("dome_band", "copper", (0, 0, 153.4), 19.4, 1.4, root)
    for s in (1, -1):
        k.tube(f"eye_{s}", "copper", (s * 8, 16.4, 160), 5, 5, root, bevel=.8, turn=(90, 0, 0))
        k.ball(f"eye_{s}_glass", "teal", (s * 8, 18.8, 160), 3.9, root, (1, .6, 1))
    k.rod("arm_up_a", "brass", (37, 0, 134), (52, 2, 142), 5.4, root)        # one hand holds up a cog
    k.ball("arm_up_elbow", "brass", (52, 2, 142), 7, root)
    k.rod("arm_up_b", "brass", (52, 2, 142), (53, 4, 164), 4.8, root)
    k.ball("arm_up_fist", "brass", (53, 4, 165), 6, root)
    k.cog("cog", "copper", (53, 6, 177), 13.4, 5, root)
    k.rod("arm_low_a", "brass", (-37, 0, 134), (-50, 4, 116), 5.4, root)     # the other is on its hip
    k.ball("arm_low_elbow", "brass", (-50, 4, 116), 7, root)
    k.rod("arm_low_b", "brass", (-50, 4, 116), (-38, 14, 101), 4.8, root)
    k.ball("arm_low_fist", "brass", (-37, 15, 100), 6, root)


def banner(k, root, cloth, badge):
    k.box("foot", "stone2", (0, 0, 4), (24, 18, 8), root, 1.2)
    k.box("foot_top", "stone", (0, 0, 11), (13, 11, 6), root, 1)
    k.tube("pole", "wood", (0, 0, 64), 2.2, 104, root)
    k.ball("finial", "brass", (0, 0, 118), 4, root)
    k.rod("yard", "brass", (-21, 1, 107), (21, 1, 107), 1.8, root)
    for s in (1, -1):
        k.ball(f"yard_{s}", "brass", (s * 22, 1, 107), 3, root)
    k.cutout("cloth", cloth, (0, 4, 0), [(-18, 105), (-18, 30), (0, 39), (18, 30), (18, 105)], 2, root, .5)
    for z in (100, 45):
        k.box(f"trim_{z}", "brass", (0, 5.4, z), (35, .8, 1.8), root, .2)
    if badge == "clock":
        k.tube("badge", "brass", (0, 5.6, 73), 13, 2.4, root, bevel=.7, turn=(90, 0, 0))
        k.tube("badge_dial", "dial", (0, 7, 73), 9.6, .8, root, turn=(90, 0, 0))
        for i in range(12):
            a = math.radians(30 * i)
            k.box(f"badge_mark_{i}", "wood3", (7.8 * math.sin(a), 7.6, 73 + 7.8 * math.cos(a)), (.9, .4, 2), root, 0, (0, 30 * i, 0))
        k.rod("badge_hand", "dark", (0, 7.8, 73), (0, 7.8, 79.4), .7, root)
        k.rod("badge_hand_b", "dark", (0, 7.8, 73), (4.4, 7.8, 71), .7, root)
    else:
        k.cog("badge", "brass", (0, 6, 73), 14, 3, root, hub=cloth)


def lamp_head(k, name, x, z, root, lit, r=9.6):
    k.lathe(name + "_glass", "window" if lit else "dim", (x, 0, z), [(r * .66, 0), (r, r * 2.1)], root, sides=6)
    if lit:
        k.ball(name + "_flame", "dial", (x, r * .7, z + r * .8), r * .24, root, (1, .7, 2))
    for i in range(6):
        a = math.radians(60 * i)
        k.rod(f"{name}_bar_{i}", "dark", (x + r * .68 * math.sin(a), r * .68 * math.cos(a), z), (x + r * 1.02 * math.sin(a), r * 1.02 * math.cos(a), z + r * 2.1), .7, root)
    k.tube(name + "_foot", "brass", (x, 0, z - .8), r * .84, 2.6, root, bevel=.6)
    k.lathe(name + "_hood", "copper", (x, 0, z + r * 2.1), [(r * 1.4, 0), (r * 1.3, r * .2), (r * .4, r * .9), (0, r)], root, sides=6)


def lamp_gas(k, root, lit=True):
    k.box("foot", "stone2", (0, 0, 4), (20, 18, 8), root, 1.2)
    k.box("foot_top", "stone", (0, 0, 13), (11, 11, 11), root, 1.2)
    k.tube("pole", "steel", (0, 0, 56), 3, 78, root, top=2.4)
    for z in (20, 54):
        k.tube(f"pole_band_{z}", "brass", (0, 0, z), 4.6, 3, root, bevel=.7)
    k.rod("cross", "steel", (-10, 0, 86), (10, 0, 86), 1.4, root)
    for s in (1, -1):
        k.ball(f"cross_{s}", "brass", (s * 10.6, 0, 86), 2.4, root)
    lamp_head(k, "lamp", 0, 96, root, lit)
    k.ball("finial", "brass", (0, 0, 128.6), 3.2, root)


def lamp_twin(k, root, lit=True):
    k.box("foot", "stone2", (0, 0, 4), (22, 18, 8), root, 1.2)
    k.box("foot_top", "stone", (0, 0, 13), (12, 11, 11), root, 1.2)
    k.tube("pole", "steel", (0, 0, 62), 3, 90, root, top=2.4)
    for z in (20, 54):
        k.tube(f"pole_band_{z}", "brass", (0, 0, z), 4.6, 3, root, bevel=.7)
    k.box("yard", "steel", (0, 0, 98), (44, 3.4, 3.4), root, .8)
    k.ball("finial", "brass", (0, 0, 110), 4.4, root)
    for s in (1, -1):
        k.rod(f"hanger_{s}", "steel", (s * 20, 0, 97), (s * 20, 0, 92), 1, root)
        k.rod(f"scroll_{s}", "brass", (s * 3, 0, 84), (s * 14, 0, 97), 1.1, root)
        lamp_head(k, f"lamp_{s}", s * 20, 67.6, root, lit, 7.6)


def bench_iron(k, root):
    for s in (1, -1):
        k.box(f"leg_front_{s}", "steel", (s * 23, 8, 8), (4, 4, 16), root, .9)
        k.box(f"leg_back_{s}", "steel", (s * 23, -7, 19), (4.4, 4.4, 38), root, .9)
        k.ball(f"knob_{s}", "steel", (s * 23, -7, 41), 3.6, root)
        k.rod(f"rest_{s}", "steel", (s * 23, -7, 26), (s * 23, 8, 24), 1.6, root)
        k.rod(f"rest_post_{s}", "steel", (s * 23, 8, 16), (s * 23, 8, 24), 1.4, root)
    for i in range(5):
        k.box(f"seat_{i}", "steel", (0, -5 + i * 3.6, 16.4), (48, 3, 2), root, .6)
    for z in (20, 35):
        k.box(f"back_rail_{z}", "steel", (0, -7, z), (45, 2.6, 2.6), root, .7)
    for i in range(10):
        x = -19.6 + i * 4.36
        if abs(x) > 5:
            k.rod(f"back_bar_{i}", "steel", (x, -7, 20), (x, -7, 35), .8, root)
    k.cog("badge", "brass", (0, -5.6, 27.4), 7, 2.4, root)


def bench_timber(k, root):
    for s in (1, -1):
        k.box(f"leg_{s}", "wood3", (s * 20, 5, 6), (6.4, 6, 12), root, 1)
        k.box(f"leg_back_{s}", "wood3", (s * 20, -7, 17), (6, 5, 34), root, 1, (-6, 0, 0))
    for i in range(3):
        k.box(f"seat_{i}", ("wood", "pine", "wood")[i], (0, -5 + i * 6.4, 13.6), (54, 5.8, 3), root, .9)
    for i, z in enumerate((22, 31)):
        k.box(f"back_{i}", ("pine", "wood")[i], (0, -6 - i * .8, z), (54, 3, 7), root, .9, (-6, 0, 0))
        for s in (1, -1):
            k.ball(f"back_{i}_bolt_{s}", "brass", (s * 20, -4.2 - i * .8, z), 1.2, root)


def planter_lavender(k, root):
    import random
    rnd = random.Random(6)
    for s in (1, -1):
        k.box(f"foot_{s}", "stone2", (s * 19, 0, 1.6), (8, 15, 3.2), root, .7)
    k.box("trough", "ashlar", (0, 0, 9), (47, 19, 13), root, 1)
    k.box("trough_rim", "stone", (0, 0, 16), (53, 23, 3.6), root, 1.1)
    k.box("soil", "earth", (0, 0, 17.6), (46, 16, 1), root)
    for i in range(26):
        x, f = -21 + (i % 13) * 3.5 + rnd.uniform(-1, 1), rnd.uniform(-6, 6)
        h = rnd.uniform(15, 31) * (1.1 - abs(x) / 60)
        lean = x * .08
        k.rod(f"stem_{i}", "leaf", (x, f, 17), (x + lean, f, 17 + h * .5), .7, root)
        for j in range(5):
            t = .42 + j * .14
            k.ball(f"bloom_{i}_{j}", "lavender", (x + lean * t * 1.6, f, 17 + h * t), 1.9 - j * .2, root)
    for i in range(16):
        k.lump(f"leaf_{i}", "leaf", (-21 + i * 2.8, rnd.uniform(2, 7), 18.6), 2.4, root, 300 + i)


def planter_marigolds(k, root):
    import random
    rnd = random.Random(12)
    k.lathe("tub", "copper", (0, 0, 0), [(18, 0), (19, 1.6), (23, 15)], root, sides=48)
    k.ring("tub_rim", "copper", (0, 0, 16), 24, 2, root)
    k.tube("tub_band", "deep", (0, 0, 2), 19.6, 3, root, bevel=.6)
    k.lump("bush", "leaf", (0, 0, 19), 21, root, 9, (1, 1, .72), .1)
    for i in range(34):
        a, b = rnd.uniform(-1.4, 1.4), rnd.uniform(.12, 1.35)
        x, f, z = 21 * math.sin(a) * math.cos(b), 21 * math.cos(a) * math.cos(b), 19 + 15.6 * math.sin(b)
        k.ball(f"bloom_{i}", "marigold", (x, f, z), rnd.uniform(2.2, 3.2), root, (1, 1, .8))
    for i in range(6):
        a = math.radians(-60 + 24 * i)
        k.ball(f"rivet_{i}", "brass", (21.6 * math.sin(a), 21.6 * math.cos(a), 10), 1, root)


def tones(m):
    import build_brass_presser as kit
    import thing_kit
    m["tower_brick2"] = thing_kit.bricks("city_brick_edge", "#824934", "#6c3b2a", "#3d231b", 8, 6)
    # The square's stone is a cool grey; the room's warm light is painted against.
    m["ashlar"] = thing_kit.bricks("city_ashlar", "#837e87", "#706b75", "#443f49", 24, 11)
    m["ashlar2"] = thing_kit.bricks("city_ashlar_dark", "#69656f", "#5b5761", "#38343e", 24, 9)
    for name, colour, dark, rough, shine in (("stone", "#7f7b85", "#312d36", .85, 0), ("stone2", "#4c4953", "#1d1a22", .85, 0), ("steel", "#74757f", "#22222b", .45, .5),
                                             ("water", "#1f6c78", "#0d343c", .12, .1), ("banner_green", "#39523c", "#17241b", .85, 0), ("banner_plum", "#373050", "#151122", .85, 0)):
        m[name] = kit.metal("city_" + name, colour, dark, rough, shine)
    m["clock"] = kit.glow("city_clock", "#f7ead0", .72)
    m["chalk"] = kit.glow("city_chalk", "#f2ead8", .5)
    m["brick_lump"] = kit.metal("city_brick_lump", "#9a5a41", "#4a2c22", .85, 0)


TOWER = {"centre": (0, 638 - 320 - FRONT * math.sin(TIP))}                    # row r of the picture is u = 638 - r - FRONT sin
OFFICE = {"centre": (0, 298 - 150 - 30 * math.sin(TIP))}
PITCH = 6
THINGS = {
    "clock_tower_site": (on(clock_tower, stage=None), PITCH, ("base",), TOWER),
    **{f"clock_tower_stage{i}": (on(clock_tower, stage=i), PITCH, ("base",), TOWER) for i in range(5)},
    "city_office": (city_office, PITCH, ("base",), OFFICE),
    "city_office_closed": (on(city_office, closed=True), PITCH, ("base",), OFFICE),
    "civic_site": (civic_site, 20, ("base",)),
    "civic_site_closed": (on(civic_site, closed=True), 20, ("base",)),
    "docks_gate": (docks_gate, 8, ("base",)),
    "docks_gate_closed": (on(docks_gate, closed=True), 8, ("base",)),
    "dressing_bandstand": (bandstand, 17, ("base",)),
    "dressing_fountain": (fountain, 19, ("base",)),
    "dressing_golem_statue": (golem_statue, 12, ("base",)),
    "dressing_banner_clock": (on(banner, cloth="banner_green", badge="clock"), 6, ("base",)),
    "dressing_banner_cog": (on(banner, cloth="banner_plum", badge="cog"), 6, ("base",)),
    "dressing_lamp_gas": (lamp_gas, 8, ("base",)),
    "dressing_lamp_gas_out": (on(lamp_gas, lit=False), 8, ("base",)),
    "dressing_lamp_twin": (lamp_twin, 8, ("base",)),
    "dressing_lamp_twin_out": (on(lamp_twin, lit=False), 8, ("base",)),
    "dressing_bench_iron": (bench_iron, 16, ("base",)),
    "dressing_bench_timber": (bench_timber, 18, ("base",)),
    "dressing_planter_lavender": (planter_lavender, 14, ("base",)),
    "dressing_planter_marigolds": (planter_marigolds, 14, ("base",)),
}
