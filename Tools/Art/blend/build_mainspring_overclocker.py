"""The Mainspring Overclocker in 3D, after its approved 2D sprite: a hunched brass watchmaker with a
loupe for an eye, a flyball governor on its head, a gauge on its chest, a copper apron, its
mainspring in a cage on its back, and three thin arms with tweezers, a hammer and a screwdriver.
Built and rendered by golem_kit.py."""
import math

import build_brass_presser as kit
from golem_kit import carried

NAME = "mainspring_overclocker"
HIP = 23
# a, b, c: each hand (x, fwd, z), then the way its tool points. balls: how far out and how high.
POSES = {
    "base":   dict(a=((-20, 9, 33), (0, .25, -1)), b=((21, 13, 41), (.5, .8, .1)), c=((15, 11, 21), (.05, .25, -1)), balls=(6, 78)),
    "idle_1": dict(a=((-20, 9, 33), (0, .25, -1)), b=((21, 13, 41), (.5, .8, .1)), c=((15, 11, 21), (.05, .25, -1)), balls=(7, 79), eye=2.6),
    "work_0": dict(a=((-21, 12, 52), (.2, .2, 1)), b=((21, 12, 54), (.1, -.1, 1)), c=((19, 11, 35), (0, .3, 1)), balls=(9.4, 83), lean=-3),
    "work_1": dict(a=((-7, 18, 24), (.25, .3, -1)), b=((9, 19, 26), (-.2, .5, -1)), c=((2, 17, 21), (.05, .25, -1)), balls=(10.8, 81), body=4, lean=10),
    "work_2": dict(a=((-16, 12, 33), (.1, .4, -1)), b=((18, 13, 44), (-.4, .8, .1)), c=((13, 12, 27), (.05, .3, -1)), balls=(8.2, 80), body=1),
    "stall":  dict(a=((-17.5, 8, 21), (0, .1, -1)), b=((17.5, 8, 20), (.25, .2, -1)), c=((13, 9, 16.5), (0, .1, -1)), balls=(2.2, 77), body=2, head=4, nod=20, eye=.05, lean=5),
    "carry":  dict(a=((-8, 15, 34), (.8, .5, .1)), b=((10, 15, 38), (-.7, .4, .5)), c=((10.5, 14, 29), (-.6, .6, -.2)), balls=(6, 78), step=5),
}


def model(k, root):
    k.mats["dial"] = kit.metal("overclocker_dial", "#f3ead8", "#a5988a", .5, 0)
    k.mats["needle"] = kit.glow("overclocker_needle", "#b8452c", .5)
    k.mats["spring"] = kit.metal("overclocker_spring", "#8f98a0", "#2c2a2e", .28, .8)
    parts = {}
    for side, s in (("l", 1), ("r", -1)):
        foot = parts["foot_" + side] = k.empty("stand_" + side, (s * 7.4, 1.5, 0), root)
        k.box(f"foot_{side}", "iron", (0, 1, 1.7), (7.6, 13, 3.4), foot, 1.3)
        k.box(f"foot_{side}_toe", "dark", (0, 6, 1.5), (8, 4, 3), foot, 1)
        parts["thigh_" + side] = k.limb(f"leg_{side}_thigh", "iron", 1.7, root)
        parts["shin_" + side] = k.limb(f"leg_{side}_shin", "iron", 1.5, root)
        parts["knee_" + side] = k.ball(f"leg_{side}_knee", "brass", (0, 0, 0), 2.6, root)

    body = parts["body"] = k.empty("body", (0, 0, HIP), root)
    k.tube("hip_plate", "dark", (0, -1, .6), 6.4, 3, body, bevel=.7)
    k.ball("egg", "brass", (0, -2.5, 13.6), 9.6, body, (.96, 1.06, 1.32))
    k.ring("egg_seam", "brass", (0, -2.5, 14.5), 9.6, .6, body)
    k.tube("collar", "dark", (0, 1, 26.6), 4.8, 3.6, body, top=4, bevel=.6, turn=(12, 0, 0))
    k.tube("gauge", "iron", (0, 6.4, 18.8), 5.4, 3, body, bevel=.6, turn=(82, 0, 0))
    k.ring("gauge_rim", "copper", (0, 7.9, 19), 4.9, .8, body, (82, 0, 0))
    k.tube("gauge_dial", "dial", (0, 7.7, 19), 4.5, .8, body, turn=(82, 0, 0))
    k.rod("gauge_needle", "needle", (-.5, 8.5, 18.3), (2.7, 8.3, 21.4), .6, body)
    k.ball("gauge_pin", "dark", (0, 8.5, 18.8), .9, body)
    k.box("apron_bib", "copper", (0, 7.2, 10.4), (14.6, 2, 8), body, .9, (6, 0, 0))
    k.box("apron", "copper", (0, 7.4, 2.8), (16.4, 2.2, 10.4), body, 1, (-3, 0, 0))
    k.box("apron_pocket", "copper", (0, 8.8, 3.4), (9, 1.4, 5), body, .5, (-3, 0, 0))
    k.box("apron_tie", "dark", (0, -1.6, 7.2), (19.4, 19.6, 1.4), body, .6)
    # The mainspring, wound flat in its cage.
    k.tube("cage_back", "dark", (0, -12.4, 15.6), 9.6, 2, body, bevel=.5, turn=(90, 0, 0))
    turns, n = 3.4, 90
    line = [(math.radians(360 * turns * i / n), 1.6 + 6.6 * i / n) for i in range(n + 1)]
    for i, ((a, r), (b, q)) in enumerate(zip(line, line[1:])):
        k.rod(f"spring_{i:02d}", "spring", (r * math.cos(a), -15, 15.6 + r * math.sin(a)), (q * math.cos(b), -15, 15.6 + q * math.sin(b)), .75, body)
    k.tube("spring_arbor", "brass", (0, -15.4, 15.6), 2, 4.6, body, bevel=.4, turn=(90, 0, 0))
    for f in (-13.4, -17.4):
        k.ring(f"cage_ring_{f}", "iron", (0, f, 15.6), 9.6, 1, body, (90, 0, 0))
    for i in range(6):
        a = math.radians(60 * i)
        k.rod(f"cage_post_{i}", "iron", (9.6 * math.cos(a), -12.6, 15.6 + 9.6 * math.sin(a)), (9.6 * math.cos(a), -17.8, 15.6 + 9.6 * math.sin(a)), .8, body)
    for i in range(3):
        a = math.radians(60 * i + 30)
        k.rod(f"cage_bar_{i}", "iron", (9.4 * math.cos(a), -18, 15.6 + 9.4 * math.sin(a)), (-9.4 * math.cos(a), -18, 15.6 - 9.4 * math.sin(a)), .65, body)
    for s in (1, -1):
        turn = (0, s * 24, 0)                              # a riveted cap that slopes off the shoulder
        k.tube(f"pauldron_{s}", "brass", (s * 12.6, -.5, 26), 5.4, 4.4, body, top=3.4, bevel=1.1, turn=turn)
        k.tube(f"pauldron_rim_{s}", "iron", (s * 11.8, -.5, 24.1), 5.9, 1.5, body, bevel=.5, turn=turn)

    head = parts["head"] = k.empty("head", (0, 0, 28.5), body)
    k.ball("head_ball", "brass", (0, 1.4, 8.4), 8, head)
    k.ring("head_seam", "dark", (0, 1.4, 8.8), 7.8, .55, head)
    k.tube("loupe", "dark", (-3.8, 8.6, 7.8), 5, 8, head, top=4.5, bevel=.6, turn=(90, 0, 0))
    k.ring("loupe_rim", "iron", (-3.8, 12.7, 7.8), 4.4, .8, head, (90, 0, 0))
    k.ball("eye", "eye", (-3.8, 12.4, 7.8), 4, head, (1, .8, 1))
    parts["glint"] = k.ball("eye_glint", "glint", (-5.3, 15, 9.5), .95, head, (1, .5, 1))
    k.tube("eye_small_rim", "dark", (4.4, 8, 8), 2.3, 2.6, head, turn=(90, 0, -16))
    k.ball("eye_small", "eye", (4.7, 9, 8), 1.6, head)
    k.tube("spindle_foot", "dark", (0, 1, 16.6), 2.6, 2.6, head, top=1.8, bevel=.3)

    gov = parts["governor"] = k.empty("governor", (0, 1, 0), head)
    gov.rotation_euler[2] = math.radians(45)
    k.rod("spindle", "dark", (0, 0, 16), (0, 0, 36), 1.05, gov)
    k.tube("spindle_cap", "iron", (0, 0, 36), 1.9, 2.6, gov, top=1, bevel=.3)
    parts["slider"] = k.tube("governor_slider", "brass", (0, 0, 20), 2, 2.4, gov, bevel=.4)
    for s in (1, -1):
        parts[f"ball_{s}"] = k.ball(f"governor_ball_{s}", "brass", (0, 0, 0), 3, gov)
        parts[f"link_{s}"] = k.limb(f"governor_link_{s}", "iron", .75, gov)
        parts[f"stay_{s}"] = k.limb(f"governor_stay_{s}", "iron", .65, gov)

    for n in "abc":
        parts["arm_" + n] = k.arm("arm_" + n, root, 1.75, elbow=2.3, joint="iron" if n == "c" else "brass")
        hand = parts["hand_" + n] = k.empty("hand_" + n, (0, 0, 0), root)          # z runs out along the tool
        k.ball(f"hand_{n}_fist", "brass", (0, 0, 0), 2.5, hand)
    a, b, c = (parts["hand_" + n] for n in "abc")
    k.tube("tweezers_grip", "brass", (0, 0, 2.6), 1.6, 4, a, bevel=.3)
    for s in (1, -1):
        k.rod(f"tweezers_leg_{s}", "iron", (s * .6, 0, 4), (s * 1.9, 0, 7.4), .75, a)
        k.rod(f"tweezers_tip_{s}", "iron", (s * 1.9, 0, 7.2), (s * .4, 0, 11.4), .7, a, top=.4)
    k.rod("hammer_handle", "copper", (0, 0, -2.5), (0, 0, 8), 1.1, b)
    k.box("hammer_head", "iron", (0, 0, 9), (10, 4.4, 4.4), b, .9)
    k.box("hammer_collar", "dark", (0, 0, 9), (3, 5, 5), b, .5)
    k.tube("driver_handle", "brass", (0, 0, 1.4), 1.9, 5.4, c, top=1.5, bevel=.5)
    k.rod("driver_shaft", "dark", (0, 0, 4), (0, 0, 10.6), .8, c)
    k.box("driver_tip", "iron", (0, 0, 10.8), (2, .7, 1.8), c, .1)
    return parts


def pose(p, parts, mats, name):
    s = POSES[name]
    drop, lean = s.get("body", 0), s.get("lean", 0)
    at = (0, 0, HIP - drop)
    p.put(parts["body"], at, (lean, 0, 0))
    p.put(parts["head"], (0, 0, 28.5 - s.get("head", 0)), (s.get("nod", 0) - lean * .7, 0, 0))
    for side, sign in (("l", 1), ("r", -1)):
        up = s.get("step", 0) if side == "r" else 0
        foot = (sign * 7.4, 1.5 + up * .6, up)
        hip, knee, ankle = (sign * 5, 0, HIP - drop), (sign * (8.4 + drop * .5), 2 + drop * .8 + up * .7, 13.5 - drop * .5 + up * .9), (sign * 7.4, 0 + up * .6, 3 + up)
        p.put(parts["foot_" + side], foot)
        p.put(parts["knee_" + side], knee)
        p.limb(parts["thigh_" + side], hip, knee)
        p.limb(parts["shin_" + side], knee, ankle)
    for n, root, upper, fore, bend in (("a", (-14, 0, 24), 13, 12, (-1, -.5, .3)), ("b", (14, 0, 24), 13, 12, (1, -.5, .3)), ("c", (8.4, 1, 10), 11, 10, (1, -.3, .1))):
        hand, way = s[n]
        p.arm(parts["arm_" + n], carried(at, lean, root), hand, upper, fore, bend)
        p.put(parts["hand_" + n], hand, aim=way)
    out, high = s["balls"]
    out, high = out * 1.414, high - 51.5                 # turned 45 degrees, so every view sees two balls
    top = 36
    for sign in (1, -1):
        ball = (sign * out, 0, high)
        p.put(parts[f"ball_{sign}"], ball)
        p.limb(parts[f"link_{sign}"], (sign * .6, 0, top if high < top - 4 else 21), ball)
        p.limb(parts[f"stay_{sign}"], (sign * .8, 0, 21 if high < top - 4 else top), ball)
    p.put(parts["slider"], (0, 0, 18.6 if name == "stall" else 20 + out * .15))
    p.put(parts["glint"], scale=(.001, .001, .001) if name == "stall" else (1, 1, 1))
    p.lamp(mats["eye"], .9 * s.get("eye", .5))
