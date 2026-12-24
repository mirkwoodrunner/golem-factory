"""Lit 3D renders to game sprites: the Donkey Kong Country step.

    python Tools/Art/blend/pack_prerendered.py brass_presser [--colours 48] [--states base,work_0] [--outline 1]

Reads public/images/blender/<asset>/raw/<state>_<facing>.png (large, smooth) and writes beside it
frames/<state>_<facing>.png, <asset>_sheet.png with its JSON, and <asset>_review.png against
today's art. Each render is averaged down to 64 x 96, which is what keeps the soft shading; its
edge becomes hard (alpha 0 or 255); then all frames together are cut to one shared palette, so a
colour never flickers between frames. No dithering: it crawls on anything that moves.
--outline writes a second set (frames_outlined/, <asset>_outlined_sheet.png ...) with the Artificer's
near-black plum line: 1 draws it just outside the figure, 2 also darkens the figure's own edge.
--scale 2 packs the same renders at twice the art's size (128 px to a cell), into names ending _2x;
the outline is as many pixels thicker, so it looks the same width.
Exits 1 when a frame has the wrong size or foot row, or too many colours.
"""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
from PIL import Image, ImageDraw  # noqa: E402

import art_metrics as am  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
ART = os.path.join(REPO, "godot", "art")

INK = am.hex_to_rgb("#1c1422")     # outline.py's plum, on today's Artificer
KEEP = {"artificer": ["#dcc4ac"]}   # tones too rare to win a place in the palette: the white of the eye
HUE = 2.0           # how much more a difference in hue counts than one in lightness


def golem_name(asset, state, facing):
    return f"chassis_{asset}" + ("" if (state, facing) == ("base", "south") else f"_{state}_{facing}")


def artificer_name(asset, state, facing):
    kind, _, n = state.partition("_")
    return f"{asset}_{kind}_{facing}" + (f"_{n}" if n else "")


# Per kind of asset: canvas, facings, states, and the name its frame has in godot/art/ today.
GOLEM = ((64, 96), ("south", "east", "north", "west"), ("base", "idle_1", "work_0", "work_1", "work_2", "stall", "carry"), golem_name)
KINDS = {"artificer": ((64, 93), ("down", "right", "up", "left"),
                       ("stand", "walk_0", "walk_1", "walk_2", "walk_3", "crank_0", "crank_1", "crank_2", "crank_3"), artificer_name)}
SIZE, FACINGS, STATES, NAME = GOLEM


def thing_kind(asset):
    """A building, prop or good: one facing, today's canvas, and the states it was rendered in."""
    raw = os.path.join(REPO, "public", "images", "blender", asset, "raw")
    states = sorted((f[:-len("_south.png")] for f in os.listdir(raw) if f.endswith("_south.png")), key=lambda s: (s != "base", s))
    return am.load(os.path.join(ART, asset + ".png")).size, ("south",), tuple(states), lambda a, s, f: a + ("" if s == "base" else "_" + s)


def shrink(path):
    """Averages the render down, weighting by alpha so the empty background never bleeds in."""
    small = Image.open(path).convert("RGBA").convert("RGBa").resize(SIZE, Image.BOX).convert("RGBA")
    px = small.load()
    for y in range(SIZE[1]):
        for x in range(SIZE[0]):
            r, g, b, a = px[x, y]
            px[x, y] = (r, g, b, 255) if a >= 128 else (0, 0, 0, 0)
    return small


def share_palette(frames, colours, keep=()):
    """One palette for every frame, from their opaque pixels alone."""
    pixels = [c[:3] for f in frames.values() for _, _, c in am.opaque_pixels(f)]
    # The small lit parts, the eye and the fire, are what the player reads: they count double.
    pixels += [c for c in pixels if max(c) - min(c) > 110]
    # A glint is a handful of pixels, so it gets a tone of its own or the palette swallows it.
    glints = [c for c in pixels if min(c) > 185]
    strip = Image.new("RGB", (len(pixels), 1))
    strip.putdata(pixels)
    start = strip.quantize(colours - bool(glints) - len(keep), method=Image.MEDIANCUT, kmeans=4).convert("RGB")

    # Then settled in OKLab with hue counting for more than lightness, so a plum highlight goes to
    # another plum, never to the olive of the same brightness.
    def hued(rgb):
        lab = am.oklab(rgb)
        return lab[0], lab[1] * HUE, lab[2] * HUE

    bins = {}
    for c in pixels:
        t = bins.setdefault((c[0] >> 2, c[1] >> 2, c[2] >> 2), [0, 0, 0, 0])
        for i in range(3):
            t[i] += c[i]
        t[3] += 1
    bins = [(tuple(v / t[3] for v in t[:3]), t[3]) for t in bins.values()]
    places = [hued(c) for c, _ in bins]
    tones = sorted(set(start.getdata()))
    if glints:
        tones.append(max(glints, key=min))
    keep = [am.hex_to_rgb(c) for c in keep]
    for _ in range(8):
        marks = [hued(t) for t in tones]
        sums = [[0, 0, 0, 0] for _ in tones]
        for (c, n), place in zip(bins, places):
            t = sums[min(range(len(marks)), key=lambda i: am.lab_distance(marks[i], place))]
            for i in range(3):
                t[i] += c[i] * n
            t[3] += n
        tones = [tuple(round(v / t[3]) for v in t[:3]) if t[3] else old for t, old in zip(sums, tones)]
    tones += keep
    marks, known, out = [hued(t) for t in tones], {}, {}
    for key, frame in frames.items():
        flat = frame.copy()
        px = flat.load()
        for x, y, c in am.opaque_pixels(frame):
            rgb = c[:3]
            if rgb not in known:
                place = hued(rgb)
                known[rgb] = tones[min(range(len(marks)), key=lambda i: am.lab_distance(marks[i], place))]
            px[x, y] = known[rgb] + (255,)
        out[key] = flat
    return out


def ink(frame, width, sole=1):
    """The outline: outside the figure, so it costs the face nothing, except under the feet, which
    keep their row and are darkened instead."""
    out = frame.copy()
    px, old = out.load(), frame.load()
    w, h = frame.size
    floor = max(y for y in range(h) if any(old[x, y][3] for x in range(w))) + 1
    solid = lambda x, y: 0 <= x < w and 0 <= y < h and old[x, y][3] > 0
    for y in range(h):
        for x in range(w):
            around = [solid(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            if not solid(x, y):
                edge = any(around) and (y < floor or not sole)
            else:
                edge = y >= floor - sole or (width > 1 and not all(around))
            if edge:
                px[x, y] = tuple(INK) + (255,)
    return out


def today_frame(asset, state, facing):
    image = am.load(os.path.join(ART, NAME(asset, state, facing) + ".png"))
    grow = SIZE[0] // image.width
    return image.resize((image.width * grow, image.height * grow), Image.NEAREST) if grow > 1 else image


def main(argv):
    global SIZE, FACINGS, STATES, NAME
    if argv:
        thing = argv[0] not in KINDS and os.path.exists(os.path.join(ART, argv[0] + ".png"))
        SIZE, FACINGS, STATES, NAME = thing_kind(argv[0]) if thing else KINDS.get(argv[0], GOLEM)
        floor = am.load(os.path.join(ART, argv[0] + ".png")).getchannel("A").point(lambda v: 255 * (v == 255)).getbbox()[3] if thing else SIZE[1]
    p = argparse.ArgumentParser()
    p.add_argument("asset")
    p.add_argument("--colours", type=int, default=48)
    p.add_argument("--states", default=",".join(STATES))
    p.add_argument("--scale", type=int, default=1, choices=(1, 2, 3))
    p.add_argument("--outline", type=int, default=0, choices=(0, 1, 2))
    a = p.parse_args(argv)
    kind = ("_outlined" if a.outline else "") + (f"_{a.scale}x" if a.scale > 1 else "")
    SIZE = SIZE[0] * a.scale, SIZE[1] * a.scale
    states = a.states.split(",")
    out = os.path.join(REPO, "public", "images", "blender", a.asset)
    turns = a.asset.startswith(("belt_", "steam_pipe", "wall_side", "floor_edge", "street_edge"))
    os.makedirs(os.path.join(out, "frames" + kind), exist_ok=True)
    frames = share_palette({(s, f): shrink(os.path.join(out, "raw", f"{s}_{f}.png")) for f in FACINGS for s in states}, a.colours - bool(a.outline), KEEP.get(a.asset, ()))
    if a.outline and not all(f.getchannel("A").getextrema()[0] for f in frames.values()):       # a full tile has no outside
        for _ in range(a.scale):
            frames = {key: ink(frame, a.outline, 0 if turns else a.scale) for key, frame in frames.items()}

    w, h = SIZE
    sheet = Image.new("RGBA", (w * len(states), h * len(FACINGS)))
    entries, faults, used = [], [], set()
    figures = {key: frame.copy() for key, frame in frames.items()}
    if thing:                       # a shadow drawn into today's sprite stays: its half-clear pixels
        for (s, f), frame in frames.items():
            under = Image.open(os.path.join(ART, NAME(a.asset, s, f) + ".png")).convert("RGBA")
            under.putalpha(under.getchannel("A").point(lambda v: v if v < 255 else 0))
            under = under.resize(frame.size, Image.NEAREST)
            shade = under.getchannel("A").getbbox()
            if shade and frame.getchannel("A").getbbox():
                under.putalpha(Image.composite(Image.new("L", frame.size), under.getchannel("A"), frame.getchannel("A")))
                frame.paste(under, (0, 0), under.getchannel("A").point(lambda v: 255 if v else 0))
    for (s, f), frame in frames.items():
        frame.save(os.path.join(out, "frames" + kind, f"{s}_{f}.png"))
        x, y = states.index(s) * w, FACINGS.index(f) * h
        sheet.paste(frame, (x, y))
        entries.append({"name": f"{s}_{f}", "state": s, "facing": f, "rect": [x, y, w, h]})
        frame = figures[(s, f)]
        mask = am.xy_mask(frame)
        used |= {c[:3] for _, _, c in am.opaque_pixels(frame)}
        foot, sides = am.lowest_opaque_row(frame), [v for v, _ in mask]
        note = []
        whole = frame.getchannel("A").getextrema()[0] == 255 or turns       # a tile has no feet or top, and no lit side if the game turns it
        if foot != floor * a.scale - 1 and not whole:
            note.append(f"foot row {foot}")
        if min(v for _, v in mask) == 0 and not whole and not (thing and a.outline):       # a thing's outline uses the edge row
            note.append("touches the top")
        light = am.edge_light_score(frame, {tuple(INK)} if a.outline else None)
        if light <= 0 and not whole:
            note.append(f"light {light:+.3f}")
        if note:
            faults.append(f"{s}_{f}: " + ", ".join(note))
        print(f"{s:7} {f:6} columns {min(sides)}-{max(sides)} top {min(v for _, v in mask)} foot {foot} light {light:+.3f} "
              f"pieces {am.connected_pieces(mask)} IoU {am.iou(mask, am.xy_mask(today_frame(a.asset, s, f))):.2f}")
    if len(used) > a.colours:
        faults.append(f"{len(used)} colours")
    sheet.save(os.path.join(out, a.asset + kind + "_sheet.png"))
    with open(os.path.join(out, a.asset + kind + "_sheet.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"image": a.asset + kind + "_sheet.png", "frameSize": [w, h], "pivot": {"normalizedFromBottomLeft": [.5, 0], "pixelFromTopLeft": [w // 2, h]},
                   "colours": len(used), "frames": entries}, f, indent=2)
        f.write("\n")

    if a.scale > 1 or thing:        # the review page is laid out for the art's own size
        print(f"{len(frames)} frames, {len(used)} colours: " + ("CHECK " + "; ".join(faults) if faults else "PASS"))
        return 1 if faults else 0

    # The review: every frame at 2x, new over today's; then both on the floor at the game's zooms.
    page = Image.new("RGB", (max(980, 40 + len(states) * 136), 4 * 2 * 206 + 350), (110, 105, 100))
    draw = ImageDraw.Draw(page)
    y = 10
    for f in FACINGS:
        for label, get in (("3D", lambda s: frames[(s, f)]), ("today", lambda s: today_frame(a.asset, s, f))):
            for i, s in enumerate(states):
                big = get(s).resize((w * 2, h * 2), Image.NEAREST)
                page.paste(big, (20 + i * 136, y), big)
                draw.text((22 + i * 136, y), f"{label} {s} {f}", fill="white")
            y += 206
    room = Image.new("RGBA", (64 * 7, 160))
    for i in range(21):
        room.paste(am.load(os.path.join(ART, "floor_tile.png")), (i % 7 * 64, i // 7 * 64))
    shadow = am.load(os.path.join(ART, "ground_shadow.png"))
    rest, last, front, side = states[0], states[min(2, len(states) - 1)], FACINGS[0], FACINGS[1]
    presser = os.path.join(REPO, "public", "images", "blender", "brass_presser", "frames", "base_south.png")
    other = presser if a.asset != "brass_presser" and os.path.exists(presser) else os.path.join(ART, "chassis_aether_hauler.png")
    cast = [frames[(rest, front)], today_frame(a.asset, rest, front), frames[(rest, side)], today_frame(a.asset, rest, side),
            frames[(last, side)], am.load(other), am.load(os.path.join(ART, "stall_coal.png")).crop((16, 0, 80, 118))]
    for i, image in enumerate(cast):
        room.alpha_composite(shadow, (i * 64 + 8, 134))
        room.alpha_composite(image, (i * 64, 152 - image.height))
    big = room.resize((room.width * 3 // 2, 240), Image.NEAREST)
    page.paste(big, (20, y + 10))
    draw.text((20, y + 256), "on the floor, 1.5x: 3D, today, 3D, today, 3D, a golem, a cart", fill="white")
    small = room.resize((round(room.width * .5625), 90), Image.NEAREST)
    page.paste(small, (706, y + 10))
    draw.text((706, y + 104), "default zoom", fill="white")
    page.save(os.path.join(out, a.asset + kind + "_review.png"))
    print(f"{len(frames)} frames, {len(used)} colours: " + ("CHECK " + "; ".join(faults) if faults else "PASS"))
    return 1 if faults else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
