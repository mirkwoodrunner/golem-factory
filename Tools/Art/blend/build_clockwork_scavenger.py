"""The Clockwork Scavenger in 3D, after its approved 2D sprite: a rickety copper bulb on a tripod,
one big eye, a scrap bin on its back, and a long arm ending in a brass grabber claw on its right.
Built and rendered by golem_kit.py."""
import math

from golem_kit import carried

NAME = "clockwork_scavenger"
HIP = 28
# body: how far it drops. claw and hand: where they are (x, fwd, z). open: the claw's fingers, degrees.
POSES = {
    "base":   dict(claw=(-21, 11, 23), hand=(20, 6, 26), open=16),
    "idle_1": dict(claw=(-21, 11, 23), hand=(20, 6, 26), open=16, eye=2.6),
    "work_0": dict(claw=(-19.5, 20, 16), hand=(21, 2, 30), open=42, body=3, lean=9, nod=6),
    "work_1": dict(claw=(-19.5, 18, 11), hand=(21, 2, 28), open=-6, body=4, lean=12, nod=8),
    "work_2": dict(claw=(-15, 16, 30), hand=(20, 5, 26), open=-6, body=1, lean=2, load=True),
    "stall":  dict(claw=(-17, 10, 17), hand=(18, 7, 20), open=4, body=5, lean=8, nod=20, eye=.05),
    "carry":  dict(claw=(-6, 15, 32), hand=(9, 14, 31), open=10, step=5),
}


def model(k, root):
    parts = {}
    for name, x, f in (("l", 20, 10), ("r", -20, 10), ("back", 0, -18)):
        foot = parts["foot_" + name] = k.empty("stand_" + name, (x, f, 0), root)
        k.tube(f"foot_{name}", "iron", (0, 0, 1.6), 5.4, 3.2, foot, top=4, bevel=.7)
        k.tube(f"leg_{name}_ankle", "dark", (0, 0, 4), 2.4, 3, foot)
        parts["thigh_" + name] = k.limb(f"leg_{name}_thigh", "iron", 2.5, root)
        parts["shin_" + name] = k.limb(f"leg_{name}_shin", "iron", 2.0, root)
        parts["knee_" + name] = k.ball(f"leg_{name}_knee", "copper", (0, 0, 0), 3.7, root)

    body = parts["body"] = k.empty("body", (0, 0, HIP), root)
    k.tube("hip_plate", "iron", (0, 0, 0), 8.6, 3.4, body, top=6.5, bevel=.8)
    k.ball("kettle", "copper", (0, 0, 12), 10.8, body, (1, 1, 1.04))
    k.tube("kettle_band", "brass", (0, 0, 10.6), 11.3, 3, body, bevel=.7)
    for i in range(10):
        a = math.radians(36 * i + 18)
        k.ball(f"kettle_band_rivet_{i}", "dark", (11.3 * math.sin(a), 11.3 * math.cos(a), 10.6), .8, body)
    k.box("grille", "dark", (0, 9.2, 17), (9, 3, 6), body, .8, (-24, 0, 0))
    for x in (-2.8, 0, 2.8):
        k.box(f"grille_slot_{x}", "soot", (x, 10.6, 17.3), (1.5, 1, 4.4), body, .3, (-24, 0, 0))
    k.tube("neck", "iron", (0, 0, 25.5), 4, 8, body)
    k.ring("neck_ring", "brass", (0, 0, 23.4), 5, 1.2, body)

    # The scrap bin, and what it has found so far.
    k.box("bin", "iron", (0, -14.6, 17.5), (21, 11, 22), body, 1.2)
    k.box("bin_panel", "dark", (0, -20, 17), (12, 1, 17), body, .5)
    for x in (-8.4, 8.4):
        k.box(f"bin_strap_{x}", "brass", (x, -14.6, 17.5), (2, 11.8, 22.4), body, .5)
    k.box("bin_rim", "brass", (0, -14.6, 28.4), (22.4, 12.4, 2.2), body, .7)
    k.box("bin_dark", "soot", (0, -14.6, 29.4), (19, 9, .8), body, .2)
    k.ring("scrap_cog", "brass", (-5, -15, 31), 3.2, 1.3, body, (70, 0, 25))
    for i in range(8):
        a = math.radians(45 * i)
        k.box(f"scrap_cog_tooth_{i}", "brass", (-5 + 4.7 * math.cos(a), -15, 31 + 4.7 * math.sin(a)), (1.7, 1.7, 1.7), body, .3, (0, 45 * i, 0))
    k.rod("scrap_pipe", "copper", (3, -13, 27), (6.5, -16, 35.5), 2.3, body)
    k.rod("scrap_pipe_hole", "soot", (6.3, -15.8, 35.1), (6.6, -16.1, 35.8), 1.7, body)
    k.box("scrap_plate", "iron", (1, -17, 30), (6, 1.4, 6), body, .4, (12, 28, 10))

    head = parts["head"] = k.empty("head", (0, 0, 28.5), body)
    k.ball("head_bulb", "copper", (0, 0, 8.8), 10.6, head)
    k.ring("head_seam", "copper", (0, -1, 8.8), 10.5, .7, head, (90, 0, 0))
    k.tube("eye_barrel", "dark", (0, 10, 8.4), 8.4, 7, head, top=7.8, bevel=.8, turn=(90, 0, 0))
    k.ring("eye_rim", "copper", (0, 13.4, 8.4), 7.4, 1.1, head, (90, 0, 0))
    k.ball("eye", "eye", (0, 13.2, 8.4), 6.9, head, (1, .72, 1))   # bulges, so it shows from the side
    parts["glint"] = k.ball("eye_glint", "glint", (-2.7, 17.1, 11), 1.35, head, (1, .5, 1.15))
    for i in range(6):
        a = math.radians(60 * i + 30)
        k.ball(f"eye_rivet_{i}", "brass", (7.6 * math.sin(a), 14.2, 8.4 + 7.6 * math.cos(a)), .9, head)
    k.tube("horn", "brass", (-12, 0, 5.5), 2.6, 4.6, head, top=4.2, bevel=.6, turn=(0, -90, 0))
    k.tube("horn_mouth", "soot", (-14.4, 0, 5.5), 3.2, .3, head, turn=(0, -90, 0))
    k.box("ear", "copper", (11.6, 0, 6.5), (4, 7, 9.5), head, 1.4)
    k.box("back_vent", "dark", (0, -9.6, 10), (11, 3, 7), head, 1)
    for z in (8.2, 10, 11.8):
        k.box(f"back_vent_slat_{z}", "iron", (0, -11.1, z), (9, .8, .9), head, .2)
    k.tube("antenna_root", "iron", (3, -3, 18.6), 1.8, 2.4, head)
    k.rod("antenna", "dark", (3, -3, 18), (8.6, -8, 27.5), .9, head)
    k.ball("antenna_ball", "brass", (8.8, -8.2, 28), 2.4, head)

    parts["claw_arm"] = k.arm("claw_arm", root, 2.5)
    parts["hand_arm"] = k.arm("hand_arm", root, 2.1, elbow=2.8)
    parts["hand"] = k.ball("hand", "brass", (0, 0, 0), 3.4, root, (.9, 1, 1.15))
    claw = parts["claw"] = k.empty("claw", (0, 0, 0), root)           # z runs out along the arm
    k.tube("claw_wrist", "copper", (0, 0, -1), 3, 3, claw, bevel=.5)
    k.tube("claw_palm", "brass", (0, 0, 1.8), 3, 3.6, claw, top=4.6, bevel=.8)
    parts["fingers"] = []
    for i in range(4):
        hub = k.empty(f"claw_hub_{i}", (0, 0, 3), claw)
        hub.rotation_euler[2] = math.radians(90 * i + 45)
        f = k.empty(f"claw_finger_{i}", (0, 3.1, 0), hub)
        k.ball(f"claw_knuckle_{i}", "dark", (0, 0, 0), 1.5, f)
        k.rod(f"claw_upper_{i}", "brass", (0, 0, 0), (0, 1.6, 5), 1.6, f, top=1.4)
        k.rod(f"claw_tip_{i}", "brass", (0, 1.6, 4.7), (0, -.8, 9.5), 1.45, f, top=.6)
        parts["fingers"].append(f)
    load = parts["load"] = k.empty("load", (0, 0, 8.5), claw)
    k.box("load_scrap", "iron", (0, 0, 0), (5.2, 4.4, 5), load, .8, (20, 30, 10))
    k.ring("load_nut", "copper", (.5, .5, 2), 2.2, 1, load, (50, 20, 0))
    return parts


def pose(p, parts, mats, name):
    s = POSES[name]
    lean, at = s.get("lean", 0), (0, 0, HIP - s.get("body", 0))
    p.put(parts["body"], at, (lean, 0, 0))
    p.put(parts["head"], turn=(s.get("nod", 0) - lean * .6, 0, 0))
    for n, x, f in (("l", 20, 10), ("r", -20, 10), ("back", 0, -18)):
        up = s.get("step", 0) if n == "r" else 0
        foot, hip = (x, f, up), carried(at, lean, (x * .28, f * .3, 0))
        knee = (x * .66, f * .72 + (1.5 if up else 0), 17 - s.get("body", 0) * .6 + up)
        p.put(parts["foot_" + n], foot)
        p.put(parts["knee_" + n], knee)
        p.limb(parts["thigh_" + n], hip, knee)
        p.limb(parts["shin_" + n], knee, (x, f, 4 + up))
    way = p.arm(parts["claw_arm"], carried(at, lean, (-9.6, 1, 18)), s["claw"], 17, 15, (-1, -.5, .5))
    p.put(parts["claw"], s["claw"], aim=(way[0] * .4, way[1] * .5, min(way[2], -.3)) if name not in ("carry", "work_2") else (.45, .6, -.55))
    for f in parts["fingers"]:
        p.put(f, turn=(s["open"], 0, 0))
    p.put(parts["load"], scale=(1, 1, 1) if s.get("load") else (.001, .001, .001))
    p.arm(parts["hand_arm"], carried(at, lean, (9.6, 1, 18)), s["hand"], 14, 12, (1, -.4, .5))
    p.put(parts["hand"], s["hand"])
    p.put(parts["glint"], scale=(.001, .001, .001) if name == "stall" else (1, 1, 1))
    p.lamp(mats["eye"], .9 * s.get("eye", .5))
