Folder rules for the scenarios. The root `CLAUDE.md` has the project overview, commands and settled rules.
Paths here are relative to `godot/` unless they say otherwise.

# Scenarios

Current scenarios, one line each. **What each checks in full is in `docs/scenarios.md`**: read the
scenario's entry there, and its source, before changing it, and update the entry when its checks change.

**A step that throws fails its scenario** (`ScenarioRunner._Process`, 2026-11-26). Before, the
exception was logged and the run went on to PASS with that step's checks unmade. Don't catch
broadly inside a step to get past one: return a failure string instead.

| Scenario | Checks | Design doc |
|---|---|---|
| `world` | the shell, the sconces, the street's carts, walking the street |  |
| `build` | every placeable through the real build menu, drag runs, demolition refunds |  |
| `interact` | [E], hold-[E] and [G] at the cart, the bench and the station |  |
| `golems` | every chassis and every `AppendageActionType` on real steam |  |
| `golem-character` | each chassis's habit while it waits, the stuck and the dark dead still and silent, the greetings on a real walk and after a first program, the record on the card, the Workbench and the Overview, naming one by typing and by the die, no two golems in step after a load, Reduced motion | `golem-character-design.md` |
| `photo` | photo mode: what it hides, the view, the zoom, the picture's hour, the badges, a picture without its marks, by key, mouse and pad; milestones: passing, their notes, their pictures waiting for their places, a save and load; the wall: its frames, the prompt, a picture large by key and pad, hanging a photo, taking one down for another | `photo-milestones-design.md` §1 to §3 |
| `golem-motion` | each chassis' work motion and frames, side by side |  |
| `workbench` | programming end to end by real drags, the next-drag hint, the read head |  |
| `management` | the HUD and the Management tabs, claims, pack upgrade, Extend, the Ledger |  |
| `save` | save, wreck, load, and two more rounds change nothing |  |
| `tutorial` | the guide's panel, its arrow, F1, Skip, clear of the Workbench |  |
| `playtest-kit` | F9 once per chapter from a fresh game, all ten |  |
| `inventory` | the Pack and Crate screens with real keys and clicks |  |
| `moods` | grey, red and blue on `StreetFixture`'s street, badges, collecting progress, the alerts strip |  |
| `hover` | the pointer's hover card, tiles and arrows, the feeder line |  |
| `hud` | the HUD in every state: nothing over another, nothing cut off, its fonts at their sizes | `hud-design.md` §6 |
| `font-glyphs` | the fonts cover printable Latin-1 plus → ≥ █ ░ |  |
| `perf` | the endgame profile: its frame budget, and the garbage a frame makes | `performance-report-template.md` §4 |
| `art` | the art against `Tools/Art/art_manifest.json` | `art-pipeline-design.md` §7.1 |
| `audio` | every sound slot loads and is requested at its trigger, counted, never heard; a piece plays, its layers' volumes reach the mix, a rest, then stage 1's piece | `audio-design.md` §7, `music-design.md` |
| `feel` | zoom steps, dust and pops, the card's landing, the alert strip's camera glide | `game-feel-design.md` §6 |
| `settings` | the Settings tab with real keys, clicks and the wheel | `menus-design.md` §4 |
| `accessibility` | Reduced motion and colour-blind marks on the `moods` street | `menus-design.md` §5 |
| `title` | the title screen, across a reload | `menus-design.md` §6 |
| `updates` | the title's update plate and Settings' Updates section against releases in a folder: offered, stopped, installed, going back, by key, mouse and pad (the plate a stop on the menu), refusals; in an export, updating itself | `updates-design.md` §3 |
| `slots` | save slots and the autosave, across reloads | `menus-design.md` §7 |
| `overview` | the factory overview: map, production graph, alerts history | `menus-design.md` §8 |
| `creative` | Creative Mode, across reloads | `menus-design.md` §9 |
| `supply` | supply carts on the street | `supply-design.md` |
| `contracts` | city contracts | `contracts-design.md` §9 |
| `endless` | endless play after the tower | `endless-design.md` |
| `dressing` | dressing the city with vouchers, and for free in Creative by pad | `city-dressing-design.md` |
| `docks` | the Docks region | `region-design.md` |
| `city` | the city past the walls: no unpainted pixel, darker than the street, out of the game's way; windows lit by contracts and the tower | `city-backdrop-design.md` §6 |
| `city-extras` | the civic works' lots in each look, the tram's rails and round, the barge, by the factory's clock, paused and with Reduced motion, across a save | `city-backdrop-design.md` §4 |
| `roof` | the workshop's roof from the street and the dimmed city from inside: walked out and in, what shows under the roof, what takes it off | `city-backdrop-design.md` §2a |
| `day-night` | the hour's light indoors and out, the clock's hands, the street's lamps and the carts' lanterns at dusk and dawn, the tower's clock and its strike, the setting that keeps it day, a save at its own hour | `day-night-design.md` |
| `finale` | what finishing the Clock Tower plays: waiting for a screen, the sweep to 8 PM, eight strokes and the city's windows, a lantern for each golem and its own music, then the tower's piece, the held skip, a save in the middle, the card, watching it again | `finale-design.md` |
| `golem-sales` | golem orders at the City Office, sold by hand | `golem-sales-design.md` |
| `gamepad` | every verb by pad, joypad events only | `steam-deck-design.md` D4 |
| `guide-ahead` | the guide's program step over the Workbench ahead of the guide | `guide-chapters-design.md` §9 |
| `gamepad-ui` | the screens by pad, joypad events only | `steam-deck-design.md` D6 |
| `layouts` | picking, undo, copying and stamping a line, its outlines, and keeping layouts, by key, mouse and pad | `layouts-design.md` |
| `crossings` | a steam pipe under a belt, by key, mouse and pad | `crossings-design.md` |
| `tick-visuals` | the shaders on the factory's clock and the tile batches |  |

- `perf` also takes `--perf-golems=N` (a load of N golems in the endgame's proportions) and
  `--perf-load=endless` (160), for measuring the golem cap (`docs/performance-report-endless.md`),
  `--perf-gc` (a line for each garbage collection, its pause and the engine objects it finalized),
  `--perf-phase=layout` (one phase alone), and `--perf-dressed` (every plot in the city dressed, the city's view dressed and bare, and the finale's far view).

**A scenario that reloads the scene** implements `IReloadingScenario` (or derives from
`StepScenario`, which does): the runner of the new scene hands it back (`Resumed`), and it finds
its nodes again. Count a reload from before the
click or key that causes it; the reload can land between two steps.

**Screen captures:** a windowed run with `--capture-dir=<dir>` writes `screen-*.png`, one per
screen (`world` the room, `management` the HUD and every tab, `build` the menu, `tutorial` the
guide panel, `interact` the construction panel, `inventory` the Pack and
Crate screens), beside the `critique-*` shots. They are deterministic under `--fixed-fps 60`,
so an art change that shouldn't move a screen is checked by comparing them pixel for pixel
(`docs/art-pipeline-design.md` §3.1).

**Scenario input:** `Input.ParseInputEvent` **without** `FlushBufferedEvents` for key presses,
and a tap must hold the key down across at least one frame. A press and release in the same
frame, or a flush from inside `_Process`, never reads as "just pressed" to a node that has
already run that frame.

**The pointer at another HUD scale:** an input event's position is in window pixels, and `WarpMouse` takes canvas
pixels and scales them itself. Give it the same scaled point and the real mouse lands short, off 1280 x 720.
`StepScenario.PointAt` and `Click` handle both: give them a control for a button and a point for a tile. A control gets the
event alone, because moving the real mouse takes the hover away when another window lies over the game's. A tile gets both,
because the building cursor reads the real mouse. Try a new windowed check at `--resolution 1152x720` too. A windowed run
starts with the real cursor warped off the game's window (`ScenarioRunner._Ready`): a cursor that a previous run left over
the window kept a control's pointer event from lighting it.

A scenario that clicks a screen's control: see `godot/Scripts/UI/CLAUDE.md` (a control has no
size until the frame after it's built). Scenario runs never write the player's save or
playtest report: see `godot/Core/Tutorial/CLAUDE.md`.
