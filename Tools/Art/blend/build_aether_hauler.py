"""The Aether Hauler in 3D, after its approved 2D sprite: a stocky creature in cream armour on two
caterpillar treads, a helmet with a teal headlamp, holding up the mahogany crate of Aether
crystals on its back. Built and rendered by golem_kit.py."""
import math

import build_brass_presser as kit
from golem_kit import carried

NAME = "aether_hauler"
HULL = 27
GRIP = (20.8, 1.6, 46)
# crate: how far it rises, slides forward and tips. jump: the crystals' own rise. hands: from GRIP unless given.
POSES = {
    "base":   dict(),
    "idle_1": dict(eye=2.6, jump=.8),
    "work_0": dict(body=3.5, crate=(-2.5, 0, 0)),
    "work_1": dict(body=-1, crate=(3.6, -1, -7), jump=.8),
    "work_2": dict(crate=(2, 0, -2), jump=.4),
    "stall":  dict(body=4, crate=(-5, 0, 0), hands=(21, 8, 26.5), nod=16, eye=.05, jump=-1),
    "carry":  dict(hands=(9, 15.5, 29.5), body=1),
}


def model(k, root):
    m = k.mats
    m["cream"] = kit.metal("hauler_cream", "#ead9c2", "#8d705c", .42, .05)
    m["wood"] = kit.metal("hauler_wood", "#74462f", "#2e180f", .6, 0)
    m["wood2"] = kit.metal("hauler_wood_b", "#633a28", "#27140d", .6, 0)
    m["crystal"] = kit.glow("hauler_crystal", "#2fa79b", .16)
    node = next(n for n in m["crystal"].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    node.inputs["Base Color"].default_value = kit.linear("#2b8d86")
    node.inputs["Roughness"].default_value = .18
    parts = {}

    R, HALF, Z = 9.6, 14.5, 10.6                                       # a tread: its end radius, half its straight run, its axle
    for side, s in (("l", 1), ("r", -1)):
        t = k.empty("tread_" + side, (s * 21, 0, 0), root)
        k.box(f"foot_{side}_belt", "dark", (0, 0, Z), (11.8, HALF * 2, R * 2), t, .4)
        for f in (HALF, -HALF):
            k.tube(f"foot_{side}_end_{f}", "dark", (0, f, Z), R, 12.6, t, bevel=.6, turn=(0, 90, 0))
        path = 4 * HALF + 2 * math.pi * R
        for i in range(26):
            d = path * i / 26
            if d < 2 * HALF:
                f, z, a = -HALF + d, R, 0
            elif d < 2 * HALF + math.pi * R:
                a = (d - 2 * HALF) / R
                f, z = HALF + R * math.sin(a), R * math.cos(a)
            elif d < 4 * HALF + math.pi * R:
                f, z, a = HALF - (d - 2 * HALF - math.pi * R), -R, math.pi
            else:
                a = math.pi + (d - 4 * HALF - math.pi * R) / R
                f, z = -HALF + R * math.sin(a), R * math.cos(a)
            k.box(f"foot_{side}_cleat_{i:02d}", "iron", (0, f, Z + z), (13.6, 2.5, 1.9), t, .5, (math.degrees(a), 0, 0))
        for f, r in ((-HALF, 5.6), (-4.6, 3.6), (4.6, 3.6), (HALF, 5.6)):
            for face in (1, -1):
                k.tube(f"wheel_{side}_{f}_{face}", "brass", (face * 6.6, f, Z), r, 1.6, t, bevel=.4, turn=(0, 90, 0))
                k.tube(f"wheel_{side}_{f}_{face}_well", "dark", (face * 7.3, f, Z), r * .62, .6, t, turn=(0, 90, 0))
                k.ball(f"wheel_{side}_{f}_{face}_hub", "brass", (face * 7.4, f, Z), r * .36, t)
        k.box(f"fender_{side}", "copper", (0, 0, 22.4), (15, 53, 2.6), t, .9)
        for f in (-22, 22):
            k.ball(f"fender_{side}_rivet_{f}", "brass", (0, f, 23.8), 1.1, t, (1, 1, .6))
        parts["post_" + side] = k.limb(f"post_{side}", "iron", 1.3, root)
    k.tube("axle", "dark", (0, 0, 12), 2.6, 32, root, turn=(0, 90, 0))
    k.box("axle_block", "iron", (0, 0, 13), (9, 12, 6), root, 1.4)
    k.tube("column", "dark", (0, 0, 17), 3.4, 8, root)

    body = parts["body"] = k.empty("body", (0, 2, HULL), root)
    k.ball("hull", "cream", (0, 0, .6), 13, body, (1, 1.06, 1))
    k.tube("hull_band", "copper", (0, 0, -4.4), 12.9, 2.8, body, top=13.2, bevel=.7)
    for i in range(12):
        a = math.radians(30 * i + 15)
        k.ball(f"hull_rivet_{i}", "brass", (13.1 * math.sin(a), 13.1 * math.cos(a), -4.4), .75, body)
    k.box("hull_plate", "brass", (0, 11.6, 2), (8.6, 2, 5.6), body, .7, (-12, 0, 0))
    for z in (.8, 2.8):
        k.box(f"hull_plate_slot_{z}", "dark", (0, 12.7, z), (6, .6, .8), body, .1, (-12, 0, 0))

    head = parts["head"] = k.empty("head", (0, 11, 11), body)
    k.tube("neck", "dark", (0, -4, -1), 4.6, 9, head, turn=(50, 0, 0))
    k.box("face", "dark", (0, 0, 1), (13.4, 14, 8.4), head, 2.4)
    for s in (1, -1):
        k.box(f"eye_{s}", "eye", (s * 3.2, 7.2, 2), (3.8, 1.2, 3), head, .5)
    for x in (-2.6, 0, 2.6):
        k.box(f"jaw_slot_{x}", "iron", (x, 7.1, -1.5), (1.1, .5, 1.3), head, .2)
    k.dome("helmet", "cream", (0, -.6, 5.2), 9, head, (1, 1.12, 1))
    k.tube("helmet_brim", "copper", (0, .4, 5), 10.2, 1.7, head, top=9.6, bevel=.6)
    k.box("helmet_ridge", "cream", (0, -2, 13.6), (2, 9, 1.8), head, .7)
    k.tube("lamp", "brass", (0, 8.4, 9.6), 4.1, 4.4, head, top=4.5, bevel=.6, turn=(90, 0, 0))
    k.ball("lamp_glass", "eye", (0, 10.2, 9.6), 3.5, head, (1, .6, 1))
    parts["glint"] = k.ball("lamp_glint", "glint", (-1.2, 12.1, 10.9), .8, head, (1, .5, 1))

    crate = parts["crate"] = k.empty("crate", (0, -12, 32), root)
    W, D, H = 44, 23, 39
    k.box("crate_core", "wood2", (0, 0, H / 2), (W - 2, D - 2, H - 1), crate, .3)
    for i in range(6):
        z = 3.4 + i * 6.45
        k.box(f"crate_plank_{i}", "wood" if i % 2 else "wood2", (0, 0, z), (W, D, 5.8), crate, .7)
    for sx in (1, -1):
        for sf in (1, -1):
            k.box(f"crate_post_{sx}_{sf}", "iron", (sx * (W / 2 - 1.2), sf * (D / 2 - 1.2), H / 2), (3.4, 3.4, H), crate, .6)
            for z in (1.2, H - 1.2):
                k.box(f"crate_corner_{sx}_{sf}_{z}", "brass", (sx * (W / 2 - 1.3), sf * (D / 2 - 1.3), z), (4.6, 4.6, 3.8), crate, .8)
    for sf in (1, -1):
        k.box(f"crate_rim_{sf}", "brass", (0, sf * (D / 2 - .4), H), (W - 3, 1.8, 1.8), crate, .5)
    for sx in (1, -1):
        k.box(f"crate_rim_side_{sx}", "brass", (sx * (W / 2 - .4), 0, H), (1.8, D - 3, 1.8), crate, .5)
    k.box("crate_badge", "brass", (0, -D / 2 - .4, 21), (12, 1.6, 10), crate, .8)
    k.tube("crate_badge_mark", "crystal", (0, -D / 2 - .2, 21), 2.3, 7, crate, top=1.4, sides=6)
    stones = parts["stones"] = k.empty("crystals", (0, 0, H - 2), crate)
    for i, (x, f, r, h, tx, ty) in enumerate(((-12.5, 1, 2.6, 8, 6, -14), (-6.5, -3, 2.4, 6.4, -8, -8), (-1.5, 1, 3.4, 13, 0, -2),
                                              (5, -3, 2.8, 8.6, -6, 7), (8.6, 3, 2.7, 10.2, 8, 9), (15.4, -1, 2.3, 6.2, 0, 17))):
        c = k.empty(f"crystal_{i}", (x, f, 0), stones)
        c.rotation_euler = [math.radians(v) for v in (tx, ty, i * 23)]
        k.tube(f"crystal_{i}_stem", "crystal", (0, 0, h / 2 - 1), r * .86, h + 2, c, top=r, sides=6)
        k.tube(f"crystal_{i}_point", "crystal", (0, 0, h + r * .55), r, r * 1.1, c, top=.25, sides=6)

    for side, s in (("l", 1), ("r", -1)):
        parts["arm_" + side] = k.arm("arm_" + side, root, 2.5, elbow=3)
        parts["hand_" + side] = k.ball("hand_" + side, "brass", (0, 0, 0), 3.5, root, (1, 1, 1.05))
    return parts


def pose(p, parts, mats, name):
    s = POSES[name]
    at = (0, 2, HULL - s.get("body", 0))
    up, along, tip = s.get("crate", (0, 0, 0))
    p.put(parts["body"], at)
    p.put(parts["head"], turn=(s.get("nod", 0), 0, 0))
    crate = (0, -12 + along, 32 + up)
    p.put(parts["crate"], crate, (tip, 0, 0))
    p.put(parts["stones"], (0, 0, 37 + s.get("jump", 0)))
    for side, sign in (("l", 1), ("r", -1)):
        if "hands" in s:
            x, f, z = s["hands"]
            hand, bend = (sign * x, f, z), (sign, -.5, .2)
        else:
            hand, bend = carried(crate, tip, (sign * GRIP[0], GRIP[1] + 12, GRIP[2] - 32)), (sign, .5, -.6)
        p.arm(parts["arm_" + side], carried(at, 0, (sign * 11.8, 2.5, 6)), hand, 9, 9, bend)
        p.put(parts["hand_" + side], hand)
        p.limb(parts["post_" + side], (sign * 17, -21, 23), carried(crate, tip, (sign * 17, -9, 1)))
    p.put(parts["glint"], scale=(.001, .001, .001) if name == "stall" else (1, 1, 1))
    p.lamp(mats["eye"], .9 * s.get("eye", .5))
