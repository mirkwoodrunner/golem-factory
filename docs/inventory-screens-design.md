# Inventory screens: the pack, and a crate

**Status: built** (Phase 1, step 4 of `docs/crates-design.md` §9). Written
before the code, kept as written afterwards, with corrections recorded.

Two screens, kept separate (`crates-design.md` §5 Q4): the **Pack screen**, anywhere, and the
**Crate screen**, at a crate, where the crate and the pack show side by side and goods move
between them. The crate screen also holds the depot's **label picker**, which `docs/roadmap.md`
Phase 2 folded into it and which answers `docs/open-items.md` §4's "picker panel". It replaces
pressing E to cycle a label.

## 0. Invariants

1. **No item is lost and none is made.** For every good, crate + pack is the same before and after
   any click, except Discard on the Pack screen (§4.6), the one click meant to destroy goods, and
   the Undo that puts them back (§9). A transfer withdraws only what the other side has room for, then deposits it.
2. **Both caps hold** (50 a crate, 100 the pack, 200 the Post). A transfer moves at most the room
   on the receiving side. A good already above its cap can leave, never arrive.
3. **A label is honoured on the way in.** A labelled crate accepts only its goods from the
   pack, as `FilteredBufferEndpoint` accepts only its goods from a golem. **On the way out it is not**: the
   player can take anything out of a labelled crate, so relabelling never strands goods.
4. **The rules are Core's.** What a click moves, what a row says, why a click is refused and which
   labels are offered are plain classes, tested without a scene. The nodes draw rows and forward
   clicks.
5. **Both screens are full screens.** Each joins `ModalScreens` (`_EnterTree`), implements
   `IClosableScreen`, registers with `SandboxWorld.Screens` in `_Ready`, and calls
   `Screens.Opening(this)` in `Open`. While one is open the player stays still, the HUD hides, and
   no other screen is up.
6. **One key, no new modes.** `I` opens the inventory; standing at a crate, the inventory it opens
   is the crate's. `E` keeps its single tap meaning: collect. Nothing is triggered by holding.
7. **Text is Latin-1 plus → ≥ █ ░** (`font-glyphs`). No "…" and no "▾".

## 1. Keys

| Key | Where | Does |
|---|---|---|
| **E** (tap) | at a crate | collect what fits (`crates-design.md` §4.2). Unchanged by this spec |
| **I** | at a crate (an `ICrate` within `InteractRange`) | open the Crate screen on it |
| **I** | anywhere else | open the Pack screen |
| **I**, **E** or **Escape** | either screen open | close it. Escape closes the label picker first, if it is open |
| **Tab** | either screen open | nothing, as over every other screen (`ManagementScreen._UnhandledInput`) |

**Why I, and why not hold-E.** `I` is unbound (bound today: WASD and arrows, E, G, R, X, Escape,
Tab, 1–9, 0, -, =, F1, F9), and it is the inventory key players expect. Holding E already means
"keep doing this" (repeat-harvest at a stall, crank at a bench), and E acts on the press, so a
hold-to-open would first collect the crate the player wanted to look into. A context-shared key
is the pattern `R` already follows. `E` closes the screens as it closes the construction panel.

The action is registered in code with the others (`PlayerNode.RegisterInputActions`:
`Bind(Inventory, Key.I)`, `Inventory = "inventory"`). `PlayerNode._UnhandledInput` calls
`PlayerInteractor.OpenInventory()` when no screen is open; an open screen handles its own close.

## 2. Core

| Class | Where | What |
|---|---|---|
| `CrateTransfer` | `Core/Economy` | static: `Collect`, `Take`, `Put`, `AmountFor(shift)` (below) |
| `TransferResult` | `Core/Economy` | `readonly struct`: `ItemType`, `Moved`, `Refusal` (null when something moved) |
| `CrateScreenReadout` | `Core/UI` | rows for one buffer seen from the other side; title, cap line, label text |
| `IPackScreen`, `ICrateScreen` | `Core/UI/IScreens.cs` | `Open()`, `Open(ICrate)`, beside `IConstructionScreen` |
| `PlayerInteractor.OpenInventory()` | `Core/Player` | the nearest `ICrate` in range opens the crate screen, else the pack screen |
| `SandboxWorld.ConfigureInventoryScreens(IPackScreen, ICrateScreen)` | `Core/World` | hands them to the interactor, as `ConfigureScreens` does |

### 2.1 Transfer rules

- **Amount:** a click moves **one**; a **right-click** ten (§9); **Shift**-click moves **all that
  fits**. `AmountFor(MoveAmount)` returns `1`, `10` or `int.MaxValue`. **Decided (user, 2026-10-18)**, flipping the first build's
  mapping: it is the convention automation-game inventories share (Factorio's and
  Satisfactory's Shift-click moves the whole stack), so a player's hands already know it. A plain
  click is the careful act (two Scrap and a Coke for a smelter) and Shift the bulk one ("fill this
  crate", "empty it"); neither ever loses anything. Take all and E still move everything that fits.
- **`Take(crate, pack, good, want)`**: moves `min(want, crate holds, pack.RoomFor(good))` from the
  crate to the pack. Labels don't apply (invariant 3). Refusals: "Pack full of Scrap", or "None
  left" when the crate has none.
- **`Put(pack, crate, good, want)`**: refused with "This crate is for Copper Ore" when the crate is
  labelled for another good. Otherwise moves `min(want, pack holds, crate.Buffer.RoomFor(good))`.
  Refusal: "Crate full of Coke".
- **`Collect(crate, pack)`**: `Take` with all that fits for every good the crate holds, in
  `BufferTrendUtility.SortItemTypes` order. What E does, and what the screen's Take all does.
- **Order inside a move:** `TryWithdraw(n)` then `Deposit(n)`; `n` was bounded by the receiver's
  room, so the deposit accepts all of it. A test asserts the deposit returned `n`.
- **The Post** is a crate whose buffer is the shared store (`crates-design.md` §10); the same rules
  apply. The wallet's pack-then-Post order is for spending, not for these moves: the screen moves
  between the pack and the crate on screen, nothing else.

### 2.2 Rows

`CrateScreenReadout.Rows(StorageBuffer side, Func<string,int> movable)` returns one row per good
held, sorted as above: `ItemType`, `Name` (`ItemTiers.DisplayName`), `Quantity`, `QuantityText`
("37/50", or "112/100" above the cap), `Bar` (`StockBarPolicy.Evaluate` against capacity),
`CanMove` (`movable(good) > 0`) and `Reason` (the refusal a click would give, else null). An empty
side gives one message row: "Empty." for a crate, "Your pack is empty." for the pack.

Title and cap line: "Crate (3,-2)" / "Holds 50 of each good"; "Freight Mast (5,4)" /
"Holds 50 of each good"; "Pneumatic Post" / "Shared by every Post crate · 200 of each good";
"Your pack" / "Carries 100 of each good". The label button reads "Label: any goods" or
"Label: Scrap, Coke" (§10); a mast's reads "A mast's crate takes no label" and is disabled.

### 2.3 Label options

`DepotFilterOptions.BuildCycle(TechTree.Ledger.Items, crate.Labels)`: `null` ("any
goods") first, then every good the factory has ever made in tier order, plus any label the
crate has that is somehow missing. The ledger only grows, so an option never disappears. Ticking calls
`ICrate.SetLabels`, which re-publishes the endpoint (`PlaceableDepot.PublishEndpoint`). Goods
already in the crate stay (`cozy-automation-design.md` §1's failure table).

## 3. Nodes

`Scripts/UI/PackScreen.cs` and `Scripts/UI/CrateScreen.cs`: each a `CanvasLayer`, `Layer = 30`
(Management's), built with `Ugui` in `_Ready`, registered as invariant 5 says, then handed to
`SandboxWorld.ConfigureInventoryScreens`. `_Process` re-renders a panel only when its rows'
signature changes, as `ManagementScreen.RefreshInventory` does, because golems keep filling and
draining the crate while the screen is open. Rows are found through a lookup kept by item type,
never by node name (root `CLAUDE.md`).

## 4. Layout

Numbers are `Ugui.Place(control, anchorMinX, anchorMinY, anchorMaxX, anchorMaxY, posX, posY,
sizeX, sizeY, pivotX, pivotY)`, Unity's frame (y up), at the 1280×720 reference. Colours and
sprites are `ManagementScreen`'s, so the screens read as the same family: `HeaderInk`,
`ItemNameInk`, `QuantityInk`, `DimInk`, `RowTint`, `BarTrack`, `CapacityFill`, `NearFullFill`,
`FullFill`, `SelectedTab`, `SelectedTabLabel`, and `art/UI/Steampunk/`.

### 4.1 Screen roots

| Control | Place | Notes |
|---|---|---|
| `CrateScreen` / `PackScreen` root | `Fill` | `MouseFilter.Stop` |
| `Backdrop` | `Fill` | `Ugui.Rect`, `(0.055, 0.045, 0.038, 0.80)`: the world stays faintly visible |
| Crate screen: `CratePanel` | `0, 0.5, 0, 0.5,  140, 0,  380, 520,  0, 0.5` | x 140–520, y 100–620 from the top |
| Crate screen: `PackPanel` | `0, 0.5, 0, 0.5,  536, 0,  380, 520,  0, 0.5` | x 536–916; 16 px gap |
| Pack screen: `PackPanel` | `0.5, 0.5, 0.5, 0.5,  0, 0,  380, 520,  0.5, 0.5` | x 450–830 |
| Pack screen: `Hint` | `0.5, 0.5, 0.5, 0.5,  0, -272,  380, 18,  0.5, 1` | "Stand at a crate and press I to fill it from here." |

The crate screen sits left of centre on purpose: the guide's plate docks at the top right
(`TutorialPanel.Dock(false)`: x 928–1268, from y 168, or lower under a contract's or golem order's
line), and the panels end at x 916, so a guide step done inside this screen (`TutorialStep.Crate`) is
readable without a second dock.

### 4.2 Inside a panel (380 × 520)

| Control | Place | Notes |
|---|---|---|
| `Plate` | `Fill` | `Ugui.Image`, `NineSlice("…/iron_panel_nobolt.png", 8)`, tint `(0.13, 0.11, 0.09)` |
| `Title` | `0, 1, 1, 1,  -32, -10,  -88, 26,  0.5, 1` | `Ugui.Text` 17 bold `HeaderInk`; insets 12 left, 76 right; y 10–36. On the crate panel, which has no Close, `0, -10,  -24, 26` |
| `CloseButton` | `1, 1, 1, 1,  -10, -8,  60, 24,  1, 1` | Management's plate button, `steampunk_button_exit.png`, tint `(0.35, 0.10, 0.10)`, "Close" 12 white. The pack panel's only: on the Crate screen that is the pair's top right corner, and it closes both (2026-12-15) |
| `Cap` | `0, 1, 1, 1,  0, -38,  -24, 18,  0.5, 1` | `Ugui.Text` 12 `DimInk`; y 38–56 |
| `LabelButton` (crate panel only) | `0, 1, 1, 1,  0, -78,  -24, 28,  0.5, 1` | plate button, `steampunk_button_blank.png`, tint `SelectedTab`, label 13 `SelectedTabLabel`; y 78–106 |
| `Feeds` (crate panel only) | `0, 1, 1, 1,  0, -56,  -24, 18,  0.5, 1` | `Ugui.Text` 12 `HeaderInk`, `DimInk` when no golem takes from it; y 56–74 (§9) |
| `Scroll`, crate panel | `0, 0, 1, 1,  0, -21,  -16, -186,  0.5, 0.5` | insets 8 left/right, 114 top, 72 bottom |
| `Scroll`, pack panel | `0, 0, 1, 1,  0, -6,  -16, -116,  0.5, 0.5` | insets 8, 64 top, 52 bottom; 72 bottom on the Crate screen (`0, 4,  -16, -136`) |
| `LabelPicker` (crate panel) | as the crate `Scroll` | replaces the list while open (§4.4) |
| `TakeAllButton` (crate panel) | `0, 0, 0, 0,  12, 12,  110, 30,  0, 0` | plate button, `steampunk_button_accept.png`, tint `(0.80, 0.62, 0.32)`, "Take all" 13 bold |
| `FillButton` (Crate screen's pack panel) | `1, 0, 1, 0,  -12, 12,  110, 30,  1, 0` | as Take all, "Fill" (§9) |
| `Status` (crate panel) | `0, 0, 1, 0,  0, 48,  -24, 18,  0.5, 0` | `Ugui.Text` 12 `HeaderInk`, the panel's full width, over Take all: "Moved 12 Scrap to your pack", or the refusal |
| `Summary` (pack panel) | `0, 0, 1, 0,  0, 12,  -24, 30,  0.5, 0` | `Ugui.Text` 12 `DimInk`: "7 goods · 100 of each". On the Crate screen `-61, 12,  -146, 30`, left of Fill |
| `Hint` (Crate screen's pack panel) | `0, 0, 1, 0,  0, 48,  -24, 18,  0.5, 0` | `Ugui.Text` 12 `DimInk`: "Click moves one · Right-click ten · Shift-click what fits" (inside the panel since 2026-12-15; it was under the pair) |

Inside `Scroll`: a `MarginContainer` (4 on each side), then a `VBoxContainer` "Content",
separation 2, as `ManagementScreen.ScrollList` builds them.

### 4.3 A row

A `Button` named "Row", `CustomMinimumSize (0, 30)`, `FocusMode.None`, with flat style boxes:
normal `RowTint` `(1, 1, 1, 0.035)`, hover `(1, 1, 1, 0.09)`, pressed `(0.85, 0.66, 0.32, 0.25)`.
Inside it, an `HBoxContainer` at `Fill` with offsets left 6, right -6, separation 6 (Management's
`RowLine`), holding in order:

| Child | Size | Content |
|---|---|---|
| `Icon` | `CustomMinimumSize (24, 24)`, `ShrinkCenter`, `KeepAspectCentered` | `ItemIcons.PathFor(good)`; the slot is drawn even without a sprite |
| `Name` | flex (`ExpandFill`) | `Ugui.Text` 13 `ItemNameInk` |
| `Needed` | fixed 46 | `Ugui.Text` 11 `HeaderInk`, "needed", right-aligned: shown on a pack row whose good some golem takes from the open crate (§9) |
| `Bar` | `(56, 8)`, `ShrinkCenter` | Management's `Bar(StockBar)`, capacity mode |
| `Quantity` | fixed 60 | `Ugui.Text` 13 bold, right-aligned; `FullFill` ink at or above the cap, else `QuantityInk` |

A row whose good can't move (`CanMove` false) draws its `Name` and `Icon` at 55 % alpha and keeps
its tooltip set to `Reason`; it still takes a click, and the click writes the refusal to `Status`,
so a refusal is always said where the player is looking. Message rows are a 30 px `Panel` with
`StyleBoxEmpty` and a 12 `DimInk` label.

### 4.4 The label picker

Opened by `LabelButton`, whose text becomes "Done" while it is open. Inside the `LabelPicker` rect:
a `ScrollContainer`, then a `GridContainer` with 2 columns, h separation 4 and v 2. Each option is a
172 × 30 `CheckBox`: the tick, a 22 px icon and the good's name (12, `ItemNameInk`); the first is
"Any goods". Width: 2 × 172 + 4 = 348, inside the 364 px rect. A press ticks or unticks, writes the
whole label to `Status` and leaves the picker open; Done or Escape closes it. (Until 2026-12-15 an
8-column grid of icons, where one press chose one good and closed it: §10.)

### 4.5 The Pack screen with a Post

Once the Post store holds anything, the pack panel's list gains a header row "Pneumatic Post"
(24 px, Management's `HeaderPlateTint`, 14 bold `HeaderInk`) after the pack's rows, and the
store's goods below it, read-only (no hover tint, no click). The store is reached at a Post crate.

### 4.6 Discard on the Pack screen (2026-11-26, the user's call)

The Pack screen can throw goods away. A **Discard** button sits at the right of the cap line,
under Close. Off, the rows ignore the mouse, with no hover tint (goods move at a crate). On, the button reads
**Done**, the hint reads "Click throws one away · Right-click ten · Shift-click all", and a row's click
throws one away, a right-click ten, Shift all of that good. **Undo** puts throws back (§9). A **Discard all** button shows at the right of the
summary while Discard is on: its first press asks (the button then reads **Empty pack?**, the hint
"Press Empty pack? to throw away everything you carry"), the second empties the pack. Each result is
the hint line ("Threw away 1 Coke"). Closing the screen turns Discard off.

Quick clicks must not throw away more than was asked for (2026-12-15):

- A press on Discard all within half a second of the last one (`DiscardAllPause`) does nothing, so
  a double-click only asks.
- A good that runs out while Discard is on keeps its row, at 0 and dimmed, until Discard is turned
  off or the pack is empty (`CrateScreenReadout.DiscardRows`). Otherwise the next good's row would
  move up under the pointer, or the pad's ring, and take the next click.

The pack only: the Post's rows stay read-only and crates are untouched. Goods thrown away publish
no `EventBus.Consumed` (2026-11-26): the overview's "goods spent" counts the factory's own work,
never the player's hands (`docs/supply-design.md` §4). A click on a good with none left reads
"No Coke left", and the hint says only what actually left the pack. The rules
are `CrateScreenReadout.Discard` and `DiscardAll` (`MachineStorageTests`). By pad, the ring reaches
Discard, Discard all and Undo; on a row, A throws one away, R1 ten and X all of it while Discard is on, and
otherwise A closes, as before.

## 5. The guide over these screens

`TutorialStep.Crate` (new, like `Workbench`) keeps the guide on show while the crate screen is
open, in its normal dock, which §4.1 leaves clear. Steps that set it: `smelt-feed`, `carrier-feed`
and `copper-depot` (`crates-design.md` §8). `TutorialPanel` reads `CrateScreen.IsOpen` beside its
Workbench check.

## 6. The `inventory` scenario

`Scripts/Scenarios/InventoryScenario.cs` (Sandbox), registered in `ScenarioRunner.Scenarios`.
Real key and mouse events (`Input.ParseInputEvent` without a flush; a tap held across a frame; a
control clicked a frame after the screen opened). It checks:

1. **Pack screen.** `I` away from any crate opens it; the HUD hides; `Screens.OpenCount` is 1; one
   row per good with an icon slot and "x/100"; `I` closes it, and so do `E` and Escape.
2. **Collect.** A depot placed through the build menu, its crate given 20 Scrap, the pack at 95:
   `E` at the depot leaves the pack at 100 and the crate at 15. The prompt then reads "pack full"
   and is `Unavailable`; a harvest at the Scrap stall is refused and the stall keeps its unit.
3. **Crate screen.** `I` at the depot opens it with both panels; the Workbench and Management are
   closed (`OpenCount` 1); the world prompt is hidden. The pair has one Close, which closes both,
   and the hint is inside the pack's panel, clear of its rows.
4. **Put and take.** With 30 Coke in the pack and none in the crate, Shift-clicking Coke moves all
   30; with 30 more in the pack and the crate at 48, a Shift-click moves 2 and the status says
   "Crate full of Coke"; a plain click on Coke in the crate moves exactly one, a right-click ten; Shift-clicking
   Scrap in the crate takes it back. After every click, crate + pack per good is unchanged.
5. **Label.** The picker lists "Any goods" first, ticked, and only goods the ledger has seen; ticking
   Copper Ore and Coke leaves it open with those two ticked, and Coke goes in; with Coke unticked the
   depot's `Labels` are Copper Ore, and the tile's endpoint is a `FilteredBufferEndpoint`.
   Then a Scrap click in the pack is refused "This crate is for Copper Ore" with nothing moved,
   while the Scrap already inside can still be taken out.
6. **Take all** empties what fits, as `E` does.
7. **Above the cap.** A pack restored at 140 Scrap shows "140/100", gives one Scrap to the crate on a click, and
   refuses to take any back until it is under 100.
8. **Mast and Post.** At a Freight Mast the label button is disabled; at a Post crate the left
   panel is titled "Pneumatic Post" and moves into the shared store; the Pack screen then lists the
   store under the pack.
9. **Demolition.** With the pack full of Scrap, X on a crate holding Scrap is refused with "pack
   full of Scrap" and the crate stands, though the Post has room: a refund goes into the pack
   only (`crates-design.md` §0.8). After emptying the pack, the same click refunds cost and
   contents exactly.
10. **The guide's dock.** On `smelt-feed`, with the crate screen open, the guide's plate rect does
    not overlap either panel's rect.
11. **Boiler.** [I] at a boiler over the pack's cap takes a packful, and it then demolishes.
12. **Discard.** A pack row ignores the mouse and a click on it moves nothing; with Discard on, a click throws one
    away and a Shift-click all of that good; a second Shift-click in the same place throws away
    nothing, the row still there at 0; a double-click on Discard all only asks, and a later press
    empties the pack and leaves the Post. Frames `screen-pack-discard`, `-gone` and `-all`. By pad,
    `gamepad-ui` presses X twice on a row.

    Undo then puts back the whole pack, and each throw before it; after a close and a reopen
    there is nothing to undo. Frame `screen-pack-undo`.
13. **Fill.** With a smelting Hauler taking from the depot, the Crate screen reads "Feeds Hauler #1:
    2 Scrap + 1 Coke" and marks both in the pack; Fill puts in 50 Scrap and all the Coke, and no
    Iron Plate. Frames `screen-crate-feeds` and `-filled`. By pad, `gamepad-ui` takes ten with R1,
    fills a labelled crate, and undoes a throw.

It writes nothing to disk. Frames for a look (`--write-movie`) are taken at steps 1, 4 and 5, since
a UI change is verified by looking at it (root `CLAUDE.md`).

## 7. What is deliberately not here

- **Drag and drop.** Clicks are enough for two lists; the Workbench's drag code stays the
  Workbench's.
- **Moving between two crates.** Goods go through the pack: collect from one, put into the other.
  A crate-to-crate move would be a remote store, which is the Post's job.
- **Sorting or searching.** Every good in the game fits one scrolling list; tier order is the sort.

## 8. Corrections from building it (2026-10-18)

Where the code differs from the spec above, and why.

1. **The readout is an instance, and it owns the clicks.** `SandboxWorld.Inventory` is a
   `CrateScreenReadout` over the pack and the ledger: `CrateRows`/`PackRows`, `Take`/`Put`/`TakeAll`
   (each returns the status line), `LabelOptions` and `SetLabel`. `Rows(side, plan, emptyMessage)`
   takes a `Func<string, TransferResult>` rather than a `movable` count, so a row's `Reason` is the
   real refusal: `CrateTransfer.PlanTake`/`PlanPut` are the dry runs `Take`/`Put` now execute. No
   separate test asserts the deposit's return; the conservation asserts in `CrateScreenReadoutTests`
   and the scenario would catch a refused deposit.
2. **A move cut short says why.** "Moved 2 Coke into the crate · Crate full of Coke" (check 4 reads
   the second half); a whole move reads "Moved 30 Coke into the crate" or "... to your pack".
3. **`copper-depot` sets `crate: true`**, and its text says "press I and choose Copper Ore for its
   label", since E collects. `smelt-feed` and `carrier-feed` came with the guide rewrite (step 5)
   and set it too; check 10 now runs on `smelt-feed`, as §6 says.
4. **The Post waits for crates-design §10.** **Since built:** `CrateScreenReadout.PostRows()` gives
   §4.5's rows, which `InventoryPanel.Render` draws under a header and keeps in their own lookup
   (`PackScreen.PostRows`), since a good can be in both; check 8's Post half runs two Post crates.
   As first written: §4.5's Post rows and check 8's Post half are not built;
   `CrateScreenReadout.Title`/`CapLine` already name a crate that doesn't own its buffer "Pneumatic
   Post" (tested).
5. **Take all uses `steampunk_button_blank.png`**, tinted as specified. 9-sliced, the accept
   sprite's tick stretched into a stroke through the words (seen in the frames).
6. **The picker's grid sits in an 8 px left, 4 px top margin**, so the 348 px grid is centred in its
   364 px rect and level with the rows.
7. **The Pack screen's rows are only shown**: no hover tint and no click, since nothing moves from
   there.
8. **Shift is read from the click itself** (`InputEventMouseButton.ShiftPressed`, through the row's
   `GuiInput`), so a scenario's Shift-click is a real one.
9. **E that closes a screen stops there.** A screen closes on E in its `_UnhandledInput`, before
   `PlayerNode._Process` polls E that frame; the player node now ignores E for the frame after a
   screen was open, or closing the crate screen collected the crate (the construction panel had the
   same hole).
10. **The prompt hides for any registered screen** (crates-design §6.7): `PlayerInteractor` asks
    `SandboxWorld.Screens.AnyOpen` as well as the three named screens. At a crate in reach the
    prompt ends "· [I] open".
11. **Check 2's depot is placed through `BuildModeController`**, as the `interact` scenario's is;
    the `build` scenario covers the menu.
12. **Click and Shift-click swapped** (user, 2026-10-18; §2.1): a click moves one, Shift-click all
    that fits, as in Factorio and Satisfactory. The hint, the guide's `smelt-feed` text, the
    `inventory` scenario's checks 4, 7 and 8 and the playtest script changed with it.

## 9. Feeding a crate, and second thoughts (2026-12-15)

The user asked how the inventory could be better and took all five proposals. Emptying a crate was
one press; filling one meant remembering the recipe and Shift-clicking each good.

1. **Fill**, at the pack panel's corner as Take all is at the crate's. It puts in all that fits of
   the goods the crate is for (`CrateScreenReadout.Fill`), the first of these that applies:
   - at the City Office or a Golem Foundry, what it still takes;
   - a labelled crate's goods;
   - what the golems taking from the crate need;
   - more of what the crate already holds.

   An empty crate nobody takes from says "No golem takes from it yet: click a good to put it in";
   one a golem takes anything from, "It takes any goods: click one to put it in". An office or
   Foundry that takes nothing the pack holds says why, as a row's click would.
   A good the crate is left without is named: "Moved 30 Scrap into the crate · No Coke in your
   pack".
2. **Whom it feeds.** Under the cap line: "Feeds Hauler #1: 2 Scrap + 1 Coke". Two golems are both
   named while their goods are two or fewer; more golems are counted ("Feeds 3 golems: Scrap,
   Coke, Iron Plate"), and a list of several golems' goods, or of more than two, has no counts, so
   that it fits. With none: "No golem takes from it". Their goods read "needed" in the pack's list,
   a word and not only a colour, unless the crate's label keeps them out. The golems are `StallFactsProbe.TakersFrom(store)`, the index the
   grey and red moods already use, so every Post crate answers for the whole Post; what each takes
   is `GolemIntake.Of(program)`: its typed Hauls at their batch, and for an untyped one the
   recipes' inputs for every run (a Repeat's too), or "any goods" with no recipe. An intake crate has no such line: its cap line
   says what it takes.
3. **The pack's count in the popup.** A gain that lands in the pack reads "+12 Scrap · 57/100"
   (`YieldPopupText.IntoPack`): a harvest, a collect (a good a line), a hand-cranked craft and Coke
   taken from a machine. There is still no pack readout on the HUD.
4. **Ten at a time.** A right-click on a row moves ten, or what there is, on both screens, and
   throws ten away while discarding. By pad, **R1**.
5. **Undo for Discard.** Once something is thrown away, **Undo** sits left of Discard all until the
   screen closes, and puts back the last press, then the one before it. Closing the screen, or
   loading a save, forgets them. It greys rather than going when nothing is left: the pad's ring
   would otherwise fall from it onto a row, where the next press throws a good away. It never fills
   the pack past its cap, except to give an overfull pack (§0.2) back what it held. It writes with
   `StorageBuffer.RestoreQuantity`, not a deposit: nothing flowed. Discard all still asks first;
   whether it needs to, now, is for the playtest.

The guide still teaches Shift-click at `smelt-feed`, before the smelter stands at the crate, so
Fill would have nothing to go by; `work-smelter` then names Fill for topping it up.

## 10. Labels with several goods (2026-12-15)

The user asked for checkboxes, so that one crate can be for several goods. Until then a crate
feeding a two-input recipe could not be labelled at all.

- **The label is a set.** `ICrate.Labels`, each good once and in tier order
  (`DepotFilterOptions.Normalise`); empty means any goods. "Any goods" takes every tick off, and
  unticking the last good comes to the same.
- **Golems** put in any labelled good and take out any labelled good. An untyped Haul takes the
  first one held, in tier order. A push stalls as "takes only Scrap, Coke" when it carries none of
  them, and as full when it carries one that has no room. One labelled good at its cap never blocks
  another.
- **Reading it:** up to three goods are named; more read "Scrap, Coke and 4 more". Fill on a
  labelled crate puts in all its goods, and counts those still missing when there are over two.
- **A label that keeps out what a golem needs** is said where "Feeds" would be: "Hauler #1 needs
  Coke: not on the label". A Post crate's line keeps to its own label's goods instead, since
  another Post crate may serve that golem.
- **Saves** hold `depotLabels`. A save from before has `depotFilterItemType`, one good, still read.
- **The guide** accepts any label that includes Copper Ore at `copper-depot`.
- **By pad** the ring steps along the checklist's rows (`PadFocus`): the wide label button above was
  nearer on screen than the next column.
