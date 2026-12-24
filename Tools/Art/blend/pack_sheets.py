"""The city's renders back onto sheets the game's tables can read.

    python Tools/Art/blend/pack_sheets.py city_places [--scale 2] [--outline] [--colours 128]

Pastes public/images/blender/<sheet>/raw/<region>.png where today's sheet has that region, averaged
down and with hard edges, all in one palette; draws the second, lit-glass-only copy from the same
rectangles the generators use (and workshop_roof_glow from today's); --outline rims only what
stands free. Checks size, colours, how well each region covers today's, that the lit glass is
bright, and that whatever is laid side by side joins. Exits 1 when a check fails.
"""
import argparse
import os
import random
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
from PIL import Image, ImageChops, ImageStat  # noqa: E402

import pack_prerendered as P  # noqa: E402

MODULES = {"city_places": "build_city_places", "city_civic": "build_city_civic", "city_pieces": "build_city_pieces", "workshop_roof": "build_workshop_roof"}
FREE = {"tram", "buffer", "stop", "chimney_brick", "chimney_stone", "timber", "heap", "barge", "stack"}
KEEP = {"city_civic": ["#4c6c67", "#82b3a8"]}                            # the great lens: too few pixels to win a tone
SIDEWAYS = re.compile(r"roof_\d|wall_\d|fence$|bank$|rail$|bay_\d|front")
DOWN = re.compile(r"fence_side|bank_side|spur")                             # not the roof caps: CityLayer draws each once, never repeated
# Where today's picture is a flat box and the model is the thing's own shape.
LOOSE = {"heap": .80, "stop": .75, "tram": .85, "buffer": .75, "barge": .85, "fence": .85, "fence_side": .8, "bank_side": .75, "chimney_brick": .8, "chimney_stone": .8,
         "shop_0": .88, "shop_1": .88, "shop_2": .88, "rail": .85, "spur": .85, "timber": .85}


def regions(sheet):
    """Name -> x, y, width, height, from the module's table; it needs Blender, so it is read, not run."""
    if sheet == "city_pieces":
        out = {}
        for n in range(6):
            out[f"roof_{n}"], out[f"caps_{n}"] = (n * 144, 0, 128, 136), (n * 144 + 128, 0, 16, 136)
        for n in range(4):
            out[f"wall_{n}"] = (n * 192, 144, 192, 272)
        text = open(os.path.join(HERE, MODULES[sheet] + ".py"), encoding="utf8").read()
        for m in re.findall(r'"(\w+)": small\((\d+), (\d+), (\d+), (\d+),', text):
            x, y, w, h = map(int, m[1:])
            out[m[0]] = (x, 424 + y, w, h)
        return out
    if sheet == "workshop_roof":
        return {**{f"bay_{n}": (n * 128, 0, 128, 192) for n in range(4)}, "front": (0, 192, 128, 190), "front_gear": (128, 192, 128, 190), "stack": (512, 0, 148, 280)}
    import generate_city_places as g
    return dict(g.PLACES if sheet == "city_places" else g.CIVIC)


def glows(sheet):
    """Region -> the lit rectangles, ends included, that the generator notes as it draws."""
    if sheet not in ("city_places", "city_civic"):
        return {}, 0
    import generate_city_places as g
    table, draw, down = (g.PLACES, g.DRAW, g.COPY_H) if sheet == "city_places" else (g.CIVIC, g.CIVIC_DRAW, g.CIVIC_COPY)
    out = {}
    for name, (_, _, w, h) in table.items():
        pen = g.Pen(w, h)
        draw[name](pen)
        out[name] = list(pen.glows)
    return out, down


def shrink(path, size):
    small = Image.open(path).convert("RGBA").convert("RGBa").resize(size, Image.BOX).convert("RGBA")
    hard = small.getchannel("A").point(lambda a: 255 * (a >= 128))
    return Image.composite(small.convert("RGB").convert("RGBA"), Image.new("RGBA", size, (0, 0, 0, 0)), hard)


def flatten(image, colours, keep=()):
    """The sheet in so many colours: settled on a sample by the sprites' own packer, then looked up."""
    solid = [c[:3] for c in image.get_flattened_data() if c[3]]
    some = random.Random(1).sample(solid, min(len(solid), 90000))
    strip = Image.new("RGBA", (len(some), 1))
    strip.putdata([c + (255,) for c in some])
    tones = sorted({c[:3] for c in P.share_palette({0: strip}, colours, keep)[0].get_flattened_data()} | {P.am.hex_to_rgb(c) for c in keep})
    hued = lambda c: (lambda lab: (lab[0], lab[1] * P.HUE, lab[2] * P.HUE))(P.am.oklab(c))
    marks, known, out = [hued(t) for t in tones], {}, []
    for c in image.get_flattened_data():
        if not c[3]:
            out.append((0, 0, 0, 0))
            continue
        key = (c[0] >> 1, c[1] >> 1, c[2] >> 1)
        if key not in known:
            here = hued(c[:3])
            known[key] = tones[min(range(len(marks)), key=lambda i: P.am.lab_distance(marks[i], here))] + (255,)
        out.append(known[key])
    flat = Image.new("RGBA", image.size)
    flat.putdata(out)
    return flat


def seam(tile, sideways):
    """How much more two edges that meet differ than two neighbouring lines inside: 1 is no seam."""
    def differ(a, b):
        return sum(ImageStat.Stat(ImageChops.difference(a.convert("RGB"), b.convert("RGB"))).mean) + .5
    w, h = tile.size
    line = (lambda i: tile.crop((i, 0, i + 1, h))) if sideways else (lambda i: tile.crop((0, i, w, i + 1)))
    n = w if sideways else h
    inside = sorted(differ(line(i), line(i + 1)) for i in range(n - 1))
    return differ(line(n - 1), line(0)) / inside[int(len(inside) * .98)]


def main():
    p = argparse.ArgumentParser()
    p.add_argument("sheet", choices=MODULES)
    p.add_argument("--scale", type=int, default=1)
    p.add_argument("--outline", action="store_true")
    p.add_argument("--colours", type=int)
    a = p.parse_args()
    k, folder = a.scale, os.path.join(P.REPO, "public", "images", "blender", a.sheet)
    colours = a.colours or (128 if k == 1 else 192)
    today = P.am.load(os.path.join(P.ART, a.sheet + ".png")).convert("RGBA")
    table, faults = regions(a.sheet), []
    sheet = Image.new("RGBA", (today.width * k, today.height * k), (0, 0, 0, 0))
    for name, (x, y, w, h) in table.items():
        sheet.paste(shrink(os.path.join(folder, "raw", name + ".png"), (w * k, h * k)), (x * k, y * k))
    sheet = flatten(sheet, colours - a.outline, KEEP.get(a.sheet, ()))
    area = {n: (x * k, y * k, (x + w) * k, (y + h) * k) for n, (x, y, w, h) in table.items()}
    for name, box in area.items():
        piece, (x, y, w, h) = sheet.crop(box), table[name]
        mine, theirs = piece.getchannel("A"), today.crop((x, y, x + w, y + h)).getchannel("A").resize(piece.size, 0)
        both, either = (ImageStat.Stat(f(mine, theirs)).sum[0] for f in (ImageChops.darker, ImageChops.lighter))
        if both / either < LOOSE.get(name, .93):
            faults.append(f"{name} covers {both / either:.2f} of today's shape")
        for match, sideways in ((SIDEWAYS, True), (DOWN, False)):
            if match.match(name) and seam(piece, sideways) > 1.5:
                faults.append(f"{name} shows a seam ({seam(piece, sideways):.2f})")
        if a.outline and name in FREE:
            for _ in range(k):
                piece = P.ink(piece, 1, 1)
            sheet.paste(piece, box[:2])
    lit, down = glows(a.sheet)
    for name, rects in lit.items():
        for r in rects:
            box = [v * k + o for v, o in zip((r[0], r[1], r[2] + 1, r[3] + 1), area[name][:2] * 2)]
            pane = sheet.crop(box)
            old = today.crop((table[name][0] + r[0], table[name][1] + r[1], table[name][0] + r[2] + 1, table[name][1] + r[3] + 1))
            bright = [ImageStat.Stat(i.convert("L")).mean[0] for i in (pane, old)]
            if bright[0] < bright[1] * .72:
                faults.append(f"{name} glass at {r} is {bright[0]:.0f}, today's {bright[1]:.0f}")
            sheet.paste(pane, (box[0], box[1] + down * k))
    tag = ("_outlined" if a.outline else "") + (f"_{k}x" if k > 1 else "")
    sheet.save(os.path.join(folder, f"{a.sheet}{tag}.png"))
    if a.sheet == "workshop_roof":
        mask = P.am.load(os.path.join(P.ART, "workshop_roof_glow.png")).convert("RGBA").getchannel("A").resize(sheet.size, 0)
        both = ImageChops.darker(mask, sheet.getchannel("A"))
        Image.composite(sheet, Image.new("RGBA", sheet.size, (0, 0, 0, 0)), both).save(os.path.join(folder, f"workshop_roof_glow{tag}.png"))
    used = len({c for c in sheet.get_flattened_data() if c[3]})
    if used > colours:
        faults.append(f"{used} colours")
    print(f"{a.sheet}{tag}: {len(table)} regions, {used} colours, {sum(map(len, lit.values()))} lit panes:", "PASS" if not faults else "FAIL\n  " + "\n  ".join(faults))
    return bool(faults)


if __name__ == "__main__":
    sys.exit(main())
