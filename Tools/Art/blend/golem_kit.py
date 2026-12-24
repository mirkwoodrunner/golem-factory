"""What every pre-rendered golem shares: metals, limbs, a poser that keys one pose a frame, the
camera, build, render and a large picture. A golem's own file gives its shapes and its poses.

    import golem_kit as G, build_clockwork_scavenger as M
    G.build(repo, M)                 # CLEARS the open scene; saves <name>.blend
    G.render(repo, M, ["south"])     # the seven poses of the named facings, into raw/
    G.hero(repo, M, "base", 35)      # one large picture

A golem module has NAME, model(k) -> parts and pose(p, parts, name). Measures as in
build_brass_presser.py: art pixels, x to the golem's left (the viewer's right), fwd, z up.
Objects whose names start with foot_ stand on the floor: the lowest of them, as the camera sees
it, lands on the canvas's bottom row.
"""
import math

import bpy
from mathutils import Matrix, Vector

import build_brass_presser as kit

PX, P = kit.PX, kit.P
CANVAS, UP, PITCH, FACINGS = kit.CANVAS, kit.UP, kit.PITCH, kit.FACINGS
NAMES = ["base", "idle_1", "work_0", "work_1", "work_2", "stall", "carry"]


def metals(name):
    m, g = kit.metal, kit.glow
    return {
        "brass": m(name + "_brass", "#f6c257", "#7a4a18", .30, .6), "copper": m(name + "_copper", "#dd8558", "#5e2a18", .32, .6),
        "iron": m(name + "_iron", "#bdb3aa", "#3d3430", .40, .5), "dark": m(name + "_dark_iron", "#655c58", "#221a17", .5, .5),
        "soot": m(name + "_soot", "#1d1512", "#0a0605", .9, 0), "eye": g(name + "_eye", "#1f8f88", .9),
        "fire": g(name + "_fire", "#ff7a1c", 1.5), "glint": g(name + "_glint", "#c9fff2", 1),
    }


class Shapes(kit.Kit):
    def rod(self, name, mat, a, b, r, parent, top=None):
        """A fixed tube from a to b, both in the parent's frame."""
        a, b = Vector(a), Vector(b)
        o = self.tube(name, mat, tuple((a + b) / 2), r, (b - a).length, parent, top=top, sides=20)
        o.rotation_euler = P(*(b - a)).to_track_quat("Z", "Y").to_euler()
        return o

    def dome(self, name, mat, at, r, parent, squash=(1, 1, 1)):
        """The upper half of a ball."""
        o = self.ball(name, mat, at, r, parent, squash)
        for v in o.data.vertices:
            v.co.z = max(v.co.z, 0)
        return o

    def limb(self, name, mat, r, parent, top=None):
        """A tube one px long that Poser.limb stretches between two points."""
        return self.tube(name, mat, (0, 0, 0), r, 1, parent, top=top, sides=24)

    def arm(self, name, parent, r=2.4, upper="iron", fore="iron", joint="copper", elbow=3.2):
        return dict(shoulder=self.ball(name + "_shoulder", joint, (0, 0, 0), elbow + .4, parent), upper=self.limb(name + "_upper", upper, r, parent),
                    elbow=self.ball(name + "_elbow", joint, (0, 0, 0), elbow, parent), fore=self.limb(name + "_fore", fore, r * .92, parent))


class Poser:
    def __init__(self, frame):
        self.frame = frame

    def put(self, o, at=None, turn=None, aim=None, scale=None):
        """at: px. turn: degrees. aim: the px direction its z points in."""
        if at is not None:
            o.location = P(*at)
            o.keyframe_insert("location", frame=self.frame)
        if turn is not None:
            o.rotation_euler = [math.radians(v) for v in turn]
            o.keyframe_insert("rotation_euler", frame=self.frame)
        if aim is not None:
            o.rotation_mode = "QUATERNION"
            o.rotation_quaternion = P(*aim).to_track_quat("Z", "Y")
            o.keyframe_insert("rotation_quaternion", frame=self.frame)
        if scale is not None:
            o.scale = scale
            o.keyframe_insert("scale", frame=self.frame)

    def limb(self, o, a, b):
        a, b = Vector(a), Vector(b)
        self.put(o, tuple((a + b) / 2), aim=tuple(b - a), scale=(1, 1, (b - a).length))

    def arm(self, arm, shoulder, hand, upper, fore, bend):
        """Two bones to a hand; bend is the way the elbow points. Out of reach, the forearm slides
        out like a piston. Returns the forearm's direction."""
        s, h, bend = Vector(shoulder), Vector(hand), Vector(bend)
        far = (h - s).length
        along = (h - s).normalized()
        fore = max(fore, far - upper + .5, upper - far + .5)
        t = (upper * upper - fore * fore + far * far) / (2 * far)
        out = (bend - along * bend.dot(along)).normalized()
        e = s + along * t + out * math.sqrt(max(0, upper * upper - t * t))
        self.put(arm["shoulder"], tuple(s))
        self.put(arm["elbow"], tuple(e))
        self.limb(arm["upper"], s, e)
        self.limb(arm["fore"], e, h)
        return tuple((h - e).normalized())

    def lamp(self, mat, strength):
        socket = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"]
        socket.default_value = strength
        socket.keyframe_insert("default_value", frame=self.frame)


def carried(at, lean, point, side=0):
    """Where a body's own point (x, fwd, z) is once the body stands at `at` and leans, in degrees."""
    x, f, z = point
    a, b = math.radians(lean), math.radians(side)
    x, z = x * math.cos(b) + z * math.sin(b), z * math.cos(b) - x * math.sin(b)
    return at[0] + x, at[1] + f * math.cos(a) + z * math.sin(a), at[2] + z * math.cos(a) - f * math.sin(a)


def aim(cam, pitch=PITCH, canvas=CANVAS):
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    low = 1e9
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.startswith("foot_"):
            e = o.evaluated_get(deps)
            low = min(low, min((e.matrix_world @ v.co).z * math.cos(pitch) + (e.matrix_world @ v.co).y * math.sin(pitch) for v in e.data.vertices))
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    centre = low + canvas[1] / 2 * PX
    cam.location = [up[i] * centre + back[i] * 8 for i in range(3)]
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    cam.data.ortho_scale = max(canvas) * PX


class on_card:
    """Renders on the graphics card while inside (about 2.5 s a frame, not 8.6), then puts Blender's
    own setting back. The first render on a new driver compiles for about two minutes."""

    def __enter__(self):
        self.prefs = bpy.context.preferences.addons["cycles"].preferences
        self.was = self.prefs.compute_device_type
        try:
            self.prefs.compute_device_type = "OPTIX"
            self.prefs.get_devices()
            bpy.context.scene.cycles.device = "GPU"
        except TypeError:                                   # no such card here: the processor does it
            pass

    def __exit__(self, *_):
        bpy.context.scene.cycles.device = "CPU"
        self.prefs.compute_device_type = self.was


def folder(repo, name):
    return f"{repo}/public/images/blender/{name}/raw/".replace("\\", "/")


def build(repo, mod):
    kit.clear()
    scene = bpy.context.scene
    scene.name = mod.NAME
    cols = {}
    for name in (mod.NAME, "render_rig"):
        cols[name] = bpy.data.collections.new(name)
        scene.collection.children.link(cols[name])
    k = Shapes(cols[mod.NAME], metals(mod.NAME))
    root = k.empty(mod.NAME + "_root", (0, 0, 0), None)
    parts = mod.model(k, root)
    scene.frame_start, scene.frame_end = 1, len(NAMES)
    scene.timeline_markers.clear()
    for i, name in enumerate(NAMES):
        mod.pose(Poser(i + 1), parts, k.mats, name)
        scene.timeline_markers.new(name, frame=i + 1)
    cam = kit.rig(scene, cols["render_rig"])
    scene.frame_set(1)
    aim(cam)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=f"{repo}/Tools/Art/blend/{mod.NAME}.blend")
    return {"file": bpy.data.filepath, "objects": len(cols[mod.NAME].objects)}


def shoot(repo, mod, turn, name, path, size, pitch=PITCH, wide=None):
    scene, r = bpy.context.scene, bpy.context.scene.render
    root, cam = bpy.data.objects[mod.NAME + "_root"], scene.camera
    r.resolution_x, r.resolution_y, r.resolution_percentage = *size, 100
    root.rotation_euler[2] = math.radians(turn)
    scene.frame_set(NAMES.index(name) + 1)
    aim(cam, pitch)
    if wide:
        cam.data.ortho_scale = wide * PX
    r.filepath = folder(repo, mod.NAME) + path + ".png"
    bpy.ops.render.render(write_still=True)
    root.rotation_euler[2] = 0
    scene.frame_set(1)
    aim(cam)
    r.filepath = "//"


def render(repo, mod, facings, names=None):
    done = []
    with on_card():
        for f in facings:
            for n in names or NAMES:
                shoot(repo, mod, FACINGS[f], n, f"{n}_{f}", (CANVAS[0] * UP, CANVAS[1] * UP))
                done.append(f"{n}_{f}")
    return {"rendered": done}


def hero(repo, mod, name="base", turn=35, pitch=12, label=None):
    shoot(repo, mod, turn, name, f"hero_{label or name}", (560, 760), math.radians(pitch), 104)
