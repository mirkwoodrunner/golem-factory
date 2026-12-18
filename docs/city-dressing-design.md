# Dressing the city

**Status: built 2026-12-15, as decided in §9. The art is placeholders.** The user chose this
direction from three (dress the city, city festivals, golem colours). §1 to §7 were written before the
code, with the invariants first; where the build differs, the section says so.

## The problem

Vouchers have plenty to buy on paper: each cart has ten rungs and there are 25 cart spots, so up to
250 steps, beside the cards, the floor's and the Docks' rows and the pack's rungs. But once the
Clock Tower stands, the cards are mostly claimed and nearly every step left is "this cart, a little
faster". A reward the player can't see isn't much of one, and endless contracts pay in nothing else.

Meanwhile the town square, where the player goes to fill those contracts, is three buildings on bare
cobbles.

## The idea in one paragraph

Once the Clock Tower stands, the City Office sells **plots**: nineteen marked places in the square
and along the street where the city will put a lamp, a bench, a planter, a banner or a centrepiece.
A voucher or more buys a plot, and the player picks what stands on it from two or three pieces, and
can change their mind for nothing. It makes nothing and speeds nothing up. The city the factory
works for gets better to look at, one contract at a time.

## 0. Invariants

A pass that touches this keeps all of these. `Core.Tests/Civic/CityDressingTests` pins them.

1. **Looks only.** A piece makes, holds, speeds up and unlocks nothing. No number in the factory
   reads it.
2. **Never in the factory's way.** A plot's cells stay buildable and walkable. A piece isn't in the
   grid, isn't a target for E, I, hover or the wrecking bar, and steps aside while a building, belt,
   pipe or golem stands on its cells. It comes back when they go.
3. **Vouchers only, and never back into goods.** A plot has no price in goods and refunds nothing
   (`contracts-design.md` §4).
4. **Nothing to regret.** Every piece for a plot is the same price, and changing one for another is
   free.
5. **Finite, and it says so.** The office shows how many plots are dressed of how many. There is no
   penalty, deadline or reminder for an empty one.
6. **No new good, tier or currency** (`endless-design.md` §0.1).
7. **Colours keep their meanings.** No piece uses the alarm's red, or reads as a grey, red or blue
   golem mood at a glance.
8. **Rules in Core, on `SandboxWorld`.** Nodes only draw and forward clicks. A scenario covers it
   with real input.
9. **A save restores every plot exactly.** An older save loads with every plot empty. A plot's and a
   piece's names are what a save keeps, so neither is ever renamed.
10. **The frame budget holds** with every plot dressed, at 112 golems.
11. **Text:** never an id, only the font's glyphs, every price built from the data.

## 1. The plots

| Plot | Where (cells) | How many | Vouchers each | Total |
|---|---|---|---|---|
| Street lamp | street's south kerb, y −20: x ±14, ±22, ±30 | 6 | 1 | 6 |
| Square lamp | the square's south corners: (±8, −30) | 2 | 1 | 2 |
| Bench | street's south kerb, y −20: x ±18, ±26 | 4 | 1 | 4 |
| Planter | the square's south edge, y −30: x ±3, ±6 | 4 | 1 | 4 |
| Banner | the square's mouth: (±8, −21) | 2 | 2 | 4 |
| Centrepiece | south of the tower, 3 x 3: x −1..1, y −30..−28 | 1 | 3 | 3 |
| **All** | | **19** | | **23** |

The square, from its mouth on the street down to its south edge:

```
  x  -8 -7 -6 -5 -4 -3 -2 -1  0  1  2  3  4  5  6  7  8
-21   B  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  B     B banner
-22   .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .     L lamp
-23   .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .     P planter
-24   .  w  w  w  .  .  .  t  t  t  .  .  .  .  .  .  .     C centrepiece
-25   .  w  w  w  .  .  .  t  t  t  .  .  .  o  o  o  .     w civic works
-26   .  w  w  w  .  .  .  t  t  t  .  .  .  o  o  o  .     t Clock Tower
-27   .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .  .     o City Office
-28   .  .  .  .  .  .  .  C  C  C  .  .  .  .  .  .  .
-29   .  .  .  .  .  .  .  C  C  C  .  .  .  .  .  .  .
-30   L  .  P  .  .  P  .  C  C  C  .  P  .  .  P  .  L
```

- **Why there.** Deliveries reach the tower, the office and the works from the street, to the north.
  The plots keep to the south edge, the corners and the kerb, and row −27 stays clear in front of
  all three buildings. On the street they stand four rows south of the carts and between them, and
  outside x ±12, where the existing barrels and crates are.
- **Why 23 vouchers.** An endless contract pays 1, or 2 within par, so contracts alone take 12 to 23
  of them, and golem orders (1 each) shorten that. At the plateau's ten-minute par that is at most
  about two to four hours of endless play, with the cart rungs competing for the same vouchers.
  These are invented numbers, for play to judge.
- **The Docks get none at first.** Quay plots can be added later, as new names.

## 2. The pieces

| Plot | Pieces to choose from | Canvas |
|---|---|---|
| Lamp | gas lamp · twin lantern | 64 x 128 |
| Bench | iron bench · timber bench | 64 x 64 |
| Planter | lavender · marigolds | 64 x 64 |
| Banner | cog banner · clock banner | 64 x 128 |
| Centrepiece | fountain · brass golem statue · bandstand | 192 x 192 |

That is eleven sprites and one plot marker. They are generated placeholders at first
(`Tools/Art/generate_dressing_art.py`, deterministic, from `palette.json`'s ramps), as the office and
the civic site were. Feet go on the node's origin like every standing sprite. Final art is the
user's call (§9 Q3).

**Everything holds still** in the first version, the fountain's water included, so Reduced motion
has nothing to turn off.

**Lamps shed light,** from 6 PM to 6 AM (`day-night-design.md`), and stand with their flames out by day. Each casts the sconce's flame colour in a smaller, softer pool
(`LightingRules.StreetLamp*`), eight at most. Measured at 112 golems with every plot dressed and the
whole square in view, the frame's p95 was 13.3 to 14.4 ms over three runs, against 13.5 to 13.6 ms for
the same view bare in the two runs that weren't disturbed. The budget is 16.6 ms. The lights stay.
Measure it with `-- --scenario perf --perf-golems=112 --perf-dressed`.

## 3. Buying and choosing

1. **When.** Plots are offered once the Clock Tower stands (`SandboxWorld.EndlessOpen`). Earlier, a
   voucher is worth more as an unlock, and a new player shouldn't spend one on a bench by mistake.
2. **Where.** E at the City Office opens the notice as today, with one more row: **"Dress the city ·
   4 of 19 plots"**. It opens a panel of its own on the left of the screen, with the city undimmed
   beside it.
3. **The panel** lists the plots by place ("The square", "The street"), each with its piece or its
   price. Selecting a plot moves the camera to it and frames it. Its pieces show beside the list with
   their pictures. A click on a plot's ground selects it too.
4. **Choosing a piece** buys the plot with it and puts it up at once, with the claim chime, a glint
   and the existing landing. On a plot already bought, it swaps the piece for nothing.
5. **Can't afford it:** the button is greyed and says "2 vouchers, and you have 1". Never red.
6. **Leaving:** Close, E or Escape goes back to the game, and the camera to the player.
7. **Keyboard:** up and down step the plots, and Enter puts up a piece or changes it for the next.
   **Pad:** the ring walks the plots and the camera goes with it; A or right goes to the pieces, A puts
   one up, left goes back, B closes.

An empty plot shows its marker only while the panel is open, so an undressed city has no litter of
markers on the ground.

A plot whose cells are built on still sells. Its row says "hidden", and the panel says why under the
pieces.

## 4. What else changes

- **The overview's totals** gain "4 of 19 plots" once the tower stands. "Dressed" didn't fit the line
  late in a game.
- **The notice's reward line** names what a voucher buys. It is already cut off in the panel ("an
  upgrade on the Workshop tab, o…"), so it wraps onto a second line and gains the city's plots.
- **No guide step and no alert.** The guide ends with the tower, and a plot is never something the
  player must act on.

## 5. In code

- **Data:** `data/city_dressing.json` holds the plots (name, kind, cells, price) and each kind's
  pieces, read by `DefinitionLoader`.
- **Core:** `Core/Civic/CityDressing` on `SandboxWorld.Dressing`: the plots, what stands on each,
  `Dress(plot, piece)` through `CityVouchers`, whether a piece is stepping aside, and a `Version`.
  `CityVouchers.TrySpend` spends exactly one today, so it gains a count, and still spends nothing on
  a refusal. `DressingPanel` holds the lines and rows, as `ContractPanel` does.
- **Nodes:** `CityDressingView` (`Scripts/Buildings/`) keeps one node a dressed plot, rebuilt only when
  the version changes, and hides a covered one. `DressingScreen` is the panel. While it is open the
  camera's focus is `CameraFocus.Place`.
- **Golems aren't in the grid**, so `SandboxWorld` adds "a golem stands here" to the cells a plot asks
  about.
- **Save:** `SaveData.dressing`, a list of plot and piece names. A name this build doesn't know is
  skipped with a warning and the rest load.

## 6. Tests and the scenario

- **Core:** every plot is ground, clear of the fixtures, the cart spots and the existing props, and
  shares no cell with another; a plot can be built on, and its piece steps aside and returns; a
  refusal spends nothing; a swap is free; a price of 2 takes 2; nothing is offered before the tower;
  nothing the factory makes changes with every plot dressed; a save
  round-trips; an older save loads empty.
- **`dressing` scenario, with real input:** with the tower standing, E at the office, open the
  panel, dress a lamp and the centrepiece, swap the centrepiece, be refused for want of a voucher,
  build a depot over the lamp and demolish it, then save and load. Then a Creative world, by pad.
  Frames looked at: the notice, the panel, the empty square, and the square and street dressed.
- **`perf`:** every plot dressed at 112 golems, with and without the lamps' light.

## 7. Build order (done)

1. Core, the data and the save, tests first.
2. The generated art and `CityDressingView`.
3. The panel, its row on the notice, the camera, keyboard and pad.
4. The overview's total and the notice's reward line.
5. The `dressing` scenario, `perf`, all the scenarios, frames looked at, and the docs it amends
   (`contracts-design.md` §4, `endless-design.md` §3, `scenarios.md`, the root `CLAUDE.md`).

## 8. Later, not part of this: festivals

Once every plot is dressed, the office could hold a **city festival** for 2 vouchers: about ten
minutes of bunting, lanterns, music and fireworks in the square. It is the purchase that never runs
out. It would reuse the dressed plots and the existing effects, and need its own pass on Reduced
motion and sound. It waits until plots have been played.

## 9. Decisions (the user, 2026-12-15: all three as recommended)

1. **The plots, pieces and prices in §1 and §2: anything to add, drop or move?** Recommendation: build
   them as listed. Adding a plot or a piece later is cheap; renaming or removing one isn't, because
   saves name them.
2. **Creative Mode: can a Creative player dress the city?** Recommendation: yes, all of it, for
   nothing. It is the mode where looks matter most. Creative has no contracts, so there the office
   would open straight onto the dressing panel.
3. **Art: generated placeholders first, or ComfyUI renders from the start?** Recommendation:
   placeholders first, to judge the plots' sizes and places in the game, then renders for the pieces
   you keep.
