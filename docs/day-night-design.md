# Day and night

**Status: approved 2026-12-17.** The user took every recommendation (§8). Nothing is built. The mockups are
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
7. **No save field.** The hour comes from the tick, which saves already keep, so an older save opens at its own hour.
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

Each is a multiplier on the art. Play judges them, and Core's `LightingRules` keeps them.

| | Now | Day | Dusk | Night |
|---|---|---|---|---|
| Outdoor light | 0.94, 0.88, 0.80 | 1.25, 1.21, 1.12 | 1.10, 0.93, 0.78 | 0.74, 0.68, 0.70 |
| Indoor light | 0.94, 0.88, 0.80 | as now | as now | 0.88, 0.83, 0.76 |
| Houses, on top of it | 0.60, 0.55, 0.54 | 0.86, 0.84, 0.82 | 0.72, 0.64, 0.62 | 0.46, 0.50, 0.64 |

Measured on the mockups and the art, in OKLab. The golems' rows use one middle tone for a golem's body, and step 1 measures the
real pictures:

| | Now | Day | Dusk | Night | Limit |
|---|---|---|---|---|---|
| The street's middle tone, lightness | 0.30 | 0.37 | 0.32 | 0.26 | |
| The city from the street, mean lightness | 0.20 to 0.22 | 0.36 to 0.39 | 0.28 to 0.31 | 0.20 to 0.23 | The street's |
| A starved golem from a working one | 0.125 | 0.160 | 0.140 | 0.102 | 0.10 |
| A stalled golem from a working one | 0.152 | 0.198 | 0.152 | 0.124 | 0.10 |
| The blue badge on the street | 0.18 | **0.13** | 0.18 | 0.21 | 0.15 |

Two of these need work in step 1:

- **The blue badge is too close to the street by day.** Badges get a dark edge, one pixel wide, at every hour. If that isn't
  enough, the day comes down to 1.15, which measured 0.15 but looked dull.
- **The city is a touch lighter than the street by day.** Its houses come down a few hundredths. The city's own limit, a mean
  of 0.28 (`city-backdrop-design.md` §0.3), was set for a city that is always dark. It becomes "no lighter than the street
  at the same hour".

## 4. The clock shows the hour

The HUD clock's long hand goes round once a minute, which is now an hour of the day. The short hand goes round once an hour and
would go round every 12 minutes instead. **The face then tells the city's time,** with no new dial: it reads 8 o'clock when a
new game starts.

The text beside it, `0:12:40`, stays how long the factory has run. The plate that shows on hover gains a line: "Day 1 · 8:40 PM".

## 5. A setting

**Day and night**, on Management's Settings tab, on at first. Off, it's always day: the brightest light, for a player who finds the
night hard to see or the change a distraction. Lamps and windows then stay as they are by day.

## 6. In code

- **Core:** `World/DayCycle`, a static class like `TickVisuals`. It turns a tick into an hour, a day, and the colours of §3, and says
  whether the lamps are lit. `LightingRules` keeps the colours, with today's as the indoor day.
- **Nodes:** one node reads it each frame. It sets the room's tint (`ShellNode.Ambient`) and, when a step has passed, the city's. The
  city's tint moves from its drawings to their canvases, which it already dims that way, so no house is drawn again.
- **Lamps:** `CityDressingView` turns its lights off by day, and its lamps need a picture with the flame out. The script that drew them
  can draw that.
- **Cost:** no new lights and no new draws. By day there are fewer lights than now.

## 7. Build order

Each step ends with the Core tests, every scenario, `perf` and frames to look at, and can be kept without the next.

1. **The sky.** `DayCycle`, the light outdoors, indoors and on the city, the badge's edge, and the setting. A new `day-night` scenario
   walks in and out at noon, dusk and midnight, and reads the pixels. It pauses at dusk, and loads a save at its own hour. `LightingRulesTests`
   checks §3's limits at every step of the day, not at one light.
2. **The clock and the lamps.** The short hand, the hover line, and the street lamps at dusk.
3. **The city lives by it.** Small things, one at a time, each only if it looks right: shop windows throw light on the pavement at night,
   and the carts hang a lantern. The finished Clock Tower strikes at 8 AM and 8 PM, quietly, with the bell the game already has.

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
