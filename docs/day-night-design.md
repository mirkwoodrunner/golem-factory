# Day and night

**Status: approved 2026-12-17.** The user took every recommendation (§8). All three steps of §7 are
built. Not yet played by hand. Where the build differs, the section says so. The mockups are
`mock-outdoors.png`, `mock-indoors.png`, `mock-day.png`, `mock-dusk.png` and `mock-night.png` in `public/images/daynight/`
(kept locally). They are real game frames, drawn with other light numbers and no painting over.

## The problem

It's always night in the Clockwork Metropolis. The houses are dark, every lit window glows, and the view is the same in
the first minute as in the third hour. The first mockups made it darker still, and that only made it murkier. What the
game doesn't have is a day.

The colours are already there. The city's slates are green, red and grey, and its shops have striped awnings. The tint
that keeps the city dark hides them.

## The idea in one paragraph

A day takes 24 minutes on the factory's clock, so an hour of the city's day is a minute of the player's. A new game starts at
8 in the morning, under a bright sky. At dusk the brick turns orange and the street lamps come on. At night the houses go
dark blue and the windows that the player has lit stand out. The workshop has its own lamps, so its floor hardly changes,
and the hour is seen past its walls.

## 0. Invariants

1. **Looks only.** No rule reads the hour. No golem sleeps, no price moves, no cart stops, and no guide step waits for it.
2. **It runs on the factory's clock:** faster at 4x, and still while the game is paused.
3. **A golem's state reads the same at any hour.** Red, blue and grey stay as far apart as §3 says, in every light.
4. **The light on the factory is never blue.** Blue means no steam. Under a blue night, a working golem is almost
   the colour that a starved one has today: 0.025 apart in OKLab. Side by side in today's light, the two are 0.125 apart.
   Only the city, which has no golems in it, goes blue.
5. **The hour never changes which windows are lit.** The contracts and the tower do that (`city-backdrop-design.md` §3). The
   hour only changes how much they stand out.
6. **The city doesn't outshine the street** at any hour (§3).
7. **A save opens at its own hour.** As approved, this said that saves already keep the tick. They don't: the clock starts
   again at 0 on a load, so a save has one more number, `skyTicks`. An older save opens at 8 AM.
8. **The frame budget holds,** as in `city-backdrop-design.md` §0.9.

## 1. The day

| Hour | Sky | Minutes into a new game, at 1x |
|---|---|---|
| 8 AM to 5 PM | Day | 0 to 9 |
| 5 PM to 8 PM | Through an orange dusk, deepest at 6:30 | 9 to 12 |
| 8 PM to 5 AM | Night | 12 to 21 |
| 5 AM to 8 AM | Through a pale dawn, at its height at 6:30 | 21 to 24 |

- The first dusk comes around chapter 3, for a player who keeps to the guide's 15 minutes. A three-hour game has seven
  or eight days in it.
- At 4x a day takes 6 minutes, and dusk 45 seconds.
- The sky moves in small steps, too small to see one at a time. It's a slow change of colour and nothing moves, so Reduced
  motion leaves it on.

## 2. What changes

| | Day | Dusk | Night |
|---|---|---|---|
| **The street, the square and the Docks** | Bright, a little warm | Amber | Dim, close to neutral |
| **The city's houses** | Their own colours | Orange brick | Dark blue |
| **Lit windows** | Pale | Amber | Bright, as the houses round them are dark |
| **The city's street lamps**, from vouchers | Out | Lit from 6 PM | Lit until 6 AM |
| **The workshop's floor** | As now | As now | A little dimmer, and as warm |
| **The city, seen from indoors** | Dimmed, but its colours show | Dimmed | As now |

**Indoors and out.** The game already knows whether the view is in the workshop or on the street, and fades the roof
between them (`city-backdrop-design.md` §2a). The room's light and the sky's change over with it, in the same third of a
second. Seen from the street, the open rows behind the shop front are in daylight.

**The workshop's floor can't get brighter.** The blue "no steam" badge is at its readable limit on the lightest planks
(0.15 apart, the least allowed). At night the floor can only go 0.03 darker before it breaks the same tests, so the room changes by that and no more.

## 3. The numbers to start from

Each is a multiplier on the art. Play judges them, and Core's `LightingRules` keeps them, with a dawn between night and day.
These are as built:

| | Before | Day | Dusk | Night |
|---|---|---|---|---|
| Outdoor light | 0.94, 0.88, 0.80 | 1.25, 1.21, 1.12 | 1.10, 0.93, 0.78 | 0.81, 0.75, 0.76 |
| Indoor light | 0.94, 0.88, 0.80 | as before | as before | 0.88, 0.83, 0.76 |
| Houses, on top of the outdoor light | 0.60, 0.55, 0.54 | 0.77, 0.75, 0.73 | 0.72, 0.64, 0.62 | 0.43, 0.46, 0.60 |
| The city again, seen from indoors | 0.42, 0.40, 0.47 | 0.70, 0.69, 0.70 | 0.62, 0.60, 0.63 | 0.42, 0.40, 0.47 |

Measured in OKLab lightness, off windowed frames of the built game:

| | Day | Dusk | Night | Limit |
|---|---|---|---|---|
| The street's middle tone | 0.37 | 0.32 | 0.28 | |
| The city, seen from the street | 0.34 to 0.37 | 0.31 | 0.24 | The street's |
| The city, seen from indoors | 0.28 to 0.31 | 0.24 | 0.17 to 0.18 | |
| A lit window, over the city round it | 0.31 | | 0.46 | |

What the build changed from the mockups:

- **The night is a little lighter outdoors.** `check_art.py` now measures every golem picture under every light, not only the
  room's. At the mockup's 0.74, the darkest chassis were too dark for their mood tints to read.
- **The houses are a little darker by day,** so the city is never lighter than the street. That replaces the city's fixed limit of
  0.28 (`city-backdrop-design.md` §0.3), which was set for a city that is always dark.
- **Every badge has a thin dark edge.** The blue "no steam" plate alone is 0.13 from the street by day, where 0.15 is the least.
- **The city is dimmed less from indoors by day.** At the mockup's numbers, noon and dusk looked alike from the workshop, where the
  player spends most of the game.

## 4. The clock shows the hour

The HUD clock's long hand goes round once a minute, which is now an hour of the day. The short hand goes round once an hour and
would go round every 12 minutes instead. **The face then tells the city's time,** with no new dial: it reads 8 o'clock when a
new game starts.

The text beside it, `0:12:40`, stays how long the factory has run. The plate that shows on hover gains a line: "Day 1 · 8:40 PM".
A new day starts at midnight. Both hands follow the hour that a save keeps, where the text starts again at 0 on a load, as it did.
With the setting of §5 off, the clock still tells the hour.

## 5. A setting

**Day and night**, on Management's Settings tab, on at first. Off, it's always day: the brightest light, for a player who finds the
night hard to see or the change a distraction. Lamps and windows then stay as they are by day.

## 6. In code

- **Core:** `World/DayCycle`, a static class like `TickVisuals`, turns a tick into an hour and an hour into the colours of §3.
  `LightingRules` keeps the colours. `WorldSky`, on `SandboxWorld`, says what each thing is tinted with now: Godot tints the whole
  world with one colour, so the room's is divided out of the city's.
- **Nodes:** `ShellNode` sets the world's tint, and `CityLayer` and `WorkshopRoofLayer` their own, each only when `WorldSky.Version` has
  moved. The city's tints are on its canvases, not in its drawings, so no house is drawn again for the hour.
- **Lamps:** `WorldSky.LampsLit` is true from 6 PM to 6 AM. `CityDressingView` then swaps each lamp's picture and turns its light on.
  A lamp's picture with the flame out is its `unlitSprite`, in `data/city_dressing.json`.
- **The workshop's own windows:** `workshop_roof_glow.png` is the roof's lit glass alone. `WorkshopRoofLayer` draws it over the roof, in
  the tint that the city's lit windows have.
- **Light on the ground in front of shops and carts** is a picture added to what is under it, not a light: the engine draws one thing under
  16 lights at most, and the street is one thing. `SkyLight.Spill` says how much shows.
- **The strike:** `SandboxWorld.StrikeTheHour` asks `DayCycle.StrikesBy` whether an 8 o'clock has gone by.
- **Cost:** at midnight, with 96 golems, every plot dressed and the whole square in view, 95% of frames take 14.0 ms or less. The same view
  undressed takes 14.2, so the lamps cost less than the measurement can show. The budget is 16.6.

## 7. Build order

Each step ends with the Core tests, every scenario, `perf` and frames to look at, and can be kept without the next.

1. **The sky (built 2026-12-17).** `DayCycle`, the light outdoors, indoors and on the city, the badge's edge, and the setting. A new `day-night` scenario
   walks in and out at noon, dusk and midnight, and reads the pixels. It pauses at dusk, and loads a save at its own hour. `LightingRulesTests`
   checks §3's limits at every step of the day, not at one light.
2. **The clock and the lamps (built 2026-12-17).** The short hand, the hover line, and the street lamps at dusk. And the workshop's own
   roof windows, which step 1 left glowing by day and dull at night.
3. **The city lives by it (built 2026-12-17).** Small things that go by the hour:
   - **Shop windows throw light on the lane** in front of them, a patch for each lit window. It fades in through dusk.
   - **A cart hangs a lantern** from its awning, lit with the street lamps, with a small pool on the cobbles. The Aether booth has its own
     teal ones, so it gets none.
   - **The City Office's windows** are as bright at night as the city's: `city_office_glow.png` is its lit glass alone, drawn over it.
   - **The finished Clock Tower strikes twice, quietly, at 8 AM and 8 PM.** It's a new sound slot, `amb.tower-bell`, made from the
     fanfare's bell. A load never strikes, and neither does an unfinished tower. While the finale plays, its own strokes are
     the only ones.

The `art` check, the `city` scenario and any frame comparison have to say which hour they mean. Scenarios start at 8 AM like any new game.

## 8. Decisions (the user, 2026-12-17: all five as recommended)

1. **The look: a bright day, an orange dusk and a dark blue night, as in the mockups?** Recommendation: yes. The game has the night
   already, so nearly all of the gain is the day.
2. **How long is a day?** Recommendation: 24 minutes, so the clock's face works as it is (§4). A 12-minute day shows more change and
   can nag. A 48-minute day leaves the first night out of the first half hour.
3. **Does a new game start in the morning?** Recommendation: yes, at 8. The first view is the bright one, and the first dusk comes as the
   first golems are working.
4. **Should the hour change anything in play?** Recommendation: no. A night that slows golems or shuts the market is a chore in a
   cozy game, and every rate in `tuning-data-spec.md` would need measuring again.
5. **A setting that keeps it day?** Recommendation: yes (§5).
