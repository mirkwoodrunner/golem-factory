"""Builds prop_barrel in 3D and renders it at 8x. Run inside Blender 5.2, through its MCP server:

    ns = {}; exec(open(r"<repo>/Tools/Art/blend/build_prop_barrel.py").read(), ns); result = ns["run"](r"<repo>")

It CLEARS the open scene, saves Tools/Art/blend/prop_barrel.blend and writes the raw renders to
public/images/blender/prop_barrel/raw/. pack_sprite.py, beside it, makes the sprite from them.

The convention: 1 unit = 1 cell = 64 px, the origin at the centre of the base, the front toward -Y.
The camera never moves: another facing is prop_barrel_root turned about Z. The light is in the
materials (the face's direction against one fixed upper-left key, cut into palette.json tones), so
a turned model is lit correctly and every pixel is a palette colour.
"""
import math

import bpy

PX = 1 / 64
CANVAS = (40, 56)
FOOT = 1                                # rows under the contact line (SpritePivots: 1/56)
UP = 8
STAVES = 16
PITCH = math.asin(6 / 36)               # the lid of today's sprite is an ellipse 36 x 6 px
END, BELLY = 18, 20                     # radii in px: outside and between the outer hoops
CHIME = 1.2                             # px of the staves' top edge, under the lid
HOOP_ROWS = (12, 30, 44)                # today's hoops, in rows from the top; each is 3 px tall
KEY = (-0.55, -0.60, 0.0)               # toward the light; its height is in the lid's own tone
STOPS = (0.0, 0.5, 0.675, 0.85)         # where each tone starts, on (N.L + 1) / 2
TONES = {                               # palette.json colours, dark to light
    "stave": ("#432e25", "#553c30", "#775039", "#815e47"),
    "hoop": ("#574430", "#574430", "#7d7153", "#967850"),
    "seam": "#432e25", "chime": "#553c30", "rim": "#775039", "lid": "#815e47",
}


def linear(text):
    c = [int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c] + [1]


def material(name, tones):
    m = bpy.data.materials.new("prop_barrel_" + name)
    m.use_nodes = True
    tree = m.node_tree
    tree.nodes.clear()
    new, link = tree.nodes.new, tree.links.new
    out, glow = new("ShaderNodeOutputMaterial"), new("ShaderNodeEmission")
    link(glow.outputs[0], out.inputs[0])
    if isinstance(tones, str):
        glow.inputs[0].default_value = linear(tones)
        return m
    face, flat, unit, dot = new("ShaderNodeNewGeometry"), new("ShaderNodeVectorMath"), new("ShaderNodeVectorMath"), new("ShaderNodeVectorMath")
    half, ramp = new("ShaderNodeMath"), new("ShaderNodeValToRGB")
    flat.operation, unit.operation, dot.operation, half.operation = "MULTIPLY", "NORMALIZE", "DOT_PRODUCT", "MULTIPLY_ADD"
    flat.inputs[1].default_value = (1, 1, 0)
    size = math.sqrt(sum(v * v for v in KEY))
    dot.inputs[1].default_value = [v / size for v in KEY]
    half.inputs[1].default_value = half.inputs[2].default_value = .5
    link(face.outputs["True Normal"], flat.inputs[0])
    link(flat.outputs[0], unit.inputs[0])
    link(unit.outputs[0], dot.inputs[0])
    link(dot.outputs["Value"], half.inputs[0])
    link(half.outputs[0], ramp.inputs[0])
    link(ramp.outputs[0], glow.inputs[0])
    ramp.color_ramp.interpolation = "CONSTANT"
    stops = ramp.color_ramp.elements
    while len(stops) < len(STOPS):
        stops.new(.5)
    for stop, at in zip(stops, STOPS):
        stop.position = at
    for stop, tone in zip(stops, tones):
        stop.color = linear(tone)
    return m


def clear():
    """Empties the open file by hand: loading a factory file would switch the MCP add-on off."""
    bpy.data.batch_remove(list(bpy.data.objects))
    bpy.data.batch_remove(list(bpy.data.collections))
    bpy.data.orphans_purge(do_recursive=True)


def build(scene):
    made = {}
    for name in ("prop_barrel", "render_rig", "reference"):
        made[name] = bpy.data.collections.new(name)
        scene.collection.children.link(made[name])
    col = made["prop_barrel"]
    root = bpy.data.objects.new("prop_barrel_root", None)
    col.objects.link(root)
    mats = {name: material(name, tones) for name, tones in TONES.items()}
    tall = (CANVAS[1] - FOOT - 2 * END * math.sin(PITCH)) / math.cos(PITCH)   # fills the canvas once tilted

    def at(r, a, z):
        return (r * PX * math.sin(a), -r * PX * math.cos(a), z * PX)

    def mesh(name, quads, slots):
        """quads: (corners, slot name); no shared corners, so every face keeps its own flat tone."""
        verts, faces = [], []
        for corners, _ in quads:
            faces.append(tuple(range(len(verts), len(verts) + len(corners))))
            verts.extend(corners)
        data = bpy.data.meshes.new(name)
        data.from_pydata(verts, [], faces)
        for slot in slots:
            data.materials.append(mats[slot])
        for polygon, (_, slot) in zip(data.polygons, quads):
            polygon.material_index = slots.index(slot)
        data.update()
        o = bpy.data.objects.new(name, data)
        o.parent = root
        col.objects.link(o)

    hoops = [tall * (1 - (row + 1.5) / (CANVAS[1] - FOOT)) for row in HOOP_ROWS]
    step = 2 * math.pi / STAVES
    gap = step * .09
    quads = []
    for z0, z1, r in ((0, hoops[2], END), (hoops[2], hoops[0], BELLY), (hoops[0], tall - CHIME, END)):
        for k in range(STAVES):
            a, b = (k - .5) * step, (k + .5) * step
            quads.append(((at(r, a + gap, z0), at(r, b - gap, z0), at(r, b - gap, z1), at(r, a + gap, z1)), "stave"))
            quads.append(((at(r, b - gap, z0), at(r, b + gap, z0), at(r, b + gap, z1), at(r, b - gap, z1)), "seam"))
    for k in range(STAVES):         # the dark line that keeps the lid apart from the lit staves
        a, b = (k - .5) * step, (k + .5) * step
        quads.append(((at(END, a, tall - CHIME), at(END, b, tall - CHIME), at(END, b, tall), at(END, a, tall)), "chime"))
    mesh("prop_barrel_staves", quads, ["stave", "seam", "chime"])

    ring = [(k - .5) * step for k in range(STAVES)]
    inner = END - 2
    quads = [((at(inner, a, tall), at(END, a, tall), at(END, a + step, tall), at(inner, a + step, tall)), "rim") for a in ring]
    quads += [((at(inner, a, tall), at(inner, a + step, tall), at(inner, a + step, tall - 1), at(inner, a, tall - 1)), "seam") for a in ring]
    quads.append((tuple(at(inner, a, tall - 1) for a in ring), "lid"))
    quads.append((tuple(at(END, -a, 0) for a in ring), "seam"))
    mesh("prop_barrel_lid", quads, ["rim", "seam", "lid"])

    turns = 48
    for n, z in enumerate(hoops):
        quads = []
        for k in range(turns):
            a, b, r = 2 * math.pi * k / turns, 2 * math.pi * (k + 1) / turns, BELLY + .3
            # Closed to the staves above and below. A lip slopes a hair, so its flattened direction
            # is outward and it takes the hoop's own tone.
            for lip, side in ((z + 1.5, 1), (z - 1.5, -1)):
                back = lip + side * .02
                edge = (at(END - 1, a, back), at(r, a, lip), at(r, b, lip), at(END - 1, b, back))
                quads.append((edge if side > 0 else edge[::-1], "hoop"))
            quads.append(((at(r, a, z - 1.5), at(r, b, z - 1.5), at(r, b, z + 1.5), at(r, a, z + 1.5)), "hoop"))
        mesh(f"prop_barrel_hoop_{n}", quads, ["hoop"])
    return root, made


def aim(cam, pitch):
    """The barrel's lowest visible point lands on the contact line, whatever the pitch."""
    centre = (-END * math.sin(pitch) - FOOT + CANVAS[1] / 2) * PX
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    cam.location = [up[i] * centre + back[i] * 5 for i in range(3)]
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)


def run(repo):
    repo = repo.replace("\\", "/")
    raw = repo + "/public/images/blender/prop_barrel/raw/"
    clear()
    scene = bpy.context.scene
    scene.name = "prop_barrel"
    root, made = build(scene)
    cam = bpy.data.objects.new("sprite_camera", bpy.data.cameras.new("sprite_camera"))
    made["render_rig"].objects.link(cam)
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", max(CANVAS) * PX, 20
    scene.camera = cam

    r = scene.render
    r.engine, r.film_transparent, r.filter_size, r.dither_intensity = "BLENDER_EEVEE", True, 0, 0
    r.resolution_x, r.resolution_y, r.resolution_percentage = CANVAS[0] * UP, CANVAS[1] * UP, 100
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
    scene.eevee.taa_render_samples = 1
    view = scene.view_settings
    view.view_transform, view.look, view.exposure, view.gamma = "Standard", "None", 0, 1

    def shot(name):
        r.filepath = raw + name + ".png"
        bpy.ops.render.render(write_still=True)

    aim(cam, PITCH)
    shot("south")
    for name, degrees in (("turn_45", 45), ("turn_90", 90), ("turn_180", 180)):     # preview only
        root.rotation_euler[2] = math.radians(degrees)
        shot(name)
    root.rotation_euler[2] = 0
    cam.data.ortho_scale = 72 * PX
    aim(cam, math.radians(35))
    shot("high")
    cam.data.ortho_scale = max(CANVAS) * PX
    aim(cam, PITCH)
    r.filepath = "//"

    image = bpy.data.images.load(repo + "/godot/art/prop_barrel.png")
    image.pack()
    ref = bpy.data.objects.new("reference_sprite", None)
    ref.empty_display_type, ref.data, ref.empty_display_size = "IMAGE", image, max(CANVAS) * PX
    ref.rotation_euler, ref.location, ref.hide_render = (math.pi / 2, 0, 0), (0, .6, (CANVAS[1] / 2 - FOOT) * PX), True
    made["reference"].objects.link(ref)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=repo + "/Tools/Art/blend/prop_barrel.blend")
    return {"file": bpy.data.filepath, "pitch": math.degrees(PITCH),
            "collections": {c.name: [o.name for o in c.objects] for c in made.values()},
            "triangles": sum(len(p.vertices) - 2 for o in made["prop_barrel"].objects if o.type == "MESH" for p in o.data.polygons)}
