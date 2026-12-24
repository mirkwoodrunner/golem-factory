"""Builds the Artificer as a jointed 3D figure and pre-renders its 36 frames. It uses the Brass
Presser's kit, lights and conventions (build_brass_presser.py): art pixels, front toward -Y, a
camera that never moves. Run inside Blender 5.2 through its MCP server:

    import sys, importlib; sys.path.insert(0, r"<repo>/Tools/Art/blend")
    import build_artificer; importlib.reload(build_artificer)
    result = build_artificer.build(r"<repo>")               # CLEARS the open scene
    result = build_artificer.render(r"<repo>", ["down"])    # nine poses of the named facings
    result = build_artificer.hero(r"<repo>")

Timeline frames 1 to 9 are POSES in order: stand, the walk's four, the crank's four. Limbs are two
fixed bones each, bent by where the hand or foot has to be, so no limb changes length.
"""
import importlib
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

import build_brass_presser as kit

importlib.reload(kit)
PX, P, linear = kit.PX, kit.P, kit.linear
CANVAS, UP, PITCH = (64, 93), 6, math.radians(8)
FACINGS = {"down": 0, "right": 90, "up": 180, "left": -90}
GAZE = {"right": -14, "left": 14}           # degrees the head turns to the viewer in profile
TILT = {"down": 4}                          # degrees it leans to one side: 6 matched the 2D sprite, the user chose 4
HIP = 26                                    # height of the hips; the torso and head hang from here
THIGH, SHIN, ANKLE = 10.3, 10.3, 5
UPPER, FORE = 11.5, 12
SHOULDER = (10.8, 0, 20)                    # in the torso's own frame
HEAD = 26                                   # the head's joint, in the torso's own frame


def crank(k):
    turn = math.radians(90 * k)
    c, s = math.cos(turn), math.sin(turn)
    return dict(feet=((7, 3, 0, 0), (-7, -3, 0, 0)), hands=((9, 13.5, 33), (-8.5, 14 + 4.5 * s, 36 + 4.5 * c)),
                lean=9 + 3 * s, drop=1.2 - c, nod=6 + 2 * s, twist=-4 * s, skirt=-8)


def step(s):
    """The stride with the left foot (s = 1) or the right one in front; arms swing against it."""
    front, back = (5.5, 8, .6, -14), (5.5, -9, 2.6, 30)
    left, right = (front, back) if s > 0 else (back, front)
    ahead, behind = (13, 9, 29), (14.5, -8.5, 28)
    l, r = (behind, ahead) if s > 0 else (ahead, behind)
    return dict(feet=(left, (-right[0],) + right[1:]), hands=(l, (-r[0],) + r[1:]), lean=4, drop=2.2, twist=-7 * s, skirt=-15)


def passing(s):
    """One foot planted while the left (s = 1) or the right one swings through."""
    swing, plant = (5.5, -1, 5, 22), (5.5, 0, 0, 0)
    left, right = (swing, plant) if s > 0 else (plant, swing)
    return dict(feet=(left, (-right[0],) + right[1:]), hands=((14.6, 1, 24.5), (-14.6, 1, 24.5)), lean=3, drop=.2, skirt=-9)


POSES = {
    "stand": dict(feet=((6.5, 0, 0, 0), (-6.5, 0, 0, 0)), hands=((14.6, 1.5, 24.4), (-14.6, 1.5, 24.4))),
    "walk_0": passing(1), "walk_1": step(1), "walk_2": passing(-1), "walk_3": step(-1),
    "crank_0": crank(0), "crank_1": crank(1), "crank_2": crank(2), "crank_3": crank(3),
}
NAMES = list(POSES)


# --- materials ---------------------------------------------------------------------------------

def matte(name, colour, dark, rough, gain=.62):
    """Cloth, skin, hair. gain: the key light is set for metal, so matte colours start lower."""
    m = kit.metal(name, colour, dark, rough, 0)
    mix = next(n for n in m.node_tree.nodes if n.type == "MIX_RGB")
    for i in (1, 2):
        mix.inputs[i].default_value = [v * gain for v in mix.inputs[i].default_value[:3]] + [1]
    return m


def face_skin(name, colour, glow=.68):
    """The face: no grime, and partly its own light, so the fringe's shadow never blacks it out."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    c = linear(colour)
    bsdf.inputs["Base Color"].default_value = [v * .36 for v in c[:3]] + [1]
    bsdf.inputs["Roughness"].default_value = .6
    bsdf.inputs["Emission Color"].default_value = c
    bsdf.inputs["Emission Strength"].default_value = glow
    return m


def flat(name, colour):
    """Painted detail that keeps its colour in any light: eyes and mouth have to read at 5 px."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    out, glow = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeEmission")
    glow.inputs[0].default_value = linear(colour)
    t.links.new(glow.outputs[0], out.inputs[0])
    return m


def painted(name, *stops):
    """Flat paint that changes from the bottom of its shape to the top: (height 0 to 1, colour)."""
    m = flat(name, stops[0][1])
    t = m.node_tree
    glow = next(n for n in t.nodes if n.type == "EMISSION")
    place, split, ramp = (t.nodes.new(f"ShaderNode{n}") for n in ("TexCoord", "SeparateXYZ", "ValToRGB"))
    band = ramp.color_ramp
    while len(band.elements) < len(stops):
        band.elements.new(.5)
    for e, (at, colour) in zip(band.elements, stops):
        e.position = at
    for e, (at, colour) in zip(band.elements, stops):
        e.color = linear(colour)
    t.links.new(place.outputs["Generated"], split.inputs[0])
    t.links.new(split.outputs["Z"], ramp.inputs[0])
    t.links.new(ramp.outputs[0], glow.inputs[0])
    return m


# --- shapes the machine kit doesn't have -------------------------------------------------------

class Tailor(kit.Kit):
    def loft(self, name, mat, rings, parent, at=(0, 0, 0), arc=180, sides=48, thick=0):
        """Ellipses stacked on z: (z, across, front to back, fwd). arc < 180 leaves the back open."""
        bm = bmesh.new()
        whole = arc >= 180
        count = sides if whole else sides + 1
        rows = []
        for z, rx, ry, fwd in rings:
            row = []
            for i in range(count):
                a = math.radians(-arc + 2 * arc * i / sides)
                row.append(bm.verts.new((rx * math.sin(a) * PX, -(ry * math.cos(a) + fwd) * PX, z * PX)))
            rows.append(row)
        for low, high in zip(rows, rows[1:]):
            for i in range(sides):
                j = (i + 1) % count
                bm.faces.new((low[i], low[j], high[j], high[i]))
        if whole:
            bm.faces.new(rows[0][::-1])
            bm.faces.new(rows[-1])
        o = self._finish(bm, name, mat, at, parent, 0, (0, 0, 0))
        if thick:
            s = o.modifiers.new("thick", "SOLIDIFY")
            s.thickness, s.offset = thick * PX, 1
        return o

    def cord(self, name, mat, points, r, parent, wide=1.0):
        """A strap through the points, wider than it is thick when wide > 1."""
        c = bpy.data.curves.new(name, "CURVE")
        c.dimensions, c.bevel_depth, c.bevel_resolution, c.resolution_u = "3D", r * PX, 3, 8
        c.extrude = (wide - 1) * r * PX
        line = c.splines.new("NURBS")
        line.points.add(len(points) - 1)
        for p, at in zip(line.points, points):
            p.co = (*P(*at), 1)
        line.use_endpoint_u, line.order_u = True, 3
        c.materials.append(self.mats[mat])
        return self._place(bpy.data.objects.new(name, c), (0, 0, 0), parent)


# The skull and the hair's surface, in the head's own frame: centre and radii.
FACE = ((0, .8, 14.8), (13.0, 13.4, 14.8))
HAIR = ((0, -1.4, 18.2), (16.3, 16.4, 16.4))


# taper: how much the chin narrows from the front. upright: 1 is an egg in profile, 0 a wall. floor:
# where the underside is cut level, as a share of the face's height below its middle. angle: how far
# behind the middle the level part ends, 0 to 1. soft: how rounded the edge of the level part is.
# turn: px the jaw climbs over the next stretch, to the ear.
JAW = dict(taper=.05, upright=.25, floor=.95, soft=.05, angle=.1, turn=8.0)


def on(shape, az, el, lift=1.0):
    """A point on a head shape: az from the front toward the figure's left, el up, in degrees. The
    face is an egg only from the front. From the side it has a jaw: the front stays upright down to
    the chin, and the underside runs level from there to its corner below the ear, as in the 2D
    sprite."""
    (cx, cf, cz), (rx, rf, rz) = shape
    a, e = math.radians(az), math.radians(el)
    across, ahead, up = math.cos(e) * math.sin(a), math.cos(e) * math.cos(a), math.sin(e)
    if shape is FACE and e < 0:
        low = -up
        across *= 1 - JAW["taper"] * low ** 1.4
        if ahead > 0:
            ahead = math.cos(a) * math.cos(e) ** JAW["upright"]
        back = min(1, max(0, (-JAW["angle"] - ahead) / .5))
        over = up + JAW["floor"]
        up = (over + math.hypot(over, JAW["soft"])) / 2 - JAW["floor"] + JAW["turn"] / rz * low ** 2 * back * back * (3 - 2 * back)
    if shape is HAIR and e < 0:
        up *= 1.12                                 # hair hangs past the skull, to the collar
    return cx + rx * lift * across, cf + rf * lift * ahead, cz + rz * lift * up


def shell(k, name, mat, shape, parent, keep=lambda az, el: True, lift=1.0, fine=1):
    bm = bmesh.new()
    n, m = 64 * fine, 40 * fine
    grid = {}
    for j in range(m + 1):
        for i in range(n):
            grid[i, j] = bm.verts.new(P(*on(shape, -180 + 360 * i / n, -89.5 + 179 * j / m, lift)))
    for j in range(m):
        for i in range(n):
            if keep(-180 + 360 * (i + .5) / n, -89.5 + 179 * (j + .5) / m):
                bm.faces.new((grid[i, j], grid[(i + 1) % n, j], grid[(i + 1) % n, j + 1], grid[i, j + 1]))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    return k._finish(bm, name, mat, (0, 0, 0), parent, 0, (0, 0, 0))


def decal(k, name, mat, az, el, w, h, parent, lift, top=1.0, tilt=0):
    """Paint on the face: an ellipse w x h px laid on its curve. top < 1 flattens the upper half;
    tilt turns it, in degrees."""
    bm = bmesh.new()
    rx, rz = FACE[1][0], FACE[1][2]
    rings, n = 5, 28
    centre = bm.verts.new(P(*on(FACE, az, el, lift)))
    last = None
    for r in range(1, rings + 1):
        row = []
        for i in range(n):
            a = 2 * math.pi * i / n
            u, v = w / 2 * r / rings * math.cos(a), h / 2 * r / rings * math.sin(a) * (top if math.sin(a) > 0 else 1)
            c, d = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
            u, v = u * c - v * d, u * d + v * c
            row.append(bm.verts.new(P(*on(FACE, az + math.degrees(u / rx), el + math.degrees(v / rz), lift))))
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((centre, row[i], row[j]) if last is None else (last[i], row[i], row[j], last[j]))
        last = row
    return k._finish(bm, name, mat, (0, 0, 0), parent, 0, (0, 0, 0))


def lock(k, name, start, end, width, parent, rise=.02, tip=.05, thick=.36, mat="hair"):
    """A lock of hair over the scalp from start to end (az, el): fat at the root, pointed at the
    tip, which lifts off the head by tip."""
    steps, n = 12, 12
    line = []
    for i in range(steps + 1):
        t = i / steps
        lift = 1 + rise * math.sin(math.pi * min(1, t * 1.4)) + tip * t * t
        line.append(Vector(on(HAIR, start[0] + (end[0] - start[0]) * t, start[1] + (end[1] - start[1]) * t, lift)))
    middle = Vector(HAIR[0])
    bm = bmesh.new()
    rows = []
    for i, p in enumerate(line):
        t = i / steps
        along = (line[min(i + 1, steps)] - line[max(i - 1, 0)]).normalized()
        out = (p - middle).normalized()
        across = along.cross(out).normalized()
        half = width / 2 * (max(.03, 1 - t ** 2.2) if t > .25 else .55 + 1.7 * t)
        rows.append([bm.verts.new(P(*(p + across * half * math.cos(2 * math.pi * j / n) + out * half * thick * math.sin(2 * math.pi * j / n)))) for j in range(n)])
    for low, high in zip(rows, rows[1:]):
        for j in range(n):
            bm.faces.new((low[j], low[(j + 1) % n], high[(j + 1) % n], high[j]))
    bm.faces.new(rows[0][::-1])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return k._finish(bm, name, mat, (0, 0, 0), parent, 0, (0, 0, 0))


# --- the figure --------------------------------------------------------------------------------

EYE = .89           # the size of the eyes: .78 looked too small, 1 too big


def eye(k, name, az, w, parent, glance):
    """One eye, w px across, its middle just under half way up the face. As in the 2D sprite, a heavy
    lid cuts the top of the iris and wraps down the outer side; the iris goes from near black under
    it to light green; the white shows on one side only, so she looks somewhere (glance, in degrees
    of az); and warm shade sits round the eye."""
    el, s = -8, 1 if az > 0 else -1
    w *= EYE
    h = EYE
    decal(k, f"{name}_socket", "eye_socket", az + s * 2, el + 5, w * 1.3, 9.2 * h, parent, 1.002, top=.95, tilt=-s * 8)
    decal(k, f"{name}_under", "eye_under", az + s * 1, el - 15.5, w * .8, 2.4 * h, parent, 1.003, tilt=s * 6)
    decal(k, f"{name}_lash", "lash", az + s * 1.5, el + 3.2, w * 1.14, 8.4 * h, parent, 1.005, top=.86, tilt=-s * 6)
    decal(k, f"{name}_white", "eye_white", az - s * .4, el, w * .98, 8.6 * h, parent, 1.008, top=.64, tilt=-s * 4)
    decal(k, f"{name}_iris", "iris", az + glance, el - .6, w * .78, 9.4 * h, parent, 1.012, top=.62, tilt=-s * 3)
    decal(k, f"{name}_pupil", "pupil", az + glance, el + .5, 2.6 * h, 4.6 * h, parent, 1.016, top=.8)
    decal(k, f"{name}_glint", "glint", az + glance - 5.5, el + 5, 1.8 * h, 1.9 * h, parent, 1.022)
    decal(k, f"{name}_brow", "brow", az + s * 1, el + 24, w * 1.0, 1.4, parent, 1.006, tilt=-s * 8)


def head(k, parent):
    k.tube("neck", "neck", (0, -.6, 2.5), 4.0, 9, parent)
    shell(k, "face", "face", FACE, parent)
    shell(k, "jaw_shade", "jaw_shade", FACE, parent, lambda az, el: el < -58 + 14 * min(1, max(0, (abs(az) - 60) / 60)), lift=1.004, fine=3)
    for s in (1, -1):
        side = "l" if s > 0 else "r"
        k.ball(f"ear_{side}_rim", "jaw_shade", (s * 13.3, -1.7, 11.7), 4.6, parent, (.4, .78, 1))
        k.ball(f"ear_{side}", "face", (s * 13.7, -1.5, 11.8), 3.7, parent, (.5, .75, 1))
        k.ball(f"ear_{side}_hollow", "jaw_shade", (s * 14.9, -1.1, 11.8), 2.0, parent, (.5, .7, 1))
        eye(k, f"eye_{side}", s * 31, 7.4, parent, 4)
        eye(k, f"eye_{side}_profile", s * 44, 7.8, parent, -s * 5)      # set further back, as in the 2D side view
        decal(k, f"blush_{side}", "blush", s * 38, -31, 4.4, 2, parent, 1.006)
    for i, (az, el) in enumerate(((-28, -34), (-50, -33), (-41, -40), (28, -34), (50, -33), (41, -40))):
        decal(k, f"freckle_{i}", "freckle", az, el, 1.6, 1.6, parent, 1.010)       # each on a whole pixel from the front
    k.ball("nose", "face", (0, 14.2, 9.2), 1.7, parent)
    decal(k, "mouth", "mouth", 0, -36, 5.2, 2.8, parent, 1.012, top=.1)

    # Hair: a cap that leaves the face open, then locks over its edge.
    shell(k, "hair_cap", "hair_deep", HAIR, parent, lambda az, el: el > (24 if abs(az) < 72 else 8 if abs(az) < 104 else -72) or (abs(az) > 97 and -72 < el < -44))
    n = 0

    def strand(start, end, width, **more):
        nonlocal n
        lock(k, f"hair_lock_{n:02d}", start, end, width, parent, **more)
        n += 1

    for a, b, low, w in ((-62, -66, -20, 9), (-44, -50, -10, 9), (-26, -33, -5, 9), (-10, -17, 1, 8), (12, 6, 7, 7), (26, 23, -3, 9), (44, 42, -7, 9), (62, 64, -17, 9)):
        strand((a * .7, 62), (b, low), w, tip=.07)                          # the fringe, parted off centre
    for s in (1, -1):
        strand((s * 76, 50), (s * 80, -20), 6.5, tip=.0)                   # in front of the ears
        for az, low, w in ((96, 0, 9), (112, -8, 9)):
            strand((s * az * .97, 48), (s * az, low), w, tip=.10)          # sides and nape
        for az, el, to, w in ((92, 34, 14, 7), (128, 12, -10, 6)):
            strand((s * az, el + 24), (s * (az + 6), to), w, rise=.12, tip=.22)    # the few tufts that fall over the strap
        for az, el, to, w, t in ((108, -14, -52, 8, .03), (121, -16, -64, 9, .02), (136, -18, -72, 9, .08), (152, -17, -66, 9, .03), (168, -18, -74, 9, .09), (115, -10, -34, 7, .10), (141, -12, -40, 7, .13), (160, -12, -36, 7, .10), (176, -12, -44, 7, .13)):
            strand((s * az, el), (s * (az + 4), to), w, rise=.05, tip=t, thick=.45, mat="hair_dark" if t == .03 else "hair")    # below it, behind the jaw to the collar
    # The back is layers of short tufts, each row over the one below. A fixed seed keeps every build alike.
    dice = random.Random(11)
    for row, (el, to) in enumerate(((22, -7), (40, 9), (58, 26), (77, 45))):
        step = 17 + row * 6
        for i in range(-int(80 / step), int(80 / step) + 1):
            az = 180 + (i + (row % 2) * .5) * step + dice.uniform(-4, 4)
            strand((az, el + dice.uniform(-3, 3)), (az + dice.uniform(-12, 12), to + dice.uniform(-5, 5)), dice.uniform(7.2, 8.8),
                   rise=.03 + row * .012, tip=dice.choice((.10, .14, .20)), thick=.5, mat=dice.choice(("hair", "hair", "hair_dark")))
    for s, el, to, tip in ((1, 30, 6, .30), (-1, 22, 2, .30), (-1, 48, 30, .28)):
        strand((s * 108, el), (s * 100, to), 6, rise=.06, tip=tip)         # tips that break the outline
    for az, el, to_az, to, w in ((-30, 84, -75, 44, 9), (25, 86, 62, 46, 9), (0, 88, -8, 50, 10)):
        strand((az, el), (to_az, to), w, rise=.06, tip=.13)                # the crown
    for az, el, to_az, to, w, t in ((170, 60, 60, 80, 9, .26), (-120, 58, -40, 76, 8, .22), (100, 56, 70, 74, 8, .22), (-60, 56, -96, 40, 8, .24)):
        strand((az, el), (to_az, to), w, rise=.05, tip=t)                  # the cowlick

    # Goggles pushed up on the hair, the strap falling to the nape.
    def strap(az, up, lift):
        z = 20.4 + 6.0 * math.cos(math.radians(az)) + up
        r = math.sqrt(max(.05, 1 - ((z - HAIR[0][2]) / HAIR[1][2]) ** 2)) * lift
        return (HAIR[1][0] * r * math.sin(math.radians(az)), HAIR[0][1] + HAIR[1][1] * r * math.cos(math.radians(az)), z)

    bm = bmesh.new()
    rows = [[bm.verts.new(P(*strap(360 * i / 72, up, lift + .07 * max(0, -math.cos(math.radians(5 * i))) ** .5))) for up, lift in ((-1.5, 1.04), (-1.5, 1.145), (1.5, 1.145), (1.5, 1.04))] for i in range(72)]
    for i in range(72):
        for j in range(4):
            bm.faces.new((rows[i][j], rows[(i + 1) % 72][j], rows[(i + 1) % 72][(j + 1) % 4], rows[i][(j + 1) % 4]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    k._finish(bm, "goggle_strap", "leather", (0, 0, 0), parent, 0, (0, 0, 0))
    for s in (1, -1):
        side = "l" if s > 0 else "r"
        at = strap(s * 25, .5, 1.14)
        cup = k.empty(f"goggle_{side}", at, parent)
        cup.rotation_euler = P(s * .36, 1, .28).to_track_quat("Z", "Y").to_euler()
        k.tube(f"goggle_{side}_pad", "leather_dark", (0, 0, -.3), 6.1, 3, cup, bevel=.6)
        k.tube(f"goggle_{side}_cup", "leather", (0, 0, 2), 5.7, 3.4, cup, top=5.2, bevel=.5)
        k.ring(f"goggle_{side}_rim", "copper", (0, 0, 3.7), 4.7, 1.0, cup)
        k.ball(f"goggle_{side}_lens", "lens", (0, 0, 3.3), 4.4, cup, (1, 1, .35))
    k.box("goggle_bridge", "leather_dark", (0, 17.6, 27), (5, 2, 2), parent, .6)


def model(col):
    mats = {
        "skin": matte("artificer_skin", "#ffbd9c", "#c06a4c", .55, .72), "face": face_skin("artificer_face", "#f8b494"), "neck": face_skin("artificer_neck", "#cf8a6c", .5), "skin_shade": matte("artificer_skin_shade", "#cc846d", "#8e5641", .6),
        "hair": matte("artificer_hair", "#663547", "#2d1323", .52, .72), "hair_deep": matte("artificer_hair_deep", "#452031", "#260f1d", .7, .68), "hair_dark": matte("artificer_hair_dark", "#4f2638", "#260f1d", .58, .7),
        "jaw_shade": face_skin("artificer_jaw_shade", "#bd6a54", .5), "freckle": flat("artificer_freckle", "#a34e36"),
        "shirt": matte("artificer_shirt", "#bcc79c", "#505548", .8), "leather": matte("artificer_leather", "#8f3d30", "#35110f", .42, .72),
        "leather_dark": matte("artificer_leather_dark", "#6d3126", "#2a0f0d", .5, .7), "pouch": matte("artificer_pouch", "#c4744f", "#5a2418", .45, .7),
        "trousers": matte("artificer_trousers", "#605a74", "#241e30", .8, .7),
        "brass": kit.metal("artificer_brass", "#f6c257", "#7a4a18", .30, .6), "copper": kit.metal("artificer_copper", "#dd8558", "#5e2a18", .32, .6),
        "iron": kit.metal("artificer_iron", "#bdb3aa", "#3d3430", .40, .5), "lens": kit.metal("artificer_lens", "#7f9a78", "#2c3a2e", .10, .35),
        "eye_white": painted("artificer_eye_white", (.45, "#f3dcc4"), (.9, "#b09382")),
        "iris": painted("artificer_iris", (.0, "#9fb87c"), (.3, "#7f9a68"), (.6, "#566650"), (.84, "#343a3c"), (1, "#23191f")),
        "pupil": flat("artificer_pupil", "#23191f"), "eye_socket": painted("artificer_eye_socket", (.3, "#eaa88b"), (.8, "#d3866b")),
        "eye_under": flat("artificer_eye_under", "#e8a489"), "brow": flat("artificer_brow", "#5c2c35"),
        "lash": flat("artificer_lash", "#2d1323"), "glint": flat("artificer_glint", "#ffffff"),
        "blush": flat("artificer_blush", "#f0a286"), "mouth": flat("artificer_mouth", "#8e4034"),
    }
    k = Tailor(col, mats)
    root = k.empty("artificer_root", (0, 0, 0), None)
    parts = {"root": root}
    hips = parts["hips"] = k.empty("hips", (0, 0, HIP), root)
    k.loft("trousers_seat", "trousers", ((-6, 8.6, 6.6, 0), (-3, 10, 7.4, 0), (2, 10, 7.2, 0)), hips)
    skirt = parts["skirt"] = k.empty("skirt", (0, 0, 1), hips)
    k.loft("apron_skirt", "leather", ((-16, 13.6, 11.2, .8), (-15.4, 13.8, 11.4, .8), (-8, 12.8, 10.6, .5), (0, 11.2, 8.4, 0), (1.5, 11, 8.2, 0)), skirt, arc=104, thick=1)
    k.loft("apron_hem", "leather_dark", ((-16.2, 14.0, 11.6, .8), (-14.6, 14.0, 11.6, .8)), skirt, arc=104, thick=1)
    pouch = k.empty("round_pouch", (-1, 11.6, -8), skirt)
    k.tube("round_pouch_body", "pouch", (0, 0, 0), 5.4, 3.6, pouch, top=4.8, bevel=.8, turn=(90, 0, 0))
    k.ring("round_pouch_rim", "copper", (0, 1.6, 0), 4.7, .7, pouch, turn=(90, 0, 0))
    k.ball("round_pouch_stud", "brass", (0, 2, 0), 1.6, pouch, (1, .6, 1))
    for s in (1, -1):
        side = "l" if s > 0 else "r"
        k.box(f"side_pouch_{side}", "leather", (s * 13.2, -1, -5.5), (5, 8.5, 9), skirt, 1.6)
        k.box(f"side_pouch_{side}_flap", "leather_dark", (s * 13.6, -1, -2.8), (5.4, 9, 3.8), skirt, 1.2)
        k.ball(f"side_pouch_{side}_stud", "brass", (s * 16.3, -1, -4.4), 1.1, skirt)
    k.box("tool_loop", "leather_dark", (8, 9.2, -5), (4, 2.4, 6), skirt, .8, turn=(0, 0, 32))
    k.tube("tool_loop_spanner", "iron", (8, 10.2, -3), 1, 9, skirt, turn=(0, 6, 0))

    torso = parts["torso"] = k.empty("torso", (0, 0, HIP), root)
    k.loft("shirt", "shirt", ((-2, 9.8, 7, 0), (6, 9.8, 7, 0), (14, 11, 7.6, 0), (19, 11.2, 7.2, 0), (22.5, 9, 6, 0), (25, 5.4, 4.8, 0)), torso)
    k.ring("collar", "shirt", (0, .1, 23.2), 5.3, 1.2, torso)
    k.loft("apron_bib", "leather", ((0, 11, 8.2, 0), (6, 11, 8.3, 0), (13, 12.1, 8.9, 0), (19, 12.2, 8.5, 0)), torso, arc=58, thick=1)
    k.loft("apron_bib_edge", "leather_dark", ((17.8, 12.5, 9, 0), (19.6, 12.3, 8.7, 0)), torso, arc=58, thick=1)
    k.loft("belt", "leather_dark", ((0, 12.3, 9.5, 0), (.4, 12.6, 9.8, 0), (3, 12.6, 9.8, 0), (3.4, 12.3, 9.5, 0)), torso)
    k.box("belt_buckle", "brass", (0, 10, 1.7), (5, 1.6, 4), torso, .6)
    k.box("bib_pocket", "leather_dark", (4.6, 9.2, 9.6), (7, 1.8, 6), torso, .7, turn=(0, 0, 18))
    for x, z, mat in ((3, 13.6, "iron"), (5.2, 14.4, "brass"), (7, 13.4, "iron")):
        k.tube(f"bib_tool_{x}", mat, (x, 9.6 - x * .12, z), .8, 5, torso)
    for s in (1, -1):
        side = "l" if s > 0 else "r"
        k.cord(f"apron_strap_{side}", "leather", ((s * 7.6, 8, 18.6), (s * 7.6, 6, 22.6), (s * 7.4, 0, 24.4), (s * 6.4, -6, 21.6), (s * 2, -8.6, 14), (-s * 4, -7.7, 7), (-s * 8, -5.4, 1)), 1.3, torso, 1.25)
        k.ball(f"strap_button_{side}", "brass", (s * 7.6, 9, 18), 1.2, torso)

    gaze = k.empty("gaze", (0, 0, HEAD), torso)     # not keyed: render() turns it in the side views
    parts["head"] = k.empty("head", (0, 0, 0), gaze)
    head(k, parts["head"])

    for s, side in ((1, "l"), (-1, "r")):
        parts["thigh_" + side] = o = k.empty(f"leg_{side}_thigh", (0, 0, 0), root)
        k.tube(f"leg_{side}_thigh_cloth", "trousers", (0, 0, THIGH / 2), 5.1, THIGH, o, top=4.7)
        parts["knee_" + side] = k.ball(f"leg_{side}_knee", "trousers", (0, 0, 0), 4.75, root)
        parts["shin_" + side] = o = k.empty(f"leg_{side}_shin", (0, 0, 0), root)
        k.tube(f"leg_{side}_shin_cloth", "trousers", (0, 0, SHIN / 2 - .5), 4.6, SHIN - 1, o, top=4.4, bevel=.5)
        parts["foot_" + side] = o = k.empty(f"leg_{side}_foot", (0, 0, 0), root)
        k.tube(f"boot_{side}_ankle", "leather", (0, 0, .4), 4.2, 5, o, bevel=.8)
        k.box(f"boot_{side}_upper", "leather", (0, 2, -1.8), (8.4, 12, 5), o, 2)
        k.box(f"boot_{side}_sole", "leather_dark", (0, 2.1, -4.1), (8.8, 12.6, 1.8), o, .6)
        parts["sleeve_" + side] = o = k.empty(f"arm_{side}_sleeve", (0, 0, 0), root)
        k.ball(f"arm_{side}_shoulder", "shirt", (0, 0, 0), 4.7, o)
        k.tube(f"arm_{side}_sleeve_cloth", "shirt", (0, 0, 4.8), 4.5, 9.6, o, top=4.6)
        k.ring(f"arm_{side}_cuff", "shirt", (0, 0, 9.4), 4.0, 1.3, o)
        k.tube(f"arm_{side}_upper", "skin", (0, 0, 9), 3.2, 5, o)
        parts["elbow_" + side] = k.ball(f"arm_{side}_elbow", "skin", (0, 0, 0), 3.2, root)
        parts["fore_" + side] = o = k.empty(f"arm_{side}_fore", (0, 0, 0), root)
        k.tube(f"arm_{side}_forearm", "skin", (0, 0, 5), 3.2, 10, o, top=2.7)
        k.tube(f"arm_{side}_wristband", "leather_dark", (0, 0, 7.6), 3.4, 2.6, o, bevel=.5)
        k.ball(f"arm_{side}_hand", "skin", (0, 0, 11.8), 3.5, o, (.9, 1, 1.05))
        k.ball(f"arm_{side}_thumb", "skin", (-s * 1.4, 2.7, 11.4), 1.5, o, (1, 1, 1.4))
    return parts


# --- poses -------------------------------------------------------------------------------------

def bend(start, end, a, b, hint):
    """The middle joint of two bones a and b long, bent toward hint. A reach too far is pulled in."""
    reach = end - start
    far = min(reach.length, (a + b) * .998)
    along = reach.normalized()
    end = start + along * far
    out = (hint - along * hint.dot(along)).normalized()
    t = (a * a - b * b + far * far) / (2 * far)
    return start + along * t + out * math.sqrt(max(0, a * a - t * t)), end


def pose(parts, name, frame):
    p = POSES[name]
    drop, lean, twist = p.get("drop", 0), math.radians(p.get("lean", 0)), math.radians(p.get("twist", 0))

    def put(part, at, turn=None, aim=None):
        o = parts[part]
        o.location = at
        o.keyframe_insert("location", frame=frame)
        if aim is not None:
            o.rotation_mode = "QUATERNION"
            o.rotation_quaternion = aim.to_track_quat("Z", "Y")
            o.keyframe_insert("rotation_quaternion", frame=frame)
        if turn is not None:
            o.rotation_euler = turn
            o.keyframe_insert("rotation_euler", frame=frame)

    hip = P(0, 0, HIP - drop)
    put("hips", hip, (0, 0, -twist * .5))
    put("skirt", P(0, 0, 1), (math.radians(p.get("skirt", 0)), 0, 0))
    put("torso", hip, (lean, 0, twist))
    put("head", P(0, 0, 0), (math.radians(p.get("nod", 0)) - lean * .7, 0, -twist * .8))
    chest = Matrix.Translation(hip) @ Euler((lean, 0, twist)).to_matrix().to_4x4()
    for i, (s, side) in enumerate(((1, "l"), (-1, "r"))):
        x, fwd, z, tip = p["feet"][i]
        joint, ankle = hip + P(s * 5.2, 0, -1), P(x, fwd, z + ANKLE)
        knee, ankle = bend(joint, ankle, THIGH * PX, SHIN * PX, P(s * .12, 1, .1))
        put("thigh_" + side, joint, aim=knee - joint)
        put("knee_" + side, knee)
        put("shin_" + side, knee, aim=ankle - knee)
        put("foot_" + side, ankle, (math.radians(tip), 0, 0))
        shoulder = chest @ P(s * SHOULDER[0], SHOULDER[1], SHOULDER[2])
        elbow, hand = bend(shoulder, P(*p["hands"][i]), UPPER * PX, FORE * PX, P(s * .35, -1, -.2))
        put("sleeve_" + side, shoulder, aim=elbow - shoulder)
        put("elbow_" + side, elbow)
        put("fore_" + side, elbow, aim=hand - elbow)


# --- rendering ---------------------------------------------------------------------------------

def aim(cam, pitch=PITCH):
    """The lowest point of the boots, as the camera sees it, lands on the canvas's bottom row."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    low = 1e9
    for o in bpy.data.objects:
        if o.name.startswith("boot_"):
            e = o.evaluated_get(deps)
            for v in e.data.vertices:
                w = e.matrix_world @ v.co
                low = min(low, w.z * math.cos(pitch) + w.y * math.sin(pitch))
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    centre = low + CANVAS[1] / 2 * PX
    cam.location = [up[i] * centre + back[i] * 8 for i in range(3)]
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    cam.data.ortho_scale = max(CANVAS) * PX


def set_eyes(facing):
    """Each view shows its own eyes. In profile only the near one, set back from the edge of the
    face; the far one would be a sliver past it."""
    near = {"right": "r", "left": "l"}.get(facing)
    for o in bpy.data.objects:
        part = o.name.split("_")
        if part[0] == "eye":
            o.hide_render = part[1] != near or part[2] != "profile" if near else part[2] == "profile"
        elif part[0] == "blush":
            o.hide_render = near is not None and part[1] != near


def pose_head(facing):
    """The turn, the tilt and the eyes that belong to one view; None is the plain front."""
    bpy.data.objects["gaze"].rotation_euler = (0, -math.radians(TILT.get(facing, 0)), math.radians(GAZE.get(facing, 0)))
    set_eyes(facing)


def folder(repo):
    return repo.replace("\\", "/") + "/public/images/blender/artificer/raw/"


def rest(scene, root, cam):
    root.rotation_euler[2] = 0
    pose_head(None)
    scene.frame_set(1)
    aim(cam)
    scene.render.filepath = "//"


def build(repo):
    kit.clear()
    scene = bpy.context.scene
    scene.name = "artificer"
    cols = {}
    for name in ("artificer", "render_rig"):
        cols[name] = bpy.data.collections.new(name)
        scene.collection.children.link(cols[name])
    parts = model(cols["artificer"])
    scene.frame_start, scene.frame_end = 1, len(NAMES)
    scene.timeline_markers.clear()
    for i, name in enumerate(NAMES):
        pose(parts, name, i + 1)
        scene.timeline_markers.new(name, frame=i + 1)
    cam = kit.rig(scene, cols["render_rig"])
    rest(scene, parts["root"], cam)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=repo.replace("\\", "/") + "/Tools/Art/blend/artificer.blend")
    return {"file": bpy.data.filepath, "objects": len(cols["artificer"].objects)}


def render(repo, facings, names=None):
    scene = bpy.context.scene
    root, cam, r = bpy.data.objects["artificer_root"], bpy.data.objects["sprite_camera"], scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = CANVAS[0] * UP, CANVAS[1] * UP, 100
    done = []
    for facing in facings:
        root.rotation_euler[2] = math.radians(FACINGS[facing])
        pose_head(facing)
        for name in names or NAMES:
            scene.frame_set(NAMES.index(name) + 1)
            aim(cam)
            r.filepath = f"{folder(repo)}{name}_{facing}.png"
            bpy.ops.render.render(write_still=True)
            done.append(f"{name}_{facing}")
    rest(scene, root, cam)
    return {"rendered": done}


def hero(repo, name="stand", turn=30, pitch=8, label=None, facing=None):
    """A large picture of one pose; facing gives it that view's head."""
    scene = bpy.context.scene
    root, cam, r = bpy.data.objects["artificer_root"], bpy.data.objects["sprite_camera"], scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = 600, 860, 100
    root.rotation_euler[2] = math.radians(turn)
    pose_head(facing)
    scene.frame_set(NAMES.index(name) + 1)
    aim(cam, math.radians(pitch))
    cam.data.ortho_scale = 98 * PX
    r.filepath = f"{folder(repo)}hero_{label or name}.png"
    bpy.ops.render.render(write_still=True)
    rest(scene, root, cam)
    return {"rendered": r.filepath}
