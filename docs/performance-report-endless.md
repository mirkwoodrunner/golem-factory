# Performance report: the endless load (endless-design.md §4, step 1)

The second run of `docs/performance-report-template.md`, for endless play's golem cap: does the
frame budget hold at **160 golems, 800 belt items and 20 boilers**? Every number is the
`perf` scenario's, windowed (1280×720, vsync off), `--fixed-fps 60`, on 2026-11-07, on the
machine of `performance-report-phase3.md`.

```sh
"$G" --path godot --fixed-fps 60 -- --scenario perf                         # 96 golems
"$G" --path godot --fixed-fps 60 -- --scenario perf --perf-load=endless     # 160 golems
```

**Verdict: after optimising (§4), the budget holds at 112 golems and not at 118. The golem cap
is 112** (the user's call of 2026-11-07: optimise more first, then cap where it holds).

## 1. The load at 160 (`EndgameLoadSpec.Endless`)

The 96-golem layout, unchanged, plus the same chains repeated on every band the whole floor
holds: north of the starter buildings up to the floor's north edge (y 5–24), then two bands
south of them (y −10 to −5). One steam network; a boiler at each golem row's east end, then at
the pipe rows' west ends: 19 in the workshop, 1 on the street. 800 items on the same four loops.

## 2. Found on the way: the 96-golem budget had slipped

Before any change, on this commit and on `798ee75` (before contracts), the starved and hover
phases were over the budget at 96 golems: starved p95 17.6 ms, hover 17.8. Phase 3 measured
13.3 and 14.4. The cost was the stall-facts probe: every golem's mood was classified every
frame, twice (its view and the sound director), and each read re-checked every golem's
placement, so a starved frame grew with the square of the golem count (probe 3.2 ms at 96,
8.7 at 160).

**The change:** a view re-classifies a golem at once when its own state changes (state,
stall, place, facing, carried, program, hold), and otherwise every fourth frame, staggered
(`GolemMoodRules.ReclassifyEveryFrames`, `ShouldReclassify`, `OwnStateSignature`). The sound
director classifies a new stall at once and then on the golem's turn. Only a neighbour's change
(a feeder carried away) can show up to 4 frames (67 ms) late. Every scenario passes, `moods`'
"red at once" (within a second) included.

## 3. Windowed, `--fixed-fps 60`, after the change

| Phase | 96: p95 / max ms | 160: p95 / max ms |
|---|---|---|
| `flowing-1x` | 13.7 / 19.0 | **17.7 / 49.3** |
| `flowing-4x` | 14.4 / 25.6 | **18.6** / 28.6 |
| `starved` | 15.5 / 21.6 | **20.9** / 29.9 |
| `hover` | 15.9 / 26.8 | **22.8** / 30.6 |
| `unlit` | 12.9 / 17.9 | 15.8 / 21.3 |
| `no-draw` | 9.8 / 14.5 | 12.8 / 18.8 |

Budget: p95 ≤ 16.6 ms, max ≤ 33.3 ms. Bold is over.

At 160, flowing: `node.golems` 2.8 ms and `node.buildings` 2.3 ms a frame (p95), render CPU
5.7, Core's tick 0.5. Starved adds the probe (3.0 ms p95, still growing faster than the golem
count) and mood (1.6).

Straight lines through the two loads put each phase's limit at about: flowing-1x 142 golems,
flowing-4x 125, starved 109, hover 102. A cap set from these would be about 100 golems, a
dozen above the campaign's endgame.

## 4. More optimising (the user's call), and the cap

Three more changes, then the loads between:

- **Stall facts:** the probe re-checks its index of who feeds whom when a golem's layout changes
  (`Golems/GolemLayout.Epoch`: moved, turned, carried, removed, a mast bound, a program
  written or a card added or taken off), not on every read; each new frame still rebuilds it
  whole, so a direct field write is caught a frame later at most. Probe at 160: 3.0 → 0.5 ms.
- **Golem nodes** ask once whether the puff picture exists, not every frame per golem.
- **Building nodes** skip the feel update while nothing animates, and a pipe changes its
  picture only when its heat turns. At 160: `node.golems` 2.8 → 2.4 ms, `node.buildings`
  2.4 → 1.9.

Windowed, `--fixed-fps 60`, `--perf-golems=N` (five belt items a golem, the boilers the layout
lays). p95 ms; bold is over 16.6.

| Golems | flowing-1x | flowing-4x | starved | hover | unlit | max over 33.3? |
|---|---|---|---|---|---|---|
| 96 | 12.8 | 13.6 | 13.6 | 14.5 | 11.8 | no (29.3) |
| 112 | 13.3 | 14.7 | 14.7 | 15.9 | 13.3 | no (26.8) |
| 118 | 13.6 | 15.1 | 14.8 | **16.7** | 13.3 | no (27.1) |
| 128 | 14.0 | **19.6** | 15.8 | **16.9** | 14.0 | yes (41.1) |
| 144 | 14.6 | 15.9 | 15.9 | **17.7** | 13.7 | yes (39.2) |
| 160 | 15.5 | **16.7** | **17.1** | **18.8** | 14.6 | yes (39.8) |

The runs swing by about ±2 ms at p95 between runs (128's flowing-4x 19.6 came with a render CPU
spike of 3 ms; its other run read 15.8). Hover is the phase that sets the cap: the camera on a
waiting golem in the densest rows draws more; the card itself costs 0.2 ms. What remains is
drawing (about 920 draw calls) and the nodes' own work; the next gains are a render pass
(belt cargo and buildings batched), not more rules.

**The cap: 112 golems**, the largest load that passed every phase. The Assembly Bays' campaign
top is 100 slots, the endgame's 96 golems and room to rebuild; endless play adds two tiers, to
112 (endless-design §2).


## 5. With the Docks: off-screen skipping, re-measured (region-design.md §4)

Golem and building nodes outside the view (`Scripts/World/ViewRect`, three cells past the screen's
edge) now skip their per-frame presentation and catch up when they come back; the simulation
never skips. A seventh phase, `flowing-far`, runs at the farthest zoom, where the most of the
factory is on screen and skipping saves least. `--perf-no-skip` turns skipping off to compare.

Windowed, `--fixed-fps 60`, frame p95 in ms (max over 33.3 ms in the last column):

| Golems | flowing-1x | flowing-4x | starved | hover | flowing-far | max over 33.3 |
|---|---|---|---|---|---|---|
| 96 (the `perf` scenario) | 10.7 | 11.6 | 12.8 | 12.5 | 11.9 | no (27.0) |
| 112 | 11.9 | 13.2 | 13.2 | 14.5 | 13.1 | no (26.6) |
| 128 | 12.5 | 14.1 | 13.9 | 14.8 | 13.9 | yes (46.0) |
| 144 | 13.8 | 14.3 | 14.8 | 15.9 | 14.7 | yes (37.2) |

Skipping saves about 1.2 ms at p50 in every phase at 112 (flowing-1x 10.2 against 11.4 with
`--perf-no-skip`), and it moved the p95s of 128 and 144 under budget. **The cap stays at 112**:
128 and 144 each still drop a single frame past 33.3 ms in some runs, and invariant 4 raises the
cap only when every check passes.

**Spikes, found on the way.** Three causes of single frames over 33.3 ms, each fixed:

1. **A blocking full collection** (a 21.9 ms GC pause inside `node.buildings`). The game now runs
   with `GCLatencyMode.SustainedLowLatency` (`WorldNode`), which keeps full collections in the
   background unless memory runs short.
2. **A golem's frames loaded on first draw.** With skipping, a golem first seen mid-run read its
   picture from disk and uploaded it inside a frame. `GolemNode.WarmFrames` loads every chassis's
   28 frames before the first golem is drawn and holds them.
3. **`Visible` set every frame on every cart spot view**, which the Docks' quay added. The
   default `perf` load failed on it (max 43.7 ms; the last commit read 22.3); bisected to that
   one line, now set only on a change.

The `perf` scenario logs any frame over 33.3 ms (at most four a phase) with its process and
render time, the GC collections and pause since the last frame, and any section over 2 ms.

**A fourth cause, found 2026-12-15: engine objects made every frame.** `perf` failed windowed on
unchanged code (`flowing-1x` max 37.5 ms), and the long frame held a collection of 22.7 ms. The heap is
only 6 to 16 MB, so the bytes aren't what makes a collection slow. It's what .NET has to finalize: a
`string` passed where the engine takes a `StringName` makes such an object on every call, and so does
`GetNodesInGroup`. The player's polled keys, the group lookups and "is a screen open?" made most of them.

| At the `perf` load, windowed | Before | After |
|---|---|---|
| Engine objects a frame | 28 to 51 | 4 to 15 |
| Garbage a frame, flowing | 28 KB | 8 KB |
| Garbage a frame, starved | 82 KB | 20 KB |
| Frames between collections, flowing | about 215 | about 700 |
| Frames between collections, starved | about 75 | about 310 |
| A collection's pause, most | 3 to 9 ms | 1 to 4 ms |
| A collection's pause, worst | 23 ms | 12 ms |
| Worst frame of any phase | 38 ms | 25 ms |

The names are made once, as `static readonly StringName`, and the screen check asks Core's
`ScreenCoordinator`. The bytes came from a waiting golem's badge, whose words were composed
every frame, from each crate building its id on every read, and from each golem building its
picture's name.

`perf` now fails when a frame makes more than 40 KB of garbage or 4 engine objects (25 until
2026-12-16, when it began clearing away what building the load leaves behind before it measures). A headless
run judges both, since neither depends on the PC. Each `[perf]` line also says how many cores other
programs used in that phase (Windows only): `flowing-4x` read p95 22.2 ms while they held 3.6
cores, and 13.9 ms at 2.0.

**A fifth cause, found 2026-12-16: nodes made for every effect.** `perf` failed once, at `flowing-4x` (33.8 ms, 21.5 of
it a collection). At 4x the factory starts about nine pops, sparks and puffs a frame and a sound every other frame, and
each had a node of its own that .NET finalized later. Two per-frame calls to `GetNodesInGroup` made the rest. The
effects' sprites (`FxLayer`) and the positional sounds' players (`AudioNode`) are now used again, and
`GolemNode.All` lists the golems.

| `flowing-4x`, windowed | Before | After |
|---|---|---|
| Engine objects finalized in the phase, counted by type | about 16,000 | about 30 |
| A collection's pause | 10.0 ms | 1 to 2 ms |
| Worst frame of a run | 28 to 34 ms (6 runs) | 18 to 24 ms (7 runs) |

One of the seven runs failed, in `starved` (p95 19.1 ms) while other programs held 3.9 cores. `-- --scenario perf --perf-gc`
prints each collection, its pause and how many objects it had to finalize, once the phase has ended: printed as it
happened, the line itself made a frame of 27 ms or more.

**The cap still stays at 112.** One windowed run at 128 after this fix had no frame over 33.3 ms
(the worst was 33.1), but `hover`'s p95 read 17.1 ms. This section's table has 14.8 there. Other
programs held 2.2 cores in the new run and weren't measured in the old one, so only a run on a
quiet PC can say whether the game or the PC was slower.
