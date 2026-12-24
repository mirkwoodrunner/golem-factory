"""The Zeppelin Freight Loader in 3D, after its approved 2D sprite: a huge iron dock hand with
great brass shoulders and a small sunken head, hugging a strapped bundle of crates, with a little
canvas airship tethered over its back. Built and rendered by golem_kit.py."""
import math

import bpy

import build_brass_presser as kit
from golem_kit import carried

NAME = "zeppelin_freight_loader"
HIP = 20
SHIP = (10.5, -5, 74.4)
# cargo: the bundle's centre (x, fwd, z), or None once it's thrown. hands: (x, fwd, z), mirrored. ship: moved by.
POSES = {
    "base":   dict(cargo=(0, 18, 28), hands=(11.6, 18, 28)),
    "idle_1": dict(cargo=(0, 18, 28), hands=(11.6, 18, 28), eye=2.8, ship=(0, 0, .5)),
    "work_0": dict(cargo=(0, 19, 23), hands=(11.6, 19, 23), body=5, lean=8, ship=(0, 0, -1)),
    "work_1": dict(cargo=(-3, 18, 69), hands=(10.5, 17, 62), body=-1, lean=-5, ship=(1.5, -4, 0), tip=-10),
    "work_2": dict(cargo=None, hands=(15, 14, 56), lean=-2, ship=(0, 0, .5)),
    "stall":  dict(cargo=(0, 17, 9), hands=(22.5, 5, 14), body=2, head=3, nod=16, lean=5, eye=.05, ship=(0, 0, -6), pitch=7),
    "carry":  dict(cargo=(0, 18, 31.5), hands=(11.6, 18, 31.5), step=4),
}


def model(k, root):
    m = k.mats
    m["hull"] = kit.metal("zeppelin_hull", "#8d8782", "#2c2624", .46, .5)
    m["canvas"] = kit.metal("zeppelin_canvas", "#ead8c0", "#94755f", .6, 0)
    m["wood"] = kit.metal("zeppelin_wood", "#74462f", "#2e180f", .6, 0)
    m["wood2"] = kit.metal("zeppelin_wood_b", "#5e3727", "#25130c", .6, 0)
    m["rope"] = kit.metal("zeppelin_rope", "#8a5a3c", "#3d2216", .8, 0)
    m["strap"] = kit.metal("zeppelin_strap", "#e8d6bb", "#93755c", .7, 0)
    parts = {}
    for side, s in (("l", 1), ("r", -1)):
        foot = parts["foot_" + side] = k.empty("stand_" + side, (s * 10, 0, 0), root)
        k.box(f"foot_{side}", "hull", (0, 1.4, 3.7), (12.6, 18, 7.4), foot, 2.4)
        k.box(f"foot_{side}_toe", "iron", (0, 8.4, 2.9), (12.9, 5.4, 5.4), foot, 1.8)
        k.ring(f"foot_{side}_cuff", "iron", (0, -1, 7.8), 4.8, 1.1, foot)
        parts["leg_" + side] = k.limb(f"leg_{side}", "hull", 4.9, root)
        parts["knee_" + side] = k.ball(f"leg_{side}_knee", "brass", (0, 0, 0), 4.6, root, (.95, .7, .8))

    body = parts["body"] = k.empty("body", (0, -1, HIP), root)
    k.tube("pelvis", "hull", (0, 0, 0), 10.5, 5, body, top=11.4, bevel=1.4)
    k.tube("belt", "copper", (0, 0, 3), 12.2, 3.4, body, bevel=.8)
    k.tube("belly", "hull", (0, 0, 8.6), 11.4, 13.5, body, top=15, bevel=1)
    for o in ("pelvis", "belly", "belt"):
        bpy.data.objects[o].scale[1] = .84
    k.ball("chest", "hull", (0, 0, 20), 16, body, (1, .78, .82))
    k.box("belt_buckle", "brass", (0, 10.2, 3), (5, 1.8, 4.4), body, .7)
    k.box("breastplate", "copper", (0, 10.4, 18.6), (18.6, 5, 15), body, 1.7, (-5, 0, 0))
    for x in (-7.4, 7.4):
        for z in (13, 24):
            k.ball(f"breastplate_rivet_{x}_{z}", "brass", (x, 12.9 - (z - 18) * .09, z), .95, body, (1, .7, 1))
    k.box("boiler_back", "brass", (0, -12, 21), (15, 5, 11), body, 1.6)
    for x in (-5, -2.5, 0, 2.5, 5):
        k.box(f"boiler_slot_{x}", "soot", (x, -14.4, 21), (1.2, .8, 7.4), body, .2)
    for s in (1, -1):
        k.ball(f"pauldron_{s}", "brass", (s * 17.4, -.4, 27.6), 7.4, body, (.98, 1, .92))
        k.ring(f"pauldron_rim_{s}", "iron", (s * 17.8, -.4, 25), 7.1, .9, body, (0, s * 10, 0))

    head = parts["head"] = k.empty("head", (0, 8, 28), body)
    k.box("face", "hull", (0, 0, 3.6), (14, 12.5, 9.6), head, 2.6)
    k.box("visor", "soot", (0, 5.9, 5), (11.6, 1.6, 3.4), head, .7)
    for s in (1, -1):
        k.box(f"eye_{s}", "eye", (s * 2.9, 6.7, 5), (3.8, .9, 1.9), head, .3)
    for x in (-3, -1, 1, 3):
        k.box(f"jaw_slot_{x}", "dark", (x, 6.2, .6), (1, .8, 2.4), head, .2)
    k.tube("cap_band", "copper", (0, 0, 8.4), 7.4, 1.8, head, bevel=.4)
    k.tube("cap", "brass", (0, 0, 10.2), 8, 2.8, head, top=6.6, bevel=1)
    k.box("cap_peak", "brass", (0, 7, 8.8), (12.4, 6, 1.4), head, .6, (12, 0, 0))

    ship = parts["ship"] = k.empty("ship", SHIP, root)
    R, L = 10.8, 19.5
    k.ball("envelope", "canvas", (0, 0, 0), R, ship, (1, L / R, 1))
    for f in (-10.5, -1, 8.5):
        k.ring(f"envelope_seam_{f}", "brass", (0, f, 0), R * math.sqrt(1 - (f / L) ** 2), .5, ship, (90, 0, 0))
    k.tube("nose", "brass", (0, L - 1.6, 0), 3.6, 4.4, ship, top=1.4, bevel=.6, turn=(90, 0, 0))
    k.tube("tail", "copper", (0, -L + 1, 0), 3.4, 3.6, ship, top=2, bevel=.6, turn=(-90, 0, 0))
    for i, (x, z) in enumerate(((0, 1), (1, 0), (0, -1), (-1, 0))):
        fin = k.empty(f"fin_{i}", (0, -13, 0), ship)
        fin.rotation_euler = [0, math.radians(90 * i), 0]
        k.box(f"fin_{i}_plate", "copper", (0, -2, 10), (1.6, 7.4, 8.4), fin, .6, (-34, 0, 0))
    k.box("gondola", "wood", (0, 1, -12.4), (7.6, 12, 4.4), ship, 1)
    k.box("gondola_rail", "brass", (0, 1, -10.4), (8.2, 12.6, 1), ship, .3)
    for s in (1, -1):
        for f in (1, -1):
            parts[f"rope_{s}_{f}"] = k.limb(f"rope_{s}_{f}", "rope", .85, root)

    cargo = parts["cargo"] = k.empty("cargo", (0, 18, 28), root)
    for i, (x, z) in enumerate(((-5.4, -3.8), (5.4, -3.8), (-5.4, 3.8), (5.4, 3.8))):
        k.box(f"cargo_box_{i}", "wood" if i in (0, 3) else "wood2", (x, 0, z), (10.4, 13.6, 7.2), cargo, .8)
        for f in (1, -1):
            k.box(f"cargo_slat_{i}_{f}", "wood2" if i in (0, 3) else "wood", (x, f * 6.8, z), (8.6, .7, 1.1), cargo, .2)
    k.box("cargo_strap_up", "strap", (0, 0, 0), (1.9, 14.8, 16), cargo, .4)
    for z in (-3.8, 3.8):
        k.box(f"cargo_strap_{z}", "strap", (0, 0, z), (21.8, 14.7, 1.5), cargo, .4)
    k.ball("cargo_knot", "strap", (0, 0, 8.6), 2, cargo, (1.2, 1.2, .8))

    for side, s in (("l", 1), ("r", -1)):
        parts["arm_" + side] = k.arm("arm_" + side, root, 4.3, upper="hull", fore="hull", elbow=4.6)
        hand = parts["hand_" + side] = k.empty("hand_" + side, (0, 0, 0), root)
        k.ball(f"hand_{side}_fist", "brass", (0, 0, 0), 4.7, hand, (.92, 1.05, 1))
        k.tube(f"hand_{side}_cuff", "copper", (0, 0, -4), 4.6, 2.4, hand, bevel=.6)
    return parts


def pose(p, parts, mats, name):
    s = POSES[name]
    drop, lean = s.get("body", 0), s.get("lean", 0)
    at = (0, -1 - drop * .5, HIP - drop)
    p.put(parts["body"], at, (lean, 0, 0))
    p.put(parts["head"], (0, 8, 28 - s.get("head", 0)), (s.get("nod", 0) - lean * .6, 0, 0))
    for side, sign in (("l", 1), ("r", -1)):
        up = s.get("step", 0) if side == "r" else 0
        p.put(parts["foot_" + side], (sign * 10, 0, up))
        hip, ankle = carried(at, 0, (sign * 7.6, 0, 1)), (sign * 9.6, -1, 6.5 + up)
        p.limb(parts["leg_" + side], hip, ankle)
        p.put(parts["knee_" + side], tuple((a + b) / 2 + c for a, b, c in zip(hip, ankle, (0, 2.9 + max(0, drop) * .4, 0))))
        x, f, z = s["hands"]
        shoulder = carried(at, lean, (sign * 18, 0, 26))
        way = p.arm(parts["arm_" + side], shoulder, (sign * x, f, z), 15.5, 15.5, (sign, -.3, -.1) if z < 45 else (sign, .3, -.9))
        p.put(parts["hand_" + side], (sign * x, f, z), aim=way)
    if s["cargo"]:
        p.put(parts["cargo"], s["cargo"], (s.get("tip", 0), 0, 0), scale=(1, 1, 1))
    else:
        p.put(parts["cargo"], (0, 0, 24), scale=(.001, .001, .001))
    ship = tuple(a + b for a, b in zip(SHIP, s.get("ship", (0, 0, 0))))
    p.put(parts["ship"], ship, (s.get("pitch", 0), 0, 0))
    for sx in (1, -1):
        for f in (1, -1):
            p.limb(parts[f"rope_{sx}_{f}"], carried(ship, s.get("pitch", 0), (sx * 3, 1 + f * 4.6, -12)), carried(at, lean, (sx * 13.5, f * 2.6 - 1, 32.5)))
    p.lamp(mats["eye"], .9 * s.get("eye", .5))
