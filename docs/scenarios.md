# Scenarios: what each one checks

The full catalogue of `godot/Scripts/Scenarios/`, moved out of that folder's `CLAUDE.md` on 2026-11-20 so it
isn't loaded into every session there. The folder's `CLAUDE.md` keeps a one-line table and the rules for
writing a scenario. Update this file when a scenario's checks change. Paths are relative to `godot/`.

- `world` (Sandbox): the shell matches `SandboxLayout`, its tint and seven sconces are
  `LightingRules`', every cart on the street (the starting Scrap cart) publishes its endpoint, and
  the player walks down the street and through the town square to its far kerb and back,
  with the camera following.
- `build` (Sandbox): every placeable placed through the real build menu and cursor with
  synthetic mouse and key events, then drag runs, Escape, and a demolition that restores the
  pack exactly. A row's hover card counts goods in the Pneumatic Post as well as the pack.
- `interact` (Sandbox): the player's `[E]`, hold-`[E]`, and `[G]` at the starting Scrap cart,
  the bench and the station, using real key and mouse events. Cranking the bench shows the
  Artificer's crank frame facing it and the bench's turning wheel; letting go stands. With one
  of the two goods a recipe takes in the Pneumatic Post, the bench's panel asks for one more.
- `golems` (Sandbox): every chassis built, and every `AppendageActionType` run on real steam:
  extract (from the Scrap cart, and a Coal cart added on its spot), haul, push, load, assemble
  plus repeat, refine, and freight. The station's first build takes the player's first name, and
  the Scrap fed to the belt line is all still on it at the end (both depots, both golems' hands,
  the belts), with some of it across. A golem out of steam
  must stall and wear its badge. Each boiler glows by `LightingRules.BoilerGlow`, and one
  run dry goes dark a frame later; every pipe wears its `_hot` picture exactly while it carries
  steam (`LightingRules.PipeHot`), so that boiler's run goes cold and a loose pipe never warms. Each golem draws its own chassis's frame for what it is doing,
  in its facing (`GolemFrames.Resolve`; the south base while a chassis has no frames).
- `golem-character` (Sandbox): golems with character (`docs/golem-character-design.md`), on the `moods` street with one of each chassis beside it. Over
  24 seconds a waiting Scavenger and each chassis with no program do their own habit, and the Presser's sigh puffs over its chimney. The stuck and the
  dark don't move a pixel, and one at work has no habit. The player
  walks past with D and A held, and the row blinks, hops and chirps in turn, once each. One given its first program with E and the lever chirps as the
  Workbench closes. A golem's record is on its hover card, at the Workbench (where it counts on) and on the Overview, whose hardest worker is clicked to
  go to it, and a stuck golem's card leaves it out. The golem is named at the Workbench by a click on the plate and typed keys (E and S type
  and do nothing else), Enter keeps it, Escape takes back a second try and leaves the bench open, the die rolls a list name, and a click away
  keeps what's typed. The name is then in the header, the hover card's title and the hardest worker. After a save and a load the record and the name are the same and they never all blink at once. With Reduced motion nothing sways and eyes still blink.
- `photo` (Sandbox): photo mode (`docs/photo-milestones-design.md` §1), on the `moods` street with a stuck golem. A depot is placed and P
  pressed: the HUD, the rack, the stuck golem's badge and the depot's cost popup go, and the corner marks and the keys come. D held for a
  second moves the view at least 80% of its speed and not the player, and the camera follows. Four wheel notches in reach one level closer
  than the game's Close. ] held turns the light to between 8 and 11 PM, the lamps lit, while the city's hour and the tower's hands stay where
  they were, and the keys name the picture's hour. B brings the badge back and takes it away. E takes the picture: windowed, the note reads
  "Taken · photo 1 · in Pictures/Golem Factory · H hang it on the wall", the flash shows, and the file in the scenario's own folder is the screen's size with no
  corner mark in it; headless, nothing is drawn, so the note says the photo couldn't be saved. Escape gives back the HUD, the hour and the
  camera on the player, and the factory ran all the while. Management's Photo button opens it and P closes it. By pad: Y brings the badges,
  L1 held turns the hour back, Up on the d-pad zooms in, A takes a picture and B leaves, and no build tool was taken up behind it.
  Windowed, it captures `photo-mode`, `photo-close`, `photo-night` and the picture as `photo-picture`.
  Then the milestones (§2): the street's golems were standing before the album began, so the first golem's milestone is marked as before
  it. Out on the street, S's record reaches 1,000 goods: the milestone passes with its caption, no id in it, and a note in the Overview,
  and nothing interrupts. Its picture waits a second under the roof; W held walks the player in, and windowed, the picture of the floor
  is written to the game's album folder beside the scenario's saves (headless: its place is ready). By the square, the Zeppelin recorded
  and the tower's first stage delivered: the stage passes, and the Docks open with the Zeppelin. Neither picture is taken during the
  tower's event; after it, the tower's and the Docks' are (headless: their places are ready). A save and a load keep the album's game
  and its pictures. Windowed, it captures `milestone-floor`, `milestone-tower` and `milestone-docks`, each the screen's shape and not one
  colour.
  Then the wall (§3): the milestones hang in the order they passed from the westmost place, none from before the album, and a frame is
  drawn for each, windowed with its picture in it. The first frame is y-sorted in front of its wall segment and behind the floor's top
  row, over its segment and on the brick, not the panelling. The player is put three rows below the first frame and walks north with W: the prompt
  reads "[E]  Look  -  " and the frame's caption, "Day 1 · " and its title. E opens its picture large: the HUD goes, the title and the
  detail are the frame's, the keys read "Left and Right another · 1 of 3 · Escape back", and windowed the picture is drawn. Tab, the wheel
  and Up on the d-pad reach nothing behind it: Management stays shut and the camera doesn't zoom. Right goes to
  the next frame east and Left twice round the wall to the last; Escape closes it. By pad, A opens it, A again changes nothing, Right on
  the d-pad steps and B closes it, and the camera never heard the d-pad. Photo mode takes another picture and the note offers the wall;
  headless there's no picture, so H hangs nothing. Windowed, H hangs it in the next free place, as "Your photo" with the day it was taken,
  copied into the album folder, the note says so and it can't be hung twice, and its frame shows its picture. The wall is then filled
  with photos to the places the milestones still to come keep, and a new photo's H closes photo mode and asks which photo it takes the
  place of, starting on photo 1 with the question over it. Right goes to photo 2, never a milestone; E takes it down and the new photo
  hangs in its place and is shown. A save and a load keep every frame in its place, drawn again with its picture. Windowed, it captures
  `wall` (the prompt under the first frame), `wall-view`, `wall-full` (the question) and `wall-whole` (the wall from the floor).
- `golem-motion` (Sandbox): every chassis at its signature verb on steam, side by side on the
  street and zoomed in, with stocks fed and drained so none stops. Each body must make its
  work motion (`Core/Golems/GolemWorkMotion`): the Presser stamps, the Overclocker stamps and
  glows, the Scavenger tugs at the Scrap cart, the Hauler heaves and lunges, the Zeppelin
  crouches and hops. Each also picks its stroke's three work frames (`Core/Golems/GolemFrames`),
  and a chassis with no frame files draws its south base throughout. It is also the fixture for
  capturing the motions with `--write-movie`.
- `workbench` (Sandbox): program a golem end to end through the Workbench with real mouse
  drags. Also covers socket highlights, the dial, failed drags leaving no orphans, Engage,
  Patent, and close/reopen. There is no TRIGGER socket and no logic core in the vault: the draft
  runs Always On. Its golem is the guide's first, so it checks the next-drag hint first: the frames on the vault card and the socket, real drags following them (a wrong card
  keeps the hint, and a drop on a filled socket replaces), the lever framed last, ENGAGE
  clearing it, and no frame without a drop changing the draft. Reopened on the engaged golem,
  the read head (`WorkbenchSession.ReadHeadRow`) is drawn on exactly the socket the golem is on,
  goes while a card dragged out makes the bench differ from what the golem runs, and comes back
  when it is put back; the tape and the header's gear are drawn by their shaders at their
  controls' sizes. Captures `critique-workbench`, `critique-workbench-head`.
- `management` (Sandbox): the HUD (alerts strip, pause and play; every sentence the strip can write for
  a stopped golem shows whole, and the clock's plate holds all its buttons), and Tab opening Management
  with the HUD and build menu hidden. Covers the Inventory icons, the tab exclusivity, an
  Workshop tab (the Assembly Line tab until 2026-11-21) with no Claim and a line counting the
  Ledger's cards, its `Pack:  ·  Post:` header, the Pack row's Upgrade (the Pack screen's cap line
  reads 150), two Extends planking and walling new rows (the second at 120 Scrap), Patents
  Load, the Ledger's plaques and recipe pane, R4's plaque wearing its CLAIM tag and the header
  counting the cards to claim, its Claim clicked into the vault (captured as `ledger-claim`), no
  drawn label holding an internal id, and one screen at a time.
- `save` (Sandbox): through the Save / Load tab, build, save, wreck everything, and load. The
  buildings, golems (with program and place) and pack must come back exactly, and two
  more rounds must change nothing. Then it extends the room after a save and loads, and the
  rows and back wall must go back, and a pack upgraded after a save loads back at the saved rung.
  It saves into Slot 1, so every save after the first and every load takes its second press.
  Writes only `user://scenario-saves`, never the player's saves.
- `tutorial` (Sandbox): the step-by-step guide's panel.
  - It opens on step 1, with the arrow pinned to the screen edge toward the Scrap cart and
    clear of the HUD bars.
  - Gathering advances it to "Buy a Coal cart", and the Boiler step outlines its build-menu row
    and names its key ("Shortcut: 5.", captured as `guide-shortcut`).
  - F1 hides and shows it, it steps aside over Management, and Skip guide puts it away.
  - On "Claim Scrap Reclamation" its text sends the player to the Ledger; Tab and a click on the
    Ledger tab open the pane on that card's plaque, scrolled into view and wearing its CLAIM tag,
    and a click on Claim claims it (captured as `tutorial-ledger-claim`).
  - In the Workbench on "Program it", it sits clear of the sockets, the lever, the vault and
    the hint's frames. `GuidePlateWatch` looks at every frame as the Workbench opens, by [E] at the
    golem and by a call after the panel's own frame: never over the vault or the lever.
  - Chapter 5's smelter on its guide tile, with its hand-fed crate out of Coke: the plate's notice
    says the crate is out of Coke and no golem fills it (captured as `tutorial-notice-crate-dry`),
    and topping the crate up clears it (`guide-chapters-design.md` §10). With the Workbench open on
    the chapter's other Hauler, the notice stays in the chassis rack under the guide
    (`tutorial-notice-in-rack`), and it's the column's width again on the floor.
  - Chapter 8's first fed step ("Coke into a crate"): the coker's tile and the crate's are marked
    on the street (captured as `tutorial-fed-line`; `guide-chapters-design.md` §11).
- `playtest-kit` (Sandbox): F9 once per chapter from a fresh game (all ten). The kit must
  fast-forward every guide chapter, leaving the golems and buildings a player would have
  built (ten golems, chapter 8's second coker among them), and the report must record it. Its Save and Load steps use
  `user://scenario-saves/kit-save.json`.
- `inventory` (Sandbox): the Pack and Crate screens with real keys and clicks. I opens the pack
  away from a crate and the crate's screen at one; I, E and Escape close them, and the crate's
  screen has one Close for its two panels, its hint inside the pack's. A click moves
  one, a right-click ten, Shift-click all that fits, and crate + pack per good never changes; E's
  popup says what the pack now holds. With a smelting Hauler taking from the depot the screen names
  it and what it takes, marks those goods "needed", and Fill puts in those and nothing else (frames
  `screen-crate-feeds` and `-filled`). The label
  picker is a checklist: two goods ticked both go in, one unticked leaves the other (frame
  `screen-crate-picker`); a label refuses goods on the way in only, and a pack above its
  cap gives but takes nothing back. A mast's label is disabled; at a Post crate the left panel
  is the Pneumatic Post, a Shift-click fills the store every Post crate shares, and the Pack screen
  lists it under the pack. The guide's plate clears both
  panels, and the wrecking bar refuses a crate whose goods won't fit in the pack (the Post's
  room doesn't count), then refunds it exactly. A boiler holding more Coke than the pack (a save
  from the old 240 cap) is refused by the wrecking bar with the [I] hint; at the boiler the
  prompt offers "[I] take Coke", I takes a packful twice with no screen opening, and then it
  demolishes with the rest refunded. On the Pack screen a row ignores the mouse until
  Discard is on; then a click throws one away, a right-click ten and Shift-click all of that good, whose row stays at 0
  so a click there throws away nothing else; a double-click on Discard all only asks, and a press
  half a second later empties the pack and leaves the Post (frames `screen-pack-discard`, `-gone`
  and `-all`). Undo puts each throw back, the last first (`screen-pack-undo`), and what went before
  the screen closed stays gone.
  Logs the frames worth a look for `--write-movie`.
- `moods` (Sandbox, `Scripts/Scenarios/StreetFixture`'s street on steam): a golem a sleeping
  feeder will serve goes grey after its dwell, badge "waiting for Scrap", no shake, uncounted,
  and the strip reads "No golem needs you · 1 waiting for goods."; a collecting Haul shows
  "2/5 Scrap"; facing bare floor, pushing into a full crate (red) and off the steam grid (blue)
  are counted, and the one facing bare floor jolts as it stops (its view reads
  `GolemEntity.StallIncidents`, not the bus); a straining golem wears no badge; a golem set to haul from the full crate turns
  its feeder grey; carrying the feeder away (G) turns the waiting golem red at once; a stuck
  golem's [E] prompt names its problem; an extractor at a new, empty Coal cart waits grey, because
  the cart refills itself.
  Every badge, the strip and the prompt read in player names (`UI/PlayerText.RawIdIn`), and
  no two badges overlap. The strip is quiet, then blue with only the starved golem stopped, then red, each on its
  own plate with the HUD whole (`HudCheck`), and takes no clicks while quiet. Captures `hud-quiet`,
  `hud-no-steam` (beside the tower's blueprint) and `hud-stopped`.
- `hover` (Sandbox, the same street): the real pointer on a golem's cell, or the cell above its
  feet, lights its source and target tiles with arrows at z −1 and shows its facing arrow, which
  no unhovered golem draws; its card is Core's text, a stuck
  golem's names the tile, the good and the fix, and its badge hides under the card; a straining
  golem's card says "nearly full"; nothing is hovered over the build menu or the Workbench; a
  carried golem's tiles follow its landing while another is hovered. A card names the golem
  and no id, and a tile's arrow rides above the crate that covers it. A waiting golem's card
  names its feeder (`StallFactsProbe.FeedersOf`, `onboarding-feedback-design.md` §17): while S
  sleeps, P's reads "Scavenger #1 brings it when its trigger fires" (captured as
  `critique-hover-feeder`); once S wakes, "brings it" without the clause.
- `hud` (Sandbox): the HUD as one picture (`docs/hud-design.md` §6), with the real mouse and keys. In
  each state no plate of the HUD, the guide, the tool rack or the bench is over another or off the screen, every
  text shows whole, no text in the column or the guide is over another, and text is in the HUD's fonts
  at their sizes (`HudCheck`). The states: a new game, with no steam dial and no alerts strip, where the tower is one line with the guide close
  under it, the clock says the hour and its tick when pointed at and "Paused" when it is, a clock button lifts when pointed at and lights when picked, and every tile's card shows;
  the tool rack, its tiles dim until the pack or the Post can pay, a dim one still picked up by its key, and
  every tool's plate with its price, under the bench's panel and clear of the guide's arrow;
  the pack glance, hidden while the pack is empty, its goods in place to the pixel as others come, go and run out,
  the held tool's price first and never a frame behind, a good named when pointed at, and a click with a tool in hand that
  opens the Pack screen and builds nothing; the guide's red note; the Docks' sign as wide as its words; the first boiler, which brings the dial, its needle swinging to 80 Coke and set straight with
  Reduced motion, and its words idle, low and out of Coke; the column at its fullest, under which every step of the guide is shown, and how
  far down the tallest reaches is in the verdict; a stage of the tower that moves (its bar, its speed, and the
  good that holds it back in orange); each stage of the tower and the civic works starved, every good in
  red and the blueprint taller than the last stage's; the finished tower; the last stage's banner; UI
  scales 1, 1.25, 1.5 and 2; a window smaller than the layout, a 16:10 one and a very wide one; and the
  guide's Workbench steps in the chassis rack. The longest lines are found by measuring all that the data
  can say: every contract, posted and taken, every golem order, and the tower's card at its longest
  numbers on every stage. The plates' and buttons' art has the colours `HudColoursTests` measures the inks
  on. Captures `hud-*`.
- `font-glyphs`: the project font covers printable Latin-1 plus → ≥ █ ░, and so do the HUD's two pixel
  fonts with it behind them (`HudStyle`). Those have plain text and the · of their own, and digits of one
  width.
- `perf` (Sandbox): the endgame profile (`docs/performance-report-template.md` §4). Core's
  `Diagnostics/EndgameLoad` builds 96 golems, 500 belt items and 12 boilers; nine phases of
  1,200 frames (flowing at 1× and 4×, starved, hover, unlit, world drawing hidden, and flowing at
  the farthest zoom, where off-screen skipping saves least,
  the largest layout in hand, stamped and undone twice, and the same layout as outlines, built by one
  E and undone twice) are timed with
  `SandboxWorld.Perf` (Core's sections) and `NodePerf` (the nodes'). Windowed it must hold frame
  p95 ≤ 16.6 ms and max ≤ 33.3 ms, and the lighting (flowing-1x less unlit median render CPU)
  ≤ 1.0 ms; headless, Core's share p95 ≤ 6 ms. From a stamp until
  its undone pieces are down, the factory has up to 157 golems, not the endgame's 96: those frames are timed apart, held to a
  worst frame of 50 ms, and their p95 is printed. Either way a frame makes at most 40 KB of garbage and 4
  engine objects (`performance-report-endless.md`, "Spikes"). One `[perf]` line a
  phase, and the report's tables in `user://perf-report.md`. About a minute headless. The last
  filled-in report is `docs/performance-report-phase3.md`.
- `art` (Sandbox): the art against `Tools/Art/art_manifest.json` (`docs/art-pipeline-design.md`
  §7.1). Every entry loads at its size and every `res://art/**.png` has one; every name the data
  and the code build exists (the data's `.png` names, `ItemIcons.PathFor` for every good, the
  tower, the walk frames), and every chassis's 28 `GolemFrames` names resolve, through the
  fallback while its set hasn't landed. Core's `Diagnostics/ArtGallery` stands each chassis's 28
  frames in a grid, pinned (`GolemNode.PinnedFrame`), captured as
  `art-golems-<chassis>-{default,close,wide}.png`, plus each frame cut out at each zoom (the camera
  aimed at it first, `ArtGallery.CropRect`) as `<frame file stem>-<zoom>.png`, the review sheet's
  in-game cells; and every standing sprite's lowest opaque row
  sits on its node's origin within the manifest's allowance. A new sprite needs its manifest
  entry or this fails.
- `audio` (Sandbox, muted): the sound (`docs/audio-design.md` §7), counted through
  `SandboxWorld.Audio.Requested`, never heard. Every slot in `data/audio.json` loads and the
  buses exist; the `golem-motion` row runs as its fixture and must request each work sound, and
  none over 90 paused frames; then the Workbench's card snap, Engage and Patent, a Claim, placing
  and demolishing a pipe, and E at a crate each request theirs exactly once. The music
  (`docs/music-design.md`): after the row, `music.workshop` plays in the plan and on the player
  with each layer at its level; the Music bus is heard (over −60 dB), falls silent (under −70 dB)
  with every layer faded out while the piece plays on, and is heard again when they return;
  the piece's end brings a rest, the player stops within the 2 s fade, and the tower's first stage
  is built in the rest, so its end starts `music.belts`, the piece that joined with it, from its top,
  and the Music bus hears it. Every piece's files load and last over a minute. The bus is read on the wall clock, in the second half of
  400 ms listens, since the mix's buffer lags a change.
- `feel` (Sandbox): game feel (`docs/game-feel-design.md` §6). The wheel steps to Near and the
  camera glides there and back; a depot beside the player lands with dust, pops a good when
  filled, and comes down in dust and is gone; a card dropped in the Workbench lands and the tape
  prints its line; a click on the alert strip glides the camera to a stopped golem and walking
  brings it back; a stage completing glides to the tower, shows the banner after the reveal with
  the clock running, and glides back. Captures `feel-place`, `feel-pop`, `feel-alert`,
  `feel-tower`. (`golem-motion` checks the sparks and the boiler's puffs.)
- `settings` (Sandbox): the Settings tab with real keys, clicks and the wheel
  (`docs/menus-design.md` §4). A key button listens; Tab, a digit and Shift are refused and it
  keeps listening, E and Escape never close the screen mid-capture, F binds Use, F for Carry
  swaps Use to G, and Escape or a tab change cancels. Then the rebind is live: the InputMap, the
  guide's step 1, the Pack hint, and at the Scrap cart "[G] Harvest" with G harvesting and E
  not. Reset keys restores E. UI scale 1.5 by a click on the track is kept but held at 1 in a
  1280x720 window, let through at 1920x1080 (the camera frames the same cells), and a 1024x576
  window is fitted to 0.8; every tab button stays on screen at each. The toggles take, the saved
  file reads back the same, and a hand-edited file with a bad key reads back safe. Writes only
  `user://scenario-settings.cfg`. Captures `screen-settings`, `settings-listening`,
  `settings-scale`, `settings-scale-world`, `settings-small-window`.
- `accessibility` (Sandbox, the `moods` street): Reduced motion and Colour-blind marks
  (`docs/menus-design.md` §5), switched on and off by clicks in the Settings tab. First the
  golems must bob, so "still" proves something. On: for 2 s no golem's body moves, scales or
  skews while their frames still change; the wheel cuts to a zoom level; a depot placed, filled
  and demolished has no landing, bump, dust or pop (withheld, counted) and is gone at once; the
  alert strip cuts the camera to the golem and back; the hovered golem's source tile is striped;
  a dropped card is settled at once and the tape's line whole; a tower stage cuts to the tower
  with no swell or flash, the banner shown. Off: the golems bob, a depot lands in dust, no
  stripes. Each `MotionPreference` gate, broken on purpose, fails it. Captures
  `access-settings`, `access-stripes`, `access-tower`.
- `title` (Sandbox, reloaded onto the title): the title screen (`docs/menus-design.md` §6) with
  real keys and clicks, across the scene reloads New game and Continue make
  (`IReloadingScenario`). With no save, Continue is greyed; the staged workshop has at least six
  golems drawn and working, none stopped, the camera at Near drifting with the workshop right of
  the menu, and the HUD, build menu and guide hidden. The bottom right corner reads the project's version, "Version
  0.1.0", with " · from the project" when it isn't an export, clear of the menu and not cut off (`docs/updates-design.md` §1).
  D, Tab, 1, I, F1, Escape and the wheel
  reach nothing. The arrows and S walk the entries past the greyed Continue, the pointer lights
  one, and Quit is chosen. Settings: a rebind (Escape cancels the listening, not the tab), Reset
  keys, Reduced motion stilling the drift, Back, Enter, Escape. New game reloads onto a fresh
  game with as many bus listeners as a fresh game has; the player walks. A save made there is
  offered on the title ("Saved today at ..."), and Enter on Continue brings back its depot and
  pack, and the playtest report says an earlier save was loaded. A save spoiled after the title read it brings Continue back to the title with a notice,
  Continue greyed and the file untouched. Playtest mode's "Start at chapter" (after Creative):
  its hint names Left and Right, Right four times names chapter 6 and its title, and Enter reloads
  onto a new game the kit has carried to chapter 6's first step (`copper`), with the earlier
  chapters' golems standing, the player beside them, and the HUD and guide up. Writes only
  `user://scenario-saves` (emptied at the end) and `user://scenario-settings.cfg`. Captures
  `title`, `title-settings`, `title-continue`, `title-notice`, `title-chapter`, `chapter-start`.
- `updates` (Sandbox, reloaded onto the title): updating from the title and Settings (`docs/updates-design.md` §3), against
  releases in a folder under `user://` signed with the scenario's own key, updating a scratch copy of a game's folder: never
  the network or the running game. The game's own updater is off under a scenario. The title opens and its look offers 0.2.0
  on a plate over the version, in the corner, whole and clear of the menu, the folder untouched. U downloads, the bar filling;
  U again stops it with the folder as it was; a click on the plate tries again and installs it, the new files in and the old
  kept in `previous/`; U then does nothing. Settings says it's installed with nothing to press, its column needing no
  scrolling. Restarted on 0.2.0, Check for updates says it's the newest and offers "Go back to 0.1.0" with the note in its
  line; going back restores 0.1.0's files and leaves nothing kept; the start-up setting turns off and on by click; Escape back,
  the title says 0.1.0 is back. Then the pad picked up on the title, from the keyboard: the hint and the plate name the pad's
  buttons; the d-pad walks down past Quit to the plate, which lights; A downloads, Y stops it with the plate still lit, and A
  again installs; installed, the highlight goes back to the menu. A release signed with another key is refused and the title says why; no connection at the start
  says nothing. Captures `update-offered`, `update-downloading`, `update-installed`, `update-pad-selected`, `update-settings`. With
  `--update-release-folder=<folder>`, run in an exported build, it updates that build's own folder instead, with the key it
  holds (§9).
- `slots` (Sandbox, across reloads): the save slots and the autosave (`docs/menus-design.md` §7)
  with real keys and clicks. A save from before slots moves into Slot 1 and the title offers it
  (Continue, Load "1 save"); the title's Load lists the slots, the keys walk the ones that load,
  and Enter loads one. In the game, Tab and the Save / Load tab: the Autosave has no Save, an
  empty slot no Load or Delete; Save into an empty slot is at once, with its summary and, when
  windowed, its picture. Saving over, deleting and loading each wait for a second press, which
  another press or closing the screen lets go. Deleting a slot removes the milestone pictures
  of a game no save names, but not the game being played's (`docs/photo-milestones-design.md` §0.5).
  A tower stage autosaves without counting as the
  player's Save; Quit to title autosaves and the title's Continue resumes it; Quit to desktop and
  the window's close each autosave first; the showcase never does. Writes only
  `user://scenario-saves`. Captures `title-load`, `slots-world`, `slots`, `slot-picture`,
  `title-autosaved`.
- `overview` (Sandbox): the factory overview (`docs/menus-design.md` §8) with real keys and
  clicks, on the guide's first six chapters (kept stocked) after a minute of work. Tab and the
  Overview tab: the map marks every golem, building and the player, no label holds an id, and
  the summary matches. The pointer names a golem; a click closes the screen with the camera on
  it, and walking brings it back. The graph draws at most four lines and the legend lists every
  good; the pointer reads the newest point; a legend click hides a line and a second draws it
  back in its colour; 1 hour and 10 min switch the range. Spent draws the same lines in the same
  colours, Coal in the legend spent but never made; Market lists every cart west to east, the
  Scrap cart taken from, with its tooltip; Alerts brings them back. The boilers run dry: the map rings
  the stopped golems and the alerts list them, still stopped; stoked, each says how long; a
  click on one (scrolled to) looks at it. Captures `overview`, `overview-look`, `overview-hour`,
  `overview-spent`, `overview-market`, `overview-alerts`.
- `creative` (Sandbox, across reloads): Creative Mode (`docs/menus-design.md` §9) with real keys
  and clicks. The title offers Creative ("Build freely"); Down and Enter start a Creative world
  with no guide, the HUD's card reading "Creative world", the pack full of every good, every
  chassis on the Workbench and its saves in Creative's folder. The card of the dearest building,
  priced above what a pack holds, calls nothing short. 1 and a click place a depot for
  nothing. Save into Slot 1 lands in Creative's slots only, and so does Quit to title's
  autosave. The title's Continue reads "Creative, today at ..."; Load opens on Creative's slots,
  Left shows the campaign's (none), Right comes back, Enter loads the world with its depot. A
  campaign game greys a Creative save copied among its slots and refuses to load it. Captures
  `creative`, `creative-card`, `creative-load`.
- `supply` (Sandbox): supply carts (`docs/supply-design.md`) with real keys and clicks.
  S and A walk to the spot at x = −20, drawn as its rope; the prompt offers a cart and E opens the
  panel, listing the carts the Ledger allows. A click adds a Coal cart for its price and the rope
  becomes the Coal cart; it fills on the clock; E takes from it; I opens its panel and a click
  buys a Rate rung. Saved to Slot 1, removed for its full price (the rope again), and loaded with
  two clicks: the cart is back at its rung, with one marker. Captures `supply-spot`,
  `supply-street`, `supply-cart`.
- `contracts` (Sandbox): city contracts (`docs/contracts-design.md` §9) with real keys and
  clicks. W walks up to the City Office: roped off, its prompt greyed, E refused with when it
  opens. Slag seen, the first contract posts and the rope comes down; E opens the notice (no
  id drawn) and a click takes it, the bonus counting down in plain words, the HUD and the
  prompt showing it. F1 brings the guide back, its plate clear of the HUD's contract, and puts
  it away. I opens the office's crate: a click puts one Iron Plate in, a Shift-click
  all the pack holds; a golem hauling from a depot fills the rest within par. The reward and the
  bonus are two vouchers, nothing on the shelf; Tab, the Ledger, a click on a CLAIM-tagged plaque
  and a click on its pane's Voucher claim its card for no goods; E reopens the notice. The next contract posts and is taken, five delivered, saved to Slot 1,
  five more, loaded with two clicks: five again. Captures `contracts-roped`,
  `contracts-office`, `contracts-notice`, `contracts-taken`, `contracts-guide`, `contracts-reward`,
  `contracts-next`.
- `endless` (Sandbox): endless play (`docs/endless-design.md`) with real keys and clicks. Before
  the tower, the golem row reads the fixed cap ("/ 112 · the most the workshop holds") with no
  button and the pack offers nothing past 250. The tower complete, the Pack row's Upgrade makes
  the pack 300; I at a Coal
  cart at rung 3 and a click on Rate buy rung 4 in Regulators. With every authored contract
  done, the first generated one posts; E at the City Office shows it (no id) and a click takes
  it. The last stage's banner points at the office, and the Overview tab's running totals
  match the world's. At the civic works site (open, drawn open), the HUD follows the Tramway; its
  first stage's goods pushed into the site build it, and the HUD moves on to its second.
  Captures `endless-rungs`, `endless-cart`, `endless-contract`, `endless-won`,
  `endless-overview`, `endless-civic`.
- `dressing` (Sandbox): dressing the city (`docs/city-dressing-design.md`) with real keys, clicks and
  joypad events. With the tower complete and six vouchers, E at the City Office opens the notice,
  whose reward line names the plots and isn't cut off; a click on "Dress the city" opens the panel,
  with all 19 plots marked and the camera on the centrepiece's. Clicks put a lamp on the street (the
  camera brings its plot clear of the panel, and the lamp glints), the fountain in the square for
  three, then the statue in its place for nothing; a click on the banner's plot on the ground selects
  it. With no vouchers left a piece is refused and nothing changes. Up and Enter swap the banner, and
  Escape gives the camera back and clears the marks. A depot built on the lamp's cell hides the lamp,
  and the wrecking bar brings it back. A save and load bring the city back with no glint. Then a
  Creative world: the office's rope is down, the pad's A opens the panel itself, and a banner goes up
  for nothing. Captures `dressing-bare`, `dressing-notice`, `dressing-panel`, `dressing-street`,
  `dressing-square`, `dressing-east`, `dressing-pad`.
- `city` (Sandbox): the city past the walls (`docs/city-backdrop-design.md`) with a real wheel, keys and
  clicks. It stands in the workshop, its corner, the street's west end, the square, the Docks' gate, the
  shops, beside each landmark near the square and the gasworks, the yard, the quay and the Docks' north-east corner, at Normal and at Wide. At each, the view is inside what `CityLayer` covers, and a windowed run
  also reads the frame: none of it is the magenta the run clears the screen to, and the houses' and lanes' mean
  lightness is at most `LightingRules.CityMaxLightness`. By a smoking chimney, a windowed run reads its plume twice, 0.6 s
  apart: it has changed with the clock running, and not by a pixel with Space's pause or Reduced motion. In between, a Depot clicked onto a roof isn't built, where
  the same click on the floor is, and A can't walk the player through the west wall. Before the yard, two floor
  rows are bought and the Docks open. Then the windows (§3): the first contract's last good is clicked into the office's
  crate, and its windows wait for the screen to close, then come on over two seconds. The tower's first stage is built
  from deliveries, and its windows wait for the bell. A save and a load bring the same windows back at once. With every
  contract and stage done, three in five are lit and the lightness still holds. Captures `city-<place>-normal`,
  `city-<place>-wide`, `city-smoke`, `city-roof-click`, `city-contract-before`, `city-contract-after`, `city-stage`.
- `day-night` (Sandbox): the hour's light (`docs/day-night-design.md`) with real keys and clicks, over `StreetFixture`'s golems, two
  of them out on the street with no steam. A new game starts at 8 AM. At noon, dusk, midnight and dawn, the player walks out of the
  shop front and back: the world, the houses, the lit windows and the roof are in that hour's light, and as many windows are lit.
  Windowed, the city's pixels are no lighter than the street, and the lit windows stand out most at midnight. The clock is pointed at
  each hour: its hands and its plate give the sky's. A lamp of each kind, on the street, goes on at 6 PM and out at 6 AM, picture and
  light together, and is out while the setting keeps it day. So do the cart's lantern and its pool, and the shops' light on the lane
  fades in with the dark. Last, the finished tower strikes once at 8 PM and once at 8 AM, where the unfinished one never did. Its
  hands point where the hour says at 8 PM, 8 AM and 3:30 PM, and its glass is lit at 8 PM alone. Space at dusk stops the
  light. The Day and night setting, clicked off at midnight, gives the day's light while the hour stays, and gives the night back. A save
  from dusk, loaded at dawn, opens at dusk. Captures `day-night-<hour>`, `day-night-<hour>-indoors`, `day-night-<hour>-clock`, `day-night-midnight-cart` and `-square`, `day-night-tower-*`, `day-night-setting-off` and
  `-on`.
- `finale` (Sandbox): what finishing the Clock Tower plays (`docs/finale-design.md`), with real keys. The last stage's goods are
  delivered with Management open: nothing plays, and no window comes on. Escape closes it, and the finale begins with that Escape still
  down, which skips nothing. The HUD is gone, and the tower wears the stage before until its banner. Walking, Tab and Space do nothing.
  Partway through the sweep the hands point at the sky's hour, and a tap of Escape starts the circle, which empties again. Each of the eight
  strokes sounds, lights more windows and draws the camera back, to 21 cells with every window lit at 8 PM. Then a lantern is up for
  each of the 40 golems on the floor, and they climb, to the finale's own music with the factory's silent. The card comes up
  with the factory's numbers, counted without the long night's windows. An Escape while it comes up, Tab and a click on the city leave it there, and a click on Keep building closes it. It ends with the lanterns out and with the HUD
  back, the player's zoom, the tool still in hand and the player where they stood. A rest follows, and its end
  starts `music.tower` first, on the plan and the player, though the lamps are lit (`docs/music-design.md` §2). A save and a load keep the long night, which ends at
  8 AM. A save in the middle plays it from the start. The Ledger's last plaque plays it again by day:
  the tower wears the stage before, then night falls and every window lights while the city's own time only ticks on. Its card plays it once more, and after it the day, the hands and the windows
  are given back. Escape held for the whole circle skips to the card with the same hour and city, its repeats don't close it, and the factory's music comes back.
  With Reduced motion the far view and every window come at the first stroke, the lanterns hang still, and the pad's B, held, skips with its own words. On the card the pad's ring goes to Watch again, A plays it, and B closes the card. Captures `finale-*`.
- `city-extras` (Sandbox): what the civic works put in the city, and the barge (`docs/city-backdrop-design.md` §4), with a
  real wheel and keys. A new game: both lots fenced, no rails, no tram, and every lot's three looks on the sheet at its
  size. From the gasworks the barge is moored, bow west; a minute and a half on the factory's clock, it sails east; Space
  holds it still and Space again moves it on; Reduced motion moors it and keeps it there. The tower finished and The
  Rails built: rails and no tram, seen from the street's west end. The Trams: a tram at its stop, short of the buffer;
  its wait out, it leaves west and goes on; Reduced motion puts it back at its stop. From the street, with Reduced motion
  holding the smoke and the barge still, The Dome, then The Great Lens, The Belfry and The Bell each change their lot as
  Core says, and in a window over 50 of its pixels (the bell, the smallest, about 280). A save with the
  dome and lens up and the belfry a site, then every work built and a load: the city shows what was saved. Each look at
  Normal, some at Wide by the wheel, darker than the street. Captures `extras-*`.
- `roof` (Sandbox): the workshop from inside and from the street (`docs/city-backdrop-design.md` §2a), over
  `StreetFixture`'s golems. Inside, the roof is off and the city dimmed. S walks the player out of the shop front: the
  roof fades on, the city isn't dimmed, and as many windows are lit. With the wheel out, a stopped golem's badge is on
  screen over the roof, a waiting one's isn't, and the pointer finds neither golem. Key 1 takes the roof off, and the pointer
  finds the golem; Escape brings the roof back. The alert strip's golem takes it off until D walks. A bought floor row
  is roofed, and W back inside is as it was. Captures `roof-inside`, `roof-front`, `roof-street`, `roof-street-wide`,
  `roof-building`. Last, in the square: D walks the player behind the City Office, which goes see-through, and is solid
  again with them in front of it; key 1 makes it see-through and Escape solid. Captures `roof-office-behind`, `roof-office`.
- `docks` (Sandbox): the Docks (`docs/region-design.md`) with real keys and clicks. D east down
  the street stops at its end, the gate roped and no region named. A Zeppelin in the Ledger opens
  the gate and paves the Docks; D walks down the lane onto them and the HUD's street sign names them.
  At a quay spot the prompt offers a cart, E opens the panel and a click adds a Coal barge. The
  Workshop tab's Docks row's Extend buys two rows, paved at once. A Zeppelin built at the station
  is carried to the Docks with G and flies 10 Coke from a crate there to a Freight Mast in the
  workshop, none lost. Saved to Slot 1, the barge removed and the rows taken back, loaded with two
  clicks: both as saved, and the Zeppelin flies 5 more to the same mast. Captures `docks-gate`,
  `docks-open`, `docks-quay`, `docks-zeppelin`.
- `golem-sales` (Sandbox): selling golems (`docs/golem-sales-design.md`) with real keys. The office
  open and a Scavenger built, the first golem order posts (Scavengers) and the HUD shows it. F1
  brings the guide back, its plate clear of the contract and the order, and puts it away. G
  picks up a fresh Scavenger and W walks it to the office: the prompt offers the sale and E sells
  it, gone for good with the hands empty and the HUD counting one. E empty-handed opens the notice
  with the order (no id drawn). A Golem Foundry fed by a golem hauling Scrap from a kept-stocked
  depot builds and ships Scavengers, its prompt and I's Crate screen saying so, its golems never
  in the world; the order completes, a voucher paid, the next posted, and the running
  totals count the golems sold. Saved to Slot 1 mid-build, the Foundry demolished, loaded with
  two clicks: the Foundry, its build and the order as saved. Captures `sales-guide`, `sales-office`,
  `sales-notice`, `sales-foundry`, `sales-foundry-intake`.
- `gamepad` (Sandbox): the pad (`docs/steam-deck-design.md` D4) with joypad events only. Every pad action has its joypad event and the keys stay. The left
  stick walks, no faster on a diagonal; A harvests at the Scrap cart; X picks a golem up and sets
  it down. The hover card at the pad's cursor (D5.2): facing the golem shows its card, hung from
  the cell ahead; turning away hides it; the right stick looks back at it, drawing the brass tile;
  the pack opened over it hides both; a walk brings the cursor back ahead. Y opens the pack and Start the menu, B closes each. LB steps the build menu to the belt
  (its card showing, the pointer hidden), the cursor starts a cell ahead of the Artificer, the right
  stick steps it once and repeats while held; RT places a belt and its release ends the drag, RB
  turns it, RT held over the stick lays a run; B puts it down. LT takes the wrecking bar and RT
  takes a belt back. The d-pad zooms; Back pauses and plays. A mouse nudge hands the cursor back.
  **Parsed input lands a frame later**: check what a release did in the step after sending it.
  Headless ignores `Input.MouseMode`; read `InputDeviceNode.AppliedMode`. Captures `gamepad-cursor`, `gamepad-hover-ahead`,
  `gamepad-hover-look`, `gamepad-hover-floor`.
- `guide-ahead` (Sandbox): the guide's program step shown over the Workbench ahead of the guide
  (`docs/guide-chapters-design.md` §9). F9 four times reaches chapter 5; Iron Smelting is claimed
  by the kit's own claim; E at the station and a click on the Aether-Hauler's row build it, and the
  Workbench opens with the guide on "Depots for the smelter". The plate shows "Two Hauls, two
  goods" in the chassis rack, naming Coke, with no goods line or notice, clear of the lever, the
  vault and every socket, and on no frame of the opening over the lever or the vault. Following the glow (real drags, the good arrow, the dial, the lever;
  each glowing card inside the vault's window, STEP 4 never under the plate) engages the smelter
  in 9 moves, and the plate steps aside. The plate holds all of its text in the rack (`HudCheck`).
  Captures `guide-ahead`, `guide-ahead-step4`.
- `gamepad-ui` (Sandbox): the screens by pad (`docs/steam-deck-design.md` D6), joypad events only
  throughout; so far the station's panel, the Workbench (D6.W), the Crate, the
  Pack and the Management screen. A at the station opens the panel with the ring on the row the pack pays for; A on
  a greyed row says what's short; A builds, and the Workbench opens with nothing sent by that A and
  the ring on the hinted Extract. A sends Extract and Push Output, the ring following the
  hint to the lever; LB and the d-pad change nothing behind the screen. The d-pad walks the ring
  to STEP 1; RT and LT step its dial (reading `LT`/`RT`); X takes it out and A sends it back. With
  every step full, A moves nothing and says why. A Haul in STEP 2: RB and LB step its good
  (reading `LB`/`RB`; Coke deposited and the ledger polled so there is a second good). A on the
  lever engages, B closes. Before the lever, the d-pad walks the ring to the name's die: A rolls a name, and again another, the ring staying on the die. X carries the golem off the station (where A builds) and A at it
  reopens the Workbench; with every card offered, the d-pad walks the vault to its last card,
  scrolled into view. Y at a depot opens its Crate: A takes one, R1 ten, X what fits, A on the pack's row
  puts one back; A on the label button opens the picker on the first option ticked, A ticks two
  goods and unticks one, the picker staying open, B closes the picker and then the screen; Fill tops up the labelled good; Take all; Y
  closes. With one of every good, Y opens the pack (hint "press Y") and the ring walks to its
  last row, scrolled into view; with Discard on, X throws away all of a good and X again nothing of
  the next; A on Undo puts it back, and again does nothing, the ring staying on it; B closes. Start opens the menu: RB and LB change tab (LB heard by
  nothing behind it); on Settings the ring starts on Master, never on a key button; LT and RT
  step it; A ticks and unticks Mute; the right stick pans the Ledger; A on the ring's plaque
  opens its pane; with R4's card on offer and paid for, its Claim reads "[X] Claim" and X claims it, the vault taking the card
  (capture `pad-ledger-claim`); B closes. A at an empty cart
  spot opens the cart panel; the ring walks to the Coal cart and A adds it; B closes. With the
  first contract posted, A at the City Office's door opens the notice (nothing taken by that A),
  A takes it, Y closes. Last, with a save in a slot, a reload to the title: five stick motion
  events in a frame step the menu once (the camera unmoved); Settings by the ring (LT on Master);
  Load by A, the d-pad switching Campaign and Creative; A loads the slot. **Drive the d-pad a press and a release at a time**
  (the ring steps on the push, and repeats only after 0.3 s held). Captures `pad-card`, `pad-station`,
  `pad-workbench-open`, `-lever`, `-dial`, `-haul`, `-scroll`, `pad-crate`, `pad-crate-picker`,
  `pad-pack`, `pad-management-settings`, `pad-supply`, `pad-contract`, `pad-title-load`. Clears
  the scenario saves at the end.
- `layouts` (Sandbox): pick, undo, copy and stamp (`layouts-design.md`), with real keys, the mouse and the pad. Q over a
  dragged run takes the belt, facing its way, and over bare ground puts it down. One Z takes the run of
  four back, and says so with its Scrap. The Demolish card names the key and shows whole. A labelled crate taken
  with the wrecking bar comes back labelled on Ctrl+Z, at its price. A Presser moving Gears, taken with the bar, comes
  back on Z with its name and program, is drawn, and moves Gears again. Z under the Pack screen does
  nothing. With nothing left, undo rebound to B says so. Left on the d-pad takes the Depot the
  cursor is on, then takes back the one just built.
  Before a patent, C and its tile's card say what opens copying. After one, C, a dragged box and a release hold that line,
  counted over the box and on the plate. It's refused over the line it came from. Turned by R and short of Scrap, it builds
  its three buildings, then on a second click its golem, for the golem's price alone. The new line moves Gears. A third goes
  in one Z. Stamped with an empty pack, the line is all outlines: drawn, walked over, and kept by a save. The prompt is grey
  and names the goods. With 60 Scrap, E builds the buildings and leaves the golem, and the pad's A builds the golem. Two Z put
  the outlines back, and the wrecking bar clears them by a drag and a click, for nothing. The plate's button keeps the line, a
  click beside it builds nothing, and the widest name fits. G opens its name on the Patents tab, where Z, X, C, E, I and Q are
  letters. Escape lets a name go, a click on Use keeps it, a save keeps the list, and Delete asks first. The pad's X keeps and names
  one, and A on Use holds it. Q over the golem holds a copy of it, and the lit tile puts the tool down. By pad, L1's last stop, R2 with the
  right stick, R1, R2, d-pad left and B do the same. `HudCheck` reads the HUD in each state. Captures `layouts-*`.
- `crossings` (Sandbox): a steam pipe under a belt (`crossings-design.md`), with real keys, the mouse and the
  pad. The ghost over a belt is gold for a pipe and red for a boiler. One drag takes a pipe under two
  belts, drawn at their sides. A boiler on one side runs a Presser on the other, the pieces hot, while
  Scrap rides over. The wrecking bar's click takes the pipe and leaves the belt, a sweep takes both, and Z puts
  back each. A pipe clicked on a corner builds and takes nothing and says why. The pad lays a belt over a
  pipe. Captures `crossings-ghost`, `crossings-steam`, `crossings-refused`.
- `tick-visuals` (Sandbox): the shaders and the layer that runs them on the factory's clock
  (`Scripts/Visuals/`, root `CLAUDE.md` "Engine rules"), with real keys and clicks. Every
  `.gdshader` loads, none reads `TIME`, and the three global parameters are declared. 3 picks up
  the belt: the grid shows around the cursor on the ghost's cell in the ghost's colour, and its
  brackets close (`GridOverlayRules`); over a belt it turns the blocked red. R and clicks lay five
  belts with a corner, 4 a splitter, 5 a boiler, 6 five pipes: each belt is an instance of the
  belt batch, the splitter of the gear batch, and a pipe of the pipe batch exactly while a
  fuelled boiler feeds it. Space pauses and nothing is sent to the shaders for half a second,
  the HUD clock's hands where the city's time is;
  Space plays and the long hand steps on; a click on 4x runs their phase four times as fast. Reduced motion, clicked in the
  Settings tab, sets `sim_motion` to 0, and back. Then the stress: the whole room bought and
  every free cell planked with belt (over 1,000 tiles, `StressTiles`), 300 frames in which the
  layer allocates nothing and sends no instance again, 120 in which the grid allocates nothing
  with the pointer moving, and, windowed, the layer costing at most three draw calls (the
  frame with it less the frame without). A headless run has no draw calls to count and says so.
  Captures `tick-grid`, `tick-grid-blocked`, `tick-near`, `tick-close`, `tick-batches`,
  `tick-paused`, `tick-reduced`, `tick-stress`, `tick-grid-debug`. **A shader compiles only in a
  windowed run**: read that run's log for `SHADER ERROR`.
