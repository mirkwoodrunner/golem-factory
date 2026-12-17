# Layouts: copy a line and stamp it down again

**Status: approved 2026-12-16.** The user took every recommendation (§8). All four steps of §7 are built. The mockups are
`mock-copy.png`, `mock-stamp.png` and `mock-outlines.png` in `public/images/blueprints/` (kept locally): a real
chapter 6 frame with the tool painted over it by a script.

## The problem

A finished campaign factory has about 96 golems, and most of them stand in lines the player has already
built once. A second coking line is the same work as the first: each depot and pipe placed by hand, then each golem built
at the station, carried to its tile, turned and set down.

| To add one more two-Presser line (the mockups') | Today |
|---|---|
| Buildings | Three tools picked from the rack, and a click or a drag for each piece |
| Golems | Two trips to the station, two patents picked, two carries, two turns |
| A mistake | The wrecking bar, then the same work again |

Patents solve the programming half: a patent builds a golem with its cards in place. Nothing solves the
placing half. The first line is a puzzle, and the tenth is typing.

## The idea in one paragraph

The player drags a box over a line that works, and holds a copy of it. They turn it, put it where they want it
and click. What the pack can pay for is built at once, golems and programs included. The rest
stays on the floor as outlines, and is built when the player comes back with the goods. Two small
tools come with it: a key that picks up whatever is under the pointer, and undo.

## 0. Invariants

1. **The first one is always made by hand.** A layout is only ever copied from the player's own factory. The game
   ships none, and the guide never hands one out: programming golems is the game's main verb.
2. **Never cheaper, never dearer.** A stamped piece costs its own price through `PlayerWallet`, and a stamp has no
   fee. Demolishing it refunds in full, like any other.
3. **No goods are made.** Copy, stamp, demolish, undo, save and load, in any order, never leave the player with more
   goods than they started with.
4. **A stamp never removes anything.** It builds on free ground only, as a dragged belt does.
5. **A copy is exact, or it says so.** Facings, crate labels, programs, goods and batch sizes all come along. A
   piece that can't be copied is left out, and the plate names it.
6. **Golems stay rigid.** A stamped golem runs the program it was copied with. It doesn't adapt to its new spot.
7. **A golem is born in one place.** The station builds a stamped golem, under the same cap of 112 and the same refusals.
8. **An outline is only a drawing.** It isn't in the grid, carries nothing, blocks nobody and costs nothing until
   it's built. It never builds itself.
9. **Colours keep their meanings.** A stamp uses today's ghost colours: gold can be built, grey can't be paid for, red is
   blocked. Nothing is blue, which means no steam.
10. **Rules in Core, on `SandboxWorld`.** Nodes feed input and draw. Saves only gain fields, and an older save loads.
11. **The frame budget holds** at 112 golems, including on the frame a stamp lands.

## 1. The name

"Blueprint" is taken twice: it's what the code calls a patent, and what the HUD calls the tower's
drawing. Players would have to tell a blueprint from a patent, and both are saved designs. So the player's word is
**layout**: a *patent* is one golem's program, and a *layout* is a piece of the floor. In code it's
`FactoryLayout`, in `Core/Layouts`, because `SandboxLayout` and `GolemLayout` already exist.

## 2. Copy and stamp

| Step | What happens |
|---|---|
| **C**, or the new tile at the rack's end | The copy tool is held. It excludes the other two, placing and the wrecking bar. |
| Drag a box | The box is gold, up to 16 x 16 cells. It counts what it holds: "2 golems, 6 buildings". |
| Let go | The copy is in hand, as a ghost at the pointer. The plate shows its price against the pack. |
| **R** | Turns all of it a quarter turn. Golems still pull from behind and push in front. |
| Click | Stamps it. The copy stays in hand for the next one. |
| **Esc** or right-click | Puts it away. **C** again starts a new box. |

**What a copy takes:** every building the player can place, with its facing and crate labels, and every golem,
with its chassis, facing and program.

**What it leaves out:** goods in crates, fireboxes and golems' hands; supply carts, which have their own spots on the
street; the Clock Tower; and anything that stood there when the game began.

**When the ground isn't free:**
- A cell is blocked by anything that blocks a building today, or by a golem. Blocked cells are red, and the click is refused
  with the reason.
- **A cell that already holds the same building, facing the same way, isn't blocked.** It's skipped and costs nothing. This
  is what lets two lines share a depot or a run of pipe.

**A Zeppelin** takes the nearest mast to its new spot, as one built at the station does.

**As built** (2026-12-16, `Core/Layouts` and `Scripts/Player/LayoutGhost`):
- **A crossing comes along** (`crossings-design.md`). A layout's belt can also cross a pipe that already stands, and its pipe a
  belt, where the crossing rules allow it by hand.
- **A facing counts only where it does something**: on a belt and a Golem Station. A depot, a pipe or a splitter of the same
  kind is shared whichever way it was set down.
- **The same golem, with the same program and facing, is shared too.** So a second click on the same spot finishes a line the
  pack couldn't pay for at once, and charges only for what's missing.
- **The ghost is each piece's own picture in one colour**, over what stands. A piece that's already there isn't drawn.
- **The plate's price is for what isn't standing yet**, and changes as the ghost moves. Over a finished line it says
  "Already built here".
- **The tile is on a plate of its own** past the rack, dim until copying opens. Its card, and the C key, say what opens it.
- **A box with nothing to copy** says so and keeps the tool out.
- **The pieces land a few a frame**, buildings and golems together, over about a third of a second for the largest layout.
  Only their pictures wait: everything stands and works from the click. What's worked out from the whole factory (belt links,
  pictures, what the player can use) is worked out once, when the last piece is in (`BuildModeController.Batch`).
- **The largest layout** found in the 96-golem endgame is 61 golems and 160 buildings. Built piece by
  piece in one frame, it stopped the game for 0.4 s. A stamp's frames have a limit of their own in `perf`, 50 ms against 33
  for any other.
- **Carrying a layout draws it once.** A new cell moves the picture, and the shader pulses the red. It's drawn again only when a
  piece's state changes (`LayoutGhost.Redraws`).

## 3. When the pack can't pay for all of it

This is the decision that shapes the rest. A pack holds 100 of each good at first and 250 by the end of the
campaign. The mockups' small line costs 150 Scrap, 19 Iron Plate and 4 Gear, so a first pack can't hold its price at all. If a stamp
were all or nothing, the tool would refuse the lines it exists for.

So a stamp builds what it can, and **outlines** keep the player's place:

1. The ghost shows the split before the click: gold pieces are built now, grey ones become outlines.
2. Buildings come first and golems last, so no golem wakes up facing a crate that isn't there.
3. Near an outline, the prompt says what the rest needs: "Press E to build the rest: needs 135 Scrap, 16 Iron
   Plate, 4 Gear". E builds whatever the pack can pay for.
4. The wrecking bar clears an outline for nothing. Building something else on its cell replaces it.
5. Outlines are saved with the factory.

E is pressed each time because a factory that quietly took goods from the pack would spend what the player was saving
for something else.

The cap works the same way: at 112 golems, the rest stay outlines, and the prompt says why.

**As built** (2026-12-17, `Core/Layouts/LayoutOutlines` and `Scripts/Player/LayoutOutlineLayer`):
- **One press of E is for one stamp's outlines.** Two layouts outlined side by side are built one at a time, so the
  prompt's price is for one line. The layout also stays in hand after a stamp, so a second click on the same spot builds
  the rest as well.
- **If one building is short, every golem waits for it.**
- **What has come to an outline's tile since is passed over**, and the rest is built. The golems wait for that
  building too.
- **The prompt is grey while the pack can pay for nothing**, and the pack's plate shows the goods it names. The goods still
  short come first, and at most four are named. In Creative it counts the pieces.
- **An outline takes E from a nearer thing only when E does something**: it can be built, or the thing beside it has
  nothing to offer, like an empty crate. [I] ignores outlines.
- **A golem set down by hand takes its outline's place** if its program and facing are the same.
- **Undo covers outlines.** Z after a stamp takes its outlines up, Z after E draws them again, and Z after the wrecking bar
  puts back what it cleared, where nothing stands.
- **They're drawn in the ghost's grey, on the floor**, under everything that stands, with a frame around each tile that
  stays a screen pixel wide or more at any zoom. They're drawn again only when something changes.
- **Copying doesn't take outlines**, only what stands.

## 4. The pick key and undo

**Q picks up what's under the pointer.** Over a building, its tool is in hand, facing the same way. Over a golem, a copy
of that golem is in hand, as a layout of one. Over nothing, it puts the tool away.

**Z undoes the last thing built or demolished**, up to 20 back. One stamp, one drag and one press of E are each one step.

| Undoing | Does |
|---|---|
| Something built | Takes it back for its full price, like the wrecking bar. |
| A building demolished | Builds it again for its price, with its labels. What was in it stays in the pack. |
| A golem dismantled | Builds it again for its price, **with its program**. Today a wrecked golem's program is lost. |

Undo refuses, says why and changes nothing when the cell is taken, the goods are short or the pack has no
room. It passes over a golem that has been reprogrammed since, and undoes the thing before it. The list isn't
saved, and a load clears it. There's no redo.

**As built** (2026-12-16, `Core/Player/BuildHistory`):
- **The result is said over the Artificer**, because what was undone can be off the screen: "Took back 4 Belts ·
  +4 Scrap". Nothing floats over the tiles as well, where the two would overlap.
- **A golem built at the station counts**, as a step of its own. A golem put back keeps its number.
- **The playtest kit's building isn't noted**, so undo never takes back what F9 built.
- **Q over a golem says what opens copying** before the first patent. It ignores what the workshop's
  roof hides and what's under a HUD plate.
- **The Demolish card names the undo key**, and the guide names all three keys when the first patent is made.
- **Undoing a stamp is whole or nothing.** If the pack can't hold the whole refund, nothing comes down. A golem reprogrammed
  since stays, and the rest goes.
- **A settings file from before these keys** keeps every key the player chose. If Q or Z is taken, the new
  action gets the first free letter.

## 5. Keeping layouts

A copy in hand is gone once it's put away. To keep one, press **Save layout** on the plate and name it. Saved layouts
are a second list on the Patents tab, each with a small drawing of its shape, its price and three buttons:
**Use**, **Rename** and **Delete**. They're kept in the save, beside the patents.

**As built** (2026-12-17, `Core/Layouts/SavedLayouts` and `Scripts/UI/ManagementScreen.Layouts.cs`):
- **It's kept at once, as "Layout 1", and named after.** The button then says **Rename**, and opens the Patents tab with
  the name ready to type over. A text field on the plate would have opened in the middle of play, and W, A, S and D
  would have gone into the name.
- **The carry key presses the button** while a layout is in hand: G, or X on the pad. With a golem in their arms, the player
  sets that down first.
- **A layout is kept once**, whichever way it's turned and whichever line it was copied from. Copying that line
  again shows its name on the plate.
- **A name is up to 24 letters**, of those the game's font has. Two layouts never share one: the second "Gears" becomes
  "Gears 2".
- **Enter keeps the name, and so does anything else the player goes on to do.** Escape lets it go. By pad, A keeps it and B
  lets it go. A pad has no letters, so typing needs a keyboard, or the Steam Deck's on-screen one (not tried on a Deck).
- **Delete asks once more**, like a save slot's. Undo doesn't cover it.
- **The drawing** is the pieces' own pictures while a tile gets 14 pixels, up to about five tiles tall. A larger one is
  drawn in the overview map's colours, a tile for each piece, because its pictures were a speckle.
- **What a later build can't name is left out** of a kept layout, as with outlines.

## 6. Keys and the pad

C, Q and Z are free today, and all three join the rebindable keys. On the pad, only the d-pad's left is free:

| Verb | Pad |
|---|---|
| Copy tool | The left bumper's cycle, after the last building |
| Drag the box | Hold the right trigger and move the cursor |
| Keep the layout in hand, then name it | X, the carry button |
| Turn, stamp, put away | The right bumper, the right trigger and B, as for a building |
| Pick | D-pad left with nothing in hand |
| Undo | D-pad left with a tool in hand |

## 7. How it's built and checked

**Seams that exist:** `BuildModeController` places, refunds and draws ghosts; `GolemConstructionStation` builds and
removes golems; `GolemProgramWriter` writes a program; `SaveLoadService` already describes a building and a golem as data.
A layout is that same description with cells counted from its corner, so a new saved field on a building has one place
to be added and both pick it up.

**New in Core:** `FactoryLayout` (the pieces, turning, the price), `LayoutStamp` (what's blocked, shared, payable and built),
`LayoutOutlines` (what's still to build) and `BuildHistory` (undo).

**Tests:** four turns give back the same layout; a turned golem still joins the same two crates; a copy of a copy is the
same; a random run of stamps, undos and demolitions never gains a good; a shared cell costs nothing; outlines and layouts
survive a save.

**A `layouts` scenario**, with real keys, drags and a pad: copy a running line, stamp it turned, pay for it in two visits, and
check that the new line makes goods. It also undoes a stamp and a wrecked golem. `perf` stamps the largest layout and
watches that frame.

**Build order.** Each step ships on its own, pad and scenario included:

1. **Pick and undo.** Useful from chapter 1, and undo is the safety net for the rest.
2. **Copy and stamp**, with golems.
3. **Outlines.**
4. **Saved layouts.**

**Not in this design:**
- **Mirroring.** Turning covers most lines. A splitter's outputs would need checking first.
- **Sharing layouts** between saves or players. A layout can name chassis and cards that another game hasn't unlocked.
- **Moving a line** in one go. Stamp it, then wreck the old one: full refunds make that free.
- **Golems that build outlines.** It's a tempting idea and a whole new system.

## 8. Decisions (the user, 2026-12-16)

1. **The name.** *Layout*. *Blueprint* is the word the genre uses, but this game already uses it for two other things.
2. **A stamp the pack can't pay for.** Build what it can and leave outlines. All or nothing is much
   less to build, but it refuses most real lines.
3. **Who builds the outlines.** The player, with E. Building them as goods arrive is smoother, but it
   spends goods without asking.
4. **Golems in a layout.** Yes, with their programs, whether or not they're patented. Patents are free, so
   asking for one first would only be a chore.
5. **When it opens.** Copying opens with the player's first patent, in chapter 4, with one line from the guide. Pick
   and undo work from the start. Opening it later protects the early puzzles for longer.
6. **Where layouts are kept.** In each save. Keeping them across saves would let a new game skip its first lines.
