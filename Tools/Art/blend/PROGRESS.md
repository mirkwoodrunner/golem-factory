# Pre-rendered 3D sprites: what is done

A trial, in the Donkey Kong Country way: each sprite rebuilt as a lit Blender model, rendered large
and reduced. Nothing here is in `godot/art/`, and nothing goes there until the user approves it.
Renders are in `public/images/blender/<name>/`: `frames`, `frames_outlined`, `frames_2x`,
`frames_outlined_2x`, and a sheet with its JSON for each.

Golems share `golem_kit.py` (over `build_brass_presser.py`'s shapes and lights); `pack_prerendered.py`
makes the sprites. Overlays, effects, shadows, glows, the HUD and other UI are left as they are.

| Batch | Sprites | State |
|---|---|---|
| Artificer | 36 frames | done; the user chose eye size B, tilt 4 degrees |
| Brass Presser | 28 | done |
| Clockwork Scavenger | 28 | done |
| Mainspring Overclocker | 28 | done |
| Aether Hauler | 28 | done |
| Zeppelin Freight Loader | 28 | done |
| Generic copper golem | 1 | done (`build_buildings.py`) |
| Buildings | boiler, crank bench (+4 turns), construction station, depot, post, mast, recycler, slag heap, foundry | done (`build_buildings.py`) |
| Props and walls | barrel, crate, hearth, shelf, tool rack, workbench, wall, lamp wall, corner post | done (`build_props.py`) |
| Market carts | 5 carts, cart spot, lanterns | done (`build_carts.py`) |
| Goods | 24 items | done (`build_goods.py`) |
| Belts and pipes | belt, two corners, splitter, 6 pipes cold and hot | done (`build_tiles.py`), on the shaders' geometry |
| City | clock tower (6), civic site, city office, docks gate, 13 dressing pieces | done (`build_city.py`); clock dial and stage tops are on today's rows |
| Ground and side walls | 6 floor tiles, 2 cobbles, water, yard, 2 edges, 2 side walls | done (`build_ground.py`) |
| City sheets | `city_places`, `city_civic`, `city_pieces`, `workshop_roof` (53 pictures on four atlases) | done (`build_city_places.py`, `build_city_civic.py`, `build_city_pieces.py`, `build_workshop_roof.py`) |

Left as they are: `dressing_plot`, the ghosts, rings, arrows, shadows, glows, `fx_*`, the HUD and other UI.
The two glow pictures (`city_office_glow`, `clock_tower_glow`) are read off their sprites and would be made again on install.

`pack_prerendered.py` still marks the light of a few plain single-size sprites as weak (scrap, shelf,
timber bench, lavender); their outlined and double-size versions pass, except plain scrap at double size.
Installed on 2026-12-24 with `install.py` (outlined, double size); `check_art.py` holds them to its `PRERENDERED_*` limits.

## The city sheets

- Each picture is modelled straight on by `sheet_kit.py`'s `Pic`, in the sheet's own pixels, and saved as
  `sheet_<region>.blend`. The regions are the ones `CityArt.cs` and `WorkshopRoofLayer.cs` cut out, so a
  window is on the very pixels the game lights. The light is nearly white and lower than the workshop's.
- `python Tools/Art/blend/pack_sheets.py <sheet> [--scale 2] [--outline]` puts them back on a sheet of today's
  size, with the lit-glass copy (from the generators' own rectangles) and `workshop_roof_glow`. It checks
  shape, colours, that lit glass is bright, and that whatever the game repeats joins. The outline goes only
  round what stands free: chimneys, timber, heap, barge, tram, buffer, stop and the stack.
- `city_street_today_vs_3d.png` is a mock street put together by the game's rules, not a capture of the game.

## Fire

`thing_kit.fire` is the one fire, used by the hearth, the boiler, the foundry and the tower's braziers:
curling flames in three depths, pale at the heart and red at the tips, that light what is round them.
