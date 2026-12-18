# The city around the workshop

**Status: approved 2026-12-16.** The user took every recommendation (§8). All four steps of §7 are built, with the tram,
dome, belfry and barge of §4 (2026-12-18). Where the build differs, the section says so. The mockups are
`mock-square.png`, `mock-street.png`, `mock-docks.png`, `mock-tower.png` and `mock-chapter-1.png` in
`public/images/city/` (kept locally). Each is a real game frame with a city painted into the grey by a script.

## The problem

The game is called The Clockwork Metropolis, and there is no metropolis. Past the walls and the kerbs,
nothing is drawn, so the player sees Godot's default grey. The share of the view that is grey, worked out
from the world's layout at 16:9:

| Standing in | Near | Normal (the default) | Wide |
|---|---|---|---|
| The workshop's middle | 0% | 30% | 50% |
| The workshop's corner | 43% | 58% | 70% |
| The street, 24 cells east | 27% | 54% | 61% |
| The town square | 14% | 49% | 59% |
| The quay, with the Docks open | 34% | 54% | 67% |

The grey is also lighter than the ground the player works on: OKLab lightness 0.42, against 0.30 for the
street and the workshop floor. The emptiest part of the screen draws the eye first.

## The idea in one paragraph

Rooftops fill the grey: rows of slate and tile with chimneys, skylights and lit windows, and the harbour
beyond the quay. They are darker than the floor, so the factory stands out from them. At the start of a game
most windows are dark. Each contract the player fills lights some of them, and each stage of the Clock
Tower lights more. By the time the tower chimes, the player can see the city they were working for.

## 0. Invariants

1. **Looks only.** The city isn't in the grid. It can't be walked on, built on, hovered or clicked, and no
   rule reads it.
2. **Never mistaken for the factory.** No city piece looks like a golem, a crate, a belt or a cart, and
   none has a ring, a prompt or a badge.
3. **No lighter than the street.** The houses' and lanes' mean lightness stays at or under the street's middle tone at the same
   hour (`day-night-design.md` §3). Until day and night, the city was always dark and the limit was 0.28. The harbour is brighter near the quay, where it meets the Docks' own water.
4. **Colours keep their meanings.** No saturated red, no steel blue. Windows are the sconces' amber.
5. **Nothing is ever knocked down.** Ground the player can buy later is empty from the start (§2), so no
   house vanishes for a floor row.
6. **It tells the truth.** The windows follow what the player has done. The city never lights up on a timer
   and never goes dark as a punishment.
7. **No save field.** The layout comes from a fixed seed, and the lights from progress that saves
   already keep. An older save loads with the right windows lit.
8. **It moves on the factory's clock**, stops when the game pauses, and holds still under Reduced motion.
9. **The frame budget holds** at 112 golems: p95 at most 16.6 ms, maximum at most 33.3 ms.
10. **No grey, wherever the camera goes**, at every zoom, on 16:10, 16:9 and 21:9 screens. Past the last
    house, the clear colour is the city's own dark, for anything wider.

## 1. What is drawn

| Piece | How many | Notes |
|---|---|---|
| House | 246, from 2 to 9 cells wide and 2 to 6 deep, in 6 roof colours and 4 walls | Seen as everything here is: the roof from above, and a south wall of one to three storeys with windows and a door. |
| Shop front | 3 shapes, 8 shops | Along the street's north side, four on each side of the workshop: a grocer, a clockmaker and a tavern. Each has an awning, a lit window and a gable over the eave. |
| Landmark | 4 | A church with a spire, a water tower, a tram shed and a gasworks. One of each, so that places are recognisable. |
| Ground | 2 tiles | The street's cobble, darkened, for the lanes between rows, and beaten earth for the yard. |
| Harbour | the Docks' water, darker every second row | With five moored barges and a stone bank. |

**As built,** a house isn't one picture. `city_pieces.png` is a sheet of roof strips, wall strips, windows and
chimneys, and each house is put together from them, so few of the 246 look alike. A shop is such a house with a front
laid over it, so its upstairs windows light like any other. The fronts and landmarks are whole pictures on a second
sheet, `city_places.png`, with a copy of their lit windows alone. Those are lit from the start, and stay bright while
the city is dimmed. Signs are pictures, never letters, so there's nothing to translate. The church has a rose window
and no clock, because the player builds the city's clock.

**The houses are sized to the player**, who stands 88 px: a door is 100 px, a ground floor 112, and each floor over
it 80. Step 1 drew a whole front at 72 px with 46 px doors, and the houses looked like a model village beside
the player and toys beside the workshop's 25 cells. The user asked for them bigger, twice, on 2026-12-16. A wall
takes its height from the roof, so a house needs to be 4 cells deep for a second floor and 6 for a sure third. The
`city` scenario fails if a ground floor is no taller than the player, or if a house has no room for its roof.

All of it comes from two scripts (`Tools/Art/generate_city_art.py` and `generate_city_places.py`, colours from `palette.json`), as the plots'
pieces did. Redrawing any of it is the user's call.

## 2. Where it goes

- **Extent:** x −70 to 100, y −45 to 39. That is as far as a 21:9 screen shows at the widest zoom, from any
  place the player can stand.
- **Rows:** houses stand in terraces that run east to west, with lanes between them, in the same grid as the
  street. They're laid out south and north from the street, so the nearest stand close behind its pavement.
- **The landmarks** each have a lot of their own, laid out before the houses: the church east of the square (x 10 to 16,
  y −30 to −22), the water tower west of it (x −13 to −10, y −28 to −22), the tram shed past the street's west end
  (x −46 to −37, y −18 to −14), and the gasworks near its east end, by the harbour (x 29 to 38, y −28 to −22). The
  tower and the gasworks first stood beside the workshop, where the player only saw them dimmed, from indoors.
- **The workshop's yard** (x −12 to 12, y 13 to 26) is kept for Floor Expansion. Until the rows are bought it
  is a bare yard with a fence.
- **The wharf** (x 40 to 64, y −20 to 8) is kept for the Docks. Until they open it is an empty wharf, with the
  harbour already beyond it.
- **The kerbs and walls stay** as they are, so the edge of the playable ground is as clear as today.

## 2a. Indoors and out

The user asked on 2026-12-16 whether to separate the workshop from the street, because the city still felt small. A
room 25 cells wide, with no roof, stood beside houses five cells wide, so the houses looked like toys. The world stays
one piece, because belts and golems cross from the street into the workshop. Only what is drawn changes with where
the view is.

- **From inside the workshop,** the houses and lanes are dimmed to dark shapes. Their lit windows aren't, so a
  contract filled while the player is inside is still seen.
- **From anywhere else,** the workshop has its roof on: saw-tooth slates and glass, two stacks, and a brick front with a
  brass gear. The four rows behind the shop front are never covered, so the goods can be seen going in. The roof
  reaches the back wall, and grows with Floor Expansion.
- **The view is what the camera is on:** the player, or the golem, plot or tower that it was sent to. A click on the
  alert strip therefore takes the roof off by itself.
- **A build tool takes the roof off**, so every cell can be built on from the street.
- **Under the roof,** a golem that has stopped keeps its badge, in front of the slates. The other badges hide, and the
  pointer doesn't find what it can't see.
- The change takes a third of a second, or none with Reduced motion. Stepping back and forth over the kerb doesn't
  flicker: the way out is a little south of the way in.

## 3. How it wakes

| When | Windows lit |
|---|---|
| A new game | 12% |
| Each of the 18 contracts filled (from chapter 5) | 2% more |
| Each of the Clock Tower's 4 stages | 3.5% more |
| The tower finished and every contract filled | 62% |

- Both events happen in the player's view already: the notice pays, or the camera glides to the tower.
  The new windows come on a few at a time over about two seconds. They wait for what hides them: a stage's for
  the tower's bell, and a contract's for an open screen to close. With Reduced motion they come on together.
- A contract's windows are in one part of the city, and each of the five bodies that post contracts has its own
  part. The Lamplighters' Guild asks for copper for the mains "under Brass Row", so that is where the lights
  come on.
- **As built,** the five parts start at the ground the player walks on and run out to the city's edge:

  | Who asks | Contracts | Their part of the city |
  |---|---|---|
  | City Watch | 4 | Round the square, in view from the City Office. The first contract is theirs. |
  | Tramway Company | 4 | The street's west end, and south of it |
  | Observatory | 4 | West of the workshop |
  | Lamplighters' Guild | 3 | North and east of the workshop |
  | Bellfounders | 3 | Between the workshop and the Docks, and on past the Docks |

- A part's windows are dealt out between its body's contracts, up to four of a house at a time and the nearest houses
  first, so each contract lights some windows
  in view of the workshop, the street or the square. Lit evenly over the whole part, only one or two would be.
- What lights a window is fixed with the city, so the order of contracts and stages makes no difference, and no
  window goes out in play, except after the finale's one night with every window lit (`finale-design.md` §3). About a fifth stay dark near the player, and more farther off.
- The contracts of endless play light nothing more: the city that the player finished stays as it was.
- Creative Mode has no contracts and no tower, so its city is fully lit.
- Chapters 1 to 4 don't change the windows. Their rewards are the first golems.
- The percentages are first guesses, for play to judge.

## 4. How it moves

Chimney smoke drifts from about one chimney in three, and from the workshop's two stacks while its roof is on. One
shader draws it on the factory's clock: a puff takes 128 ticks to rise, lean east and thin out. It hangs still while the
game is paused and under Reduced motion. A chimney whose smoke would reach ground the player has or can buy doesn't
smoke, because the floor would cut the plume off. Nothing else moves at first. Three things can follow, one at a time, each only if it looks right:

- A tram on the street south of the market street, after the player builds the Tramway.
- The Observatory's dome and the Great Bell's belfry among the roofs, after the player builds those.
- A barge that crosses the harbour.

The first two show the civic works outside the square.

**As built (2026-12-18).** Each follows the civic stage of the same name, so the city still tells the truth (invariant 6):

- **The tram.** The Tramway's first stage, **The Rails**, lays rails along the lane in front of the tram shed, from the city's
  west edge to a buffer stop by the market street's west end, with a spur from the shed's middle door and a stop with a lamp.
  Its second, **The Trams**, sets a tram running: it waits 30 seconds at its stop, takes 36 out west past the city's edge,
  is gone 24 and comes back, easing out of each stop. That lane is the only one the player sees at Normal zoom from the street.
- **The Observatory and the Great Bell.** Each has a lot of its own south of the street, fenced from a new game, so no
  house goes for it (invariant 5): the Observatory's west of the square, the Great Bell's between the church and the
  gasworks. Each lot's top row meets the street's pavement, so the building rises into view from the street. The lots are
  as far from the square as leaves every City Watch contract eight windows in one view (`CityLightsTests`); the city
  still has 246 houses. **The Dome** puts up a stone drum and a lead dome, its shutter shut, and **The Great Lens** opens
  the shutter on a brass tube. **The Belfry** puts up a tower with an open arch, and **The Bell** hangs the bell in it.
  Their stone is the houses', not the church's lighter ashlar: in the church's, the belfry's view came out as light as the
  street. The third stages, The Star Engine and The Carillon, add nothing to see.
- **The barge** is the moored barges' picture, from a new game. It lies off the gasworks, whose coal comes in by water,
  for a minute, sails east out of the city in two and a half, is gone a minute and a half and comes back. Its row is
  under the quay, clear of it, and every moored barge it passes in front of stands behind it: one moved from x 48 to 49
  and two rows south for that. It never comes to the quay, where the Docks' own barges are carts.
- **Both move on the factory's clock** (`CityTraffic`, read from the tick and its fraction), so pausing stops them, and
  with Reduced motion each waits where its round starts: the tram at its stop, the barge moored.
- **Creative** shows every work finished, as it lights every window.
- **As drawn:** `CityExtras` on `SandboxWorld` says what shows. `CityLayer` draws the lots and the line on one canvas,
  redrawn only when that changes, and the tram and the barge as two nodes moved each frame, after every house, so they're
  in front of what they overlap. The pictures are `city_civic.png`, by `generate_city_places.py`, drawn twice as
  `city_places.png` is, for the lit windows. The `city-extras` scenario checks each look and the motion.

## 5. In code

- **Core:** `Core/World/CityBackdrop` lays out every house from hashes of its own cells. Each window has a rank from 0
  to 999 and is lit while the rank is under the lit share, so a rising share only ever adds windows. The layout
  is fixed, so it's a static class. `Core/World/CityLights`, on `SandboxWorld`,
  says which windows are lit. It works them out from the contracts and the tower, so no save keeps them.
- **Nodes:** `CityLayer` draws it, under the floor: at the floor's own z (−10), earlier in the tree, because no
  layer goes below −10. Buying a row or opening the Docks therefore needs nothing from it. The houses
  are drawn from one texture in chunks of 16 x 16 cells. A chunk's houses are drawn once. Its lit windows are a
  layer of their own, redrawn only when one more comes on. Godot skips the chunks off screen.
- **Indoors and out:** `Core/World/WorkshopView`, on `SandboxWorld`, says how much of the roof shows, how far the city
  is dimmed and what the roof hides. `WorkshopRoofLayer` draws the roof from `workshop_roof.png`, over the world and
  under every label, and its lit glass again from `workshop_roof_glow.png` in the light that the city's windows have. `CityLayer` dims itself.
- **Light:** the city takes the room's tint but no lamp's light, so it adds nothing to what each lamp costs.
- **Smoke:** `ChimneySmoke` makes two `TileBatch`es, as the belts and hot pipes are: `CityLayer`'s, over the houses and
  under the floor, and `WorkshopRoofLayer`'s. Each is filled once. `CityHouse.Smokes` says which chimneys.

## 6. Tests and the scenario

- **Core:** no house on ground the player has or can buy; no gap in the extent of §2; the same city on every
  run; the windows lit match §3 at every step and only ever grow; every part of the city has windows to light.
- **`city` scenario, with a real wheel, keys and clicks:** stand in twelve places, from the workshop's corner to the
  quay, and zoom out at each. The run clears the screen to magenta, so one unpainted pixel fails it. A Depot
  clicked onto a roof isn't built, and the player can't walk off the floor. Buy a floor row and open the
  Docks. Fill a contract by hand and build a tower stage, and their windows come on. Save and load, and they're as
  they were. The finished city is still darker than the street. The smoke drifts, and not a pixel of it changes while Space has
  the clock paused or with Reduced motion. The pixels are
  read only in a windowed run, at any size: 1152 x 720, 1280 x 800, 1280 x 720 and 1720 x 720 all pass.
- **`roof` scenario:** walk out of the shop front and back with real keys, over stopped and waiting golems, with a tool
  in hand, an alert to look at and a bought row (§2a).
- **Frames looked at:** each of those places at Normal and Wide, with the tool rack and the city's column up.
- **`perf`:** before and after each step. The margin isn't wide: the busiest phase's p95 was 15.3 ms on
  2026-12-15, with no city. Step 1, measured with the city and with it hidden: 1 to 4 more draws a frame in
  about 1,400, and 0.1 to 0.3 ms more drawing in the middle frame.
  Step 2 measured the same with every window lit as with 12% lit.

## 7. Build order

Each step ends with the Core tests, every scenario and `perf`, and can be kept without the next.

1. **The city stands (built 2026-12-16).** The layout, the art for the houses, ground and harbour, the yard and the wharf, the
   `city` scenario. The grey is gone.
2. **It wakes (built 2026-12-16).** The windows follow the contracts and the tower.
   Then the houses were drawn again at the player's size, and the workshop got its roof (§2a). The harbour's barges
   and the City Office were drawn again at the same size (all 2026-12-16).
3. **It breathes (built 2026-12-16).** Chimney smoke, with Reduced motion and pause.
4. **It is a place (the shops and landmarks built 2026-12-16; the tram, dome, belfry and barge 2026-12-18).** The shop
   fronts and the four landmarks. Then the tram, dome, belfry and barge of §4.

If step 1 costs too much time a frame, the first cut is detail in the houses far from the street, then their number.

## 8. Decisions (the user, 2026-12-16: all four as recommended)

1. **The look: rooftops seen from above, as in the mockups?** Recommendation: yes. The alternative is a plain
   dark ground with fog, which hides the grey for much less work but leaves the city out of the game.
2. **Should the windows light up as contracts are filled and the tower rises (§3)?** Recommendation: yes. The
   other choice is a city that is fully lit from the start: simpler, and the first hour looks warmer, but the
   player's work changes nothing outside the walls.
3. **The ground kept for Floor Expansion and the Docks: an empty yard and wharf, or houses that go when the rows
   are bought?** Recommendation: the yard and wharf. Nobody's house is knocked down, and the empty ground hints
   that there is more to buy.
4. **The art: a script's placeholders first?** Recommendation: yes, as with the plots. Judge the city in the game,
   then decide whether any piece is worth redrawing.
