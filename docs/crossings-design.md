# Belt and pipe crossings

**Status: built (2026-12-16).** A steam pipe can pass under a belt. The user asked for it on
2026-12-16: without it, one long belt cuts the factory's steam in two, and the far side needs its own
boiler and its own Coke. It comes before copying and stamping (`layouts-design.md` §7, step 2),
because a copy has to know what a crossing is.

## 0. Invariants

1. **Steam runs straight across the belt, never along it.** A pipe hidden under a whole belt would
   power both its sides and take no floor, and where to run steam would stop being a decision.
2. **A crossing is two buildings on one tile**, each with its own price, refund, save entry and undo
   step. There is no crossing piece in the build menu, and a crossing costs nothing extra.
3. **The belt is the tile's occupant.** Everything that asks what stands on a tile finds the belt.
4. **Nothing on a crossing turns.** The way steam crosses is read off the belt's facing.

## 1. Building one

Drag a pipe over a belt, or a belt over a pipe, and the run goes on. A click does it too. The ghost
is gold where it works.

| Where | What happens |
|---|---|
| A straight belt, square across | It crosses. Several belts in a row can be crossed in one drag. |
| Along a belt, or along a pipe run | The drag stops there. |
| A belt's corner | Refused: "can't cross a corner". |
| A splitter | Refused: "can't cross a splitter". |
| A belt laid over a pipe that joins another along the belt | Refused: "only straight across a pipe". |
| A belt that would turn on the pipe's tile | Refused: "can't turn over a pipe". |

- **A click that can't cross changes nothing.** Other tools' clicks on an occupied tile take the building
  there. A belt clicked onto a pipe, or a pipe onto a belt, means a crossing, so it never does.
- **A drag can't turn on a crossing.** It waits there instead of ending, so a hand that wavers
  on the way across keeps its run.
- It works from the moment the player has both belts and pipes. The two build menu cards say so.

## 2. Taking one apart

- **A click with the wrecking bar takes the pipe**, and the belt goes on running. A second click takes the belt.
- **A sweep takes both**, the first tile's included.
- **If the belt goes first**, by undo, the pipe is an ordinary pipe again and joins on all sides.
- Undo takes back, or puts back, whatever the last step did.

## 3. Steam

A pipe under a belt joins only the pipe or boiler straight across, and powers only a golem standing at
one of its two ends. A pipe beside the belt's end, on the belt's own row, isn't joined.

## 4. The picture

`steam_pipe_crossing.png` is drawn over the belt's tile with its middle clear: the pipe comes in
over each rail and goes down through an iron port. It has a hot picture like every other piece,
and the steam's glints run on the part that shows. Both are drawn by `generate_building_art.py`.

## 5. How it's built

- `Core/World/PipeCrossingRules`: which two buildings can share a tile, and which way steam runs.
- `BuildModeController`: the pipes under belts are in `_pipesUnder`. `HasRoomFor` is the player's
  rule. `CanStandAgain` is the looser one for a load and undo, when the neighbours may not be back yet.
- `SteamNetwork.SetCrossing` tells the flood fill, and `JoinsToward` answers the picture from the same rule.
- A save lists the two buildings as it lists any others, in either order. Older saves load unchanged.

## 6. Left alone

- **Two belts don't cross.** A one-tile gap with a golem standing in it passes goods over.
- **The guide doesn't plan a route under a belt.** It goes around, as it did.
- **A belt laid later that feeds a crossing from the side** turns that belt's picture into a corner, with the
  pipe's port still showing. The goods and the steam both still run.
