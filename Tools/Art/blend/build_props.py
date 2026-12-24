"""The workshop's props and walls in 3D, after today's sprites. Built and rendered by thing_kit.py."""
import math
import random


def prop_barrel(k, root):
    k.barrel("barrel", (0, 0, 0), 19, 50, root)
    k.tube("bung", "pine", (5, -3, 49.4), 2.4, 1.4, root, bevel=.3)


def prop_crate(k, root):
    k.planks("boards", ("pine", "wood", "wood2", "wood"), (0, 0, 25), (50, 34, 48), 4, root, "x")
    for z in (4.6, 45.4):
        for s in (1, -1):
            k.box(f"rail_{z}_{s}", "pine", (0, s * 17, z), (54, 2.6, 8.6), root, .8)
            k.box(f"end_{z}_{s}", "pine", (s * 25.8, 0, z), (2.6, 34, 8.6), root, .8)
    k.box("lid", "wood", (0, 0, 49), (50, 32, 2), root, .6)
    for sx in (1, -1):
        for z, up in ((4.6, 1), (45.4, -1)):
            k.box(f"bracket_{sx}_{z}", "steel", (sx * 23.6, 18.5, z), (6, 1.2, 6.6), root, .5)
            k.box(f"bracket_arm_{sx}_{z}", "steel", (sx * 25, 18.5, z + up * 5), (3, 1.2, 6), root, .4)
            k.ball(f"bracket_nail_{sx}_{z}", "brass", (sx * 23.4, 19.2, z), 1, root)


def prop_hearth(k, root):
    for s in (1, -1):
        k.box(f"pier_{s}", "brick", (s * 20.5, 0, 24), (14, 20, 48), root, .4)
    k.box("breast", "brick", (0, 0, 41.6), (54, 20, 14), root, .4)
    k.box("back", "brick_dark", (0, -8.4, 18), (30, 3, 36), root)
    opening = [(13.4 * math.cos(math.radians(a)), 20.6 + 13.4 * math.sin(math.radians(a))) for a in range(0, 181, 12)]
    k.cutout("shoulders", "brick", (0, 7.6, 0), [(-14, 20.6), (-14, 36), (14, 36), (14, 20.6)] + opening, 4, root, 0)
    for i in range(7):                                                       # the arch
        a = math.radians(-66 + 22 * i)
        k.box(f"arch_{i}", "stone", (15 * math.sin(a), 9.6, 20.6 + 15 * math.cos(a)), (6, 3, 5), root, .6, (0, math.degrees(a), 0))
    k.box("mantle", "pine", (0, 2, 50), (57, 26, 4), root, 1)
    k.box("mantle_under", "wood", (0, 1, 47), (53, 23, 2.4), root, .6)
    k.box("hearthstone", "stone2", (0, 4, 1.2), (56, 28, 2.4), root, .6)
    k.fire("fire", (0, 1.5, 6.4), 23, 21, root, 5, sparks=4)
    rnd = random.Random(4)
    for i in range(22):                                                      # the bed of coals, some of them alight
        x = rnd.uniform(-11, 11)
        k.lump(f"coal_{i}", ("embers_low", "soot", "embers_low")[i % 3], (x, rnd.uniform(-3, 8.5), 3.2 + rnd.uniform(0, 1.4)), rnd.uniform(1.1, 1.9), root, 80 + i)
    for i, (x, f, z, tilt, turn) in enumerate(((-4.8, 5.4, 4.6, 78, 16), (5.4, 4.6, 4.8, 101, -18), (.6, 8.4, 6, 86, 4))):
        k.tube(f"log_{i}", "wood3", (x, f, z), 2.1, 15, root, bevel=.5, turn=(0, tilt, turn), sides=14)
        k.tube(f"log_{i}_ends", "pine", (x, f, z), 1.6, 15.5, root, turn=(0, tilt, turn), sides=14)
    k.ball("pot", "dark", (0, 1, 28.6), 6.2, root, (1.15, 1, .72))
    k.ring("pot_rim", "steel", (0, 1, 31.4), 5.8, .8, root)
    k.rod("pot_chain", "steel", (0, 1, 32), (0, 1, 38), .8, root)


def prop_shelf(k, root):
    for s in (1, -1):
        k.box(f"side_{s}", "wood", (s * 24, 0, 27.5), (3.6, 15, 55), root, .8)
    k.box("back", "wood3", (0, -6, 27), (46, 1.6, 53), root, .3)
    for z in (11, 27, 43, 53):
        k.box(f"board_{z}", "pine" if z < 50 else "wood", (0, 0, z), (48, 15, 2.4), root, .6)
    for i in range(4):
        x = -15 + i * 10
        k.tube(f"jar_{i}", "aether", (x, 1, 47.6), 3.3, 6.6, root, bevel=1)
        k.tube(f"jar_{i}_lid", "brass", (x, 1, 51), 3.4, 1.4, root, bevel=.4)
    for i in range(3):
        k.box(f"tin_{i}", "brass", (-13.6 + i * 13.6, 1, 31.6), (11, 9, 6.4), root, 1)
        k.box(f"tin_{i}_label", "cream", (-13.6 + i * 13.6, 5.7, 31.4), (5, .5, 3), root, .2)
    for i in range(2):
        k.crate(f"box_{i}", (-9 + i * 18, 1, 12.2), (16.4, 10, 10), root, n=2, mats=("wood2",))
    for i, (x, r) in enumerate(((-15, 3), (-7, 2.4))):
        k.cog(f"cog_{i}", ("brass", "copper")[i], (x, 5, 3.4), r + 1, 1.6, root)
    k.tube("roll", "cream", (10, 2, 3), 2.8, 18, root, bevel=.4, turn=(0, 90, 0))


def prop_tool_rack(k, root):
    k.box("board", "wood3", (0, 0, 16), (44, 2, 28), root, .3)
    for z in (1.6, 30.4):
        k.box(f"rail_{z}", "wood", (0, .8, z), (47, 4, 3.4), root, .9)
    for s in (1, -1):
        k.box(f"stile_{s}", "wood", (s * 22, .8, 16), (3.4, 4, 31), root, .9)
    k.box("saw", "iron", (-9.6, 2.4, 23.4), (13, .9, 5), root, .2, (0, -4, 0))
    k.box("saw_grip", "pine", (-17.4, 2.6, 23.6), (4, 2, 6), root, .9)
    for i in range(6):
        k.box(f"saw_tooth_{i}", "iron", (-14.6 + i * 2, 2.4, 20.7), (1.2, .8, 1.2), root, 0, (0, 45, 0))
    for x, head in ((4, "steel"), (12, "copper")):                           # two hammers
        k.rod(f"hammer_{x}", "pine", (x, 3, 9), (x, 3, 25), .9, root)
        k.box(f"hammer_{x}_head", head, (x, 3.2, 25.4), (6.4, 3, 3), root, .6)
    k.ring("rope", "ochre", (-9.6, 3, 9.8), 5, 1.4, root, (90, 0, 0))
    k.ring("rope_in", "pine", (-9.6, 3.4, 9.8), 3, 1, root, (90, 0, 0))
    for i in range(3):
        x = 15.6 + i * 2.5
        k.rod(f"chisel_{i}", "iron", (x, 2.6, 6), (x, 2.6, 11.4), .7, root)
        k.rod(f"chisel_{i}_grip", ("wood", "copper", "brass")[i], (x, 2.6, 11.4), (x, 2.6, 15.6), 1.05, root)


def prop_workbench(k, root):
    k.planks("top", ("pine", "wood", "pine"), (0, 0, 32), (55, 23, 4.6), 1, root)
    for i in range(3):
        k.box(f"top_board_{i}", ("pine", "wood", "pine")[i], (0, -7.7 + i * 7.7, 34), (55, 7.2, 1.6), root, .5)
    for sx in (1, -1):
        for sy in (1, -1):
            k.rod(f"leg_{sx}_{sy}", "wood", (sx * 24, sy * 9, 0), (sx * 21, sy * 7, 31), 2.9, root)
        k.box(f"brace_{sx}", "wood2", (sx * 22.6, 0, 11), (3, 15, 3), root, .6)
    k.box("stretcher", "wood2", (0, 0, 11.4), (44, 9, 2.6), root, .6)
    k.box("vice", "steel", (-19, 2, 38), (10, 8, 6.4), root, 1)
    k.box("vice_jaw", "dark", (-12.6, 2, 38.6), (2.6, 8, 7), root, .6)
    k.rod("vice_screw", "brass", (-12, 2, 37.6), (-7, 2, 37.6), 1, root)
    k.cog("cog", "brass", (0, 3, 35.8), 5, 1.7, root, turn=(0, 0, 9))
    k.box("tin", "deep", (12, 0, 37.4), (8, 7, 5), root, .8)
    k.box("plan", "cream", (20.6, 3, 35.2), (9.6, 11, .8), root, .2, (0, 0, -12))
    k.crate("under_a", (-9, 0, 12.6), (12, 9, 8), root, n=2, mats=("wood2",))
    k.barrel("under_b", (8.6, 0, 12.6), 5, 10, root, staves=10)


def wall(k, root, lamp=False):
    """Three lengths of wall, so the one in the picture joins its neighbours without a seam."""
    k.box("brickwork", "brick_dark", (0, -4, 66), (192, 8, 60), root)
    k.box("dado", "wall_wood2", (0, -4, 17), (192, 9, 36), root)
    k.box("dado_rail", "wall_rail", (0, .4, 35.4), (192, 3, 2.4), root, .7)
    k.box("skirting", "stone2", (0, .8, 1.4), (192, 3.4, 3.4), root, .8)
    for i in (-1, 0, 1):
        k.box(f"stile_{i}", "wall_wood2", (i * 64 - 32, .6, 18), (7, 2, 32), root, .6)
        k.box(f"panel_{i}", "wall_wood", (i * 64, .3, 17), (50, 2, 23), root, 1.2)
        for j in (-1, 0, 1):
            k.box(f"panel_{i}_groove_{j}", "wall_wood2", (i * 64 + j * 12.6, 1.2, 17), (.8, .5, 21), root)
    if lamp:
        k.box("sconce", "brass", (0, .8, 66), (6, 2, 10), root, 1)
        k.pipe("sconce_arm", "brass", [(0, 1, 64), (0, 6, 62), (0, 6, 65)], .9, root)
        k.tube("sconce_cup", "copper", (0, 6, 66), 2.2, 2.4, root, top=3.6, bevel=.4)
        k.ball("sconce_flame", "lamp", (0, 6, 71), 4, root, (.9, .9, 1.35))
        k.tube("sconce_cap", "brass", (0, 6, 77), 3.6, 2, root, top=1, bevel=.3)
        import bpy
        from thing_kit import P
        light = bpy.data.lights.new("sconce_light", "POINT")
        light.energy, light.color, light.shadow_soft_size = 1.6, (1, .66, .3), .05
        o = bpy.data.objects.new("sconce_light", light)
        k.col.objects.link(o)
        o.parent, o.location = root, P(0, 10, 71)


def wall_lamp(k, root):
    wall(k, root, True)


def wall_corner_post(k, root):
    k.box("post_back", "wall_wood2", (0, -4, 48), (60, 8, 100), root)
    for s in (1, -1):
        k.box(f"cheek_{s}", "wall_wood", (s * 18.6, 0, 48), (12.4, 6, 100), root, 1)
    k.box("post", "wood3", (0, 3, 48), (24, 10, 100), root, 2)
    k.box("post_groove", "wall_wood", (0, 8, 48), (13, 1, 100), root, .4)
    k.box("band", "wall_rail", (0, 4, 32), (60, 13, 3.4), root, .8)
    for z in (12, 60, 84):
        for s in (1, -1):
            k.ball(f"stud_{z}_{s}", "brass", (s * 9, 8, z), 1.4, root)


THINGS = {
    "prop_barrel": (prop_barrel, 14, ("base",)),
    "prop_crate": (prop_crate, 8, ("base",)),
    "prop_hearth": (prop_hearth, 6, ("base",)),
    "prop_shelf": (prop_shelf, 6, ("base",)),
    "prop_tool_rack": (prop_tool_rack, 0, ("base",)),
    "prop_workbench": (prop_workbench, 14, ("base",)),
    "wall_segment_nw": (wall, 0, ("base",), {"centre": (0, 48)}),
    "wall_segment_nw_lamp": (wall_lamp, 0, ("base",), {"centre": (0, 48)}),
    "wall_corner_post": (wall_corner_post, 0, ("base",), {"centre": (0, 48)}),
}
