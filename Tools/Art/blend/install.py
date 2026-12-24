"""The pre-rendered sprites into the game: the commit step of the 3D route.

    python Tools/Art/blend/install.py --check     # what it would change; writes nothing
    python Tools/Art/blend/install.py             # writes godot/art/, its .import files and the manifest

Takes the outlined set at twice the art's size (frames_outlined_2x and <sheet>_outlined_2x.png), the
one the user approved on 2026-12-24, and writes each picture under the name its sprite already has.
A picture must be exactly twice the size the game draws the sprite at. The two lit-glass pictures
that are read off a sprite are read again. ArtTexture.cs halves these sprites as it loads them.
"""
import glob
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
from PIL import Image  # noqa: E402

import pack_prerendered as P  # noqa: E402
from check_art import foot_row as P_foot  # noqa: E402

RENDERS = os.path.join(P.REPO, "public", "images", "blender")
MANIFEST = os.path.join(P.REPO, "Tools", "Art", "art_manifest.json")
SHEETS = ("city_places", "city_civic", "city_pieces", "workshop_roof")
SCALE = 2
# These stood on a soft contact shadow, or ended in one, before too.
SOFT = """floor_edge_sw prop_barrel prop_crate prop_hearth prop_shelf prop_workbench scrap_recycler slag_heap
    street_edge wall_side_e wall_side_w""".split()
# The edge-light score reads lightness, so a dark material on the lit side reads as shade. One light in
# scene_kit lights every sprite from the upper left; these were looked at, and are lit from there.
DARK_ON_THE_LIT_SIDE = {
    "her dark hair and the back of her apron": """artificer_crank_right_0 artificer_crank_right_1 artificer_crank_right_2
        artificer_crank_right_3 artificer_stand_right artificer_walk_right_0 artificer_walk_right_1 artificer_walk_right_2
        artificer_walk_right_3""",
    "its dark tool arms and cage": """chassis_mainspring_overclocker_base_west chassis_mainspring_overclocker_carry_west
        chassis_mainspring_overclocker_idle_1_west chassis_mainspring_overclocker_stall_west
        chassis_mainspring_overclocker_work_2_west""",
    "a flat front of one timber, or dark pieces to the left": """dressing_bench_timber dressing_planter_lavender prop_shelf
        prop_tool_rack wall_corner_post wall_segment_nw wall_segment_nw_lamp""",
}
LIGHT_NOTES = {name + ".png": "on the lit side: " + why for why, names in DARK_ON_THE_LIT_SIDE.items() for name in names.split()}


def pictures(manifest):
    """Sprite's file name -> the picture that replaces it."""
    out = {}
    for folder in sorted(os.listdir(RENDERS)):
        here = os.path.join(RENDERS, folder)
        if folder in SHEETS:
            out[folder + ".png"] = os.path.join(here, folder + "_outlined_2x.png")
            if folder == "workshop_roof":
                out["workshop_roof_glow.png"] = os.path.join(here, "workshop_roof_glow_outlined_2x.png")
            continue
        for path in glob.glob(os.path.join(here, "frames_outlined_2x", "*.png")):
            state, _, facing = os.path.basename(path)[:-4].rpartition("_")
            names = {name(folder, state, facing) for name in (P.golem_name, P.artificer_name)} | {folder + ("" if state == "base" else "_" + state)}
            known = [n + ".png" for n in names if n + ".png" in manifest]
            if len(known) != 1:
                raise SystemExit(f"{path}: {len(known)} sprites of that name in the manifest")
            out[known[0]] = path
    return out


def office_glow(old, office):
    """The City Office's lit glass, alone: the bright, warm pixels where today's glow has some."""
    image = Image.new("RGBA", office.size, (0, 0, 0, 0))
    src, dst, was = office.load(), image.load(), old.load()
    k = office.width // old.width
    for y in range(office.height):
        for x in range(office.width):
            r, g, b, a = src[x, y]
            if a and was[x // k, y // k][3] and r > 170 and r - b > 55:
                dst[x, y] = src[x, y]
    return image


def main():
    with open(MANIFEST, encoding="utf-8") as f:
        manifest = json.load(f)
    found, check = pictures(manifest), "--check" in sys.argv
    problems, wrote = [], 0
    drawn = lambda e: [v // e.get("scale", 1) for v in e["size"]]
    images = {}
    for rel, path in sorted(found.items()):
        images[rel] = Image.open(path).convert("RGBA")
        if list(images[rel].size) != [v * SCALE for v in drawn(manifest[rel])]:
            problems.append(f"{rel}: {images[rel].size}, twice {drawn(manifest[rel])} wanted")
    glow = "city_office_glow.png"
    if manifest[glow].get("scale", 1) == 1:
        images[glow] = office_glow(Image.open(os.path.join(P.ART, glow)).convert("RGBA"), images["city_office.png"])
    if problems:
        raise SystemExit("\n".join(problems))
    left = sorted(r for r in manifest if not r.startswith("UI/") and r not in images)
    print(f"{len(images)} pre-rendered pictures; drawn at one to one: {', '.join(left)}")
    if check:
        return
    for rel, image in images.items():
        target = os.path.join(P.ART, rel)
        if P.am.load(target).convert("RGBA").tobytes() != image.tobytes():
            image.save(target, optimize=True)
            wrote += 1
        with open(target + ".import", encoding="utf-8", newline="") as f:
            text = f.read()
        with open(target + ".import", "w", encoding="utf-8", newline="") as f:
            f.write(re.sub(r"mipmaps/generate=\w+", "mipmaps/generate=true", text))
        entry = manifest[rel]
        if entry.get("scale", 1) == 1:                       # rows are counted in the picture's own pixels
            if entry.get("footRow") is not None:
                entry["footRow"] = P_foot(entry, image.size)
            if "shadowRows" in entry:
                a, b = entry["shadowRows"]
                entry["shadowRows"] = [a * SCALE, b * SCALE + SCALE - 1]
            if "footSlack" in entry:
                entry["footSlack"] *= SCALE
            for gone in ("mirroredFrom", "extraColours", "lightNote"):  # each facing is its own render, in its own colours
                entry.pop(gone, None)
        entry["size"], entry["scale"], entry["owner"], entry["palette"] = list(image.size), SCALE, "blender", "prerendered"
        if rel[:-4] in SOFT:
            entry["partialAlpha"] = True
        if rel in LIGHT_NOTES:
            entry["lightNote"] = LIGHT_NOTES[rel]
        if rel.startswith(("chassis_", "artificer_")) or "source" in entry:
            entry["source"] = "Tools/Art/blend/"
    with open(MANIFEST, "w", encoding="utf-8", newline="\n") as f:
        json.dump(manifest, f, indent=2)
        f.write("\n")
    print(f"wrote {wrote} pictures")


if __name__ == "__main__":
    main()
