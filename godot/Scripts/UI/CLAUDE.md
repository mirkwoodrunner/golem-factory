Folder rules for full screens and UI layout. The root `CLAUDE.md` has the project overview, commands and settled rules.
Paths here are relative to `godot/` unless they say otherwise. The screens' Core side
(`ScreenCoordinator`, `CrateScreenReadout`) is in `Core/UI/`.

# The HUD's look

**Every HUD plate, button and title comes from `HudStyle`**, and every ink from Core's `HudColours`, whose
test holds it at 4.5:1 against what is behind it (`docs/hud-design.md` §3, §4). A title, a time or a count
is `HudStyle.Title`, in Jersey 10 at 19 px. The font drops strokes at any other size. A sentence is in the
project font at `HudStyle.SentenceSize` (13 px) or more. A new plate joins `HudOverlay.Pieces`, or the
`hud` scenario doesn't check that it's clear of the others.

**A wrapped label's height is the one measured at its last width, and no label can be made shorter
than its last text.** Size one with `HudStyle.HeightAt(label, width)`, which does both in the right
order. `HudStyle.WidthOf` measures a line.

# The instruments (top left and centre)

`HudSteamDial`, `HudClock` and `HudAlerts` draw what Core's `SteamGaugeUtility`, `ClockReadout` and
`AlertsStrip` say. The clock's hands tell the city's hour (`DayCycle`), not how long the factory has run. Their hands are `ShaderRect.Hands`: a node sets a turn, and only when it changes. **What
hangs under the clock asks `HudAlerts.Bottom`:** the tick's plate, the Docks' sign and the top of the guide
arrow's field.

# The pack glance (bottom left)

`HudPack` draws what Core's `PackGlance` picks. **It reads the pack alone**, where the rack, the held
tool's plate and the guide ask the wallet, which counts the Post too. Don't colour its counts as short.

# The city's column (top right)

`HudColumn` stacks the tower's card, the contract and the golem order, each an `IHudPiece`: a plate
that draws itself and returns how tall it is, 0 with nothing to say. The guide's plate, on a layer
above the HUD's, docks at `HudColumn.Bottom`. A piece added to the column joins its list, or the guide
covers it. What each says is Core's (`TowerCard`, `ContractText`, `GolemOrderText`, `StepProgress`).

It's laid out by hand, so nothing but `HudCheck` (the `hud` scenario) stops one text from being drawn
over another. A scenario that checks a piece brings the guide back first and asks
`StepScenario.GuideOverColumn`: a covered line still has the right text.

# The tool rack (bottom centre)

`BuildMenuNode` is the rack: a tile is its key and `PlaceableEntry.ToolPicture`, dimmed while
`SandboxWorld.Wallet` can't pay. The copy tool's tile is on a plate beside it (`CopyPlate`). `HudHeldTool`, the plate over it, says Core's `HeldTool`. **Nothing is at
a fixed height over the rack:** the plate comes and goes, so a panel above it asks
`BuildMenuNode.Top`, and what must clear the bench's panel too asks `HandCrankPanelNode.Top`. The
column's fullest state ends 4 px over the rack: a taller piece in either fails the `hud` scenario.

# The one text field

A kept layout's name (`ManagementScreen.Layouts.cs`). A focused `LineEdit` takes key events before any
`_UnhandledInput`, but a screen's `_Input` runs first, so what ends the typing (Escape, Tab, a click elsewhere) is handled
there. Its row is updated in place, never rebuilt, or the button the player clicked next is gone before it's pressed.
A key that opens a field is still down: its echo is swallowed.

# Screens and the player's hands

**The player's hands are Core's `PlayerInteractor`** (`SandboxWorld.Interactor`). `PlayerNode`
only feeds it the position and the keys. A full screen implements `IClosableScreen` and registers
with `SandboxWorld.Screens`; while one is open the player stays still, the HUD hides, and the world
prompt hides (nodes ask `ModalScreens.AnyOpen`, the interactor `Screens.AnyOpen`: one list). A new
screen gets that for free. A screen closes on E in its own `_UnhandledInput`, so `PlayerNode`
ignores E for the frame after a screen was open; otherwise the closing press reached the world.

**Full screens report to `SandboxWorld.Screens`** (`ScreenCoordinator`). Implement
`IClosableScreen`, `Register` in `_Ready`, and call `Screens.Opening(this)` in `Open`; every
other screen closes. Don't hand-close siblings. That's the bug class the coordinator replaced.

**Screens are laid out with `Scripts/UI/Ugui.cs`**, in the numbers of the Unity prefabs they
were transcribed from (those prefabs are in git history at `unity-final`). `Ugui.Place` takes
a RectTransform's anchorMin/anchorMax/anchoredPosition/sizeDelta/pivot, with Unity's anchors
(y up). `Ugui.Image` gives a 9-sliced, tinted plate whose tint stays off its children.
`Ugui.Text` is a single-line TMP-style label. To change a screen, work from its existing
numbers; don't eyeball a layout. **A control has no size until the frame
after it's built**, so a scenario must not click something in the same step that opened it.

**A screen by pad** (`docs/steam-deck-design.md` D6) uses `PadFocus`: list the stops each frame
(kind, index, control, and the scrolling list a stop is in) and act on `Current`. Not Godot's
focus, which a rebuild from data drops. While the screen is open, mark every joypad event handled
in its `_Input` and read the pad by polling, or LB steps the build menu and the d-pad zooms the
camera behind it. Which device is in use is noted from the window (`InputDeviceNode`), before any
`_Input`, so marking them handled doesn't hide the pad from it. The A, E or Y that opened it is still "just pressed" in the frame it opens, so
its buttons wait a frame. The pad's A presses the stop, so it must not also close the screen; B
closes. See `WorkbenchScreen.Pad.cs`, `ConstructionPanelNode.Pad.cs`, `CrateScreen.Pad.cs`; a
screen of ordinary controls uses `PadFocus.ControlsIn`, `Press` and `StepSlider`
(`ManagementScreen.Pad.cs`). A screen with its own selection (the title) reads the pad by
polling with `PadFocus.DirectionRepeat`: acting on the stick's events steps once per motion
event.

**A list that redraws as the world moves updates its rows in place** (`InventoryPanel`,
Management's Inventory tab): when the same things are listed in the same order, rewrite their
text, bars and dimming; when the list changes, keep each surviving thing's row. Rebuilding every
row, on each open and each change, cost about a millisecond a row and was the screens' slow
first frame (`docs/steam-deck-design.md` D8). Check it with `--frame-watch`, and never print
from the code you're timing: a print on Windows costs milliseconds.

The Pack and Crate screens' rules (`SandboxWorld.Inventory`) are in
`godot/Core/Economy/CLAUDE.md`; hover's card is in `godot/Core/Golems/CLAUDE.md`.
