"""The factory's buildings in 3D, after today's sprites. Built and rendered by thing_kit.py."""
import math


def steam_boiler(k, root):
    k.tube("base", "steel", (0, 0, 5), 32, 10, root, top=30, bevel=1.4)
    k.tube("base_lip", "dark", (0, 0, 10.6), 30.6, 2.4, root, bevel=.8)
    k.tube("drum", "deep", (0, 0, 34), 28.6, 48, root)
    for s in (1, -1):                                                         # the hoses under the lid
        k.pipe(f"hose_{s}", "steel", [(s * 23, 17.6, 57), (s * 19, 22.6, 51), (s * 11, 27, 49)], 1.3, root)
    for z in (17, 53):
        k.tube(f"band_{z}", "copper", (0, 0, z), 29.4, 3, root, bevel=.8)
        for i in range(20):
            a = math.radians(18 * i + 9)
            k.ball(f"band_{z}_rivet_{i}", "brass", (29.4 * math.sin(a), 29.4 * math.cos(a), z), .95, root)
    k.tube("shoulder", "copper", (0, 0, 60), 29.4, 4.6, root, top=27, bevel=1.2)
    k.dome("lid", "copper", (0, 0, 61.6), 27.4, root, (1, 1, .22))
    k.ring("lid_collar", "steel", (0, -3, 67.4), 10.6, 1.4, root)
    k.tube("funnel", "copper", (0, -3, 81), 9.8, 28, root, top=5.6, bevel=.4)
    k.tube("funnel_band", "brass", (0, -3, 85), 7.8, 2, root, bevel=.5)
    k.tube("funnel_neck", "deep", (0, -3, 98), 4.6, 8, root)
    k.tube("funnel_cap", "copper", (0, -3, 103), 5.2, 4, root, top=7, bevel=.7)
    k.tube("funnel_mouth", "soot", (0, -3, 104.9), 5.4, .5, root)
    for x in (-6.4, 6.4):                                                     # its two gauges look like eyes
        k.tube(f"gauge_{x}", "dark", (x, 18.5, 64.5), 4.6, 5, root, bevel=.6, turn=(62, 0, 0))
        k.ring(f"gauge_{x}_rim", "brass", (x, 20.8, 65.8), 4, .9, root, (62, 0, 0))
        k.tube(f"gauge_{x}_glass", "lamp", (x, 20.9, 65.8), 3.4, .6, root, turn=(62, 0, 0))
        k.rod(f"gauge_{x}_hand", "dark", (x, 21.6, 65.6), (x + 2, 21, 67.4), .5, root)
    door = k.empty("door", (0, 28, 36), root)
    k.tube("door_frame", "steel", (0, 0, 0), 14.6, 5, door, bevel=1.2, turn=(90, 0, 0))
    k.tube("door_well", "soot", (0, 1.6, 0), 11.2, 3, door, turn=(90, 0, 0))
    k.ring("door_rim", "copper", (0, 2.6, 0), 11.6, 1.2, door, (90, 0, 0))
    k.tube("door_glow", "deep", (0, 2.7, 0), 10.6, .8, door, turn=(90, 0, 0))
    k.fire("door_fire", (0, 6, -8.4), 19, 19, door, 2)
    k.box("door_grate", "dark", (0, 9.4, -8.2), (14, 2, 2.6), door, .6)
    for i in range(8):
        a = math.radians(45 * i + 22)
        k.ball(f"door_bolt_{i}", "brass", (13.4 * math.sin(a), 2.6, 13.4 * math.cos(a)), 1.1, door)
    k.box("hatch", "steel", (0, 30.5, 9.4), (21, 8, 18.8), root, 2)
    k.box("hatch_mouth", "soot", (0, 34, 10.6), (12.4, 2, 9.4), root, 1.4)
    k.box("hatch_glow", "fire", (0, 34.7, 9.4), (10, 1.2, 5), root, .8)
    k.ball("hatch_ember", "embers", (0, 35, 8), 3.4, root, (1.1, .3, .6))
    k.box("hatch_step", "dark", (0, 35, 1.6), (25, 9, 3.2), root, .9)
    for s in (1, -1):
        k.pipe(f"riser_{s}", "copper", [(s * 25, 6, 59), (s * 32.6, 6, 59), (s * 32.6, 6, 30), (s * 27, 6, 30)], 2.5, root)
        for z in (54, 35):
            k.tube(f"riser_{s}_clip_{z}", "brass", (s * 32.6, 6, z), 3.4, 2.6, root, bevel=.6)
    k.rod("tap", "steel", (-26, 14, 20), (-34, 18, 20), 2, root)
    k.ring("tap_wheel", "brass", (-34.4, 18.4, 20), 4, .9, root, (0, 90, 26))
    k.tube("side_gauge", "brass", (19.5, 23, 18), 3.6, 4, root, bevel=.5, turn=(90, 0, 40))


def hand_crank_bench(k, root):
    W, D, H = 90, 47, 38
    k.planks("top", ("pine", "pine", "wood"), (0, 0, H), (W, D, 4.4), 1, root)
    for i in range(5):                                                       # boards run the bench's length
        k.box(f"top_board_{i}", ("pine", "wood", "pine", "pine", "wood")[i], (0, -D / 2 + (i + .5) * D / 5, H + 2.2), (W, D / 5 - .5, 1.8), root, .5)
    k.box("apron", "wood2", (0, 0, H - 5.4), (W - 5, D - 4, 7), root, .8)
    for sx in (1, -1):
        for sy in (1, -1):
            k.box(f"leg_{sx}_{sy}", "wood", (sx * (W / 2 - 7), sy * (D / 2 - 5), H / 2 - 1.2), (7.4, 7.4, H - 2.6), root, 1.1)
    k.box("chest", "wood3", (0, 0, 19), (W - 16, D - 13, 21), root, .8)
    k.box("shelf", "wood2", (0, 0, 8.4), (W - 16, D - 8, 2.4), root, .6)
    for i in range(4):
        for j, z in enumerate((23.6, 14.4)):
            x = -26.4 + i * 17.6
            k.box(f"drawer_{i}_{j}", "wood", (x, D / 2 - 6.2, z), (15.6, 1.8, 7.8), root, .8)
            k.ball(f"drawer_{i}_{j}_knob", "brass", (x, D / 2 - 4.6, z), 1.5, root)
    T = H + 3.2                                                              # the bench's top face
    k.box("stand", "dark", (-28, -4, T + 2), (19, 17, 4), root, 1)
    for s in (1, -1):
        k.box(f"stand_post_{s}", "steel", (-28, -4 + s * 5.6, T + 9), (5, 3, 14), root, 1)
    k.tube("gearbox", "brass", (-28, -4, T + 6), 5, 9, root, bevel=1, turn=(90, 0, 0))
    wheel = k.empty("wheel", (-28, 6, T + 15), root)
    k.ring("wheel_rim", "brass", (0, 0, 0), 12, 1.7, wheel, (90, 0, 0))
    k.tube("wheel_hub", "copper", (0, 0, 0), 3.1, 5, wheel, bevel=.6, turn=(90, 0, 0))
    k.rod("wheel_axle", "steel", (0, 2, 0), (0, -16, 0), 1.7, wheel)
    for i in range(5):
        a = math.radians(72 * i)
        k.rod(f"wheel_spoke_{i}", "brass", (0, 0, 0), (12 * math.sin(a), 0, 12 * math.cos(a)), 1.1, wheel)
    k.rod("wheel_grip_pin", "steel", (0, 0, 12), (0, 7, 12), 1.1, wheel)
    k.tube("wheel_grip", "wood", (0, 5.4, 12), 2.2, 6, wheel, bevel=.7, turn=(90, 0, 0))
    # The dynamo it turns, at the far end, and the clutter between.
    k.tube("dynamo", "steel", (29, -6, T + 8.4), 8, 15, root, bevel=1.2, turn=(0, 90, 0))
    for x in (23, 35):
        k.tube(f"dynamo_band_{x}", "brass", (x, -6, T + 8.4), 8.6, 2, root, bevel=.5, turn=(0, 90, 0))
    k.tube("dynamo_end", "copper", (37.4, -6, T + 8.4), 4, 3, root, bevel=.6, turn=(0, 90, 0))
    k.box("dynamo_foot", "dark", (29, -6, T + 1), (15, 12, 2.4), root, .6)
    k.ball("dynamo_lamp", "teal", (29, -5, T + 18), 2.7, root)
    k.tube("dynamo_lamp_cup", "brass", (29, -5.5, T + 16.4), 3, 2, root, bevel=.4)
    k.pipe("belt_pipe", "copper", [(-20, -13, T + 1.6), (18, -13, T + 1.6)], 1.3, root)
    k.cog("cog_flat", "brass", (-8, 9, T + .9), 5, 1.6, root, turn=(0, 0, 8))
    k.cog("cog_small", "copper", (-1, 2, T + .9), 3.4, 1.6, root, turn=(0, 0, 20))
    k.box("tray", "wood3", (11, 12, T + 1.2), (15, 8, 2.4), root, .6)
    for i in range(3):
        k.ball(f"tray_bead_{i}", ("brass", "copper", "iron")[i], (7 + i * 4, 12, T + 2.6), 1.6, root)
    k.rod("spanner", "iron", (-6, 16, T + .9), (3, 13, T + .9), 1, root)
    k.ring("spanner_eye", "iron", (4, 12.7, T + .9), 1.6, .8, root)
    k.tube("vial", "teal", (22, 8, T + 3.4), 2, 6, root)
    k.tube("vial_cork", "pine", (22, 8, T + 7), 1.5, 1.8, root)
    k.box("book", "deep", (34, 12, T + 1.4), (10, 7.4, 2.8), root, .5, (0, 0, 16))

    def state(name):
        wheel.rotation_euler[1] = math.radians(-24 + (0 if name == "base" else 90 * int(name[-1])))
    return state


def golem_construction_station(k, root):
    k.box("plinth", "stone2", (0, 0, 8.6), (76, 30, 17), root, 1.6)
    k.box("plinth_top", "stone", (0, 0, 17.4), (77, 31, 2.4), root, .8)
    k.box("plinth_foot", "stone2", (0, 0, 1.4), (78, 32, 2.8), root, .7)
    for i in range(6):
        k.box(f"plinth_block_{i}", "stone", (-29.5 + i * 11.8, 14.8, 9.4), (7.4, 2.4, 7.4), root, .9)
    for s in (1, -1):
        k.box(f"pillar_{s}", "steel", (s * 29.4, 0, 47), (13.4, 14, 58), root, 1.6)
        k.box(f"pillar_{s}_panel", "dark", (s * 29.4, 6.8, 46), (7.4, 1.4, 46), root, .8)
        for z in (24, 34, 58, 68):
            k.ball(f"pillar_{s}_rivet_{z}", "brass", (s * 29.4, 7.6, z), 1.3, root)
        k.box(f"pillar_{s}_foot", "brass", (s * 29.4, 0, 20), (16, 17, 4), root, 1)
        k.rod(f"brace_{s}", "copper", (s * 23, 0, 58), (s * 12, 0, 71), 2.2, root)
    k.box("girder", "copper", (0, 0, 71.5), (47, 11, 8), root, 1.4)
    k.box("beam", "brass", (0, 0, 84), (78, 20, 16), root, 2.4)
    k.box("beam_panel", "deep", (0, 9.6, 84), (40, 1.6, 9), root, .8)
    for i, x in enumerate((-10, 0, 10)):
        k.cog(f"beam_cog_{i}", ("copper", "brass", "copper")[i], (x, 11, 84), 5.6, 1.8, root, turn=(90, 0, 11 if i % 2 else 0))
    for s in (1, -1):
        k.tube(f"lamp_{s}", "dark", (s * 29.4, 10.4, 84), 5.8, 3, root, bevel=.7, turn=(90, 0, 0))
        k.ball(f"lamp_{s}_glass", "teal", (s * 29.4, 11.4, 84), 4.5, root, (1, .55, 1))
    for i in range(6):                                                       # the hoist and what it is building
        k.ring(f"chain_{i}", "iron", (0, 0, 66 - i * 3), 1.5, .6, root, (90, 0, 90 * (i % 2)))
    k.tube("hook_block", "brass", (0, 0, 47.4), 3.2, 4.4, root, bevel=.7)
    k.ball("part_head", "copper", (0, 1, 38), 8.6, root, (1, 1, .95))
    k.ring("part_seam", "brass", (0, 1, 38), 8.6, .8, root)
    k.tube("part_eye", "dark", (0, 8.8, 38.6), 5, 3.6, root, bevel=.6, turn=(90, 0, 0))
    k.ring("part_eye_rim", "brass", (0, 10.7, 38.6), 4.2, .8, root, (90, 0, 0))
    k.tube("part_eye_glass", "teal", (0, 10.7, 38.6), 3.7, .6, root, turn=(90, 0, 0))
    k.tube("cradle", "dark", (0, 0, 20), 11, 3, root, bevel=.7)
    k.cog("cradle_cog", "brass", (0, 0, 22.4), 8.4, 2, root, turn=(0, 0, 0))


def depot(k, root):
    k.box("pallet", "wood3", (0, 0, 2.2), (60, 30, 2.4), root, .5)
    for s in (-1, 0, 1):
        k.box(f"pallet_beam_{s}", "wood2", (s * 24, 0, 1.6), (7, 30.5, 3.2), root, .5)
    for i in range(4):
        k.box(f"pallet_board_{i}", "wood", (0, -11.4 + i * 7.6, 4), (61, 6.4, 1.8), root, .5)
    k.crate("crate_l", (-14, 0, 5), (27, 25, 26), root)
    k.crate("crate_r", (14.4, 1, 5), (27, 25, 24), root, mats=("wood2", "wood"))
    k.crate("crate_top", (-1, -1, 31), (34, 21, 22), root)
    k.crate("crate_small", (1, 0, 53), (17, 13, 11), root, n=2, turn=8, mats=("wood2",))
    for x, z, w in ((-14, 18.4, 9), (14.4, 17.4, 9), (-1, 42, 11)):
        f = 13.2 if z < 24 else 9.8
        k.box(f"plate_{x}", "brass", (x, f + (1 if x == 14.4 else 0), z), (w, 1.2, 6.4), root, .5)
        k.box(f"plate_{x}_mark", "dark", (x, f + .7 + (1 if x == 14.4 else 0), z), (w - 4, .5, 1.6), root, .1)


def pneumatic_post(k, root):
    k.box("plinth", "wood3", (0, 0, 4), (60, 32, 8), root, 1.2)
    k.box("plinth_step", "stone2", (0, 0, 1), (61.5, 33.5, 2), root, .5)
    k.planks("cabinet", ("wood", "wood2"), (0, 0, 24), (50, 26, 32), 5, root)
    for sx in (1, -1):
        for sy in (1, -1):
            k.box(f"post_{sx}_{sy}", "steel", (sx * 25, sy * 12.4, 24.4), (5.4, 5.4, 33), root, .9)
            for z in (14, 34):
                k.ball(f"post_{sx}_{sy}_rivet_{z}", "brass", (sx * 25, sy * 15.2, z), 1.1, root)
    k.box("cabinet_top", "wood2", (0, 0, 41.2), (56, 31, 2.6), root, .8)
    k.box("slot", "brass", (0, 13.4, 31), (22, 1.8, 7), root, .8)
    k.box("slot_mouth", "soot", (0, 14.4, 31), (17, .8, 2.4), root, .3)
    k.box("tray", "brass", (0, 15, 16), (26, 3, 10), root, .9)
    k.box("letter", "cream", (2, 15.6, 22.4), (10, .8, 6), root, .2, (0, 9, 0))
    k.box("saddle", "brass", (0, 0, 45), (27, 19, 5.6), root, 1.4)
    k.tube("tube_low", "brass", (0, 0, 52), 8, 10, root, bevel=.6)
    k.tube("tube_glass", "steel", (0, 0, 64), 6.4, 18, root)
    k.tube("tube_high", "brass", (0, 0, 79), 7.6, 13, root, bevel=.6)
    for z in (57, 72.6):
        k.ring(f"tube_ring_{z}", "copper", (0, 0, z), 7.6, 1.2, root)
    k.box("window", "dark", (0, 6, 64.8), (8.4, 3, 13), root, 1.2)
    k.box("window_glow", "lamp", (0, 7.3, 64.8), (5.8, .8, 10), root, .8)
    k.tube("capsule", "copper", (0, 7.4, 64), 2.1, 6, root, bevel=.7)
    k.tube("cap", "brass", (0, 0, 86.4), 8.4, 4.4, root, top=10.4, bevel=.9)
    k.tube("cap_mouth", "soot", (0, 0, 88.5), 8.4, .4, root)
    k.rod("bell_arm", "steel", (11, 3, 46), (19, 6, 48), 1.3, root)
    k.ball("signal", "signal", (19.4, 6, 49), 4.2, root)
    k.ring("signal_rim", "brass", (19.4, 6, 46), 3.2, .9, root)


def freight_mast(k, root):
    k.box("base", "stone2", (0, 0, 8), (48, 26, 16), root, 1.4)
    k.box("base_foot", "stone2", (0, 0, 2.6), (51, 29, 5.2), root, 1)
    for i in range(5):
        k.box(f"base_block_{i}", "stone", (-19.2 + i * 9.6, 12.4, 11), (8.2, 3, 8), root, 1.3)
    k.box("base_cap", "stone", (0, 0, 16.6), (49, 27, 2.4), root, .8)
    for s in (1, -1):
        k.box(f"mast_{s}", "steel", (s * 9.6, 0, 58), (4.6, 5.4, 84), root, .9)
        k.box(f"mast_{s}_shoe", "brass", (s * 9.6, 0, 19.4), (8.6, 10, 4), root, .9)
        k.rod(f"stay_{s}", "copper", (s * 21, 4, 18), (s * 10, 1, 50), 1.1, root)
    for i in range(7):
        z = 27 + i * 9.6
        k.rod(f"rung_{i}", "brass", (-9.6, 1.4, z), (9.6, 1.4, z), 1.2, root)
        if i < 6:
            s = 1 if i % 2 else -1
            k.rod(f"lattice_{i}", "dark", (-9.6 * s, -1, z), (9.6 * s, -1, z + 9.6), .8, root)
    k.box("yard", "brass", (0, 0, 102), (50, 9, 10), root, 1.6)
    k.box("yard_panel", "deep", (0, 4.4, 102), (40, 1, 4.4), root, .4)
    for s in (1, -1):
        k.tube(f"sheave_{s}", "copper", (s * 19, 5.4, 97), 3.6, 2, root, bevel=.4, turn=(90, 0, 0))
        k.rod(f"line_{s}", "cream", (s * 19, 5.4, 95), (s * 19, 5.4, 80), .6, root)
        k.ring(f"hook_{s}", "iron", (s * 19, 5.4, 77.6), 2, .8, root, (90, 0, 0))
    k.tube("lamp_case", "dark", (0, 1.4, 110), 8.6, 7, root, bevel=1, turn=(90, 0, 0))
    k.ring("lamp_rim", "brass", (0, 5, 110), 7.4, 1.2, root, (90, 0, 0))
    k.ball("lamp_glass", "lamp", (0, 4.6, 110), 6.6, root, (1, .4, 1))


def hopper(k, name, mat, z0, z1, w0, d0, w1, d1, parent):
    """Four sloping walls, open at the top."""
    import bmesh
    from thing_kit import PX
    bm = bmesh.new()

    def ring(w, d, z):
        return [bm.verts.new((sx * w / 2 * PX, sy * d / 2 * PX, z * PX)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    rows = [ring(w0, d0, z0), ring(w1, d1, z1), ring(w1 - 4, d1 - 4, z1), ring(w0 - 3, d0 - 3, z0 + 2)]
    for a, b in zip(rows, rows[1:]):
        for i in range(4):
            bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    bm.faces.new(rows[-1])
    return k._finish(bm, name, mat, (0, 0, 0), parent, 0, (0, 0, 0))


def scrap_recycler(k, root):
    k.box("mat", "stone2", (0, 0, .9), (60, 28, 1.8), root, .5)
    for sx in (1, -1):
        for sy in (1, -1):
            k.box(f"leg_{sx}_{sy}", "steel", (sx * 17.4, sy * 8, 8), (4.4, 4.4, 14), root, .8)
    k.box("body", "steel", (0, 0, 23), (41, 22, 17), root, 1.6)
    k.box("body_band", "brass", (0, 0, 25), (42.4, 23.4, 4.4), root, .9)
    k.tube("body_eye", "dark", (0, 12, 25), 3, 2, root, bevel=.4, turn=(90, 0, 0))
    k.ball("body_eye_glass", "teal", (0, 12.8, 25), 2.1, root, (1, .5, 1))
    k.box("grille", "soot", (-9.6, 10.6, 18), (16, 2, 5), root, .5)
    k.box("grille_glow", "fire", (-9.6, 11.2, 17.8), (14, 1.2, 3.6), root, .4)
    for i in range(5):
        k.box(f"grille_bar_{i}", "dark", (-15.4 + i * 2.9, 12, 18), (1, .9, 5), root, .2)
    hopper(k, "hopper", "dark", 31, 46, 38, 20, 59, 30, root)
    for s in (1, -1):
        k.box(f"hopper_lip_{s}", "steel", (0, s * 14.4, 46), (61, 2.8, 2.4), root, .7)
        k.box(f"hopper_lip_side_{s}", "steel", (s * 29.4, 0, 46), (2.8, 30, 2.4), root, .7)
    k.box("hopper_fill", "soot", (0, 0, 42), (48, 23, 3), root, .5)
    k.cog("scrap_cog", "iron", (-14, 2, 46), 7, 2.4, root, turn=(64, 0, 24))
    k.lump("scrap_a", "deep", (1, 1, 44), 6.4, root, 3)
    k.box("scrap_plate", "iron", (12, 3, 46), (10, 1.4, 8), root, .3, (24, 30, 12))
    k.rod("scrap_pipe", "copper", (16, -4, 43), (24, -1, 52), 2, root)
    k.box("scrap_bar", "brass", (-3, -5, 46), (13, 2.2, 2.2), root, .4, (0, -28, 20))
    k.box("chute", "steel", (5, 11, 13), (11, 9, 6), root, .9, (18, 0, 0))
    k.crate("bin", (3, 14, 1.8), (23, 13, 8.6), root, n=2)
    for i, (x, m) in enumerate(((-3, "copper"), (3, "iron"), (8, "copper"))):
        k.lump(f"bin_scrap_{i}", m, (x, 14, 11), 3.4, root, 10 + i)


def slag_heap(k, root):
    k.box("tray", "stone2", (0, 0, 5), (66, 34, 10), root, 1.4)
    k.box("tray_lip", "steel", (0, 0, 10), (67.5, 35.5, 2.4), root, .8)
    for x in (-29, 29):
        for s in (-1, 1):
            k.ball(f"tray_rivet_{x}_{s}", "brass", (x, 17.6, 5 + s * 2.4), .9, root)
    k.box("grille", "soot", (0, 16.6, 5), (19, 2, 6), root, .6)
    k.box("grille_glow", "fire", (0, 17.2, 4.8), (17, 1.2, 4.4), root, .4)
    for i in range(6):
        k.box(f"grille_bar_{i}", "dark", (-7 + i * 2.8, 18, 5), (1, .9, 6), root, .2)
    k.rock("heap_l", "slag", (-14, 0, 10), 14.5, 19, root, 4)
    k.rock("heap_m", "slag", (9, -2, 10), 16.5, 25, root, 8)
    k.rock("heap_r", "slag2", (22, 3, 10), 9.5, 14, root, 5)
    for i, (x, f, r, m) in enumerate(((-24, 10, 3.6, "slag2"), (-4, 12, 4, "slag"), (5, 13, 2.8, "slag2"), (27, 11, 3, "slag"), (-13, 13, 2.6, "slag"))):
        k.lump(f"clinker_{i}", m, (x, f, 11.6), r, root, 20 + i)
    for i, (x, f, z) in enumerate(((-9, 11, 14), (14, 11.6, 14.5), (1, 9.6, 15))):
        k.lump(f"hot_{i}", "fire", (x, f, z), 1.7, root, 40 + i)


def golem_foundry(k, root):
    k.box("base", "stone", (0, 0, 4.6), (63, 36, 9), root, 1.4)
    k.box("base_seam", "fire", (0, 18, 6.6), (20, .8, 1.2), root, .2)
    k.box("walls", "brick", (0, 0, 33), (54, 30, 50), root, .6)
    for s in (1, -1):
        k.box(f"quoin_{s}", "stone2", (s * 26, 13.8, 33), (4.6, 5, 50), root, .8)
    k.box("eave", "stone", (0, 0, 59.6), (60, 36, 5), root, 1.2)
    k.box("roof", "stone2", (0, 0, 63), (54, 30, 3), root, .8)
    k.box("chimney", "brick", (14, -5, 73), (11, 11, 20), root, .5)
    k.box("chimney_cap", "stone", (14, -5, 83.6), (15.4, 15.4, 3.6), root, .9)
    k.box("chimney_mouth", "soot", (14, -5, 85.4), (9, 9, .6), root, .1)
    k.cog("emblem", "brass", (0, 16.4, 50.6), 7, 2.4, root, teeth=8, hub="steel")
    k.box("door_lintel", "brass", (0, 16.8, 40.6), (29, 4, 3), root, .7)
    k.box("door", "steel", (0, 15.6, 24), (26, 4, 31), root, 1.2)
    k.box("door_well", "soot", (0, 17, 28), (16.4, 2, 15), root, .8)
    k.box("door_glow", "embers_low", (0, 17.6, 28), (14.6, 1, 13), root, .4)
    k.fire("door_fire", (0, 20, 21.6), 14.5, 14, root, 3)
    k.box("door_grate", "dark", (0, 22.4, 21.6), (15, 1.4, 2), root, .4)
    for x in (-4.6, 0, 4.6):
        k.rod(f"door_bar_{x}", "dark", (x, 22.4, 21), (x, 22.4, 35.6), .8, root)
    for z in (12.6, 16):
        k.box(f"door_rib_{z}", "dark", (0, 17.6, z), (22, 1, 1.2), root, .3)
    for sx in (1, -1):
        for z in (11.4, 37):
            k.ball(f"door_rivet_{sx}_{z}", "brass", (sx * 11.2, 17.8, z), 1.1, root)
    for s in (1, -1):
        k.box(f"lamp_arm_{s}", "dark", (s * 20, 17, 42), (1.6, 5, 1.6), root, .3)
        k.ball(f"lamp_{s}", "lamp", (s * 20, 19.4, 39.8), 2.4, root)


def golem_generic_copper(k, root):
    legs, root = root, k.empty("upper", (0, 0, 6), root)          # everything above the boots stands taller
    for s in (1, -1):
        k.box(f"boot_{s}", "steel", (s * 11, 1.6, 3.6), (12, 17, 7.2), legs, 2)
        k.tube(f"shin_{s}", "copper", (s * 11, 0, 14), 4.4, 15, legs)
        k.ring(f"knee_{s}", "brass", (s * 11, 0, 14), 4.6, 1, legs)
        k.ball(f"shoulder_{s}", "steel", (s * 21.6, 0, 47), 6.4, root)
        k.tube(f"arm_{s}", "steel", (s * 23.4, .6, 36), 4.6, 20, root, bevel=1)
        k.ring(f"cuff_{s}", "brass", (s * 23.4, .6, 27.6), 4.7, 1.1, root)
        k.ball(f"fist_{s}", "copper", (s * 23.4, 1.4, 23), 5.2, root)
    k.box("body", "copper", (0, 0, 34), (37, 24, 38), root, 5)
    k.box("belt", "brass", (0, 0, 19.4), (38.4, 25.4, 4), root, 1.2)
    k.box("plate", "deep", (0, 11.6, 38), (22, 2, 16), root, 1.4)
    k.cog("plate_cog", "brass", (0, 13.4, 38), 6, 1.8, root)
    for sx in (1, -1):
        for z in (27, 50):
            k.ball(f"rivet_{sx}_{z}", "brass", (sx * 14.6, 12, z - .6), 1.3, root)
    k.tube("neck", "dark", (0, 0, 54), 7, 4, root)
    k.box("head", "copper", (0, 0, 64), (22, 20, 17), root, 4)
    k.box("visor", "dark", (0, 9.4, 64.4), (17, 2.4, 7.4), root, 1.2)
    for s in (1, -1):
        k.box(f"eye_{s}", "teal", (s * 4, 10.6, 64.4), (5, .9, 3.6), root, .6)
    k.tube("hatch", "brass", (0, 0, 73.4), 5, 2.6, root, bevel=.6)


THINGS = {
    "steam_boiler": (steam_boiler, 24, ("base",)),
    "hand_crank_bench": (hand_crank_bench, 34, ("base", "turn_0", "turn_1", "turn_2", "turn_3")),
    "golem_construction_station": (golem_construction_station, 12, ("base",)),
    "depot": (depot, 14, ("base",)),
    "pneumatic_post": (pneumatic_post, 12, ("base",)),
    "freight_mast": (freight_mast, 12, ("base",)),
    "scrap_recycler": (scrap_recycler, 18, ("base",)),
    "slag_heap": (slag_heap, 16, ("base",)),
    "golem_foundry": (golem_foundry, 12, ("base",)),
    "golem_generic_copper": (golem_generic_copper, 8, ("base",)),
}
