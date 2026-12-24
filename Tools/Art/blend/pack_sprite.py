"""Turns a Blender asset's 8x renders into game-sized sprites, a sheet, its JSON and a contact sheet.

    python Tools/Art/blend/pack_sprite.py prop_barrel --foot 1 --shadow 2,37 --frames south

Reads and writes public/images/blender/<asset>/ only (raw/<frame>.png in, made by build_<asset>.py).
Every frame is already on the sprite's canvas with its pivot placed by the camera, so nothing is
trimmed: trimming would move the feet. Compares the first frame with today's godot/art/<asset>.png,
and exits 1 on an off-palette colour, a wrong size or foot row, or light from the wrong side.
"""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
from PIL import Image, ImageDraw  # noqa: E402

import art_metrics as am  # noqa: E402
import palette_snap  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
ART = os.path.join(REPO, "godot", "art")
SHADOW = (24, 15, 10, 140)      # the props' own contact row
OUTLINE = am.hex_to_rgb("#3c2620")


def finish(path, factor, foot, shadow):
    """8x to 1x by k-centroid, a one-pixel outline inside the silhouette, then the contact row."""
    image = palette_snap.reduce(am.load(path), factor)
    image = image[0] if isinstance(image, tuple) else image
    px = image.load()
    body = am.xy_mask(image)
    for x, y in body:
        if any(n not in body for n in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1))):
            px[x, y] = tuple(OUTLINE) + (255,)
    if foot and shadow:
        for x in range(shadow[0], shadow[1] + 1):
            px[x, image.height - foot] = SHADOW
    return image


def solid(image):
    return {(x, y) for x, y, c in am.opaque_pixels(image) if c[3] == 255}


def main(argv):
    p = argparse.ArgumentParser()
    p.add_argument("asset")
    p.add_argument("--frames", default="south")
    p.add_argument("--previews", default="turn_45,turn_90,turn_180,high")
    p.add_argument("--foot", type=int, default=0, help="rows under the contact line")
    p.add_argument("--shadow", default="", help="first,last column of the contact row")
    p.add_argument("--reduce", type=int, default=8)
    a = p.parse_args(argv)
    out = os.path.join(REPO, "public", "images", "blender", a.asset)
    shadow = tuple(int(v) for v in a.shadow.split(",")) if a.shadow else None
    names = a.frames.split(",")
    frames = [finish(os.path.join(out, "raw", n + ".png"), a.reduce, a.foot, shadow) for n in names]
    w, h = frames[0].size
    today = am.load(os.path.join(ART, a.asset + ".png"))

    sheet = Image.new("RGBA", (w * len(frames), h))
    for i, frame in enumerate(frames):
        sheet.paste(frame, (i * w, 0))
        frame.save(os.path.join(out, a.asset + ("" if len(frames) == 1 else "_" + names[i]) + ".png"))
    sheet.save(os.path.join(out, a.asset + "_sheet.png"))
    data = {"image": a.asset + "_sheet.png", "frameSize": [w, h],
            "pivot": {"normalizedFromBottomLeft": [.5, a.foot / h], "pixelFromTopLeft": [w / 2, h - a.foot]},
            "frames": [{"name": n, "rect": [i * w, 0, w, h]} for i, n in enumerate(names)]}
    with open(os.path.join(out, a.asset + "_sheet.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=2)
        f.write("\n")

    with open(os.path.join(HERE, "..", "palette.json"), encoding="utf-8") as f:
        allowed = {tuple(am.hex_to_rgb(c)) for ramp in json.load(f)["ramps"].values() for c in ramp["colours"]}
    faults = []
    for n, frame in zip(names, frames):
        colours = {c[:3] for _, _, c in am.opaque_pixels(frame) if c[3] == 255}
        light = am.edge_light_score(frame, {tuple(OUTLINE)})
        checks = {"size": frame.size == today.size, "foot row": am.lowest_opaque_row(frame) == am.lowest_opaque_row(today),
                  "palette": colours <= allowed, "at most 48 colours": len(colours) <= 48, "lit from the left": light > 0}
        faults += [f"{n}: {k}" for k, good in checks.items() if not good]
        print(f"{n}: {frame.size}, {len(colours)} colours, light {light:+.3f}, "
              f"IoU with today's {am.iou(solid(today), solid(frame)):.3f}, "
              + ", ".join(k + (" ok" if good else " FAIL") for k, good in checks.items()))

    page = Image.new("RGB", (1420, 830), (110, 105, 100))
    draw = ImageDraw.Draw(page)

    def show(image, x, y, scale, label):
        big = image.resize((round(image.width * scale), round(image.height * scale)), Image.NEAREST)
        page.paste(big, (x, y), big)
        draw.text((x, y + big.height + 6), label, fill="white")

    show(today, 30, 20, 8, "today, 8x")
    show(frames[0], 380, 20, 8, "Blender, 8x")
    for i, n in enumerate(x for x in a.previews.split(",") if x):
        show(finish(os.path.join(out, "raw", n + ".png"), a.reduce, 0, None), 740 + (i % 2) * 250, 20 + (i // 2) * 250, 4, n)
    room = Image.new("RGBA", (64 * 6, 128))
    for i in range(12):
        room.paste(am.load(os.path.join(ART, "floor_tile.png")), (i % 6 * 64, i // 6 * 64))
    crate = am.load(os.path.join(ART, "prop_crate.png"))
    golem = am.load(os.path.join(ART, "chassis_brass_presser.png"))
    for i, image in enumerate((today, frames[0], crate, frames[0], golem, today)):
        room.alpha_composite(am.load(os.path.join(ART, "ground_shadow.png")), (i * 64 + 8, 102))
        room.alpha_composite(image, (i * 64 + (64 - image.width) // 2, 120 - image.height))
    show(room, 30, 530, 2, "on the floor, 2x: today, Blender, crate, Blender, golem, today")
    show(room, 840, 530, .5625, "default zoom")
    show(room, 840, 650, .375, "widest zoom")
    page.save(os.path.join(out, a.asset + "_contact_sheet.png"))
    print("FAIL " + "; ".join(faults) if faults else "PASS")
    return 1 if faults else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
