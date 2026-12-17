# Layouts: copy a line and stamp it down again

**Status: approved 2026-12-16.** The user took every recommendation (§8). Step 1 of §7, pick and undo, is built. The mockups are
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
- **Q does nothing over a golem** until step 2, when there is a layout to hold. It also ignores what the workshop's
  roof hides and what's under a HUD plate.
- **The Demolish card names the undo key.** Nothing in the guide mentions either key yet. Step 2's line does.
- **A settings file from before these keys** keeps every key the player chose. If Q or Z is taken, the new
  action gets the first free letter.

## 5. Keeping layouts

A copy in hand is gone once it's put away. To keep one, press **Save layout** on the plate and name it. Saved layouts
are a second list on the Patents tab, each with a small drawing of its shape, its price and three buttons:
**Use**, **Rename** and **Delete**. They're kept in the save, beside the patents.

## 6. Keys and the pad

C, Q and Z are free today, and all three join the rebindable keys. On the pad, only the d-pad's left is free:

| Verb | Pad |
|---|---|
| Copy tool | The left bumper's cycle, after the last building |
| Drag the box | Hold the right trigger and move the cursor |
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
2. **Copy and stamp**, with golems. Until step 3, what can't be paid for isn't built.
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
