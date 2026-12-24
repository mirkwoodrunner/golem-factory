#!/usr/bin/env python3
"""Generates the HUD's shared chrome in godot/art/UI/Hud/ (art-pipeline-design.md section 4,
S6): the bolted, slim and plain panels, the four buttons, and the Workbench header's gear. They
replaced the third-party Steampunk pack piece for piece, at the same sizes and 9-slice
margins, so no Ugui number moved (decision 22).

The HUD's own plates, bolted and slim, were redrawn for docs/hud-design.md step 1: a brass edge
round a dark face, in the palette's own colours, so the code draws them untinted.

Step 2 added the city's column: the small blueprints of the Clock Tower and the three civic works.
Each is a pair the same size, the building and its plan. The card draws the plan, and the building
over it from the ground up to as much as is built. The tower is the sprite that stands in the town
square, reduced, so a redrawn tower gives a redrawn blueprint on the next run. The works have no
art of their own yet, so theirs are drawn here.

Step 3 added the tool rack's pictures: each building's own sprite at half size, so a redrawn building
gives a redrawn tile on the next run, and the wrecking bar, which has no sprite to reduce.

Step 4 added the instruments: the faces of the steam dial and the clock, whose hands a shader draws
(shaders/dial_hands.gdshader), the pause button's two signs, and the alerts strip's red and blue plates.

Step 5 added the street sign that names the Docks.

Drawn as pixel art in the Workbench's palette rather than redrawn in ComfyUI: they are small
and 9-sliced, where a redraw goes muddy (decisions 18-20). The code tints every piece
(SelfModulate or a stylebox modulate), so each keeps the pack's tone range: the panels a dark
brown, the button faces a light tan under a pale brass rim. The buttons carry no glyph or
lettering (art-style-bible.md invariant 12): the code draws "Close", "Save" and the rest in the
font, and a glyph in a 9-slice centre stretched under the words on a wide button.

Re-run to regenerate. Requires Pillow.
"""

import json
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from art_paths import DEFAULT_ROOT, art_dir, scale_of  # noqa: E402

from PIL import Image, ImageDraw

OUT_DIR = art_dir("UI", "Hud")

OUTLINE = (40, 24, 10, 255)
OUTLINE_WARM = (47, 33, 28, 255)  # palette.json's outline, for what is drawn in the palette
TRANSPARENT = (0, 0, 0, 0)
# The panels: the pack's dark brown, a step either side.
PANEL = (80, 44, 14, 255)
PANEL_LIGHT = (112, 68, 28, 255)
PANEL_DARK = (56, 30, 9, 255)
PANEL_DEEP = (38, 20, 6, 255)
# The HUD's plates (docs/hud-design.md section 4), in palette.json's colours: brass round the
# darkest floor wood. The face is what the HUD's text is drawn on, so Core's HudColours.Plate is
# the same colour and its test holds every ink's contrast against it.
PLATE_INK = (47, 33, 28, 255)
PLATE_FACE = (35, 23, 16, 255)
PLATE_LIP = (54, 37, 28, 255)
BRASS_LIGHT = (226, 194, 122, 255)
BRASS = (196, 149, 68, 255)
BRASS_SHADE = (150, 120, 80, 255)
BRASS_DARK = (119, 80, 57, 255)  # the mahogany ramp: brass's own dark goes grey beside wood
# The alerts strip's plates (docs/hud-design.md section 2.3): the reserved red and steel blue, here because
# they mean what those mean. Core's HudColours has the same two faces.
STOPPED_FACE = (148, 33, 22, 255)
STOPPED_LIP = (178, 50, 34, 255)
NO_STEAM_FACE = (51, 92, 148, 255)
NO_STEAM_LIP = (70, 114, 172, 255)
# The street sign's painted board: the mahogany ramp's dark, which every title reads on. HudColours.Sign.
SIGN_FACE = (67, 46, 37, 255)
SIGN_LIGHT = (119, 80, 57, 255)
SIGN_DARK = (47, 33, 28, 255)
SIGN_LINE = (189, 166, 148, 255)  # bone
# The buttons: the pack's tan face under a pale brass rim.
FACE = (198, 152, 102, 255)
FACE_LIGHT = (216, 174, 126, 255)
FACE_DARK = (166, 124, 80, 255)
RIM = (214, 200, 98, 255)
RIM_LIGHT = (240, 232, 150, 255)
RIM_DARK = (150, 128, 52, 255)
IRON = (123, 122, 121, 255)
IRON_LIGHT = (170, 168, 164, 255)
IRON_DARK = (82, 80, 78, 255)
# The gear: the pack's dull bronze, which the Workbench header darkens further.
GEAR = (98, 76, 44, 255)
GEAR_LIGHT = (134, 108, 66, 255)
GEAR_DARK = (68, 50, 26, 255)
# The blueprints' buildings, in palette.json's colours.
WOOD = (119, 80, 57, 255)
WOOD_DARK = (85, 60, 48, 255)
MAHOGANY_DEEP = (52, 38, 31, 255)
RUST = (135, 79, 51, 255)
COPPER = (184, 125, 95, 255)
COPPER_LIGHT = (192, 133, 100, 255)
STONE = (125, 115, 111, 255)
STONE_LIGHT = (154, 141, 133, 255)
STONE_DARK = (106, 98, 97, 255)
SLATE = (81, 83, 79, 255)
IRON_DEEP = (71, 66, 66, 255)
BONE = (208, 191, 170, 255)
STEAM = (250, 246, 238, 255)
AETHER = (94, 214, 200, 255)
AETHER_DARK = (50, 111, 105, 255)
FIRE = (240, 160, 64, 255)
# A blueprint's plan, on the Workbench's blueprint ground: pale lines over a faint fill. Greener
# than the reserved steel blue (palette.json), which means "no steam".
PLAN_LINE = (96, 152, 158, 255)
PLAN_FAINT = (62, 104, 114, 255)
PLAN_FILL = (34, 62, 74, 255)


def save(img: Image.Image, name: str) -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    img.save(path)
    print(f"wrote {path} ({img.width}x{img.height})")


def bevel(d: ImageDraw.ImageDraw, box, light, dark, width=1) -> None:
    """Raised bevel: `light` along top/left, `dark` along bottom/right."""
    x0, y0, x1, y1 = box
    for i in range(width):
        d.line([(x0 + i, y0 + i), (x1 - i, y0 + i)], fill=light)
        d.line([(x0 + i, y0 + i), (x0 + i, y1 - i)], fill=light)
        d.line([(x0 + i, y1 - i), (x1 - i, y1 - i)], fill=dark)
        d.line([(x1 - i, y0 + i), (x1 - i, y1 - i)], fill=dark)


def _plate(s: int, rivets: bool, face=PLATE_FACE, lip=PLATE_LIP) -> Image.Image:
    """A HUD plate: a two-pixel brass bead lit from the upper left, round a dark flat face. The ink
    outside it stands it off any floor; the ink inside sets the face back. Rivets sit only in the
    corners, inside the 12x10 corner slices, so a stretched edge never smears one."""
    img = Image.new("RGBA", (s, s), face)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, s - 1, s - 1], outline=PLATE_INK)
    bevel(d, (1, 1, s - 2, s - 2), BRASS, BRASS_DARK)
    d.rectangle([2, 2, s - 3, s - 3], outline=BRASS_SHADE)
    d.rectangle([3, 3, s - 4, s - 4], outline=PLATE_INK)
    # The face's far edge catches a little light.
    d.line([(4, s - 5), (s - 5, s - 5)], fill=lip)
    d.line([(s - 5, 4), (s - 5, s - 5)], fill=lip)
    if rivets:
        for cx, cy in ((8, 7), (s - 9, 7), (8, s - 8), (s - 9, s - 8)):
            d.rectangle([cx - 1, cy - 1, cx + 1, cy + 1], fill=PLATE_INK)
            d.rectangle([cx - 1, cy - 1, cx, cy], fill=BRASS)
            d.point((cx - 1, cy - 1), fill=BRASS_LIGHT)
    return img


def make_panel_bolted() -> Image.Image:
    """hud_panel_bolted: 64x64, 9-slice 12/10/12/10. The HUD's larger plates: the tower's panel,
    the guide, the build bar and its card."""
    return _plate(64, rivets=True)


def make_panel_slim() -> Image.Image:
    """hud_panel_slim: 24x24, 9-slice 5. A plate one line of text tall, where a rivet would sit
    under the first letter: the gauge, the clock bar, the alerts strip, the contract's line."""
    return _plate(24, rivets=False)


def make_panel_plain() -> Image.Image:
    """hud_panel_plain: 64x64, 9-slice 8. Full-screen backgrounds and side panels."""
    s = 64
    img = Image.new("RGBA", (s, s), PANEL)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, s - 1, s - 1], outline=OUTLINE)
    bevel(d, (1, 1, s - 2, s - 2), PANEL_LIGHT, PANEL_DARK, width=2)
    # A groove inset from the edge: a dark line with a light lip under it.
    d.rectangle([5, 5, s - 6, s - 6], outline=PANEL_DEEP)
    d.line([(6, s - 5), (s - 5, s - 5)], fill=PANEL_LIGHT)
    d.line([(s - 5, 6), (s - 5, s - 5)], fill=PANEL_LIGHT)
    return img


def _button(rim, rim_light, rim_dark, stitched: bool) -> Image.Image:
    """34x34, 9-slice 8: a rounded tan face under a two-pixel rim. Everything that shapes it is
    inside the 8px border, so the centre is flat face and stretches cleanly."""
    s = 34
    img = Image.new("RGBA", (s, s), TRANSPARENT)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=5, fill=rim, outline=OUTLINE)
    d.rounded_rectangle([1, 1, s - 2, s - 2], radius=4, outline=rim_light)
    d.line([(4, s - 2), (s - 5, s - 2)], fill=rim_dark)
    d.line([(s - 2, 4), (s - 2, s - 5)], fill=rim_dark)
    d.rounded_rectangle([3, 3, s - 4, s - 4], radius=3, fill=FACE, outline=OUTLINE)
    # The face's own bevel: lit from the upper left.
    d.line([(6, 4), (s - 7, 4)], fill=FACE_LIGHT)
    d.line([(4, 6), (4, s - 7)], fill=FACE_LIGHT)
    d.line([(6, s - 5), (s - 7, s - 5)], fill=FACE_DARK)
    d.line([(s - 5, 6), (s - 5, s - 7)], fill=FACE_DARK)
    if stitched:
        # Stitching just inside the face, kept to the border so it repeats along the edges.
        for x in range(8, s - 8, 3):
            d.point((x, 6), fill=FACE_DARK)
            d.point((x, s - 7), fill=FACE_DARK)
        for y in range(8, s - 8, 3):
            d.point((6, y), fill=FACE_DARK)
            d.point((s - 7, y), fill=FACE_DARK)
    return img


def make_button() -> Image.Image:
    """hud_button: the plain button (menus, tabs, Load, Take all, the Workbench's chassis)."""
    return _button(RIM, RIM_LIGHT, RIM_DARK, stitched=False)


def make_button_active() -> Image.Image:
    """hud_button_active: an iron rim, so the selected row and Patent read as set apart."""
    return _button(IRON, IRON_LIGHT, IRON_DARK, stitched=True)


def make_button_accept() -> Image.Image:
    """hud_button_accept: Save. The plain button, stitched; the code tints it."""
    return _button(RIM, RIM_LIGHT, RIM_DARK, stitched=True)


def make_button_close() -> Image.Image:
    """hud_button_close: Close. A deeper rim than accept's; the code tints it red."""
    return _button(RIM_DARK, RIM, OUTLINE, stitched=True)


def _outline(img: Image.Image) -> None:
    """Ink every opaque pixel that touches a transparent one (4-neighbours, or the canvas
    edge), so the silhouette's outline is one pixel all round however its parts overlap."""
    w, h = img.size
    px = img.load()
    edge = [(x, y) for y in range(h) for x in range(w) if px[x, y][3]
            and any(not (0 <= nx < w and 0 <= ny < h) or not px[nx, ny][3]
                    for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))]
    for p in edge:
        px[p] = OUTLINE


def make_gear() -> Image.Image:
    """hud_gear: 58x59, the Workbench header's gear: ten teeth, six spokes, a hub."""
    w, h = 58, 59
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    d = ImageDraw.Draw(img)
    cx, cy = 28.5, 29.0
    # The silhouette in one colour, then the outline round it, then the shading inside.
    for k in range(10):
        a = 2 * math.pi * k / 10
        d.polygon([(cx + r * math.cos(a + t), cy + r * math.sin(a + t))
                   for r, t in ((20, -0.20), (28, -0.12), (28, 0.12), (20, 0.20))], fill=GEAR)
    d.ellipse([cx - 23, cy - 23, cx + 23, cy + 23], fill=GEAR)
    d.ellipse([cx - 16, cy - 16, cx + 16, cy + 16], fill=TRANSPARENT)
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 6
        d.line([(cx, cy), (cx + 17 * math.cos(a), cy + 17 * math.sin(a))], fill=GEAR, width=5)
    d.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], fill=GEAR)
    d.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], fill=TRANSPARENT)
    _outline(img)
    d.arc([cx - 21, cy - 21, cx + 21, cy + 21], 160, 290, fill=GEAR_LIGHT, width=2)
    d.arc([cx - 21, cy - 21, cx + 21, cy + 21], 340, 110, fill=GEAR_DARK, width=2)
    d.arc([cx - 6, cy - 6, cx + 6, cy + 6], 160, 290, fill=GEAR_LIGHT, width=2)
    return img


# --- The city's column (docs/hud-design.md section 2.4) ---------------------------------------

def _ramps(*names):
    """The colours of palette.json's named ramps, as RGB."""
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "palette.json"), encoding="utf-8") as f:
        ramps = json.load(f)["ramps"]
    return [tuple(int(c[i:i + 2], 16) for i in (1, 3, 5)) for name in names for c in ramps[name]["colours"]]


def _reduced(sprite: str, box, size, colours, contrast: int) -> Image.Image:
    """`box` of a sprite in godot/art/ at `size`: each pixel the average of its block, pushed
    `contrast` percent away from the picture's own average (averaging flattens it), then snapped to
    the nearest of `colours`. Whole-number arithmetic, so every Pillow gives the same picture."""
    with Image.open(os.path.join(DEFAULT_ROOT, sprite)) as f:
        big = f.convert("RGBA").crop(box)
    (bw, bh), (w, h) = big.size, size
    src = big.load()
    cells = {}
    for y in range(h):
        for x in range(w):
            block = [src[i, j] for j in range(y * bh // h, (y + 1) * bh // h) for i in range(x * bw // w, (x + 1) * bw // w)]
            solid = [p for p in block if p[3] > 127]
            if 2 * len(solid) >= len(block):
                cells[x, y] = [sum(p[c] for p in solid) // len(solid) for c in range(3)]
    # A block that just missed being solid leaves a notch in a straight edge, and the plan traces it.
    notches = [(x, y) for y in range(h) for x in range(w) if (x, y) not in cells and (x, y - 1) in cells and (x, y + 1) in cells
               and ((x - 1, y) in cells or (x + 1, y) in cells)]
    for x, y in notches:
        cells[x, y] = [(cells[x, y - 1][c] + cells[x, y + 1][c]) // 2 for c in range(3)]
    mean = [sum(p[c] for p in cells.values()) // len(cells) for c in range(3)]
    img = Image.new("RGBA", size, TRANSPARENT)
    out = img.load()
    for at, p in cells.items():
        p = [mean[c] + (p[c] - mean[c]) * contrast // 100 for c in range(3)]
        out[at] = min(colours, key=lambda k: 2 * (k[0] - p[0]) ** 2 + 4 * (k[1] - p[1]) ** 2 + 3 * (k[2] - p[2]) ** 2) + (255,)
    return img


def _plan_of(built: Image.Image) -> Image.Image:
    """A plan's ground: the building's silhouette, faintly filled, its outline in pale line. The
    lines inside it are drawn on top by hand: traced from a reduced picture, every brick is a line."""
    img = Image.new("RGBA", built.size, TRANSPARENT)
    src, px = built.load(), img.load()
    w, h = built.size
    for y in range(h):
        for x in range(w):
            if src[x, y][3]:
                inside = all(0 <= i < w and 0 <= j < h and src[i, j][3] for i, j in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
                px[x, y] = PLAN_FILL if inside else PLAN_LINE
    return img


def make_blueprint_tower() -> Image.Image:
    """hud_blueprint_tower: 34x118, the finished Clock Tower. ClockTowerArt.BuiltHeight says how
    much of it a stage has reached."""
    img = _reduced("clock_tower_stage4.png", (4, 2, 188, 638), (34, 118),
                   _ramps("outline", "mahogany", "bone", "copper", "iron", "steam"), 125)
    # The hands are finer than a block: ten past ten, as on the big one.
    for at in ((16, 27), (17, 27), (16, 26), (15, 25), (14, 24), (18, 26), (19, 25)):
        img.putpixel(at, OUTLINE_WARM)
    return img


def make_blueprint_tower_plan() -> Image.Image:
    """hud_blueprint_tower_plan: 34x118, the tower as drawn before it is built."""
    img = _plan_of(make_blueprint_tower())
    d = ImageDraw.Draw(img)
    d.line([(8, 16), (25, 16)], fill=PLAN_LINE)  # the roof's eaves and the cornice
    d.line([(9, 19), (24, 19)], fill=PLAN_FAINT)
    for y in (9, 12):
        d.line([(17 - (y - 3) * 2 // 3, y), (16 + (y - 3) * 2 // 3, y)], fill=PLAN_FAINT)
    d.ellipse([12, 22, 21, 31], outline=PLAN_LINE)  # the clock, and its hands
    d.line([(16, 27), (14, 25)], fill=PLAN_LINE)
    d.line([(17, 27), (19, 25)], fill=PLAN_LINE)
    d.line([(8, 35), (25, 35)], fill=PLAN_FAINT)
    d.rectangle([15, 39, 18, 42], outline=PLAN_FAINT)  # the small dial
    d.line([(14, 50), (19, 50)], fill=PLAN_LINE)  # the lantern's arch, and the lantern
    d.line([(13, 51), (13, 74)], fill=PLAN_LINE)
    d.line([(20, 51), (20, 74)], fill=PLAN_LINE)
    d.rectangle([16, 64, 17, 68], outline=PLAN_FAINT)
    d.line([(7, 76), (26, 76)], fill=PLAN_FAINT)
    d.line([(14, 80), (19, 80)], fill=PLAN_LINE)  # the door's arch, and the door
    d.line([(12, 82), (13, 81)], fill=PLAN_LINE)
    d.line([(20, 81), (21, 82)], fill=PLAN_LINE)
    d.line([(11, 83), (11, 101)], fill=PLAN_LINE)
    d.line([(22, 83), (22, 101)], fill=PLAN_LINE)
    d.rectangle([14, 84, 19, 101], outline=PLAN_FAINT)
    d.line([(7, 80), (7, 101)], fill=PLAN_LINE)  # the shaft, down through the wall
    d.line([(26, 80), (26, 101)], fill=PLAN_LINE)
    for y, inset in ((102, 5), (107, 3), (111, 1)):  # the steps
        d.line([(inset, y), (33 - inset, y)], fill=PLAN_LINE)
    return img


def _work(size, shapes):
    """One of the civic works (docs/endless-design.md section 1.2) as a blueprint's pair: the same
    shapes in the palette's colours with a warm outline, and as a plan's lines. A shape is (kind, points,
    colour, part). Its part is "outer", inked on the building; "inner", a join or a panel, without
    ink; or "light", a glint the plan leaves out."""
    built, plan = (Image.new("RGBA", size, TRANSPARENT) for _ in range(2))
    b, p = ImageDraw.Draw(built), ImageDraw.Draw(plan)
    for kind, at, colour, part in shapes:
        line = PLAN_LINE if part == "outer" else PLAN_FAINT
        if kind == "line":
            b.line(at, fill=colour)
            if part != "light":
                p.line(at, fill=line)
            continue
        arc = (180, 360) if kind == "pieslice" else ()  # a dome, or an arch's head
        getattr(b, kind)(at, *arc, fill=colour, outline=OUTLINE_WARM if part == "outer" else None)
        if part != "light":
            getattr(p, kind)(at, *arc, fill=PLAN_FILL, outline=line)
    return built, plan


def _courses(left: int, right: int, rows):
    """The joins between a wall's courses of stone."""
    return [("line", [(left, y), (right, y)], STONE_DARK, "inner") for y in rows]


def make_blueprint_tramway():
    """hud_blueprint_tramway: 44x96, a tram on its rails, its pole on the wire."""
    car = [
        ("rectangle", [17, 43, 35, 47], WOOD_DARK, "outer"),
        ("polygon", [(10, 51), (13, 47), (39, 47), (42, 51)], RUST, "outer"),
        ("rectangle", [11, 51, 41, 76], BONE, "outer"),
        ("rectangle", [12, 64, 40, 75], WOOD, "inner"),
        ("line", [(12, 64), (40, 64)], BRASS, "inner"),
        ("line", [(12, 70), (40, 70)], BRASS_SHADE, "light"),
        ("ellipse", [24, 66, 29, 71], BRASS, "inner"),
        ("rectangle", [14, 76, 38, 79], IRON_DEEP, "outer"),
        ("ellipse", [14, 76, 21, 83], SLATE, "outer"),
        ("ellipse", [31, 76, 38, 83], SLATE, "outer"),
        ("line", [(17, 79), (18, 80)], BRASS, "light"),
        ("line", [(34, 79), (35, 80)], BRASS, "light"),
    ]
    for x in (13, 20, 27, 34):
        car += [("rectangle", [x, 53, x + 5, 61], AETHER_DARK, "outer"), ("line", [(x + 1, 55), (x + 2, 54)], AETHER, "light")]
    setts = [("line", [(x, y), (x, y + 2)], IRON_DEEP, "inner") for y, start in ((88, 3), (92, 7)) for x in range(start, 44, 8)]
    return _work((44, 96), [
        ("rectangle", [4, 20, 7, 82], SLATE, "outer"),
        ("polygon", [(4, 20), (5, 16), (6, 16), (7, 20)], BRASS, "outer"),
        ("rectangle", [2, 79, 9, 84], STONE_DARK, "outer"),
        ("line", [(7, 24), (43, 24)], STONE_DARK, "outer"),
        ("line", [(8, 30), (13, 25)], STONE_DARK, "inner"),
        ("line", [(22, 43), (33, 25)], STONE_DARK, "outer"),
        *car,
        ("rectangle", [0, 84, 43, 87], STONE_LIGHT, "outer"),
        ("rectangle", [0, 87, 43, 95], STONE_DARK, "outer"),
        ("line", [(1, 91), (42, 91)], IRON_DEEP, "inner"),
        *setts,
    ])


def make_blueprint_observatory():
    """hud_blueprint_observatory: 44x106, a telescope through the slit of a copper dome."""
    windows = [("rectangle", [x, 57, x + 3, 64], FIRE, "outer") for x in (13, 20, 27)]
    return _work((44, 106), [
        ("rectangle", [0, 96, 43, 105], STONE_DARK, "outer"),
        ("line", [(1, 100), (42, 100)], IRON_DEEP, "inner"),
        ("rectangle", [3, 91, 40, 96], STONE_LIGHT, "outer"),
        ("polygon", [(8, 91), (10, 51), (33, 51), (35, 91)], STONE, "outer"),
        *_courses(11, 32, (68, 76, 84)),
        *windows,
        ("pieslice", [17, 70, 26, 82], WOOD, "outer"),
        ("rectangle", [17, 76, 26, 91], WOOD, "outer"),
        ("line", [(18, 76), (25, 76)], WOOD, "light"),
        ("line", [(21, 73), (21, 90)], WOOD_DARK, "light"),
        # The telescope leaves the dome, so it's drawn first and the slit's edge covers its foot.
        ("polygon", [(22, 29), (35, 9), (40, 12), (28, 33)], BRASS, "outer"),
        ("line", [(25, 28), (36, 12)], BRASS_LIGHT, "light"),
        ("polygon", [(34, 8), (36, 5), (43, 10), (41, 13)], BRASS_LIGHT, "outer"),
        ("pieslice", [6, 22, 37, 70], COPPER, "outer"),
        ("line", [(12, 30), (10, 45)], RUST, "inner"),
        ("line", [(17, 25), (15, 45)], RUST, "inner"),
        ("line", [(14, 28), (12, 38)], COPPER_LIGHT, "light"),
        ("polygon", [(22, 23), (26, 25), (31, 46), (24, 46)], MAHOGANY_DEEP, "outer"),
        ("rectangle", [4, 45, 39, 51], BRASS_SHADE, "outer"),
        ("line", [(5, 46), (38, 46)], BRASS_LIGHT, "light"),
    ])


def make_blueprint_great_bell():
    """hud_blueprint_great_bell: 40x116, the bell in its belfry."""
    piers = []
    for x in (4, 30):
        piers += [("rectangle", [x, 32, x + 5, 70], STONE, "outer"), *_courses(x + 1, x + 4, (40, 48, 56, 64))]
    return _work((40, 116), [
        ("rectangle", [0, 106, 39, 115], STONE_DARK, "outer"),
        ("line", [(1, 110), (38, 110)], IRON_DEEP, "inner"),
        ("rectangle", [2, 101, 37, 106], STONE_LIGHT, "outer"),
        ("rectangle", [4, 74, 35, 101], STONE, "outer"),
        *_courses(5, 34, (80, 87, 94)),
        ("pieslice", [14, 79, 25, 93], MAHOGANY_DEEP, "outer"),
        ("rectangle", [14, 86, 25, 101], MAHOGANY_DEEP, "outer"),
        ("line", [(15, 86), (24, 86)], MAHOGANY_DEEP, "light"),
        ("rectangle", [2, 70, 37, 74], STONE_LIGHT, "outer"),
        *piers,
        ("rectangle", [10, 36, 29, 39], WOOD, "outer"),
        ("rectangle", [18, 39, 21, 42], SLATE, "outer"),
        ("polygon", [(17, 43), (22, 43), (25, 47), (26, 56), (29, 61), (10, 61), (13, 56), (14, 47)], BRASS, "outer"),
        ("line", [(16, 46), (15, 55)], BRASS_LIGHT, "light"),
        ("line", [(14, 56), (25, 56)], BRASS_SHADE, "inner"),
        ("ellipse", [18, 61, 21, 64], SLATE, "outer"),
        ("rectangle", [2, 28, 37, 32], STONE_LIGHT, "outer"),
        ("polygon", [(3, 28), (19, 8), (20, 8), (36, 28)], RUST, "outer"),
        *[("line", [(x, y), (39 - x, y)], WOOD_DARK, "inner") for x, y in ((8, 23), (12, 18), (16, 13))],
        ("rectangle", [19, 3, 20, 8], BRASS, "inner"),
        ("ellipse", [18, 0, 21, 3], BRASS_LIGHT, "outer"),
    ])


def make_icon_tower() -> Image.Image:
    """hud_icon_tower: 15x26, the Clock Tower beside its line before it opens."""
    img = Image.new("RGBA", (15, 26), TRANSPARENT)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 18, 14, 25], fill=STONE, outline=OUTLINE_WARM)  # the wall, then the shaft
    d.rectangle([2, 8, 12, 25], fill=RUST, outline=OUTLINE_WARM)
    d.line([(3, 9), (3, 24)], fill=WOOD)
    # The spire, paler than the big one's: it stands on the plate's dark face, not on the sky.
    d.polygon([(7, 0), (1, 8), (13, 8)], fill=STONE_DARK)
    d.line([(7, 0), (2, 7)], fill=STONE_LIGHT)
    d.line([(1, 8), (13, 8)], fill=BRASS)
    d.ellipse([4, 9, 10, 15], fill=STEAM, outline=OUTLINE_WARM)  # the clock
    d.line([(7, 10), (7, 12)], fill=OUTLINE_WARM)
    d.point((8, 12), fill=OUTLINE_WARM)
    d.rectangle([6, 19, 8, 25], fill=MAHOGANY_DEEP, outline=OUTLINE_WARM)  # the door
    d.line([(1, 19), (1, 24)], fill=STONE_LIGHT)
    return img


# --- The tool rack (docs/hud-design.md section 2.5) --------------------------------------------

# Each building of the build menu, by its sprite, and the palette's ramps that its picture is drawn in. Half size
# by averaging: dropping every second pixel lost the arrows of the belt and the splitter.
TOOLS = {
    "depot": ("outline", "mahogany", "bone", "copper", "brass"),
    "golem_construction_station": ("outline", "mahogany", "bone", "copper", "brass", "iron", "aether"),
    "belt_tile": ("iron", "slate", "brass"),
    "belt_splitter": ("iron", "slate", "brass"),
    "steam_boiler": None,
    "steam_pipe": ("outline", "mahogany", "brass", "copper"),
    "hand_crank_bench": None,
    "freight_mast": ("outline", "mahogany", "bone", "brass", "iron", "steam"),
    "slag_heap": ("outline", "iron", "bone", "fire", "slate"),
    "scrap_recycler": ("outline", "mahogany", "iron", "bone", "brass", "copper"),
    "pneumatic_post": ("outline", "mahogany", "bone", "copper", "brass", "iron", "aether"),
    "golem_foundry": ("outline", "mahogany", "bone", "copper", "brass", "iron", "fire", "steam"),
}
# The belt's and the splitter's arrows are finer than a block, and they say what the tile is: drawn again, pointing where the sprite's do.
TOOL_ARROWS = {
    "belt_tile": [((x, 12), (x + 4, 16), (x, 20)) for x in (2, 10, 18, 26)],
    "belt_splitter": [((13, 6), (16, 3), (19, 6)), ((13, 25), (16, 28), (19, 25)), ((6, 13), (3, 16), (6, 19)), ((25, 13), (28, 16), (25, 19))],
}


TOOL_TALLEST = 54  # inside the rim of a 60 px tile
TOOL_WIDEST = 43   # clear of its key, where it is short enough to sit beside it


def make_tool(sprite: str) -> Image.Image:
    """hud_tool_<sprite>: a building on its tile of the tool rack, half the size of its sprite. The
    boiler and the mast are a little less, to stand inside the tile's rim."""
    with Image.open(os.path.join(DEFAULT_ROOT, sprite + ".png")) as f:
        box = f.convert("RGBA").getchannel("A").getbbox()
    drawn = scale_of(sprite + ".png")  # a pre-rendered sprite has two pixels to one of the game's
    w, h = -(-(box[2] - box[0]) // drawn), -(-(box[3] - box[1]) // drawn)
    size = ((w + 1) // 2, (h + 1) // 2) if h <= 2 * TOOL_TALLEST else (w * TOOL_TALLEST // h, TOOL_TALLEST)
    if size[0] > TOOL_WIDEST:
        size = (TOOL_WIDEST, size[1] * TOOL_WIDEST // size[0])
    ramps = TOOLS[sprite] or ("outline", "mahogany", "bone", "brass", "copper", "iron", "steam", "fire", "leather", "hair", "slate")
    img = _reduced(sprite + ".png", box, size, _ramps(*ramps), 125)
    for arrow in TOOL_ARROWS.get(sprite, ()):
        ImageDraw.Draw(img).line(arrow, fill=BRASS)
    return img


def make_tool_wrecking_bar() -> Image.Image:
    """hud_tool_wrecking_bar: 37x37, the bar on the Demolish tile: a hooked claw, a shaft and a chisel end.
    Plain iron: red is for what the player must act on."""
    img = Image.new("RGBA", (37, 37), TRANSPARENT)
    d = ImageDraw.Draw(img)
    # One silhouette: the shaft, the neck bent back over it, the chisel end and the claw.
    bar = [(7, 29), (30, 11), (32, 8), (32, 5), (30, 3), (27, 2), (23, 3), (20, 5), (17, 8), (15, 11)]
    for at, (x, y) in enumerate(bar):
        if at:
            steps = max(abs(x - bar[at - 1][0]), abs(y - bar[at - 1][1]))
            for k in range(steps + 1):
                cx = bar[at - 1][0] + (x - bar[at - 1][0]) * k // steps
                cy = bar[at - 1][1] + (y - bar[at - 1][1]) * k // steps
                d.ellipse([cx - 2, cy - 2, cx + 3, cy + 3], fill=STONE)
    d.polygon([(0, 32), (4, 36), (12, 30), (6, 25)], fill=STONE)
    d.polygon([(11, 10), (16, 5), (20, 9), (17, 15), (12, 15)], fill=STONE)
    src = img.copy().load()
    solid = lambda x, y: 0 <= x < 37 and 0 <= y < 37 and src[x, y][3] > 0  # noqa: E731
    for y in range(37):
        for x in range(37):
            if solid(x, y):
                edge = not all(solid(i, j) for i, j in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
                lit = not (solid(x - 2, y) and solid(x, y - 2))
                shaded = not (solid(x + 2, y) and solid(x, y + 2))
                img.putpixel((x, y), OUTLINE_WARM if edge else STONE_LIGHT if lit else SLATE if shaded else STONE)
    return img


def make_tool_copy() -> Image.Image:
    """hud_tool_copy: 37x37, the copy tool: a tile, and the copy of it with a plus. The copy is paper, so
    the two read apart on the lit tile and the plain one."""
    img = Image.new("RGBA", (37, 37), TRANSPARENT)
    d = ImageDraw.Draw(img)
    d.rectangle([1, 1, 22, 22], fill=MAHOGANY_DEEP, outline=OUTLINE_WARM)
    d.rectangle([2, 2, 21, 21], outline=BRASS)
    d.rectangle([13, 13, 35, 35], fill=STEAM, outline=OUTLINE_WARM)
    d.rectangle([14, 14, 34, 34], outline=BRASS)
    d.rectangle([22, 18, 26, 30], fill=OUTLINE_WARM)
    d.rectangle([18, 22, 30, 26], fill=OUTLINE_WARM)
    return img


# --- The instruments (docs/hud-design.md sections 2.1 to 2.3) ------------------------------------

PAPER = (222, 214, 204, 255)  # a lit dial: the steam ramp, its shaded half the bone ramp
EMBER = (196, 86, 31, 255)    # the fire ramp


def _dial(size: int, rim: int):
    """An instrument's face: a paper disc, shaded to the lower right, in a brass rim lit from the upper
    left. Returns the picture and, for each pixel of the disc, how far it is from the middle and
    where round it is, in turns clockwise from the top."""
    img = Image.new("RGBA", (size, size), TRANSPARENT)
    px = img.load()
    c = size / 2 - 0.5
    disc = {}
    for y in range(size):
        for x in range(size):
            dx, dy = x - c, y - c
            r = math.hypot(dx, dy)
            if r >= size / 2:
                continue
            if r >= size / 2 - 1.2:
                px[x, y] = OUTLINE_WARM
            elif r >= size / 2 - rim:
                lit = -(dx + dy) / r  # 1.41 facing the light, -1.41 away from it
                px[x, y] = BRASS_LIGHT if lit > 0.75 else BRASS if lit > -0.5 else BRASS_SHADE
            elif r >= size / 2 - rim - 1.2:
                px[x, y] = OUTLINE_WARM
            else:
                px[x, y] = PAPER if dx + dy < size * 0.12 else BONE
                disc[x, y] = (r, (math.atan2(dx, -dy) / (2 * math.pi)) % 1)
    return img, disc


def _mark(img, disc, turn: float, near: float, far: float, half: float, colour) -> None:
    """A mark on a face's scale, along the way the hand would lie and `half` wide either side of it.
    Per pixel, so the two sides of a face match: a thick drawn line leans to one side."""
    for at, (r, where) in disc.items():
        off = (where - turn + 0.5) % 1 - 0.5
        if near <= r < far and abs(off) < 0.25 and r * abs(math.sin(2 * math.pi * off)) < half:
            img.putpixel(at, colour)


def make_dial_steam() -> Image.Image:
    """hud_dial_steam: 74x74, the steam dial without its needle. The scale runs clockwise through three
    quarters of a turn from the lower left (Core's DialNeedle). Its first quarter is what the
    fuel alert calls low, painted as embers: fire, not the reserved red."""
    size = 74
    img, disc = _dial(size, 5)
    for (x, y), (r, turn) in disc.items():
        along = ((turn + 0.375) % 1) / 0.75
        if along <= 0.25 and 24.5 <= r < 29:
            img.putpixel((x, y), EMBER)
    for i in range(9):
        _mark(img, disc, -0.375 + 0.75 * i / 8, 24 if i % 2 == 0 else 26, 29, 1.05 if i % 2 == 0 else 0.75, OUTLINE_WARM)
    return img


def make_dial_clock() -> Image.Image:
    """hud_dial_clock: 48x48, the clock without its hands: a mark each five minutes, the quarters longer."""
    size = 48
    img, disc = _dial(size, 4)
    for i in range(12):
        _mark(img, disc, i / 12, 14.5 if i % 3 == 0 else 15.5, 18, 1.05 if i % 3 == 0 else 0.75, OUTLINE_WARM if i % 3 == 0 else STONE_DARK)
    return img


def make_icon_pause() -> Image.Image:
    """hud_icon_pause: 10x12, two bars."""
    img = Image.new("RGBA", (10, 12), TRANSPARENT)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 3, 11], fill=PAPER)
    d.rectangle([6, 0, 9, 11], fill=PAPER)
    return img


def make_icon_play() -> Image.Image:
    """hud_icon_play: 10x12, an arrow to the right."""
    img = Image.new("RGBA", (10, 12), TRANSPARENT)
    for y in range(12):
        for x in range(10):
            if x < 2 * min(y + 1, 12 - y):
                img.putpixel((x, y), PAPER)
    return img


def make_panel_stopped() -> Image.Image:
    """hud_panel_stopped: 24x24, 9-slice 5. The alerts strip while a golem needs the player."""
    return _plate(24, rivets=False, face=STOPPED_FACE, lip=STOPPED_LIP)


def make_panel_no_steam() -> Image.Image:
    """hud_panel_no_steam: 24x24, 9-slice 5. The same strip while all that's missing is steam."""
    return _plate(24, rivets=False, face=NO_STEAM_FACE, lip=NO_STEAM_LIP)


def make_sign() -> Image.Image:
    """hud_sign: 40x34, 9-slice 16 left and right, 14 top, 8 bottom. The Docks' name: a painted
    board with its corners cut, a pale line round it, hung by two iron chains. No brass, so it
    reads as part of the street, not as another instrument."""
    w, h, top = 40, 34, 6
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    d = ImageDraw.Draw(img)
    cut = 3

    def board(inset, fill):
        x0, y0, x1, y1 = inset, top + inset, w - 1 - inset, h - 1 - inset
        c = max(1, cut - inset // 2)
        d.polygon([(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)], fill=fill)

    board(0, SIGN_DARK)
    board(1, SIGN_FACE)
    # Lit from the upper left: the top and left edges catch it.
    d.line([(cut + 1, top + 1), (w - 2 - cut, top + 1)], fill=SIGN_LIGHT)
    d.line([(1, top + cut + 1), (1, h - 2 - cut)], fill=SIGN_LIGHT)
    board(3, SIGN_LINE)
    board(4, SIGN_FACE)
    for x in (9, w - 13):
        # Two links, one face on and one edge on, into an eye on the board's top.
        d.rectangle([x, 0, x + 3, 3], outline=STONE)
        d.line([(x, 0), (x, 3)], fill=STONE_LIGHT)
        d.rectangle([x + 1, 3, x + 2, 6], fill=STONE)
        d.line([(x + 1, 3), (x + 1, 6)], fill=STONE_LIGHT)
        d.rectangle([x, top + 1, x + 3, top + 2], fill=SLATE)
    return img


def main() -> None:
    save(make_panel_bolted(), "hud_panel_bolted.png")
    save(make_panel_slim(), "hud_panel_slim.png")
    save(make_panel_plain(), "hud_panel_plain.png")
    save(make_button(), "hud_button.png")
    save(make_button_active(), "hud_button_active.png")
    save(make_button_accept(), "hud_button_accept.png")
    save(make_button_close(), "hud_button_close.png")
    save(make_gear(), "hud_gear.png")
    save(make_blueprint_tower(), "hud_blueprint_tower.png")
    save(make_blueprint_tower_plan(), "hud_blueprint_tower_plan.png")
    for name, (built, plan) in (("tramway", make_blueprint_tramway()), ("observatory", make_blueprint_observatory()),
                                ("great_bell", make_blueprint_great_bell())):
        save(built, f"hud_blueprint_{name}.png")
        save(plan, f"hud_blueprint_{name}_plan.png")
    save(make_icon_tower(), "hud_icon_tower.png")
    for sprite in TOOLS:
        save(make_tool(sprite), f"hud_tool_{sprite}.png")
    save(make_tool_wrecking_bar(), "hud_tool_wrecking_bar.png")
    save(make_tool_copy(), "hud_tool_copy.png")
    save(make_dial_steam(), "hud_dial_steam.png")
    save(make_dial_clock(), "hud_dial_clock.png")
    save(make_icon_pause(), "hud_icon_pause.png")
    save(make_icon_play(), "hud_icon_play.png")
    save(make_panel_stopped(), "hud_panel_stopped.png")
    save(make_panel_no_steam(), "hud_panel_no_steam.png")
    save(make_sign(), "hud_sign.png")


if __name__ == "__main__":
    main()
