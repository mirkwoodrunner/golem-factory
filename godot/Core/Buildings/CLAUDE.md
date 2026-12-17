Folder rules for buildings, demolition and the wrecking bar. The root `CLAUDE.md` has the project overview, commands and settled rules.
Paths here are relative to `godot/` unless they say otherwise. `BuildModeController` and
`BuildDragPath` are in `Core/Player/`; buildings are drawn in `Scripts/Buildings/`.

# Buildings

Buildings are Core `PlaceableBuilding`s. Godot draws them in `Scripts/Buildings/BuildingsLayer`,
one `BuildingView` each, by listening to `BuildingPlaced`, `BuildingRemoved` and
`ConnectedShapesChanged`. Don't give a building its own scene with logic in it.

# Building, demolition and the wrecking bar

- **Demolition refunds the full cost. This is a settled design call**: the game is cozy, so
  placing and reorganising must not be punitive. Do not reintroduce a salvage fraction as
  "balance". Three rules keep it honest:
  - **Only what the player paid for**: the price is gated on `PlaceableBuilding.IsRuntimePlaced`.
    (What a building *holds* comes back whoever built it.)
  - **Only a player's own click**: `ClearRuntimePlacedBuildings` (a load) passes `refund: false`,
    or save/load/save/load is an infinite duplicator.
  - **Never destroy what it cannot hand back**: `RefundWouldFit` is asked before teardown.
- **The two tools are exclusive in both directions**: entering demolish puts the placeable
  down, and picking a placeable puts the wrecking bar down. The invariant lives on
  `BuildModeController`, not on any menu.
- **The wrecking bar takes golems too** (`IGolemDismantler`), refunding chassis and cargo
  (`GolemDismantleRules`). **A click takes a golem; a drag never does**, because a refund can't
  restore a program, and undo reaches only the last 20 steps. A golem the player is carrying is refused.
- **Selling a golem to the city** (`TrySellGolem`, docs/golem-sales-design.md §2.1) shares the
  dismantle's teardown but pays back the cargo only: the city's order pays for the chassis. It
  takes a carried golem (that is how it reaches the office) and refuses one nobody built.
- **A Golem Foundry** (`PlaceableGolemFoundry`) is a crate the rules already know, an
  `IIntakeCrate` owning its buffer, so saving, refunds and the Crate screen need nothing new; its
  build under way is saved on its `BuildingEntry` and refunded on demolition.
- **Undo is `Player/BuildHistory`** (docs/layouts-design.md §4), on `BuildModeController.History`. It goes
  through the same demolition, charge and station as a click, so it can't make goods. A new way for the player to
  build or remove something notes it there; a load, the kit and an undo itself never do. What stands is
  copied by `Layouts/BuildingCopy` and `Layouts/GolemCopy`: a new setting the player gives a building
  joins its copy as well as its save entry.
- **An outline (`Layouts/LayoutOutlines`, on `BuildModeController.Outlines`) is only a drawing**: in no grid, and nothing
  may treat it as a building. A new way to put something on a tile calls `Outlines.Built`, or an outline is left under it.
- **Building or removing many pieces as one act goes through `BuildModeController.Batch`**: belt links, every belt's and
  pipe's shape and the interactor's snapshot then run once, at its end. Run for each piece, they cost the square of the factory.
- **Golems are NOT `GridMap` occupants**; only buildings are. Anything asking "what stands
  here" scans for golems (`TryFindGolemAt`). There is no golem-by-cell registry.
- **Click-and-drag lays a run that points along itself** (`Player/BuildDragPath`, orthogonal,
  axis-first). Which placeables drag is a per-prefab flag, `IsDragPlaceable`. **A drag is not a
  click**: it never demolishes. It stops at an obstruction rather than skipping it, and
  wiggling back over the run re-anchors without re-facing. The wrecking bar's drag needs no
  flag, never stops at an empty cell, and never takes a golem.
- **A belt and a steam pipe can share a tile** (`World/PipeCrossingRules`, docs/crossings-design.md): the belt is
  the `GridMap` occupant and the pipe is in `_pipesUnder`. So `Buildings` can hold two on one cell: to find
  one there, ask for its part or its key too. Steam crosses the belt and never runs along it.
- **A belt's and a pipe's picture is derived from its links**, never the other way round
  (`World/BeltShapeRules`, `Steam/PipeShapeRules` beside the routing rules). A steam pipe has
  no facing; R only orients an isolated stub.

Crate demolition and refunds into the pack are in `godot/Core/Economy/CLAUDE.md`; the Clock
Tower fixture is in `godot/Core/ClockTower/CLAUDE.md`.
