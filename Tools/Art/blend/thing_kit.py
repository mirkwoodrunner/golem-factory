"""Buildings, props, carts and goods: things that stand still and face one way. A module has THINGS,
name -> (make, camera pitch in degrees, states). make(k, root) models one in art pixels and may
return a function that sets a state.

    import thing_kit as T, build_buildings as M
    T.run(repo, M, ["depot"])       # CLEARS the open scene; saves depot.blend, renders its states

The camera frames the model to today's sprite: same canvas, same bottom row, as large as fits in
today's picture less a pixel for the outline. run reports how far the shape is from today's.
"""
import math
import os
import random

import bmesh
import bpy
import numpy as np
from mathutils import Vector

import build_brass_presser as kit
import golem_kit as G

PX, P = kit.PX, kit.P

WOODS = {"wood": ("#8a5638", "#371c10"), "wood2": ("#74462f", "#2e180f"), "wood3": ("#5a3425", "#24120b"), "pine": ("#b5814f", "#5a3520")}


def bricks(name, one, two, mortar, wide=9, tall=4.5):
    m = kit.metal(name, one, mortar, .85, 0)
    t = m.node_tree
    new, link = t.nodes.new, t.links.new
    where, split, add, join, tex = new("ShaderNodeTexCoord"), new("ShaderNodeSeparateXYZ"), new("ShaderNodeMath"), new("ShaderNodeCombineXYZ"), new("ShaderNodeTexBrick")
    link(where.outputs["Object"], split.inputs[0])
    link(split.outputs[0], add.inputs[0])
    link(split.outputs[1], add.inputs[1])
    link(add.outputs[0], join.inputs[0])
    link(split.outputs[2], join.inputs[1])
    link(join.outputs[0], tex.inputs["Vector"])
    for socket, value in (("Color1", kit.linear(one)), ("Color2", kit.linear(two)), ("Mortar", kit.linear(mortar)), ("Scale", 1), ("Mortar Size", .55 * PX),
                          ("Mortar Smooth", .2), ("Brick Width", wide * PX), ("Row Height", tall * PX)):
        tex.inputs[socket].default_value = value
    mix = next(n for n in t.nodes if n.type == "MIX_RGB")
    link(tex.outputs["Color"], mix.inputs[2])
    return m


def flame(name, stops):
    """Fire: its own light, palest low in the middle of a tongue, deepest at its tip and edges."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    new, link = t.nodes.new, t.links.new
    where, split, edge, far, ramp, light, out = (new("ShaderNode" + n) for n in ("TexCoord", "SeparateXYZ", "LayerWeight", "Math", "ValToRGB", "Emission", "OutputMaterial"))
    edge.inputs["Blend"].default_value = .42
    far.operation, far.inputs[1].default_value = "MULTIPLY_ADD", .5
    link(where.outputs["Generated"], split.inputs[0])
    link(edge.outputs["Facing"], far.inputs[0])
    link(split.outputs[2], far.inputs[2])
    link(far.outputs[0], ramp.inputs[0])
    link(ramp.outputs[0], light.inputs[0])
    link(light.outputs[0], out.inputs[0])
    steps = ramp.color_ramp.elements
    steps[0].position, steps[0].color = stops[0][0], kit.linear(stops[0][1])
    steps[1].position, steps[1].color = stops[-1][0], kit.linear(stops[-1][1])
    for at, colour in stops[1:-1]:
        steps.new(at).color = kit.linear(colour)
    return m


def materials():
    m = G.metals("thing")
    for name, (colour, dark) in WOODS.items():
        m[name] = kit.metal("thing_" + name, colour, dark, .6, 0)
    m["deep"] = kit.metal("thing_deep_copper", "#9c5239", "#381812", .38, .55)
    m["steel"] = kit.metal("thing_steel", "#8d8782", "#2c2624", .45, .5)
    m["stone"] = kit.metal("thing_stone", "#837d79", "#332e2c", .85, 0)
    m["stone2"] = kit.metal("thing_stone_dark", "#4d4846", "#1f1b1b", .85, 0)
    m["cream"] = kit.metal("thing_cream", "#ead8c0", "#94755f", .6, 0)
    m["brick"] = bricks("thing_brick", "#9a5a41", "#7f4634", "#4a2c22")
    m["embers"] = kit.glow("thing_embers", "#ffc04a", 1.4)
    m["embers_low"] = kit.glow("thing_embers_low", "#f0641c", .8)
    m["fire"] = kit.glow("thing_fire", "#ff7a1c", 1.2)
    m["flame_deep"] = flame("thing_flame_deep", ((0, "#ff9a26"), (.3, "#f77a1a"), (.62, "#dd5216"), (1, "#a83412")))
    m["flame"] = flame("thing_flame", ((0, "#ffe07a"), (.28, "#ffbe3c"), (.58, "#ff8f20"), (1, "#e05a16")))
    m["flame_core"] = flame("thing_flame_core", ((0, "#fffbe0"), (.35, "#fff0a0"), (.7, "#ffd24c"), (1, "#ffa52c")))
    m["lamp"] = kit.glow("thing_lamp", "#ffe2a0", .8)
    for name, colour, dark, rough, shine in (
            ("ice", "#c4e6ec", "#6f9fb0", .15, .1), ("zinc", "#dde7ec", "#66747c", .35, .35), ("coal", "#37343d", "#0f0d12", .35, .1), ("coke", "#605d69", "#26242c", .8, .1),
            ("violet", "#7c6785", "#2f2436", .4, .1), ("malachite", "#4fae66", "#1c4a30", .4, 0), ("earth", "#74604f", "#2f241c", .85, 0), ("rust", "#95502f", "#3f1b10", .75, .2), ("darkrust", "#6b3724", "#2b120b", .75, .2), ("leaf", "#5f7d4c", "#27381f", .8, 0), ("lavender", "#a076b4", "#4a2c5c", .7, 0),
            ("marigold", "#f0a33a", "#94501a", .7, 0), ("water", "#2c8680", "#123f40", .12, .1), ("foam", "#d3f3ee", "#7fb8b4", .4, 0), ("banner_green", "#4c6a4c", "#1f2f22", .85, 0),
            ("banner_plum", "#4a3f5e", "#1d1828", .85, 0), ("tarp", "#c4ad93", "#6d5746", .85, 0),
            ("teal_dark", "#1f6b69", "#0d3334", .5, 0), ("dial", "#f3f6f0", "#a7a89c", .5, 0), ("rubber", "#48464e", "#1a181d", .7, 0), ("rubber2", "#37353c", "#141217", .7, 0), ("wall_wood", "#462c22", "#1e120e", .7, 0), ("wall_wood2", "#38231c", "#180e0b", .7, 0), ("wall_rail", "#735a2c", "#33260f", .6, .2), ("ochre", "#b99544", "#5a441a", .6, .2),
            ("cloth_red", "#a04a28", "#4f1f12", .85, 0), ("cloth_cream", "#bfa88e", "#6d5646", .85, 0), ("cloth_coal", "#4f5058", "#222226", .85, 0), ("cloth_green", "#447a4a", "#1d3f25", .85, 0),
            ("cloth_zinc", "#6c8ca6", "#33475a", .85, 0), ("dim", "#8c8796", "#3a3646", .3, 0), ("hotpipe", "#ffb04a", "#a5521a", .35, .3)):
        m[name] = kit.metal("thing_" + name, colour, dark, rough, shine)
    m["brick_dark"] = bricks("thing_brick_dark", "#483029", "#33211d", "#1a110f", 16, 7)
    m["ashlar"] = bricks("thing_ashlar", "#8f867f", "#7a716b", "#4b4441", 24, 11)
    m["ashlar2"] = bricks("thing_ashlar_dark", "#736b67", "#645d5a", "#3f3937", 24, 9)
    m["tower_brick"] = bricks("thing_tower_brick", "#96573d", "#7b4431", "#472a20", 12, 6)
    m["shingle"] = bricks("thing_shingle", "#61402f", "#4e3226", "#2a1912", 13, 6)
    m["slate"] = bricks("thing_slate", "#55525a", "#45424b", "#232128", 11, 6)
    m["window"] = kit.glow("thing_window", "#ffb044", .85)
    m["hot"] = kit.glow("thing_hot", "#ff9a2e", .28)
    node = next(n for n in m["hot"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs
    node["Base Color"].default_value, node["Roughness"].default_value = kit.linear("#f0a243"), .35
    m["paper"] = kit.glow("thing_paper", "#ff9d3c", .75)
    m["aether"] = kit.glow("thing_aether", "#4fd3c4", .22)
    glass = next(n for n in m["aether"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs
    glass["Base Color"].default_value = kit.linear("#45c2b4")
    m["slag"] = kit.metal("thing_slag", "#756972", "#2a2328", .8, .1)
    m["slag2"] = kit.metal("thing_slag_dark", "#554a55", "#1f191f", .8, .1)
    m["signal"] = kit.glow("thing_signal", "#7fd08f", .5)
    m["teal"] = kit.glow("thing_teal", "#36b5aa", .5)
    return m


class Things(G.Shapes):
    def planks(self, name, mats, at, size, n, parent, axis="z", gap=.5, bevel=.6):
        """A block of n boards laid along x, stacked up z (or side by side along x)."""
        self.box(name + "_core", "wood3", at, [v - 1.2 for v in size], parent, .2)
        x, f, z = at
        for i in range(n):
            if axis == "z":
                step = size[2] / n
                spot, one = (x, f, z - size[2] / 2 + step * (i + .5)), (size[0], size[1], step - gap)
            else:
                step = size[0] / n
                spot, one = (x - size[0] / 2 + step * (i + .5), f, z), (step - gap, size[1], size[2])
            self.box(f"{name}_{i}", mats[i % len(mats)], spot, one, parent, bevel)

    def crate(self, name, at, size, parent, n=3, turn=0, mats=("wood", "wood2"), frame="pine"):
        """at is the middle of its underside."""
        c = self.empty(name, at, parent)
        c.rotation_euler[2] = math.radians(turn)
        w, d, h = size
        self.planks(name + "_side", mats, (0, 0, h / 2), (w - 1.4, d - 1.4, h - .6), n, c)
        for z in (1.4, h - 1.4):
            for s in (1, -1):
                self.box(f"{name}_rail_{z}_{s}", frame, (0, s * (d / 2 - .6), z), (w, 1.6, 2.6), c, .5)
                self.box(f"{name}_end_{z}_{s}", frame, (s * (w / 2 - .6), 0, z), (1.6, d, 2.6), c, .5)
        for sx in (1, -1):
            for sy in (1, -1):
                self.box(f"{name}_post_{sx}_{sy}", frame, (sx * (w / 2 - 1), sy * (d / 2 - 1), h / 2), (2.6, 2.6, h), c, .5)
        return c

    def pipe(self, name, mat, points, r, parent):
        for i, (a, b) in enumerate(zip(points, points[1:])):
            self.rod(f"{name}_{i}", mat, a, b, r, parent)
        for i, a in enumerate(points[1:-1]):
            self.ball(f"{name}_bend_{i}", mat, a, r, parent)

    def cog(self, name, mat, at, r, thick, parent, teeth=8, turn=(90, 0, 0), hub="dark", bite=None):
        """Lies flat unless turned; the default stands it up facing forward."""
        g = self.empty(name, at, parent)
        g.rotation_euler = [math.radians(v) for v in turn]
        bite = bite or r * .3
        self.tube(name + "_disc", mat, (0, 0, 0), r - bite * .6, thick, g, bevel=min(.6, thick / 4))
        for i in range(teeth):
            a = 2 * math.pi * i / teeth
            self.box(f"{name}_tooth_{i}", mat, ((r - bite * .5) * math.cos(a), -(r - bite * .5) * math.sin(a), 0), (bite * 1.7, 2 * r / teeth * 1.35, thick * .94), g, .3, (0, 0, math.degrees(a)))
        self.tube(name + "_hub", hub, (0, 0, 0), r * .32, thick + .8, g, bevel=.2)
        return g

    def lathe(self, name, mat, at, profile, parent, arc=(0, 360), sides=40, turn=(0, 0, 0)):
        """A profile of (radius, z) points spun about z; less than a full turn is closed into a stave."""
        bm, whole = bmesh.new(), arc[1] - arc[0] >= 360
        n = sides if whole else max(2, int(sides * (arc[1] - arc[0]) / 360) + 1)
        rows = [[bm.verts.new((max(r, .01) * PX * math.sin(a), -max(r, .01) * PX * math.cos(a), z * PX)) for r, z in profile]
                for a in (math.radians(arc[0] + (arc[1] - arc[0]) * i / (n if whole else n - 1)) for i in range(n))]
        for i in range(n if whole else n - 1):
            a, b = rows[i], rows[(i + 1) % n]
            for j in range(len(profile) - 1):
                bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
        return self._finish(bm, name, mat, at, parent, 0, turn)

    def wedge(self, name, mat, at, size, parent, taper=.7, bevel=.7, turn=(0, 0, 0)):
        """An ingot: a block narrower at the top. at is the middle of its underside."""
        o = self.box(name, mat, at, size, parent, bevel, turn)
        for v in o.data.vertices:
            if v.co.z > 0:
                v.co.x, v.co.y = v.co.x - math.copysign((1 - taper) * min(size[:2]) / 2 * PX, v.co.x), v.co.y - math.copysign((1 - taper) * min(size[:2]) / 2 * PX, v.co.y)
            v.co.z += size[2] / 2 * PX
        return o

    def barrel(self, name, at, r, h, parent, mats=("wood", "wood2"), lid="pine", staves=16, hoop="steel"):
        b = self.empty(name, at, parent)
        belly = lambda t: r * (.86 + .14 * math.sin(math.pi * t))
        for i in range(staves):
            step = 360 / staves
            self.lathe(f"{name}_stave_{i}", mats[i % len(mats)], (0, 0, 0), [(belly(t / 8), h * t / 8) for t in range(9)] + [(belly(1) - r * .1, h), (belly(1) - r * .12, h * .5)],
                       b, (i * step + .9, (i + 1) * step - .9), 120)
        self.tube(name + "_dark", "wood3", (0, 0, h / 2 - .4), r * .84, h - 1.6, b)
        if lid:
            self.tube(name + "_lid", lid, (0, 0, h - 1.8), r * .78, 1.6, b, bevel=.4)
        for t in (.1, .34, .66, .9):
            self.tube(f"{name}_hoop_{t}", hoop, (0, 0, h * t), belly(t) + .7, h * .055, b, bevel=.4)
        return b

    def cutout(self, name, mat, at, points, thick, parent, bevel=.4, turn=(0, 0, 0)):
        """A flat shape facing forward, from its (x, z) outline."""
        bm = bmesh.new()
        front = [bm.verts.new((x * PX, -thick / 2 * PX, z * PX)) for x, z in points]
        back = [bm.verts.new((x * PX, thick / 2 * PX, z * PX)) for x, z in points]
        bm.faces.new(front)
        bm.faces.new(list(reversed(back)))
        for i in range(len(points)):
            j = (i + 1) % len(points)
            bm.faces.new((front[j], front[i], back[i], back[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return self._finish(bm, name, mat, at, parent, bevel, turn)

    def rope(self, name, mat, a, b, sag, r, parent, n=12):
        dot = lambda t: tuple(p + (q - p) * t - (sag * (1 - (2 * t - 1) ** 2) if i == 2 else 0) for i, (p, q) in enumerate(zip(a, b)))
        for i in range(n):
            self.rod(f"{name}_{i}", mat, dot(i / n), dot((i + 1) / n), r, parent)

    def window(self, name, at, w, h, parent, frame="stone", bars=(1, 1), sill=True):
        """at is the middle of the pane; it stands out of the wall by a couple of pixels."""
        x, f, z = at
        self.box(name + "_frame", frame, (x, f, z), (w + 6, 3, h + 6), parent, .8)
        self.box(name + "_pane", "window", (x, f + 1.4, z), (w, .8, h), parent)
        self.box(name + "_low", "fire", (x, f + 1.6, z - h * .34), (w, .7, h * .32), parent)
        for i in range(bars[0]):
            self.box(f"{name}_up_{i}", "dark", (x - w / 2 + w * (i + 1) / (bars[0] + 1), f + 2.2, z), (1.6, 1, h), parent, .2)
        for i in range(bars[1]):
            self.box(f"{name}_across_{i}", "dark", (x, f + 2.2, z - h / 2 + h * (i + 1) / (bars[1] + 1)), (w, 1, 1.6), parent, .2)
        if sill:
            self.box(name + "_sill", frame, (x, f + 1.4, z - h / 2 - 3.4), (w + 10, 6, 3), parent, .8)

    def crystal(self, name, mat, at, r, h, parent, lean=(0, 0, 0)):
        c = self.empty(name, at, parent)
        c.rotation_euler = [math.radians(v) for v in lean]
        self.tube(name + "_stem", mat, (0, 0, h * .36), r * .82, h * .72, c, top=r, sides=6)
        self.tube(name + "_point", mat, (0, 0, h * .86), r, h * .28, c, top=.1, sides=6)
        return c

    def rock(self, name, mat, at, r, h, parent, seed=1, sides=11, rings=6, point=.12, rough=.22):
        """A faceted heap or lump: a cone of jittered rings."""
        rnd, bm = random.Random(seed), bmesh.new()
        rows = []
        for j in range(rings + 1):
            t = j / rings
            q = (1 - t) ** .85 * (1 - point) + point
            rows.append([bm.verts.new([v * PX for v in (q * r * (1 + rnd.uniform(-rough, rough)) * math.cos(a), q * r * (1 + rnd.uniform(-rough, rough)) * math.sin(a),
                                                       h * t + (rnd.uniform(-.5, .5) * h / rings if 0 < j else 0))])
                         for a in (2 * math.pi * (i + .5 * (j % 2)) / sides for i in range(sides))])
        for low, high in zip(rows, rows[1:]):
            for i in range(sides):
                bm.faces.new((low[i], low[(i + 1) % sides], high[(i + 1) % sides]))
                bm.faces.new((low[i], high[(i + 1) % sides], high[i]))
        bm.faces.new(rows[-1])
        bm.faces.new(list(reversed(rows[0])))
        o = self._finish(bm, name, mat, at, parent, 0, (0, 0, 0))
        for polygon in o.data.polygons:
            polygon.use_smooth = False
        return o

    def lump(self, name, mat, at, r, parent, seed=1, squash=(1, 1, .8), rough=.16):
        rnd, bm = random.Random(seed), bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r * PX)
        for v in bm.verts:
            v.co *= 1 + rnd.uniform(-rough, rough)
        bmesh.ops.scale(bm, vec=squash, verts=bm.verts)
        o = self._finish(bm, name, mat, at, parent, 0, (0, 0, 0))
        for polygon in o.data.polygons:
            polygon.use_smooth = False
        return o

    def tongue(self, name, mat, at, r, h, parent, sway=0, lean=0, phase=0, deep=.62):
        """One flame: a teardrop whose tip curls. Its colour comes from its height and its edges."""
        bm = bmesh.new()
        rings, sides, rows = 16, 20, []
        for i in range(rings + 1):
            t = i / rings
            wide = r * (math.sin(math.pi * min(1, t / .28) / 2) if t < .28 else (1 - ((t - .28) / .72) ** 1.35)) + .02
            x = sway * t * math.sin(2.6 * t * math.pi / 1.4 + phase) + lean * t * t
            y = sway * .5 * t * math.cos(2.2 * t + phase)
            rows.append([bm.verts.new(((x + wide * math.cos(a)) * PX, (y + wide * deep * math.sin(a)) * PX, h * t * PX))
                         for a in (2 * math.pi * n / sides for n in range(sides))])
        for low, high in zip(rows, rows[1:]):
            for n in range(sides):
                bm.faces.new((low[n], low[(n + 1) % sides], high[(n + 1) % sides], high[n]))
        bm.faces.new(list(reversed(rows[0])))
        bm.faces.new(rows[-1])
        return self._finish(bm, name, mat, at, parent, 0, (0, 0, 0))

    def fire(self, name, at, w, h, parent, seed=1, light=1.0, sparks=0):
        """A fire facing forward: deep flames behind, bright ones before them, and the light it throws.
        at is the middle of its foot."""
        rnd = random.Random(seed)
        g = self.empty(name, at, parent)
        for layer, (mat, n, f, tall, spread, fat) in enumerate((("flame_deep", 5, -3.2, 1, .40, .135), ("flame", 6, 0, .78, .38, .115), ("flame_core", 5, 3, .6, .27, .09))):
            for i in range(n):
                u = (i - (n - 1) / 2) / ((n - 1) / 2)
                high = h * tall * (1 - .58 * abs(u) ** 1.3) * rnd.uniform(.82, 1.08)
                self.tongue(f"{name}_{mat}_{i}", mat, (u * w * spread + rnd.uniform(-.4, .4), f * w / 24 + rnd.uniform(-.8, .8), -.6), w * fat * rnd.uniform(.85, 1.2), high, g,
                            w * .055 * rnd.uniform(.7, 1.3), -u * w * .05 + rnd.uniform(-1, 1) * w * .03, rnd.uniform(0, 6.3))
        for i in range(sparks):
            a = rnd.uniform(-1, 1)
            self.ball(f"{name}_spark_{i}", "flame_core", (a * w * .3, 1, h * rnd.uniform(.72, 1.12)), rnd.uniform(.3, .5), g)
        if light:
            for side in (1, -1):                                             # two lamps, so the glow is broad and its shadows soft
                o = bpy.data.objects.new(f"{name}_light_{side}", bpy.data.lights.new(f"{name}_light_{side}", "POINT"))
                o.data.color, o.data.energy = kit.linear("#ff7a24")[:3], light * 2.6 * (w / 24) ** 2
                o.data.shadow_soft_size = w * .16 * PX
                self._place(o, (side * w * .2, w * .3, h * .5), g)


def today_box(repo, name):
    image = bpy.data.images.load(f"{repo}/godot/art/{name}.png")
    w, h = image.size
    alpha = np.array(image.pixels[:]).reshape(h, w, 4)[::-1, :, 3] > .95        # what is half clear is a drawn shadow
    rows, cols = np.where(alpha.any(1))[0], np.where(alpha.any(0))[0]
    bpy.data.images.remove(image)
    return (w, h), (int(cols[0]), int(rows[0]), int(cols[-1]) + 1, int(rows[-1]) + 1)


def fixed(cam, pitch, size, centre=(0, 0)):
    """A tile: one art pixel is one unit, and the canvas is cut out of a larger model."""
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    cam.location = [up[i] * centre[1] * PX + back[i] * 20 for i in range(3)]
    cam.location.x = centre[0] * PX
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    cam.data.ortho_scale = max(size) * PX
    return "tile"


def light_from_above():
    """For tiles the game turns: no side of them may be the lit one."""
    for o in bpy.data.objects:
        if o.name.startswith("light_"):
            o.rotation_euler = (0, 0, 0)
            o.data.energy = {"light_key": 1.05, "light_fill": .2, "light_edge": 0}[o.name]
    for n in bpy.context.scene.world.node_tree.nodes:
        if n.type == "BACKGROUND":
            n.inputs[1].default_value = .42
        if n.type == "VECT_MATH":
            n.inputs[1].default_value = (0, 0, 1)


def frame(cam, pitch, size, box):
    """Points the camera so the model fills today's picture; returns the room left over, in px."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    xs, ys = [], []
    for o in bpy.data.objects:
        if o.type == "MESH" and not o.hide_render:
            e = o.evaluated_get(deps)
            co = np.empty(len(e.data.vertices) * 3, np.float32)
            e.data.vertices.foreach_get("co", co)
            m = np.array(e.matrix_world)
            w = co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
            xs += [w[:, 0].min(), w[:, 0].max()]
            u = w[:, 2] * math.cos(pitch) + w[:, 1] * math.sin(pitch)
            ys += [u.min(), u.max()]
    x0, x1, y0, y1 = (v / PX for v in (min(xs), max(xs), min(ys), max(ys)))
    left, top, right, foot = box[0] + 1, box[1] + 1, box[2] - 1, box[3]
    fit = min((right - left) / (x1 - x0), (foot - top) / (y1 - y0))
    across = (x0 + x1) / 2 + (size[0] / 2 - (left + right) / 2) / fit      # model px at the canvas's middle
    upward = y0 + (foot - size[1] / 2) / fit
    up, back = (0, math.sin(pitch), math.cos(pitch)), (0, -math.cos(pitch), math.sin(pitch))
    cam.location = [up[i] * upward * PX + back[i] * 20 for i in range(3)]
    cam.location.x = across * PX
    cam.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    cam.data.ortho_scale = max(size) * PX / fit
    return {"fit": round(float(fit), 3), "room": [round(float(right - left - (x1 - x0) * fit), 1), round(float(foot - top - (y1 - y0) * fit), 1)]}


def build(repo, mod, name):
    make, pitch, states, *more = mod.THINGS[name]
    more = more[0] if more else {}
    kit.clear()
    scene = bpy.context.scene
    scene.name = name
    cols = {}
    for c in (name, "render_rig"):
        cols[c] = bpy.data.collections.new(c)
        scene.collection.children.link(cols[c])
    k = Things(cols[name], materials())
    if hasattr(mod, "tones"):
        mod.tones(k.mats)
    root = k.empty(name + "_root", (0, 0, 0), None)
    setter = make(k, root)
    cam = kit.rig(scene, cols["render_rig"])
    size, box = today_box(repo, name)
    if setter:
        setter(states[0])
    if more.get("above"):
        light_from_above()
    told = fixed(cam, math.radians(pitch), size, more["centre"]) if "centre" in more else frame(cam, math.radians(pitch), size, box)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=f"{repo}/Tools/Art/blend/{name}.blend")
    return setter, states, size, told


def run(repo, mod, names, up=6):        # up 4 is enough for the tower: twice the double size
    out = {}
    for name in names:
        setter, states, size, out[name] = build(repo, mod, name)
        r = bpy.context.scene.render
        r.resolution_x, r.resolution_y, r.resolution_percentage = size[0] * up, size[1] * up, 100
        with G.on_card():
            for state in states:
                if setter:
                    setter(state)
                r.filepath = G.folder(repo, name) + state + "_south.png"
                bpy.ops.render.render(write_still=True)
        r.filepath = "//"
    return out
