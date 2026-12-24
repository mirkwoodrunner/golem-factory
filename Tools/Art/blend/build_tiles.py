"""Belts and pipes in 3D, seen from straight above and lit from there, because the game turns them
in quarter turns. One unit is one art pixel and the parts sit where the shaders expect them
(conveyor_flow, conduit_pulse, clockwork_gear). Built and rendered by thing_kit.py."""
import functools
import math

# x runs east and fwd south from the tile's centre; z is height.
ABOVE = {"centre": (0, 0), "above": True}


def chevron(k, name, x, f, turn, root, z=4.7):
    g = k.empty(name, (x, f, z), root)
    g.rotation_euler[2] = math.radians(turn)
    for s in (1, -1):
        k.box(f"{name}_{s}", "ochre", (-2.4, s * 2.5, 0), (7.2, 1.5, .8), g, .2, (0, 0, s * 45))


def rail(k, name, at, size, root):
    k.box(name, "ochre", at, size, root, 1)
    long = size[0] > size[1]
    for i in range(-2, 3):
        k.ball(f"{name}_rivet_{i}", "brass", (at[0] + (i * 16 if long else 0), at[1] + (0 if long else i * 16), at[2] + size[2] / 2), 1, root, (1, 1, .5))


def belt_tile(k, root):
    k.box("bed", "rubber2", (0, 0, 1), (96, 60, 2), root)
    for i in range(-6, 6):
        k.box(f"slat_{i}", "rubber" if i % 2 else "rubber2", (i * 8 + 4, 0, 3), (7.4, 56, 2.4), root, .9)
    for i in range(-2, 3):
        chevron(k, f"arrow_{i}", i * 16 - 3, 0, 0, root)
    for s in (1, -1):
        rail(k, f"rail_{s}", (0, s * 29.6, 5), (96, 4.8, 6), root)


def belt_corner(k, root, right=False):
    """In from the north and out to the east round the north-east corner; a right turn is its mirror."""
    m = 1 if right else -1
    px, pf = 32, 32 * m
    k.box("bed", "rubber2", (0, 0, 1), (64, 64, 2), root)
    for i in range(1, 11):
        inner = 1 + i * 6
        k.lathe(f"band_{i}", "rubber" if i % 2 else "rubber2", (px, pf, 0), [(inner, 1), (inner + .4, 4), (inner + 5.2, 4), (inner + 5.6, 1)], root, sides=96)
    for i in range(1, 4):                                                    # from the way in to the way out
        a = math.radians(22.5 * (2 * i - 1) * 2 / 3 + 7)
        k_at = (px - 32 * math.cos(a), pf - m * 32 * math.sin(a))
        chevron(k, f"arrow_{i}", *k_at, math.degrees(a) - 90 if not right else 90 - math.degrees(a), root)
    k.tube("pivot", "ochre", (px, pf, 4), 6.4, 8, root, bevel=1)
    k.tube("pivot_cap", "brass", (px, pf, 8), 3, 2, root, bevel=.6)
    rail(k, "rail_side", (-29.6, 0, 5), (4.8, 96, 6), root)
    rail(k, "rail_end", (0, -29.6 * m, 5), (96, 4.8, 6), root)


def belt_splitter(k, root):
    k.box("bed", "rubber2", (0, 0, 1), (64, 64, 2), root)
    k.box("plate", "steel_dark", (0, 0, 3), (56, 56, 3), root, 1)
    for i in range(-1, 2):
        for j in range(-1, 2):
            k.box(f"pad_{i}_{j}", "rubber" if (i + j) % 2 else "rubber2", (i * 18, j * 18, 4.4), (16.6, 16.6, 1.8), root, .8)
    for sx in (1, -1):
        for sy in (1, -1):
            k.box(f"bracket_{sx}_{sy}_a", "ochre", (sx * 26.4, sy * 29.6, 5.6), (10.6, 4.6, 5), root, .9)
            k.box(f"bracket_{sx}_{sy}_b", "ochre", (sx * 29.6, sy * 26.4, 5.6), (4.6, 10.6, 5), root, .9)
            k.ball(f"bracket_{sx}_{sy}_rivet", "brass", (sx * 29, sy * 29, 8), 1.4, root, (1, 1, .5))
    for i in range(4):
        a = math.radians(90 * i)
        chevron(k, f"arrow_{i}", 20.4 * math.cos(a) + 1, 20.4 * math.sin(a), -90 * i, root, 6)
    k.tube("hub_rim", "copper", (0, 0, 7), 13, 5, root, bevel=1)
    k.tube("hub", "hub", (0, 0, 9), 11.4, 4, root, bevel=1)
    k.tube("hub_pin", "bronze_flat", (0, 0, 11.6), 3.2, 1.6, root, bevel=.5)


SIDES = {"e": 0, "n": 90, "w": 180, "s": -90}


def arm(k, name, side, root, body, flange, start=0.0):
    """Dead centre, not half a pixel aside as the drawn pipes are, so turned pieces meet without a step."""
    g = k.empty(name, (0, 0, 12), root)
    g.rotation_euler[2] = math.radians(SIDES[side])
    k.tube(name + "_pipe", body, ((44 + start) / 2, 0, 0), 11, 44 - start, g, turn=(0, 90, 0))
    k.tube(name + "_flange", flange, (26.5, 0, 0), 16, 5, g, bevel=.9, turn=(0, 90, 0))
    for s in (1, -1):
        k.ball(f"{name}_bolt_{s}", "brass", (26.5, s * 11.6, 11), 1.3, g)


def pipe(k, root, sides, hot=False, gauge=False):
    body, flange = ("hot", "fire_soft") if hot else ("bronze", "bronze_dark")
    for s in sides:
        arm(k, "arm_" + s, s, root, body, flange, 0 if sides == "ew" else 6)
    if sides == "ew":
        return
    k.box("fitting", "hot_box" if hot else "bronze_mid", (0, 0, 13), (28, 28, 24), root, 2.4)
    for sx in (1, -1):
        for sy in (1, -1):
            k.ball(f"fitting_bolt_{sx}_{sy}", "brass", (sx * 10, sy * 10, 25), 1.5, root, (1, 1, .6))
    if gauge:
        k.box("cap", "bronze_flat", (-17, 0, 12), (10, 35, 26), root, 1.6)
        for s in (1, -1):
            k.ball(f"cap_bolt_{s}", "brass", (-17, s * 13, 25), 1.5, root, (1, 1, .6))
        k.tube("gauge", "steel_dark", (0, -3.5, 27), 8.4, 5, root, bevel=1)
        k.tube("gauge_dial", "dial", (0, -3.5, 29.6), 6.4, .8, root)
        k.rod("gauge_hand", "needle", (0, -3.5, 30.6), (3.4, -7, 30.6), .7, root)


def crossing(k, root, hot=False):
    for s in (1, -1):
        k.tube(f"stub_{s}", "hot" if hot else "bronze", (s * 34, 0, 12), 11, 14, root, turn=(0, 90, 0))
        k.box(f"port_{s}", "steel_dark", (s * 25, 0, 12), (6, 33, 24), root, 1.2)
        if hot:
            k.box(f"port_{s}_glow", "hot", (s * 27.6, 0, 12), (1.4, 31, 23), root, .4)
        for j in (1, -1):
            k.ball(f"port_{s}_bolt_{j}", "brass", (s * 24.6, j * 12, 24), 1.3, root, (1, 1, .6))


def tones(m):
    import build_brass_presser as kit
    for name, colour, dark, rough, shine in (("bronze", "#c98a3e", "#56310f", .34, .45), ("bronze_mid", "#99682c", "#472a0e", .75, .1), ("bronze_dark", "#83562a", "#38200d", .45, .4),
                                             ("bronze_flat", "#6f4a24", "#33200e", .75, .1), ("hub", "#c49544", "#6b4a1c", .7, .1), ("rubber", "#47485a", "#17171f", .75, 0), ("rubber2", "#343543", "#101016", .75, 0),
                                             ("steel_dark", "#5b5b66", "#1c1b21", .45, .4), ("needle", "#2b2024", "#120c0e", .6, 0)):
        m[name] = kit.metal("tile_" + name, colour, dark, rough, shine)
    m["hot_box"] = kit.glow("tile_hot_box", "#ff9a2e", .1)
    node = next(n for n in m["hot_box"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs
    node["Base Color"].default_value, node["Roughness"].default_value = kit.linear("#c98434"), .8
    m["fire_soft"] = kit.glow("tile_fire_soft", "#ff8a24", .3)
    node = next(n for n in m["fire_soft"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs
    node["Base Color"].default_value = kit.linear("#e08630")


on = functools.partial
THINGS = {
    "belt_tile": (belt_tile, 90, ("base",), ABOVE),
    "belt_tile_corner_left": (belt_corner, 90, ("base",), ABOVE),
    "belt_tile_corner_right": (on(belt_corner, right=True), 90, ("base",), ABOVE),
    "belt_splitter": (belt_splitter, 90, ("base",), ABOVE),
}
for heat, tail in ((False, ""), (True, "_hot")):
    for piece, sides in (("", "ew"), ("_corner", "ne"), ("_tee", "nes"), ("_cross", "nesw"), ("_end", "e")):
        THINGS["steam_pipe" + piece + tail] = (on(pipe, sides=sides, hot=heat, gauge=piece == "_end"), 90, ("base",), ABOVE)
    THINGS["steam_pipe_crossing" + tail] = (on(crossing, hot=heat), 90, ("base",), ABOVE)
