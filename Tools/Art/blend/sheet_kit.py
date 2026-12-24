"""The city's sheets: many pictures of straight-on fronts, packed on one image the game cuts up.

    import sheet_kit as S, build_city_places as M
    S.run(repo, M, ["church"])      # CLEARS the open scene; saves sheet_church.blend, renders it raw

A module has SHEET (today's file) and REGIONS, name -> (x, y, width, height, make). make(q) models one
region with a Pic, whose measures are that region's own pixels, y down, ends included, as in the
generators that draw today's sheet. So a window here is on the very pixels the game lights.
f is how far forward a face stands. pack_sheets.py puts the renders back on a sheet.
"""
import math
import os
import random

import bmesh
import bpy

import build_brass_presser as kit
import golem_kit as G
import thing_kit as T

PX = kit.PX

INK, INK_SOFT = "#2f211c", "#3c2620"
ROOFS = (("#1b1430", "#231a3c", "#2e2548", "#443c6a"), ("#2f211c", "#3e4236", "#505548", "#7a8264"), ("#34261f", "#432e25", "#553c30", "#775039"),
         ("#432a24", "#775039", "#874f33", "#b87d5f"), ("#3c2620", "#474242", "#51534f", "#6a6261"), ("#231710", "#36251c", "#413027", "#574430"))
WALLS = (("#34261f", "#432e25", "#553c30", "#775039"), ("#3c2620", "#474242", "#51534f", "#6a6261"), ("#432a24", "#574430", "#6e584e", "#7d736f"), ("#432a24", "#612d24", "#775039", "#815e47"))
IRON = ("#474242", "#51534f", "#6a6261", "#7d736f", "#9a8d85")
WOOD = ("#432e25", "#553c30", "#775039", "#815e47")
EARTH = ("#231710", "#36251c", "#413027", "#574430")
CLOTH = ("#3e4236", "#505548", "#7a8264")
GRASS = ("#374339", "#4a5a49", "#6f8466")                                    # CLOTH, greener: the light is warm
CLAY = ("#553c30", "#874f33", "#b87d5f")
BONE = ("#bda694", "#c1ab98", "#d0bfaa")
BRASS = ("#7d7153", "#967850", "#c49544", "#e2c27a")
TEAL = ("#296b6a", "#326f69", "#5ed6c8")
OXBLOOD = ("#4d1a17", "#612d24", "#7e3a31", "#9a5040")
SLATE, LEAD, SHINGLE = ROOFS[0], ROOFS[4], ROOFS[2]
BRICK, STONE, PLASTER, ASHLAR = WALLS[3], WALLS[1], WALLS[2], IRON[1:]


def mix(a, b, t):
    pair = [[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in (a, b)]
    return "#" + "".join(f"{round(p + (q - p) * t):02x}" for p, q in zip(*pair))


def chance(*parts):
    return random.Random("/".join(map(str, parts))).random()


class Pic:
    def __init__(self, k, root, w, h):
        self.k, self.root, self.w, self.h, self.n, self.part = k, root, w, h, 0, "part"
        k.mats["pane"] = self._ramp("sheet_pane", ((0, "#874f33"), (.16, "#8f5535"), (.22, "#c0903f"), (.34, "#c99a46"), (.42, "#f0a040"), (1, "#f6ae4c")))
        k.mats["pane_low"] = self._ramp("sheet_pane_low", ((0, "#7e4a30"), (.55, "#8a5236"), (.72, "#b58a40"), (1, "#c89a48")))
        k.mats["hot"] = self._ramp("sheet_hot", ((0, "#ffd873"), (1, "#ffe9a6")))

    # --- names, places, materials ---
    def name(self):
        self.n += 1
        return f"{self.part}_{self.n}"

    def at(self, x, y, f):
        return x - self.w / 2, f, self.h - y

    def mat(self, colour, rough=.8, shine=0):
        if not colour.startswith("#"):
            return colour
        key = f"{colour}_{rough}_{shine}"
        if key not in self.k.mats:
            self.k.mats[key] = kit.metal("sheet_" + key, colour, mix(colour, "#120b0c", .62), rough, shine)
        return key

    def brass(self, colour=BRASS[2]):
        return self.mat(colour, .4, .35)

    def _ramp(self, name, stops):
        """Light by height on the thing it is on: a window warm at its head and redder at its sill."""
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        t = m.node_tree
        t.nodes.clear()
        where, split, ramp, light, out = (t.nodes.new("ShaderNode" + n) for n in ("TexCoord", "SeparateXYZ", "ValToRGB", "Emission", "OutputMaterial"))
        t.links.new(where.outputs["Generated"], split.inputs[0])
        t.links.new(split.outputs[2], ramp.inputs[0])
        t.links.new(ramp.outputs[0], light.inputs[0])
        t.links.new(light.outputs[0], out.inputs[0])
        e = ramp.color_ramp.elements
        e[0].position, e[0].color, e[1].position, e[1].color = stops[0][0], kit.linear(stops[0][1]), stops[-1][0], kit.linear(stops[-1][1])
        for at, colour in stops[1:-1]:
            e.new(at).color = kit.linear(colour)
        return m

    # --- shapes, in the picture's pixels ---
    def box(self, colour, x0, y0, x1, y1, f=0, d=4, bevel=.7, parent=None):
        w, h = x1 + 1 - x0, y1 + 1 - y0
        return self.k.box(self.name(), self.mat(colour), self.at((x0 + x1 + 1) / 2, (y0 + y1 + 1) / 2, f - d / 2), (w, d, h), parent or self.root, min(bevel, w / 3, h / 3, d / 3))

    def poly(self, colour, points, f=0, d=4, bevel=.6):
        return self.k.cutout(self.name(), self.mat(colour), (0, f - d / 2, 0), [(x - self.w / 2, self.h - y) for x, y in points], d, self.root, bevel)

    def disc(self, colour, x, y, r, f=0, d=3, bevel=.7, shine=False):
        return self.k.tube(self.name(), self.brass(colour) if shine else self.mat(colour), self.at(x, y, f - d / 2), r, d, self.root, bevel=min(bevel, d / 3), turn=(90, 0, 0), sides=40)

    def ring(self, colour, x, y, r, thick, f=0, shine=False):
        return self.k.ring(self.name(), self.brass(colour) if shine else self.mat(colour), self.at(x, y, f), r, thick, self.root, (90, 0, 0))

    def line(self, colour, a, b, r=1.0, f=1, shine=False):
        return self.k.rod(self.name(), self.brass(colour) if shine else self.mat(colour), self.at(*a, f), self.at(*b, f), r, self.root)

    def ball(self, colour, x, y, r, f=0, squash=(1, 1, 1), shine=True):
        return self.k.ball(self.name(), self.brass(colour) if shine else self.mat(colour), self.at(x, y, f), r, self.root, squash)

    def batch(self, colour, rects, f, d=3, tilt=0, bevel=.5):
        """Many blocks as one object. rects are (x0, x1, y0, y1), true edges; tilt brings each one's foot forward."""
        if not rects:
            return
        bm = bmesh.new()
        for x0, x1, y0, y1 in rects:
            v = [bm.verts.new((x * PX, -y * PX, z * PX)) for x, y, z in ((x0, f, -y0), (x1, f, -y0), (x1, f + tilt, -y1), (x0, f + tilt, -y1), (x0, f - d, -y0), (x1, f - d, -y0), (x1, f - d, -y1), (x0, f - d, -y1))]
            for face in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (3, 7, 6, 2), (0, 4, 7, 3), (1, 2, 6, 5)):
                bm.faces.new([v[i] for i in face])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        o = self.k._finish(bm, self.name(), self.mat(colour), (-self.w / 2, 0, self.h), self.root, bevel, (0, 0, 0))
        if bevel:
            o.modifiers["bevel"].segments = 2
        return o

    def courses(self, x0, y0, x1, y1, ramp, high=7, wide=16, f=0, tilt=0, foot=True, seed=0, seam=None, shaded=False, gap=.75, spill=0):
        """Bricks, stones or slates in rows, joints staggered; counted from the foot, or from the top for slates.
        seam: every so many pixels the picture may be cut and joined to another, so what crosses there is plain."""
        base = ramp[1] if shaded else ramp[2]
        tones = {0: base, 1: mix(base, ramp[2] if shaded else ramp[3], .55), 2: mix(base, ramp[0] if shaded else ramp[1], .5)}
        rects = {0: [], 1: [], 2: []}
        left, right = x0 - spill, x1 + 1 + spill
        self.batch(mix(ramp[0], ramp[1], .7 if tilt else 1.0), [(left, right, y0, y1 + 1)], f - (1.3 if tilt else .7), 3, bevel=0)
        for row in range(math.ceil((y1 + 1 - y0) / high)):
            top = y1 + 1 - (row + 1) * high if foot else y0 + row * high
            low = top + high
            first = x0 + (wide / 2 if row % 2 else 0) - wide * math.ceil(spill / wide + 1)
            col = 0
            while first + col * wide < right:
                a, b = first + col * wide, first + (col + 1) * wide
                col += 1
                crosses = seam and math.floor((a - x0) / seam) != math.floor((b - x0 - .01) / seam)
                pick = chance(seed, row, round(a - x0) if not seam else round(a - x0) % (seam * 8))
                tone = 0 if crosses else 1 if pick < .10 else 2 if pick < .26 else 0
                a, b = max(a, left), min(b, right)
                if b - a > 1.6:
                    rects[tone].append((a + gap / 2, b - gap / 2, max(top, y0) + (gap / 2 if not tilt else 0), min(low, y1 + 1) - gap / 2))
        for tone, some in rects.items():
            self.batch(tones[tone], some, f, 3, tilt)

    def wall(self, x0, y0, x1, y1, ramp, high=7, wide=16, f=0, **more):
        self.courses(x0, y0, x1, y1, ramp, high, wide, f, **more)

    def slates(self, x0, y0, x1, y1, ramp, f=2, shaded=False, **more):
        self.courses(x0, y0, x1, y1, ramp, 8, 16, f, 1.7, False, shaded=shaded, gap=.6, **more)

    def arch(self, x0, y0, x1, y1, grow=0):
        """The outline of a window or door with a round head."""
        x0, x1, y0, y1 = x0 - grow, x1 + 1 + grow, y0 - grow, y1 + 1 + grow
        r, cx = (x1 - x0) / 2, (x0 + x1) / 2
        return [(cx + r * math.cos(math.radians(a)), y0 + r - r * math.sin(math.radians(a))) for a in range(0, 181, 10)] + [(x0, y1), (x1, y1)]

    def glass(self, x0, y0, x1, y1, bars=(), rails=(), arched=False, lit=True, f=0, glow="pane"):
        pane, frame = glow if lit else self.mat("#241a40", .25), INK
        if arched:
            self.poly(frame, self.arch(x0, y0, x1, y1, 2.4), f + 1, 3, .6)
            self.poly(pane, self.arch(x0, y0, x1, y1), f + 1.4, 2, 0)
        else:
            for a, b, c, e in ((x0 - 2, y0 - 2, x1 + 2, y0 - 1), (x0 - 2, y1 + 1, x1 + 2, y1 + 2), (x0 - 2, y0, x0 - 1, y1), (x1 + 1, y0, x1 + 2, y1)):
                self.box(frame, a, b, c, e, f + 2, 3, .4)
            self.box(pane, x0, y0, x1, y1, f + .6, 1.4, 0)
        if not lit:
            half = (x1 - x0) / 2 if arched else 0
            self.line("#5a5478", (x0 + 3, y0 + half + 10), (x0 + 9, y0 + half + 3), .5, f + (1.6 if arched else .8))
        for bar in bars:
            self.box(frame, bar, y0 + (1 if arched else 0), bar + 1, y1, f + 2, 1.6, .3)
        for rail in rails:
            self.box(frame, x0, rail, x1, rail + 1, f + 2, 1.6, .3)

    def sill(self, x0, y0, x1, y1, f=0, colour=IRON[3]):
        self.box(colour, x0, y0, x1, y1, f + 4, 6, .9)

    def door(self, x, foot, width, height, ramp=WOOD, lit=False, f=0):
        self.box(INK, x - 3, foot - height - 3, x + width + 2, foot, f + 1.4, 4, .8)
        self.box(ramp[1], x, foot - height, x + width - 1, foot - 3, f + 2.6, 2, .5)
        half = (height - 8) // 2
        if lit:
            self.glass(x + 7, foot - height + 8, x + width - 8, foot - height + half, f=f + 2.2)
        else:
            self.box(mix(ramp[0], ramp[1], .3), x + 5, foot - height + 5, x + width - 6, foot - height + half, f + 3.8, 2, 1.2)
        self.box(mix(ramp[0], ramp[1], .3), x + 5, foot - half + 4, x + width - 6, foot - 8, f + 3.8, 2, 1.2)
        self.ball(BRASS[2], x + width - 4, foot - half - 2, 1.7, f + 4)
        self.box(IRON[1], x - 5, foot - 2, x + width + 4, foot, f + 6, 7, .8)

    def lamp(self, x0, y0, x1, y1, f=0):
        """A wall lamp whose lit glass is on those pixels."""
        self.box(INK, x0 - 2, y0 - 3, x1 + 2, y1 + 3, f + 4, 5, .9)
        self.box("hot", x0, y0, x1, y1, f + 4.6, 1.4, 0)
        self.box(BRASS[1], x0 - 3, y0 - 5, x1 + 3, y0 - 3, f + 6, 6, .7)

    # --- the ground a landmark stands on, far enough behind that no shadow falls up it ---
    def lot(self, grass, seed):
        base, scuff = (GRASS[0], GRASS[1]) if grass else (EARTH[2], EARTH[3])
        far = -520
        self.box(base, -40, -40, self.w + 40, self.h + 40, far, 4, 0)
        rnd = random.Random(seed)
        for i in range(self.w * self.h // 1300):
            x, y = rnd.uniform(6, self.w - 10), rnd.uniform(9, self.h - 6)
            if grass:
                for blade in (-3, 0, 3):
                    self.line(mix(scuff, GRASS[2], .35), (x, y), (x + blade, y - 4.4), .6, far + 1).visible_shadow = False
            else:
                self.k.ball(self.name(), self.mat(mix(base, scuff if i % 3 else EARTH[1], .7)), self.at(x, y, far), rnd.uniform(1.2, 2.6), self.root, (1.9, .5, .7))
        for a in ((0, 0, self.w - 1, 0), (0, self.h - 1, self.w - 1, self.h - 1), (0, 0, 0, self.h - 1), (self.w - 1, 0, self.w - 1, self.h - 1)):
            self.box(INK, *a, far + 6, 6, 0).visible_shadow = False

    def shade(self, x, y, wide, tall, colour):
        """The dark on the ground at something's foot."""
        self.k.tube(self.name(), self.mat(colour), self.at(x, y, -514), 1, 2, self.root, turn=(90, 0, 0)).scale = (wide, tall, 1)

    def tree(self, x, foot, size, seed, f=-60):
        self.k.tube(self.name(), self.mat(WOOD[0]), self.at(x, foot - 14, f), 3.8, 28, self.root, top=3)
        rnd, middle = random.Random(seed), foot - 22 - size * .6
        self.shade(x + 5, foot - 1, size * .5, 5, mix(GRASS[0], INK, .45))
        crown = []
        for i in range(17):                                                  # one in the middle, then two rings of round clumps
            a = i * 2.4 + rnd.uniform(-.2, .2)
            far = 0 if i == 0 else size * (.27 if i < 7 else .47)
            r = size * (.36 if i < 7 else rnd.uniform(.21, .27))
            cx, cy, cf = x + far * math.cos(a), middle + far * .86 * math.sin(a), f + (10 if i < 7 else 0)
            crown.append((cx, cy, cf, r))
            self.ball(mix(GRASS[0], GRASS[1], rnd.uniform(.45, .85)), cx, cy, r, cf, (1, .8, .94), False)
        for i in range(int(size * 1.5)):                                     # leaves that catch the light, on the clumps' upper left
            cx, cy, cf, r = crown[i % len(crown)]
            a, up = rnd.uniform(1.2, 3.5), rnd.uniform(.35, .85)
            self.ball(mix(GRASS[1], GRASS[2], rnd.uniform(.1, .7)), cx + r * up * math.cos(a), cy - r * up * math.sin(a), 2.3, cf + r * .8 * math.sqrt(1 - up * up), (1.5, .6, .6), False).visible_shadow = False

    def turned(self, x, y, f, degrees):
        """An empty leaned towards the viewer, for round things today's art shows a little from above."""
        o = self.k.empty(self.name(), self.at(x, y, f), self.root)
        o.rotation_euler[0] = math.radians(degrees)
        return o

    def dome_patch(self, colour, cx, foot, r, x0, x1, z0, z1, lift=1.0):
        """A strip of a dome's own surface, from its pixels as seen from the front."""
        bm, rows, n = bmesh.new(), [], 24
        for i in range(n + 1):
            z = z0 + (z1 - z0) * i / n
            rows.append([bm.verts.new((x * PX, -(math.sqrt(max(0, r * r - z * z - x * x)) + lift) * PX, z * PX)) for x in (x0 + (x1 - x0) * j / 6 for j in range(7))])
        for a, b in zip(rows, rows[1:]):
            for j in range(6):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
        return self.k._finish(bm, self.name(), self.mat(colour), self.at(cx, foot, 0), self.root, 0, (0, 0, 0))


def run(repo, mod, names=None, up=4):
    folder = f"{repo}/public/images/blender/{mod.SHEET}/raw/"
    os.makedirs(folder, exist_ok=True)
    for name in names or mod.REGIONS:
        w, h, make = mod.REGIONS[name][2:5]
        kit.clear()
        scene = bpy.context.scene
        scene.name = name
        cols = {}
        for c in (name, "render_rig"):
            cols[c] = bpy.data.collections.new(c)
            scene.collection.children.link(cols[c])
        k = T.Things(cols[name], T.materials())
        make(Pic(k, k.empty(name + "_root", (0, 0, 0), None), w, h))
        cam = kit.rig(scene, cols["render_rig"])
        T.fixed(cam, 0, (w, h), (0, h / 2))
        # A backdrop: the light is lower than the workshop's and nearly white, so slate and stone stay grey.
        bpy.data.objects["light_key"].data.energy = 3.2
        for light, colour in (("key", "#fff3e6"), ("fill", "#f4f2f6"), ("edge", "#fff0e0")):
            bpy.data.objects["light_" + light].data.color = kit.linear(colour)[:3]
        for n in scene.world.node_tree.nodes:
            if n.type == "BACKGROUND":
                n.inputs[1].default_value = .82
            if n.type == "VALTORGB":
                for stop, colour in zip(n.color_ramp.elements, ("#2c2a2b", "#7f7c7a", "#f8f4ee")):
                    stop.color = kit.linear(colour)
        scene.cycles.samples = 32
        r = scene.render
        r.resolution_x, r.resolution_y, r.resolution_percentage = w * up, h * up, 100
        bpy.data.orphans_purge(do_recursive=True)
        bpy.ops.wm.save_as_mainfile(filepath=f"{repo}/Tools/Art/blend/sheet_{name}.blend")
        with G.on_card():
            r.filepath = folder + name + ".png"
            bpy.ops.render.render(write_still=True)
        r.filepath = "//"
    return "done"
