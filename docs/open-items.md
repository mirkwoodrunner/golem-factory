# Golem Factory: open items

The backlog for the Godot game. The current state and what's next are in
`docs/roadmap.md`, under "Next session: start here". The Unity-era backlog, with
the reasoning behind every item it closed, is `docs/history/open-items-unity.md`.

Everything the progression design specifies is built (`docs/progression-design.md`), and no node
on the Ledger is flagged as planned. What is left needs a person, a decision, or is polish.

## 1. Needs a person in front of the running game

`testscript/phase-1-playtest.md` runs it; the guide writes the report (timings, frame rate, errors).
It no longer asks questions (cleared 2026-11-21), so the script's questions are asked by hand.

| What | Why only play can answer it |
|---|---|
| **The boiler fuel ratio** | 3 Coke/min per working golem. progression-design §12: "mis-tuned, this becomes a coal simulator." |
| **The manual era** | Budgeted at 12-15 minutes. The guide's step timings now measure it. |
| **Whether the Workbench still decides anything** | Recipes and chassis fix most of a program; the Haul good and batch dials are what's left to choose. |
| **Whether the market is an economy or a toll booth** | Carts trickle and are upgraded for a price (`supply-design.md`); the playtest asks `carts` and `carts-late`. |
| **Marked tiles** | The guide marks where to build. Do they help, or get in the way? Decides round 3 (below). |
| **The carry outline** | Is it clear where a carried golem will land? |
| **Grey for waiting, red for stuck** | Built in Phase 2 (`docs/onboarding-feedback-design.md` §3). `testscript/phase-2-playtest.md` asks whether players can tell them apart. |
| **Chapters 1–4 in under 15 minutes** | Phase 2's "Done when". Played instantly, they took 7:58 of game time, 7:02 of it at the bench, and chapter 2 4:15 of its 4:30 budget; 4:22 as of 2026-12-15 (chapter 2: 0:56) (`ChaptersOneToFourFloorTests`). Real runs took 17:55, 15:45 and 13:23 (`testscript/phase-2-playtest.md`). Only a new player can say whether the rest fits. |
| **The human playtests of Phase 1 and Phase 2** | Neither has been run with a player known to be new; this project's own reports hold three full runs of chapters 1–4, players not recorded. `testscript/phase-2-playtest.md` first, with a player who has never played; then `testscript/phase-1-playtest.md`. |
| **Every invented number** | Listed at the end of the playtest script. None has been felt. |

## 2. Decisions waiting on the playtest

- **Round 3 of the marked-tile plan** is merged (#54): the later chapters' tiles follow where
  the player actually built, instead of fixed offsets from the stalls. Following the marks plays
  the same either way. Rounds 1 and 2 are merged too: pipe steps accept any working route, and
  the guide says what is in the way of a marked tile.
- **Crates** (`docs/crates-design.md`) are built (Phase 1): each depot is a crate of its own,
  the player carries a capped pack, and the Pneumatic Post is the shared store. Its "Done when"
  is pinned in Core (`LayoutMattersTests`; numbers in `docs/roadmap.md`, Phase 1). So are pack
  upgrades (`docs/pack-upgrades-design.md`, 100 to 250) and Floor Expansion's six authored
  prices (`PriceReachTests`). **The human playtest of `testscript/phase-1-playtest.md` has not
  been run.** It judges whether a bad layout reads as visibly worse in play, not only in the
  numbers, and whether the pack upgrade and the dearer extensions read as worth it. Phase 3's
  tuning sets the final prices.
- **Whether the Overclocker has an identity** beyond more slots: one exclusive card (`Repeat`)
  and the same dials. Decided after a full playthrough (`docs/roadmap.md`, decision 7).
- **Built in Phase 3 (`onboarding-feedback-design.md` §17): a feeder asleep on a trigger that
  never fires reads as feeding, and the waiting golem's hover card names it.**
  An Interval core set very long, or a Signal nobody sends, still counts as feeding the crate in
  front of it, so the golem behind reads grey (`onboarding-feedback-design.md` §16). The probe
  can't know a trigger will never fire without simulating it. **Recommended:** leave the rule,
  and have a waiting golem's hover card name its feeder ("Waiting for Scrap · Scavenger #1
  brings it"), so the player can follow the chain to the sleeper.

## 3. Known gaps

- **A Slag Heap or Scrap Recycler could hold more Coke than a pack: closed 2026-11-26.** The user
  decided a machine always holds less than the pack. Both now hold 50 Coke, a crate's size, and a
  golem bringing more stalls as at a full crate (`MachineStorageTests`). Both now take Coke by hand
  as a boiler does (`ICokeHolder`): [E] loads it from the pack, [I] takes it back, so one from an
  old save over the base pack can be emptied and demolished. The prompt's verb is "Fuel" with the
  machine's name after it; it read "Fuel Boiler Boiler" before.
- **The boiler held exactly a base pack: closed 2026-11-26.** The user's call: 80 Coke, under the
  100 pack, four 20-Coke hand-loads (`tuning-data-spec.md`). Placed boilers start at 0, so the
  chapter floors didn't move.
- **A Slag Heap's Coke wasn't saved: closed 2026-11-26.** A load restarted every heap empty, so it
  refused Slag and its smelter stalled. `BuildingEntry.heapCokeStock` and `heapPendingSlag` keep
  it now; an older save's heaps still start empty.

- **Old saves resume the guide a few steps off.** Saves from before the guide stored its step by
  id (#49), or its golems' roles (#52), fall back to the step's index and to build order. A fresh
  game is unaffected.
- **A Clock Tower placed by hand in a save from before #47 is not rebuilt.** The tower is a
  fixture in the town square now; such a save restarts it at stage 1.
- **After a load mid-stage, the tower's starved alarm showed briefly: closed 2026-11-26.** The
  supply meters are saved now (`ClockTowerSite.CaptureMeters`, for the tower and the civic works),
  so a working line's meter is still up after a load and a broken one drains and raises the
  alarm, as it would have without the save. The delivery windows still restart, so the rate (and
  progress) rebuilds over the first minute.
- **The Ledger's golem estimates were hand-written: closed 2026-10-22.** The user decided to
  drop them. The stage lines no longer say "~63 golems", "~72" or "~96", and phase VI reads
  "Four rate-scaled stages"; `NoLedgerText_EstimatesAGolemCount` keeps them out
  (`tuning-data-spec.md` §19.3).
- **The guide's smelter and carrier plans were static: closed 2026-10-22.** The user decided to
  build them from the data. `TutorialGuide` builds the iron Presser's, the coker's, the
  smelter's and the carrier's plans per world from the loaded recipes (R2, R1, R4) and the Slag
  Heap's ratio, now `slagPerCoke` in `placeables.json`. The hint, the kit and the step texts
  follow a retune (`TheGuidesPlans_FollowARetunedRecipeAndHeap_InTheHintTheKitAndTheCheck`).
  `Matches` still reads no batch, so older saves still count (`tuning-data-spec.md` §19.3).
- **A partial Haul could jam an Assemble for good: closed 2026-10-19.** The user decided a Haul
  collects into the golem until it holds its batch, showing "5/10 Scrap", and never takes more
  than a batch (`docs/onboarding-feedback-design.md` §13). An Assemble now only runs on full
  batches.
- **The Workbench hint's free-play fallback is tested only in Core.** Without a guide plan, a
  bare golem gets STEP 1, then the lever framed (TRIGGER went with the trigger slot, 2026-11-19), and a programmed golem nothing
  (`WorkbenchHintTests`). No scenario draws it on screen: the `workbench` scenario's golem is the
  guide's, so it sees the plan's hint (`onboarding-feedback-design.md` §8).
- **The full-run floor jumps by minutes when a price moves a little.** `FullRunFloorTests`
  measures chapter 8 at 23:05 with the Aether-Hauler at 20 Iron Plate + 10 Gear, 22:57 at
  36 + 18, 31:11 at 34 + 17 (over its 30:00 ceiling) and 30:01 at 32 + 16. `FloorPlayer` adds
  lines greedily: another line for a good once the request in hand is 40 a line or more
  (one-input goods), or once 45 s have passed in the call, and that 45 s includes time spent
  earning inputs in nested calls. So a small price change reorders which lines are built when.
  Counting only the call's own waiting was tried in the Phase 3 review and didn't smooth it:
  the jumps moved (chapter 10 then failed at 30 + 15 to 34 + 17, and steps timed out at
  10 + 5 and 24 + 12). A steady floor needs a player who plans its lines for a rate, which is
  a redesign. Until then, check a retune against neighbouring prices too, as tuning-data-spec
  §18 correction 10 did.
- **The guide plate flashed over the vault for a frame as the Workbench opened: closed
  2026-12-15.** Only when something opened the Workbench after the panel had run its frame, as a
  scenario's own call does; [E] at a golem and the station's click already docked in time. The
  panel now runs last in the frame, whatever opens the screen, and `GuidePlateWatch` looks at
  every frame of it (`tutorial`, `guide-ahead`).
- **The guide's "Shortcut: 5." was gone for the keyboard too: closed 2026-12-15.** Taking it away
  for the pad (2026-11-10) dropped the check with it, so no build step named its key.
- **An empty labelled crate reported `BeltEmpty`: closed in Phase 2.** `GolemEntity.EmptyReasonFor`
  now reads a `FilteredBufferEndpoint` as `BufferEmpty`, so both crates say "no input in
  Crate(3,4)".

- **The guide's plate covered the contract and golem order lines: closed 2026-12-15.** It docked at a fixed height, over
  both lines and on a higher layer, so from chapter 5 neither could be read while the guide was open. It now docks
  under whichever of them shows (`HudColumn.Bottom`). `contracts` and `golem-sales` had missed it: both put the guide
  away first, and checked the lines' text, not that they could be seen. They now bring it back and check.
- **The guide's red note hung over the card vault: closed 2026-12-15.** When the smelter's crate ran dry while the
  player programmed the chapter's other Hauler, the note was as wide as the HUD's column and left the chassis rack on
  its right. It's as wide as the guide now (`tutorial`).
- **Three places counted only the pack toward a price: closed 2026-12-15.** Building, the bench and the station charge the
  pack and the Pneumatic Post. The build menu's card, the bench's "need 2 more" and the guide's counts read the pack
  alone, so the card said "short 30 Scrap, 10 Iron Plate" for a Boiler that then went up, paid from the Post. In
  Creative the card called a free Freight Mast short, since its 120 Iron Plate is more than a pack holds. All three
  now ask the wallet (`build`, `creative`, `interact` and the Core tests).
- **UI scale can't go above 1 on a 1280 x 720 or 1280 x 800 screen.** Every screen is laid out in
  fixed pixels for a 1280 x 720 canvas, so the scale is capped where it would cut a screen off
  (`menus-design.md` §4, call 6). Bigger text on the Steam Deck (`steam-deck-design.md` D3) needs
  the screens to reflow first.
- **"7 resources still in use at exit": closed 2026-11-26.** Traced with `--verbose` to the
  sounds: loops still playing, C#'s references to the loaded sounds, and playbacks the audio thread
  hadn't let go of. `AudioNode` lets go of all of them as it leaves, and every quit goes through
  `AudioNode.Quit`, which stops the sound and waits 100 ms for the audio thread first.
- **A crash at exit after playing by pad: closed 2026-12-15.** Pad input events left for .NET to
  collect during shutdown crashed it ("Leaked unsafe reference"), depending on when the collector
  last ran: 10 of 20 `gamepad` runs on one build, none on the one before. `AudioNode.Quit` now
  collects before quitting; 0 of 30 since.
- **The `build` scenario threw on its Gear check and still passed: closed 2026-11-26.** It tracked
  four goods by name, so the Presser's Gear price threw `KeyNotFoundException` and that step's
  checks went unmade. It now tracks every good any price names, from the data. And a step that
  throws now fails its scenario (`ScenarioRunner`), so this can't pass silently again. No other
  scenario threw.
- **No scenario flew a Zeppelin between the workshop and the Docks: closed 2026-12-15.** `docks`
  now flies Coke from the Docks to a mast in the workshop, and again after a load.
- **The golem cap stays 112** with the Docks (`performance-report-endless.md` §5). At 128 and 144 a
  single frame passed 33.3 ms in some runs. Garbage collections, shortened 2026-12-15, are the
  likely cause: one run at 128 since then had none over. But its `hover` p95 was 17.1 ms, over
  budget, with other programs on 2.2 cores. Measure on a quiet PC before raising the cap. A render
  pass (batched belt cargo and buildings) is the next gain, not more rules.
- **The `perf` scenario's lighting check swung: closed 2026-12-15.** It read +2.86 ms on one windowed
  run and +0.4 ms on the next, then from +0.6 to just over +1.0 ms in one day's runs, failing one of
  them. It compared two phases' p95s, which move with what else the PC is doing. It now compares
  medians: +0.38 ms at 96 golems, +0.40 at 128.

## 4. Polish, none of it blocking

- **Discarding from the pack: built 2026-11-26** (the user's call). The Pack screen's Discard
  throws one good away, Shift all of it, and Discard all empties the pack after asking once
  (`inventory-screens-design.md` §4.6). A double-click on it only asks, and a good that runs out
  keeps its row (2026-12-15). Undo puts throws back until the screen closes (2026-12-15, §9). Not
  yet played: whether players find Discard, and whether Discard all still needs to ask now that
  Undo is there. Pack rows take the mouse only while Discard is on.
- **Feeding a crate: built 2026-12-15** (`inventory-screens-design.md` §9): Fill, whom a crate
  feeds, the pack's count in the gain popup, and a right-click (R1) for ten. Not yet played:
  whether players find Fill, and whether the popup's count is enough without a pack readout on the
  HUD.

- **The art is placeholder** throughout, and the Workbench's lever housing, display face and
  card faces most of all. The City Office, the civic works' site, the Docks' gate and water and
  the Golem Foundry are generated placeholders, the user's to commission. If the works get art, their
  blueprints on the HUD follow it (`generate_hud_art.py`).
- **The Inventory tab's order: closed 2026-11-19.** The pack first, then the Post, then crates in
  cell order (`crates-design.md` §4.7), then masts and any other buffer.
- **The side-by-side screens: closed 2026-12-15.** The Crate screen's hint is inside the pack's
  panel, and the pair has one Close, at its top right (`inventory-screens-design.md` §4.2).
- ~~**`PriceReachTests` doesn't check the Hand-Crank Bench's recipe inputs** (or the boiler's
  hand-load).~~ Closed in Phase 3: both are on the price list (`PriceList`,
  `docs/tuning-data-spec.md` §15.2).
- **`Straining`**, the only predictive mood (9 of 12 units held): on hover only since Phase 2
  (`docs/roadmap.md`, decision 6; `onboarding-feedback-design.md` §4.4). The playtest's
  `straining` question asks whether anyone missed a warning.
- **The `hover` scenario's windowed flake: closed** (2026-10-31). Not timing: `StreetFixture`
  warped the OS cursor as well as sending its own motion event, and windowed the OS's event
  came a frame later somewhere else, putting the hover back on the last golem (it failed 5 of
  5 windowed runs, at different steps). The fixture now sends the motion event alone; `hover`
  passed 4 of 4 windowed, and `moods` windowed and both headless.
- **A first-launch hitch:** the first windowed `perf` run after a clean rebuild had one 142 ms
  frame in its first phase; the immediate rerun's worst frame was 22.8 ms. Most likely a
  first-run cost (shader or pipeline compilation, a cold .NET JIT). A player's first launch
  may stutter once.

  **Measured, 2026-11-10** (`--frame-watch`; `docs/steam-deck-design.md` D8's "As built"):
  - **Fixed:** two first-event frames of about 60 ms (the pad phrasing's compiled regexes, and a
    desktop's virtual keyboard).
  - **Shrunk:** the JIT's share, by ReadyToRun on export.
  - **Closed, the same day:** the slow first opens of the Crate screen and of Management. The
    cost was every open rebuilding every row, and reloading its icons. Rows now update in
    place, and a good keeps its row. The export's worst frame in `gamepad-ui` is the Pack's
    first open after the scenario deposits all 24 goods at once, which play can't produce
    (`docs/steam-deck-design.md` D8).
- **The depot label picker: closed.** Built in Phase 1 on the crate screen
  (`docs/inventory-screens-design.md` §4.4), taught by step `copper-depot`; a checklist of
  several goods since 2026-12-15 (its §10).

## 5. Deliberate cuts

- **Gamepad and the Linux export are built** (`docs/steam-deck-design.md`; decisions in its §8, the
  machine side through D8 in its §7). What remains needs the owner's Deck (`roadmap.md`, "Resume
  here"). Roadmap decision 10's "mouse and keyboard first" was superseded by D1 (b).
- No player collision; the player walks through buildings and golems.
- A belt hands off only to another belt: getting goods into a depot needs a golem.
- `Refine` stays id-routed rather than spatial, so an untyped take can't grab the wrong input.
- **Demolition refunds in full, and patents are free.** Settled design calls, not cuts; see
  `CLAUDE.md`.
