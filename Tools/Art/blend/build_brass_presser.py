"""Builds the Brass Presser as a jointed 3D model and pre-renders it, the Donkey Kong Country way:
lit metal, rendered large, then reduced to a sprite by pack_prerendered.py. Run inside Blender 5.2
through its MCP server, a step a call (a facing takes a while):

    ns = {}; exec(open(r"<repo>/Tools/Art/blend/build_brass_presser.py").read(), ns)
    result = ns["build"](r"<repo>")                 # CLEARS the open scene; saves brass_presser.blend
    result = ns["render"](r"<repo>", ["south"])     # the seven poses of the named facings
    result = ns["hero"](r"<repo>")                  # one large three-quarter picture

Measures are in art pixels (64 = 1 cell = 1 unit): x to the golem's left as seen from the front,
fwd toward its front, z up; the origin is between its feet. The front faces -Y. The camera and
lights never move: a facing is brass_presser_root turned about Z, so the light is always the
room's, from the upper left. The poses are timeline frames 1 to 7, in POSES' order.
"""
import math

import bmesh
import bpy
from mathutils import Vector

PX = 1 / 64
CANVAS = (64, 96)
UP = 6
PITCH = math.radians(8)
FACINGS = {"south": 0, "east": 90, "north": 180, "west": -90}
FOOT = dict(x=16, fwd=2.5, w=13, d=20, h=7)
SHOULDER = (25.5, 0, 35)
UPPER, SLEEVE = 14, 10

# ram: its centre (fwd, z). elbow: which way the elbow points (out, fwd, up). body and head: drop.
POSES = {
    "base":   dict(ram=(16.5, 20), elbow=(.5, -.6, -.3)),
    "idle_1": dict(ram=(16.5, 20), elbow=(.5, -.6, -.3), eye=2.4),
    "work_0": dict(ram=(8, 79), elbow=(.8, -.5, 0), lean=-4),
    "work_1": dict(ram=(18.5, 9), elbow=(.6, -.5, 0), body=2, lean=6),
    "work_2": dict(ram=(18.5, 32), elbow=(.5, -.4, -.6)),
    "stall":  dict(ram=(18, 9), elbow=(.5, -.4, 0), body=3, head=3, nod=22, lean=5, eye=.06, fire=.22),
    "carry":  dict(ram=(16.5, 30), elbow=(.2, -.5, -.6), body=3, feet=-5),
}
NAMES = list(POSES)


def P(x, fwd, z):
    return Vector((x * PX, -fwd * PX, z * PX))


# --- materials ---------------------------------------------------------------------------------

def linear(text):
    c = [int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c] + [1]


def metal(name, colour, dark, rough, metallic=.85):
    """Worn metal: grime where surfaces meet (ambient occlusion) and a slow blotch in the polish."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    new, link = t.nodes.new, t.links.new
    bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    ao, mix, noise, spread = new("ShaderNodeAmbientOcclusion"), new("ShaderNodeMixRGB"), new("ShaderNodeTexNoise"), new("ShaderNodeMapRange")
    ao.inputs["Distance"].default_value = 5 * PX
    ao.samples = 8
    mix.inputs[1].default_value, mix.inputs[2].default_value = linear(dark), linear(colour)
    noise.inputs["Scale"].default_value = 5
    spread.inputs["To Min"].default_value, spread.inputs["To Max"].default_value = rough - .03, rough + .05
    link(ao.outputs["AO"], mix.inputs[0])
    link(mix.outputs[0], bsdf.inputs["Base Color"])
    link(noise.outputs[0], spread.inputs["Value"])
    link(spread.outputs[0], bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = metallic
    return m


def glow(name, colour, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = [v * .25 for v in linear(colour)[:3]] + [1]   # dark when it's out
    bsdf.inputs["Roughness"].default_value = .12
    bsdf.inputs["Emission Color"].default_value = linear(colour)
    bsdf.inputs["Emission Strength"].default_value = strength
    return m


# --- shapes ------------------------------------------------------------------------------------

class Kit:
    """Makes named objects in one collection; every measure in art pixels."""

    def __init__(self, col, mats):
        self.col, self.mats = col, mats

    def empty(self, name, at, parent):
        o = bpy.data.objects.new(name, None)
        o.empty_display_size = 6 * PX
        return self._place(o, at, parent)

    def _place(self, o, at, parent):
        self.col.objects.link(o)
        o.parent = parent
        o.location = P(*at)
        return o

    def _finish(self, bm, name, mat, at, parent, bevel, turn):
        data = bpy.data.meshes.new(name)
        bm.normal_update()
        bm.to_mesh(data)
        bm.free()
        data.materials.append(self.mats[mat])
        for polygon in data.polygons:
            polygon.use_smooth = True
        data.set_sharp_from_angle(angle=math.radians(40))
        o = self._place(bpy.data.objects.new(name, data), at, parent)
        o.rotation_euler = [math.radians(v) for v in turn]
        if bevel:
            b = o.modifiers.new("bevel", "BEVEL")
            b.width, b.segments, b.limit_method, b.harden_normals = bevel * PX, 4, "ANGLE", True
        return o

    def box(self, name, mat, at, size, parent, bevel=1.5, turn=(0, 0, 0)):
        """size: (across, front to back, tall)"""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        bmesh.ops.scale(bm, vec=[v * PX for v in size], verts=bm.verts)
        return self._finish(bm, name, mat, at, parent, bevel, turn)

    def tube(self, name, mat, at, r, length, parent, top=None, bevel=0, turn=(0, 0, 0), sides=40):
        """Stands on z unless turned; top is the upper radius of a cone."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=r * PX, radius2=(r if top is None else top) * PX, depth=length * PX)
        return self._finish(bm, name, mat, at, parent, bevel, turn)

    def ball(self, name, mat, at, r, parent, squash=(1, 1, 1)):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=24, radius=r * PX)
        bmesh.ops.scale(bm, vec=squash, verts=bm.verts)
        return self._finish(bm, name, mat, at, parent, 0, (0, 0, 0))

    def ring(self, name, mat, at, r, thick, parent, turn=(0, 0, 0)):
        bm = bmesh.new()
        n, k = 48, 14
        rows = [[bm.verts.new((PX * (r + thick * math.cos(b)) * math.cos(a), PX * (r + thick * math.cos(b)) * math.sin(a), PX * thick * math.sin(b)))
                 for b in (2 * math.pi * j / k for j in range(k))] for a in (2 * math.pi * i / n for i in range(n))]
        for i in range(n):
            for j in range(k):
                bm.faces.new((rows[i][j], rows[(i + 1) % n][j], rows[(i + 1) % n][(j + 1) % k], rows[i][(j + 1) % k]))
        return self._finish(bm, name, mat, at, parent, 0, turn)


def model(col):
    mats = {
        "brass": metal("presser_brass", "#f6c257", "#7a4a18", .30, .6),
        "iron": metal("presser_iron", "#bdb3aa", "#3d3430", .40, .5),
        "dark": metal("presser_dark_iron", "#655c58", "#221a17", .5, .5),
        "copper": metal("presser_copper", "#dd8558", "#5e2a18", .32, .6),
        "soot": metal("presser_soot", "#1d1512", "#0a0605", .9, 0),
        "eye": glow("presser_eye", "#1f8f88", .9),
        "fire": glow("presser_fire", "#ff7a1c", 1.5),
        "embers": glow("presser_embers", "#ffb43c", 1.5),
    }
    k = Kit(col, mats)
    root = k.empty("brass_presser_root", (0, 0, 0), None)
    parts = {"root": root, "mats": mats}

    for side, s in (("l", 1), ("r", -1)):
        foot = parts["foot_" + side] = k.empty("foot_" + side, (s * FOOT["x"], 0, 0), root)
        k.box(f"foot_{side}_boot", "iron", (0, FOOT["fwd"], FOOT["h"] / 2), (FOOT["w"], FOOT["d"], FOOT["h"]), foot, 2)
        k.box(f"foot_{side}_toe", "brass", (0, FOOT["fwd"] + 7.6, 2.8), (FOOT["w"] + .6, 5.4, 5), foot, 1.6)
        k.tube(f"foot_{side}_shin", "dark", (0, 0, 9), 4, 8, foot)
        k.ring(f"foot_{side}_cuff", "iron", (0, 0, 8), 4.2, 1.1, foot)

    body = parts["body"] = k.empty("body", (0, 0, 10), root)          # z below is from here
    k.box("body_belly", "iron", (0, 0, 12), (32, 19, 25), body, 3)
    k.box("body_skirt", "dark", (0, 0, 1), (34, 20, 3.4), body, 1.2)
    for side, s in (("l", 1), ("r", -1)):
        k.box(f"body_pillar_{side}", "brass", (s * 18.5, 0, 12.5), (6.4, 15, 20), body, 1.6)
        for z in (7, 16):
            k.ball(f"body_pillar_{side}_rivet_{z}", "copper", (s * 18.5, 7.6, z), 1.5, body, (1, .7, 1))
            k.ball(f"body_pillar_{side}_side_rivet_{z}", "copper", (s * 21.8, 0, z), 1.5, body, (.7, 1, 1))
    k.box("body_beam", "brass", (0, 0, 26), (50, 21, 9), body, 3.2)
    k.box("body_beam_plate", "iron", (0, 10.3, 26), (12, 1.4, 5), body, .6)
    for s in (1, -1):
        for x in (11, 18):
            k.ball(f"body_beam_rivet_{s * x}", "copper", (s * x, 10.4, 26), 1.3, body, (1, .7, 1))
            k.ball(f"body_beam_back_rivet_{s * x}", "copper", (s * x, -10.4, 26), 1.3, body, (1, .7, 1))
    k.box("fire_frame", "dark", (0, 9.4, 13), (20, 2.6, 14.5), body, 2)
    k.box("fire_mouth", "soot", (0, 10.1, 13), (16.4, 1.8, 11), body, .8)
    k.box("fire_glow", "fire", (0, 10.7, 12.4), (15, 1, 9.4), body, .4)
    k.ball("fire_embers", "embers", (0, 10.9, 9.6), 5.6, body, (1, .12, .72))
    for x in (-4, 0, 4):
        k.tube(f"fire_bar_{x}", "dark", (x, 11.7, 13), .75, 12, body, sides=12)
    k.box("pack_plate", "dark", (0, -10, 13), (24, 2, 22), body, 1)   # the finned boiler on its back
    k.tube("pack_core", "copper", (0, -13, 13), 7, 21, body, bevel=1.5)
    for i in range(5):
        k.tube(f"pack_fin_{i}", "copper", (0, -13, 5 + i * 4), 9.2, 1.7, body, bevel=.5)
    k.tube("body_collar", "iron", (0, 0, 31.6), 8.6, 3.6, body, top=7, bevel=.8)

    head = parts["head"] = k.empty("head", (0, 0, 33), body)
    k.tube("head_neck", "dark", (0, 0, 1), 6, 5, head)
    k.ball("head_dome", "brass", (0, 0, 9.5), 10, head)
    k.ring("head_seam", "iron", (0, 0, 9.5), 9.9, .9, head)
    k.tube("head_eye_barrel", "iron", (0, 9.5, 9.8), 7.2, 5, head, top=6.6, bevel=.8, turn=(90, 0, 0))
    k.ring("head_eye_rim", "dark", (0, 12, 9.8), 5.9, 1.1, head, turn=(90, 0, 0))
    k.ball("head_eye", "eye", (0, 11.6, 9.8), 5.5, head, (1, .75, 1))
    k.tube("stack", "iron", (0, -3, 22), 3.1, 10, head)
    k.tube("stack_rim", "copper", (0, -3, 26.6), 3.4, 3, head, top=4.8, bevel=.6)
    k.tube("stack_mouth", "soot", (0, -3, 28.05), 3.6, .3, head)

    ram = parts["ram"] = k.empty("ram", (0, 0, 0), root)
    k.box("ram_block", "brass", (0, 0, 1), (27, 11, 9), ram, 1.8)
    k.box("ram_face", "iron", (0, 0, -4.6), (28.5, 12, 3), ram, .8)
    for x in (-9, 9):
        k.ball(f"ram_rivet_{x}", "copper", (x, 5.5, 1.4), 1.6, ram, (1, .7, 1))
    for s in (1, -1):
        k.tube(f"ram_handle_{s}", "iron", (s * 15, 0, 1), 2.2, 6, ram, turn=(0, 90, 0))

    for side, s in (("l", 1), ("r", -1)):
        parts["shoulder_" + side] = k.ball(f"arm_{side}_shoulder", "iron", (0, 0, 0), 5.2, root)
        upper = parts["upper_" + side] = k.empty(f"arm_{side}_upper", (0, 0, 0), root)
        k.tube(f"arm_{side}_upper_tube", "iron", (0, 0, UPPER / 2), 3.7, UPPER, upper)
        parts["elbow_" + side] = k.ball(f"arm_{side}_elbow", "copper", (0, 0, 0), 4.3, root)
        fore = parts["fore_" + side] = k.empty(f"arm_{side}_fore", (0, 0, 0), root)
        k.tube(f"arm_{side}_sleeve", "iron", (0, 0, SLEEVE / 2), 3.6, SLEEVE, fore, top=4)
        k.ring(f"arm_{side}_sleeve_lip", "brass", (0, 0, SLEEVE), 3.7, .9, fore)
        rod = parts["rod_" + side] = k.tube(f"arm_{side}_rod", "iron", (0, 0, 0), 2.3, 1, root)
        rod.scale = (1, 1, 1)
        parts["hand_" + side] = k.ball(f"arm_{side}_fist", "brass", (0, 0, 0), 4.7, root, (.9, 1.05, 1))
    return parts


# --- poses -------------------------------------------------------------------------------------

def pose(parts, name, frame):
    """Sets one pose and keys it. The forearm is a piston, so the ram can go where the press needs
    it while the upper arm keeps its length."""
    p = POSES[name]
    drop, lean = p.get("body", 0), math.radians(p.get("lean", 0))
    keyed = []

    def put(part, at=None, turn=None, aim=None):
        o = parts[part]
        if at is not None:
            o.location = at
            o.keyframe_insert("location", frame=frame)
        if aim is not None:
            o.rotation_mode = "QUATERNION"
            o.rotation_quaternion = aim.to_track_quat("Z", "Y")
            o.keyframe_insert("rotation_quaternion", frame=frame)
        if turn is not None:
            o.rotation_euler = turn
            o.keyframe_insert("rotation_euler", frame=frame)
        keyed.append(o)

    put("body", P(0, 0, 10 - drop), (lean, 0, 0))
    put("head", P(0, 0, 33 - p.get("head", 0)), (math.radians(p.get("nod", 0)), 0, 0))
    fwd, z = p["ram"]
    put("ram", P(0, fwd, z))
    for side, s in (("l", 1), ("r", -1)):
        put("foot_" + side, P(s * (FOOT["x"] + p.get("feet", 0)), 0, 0))
        x, _, up = SHOULDER
        rise = up - 10                                              # the shoulder leans with the body
        shoulder = P(s * x, rise * math.sin(lean), 10 - drop + rise * math.cos(lean))
        hand = P(s * 17.5, fwd - 1, z + 1)
        reach = hand - shoulder
        far, along = reach.length, reach.normalized()
        a, b = UPPER * PX, max(14 * PX, reach.length - UPPER * PX + 1.0 * PX)
        out = P(s * p["elbow"][0], p["elbow"][1], p["elbow"][2])
        out = (out - along * out.dot(along)).normalized()
        t = (a * a - b * b + far * far) / (2 * far)
        elbow = shoulder + along * t + out * math.sqrt(max(0, a * a - t * t))
        put("shoulder_" + side, shoulder)
        put("upper_" + side, shoulder, aim=elbow - shoulder)
        put("elbow_" + side, elbow)
        put("fore_" + side, elbow, aim=hand - elbow)
        rod = parts["rod_" + side]
        put("rod_" + side, (elbow + hand) / 2, aim=hand - elbow)
        rod.scale = (1, 1, (hand - elbow).length / PX)
        rod.keyframe_insert("scale", frame=frame)
        put("hand_" + side, hand)
    for mat, key, rest in (("eye", "eye", .45), ("fire", "fire", 1), ("embers", "fire", 1)):
        socket = next(n for n in parts["mats"][mat].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"]
        full = {"eye": 1, "fire": 1.5, "embers": 1.5}[mat]
        socket.default_value = full * p.get(key, rest)
        socket.keyframe_insert("default_value", frame=frame)


# --- the rig -----------------------------------------------------------------------------------

def clear():
    """Empties the open file by hand: loading a factory file would switch the MCP add-on off."""
    bpy.data.batch_remove(list(bpy.data.objects))
    bpy.data.batch_remove(list(bpy.data.collections))
    bpy.data.orphans_purge(do_recursive=True)


def rig(scene, col):
    cam = bpy.data.objects.new("sprite_camera", bpy.data.cameras.new("sprite_camera"))
    cam.data.type, cam.data.clip_end = "ORTHO", 40
    col.objects.link(cam)
    scene.camera = cam
    # Key from the upper left, a soft fill, and a warm edge light from behind on the right.
    for name, towards, power, angle, colour in (("key", (-.62, -.62, .75), 4.2, 14, "#fff0d8"), ("fill", (.7, -.8, .15), .55, 60, "#ffe6d0"),
                                                ("edge", (.75, .75, .55), .8, 12, "#ffd9a8")):
        o = bpy.data.objects.new("light_" + name, bpy.data.lights.new("light_" + name, "SUN"))
        o.data.energy, o.data.angle, o.data.color = power, math.radians(angle), linear(colour)[:3]
        o.rotation_euler = Vector(towards).to_track_quat("Z", "Y").to_euler()
        col.objects.link(o)
    # What the metal mirrors: a dim warm room, brighter up and to the left.
    world = bpy.data.worlds.new("workshop")
    scene.world = world
    world.use_nodes = True
    t = world.node_tree
    t.nodes.clear()
    new, link = t.nodes.new, t.links.new
    out, back, ramp, dot, where = new("ShaderNodeOutputWorld"), new("ShaderNodeBackground"), new("ShaderNodeValToRGB"), new("ShaderNodeVectorMath"), new("ShaderNodeTexCoord")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector((-.5, -.25, .83)).normalized()
    link(where.outputs["Generated"], dot.inputs[0])
    link(dot.outputs["Value"], ramp.inputs[0])
    link(ramp.outputs[0], back.inputs[0])
    link(back.outputs[0], out.inputs[0])
    stops = ramp.color_ramp.elements
    stops[0].position, stops[0].color = 0, linear("#3a2a20")
    stops[1].position, stops[1].color = 1, linear("#fff2dc")
    middle = stops.new(.55)
    middle.color = linear("#8d7460")
    back.inputs[1].default_value = 1.1

    r = scene.render
    r.engine, r.film_transparent, r.dither_intensity = "CYCLES", True, 0
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
    c = scene.cycles
    c.device, c.samples, c.seed, c.use_animated_seed, c.use_denoising, c.max_bounces = "CPU", 64, 7, False, True, 5
    view = scene.view_settings
    view.view_transform, view.look, view.exposure, view.gamma = "Standard", "None", 0, 1
    return cam


def aim(cam, facing, name, pitch=PITCH):
    """The nearest foot's front edge lands on the canvas's bottom row, in every frame."""
    x = FOOT["x"] + POSES[name].get("feet", 0) + FOOT["w"] / 2
    near = {"south": FOOT["fwd"] + FOOT["d"] / 2, "north": FOOT["d"] / 2 - FOOT["fwd"], "east": x, "west": x}[facing]
    centre = (CANVAS[1] / 2 + .36 - near * math.sin(pitch)) * PX         # .36: the soles are a little off the ground
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    cam.location = [up[i] * centre + back[i] * 8 for i in range(3)]
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    cam.data.ortho_scale = max(CANVAS) * PX


def folder(repo):
    return repo.replace("\\", "/") + "/public/images/blender/brass_presser/raw/"


def build(repo):
    clear()
    scene = bpy.context.scene
    scene.name = "brass_presser"
    cols = {}
    for name in ("brass_presser", "render_rig"):
        cols[name] = bpy.data.collections.new(name)
        scene.collection.children.link(cols[name])
    parts = model(cols["brass_presser"])
    scene.frame_start, scene.frame_end = 1, len(NAMES)
    scene.timeline_markers.clear()
    for i, name in enumerate(NAMES):
        pose(parts, name, i + 1)
        scene.timeline_markers.new(name, frame=i + 1)
    cam = rig(scene, cols["render_rig"])
    scene.frame_set(1)
    aim(cam, "south", "base")
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=repo.replace("\\", "/") + "/Tools/Art/blend/brass_presser.blend")
    deps = bpy.context.evaluated_depsgraph_get()
    tris = sum(len(p.vertices) - 2 for o in cols["brass_presser"].objects if o.type == "MESH" for p in o.evaluated_get(deps).data.polygons)
    return {"file": bpy.data.filepath, "objects": len(cols["brass_presser"].objects), "triangles": tris}


def render(repo, facings, names=None):
    scene = bpy.context.scene
    root, cam, r = bpy.data.objects["brass_presser_root"], bpy.data.objects["sprite_camera"], scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = CANVAS[0] * UP, CANVAS[1] * UP, 100
    done = []
    for facing in facings:
        root.rotation_euler[2] = math.radians(FACINGS[facing])
        for name in names or NAMES:
            scene.frame_set(NAMES.index(name) + 1)
            aim(cam, facing, name)
            r.filepath = f"{folder(repo)}{name}_{facing}.png"
            bpy.ops.render.render(write_still=True)
            done.append(name + "_" + facing)
    root.rotation_euler[2] = 0
    scene.frame_set(1)
    aim(cam, "south", "base")
    r.filepath = "//"
    return {"rendered": done}


def hero(repo, name="base", turn=35, pitch=16):
    scene = bpy.context.scene
    root, cam, r = bpy.data.objects["brass_presser_root"], bpy.data.objects["sprite_camera"], scene.render
    root.rotation_euler[2] = math.radians(turn)
    scene.frame_set(NAMES.index(name) + 1)
    r.resolution_x, r.resolution_y = 720, 800
    aim(cam, "east", name, math.radians(pitch))
    cam.data.ortho_scale = 92 * PX
    cam.location = [v - u * 6 * PX for v, u in zip(cam.location, (0, math.sin(math.radians(pitch)), math.cos(math.radians(pitch))))]
    r.filepath = f"{folder(repo)}hero_{name}.png"
    bpy.ops.render.render(write_still=True)
    root.rotation_euler[2] = 0
    scene.frame_set(1)
    aim(cam, "south", "base")
    r.filepath = "//"
    return {"rendered": "hero_" + name}
