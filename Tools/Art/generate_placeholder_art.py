#!/usr/bin/env python3
"""Generates placeholder art for the graphics demo (see docs/history/unity-implementation-plan.md,
"Graphics demo implementation notes"). Not final art -- simple, intentional stand-ins in the
warm wood-and-brass palette from docs/digital-design.md, meant to be swapped for bespoke
pixel art later without touching any code. Re-run to regenerate; output goes to godot/art/
(Tools/Art/art_paths.py).
"""

import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from art_paths import art_dir, skip_hand_replaced, save_art  # noqa: E402
from PIL import Image, ImageDraw

OUT_DIR = art_dir()

# Files a Phase 4 set has replaced (art-pipeline-design.md §2, step 13). Writing them into
# godot/art/ would quietly put this script's pictures back, so they are skipped there;
# --out-root <dir> still renders the originals, which verify_art.py compares and reports as
# hand-replaced. Each name here is also in verify_art.py's KNOWN_HAND_REPLACED. None: the goods (S5)
# were redrawn here rather than replaced (art-pipeline-design.md section 9, decision 21).
HAND_REPLACED = set()

# Warm wood-and-brass steampunk palette (docs/digital-design.md).
WOOD_DARK = (74, 48, 33, 255)
WOOD_MID = (107, 71, 45, 255)
WOOD_LIGHT = (140, 97, 62, 255)
STONE = (120, 112, 98, 255)
STONE_LIGHT = (150, 141, 124, 255)
BRASS = (196, 149, 68, 255)
BRASS_DARK = (140, 100, 45, 255)
COPPER = (184, 108, 68, 255)
COPPER_DARK = (128, 72, 44, 255)
STEEL = (128, 136, 140, 255)
STEEL_DARK = (86, 92, 96, 255)
TEAL_GLOW = (94, 214, 200, 255)
OUTLINE = (40, 28, 20, 255)
TRANSPARENT = (0, 0, 0, 0)

# --- Environment palette -----------------------------------------------------------------
# The environment pass (floor/walls/edges) deliberately uses a *warmer, lower-contrast*
# extension of the palette above: the floor is background, so it must not fight the golem
# sprites, but it still has to read as varnished wood rather than the grey stone-noise it
# used to be. Plank tones stay inside a narrow warm-brown band; brass appears only on
# sparse accent tiles and wall rails so it stays an accent, not a texture.
PLANK_TONES = (
    (126, 82, 48, 255),
    (133, 88, 52, 255),
    (120, 78, 45, 255),
    (129, 85, 50, 255),
)
PLATE_FIELD = (78, 57, 35, 255)
PLANK_SEAM = (66, 41, 25, 255)
PLANK_JOINT = (84, 53, 32, 255)
PLANK_GRAIN = (104, 66, 38, 255)
PLASTER_BRICK = (124, 76, 54, 255)
PLASTER_MORTAR = (82, 58, 44, 255)
SHADOW_INK = (24, 15, 10, 255)


def _shade(color, amount):
    """Lighten (amount > 0) / darken (amount < 0) an RGBA tuple by a 0..1 fraction."""
    r, g, b, a = color
    if amount >= 0:
        return (
            int(r + (255 - r) * amount),
            int(g + (255 - g) * amount),
            int(b + (255 - b) * amount),
            a,
        )
    k = 1.0 + amount
    return (int(r * k), int(g * k), int(b * k), a)


def _hash2(x, y, salt=0):
    """Small deterministic integer hash -- keeps generated texture stable across runs
    (a random seed would make every regeneration a spurious diff)."""
    h = (x * 374761393) ^ (y * 668265263) ^ (salt * 2246822519)
    h = (h ^ (h >> 13)) * 1274126177
    return (h ^ (h >> 16)) & 0x7FFFFFFF


def _iso_cell_fraction(px, py, w):
    """Pixel center -> (u, v) cell fraction in [-0.5, 0.5], matching
    GridCoordinateConverter.WorldToCellFraction for a 1 x 0.5 cell drawn `w` px wide.
    +u is the +cellX (screen up-right) axis, +v is the +cellY (screen up-left) axis."""
    dx = (px + 0.5 - w * 0.5) / float(w)
    dy = -(py + 0.5 - w * 0.25) / float(w)
    return dx + 2.0 * dy, 2.0 * dy - dx


# Filenames this script no longer owns. generate_topdown_environment.py writes all of them, as
# SQUARE top-down art; the versions in here are the 2:1 isometric diamonds they replaced.
#
# THIS GUARD EXISTS BECAUSE THE DOCUMENTED COMMAND WAS A LOADED GUN. CLAUDE.md tells you to
# regenerate art with `python Tools/Art/generate_placeholder_art.py`, and running it with no
# arguments used to silently overwrite every one of these with its isometric version -- undoing
# the entire projection switch, with no warning from either script, in a way that would only
# show up the next time somebody looked at the game.
TOP_DOWN_OWNED = {
    "floor_tile.png", "floor_tile_wood_b.png", "floor_tile_wood_c.png", "floor_tile_wood_d.png",
    "floor_tile_accent.png", "floor_tile_grate.png", "build_ghost_tile.png",
    "interaction_ring.png", "belt_splitter.png", "belt_tile.png", "ground_shadow.png",
    "wall_segment_ne.png", "wall_segment_nw.png", "wall_segment_ne_lamp.png",
    "wall_segment_nw_lamp.png", "floor_edge_se.png", "floor_edge_sw.png",
    "wall_corner_post.png", "prop_crate.png", "prop_barrel.png",
}


def save(img: Image.Image, name: str) -> None:
    if name in TOP_DOWN_OWNED:
        raise RuntimeError(
            f"{name} is owned by Tools/Art/generate_topdown_environment.py (top-down art).\n"
            f"Writing it from this script would restore the isometric version and silently revert\n"
            f"the projection switch. Run the top-down generator instead, or delete this name from\n"
            f"TOP_DOWN_OWNED if the isometric set is genuinely being restored."
        )
    if skip_hand_replaced(name, HAND_REPLACED, OUT_DIR):
        return
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    if save_art(img, path):
        print(f"wrote {path} ({img.width}x{img.height})")


def upscale(img: Image.Image, factor: int) -> Image.Image:
    return img.resize((img.width * factor, img.height * factor), Image.NEAREST)


def make_floor_tile(fill, fill_light, accent=None) -> Image.Image:
    # Small canvas, nearest-neighbor upscaled -- classic 2:1 isometric diamond
    # matching GridCoordinateConverter's "1 x 0.5" cell size.
    w, h = 32, 16
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    top = (w // 2, 0)
    right = (w - 1, h // 2)
    bottom = (w // 2, h - 1)
    left = (0, h // 2)
    draw.polygon([top, right, bottom, left], fill=fill, outline=OUTLINE)
    # Simple top-left highlight sliver to suggest a light source.
    draw.line([top, left], fill=fill_light)
    if accent:
        cx, cy = w // 2, h // 2
        draw.point([(cx - 3, cy), (cx + 2, cy - 1), (cx - 1, cy + 2)], fill=accent)
    return upscale(img, 4)  # -> 128x64


def make_golem(body, body_dark, accent) -> Image.Image:
    # 16x24 canvas: tripod-ish base, boxy torso, single glowing "eye" -- generic
    # enough to stand in for any of the roster's chassis until real art lands.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    # Legs.
    draw.rectangle([3, 18, 5, 22], fill=body_dark, outline=OUTLINE)
    draw.rectangle([10, 18, 12, 22], fill=body_dark, outline=OUTLINE)
    # Torso.
    draw.rectangle([3, 8, 12, 18], fill=body, outline=OUTLINE)
    # Shoulders/arms.
    draw.rectangle([1, 9, 2, 14], fill=body_dark, outline=OUTLINE)
    draw.rectangle([13, 9, 14, 14], fill=body_dark, outline=OUTLINE)
    # Head.
    draw.rectangle([5, 3, 10, 8], fill=body, outline=OUTLINE)
    # Eye / glow.
    draw.point([(7, 5), (8, 5)], fill=accent)

    return upscale(img, 4)  # -> 64x96


def make_clockwork_scavenger(body, body_dark, accent) -> Image.Image:
    # Rickety tripod laborer (early game): thin/spindly build, a stubby center-back
    # leg peeking between the two front legs to hint at three-point support, plus a
    # small sensor antenna -- distinct from make_golem's sturdier generic silhouette.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    draw.rectangle([7, 20, 8, 22], fill=body_dark, outline=OUTLINE)  # center-back leg stub
    draw.rectangle([3, 19, 4, 23], fill=body_dark, outline=OUTLINE)  # left leg
    draw.rectangle([11, 19, 12, 23], fill=body_dark, outline=OUTLINE)  # right leg
    draw.rectangle([4, 10, 11, 19], fill=body, outline=OUTLINE)  # narrow torso
    draw.rectangle([2, 11, 3, 15], fill=body_dark, outline=OUTLINE)
    draw.rectangle([12, 11, 13, 15], fill=body_dark, outline=OUTLINE)
    draw.rectangle([6, 5, 9, 10], fill=body, outline=OUTLINE)  # small head
    draw.line([(7, 5), (7, 2)], fill=body_dark)  # antenna
    draw.point([(7, 1)], fill=accent)
    draw.point([(7, 7), (8, 7)], fill=accent)

    return upscale(img, 4)  # -> 64x96


def make_brass_presser(body, body_dark, accent) -> Image.Image:
    # Stationary inline processor, bolted to the floor (early-mid game): flush riveted
    # base plate instead of legs, wide squat housing, tall central stamping piston.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    draw.rectangle([2, 20, 13, 23], fill=body_dark, outline=OUTLINE)  # bolted base plate
    draw.point([(3, 21), (12, 21)], fill=OUTLINE)  # rivets
    draw.rectangle([2, 10, 13, 20], fill=body, outline=OUTLINE)  # wide press housing
    draw.rectangle([6, 3, 9, 10], fill=body_dark, outline=OUTLINE)  # piston shaft
    draw.rectangle([4, 2, 11, 4], fill=body_dark, outline=OUTLINE)  # press plate
    draw.point([(7, 14), (8, 14)], fill=accent)  # status light

    return upscale(img, 4)  # -> 64x96


def make_aether_hauler(body, body_dark, accent) -> Image.Image:
    # Armored cargo shuttle on treads (mid game): wide low vehicle profile, tread
    # hash-marks instead of legs, angled front armor plate, horizontal sensor slit
    # instead of a round eye -- reads as a vehicle, not a humanoid.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    draw.rectangle([1, 19, 14, 23], fill=body_dark, outline=OUTLINE)  # tread unit
    for tx in (3, 6, 9, 12):
        draw.line([(tx, 20), (tx, 22)], fill=OUTLINE)
    draw.rectangle([2, 10, 13, 19], fill=body, outline=OUTLINE)  # armored hull
    draw.polygon([(2, 10), (13, 10), (11, 13), (4, 13)], fill=body_dark, outline=OUTLINE)  # angled front plate
    draw.rectangle([6, 15, 9, 16], fill=accent)  # sensor slit

    return upscale(img, 4)  # -> 64x96


def make_mainspring_overclocker(body, body_dark, accent) -> Image.Image:
    # Stationary clockwork butler (utility): tall, slender, formal stance, a brass
    # gear emblem on the chest and a top-hat brim -- reads as refined rather than
    # laboring, matching its "projects a speed-boost wave" role.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    draw.rectangle([6, 19, 7, 23], fill=body_dark, outline=OUTLINE)
    draw.rectangle([9, 19, 10, 23], fill=body_dark, outline=OUTLINE)
    draw.rectangle([4, 9, 11, 19], fill=body, outline=OUTLINE)  # tall coat/torso
    draw.ellipse([6, 12, 9, 15], fill=BRASS, outline=OUTLINE)  # brass gear emblem
    draw.rectangle([2, 10, 3, 14], fill=body_dark, outline=OUTLINE)
    draw.rectangle([12, 10, 13, 14], fill=body_dark, outline=OUTLINE)
    draw.rectangle([6, 3, 9, 8], fill=body, outline=OUTLINE)  # head
    draw.rectangle([5, 2, 10, 3], fill=body_dark, outline=OUTLINE)  # hat brim
    draw.point([(7, 5), (8, 5)], fill=accent)

    return upscale(img, 4)  # -> 64x96


def make_zeppelin_freight_loader(body, body_dark, accent) -> Image.Image:
    # Massive industrial behemoth (late game): the roster's bulkiest silhouette --
    # shoulder plates reaching the canvas edges, thick short legs, a vented stack --
    # with a small head to emphasize the body doing the heavy lifting.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    draw.rectangle([2, 19, 5, 23], fill=body_dark, outline=OUTLINE)  # wide left leg
    draw.rectangle([10, 19, 13, 23], fill=body_dark, outline=OUTLINE)  # wide right leg
    draw.rectangle([2, 8, 13, 19], fill=body, outline=OUTLINE)  # massive torso
    draw.rectangle([1, 9, 2, 15], fill=body_dark, outline=OUTLINE)  # shoulder plate
    draw.rectangle([13, 9, 14, 15], fill=body_dark, outline=OUTLINE)  # shoulder plate
    draw.rectangle([7, 2, 9, 8], fill=body_dark, outline=OUTLINE)  # vent stack
    draw.rectangle([6, 4, 9, 8], fill=body, outline=OUTLINE)  # head
    draw.point([(7, 6), (8, 6)], fill=accent)

    return upscale(img, 4)  # -> 64x96


def make_player(body, body_dark, accent) -> Image.Image:
    # 16x24 canvas, human silhouette (round head, cloak, hat brim) -- deliberately
    # distinct from make_golem's boxy tripod-and-eye shape so player and golem read
    # apart at a glance even sharing the same warm wood-and-brass palette.
    w, h = 16, 24
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)

    # Legs.
    draw.rectangle([5, 18, 7, 23], fill=body_dark, outline=OUTLINE)
    draw.rectangle([9, 18, 11, 23], fill=body_dark, outline=OUTLINE)
    # Cloak/torso, wider at the hem than the shoulders.
    draw.polygon([(6, 9), (10, 9), (13, 18), (3, 18)], fill=body, outline=OUTLINE)
    # Arms.
    draw.rectangle([2, 10, 3, 15], fill=body_dark, outline=OUTLINE)
    draw.rectangle([13, 10, 14, 15], fill=body_dark, outline=OUTLINE)
    # Head.
    draw.ellipse([5, 2, 11, 9], fill=STONE_LIGHT, outline=OUTLINE)
    # Hat brim -- the accent color, standing in for a golem's glowing eye.
    draw.rectangle([3, 3, 13, 4], fill=accent, outline=OUTLINE)

    return upscale(img, 4)  # -> 64x96


def make_building_block(fill, fill_dark) -> Image.Image:
    w, h = 16, 16
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    draw.rectangle([1, 3, 14, 14], fill=fill, outline=OUTLINE)
    draw.rectangle([1, 3, 14, 5], fill=fill_dark, outline=OUTLINE)
    draw.rectangle([6, 7, 9, 10], fill=BRASS_DARK, outline=OUTLINE)
    return upscale(img, 4)  # -> 64x64


def make_item_icon(fill, fill_dark) -> Image.Image:
    w, h = 8, 8
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    draw.rectangle([1, 1, 6, 6], fill=fill, outline=OUTLINE)
    draw.rectangle([1, 1, 6, 3], fill=fill_dark)
    return upscale(img, 4)  # -> 32x32


def make_ghost_placeholder() -> Image.Image:
    base = make_building_block(BRASS, BRASS_DARK)
    r, g, b, a = base.split()
    a = a.point(lambda v: v // 2)
    return Image.merge("RGBA", (r, g, b, a))


# =========================================================================================
# Environment: warm wood-and-brass workshop floor, perimeter walls, slab edges, shadows.
#
# ONE art-pixel scale for the whole environment: 32 art pixels per world unit, authored at
# native size and nearest-upscaled x4, imported at PPU 128. So:
#   art pixel   = 4 image px = 1/32 world unit
#   floor cell  = 1 x 0.5 world = 32 x 16 native = 128 x 64 image px
#   wall segment (one cell edge) = 0.5 world wide = 16 native = 64 image px
# That last line is the important one. The floor tiles previously imported at PPU 64, which
# made each 128x64 tile 2 x 1 world units -- twice its own cell -- so the painted diamonds
# never lined up with the grid at all. PPU 128 is what makes sprite size == cell size.
#
# 32 art px/world is chosen for the *look*: at the default orthographicSize of 5 that is
# roughly 3-4 screen pixels per art pixel, which reads as deliberate pixel art. Authoring
# finer would have produced exactly the high-frequency visual noise the old stone floor was
# criticised for.
# =========================================================================================

ENV_UPSCALE = 4
FLOOR_NATIVE_W = 32  # -> 128 px wide after the x4 upscale
FLOOR_NATIVE_H = 16  # -> 64 px tall
PLANKS_PER_CELL = 2  # boards 0.25 world units wide; 4 made the floor read as hatching


def make_wood_floor_tile(variant: int) -> Image.Image:
    """A varnished-plank isometric floor diamond. Planks run along the +cellX axis, so plank
    seams fall on constant-cellY lines and stay continuous across neighbouring cells -- that
    is what keeps the floor reading as a floor instead of a grid of separate tiles. `variant`
    shifts the board joints, the per-plank tone assignment, and the grain, so a handful of
    variants sprinkled by FloorTileVariant.Select break up the tiling."""
    w, h = FLOOR_NATIVE_W, FLOOR_NATIVE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    # One native pixel is this far in u/v units (|grad u| == |grad v| == sqrt(5)/w), so every
    # line width below stays exactly one pixel wide whatever the canvas size.
    px_uv = 5.0 ** 0.5 / w
    joint_spacing = 1.0  # one board end per cell along the plank -- boards are long

    for iy in range(h):
        for ix in range(w):
            u, v = _iso_cell_fraction(ix, iy, w)
            if abs(u) > 0.5 or abs(v) > 0.5:
                continue

            strip = int((v + 0.5) * PLANKS_PER_CELL)
            if strip >= PLANKS_PER_CELL:
                strip = PLANKS_PER_CELL - 1
            tone = PLANK_TONES[(strip + variant) % len(PLANK_TONES)]

            # Board joints: staggered per plank strip *and* per variant so no single joint
            # line ever runs unbroken across the whole floor.
            stagger = ((strip * 7 + variant * 5) % 12) / 12.0 * joint_spacing
            joint_phase = (u + 0.5 + stagger) % joint_spacing
            board = int((u + 0.5 + stagger) / joint_spacing)

            color = _shade(tone, ((_hash2(board, strip, variant) % 7) - 3) * 0.016)

            # Seams between planks (constant-cellY lines) -- the strongest cue, and the one
            # that gives the floor its isometric direction.
            phase = (v + 0.5) * PLANKS_PER_CELL % 1.0
            seam_dist = min(phase, 1.0 - phase) / PLANKS_PER_CELL
            if seam_dist < px_uv * 0.5:
                color = PLANK_SEAM
            elif seam_dist < px_uv * 1.45 and phase > 0.5:
                color = _shade(tone, 0.16)   # lit lip on the up-left side of each plank
            elif (strip + variant) % 2 == 0 and abs(seam_dist - px_uv * 1.6) < px_uv * 0.5:
                color = _shade(PLANK_GRAIN, -0.04)  # one grain line on every other plank

            # Board ends.
            if min(joint_phase, joint_spacing - joint_phase) < px_uv * 0.5:
                color = PLANK_JOINT

            px[ix, iy] = color

    return upscale(img, ENV_UPSCALE)


def make_brass_plate_tile() -> Image.Image:
    """Sparse accent tile: a riveted brass inspection plate set into the planks. Placed on a
    lattice by FloorTileVariant so the floor has landmarks and the eye can still read the
    isometric grid without a per-tile bevel on every plank tile."""
    w, h = FLOOR_NATIVE_W, FLOOR_NATIVE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()
    p = 5.0 ** 0.5 / w   # one native pixel, in u/v units

    for iy in range(h):
        for ix in range(w):
            u, v = _iso_cell_fraction(ix, iy, w)
            if abs(u) > 0.5 or abs(v) > 0.5:
                continue
            inset = 0.5 - max(abs(u), abs(v))
            upper = v > 0 or u > 0                  # the two edges facing the light
            if inset < p:
                color = (36, 24, 16, 255)                            # recess in the planks
            elif inset < p * 1.2:
                # Brass rim, lit on the two up-facing edges and in shadow on the others. Kept
                # to a single pixel and to a *darkened* brass: the rim wraps the whole tile, so
                # at full BRASS and two pixels wide it swamped the field and the plate read as
                # a pale blob rather than a dark plate with a metallic edge.
                color = _shade(BRASS_DARK, -0.20) if upper else (24, 16, 10, 255)
            else:
                color = PLATE_FIELD
                if int((u - v) * (w / 4.0)) % 2 == 0:                # diagonal tread ribs
                    color = _shade(BRASS_DARK, -0.28)
            px[ix, iy] = color

    draw = ImageDraw.Draw(img)
    cx, cy = w // 2, h // 2
    for rx, ry in ((cx - 6, cy), (cx + 5, cy), (cx - 1, cy - 3), (cx - 1, cy + 3)):
        draw.point([(rx, ry)], fill=BRASS_DARK)
        draw.point([(rx, ry + 1)], fill=(30, 20, 13, 255))
    return upscale(img, ENV_UPSCALE)


def make_grate_tile() -> Image.Image:
    """Rarer accent: a dark steam grate. Reads as depth in the floor, and the warm glow line
    hints at the boiler works under the workshop."""
    w, h = FLOOR_NATIVE_W, FLOOR_NATIVE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    for iy in range(h):
        for ix in range(w):
            u, v = _iso_cell_fraction(ix, iy, w)
            if abs(u) > 0.5 or abs(v) > 0.5:
                continue
            edge = max(abs(u), abs(v))
            if edge > 0.44:
                color = _shade(WOOD_DARK, -0.15)
            elif edge > 0.39:
                color = _shade(BRASS_DARK, -0.35)
            else:
                bar = int((v + 0.5) * 9) % 2 == 0
                if bar:
                    color = _shade(BRASS_DARK, -0.05)
                else:
                    color = (34, 24, 18, 255)
                    if abs(u) < 0.18 and abs(v) < 0.26:
                        color = (74, 40, 24, 255)  # faint furnace glow down the shaft
            px[ix, iy] = color

    return upscale(img, ENV_UPSCALE)


# --- Perimeter walls ---------------------------------------------------------------------
# A wall segment covers exactly ONE cell edge. In world units that edge is 0.5 wide and
# 0.25 tall (the 2:1 isometric run), so the sprite must be 32 x (16 + height) px at PPU 64
# with a base line that rises 16 px across its width. The previous wall art was 88x109 with
# a FLAT bottom edge placed one per perimeter *cell* (0.5 world apart) -- 2.75x too wide,
# with a silhouette that never matched the isometric run, which is exactly why the run read
# as a staircase of stacked blocks rather than a wall.
WALL_NATIVE_W = 16    # -> 32 px  == 0.5 world units
WALL_NATIVE_RISE = 8  # -> 16 px  == 0.25 world units
WALL_NATIVE_H = 60    # -> 120 px; 52 native px of wall face above the base line
WALL_FACE_H = 52      # 1.625 world units -- deliberately taller than a 1.5-unit golem so
                      # the back edges read as an enclosing room, not a balustrade.


def _wall_base_row(x, mirror):
    """Row (native, y-down) of the base line at column x. Non-mirrored rises to the LEFT,
    which is the +cellX boundary (screen up-right wall); mirrored rises to the RIGHT, the
    +cellY boundary. The //2 staircase is the exact 2:1 isometric step, so consecutive
    segments placed 16 native px apart join seamlessly."""
    step = (x // 2) if mirror else ((WALL_NATIVE_W - 1 - x) // 2)
    return (WALL_NATIVE_H - 1) - step


def wall_pivot(mirror: bool):
    """Normalized sprite pivot: the midpoint of the base line, i.e. the point that must land
    on the boundary anchor FloorLayout.GetNorthEastWallAnchor / ...NorthWest returns."""
    final_h = WALL_NATIVE_H * ENV_UPSCALE
    base_final_row = _wall_base_row(WALL_NATIVE_W // 2, mirror) * ENV_UPSCALE
    return (0.5, (final_h - base_final_row) / float(final_h))


def make_wall_segment(mirror: bool = False, lamp: bool = False) -> Image.Image:
    w, h = WALL_NATIVE_W, WALL_NATIVE_H
    face_h = WALL_FACE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    for x in range(w):
        base = _wall_base_row(x, mirror)
        for b in range(face_h):          # b = height above the base line, in native px
            y = base - b
            if y < 0:
                continue
            # Mirror the *detail* phase too, so the flipped wall's panels/bricks stay in
            # register with the un-flipped one where the two runs meet at the corner.
            xm = (w - 1 - x) if mirror else x

            if b <= 1:                                                 # contact shadow
                color = _shade(SHADOW_INK, 0.10)
            elif b <= 8:                                               # skirting board
                color = _shade(WOOD_DARK, -0.12 + (b - 2) * 0.03)
                if b == 8:
                    color = _shade(WOOD_LIGHT, -0.18)
            elif b <= 24:                                              # panelled dado
                # One raised panel per wall segment (period == WALL_NATIVE_W), not a picket
                # of narrow stripes -- at 32 art px per world unit narrow stripes alias into
                # a fence.
                inset = xm % WALL_NATIVE_W
                color = _shade(WOOD_MID, -0.20 + (b - 9) * 0.008)
                if inset <= 1 or inset >= WALL_NATIVE_W - 2 or b <= 10 or b >= 23:
                    color = _shade(WOOD_DARK, -0.08)                   # stile / rail frame
                elif inset == 2 or b == 11:
                    color = _shade(WOOD_MID, 0.14)                     # lit inner bevel
                elif inset == WALL_NATIVE_W - 3 or b == 22:
                    color = _shade(WOOD_DARK, -0.26)                   # shaded inner bevel
            elif b <= 27:                                              # brass chair rail
                # Deliberately BRASS_DARK, not BRASS. This rail runs the entire length of both
                # back walls; at full brass (plus bloom) it was the brightest thing on screen
                # and pulled the eye to the edge of the room instead of the factory floor.
                # The periodic brackets carry the glint instead.
                color = (_shade(BRASS_DARK, -0.45) if b == 25
                         else (_shade(BRASS_DARK, -0.12) if b == 26 else BRASS_DARK))
                if xm % 8 == 0:
                    color = _shade(BRASS, 0.10) if b == 27 else _shade(BRASS_DARK, -0.5)
            else:                                                      # warm brickwork
                row = (b - 28) // 3
                if (b - 28) % 3 == 0 or (xm + 4 * (row % 2)) % 8 == 0:
                    color = PLASTER_MORTAR
                else:
                    brick = (xm + 4 * (row % 2)) // 8
                    color = _shade(PLASTER_BRICK, ((_hash2(brick, row) % 5) - 2) * 0.05)
                # Ambient occlusion: darkest just above the rail, opening up toward the top.
                color = _shade(color, -0.30 + (b - 28) * 0.013)
                if b >= face_h - 3:                                    # wood coping
                    color = _shade(WOOD_DARK, 0.08 if b == face_h - 2 else -0.25)

            px[x, y] = color

    if lamp:
        # A brass sconce bracket + burning mantle, baked into the sprite rather than parented
        # as a separate object: a child sprite would need its own sort order relative to the
        # wall, and there is nothing to gain from that. The matching warm Light2D IS a child
        # object (lights do not sort), placed by SandboxFloorGenerator.
        cx = w // 2
        base = _wall_base_row(cx, mirror)

        def put(dx, b, color):
            gx, gy = cx + dx, base - b
            if 0 <= gx < w and 0 <= gy < h:
                px[gx, gy] = color

        # Warm spill on the brickwork behind the flame, drawn first so the fixture sits on it.
        for b in range(29, 47):
            for dx in range(-4, 5):
                gx, gy = cx + dx, base - b
                if not (0 <= gx < w and 0 <= gy < h) or px[gx, gy][3] == 0:
                    continue
                fall = 1.0 - (abs(dx) / 5.0) - abs(b - 40) / 14.0
                if fall > 0:
                    px[gx, gy] = _shade(px[gx, gy], 0.45 * fall)

        for b in (34, 35):                                    # bracket arm
            for dx in (-1, 0, 1):
                put(dx, b, BRASS_DARK)
        put(0, 36, BRASS)
        put(-1, 37, BRASS_DARK)
        put(1, 37, BRASS_DARK)
        put(0, 37, _shade(BRASS, 0.35))
        for dx in (-2, -1, 0, 1, 2):                          # lamp bowl
            put(dx, 38, _shade(BRASS, 0.15))
        for dx in (-1, 0, 1):
            put(dx, 39, (255, 206, 128, 255))
        put(0, 40, (255, 232, 176, 255))
        put(0, 41, (255, 248, 214, 255))

    return upscale(img, ENV_UPSCALE)


# --- Near-edge slab skirting -------------------------------------------------------------
# The two camera-facing edges stay open (classic isometric room), but the floor used to just
# stop dead against the background. A short slab side under the near edges gives the
# workshop a thickness so it reads as a raised platform in a dark room instead of a diamond
# floating in a void.
EDGE_NATIVE_H = 20  # 8 px of isometric rise + 12 px of slab thickness -> 32x40 final


def _edge_top_row(x, mirror):
    step = (x // 2) if mirror else ((WALL_NATIVE_W - 1 - x) // 2)
    return (WALL_NATIVE_RISE - 1) - step


def edge_pivot(mirror: bool):
    final_h = EDGE_NATIVE_H * ENV_UPSCALE
    top_final_row = _edge_top_row(WALL_NATIVE_W // 2, mirror) * ENV_UPSCALE
    return (0.5, (final_h - top_final_row) / float(final_h))


def make_floor_edge(mirror: bool = False) -> Image.Image:
    w, h = WALL_NATIVE_W, EDGE_NATIVE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()
    thickness = 12

    for x in range(w):
        top = _edge_top_row(x, mirror)
        xm = (w - 1 - x) if mirror else x
        for d in range(thickness):
            y = top + d
            if y >= h:
                continue
            if d == 0:
                color = _shade(WOOD_LIGHT, 0.14)                 # lit lip of the slab
            elif d <= 5:
                color = _shade(WOOD_MID, -0.10 - d * 0.05)       # facing board
                if xm % 8 == 0:
                    color = _shade(color, -0.22)                 # board joint, not a picket
            elif d <= 8:
                color = _shade(WOOD_DARK, -0.45)                 # joist / underside shadow
                if xm % 8 in (2, 3):
                    color = _shade(WOOD_DARK, -0.28)             # exposed joist end
            else:
                color = _shade(SHADOW_INK, 0.14 - (d - 9) * 0.05)
            px[x, y] = color

    return upscale(img, ENV_UPSCALE)


# --- Corner post -------------------------------------------------------------------------
POST_NATIVE_W = 12
POST_NATIVE_H = 64
POST_BASE_ROW = 60


def post_pivot():
    final_h = POST_NATIVE_H * ENV_UPSCALE
    return (0.5, (final_h - POST_BASE_ROW * ENV_UPSCALE) / float(final_h))


def make_corner_post() -> Image.Image:
    w, h = POST_NATIVE_W, POST_NATIVE_H
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    for x in range(w):
        for b in range(POST_BASE_ROW + 1):
            y = POST_BASE_ROW - b
            if y < 0:
                continue
            if b <= 1:
                color = _shade(SHADOW_INK, 0.10)
            elif b in (9, 10, 27, 28, 45, 46, 55, 56):
                color = BRASS if b % 2 == 1 else BRASS_DARK      # brass banding
                if x in (0, w - 1):
                    color = _shade(color, -0.3)
            else:
                color = _shade(WOOD_DARK, 0.16 - abs(x - (w - 1) / 2.0) * 0.05)
            px[x, y] = color

    return upscale(img, ENV_UPSCALE)


def make_ground_shadow() -> Image.Image:
    """Soft isometric contact shadow. Alpha-only ramp so it multiplies into whatever floor
    variant it lands on rather than tinting toward one plank tone."""
    w, h = 24, 12
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()
    r, g, b, _ = SHADOW_INK
    for iy in range(h):
        for ix in range(w):
            nx = (ix + 0.5 - w / 2.0) / (w / 2.0)
            ny = (iy + 0.5 - h / 2.0) / (h / 2.0)
            d = nx * nx + ny * ny
            if d >= 1.0:
                continue
            px[ix, iy] = (r, g, b, int(225 * (1.0 - d) ** 0.95))
    return upscale(img, ENV_UPSCALE)


# --- Workshop props ----------------------------------------------------------------------
# Without these the room is a well-lit empty wooden box; "cozy, detailed" needs clutter.
# Both are ground-anchored: the sprite pivot is the CENTRE of the base diamond, i.e. the
# cell centre, so the same CellToWorldCenter placement golems use works unchanged.

def _iso_box_bounds(x, cx0, half_w, half_h):
    """Lower boundary row of an isometric diamond of the given half-extents at column x."""
    dx = abs(x - cx0)
    if dx > half_w:
        return None
    return half_h * (1.0 - dx / float(half_w))


def prop_pivot(native_h, base_center_row):
    return (0.5, (native_h - base_center_row) / float(native_h))


CRATE_NATIVE_W, CRATE_NATIVE_H, CRATE_BASE_ROW = 24, 30, 23


def make_crate() -> Image.Image:
    w, h = CRATE_NATIVE_W, CRATE_NATIVE_H
    box_h = 16
    half_w, half_h = 11.5, 5.75
    cx0 = (w - 1) / 2.0
    top_c = CRATE_BASE_ROW - box_h
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    for x in range(w):
        span = _iso_box_bounds(x, cx0, half_w, half_h)
        if span is None:
            continue
        # Top face.
        for y in range(int(round(top_c - span)), int(round(top_c + span)) + 1):
            if 0 <= y < h:
                color = _shade(WOOD_LIGHT, 0.06 if (y - top_c) < 0 else -0.04)
                if int(x + (y - top_c) * 2) % 6 == 0:
                    color = _shade(WOOD_DARK, 0.02)     # plank lines across the lid
                px[x, y] = color
        # Side faces.
        y0 = int(round(top_c + span))
        for y in range(y0, y0 + box_h):
            if not (0 <= y < h):
                continue
            left = x < cx0
            color = _shade(WOOD_MID, -0.34 if left else -0.14)
            d = y - y0
            if d in (0, box_h - 1) or x in (0, w - 1):
                color = _shade(WOOD_DARK, -0.30)         # frame edge
            elif d in (box_h // 2 - 1, box_h // 2):
                color = BRASS_DARK if left else BRASS    # brass strapping band
            elif int(x + d) % 7 == 0:
                color = _shade(color, -0.16)             # board seam
            px[x, y] = color

    return upscale(img, ENV_UPSCALE)


BARREL_NATIVE_W, BARREL_NATIVE_H, BARREL_BASE_ROW = 18, 30, 24


def make_barrel() -> Image.Image:
    w, h = BARREL_NATIVE_W, BARREL_NATIVE_H
    body_h = 17
    half_w, half_h = 8.0, 4.0
    cx0 = (w - 1) / 2.0
    top_c = BARREL_BASE_ROW - body_h
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()

    for x in range(w):
        span = _iso_box_bounds(x, cx0, half_w, half_h)
        if span is None:
            continue
        for y in range(int(round(top_c - span)), int(round(top_c + span)) + 1):
            if 0 <= y < h:
                px[x, y] = _shade(WOOD_DARK, 0.24 if y < top_c else 0.12)
        y0 = int(round(top_c + span))
        for y in range(y0, y0 + body_h):
            if not (0 <= y < h):
                continue
            d = y - y0
            lit = 0.18 - abs(x - cx0) / half_w * 0.34
            color = _shade(WOOD_MID, lit)
            if x % 4 == 0:
                color = _shade(color, -0.22)             # stave seams
            if d in (2, 3, body_h - 4, body_h - 3):
                color = _shade(BRASS if lit > 0 else BRASS_DARK, lit * 0.5)  # hoops
            if d >= body_h - 1:
                color = _shade(SHADOW_INK, 0.12)
            px[x, y] = color

    return upscale(img, ENV_UPSCALE)


def generate_environment() -> None:
    # Floor: warm plank variants (floor_tile.png / floor_tile_accent.png keep their original
    # names so the existing Tile assets and their GUIDs survive the reskin).
    save(make_wood_floor_tile(0), "floor_tile.png")
    save(make_brass_plate_tile(), "floor_tile_accent.png")
    save(make_wood_floor_tile(1), "floor_tile_wood_b.png")
    save(make_wood_floor_tile(2), "floor_tile_wood_c.png")
    save(make_wood_floor_tile(3), "floor_tile_wood_d.png")
    save(make_grate_tile(), "floor_tile_grate.png")

    # Perimeter walls / slab edges / posts. Pivots are printed because they are not the
    # sprite centre -- they are the midpoint of the base line, and the Editor import step
    # has to set them as custom pivots for the segments to land on the boundary anchors.
    save(make_wall_segment(mirror=False), "wall_segment_ne.png")
    save(make_wall_segment(mirror=True), "wall_segment_nw.png")
    save(make_wall_segment(mirror=False, lamp=True), "wall_segment_ne_lamp.png")
    save(make_wall_segment(mirror=True, lamp=True), "wall_segment_nw_lamp.png")
    save(make_floor_edge(mirror=False), "floor_edge_se.png")
    save(make_floor_edge(mirror=True), "floor_edge_sw.png")
    save(make_corner_post(), "wall_corner_post.png")
    save(make_ground_shadow(), "ground_shadow.png")
    save(make_crate(), "prop_crate.png")
    save(make_barrel(), "prop_barrel.png")
    print("pivot wall_ne   =", wall_pivot(False))
    print("pivot wall_nw   =", wall_pivot(True))
    print("pivot edge_se   =", edge_pivot(False))
    print("pivot edge_sw   =", edge_pivot(True))
    print("pivot post      =", post_pivot())
    print("pivot crate     =", prop_pivot(CRATE_NATIVE_H, CRATE_BASE_ROW))
    print("pivot barrel    =", prop_pivot(BARREL_NATIVE_H, BARREL_BASE_ROW))


# =========================================================================================
# Belts: the lane itself, its scrolling direction arrows, the end rollers, and the three
# cargo items that ride on it.
#
# Same art scale as the environment above -- 32 art px per world unit, x4 upscale, PPU 128 --
# so a belt lane is exactly as chunky as the floor planks under it. The ONE hard constraint
# here: make_belt_lane must be uniform along X. BeltSegmentVisual stretches a single lane
# sprite to fit whatever length the segment is, so any per-column detail (rivets, seams,
# tread cleats) would smear by an arbitrary factor. All the "moving parts" of the belt are
# therefore in the scrolling arrow sprite, not baked into the lane.
#
# The arrow is authored WHITE with only a dark rim, because BeltSegmentVisual tints it at
# runtime (warm amber when flowing -> jam red when backed up). Tinting a pre-coloured sprite
# would multiply the two hues together and mud both ends of that readout.
# =========================================================================================

BELT_UPSCALE = 4
BELT_LANE_NATIVE = (32, 14)  # -> 1.0 x 0.4375 world at PPU 128

BELT_RAIL_LIGHT = (206, 163, 88, 255)
BELT_RAIL = (168, 126, 60, 255)
BELT_RAIL_DARK = (112, 80, 38, 255)
BELT_TREAD = (68, 51, 40, 255)
BELT_TREAD_LIGHT = (88, 67, 52, 255)
BELT_TREAD_DARK = (44, 33, 26, 255)

# Item palette: all three sit in the warm workshop range, separated by hue AND silhouette so
# they stay tellable apart at 3-4 screen px per art px (and for colour-blind players).
RUST = (150, 88, 52, 255)
RUST_LIGHT = (182, 116, 72, 255)
RUST_DARK = (96, 54, 32, 255)
INGOT = (214, 168, 76, 255)
INGOT_LIGHT = (243, 210, 132, 255)
INGOT_DARK = (146, 104, 42, 255)
AETHER = (96, 214, 200, 255)
AETHER_LIGHT = (186, 245, 238, 255)
AETHER_DARK = (36, 116, 118, 255)


def make_belt_lane() -> Image.Image:
    """A cross-section extruded along X: dark rim, brass side rails, dark leather tread with a
    single sheen row. Every column is identical -- see the module note above."""
    w, h = BELT_LANE_NATIVE
    rows = [
        OUTLINE,
        BELT_RAIL_LIGHT,
        BELT_RAIL,
        BELT_RAIL_DARK,
        BELT_TREAD_DARK,
        BELT_TREAD,
        BELT_TREAD,
        BELT_TREAD_LIGHT,
        BELT_TREAD,
        BELT_TREAD,
        BELT_TREAD_DARK,
        BELT_RAIL,
        BELT_RAIL_DARK,
        OUTLINE,
    ]
    assert len(rows) == h
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    for y, color in enumerate(rows):
        draw.line([(0, y), (w - 1, y)], fill=color)
    return upscale(img, BELT_UPSCALE)  # -> 128x56


def make_belt_arrow() -> Image.Image:
    """A right-pointing chevron, white body + dark rim, so the runtime tint owns its colour."""
    # 6 x 8 art px -> 0.1875 x 0.25 world, i.e. a bit over half the lane's height. Bigger than
    # this and the arrows tile into a solid amber stripe that hides the tread they sit on.
    w, h, stroke = 6, 8, 2
    body = set()
    for r in range(h):
        # Mirror the stroke about the vertical midline so the apex lands on the right.
        run = r if r < h // 2 else (h - 1 - r)
        for k in range(stroke):
            body.add((run + k, r))

    img = Image.new("RGBA", (w, h), TRANSPARENT)
    px = img.load()
    rim = (26, 18, 12, 235)
    for (x, y) in body:
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and (nx, ny) not in body:
                    px[nx, ny] = rim
    for (x, y) in body:
        px[x, y] = (255, 255, 255, 255)
    return upscale(img, BELT_UPSCALE)  # -> 24x32


def make_belt_roller() -> Image.Image:
    """Brass drum capping each end of a lane, so a belt terminates in machinery rather than
    just stopping mid-air."""
    w, h = 10, 12
    img = Image.new("RGBA", (w, h), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    draw.ellipse([0, 1, w - 1, h - 2], fill=BELT_RAIL, outline=OUTLINE)
    draw.ellipse([2, 3, w - 3, h - 4], fill=BELT_RAIL_DARK)
    draw.line([(2, 3), (2, h - 4)], fill=BELT_RAIL_LIGHT)
    draw.line([(0, h - 3), (w - 1, h - 3)], fill=OUTLINE)
    return upscale(img, BELT_UPSCALE)  # -> 40x48


def _item_canvas():
    # 16 art px upscaled x2 -> a 32x32 file at PPU 64, i.e. 0.5 x 0.5 world. Same file size and
    # world size as the sprites these replace (so nothing needs rewiring), but authored at the
    # environment's 32-art-px-per-world density instead of 64, so item pixels are finally the
    # same size as floor pixels.
    return Image.new("RGBA", (16, 16), TRANSPARENT)


COAL = (52, 48, 56, 255)
COAL_LIGHT = (88, 84, 96, 255)
COAL_DARK = (28, 26, 32, 255)
ORE_ROCK = (104, 92, 80, 255)
ORE_ROCK_DARK = (68, 58, 50, 255)
# Pewter, not blue-grey: steel blue (hue 200-230) is reserved for steam (palette.json, check 7).
ZINC = (184, 188, 184, 255)
ZINC_LIGHT = (232, 236, 230, 255)
ZINC_DARK = (112, 118, 114, 255)
# The copper ore cart's malachite (generate_topdown_environment.make_stall_ore).
MALACHITE = (96, 158, 104, 255)
MALACHITE_DARK = (62, 112, 74, 255)
MALACHITE_LIGHT = (150, 200, 150, 255)


# --------------------------------------------------------------------------------------------
# THE SIX TIER-0 GOODS, REDRAWN NATIVE AT 32.
#
# They were 16x16 upscaled x2, which was correct when the environment was 32 art px per cell.
# Top-down redrew the floor at 64, and the eighteen manufactured goods below are native 32 -- so
# these six were left at half the density of everything around them. On a contact sheet against
# the real floor the top row read as visibly chunkier and softer than the rest, which is exactly
# the "from a different game" tell that pixel density mismatches produce.
#
# Filenames are unchanged, so GUIDs and every existing scene/prefab reference survive.
# --------------------------------------------------------------------------------------------

def make_scrap_item() -> Image.Image:
    """Scrap -- torn sheet metal, and it has to be STRAIGHT-EDGED. The first draft was a rounded
    brown lump that read as a twin of Copper Ore's boulder, which is the worst possible clash:
    Scrap is the good the player hand-harvests all game, and Copper Ore is a node marker whose
    colour is overwritten at runtime. So this is all hard cut edges, a torn corner, bolt holes
    and a pale galvanised sheen -- metal that has been CUT, against rock that has been dug."""
    img = _icon()
    d = ImageDraw.Draw(img)
    # Back plate: a clean rectangle, deliberately axis-aligned so it never reads as organic.
    d.polygon([(13, 5), (28, 7), (27, 17), (14, 16)], fill=RUST_DARK, outline=OUTLINE)
    d.line([(15, 8), (26, 9)], fill=RUST)
    # Front plate: straight cuts with one torn corner bitten out of it.
    d.polygon([(3, 14), (17, 12), (22, 18), (22, 27), (5, 27)], fill=RUST, outline=OUTLINE)
    d.polygon([(17, 12), (22, 18), (17, 18)], fill=RUST_LIGHT)
    d.line([(5, 16), (16, 14)], fill=RUST_LIGHT)
    d.line([(5, 24), (21, 24)], fill=RUST_DARK)
    # Bolt holes -- the "this was unbolted from something" tell that no rock has.
    d.point([(9, 19), (15, 19), (9, 22), (15, 22)], fill=BELT_TREAD_DARK)
    return img


def make_brass_item() -> Image.Image:
    """Brass -- a stack of three poured bars, two below and one on top. It used to be the copper
    ingot's own tall trapezoid in gold, the same silhouette at 24 px (check 11); the stack is
    the only stepped outline among the metals."""
    img = _icon()
    d = ImageDraw.Draw(img)
    for x0, y0 in ((2, 18), (16, 18), (9, 8)):
        d.polygon([(x0 + 2, y0), (x0 + 12, y0), (x0 + 14, y0 + 9), (x0, y0 + 9)], fill=INGOT, outline=OUTLINE)
        d.polygon([(x0 + 2, y0), (x0 + 12, y0), (x0 + 13, y0 + 3), (x0 + 1, y0 + 3)], fill=INGOT_LIGHT, outline=OUTLINE)
        d.line([(x0 + 1, y0 + 7), (x0 + 13, y0 + 7)], fill=INGOT_DARK)
    return img


def make_aether_item() -> Image.Image:
    """Aether -- one tall pointed shard. The only cool crystal that is single and spire-like, so
    it never trades with Zinc Ore's forked pair."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(15, 1), (23, 12), (21, 29), (10, 29), (8, 12)], fill=AETHER, outline=OUTLINE)
    d.polygon([(15, 1), (23, 12), (16, 12)], fill=AETHER_LIGHT)
    d.polygon([(17, 14), (21, 14), (20, 27), (17, 27)], fill=AETHER_DARK)
    d.line([(12, 9), (12, 26)], fill=AETHER_LIGHT)
    d.point([(14, 5), (13, 18)], fill=AETHER_LIGHT)
    return img


def make_coal_item() -> Image.Image:
    """Coal -- a low cluster of rounded glossy lumps. Wider than tall, no straight edges, and the
    specular chips are what stop it reading as a hole in the floor."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(2, 20), (7, 14), (15, 16), (17, 27), (4, 27)], fill=COAL, outline=OUTLINE)
    d.polygon([(16, 18), (22, 12), (29, 18), (29, 27), (17, 27)], fill=COAL_DARK, outline=OUTLINE)
    d.polygon([(9, 8), (18, 6), (20, 16), (10, 17)], fill=COAL, outline=OUTLINE)
    d.line([(11, 10), (16, 9)], fill=COAL_LIGHT)
    d.line([(5, 19), (9, 17)], fill=COAL_LIGHT)
    d.point([(24, 17), (20, 22), (7, 23)], fill=COAL_LIGHT)
    return img


def make_copper_ore_item() -> Image.Image:
    """Copper Ore -- a fat unbroken boulder banded with green malachite. Copper ore is GREEN in the
    ground, and the market cart sells it green; the first version veined it in the ingot's orange,
    so the good a golem carried away from the green cart looked like something else entirely.
    Green also keeps it apart from the orange ingot it smelts into."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(6, 8), (21, 5), (28, 15), (24, 27), (8, 27), (2, 16)], fill=ORE_ROCK, outline=OUTLINE)
    d.polygon([(7, 19), (25, 18), (24, 27), (8, 27)], fill=ORE_ROCK_DARK)
    # Malachite bands: broad patches, not hairline veins, so the green survives at cargo size.
    d.polygon([(5, 14), (14, 9), (17, 12), (8, 17)], fill=MALACHITE)
    d.polygon([(15, 9), (21, 7), (26, 14), (20, 15)], fill=MALACHITE_DARK)
    d.polygon([(9, 22), (18, 20), (21, 23), (11, 25)], fill=MALACHITE_DARK)
    d.line([(6, 14), (14, 10)], fill=MALACHITE_LIGHT)
    d.line([(16, 9), (21, 8)], fill=MALACHITE_LIGHT)
    d.point([(12, 13), (22, 11), (16, 22)], fill=MALACHITE_LIGHT)
    return img


def make_zinc_ore_item() -> Image.Image:
    """Zinc Ore -- a forked PAIR of blunt crystals on a rock bed. Two, not three: the first draft
    had three uneven spires and read as ears rather than a mineral. Cool like Aether but short
    and forked where the shard is tall and single, so the two never trade at cargo size."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([2, 23, 29, 28], fill=ORE_ROCK_DARK, outline=OUTLINE)
    d.polygon([(4, 24), (9, 9), (15, 13), (14, 24)], fill=ZINC, outline=OUTLINE)
    d.polygon([(9, 9), (15, 13), (11, 15)], fill=ZINC_LIGHT)
    d.line([(7, 16), (7, 23)], fill=ZINC_LIGHT)
    d.polygon([(16, 24), (22, 14), (27, 18), (26, 24)], fill=ZINC_DARK, outline=OUTLINE)
    d.polygon([(22, 14), (27, 18), (23, 19)], fill=ZINC)
    d.point([(19, 21), (24, 22)], fill=ZINC_LIGHT)
    return img


IRON = (150, 156, 162, 255)
IRON_LIGHT = (198, 204, 210, 255)
IRON_DARK = (96, 102, 108, 255)
COKE_BODY = (78, 74, 82, 255)
COKE_LIGHT = (126, 122, 132, 255)
SLAG = (108, 94, 110, 255)
SLAG_DARK = (72, 60, 76, 255)
SLAG_LIGHT = (146, 130, 150, 255)
GLASS = (176, 220, 226, 255)
GLASS_LIGHT = (232, 250, 252, 255)
GLASS_DARK = (116, 160, 170, 255)
COPPER_LIGHT = (222, 152, 108, 255)


def _icon():
    """32 art px, native -- one pixel here is one floor pixel. See the goods section note."""
    return Image.new("RGBA", (32, 32), TRANSPARENT)


def _ingot(img, base, light, dark, tall):
    """Shared poured-metal trapezoid. The three ingots differ by HUE and by profile height, so
    they separate on a belt both by colour and, at a squint, by mass."""
    d = ImageDraw.Draw(img)
    top = 10 if tall else 15
    d.polygon([(6, top + 5), (25, top + 5), (29, 26), (2, 26)], fill=base, outline=OUTLINE)
    d.polygon([(9, top), (22, top), (25, top + 5), (6, top + 5)], fill=light, outline=OUTLINE)
    d.line([(5, 22), (27, 22)], fill=dark)
    d.line([(11, top + 2), (20, top + 2)], fill=light)
    return img


# =========================================================================================
# THE EIGHTEEN MANUFACTURED GOODS -- every ItemType above tier 0 (progression-design 5.1).
#
# None of them had an icon. Nineteen recipes were authored to produce these and not one could
# be seen: BeltPrefab bound three item types and fell back to a null sprite, so twenty-one of
# the twenty-four goods rode belts invisibly.
#
# SILHOUETTE CARRIES, COLOUR CONFIRMS. Five tier-0 goods double as resource-node markers, and
# ResourceNodeMarker OWNS SpriteRenderer.color at runtime -- with every node infinite it pins
# the tint to white on the first frame, so a node's identity cannot be its colour. It is also
# the right discipline for belt cargo, read at half a cell while moving.
#
# The families, by outline alone:
#   raw rock      lumpy, irregular, no straight edges   (Coal, CopperOre, ZincOre, Scrap)
#   poured metal  trapezoids and flat bars              (Brass/Copper/Zinc ingot, IronPlate)
#   glassy        pointed or lens-curved, translucent   (Aether, Glass, Lens, AetherCell)
#   turned parts  circles with teeth or coils           (Gear, GreatCog, Mainspring, CopperWire)
#   assemblies    boxy with something protruding        (Casing, Mechanism, Regulator, Chronometer)
#   structure     long straight spans                   (FrameSection, AetherConduit)
# =========================================================================================

def make_coke_item() -> Image.Image:
    """Coke -- coal baked hollow. Same near-black family as Coal, told apart by being ANGULAR
    and PITTED where coal is round and glossy: the holes are the whole read."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(4, 20), (8, 12), (16, 11), (19, 19), (14, 26), (6, 26)], fill=COKE_BODY, outline=OUTLINE)
    d.polygon([(18, 14), (26, 12), (28, 21), (22, 25), (18, 22)], fill=COKE_BODY, outline=OUTLINE)
    for hole in [(9, 18), (13, 16), (11, 22), (16, 20), (22, 17), (24, 21)]:
        d.rectangle([hole[0], hole[1], hole[0] + 1, hole[1] + 1], fill=OUTLINE)
    d.line([(8, 13), (15, 12)], fill=COKE_LIGHT)
    d.line([(19, 14), (25, 13)], fill=COKE_LIGHT)
    return img


def make_iron_plate_item() -> Image.Image:
    """Iron Plate -- a flat sheet seen at a slight angle, riveted at the corners. The only item
    that is a plain straight-edged slab, which separates it from every ingot."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(3, 13), (24, 9), (29, 17), (8, 22)], fill=IRON, outline=OUTLINE)
    d.polygon([(3, 13), (24, 9), (25, 12), (4, 16)], fill=IRON_LIGHT)
    d.polygon([(4, 18), (26, 14), (29, 17), (8, 22)], fill=IRON_DARK)
    for r in [(6, 15), (11, 14), (21, 12), (25, 15)]:
        d.point(r, fill=OUTLINE)
    return img


def make_slag_item() -> Image.Image:
    """Slag -- the byproduct nobody wants, and deliberately the ugliest silhouette in the set: a
    slumped asymmetric dross in the one muddy purple nothing else uses. It has to look like
    waste at a glance, or 5.3(c)'s Slag economy reads as a reward."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(3, 22), (6, 14), (13, 11), (20, 13), (27, 19), (25, 26), (8, 27)],
              fill=SLAG, outline=OUTLINE)
    d.polygon([(8, 21), (14, 18), (22, 20), (24, 25), (10, 26)], fill=SLAG_DARK)
    d.line([(7, 16), (12, 13)], fill=SLAG_LIGHT)
    d.point([(17, 15), (21, 17), (12, 20)], fill=SLAG_LIGHT)
    return img


def make_glass_item() -> Image.Image:
    """Glass -- a clean rectangular pane, tilted, with a hard diagonal highlight. Largely empty
    inside so it reads as transparent against the solid metals."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(8, 5), (25, 8), (22, 27), (6, 24)], fill=GLASS, outline=OUTLINE)
    d.polygon([(10, 8), (16, 9), (10, 22), (8, 21)], fill=GLASS_LIGHT)
    d.line([(19, 11), (17, 24)], fill=GLASS_DARK)
    d.line([(20, 10), (22, 25)], fill=GLASS_LIGHT)
    return img


def make_copper_ingot_item() -> Image.Image:
    """Copper ingot -- a tall narrow bar, the only warm-orange one of the three. Narrower than
    the shared trapezoid, so it no longer fills Slag's slumped outline at 24 px (check 11)."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(10, 14), (21, 14), (24, 27), (7, 27)], fill=COPPER, outline=OUTLINE)
    d.polygon([(11, 8), (20, 8), (21, 14), (10, 14)], fill=COPPER_LIGHT, outline=OUTLINE)
    d.line([(13, 10), (18, 10)], fill=COPPER_LIGHT)
    d.rectangle([8, 22, 23, 23], fill=COPPER_DARK)
    return img


def make_zinc_ingot_item() -> Image.Image:
    """Zinc ingot -- squat and cold-pale, the visual opposite of the copper bar."""
    return _ingot(_icon(), ZINC, ZINC_LIGHT, ZINC_DARK, tall=False)


def make_copper_wire_item() -> Image.Image:
    """Copper Wire -- a spool. Concentric coils are unlike anything else in the set; the loose
    tail, two pixels thick and joined to the spool so it survives at 24 px, is what stops it
    reading as a Gear at cargo size."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.line([(19, 12), (23, 6), (27, 8), (30, 2)], fill=OUTLINE, width=4, joint="curve")
    d.line([(19, 12), (23, 6), (27, 8), (30, 2)], fill=COPPER_LIGHT, width=2, joint="curve")
    d.ellipse([4, 9, 24, 28], fill=COPPER_DARK, outline=OUTLINE)
    for inset in (3, 6):
        d.ellipse([4 + inset, 9 + inset, 24 - inset, 28 - inset], outline=COPPER, width=2 if inset == 3 else 1)
    d.ellipse([11, 16, 17, 21], fill=OUTLINE)
    return img


def make_gear_item() -> Image.Image:
    """Gear -- the classic toothed disc, brass. Kept SMALL with chunky teeth so the Great Cog can
    be the same shape at a larger radius and still read as a different part. Each tooth sinks
    into the disc, so none hangs on by a corner at 24 px."""
    img = _icon()
    d = ImageDraw.Draw(img)
    for x, y in [(13, 3), (13, 24), (3, 13), (24, 13), (6, 6), (20, 6), (6, 20), (20, 20)]:
        d.rectangle([x, y, x + 5, y + 5], fill=INGOT, outline=OUTLINE)
    d.ellipse([7, 7, 24, 24], fill=INGOT, outline=OUTLINE)
    d.ellipse([13, 13, 18, 18], fill=OUTLINE)
    d.arc([9, 9, 22, 22], 200, 320, fill=INGOT_LIGHT, width=2)
    d.arc([9, 9, 22, 22], 20, 140, fill=INGOT_DARK, width=2)
    return img


def make_great_cog_item() -> Image.Image:
    """Great Cog -- the endgame gear. Fills the canvas edge to edge, OPEN between four broad
    spokes rather than a solid face, so at a glance it is 'the big open one' next to the small
    solid Gear. Rim, spokes and teeth are all at least three pixels thick: the old one-pixel
    diagonal spokes fell apart into a dozen pieces at 24 px (check 11)."""
    img = _icon()
    d = ImageDraw.Draw(img)
    for x, y in [(13, 0), (13, 26), (0, 13), (26, 13), (4, 4), (22, 4), (4, 22), (22, 22)]:
        d.rectangle([x, y, x + 5, y + 5], fill=INGOT, outline=OUTLINE)
    d.ellipse([2, 2, 29, 29], fill=INGOT_DARK, outline=OUTLINE)
    d.ellipse([3, 3, 28, 28], outline=INGOT, width=2)
    d.ellipse([7, 7, 24, 24], fill=TRANSPARENT, outline=OUTLINE)
    d.rectangle([14, 7, 17, 24], fill=INGOT, outline=OUTLINE)
    d.rectangle([7, 14, 24, 17], fill=INGOT, outline=OUTLINE)
    d.line([(15, 8), (15, 23)], fill=INGOT_LIGHT)
    d.ellipse([11, 11, 20, 20], fill=INGOT_LIGHT, outline=OUTLINE)
    d.ellipse([14, 14, 17, 17], fill=INGOT_DARK)
    return img


def make_casing_item() -> Image.Image:
    """Casing -- a pressed shell: a can with a rolled rim, i.e. a container rather than a part.
    Narrow and round-shouldered, so it no longer covers Copper Ore's boulder at 24 px (it was a
    wide box, check 11), and the rim is what separates it from Iron Plate's bare slab."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([8, 9, 23, 25], fill=IRON, outline=OUTLINE)
    d.ellipse([8, 22, 23, 28], fill=IRON_DARK, outline=OUTLINE)
    d.rectangle([9, 9, 22, 24], fill=IRON)
    d.rectangle([18, 10, 21, 24], fill=IRON_DARK)
    d.rectangle([10, 11, 11, 23], fill=IRON_LIGHT)
    d.ellipse([6, 4, 25, 12], fill=IRON_LIGHT, outline=OUTLINE)
    d.ellipse([10, 6, 21, 10], fill=IRON_DARK, outline=OUTLINE)
    d.rectangle([9, 17, 22, 18], fill=IRON_DARK)
    return img


def make_lens_item() -> Image.Image:
    """Lens -- a ground disc in a brass bezel with the crescent highlight that says 'curved
    glass'. The bezel keeps it from reading as a plain Glass pane."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.ellipse([4, 6, 27, 25], fill=INGOT_DARK, outline=OUTLINE)
    d.ellipse([7, 8, 24, 23], fill=GLASS, outline=OUTLINE)
    d.arc([9, 10, 22, 21], 120, 260, fill=GLASS_LIGHT)
    d.arc([10, 11, 21, 20], 130, 240, fill=GLASS_LIGHT)
    d.arc([8, 9, 23, 22], 300, 40, fill=GLASS_DARK)
    return img


def make_mainspring_item() -> Image.Image:
    """Mainspring -- a tight coil wound from the outside in, drawn as a SQUARED spiral so it
    never trades with the Wire spool's concentric rings. Two-pixel turns on a dark barrel, so
    the coil keeps its light and its shade at 24 px (check 11)."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, 10, 6], fill=INGOT_LIGHT, outline=OUTLINE)
    d.rectangle([6, 6, 25, 25], fill=INGOT_DARK, outline=OUTLINE)
    # The spiral, outside in: each leg two pixels thick, two-pixel gaps of barrel between turns,
    # its outer end the hook above.
    for colour, legs in ((INGOT_LIGHT, [(8, 3, 9, 9), (8, 8, 23, 9), (22, 8, 23, 23), (12, 22, 23, 23), (12, 12, 13, 23)]),
                         (INGOT, [(12, 12, 19, 13), (18, 12, 19, 19), (16, 18, 19, 19)])):
        for leg in legs:
            d.rectangle(leg, fill=colour)
    return img


def make_aether_cell_item() -> Image.Image:
    """Aether Cell -- bottled aether: a brass-capped vial with the shard's own teal inside, so it
    reads as the raw good CONTAINED rather than as a second kind of crystal."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([10, 7, 21, 27], fill=AETHER_DARK, outline=OUTLINE)
    d.rectangle([12, 12, 19, 25], fill=AETHER)
    d.line([(13, 14), (13, 24)], fill=AETHER_LIGHT)
    d.rectangle([8, 3, 23, 8], fill=INGOT, outline=OUTLINE)
    d.line([(10, 5), (21, 5)], fill=INGOT_LIGHT)
    d.point([(15, 17), (17, 21)], fill=AETHER_LIGHT)
    return img


def make_mechanism_item() -> Image.Image:
    """Mechanism -- a small assembly: a gear meshed against a lever arm on a plate. The first
    good in the ladder that is visibly MADE OF other goods, which is the point of tier 4. The
    arm is three pixels thick and rests on the plate, so nothing parts at 24 px."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([2, 19, 29, 27], fill=IRON_DARK, outline=OUTLINE)
    d.line([(4, 21), (27, 21)], fill=IRON)
    d.polygon([(16, 14), (25, 9), (27, 12), (18, 19)], fill=IRON, outline=OUTLINE)
    d.line([(17, 15), (25, 10)], fill=IRON_LIGHT)
    d.rectangle([22, 13, 25, 19], fill=IRON_DARK, outline=OUTLINE)
    d.ellipse([23, 4, 30, 11], fill=COPPER, outline=OUTLINE)
    for x, y in [(9, 3), (9, 19), (2, 11), (16, 11)]:
        d.rectangle([x, y, x + 4, y + 4], fill=INGOT, outline=OUTLINE)
    d.ellipse([4, 6, 18, 20], fill=INGOT, outline=OUTLINE)
    d.arc([6, 8, 16, 18], 200, 320, fill=INGOT_LIGHT, width=2)
    d.ellipse([9, 11, 13, 15], fill=OUTLINE)
    return img


def make_regulator_item() -> Image.Image:
    """Regulator -- a centrifugal governor: two weighted arms splayed off a central spindle. The
    only Y-shaped silhouette in the set. Arms are three pixels thick and the balls overlap them,
    so the governor stays one piece at 24 px (it broke into seven, check 11)."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([9, 23, 22, 28], fill=IRON_DARK, outline=OUTLINE)
    d.polygon([(14, 8), (17, 8), (9, 17), (6, 15)], fill=INGOT_DARK, outline=OUTLINE)
    d.polygon([(14, 8), (17, 8), (25, 15), (22, 17)], fill=INGOT_DARK, outline=OUTLINE)
    d.rectangle([13, 4, 18, 24], fill=IRON, outline=OUTLINE)
    d.rectangle([14, 5, 15, 23], fill=IRON_LIGHT)
    d.rectangle([12, 2, 19, 6], fill=INGOT, outline=OUTLINE)
    for x0 in (1, 21):
        d.ellipse([x0, 13, x0 + 9, 22], fill=INGOT, outline=OUTLINE)
        d.arc([x0 + 1, 14, x0 + 8, 21], 180, 300, fill=INGOT_LIGHT, width=2)
    d.line([(11, 25), (20, 25)], fill=IRON)
    return img


def make_frame_section_item() -> Image.Image:
    """Frame Section -- a riveted I-beam on the diagonal. The only good whose silhouette runs
    corner to corner."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.polygon([(3, 24), (9, 28), (28, 6), (23, 2)], fill=IRON, outline=OUTLINE)
    d.line([(6, 26), (26, 4)], fill=IRON_DARK)
    d.line([(5, 23), (24, 3)], fill=IRON_LIGHT)
    for r in [(8, 23), (14, 17), (20, 11), (24, 7)]:
        d.point(r, fill=OUTLINE)
    return img


def make_aether_conduit_item() -> Image.Image:
    """Aether Conduit -- a flanged pipe with aether glowing along its bore. Horizontal and
    tubular, against the Frame Section's diagonal solid beam."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.rectangle([2, 12, 29, 21], fill=INGOT_DARK, outline=OUTLINE)
    d.rectangle([2, 15, 29, 18], fill=AETHER)
    d.line([(3, 16), (28, 16)], fill=AETHER_LIGHT)
    d.rectangle([5, 9, 9, 24], fill=INGOT, outline=OUTLINE)
    d.rectangle([22, 9, 26, 24], fill=INGOT, outline=OUTLINE)
    d.line([(6, 11), (6, 22)], fill=INGOT_LIGHT)
    return img


def make_chronometer_core_item() -> Image.Image:
    """Chronometer Core -- the win condition's heart: a clock face with hands. The only good
    carrying a readable dial, which is the correct amount of special for the last item."""
    img = _icon()
    d = ImageDraw.Draw(img)
    d.ellipse([2, 2, 29, 29], fill=INGOT_DARK, outline=OUTLINE)
    d.ellipse([5, 5, 26, 26], fill=GLASS_LIGHT, outline=OUTLINE)
    for x, y in [(15, 6), (15, 24), (6, 15), (24, 15)]:
        d.point((x, y), fill=OUTLINE)
    d.line([(16, 16), (16, 9)], fill=OUTLINE)
    d.line([(16, 16), (21, 19)], fill=OUTLINE)
    d.point((16, 16), fill=COPPER)
    d.arc([6, 6, 25, 25], 200, 300, fill=GLASS)
    return img


def generate_belts() -> None:
    # belt_lane, belt_arrow and belt_roller were written here until the Phase 4 cleanup
    # (art-pipeline-design.md 3.1): nothing drew them, so they and their lines are gone.
    # These three keep their original file names (and therefore their GUIDs and every existing
    # scene reference) -- they are a reskin, not new assets.
    save(make_scrap_item(), "item_scrap.png")
    save(make_brass_item(), "item_brass.png")
    # New files, so new GUIDs -- nothing references them until the node markers are repointed.
    save(make_coal_item(), "item_coal.png")
    save(make_copper_ore_item(), "item_copper_ore.png")
    save(make_zinc_ore_item(), "item_zinc_ore.png")
    save(make_aether_item(), "item_aether.png")


def generate_goods() -> None:
    """The eighteen manufactured goods that had no icon at all -- every ItemType above tier 0.
    Nineteen recipes were authored to produce these and not one of them could be seen."""
    save(make_coke_item(), "item_coke.png")
    save(make_iron_plate_item(), "item_iron_plate.png")
    save(make_slag_item(), "item_slag.png")
    save(make_glass_item(), "item_glass.png")
    save(make_copper_ingot_item(), "item_copper_ingot.png")
    save(make_zinc_ingot_item(), "item_zinc_ingot.png")
    save(make_copper_wire_item(), "item_copper_wire.png")
    save(make_gear_item(), "item_gear.png")
    save(make_casing_item(), "item_casing.png")
    save(make_lens_item(), "item_lens.png")
    save(make_mainspring_item(), "item_mainspring.png")
    save(make_aether_cell_item(), "item_aether_cell.png")
    save(make_mechanism_item(), "item_mechanism.png")
    save(make_regulator_item(), "item_regulator.png")
    save(make_frame_section_item(), "item_frame_section.png")
    save(make_great_cog_item(), "item_great_cog.png")
    save(make_aether_conduit_item(), "item_aether_conduit.png")
    save(make_chronometer_core_item(), "item_chronometer_core.png")


# =========================================================================================
# Interaction affordances: the ring that marks the currently-targeted interactable, and the
# cell footprint the build ghost uses.
#
# Both are authored PURE WHITE with only alpha shaping them, for the same reason
# make_belt_arrow is: they are tinted at runtime (amber = ready / dim steel = out of range /
# red = blocked). Tinting pre-coloured art multiplies the two hues and muds both ends.
#
# They are also authored BRIGHT on purpose. The build ghost previously reused
# building_block.png, whose mean colour is (63, 42, 28) -- darker than the warm plank floor
# it sits on -- so multiplying it by a green or red tint could only ever produce something
# *darker* than the floor. Measured, the old valid/blocked pair differed by a contrast ratio
# of 1.06:1 against each other: effectively invisible. A near-white source is the only way a
# runtime tint can move the composite both above and below the floor's luminance.
#
# Same art scale as the environment: 32 art px per world unit, x4 upscale, PPU 128, so both
# are exactly one isometric cell (1.0 x 0.5 world units).
# =========================================================================================

INTERACTION_UPSCALE = 4
INTERACTION_NATIVE_W = 32
INTERACTION_NATIVE_H = 16


def _diamond_half_width(y: int) -> float:
    """Half-width in native px of the isometric cell diamond at row y."""
    cy = (INTERACTION_NATIVE_H - 1) / 2.0
    return (INTERACTION_NATIVE_W / 2.0) * (1.0 - abs(y - cy) / (INTERACTION_NATIVE_H / 2.0))


def make_interaction_ring() -> Image.Image:
    """A 2:1 isometric ring that sits under the currently-targeted interactable. Drawn as an
    ellipse inscribed in the cell diamond, with four cardinal ticks so it reads as a
    deliberate targeting reticle rather than a shadow."""
    img = Image.new("RGBA", (INTERACTION_NATIVE_W, INTERACTION_NATIVE_H), TRANSPARENT)
    draw = ImageDraw.Draw(img)
    white = (255, 255, 255, 255)
    soft = (255, 255, 255, 110)

    # Outer ring, then a dimmer inner ring one pixel in: two concentric strokes read as a
    # ring at 3-4 screen px per art px, where a single 1px stroke reads as a smudge.
    draw.ellipse([1, 0, 30, 15], outline=white)
    draw.ellipse([3, 1, 28, 14], outline=soft)

    # Cardinal ticks (E/W on the long axis, N/S on the short) -- the ring's silhouette alone
    # is nearly identical to GroundShadow's ellipse, and these are what separate them.
    draw.line([(0, 7), (2, 7)], fill=white)
    draw.line([(0, 8), (2, 8)], fill=white)
    draw.line([(29, 7), (31, 7)], fill=white)
    draw.line([(29, 8), (31, 8)], fill=white)
    draw.point((15, 0), fill=white)
    draw.point((16, 0), fill=white)
    draw.point((15, 15), fill=white)
    draw.point((16, 15), fill=white)
    return upscale(img, INTERACTION_UPSCALE)


def make_build_ghost_tile() -> Image.Image:
    """The build-mode cell footprint: a bright diamond outline with a translucent interior and
    solid corner brackets. Replaces building_block.png as the ghost sprite -- the question the
    ghost has to answer is "which cell", and a building silhouette answers "which building",
    which the build menu already says in words."""
    img = Image.new("RGBA", (INTERACTION_NATIVE_W, INTERACTION_NATIVE_H), TRANSPARENT)
    px = img.load()
    edge = (255, 255, 255, 255)
    fill = (255, 255, 255, 64)
    cx = INTERACTION_NATIVE_W / 2.0

    for y in range(INTERACTION_NATIVE_H):
        half = _diamond_half_width(y)
        if half < 0.5:
            continue
        left = int(round(cx - half))
        right = int(round(cx + half)) - 1
        for x in range(max(0, left), min(INTERACTION_NATIVE_W, right + 1)):
            px[x, y] = fill
        for x in (left, left + 1, right - 1, right):
            if 0 <= x < INTERACTION_NATIVE_W:
                px[x, y] = edge

    # Solid brackets at the four diamond vertices: the corners are where the eye checks
    # alignment against the floor's plank seams.
    draw = ImageDraw.Draw(img)
    draw.line([(0, 7), (4, 7)], fill=edge)
    draw.line([(0, 8), (4, 8)], fill=edge)
    draw.line([(27, 7), (31, 7)], fill=edge)
    draw.line([(27, 8), (31, 8)], fill=edge)
    draw.line([(13, 0), (18, 0)], fill=edge)
    draw.line([(14, 1), (17, 1)], fill=edge)
    draw.line([(13, 15), (18, 15)], fill=edge)
    draw.line([(14, 14), (17, 14)], fill=edge)
    return upscale(img, INTERACTION_UPSCALE)


def generate_interaction() -> None:
    save(make_interaction_ring(), "interaction_ring.png")
    save(make_build_ghost_tile(), "build_ghost_tile.png")


# =========================================================================================
# Facing-based spatial routing: the player-placeable belt tile, and the chevron used to show
# which way a golem/belt/ghost points.
#
# Only two new sprites, on purpose. The tile highlights that mark a golem's source and target
# cells reuse build_ghost_tile.png, which is already a pure-white one-cell diamond authored
# specifically to be tinted at runtime -- exactly what a "pull from here / push to there"
# overlay needs, in the two colours the palette actually supports.
#
# The belt tile is deliberately DIRECTION-NEUTRAL. Proper isometric belt art needs a mirrored
# NE/NW pair (as the wall segments do) plus per-direction variants; instead the tile is a
# plain tread platform and the chevron on top carries the direction. That keeps this to one
# rotatable overlay sprite instead of four hand-authored tiles, and the chevron is the part
# the player actually reads.
#
# Same scale as the rest of the environment: 32 art px per world unit, x4 upscale, PPU 128.
# =========================================================================================

ROUTING_UPSCALE = 4
ROUTING_NATIVE_W = 32
ROUTING_NATIVE_H = 16


def make_belt_tile() -> Image.Image:
    """One isometric cell of conveyor: a dark leather tread diamond inset inside a brass rim,
    so a run of them reads as continuous machinery laid into the floor."""
    img = Image.new("RGBA", (ROUTING_NATIVE_W, ROUTING_NATIVE_H), TRANSPARENT)
    px = img.load()
    cx = ROUTING_NATIVE_W / 2.0

    for y in range(ROUTING_NATIVE_H):
        half = _diamond_half_width(y)
        if half < 0.5:
            continue
        left = int(round(cx - half))
        right = int(round(cx + half)) - 1
        for x in range(max(0, left), min(ROUTING_NATIVE_W, right + 1)):
            # Two-row sheen band across the middle of the tread, so the surface reads as
            # leather catching the light rather than a flat hole in the floor.
            if y in (7, 8):
                px[x, y] = BELT_TREAD_LIGHT
            elif y in (6, 9):
                px[x, y] = BELT_TREAD
            else:
                px[x, y] = BELT_TREAD_DARK

        # Brass rim: the two outermost columns of every row. This is what makes adjacent
        # tiles read as separate segments instead of one undifferentiated dark mass.
        for x in (left, left + 1, right - 1, right):
            if 0 <= x < ROUTING_NATIVE_W:
                px[x, y] = BELT_RAIL if x in (left + 1, right - 1) else BELT_RAIL_DARK

    return upscale(img, ROUTING_UPSCALE)


def make_facing_arrow() -> Image.Image:
    """A small SOLID right-pointing triangle, pure white so the runtime tint owns its colour.

    Solid, and small, both learned the hard way. The first version was a bold outlined chevron
    at 9x12 art px: floating beside a golem it was nearly as tall as the tile it pointed off,
    and because it is rotated to an isometric angle (~27 or ~153 degrees, never a multiple of
    90) point-filtered sampling tore the two thin diagonal strokes into a jagged W that read as
    a lightning bolt rather than an arrow.

    A filled triangle has no interior strokes to alias, so it survives rotation to an arbitrary
    angle, and at 7x7 it reads as a marker on the tile instead of competing with the golem.
    """
    n = 7
    img = Image.new("RGBA", (n, n), TRANSPARENT)
    px = img.load()
    mid = (n - 1) / 2.0
    body = set()
    for y in range(n):
        # Width shrinks linearly toward the apex on the right.
        reach = int(round((1.0 - abs(y - mid) / (mid + 1.0)) * (n - 1)))
        for x in range(reach + 1):
            body.add((x, y))

    rim = (26, 18, 12, 235)
    for (x, y) in body:
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                nx, ny = x + dx, y + dy
                if 0 <= nx < n and 0 <= ny < n and (nx, ny) not in body:
                    px[nx, ny] = rim
    for (x, y) in body:
        px[x, y] = (255, 255, 255, 255)
    return upscale(img, ROUTING_UPSCALE)


def generate_routing() -> None:
    save(make_belt_tile(), "belt_tile.png")
    save(make_facing_arrow(), "facing_arrow.png")


def generate_legacy_placeholders() -> None:
    """The original placeholder character/item sprites. NOT run by default any more: the
    golem chassis, player, and item sprites in Assets/_Project/Art/ have since been replaced
    with better art at different resolutions (see git history), and regenerating these would
    silently clobber it. Opt in with `--legacy` only if you actually want the placeholders
    back."""
    save(make_floor_tile(STONE, STONE_LIGHT), "floor_tile.png")
    save(make_floor_tile(WOOD_MID, WOOD_LIGHT, accent=BRASS), "floor_tile_accent.png")

    save(make_golem(COPPER, COPPER_DARK, TEAL_GLOW), "golem_generic_copper.png")

    save(make_clockwork_scavenger(COPPER, COPPER_DARK, TEAL_GLOW), "chassis_clockwork_scavenger.png")
    save(make_brass_presser(BRASS, BRASS_DARK, TEAL_GLOW), "chassis_brass_presser.png")
    save(make_aether_hauler(STEEL, STEEL_DARK, TEAL_GLOW), "chassis_aether_hauler.png")
    save(make_mainspring_overclocker(WOOD_MID, WOOD_DARK, TEAL_GLOW), "chassis_mainspring_overclocker.png")
    save(make_zeppelin_freight_loader(BRASS_DARK, WOOD_DARK, TEAL_GLOW), "chassis_zeppelin_freight_loader.png")

    # NOTE: item_scrap/item_brass/item_aether used to be regenerated here from
    # make_item_icon. They now live in generate_belts() (the belt readability pass reskinned
    # them warm and gave each a distinct silhouette); regenerating the flat 8x8 icons from
    # here would silently undo that, exactly the way --legacy would clobber the chassis art.

    save(make_ghost_placeholder(), "ghost_placeholder.png")


# What a bare run writes: the only sections that don't trip TOP_DOWN_OWNED. The others
# (environment, interaction, routing) raise on purpose when named.
DEFAULT_SECTIONS = ("belts", "goods")


def sections(argv) -> list:
    """The section names in argv: every argument that isn't a flag, nor the folder after
    --out-root (which used to be read as a section, so verify_art.py's run wrote nothing;
    art-pipeline-design.md §1.3). None named means DEFAULT_SECTIONS."""
    names, skip = [], False
    for arg in argv:
        if skip:
            skip = False
        elif arg == "--out-root":
            skip = True
        elif not arg.startswith("--"):
            names.append(arg)
    return names or list(DEFAULT_SECTIONS)


def main() -> None:
    import sys

    only = sections(sys.argv[1:])
    if "environment" in only:
        generate_environment()
    if "belts" in only:
        generate_belts()
    if "goods" in only:
        generate_goods()
    if "interaction" in only:
        generate_interaction()
    if "routing" in only:
        generate_routing()
    if "--legacy" in sys.argv:
        generate_legacy_placeholders()


if __name__ == "__main__":
    main()
